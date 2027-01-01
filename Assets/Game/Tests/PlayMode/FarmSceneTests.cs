using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Farm.Tests
{
    public class FarmSceneTests : IsolatedFarmTests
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
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(directory, BalanceTables.Abilities)));
            string vault = BalanceTables.DirectoryFor(Application.dataPath, true);
            File.Copy(Path.Combine(vault, BalanceTables.ComposterFile), Path.Combine(directory, BalanceTables.ComposterFile));
            File.Copy(Path.Combine(vault, BalanceTables.HumusFile), Path.Combine(directory, BalanceTables.HumusFile));
            File.Copy(Path.Combine(vault, BalanceTables.Leagues), Path.Combine(directory, BalanceTables.Leagues));
            WriteTables();
        }

        void WriteTables(int growth = 5, int chance = 25, int bonus = 1, int seedPrice = 50, int cabbageGrowth = 10,
            bool lockSeeds = false)
        {
            File.WriteAllText(Path.Combine(directory, BalanceTables.Levels),
                "| Уровень | Опыт с прошлого уровня | Грядок |\n|---|---|---|\n| 1 | 0 | 4 |\n| 2 | 20 | 9 |\n| 3 | 36 | 16 |" +
                "\n| 4 | 56 | 16 |\n| 5 | 80 | 16 |\n| 6 | 108 | 16 |\n| 7 | 140 | 16 |\n| 8 | 176 | 16 |\n| 9 | 216 | 16 |\n" +
                string.Join("\n", Enumerable.Range(10, 8).Select(level => $"| {level} | {level * 30} | 16 |")));
            int Unlock(string id) => !lockSeeds ? 1 : id == "pea" ? 2 : 3;
            File.WriteAllText(Path.Combine(directory, BalanceTables.Abilities),
                $@"| ID | Действие | Сила | Шанс ответа |
|---|---|---|---|
| carrot | Броня | {bonus} | 0% |
| cabbage | Удар | 0 | 0% |
" + string.Join("\n", System.Array.ConvertAll(additionalCrops, crop => $"| {crop.id} | Удар | 0 | 0% |")) +
                @"

| ID | Урон за очко | Интервал, с | Число срабатываний |
|---|---|---|---|
| burn | 1 | 1 | 3 |
| poison | 1 | 2 | 4 |");
            File.WriteAllText(Path.Combine(directory, BalanceTables.Plants),
                $@"| Растение | Время роста, с | Плодов за сбор | Семян за сбор | Шанс мутации | ID | Стоимость продажи плода | Стоимость покупки семян | Урон атаки | Скорость атаки, с/атака | Время роста в бою, раунды | Уровень для открытия | опыт при взращивании | Цена покупки в бою | Цена продажи в бою | Вес ежедневной награды | Вес семени в компостере | Вес плода в компостере | Пул боевого магазина |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| [[Морковка]] | {growth} | 1 | 2 | {chance}% | carrot | 10 | {seedPrice} | 1 | 5 | 0 | 1 | 10 | 7 | 5 | 3 | 2 | 2 | 9 |
| [[Капуста]] | {cabbageGrowth} | 1 | 2 | {chance}% | cabbage | 20 | 100 | 3 | 10 | 2 | {Unlock("cabbage")} | 14 | 11 | 0 | 1 | 4 | 4 | 4 |
" + string.Join("\n", System.Array.ConvertAll(additionalCrops, crop =>
                    $"| [[{crop.name}]] | 5 | 1 | 2 | 25% | {crop.id} | 10 | 50 | 7 | 2 | 0 | {Unlock(crop.id)} | 12 | 3 | 2 | 1 | 2 | 2 | 5 |")));
            File.WriteAllText(Path.Combine(directory, BalanceTables.Rewards),
                "| День | Награда | 4 грядки | 9 грядок | 16 грядок |\n|---|---|---|---|---|\n" +
                string.Join("\n", Enumerable.Range(1, 7).Select(day => $"| {day} | Семена | 2 | 3 | 4 |")));
            File.WriteAllText(Path.Combine(directory, BalanceTables.Mutations),
                $@"| Мутация | ID | Сила | Вес | Шанс наследования | Цвет грядки | Удобрений за раунд |
|---|---|---|---|---|---|---|
| [[Плодовитость]] | fertility | {bonus} | 100 | 100% | Фиолетовый | 0 |
| [[Золотая лихорадка]] | gold_rush | 2 | 1 | 100% | Золотой | 3 |
| Распространитель | spreader | {bonus} | 1 | 100% | Голубой | 0 |
| Ядовитость | toxicity | 1 | 1 | 100% | Зелёный | 0 |
| Вампир | vampire | 25% | 1 | 100% | Красный | 0 |
| Хищник | predator | 3 | 1 | 100% | Оранжевый | 0 |
| Сверхэкспрессия | overexpression | 25% | 1 | 100% | Розовый | 0 |");
        }

        [TearDown]
        public void Clean()
        {
            File.Delete(Path.Combine(directory, BalanceTables.Plants));
            File.Delete(Path.Combine(directory, BalanceTables.Rewards));
            File.Delete(Path.Combine(directory, BalanceTables.Leagues));
            File.Delete(Path.Combine(directory, BalanceTables.Levels));
            File.Delete(Path.Combine(directory, BalanceTables.Mutations));
            File.Delete(Path.Combine(directory, BalanceTables.Abilities));
            File.Delete(Path.Combine(directory, BalanceTables.ComposterFile));
            File.Delete(Path.Combine(directory, BalanceTables.HumusFile));
            Directory.Delete(Path.GetDirectoryName(Path.Combine(directory, BalanceTables.Abilities)));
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
        public IEnumerator LastRandomSeedDisablesRefreshOnlyOnRandomTab()
        {
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            WriteTables(lockSeeds: true);
            string file = Path.Combine(directory, BalanceTables.Plants);
            File.WriteAllText(file, File.ReadAllText(file).Replace("2 | 2 | 9 |", "2 | 2 | 1 |"));
            var field = SampleFarm().State;
            field.BattleStorage.Add(new Variety(field.PlantedAt(4).Crop), 2);
            const string root = "FarmHUD/Battle/Stage/";
            const string shop = root + "Planning/Shop/";
            Button ButtonAt(string path) => GameObject.Find(path).GetComponent<Button>();
            void Press(string path) => ButtonAt(path).onClick.Invoke();
            Press("FarmHUD/Tournament");
            Press(root + "Packing/Seed0/Plus");
            Press(root + "Packing/Enter");
            Press(root + "Arena/Player/Bed0");
            Press(root + "Planning/Fight");
            var run = field.CurrentTournament;
            float speed = Time.timeScale;
            try
            {
                Time.timeScale = 30;
                yield return new WaitUntil(() => run.Phase == BattlePhase.Result);
            }
            finally { Time.timeScale = speed; }
            Press(root + "Modal/Dialog/Continue");
            yield return null;
            Assert.IsNull(GameObject.Find(shop + "Buy1"));
            Assert.IsTrue(ButtonAt(shop + "Reroll").interactable);
            Press(shop + "Buy0");
            yield return null;
            Assert.IsFalse(ButtonAt(shop + "Reroll").interactable);
            Assert.IsFalse(ButtonAt(shop + "Freeze").interactable);
            Assert.IsTrue(GameObject.Find(shop.TrimEnd('/')).GetComponentsInChildren<Text>()
                .Any(t => t.text.Contains("раскуплены") && t.preferredHeight <= t.rectTransform.rect.height));
            Press(shop + "Personal");
            yield return null;
            Assert.IsTrue(ButtonAt(shop + "Reroll").interactable);
            Assert.IsNotNull(GameObject.Find(shop + "Buy0"));
        }

        [UnityTest]
        public IEnumerator StartingCarrotsUnlockPeasInShop()
        {
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            WriteTables(chance: 0, lockSeeds: true);
            var field = SampleFarm().State;
            var hud = Object.FindAnyObjectByType<FarmHud>();
            var shop = hud.transform.Find("Market/Window/Panel");
            var trade = shop.Find("Details/Trade").GetComponent<Button>();
            void Press(string path) => shop.Find(path).GetComponent<Button>().onClick.Invoke();
            string Label(string path) => hud.transform.Find(path).GetComponent<Text>().text;
            var mouse = InputSystem.AddDevice<Mouse>();
            var background = InputSystem.settings.backgroundBehavior;
            IEnumerator Harvest(int plot)
            {
                Assert.AreEqual(ProduceIcon.Carrot, field.PlantedAt(plot).Crop.Icon);
                var input = new MouseState { position = hud.transform.Find($"Harvest{plot}").position };
                InputState.Change(mouse, input, InputUpdateType.Dynamic);
                InputState.Change(mouse, input.WithButton(MouseButton.Left), InputUpdateType.Dynamic);
                yield return null;
                InputState.Change(mouse, input.WithButton(MouseButton.Left, false), InputUpdateType.Dynamic);
                yield return null;
                Assert.IsTrue(field.IsEmpty(plot));
                Assert.IsTrue(hud.transform.Find("Storage/Panel/Experience").gameObject.activeInHierarchy);
                StringAssert.Contains("+10 опыта", Label("Storage/Panel/Experience"));
            }
            try
            {
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                Assert.AreEqual(1, field.Level);
                yield return Harvest(4);
                StringAssert.Contains("10/20", Label("Level/Label"));
                hud.CloseStorage();
                field.FruitStorage.Add(new Variety(field.PlantedAt(1).Crop), 4);
                for (int i = 0; i < 5; i++) Assert.IsTrue(field.TrySellFruit(field.FruitStorage.Slots[0]));
                hud.transform.Find("Market/Shop").GetComponent<Button>().onClick.Invoke();
                Press(Item(2));
                Assert.AreEqual("Горох", shop.Find("Details/Name").GetComponent<Text>().text);
                Assert.AreEqual("Ур. 2", shop.Find(Item(2) + "/Quantity").GetComponent<Text>().text);
                Assert.IsFalse(trade.interactable);
                Press("Details/Trade");
                Assert.AreEqual(50, field.Coins);
                Press("Close");
                yield return Harvest(1);
                Assert.AreEqual(2, field.Level);
                StringAssert.Contains("Горох", Label("Storage/Panel/Experience"));
                StringAssert.Contains("0/36", Label("Level/Label"));
                hud.CloseStorage();
                hud.transform.Find("Market/Shop").GetComponent<Button>().onClick.Invoke();
                Press(Item(2));
                Assert.IsTrue(trade.interactable);
                Press("Details/Trade");
                Assert.AreEqual(0, field.Coins);
                Assert.AreEqual(ProduceIcon.Pea, field.SeedStorage.Slots.Last().Variety.Crop.Icon);
            }
            finally
            {
                InputSystem.settings.backgroundBehavior = background;
                InputSystem.RemoveDevice(mouse);
            }
        }

        [UnityTest]
        public IEnumerator GoldenIconsStayGoldDuringAttacksAndIncomeMatchesShop()
        {
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            string path = Path.Combine(directory, BalanceTables.Mutations);
            File.WriteAllText(path, File.ReadAllText(path).Replace("Золотой | 3", "Золотой | 1"));
            var field = SampleFarm().State;
            var window = Object.FindAnyObjectByType<TournamentWindow>();
            CropType Crop(ProduceIcon icon) => field.Crops.Single(c => c.Icon == icon);
            foreach (var icon in new[] { ProduceIcon.Radish, ProduceIcon.Carrot, ProduceIcon.Cabbage })
                field.BattleStorage.Add(new Variety(Crop(icon), "gold_rush"), 1);
            field.BattleStorage.Add(new Variety(Crop(ProduceIcon.Radish)), 1);
            const string root = "FarmHUD/Battle/Stage/";
            const string bed = "Arena/Player/Bed";
            void Press(string button) => GameObject.Find(root + button).GetComponent<Button>().onClick.Invoke();
            Rect Pose(string image) => GameObject.Find(root + image).GetComponent<RawImage>().uvRect;
            var gold = CropArt.Frame(CropArt.Gold);
            GameObject.Find("FarmHUD/Tournament").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(gold, Pose("Packing/Seed0/Radish"));
            Assert.AreEqual(CropArt.Frame(0), Pose("Packing/Seed3/Radish"));
            for (int i = 0; i < 4; i++) Press($"Packing/Seed{i}/Plus");
            Press("Packing/Enter");
            Assert.AreEqual(gold, Pose("Planning/Details/Radish"));
            Assert.AreEqual(gold, Pose("Planning/Bag/Scroll/Viewport/Content/Slot0/Radish"));
            foreach (int i in new[] { 4, 5, 6, 7 }) Press(bed + i);
            Assert.IsTrue(GameObject.Find(root + bed + "5/Carrot").GetComponent<GardenGraphic>().golden);
            Assert.IsTrue(GameObject.Find(root + bed + "6/Cabbage").GetComponent<GardenGraphic>().golden);
            Assert.AreEqual(gold, Pose(bed + "4/Radish"));
            Press("Planning/Fight");
            window.Run.AdvanceTo(1700);
            yield return null;
            Assert.AreEqual(gold, Pose(bed + "4/Radish"));
            Assert.AreNotEqual(gold, Pose(bed + "7/Radish"));
            window.Run.Fight.AdvanceTo(32000);
            yield return null;
            Assert.IsTrue(window.Run.CanAdvance);
            Assert.AreEqual(2, window.Run.GoldIncome);
            Assert.IsTrue(GameObject.Find(root + "Modal/Dialog").GetComponentsInChildren<Text>()
                .Any(label => label.text.Contains("Удобрения +12") && label.text.Contains("за золото +2")));
            Press("Modal/Dialog/Continue");
            Assert.AreEqual(12, window.Run.Funds);
            Assert.AreEqual(gold, Pose(bed + "4/Radish"));
            Assert.IsTrue(window.Run.Player[5].Variety.IsGolden);
        }

        [UnityTest]
        public IEnumerator TournamentShowsLivePlantEffects()
        {
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            string path = Path.Combine(directory, BalanceTables.Abilities);
            File.WriteAllText(path, File.ReadAllText(path)
                .Replace("pumpkin | Удар | 0", "pumpkin | Броня | 12")
                .Replace("radish | Удар | 0", "radish | Поджог | 2")
                .Replace("tomato | Удар | 0", "tomato | Блокировка | 1,5")
                .Replace("strawberry | Удар | 0", "strawberry | Ускорение крестом | 25%"));
            var field = SampleFarm().State;
            var window = Object.FindAnyObjectByType<TournamentWindow>();
            var radish = new Variety(field.Crops.Single(c => c.Icon == ProduceIcon.Radish),
                "toxicity", "vampire", "predator", "overexpression");
            field.BattleStorage.Add(radish, 1);
            foreach (var icon in new[] { ProduceIcon.Strawberry, ProduceIcon.Pumpkin, ProduceIcon.Tomato })
                field.BattleStorage.Add(new Variety(field.Crops.Single(c => c.Icon == icon)), 1);
            const string root = "FarmHUD/Battle/Stage/";
            void Press(string button) => GameObject.Find(button).GetComponent<Button>().onClick.Invoke();
            Press("FarmHUD/Tournament");
            Assert.IsTrue(GameObject.Find(root + "Packing/Seed0").GetComponentsInChildren<Text>()
                .Any(label => label.text.Contains("Урон 13") && label.text.Contains("лечение 25%")));
            for (int i = 0; i < 4; i++) Press(root + $"Packing/Seed{i}/Plus");
            Press(root + "Packing/Enter");
            Assert.IsTrue(GameObject.Find(root + "Planning/Details").GetComponentsInChildren<Text>()
                .Any(label => label.text.Contains("яд +1")));
            foreach (int i in new[] { 5, 6, 7, 11 }) Press(root + "Arena/Player/Bed" + i);
            Assert.AreSame(radish, window.Run.Player[5].Variety);
            Press(root + "Planning/Fight");
            // After the accelerated plants act, before the opponent's first two-second volley.
            window.Run.AdvanceTo(1700);
            yield return null;
            var duel = window.Run.Fight;
            Assert.AreEqual(12, duel.Player.Armor);
            Assert.AreEqual(13, duel.Player[5].Stats.Damage);
            Assert.AreEqual(3, duel.Enemy.Burn.Points);
            Assert.AreEqual(1, duel.Enemy.Poison.Points);
            Assert.AreEqual("+25%", GameObject.Find(root + "Arena/Player/Bed5/Status/Label").GetComponent<Text>().text);
            Assert.IsTrue(GameObject.Find(root + "Arena/Enemy").GetComponentsInChildren<Text>()
                .Any(label => label.text.StartsWith("Блок")));
            Assert.IsTrue(GameObject.Find(root + "Fighting/Effects1").GetComponentsInChildren<Text>()
                .Any(label => label.text == "Поджог\n3"));
            Assert.IsTrue(GameObject.Find(root + "Fighting/Effects1").GetComponentsInChildren<Text>()
                .Any(label => label.text == "Яд\n1"));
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
            field.RestoreProgress(field.Coins, field.Brushes, field.Clocks, 56);
            var models = new System.Collections.Generic.HashSet<Mesh>();
            int plot = 0;
            for (int index = 0; index < additionalCrops.Length; index++)
            {
                var expected = additionalCrops[index];
                var carrot = field.PlantedAt(4).Crop;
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
        public IEnumerator StorageOrdersByUnlockLevelAndMutationsAndKeepsSelectionOnReload()
        {
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            WriteTables(cabbageGrowth: 5400, lockSeeds: true);
            var game = SampleFarm();
            var field = game.State;
            var hud = Object.FindAnyObjectByType<FarmHud>();
            var storage = hud.transform.Find("Storage").GetComponent<StorageWindow>();
            var panel = storage.transform.Find("Panel");
            string Label(string path) => panel.Find(path).GetComponent<Text>().text;
            void Press(string path) => panel.Find(path).GetComponent<Button>().onClick.Invoke();
            var cabbage = field.Crops.Single(c => c.Icon == ProduceIcon.Cabbage);
            var pea = new Variety(field.Crops.Single(c => c.Icon == ProduceIcon.Pea));
            var plain = new Variety(cabbage);
            var gold = new Variety(cabbage, "gold_rush");
            var doubleMutation = new Variety(cabbage, "gold_rush", "fertility");
            foreach (var variety in new[] { plain, gold, pea, doubleMutation })
                field.SeedStorage.Add(variety, 1);
            hud.ChooseSeed(0);
            Assert.AreEqual("Горох", Label("Details/Name"));
            Assert.AreEqual("Капуста\nПлодовитость, Золотая лихорадка", Label(Item(2) + "/Name"));
            Assert.AreEqual("Капуста\nЗолотая лихорадка", Label(Item(3) + "/Name"));
            Assert.AreEqual("Капуста", Label(Item(4) + "/Name"));
            Press(Item(2));
            Assert.AreEqual("1 ч 30 мин", Label("Details/SeedStats/growth"));

            WriteTables(cabbageGrowth: 3600);
            Assert.IsTrue(game.LoadBalance(directory));
            Assert.AreEqual("Горох", Label(Item(4) + "/Name"));
            Assert.AreEqual("1 ч 0 мин", Label("Details/SeedStats/growth"));
            Press("Plant");
            Assert.AreSame(doubleMutation, field.PlantedAt(0));

            WriteTables(lockSeeds: true);
            Assert.IsTrue(game.LoadBalance(directory));
            foreach (var variety in new[] { plain, gold, pea })
                field.FruitStorage.Add(variety, 1);
            storage.Show(field.FruitStorage, false);
            Assert.AreEqual("Горох", Label(Item(1) + "/Name"));
            Assert.AreEqual("Капуста\nЗолотой плод", Label(Item(2) + "/Name"));
            Assert.AreEqual("Капуста", Label(Item(3) + "/Name"));
            Press(Item(2));
            Assert.AreEqual(gold.SalePrice.ToString(), Label("Details/FruitStats/Price"));
        }

        [UnityTest]
        public IEnumerator ShopAndPlotShowGrowthInHoursAndRoundedUpMinutes()
        {
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            WriteTables(growth: 5400);
            var field = SampleFarm().State;
            var hud = Object.FindAnyObjectByType<FarmHud>();
            string Label(string path) => hud.transform.Find(path).GetComponent<Text>().text;
            hud.transform.Find("Market/Shop").GetComponent<Button>().onClick.Invoke();
            StringAssert.Contains("Рост 1 ч 30 мин", Label("Market/Window/Panel/Details/Description"));
            hud.CloseStorage();
            field.SeedStorage.Add(new Variety(field.PlantedAt(4).Crop), 1);
            hud.ChooseSeed(0);
            Assert.AreEqual("1 ч 30 мин", Label("Storage/Panel/Details/SeedStats/growth"));
            hud.transform.Find("Storage/Panel/Plant").GetComponent<Button>().onClick.Invoke();
            double start = Time.realtimeSinceStartupAsDouble;
            string Hint(double elapsed)
            {
                hud.Guide(field, 0, start + elapsed);
                return Label("Hint/Label");
            }
            Assert.AreEqual("До созревания 1 ч 30 мин", Hint(0));
            Assert.AreEqual("До созревания 15 мин", Hint(4500));
            Assert.AreEqual("До созревания 1 мин", Hint(5399));
            Assert.AreEqual("Нажмите, чтобы собрать урожай", Hint(5400));
        }

        [UnityTest]
        public IEnumerator StorageRingsFollowMutationsAndClearOnReusedIcons()
        {
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            var field = SampleFarm().State;
            var hud = Object.FindAnyObjectByType<FarmHud>();
            var storage = hud.transform.Find("Storage").GetComponent<StorageWindow>();
            var panel = storage.transform.Find("Panel");
            var crop = field.Crops.Single(c => c.Icon == ProduceIcon.Carrot);
            var radish = field.Crops.Single(c => c.Name == "Редис");
            var mutant = new Variety(crop, "fertility", "spreader", "vampire");
            field.SeedStorage.Add(mutant, 3);
            field.SeedStorage.Add(new Variety(crop), 4);
            field.SeedStorage.Add(new Variety(radish, "gold_rush"), 2);
            hud.Refresh();
            storage.Show(field.SeedStorage, true);
            yield return null;
            bool HasColor(string path, string id)
            {
                var colors = panel.Find(path).GetComponent<CanvasRenderer>().GetMesh().colors32;
                return colors.Contains(crop.MutationPool.Find(id).BedColor);
            }
            foreach (string id in mutant.Mutations)
            {
                Assert.IsTrue(HasColor(Item(1)+"/Fruit", id));
                Assert.IsTrue(HasColor("Details/Icon", id));
                Assert.IsFalse(HasColor(Item(2)+"/Fruit", id));
            }
            Assert.IsTrue(HasColor(Item(3)+"/Fruit", "gold_rush"));
            panel.Find(Item(2)).GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.IsFalse(HasColor("Details/Icon", "fertility"));
            field.FruitStorage.Add(new Variety(radish, "gold_rush"), 1);
            storage.Show(field.FruitStorage, false);
            yield return null;
            Assert.IsFalse(HasColor(Item(1)+"/Fruit", "spreader"));
            Assert.IsTrue(HasColor(Item(1)+"/Fruit", "gold_rush"));
            Assert.IsTrue(HasColor("Details/Icon", "gold_rush"));
        }

        [UnityTest]
        public IEnumerator GroupSaleTracksQuantitiesAndResetsBetweenTrades()
        {
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            var field = SampleFarm().State;
            var market = Object.FindAnyObjectByType<FarmHud>().transform.Find("Market");
            var panel = market.Find("Window/Panel");
            void Press(string path) => panel.Find(path).GetComponent<Button>().onClick.Invoke();
            string Label(string path) => panel.Find(path).GetComponent<Text>().text;
            var crop = field.PlantedAt(4).Crop;
            field.FruitStorage.Add(new Variety(crop), 5);
            field.FruitStorage.Add(new Variety(crop, "gold_rush"), 3);
            field.FruitStorage.Add(new Variety(field.Crops.Single(c => c.Icon == ProduceIcon.Cabbage)), 4);
            Object.FindAnyObjectByType<FarmHud>().Refresh();
            market.Find("Shop").GetComponent<Button>().onClick.Invoke();
            Press("Details/Group");
            var trade = panel.Find("Details/Trade").GetComponent<Button>();
            Assert.IsFalse(trade.interactable);
            Press("Details/SelectAll");
            Assert.AreEqual("190", Label("Details/Price"));
            Press("Details/Clear");
            Assert.IsFalse(trade.interactable);
            Press(Item(1)+"/Plus");
            Press(Item(1)+"/Plus");
            Press(Item(2)+"/All");
            Press(Item(2)+"/Minus");
            Press(Item(3)+"/All");
            Assert.AreEqual("2/5", Label(Item(1)+"/Quantity"));
            Assert.AreEqual("2/3", Label(Item(2)+"/Quantity"));
            Assert.AreEqual("140", Label("Details/Price"));
            Assert.IsTrue(trade.interactable);
            Press("Details/Trade");
            Assert.AreEqual(140, field.Coins);
            Assert.AreEqual(4, field.Harvest);
            Assert.AreEqual(3, field.FruitStorage.Slots[0].Count);
            Assert.AreEqual(1, field.FruitStorage.Slots[1].Count);
            Assert.IsFalse(trade.interactable);
            Press("Details/SelectAll");
            Press("Buy");
            Assert.IsFalse(panel.Find(Item(1)+"/Plus").gameObject.activeInHierarchy);
            Press("Sell");
            Press("Details/Group");
            Assert.AreEqual("0", Label("Details/Price"));
            Press("Details/SelectAll");
            Press("Details/Trade");
            Assert.AreEqual(190, field.Coins);
            Assert.AreEqual(0, field.Harvest);
            Assert.IsTrue(panel.Find("Empty").gameObject.activeInHierarchy);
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
            var crop = field.PlantedAt(4).Crop;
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
            var crop = field.PlantedAt(4).Crop;
            field.SeedStorage.Add(new Variety(crop, "fertility", "spreader"), 3);
            field.FruitStorage.Add(new Variety(crop, "gold_rush"), 1);
            var gold = field.FruitStorage.Slots[0];
            Assert.AreEqual(20, gold.Variety.SalePrice);
            Assert.AreEqual(3, gold.Variety.FertilizerPerRound);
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
                string plants = Path.Combine(directory, BalanceTables.Plants);
                File.WriteAllText(plants, File.ReadAllText(plants).Replace("10 | 7 | 5 |", "10 | 8 | 6 |")
                    .Replace("2 | 2 | 9 |", "2 | 2 | 0 |"));
                string mutations = Path.Combine(directory, BalanceTables.Mutations);
                File.WriteAllText(mutations, File.ReadAllText(mutations).Replace("gold_rush | 2", "gold_rush | 5")
                    .Replace("Золотой | 3", "Золотой | 7"));
                yield return PressF5();
                Assert.AreEqual("Баланс обновлён", Label("Hint/Label"));
                Assert.AreEqual(8, crop.BattleBuyPrice);
                Assert.AreEqual(6, crop.BattleSellPrice);
                Assert.Zero(crop.BattlePool);
                Assert.AreEqual(50, gold.Variety.SalePrice);
                Assert.AreEqual(7, gold.Variety.FertilizerPerRound);
                Assert.AreEqual(4, crop.Battle.Ability.Power);
                Assert.AreEqual("1 мин", Label("Storage/Panel/Details/SeedStats/growth"));
                Assert.AreEqual("75%", Label("Storage/Panel/Details/SeedStats/chance"));
                Assert.AreEqual("5", Label("Storage/Panel/Details/SeedStats/fruits"));
                Assert.AreEqual("6", Label("Storage/Panel/Details/SeedStats/seeds"));
                Assert.AreEqual(1, field.Progress(4, 0));
                File.WriteAllText(mutations, File.ReadAllText(mutations).Replace("spreader | 4", "spreader | -1")
                    .Replace("gold_rush | 5", "gold_rush | 3").Replace("fertility | 4", "fertility | 2"));
                yield return PressF5();
                StringAssert.Contains("Новые мутации.md", Label("Hint/Label"));
                Assert.AreEqual("6", Label("Storage/Panel/Details/SeedStats/seeds"));
                Assert.AreEqual("5", Label("Storage/Panel/Details/SeedStats/fruits"));
                Assert.IsTrue(field.TrySellFruit(gold));
                Assert.AreEqual(50, field.Coins);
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
                Assert.AreEqual(5, field.PlantedAt(0).SeedYield);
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
            foreach (var icon in new[] { ProduceIcon.Carrot, ProduceIcon.Cabbage })
            {
                yield return SceneManager.LoadSceneAsync("Farm");
                yield return null;
                var field = SampleFarm().State;
                var hud = Object.FindAnyObjectByType<FarmHud>();
                var window = hud.transform.Find("Storage/Panel");
                void Press(string path) => window.Find(path).GetComponent<Button>().onClick.Invoke();
                string Label(string path) => window.Find(path).GetComponent<Text>().text;

                var crop = field.Crops.Single(c => c.Icon == icon);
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
                Assert.AreEqual("Плодовитость", Label("Details/mutations"));
                Press(Item(2));
                Assert.AreEqual("1", Label("Details/SeedStats/fruits"));
                Press(Item(1));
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
            var type = field.PlantedAt(4).Crop;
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
            field.RestoreProgress(field.Coins, field.Brushes, field.Clocks, 56);
            var carrot = field.PlantedAt(4).Crop;
            void Plant(int index, params string[] mutations)
            {
                field.SeedStorage.Add(new Variety(carrot, mutations), 1);
                hud.ChooseSeed(index);
                hud.transform.Find("Storage/Panel/Plant").GetComponent<Button>().onClick.Invoke();
            }
            Mesh Frame(int index) => game.transform.GetChild(index).GetComponentInChildren<CropView>()
                .transform.Find("MutationFrame")?.GetComponent<MeshFilter>().sharedMesh;

            Plant(0, "fertility");
            Plant(5, "gold_rush", "fertility", "fertility");
            Assert.IsNull(Frame(4));
            Assert.Less(field.Progress(5, Time.realtimeSinceStartupAsDouble), 1);
            Assert.AreEqual(Frame(0).colors[1], Frame(5).colors[1]);
            Assert.AreNotEqual(Frame(5).colors[1], Frame(5).colors[^2]);
            var original = Frame(0).colors[1];
            string mutations = Path.Combine(directory, BalanceTables.Mutations);
            File.WriteAllText(mutations, File.ReadAllText(mutations).Replace("Фиолетовый", "#11CCFF"));
            Assert.IsTrue(game.LoadBalance(directory));
            Assert.AreNotEqual(original, Frame(0).colors[1]);
            Plant(2, "gold_rush", "fertility", "spreader");
            for (int plot = 0; plot < 3; plot++)
            {
                var mesh = Frame(plot == 1 ? 5 : plot);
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
        public IEnumerator ClockShortcutAdvancesGrowthInTenMinuteStepsWithoutHarvesting()
        {
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            WriteTables(growth: 900);
            var game = SampleFarm();
            var field = game.State;
            field.RestoreProgress(field.Coins, field.Brushes, 0, field.Experience);
            Object.FindAnyObjectByType<FarmHud>().Refresh();
            var hud = Object.FindAnyObjectByType<FarmHud>();
            const string panel = "Market/Window/Panel/";
            Transform Ui(string path) => hud.transform.Find(path);
            string Label(string path) => Ui(path).GetComponent<Text>().text;
            Vector2 Bed(int index) => Camera.main.WorldToScreenPoint(game.transform.GetChild(index).position);
            var mouse = InputSystem.AddDevice<Mouse>();
            var background = InputSystem.settings.backgroundBehavior;
            IEnumerator Click(Vector2 point)
            {
                var input = new MouseState { position = point };
                InputState.Change(mouse, input, InputUpdateType.Dynamic);
                InputState.Change(mouse, input.WithButton(MouseButton.Left), InputUpdateType.Dynamic);
                yield return null;
                InputState.Change(mouse, input.WithButton(MouseButton.Left, false), InputUpdateType.Dynamic);
                yield return null;
                yield return null;
            }
            try
            {
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                var plant = new Variety(field.PlantedAt(4).Crop);
                field.SeedStorage.Add(plant, 1);
                field.FruitStorage.Add(plant, 1);
                Assert.IsTrue(field.TrySellFruit(field.FruitStorage.Slots[0]));
                hud.ChooseSeed(5);
                Ui("Storage/Panel/Plant").GetComponent<Button>().onClick.Invoke();
                yield return null;
                Assert.AreEqual("0", Label("Clock/Count"));
                yield return Click(Ui("Clock").position);
                Assert.AreEqual("Часы", Label(panel + "Details/Name"));
                Assert.AreEqual("1", Label(panel + "Details/Price"));
                yield return Click(Ui(panel + "Details/Trade").position);
                Assert.AreEqual(9, field.Coins);
                Assert.AreEqual("1", Label("Clock/Count"));
                yield return Click(Ui(panel + "Details/Trade").position);
                Assert.AreEqual("2", Label("Clock/Count"));
                yield return Click(Ui(panel + "Close").position);
                yield return Click(Ui("Brush").position);
                yield return Click(Ui("Clock").position);
                Assert.IsFalse(hud.Crossing);
                Assert.IsTrue(hud.UsingClock);
                yield return Click(Bed(0));
                Assert.AreEqual(2, field.Clocks);
                Assert.IsTrue(hud.UsingClock);
                yield return Click(Bed(4));
                Assert.AreEqual(2, field.Clocks);
                Assert.AreEqual(0, field.Harvest);
                yield return Click(Bed(5));
                Assert.IsTrue(hud.UsingClock);
                Assert.AreEqual("1", Label("Clock/Count"));
                Assert.That(field.RemainingSeconds(5, Time.realtimeSinceStartupAsDouble), Is.InRange(1d, 300d));
                Assert.IsFalse(Ui("Harvest5")?.gameObject.activeInHierarchy == true);
                yield return Click(Bed(5));
                Assert.IsFalse(hud.UsingClock);
                Assert.AreEqual("0", Label("Clock/Count"));
                Assert.IsTrue(Ui("Harvest5").gameObject.activeInHierarchy);
                Assert.AreEqual(0, field.Harvest);
                yield return Click(Bed(5));
                Assert.AreEqual(1, field.Harvest);
            }
            finally
            {
                InputSystem.settings.backgroundBehavior = background;
                InputSystem.RemoveDevice(mouse);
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
            field.RestoreProgress(field.Coins, field.Brushes, field.Clocks, 56);
            var carrot = field.PlantedAt(4).Crop;
            var cabbage = field.Crops.Single(c => c.Icon == ProduceIcon.Cabbage);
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
            Plant(8, carrot, "fertility");
            Plant(10, carrot, "gold_rush");
            Plant(2, cabbage, "fertility");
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
                Assert.IsFalse(Marked(4));
                Assert.IsTrue(Dimmed(4));
                yield return Click(Bed(4));
                Assert.AreEqual(-1, hud.FirstParent);
                Assert.AreEqual(0, field.Harvest);
                yield return new WaitForSecondsRealtime(1.1f);
                Assert.IsTrue(Marked(8) && Marked(10) && Marked(2) && Marked(14));
                Assert.IsFalse(Dimmed(8));
                yield return Click(Ui("Harvest8").position);
                Assert.AreEqual(8, hud.FirstParent);
                Assert.IsTrue(Marked(8) && Marked(10));
                Assert.IsFalse(Marked(2) || Marked(14));
                Assert.IsTrue(Dimmed(14));
                yield return Click(Bed(2));
                Assert.AreEqual(8, hud.FirstParent);
                yield return Click(Ui("Brush").position);
                Assert.IsFalse(hud.Crossing);
                Assert.IsTrue(Marked(4));
                Assert.IsFalse(Dimmed(14));
                Assert.AreEqual(3, field.Brushes);
                yield return Click(Ui("Brush").position);
                yield return Click(Bed(8));
                yield return Click(Bed(10));
                Assert.IsFalse(hud.Crossing);
                Assert.AreEqual("Скрещивание", Label("Storage/Panel/Title"));
                Assert.AreEqual("× 2", Label("Storage/Panel/" + Item(1) + "/Quantity"));
                StringAssert.Contains("Золотой плод", Label("Storage/Panel/" + Item(2) + "/Name"));
                StringAssert.Contains("Плодовитость, Золотая лихорадка", Label("Storage/Panel/" + Item(3) + "/Name"));
                Assert.AreEqual("× 2", Label("Storage/Panel/" + Item(3) + "/Quantity"));
                Assert.IsTrue(field.IsEmpty(8) && field.IsEmpty(10));
                Assert.IsNull(game.transform.GetChild(8).GetComponentInChildren<CropView>());
                Assert.IsNull(game.transform.GetChild(10).GetComponentInChildren<CropView>());
                Assert.IsFalse(Marked(8) || Marked(10));
                Assert.AreEqual("2", Label("Brush/Count"));
                Press("Storage/Panel/Plant");
                yield return null;
                yield return Click(Ui("Brush").position);
                yield return Stroke(Bed(2), Bed(14));
                Assert.IsTrue(field.IsEmpty(2) && field.IsEmpty(14));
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
            var cabbage = field.Crops.Single(c => c.Icon == ProduceIcon.Cabbage);
            Assert.AreEqual(ProduceIcon.Carrot, field.PlantedAt(1).Crop.Icon);
            Assert.AreEqual("Капуста", cabbage.Name);
            Assert.AreEqual(ProduceIcon.Cabbage, cabbage.Icon);
            Assert.AreEqual(1, field.Progress(1, 0));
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
            MarkerCenter(1);
            MarkerCenter(4);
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
                yield return Click(4);
                Assert.AreEqual(0,field.Harvest);
                yield return ButtonAt(panel + "/Close");
                Assert.IsFalse(window.gameObject.activeInHierarchy);
                yield return ClickAt(MarkerCenter(4));
                Assert.IsNull(Marker(4));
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
                Assert.AreEqual("1 мин", Label("Details/SeedStats/growth"));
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

                // Grow a second variety explicitly now that both starting beds are carrots.
                WriteTables(chance: 0, cabbageGrowth: 1);
                Assert.IsTrue(game.LoadBalance(directory, true));
                int cabbageSeedIndex = field.SeedStorage.Slots.Count;
                field.SeedStorage.Add(new Variety(cabbage), 1);
                yield return Click(0);
                yield return ButtonAt(panel + "/" + Item(cabbageSeedIndex + 1));
                yield return ButtonAt(panel + "/Plant");
                Assert.AreSame(cabbage, field.PlantedAt(0).Crop);
                yield return new WaitForSecondsRealtime(1.1f);
                WriteTables(chance: 0);
                Assert.IsTrue(game.LoadBalance(directory, true));
                Assert.AreEqual(1, field.FruitStorage.Slots.Count);
                yield return ClickAt(MarkerCenter(0));
                Assert.IsTrue(field.IsEmpty(0));
                Assert.IsTrue(Visible("Plant"), "The harvest click must not also dismiss the reward.");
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
                yield return Click(4);
                yield return ButtonAt(panel + "/" + Item(cabbageSeedIndex + 1));
                Assert.AreEqual("1 мин", Label("Details/SeedStats/growth"));
                Assert.AreEqual("0%", Label("Details/SeedStats/chance"));
                yield return ButtonAt(panel + "/Plant");
                Assert.AreSame(cabbage, field.PlantedAt(4).Crop);
                Assert.AreEqual(4, field.Seeds);
                Assert.AreSame(cabbageSeed.Variety, field.PlantedAt(4));
                Assert.AreEqual(cabbageSeedCount - 1, cabbageSeed.Count);
                var plant = game.transform.GetChild(4).GetComponentInChildren<CropView>();
                Assert.AreEqual("CabbageHead", plant.GetComponentInChildren<MeshFilter>().sharedMesh.name);
                Assert.IsNull(Marker(4));
                yield return Click(4);
                Assert.AreEqual(2 + carrotYield, field.Harvest);
                int cabbageYield = field.PlantedAt(4).FruitYield;
                yield return new WaitForSecondsRealtime(10.1f);
                yield return ClickAt(MarkerCenter(4));
                Assert.IsNull(Marker(4));
                Assert.IsTrue(field.IsEmpty(4));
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
                yield return ButtonAt(shop + "/Sell");
                yield return ButtonAt(shop + "/Details/Group");
                yield return ButtonAt(shop + "/" + Item(1) + "/Plus");
                Assert.AreEqual("1/1", GameObject.Find(shop + "/" + Item(1) + "/Quantity").GetComponent<Text>().text);
                yield return ButtonAt(shop + "/" + Item(1) + "/Minus");
                Assert.IsFalse(GameObject.Find(shop + "/Details/Trade").GetComponent<Button>().interactable);
                yield return ButtonAt(shop + "/" + Item(1) + "/All");
                yield return ButtonAt(shop + "/Details/Trade");
                Assert.AreEqual(0, field.Harvest);
                Assert.AreEqual("10", Coins());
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
