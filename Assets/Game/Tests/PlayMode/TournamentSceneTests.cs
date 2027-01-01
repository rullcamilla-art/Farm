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
        public IEnumerator ChangingFightSpeedKeepsElapsedTimeContinuous()
        {
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            var field = Object.FindAnyObjectByType<FarmController>().State;
            var window = Object.FindAnyObjectByType<TournamentWindow>();
            field.BattleStorage.Add(new Variety(field.Crops.Single(c => c.Icon == ProduceIcon.Pea)), 1);
            var previous = InputSystem.settings.backgroundBehavior;
            float previousCapture = Time.captureDeltaTime;
            mouse = InputSystem.AddDevice<Mouse>();
            const string speedPanel = Root+"Fighting/Speed/";
            try
            {
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                Time.captureDeltaTime = .02f;
                yield return Click("FarmHUD/Tournament");
                yield return Click(Pack+"Seed0/Plus");
                yield return Click(Pack+"Enter");
                yield return Click(Bed+0);
                yield return Click(Plan+"Fight");
                var fight = window.Run.Fight;
                Color Tint(int speed) => GameObject.Find(speedPanel+"Speed"+speed).GetComponent<GardenGraphic>().color;
                var active = Tint(1);
                foreach (int speed in new[] { 1, 5, 2, 3, 1 })
                {
                    if (Tint(speed) != active)
                    {
                        int before = fight.ElapsedMs;
                        double began = Time.timeAsDouble;
                        yield return Click(speedPanel+"Speed"+speed);
                        int passed = fight.ElapsedMs-before;
                        Assert.That(passed, Is.InRange(1, (int)((Time.timeAsDouble-began)*5000)+2));
                        Assert.AreEqual(active, Tint(speed));
                    }
                    int elapsed = fight.ElapsedMs;
                    double start = Time.timeAsDouble;
                    for (int i=0;i<10;i++) yield return null;
                    Assert.That(fight.ElapsedMs-elapsed,
                        Is.EqualTo((Time.timeAsDouble-start)*speed*1000).Within(2));
                }
            }
            finally
            {
                Time.captureDeltaTime = previousCapture;
                InputSystem.RemoveDevice(mouse);
                InputSystem.settings.backgroundBehavior = previous;
            }
        }

        [UnityTest]
        public IEnumerator BerrySelectionShowsRangeAndCombinedSpeedBeforeAndDuringCombat()
        {
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            var field = Object.FindAnyObjectByType<FarmController>().State;
            var window = Object.FindAnyObjectByType<TournamentWindow>();
            foreach (var icon in new[] { ProduceIcon.Raspberry, ProduceIcon.Strawberry, ProduceIcon.Pea })
                field.BattleStorage.Add(new Variety(field.Crops.Single(c => c.Icon == icon)),1);

            void Press(string path) => GameObject.Find(path).GetComponent<Button>().onClick.Invoke();
            Color Tint(int i) => GameObject.Find(Bed+i).GetComponent<GardenGraphic>().color;
            Press("FarmHUD/Tournament");
            for (int i=0;i<3;i++) Press(Pack+"Seed"+i+"/Plus");
            Press(Pack+"Enter");
            Press(Bed+0);
            Press(Bed+7);
            Press(Bed+6);
            while (window.Run.Player[0].Remaining > 0 || window.Run.Player[7].Remaining > 0)
            {
                Press(Plan+"Fight");
                float speed = Time.timeScale;
                try
                {
                    Time.timeScale = 30;
                    yield return new WaitUntil(() => window.Run.Phase == BattlePhase.Result);
                }
                finally { Time.timeScale = speed; }
                Press(Dialog+"Continue");
                yield return null;
            }
            var soil = Tint(6);
            Press(Bed+0);
            yield return null;
            var highlight = Tint(6);
            Assert.AreNotEqual(soil,highlight);
            Assert.AreNotEqual(Tint(0),highlight);
            var bonus = GameObject.Find(Bed+"6/Status/Label").GetComponent<Text>();
            void CheckBonus()
            {
                Assert.IsTrue(bonus.isActiveAndEnabled);
                Assert.AreEqual("+50%",bonus.text);
            }
            CheckBonus();
            void CheckRange(params int[] cells) =>
                CollectionAssert.AreEqual(cells,Enumerable.Range(0,TournamentRules.Cells).Where(i => Tint(i)==highlight));
            CheckRange(6);
            Press(Bed+12);
            yield return null;
            CheckRange();
            Assert.IsFalse(bonus.isActiveAndEnabled);
            Press(Bed+12);
            CheckRange(6,8,16,18);
            Press(Bed+12);
            Press(Bed+6);
            yield return null;
            CheckRange();
            CheckBonus();
            Assert.IsTrue(GameObject.Find(Plan+"Details").GetComponentsInChildren<Text>()
                .Any(t => t.text.Contains($"Раз в {0.8:0.###} с")));
            Press(Bed+6);
            Press(Bed+7);
            yield return null;
            CheckRange(2,6,8); // The raspberry at 12 has no timer to speed up.
            CheckBonus();
            Press(Plan+"Fight");
            CheckRange();
            CheckBonus();
            Assert.AreEqual(800,window.Run.Fight.Player[6].WaitMs);
        }

        [UnityTest]
        public IEnumerator LongSeedListsKeepScrollPositionDuringPackingAndPlanting()
        {
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            var field = Object.FindAnyObjectByType<FarmController>().State;
            var window = Object.FindAnyObjectByType<TournamentWindow>();
            for (int i=0;i<8;i++) field.BattleStorage.Add(new Variety(field.Crops[i]),2);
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
                yield return Click(Bed+24);
                Assert.AreSame(field.Crops[7],window.Run.Player[24].Crop);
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
            var pea = field.Crops.Single(c=>c.Icon==ProduceIcon.Pea);
            var fast = new CropType(pea.Name,1,1,1,0,pea.Icon,battle:new AttackStats(200,100,0),art:pea.Art);
            field.BattleStorage.Add(new Variety(fast),1);
            var gold = new Variety(field.Crops.Single(c=>c.Icon==ProduceIcon.Carrot),Mutation.GoldRush);
            field.BattleStorage.Add(gold,2);
            var previous = InputSystem.settings.backgroundBehavior;
            mouse = InputSystem.AddDevice<Mouse>();
            void Press(string path) => GameObject.Find(path).GetComponent<Button>().onClick.Invoke();
            try
            {
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                Press("FarmHUD/Tournament");
                Press(Pack+"Seed0/Plus");
                Press(Pack+"Enter");
                Press(Bed+0);
                for (int round=1;round<=10;round++)
                {
                    Assert.AreEqual(round,window.Run.Round);
                    if (round==2)
                    {
                        Assert.IsTrue(window.Run.Buy(0,true));
                        Assert.IsTrue(window.Run.Buy(1,true));
                    }
                    if (round==10) fast.ApplyBalance(pea);
                    Press(Plan+"Fight");
                    Time.timeScale=20;
                    yield return new WaitUntil(()=>window.Run.Phase==BattlePhase.Result);
                    Time.timeScale=1;
                    yield return null;
                    if (round<10) Press(Dialog+"Continue");
                }
                Assert.IsFalse(window.Run.Fight.Won);
                Assert.IsTrue(window.Run.WonTournament);
                Assert.AreEqual(1030,field.Rating);
                Assert.IsTrue(GameObject.Find(Dialog.TrimEnd('/')).GetComponentsInChildren<Text>()
                    .Any(label=>label.text=="Победа в турнире!"));
                yield return Click(Dialog+"Return");
                const string refund = Root+"Modal/Refund/";
                Assert.AreEqual(3,window.Run.ReturnLimit);
                Assert.IsFalse(GameObject.Find(refund+"Confirm").GetComponent<Button>().interactable);
                yield return Click(refund+"Seed1/Plus");
                Assert.AreEqual(1,window.Run.ReturnCount);
                yield return Click(refund+"Seed1/Minus");
                Assert.Zero(window.Run.ReturnCount);
                yield return Click(refund+"Seed1/Plus");
                yield return Click(refund+"Back");
                yield return Click(Dialog+"Return");
                Assert.AreEqual(1,window.Run.ReturnCount);
                yield return Click(refund+"Seed0/Plus");
                yield return Click(refund+"Seed1/Plus");
                Assert.AreEqual(3,window.Run.ReturnCount);
                Assert.IsTrue(GameObject.Find(refund+"Confirm").GetComponent<Button>().interactable);
                Assert.Zero(field.BattleStorage.Total);
                yield return Click(refund+"Confirm");
                Assert.IsNull(field.CurrentTournament);
                Assert.AreEqual(3,field.BattleStorage.Total);
                Assert.AreEqual(2,field.BattleStorage.Slots.Single(s=>s.Variety.Matches(gold)).Count);
            }
            finally
            {
                Time.timeScale=1;
                InputSystem.RemoveDevice(mouse);
                InputSystem.settings.backgroundBehavior=previous;
            }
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
                Assert.IsTrue(window.StorageOpen);
                const string storage = "FarmHUD/Transfer/Panel/";
                yield return Click(storage+"Close");
                field.SeedStorage.Add(new Variety(field.PlantedAt(4).Crop),5);
                var cabbage = field.Crops.Single(c => c.Icon == ProduceIcon.Cabbage);
                var mutant = new Variety(cabbage,"fertility","overexpression");
                field.SeedStorage.Add(mutant,2);
                yield return Click("FarmHUD/BattleStorage");
                yield return Click(storage+"Farm/Seed0/All");
                yield return Click(storage+"Farm/Seed0/All");
                void CheckRing(string path)
                {
                    var colors = GameObject.Find(path).GetComponent<CanvasRenderer>().GetMesh().colors32;
                    foreach (string id in mutant.Mutations)
                        CollectionAssert.Contains(colors,cabbage.MutationPool.Find(id).BedColor);
                }
                CheckRing(storage+"Battle/Seed1/Cabbage/Mutations");
                Assert.AreEqual(7,field.BattleStorage.Total);
                Assert.AreEqual(0,field.Seeds);
                yield return Click(storage+"Battle/Seed1/One");
                Assert.AreEqual(1,field.Seeds);
                yield return Click(storage+"Farm/Seed0/One");
                yield return Click(storage+"Enter");
                CheckRing(Pack+"Seed1/Cabbage/Mutations");
                for(int i=0;i<4;i++) yield return Click(Pack+"Seed0/Plus");
                yield return Click(Pack+"Seed1/Plus");
                Assert.AreEqual(5,window.Run.Packed);
                // Choose a reproducible opponent for the first fight.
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
                Assert.AreEqual(2,field.BattleStorage.Total);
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
                yield return Click(Plan+"Shop/Personal");
                CheckRing(Plan+"Shop/Cabbage/Mutations");
                int mutantIndex=window.Run.PersonalShop.ToList().FindIndex(s=>s?.Variety==mutant);
                yield return Click(Plan+"Shop/Info"+mutantIndex);
                Assert.IsTrue(GameObject.Find(Dialog.TrimEnd('/')).GetComponentsInChildren<Text>()
                    .Any(label=>label.text.Contains(mutant.MutationNames)));
                yield return Click(Dialog+"Back");
                Assert.AreEqual(2,window.Run.RerollPrice);
                yield return Click(Plan+"Shop/Freeze");
                Assert.IsTrue(window.Run.PersonalFrozen);
                Assert.IsFalse(window.Run.Frozen);
                yield return Click(Plan+"Shop/Random");
                var offer = window.Run.Shop[0];
                Assert.AreEqual($"+  {offer.BattleBuyPrice}",
                    GameObject.Find(Plan+"Shop/Buy0").GetComponentInChildren<Text>().text);
                yield return Click(Plan+"Shop/Buy0");
                Assert.AreEqual(9 - offer.BattleBuyPrice, window.Run.Funds);
                Assert.AreEqual(1,window.Run.Packed);
                yield return Click(Bed+12);
                yield return Click(Bed+12);
                Assert.Greater(window.Run.Player[12].Remaining, 0);
                Assert.AreEqual("Продать за 0", GameObject.Find(Plan+"Details/Sell").GetComponentInChildren<Text>().text);
                yield return Click(Plan+"Details/Sell");
                Assert.AreEqual(9 - offer.BattleBuyPrice, window.Run.Funds);
                Assert.IsNull(window.Run.Player[12]);
                yield return Click(Bed+0);
                var plant = window.Run.Player[0];
                int salePrice = plant.Remaining == 0 ? plant.Crop.BattleSellPrice : 0;
                Assert.AreEqual($"Продать за {salePrice}",
                    GameObject.Find(Plan+"Details/Sell").GetComponentInChildren<Text>().text);
                yield return Click(Plan+"Details/Sell");
                Assert.AreEqual(9 - offer.BattleBuyPrice + salePrice, window.Run.Funds);
                Assert.IsNull(window.Run.Player[0]);
                yield return Click(Plan+"Shop/Personal");
                yield return Click(Plan+"Shop/Buy"+mutantIndex);
                Assert.AreSame(mutant,window.Run.Bag.Single().Variety);
                CheckRing(Plan+"Bag/Slot0/Cabbage/Mutations");
                Assert.AreEqual(1,field.BattleStorage.Total);
                yield return Click(Bed+12);
                CheckFrame(12,true);
                yield return Click(Plan+"Exit");
                yield return Click(Dialog+"Leave");
                Assert.IsFalse(window.IsOpen);
                Assert.AreSame(field,controller.State);
                Assert.AreEqual(1,field.BattleStorage.Total);
                Assert.AreEqual(0,field.Harvest);
                Assert.IsNotNull(field.PlantedAt(4));
                field.BattleStorage.Add(mutant,1);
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
                Assert.AreEqual(972,field.Rating);
                Assert.IsTrue(GameObject.Find(Dialog.TrimEnd('/')).GetComponentsInChildren<Text>()
                    .Any(label=>label.text.Contains("Рейтинг 972 (-8)")));
                yield return Click(Dialog+"Return");
                Assert.AreEqual(972,field.Rating);
                Assert.AreEqual(1,field.BattleStorage.Total);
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
