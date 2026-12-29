using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Farm.Tests
{
    public class FarmSceneTests
    {
        string directory;
        static string Item(int number) => $"Catalog/Viewport/Content/Row{number}/Item";
        readonly (string id, string name)[] additionalCrops =
        {
            ("radish", "Редис"),
            ("tomato", "Томат"),
            ("cucumber", "Огурец"),
            ("pumpkin", "Тыква"),
            ("corn", "Кукуруза"),
            ("pea", "Горох"),
            ("strawberry", "Клубника"),
            ("raspberry", "Малина"),
            ("watermelon", "Арбуз"),
            ("grape", "Виноград"),
            ("hot_pepper", "Острый перец"),
            ("sweet_pepper", "Сладкий перец"),
        };

        [SetUp]
        public void SetUp()
        {
            directory = Directory.CreateDirectory(Path.Combine(Application.temporaryCachePath,
                System.Guid.NewGuid().ToString("N"))).FullName;
            WriteTables();
        }

        void WriteTables(int growth = 5, int chance = 25, int bonus = 1, int seedPrice = 50, int cabbageGrowth = 10)
        {
            File.WriteAllText(Path.Combine(directory, BalanceTables.Plants),
                $@"| Растение | Время роста, с | Плодов за сбор | Семян за сбор | Шанс мутации | ID | Стоимость продажи плода | Стоимость покупки семян | Урон атаки | Скорость атаки, с/атака | Время роста в бою, раунды |
|---|---|---|---|---|---|---|---|---|---|---|
| [[Морковка]] | {growth} | 1 | 2 | {chance}% | carrot | 10 | {seedPrice} | 1 | 5 | 0 |
| [[Капуста]] | {cabbageGrowth} | 1 | 2 | {chance}% | cabbage | 20 | 100 | 3 | 10 | 2 |
" + string.Join("\n", System.Array.ConvertAll(additionalCrops, crop =>
                    $"| [[{crop.name}]] | 5 | 1 | 2 | 25% | {crop.id} | 10 | 50 | 7 | 2 | 0 |")));
            File.WriteAllText(Path.Combine(directory, BalanceTables.Mutations),
                $@"| Мутация | Доп. плоды | Вес | Шанс наследования | ID | Множитель продажи плода |
|---|---|---|---|---|---|
| [[Плодовитость]] | {bonus} | 100 | 100% | fertility | 1 |
| [[Золотая лихорадка]] | 0 | 1 | 100% | gold_rush | 2 |");
        }

        [TearDown]
        public void Clean()
        {
            File.Delete(Path.Combine(directory, BalanceTables.Plants));
            File.Delete(Path.Combine(directory, BalanceTables.Mutations));
            Directory.Delete(directory);
        }

        // Scenario timings must not depend on the designer's current tuning.
        FarmController SampleFarm()
        {
            var game = Object.FindAnyObjectByType<FarmController>();
            Assert.IsTrue(game.LoadBalance(directory, true));
            return game;
        }

        [UnityTest]
        public IEnumerator BuyAndPlantEveryNewCropFromScrollingShop()
        {
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            var game = SampleFarm();
            var field = game.State;
            var hud = Object.FindAnyObjectByType<FarmHud>();
            var panel = hud.transform.Find("Market/Window/Panel");
            void Press(string path) => panel.Find(path).GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(2 + additionalCrops.Length, field.Crops.Count);
            var portraits = new System.Collections.Generic.HashSet<Texture2D>();
            var models = new System.Collections.Generic.HashSet<Mesh>();
            int plot = 0;
            for (int index = 0; index < additionalCrops.Length; index++)
            {
                var expected = additionalCrops[index];
                var carrot = field.PlantedAt(9).Crop;
                field.FruitStorage.Add(new Variety(carrot), 5);
                for (int i = 0; i < 5; i++)
                    Assert.IsTrue(field.TrySellFruit(field.FruitStorage.Slots[0]));
                hud.transform.Find("Market/Shop").GetComponent<Button>().onClick.Invoke();
                int position = index + 2;
                string row = Item(position + 1);
                Assert.AreEqual(expected.name, panel.Find(row + "/Name").GetComponent<Text>().text);
                Press(row);
                Assert.AreEqual(expected.name, panel.Find("Details/Name").GetComponent<Text>().text);
                Press("Details/Trade");
                Press("Close");
                while (!field.IsEmpty(plot)) plot++;
                hud.ChooseSeed(plot);
                hud.transform.Find("Storage/Panel/Plant").GetComponent<Button>().onClick.Invoke();
                var crop = field.PlantedAt(plot).Crop;
                Assert.AreEqual(expected.name, crop.Name);
                Assert.AreEqual(7, crop.Battle.Damage);
                Assert.IsTrue(portraits.Add(crop.Art.poses), expected.name);
                var view = game.transform.GetChild(plot).GetComponentInChildren<CropView>();
                var fruit = view.transform.Find("Sprout/Fruit");
                Assert.IsTrue(models.Add(fruit.GetComponent<MeshFilter>().sharedMesh), expected.name);
                view.Show(0, 0);
                float youngHeight = view.PickHeight;
                view.Show(1, 0);
                Assert.Greater(view.PickHeight, youngHeight);
                var resting = fruit.localRotation;
                view.Show(1, .4f);
                Assert.Greater(Quaternion.Angle(resting, fruit.localRotation), .1f, expected.name);
            }
        }

        [UnityTest]
        public IEnumerator ScrollingKeepsDetailsFixedAndResetsBetweenShopTabs()
        {
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            var field = SampleFarm().State;
            var hud = Object.FindAnyObjectByType<FarmHud>();
            var shop = hud.transform.Find("Market/Window/Panel");
            var list = shop.Find("Catalog").GetComponent<ScrollRect>();
            var card = (RectTransform)shop.Find("Details");
            hud.transform.Find("Market/Shop").GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.IsFalse(list.horizontal);
            Assert.IsTrue(list.verticalScrollbar.gameObject.activeInHierarchy);
            var position = card.position;
            Assert.Less(list.viewport.TransformPoint(list.viewport.rect.max).x, card.TransformPoint(card.rect.min).x);
            var mouse = InputSystem.AddDevice<Mouse>();
            var background = InputSystem.settings.backgroundBehavior;
            try
            {
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                var state = new MouseState { position = list.viewport.TransformPoint(list.viewport.rect.center) };
                InputState.Change(mouse, state, InputUpdateType.Dynamic);
                yield return null;
                state.scroll = Vector2.down * 120;
                InputState.Change(mouse, state, InputUpdateType.Dynamic);
                // Consume the wheel delta before the next input update resets it.
                UnityEngine.EventSystems.EventSystem.current.currentInputModule.Process();
                yield return null;
                Assert.Greater(list.content.anchoredPosition.y, 0);
                Assert.AreEqual(position, card.position);
                Assert.AreEqual(field.Crops[0].Name, card.Find("Name").GetComponent<Text>().text);
                list.verticalNormalizedPosition = 0;
                yield return null;
                var brush = (RectTransform)shop.Find(Item(field.Crops.Count + 1));
                state.scroll = Vector2.zero;
                state.position = brush.TransformPoint(brush.rect.center);
                InputState.Change(mouse, state, InputUpdateType.Dynamic);
                InputState.Change(mouse, state.WithButton(MouseButton.Left), InputUpdateType.Dynamic);
                yield return null;
                InputState.Change(mouse, state.WithButton(MouseButton.Left, false), InputUpdateType.Dynamic);
                yield return null;
                Assert.AreEqual("Кисточка", card.Find("Name").GetComponent<Text>().text);
                shop.Find("Sell").GetComponent<Button>().onClick.Invoke();
                Assert.IsFalse(card.gameObject.activeInHierarchy);
                shop.Find("Buy").GetComponent<Button>().onClick.Invoke();
                yield return null;
                Assert.AreEqual(1, list.verticalNormalizedPosition, .01f);
                Assert.AreEqual(field.Crops[0].Name, card.Find("Name").GetComponent<Text>().text);
            }
            finally
            {
                InputSystem.settings.backgroundBehavior = background;
                InputSystem.RemoveDevice(mouse);
            }
        }

        [UnityTest]
        public IEnumerator ShopRefreshesPricesAndSeparatesGoldFromPlainFruit()
        {
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            var game = SampleFarm();
            var field = game.State;
            var hud = Object.FindAnyObjectByType<FarmHud>();
            var market = hud.transform.Find("Market");
            var panel = market.Find("Window/Panel");
            void Press(string path) => panel.Find(path).GetComponent<Button>().onClick.Invoke();
            string Label(string path) => panel.Find(path).GetComponent<Text>().text;
            var crop = field.PlantedAt(9).Crop;
            field.FruitStorage.Add(new Variety(crop), 1);
            field.FruitStorage.Add(new Variety(crop, "gold_rush"), 1);
            market.Find("Shop").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual("10", Label("Details/Price"));
            Press(Item(2));
            Assert.AreEqual("20", Label("Details/Price"));
            Press("Details/Trade");
            Assert.AreEqual(20, field.Coins);
            Assert.AreEqual(1, field.Harvest);
            Assert.IsFalse(field.FruitStorage.Slots[0].Variety.IsGolden);
            Press("Details/Trade");
            Assert.IsTrue(panel.Find("Empty").gameObject.activeInHierarchy);
            Assert.AreEqual(30, field.Coins);
            Press("Buy");
            var buy = panel.Find("Details/Trade").GetComponent<Button>();
            Assert.IsFalse(buy.interactable);
            WriteTables(seedPrice: 30);
            Assert.IsTrue(game.LoadBalance(directory));
            Assert.IsTrue(buy.interactable);
            Assert.AreEqual("30", Label("Details/Price"));
            Press("Details/Trade");
            Assert.IsFalse(buy.interactable);
            Assert.AreEqual(0, field.Coins);
            Assert.AreEqual(1, field.Seeds);
            Assert.IsEmpty(field.SeedStorage.Slots[0].Variety.Mutations);
            Press("Close");
            hud.ChooseSeed(0);
            hud.transform.Find("Storage/Panel/Plant").GetComponent<Button>().onClick.Invoke();
            Assert.AreSame(crop, field.PlantedAt(0).Crop);
            Assert.AreEqual(0, field.Seeds);
        }

        [UnityTest]
        public IEnumerator F5ReloadsOpenSeedDetailsAndRejectsBrokenTables()
        {
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            var game = SampleFarm();
            var field = game.State;
            var hud = Object.FindAnyObjectByType<FarmHud>();
            var crop = field.PlantedAt(9).Crop;
            field.SeedStorage.Add(new Variety(crop, "fertility"), 3);
            hud.ChooseSeed(0);
            string Label(string path) => hud.transform.Find(path).GetComponent<Text>().text;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var background = InputSystem.settings.backgroundBehavior;
            IEnumerator PressF5()
            {
                InputState.Change(keyboard, new KeyboardState(Key.F5), InputUpdateType.Dynamic);
                Assert.IsTrue(keyboard.f5Key.isPressed);
                yield return null;
                InputState.Change(keyboard, new KeyboardState(), InputUpdateType.Dynamic);
                yield return null;
            }
            try
            {
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                WriteTables(15, 75, 4);
                yield return PressF5();
                Assert.AreEqual("Баланс обновлён", Label("Hint/Label"));
                Assert.AreEqual("15 сек.", Label("Storage/Panel/Details/SeedStats/growth"));
                Assert.AreEqual("75%", Label("Storage/Panel/Details/SeedStats/chance"));
                Assert.AreEqual("5", Label("Storage/Panel/Details/SeedStats/fruits"));
                Assert.AreEqual(1, field.Progress(9, 0));
                WriteTables(28, 101, 9);
                yield return PressF5();
                StringAssert.Contains("Растения.md, строка 3", Label("Hint/Label"));
                Assert.AreEqual(15, crop.GrowthSeconds);
                Assert.AreEqual(5, field.SeedStorage.Slots[0].Variety.FruitYield);
                WriteTables(9, 0, 3);
                yield return PressF5();
                Assert.AreEqual(9, crop.GrowthSeconds);
                Assert.AreEqual(3, field.Seeds);
                hud.transform.Find("Storage/Panel/Plant").GetComponent<Button>().onClick.Invoke();
                Assert.AreEqual(4, field.PlantedAt(0).FruitYield);
                Assert.AreEqual(2, field.Seeds);
            }
            finally
            {
                InputSystem.settings.backgroundBehavior = background;
                InputSystem.RemoveDevice(keyboard);
            }
        }

        [UnityTest]
        public IEnumerator FertilityAppearsInHarvestAndSeedDetailsForBothCrops()
        {
            foreach (int plot in new[] { 9, 6 })
            {
                yield return SceneManager.LoadSceneAsync("Farm");
                yield return null;
                var field = SampleFarm().State;
                var hud = Object.FindAnyObjectByType<FarmHud>();
                var window = hud.transform.Find("Storage/Panel");
                void Press(string path) => window.Find(path).GetComponent<Button>().onClick.Invoke();
                string Label(string path) => window.Find(path).GetComponent<Text>().text;

                var crop = field.PlantedAt(plot).Crop;
                Assert.IsEmpty(field.PlantedAt(plot).Mutations);
                Assert.AreEqual(25, crop.MutationChance);
                Assert.AreEqual(100, crop.MutationPool.Find("fertility").InheritanceChance);
                var rolls = new System.Collections.Generic.Queue<int>(new[] { 25, 24, 0 });
                var source = new Field(1, _ => rolls.Dequeue());
                source.PlaceRipe(0, new Variety(crop));
                Assert.IsTrue(source.TryHarvest(0, 0, out var result));
                hud.ShowHarvest(result);
                Assert.AreEqual(crop.Name, Label(Item(1) + "/Name"));
                Assert.AreEqual("Семена", Label(Item(2) + "/Name"));
                Assert.AreEqual("Семена\nПлодовитость", Label(Item(3) + "/Name"));
                Assert.AreEqual("× 1", Label(Item(1) + "/Quantity"));
                Assert.AreEqual("× 1", Label(Item(2) + "/Quantity"));
                Assert.AreEqual("× 1", Label(Item(3) + "/Quantity"));
                Press("Plant");
                Assert.IsFalse(window.gameObject.activeInHierarchy);

                foreach (var slot in result.Seeds) field.SeedStorage.Add(slot.Variety, slot.Count);
                hud.ChooseSeed(0);
                Assert.AreEqual("1", Label("Details/SeedStats/fruits"));
                Press(Item(2));
                Assert.AreEqual("Плодовитость", Label("Details/mutations"));
                Assert.AreEqual("2", Label("Details/SeedStats/fruits"));
                Assert.AreEqual("2", Label("Details/SeedStats/seeds"));
                Press("Plant");
                Assert.AreEqual("Плодовитость", field.PlantedAt(0).MutationNames);
                Assert.AreEqual(1, field.SeedStorage.Slots.Count);
                Assert.AreEqual(1, field.SeedStorage.Slots[0].Count);
                Assert.IsEmpty(field.SeedStorage.Slots[0].Variety.Mutations);
            }
        }

        [UnityTest]
        public IEnumerator SeedSelectionChangesDetailsAndConsumesOnlyTheSelectedSlot()
        {
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            var field = SampleFarm().State;
            var hud = Object.FindAnyObjectByType<FarmHud>();
            var type = field.PlantedAt(9).Crop;
            foreach (string mutation in new[] { "A", "B", "C", "D", "E", "F", "G" })
                field.SeedStorage.Add(new Variety(type, mutation), 1);
            hud.ChooseSeed(0);
            var window = hud.transform.Find("Storage/Panel");
            void Press(string path) => window.Find(path).GetComponent<Button>().onClick.Invoke();
            string Selected() => window.Find("Details/mutations").GetComponent<Text>().text;
            var scroll = window.Find("Catalog").GetComponent<ScrollRect>();
            yield return null;
            Assert.Greater(scroll.content.rect.height, scroll.viewport.rect.height);
            scroll.verticalNormalizedPosition = 0;
            Press(Item(7));
            Assert.AreEqual("G", Selected());
            Assert.AreEqual(0, scroll.verticalNormalizedPosition, .01f);
            scroll.verticalNormalizedPosition = 1;
            Press(Item(2));
            Assert.AreEqual("B", Selected());
            Press("Plant");
            Assert.IsFalse(field.IsEmpty(0));
            Assert.AreEqual(6, field.Seeds);
            Assert.AreEqual("C", field.SeedStorage.Slots[1].Variety.Mutations[0]);
        }

        [UnityTest]
        public IEnumerator MutationFramesSplitThePerimeterAndRefreshOnGrowingPlants()
        {
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            var game = SampleFarm();
            var field = game.State;
            var hud = Object.FindAnyObjectByType<FarmHud>();
            var carrot = field.PlantedAt(9).Crop;
            void Plant(int index, params string[] mutations)
            {
                field.SeedStorage.Add(new Variety(carrot, mutations), 1);
                hud.ChooseSeed(index);
                hud.transform.Find("Storage/Panel/Plant").GetComponent<Button>().onClick.Invoke();
            }
            Mesh Frame(int index) => game.transform.GetChild(index).GetComponentInChildren<CropView>()
                .transform.Find("MutationFrame")?.GetComponent<MeshFilter>().sharedMesh;

            Plant(0, "fertility");
            Plant(1, "gold_rush", "fertility", "fertility");
            Assert.IsNull(Frame(9));
            Assert.Less(field.Progress(1, Time.realtimeSinceStartupAsDouble), 1);
            Assert.AreEqual(Frame(0).colors[1], Frame(1).colors[1]);
            Assert.AreNotEqual(Frame(1).colors[1], Frame(1).colors[^2]);
            var original = Frame(0).colors[1];
            File.WriteAllText(Path.Combine(directory, BalanceTables.Mutations),
                @"| Мутация | Доп. плоды | Вес | Шанс наследования | ID | Множитель продажи плода | Цвет грядки |
|---|---|---|---|---|---|---|
| Плодовитость | 1 | 1 | 100% | fertility | 1 | #11CCFF |
| Золотая лихорадка | 0 | 1 | 100% | gold_rush | 2 | Золотой |
| Бонус | 0 | 1 | 100% | bonus | 1 | Фиолетовый |");
            Assert.IsTrue(game.LoadBalance(directory));
            Assert.AreNotEqual(original, Frame(0).colors[1]);
            Plant(2, "gold_rush", "fertility", "bonus");
            for (int plot = 0; plot < 3; plot++)
            {
                var mesh = Frame(plot);
                var points = mesh.vertices;
                var colors = mesh.colors;
                var lengths = new System.Collections.Generic.Dictionary<Color, float>();
                Vector3 Middle(int i) => (points[i + 1] + points[i + 2]) / 2;
                for (int i = 0; i < points.Length - 4; i += 4)
                {
                    float length = Vector3.Distance(Middle(i), Middle(i + 4));
                    if (length == 0) continue;
                    Assert.AreEqual(colors[i + 1], colors[i + 5], "Each span must use a single color");
                    lengths.TryGetValue(colors[i + 1], out float sum);
                    lengths[colors[i + 1]] = sum + length;
                }
                Assert.AreEqual(plot + 1, lengths.Count);
                foreach (float length in lengths.Values)
                    Assert.AreEqual(6.7f / lengths.Count, length, .01f);
            }
        }

        [UnityTest]
        public IEnumerator BrushFiltersPlotsSupportsClicksAndDraggingAndCanBeBought()
        {
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            WriteTables(growth: 1, cabbageGrowth: 1);
            var game = SampleFarm();
            var field = game.State;
            var hud = Object.FindAnyObjectByType<FarmHud>();
            var carrot = field.PlantedAt(9).Crop;
            var cabbage = field.PlantedAt(6).Crop;
            Transform Ui(string path) => hud.transform.Find(path);
            void Press(string path) => Ui(path).GetComponent<Button>().onClick.Invoke();
            string Label(string path) => Ui(path).GetComponent<Text>().text;
            Vector2 Bed(int index) => Camera.main.WorldToScreenPoint(game.transform.GetChild(index).position);
            bool Marked(int index) => Ui($"Harvest{index}")?.gameObject.activeInHierarchy == true;
            bool Dimmed(int index)
            {
                var block = new MaterialPropertyBlock();
                game.transform.GetChild(index).GetComponentInChildren<CropView>()
                    .GetComponentInChildren<MeshRenderer>().GetPropertyBlock(block);
                return block.GetFloat("_Dim") == 1;
            }
            void Plant(int index, CropType crop, string mutation)
            {
                field.SeedStorage.Add(new Variety(crop, mutation), 1);
                hud.ChooseSeed(index);
                Press("Storage/Panel/Plant");
            }
            Plant(4, carrot, "fertility");
            Plant(10, carrot, "gold_rush");
            Plant(1, cabbage, "fertility");
            Plant(14, cabbage, "gold_rush");
            var mouse = InputSystem.AddDevice<Mouse>();
            var background = InputSystem.settings.backgroundBehavior;
            IEnumerator Stroke(Vector2 start, Vector2 end)
            {
                var down = new MouseState { position = start };
                var up = new MouseState { position = end };
                InputState.Change(mouse, down, InputUpdateType.Dynamic);
                InputState.Change(mouse, down.WithButton(MouseButton.Left), InputUpdateType.Dynamic);
                yield return null;
                Assert.IsTrue(mouse.leftButton.isPressed, "Virtual mouse did not receive the press");
                if (start != end)
                {
                    InputState.Change(mouse, up.WithButton(MouseButton.Left), InputUpdateType.Dynamic);
                    yield return null;
                }
                InputState.Change(mouse, up.WithButton(MouseButton.Left, false), InputUpdateType.Dynamic);
                yield return null;
                yield return null;
            }
            IEnumerator Click(Vector2 point) => Stroke(point, point);
            try
            {
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                Canvas.ForceUpdateCanvases();
                Assert.AreEqual("3", Label("Brush/Count"));
                yield return Click(Ui("Brush").position);
                Assert.IsTrue(hud.Crossing);
                Assert.IsFalse(Marked(9));
                Assert.IsTrue(Dimmed(9));
                yield return Click(Bed(9));
                Assert.AreEqual(-1, hud.FirstParent);
                Assert.AreEqual(0, field.Harvest);
                yield return new WaitForSecondsRealtime(1.1f);
                Assert.IsTrue(Marked(4) && Marked(10) && Marked(1) && Marked(14));
                Assert.IsFalse(Dimmed(4));
                yield return Click(Ui("Harvest4").position);
                Assert.AreEqual(4, hud.FirstParent);
                Assert.IsTrue(Marked(4) && Marked(10));
                Assert.IsFalse(Marked(1) || Marked(14));
                Assert.IsTrue(Dimmed(14));
                yield return Click(Bed(1));
                Assert.AreEqual(4, hud.FirstParent);
                yield return Click(Ui("Brush").position);
                Assert.IsFalse(hud.Crossing);
                Assert.IsTrue(Marked(9));
                Assert.IsFalse(Dimmed(14));
                Assert.AreEqual(3, field.Brushes);
                yield return Click(Ui("Brush").position);
                yield return Click(Bed(4));
                yield return Click(Bed(10));
                Assert.IsFalse(hud.Crossing);
                Assert.AreEqual("Скрещивание", Label("Storage/Panel/Title"));
                Assert.AreEqual("× 2", Label("Storage/Panel/" + Item(1) + "/Quantity"));
                StringAssert.Contains("Золотой плод", Label("Storage/Panel/" + Item(2) + "/Name"));
                StringAssert.Contains("Плодовитость, Золотая лихорадка", Label("Storage/Panel/" + Item(3) + "/Name"));
                Assert.AreEqual("× 2", Label("Storage/Panel/" + Item(3) + "/Quantity"));
                Assert.IsTrue(field.IsEmpty(4) && field.IsEmpty(10));
                Assert.IsNull(game.transform.GetChild(4).GetComponentInChildren<CropView>());
                Assert.IsNull(game.transform.GetChild(10).GetComponentInChildren<CropView>());
                Assert.IsFalse(Marked(4) || Marked(10));
                Assert.AreEqual("2", Label("Brush/Count"));
                Press("Storage/Panel/Plant");
                yield return null;
                yield return Click(Ui("Brush").position);
                yield return Stroke(Bed(1), Bed(14));
                Assert.IsTrue(field.IsEmpty(1) && field.IsEmpty(14));
                Assert.AreEqual(1, field.Brushes);
                Assert.AreEqual(6, field.Harvest);
                Assert.AreEqual(4, field.Seeds);
                Press("Storage/Panel/Plant");
                Press("Market/Shop");
                const string panel = "Market/Window/Panel/";
                Press(panel + "Sell");
                Press(panel + Item(4));
                Press(panel + "Details/Trade");
                Press(panel + Item(1));
                Press(panel + "Details/Trade");
                Assert.AreEqual(50, field.Coins);
                Press(panel + "Buy");
                Press(panel + Item(field.Crops.Count + 1));
                Assert.AreEqual("Кисточка", Label(panel + "Details/Name"));
                Assert.AreEqual("50", Label(panel + "Details/Price"));
                Press(panel + "Details/Trade");
                Assert.AreEqual(0, field.Coins);
                Assert.AreEqual("2", Label("Brush/Count"));
                Assert.IsFalse(Ui(panel + "Details/Trade").GetComponent<Button>().interactable);
            }
            finally
            {
                InputSystem.settings.backgroundBehavior = background;
                InputSystem.RemoveDevice(mouse);
            }
        }

        [UnityTest]
        public IEnumerator MouseCanHarvestPlantAndHarvestAgain()
        {
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            WriteTables(chance: 0);
            var game = SampleFarm();
            var camera = Camera.main;
            var field = game.State;
            Assert.AreEqual(16, field.Count);
            Assert.AreEqual(2, Object.FindObjectsByType<CropView>().Length);
            var cabbage = field.PlantedAt(6).Crop;
            Assert.AreEqual("Капуста", cabbage.Name);
            Assert.AreEqual(ProduceIcon.Cabbage, cabbage.Icon);
            Assert.AreEqual(1, field.Progress(6, 0));
            Vector2 Center(int index) => camera.WorldToScreenPoint(game.transform.GetChild(index).position);
            GameObject Marker(int plot) => GameObject.Find($"FarmHUD/Harvest{plot}");
            Vector2 MarkerCenter(int plot)
            {
                var marker = Marker(plot);
                Assert.IsNotNull(marker, $"Missing harvest marker on plot {plot}");
                Vector2 position = marker.transform.position;
                Assert.Greater(position.y, Center(plot).y);
                Assert.AreEqual(plot, game.Pick(position));
                return position;
            }
            for (int i=0;i<16;i++) Assert.AreEqual(i, game.Pick(Center(i)));
            MarkerCenter(6);
            MarkerCenter(9);
            Assert.IsNull(Marker(0));
            var mouse = InputSystem.AddDevice<Mouse>();
            const string panel = "FarmHUD/Storage/Panel";
            var window = GameObject.Find("FarmHUD").transform.Find("Storage/Panel");
            bool Visible(string child) => window.Find(child).gameObject.activeInHierarchy;
            var background = InputSystem.settings.backgroundBehavior;
            IEnumerator ClickAt(Vector2 position)
            {
                var state = new MouseState { position = position };
                // Batch-mode editors may discard queued mouse events without a focused Game view.
                InputState.Change(mouse, state, InputUpdateType.Dynamic);
                InputState.Change(mouse, state.WithButton(MouseButton.Left), InputUpdateType.Dynamic);
                Assert.IsTrue(mouse.leftButton.isPressed, "Virtual mouse did not receive the press");
                yield return null;
                InputState.Change(mouse, state.WithButton(MouseButton.Left,false), InputUpdateType.Dynamic);
                yield return null;
            }
            IEnumerator Click(int plot) => ClickAt(Center(plot));
            IEnumerator ButtonAt(string path)
            {
                Canvas.ForceUpdateCanvases();
                var button = GameObject.Find(path);
                Assert.IsNotNull(button, path);
                Assert.IsTrue(button.activeInHierarchy, path);
                var rect = (RectTransform)button.transform;
                Assert.Greater(rect.rect.width, 0);
                Assert.Greater(rect.rect.height, 0);
                yield return ClickAt(rect.TransformPoint(rect.rect.center));
            }
            string Label(string path) => GameObject.Find(panel + "/" + path).GetComponent<Text>().text;
            try
            {
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                yield return ButtonAt("FarmHUD/Seed");
                Assert.IsTrue(Visible("Empty"));
                Assert.IsFalse(Visible("Plant"));
                yield return Click(9);
                Assert.AreEqual(0,field.Harvest);
                yield return ButtonAt(panel + "/Close");
                Assert.IsFalse(window.gameObject.activeInHierarchy);
                yield return ClickAt(MarkerCenter(9));
                Assert.IsNull(Marker(9));
                Assert.AreEqual(1,field.Harvest);
                Assert.AreEqual(2,field.Seeds);
                Assert.AreEqual("2", GameObject.Find("FarmHUD/Seed/Count").GetComponent<Text>().text);
                Assert.AreEqual("Урожай собран", Label("Title"));
                Assert.AreEqual("× 1", Label(Item(1) + "/Quantity"));
                var first = field.SeedStorage.Slots[0];
                Assert.AreEqual($"× {first.Count}", Label(Item(2) + "/Quantity"));
                Assert.AreEqual(first.Count == 1, window.Find(Item(3)) != null && Visible(Item(3)));
                yield return ButtonAt(panel + "/Plant");
                yield return ButtonAt("FarmHUD/Crop");
                Assert.AreEqual("Хранилище плодов", Label("Title"));
                Assert.AreEqual("10", Label("Details/FruitStats/Price"));
                Assert.AreEqual("1", Label("Details/FruitStats/Quantity"));
                Assert.AreEqual("Морковка", Label(Item(1) + "/Name"));
                Assert.AreEqual("× 1", Label(Item(1) + "/Quantity"));
                Assert.IsFalse(Visible("Plant"));
                yield return ButtonAt(panel + "/Close");
                Assert.IsFalse(window.gameObject.activeInHierarchy, "Fruit storage should close before planting");
                Assert.IsFalse(Object.FindAnyObjectByType<FarmHud>().BlocksField(Center(0)), $"Plot 0 covered at {Screen.width} x {Screen.height}");
                yield return Click(0);
                Assert.AreEqual("Хранилище семян", Label("Title"));
                Assert.AreEqual($"× {first.Count}", Label(Item(1) + "/Quantity"));
                Assert.AreEqual("5 сек.", Label("Details/SeedStats/growth"));
                Assert.AreEqual("0%", Label("Details/SeedStats/chance"));
                Assert.AreEqual(first.Variety.Mutations.Count == 0 ? "Нет" : first.Variety.MutationNames, Label("Details/mutations"));
                Assert.AreEqual("2", Label("Details/SeedStats/seeds"));
                Assert.AreEqual(first.Variety.FruitYield.ToString(), Label("Details/SeedStats/fruits"));
                yield return ButtonAt(panel + "/Close");
                Assert.IsTrue(field.IsEmpty(0));
                Assert.AreEqual(2,field.Seeds);
                yield return Click(0);
                yield return ButtonAt(panel + "/" + Item(1));
                yield return ButtonAt(panel + "/Plant");
                Assert.IsFalse(window.gameObject.activeInHierarchy);
                Assert.IsFalse(field.IsEmpty(0));
                Assert.AreSame(first.Variety, field.PlantedAt(0));
                Assert.AreEqual(1,field.Seeds);
                Assert.IsNull(Marker(0));
                yield return Click(0);
                Assert.AreEqual(1,field.Harvest);
                int carrotYield = field.PlantedAt(0).FruitYield;
                yield return new WaitForSecondsRealtime(5.1f);
                MarkerCenter(0);
                Assert.AreEqual(5, game.Pick(Center(5)));
                yield return Click(0);
                Assert.IsNull(Marker(0));
                Assert.AreEqual(1 + carrotYield,field.Harvest);
                Assert.AreEqual(3,field.Seeds);
                Assert.IsTrue(field.IsEmpty(0));
                Assert.AreEqual($"× {carrotYield}", Label(Item(1) + "/Quantity"));
                yield return ButtonAt(panel + "/Close");

                int cabbageSeedIndex = field.SeedStorage.Slots.Count;
                Assert.AreEqual(1, field.FruitStorage.Slots.Count);
                yield return Click(6);
                yield return ButtonAt(panel + "/Plant");
                Assert.AreEqual(2, field.FruitStorage.Slots.Count);
                Assert.AreSame(cabbage, field.FruitStorage.Slots[1].Variety.Crop);
                Assert.AreEqual(1, field.FruitStorage.Slots[1].Count);
                var cabbageSeed = field.SeedStorage.Slots[cabbageSeedIndex];
                int cabbageSeedCount = cabbageSeed.Count;
                Assert.AreSame(cabbage, cabbageSeed.Variety.Crop);
                yield return ButtonAt("FarmHUD/Crop");
                Assert.AreEqual("Морковка", Label(Item(1) + "/Name"));
                Assert.AreEqual($"× {1 + carrotYield}", Label(Item(1) + "/Quantity"));
                Assert.AreEqual("Капуста", Label(Item(2) + "/Name"));
                yield return ButtonAt(panel + "/" + Item(2));
                Assert.AreEqual("Капуста", Label("Details/Name"));
                Assert.AreEqual("20", Label("Details/FruitStats/Price"));
                yield return ButtonAt(panel + "/Close");
                yield return Click(9);
                yield return ButtonAt(panel + "/" + Item(cabbageSeedIndex + 1));
                Assert.AreEqual("10 сек.", Label("Details/SeedStats/growth"));
                Assert.AreEqual("0%", Label("Details/SeedStats/chance"));
                yield return ButtonAt(panel + "/Plant");
                Assert.AreSame(cabbage, field.PlantedAt(9).Crop);
                Assert.AreEqual(4, field.Seeds);
                Assert.AreSame(cabbageSeed.Variety, field.PlantedAt(9));
                Assert.AreEqual(cabbageSeedCount - 1, cabbageSeed.Count);
                var plant = game.transform.GetChild(9).GetComponentInChildren<CropView>();
                Assert.AreEqual("CabbageHead", plant.GetComponentInChildren<MeshFilter>().sharedMesh.name);
                Assert.IsNull(Marker(9));
                yield return Click(9);
                Assert.AreEqual(2 + carrotYield, field.Harvest);
                int cabbageYield = field.PlantedAt(9).FruitYield;
                yield return new WaitForSecondsRealtime(10.1f);
                yield return ClickAt(MarkerCenter(9));
                Assert.IsNull(Marker(9));
                Assert.IsTrue(field.IsEmpty(9));
                Assert.AreEqual(2 + carrotYield + cabbageYield, field.Harvest);
                Assert.AreEqual(2, field.FruitStorage.Slots.Count);
                Assert.AreEqual(1 + cabbageYield, field.FruitStorage.Slots[1].Count);
                Assert.AreEqual(6, field.Seeds);
                Assert.AreEqual($"× {cabbageYield}", Label(Item(1) + "/Quantity"));
                yield return ButtonAt(panel + "/Close");

                const string shop = "FarmHUD/Market/Window/Panel";
                string Coins() => GameObject.Find("FarmHUD/Market/Gold/Count").GetComponent<Text>().text;
                Assert.AreEqual("0", Coins());
                yield return ButtonAt("FarmHUD/Market/Shop");
                yield return Click(0);
                Assert.IsFalse(window.gameObject.activeInHierarchy);
                yield return ButtonAt(shop + "/" + Item(2));
                yield return ButtonAt(shop + "/Details/Trade");
                yield return ButtonAt(shop + "/Details/Trade");
                Assert.AreEqual("40", Coins());
                yield return ButtonAt(shop + "/Buy");
                yield return ButtonAt(shop + "/Details/Trade");
                Assert.AreEqual("40", Coins());
                Assert.AreEqual(6, field.Seeds);
                yield return ButtonAt(shop + "/Sell");
                yield return ButtonAt(shop + "/Details/Trade");
                Assert.AreEqual("50", Coins());
                Assert.AreEqual(1, field.Harvest);
                yield return ButtonAt(shop + "/Buy");
                yield return ButtonAt(shop + "/Details/Trade");
                Assert.AreEqual("0", Coins());
                Assert.AreEqual(7, field.Seeds);
                yield return ButtonAt(shop + "/Close");
                Assert.IsFalse(Object.FindAnyObjectByType<FarmHud>().BlocksField(Center(0)));
            }
            finally
            {
                InputSystem.settings.backgroundBehavior = background;
                InputSystem.RemoveDevice(mouse);
            }
        }
    }
}
