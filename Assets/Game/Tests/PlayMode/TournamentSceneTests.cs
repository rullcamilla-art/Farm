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
    public class TournamentSceneTests : IsolatedFarmTests
    {
        const string Root = "FarmHUD/Battle/Stage/";
        const string Bed = Root+"Arena/Player/Bed";
        const string Pack = Root+"Packing/";
        const string Plan = Root+"Planning/";
        const string Dialog = Root+"Modal/Dialog/";
        Mouse mouse;

        IEnumerator Click(string path)
        {
            Canvas.ForceUpdateCanvases();
            var target = GameObject.Find(path);
            Assert.IsNotNull(target,path);
            var rect = (RectTransform)target.transform;
            var state = new MouseState {position = rect.TransformPoint(rect.rect.center)};
            InputState.Change(mouse,state,InputUpdateType.Dynamic);
            InputState.Change(mouse,state.WithButton(MouseButton.Left),InputUpdateType.Dynamic);
            yield return null;
            InputState.Change(mouse,state.WithButton(MouseButton.Left,false),InputUpdateType.Dynamic);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator LongSeedListsKeepScrollPositionDuringPackingAndPlanting()
        {
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            var field = Object.FindAnyObjectByType<FarmController>().State;
            var window = Object.FindAnyObjectByType<TournamentWindow>();
            for (int i=0;i<8;i++) field.SeedStorage.Add(new Variety(field.Crops[i]),2);
            var previous=InputSystem.settings.backgroundBehavior;
            mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
                yield return Click("FarmHUD/Tournament");
                ScrollRect List(string panel) => GameObject.Find(panel+"Scroll").GetComponent<ScrollRect>();
                const string content="Scroll/Viewport/Content/";
                Assert.Greater(List(Pack).content.rect.height,List(Pack).viewport.rect.height);
                yield return Click(Pack+content+"Seed0/Plus");
                List(Pack).verticalNormalizedPosition=0;
                yield return null;
                for(int i=4;i<8;i++)
                {
                    yield return Click(Pack+content+"Seed"+i+"/Plus");
                    Assert.AreEqual(0,List(Pack).verticalNormalizedPosition,.01f);
                }
                Assert.AreEqual(5,window.Run.Packed);
                yield return Click(Pack+"Enter");
                const string bag=Plan+"Bag/";
                List(bag).verticalNormalizedPosition=0;
                yield return null;
                yield return Click(bag+content+"Slot4");
                Assert.AreEqual(0,List(bag).verticalNormalizedPosition,.01f);
                yield return Click(Bed+0);
                Assert.AreSame(field.Crops[7],window.Run.Player[0].Crop);
                Assert.AreEqual(1,List(bag).verticalNormalizedPosition,.01f);
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.settings.backgroundBehavior=previous;
            }
        }

        [UnityTest]
        public IEnumerator LosingTheFinalFightCanStillWinTheTournament()
        {
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            var field = Object.FindAnyObjectByType<FarmController>().State;
            var window = Object.FindAnyObjectByType<TournamentWindow>();
            var fast = new CropType("Тест",1,1,1,0,battle:new AttackStats(200,100,0));
            field.SeedStorage.Add(new Variety(fast),1);
            void Press(string path) => GameObject.Find(path).GetComponent<Button>().onClick.Invoke();
            try
            {
                Press("FarmHUD/Tournament");
                Press(Pack+"Seed0/Plus");
                Press(Pack+"Enter");
                Press(Bed+0);
                for (int round=1;round<=10;round++)
                {
                    Assert.AreEqual(round,window.Run.Round);
                    if (round==10) fast.ApplyBalance(field.Crops.Single(c=>c.Icon==ProduceIcon.Cabbage));
                    Press(Plan+"Fight");
                    Time.timeScale=20;
                    yield return new WaitUntil(()=>window.Run.Phase==BattlePhase.Result);
                    Time.timeScale=1;
                    yield return null;
                    if (round<10) Press(Dialog+"Continue");
                }
                Assert.IsFalse(window.Run.Fight.Won);
                Assert.IsTrue(window.Run.WonTournament);
                Assert.IsTrue(GameObject.Find(Dialog.TrimEnd('/')).GetComponentsInChildren<Text>()
                    .Any(label=>label.text=="Победа в турнире!"));
                Press(Dialog+"Return");
                Assert.IsNull(field.CurrentTournament);
            }
            finally { Time.timeScale=1; }
        }

        [UnityTest]
        public IEnumerator MousePlaysTournamentAndReturnsToSameFarm()
        {
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            var controller = Object.FindAnyObjectByType<FarmController>();
            var field = controller.State;
            var window = Object.FindAnyObjectByType<TournamentWindow>();
            var previous=InputSystem.settings.backgroundBehavior;
            var randomState=Random.state;
            mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
                yield return Click("FarmHUD/Tournament");
                Assert.IsFalse(window.IsOpen);
                field.SeedStorage.Add(new Variety(field.PlantedAt(9).Crop),5);
                var cabbage = field.Crops.Single(c => c.Icon == ProduceIcon.Cabbage);
                var mutant = new Variety(cabbage,"fertility","overexpression");
                field.SeedStorage.Add(mutant,2);
                yield return Click("FarmHUD/Tournament");
                for(int i=0;i<4;i++) yield return Click(Pack+"Seed0/Plus");
                yield return Click(Pack+"Seed1/Plus");
                Assert.AreEqual(5,window.Run.Packed);
                // This scenario needs a first-round win to exercise the shop.
                Random.InitState(42);
                yield return Click(Pack+"Enter");
                for(int i=0;i<5;i++) yield return Click(Bed+i);
                void CheckFrame(int cell, bool expected)
                {
                    var colors = GameObject.Find(Bed+cell).GetComponent<CanvasRenderer>().GetMesh().colors32;
                    foreach (string id in mutant.Mutations)
                        Assert.AreEqual(expected, colors.Contains(cabbage.MutationPool.Find(id).BedColor), $"Bed {cell}: {id}");
                }
                CheckFrame(0, false);
                CheckFrame(4, true);
                Assert.AreEqual(2,field.Seeds);
                Assert.AreEqual(0,field.Harvest);
                yield return Click(Bed+4);
                yield return Click(Bed+9);
                CheckFrame(4, false);
                CheckFrame(9, true);
                int growth = cabbage.Battle.Growth;
                Assert.AreSame(cabbage, window.Run.Player[9].Crop);
                Assert.AreEqual(growth, window.Run.Player[9].Remaining);
                yield return Click(Plan+"Fight");
                Assert.AreEqual(BattlePhase.Fighting,window.Run.Phase);
                CheckFrame(9, true);
                Time.timeScale=30;
                yield return new WaitUntil(()=>window.Run.Phase==BattlePhase.Result);
                Time.timeScale=1;
                yield return null;
                Assert.IsTrue(window.Run.CanAdvance);
                yield return Click(Dialog+"Continue");
                Assert.AreEqual(10,window.Run.Funds);
                Assert.AreEqual(Mathf.Max(0, growth - 1), window.Run.Player[9].Remaining);
                Assert.AreSame(mutant, window.Run.Player[9].Variety);
                CheckFrame(9, true);
                yield return Click(Plan+"Shop/Reroll");
                Assert.AreEqual(9,window.Run.Funds);
                yield return Click(Plan+"Shop/Buy0");
                Assert.AreEqual(1,window.Run.Packed);
                yield return Click(Bed+12);
                yield return Click(Bed+12);
                yield return Click(Plan+"Details/Sell");
                Assert.IsNull(window.Run.Player[12]);
                yield return Click(Plan+"Exit");
                yield return Click(Dialog+"Leave");
                Assert.IsFalse(window.IsOpen);
                Assert.AreSame(field,controller.State);
                Assert.AreEqual(2,field.Seeds);
                Assert.AreEqual(0,field.Harvest);
                Assert.IsNotNull(field.PlantedAt(9));
                yield return Click("FarmHUD/Tournament");
                yield return Click(Pack+"Seed1/Plus");
                yield return Click(Pack+"Enter");
                yield return Click(Bed+6);
                for (int lives=3;lives>0;lives--)
                {
                    Assert.AreEqual(lives,window.Run.Lives);
                    Assert.AreEqual(lives,GameObject.Find(Plan+"Round/Lives").GetComponentsInChildren<GardenGraphic>()
                        .Count(g=>g.shape==GardenGraphic.Shape.Heart));
                    Assert.IsNotNull(GameObject.Find(Plan+"Round/Stage10"));
                    yield return Click(Plan+"Fight");
                    Time.timeScale=30;
                    yield return new WaitUntil(()=>window.Run.Phase==BattlePhase.Result);
                    Time.timeScale=1;
                    yield return null;
                    Assert.IsFalse(window.Run.Fight.Won);
                    Assert.AreEqual(lives-1,window.Run.Lives);
                    if (lives==1) break;
                    yield return Click(Dialog+"Continue");
                    Assert.IsTrue(window.Run.Shopping);
                    Assert.AreEqual(5-lives,window.Run.Round);
                }
                Assert.IsNull(GameObject.Find(Dialog+"Continue"));
                yield return Click(Dialog+"Return");
                Assert.AreEqual(1,field.Seeds);
                Assert.IsFalse(window.IsOpen);
                Assert.IsNull(field.CurrentTournament);
                yield return Click("FarmHUD/Tournament");
                Assert.AreEqual(3,window.Run.Lives);
                yield return Click(Pack+"Cancel");
            }
            finally
            {
                Time.timeScale=1;
                Random.state=randomState;
                InputSystem.RemoveDevice(mouse);
                InputSystem.settings.backgroundBehavior=previous;
            }
        }
    }
}
