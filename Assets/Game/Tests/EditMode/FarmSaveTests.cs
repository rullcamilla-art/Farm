using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Farm.Tests
{
    public class FarmSaveTests
    {
        readonly DateTime utc = new(2026, 12, 29, 0, 0, 0, DateTimeKind.Utc);
        string directory, path;
        Dictionary<string, CropType> crops;
        FarmSave save;

        [SetUp]
        public void Setup()
        {
            directory = Directory.CreateDirectory(Path.Combine(Application.temporaryCachePath, Guid.NewGuid().ToString("N"))).FullName;
            path = Path.Combine(directory, "farm.json");
            var pool = new MutationPool(new Mutation(Mutation.GoldRush, "Gold", 1, 100, 0, saleMultiplier: 2),
                new Mutation(Mutation.Fertility, "More", 1, 100, 1));
            crops = new Dictionary<string, CropType>
            {
                ["root"] = new("A", 10, 2, 1, 0, mutationPool: pool, fruitPrice: 40,
                    battle: new AttackStats(50, 1000, 0, new Ability(BattleAction.Ignite, 2), poison: 3)),
                ["leaf"] = new("A", 20, 1, 1, 0, battle: new AttackStats(1, 500, 0, new Ability(BattleAction.Armor, 4)))
            };
            save = new FarmSave(path, crops);
        }

        [TearDown]
        public void Cleanup() => Directory.Delete(directory, true);

        Field Create()
        {
            var field = new Field(4);
            foreach (var crop in crops.Values) field.RegisterCrop(crop);
            field.ApplyLevels(new long[] { 0, 2, 10 });
            field.Effects = (new PeriodicStats(1, 300, 3), new PeriodicStats(1, 500, 4));
            return field;
        }

        Tournament CreateTournament(Field field)
        {
            string file = Path.Combine(directory, "rules.txt");
            File.WriteAllText(file, "price root 2\nprice leaf 3\n" + string.Concat(Enumerable.Range(1, TournamentRules.Rounds).Select(
                round => $"round {round}\nleaf . . .\n. . . .\n. . . .\n. . . .\n")));
            return new Tournament(field.SeedStorage, TournamentRules.Read(file, crops), _ => 0, field.Effects);
        }

        Field Load(double offline = 0) => save.Load(Create, CreateTournament, 1, utc.AddSeconds(offline));

        [Test]
        public void ClockAdvanceAndOfflineGrowthBothCountAfterReload()
        {
            crops["root"].ApplyBalance(new CropType("A", 1800, 2, 1, 0));
            var field = Create();
            field.Place(0, new Variety(crops["root"]), 0);
            field.RestoreProgress(0, 0, 1, 0);
            Assert.IsTrue(field.TryUseClock(0, 60));
            save.Write(field, 60, utc);
            var restored = Load(120);
            Assert.AreEqual(0, restored.Clocks);
            Assert.AreEqual(1020, restored.RemainingSeconds(0, 1), .00001);
            Assert.IsFalse(restored.TryHarvest(0, 1020));
            Assert.IsTrue(restored.TryHarvest(0, 1021));
        }

        [Test]
        public void ClocksAndRipenedPlantPersistAndOlderFarmsStartWithNoClocks()
        {
            var field = Create();
            var plant = new Variety(crops["root"]);
            field.Place(0, plant, 0);
            field.FruitStorage.Add(plant, 1);
            Assert.IsTrue(field.TrySellFruit(field.FruitStorage.Slots[0]));
            save.Write(field, 1, utc);
            File.WriteAllText(path, File.ReadAllText(path).Replace("\"clocks\":0,", ""));
            field = Load();
            Assert.AreEqual(0, field.Clocks);
            Assert.IsTrue(field.TryBuyClock());
            Assert.IsTrue(field.TryBuyClock());
            Assert.IsTrue(field.TryUseClock(0, 1));
            save.Write(field, 1, utc);
            var restored = Load();
            Assert.AreEqual(1, restored.Clocks);
            Assert.AreEqual(38, restored.Coins);
            Assert.IsTrue(restored.TryHarvest(0, 1));
        }

        [Test]
        public void FarmRestoresIdentitiesResourcesAndGrowthAcrossClockChanges()
        {
            Assert.IsNull(Load());
            var field = Create();
            var gold = new Variety(crops["root"], Mutation.GoldRush, Mutation.Fertility);
            field.PlaceRipe(0, gold);
            field.PlaceRipe(1, gold);
            field.PlaceRipe(2, new Variety(crops["leaf"]));
            Assert.IsTrue(field.TryCross(0, 1, 100, out _));
            Assert.IsTrue(field.TrySellFruit(field.FruitStorage.Slots[0]));
            Assert.IsTrue(field.TryPlant(1, field.SeedStorage.Slots[0], 100));
            save.Write(field, 102, utc);
            var restored = Load(3);
            Assert.AreEqual(2, restored.Experience);
            Assert.AreEqual(2, restored.Level);
            Assert.AreEqual(2, restored.Brushes);
            Assert.AreEqual(80, restored.Coins);
            Assert.AreEqual(3, restored.Harvest);
            Assert.IsTrue(restored.FruitStorage.Slots.Single().Variety.IsGolden);
            Assert.IsTrue(restored.SeedStorage.Slots.Single().Variety.Matches(gold));
            Assert.IsTrue(restored.IsEmpty(0));
            Assert.IsTrue(restored.PlantedAt(1).Matches(gold));
            Assert.AreSame(crops["leaf"], restored.PlantedAt(2).Crop);
            Assert.AreEqual(1, restored.Progress(2, 1));
            Assert.AreEqual(.5, restored.Progress(1, 1), .00001);
            Assert.AreEqual(.2, Load(-10).Progress(1, 1), .00001);
            Assert.IsTrue(Load(8).TryHarvest(1, 1));
            Assert.IsTrue(restored.TryBuyBrush());
            Assert.IsTrue(restored.HasChanges);
        }

        [Test]
        public void BackupSurvivesRecoveryAndFutureVersionsStayUntouched()
        {
            var field = Create();
            field.SeedStorage.Add(new Variety(crops["root"]), 2);
            save.Write(field, 0, utc);
            field.SeedStorage.Add(new Variety(crops["leaf"]), 1);
            save.Write(field, 0, utc);
            string backup = File.ReadAllText(path + ".bak");
            File.WriteAllText(path, File.ReadAllText(path).Replace("leaf", "unknown"));
            var recovered = Load();
            Assert.AreEqual(2, recovered.Seeds);
            Assert.IsTrue(save.Recovered);
            save.Write(recovered, 1, utc);
            Assert.AreEqual(backup, File.ReadAllText(path + ".bak"));
            Assert.AreEqual(2, Load().Seeds);
            File.WriteAllText(path, "{");
            Assert.AreEqual(2, Load().Seeds);
            File.WriteAllText(path, "{\"version\":99}");
            Assert.Throws<NotSupportedException>(() => Load());
            Assert.AreEqual("{\"version\":99}", File.ReadAllText(path));
        }

        [Test]
        public void MissingTournamentRulesCannotBeMistakenForFirstLaunch()
        {
            var field = Create();
            field.SeedStorage.Add(new Variety(crops["root"]), 1);
            field.SetTournament(CreateTournament(field));
            save.Write(field, 0, utc);
            Assert.Throws<FileNotFoundException>(() =>
                save.Load(Create, _ => throw new FileNotFoundException(), 1, utc));
            Assert.AreEqual(BattlePhase.Packing, Load().CurrentTournament.Phase);
        }

        [Test]
        public void DefeatInOldSaveAndReloadedResultsCostOneLifeEach()
        {
            var field = Create();
            field.SeedStorage.Add(new Variety(crops["leaf"]), 1);
            var run = CreateTournament(field);
            field.SetTournament(run);
            Assert.IsTrue(run.Pack(field.SeedStorage.Slots[0], true));
            for (int lives = 2; lives >= 0; lives--)
            {
                Assert.IsTrue(run.NextRound());
                if (lives == 2) Assert.IsTrue(run.Plant(run.Bag[0], 0));
                Assert.IsTrue(run.StartFight());
                run.AdvanceTo(50000);
                Assert.Zero(run.Fight.EnemyHp);
                Assert.Zero(run.Fight.PlayerHp);
                save.Write(field, 1, utc);
                if (lives == 2)
                    File.WriteAllText(path, File.ReadAllText(path).Replace("\"version\":2", "\"version\":1")
                        .Replace("\"lives\":2,", ""));
                field = Load();
                run = field.CurrentTournament;
                Assert.AreEqual(BattlePhase.Result, run.Phase);
                Assert.AreEqual(lives, run.Lives);
            }
            Assert.IsFalse(run.NextRound());
            Assert.IsFalse(run.WonTournament);
        }

        [TestCase(0, true)]
        [TestCase(1, true)]
        [TestCase(2, false)]
        public void LastRoundDefeatDependsOnRemainingLives(int earlyLosses, bool won)
        {
            var field = Create();
            field.SeedStorage.Add(new Variety(crops["leaf"]), 1);
            field.SeedStorage.Add(new Variety(crops["root"]), 1);
            var run = CreateTournament(field);
            field.SetTournament(run);
            foreach (var slot in field.SeedStorage.Slots) Assert.IsTrue(run.Pack(slot, true));
            for (int i = 1; i <= 10; i++)
            {
                Assert.IsTrue(run.NextRound());
                if (i == 1) Assert.IsTrue(run.Plant(run.Bag[0], 0));
                if (i == earlyLosses + 1) Assert.IsTrue(run.Plant(run.Bag[0], 1));
                if (i == 10) Assert.IsTrue(run.Sell(1));
                Assert.IsTrue(run.StartFight());
                run.AdvanceTo(50000);
                Assert.AreEqual(i > earlyLosses && i < 10, run.Fight.Won);
            }
            save.Write(field, 1, utc);
            run = Load().CurrentTournament;
            Assert.AreEqual(2 - earlyLosses, run.Lives);
            Assert.AreEqual(won, run.WonTournament);
            Assert.Zero(run.RoundIncome);
            Assert.IsFalse(run.NextRound());
        }

        [Test]
        public void SuspendedTournamentPreservesReservationsCombatAndPurchases()
        {
            var field = Create();
            field.SeedStorage.Add(new Variety(crops["root"]), 3);
            var run = CreateTournament(field);
            field.SetTournament(run);
            for (int i = 0; i < 2; i++) Assert.IsTrue(run.Pack(field.SeedStorage.Slots[0], true));
            save.Write(field, 0, utc);
            field = Load();
            run = field.CurrentTournament;
            Assert.AreEqual(2, run.Selected(field.SeedStorage.Slots[0]));
            Assert.IsTrue(field.TryPlant(0, field.SeedStorage.Slots[0], 1));
            Assert.IsFalse(field.TryPlant(1, field.SeedStorage.Slots[0], 1));
            Assert.IsTrue(run.NextRound());
            Assert.IsTrue(run.Plant(run.Bag[0], 3));
            Assert.IsTrue(run.StartFight());
            run.AdvanceTo(1650);
            save.Write(field, 1, utc);
            var restored = Load(86400);
            var resumed = restored.CurrentTournament;
            Assert.AreEqual(BattlePhase.Fighting, resumed.Phase);
            Assert.AreEqual(1650, resumed.Fight.ElapsedMs);
            Assert.AreEqual(1, restored.Progress(0, 1));
            Assert.AreEqual(3, resumed.Fight.Enemy.Poison.Points);
            Assert.AreEqual(2, resumed.Fight.Enemy.Burn.Points);
            Assert.AreEqual(4, resumed.Fight.Enemy.Armor);
            Assert.AreEqual(run.Fight.Player[3].Progress, resumed.Fight.Player[3].Progress);
            for (int t = 1700; t <= 6000; t += 100)
            {
                run.AdvanceTo(t);
                resumed.AdvanceTo(t);
                Assert.AreEqual(run.Fight.EnemyHp, resumed.Fight.EnemyHp);
            }
            Assert.IsTrue(resumed.CanAdvance);
            save.Write(restored, 1, utc);
            field = Load();
            run = field.CurrentTournament;
            Assert.IsTrue(run.NextRound());
            Assert.IsTrue(run.Buy(0));
            save.Write(field, 1, utc);
            field = Load();
            run = field.CurrentTournament;
            Assert.IsTrue(run.Shopping);
            Assert.AreEqual(8, run.Funds);
            Assert.IsNull(run.Shop[0]);
            Assert.AreSame(crops["root"], run.Shop[1]);
            Assert.AreEqual(2, run.Packed);
            Assert.IsTrue(run.Plant(run.Bag[0], 0));
            Assert.AreEqual(1, field.Seeds);
            Assert.IsTrue(run.Plant(run.Bag[0], 1));
            Assert.AreEqual(0, field.Seeds);
        }
    }
}
