using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Farm.Tests
{
    public class TournamentTests
    {
        readonly CropType carrot = new("A", 1, 1, 1, 0, battle: new AttackStats(1, 5000, 0));
        readonly CropType cabbage = new("B", 1, 1, 1, 0, battle: new AttackStats(3, 10000, 2));
        Storage farm;
        TournamentRules rules;
        Tournament run;

        [SetUp]
        public void Setup()
        {
            farm = new Storage();
            farm.Add(new Variety(carrot), 5);
            farm.Add(new Variety(cabbage, "gold_rush"), 2);
            var crops = AssetDatabase.FindAssets("t:Crop", new[] { "Assets/Game" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<Crop>(AssetDatabase.GUIDToAssetPath(guid)))
                .ToDictionary(crop => crop.Id, crop => crop.CreateType());
            BalanceTables.Read(BalanceTables.DirectoryFor(Application.dataPath, true), crops).ApplyDefinitions();
            crops["carrot"] = carrot;
            crops["cabbage"] = cabbage;
            rules = TournamentRules.Read(Path.Combine(Application.streamingAssetsPath, TournamentRules.FileName), crops);
            run = new Tournament(farm, rules, _ => 0);
        }

        [Test]
        public void DelayedAttacksDroughtAndSimultaneousDeath()
        {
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
            Assert.IsFalse(run.NextRound());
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
            foreach (int stage in new[] {1, 2, 3})
            {
                var enemy = rules.Enemy(stage, count => { Assert.AreEqual(3, count); return variant; });
                var side = Enumerable.Repeat(new Fighter(carrot), 5 + (stage-1)*3).ToArray();
                var fight = new Duel(side, enemy);
                fight.AdvanceTo(50000);
                Assert.IsTrue(fight.Won, $"stage {stage}");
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
            for(int i=1;i<16;i++) run.Sell(i);
            Assert.IsTrue(run.Buy(0));
            Assert.IsTrue(run.StartFight());
            run.AdvanceTo(50000);
            Assert.IsFalse(run.Fight.Won);
            Assert.IsFalse(run.NextRound());
            Assert.IsTrue(run.Finish());
            Assert.AreEqual(0,run.Funds);
            Assert.IsEmpty(run.Bag);
            Assert.AreEqual(2,farm.Total);
        }

        [Test]
        public void TournamentShopGrowthAndFarmOwnership()
        {
            for (int i = 0; i < 4; i++) Assert.IsTrue(run.Pack(farm.Slots[0], true));
            Assert.IsTrue(run.Pack(farm.Slots[1], true));
            Assert.IsFalse(run.Pack(farm.Slots[0], true));
            Assert.IsTrue(run.NextRound());
            for (int i = 0; i < 3; i++) Assert.IsTrue(run.Plant(run.Bag[0], i));
            Assert.IsTrue(run.Plant(run.Bag[1], 3));
            Assert.IsTrue(run.StartFight());
            run.AdvanceTo(50000);
            Assert.IsTrue(run.NextRound());
            Assert.AreEqual(10, run.Funds);
            Assert.IsTrue(run.Move(3, 0));
            Assert.AreEqual(1, run.Player[0].Remaining);
            Assert.IsTrue(run.Reroll());
            Assert.IsTrue(run.Sell(1));
            Assert.IsFalse(run.Sell(1));
            Assert.IsTrue(run.Buy(0));
            Assert.IsFalse(run.Buy(0));
            Assert.IsTrue(run.Plant(run.Bag[0], 1));
            Assert.AreEqual(2, farm.Slots[0].Count);
            Assert.AreEqual(1, run.FromFarm(run.Bag[0]));
            for (int i = 1; i < 5; i++)
            {
                Assert.IsTrue(run.Buy(i));
                Assert.IsTrue(run.Plant(run.Bag[0], 3+i));
            }
            Assert.IsFalse(run.Reroll());
            Assert.IsTrue(run.StartFight());
            Assert.AreEqual(200, run.Fight.PlayerHp);
            run.AdvanceTo(50000);
            Assert.IsTrue(run.NextRound());
            Assert.AreEqual(15, run.Funds);
            Assert.AreEqual(0, run.Player[0].Remaining);
            for (int i = 0; i < 5; i++) Assert.IsTrue(run.Buy(i));
            Assert.AreEqual(6, run.Packed);
            for (int i = 8; i < 12; i++) Assert.IsTrue(run.Plant(run.Bag[0], i));
            Assert.IsTrue(run.StartFight());
            run.AdvanceTo(10000);
            Assert.AreEqual(200 - 11 * 2 - 3, run.Fight.EnemyHp);
            run.AdvanceTo(50000);
            Assert.IsTrue(run.Fight.Won);
            Assert.IsFalse(run.NextRound());
            Assert.IsTrue(run.Finish());
            Assert.AreEqual(3, farm.Total);
            Assert.IsEmpty(run.Bag);
        }
    }
}
