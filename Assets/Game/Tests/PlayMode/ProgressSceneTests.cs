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
    public abstract class IsolatedFarmTests
    {
        protected bool playTutorial;

        [SetUp]
        public void DisablePlayerSave()
        {
            FarmController.SavePathOverride = "";
            playTutorial = false;
            SceneManager.sceneLoaded += SkipIntroForSandbox;
        }

        void SkipIntroForSandbox(Scene scene, LoadSceneMode mode)
        {
            if (!playTutorial && scene.name == "Farm")
                Object.FindAnyObjectByType<FarmController>()?.State?.CompleteTutorial(TutorialProgress.Skipped);
        }

        [TearDown]
        public void RestorePlayerPath()
        {
            SceneManager.sceneLoaded -= SkipIntroForSandbox;
            FarmController.SavePathOverride = null;
        }
    }

    public class ProgressSceneTests : IsolatedFarmTests
    {
        const string Stage = "FarmHUD/Battle/Stage/";
        string directory;

        [SetUp]
        public void Prepare()
        {
            directory = Directory.CreateDirectory(Path.Combine(Application.temporaryCachePath,
                System.Guid.NewGuid().ToString("N"))).FullName;
            FarmController.SavePathOverride = Path.Combine(directory, "farm.json");
        }

        [TearDown]
        public void Cleanup()
        {
            FarmController.BalancePathOverride = null;
            Time.timeScale = 1;
            var game = Object.FindAnyObjectByType<FarmController>();
            if (game) game.enabled = false;
            Directory.Delete(directory, true);
        }

        static void Press(string path)
        {
            var button = GameObject.Find(path).GetComponent<Button>();
            Assert.IsTrue(button.interactable, path);
            button.onClick.Invoke();
        }

        static void CheckFightHint()
        {
            static Rect Bounds(string path)
            {
                var rect = (RectTransform)GameObject.Find(path).transform;
                var corners = new Vector3[4];
                rect.GetWorldCorners(corners);
                return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            }

            var hint = Bounds("FarmHUD/Tutorial/Instruction");
            var clock = Bounds(Stage + "Fighting/Clock");
            var health = Bounds(Stage + "Arena/Health1");
            Assert.AreEqual(clock.center.x, hint.center.x, 1f);
            Assert.AreEqual(clock.width, hint.width, 1f);
            Assert.Greater(hint.yMin, Bounds(Stage + "Fighting/Clock/Medal").yMax);
            Assert.Less(hint.yMax, Bounds(Stage).yMax);
            Assert.Less(hint.xMax, health.xMin);
        }

        [UnityTest]
        public IEnumerator LeagueWindowShowsFiveEmblemsAndTracksTheCurrentRating()
        {
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            var field = Object.FindAnyObjectByType<FarmController>().State;
            var hud = Object.FindAnyObjectByType<FarmHud>();
            const string entry = "FarmHUD/Leagues";
            const string panel = "FarmHUD/LeagueWindow/Panel";
            Assert.AreEqual(field.CurrentLeague.Name, GameObject.Find(entry + "/Label").GetComponent<Text>().text);
            Press(entry);
            yield return null;
            Assert.IsTrue(hud.BlocksField(Vector2.zero));
            var badges = GameObject.Find(panel).GetComponentsInChildren<GardenGraphic>()
                .Where(g => g.shape == GardenGraphic.Shape.League).ToArray();
            Assert.AreEqual(5, badges.Length);
            CollectionAssert.AreEqual(field.Leagues.Select(l => (int)l.Icon), badges.Select(b => b.variant));
            Assert.IsTrue(badges.All(b => b.rectTransform.rect.width >= 60));
            field.Profile.rating = field.Leagues[4].Threshold;
            field.GrantLeagueSeeds();
            hud.Refresh();
            yield return null;
            Assert.IsTrue(GameObject.Find(panel).GetComponentsInChildren<Text>().Any(t => t.text == "Вы в высшей лиге"));
            Press(panel + "/Close");
            yield return null;
            Assert.IsNull(GameObject.Find(panel));
            Assert.AreEqual(field.CurrentLeague.Name, GameObject.Find(entry + "/Label").GetComponent<Text>().text);
        }

        [UnityTest]
        public IEnumerator LevelBarOpensLiveUnlockListAndBlocksField()
        {
            const string panel = "FarmHUD/LevelWindow/Panel/";
            var mouse = InputSystem.AddDevice<Mouse>();
            var background = InputSystem.settings.backgroundBehavior;
            try
            {
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                yield return SceneManager.LoadSceneAsync("Farm");
                yield return null;
                var game = Object.FindAnyObjectByType<FarmController>();
                var hud = Object.FindAnyObjectByType<FarmHud>();
                var field = game.State;
                var center = Camera.main.WorldToScreenPoint(game.transform.GetChild(0).position);
                yield return Click(mouse, "FarmHUD/Level");
                Assert.IsTrue(hud.BlocksField(center));
                ScrollRect List() => GameObject.Find(panel + "Scroll").GetComponent<ScrollRect>();
                string Unlocks(int level) => List().content.Find($"Level{level}/Unlocks").GetComponent<Text>().text;
                Assert.AreEqual(field.MaxLevel, List().content.childCount);
                foreach (var crop in field.Crops)
                    StringAssert.Contains(crop.Name, Unlocks(crop.UnlockLevel));
                StringAssert.Contains("+5", Unlocks(5));
                StringAssert.Contains("+7", Unlocks(11));
                StringAssert.Contains("Компостер", Unlocks(7));
                StringAssert.Contains("ур. 2", Unlocks(9));
                StringAssert.Contains("ур. 3", Unlocks(11));
                StringAssert.Contains("ур. 4", Unlocks(14));
                StringAssert.Contains("ур. 5", Unlocks(17));
                List().verticalNormalizedPosition = 0;
                yield return null;
                Assert.IsTrue(game.LoadBalance(BalanceTables.DirectoryFor(Application.dataPath, true)));
                yield return null;
                Assert.AreEqual(0, List().verticalNormalizedPosition, .01f);
                yield return Click(mouse, panel + "Close");
                Assert.IsFalse(hud.BlocksField(center));
                field.RestoreProgress(0, 0, 0, 1000000);
                hud.Refresh();
                yield return Click(mouse, "FarmHUD/Level");
                Assert.AreEqual(0, List().verticalNormalizedPosition, .01f);
                StringAssert.Contains("Максимум", GameObject.Find(panel + "Current/Label").GetComponent<Text>().text);
                hud.CloseStorage();
                Assert.IsFalse(hud.BlocksField(center));
            }
            finally
            {
                InputSystem.settings.backgroundBehavior = background;
                InputSystem.RemoveDevice(mouse);
            }
        }

        [UnityTest]
        public IEnumerator GroupPurchaseSharesBudgetAndResetsBetweenTrades()
        {
            const string panel = "FarmHUD/Market/Window/Panel/";
            string Item(int number) => panel + $"Catalog/Viewport/Content/Row{number}/Item";
            string Price() => GameObject.Find(panel + "Details/Price").GetComponent<Text>().text;
            var mouse = InputSystem.AddDevice<Mouse>();
            var background = InputSystem.settings.backgroundBehavior;
            try
            {
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                yield return SceneManager.LoadSceneAsync("Farm");
                yield return null;
                var game = Object.FindAnyObjectByType<FarmController>();
                var field = game.State;
                field.RestoreProgress(95, 0, 0, 20);
                Object.FindAnyObjectByType<FarmHud>().Refresh();
                yield return Click(mouse, "FarmHUD/Market/Shop");
                yield return Click(mouse, panel + "Details/Group");
                var trade = GameObject.Find(panel + "Details/Trade").GetComponent<Button>();
                Assert.IsFalse(trade.interactable);
                Assert.IsNull(GameObject.Find(Item(3) + "/Plus"));
                yield return Click(mouse, Item(1) + "/Plus");
                yield return Click(mouse, Item(2) + "/All");
                Assert.AreEqual("90", Price());
                Assert.IsFalse(GameObject.Find(Item(1) + "/Plus").GetComponent<Button>().interactable);
                yield return Click(mouse, panel + "Details/Clear");
                Assert.AreEqual("0", Price());
                yield return Click(mouse, Item(1) + "/Plus");
                yield return Click(mouse, Item(1) + "/Plus");
                yield return Click(mouse, Item(2) + "/Plus");
                Assert.AreEqual("30", Price());
                GameObject.Find(panel + "Catalog").GetComponentInChildren<ScrollRect>().verticalNormalizedPosition = 0;
                yield return null;
                yield return Click(mouse, Item(field.Crops.Count + 1) + "/Plus");
                yield return Click(mouse, Item(field.Crops.Count + 2) + "/All");
                Assert.AreEqual("95", Price());
                yield return Click(mouse, Item(field.Crops.Count + 2) + "/Minus");
                Assert.AreEqual("94", Price());
                Assert.IsTrue(trade.interactable);
                Press(panel + "Details/Trade");
                Assert.AreEqual(1, field.Coins);
                Assert.AreEqual(3, field.Seeds);
                Assert.AreEqual(1, field.Brushes);
                Assert.AreEqual(14, field.Clocks);
                Assert.IsFalse(trade.interactable);
                Assert.AreEqual("0", Price());
                Press(Item(field.Crops.Count + 2) + "/Plus");
                Press(panel + "Sell");
                Press(panel + "Buy");
                Assert.IsFalse(GameObject.Find(Item(1)).transform.Find("Plus").gameObject.activeInHierarchy);
                Press(panel + "Details/Group");
                Assert.AreEqual("0", Price());
                Press(Item(field.Crops.Count + 2) + "/Plus");
                Assert.AreEqual("1", Price());
                Assert.IsTrue(game.LoadBalance(BalanceTables.DirectoryFor(Application.dataPath, true)));
                Assert.IsFalse(trade.interactable);
                Assert.AreEqual("0", Price());
            }
            finally
            {
                InputSystem.settings.backgroundBehavior = background;
                InputSystem.RemoveDevice(mouse);
            }
        }

        [UnityTest]
        public IEnumerator HandbookShowsAllEntriesAndKeepsSelectionOnBalanceRefresh()
        {
            const string entry = "FarmHUD/Handbook";
            const string panel = "FarmHUD/HandbookWindow/Panel/";
            const string details = panel + "Details/";
            var mouse = InputSystem.AddDevice<Mouse>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var background = InputSystem.settings.backgroundBehavior;
            try
            {
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                yield return SceneManager.LoadSceneAsync("Farm");
                yield return null;
                var game = Object.FindAnyObjectByType<FarmController>();
                var hud = Object.FindAnyObjectByType<FarmHud>();
                var crops = game.State.Crops.OrderBy(c => c.UnlockLevel).ToArray();
                var pool = crops[0].MutationPool;
                var center = Camera.main.WorldToScreenPoint(game.transform.GetChild(0).position);
                Assert.IsTrue(hud.BlocksField(GameObject.Find(entry).transform.position));
                yield return Click(mouse, entry);
                Assert.IsTrue(hud.BlocksField(center));
                int index = 0;
                foreach (string id in pool.Ids)
                {
                    yield return Click(mouse, panel + "List/Item" + index++);
                    Assert.IsTrue(GameObject.Find(details).GetComponentsInChildren<Text>()
                        .Any(t => t.text == pool.Find(id).DisplayName));
                    Assert.IsNotEmpty(GameObject.Find(details + "Effect").GetComponent<Text>().text);
                    for (int i = 0; i < crops.Length; i++)
                    {
                        string value = GameObject.Find(details + "Chance" + i + "/Value").GetComponent<Text>().text;
                        Assert.AreEqual(crops[i].CanInherit(id), value.EndsWith("%"), id + " " + crops[i].Name);
                    }
                }
                yield return Click(mouse, panel + "Plants");
                var scroll = GameObject.Find(panel + "List/Scroll").GetComponent<ScrollRect>();
                Assert.AreEqual(crops.Length, scroll.content.childCount);
                scroll.verticalNormalizedPosition = 0;
                yield return null;
                yield return Click(mouse, panel + "List/Scroll/Viewport/Content/Item" + (crops.Length - 1));
                bool LastPlantSelected() => GameObject.Find(details).GetComponentsInChildren<Text>()
                    .Any(t => t.text == crops.Last().Name);
                Assert.IsTrue(LastPlantSelected());
                Assert.IsTrue(game.LoadBalance(BalanceTables.DirectoryFor(Application.dataPath, true)));
                yield return null;
                Assert.IsTrue(LastPlantSelected());
                yield return Click(mouse, panel + "Mutations");
                Assert.IsNotNull(GameObject.Find(details + "Effect"));
                yield return Click(mouse, panel + "Close");
                Assert.IsFalse(hud.BlocksField(center));
                Assert.IsNotNull(GameObject.Find(entry));
                yield return Click(mouse, entry);
                Assert.IsTrue(hud.BlocksField(center));
                // The test coroutine resumes after Update. Poll Escape in the same input frame.
                keyboard.MakeCurrent();
                InputState.Change(keyboard, new KeyboardState(Key.Escape), InputUpdateType.Dynamic);
                Assert.IsTrue(Keyboard.current.escapeKey.wasPressedThisFrame, "Escape input");
                game.SendMessage("Update");
                InputState.Change(keyboard, new KeyboardState(), InputUpdateType.Dynamic);
                yield return null;
                Assert.IsNull(GameObject.Find(details));
                Assert.IsFalse(hud.BlocksField(center));
            }
            finally
            {
                InputSystem.settings.backgroundBehavior = background;
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
            }
        }

        [UnityTest]
        public IEnumerator TelevisionOpensWithoutAdsAndBlocksPlots()
        {
            const string entry = "FarmHUD/Television";
            const string panel = "FarmHUD/TelevisionMenu/Panel/";
            var mouse = InputSystem.AddDevice<Mouse>();
            var background = InputSystem.settings.backgroundBehavior;
            try
            {
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                yield return SceneManager.LoadSceneAsync("Farm");
                yield return null;
                var game = Object.FindAnyObjectByType<FarmController>();
                var hud = Object.FindAnyObjectByType<FarmHud>();
                var field = game.State;
                int clocks = field.Clocks;
                var center = Camera.main.WorldToScreenPoint(game.transform.GetChild(0).position);
                Assert.IsNotNull(GameObject.Find("Field/Television").GetComponent<MeshRenderer>());
                Assert.IsFalse(hud.BlocksField(center));
                Assert.IsTrue(hud.BlocksField(GameObject.Find(entry).transform.position));
                yield return Click(mouse, entry);
                Assert.IsTrue(hud.BlocksField(center));
                Assert.IsFalse(GameObject.Find(panel + "Seeds/Watch").GetComponent<Button>().interactable);
                Assert.IsFalse(GameObject.Find(panel + "Clocks/Watch").GetComponent<Button>().interactable);
                StringAssert.Contains("недоступна", GameObject.Find(panel + "Info").GetComponent<Text>().text);
                yield return Click(mouse, panel + "Seeds/Watch");
                yield return Click(mouse, panel + "Clocks/Watch");
                Assert.AreEqual(clocks, field.Clocks);
                Assert.Zero(field.Seeds);
                yield return Click(mouse, panel + "Close");
                Assert.IsFalse(hud.BlocksField(center));
                Assert.IsNotNull(GameObject.Find(entry));
            }
            finally
            {
                InputSystem.settings.backgroundBehavior = background;
                InputSystem.RemoveDevice(mouse);
            }
        }

        static IEnumerator Click(Mouse mouse, string path)
        {
            var input = new MouseState { position = GameObject.Find(path).transform.position };
            InputState.Change(mouse, input, InputUpdateType.Dynamic);
            InputState.Change(mouse, input.WithButton(MouseButton.Left), InputUpdateType.Dynamic);
            yield return null;
            InputState.Change(mouse, input.WithButton(MouseButton.Left, false), InputUpdateType.Dynamic);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator DailyRewardsRequireAClickAndRefreshAtLocalMidnight()
        {
            const string entry = "FarmHUD/DailyRewards";
            const string panel = "FarmHUD/DailyCalendar/Panel/";
            var originalClock = FarmClock.UtcNow;
            var now = new System.DateTime(2026, 12, 31, 23, 59, 59, System.DateTimeKind.Local);
            var mouse = InputSystem.AddDevice<Mouse>();
            var background = InputSystem.settings.backgroundBehavior;
            IEnumerator Click(string path) => ProgressSceneTests.Click(mouse, path);
            try
            {
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                FarmClock.UtcNow = () => now.ToUniversalTime();
                yield return SceneManager.LoadSceneAsync("Farm");
                yield return null;
                var field = Object.FindAnyObjectByType<FarmController>().State;
                var schedule = Enumerable.Range(1, 7).Select(day => new DailyReward(day % 2 == 1, 2, 3, 4)).ToArray();
                field.DailyRewards = schedule;
                bool AlertVisible() => GameObject.Find(entry).transform.Find("Available").gameObject.activeInHierarchy;
                Assert.IsTrue(AlertVisible());
                yield return Click(entry);
                for (int day = 1; day <= 7; day++)
                    Assert.IsNotNull(GameObject.Find(panel + "Day" + day));
                Assert.Zero(field.Seeds);
                Assert.Zero(field.Harvest);
                yield return Click(panel + "Claim");
                Assert.AreEqual(2, field.Seeds);
                StringAssert.Contains(field.SeedStorage.Slots[0].Variety.Crop.Name,
                    GameObject.Find(panel + "Info").GetComponent<Text>().text);
                Assert.IsNull(GameObject.Find(panel + "Claim"));
                yield return Click(panel + "Done");
                Assert.IsFalse(AlertVisible());
                yield return SceneManager.LoadSceneAsync("Farm");
                yield return null;
                field = Object.FindAnyObjectByType<FarmController>().State;
                field.DailyRewards = schedule;
                Assert.AreEqual(2, field.Seeds);
                Assert.AreEqual(FarmClock.LocalDay, field.Daily.LastDate);
                Assert.IsFalse(AlertVisible());
                yield return Click(entry);
                Assert.IsNull(GameObject.Find(panel + "Claim"));
                now = now.AddSeconds(1);
                yield return null;
                yield return null;
                int clocks = field.Clocks;
                yield return Click(panel + "Claim");
                Assert.AreEqual(2, field.Daily.Streak);
                Assert.AreEqual(clocks + 2, field.Clocks);
                yield return Click(panel + "Close");
                Assert.AreEqual(field.Clocks.ToString(), GameObject.Find("FarmHUD/Clock/Count").GetComponent<Text>().text);
                Assert.IsNotNull(GameObject.Find(entry));
            }
            finally
            {
                FarmClock.UtcNow = originalClock;
                InputSystem.RemoveDevice(mouse);
                InputSystem.settings.backgroundBehavior = background;
            }
        }

        [UnityTest]
        public IEnumerator GuidedFarmAndThreeFightsAwardSeedsExactlyOnce()
        {
            playTutorial = true;
            var mouse = InputSystem.AddDevice<Mouse>();
            var background = InputSystem.settings.backgroundBehavior;
            FarmController game = null;
            FarmTutorial guide = null;
            IEnumerator Load()
            {
                yield return SceneManager.LoadSceneAsync("Farm");
                yield return null;
                yield return null;
                game = Object.FindAnyObjectByType<FarmController>();
                guide = Object.FindAnyObjectByType<FarmTutorial>();
            }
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
            Vector2 Bed(int index) => Camera.main.WorldToScreenPoint(game.transform.GetChild(index).position);
            try
            {
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                yield return Load();
                Assert.AreEqual(15, game.State.Clocks);
                Assert.IsTrue(game.State.Guided);
                Assert.GreaterOrEqual(guide.AllowedPlot, 0);
                yield return Click(Bed(guide.AllowedPlot == 1 ? 4 : 1));
                yield return Click(GameObject.Find("FarmHUD/Market/Shop").transform.position);
                Assert.Zero(game.State.Harvest);
                Assert.IsFalse(guide.transform.Find("Market/Window").gameObject.activeSelf, "Открылся магазин вне шага торговли");
                int rating = game.State.Rating;
                bool restartedFarm = false, restartedBattle = false;
                int fights = 0, rewardBefore = 0;
                string lastStep = "";
                int repetitions = 0;
                for (int step = 0; step < 90 && game.State.Guided; step++)
                {
                    var field = game.State;
                    var run = field.CurrentTournament;
                    string current = $"{guide.AllowedTarget?.name} {guide.AllowedPlot} {field.Coins} {field.Seeds} {run?.Packed} {run?.Round} {field.Clocks}";
                    repetitions = current == lastStep ? repetitions + 1 : 0;
                    lastStep = current;
                    Assert.Less(repetitions, 4, current + " " + GameObject.Find("FarmHUD/Tutorial/Instruction/Label").GetComponent<Text>().text);
                    if (!restartedFarm && field.Clocks == 14)
                    {
                        restartedFarm = true;
                        yield return Load();
                        Assert.AreEqual(14, game.State.Clocks);
                        continue;
                    }
                    if (run?.Phase == BattlePhase.Fighting)
                    {
                        fights++;
                        CheckFightHint();
                        Assert.AreEqual(3, run.RoundLimit);
                        Assert.AreEqual(fights, run.Round);
                        Assert.AreEqual(fights, run.Enemy.Count(f => f != null));
                        if (fights == 1)
                        {
                            Assert.AreEqual(3, run.Player.Count(f => f?.Crop.Icon == ProduceIcon.Pea));
                            Assert.AreEqual(2, run.Player.Count(f => f?.Crop.Icon == ProduceIcon.Carrot));
                            const string speed = Stage + "Fighting/Speed/";
                            var normal = GameObject.Find(speed + "Speed2").GetComponent<GardenGraphic>().color;
                            var faster = GameObject.Find(speed + "Speed3").GetComponent<GardenGraphic>();
                            Assert.AreNotEqual(normal, faster.color);
                            yield return Click(faster.rectTransform.TransformPoint(faster.rectTransform.rect.center));
                            Assert.AreEqual(normal, faster.color);
                        }
                        if (fights == 2) Assert.IsTrue(run.Frozen);
                        if (fights == 3) Assert.AreEqual(1, run.Rerolls);
                        Time.timeScale = 100;
                        for (int frame = 0; frame < 250 && run.Phase == BattlePhase.Fighting; frame++) yield return null;
                        Time.timeScale = 1;
                        Assert.AreEqual(BattlePhase.Result, run.Phase);
                        Assert.IsTrue(run.Fight.Won);
                        yield return null;
                        var hint = (RectTransform)guide.transform.Find("Tutorial/Instruction");
                        Assert.AreEqual(0, hint.anchoredPosition.x, .01f);
                        Assert.AreEqual(Vector3.one, hint.localScale);
                        continue;
                    }
                    if (!restartedBattle && run?.Round == 2 && run.Packed == 1)
                    {
                        restartedBattle = true;
                        yield return Load();
                        continue;
                    }
                    if (run?.Round == 3 && run.Phase == BattlePhase.Result) rewardBefore = field.Seeds;
                    if (guide.AllowedPlot >= 0) yield return Click(Bed(guide.AllowedPlot));
                    else
                    {
                        var target = guide.AllowedTarget;
                        string text = GameObject.Find("FarmHUD/Tutorial/Instruction/Label").GetComponent<Text>().text;
                        Assert.IsTrue(target && target.gameObject.activeInHierarchy, text);
                        Assert.IsTrue(target.GetComponent<Button>().IsInteractable(), text);
                        yield return Click(target.TransformPoint(target.rect.center));
                    }
                }
                Assert.IsTrue(restartedFarm && restartedBattle);
                Assert.AreEqual(3, fights);
                Assert.AreEqual(11, game.State.Clocks);
                Assert.AreEqual(rewardBefore + 8, game.State.Seeds);
                yield return Load();
                Assert.AreEqual(rewardBefore + 8, game.State.Seeds);
                Assert.GreaterOrEqual(game.State.SeedStorage.Slots.Where(s => s.Variety.Crop.Icon == ProduceIcon.Pea).Sum(s => s.Count), 3);
                Assert.GreaterOrEqual(game.State.SeedStorage.Slots.Where(s => s.Variety.Crop.Icon == ProduceIcon.Carrot).Sum(s => s.Count), 5);
                Assert.IsTrue(game.State.HasTutorial(TutorialProgress.Graduated));
                Assert.IsNull(game.State.CurrentTournament);
                Assert.AreEqual(rating, game.State.Rating);
                Assert.IsEmpty(game.State.Profile.boards);
                Assert.IsFalse(game.State.Guided);
            }
            finally
            {
                InputSystem.settings.backgroundBehavior = background;
                InputSystem.RemoveDevice(mouse);
            }
        }

        [UnityTest]
        public IEnumerator SkippingTutorialPersistsAcrossReload()
        {
            playTutorial = true;
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            Press("FarmHUD/Tutorial/Instruction/Continue");
            yield return null;
            Press("FarmHUD/Tutorial/Instruction/Skip");
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            var field = Object.FindAnyObjectByType<FarmController>().State;
            Assert.IsTrue(field.HasTutorial(TutorialProgress.Skipped));
            Assert.IsNull(GameObject.Find("FarmHUD/Tutorial"));
        }

        [UnityTest]
        public IEnumerator DocumentF5RetriesStartupAndKeepsTheLastValidCatalogDuringTournament()
        {
            string vault = BalanceTables.DirectoryFor(Application.dataPath, true);
            foreach (string name in BalanceSource.Markdown.Keys)
            {
                string path = Path.Combine(directory, name);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.Copy(Path.Combine(vault, name), path);
            }
            FarmController.BalancePathOverride = directory;
            string plants = Path.Combine(directory, BalanceTables.Plants);
            var lines = File.ReadAllLines(plants);
            int row = System.Array.FindIndex(lines, line => line.Contains("carrot"));
            string[] plantHeaders = lines.First(line => line.Contains("Время роста, с")).Split('|');
            void Edit(string value, string header = "Время роста, с")
            {
                int column = System.Array.FindIndex(plantHeaders, cell => cell.Trim() == header);
                var cells = lines[row].Split('|');
                cells[column] = value;
                lines[row] = string.Join("|", cells);
                File.WriteAllLines(plants, lines);
            }
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var background = InputSystem.settings.backgroundBehavior;
            IEnumerator F5()
            {
                InputState.Change(keyboard, new KeyboardState(Key.F5), InputUpdateType.Dynamic);
                yield return null;
                InputState.Change(keyboard, new KeyboardState(), InputUpdateType.Dynamic);
                yield return null;
            }
            try
            {
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                Edit("oops");
                yield return SceneManager.LoadSceneAsync("Farm");
                yield return null;
                var game = Object.FindAnyObjectByType<FarmController>();
                Assert.IsNull(game.State);
                game.SendMessage("OnApplicationPause", true);
                Assert.IsFalse(File.Exists(FarmController.SavePathOverride));
                Edit("371");
                yield return F5();
                game.State.CompleteTutorial(TutorialProgress.Skipped);
                var crop = game.State.PlantedAt(4).Crop;
                Assert.AreEqual(371, crop.GrowthSeconds);
                Edit("377");
                Edit("11", "Вес семени в компостере");
                string humus = Path.Combine(directory, BalanceTables.HumusFile);
                string effects = File.ReadAllText(humus);
                string Growth(int percent) => System.Text.RegularExpressions.Regex.Replace(
                    effects, @"\|\s*30\s*\|", $"| {percent} |");
                File.WriteAllText(humus, Growth(42));
                string leagues = Path.Combine(directory, BalanceTables.Leagues);
                var leagueRows = File.ReadAllLines(leagues);
                int farmer = System.Array.FindIndex(leagueRows, line => line.Split('|').ElementAtOrDefault(1)?.Trim() == "2");
                var headers = leagueRows.First(line => line.Contains("Рейтинг от")).Split('|');
                void EditLeague(string threshold)
                {
                    var cells = leagueRows[farmer].Split('|');
                    cells[System.Array.FindIndex(headers, cell => cell.Trim() == "Рейтинг от")] = threshold;
                    cells[System.Array.FindIndex(headers, cell => cell.Trim() == "Лига")] = "Новая лига";
                    leagueRows[farmer] = string.Join("|", cells);
                    File.WriteAllLines(leagues, leagueRows);
                }
                EditLeague("1000");
                string composter = Path.Combine(directory, BalanceTables.ComposterFile);
                File.WriteAllText(composter, File.ReadAllText(composter).Replace("| 17 | 1500 |", "| 17 | 1750 |"));
                yield return F5();
                Assert.AreEqual(377, crop.GrowthSeconds);
                var rules = game.State.Composter.Rules;
                Assert.AreEqual(11, rules.Weight(new Variety(crop), CompostKind.Seed));
                Assert.AreEqual(42, rules.Growth);
                Assert.AreEqual(1750, rules.Tiers[4].Price);
                Assert.AreEqual("Новая лига", GameObject.Find("FarmHUD/Leagues/Label").GetComponent<Text>().text);
                int seeds = game.State.Seeds;
                EditLeague("0");
                yield return F5();
                Assert.AreEqual("Новая лига", game.State.CurrentLeague.Name);
                StringAssert.Contains(BalanceTables.Leagues, GameObject.Find("FarmHUD/Hint/Label").GetComponent<Text>().text);
                EditLeague("1000");
                yield return F5();
                Assert.AreEqual(seeds, game.State.Seeds);
                rules = game.State.Composter.Rules;
                File.WriteAllText(humus, Growth(101));
                yield return F5();
                Assert.AreSame(rules, game.State.Composter.Rules);
                StringAssert.Contains(BalanceTables.HumusFile, GameObject.Find("FarmHUD/Hint/Label").GetComponent<Text>().text);
                File.WriteAllText(humus, effects);
                Edit("-1");
                yield return F5();
                Assert.AreEqual(377, crop.GrowthSeconds);
                StringAssert.Contains($"Растения.md, строка {row + 1}", GameObject.Find("FarmHUD/Hint/Label").GetComponent<Text>().text);
                game.State.BattleStorage.Add(new Variety(crop), 1);
                Press("FarmHUD/Tournament");
                Edit("389");
                yield return F5();
                Assert.AreEqual(377, crop.GrowthSeconds);
                yield return SceneManager.LoadSceneAsync("Farm");
                yield return null;
                game = Object.FindAnyObjectByType<FarmController>();
                Assert.NotNull(game.State.CurrentTournament);
                Edit("391");
                yield return F5();
                Assert.AreEqual(389, game.State.PlantedAt(4).Crop.GrowthSeconds);
            }
            finally
            {
                InputSystem.settings.backgroundBehavior = background;
                InputSystem.RemoveDevice(keyboard);
            }
        }

        [UnityTest]
        public IEnumerator FarmExpandsFromTheBottomAndReportsBothUnlocks()
        {
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            var game = Object.FindAnyObjectByType<FarmController>();
            var hud = Object.FindAnyObjectByType<FarmHud>();
            var field = game.State;
            var plots = Enumerable.Range(0, field.Count);
            int Locks() => plots.Count(i => GameObject.Find($"FarmHUD/PlotLock{i}"));
            float Height(int i) => Camera.main.WorldToScreenPoint(game.transform.GetChild(i).position).y;
            Assert.AreEqual(0, plots.OrderBy(Height).First());
            Assert.AreEqual(12, Locks());
            Assert.IsFalse(field.IsLocked(1));
            Assert.IsFalse(field.IsLocked(4));
            hud.ChooseSeed(10);
            Assert.IsFalse(hud.WindowOpenForTutorial);
            hud.Guide(field, 10, FarmClock.Seconds);
            StringAssert.Contains("уровне 5", GameObject.Find("FarmHUD/Hint/Label").GetComponent<Text>().text);
            foreach (var (plot, xp, added, total) in new[] { (1, 240, 5, 9), (4, 5462, 7, 16) })
            {
                field.RestoreProgress(0, 3, 0, xp);
                Assert.IsTrue(field.TryHarvest(plot, FarmClock.Seconds, out var result));
                hud.ShowHarvest(result);
                yield return null;
                StringAssert.Contains($"+{added} грядок", GameObject.Find("FarmHUD/Storage/Panel/Experience").GetComponent<Text>().text);
                Assert.AreEqual(16 - total, Locks());
                hud.CloseStorage();
            }
            Assert.IsTrue(field.CanPlant(15));
            Assert.AreEqual(17, field.Crops.Single(c => c.Icon == ProduceIcon.HotPepper).UnlockLevel);
        }

        [UnityTest]
        public IEnumerator FocusAndPauseFlushBeforeLateUpdateAndRestartAdvancesGrowth()
        {
            var clock = FarmClock.UtcNow;
            var utc = clock();
            try
            {
                FarmClock.UtcNow = () => utc;
                yield return SceneManager.LoadSceneAsync("Farm");
                yield return null;
                var game = Object.FindAnyObjectByType<FarmController>();
                var field = game.State;
                var seed = new Variety(field.PlantedAt(4).Crop, Mutation.GoldRush);
                field.SeedStorage.Add(seed, 3);
                game.SendMessage("OnApplicationFocus", false);
                Assert.AreEqual(3, FarmSnapshot.Decode(File.ReadAllText(FarmController.SavePathOverride)).seeds[0].count);
                game.SendMessage("OnApplicationFocus", true);
                Assert.IsTrue(field.TryPlant(0, field.SeedStorage.Slots[0], FarmClock.Seconds));
                game.SendMessage("OnApplicationPause", true);
                Assert.IsFalse(field.HasChanges);
                game.SendMessage("OnApplicationPause", false);
                game.enabled = false;
                utc = utc.AddDays(3);
                yield return SceneManager.LoadSceneAsync("Farm");
                yield return null;
                var restored = Object.FindAnyObjectByType<FarmController>().State;
                Assert.AreEqual(2, restored.Seeds);
                Assert.IsTrue(restored.PlantedAt(0).IsGolden);
                Assert.AreEqual(1, restored.Progress(0, FarmClock.Seconds));
            }
            finally { FarmClock.UtcNow = clock; }
        }

        [UnityTest]
        public IEnumerator PackedPathsLoadViaUnityWebRequest()
        {
            string vault = BalanceTables.DirectoryFor(Application.dataPath, true);
            Directory.CreateDirectory(Path.Combine(directory, BalanceTables.Folder));
            foreach (var pair in BalanceSource.Markdown)
                File.Copy(Path.Combine(vault, pair.Key), Path.Combine(directory, BalanceTables.Folder, pair.Value));
            File.Copy(Path.Combine(Application.streamingAssetsPath, TournamentRules.FileName),
                Path.Combine(directory, TournamentRules.FileName));
            var source = new BalanceSource();
            string error = null;
            yield return source.Fetch(new System.Uri(directory).AbsoluteUri, reason => error = reason);
            Assert.IsNull(error);
            var local = BalanceSource.Local(vault, Application.streamingAssetsPath);
            foreach (string name in BalanceSource.Markdown.Keys) CollectionAssert.AreEqual(local[name], source[name]);
            CollectionAssert.AreEqual(local[TournamentRules.FileName], source[TournamentRules.FileName]);
        }

        [UnityTest]
        public IEnumerator SecondFarmSeesTheFirstPlayersBoardAndRating()
        {
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            var first = Object.FindAnyObjectByType<FarmController>();
            var id = first.State.Profile.id;
            first.State.BattleStorage.Add(first.State.PlantedAt(4), 1);
            Press("FarmHUD/Tournament");
            Press(Stage + "Packing/Seed0/Plus");
            yield return null;
            Press(Stage + "Packing/Enter");
            Press(Stage + "Arena/Player/Bed12");
            yield return null;
            Press(Stage + "Planning/Fight");
            yield return null;
            first.enabled = false;
            FarmController.SavePathOverride = Path.Combine(directory,"farm-2.json");
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            var second = Object.FindAnyObjectByType<FarmController>().State;
            Assert.AreNotEqual(id, second.Profile.id);
            second.BattleStorage.Add(second.PlantedAt(4), 1);
            Press("FarmHUD/Tournament");
            Press(Stage + "Packing/Seed0/Plus");
            yield return null;
            Press(Stage + "Packing/Enter");
            Assert.AreEqual(id, second.CurrentTournament.OpponentId);
            Assert.IsNotNull(second.CurrentTournament.Enemy[12]);
            Assert.AreEqual("Игрок 1000", GameObject.Find(Stage + "Arena/Health1/Label").GetComponent<Text>().text);
        }

        [UnityTest]
        public IEnumerator RestartShowsFarmThenResumesCombatEvenWithNoSeeds()
        {
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            var game = Object.FindAnyObjectByType<FarmController>();
            var field = game.State;
            var crop = field.PlantedAt(4).Crop;
            field.SeedStorage.Add(new Variety(crop, Mutation.GoldRush), 2);
            Object.FindAnyObjectByType<FarmHud>().ChooseSeed(0);
            Press("FarmHUD/Storage/Panel/Plant");
            Assert.IsTrue(field.TransferSeeds(field.SeedStorage.Slots[0],1,true));
            Press("FarmHUD/Tournament");
            Press(Stage + "Packing/Seed0/Plus");
            yield return null;
            Press(Stage + "Packing/Enter");
            Press(Stage + "Arena/Player/Bed4");
            yield return null;
            Assert.AreEqual(0, field.Seeds);
            Time.timeScale = 0;
            Press(Stage + "Planning/Fight");
            field.CurrentTournament.AdvanceTo(7345);
            yield return null;
            Assert.IsTrue(File.Exists(FarmController.SavePathOverride));
            int hp = field.CurrentTournament.Fight.EnemyHp;
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            var window = Object.FindAnyObjectByType<TournamentWindow>();
            game = Object.FindAnyObjectByType<FarmController>();
            Assert.IsFalse(window.IsOpen);
            Assert.AreEqual(0, game.State.Seeds);
            Assert.IsTrue(game.State.PlantedAt(0).IsGolden);
            Assert.IsNotNull(game.transform.GetChild(0).GetComponentInChildren<CropView>());
            Assert.AreEqual(7345, game.State.CurrentTournament.Fight.ElapsedMs);
            Press("FarmHUD/Tournament");
            Assert.AreEqual(BattlePhase.Fighting, window.Run.Phase);
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            game = Object.FindAnyObjectByType<FarmController>();
            Assert.IsTrue(game.State.TryHarvest(4, Time.realtimeSinceStartupAsDouble));
            yield return null;
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            game = Object.FindAnyObjectByType<FarmController>();
            Assert.IsTrue(game.State.IsEmpty(4));
            Assert.IsNull(game.transform.GetChild(4).GetComponentInChildren<CropView>());
            Assert.Greater(game.State.Experience, 0);
            Press("FarmHUD/Tournament");
            window = Object.FindAnyObjectByType<TournamentWindow>();
            Assert.AreEqual(BattlePhase.Fighting, window.Run.Phase);
            Assert.AreEqual(hp, window.Run.Fight.EnemyHp);
            Assert.AreEqual(7345, window.Run.Fight.ElapsedMs);
            Assert.IsTrue(window.Run.Player[4].Variety.IsGolden);
            Assert.IsNotNull(GameObject.Find(Stage + "Fighting/Clock"));
            Time.timeScale = 1;
            yield return null;
            yield return null;
            Assert.Greater(window.Run.Fight.ElapsedMs, 7345);
        }

        [UnityTest]
        public IEnumerator DamagedSaveWithoutBackupIsNotOverwrittenByStartingPlants()
        {
            string path = FarmController.SavePathOverride;
            File.WriteAllText(path, "{");
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            var game = Object.FindAnyObjectByType<FarmController>();
            Assert.IsTrue(game.State.TryHarvest(1, Time.realtimeSinceStartupAsDouble));
            yield return null;
            game.enabled = false;
            Assert.AreEqual("{", File.ReadAllText(path));
        }

        [UnityTest]
        public IEnumerator ReservedSeedsStayInBagUntilExplicitExit()
        {
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            var field = Object.FindAnyObjectByType<FarmController>().State;
            field.BattleStorage.Add(field.PlantedAt(4), 1);
            Press("FarmHUD/Tournament");
            Press(Stage + "Packing/Seed0/Plus");
            yield return null;
            Press(Stage + "Packing/Enter");
            yield return null;
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            var hud = Object.FindAnyObjectByType<FarmHud>();
            Press("FarmHUD/BattleStorage");
            var button = GameObject.Find("FarmHUD/Transfer/Panel/Battle/Seed0/One").GetComponent<Button>();
            Assert.IsFalse(button.interactable);
            hud.CloseStorage();
            Press("FarmHUD/Tournament");
            Press(Stage + "Planning/Exit");
            Press(Stage + "Modal/Dialog/Leave");
            yield return null;
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            field = Object.FindAnyObjectByType<FarmController>().State;
            Assert.IsNull(field.CurrentTournament);
            Assert.AreEqual(980, field.Rating);
            StringAssert.Contains("Рейтинг 980",GameObject.Find("FarmHUD/Tournament/Label").GetComponent<Text>().text);
            Assert.AreEqual(1, field.Available(field.BattleStorage.Slots[0]));
        }
    }
}
