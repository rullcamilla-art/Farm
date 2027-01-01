using NUnit.Framework;
using static Farm.BattleAction;

namespace Farm.Tests
{
    public class AbilityTests
    {
        [TestCase(Hit, 3, 9)]
        [TestCase(Ignite, 3, 9)]
        [TestCase(Armor, 12, 0)]
        [TestCase(Counter, 12, 0)]
        public void HandbookOddsMatchEligibleMutations(BattleAction action, int fruitChance, int attackChance)
        {
            var fruit = new Mutation(Mutation.Fertility, "Плодовитость", 1, 75, 1);
            var attack = new Mutation(Mutation.Predator, "Хищник", 3, 75, 0);
            var pool = new MutationPool(fruit, attack);
            var crop = new CropType("Test", 1, 1, 1, 12, mutationPool: pool,
                battle: new AttackStats(1, 1000, 0, new Ability(action, 1)));
            Assert.AreEqual(fruitChance, pool.BaseChancePercent(crop, fruit));
            Assert.AreEqual(attackChance, pool.BaseChancePercent(crop, attack));
        }

        static Fighter Plant(BattleAction action = Hit, int power = 0, int ms = 1000, int damage = 7,
            int chance = 100, int growth = 0)
        {
            var stats = new AttackStats(damage, ms, growth, new Ability(action, power, chance));
            return new Fighter(new CropType("Test", 1, 1, 1, 0, battle: stats));
        }

        static Duel Fight(Fighter[] player, Fighter[] enemy, int roll = 0) =>
            new(player, enemy, count => roll % count, (new PeriodicStats(1, 500, 3), new PeriodicStats(2, 750, 2)));

        static Fighter Mutant()
        {
            var pool = new MutationPool(
                new Mutation("predator", "Хищник", 1, 100, 0, power: 3),
                new Mutation("overexpression", "Сверхэкспрессия", 1, 100, 0, power: 25),
                new Mutation("toxicity", "Ядовитость", 1, 100, 0, power: 1),
                new Mutation("vampire", "Вампир", 1, 100, 0, power: 25));
            var crop = new CropType("Test", 1, 2, 1, 0, mutationPool: pool,
                battle: new AttackStats(7, 1000, 0, new Ability(Ignite, 2)));
            return new Fighter(new Variety(crop, "vampire", "toxicity", "predator", "overexpression"));
        }

        [TestCase(0, 196, 187)]
        [TestCase(5, 195, 192)]
        [TestCase(15, 193, 200)]
        public void PoisonStacksOnArmorButOnlyDirectHealthLossHeals(int armor, int hp, int targetHp)
        {
            var duel = Fight(new[] { Mutant() }, new[] { Plant(), Plant(Armor, armor) });
            duel.AdvanceTo(1000);
            Assert.AreEqual(hp, duel.PlayerHp);
            Assert.AreEqual(targetHp, duel.EnemyHp);
            Assert.AreEqual(1, duel.Enemy.Poison.Points);
            Assert.AreEqual(3, duel.Enemy.Burn.Points);
            duel.AdvanceTo(1750);
            Assert.AreEqual(hp, duel.PlayerHp);
            Assert.AreEqual(targetHp - 5, duel.EnemyHp);
        }

        [Test]
        public void SimultaneousHealingIsSymmetricCappedAndCannotRevive()
        {
            var side = new[] { Mutant() };
            var both = Fight(side, side);
            both.AdvanceTo(1000);
            Assert.AreEqual(190, both.PlayerHp);
            Assert.AreEqual(both.PlayerHp, both.EnemyHp);
            var safe = Fight(side, new Fighter[0]);
            safe.AdvanceTo(1000);
            Assert.AreEqual(200, safe.PlayerHp);
            var lethal = Fight(side, new[] { Plant(damage: 200) });
            lethal.AdvanceTo(1000);
            Assert.Zero(lethal.PlayerHp);
        }

        [TestCase(0, 193, 0)]
        [TestCase(6, 196, 0)]
        [TestCase(7, 197, 0)]
        [TestCase(20, 200, 6)]
        public void ArmorBonusOnlyAppliesToArmor(int armor, int hp, int left)
        {
            var duel = Fight(new[] { Plant(Armor, armor) }, new[] { Plant(BreakArmor, 100) });
            duel.AdvanceTo(1000);
            Assert.AreEqual(hp, duel.PlayerHp);
            Assert.AreEqual(left, duel.Player.Armor);
            Assert.AreEqual(200, duel.EnemyHp);
        }

        [Test]
        public void BurnAndPoisonBypassArmorRefreshAndExpireIndependently()
        {
            var duel = Fight(new[] { Plant(Armor, 10, 500) }, new[] { Plant(Ignite, 2, 2000) });
            duel.AdvanceTo(2000);
            Assert.AreEqual(33, duel.Player.Armor);
            Assert.AreEqual(2, duel.Player.Burn.Points);
            duel.AddPoison(true, 1);
            duel.AdvanceTo(2750);
            Assert.AreEqual(196, duel.PlayerHp);
            duel.AddPoison(true, 2);
            duel.AdvanceTo(3500);
            Assert.AreEqual(186, duel.PlayerHp);
            Assert.Zero(duel.Player.Burn.Points);
            Assert.AreEqual(3, duel.Player.Poison.Points);
            duel.AdvanceTo(4250);
            Assert.Zero(duel.Player.Poison.Points);
            Assert.AreEqual(180, duel.PlayerHp);
            Assert.AreEqual(66, duel.Player.Armor);
        }

        [Test]
        public void IgnitionStacksAndWatermelonOnlyRemovesBurn()
        {
            var duel = Fight(new[] { Plant(Extinguish, 3, 1500) }, new[] { Plant(Ignite, 2, 600) });
            duel.AddPoison(true, 2);
            duel.AdvanceTo(1500);
            Assert.AreEqual(1, duel.Player.Burn.Points);
            Assert.AreEqual(200, duel.EnemyHp);
            Assert.AreEqual(176, duel.PlayerHp);
            duel.AdvanceTo(1600);
            Assert.AreEqual(175, duel.PlayerHp);
        }

        [TestCase(49, 194)]
        [TestCase(50, 200)]
        public void CounterUsesIndividualHitsAfterArmorAndCannotChain(int roll, int hp)
        {
            var counter = Plant(Counter, 50, chance: 50);
            var duel = Fight(new[] { counter, Plant(Armor, 3) }, new[] { Plant(), Plant(), counter }, roll);
            duel.AdvanceTo(1000);
            Assert.AreEqual(189, duel.PlayerHp);
            Assert.AreEqual(hp, duel.EnemyHp);
            var passive = Fight(new[] { counter }, new[] { counter });
            passive.AdvanceTo(31000);
            Assert.AreEqual(199, passive.PlayerHp);
            Assert.AreEqual(199, passive.EnemyHp);
        }

        [Test]
        public void CounterCannotReflectMoreHealthThanWasLostToALethalHit()
        {
            var duel = Fight(new[] { Plant(Counter, 100) }, new[] { Plant(damage: 190), Plant(damage: 20) });
            duel.AdvanceTo(1000);
            Assert.AreEqual(0, duel.PlayerHp);
            Assert.AreEqual(0, duel.EnemyHp);
            var half = Fight(new[] { Plant(Counter, 50) }, new[] { Plant(damage: 190), Plant(damage: 20) });
            half.AdvanceTo(1000);
            Assert.AreEqual(100, half.EnemyHp);
        }

        [Test]
        public void BlockFreezesChargeAndOnlySelectsMaturePlants()
        {
            var duel = Fight(new[] { Plant(Block, 300, 800) },
                new[] { null, Plant(growth: 1), Plant(), Plant() }, 1);
            duel.AdvanceTo(1000);
            Assert.AreEqual(193, duel.PlayerHp);
            Assert.AreEqual(100, duel.Enemy[3].BlockMs);
            Assert.AreEqual(.8f, duel.Enemy[3].Progress);
            duel.AdvanceTo(1300);
            Assert.AreEqual(186, duel.PlayerHp);
            Assert.AreEqual(200, duel.EnemyHp);
        }

        [Test]
        public void BlocksDisableCountersAndDoNotCancelSimultaneousActions()
        {
            var duel = Fight(new[] { Plant(Block, 1500), Plant() }, new[] { Plant(Counter, 100) });
            duel.AdvanceTo(2000);
            Assert.AreEqual(193, duel.PlayerHp);
            Assert.AreEqual(186, duel.EnemyHp);
            var both = new[] { Plant(Block, 500) };
            duel = Fight(both, both);
            duel.AdvanceTo(1000);
            Assert.AreEqual(500, duel.Player[0].BlockMs);
            Assert.AreEqual(500, duel.Enemy[0].BlockMs);
        }

        [Test]
        public void BerryBonusesStackWithoutRowWrappingAndAlsoAccelerateSupport()
        {
            var field = new Fighter[TournamentRules.Cells];
            field[0] = Plant(Diagonal, 25);
            field[4] = Plant();
            field[5] = Plant(Cross, 25);
            field[6] = Plant(Armor, 4, 1500);
            field[10] = Plant();
            field[11] = Plant(Cross, 50, growth: 1);
            var duel = Fight(field, new Fighter[0]);
            Assert.AreEqual(100, duel.Player[4].Speed);
            Assert.AreEqual(150, duel.Player[6].Speed);
            Assert.AreEqual(125, duel.Player[10].Speed);
            duel.AdvanceTo(999);
            Assert.Zero(duel.Player.Armor);
            Assert.AreEqual(193, duel.EnemyHp);
            duel.AdvanceTo(1000);
            Assert.AreEqual(4, duel.Player.Armor);
            Assert.AreEqual(186, duel.EnemyHp);
        }

        [Test]
        public void MixedBerriesShortenAttackIntervalAndOnlyLoseTheBlockedBonus()
        {
            var field = new Fighter[TournamentRules.Cells];
            field[18] = Plant(ms: 1500);
            field[19] = Plant(Cross, 25);
            field[24] = Plant(Diagonal, 25);
            var duel = Fight(field, new[] { Plant(Block, 300, 1100) }, roll: 1);
            Assert.AreEqual(1000, duel.Player[18].WaitMs);
            duel.AdvanceTo(999);
            Assert.AreEqual(200, duel.EnemyHp);
            duel.AdvanceTo(1000);
            Assert.AreEqual(193, duel.EnemyHp);
            duel.AdvanceTo(1100);
            Assert.AreEqual(125, duel.Player[18].Speed);
            duel.AdvanceTo(1400);
            Assert.AreEqual(150, duel.Player[18].Speed);
            Assert.AreEqual(650, duel.Player[18].WaitMs);
        }

        [Test]
        public void BlockedBerryPausesBonusWithoutResettingNeighborRegardlessOfFrameRate()
        {
            var field = new[] { Plant(Cross, 100), Plant(ms: 2000) };
            var enemy = new[] { Plant(Block, 300, 700) };
            var duel = Fight(field, enemy);
            duel.AdvanceTo(700);
            Assert.AreEqual(100, duel.Player[1].Speed);
            duel.AdvanceTo(1149);
            Assert.AreEqual(200, duel.EnemyHp);
            duel.AdvanceTo(1150);
            Assert.AreEqual(193, duel.EnemyHp);
            duel.AdvanceTo(50000);
            var stepped = Fight(field, enemy);
            for (int t = 0; t <= 50000; t += 17) stepped.AdvanceTo(t);
            Assert.AreEqual(duel.ElapsedMs, stepped.ElapsedMs);
            Assert.AreEqual(duel.PlayerHp, stepped.PlayerHp);
            Assert.AreEqual(duel.EnemyHp, stepped.EnemyHp);
        }
    }
}
