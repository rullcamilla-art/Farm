using System.Collections.Generic;
using NUnit.Framework;

namespace Farm.Tests
{
    public class FieldTests
    {
        static readonly Mutation Fertility = new("fertility", "Плодовитость", 100, 100, 1);

        [Test]
        public void ClocksRemoveTenMinutesEachAndPreserveElapsedGrowth()
        {
            var field = new Field(2);
            var plant = new Variety(new CropType("A", 1800, 1, 1, 0));
            field.Place(0, plant, 100);
            field.Place(1, plant, 100);
            field.RestoreProgress(0, 0, 3, 0);
            Assert.IsTrue(field.TryUseClock(0, 400));
            Assert.AreEqual(900, field.RemainingSeconds(0, 400));
            Assert.AreEqual(.5, field.Progress(0, 400));
            Assert.AreEqual(1500, field.RemainingSeconds(1, 400));
            Assert.IsFalse(field.TryHarvest(0, 400));
            Assert.IsTrue(field.TryUseClock(0, 700));
            Assert.AreEqual(0, field.RemainingSeconds(0, 700));
            Assert.IsFalse(field.TryUseClock(0, 700));
            Assert.AreEqual(1, field.Clocks);
            Assert.IsTrue(field.TryHarvest(0, 700));
        }

        [Test]
        public void OneCoinBuysOneClockThatRipensOnlyTheSelectedShortCrop()
        {
            var field = new Field(4);
            var plant = new Variety(new CropType("A", 10, 1, 1, 0), "fertility");
            field.Place(0, plant, 0);
            field.Place(1, plant, 0);
            field.PlaceRipe(2, plant);
            Assert.IsFalse(field.TryBuyClock());
            Assert.IsFalse(field.TryUseClock(0, 3));
            field.FruitStorage.Add(plant, 1);
            Assert.IsTrue(field.TrySellFruit(field.FruitStorage.Slots[0]));
            field.HasChanges = false;
            Assert.IsTrue(field.TryBuyClock());
            Assert.IsTrue(field.HasChanges);
            Assert.AreEqual(0, field.Coins);
            Assert.IsFalse(field.TryBuyClock());
            field.HasChanges = false;
            Assert.IsFalse(field.TryUseClock(-1, 3));
            Assert.IsFalse(field.TryUseClock(3, 3));
            Assert.IsFalse(field.TryUseClock(2, 3));
            Assert.IsFalse(field.TryUseClock(1, 10));
            Assert.IsFalse(field.HasChanges);
            Assert.AreEqual(1, field.Clocks);
            Assert.IsTrue(field.TryUseClock(0, 3));
            Assert.IsTrue(field.HasChanges);
            Assert.AreEqual(0, field.Clocks);
            Assert.AreEqual(1, field.Progress(0, 3));
            Assert.AreSame(plant, field.PlantedAt(0));
            Assert.AreEqual(.3, field.Progress(1, 3));
            Assert.AreEqual(0, field.Harvest);
            Assert.AreEqual(0, field.Experience);
            Assert.IsTrue(field.TryHarvest(0, 3));
        }

        [Test]
        public void SpreaderOnlyIncreasesNextHarvestAndCountsOnceAcrossParents()
        {
            var pool = new MutationPool(new Mutation("spreader", "Распространитель", 1, 100, 0, power: 1));
            var crop = new CropType("A", 1, 2, 1, 100, mutationPool: pool);
            int rolls = 0;
            var field = new Field(2, _ => { rolls++; return 0; });
            field.PlaceRipe(0, new Variety(crop));
            Assert.IsTrue(field.TryHarvest(0, 0, out var first));
            Assert.AreEqual(2, first.Seeds[0].Count);
            Assert.IsTrue(field.TryPlant(0, field.SeedStorage.Slots[0], 0));
            Assert.IsTrue(field.TryHarvest(0, 1, out var next));
            Assert.AreEqual(3, next.Seeds[0].Count);
            Assert.AreEqual(10, rolls);
            Assert.IsEmpty(field.FruitStorage.Slots[0].Variety.Mutations);
            foreach (string firstId in new[] { "fertility", "spreader" })
            {
                field.PlaceRipe(0, new Variety(crop, firstId));
                field.PlaceRipe(1, new Variety(crop, "spreader"));
                Assert.IsTrue(field.TryCross(0, 1, 2, out var cross));
                Assert.AreEqual(3, cross.Seeds[0].Count);
            }
        }

        [Test]
        public void CrossCombinesMutationsAndPaysBothHarvestsButOnlyOneSeedYield()
        {
            var pool = new MutationPool(new Mutation("fertility", "Плодовитость", 1, 0, 1),
                new Mutation("gold_rush", "Золотая лихорадка", 1, 0, 0, 2));
            var crop = new CropType("A", 5, 3, 1, 0, mutationPool: pool, fruitPrice: 20);
            var field = new Field(2, _ => throw new System.Exception("Crossing must guarantee inheritance"));
            field.PlaceRipe(0, new Variety(crop, "fertility"));
            field.PlaceRipe(1, new Variety(crop, "gold_rush"));
            Assert.IsTrue(field.TryCross(0, 1, 0, out var result));
            Assert.IsTrue(result.IsCross);
            Assert.IsTrue(field.IsEmpty(0) && field.IsEmpty(1));
            Assert.AreEqual(2, field.Brushes);
            Assert.AreEqual(3, field.Harvest);
            Assert.AreEqual(2, result.Fruits.Count);
            Assert.AreEqual(2, result.Fruits[0].Count);
            Assert.AreEqual(1, result.Fruits[1].Count);
            Assert.AreEqual(40, field.FruitStorage.Slots[1].Variety.SalePrice);
            Assert.AreEqual(3, field.Seeds);
            Assert.AreEqual(1, result.Seeds.Count);
            Assert.AreEqual(3, result.Seeds[0].Count);
            Assert.IsFalse(field.TryCross(0, 1, 0, out _));
            Assert.IsTrue(field.TryPlant(0, field.SeedStorage.Slots[0], 0));
            var child = field.PlantedAt(0);
            CollectionAssert.AreEquivalent(new[] { "fertility", "gold_rush" }, child.Mutations);
            Assert.AreEqual(2, child.FruitYield);
            Assert.AreEqual(40, child.SalePrice);
            Assert.AreEqual(2, field.Brushes);
        }

        [Test]
        public void WrongSpeciesPlainEmptySameOrGrowingPlotsCannotSpendABrush()
        {
            var crop = new CropType("A", 5, 2, 1, 0);
            var parent = new Variety(crop, "fertility");
            var field = new Field(5);
            field.PlaceRipe(0, parent);
            field.PlaceRipe(1, new Variety(crop));
            field.PlaceRipe(2, new Variety(new CropType("B", 5, 2, 1, 0), "gold_rush"));
            field.SeedStorage.Add(parent, 1);
            Assert.IsTrue(field.TryPlant(3, field.SeedStorage.Slots[0], 0));
            Assert.IsFalse(field.HasPartner(0, 4.99));
            for (int i = -1; i <= 5; i++)
            {
                Assert.IsFalse(field.TryCross(0, i, 4.99, out var result));
                Assert.IsNull(result);
            }
            Assert.AreEqual(3, field.Brushes);
            Assert.AreEqual(0, field.Harvest + field.Seeds);
            Assert.AreSame(parent, field.PlantedAt(0));
            Assert.IsTrue(field.HasPartner(0, 5));
            Assert.IsTrue(field.TryCross(3, 0, 5, out var reward));
            Assert.AreEqual(1, reward.Fruits.Count);
            Assert.AreEqual(2, reward.Fruits[0].Count);
            Assert.AreEqual(1, reward.Seeds[0].Variety.Mutations.Count);
        }

        [Test]
        public void ThreeBrushesRunOutAndOneMoreCostsFiftyCoins()
        {
            var crop = new CropType("A", 5, 2, 1, 0, fruitPrice: 50);
            var field = new Field(2);
            Assert.IsFalse(field.TryBuyBrush());
            for (int i = 0; i < 4; i++)
            {
                field.PlaceRipe(0, new Variety(crop, "fertility"));
                field.PlaceRipe(1, new Variety(crop, "fertility"));
                Assert.AreEqual(i < 3, field.TryCross(0, 1, 0, out _));
            }
            Assert.AreEqual(0, field.Brushes);
            Assert.AreEqual(6, field.Seeds);
            Assert.AreEqual(6, field.Harvest);
            Assert.IsTrue(field.TrySellFruit(field.FruitStorage.Slots[0]));
            Assert.IsTrue(field.TryBuyBrush());
            Assert.AreEqual(0, field.Coins);
            Assert.AreEqual(1, field.Brushes);
            Assert.IsTrue(field.TryCross(1, 0, 0, out _));
        }

        [Test]
        public void SalesFundOnlyAffordableSeedsAndCannotReuseSoldSlots()
        {
            var crop = new CropType("Морковка", 5, 2, 1, 0, seedPrice: 50, fruitPrice: 10);
            var field = new Field(1, new Variety(crop), 0);
            Assert.AreEqual(0, field.Coins);
            Assert.IsFalse(field.TryBuySeed(crop));
            Assert.IsTrue(field.TryHarvest(0, 0));
            var seed = field.SeedStorage.Slots[0];
            Assert.IsFalse(field.TrySellFruit(seed));
            Assert.AreEqual(0, field.Coins);
            field.FruitStorage.Add(new Variety(crop), 4);
            var slot = field.FruitStorage.Slots[0];
            for (int i = 0; i < 4; i++) Assert.IsTrue(field.TrySellFruit(slot));
            Assert.IsFalse(field.TryBuySeed(crop));
            Assert.AreEqual(40, field.Coins);
            Assert.AreEqual(1, field.Harvest);
            Assert.AreEqual(2, field.Seeds);
            Assert.IsTrue(field.TrySellFruit(slot));
            Assert.IsFalse(field.TrySellFruit(slot));
            Assert.IsFalse(field.TryBuySeed(new CropType("Unknown", 5, 1, 1, 0)));
            Assert.AreEqual(50, field.Coins);
            Assert.AreEqual(0, field.Harvest);
            Assert.IsTrue(field.TryBuySeed(crop));
            Assert.AreEqual(0, field.Coins);
            Assert.AreEqual(3, seed.Count);
            Assert.IsTrue(field.TryPlant(0, seed, 0));
        }

        [Test]
        public void MixedPurchaseChecksTheWholeOrderBeforeSpendingCoins()
        {
            var field = new Field(16);
            var carrot = new CropType("Carrot", 1, 1, 1, 0, seedPrice: 10);
            var pea = new CropType("Pea", 1, 1, 1, 0, ProduceIcon.Pea, seedPrice: 15, unlockLevel: 2);
            field.RegisterCrop(carrot);
            field.RegisterCrop(pea);
            field.ApplyLevels(new long[] { 0, 20 });
            field.BeginTutorial();
            var order = new Purchase { Brushes = 2, Clocks = 5, Seeds = { [carrot] = 2, [pea] = 3 } };
            field.RestoreProgress(170, 1, 0, 0);
            Assert.IsFalse(field.TryBuy(order));
            field.RestoreProgress(169, 1, 0, 20);
            Assert.IsFalse(field.TryBuy(order));
            Assert.AreEqual(169, field.Coins);
            Assert.AreEqual(0, field.Seeds);
            Assert.AreEqual(1, field.Brushes);
            Assert.AreEqual(0, field.Clocks);
            Assert.IsFalse(field.HasTutorial(TutorialProgress.PeaBought));
            field.RestoreProgress(170, 1, 0, 20);
            field.HasChanges = false;
            Assert.IsTrue(field.TryPurchaseTotal(order, out long total));
            Assert.AreEqual(170, total);
            Assert.IsTrue(field.TryBuy(order));
            Assert.AreEqual(0, field.Coins);
            Assert.AreEqual(5, field.Seeds);
            Assert.AreEqual(3, field.Brushes);
            Assert.AreEqual(5, field.Clocks);
            Assert.IsTrue(field.HasTutorial(TutorialProgress.PeaBought));
            Assert.IsTrue(field.HasChanges);
            Assert.IsFalse(field.TryBuy(order));
        }

        [Test]
        public void PurchaseRejectsInvalidCountsAndChecksSharedSeedCapacity()
        {
            var a = new CropType("A", 1, 1, 1, 0, seedPrice: int.MaxValue);
            var b = new CropType("B", 1, 1, 1, 0);
            var field = new Field(16);
            field.RestoreProgress(long.MaxValue, int.MaxValue, int.MaxValue, 0);
            field.RegisterCrop(a);
            Assert.IsFalse(field.TryBuy(new Purchase()));
            Assert.IsFalse(field.TryBuy(new Purchase { Brushes = -1, Clocks = 1 }));
            Assert.IsFalse(field.TryBuy(new Purchase { Brushes = 1 }));
            Assert.IsFalse(field.TryBuy(new Purchase { Clocks = 1 }));
            Assert.IsFalse(field.TryBuy(new Purchase { Seeds = { [a] = 0 } }));
            Assert.IsFalse(field.TryBuy(new Purchase { Seeds = { [b] = 1 } }));
            field.RegisterCrop(b);
            var order = new Purchase { Seeds = { [a] = int.MaxValue, [b] = 1 } };
            Assert.IsFalse(field.TryBuy(order));
            Assert.AreEqual(0, field.Seeds);
            Assert.AreEqual(long.MaxValue, field.Coins);
            order.Seeds.Remove(b);
            Assert.IsTrue(field.TryBuy(order));
            Assert.AreEqual(long.MaxValue - (long)int.MaxValue * int.MaxValue, field.Coins);
            Assert.AreEqual(int.MaxValue, field.Seeds);
        }

        [Test]
        public void BatchSaleValidatesAllStacksBeforeChangingStorageOrCoins()
        {
            var field = new Field(1);
            var pool = new MutationPool(new Mutation("gold_rush", "Золотая лихорадка", 1, 100, 0, 3));
            var crop = new CropType("A", 1, 1, 1, 0, mutationPool: pool, fruitPrice: 10);
            field.FruitStorage.Add(new Variety(crop), 4);
            field.FruitStorage.Add(new Variety(crop, "gold_rush"), 2);
            field.SeedStorage.Add(new Variety(crop), 5);
            var plain = field.FruitStorage.Slots[0];
            var gold = field.FruitStorage.Slots[1];
            var sale = new Dictionary<Storage.Slot, int>();
            Assert.IsFalse(field.TrySellFruits(sale));
            sale[plain] = 3;
            sale[field.SeedStorage.Slots[0]] = 1;
            Assert.IsFalse(field.TrySellFruits(sale));
            sale.Remove(field.SeedStorage.Slots[0]);
            foreach (int invalid in new[] { -1, 0, 3 })
            {
                sale[gold] = invalid;
                Assert.IsFalse(field.TrySellFruits(sale));
            }
            Assert.AreEqual(0, field.Coins);
            Assert.AreEqual(6, field.Harvest);
            sale[gold] = 2;
            Assert.IsTrue(field.TrySaleTotal(sale, out long total));
            Assert.AreEqual(90, total);
            Assert.IsTrue(field.TrySellFruits(sale));
            Assert.AreEqual(total, field.Coins);
            Assert.AreEqual(1, field.Harvest);
            Assert.AreSame(plain, field.FruitStorage.Slots[0]);
            Assert.AreEqual(1, plain.Count);
            Assert.AreEqual(5, field.Seeds);
            sale[plain] = 1;
            Assert.IsFalse(field.TrySellFruits(sale));
            Assert.AreEqual(1, field.Harvest);
        }

        [Test]
        public void BatchSaleRejectsOverflowWithoutSpendingFruit()
        {
            var pool = new MutationPool(new Mutation("gold_rush", "Gold", 1, 100, 0, int.MaxValue));
            var crop = new CropType("A", 1, 1, 1, 0, mutationPool: pool, fruitPrice: int.MaxValue);
            var field = new Field(1);
            field.FruitStorage.Add(new Variety(crop, "gold_rush"), 3);
            var slot = field.FruitStorage.Slots[0];
            Assert.IsFalse(field.TrySellFruits(new Dictionary<Storage.Slot, int> { [slot] = 3 }));
            Assert.AreEqual(3, field.Harvest);
            Assert.AreEqual(0, field.Coins);
        }

        [Test]
        public void GoldHarvestStacksSeparatelyAndSellsAtConfiguredPrice()
        {
            var pool = new MutationPool(Fertility, new Mutation("gold_rush", "Золотая лихорадка", 50, 100, 0, 3));
            var crop = new CropType("Капуста", 10, 2, 1, 0, mutationPool: pool, seedPrice: 100, fruitPrice: 20);
            var field = new Field(3);
            field.PlaceRipe(0, new Variety(crop));
            field.PlaceRipe(1, new Variety(crop, "gold_rush", "fertility"));
            field.PlaceRipe(2, new Variety(crop, "gold_rush"));
            for (int i = 0; i < 3; i++) Assert.IsTrue(field.TryHarvest(i, 0));
            var fruits = field.FruitStorage.Slots;
            Assert.AreEqual(2, fruits.Count);
            Assert.AreEqual(3, fruits[1].Count);
            Assert.IsTrue(field.TrySellFruit(fruits[1]));
            Assert.AreEqual(60, field.Coins);
            Assert.AreEqual(1, fruits[0].Count);
            Assert.AreEqual(2, fruits[1].Count);
            Assert.IsTrue(field.TrySellFruit(fruits[1]));
            Assert.IsTrue(field.TryBuySeed(crop));
            Assert.AreEqual(20, field.Coins);
            Assert.AreEqual(3, field.SeedStorage.Slots[0].Count);
            Assert.AreEqual(2, field.SeedStorage.Slots[1].Count);
        }

        [TestCase(24, 25)]
        [TestCase(25, 24)]
        [TestCase(24, 24)]
        [TestCase(25, 25)]
        public void EachSeedRollsIndependentlyAndOnlyAffectsTheNextGeneration(int first, int second)
        {
            var rolls = new System.Collections.Generic.Queue<int>();
            foreach (int value in new[] { first, second })
            {
                rolls.Enqueue(value);
                if (value < 25) rolls.Enqueue(0);
            }
            var field = new Field(2, _ => rolls.Dequeue());
            var crop = new CropType("A", 5, 2, 1, 25, mutationPool: new MutationPool(Fertility));
            field.PlaceRipe(0, new Variety(crop));
            Assert.IsTrue(field.TryHarvest(0, 0, out var result));
            Assert.IsEmpty(rolls);
            Assert.IsEmpty(result.Plant.Mutations);
            Assert.AreEqual(1, field.Harvest);
            Assert.AreEqual(2, field.Seeds);
            Assert.AreEqual(first == second ? 1 : 2, result.Seeds.Count);
            Assert.AreEqual(first == second ? 2 : 1, result.Seeds[0].Count);
            Assert.AreEqual(result.Seeds.Count, field.SeedStorage.Slots.Count);
            Assert.IsTrue(field.TryPlant(0, field.SeedStorage.Slots[0], 1));
            Assert.IsTrue(field.TryPlant(1, field.SeedStorage.Slots[0], 1));
            Assert.AreEqual(0, field.Seeds);
            Assert.AreEqual(first < 25 ? 2 : 1, field.PlantedAt(0).FruitYield);
            Assert.AreEqual(second < 25 ? 2 : 1, field.PlantedAt(1).FruitYield);
            Assert.IsFalse(field.TryHarvest(0, 5.99));
            foreach (int value in new[] { 99, 99, 99, 99 }) rolls.Enqueue(value);
            Assert.IsTrue(field.TryHarvest(0, 6));
            Assert.IsFalse(field.TryHarvest(0, 6));
            Assert.IsTrue(field.TryHarvest(1, 6));
            Assert.IsEmpty(rolls);
            Assert.AreEqual(4, field.Seeds);
            Assert.AreEqual(3 + (first < 25 ? 1 : 0) + (second < 25 ? 1 : 0), field.Harvest);
            Assert.AreEqual(first == second ? 1 : 2, field.SeedStorage.Slots.Count);
            Assert.AreEqual(1, field.FruitStorage.Slots.Count);
            Assert.AreEqual(field.Harvest, field.FruitStorage.Slots[0].Count);
            Assert.IsEmpty(field.FruitStorage.Slots[0].Variety.Mutations);
        }

        [Test]
        public void MutatedHarvestFirstMergesWithLaterPlainFruitButNotWithOtherCrops()
        {
            var field = new Field(3, _ => 99);
            var carrot = new CropType("Морковка", 5, 2, 1, 25, mutationPool: new MutationPool(Fertility));
            var cabbage = new CropType("Капуста", 10, 2, 1, 25, mutationPool: carrot.MutationPool);
            field.PlaceRipe(0, new Variety(carrot, Fertility.Id));
            field.PlaceRipe(1, new Variety(carrot));
            field.PlaceRipe(2, new Variety(cabbage, Fertility.Id));
            for (int i = 0; i < 3; i++) Assert.IsTrue(field.TryHarvest(i, 0));

            var fruits = field.FruitStorage.Slots;
            Assert.AreEqual(2, fruits.Count);
            Assert.AreSame(carrot, fruits[0].Variety.Crop);
            Assert.AreEqual(3, fruits[0].Count);
            Assert.AreSame(cabbage, fruits[1].Variety.Crop);
            Assert.AreEqual(2, fruits[1].Count);
            foreach (var slot in fruits) Assert.IsEmpty(slot.Variety.Mutations);
            var seeds = field.SeedStorage.Slots;
            Assert.AreEqual(3, seeds.Count);
            Assert.AreEqual("Плодовитость", seeds[0].Variety.MutationNames);
            Assert.IsEmpty(seeds[1].Variety.Mutations);
            Assert.AreEqual("Плодовитость", seeds[2].Variety.MutationNames);
        }

        [Test]
        public void FertilityPassesToBothSeedsAndDoesNotStack()
        {
            var field = new Field(1, _ => 0);
            var crop = new CropType("A", 5, 2, 3, 100, mutationPool: new MutationPool(Fertility));
            field.SeedStorage.Add(new Variety(crop, Fertility.Id), 1);
            for (int generation = 0; generation < 3; generation++)
            {
                Assert.IsTrue(field.TryPlant(0, field.SeedStorage.Slots[0], generation * 5));
                Assert.AreEqual("Плодовитость", field.PlantedAt(0).MutationNames);
                Assert.IsTrue(field.TryHarvest(0, (generation + 1) * 5, out var result));
                Assert.AreEqual(1, result.Seeds.Count);
                Assert.AreEqual(2, result.Seeds[0].Count);
                Assert.AreEqual(1, field.SeedStorage.Slots.Count);
                var slot = field.SeedStorage.Slots[0];
                Assert.AreEqual(generation + 2, slot.Count);
                CollectionAssert.AreEqual(new[] { "fertility" }, slot.Variety.Mutations);
                Assert.AreEqual(4, slot.Variety.FruitYield);
                Assert.AreEqual(4 * (generation + 1), field.Harvest);
            }
        }

        [Test]
        public void SelectionUsesWeightsAndEachSeedInheritsIndependently()
        {
            var pool = new MutationPool(Fertility, new Mutation("second", "B", 50, 50, 2));
            var crop = new CropType("A", 1, 2, 1, 25, mutationPool: pool);
            var rolls = new System.Collections.Generic.Queue<int>(new[] { 0, 100, 0, 99, 49, 99, 50, 99 });
            var field = new Field(1, _ => rolls.Dequeue());
            field.PlaceRipe(0, new Variety(crop, "fertility"));
            Assert.IsTrue(field.TryUse(0, 0));
            Assert.AreEqual(2, field.Harvest);
            Assert.IsTrue(field.TryPlant(0, field.SeedStorage.Slots[0], 0));
            Assert.AreEqual(4, field.PlantedAt(0).FruitYield);
            Assert.IsTrue(field.TryHarvest(0, 1, out var result));
            Assert.IsEmpty(rolls);
            Assert.AreEqual(2, field.SeedStorage.Slots.Count);
            Assert.AreEqual(4, result.Seeds[0].Variety.FruitYield);
            Assert.AreEqual(2, result.Seeds[1].Variety.FruitYield);
            Assert.Throws<System.ArgumentException>(() => new MutationPool(Fertility, Fertility));
            Assert.Throws<System.ArgumentException>(() => new MutationPool(new Mutation("x", "X", 1, 101, 0)));
        }

        [Test]
        public void TwoStartingCropsKeepSeparateHarvestAndGrowthTimes()
        {
            var field = new Field(2);
            var carrot = new Variety(new CropType("Морковка", 5, 2, 1, 25));
            var cabbage = new Variety(new CropType("Капуста", 10, 2, 1, 25));
            field.PlaceRipe(0, carrot);
            Assert.Throws<System.InvalidOperationException>(() => field.PlaceRipe(0, cabbage));
            field.PlaceRipe(1, cabbage);
            Assert.IsTrue(field.TryHarvest(0, 0));
            Assert.IsTrue(field.TryHarvest(1, 0));
            Assert.IsTrue(field.TryPlant(0, field.SeedStorage.Slots[1], 0));
            Assert.IsTrue(field.TryPlant(1, field.SeedStorage.Slots[0], 0));
            Assert.IsTrue(field.TryHarvest(1, 5));
            Assert.AreEqual(.5, field.Progress(0, 5));
            Assert.IsFalse(field.TryHarvest(0, 9.999));
            Assert.IsTrue(field.TryHarvest(0, 10));
            Assert.AreEqual(2, field.FruitStorage.Slots[1].Count);
            Assert.AreEqual(3, field.SeedStorage.Slots[1].Count);
        }

        [Test]
        public void SeedsGroupByTypeAndMutationSetOnly()
        {
            var stock = new Storage();
            var type = new CropType("A", 5, 2, 1, 25);
            stock.Add(new Variety(type, "B", "A"), 2);
            stock.Add(new Variety(type, "A", "B"), 3);
            stock.Add(new Variety(type), 1);
            stock.Add(new Variety(type, "A"), 1);
            stock.Add(new Variety(new CropType("A", 5, 2, 1, 25)), 1);
            Assert.AreEqual(4, stock.Slots.Count);
            Assert.AreEqual(5, stock.Slots[0].Count);
            Assert.AreEqual(8, stock.Total);
            Assert.Throws<System.ArgumentOutOfRangeException>(() => stock.Add(new Variety(type), 0));
        }

        [Test]
        public void PlantConsumesOnlyTheChosenSeedAndHarvestRestoresItsVariety()
        {
            var field = new Field(2, 5, 2, 1, 0);
            var variety = new Variety(new CropType("B", 10, 3, 2, 25), "A");
            field.SeedStorage.Add(variety, 1);
            var seed = field.SeedStorage.Slots[0];
            Assert.IsFalse(field.TryPlant(0, seed, 0));
            Assert.IsTrue(field.TryHarvest(0, 0));
            Assert.IsFalse(field.TryPlant(0, field.FruitStorage.Slots[0], 0));
            Assert.IsTrue(field.TryPlant(1, seed, 0));
            Assert.IsFalse(field.TryPlant(0, seed, 0));
            Assert.AreEqual(1, field.SeedStorage.Slots.Count);
            Assert.AreEqual(2, field.Seeds);
            Assert.AreEqual(1, field.Harvest);
            Assert.IsFalse(field.TryHarvest(1, 9.99));
            Assert.IsTrue(field.TryHarvest(1, 10));
            Assert.IsFalse(field.TryHarvest(1, 10));
            Assert.AreSame(variety, field.SeedStorage.Slots[1].Variety);
            Assert.AreEqual(3, field.SeedStorage.Slots[1].Count);
            Assert.AreEqual(2, field.FruitStorage.Slots[1].Count);
            Assert.AreEqual(5, field.Seeds);
            Assert.AreEqual(3, field.Harvest);
        }

        [Test]
        public void StartsWithOneRipeCropAndNoFreeSeeds()
        {
            var field = new Field(16, 5, 2, 1, 5);
            Assert.AreEqual(16, field.Count);
            for (int i = 0; i < field.Count; i++)
                Assert.AreEqual(i != 5, field.IsEmpty(i));
            Assert.IsFalse(field.TryUse(6, 0));
            Assert.IsTrue(field.TryUse(5, 0));
            Assert.AreEqual(2, field.Seeds);
            Assert.AreEqual(1, field.Harvest);
            Assert.IsTrue(field.IsEmpty(5));
        }

        [Test]
        public void StaggeredPlantsHaveSeparateTimersAndCannotBeHarvestedEarly()
        {
            var field = new Field(16, 5, 2, 1, 5);
            field.TryUse(5, 0);
            Assert.IsTrue(field.TryUse(0, 1));
            Assert.IsTrue(field.TryUse(15, 2));
            Assert.IsFalse(field.TryUse(1, 3));
            Assert.IsFalse(field.TryUse(0, 5.999));
            Assert.AreEqual(0, field.Seeds);
            Assert.IsTrue(field.TryUse(0, 6));
            Assert.IsFalse(field.TryUse(15, 6));
            Assert.IsTrue(field.TryUse(15, 7));
            Assert.AreEqual(4, field.Seeds);
            Assert.AreEqual(3, field.Harvest);
        }

        [Test]
        public void GrowthAndYieldFollowConfiguration()
        {
            var field = new Field(1, 2, 3, 4, 0);
            field.TryUse(0, 0);
            field.TryUse(0, 0);
            Assert.AreEqual(0.5, field.Progress(0, 1));
            Assert.IsTrue(field.TryUse(0, 2));
            Assert.AreEqual(5, field.Seeds);
            Assert.AreEqual(8, field.Harvest);
        }
    }
}
