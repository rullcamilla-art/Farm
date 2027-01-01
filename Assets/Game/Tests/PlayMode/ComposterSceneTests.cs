using System.Collections;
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
    public class ComposterSceneTests : IsolatedFarmTests
    {
        const string Shop = "FarmHUD/Market/Window/Panel/";
        const string Panel = "FarmHUD/Compost/Panel/";
        const string Fertilizer = "FarmHUD/Fertilizer/Panel/";
        Mouse mouse;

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

        IEnumerator Press(string path)
        {
            Canvas.ForceUpdateCanvases();
            var obj = GameObject.Find(path);
            Assert.IsNotNull(obj, path);
            var rect = (RectTransform)obj.transform;
            Assert.IsTrue(obj.GetComponent<Button>().interactable, path);
            yield return Click(rect.TransformPoint(rect.rect.center));
        }

        [UnityTest]
        public IEnumerator ShopToComposterToGrowingBed()
        {
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            var game = Object.FindAnyObjectByType<FarmController>();
            var hud = Object.FindAnyObjectByType<FarmHud>();
            var field = game.State;
            var c = field.Composter;
            mouse = InputSystem.AddDevice<Mouse>();
            var background = InputSystem.settings.backgroundBehavior;
            try
            {
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                var carrot = field.PlantedAt(4).Crop;
                field.SeedStorage.Add(new Variety(carrot), 1);
                hud.ChooseSeed(0);
                GameObject.Find("FarmHUD/Storage/Panel/Plant").GetComponent<Button>().onClick.Invoke();
                yield return null;
                Assert.IsFalse(field.IsEmpty(0));
                field.RestoreProgress(1000, 3, 0, 0);
                hud.Refresh();
                var shop = hud.transform.Find("Market/Window").GetComponent<ShopWindow>();
                shop.OpenComposter();
                yield return null;
                Assert.IsFalse(GameObject.Find(Shop + "Details/Trade").GetComponent<Button>().interactable);
                field.RestoreProgress(1000, 3, 0, 2613);
                hud.Refresh();
                shop.Refresh();
                yield return Press(Shop + "Details/Trade");
                Assert.AreEqual(1, c.Level);
                yield return Press(Shop + "Details/Trade");
                Assert.AreEqual(2, c.Level);
                yield return Press(Shop + "Close");
                field.FruitStorage.Add(new Variety(carrot, Mutation.GoldRush), 5);
                field.SeedStorage.Add(new Variety(carrot, Mutation.Fertility), 6);
                field.SeedStorage.Add(new Variety(field.Crops.Single(x => x.Icon == ProduceIcon.Pea)), 2);
                field.SeedStorage.Add(new Variety(field.Crops.Single(x => x.Icon == ProduceIcon.Cabbage)), 3);
                hud.Refresh();
                yield return null;
                yield return Press("FarmHUD/Composter");
                yield return Press(Panel + "Source/Fruit");
                yield return Press(Panel + "Source/Item0/Max");
                Assert.IsTrue(c.Bins[0].Full);
                Assert.AreEqual(2, field.Harvest);
                yield return Press(Panel + "Bin1");
                yield return Press(Panel + "Source/Seed");
                yield return Press(Panel + "Source/Item0/One");
                Assert.AreEqual(5, c.Bins[1].Fill);
                Assert.IsFalse(GameObject.Find(Panel + "Source/Fruit").GetComponent<Button>().interactable);
                c.Bins[0].Finish = Time.realtimeSinceStartupAsDouble;
                yield return new WaitForSecondsRealtime(.35f);
                yield return Press(Panel + "Bin0/Collect");
                Assert.AreEqual(1, c.Fruits);
                Assert.IsNull(GameObject.Find(Panel + "StockFruit/Apply"));
                yield return Press(Panel + "Close");
                Vector2 Bed(int index) => Camera.main.WorldToScreenPoint(game.transform.GetChild(index).position);
                yield return Click(Bed(0));
                Assert.IsFalse(GameObject.Find(Fertilizer + "StockSeed/Seed").GetComponent<Button>().interactable);
                yield return Press(Fertilizer + "Close");
                Assert.AreEqual(1, c.Fruits);
                Assert.AreEqual(CompostKind.None, field.CompostAt(0));
                yield return Click(Bed(0));
                yield return Press(Fertilizer + "StockFruit/Fruit");
                Assert.AreEqual(0, c.Fruits);
                Assert.AreEqual(CompostKind.Fruit, field.CompostAt(0));
                Assert.GreaterOrEqual(field.Progress(0, Time.realtimeSinceStartupAsDouble), .3);
                yield return Press("FarmHUD/Composter");
                yield return Press(Panel + "Bin1");
                yield return Press(Panel + "Source/Item0/Max");
                Assert.IsTrue(c.Bins[1].Full);
                c.Bins[1].Finish = Time.realtimeSinceStartupAsDouble;
                yield return new WaitForSecondsRealtime(.35f);
                yield return Press(Panel + "Bin1/Collect");
                yield return Press(Panel + "Close");
                yield return Click(Bed(0));
                Assert.IsNull(GameObject.Find(Fertilizer + "StockSeed/Seed"));
                Assert.AreEqual(1, c.Seeds);
                Assert.AreEqual(CompostKind.Fruit, field.CompostAt(0));
                field.SeedStorage.Add(new Variety(carrot), 1);
                hud.ChooseSeed(5);
                GameObject.Find("FarmHUD/Storage/Panel/Plant").GetComponent<Button>().onClick.Invoke();
                yield return null;
                yield return Click(Bed(5));
                Assert.IsFalse(GameObject.Find(Fertilizer + "StockFruit/Fruit").GetComponent<Button>().interactable);
                yield return Press(Fertilizer + "StockSeed/Seed");
                Assert.AreEqual(0, c.Seeds);
                Assert.AreEqual(CompostKind.Seed, field.CompostAt(5));

                field.RestoreProgress(2900, 3, 0, 1000000);
                shop.OpenComposter();
                yield return Press(Shop + "Details/Trade");
                yield return Press(Shop + "Details/Trade");
                Assert.AreEqual(4, c.Level);
                Assert.AreEqual(9, c.Current.Capacity);
                yield return Press(Shop + "Details/Trade");
                Assert.AreEqual(5, c.Level);
                yield return Press(Shop + "Close");

                var fruit = field.FruitStorage.Slots.Single();
                Assert.IsTrue(c.Load(0, CompostKind.Fruit, fruit, 2, FarmClock.Seconds));
                c.Bins[0].Finish = FarmClock.Seconds;
                Assert.IsTrue(c.Collect(0, FarmClock.Seconds));
                foreach (int plot in new[] { 2, 6 })
                {
                    hud.ChooseSeed(plot);
                    GameObject.Find("FarmHUD/Storage/Panel/Plant").GetComponent<Button>().onClick.Invoke();
                    yield return null;
                }
                yield return Click(Bed(2));
                Assert.IsTrue(GameObject.Find(Fertilizer.TrimEnd('/')).GetComponentsInChildren<Text>()
                    .Any(label => label.text == "Все грядки"));
                yield return Press(Fertilizer + "StockFruit/Fruit");
                Assert.AreEqual(0, c.Fruits);
                Assert.AreEqual(CompostKind.Fruit, field.CompostAt(2));
                Assert.AreEqual(CompostKind.Fruit, field.CompostAt(6));
                Assert.AreEqual(CompostKind.Seed, field.CompostAt(5));
            }
            finally
            {
                InputSystem.settings.backgroundBehavior = background;
                InputSystem.RemoveDevice(mouse);
            }
        }
    }
}
