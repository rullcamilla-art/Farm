using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Farm.Tests
{
    public abstract class IsolatedFarmTests
    {
        [SetUp]
        public void DisablePlayerSave() => FarmController.SavePathOverride = "";

        [TearDown]
        public void RestorePlayerPath() => FarmController.SavePathOverride = null;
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

        [UnityTest]
        public IEnumerator SecondFarmSeesTheFirstPlayersBoardAndRating()
        {
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            var first = Object.FindAnyObjectByType<FarmController>();
            var id = first.State.Profile.id;
            first.State.BattleStorage.Add(first.State.PlantedAt(9), 1);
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
            second.BattleStorage.Add(second.PlantedAt(9), 1);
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
            var crop = field.PlantedAt(9).Crop;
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
            Assert.IsTrue(game.State.TryHarvest(9, Time.realtimeSinceStartupAsDouble));
            yield return null;
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            game = Object.FindAnyObjectByType<FarmController>();
            Assert.IsTrue(game.State.IsEmpty(9));
            Assert.IsNull(game.transform.GetChild(9).GetComponentInChildren<CropView>());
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
            Assert.IsTrue(game.State.TryHarvest(6, Time.realtimeSinceStartupAsDouble));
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
            field.BattleStorage.Add(field.PlantedAt(9), 1);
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
