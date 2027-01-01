using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using static Farm.CompostKind;

namespace Farm.Tests
{
    public class ComposterTests
    {
        static readonly CompostRules Rules = new(new[] {
            new CompostRules.Tier(2, 100, 1, 300, 12, false),
            new CompostRules.Tier(4, 250, 2, 240, 12, false),
            new CompostRules.Tier(6, 500, 3, 180, 12, false),
            new CompostRules.Tier(8, 900, 3, 180, 9, false),
            new CompostRules.Tier(10, 1500, 3, 180, 9, true)
        }, 3, 20, 20, 30);

        readonly CropType crop = new("A", 1000, 1, 1, 5, unlockLevel: 2, compostSeedWeight: 3, compostFruitWeight: 3,
            mutationPool: new MutationPool(new Mutation(Mutation.Fertility, "More", 1, 75, 1),
                new Mutation(Mutation.GoldRush, "Gold", 1, 75, 0, 2)));

        Field Create()
        {
            var field = new Field(3, _ => 0);
            field.ApplyLevels(new long[] { 0, 10, 20, 25, 28, 30, 40, 50, 60, 70 });
            field.Composter.Configure(Rules);
            return field;
        }

        [Test]
        public void UnlockPriceWeightAndIndependentBatches()
        {
            var field = Create();
            var machine = field.Composter;
            field.RestoreProgress(850, 0, 0, 9);
            Assert.IsFalse(field.TryBuyComposter());
            field.RestoreProgress(99, 0, 0, 10);
            Assert.IsFalse(field.TryBuyComposter());
            field.RestoreProgress(850, 0, 0, 10);
            Assert.IsTrue(field.TryBuyComposter());
            Assert.AreEqual(750, field.Coins);
            Assert.IsFalse(field.TryBuyComposter());
            var plant = new Variety(crop, Mutation.GoldRush, Mutation.Fertility);
            field.SeedStorage.Add(plant, 4);
            field.FruitStorage.Add(plant, 4);
            field.BattleStorage.Add(plant, 1);
            var seed = field.SeedStorage.Slots[0];
            var fruit = field.FruitStorage.Slots[0];
            Assert.IsFalse(machine.Load(0, Seed, field.BattleStorage.Slots[0], 1, 0));
            Assert.IsFalse(machine.Load(0, Seed, fruit, 1, 0));
            Assert.IsTrue(machine.Load(0, Seed, seed, 1, 0));
            Assert.AreEqual(9, machine.Bins[0].Fill);
            Assert.IsFalse(machine.Collect(0, 999));
            Assert.IsFalse(machine.Load(0, Fruit, fruit, 1, 2));
            Assert.IsFalse(machine.Load(0, Seed, seed, 2, 2));
            Assert.IsTrue(machine.Load(0, Seed, seed, 1, 10));
            Assert.AreEqual(2, field.Seeds);
            field.RestoreProgress(750, 0, 0, 30);
            Assert.IsTrue(field.TryBuyComposter());
            Assert.AreEqual(2, machine.Bins.Count);
            Assert.IsTrue(machine.Load(1, Fruit, fruit, 1, 10));
            Assert.AreEqual(6, machine.Bins[1].Fill);
            Assert.IsTrue(machine.Load(1, Fruit, fruit, 1, 10));
            Assert.IsFalse(machine.Collect(1, 249));
            Assert.IsTrue(machine.Collect(1, 250));
            Assert.IsFalse(machine.Collect(1, 250));
            Assert.IsFalse(machine.Collect(0, 309));
            Assert.IsTrue(machine.Collect(0, 310));
            Assert.IsTrue(field.TryBuyComposter());
            Assert.AreEqual(0, field.Coins);
            Assert.AreEqual(3, machine.Bins.Count);
            Assert.IsFalse(field.TryBuyComposter());
            Assert.AreEqual(1, machine.Seeds);
            Assert.AreEqual(1, machine.Fruits);
        }

        [Test]
        public void SeedBonusDependsOnOriginalPlantEvenWhenInheritanceFails()
        {
            var pool = crop.MutationPool;
            var plain = new Variety(crop);
            var mutant = new Variety(crop, Mutation.Fertility);
            Variety Roll(Variety plant, params int[] values)
            {
                var dice = new Queue<int>(values);
                return pool.CreateSeed(plant, _ => dice.Dequeue(), Rules);
            }
            Assert.AreEqual(1, Roll(plain, 24, 0).Mutations.Count);
            Assert.IsEmpty(Roll(plain, 25).Mutations);
            Assert.AreEqual(1, Roll(mutant, 94, 10).Mutations.Count);
            Assert.IsEmpty(Roll(mutant, 95, 10).Mutations);
            Assert.AreEqual(2, Roll(mutant, 94, 4, 1).Mutations.Count);
        }

        [Test]
        public void SaveKeepsPartialAndRunningBatchesStockAndOneUsePerPlant()
        {
            var field = Create();
            field.RestoreProgress(850, 0, 1, 30);
            var c = field.Composter;
            for (int i = 0; i < 3; i++) Assert.IsTrue(field.TryBuyComposter());
            var plain = new Variety(crop);
            field.SeedStorage.Add(plain, 12);
            field.FruitStorage.Add(plain, 8);
            var seed = field.SeedStorage.Slots[0];
            var fruit = field.FruitStorage.Slots[0];
            Assert.IsTrue(c.Load(0, Fruit, fruit, 4, 0));
            Assert.IsTrue(c.Load(1, Seed, seed, 4, 0));
            Assert.IsTrue(c.Load(2, Seed, seed, 1, 0));
            Assert.IsTrue(c.Collect(0, 180));
            Assert.IsTrue(c.Collect(1, 180));
            Assert.IsTrue(c.Load(0, Fruit, fruit, 4, 180));
            Assert.IsFalse(c.Apply(0, Fruit, 180));
            field.PlaceRipe(2, plain);
            Assert.IsFalse(c.Apply(2, Seed, 180));
            Assert.IsTrue(field.TryPlant(0, seed, 180));
            Assert.IsTrue(field.TryPlant(1, seed, 180));
            Assert.IsTrue(c.Apply(0, Fruit, 210));
            Assert.IsFalse(c.Apply(0, Seed, 210));
            Assert.AreEqual(670, field.RemainingSeconds(0, 210), .001);
            Assert.IsTrue(field.TryUseClock(0, 210));
            var utc = DateTime.UtcNow;
            var json = FarmSnapshot.Capture(field, new Dictionary<CropType,string>{{crop,"a"}}, 210, utc);
            Field Restore(double seconds) => FarmSnapshot.Restore(json, Create,
                new Dictionary<string,CropType>{{"a",crop}}, 5, utc.AddSeconds(seconds), null);
            Assert.AreEqual(150, Restore(-10).Composter.Bins[0].Remaining(5));
            Assert.AreEqual(20, Restore(50).RemainingSeconds(0, 5), .001);
            field = Restore(150);
            c = field.Composter;
            Assert.AreEqual(3, c.Bins[2].Fill);
            Assert.IsTrue(c.Collect(0, 5));
            Assert.AreEqual(1, c.Seeds);
            Assert.AreEqual(1, c.Fruits);
            Assert.AreEqual(Fruit, field.CompostAt(0));
            Assert.IsTrue(c.Apply(1, Seed, 5));
            Assert.IsFalse(c.Apply(1, Fruit, 5));
            Assert.AreEqual(820, field.RemainingSeconds(1, 5), .001);
            Assert.IsTrue(field.TryHarvest(0, 5));
            Assert.IsTrue(field.TryPlant(0, field.SeedStorage.Slots[0], 5));
            Assert.IsTrue(c.Apply(0, Fruit, 5));
        }

        [Test]
        public void SeedCompostPersistsThroughHarvestAndDoesNotAffectNextPlant()
        {
            Field Farm()
            {
                var state = new Field(1, limit => limit == 100 ? 24 : 0);
                state.ApplyLevels(new long[] { 0, 10, 30 });
                state.Composter.Configure(Rules);
                return state;
            }
            var field = Farm();
            field.RestoreProgress(100, 0, 0, 10);
            Assert.IsTrue(field.TryBuyComposter());
            field.SeedStorage.Add(new Variety(crop), 6);
            var slot = field.SeedStorage.Slots[0];
            Assert.IsTrue(field.Composter.Load(0, Seed, slot, 4, 0));
            Assert.IsTrue(field.Composter.Collect(0, 300));
            Assert.IsTrue(field.TryPlant(0, slot, 300));
            Assert.IsTrue(field.Composter.Apply(0, Seed, 301));
            var utc = DateTime.UtcNow;
            var json = FarmSnapshot.Capture(field, new Dictionary<CropType,string>{{crop,"a"}}, 301, utc);
            Field Restore(string data) => FarmSnapshot.Restore(data, Farm,
                new Dictionary<string,CropType>{{"a",crop}}, 0, utc.AddSeconds(1000), null);
            field = Restore(json);
            Assert.IsTrue(field.TryHarvest(0, 0, out var first));
            Assert.AreEqual(1, first.Seeds[0].Variety.Mutations.Count);
            Assert.IsTrue(field.TryPlant(0, field.SeedStorage.Slots[0], 0));
            Assert.IsTrue(field.TryHarvest(0, 1000, out var second));
            Assert.IsEmpty(second.Seeds[0].Variety.Mutations);
            Assert.Throws<InvalidDataException>(() => Restore(json.Replace("\"composterLevel\":1", "\"composterLevel\":-1")));
            var old = Restore(FarmSaveTests.Legacy(json, 3));
            Assert.AreEqual(0, old.Composter.Level);
            Assert.AreEqual(None, old.CompostAt(0));
            Assert.AreEqual(1, old.Seeds);
        }

        [Test]
        public void LowerThresholdStartsNewBatchesWithLessWeight()
        {
            var field = Create();
            field.RestoreProgress(1750, 0, 0, 50);
            for (int i = 0; i < 3; i++) Assert.IsTrue(field.TryBuyComposter());
            var machine = field.Composter;
            field.SeedStorage.Add(new Variety(crop), 7);
            var slot = field.SeedStorage.Slots[0];
            Assert.IsTrue(machine.Load(0, Seed, slot, 1, 0));
            Assert.IsTrue(field.TryBuyComposter());
            Assert.AreEqual(12, machine.Bins[0].Capacity);
            Assert.IsTrue(machine.Load(0, Seed, slot, 2, 1));
            Assert.IsFalse(machine.Bins[0].Full);
            Assert.AreEqual(3, machine.LoadLimit(1, Seed, slot));
            Assert.IsTrue(machine.Load(1, Seed, slot, 3, 1));
            Assert.AreEqual(9, machine.Bins[1].Capacity);
            Assert.AreEqual(180, machine.Bins[1].Duration);
            Assert.IsTrue(machine.Collect(1, 181));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void MaxLevelUsesOnePortionAcrossEligiblePlantsAndSavesTheResult(bool useFruit)
        {
            Field Farm()
            {
                var state = new Field(5);
                state.Composter.Configure(Rules);
                return state;
            }
            var field = Farm();
            var machine = field.Composter;
            machine.Restore(5, 2, 2, Array.Empty<FarmSnapshot.Batch>(), 0, 0);
            var kind = useFruit ? Fruit : Seed;
            var priorKind = useFruit ? Seed : Fruit;
            var plain = new Variety(crop);
            field.Place(0, plain, 0);
            field.Place(1, plain, 10);
            field.Place(2, plain, 0, priorKind);
            field.PlaceRipe(3, plain);
            Assert.IsFalse(machine.Apply(4, kind, 100));
            Assert.IsTrue(machine.Apply(1, kind, 100));
            Assert.IsFalse(machine.Apply(0, kind, 100));

            var utc = DateTime.UtcNow;
            var json = FarmSnapshot.Capture(field, new Dictionary<CropType, string> { [crop] = "a" }, 100, utc);
            field = FarmSnapshot.Restore(json, Farm, new Dictionary<string, CropType> { ["a"] = crop }, 100, utc, null);
            Assert.AreEqual(5, field.Composter.Level);
            Assert.AreEqual(useFruit ? 2 : 1, field.Composter.Seeds);
            Assert.AreEqual(useFruit ? 1 : 2, field.Composter.Fruits);
            Assert.AreEqual(kind, field.CompostAt(0));
            Assert.AreEqual(kind, field.CompostAt(1));
            Assert.AreEqual(priorKind, field.CompostAt(2));
            Assert.AreEqual(None, field.CompostAt(3));
            Assert.IsTrue(field.IsEmpty(4));
            Assert.AreEqual(useFruit ? 600 : 900, field.RemainingSeconds(0, 100), .001);
            Assert.AreEqual(useFruit ? 610 : 910, field.RemainingSeconds(1, 100), .001);
        }

        [TestCase("| base |", "| bad |", false)]
        [TestCase("| 2 | 9 |", "| 2 | 8 |", false)]
        [TestCase("| 4 | 14 | 900 | 3 | 180 | 9 |", "| 4 | 14 | 900 | 3 | 180 | 0 |", false)]
        [TestCase("| 30 |", "| 101 |", true)]
        public void InvalidBalanceDoesNotLoad(string value, string replacement, bool isHumus)
        {
            var folder = Directory.CreateDirectory(Path.Combine("Temp", Guid.NewGuid().ToString("N")));
            try
            {
                string vault = BalanceTables.DirectoryFor(Application.dataPath, true);
                foreach (string name in new[] { BalanceTables.ComposterFile, BalanceTables.HumusFile })
                    File.Copy(Path.Combine(vault, name), Path.Combine(folder.FullName, name));
                string file = isHumus ? BalanceTables.HumusFile : BalanceTables.ComposterFile;
                string path = Path.Combine(folder.FullName, file);
                var table = System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(path), " +", " ");
                StringAssert.Contains(value, table);
                File.WriteAllText(path, table.Replace(value, replacement));
                var error = Assert.Throws<InvalidDataException>(() => BalanceTables.ReadComposter(folder.FullName, 17));
                StringAssert.Contains(file, error.Message);
            }
            finally { folder.Delete(true); }
        }
    }
}
