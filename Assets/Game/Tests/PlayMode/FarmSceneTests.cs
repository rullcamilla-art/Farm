using System.Collections;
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
        [UnityTest]
        public IEnumerator FertilityAppearsInHarvestAndSeedDetailsForBothCrops()
        {
            foreach (int plot in new[] { 9, 6 })
            {
                yield return SceneManager.LoadSceneAsync("Farm");
                yield return null;
                var field = Object.FindAnyObjectByType<FarmController>().State;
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
                Assert.AreEqual(crop.Name, Label("Row1/Item/Name"));
                Assert.AreEqual("Семена", Label("Row2/Item/Name"));
                Assert.AreEqual("Семена\nПлодовитость", Label("Row3/Item/Name"));
                Assert.AreEqual("× 1", Label("Row1/Item/Quantity"));
                Assert.AreEqual("× 1", Label("Row2/Item/Quantity"));
                Assert.AreEqual("× 1", Label("Row3/Item/Quantity"));
                Press("Plant");
                Assert.IsFalse(window.gameObject.activeInHierarchy);

                foreach (var slot in result.Seeds) field.SeedStorage.Add(slot.Variety, slot.Count);
                hud.ChooseSeed(0);
                Assert.AreEqual("1", Label("Details/fruits"));
                Press("Row2/Item");
                Assert.AreEqual("Плодовитость", Label("Details/mutations"));
                Assert.AreEqual("2", Label("Details/fruits"));
                Assert.AreEqual("2", Label("Details/seeds"));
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
            var field = Object.FindAnyObjectByType<FarmController>().State;
            var hud = Object.FindAnyObjectByType<FarmHud>();
            var type = field.PlantedAt(9).Crop;
            foreach (string mutation in new[] { "A", "B", "C", "D" })
                field.SeedStorage.Add(new Variety(type, mutation), 1);
            hud.ChooseSeed(0);
            var window = hud.transform.Find("Storage/Panel");
            void Press(string path) => window.Find(path).GetComponent<Button>().onClick.Invoke();
            string Selected() => window.Find("Details/mutations").GetComponent<Text>().text;
            Press("Next");
            Assert.AreEqual("D", Selected());
            Press("Previous");
            Press("Row2/Item");
            Assert.AreEqual("B", Selected());
            Press("Plant");
            Assert.IsFalse(field.IsEmpty(0));
            Assert.AreEqual(3, field.Seeds);
            Assert.AreEqual("C", field.SeedStorage.Slots[1].Variety.Mutations[0]);
        }

        [UnityTest]
        public IEnumerator MouseCanHarvestPlantAndHarvestAgain()
        {
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            var game = Object.FindAnyObjectByType<FarmController>();
            var camera = Camera.main;
            var field = game.State;
            Assert.AreEqual(16, field.Count);
            Assert.AreEqual(2, Object.FindObjectsByType<CropView>().Length);
            var cabbage = field.PlantedAt(6).Crop;
            Assert.AreEqual("Капуста", cabbage.Name);
            Assert.AreEqual(ProduceIcon.Cabbage, cabbage.Icon);
            Assert.AreEqual(1, field.Progress(6, 0));
            Vector2 Center(int index) => camera.WorldToScreenPoint(game.transform.GetChild(index).position);
            for (int i=0;i<16;i++) Assert.AreEqual(i, game.Pick(Center(i)));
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
                yield return Click(9);
                Assert.AreEqual(1,field.Harvest);
                Assert.AreEqual(2,field.Seeds);
                Assert.AreEqual("2", GameObject.Find("FarmHUD/Seed/Count").GetComponent<Text>().text);
                Assert.AreEqual("Урожай собран", Label("Title"));
                Assert.AreEqual("× 1", Label("Row1/Item/Quantity"));
                var first = field.SeedStorage.Slots[0];
                Assert.AreEqual($"× {first.Count}", Label("Row2/Item/Quantity"));
                Assert.AreEqual(first.Count == 1, Visible("Row3"));
                yield return ButtonAt(panel + "/Plant");
                yield return ButtonAt("FarmHUD/Crop");
                Assert.AreEqual("Хранилище плодов", Label("Title"));
                Assert.AreEqual("Морковка", Label("Row1/Item/Name"));
                Assert.AreEqual("× 1", Label("Row1/Item/Quantity"));
                Assert.IsFalse(Visible("Plant"));
                yield return ButtonAt(panel + "/Close");
                yield return Click(0);
                Assert.AreEqual("Хранилище семян", Label("Title"));
                Assert.AreEqual($"× {first.Count}", Label("Row1/Item/Quantity"));
                Assert.AreEqual("5 сек.", Label("Details/growth"));
                Assert.AreEqual("25%", Label("Details/chance"));
                Assert.AreEqual(first.Variety.Mutations.Count == 0 ? "Нет" : "Плодовитость", Label("Details/mutations"));
                Assert.AreEqual("2", Label("Details/seeds"));
                Assert.AreEqual(first.Variety.FruitYield.ToString(), Label("Details/fruits"));
                yield return ButtonAt(panel + "/Close");
                Assert.IsTrue(field.IsEmpty(0));
                Assert.AreEqual(2,field.Seeds);
                yield return Click(0);
                yield return ButtonAt(panel + "/Row1/Item");
                yield return ButtonAt(panel + "/Plant");
                Assert.IsFalse(window.gameObject.activeInHierarchy);
                Assert.IsFalse(field.IsEmpty(0));
                Assert.AreSame(first.Variety, field.PlantedAt(0));
                Assert.AreEqual(1,field.Seeds);
                yield return Click(0);
                Assert.AreEqual(1,field.Harvest);
                int carrotYield = field.PlantedAt(0).FruitYield;
                yield return new WaitForSecondsRealtime(5.1f);
                yield return Click(0);
                Assert.AreEqual(1 + carrotYield,field.Harvest);
                Assert.AreEqual(3,field.Seeds);
                Assert.IsTrue(field.IsEmpty(0));
                Assert.AreEqual($"× {carrotYield}", Label("Row1/Item/Quantity"));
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
                Assert.AreEqual("Морковка", Label("Row1/Item/Name"));
                Assert.AreEqual($"× {1 + carrotYield}", Label("Row1/Item/Quantity"));
                Assert.AreEqual("Капуста", Label("Row2/Item/Name"));
                yield return ButtonAt(panel + "/Close");
                yield return Click(9);
                yield return ButtonAt($"{panel}/Row{cabbageSeedIndex + 1}/Item");
                Assert.AreEqual("10 сек.", Label("Details/growth"));
                Assert.AreEqual("25%", Label("Details/chance"));
                yield return ButtonAt(panel + "/Plant");
                Assert.AreSame(cabbage, field.PlantedAt(9).Crop);
                Assert.AreEqual(4, field.Seeds);
                Assert.AreSame(cabbageSeed.Variety, field.PlantedAt(9));
                Assert.AreEqual(cabbageSeedCount - 1, cabbageSeed.Count);
                var plant = game.transform.GetChild(9).GetComponentInChildren<CropView>();
                Assert.AreEqual("CabbageHead", plant.GetComponentInChildren<MeshFilter>().sharedMesh.name);
                yield return Click(9);
                Assert.AreEqual(2 + carrotYield, field.Harvest);
                int cabbageYield = field.PlantedAt(9).FruitYield;
                yield return new WaitForSecondsRealtime(10.1f);
                yield return Click(9);
                Assert.IsTrue(field.IsEmpty(9));
                Assert.AreEqual(2 + carrotYield + cabbageYield, field.Harvest);
                Assert.AreEqual(2, field.FruitStorage.Slots.Count);
                Assert.AreEqual(1 + cabbageYield, field.FruitStorage.Slots[1].Count);
                Assert.AreEqual(6, field.Seeds);
                Assert.AreEqual($"× {cabbageYield}", Label("Row1/Item/Quantity"));
            }
            finally
            {
                InputSystem.settings.backgroundBehavior = background;
                InputSystem.RemoveDevice(mouse);
            }
        }
    }
}
