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
                var carrot = field.PlantedAt(9).Crop;
                field.SeedStorage.Add(new Variety(carrot), 1);
                hud.ChooseSeed(4);
                GameObject.Find("FarmHUD/Storage/Panel/Plant").GetComponent<Button>().onClick.Invoke();
                yield return null;
                Assert.IsFalse(field.IsEmpty(4));
                field.RestoreProgress(1000, 3, 0, 0);
                hud.Refresh();
                var shop = hud.transform.Find("Market/Window").GetComponent<ShopWindow>();
                shop.OpenComposter();
                yield return null;
                Assert.IsFalse(GameObject.Find(Shop + "Details/Trade").GetComponent<Button>().interactable);
                field.RestoreProgress(1000, 3, 0, 616);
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
                yield return Press(Panel + "StockFruit/Apply");
                Assert.AreEqual(CompostKind.Fruit, hud.CompostTool);
                Vector2 Bed(int index) => Camera.main.WorldToScreenPoint(game.transform.GetChild(index).position);
                yield return Click(Bed(9));
                Assert.AreEqual(1, c.Fruits);
                yield return Click(Bed(4));
                Assert.AreEqual(0, c.Fruits);
                Assert.AreEqual(CompostKind.Fruit, field.CompostAt(4));
                Assert.AreEqual(CompostKind.None, hud.CompostTool);
                Assert.GreaterOrEqual(field.Progress(4, Time.realtimeSinceStartupAsDouble), .3);
                yield return Press("FarmHUD/Composter");
                yield return Press(Panel + "Bin1");
                yield return Press(Panel + "Source/Item0/Max");
                Assert.IsTrue(c.Bins[1].Full);
                c.Bins[1].Finish = Time.realtimeSinceStartupAsDouble;
                yield return new WaitForSecondsRealtime(.35f);
                yield return Press(Panel + "Bin1/Collect");
                yield return Press(Panel + "StockSeed/Apply");
                yield return Click(Bed(4));
                Assert.AreEqual(1, c.Seeds);
                Assert.AreEqual(CompostKind.Fruit, field.CompostAt(4));
                yield return Press("FarmHUD/Composter");
                Assert.AreEqual(CompostKind.None, hud.CompostTool);
            }
            finally
            {
                InputSystem.settings.backgroundBehavior = background;
                InputSystem.RemoveDevice(mouse);
            }
        }
    }
}
