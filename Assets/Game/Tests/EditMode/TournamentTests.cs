using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Farm.Tests
{
    public class TournamentTests
    {
        Dictionary<string, CropType> crops;
        (PeriodicStats burn, PeriodicStats poison) effects;
        Storage farm;
        TournamentRules rules;
        Tournament run;

        [SetUp]
        public void Setup()
        {
            farm = new Storage();
            crops = AssetDatabase.FindAssets("t:Crop", new[] { "Assets/Game" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<Crop>(AssetDatabase.GUIDToAssetPath(guid)))
                .ToDictionary(crop => crop.Id, crop => crop.CreateType());
            var balance = BalanceTables.Read(BalanceTables.DirectoryFor(Application.dataPath, true), crops);
            balance.ApplyDefinitions();
            effects = (balance.Burn, balance.Poison);
            farm.Add(new Variety(crops["carrot"]), 5);
            farm.Add(new Variety(crops["cabbage"], "gold_rush"), 2);
            rules = TournamentRules.Read(Path.Combine(Application.streamingAssetsPath, TournamentRules.FileName), crops);
            run = new Tournament(farm, rules, n => n == 100 ? 99 : 0, effects);
        }

        [Test]
        public void SeedReturnsStartAtAdjustedRatingThresholdAndUseBothTables()
        {
            var lines = File.ReadAllLines(Path.Combine(Application.streamingAssetsPath,TournamentRules.FileName));
            int rounds = System.Array.FindIndex(lines,s=>s.StartsWith("returns "));
            int lives = System.Array.FindIndex(lines,s=>s.StartsWith("lifeReturns "));
            lines[rounds] = "returns 1 2 3 4 5 6 7";
            lines[lives] = "lifeReturns 1 2 3";
            var config = TournamentRules.Parse(lines,crops);
            Assert.Zero(config.SeedReturns(5,0,0));
            Assert.AreEqual(1,config.SeedReturns(6,0,0));
            Assert.AreEqual(2,config.SeedReturns(7,0,0));
            Assert.AreEqual(3,config.SeedReturns(6,6,0));
            Assert.AreEqual(1,config.SeedReturns(7,-6,0));
            for (int i=0;i<=3;i++) Assert.AreEqual(5+i,config.SeedReturns(10,0,i));
            lines[rounds] = "returns 1 1 2 2 3 3 4";
            lines[lives] = "lifeReturns 0 2 4";
            Assert.AreEqual(7,TournamentRules.Parse(lines,crops).SeedReturns(10,0,3));
            foreach (string invalid in new[] {"lifeReturns 1 2","lifeReturns -1 0 1","lifeReturns 1 3 2",""})
            {
                lines[lives] = invalid;
                Assert.Throws<InvalidDataException>(()=>TournamentRules.Parse(lines,crops));
            }
        }

        [Test]
        public void EnemyMutationsUseFarmRulesAndRejectInvalidCombinations()
        {
            var poisoned = rules.Enemy(6, _ => 0).First(f => f?.Variety.Mutations.Contains(Mutation.Toxicity) == true);
            Assert.AreEqual(poisoned.Crop.MutationPool.Find(Mutation.Toxicity).Power, poisoned.Variety.Battle.Poison);
            string path = Path.Combine(Application.temporaryCachePath, System.Guid.NewGuid().ToString("N"));
            try
            {
                foreach (string cell in new[] { "pea+unknown", "pumpkin+toxicity", "pea+predator+predator" })
                {
                    File.WriteAllText(path, $"round 1\n{cell} . . . .");
                    var error = Assert.Throws<InvalidDataException>(() => TournamentRules.Read(path, crops));
                    StringAssert.Contains(cell.Split('+')[1], error.Message);
                }
            }
            finally { File.Delete(path); }
        }

        [Test]
        public void GoldIncomeCountsOnlyMaturePlantsOncePerShoppingPhase()
        {
            var pool = new MutationPool(new Mutation("gold_rush", "Золото", 1, 100, 0,
                saleMultiplier: 9, fertilizerPerRound: 3));
            CropType Crop(int growth) => new("A", 1, 1, 1, 0, mutationPool: pool,
                battle: new AttackStats(200, 1000, growth));
            var fast = Crop(0);
            var stock = new Storage();
            stock.Add(new Variety(fast, "gold_rush", "fertility"), 3);
            stock.Add(new Variety(Crop(1), "gold_rush"), 1);
            stock.Add(new Variety(fast), 1);
            var tournament = new Tournament(stock, rules, _ => 0, effects);
            foreach (var slot in stock.Slots)
                for (int i = 0; i < slot.Count; i++) Assert.IsTrue(tournament.Pack(slot, true));
            Assert.IsTrue(tournament.NextRound());
            Assert.IsTrue(tournament.Plant(tournament.Bag[0], 0));
            Assert.IsTrue(tournament.Plant(tournament.Bag[0], 1));
            Assert.IsTrue(tournament.Plant(tournament.Bag[1], 2));
            Assert.IsTrue(tournament.Plant(tournament.Bag[1], 3));
            Assert.IsTrue(tournament.StartFight());
            tournament.AdvanceTo(1000);
            Assert.AreEqual(6, tournament.GoldIncome);
            Assert.AreEqual(16, tournament.RoundIncome);
            Assert.IsTrue(tournament.NextRound());
            Assert.IsFalse(tournament.NextRound());
            Assert.AreEqual(16, tournament.Funds);
            Assert.IsTrue(tournament.Move(0, 9));
            Assert.IsTrue(tournament.StartFight());
            tournament.AdvanceTo(1000);
            Assert.AreEqual(9, tournament.GoldIncome);
            Assert.IsTrue(tournament.NextRound());
            Assert.AreEqual(40, tournament.Funds);
            for (int round = 3; round <= 10; round++)
            {
                Assert.AreEqual(round, tournament.Round);
                Assert.IsTrue(tournament.StartFight());
                tournament.AdvanceTo(1000);
                Assert.IsTrue(tournament.Fight.Won);
                if (round == 10) break;
                Assert.AreEqual(15, tournament.RoundIncome);
                Assert.IsTrue(tournament.NextRound());
            }
            Assert.AreEqual(3, tournament.Lives);
            Assert.IsTrue(tournament.WonTournament);
            Assert.IsFalse(tournament.NextRound());
            Assert.Zero(tournament.RoundIncome);
            Assert.IsTrue(tournament.Finish());
            Assert.Zero(tournament.Funds);
            Assert.AreEqual(1, stock.Total);
        }

        [Test]
        public void DelayedAttacksDroughtAndSimultaneousDeath()
        {
            var carrot = new CropType("A", 1, 1, 1, 0, battle: new AttackStats(1, 5000, 0));
            var cabbage = new CropType("B", 1, 1, 1, 0, battle: new AttackStats(3, 10000, 2));
            var a = new[] {new Fighter(carrot)};
            var b = new[] {new Fighter(cabbage, 1)};
            var fight = new Duel(a, b);
            fight.AdvanceTo(4999);
            Assert.AreEqual(200, fight.EnemyHp);
            fight.AdvanceTo(5000);
            Assert.AreEqual(199, fight.EnemyHp);
            fight.AdvanceTo(30000);
            Assert.AreEqual(200, fight.PlayerHp);
            fight.AdvanceTo(31000);
            Assert.AreEqual(199, fight.PlayerHp);
            fight.AdvanceTo(40000);
            Assert.AreEqual(145, fight.PlayerHp);
            fight.AdvanceTo(60000);
            Assert.AreEqual(50000, fight.ElapsedMs);
            Assert.IsFalse(fight.Won);
            Assert.AreEqual(0, fight.EnemyHp);
            Assert.AreEqual(0, fight.PlayerHp);
        }

        [Test]
        public void SubsecondAttacksIndependentOfFrameRate()
        {
            var side = new[] { new Fighter(new CropType("T", 1, 1, 1, 0, battle: new AttackStats(50, 1250, 0))) };
            var fight = new Duel(side, side);
            for (int i = 0; i < 5000; i += 17) fight.AdvanceTo(i);
            Assert.AreEqual(50, fight.PlayerHp);
            fight.AdvanceTo(9999);
            Assert.AreEqual(5000, fight.ElapsedMs);
            Assert.IsFalse(fight.Won);
            Assert.AreEqual(0, fight.EnemyHp);
        }

        [Test]
        public void PackingAndDefeatPreserveUnplantedMutations()
        {
            Assert.IsFalse(run.NextRound());
            var slot = farm.Slots[1];
            Assert.IsTrue(run.Pack(slot, true));
            Assert.IsTrue(run.Pack(slot, true));
            Assert.IsFalse(run.Pack(slot, true));
            Assert.IsTrue(run.Pack(slot, false));
            Assert.IsTrue(run.Pack(slot, true));
            Assert.IsTrue(run.NextRound());
            Assert.AreEqual(2, slot.Count);
            Assert.IsTrue(run.Plant(run.Bag[0], 0));
            Assert.IsFalse(run.Plant(run.Bag[0], 0));
            Assert.IsFalse(run.Sell(0));
            Assert.IsFalse(run.Reroll());
            Assert.IsTrue(run.StartFight());
            Assert.IsFalse(run.Move(0, 1));
            Assert.IsFalse(run.Plant(run.Bag[0], 1));
            run.AdvanceTo(50000);
            Assert.AreEqual(2, run.Lives);
            long firstIncome = 10 + (run.Player[0].Remaining == 0 ? slot.Variety.FertilizerPerRound : 0);
            Assert.IsTrue(run.NextRound());
            Assert.IsTrue(run.Shopping);
            Assert.AreEqual(firstIncome, run.Funds);
            Assert.Zero(run.Player[0].Remaining);
            Assert.IsTrue(run.Finish());
            Assert.AreEqual(1, slot.Count);
            Assert.IsTrue(slot.Variety.IsGolden);
            Assert.AreEqual(6, farm.Total);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void EveryStageHasBeatableFields(int variant)
        {
            int previous = 0;
            foreach (int stage in Enumerable.Range(1, TournamentRules.Rounds))
            {
                var enemy = rules.Enemy(stage, count => { Assert.AreEqual(3, count); return variant; });
                int active = enemy.Count(p => p?.Remaining == 0);
                Assert.GreaterOrEqual(active, previous);
                previous = active;
                // Include defensive options against burst damage. No farm mutations required.
                var teams = stage < 4 ? new[] { Enumerable.Repeat(new Fighter(crops["carrot"]), stage * 5).ToArray() }
                    : new[] {
                        Formation("pumpkin hot_pepper sweet_pepper pumpkin",
                            "hot_pepper strawberry hot_pepper sweet_pepper",
                            "sweet_pepper hot_pepper strawberry hot_pepper",
                            "pumpkin radish hot_pepper pumpkin"),
                        Formation("cucumber pumpkin hot_pepper cucumber",
                            "pumpkin sweet_pepper strawberry hot_pepper",
                            "hot_pepper strawberry sweet_pepper pumpkin",
                            "cucumber hot_pepper pumpkin cucumber"),
                        // Speed up the peppers and extinguish burn without relying on counters.
                        Formation("sweet_pepper radish hot_pepper hot_pepper",
                            "watermelon strawberry hot_pepper carrot",
                            "carrot hot_pepper strawberry watermelon",
                            "hot_pepper hot_pepper radish sweet_pepper")
                    };
                int Wins(Fighter[] team)
                {
                    var random = new System.Random(42);
                    return Enumerable.Range(0, 40).Count(_ =>
                    {
                        var fight = new Duel(team, enemy, random.Next, effects);
                        fight.AdvanceTo(60000);
                        return fight.Won;
                    });
                }
                Assert.GreaterOrEqual(teams.Max(Wins), 20, $"stage {stage}");
            }

            Fighter[] Formation(params string[] rows)
            {
                var board = new Fighter[TournamentRules.Cells];
                for (int row = 0; row < rows.Length; row++)
                {
                    var ids = rows[row].Split(' ');
                    for (int col = 0; col < ids.Length; col++)
                        board[row * TournamentRules.BoardSize + col] = new Fighter(crops[ids[col]]);
                }
                return board;
            }
        }

        [TestCase(2)]
        [TestCase(3)]
        public void EliminationEndsSeriesAndClearsPurchases(int stage)
        {
            for (int i=0; i<5; i++) run.Pack(farm.Slots[0], true);
            run.NextRound();
            for (int i=0; i<5; i++) run.Plant(run.Bag[0],i);
            run.StartFight();
            run.AdvanceTo(50000);
            Assert.IsTrue(run.NextRound());
            if (stage==3)
            {
                for(int i=0;i<3;i++)
                {
                    Assert.IsTrue(run.Buy(i));
                    Assert.IsTrue(run.Plant(run.Bag[0],5+i));
                }
                run.StartFight();
                run.AdvanceTo(50000);
                Assert.IsTrue(run.NextRound());
                Assert.AreEqual(19,run.Funds);
            }
            Assert.AreEqual(stage, run.Round);
            for(int i=1;i<run.Player.Count;i++) run.Sell(i);
            Assert.IsTrue(run.Buy(0));
            for (int lives = run.Lives - 1; lives >= 0; lives--)
            {
                Assert.IsTrue(run.StartFight());
                run.AdvanceTo(50000);
                run.AdvanceTo(60000);
                Assert.IsFalse(run.Fight.Won);
                Assert.AreEqual(lives, run.Lives);
                if (lives > 0) Assert.IsTrue(run.NextRound());
            }
            Assert.IsFalse(run.WonTournament);
            Assert.Zero(run.RoundIncome);
            Assert.IsFalse(run.NextRound());
            Assert.IsTrue(run.Finish());
            Assert.AreEqual(0,run.Funds);
            Assert.IsEmpty(run.Bag);
            Assert.AreEqual(2,farm.Total);
        }

        [Test]
        public void BothShopsSharePricesButOnlyFrozenOffersCarryOver()
        {
            var field = new Field(1);
            field.ApplyLevels(new long[] { 0, 10 });
            field.RestoreProgress(0, 0, 0, 10);
            bool last = false;
            run = new Tournament(field, rules, n => last ? n - 1 : 0);
            field.SetTournament(run);
            var mutant = new Variety(crops["carrot"], "gold_rush", "fertility");
            field.SeedStorage.Add(mutant, 4);
            Assert.IsFalse(run.Pack(field.SeedStorage.Slots[0], true));
            Assert.IsTrue(field.TransferSeeds(field.SeedStorage.Slots[0], 3, true));
            var seed = field.BattleStorage.Slots[0];
            run.Pack(seed, true);
            run.NextRound();
            Assert.IsFalse(run.ToggleFreeze(true));
            run.StartFight();
            run.AdvanceTo(60000);
            Assert.IsTrue(run.NextRound());
            Assert.AreEqual(2, run.PersonalShop.Count(s => s != null));
            Assert.IsTrue(run.Shop.All(c => c == crops["carrot"]));
            Assert.IsTrue(run.ToggleFreeze(false));
            last = true;
            Assert.IsTrue(run.Reroll(true));
            Assert.AreEqual(2, run.RerollPrice);
            Assert.IsTrue(run.Reroll());
            Assert.IsTrue(run.Shop.All(c => c == crops["pea"]));
            Assert.IsTrue(run.Reroll(true));
            Assert.AreEqual(4, run.RerollPrice);
            Assert.AreEqual(4, run.Funds);
            Assert.IsTrue(run.Buy(0, true));
            Assert.IsFalse(run.Buy(0, true));
            Assert.IsFalse(run.Reroll());
            Assert.AreEqual(2, seed.Count);
            Assert.AreEqual(2, run.Bag.Single().Count);
            Assert.IsTrue(run.Bag.Single().Variety.Matches(mutant));
            Assert.IsTrue(run.Plant(run.Bag[0], 0));
            Assert.AreEqual(2, seed.Count);
            Assert.IsTrue(run.Frozen);
            Assert.IsFalse(run.PersonalFrozen);
            last = false;
            run.StartFight();
            run.AdvanceTo(60000);
            Assert.IsTrue(run.NextRound());
            Assert.IsFalse(run.Frozen);
            Assert.AreEqual(1, run.RerollPrice);
            Assert.IsTrue(run.Shop.All(c => c == crops["pea"]));
            Assert.AreSame(seed, run.PersonalShop[0]);
            Assert.IsTrue(field.TransferSeeds(seed, 1, false));
            Assert.IsFalse(field.TransferSeeds(seed, 1, false));
            Assert.IsFalse(run.Buy(0, true));
            Assert.IsFalse(run.Reroll(true));
            Assert.AreEqual(2, field.SeedStorage.Slots.Single().Count);
        }

        [Test]
        public void FrozenShopKeepsUnsoldSeedsAndFillsNewSlotsAtRoundFour()
        {
            var field = new Field(1) { Effects = effects };
            field.ApplyLevels(new long[] { 0, 10 });
            field.RestoreProgress(0, 0, 0, 10);
            var fast = new CropType("Test",1,1,1,0,battle:new AttackStats(200,100,0));
            field.BattleStorage.Add(new Variety(fast),1);
            bool last = false;
            run = new Tournament(field, rules, n => last ? n - 1 : 0);
            run.Pack(field.BattleStorage.Slots.Single(), true);
            run.NextRound();
            run.Plant(run.Bag.Single(), 0);
            for (int round = 1; round <= 10; round++)
            {
                Assert.AreEqual(rules.OfferCount(round), run.Shop.Count);
                Assert.AreEqual(run.Shop.Count, run.PersonalShop.Count);
                Assert.IsFalse(run.ToggleFreeze(true));
                if (round == 3)
                {
                    Assert.IsTrue(run.Buy(1));
                    Assert.IsTrue(run.ToggleFreeze(false));
                    last = true;
                }
                if (round == 4)
                    CollectionAssert.AreEqual(new[] {"carrot","pea","carrot","carrot","pea"}.Select(id => crops[id]), run.Shop);
                if (round == 5) Assert.IsTrue(run.Shop.All(c => c == crops["pea"]));
                if (round == 10)
                {
                    Assert.IsFalse(run.ToggleFreeze(false));
                    break;
                }
                run.StartFight();
                run.AdvanceTo(60000);
                Assert.IsTrue(run.NextRound());
            }
        }

        [Test]
        public void ShopTablesCoverEachRoundAndCapTheSharedPrice()
        {
            CollectionAssert.AreEqual(new[] {0,4,4,5,5,5,6,6,6,6},
                Enumerable.Range(1,10).Select(rules.OfferCount));
            CollectionAssert.AreEqual(new[] {1,2,3,4,4,4}, Enumerable.Range(0,6).Select(rules.RerollPrice));
            Assert.AreEqual(1, rules.Unlocked(1).Length);
            Assert.AreEqual(2, rules.Unlocked(2).Length);
        }

        [Test]
        public void SellingOnlyPaysForMaturePlants()
        {
            var mature = new CropType("A", 1, 1, 1, 0, battle: new AttackStats(200, 100, 0));
            var growing = new CropType("B", 1, 1, 1, 0, battle: new AttackStats(1, 1000, 2), battleSellPrice: 3);
            var stock = new Storage();
            stock.Add(new Variety(mature), 1);
            stock.Add(new Variety(growing), 2);
            var tournament = new Tournament(stock, rules, _ => 0, effects);
            Assert.IsTrue(tournament.Pack(stock.Slots[0], true));
            Assert.IsTrue(tournament.Pack(stock.Slots[1], true));
            Assert.IsTrue(tournament.Pack(stock.Slots[1], true));
            Assert.IsTrue(tournament.NextRound());
            Assert.IsTrue(tournament.Plant(tournament.Bag[0], 0));
            Assert.IsTrue(tournament.Plant(tournament.Bag[0], 1));
            Assert.IsTrue(tournament.Plant(tournament.Bag[0], 2));
            Assert.IsFalse(tournament.Sell(0));
            Assert.IsFalse(tournament.Sell(1));
            Assert.IsTrue(tournament.StartFight());
            tournament.AdvanceTo(60000);
            Assert.IsTrue(tournament.NextRound());
            long funds = tournament.Funds;
            Assert.AreEqual(1, tournament.Player[1].Remaining);
            Assert.IsTrue(tournament.CanSell(1));
            Assert.AreEqual(0, tournament.SellPrice(1));
            Assert.IsTrue(tournament.Sell(1));
            Assert.IsNull(tournament.Player[1]);
            Assert.IsFalse(tournament.Sell(1));
            Assert.AreEqual(funds, tournament.Funds);
            Assert.IsTrue(tournament.StartFight());
            tournament.AdvanceTo(60000);
            Assert.IsTrue(tournament.NextRound());
            funds = tournament.Funds;
            Assert.IsTrue(tournament.CanSell(2));
            Assert.AreEqual(3, tournament.SellPrice(2));
            Assert.IsTrue(tournament.Sell(2));
            Assert.AreEqual(funds + 3, tournament.Funds);
            Assert.IsNull(tournament.Player[2]);
        }

        [Test]
        public void TournamentShopGrowthAndFarmOwnership()
        {
            var field = new Field(1) { Effects = effects };
            field.ApplyLevels(new long[] { 0, 10 });
            field.RestoreProgress(0, 0, 0, 10);
            foreach (var slot in farm.Slots) field.BattleStorage.Add(slot.Variety, slot.Count);
            farm = field.BattleStorage;
            bool choosePeas = false;
            run = new Tournament(field, rules, n => n == 100 || choosePeas ? n - 1 : 0);
            for (int i = 0; i < 4; i++) Assert.IsTrue(run.Pack(farm.Slots[0], true));
            Assert.IsTrue(run.Pack(farm.Slots[1], true));
            Assert.IsFalse(run.Pack(farm.Slots[0], true));
            Assert.IsTrue(run.NextRound());
            for (int i = 0; i < 3; i++) Assert.IsTrue(run.Plant(run.Bag[0], i));
            Assert.IsTrue(run.Plant(run.Bag[1], 3));
            Assert.IsTrue(run.StartFight());
            run.AdvanceTo(50000);
            long firstIncome = 10 + (run.Player[3].Remaining == 0 ? run.Player[3].Variety.FertilizerPerRound : 0);
            Assert.IsTrue(run.NextRound());
            Assert.AreEqual(firstIncome, run.Funds);
            Assert.IsTrue(run.Move(3, 0));
            Assert.AreEqual(0, run.Player[0].Remaining);
            Assert.IsTrue(run.Reroll());
            Assert.IsTrue(run.Sell(1));
            Assert.IsFalse(run.Sell(1));
            Assert.IsTrue(run.Buy(0));
            Assert.IsFalse(run.Buy(0));
            Assert.IsTrue(run.Plant(run.Bag[0], 1));
            Assert.AreEqual(2, farm.Slots[0].Count);
            Assert.AreEqual(1, run.FromFarm(run.Bag[0]));
            for (int i = 1; i < run.Shop.Count; i++)
            {
                Assert.IsTrue(run.Buy(i));
                Assert.IsTrue(run.Plant(run.Bag[0], 3+i));
            }
            Assert.AreEqual(4, run.Shop.Count);
            Assert.IsFalse(run.Buy(4));
            long carry = run.Funds;
            Assert.IsTrue(run.StartFight());
            Assert.AreEqual(200, run.Fight.PlayerHp);
            run.AdvanceTo(50000);
            choosePeas = true;
            Assert.IsTrue(run.NextRound());
            Assert.AreEqual(carry + 15 + run.Player[0].Variety.FertilizerPerRound, run.Funds);
            Assert.AreEqual(0, run.Player[0].Remaining);
            for (int i = 0; i < run.Shop.Count; i++) Assert.IsTrue(run.Buy(i));
            Assert.AreEqual(5, run.Packed);
            for (int i = 8; i < 12; i++) Assert.IsTrue(run.Plant(run.Bag[1], i));
            Assert.IsTrue(run.StartFight());
            run.AdvanceTo(2000);
            Assert.AreSame(crops["pea"], run.Player[8].Crop);
            int mature = run.Player.Count(p => p?.Crop == crops["carrot"] && p.Remaining == 0);
            Assert.AreEqual(200 - mature * crops["carrot"].Battle.Damage - 4 * crops["pea"].Battle.Damage, run.Fight.EnemyHp);
            run.AdvanceTo(50000);
            Assert.IsTrue(run.Fight.Won);
            Assert.IsTrue(run.NextRound());
            Assert.IsTrue(run.Finish());
            Assert.AreEqual(3, farm.Total);
            Assert.IsEmpty(run.Bag);
        }
    }
}
