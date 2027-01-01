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
            File.WriteAllText(file, "slots 4 4 5 5 5 6 6 6 6\nrerolls 1 2 3 4\nreturns 1 2 3 4 5 6 7\nlifeReturns 1 2 3\noffer root\noffer leaf\n" + string.Concat(Enumerable.Range(1, TournamentRules.Rounds).Select(
                round => $"round {round}\nleaf . . . .\n. . . . .\n. . . . .\n. . . . .\n. . . . .\n")));
            return new Tournament(field, TournamentRules.Read(file, crops), roll);
        }

        Field Load(double offline = 0) => save.Load(Create, CreateTournament, 1, utc.AddSeconds(offline));

        [Test]
        public void TutorialProgressRoundTripsAndOldFarmsDoNotStartIt()
        {
            var field = Create();
            field.Tutorial = TutorialProgress.Started;
            field.CompleteTutorial(TutorialProgress.Mutation);
            save.Write(field, 1, utc);
            Assert.AreEqual(field.Tutorial, Load().Tutorial);

            var legacy = Legacy(File.ReadAllText(path), 5);
            Assert.AreEqual(TutorialProgress.None,
                FarmSnapshot.Restore(legacy, Create, crops, 1, utc, CreateTournament).Tutorial);
        }

        [Test]
        public void DailyRewardDateAndInventorySurviveRestart()
        {
            Field WithRewards()
            {
                var field = Create();
                field.DailyRewards = Enumerable.Repeat(new DailyReward(true, 2, 2, 2), 7).ToArray();
                return field;
            }
            var farm = WithRewards();
            Assert.IsTrue(farm.TryClaimDailyReward(123, out _));
            save.Write(farm, 1, utc);
            var restored = save.Load(WithRewards, CreateTournament, 2, utc);
            Assert.IsFalse(restored.TryClaimDailyReward(123, out _));
            Assert.AreEqual(2, restored.Seeds);
            Assert.IsTrue(restored.TryClaimDailyReward(124, out _));
            Assert.AreEqual(2, restored.Daily.Streak);
            Assert.AreEqual(4, restored.Seeds);
            var old = FarmSnapshot.Restore(Legacy(File.ReadAllText(path), 5), WithRewards, crops, 2, utc, CreateTournament);
            Assert.AreEqual(1, old.Daily.Day(124));
            Assert.IsTrue(old.Daily.Available(124));
        }

        sealed class TestVideo : IRewardedVideo
        {
            public bool Ready { get; set; } = true;
            internal bool Fail;
            internal Action<bool> Finish;
            public void Show(TvReward reward, Action<bool> finished)
            {
                if (Fail) throw new InvalidOperationException();
                Finish = finished;
            }
        }

        [Test]
        public void TelevisionRequiresConfirmationAndKeepsSeparateLimitsAcrossRestarts()
        {
            var originalClock = FarmClock.UtcNow;
            var now = new DateTime(2026, 12, 31, 22, 59, 59, DateTimeKind.Local);
            try
            {
                FarmClock.UtcNow = () => now.ToUniversalTime();
                var farm = Create();
                var tv = farm.Television;
                var video = new TestVideo();
                void Watch(TvReward choice) => tv.Watch(choice, (_, _) => { });
                Assert.IsFalse(tv.CanWatch(TvReward.Seeds, now));
                tv.Video = video;
                video.Fail = true;
                Watch(TvReward.Clocks);
                Assert.IsFalse(tv.Watching);
                Assert.Zero(tv.ClockViews);
                video.Fail = false;
                Watch(TvReward.Seeds);
                var cancelled = video.Finish;
                Watch(TvReward.Clocks);
                Assert.AreSame(cancelled, video.Finish);
                cancelled(false);
                Watch(TvReward.Clocks);
                cancelled(true);
                Assert.IsTrue(tv.Watching);
                Assert.Zero(farm.Seeds);
                Assert.Zero(farm.Clocks);
                Assert.AreEqual(3, tv.Remaining(TvReward.Seeds, now));
                video.Finish(true);
                video.Finish(true);
                Assert.AreEqual(2, farm.Clocks);
                for (int i = 0; i < 3; i++)
                {
                    if (i > 0)
                    {
                        Watch(TvReward.Clocks);
                        video.Finish(true);
                    }
                    Watch(TvReward.Seeds);
                    video.Finish(true);
                }
                Assert.AreEqual(6, farm.Clocks);
                Assert.That(farm.Seeds, Is.InRange(3, 9));
                Assert.Zero(farm.Daily.Streak);
                Assert.IsTrue(farm.HasChanges);
                save.Write(farm, 1, now.ToUniversalTime());
                var restored = save.Load(Create, CreateTournament, 2, now.ToUniversalTime());
                Assert.AreEqual(farm.Seeds, restored.Seeds);
                Assert.AreEqual(6, restored.Clocks);
                tv = restored.Television;
                tv.Video = video;
                Assert.IsFalse(tv.CanWatch(TvReward.Clocks, now));
                Assert.IsFalse(tv.CanWatch(TvReward.Seeds, now));
                now = now.AddSeconds(1);
                Assert.IsTrue(tv.CanWatch(TvReward.Clocks, now));
                Assert.IsFalse(tv.CanWatch(TvReward.Seeds, now));
                Watch(TvReward.Clocks);
                video.Finish(true);
                Assert.AreEqual(2, tv.Remaining(TvReward.Clocks, now));
                Assert.IsFalse(tv.CanWatch(TvReward.Clocks, now.AddHours(-1)));
                now = now.AddHours(1);
                Assert.IsTrue(tv.CanWatch(TvReward.Seeds, now));
                Assert.Throws<InvalidDataException>(() => tv.Restore(tv.Hour, 4, tv.Day, 1));
            }
            finally { FarmClock.UtcNow = originalClock; }
        }

        internal static string Legacy(string json, int version)
        {
            var data = FarmSnapshot.Decode(json);
            data.version = version;
            if (data.tournament.phase is BattlePhase.Fighting or BattlePhase.Result)
            {
                Array.Resize(ref data.tournament.playerCombat.timers, 16);
                Array.Resize(ref data.tournament.enemyCombat.timers, 16);
            }
            return JsonUtility.ToJson(data);
        }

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
        public void RandomShopDrawsByRemainingCopiesAndReservesFrozenOffersOnce()
        {
            var field = Create();
            var draws = new List<int>();
            bool record = false;
            var run = CreateTournament(field, n =>
            {
                if (!record) return 0;
                draws.Add(n);
                return draws.Count == 1 ? crops["root"].BattlePool : 0;
            });
            field.BattleStorage.Add(new Variety(crops["root"]), 1);
            run.Pack(field.BattleStorage.Slots.Single(), true);
            run.NextRound();
            run.Plant(run.Bag.Single(), 4);
            run.StartFight();
            run.AdvanceTo(60000);
            Assert.IsTrue(run.NextRound());
            record = true;
            Assert.IsTrue(run.Reroll());
            CollectionAssert.AreEqual(new[] {24,23,22,21}, draws);
            CollectionAssert.AreEqual(new[] {crops["leaf"], crops["root"], crops["root"], crops["root"]}, run.Shop);
            record = false;
            Assert.IsTrue(run.Buy(0));
            Assert.IsTrue(run.ToggleFreeze(false));
            run.StartFight();
            run.AdvanceTo(60000);
            draws.Clear();
            record = true;
            Assert.IsTrue(run.NextRound());
            Assert.AreEqual(20, draws[0]);
            Assert.AreSame(crops["leaf"], run.Shop[0]);
        }

        [Test]
        public void SoldOutCropStaysExcludedWhileOtherSeedsRemainAndOldSavesStartFresh()
        {
            crops["root"] = new CropType("Root", 1, 1, 1, 0, battle: new AttackStats(200, 100, 0), battlePool: 1);
            save = new FarmSave(path, crops);
            var field = Create();
            var run = Enter(field);
            run.StartFight();
            run.AdvanceTo(60000);
            Assert.IsTrue(run.NextRound());
            Assert.AreEqual(1, run.Shop.Count(c => c == crops["root"]));
            Assert.IsTrue(run.Buy(0));
            save.Write(field, 1, utc);
            var state = FarmSnapshot.Decode(File.ReadAllText(path)).tournament;
            var resumed = Load().CurrentTournament;
            Assert.IsTrue(resumed.Reroll());
            Assert.IsTrue(resumed.Shop.All(c => c == crops["leaf"]));

            state.purchases = null;
            var legacy = CreateTournament(Create());
            legacy.Restore(state, crops, 12);
            Assert.IsTrue(legacy.Reroll());
            Assert.AreEqual(1, legacy.Shop.Count(c => c == crops["root"]));
        }

        [Test]
        public void RandomShopDepletesAcrossSalesRoundsAndReloadButResetsNextTournament()
        {
            crops["root"] = new CropType("Root", 1, 1, 1, 0, battle: new AttackStats(200, 100, 0), battlePool: 2);
            crops["leaf"] = new CropType("Leaf", 1, 1, 1, 0, battle: new AttackStats(1, 500, 0), battlePool: 0);
            save = new FarmSave(path, crops);
            var field = Create();
            var run = Enter(field);
            field.BattleStorage.Add(new Variety(crops["root"]), 1);
            run.StartFight();
            run.AdvanceTo(60000);
            Assert.IsTrue(run.NextRound());
            Assert.AreEqual(2, run.Shop.Count(c => c != null));
            Assert.IsTrue(run.Buy(0, true));
            Assert.IsTrue(run.Reroll());
            Assert.AreEqual(2, run.Shop.Count(c => c != null));
            Assert.IsTrue(run.Buy(0));
            Assert.IsTrue(run.Plant(run.Bag.Single(), 0));
            Assert.IsTrue(run.Sell(0));
            Assert.IsTrue(run.ToggleFreeze(false));
            save.Write(field, 1, utc);
            run = Load().CurrentTournament;
            run.StartFight();
            run.AdvanceTo(60000);
            Assert.IsTrue(run.NextRound());
            Assert.AreEqual(1, run.Shop.Count(c => c != null));
            Assert.AreSame(crops["root"], run.Shop[1]);
            Assert.IsTrue(run.Reroll());
            Assert.IsTrue(run.Buy(0));
            Assert.IsFalse(run.HasRandomStock);
            long funds = run.Funds;
            Assert.IsFalse(run.Reroll());
            Assert.AreEqual(funds, run.Funds);
            Assert.IsFalse(run.ToggleFreeze(false));
            Assert.IsTrue(run.Finish());
            var fresh = Enter(Create());
            fresh.StartFight();
            fresh.AdvanceTo(60000);
            Assert.IsTrue(fresh.NextRound());
            Assert.AreEqual(2, fresh.Shop.Count(c => c != null));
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
            Assert.Zero(field.BattleStorage.Total);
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
        public void LegacyBattleMovesBothTimersAndRecordedOpponentToTheSameRowAndColumn()
        {
            var field = Create();
            var run = Enter(field);
            Assert.IsTrue(run.Move(4, 15));
            Assert.IsTrue(run.StartFight());
            run.AdvanceTo(350);
            save.Write(field, 0, utc);
            var legacy = JsonUtility.FromJson<FarmSnapshot>(Legacy(File.ReadAllText(path), 5));
            legacy.tournament.enemy[0].cell = 7;
            var timers = legacy.tournament.enemyCombat.timers;
            timers[7] = timers[0];
            timers[0] = default;
            File.WriteAllText(path, JsonUtility.ToJson(legacy));

            var loaded = Load();
            var restored = loaded.CurrentTournament;
            Assert.AreEqual(25, restored.Player.Count);
            Assert.AreEqual(25, restored.Enemy.Count);
            Assert.IsNull(restored.Player[15]);
            Assert.AreEqual(run.Fight.Player[15].Progress, restored.Fight.Player[18].Progress);
            Assert.AreEqual(run.Fight.Enemy[0].Progress, restored.Fight.Enemy[8].Progress);
            Assert.AreSame(crops["root"], loaded.Profile.boards.Single().Resolve(crops)[18].Crop);
            save.Write(loaded, 1, utc);
            Assert.IsNotNull(Load().CurrentTournament.Player[18]);
        }

        [Test]
        public void VersionFourKeepsCurrentOpponentAndStartsWithFreshRating()
        {
            var field = Create();
            var run = Enter(field);
            run.StartFight();
            save.Write(field, 0, utc);
            File.WriteAllText(path, Legacy(File.ReadAllText(path), 4)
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
            File.WriteAllText(path, Legacy(File.ReadAllText(path), 5).Replace("\"clocks\":0,", ""));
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
        public void InterruptedFirstWriteAndCorruptBackupNeverStartAnEmptyFarm()
        {
            var field = Create();
            field.SeedStorage.Add(new Variety(crops["root"]), 7);
            save.Write(field, 0, utc);
            File.Move(path, path + ".tmp");
            var restored = Load();
            Assert.AreEqual(7, restored.Seeds);
            Assert.IsTrue(save.Recovered);
            save.Write(restored, 1, utc);
            Assert.IsFalse(File.Exists(path + ".tmp"));
            Assert.AreEqual(7, Load().Seeds);
            File.WriteAllText(path, "{");
            File.WriteAllText(path + ".bak", "{}");
            Assert.Throws<InvalidDataException>(() => Load());
            Assert.Throws<IOException>(() => save.Write(Create(), 2, utc));
            Assert.AreEqual("{", File.ReadAllText(path));
        }

        [Test]
        public void ChecksumCatchesValidJsonAndStorageFailureRetainsChanges()
        {
            var field = Create();
            field.RestoreProgress(11, 2, 1, 0);
            save.Write(field, 0, utc);
            field.SeedStorage.Add(new Variety(crops["root"]), 2);
            Directory.CreateDirectory(path + ".tmp");
            Assert.Catch<Exception>(() => save.Write(field, 1, utc));
            Assert.IsTrue(field.HasChanges);
            Directory.Delete(path + ".tmp");
            save.Write(field, 1, utc);
            File.WriteAllText(path, File.ReadAllText(path).Replace("\"coins\":11", "\"coins\":99"));
            Assert.AreEqual(11, Load().Coins);
            Assert.IsTrue(save.Recovered);
        }

        [Test]
        public void PlayerPathWithForwardSlashesDoesNotListOwnFarmAsOpponent()
        {
            save.Write(Create(), 0, utc);
            var player = new FarmSave(path.Replace('\\', '/'), crops);
            Assert.IsEmpty(player.ReadOpponents());
        }

        [Test]
        public void MissingContentNeverRollsBackToAnOlderFarm()
        {
            var field = Create();
            save.Write(field, 0, utc);
            field.SeedStorage.Add(new Variety(crops["leaf"]), 4);
            save.Write(field, 1, utc);
            string original = File.ReadAllText(path);
            crops.Remove("leaf");
            Assert.Throws<NotSupportedException>(() => Load());
            Assert.Throws<IOException>(() => save.Write(Create(), 2, utc));
            Assert.AreEqual(original, File.ReadAllText(path));
        }

        [Test]
        public void OldProfileSurvivesNewCatalogEntriesAndInvalidTime()
        {
            var field = Create();
            field.Profile.rating = 1543;
            field.SeedStorage.Add(new Variety(crops["root"], Mutation.Fertility), 2);
            save.Write(field, 0, utc);
            string legacy = Legacy(File.ReadAllText(path), 5);
            File.WriteAllText(path, legacy);
            crops = new Dictionary<string, CropType> {
                ["new"] = new("A", 10, 1, 1, 0), ["leaf"] = crops["leaf"], ["root"] = crops["root"]
            };
            save = new FarmSave(path, crops);
            var restored = Load();
            Assert.AreEqual(field.Profile.id, restored.Profile.id);
            Assert.AreEqual(1543, restored.Rating);
            Assert.AreSame(crops["root"], restored.SeedStorage.Slots.Single().Variety.Crop);
            Assert.Throws<IOException>(() => save.Write(restored, double.NaN, utc));
            Assert.Throws<IOException>(() => save.Write(restored, 1, default));
            Assert.AreEqual(legacy, File.ReadAllText(path));
            restored.BattleStorage.Add(new Variety(crops["new"]), 3);
            save.Write(restored, 1, utc);
            Assert.AreEqual(legacy, File.ReadAllText(path + ".bak"));
            restored = Load();
            Assert.AreEqual(3, restored.BattleStorage.Total);
            Assert.AreEqual(Mutation.Fertility, restored.SeedStorage.Slots.Single().Variety.Mutations.Single());
            Assert.Throws<InvalidDataException>(() => FarmClock.Offline(long.MaxValue, utc));
            Assert.Zero(FarmClock.Offline(utc.AddDays(1).Ticks, utc));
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
                    File.WriteAllText(path, Legacy(File.ReadAllText(path), 1)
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
            Assert.AreEqual(2,run.ReturnLimit);
            Assert.IsFalse(run.Finish());
            foreach (var seed in run.Spent) Assert.IsTrue(run.SelectReturn(seed,true));
            Assert.IsTrue(run.Finish());
            Assert.AreEqual(2,field.BattleStorage.Total);
            Assert.AreEqual(1030 - 5 * earlyLosses, field.Rating);
        }

        [Test]
        public void LeagueRewardsSurviveResultReloadAndDemotion()
        {
            Field Ranked()
            {
                var field = Create();
                field.Leagues = new[]
                {
                    new League(1, "A", LeagueIcon.Seed, 0, 1, 0, 0, null, 0),
                    new League(2, "B", LeagueIcon.Sprout, 1020, 2, 5, 1, crops["root"], 3),
                    new League(3, "C", LeagueIcon.Bud, 1035, 3, 10, 2, crops["leaf"], 5)
                };
                return field;
            }

            var field = Ranked();
            field.Place(0, new Variety(crops["root"]), FarmClock.Seconds);
            var run = Enter(field);
            for (int round = 1; round <= 10; round++)
            {
                if (round > 1) Assert.IsTrue(run.NextRound());
                Assert.IsTrue(run.StartFight());
                run.AdvanceTo(60000);
            }
            Assert.AreEqual(1035, field.Rating);
            Assert.AreEqual(30, run.GrowthMinutes);
            Assert.AreEqual(1, field.Progress(0, FarmClock.Seconds));
            Assert.AreEqual(8, field.Seeds);
            Assert.AreEqual(8, run.LeagueSeeds.Total);
            Assert.AreEqual(6, field.Profile.leagueAwards);
            save.Write(field, FarmClock.Seconds, utc);
            field = save.Load(Ranked, CreateTournament, 1, utc);
            run = field.CurrentTournament;
            Assert.AreEqual(30, run.GrowthMinutes);
            Assert.AreEqual(8, run.LeagueSeeds.Total);
            Assert.AreEqual(6, field.Profile.leagueAwards);
            Assert.AreEqual(8, field.Seeds);
            Assert.IsTrue(run.SelectReturn(run.Spent[0], true));
            Assert.IsTrue(run.Finish());
            field.SetTournament(null);
            var surrender = Enter(field);
            Assert.IsTrue(surrender.Finish());
            Assert.Zero(surrender.GrowthMinutes);
            Assert.AreEqual("A", field.CurrentLeague.Name);
            field.Profile.rating = 1035;
            field.GrantLeagueSeeds();
            Assert.AreEqual(8, field.Seeds);
        }

        [Test]
        public void PerfectRunReturnsChosenPersonalSeedsOnlyOnceAcrossRestarts()
        {
            var field = Create();
            var run = Enter(field);
            var mutant = new Variety(crops["root"], Mutation.Fertility, Mutation.GoldRush);
            field.BattleStorage.Add(mutant,1);
            field.BattleStorage.Add(new Variety(crops["leaf"]),7);
            for (int round=1;round<=10;round++)
            {
                if (round>1) Assert.IsTrue(run.NextRound());
                if (round==2)
                {
                    Assert.IsTrue(run.Buy(0,true));
                    Assert.IsTrue(run.Plant(run.Bag.Single(),1));
                }
                if (round==3) Assert.IsTrue(run.Buy(0));
                for (int i=0;i<run.PersonalShop.Count;i++) run.Buy(i,true);
                Assert.Zero(run.ReturnLimit);
                Assert.IsFalse(run.SelectReturn(run.Spent[0],true));
                Assert.IsTrue(run.StartFight());
                run.AdvanceTo(60000);
                Assert.IsTrue(run.Fight.Won);
            }
            Assert.Zero(field.BattleStorage.Total);
            Assert.AreEqual(9,run.Spent.Sum(s=>s.Count));
            Assert.AreEqual(8,run.ReturnLimit);
            Assert.IsTrue(run.SelectReturn(run.Spent[1],true));
            Assert.IsFalse(run.SelectReturn(run.Spent[1],true));
            Assert.IsFalse(run.SelectReturn(run.Bag[0],true));
            save.Write(field,1,utc);
            field = Load();
            run = field.CurrentTournament;
            Assert.AreEqual(1,run.ReturnCount);
            Assert.AreEqual(1,run.Returning(run.Spent[1]));
            Assert.IsFalse(run.Finish());
            for (int i=0;i<7;i++) Assert.IsTrue(run.SelectReturn(run.Spent[2],true));
            Assert.IsFalse(run.SelectReturn(run.Spent[0],true));
            Assert.IsTrue(run.Finish());
            Assert.IsFalse(run.Finish());
            field.SetTournament(null);
            save.Write(field,1,utc);
            field = Load();
            Assert.IsNull(field.CurrentTournament);
            Assert.AreEqual(1035,field.Rating);
            Assert.AreEqual(8,field.BattleStorage.Total);
            Assert.IsTrue(field.BattleStorage.Slots.Single(s=>s.Variety.Crop==crops["root"]).Variety.Matches(mutant));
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
            Assert.AreEqual(expected>1000 ? 1 : 0,run.ReturnLimit);
            if (expected>1000)
            {
                Assert.IsTrue(run.SelectReturn(run.Spent[1],true));
                Assert.IsFalse(run.SelectReturn(run.Spent[0],true));
            }
            Assert.IsTrue(run.Finish());
            Assert.AreEqual(expected>1000 ? 1 : 0,field.BattleStorage.Total);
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
            var json = Legacy(File.ReadAllText(path), 2)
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
        public void LegacyRunOnlyTracksNewWithdrawalsEvenWhenPurchasesMergeWithReservedSeeds()
        {
            var field = Create();
            field.BattleStorage.Add(new Variety(crops["root"]),3);
            var run = CreateTournament(field);
            Assert.IsTrue(run.Pack(field.BattleStorage.Slots[0],true));
            Assert.IsTrue(run.Pack(field.BattleStorage.Slots[0],true));
            Assert.IsTrue(run.NextRound());
            Assert.IsTrue(run.Plant(run.Bag[0],0));
            var state = run.Capture(run.Rules.Ids);
            state.spent = null;
            run = CreateTournament(field);
            run.Restore(state,crops,9);
            Assert.IsEmpty(run.Spent);
            Assert.IsTrue(run.StartFight());
            run.AdvanceTo(60000);
            Assert.IsTrue(run.NextRound());
            Assert.IsTrue(run.Buy(0));
            Assert.IsTrue(run.Plant(run.Bag.Single(),1));
            Assert.IsEmpty(run.Spent);
            Assert.IsTrue(run.StartFight());
            run.AdvanceTo(60000);
            Assert.IsTrue(run.NextRound());
            Assert.IsTrue(run.Buy(0,true));
            Assert.IsTrue(run.Plant(run.Bag.Single(),2));
            Assert.AreEqual(1,run.Spent.Single().Count);
            Assert.AreEqual(1,run.FromFarm(run.Bag.Single()));
            Assert.AreEqual(1,field.BattleStorage.Total);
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
            Assert.AreEqual(2,run.Spent.Single().Count);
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
