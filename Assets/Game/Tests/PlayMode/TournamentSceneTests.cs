using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Farm.Tests
{
    public class TournamentSceneTests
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
        public IEnumerator MousePlaysTournamentAndReturnsToSameFarm()
        {
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            var controller = Object.FindAnyObjectByType<FarmController>();
            var field = controller.State;
            var window = Object.FindAnyObjectByType<TournamentWindow>();
            var previous=InputSystem.settings.backgroundBehavior;
            mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
                yield return Click("FarmHUD/Tournament");
                Assert.IsFalse(window.IsOpen);
                field.SeedStorage.Add(new Variety(field.PlantedAt(9).Crop),5);
                field.SeedStorage.Add(new Variety(field.PlantedAt(6).Crop,"fertility"),2);
                yield return Click("FarmHUD/Tournament");
                for(int i=0;i<4;i++) yield return Click(Pack+"Seed0/Plus");
                yield return Click(Pack+"Seed1/Plus");
                Assert.AreEqual(5,window.Run.Packed);
                yield return Click(Pack+"Enter");
                for(int i=0;i<5;i++) yield return Click(Bed+i);
                Assert.AreEqual(2,field.Seeds);
                Assert.AreEqual(0,field.Harvest);
                yield return Click(Bed+4);
                yield return Click(Bed+9);
                Assert.AreEqual(2,window.Run.Player[9].Remaining);
                yield return Click(Plan+"Fight");
                Assert.AreEqual(BattlePhase.Fighting,window.Run.Phase);
                Time.timeScale=30;
                yield return new WaitUntil(()=>window.Run.Phase==BattlePhase.Result);
                Time.timeScale=1;
                yield return null;
                Assert.IsTrue(window.Run.CanAdvance);
                yield return Click(Dialog+"Continue");
                Assert.AreEqual(10,window.Run.Funds);
                Assert.AreEqual(1,window.Run.Player[9].Remaining);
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
                yield return Click(Plan+"Fight");
                Time.timeScale=30;
                yield return new WaitUntil(()=>window.Run.Phase==BattlePhase.Result);
                Time.timeScale=1;
                yield return null;
                Assert.IsFalse(window.Run.Fight.Won);
                yield return Click(Dialog+"Return");
                Assert.AreEqual(1,field.Seeds);
                Assert.IsFalse(window.IsOpen);
            }
            finally
            {
                Time.timeScale=1;
                InputSystem.RemoveDevice(mouse);
                InputSystem.settings.backgroundBehavior=previous;
            }
        }
    }
}
