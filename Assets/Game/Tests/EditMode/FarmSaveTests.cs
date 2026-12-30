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
                    battle: new AttackStats(50, 1000, 0, new Ability(BattleAction.Ignite, 2), poison: 3),
                    battleBuyPrice: 7, battleSellPrice: 5),
                ["leaf"] = new("A", 20, 1, 1, 0, battle: new AttackStats(1, 500, 0, new Ability(BattleAction.Armor, 4)),
                    battleBuyPrice: 3)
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

        Tournament CreateTournament(Field field) => CreateTournament(field, _ => 0);

        Tournament CreateTournament(Field field, Func<int,int> roll)
        {
            string file = Path.Combine(directory, "rules.txt");
            File.WriteAllText(file, "slots 4 4 5 5 5 6 6 6 6\nrerolls 1 2 3 4\noffer root\noffer leaf\n" + string.Concat(Enumerable.Range(1, TournamentRules.Rounds).Select(
                round => $"round {round}\nleaf . . .\n. . . .\n. . . .\n. . . .\n")));
            return new Tournament(field, TournamentRules.Read(file, crops), roll);
        }

        Field Load(double offline = 0) => save.Load(Create, CreateTournament, 1, utc.AddSeconds(offline));

        Tournament Enter(Field field, string crop = "root")
        {
            field.BattleStorage.Add(new Variety(crops[crop]), 1);
            var run = CreateTournament(field);
            field.SetTournament(run);
            Assert.IsTrue(run.Pack(field.BattleStorage.Slots[0], true));
            Assert.IsTrue(run.NextRound());
            Assert.IsTrue(run.Plant(run.Bag[0], 4));
            return run;
        }

        [Test]
        public void OtherProfilesReplayTheExactFormationOncePerTournamentAcrossRestarts()
        {
            var author = Create();
            author.BattleStorage.Add(new Variety(crops["root"], Mutation.GoldRush), 1);
            var run = Enter(author);
            Assert.IsEmpty(author.Profile.boards);
            Assert.IsTrue(run.StartFight());
            Assert.IsFalse(run.StartFight());
            run.AdvanceTo(60000);
            Assert.IsTrue(run.NextRound());
            run.Move(4, 7);
            run.StartFight();
            Assert.AreEqual(2, author.Profile.boards.Count);
            Assert.AreEqual(author.Profile.boards[0].runId, author.Profile.boards[1].runId);
            var alternate = FarmSave.ProfileName(new[]{"-farmProfile","2"}, false);
            Assert.AreEqual("farm-2.json", alternate);
            new FarmSave(Path.Combine(directory, alternate), crops).Write(author, 0, utc);

            var field = Create();
            field.Opponents = save.ReadOpponents();
            run = Enter(field);
            Assert.AreEqual(author.Profile.id, run.OpponentId);
            Assert.IsTrue(run.Enemy[4].Variety.IsGolden);
            Assert.IsNull(run.Enemy[7]);
            save.Write(field, 0, utc);
            var loaded = Load();
            loaded.Opponents = save.ReadOpponents();
            Assert.AreEqual(1, loaded.Opponents.Count);
            run = loaded.CurrentTournament;
            Assert.AreEqual(author.Profile.id, run.OpponentId);
            Assert.IsTrue(run.Enemy[4].Variety.IsGolden);
            CollectionAssert.AreEqual(new[]{author.Profile.id}, loaded.Profile.recent);
            run.StartFight();
            run.AdvanceTo(60000);
            Assert.IsTrue(run.NextRound());
            Assert.IsFalse(run.HasPlayerOpponent);
            Assert.AreSame(crops["leaf"], run.Enemy[0].Crop);
            Assert.AreEqual(1000, loaded.Rating);
        }

        [Test]
        public void SelectionRejectsInvalidBoardsSelfAndWrongRoundAndPrefersClosestBand()
        {
            var field = Create();
            var own = Enter(field);
            own.StartFight();
            var snapshot = field.Profile.boards.Single();
            TournamentProfile Candidate(int rating, int round = 1, int balance = 1)
            {
                var copy = snapshot;
                copy.rating = rating;
                copy.round = round;
                copy.balance = balance;
                return new TournamentProfile { boards = { copy } };
            }
            var broken = Candidate(1000);
            var invalid = snapshot;
            invalid.beds = new[]{snapshot.beds[0],snapshot.beds[0]};
            broken.boards[0] = invalid;
            var nearest = Candidate(900);
            var far = Candidate(1300);
            field.Opponents = new[]{field.Profile,broken,Candidate(1000,2),Candidate(1000,1,2),Candidate(1301),far,nearest};
            var run = Enter(field);
            Assert.AreEqual(nearest.id, run.OpponentId);
            Assert.AreEqual(900, run.OpponentRating);
            nearest.boards.Clear();
            Assert.AreEqual(far.id, Enter(field).OpponentId);
            far.boards.Clear();
            Assert.IsFalse(Enter(field).HasPlayerOpponent);
        }

        [Test]
        public void RecentAuthorHasOneTicketEvenWithFiveBoardsAndNewAuthorHasFour()
        {
            var recent = Create();
            for (int i = 0; i < 5; i++) Enter(recent).StartFight();
            var other = Create();
            Enter(other).StartFight();
            var field = Create();
            field.Opponents = new[]{recent.Profile, other.Profile};
            field.Profile.Remember(recent.Profile.id);
            field.BattleStorage.Add(new Variety(crops["root"]),1);
            var limits = new List<int>();
            var run = CreateTournament(field, n => { limits.Add(n); return n == 5 ? 1 : 0; });
            run.Pack(field.BattleStorage.Slots.Single(),true);
            run.NextRound();
            Assert.AreEqual(other.Profile.id, run.OpponentId);
            CollectionAssert.AreEqual(new[]{5,1},limits);
        }

        [Test]
        public void ArchiveAndRecentHistoryStayBounded()
        {
            var field = Create();
            for (int i = 0; i < 7; i++)
            {
                var run = Enter(field);
                run.Move(4, i+5);
                run.StartFight();
            }
            CollectionAssert.AreEqual(new[]{7,8,9,10,11}, field.Profile.boards.Select(s => s.beds[0].cell));
            for (int i = 0; i < 32; i++) field.Profile.Remember(i.ToString());
            Assert.AreEqual(30, field.Profile.recent.Count);
            Assert.AreEqual("2", field.Profile.recent[0]);
        }

        [Test]
        public void PackingIsFreeSurrenderIsChargedOnceAndRatingCannotGoNegative()
        {
            var field = Create();
            Assert.IsTrue(CreateTournament(field).Finish());
            Assert.AreEqual(1000,field.Rating);
            var run = Enter(field);
            Assert.IsTrue(run.Finish());
            Assert.IsFalse(run.Finish());
            Assert.AreEqual(980,field.Rating);
            field.Profile.rating = 3;
            run = Enter(field);
            Assert.AreEqual(3,run.SurrenderCost);
            run.Finish();
            Assert.Zero(field.Rating);
            field.SetTournament(null);
            save.Write(field, 0, utc);
            Assert.Zero(Load().Rating);
        }

        [Test]
        public void VersionFourKeepsCurrentOpponentAndStartsWithFreshRating()
        {
            var field = Create();
            var run = Enter(field);
            run.StartFight();
            save.Write(field, 0, utc);
            File.WriteAllText(path, File.ReadAllText(path).Replace("\"version\":5", "\"version\":4")
                .Replace("\"profile\":", "\"unused\":"));
            field = Load();
            Assert.AreEqual(1000, field.Rating);
            Assert.IsEmpty(field.Profile.boards);
            Assert.AreEqual(BattlePhase.Fighting, field.CurrentTournament.Phase);
            Assert.AreSame(crops["leaf"], field.CurrentTournament.Enemy[0].Crop);
        }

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
            field.BattleStorage.Add(new Variety(crops["leaf"]), 1);
            var run = CreateTournament(field);
            field.SetTournament(run);
            Assert.IsTrue(run.Pack(field.BattleStorage.Slots[0], true));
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
                    File.WriteAllText(path, File.ReadAllText(path).Replace("\"version\":5", "\"version\":1")
                        .Replace("\"shop\":[]", "\"shop\":[\"\",\"\",\"\",\"\",\"\"]")
                        .Replace("\"lives\":2,", ""));
                field = Load();
                run = field.CurrentTournament;
                Assert.AreEqual(BattlePhase.Result, run.Phase);
                Assert.AreEqual(lives, run.Lives);
            }
            Assert.IsFalse(run.NextRound());
            Assert.IsFalse(run.WonTournament);
            Assert.AreEqual(992, field.Rating);
            Assert.IsTrue(run.Finish());
            Assert.AreEqual(992, field.Rating);
        }

        [TestCase(0, true)]
        [TestCase(1, true)]
        [TestCase(2, false)]
        public void LastRoundDefeatDependsOnRemainingLives(int earlyLosses, bool won)
        {
            var field = Create();
            field.BattleStorage.Add(new Variety(crops["leaf"]), 1);
            field.BattleStorage.Add(new Variety(crops["root"]), 1);
            var run = CreateTournament(field);
            field.SetTournament(run);
            foreach (var slot in field.BattleStorage.Slots) Assert.IsTrue(run.Pack(slot, true));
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
            field = Load();
            run = field.CurrentTournament;
            Assert.AreEqual(2 - earlyLosses, run.Lives);
            Assert.AreEqual(won, run.WonTournament);
            Assert.AreEqual(1030 - 5 * earlyLosses, field.Rating);
            Assert.AreEqual(1000, run.StartRating);
            Assert.AreEqual(10, field.Profile.boards.Count);
            Assert.IsTrue(field.Profile.boards.All(s => s.rating == 1000));
            Assert.Zero(run.RoundIncome);
            Assert.IsFalse(run.NextRound());
            Assert.IsTrue(run.Finish());
            Assert.AreEqual(1030 - 5 * earlyLosses, field.Rating);
        }

        [TestCase(4, 1150, 1002)]
        [TestCase(5, 1100, 1004)]
        [TestCase(5, 1000, 1000)]
        [TestCase(5, 900, 996)]
        [TestCase(6, 1000, 1004)]
        [TestCase(6, 800, 998)]
        [TestCase(7, 800, 1002)]
        public void RatingBreakEvenRoundDependsOnOpponentsEvenAfterReload(int last, int rating, int expected)
        {
            var authors = new List<TournamentProfile>();
            for (int i = 1; i <= last; i++)
            {
                var author = Create();
                author.Profile.rating = rating;
                var other = Enter(author,"leaf");
                other.StartFight();
                var snapshot = author.Profile.boards.Single();
                snapshot.round = i;
                author.Profile.boards[0] = snapshot;
                authors.Add(author.Profile);
            }
            var field = Create();
            field.Opponents = authors;
            var run = Enter(field);
            field.BattleStorage.Add(new Variety(crops["leaf"]), 1);
            for (int i = 1; i <= last; i++)
            {
                if (i > 1) Assert.IsTrue(run.NextRound());
                if (i == last - 2)
                {
                    Assert.IsTrue(run.Sell(4));
                    Assert.IsTrue(run.Buy(0, true));
                    Assert.IsTrue(run.Plant(run.Bag[0],4));
                }
                Assert.AreEqual(rating, run.OpponentRating);
                Assert.AreEqual(1000, field.Rating);
                run.StartFight();
                run.AdvanceTo(60000);
                if (i == last - 1)
                {
                    save.Write(field,0,utc);
                    field = Load();
                    field.Opponents = authors;
                    run = field.CurrentTournament;
                }
            }
            Assert.AreEqual(0,run.Lives);
            Assert.AreEqual(expected,field.Rating);
            Assert.IsTrue(authors.All(a => a.rating == rating));
        }

        [Test]
        public void LegacyBagMovesOnlyItsReservedSeedsToBattleStorage()
        {
            var field = Create();
            var variety = new Variety(crops["root"], Mutation.Fertility);
            field.SeedStorage.Add(variety, 3);
            field.BattleStorage.Add(variety, 1);
            var run = CreateTournament(field);
            field.SetTournament(run);
            run.Pack(field.BattleStorage.Slots[0], true);
            save.Write(field, 0, utc);
            var json = File.ReadAllText(path).Replace("\"version\":5", "\"version\":2")
                .Replace("\"battleSeeds\"", "\"unused\"")
                .Replace("\"shop\":[]", "\"shop\":[\"\",\"\",\"\",\"\",\"\"]");
            File.WriteAllText(path, json);
            var loaded = Load();
            Assert.AreEqual(2, loaded.Seeds);
            Assert.AreEqual(1, loaded.BattleStorage.Total);
            Assert.AreEqual(0, loaded.Available(loaded.BattleStorage.Slots.Single()));
            Assert.IsTrue(loaded.CurrentTournament.Bag.Single().Variety.Matches(variety));
        }

        [Test]
        public void PersonalOffersPurchasesAndFreezesSurviveReload()
        {
            var field = Create();
            var variety = new Variety(crops["root"], Mutation.Fertility);
            field.BattleStorage.Add(variety, 4);
            var run = CreateTournament(field);
            field.SetTournament(run);
            run.Pack(field.BattleStorage.Slots[0], true);
            run.NextRound();
            run.Plant(run.Bag[0], 0);
            run.StartFight();
            run.AdvanceTo(50000);
            run.NextRound();
            Assert.IsTrue(run.Reroll());
            Assert.IsTrue(run.Buy(1, true));
            Assert.IsTrue(run.ToggleFreeze(true));
            save.Write(field, 1, utc);
            field = Load();
            run = field.CurrentTournament;
            Assert.AreEqual(2, run.RerollPrice);
            Assert.AreEqual(2, run.Funds);
            Assert.AreEqual(2, field.BattleStorage.Total);
            Assert.IsTrue(run.PersonalFrozen);
            Assert.IsFalse(run.Frozen);
            Assert.IsNull(run.PersonalShop[1]);
            Assert.AreSame(field.BattleStorage.Slots.Single(),run.PersonalShop[2]);
            Assert.IsTrue(run.Bag.Single().Variety.Matches(variety));
            Assert.IsTrue(run.Plant(run.Bag[0], 1));
            Assert.AreEqual(2, field.BattleStorage.Total);
            run.StartFight();
            run.AdvanceTo(50000);
            Assert.IsTrue(run.NextRound());
            Assert.IsFalse(run.PersonalFrozen);
            Assert.IsNull(run.PersonalShop[1]);
            Assert.AreSame(field.BattleStorage.Slots.Single(),run.PersonalShop[2]);
        }

        [Test]
        public void SuspendedTournamentPreservesReservationsCombatAndPurchases()
        {
            var field = Create();
            field.SeedStorage.Add(new Variety(crops["root"]), 3);
            Assert.IsTrue(field.TransferSeeds(field.SeedStorage.Slots[0], 2, true));
            var run = CreateTournament(field);
            field.SetTournament(run);
            for (int i = 0; i < 2; i++) Assert.IsTrue(run.Pack(field.BattleStorage.Slots[0], true));
            save.Write(field, 0, utc);
            field = Load();
            run = field.CurrentTournament;
            Assert.AreEqual(2, run.Selected(field.BattleStorage.Slots[0]));
            Assert.IsFalse(field.TransferSeeds(field.BattleStorage.Slots[0], 1, false));
            Assert.IsTrue(field.TryPlant(0, field.SeedStorage.Slots[0], 1));
            Assert.IsFalse(field.TryPlant(1, field.BattleStorage.Slots[0], 1));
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
            Assert.AreEqual(3, run.Funds);
            Assert.IsFalse(run.Buy(1));
            Assert.IsNull(run.Shop[0]);
            Assert.AreSame(crops["root"], run.Shop[1]);
            Assert.AreEqual(2, run.Packed);
            Assert.IsTrue(run.Plant(run.Bag[0], 0));
            Assert.AreEqual(1, field.BattleStorage.Total);
            Assert.IsTrue(run.Plant(run.Bag[0], 1));
            Assert.AreEqual(0, field.BattleStorage.Total);
            Assert.IsTrue(run.Sell(1));
            Assert.AreEqual(8, run.Funds);
        }
    }
}
