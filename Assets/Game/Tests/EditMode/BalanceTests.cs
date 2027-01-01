using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Farm.Tests
{
    public class BalanceTests
    {
        const string Plants = @"# Баланс

| ID | Растение | Семян за сбор | Время роста, с | Шанс мутации | Плодов за сбор | Стоимость покупки семян | Стоимость продажи плода | Урон атаки | Скорость атаки, с/атака | Время роста в бою, раунды | Уровень для открытия | опыт при взращивании | Цена покупки в бою | Цена продажи в бою | Вес ежедневной награды | Вес семени в компостере | Вес плода в компостере | Пул боевого магазина |
|---|---|---:|---:|---:|---:|---:|---:|---|---|---|---|---|---|---|---|---|---|---|
| carrot | [[Морковка]] | 3 | 12,5 | 100% | 4 | 50 | 10 | 1 | 5,25 | 0 | 1 | 10 | 7 | 5 | 3 | 6 | 8 | 9 |
| cabbage | Капуста | 1 | 2.5 | 0 | 2 | 100 | 20 | 3 | 10 | 2 | 2 | 18 | 11 | 0 | 1 | 4 | 5 | 4 |

Примечание";
        const string Levels = @"| Уровень | Опыт с прошлого уровня | Грядок |
|---|---|---|
| 1 | 0 | 4 |
| 2 | 20 | 9 |
| 3 | 30 | 16 |";
        const string Mutations = @"| Мутация | ID | Сила | Вес | Шанс наследования | Цвет грядки | Удобрений за раунд |
|---|---|---|---|---|---|---|
| [[Плодовитость]] | fertility | 2 | 60 | 40 % | Фиолетовый | 0 |
| [[Золотая лихорадка]] | gold_rush | 2 | 40 | 100% | Золотой | 3 |
| [[Распространитель]] | spreader | 2 | 10 | 50% | Голубой | 0 |
| Ядовитость | toxicity | 1 | 10 | 100% | Зелёный | 0 |
| Вампир | vampire | 25% | 10 | 100% | Красный | 0 |
| Хищник | predator | 3 | 10 | 100% | Оранжевый | 0 |
| Сверхэкспрессия | overexpression | 25% | 10 | 100% | Розовый | 0 |";

        const string Abilities = @"| ID | Действие | Сила | Шанс ответа |
|---|---|---|---|
| carrot | Блокировка | 1,25 | 0% |
| cabbage | Броня | 13 | 0% |

| ID | Урон за очко | Интервал, с | Число срабатываний |
|---|---|---|---|
| burn | 2 | 0,7 | 5 |
| poison | 3 | 1 | 2 |";
        string path;
        string AbilityFile => Path.Combine(path, BalanceTables.Abilities);
        Dictionary<string, CropType> crops;
        string PlantFile => Path.Combine(path, BalanceTables.Plants);
        string LevelFile => Path.Combine(path, BalanceTables.Levels);
        string MutationFile => Path.Combine(path, BalanceTables.Mutations);

        [SetUp]
        public void SetUp()
        {
            path = Directory.CreateDirectory(Path.Combine("Temp", Guid.NewGuid().ToString("N"))).FullName;
            File.WriteAllText(PlantFile, Plants);
            File.WriteAllText(Path.Combine(path, BalanceTables.Leagues),
                "| ID | Лига | Иконка | Рейтинг от | Минут за раунд | Скидка | Мутация, п.п. | ID растения | Семян |\n" +
                "|---|---|---|---|---|---|---|---|---|\n" +
                string.Join("\n", Enumerable.Range(1, 5).Select(id =>
                    $"| {id} | Лига {id} | Росток | {(id - 1) * 1100} | {id} | {(id - 1) * 10}% | {id - 1} | carrot | {id} |")));
            File.WriteAllText(Path.Combine(path, BalanceTables.Rewards),
                "| День | Награда | 4 грядки | 9 грядок | 16 грядок |\n|---|---|---|---|---|\n" +
                string.Join("\n", Enumerable.Range(1, 7).Select(day =>
                    $"| {day} | {(day % 2 == 0 ? "Часы" : "Семена")} | 2 | 3 | 4 |")));
            File.WriteAllText(LevelFile, Levels);
            Directory.CreateDirectory(Path.GetDirectoryName(AbilityFile));
            File.WriteAllText(AbilityFile, Abilities);
            File.WriteAllText(MutationFile, Mutations);
            string vault = BalanceTables.DirectoryFor(Application.dataPath, true);
            File.Copy(Path.Combine(vault, BalanceTables.ComposterFile), Path.Combine(path, BalanceTables.ComposterFile));
            File.Copy(Path.Combine(vault, BalanceTables.HumusFile), Path.Combine(path, BalanceTables.HumusFile));
            crops = new Dictionary<string, CropType>
            {
                ["carrot"] = new("A", 5, 2, 1, 25, mutationPool: new MutationPool(new Mutation("fertility", "F", 1, 100, 1))),
                ["cabbage"] = new("B", 10, 2, 1, 25, ProduceIcon.Cabbage)
            };
        }

        [TearDown]
        public void Clean()
        {
            File.Delete(PlantFile);
            File.Delete(Path.Combine(path, BalanceTables.Rewards));
            File.Delete(Path.Combine(path, BalanceTables.Leagues));
            File.Delete(LevelFile);
            File.Delete(MutationFile);
            File.Delete(AbilityFile);
            File.Delete(Path.Combine(path, BalanceTables.ComposterFile));
            File.Delete(Path.Combine(path, BalanceTables.HumusFile));
            Directory.Delete(Path.GetDirectoryName(AbilityFile));
            Directory.Delete(path);
        }

        [Test]
        public void LeagueThresholdsDiscountOrdersAndBoostMutationRolls()
        {
            File.WriteAllText(PlantFile, Plants.Replace("100%", "99%"));
            var field = new Field(4, limit => limit == 100 ? 99 : 0);
            var carrot = crops["carrot"];
            field.RegisterCrop(carrot);
            BalanceTables.Read(path, crops).Apply(field, 0);
            field.RestoreProgress(135, 0, 0, 0);
            field.Profile.rating = 1099;
            Assert.AreEqual(50, field.ShopPrice(carrot.SeedPrice));
            field.Profile.rating = 1100;
            Assert.AreEqual("Лига 2", field.CurrentLeague.Name);
            Assert.AreEqual(100, field.MutationChance(carrot));
            Assert.AreEqual(1, field.ShopPrice(Field.ClockPrice));
            Assert.IsTrue(field.TryBuySeed(carrot));
            var order = new Purchase { Brushes = 1 };
            order.Seeds[carrot] = 1;
            Assert.IsTrue(field.TryBuy(order));
            Assert.Zero(field.Coins);
            Assert.AreEqual(2, field.Seeds);
            field.PlaceRipe(0, new Variety(carrot));
            Assert.IsTrue(field.TryHarvest(0, 0, out var result));
            Assert.IsTrue(result.Seeds.All(s => s.Variety.Mutations.Count == 1));
            field.Profile.rating--;
            Assert.AreEqual(99, field.MutationChance(carrot));
            Assert.AreEqual(50, field.ShopPrice(carrot.SeedPrice));
        }

        [Test]
        public void LeagueGrowthKeepsFractionalMinutes()
        {
            string file = Path.Combine(path, BalanceTables.Leagues);
            File.WriteAllText(file, File.ReadAllText(file).Replace("1100 | 2 |", "1100 | 1,5 |"));
            var field = new Field(4);
            BalanceTables.Read(path, crops).Apply(field, 0);
            Assert.AreEqual(1.5, field.LeagueAt(1100).Minutes);
        }

        [TestCase("1100", "0")]
        [TestCase("1100", "2200")]
        [TestCase("Росток", "Опечатка")]
        [TestCase("10%", "101%")]
        [TestCase("carrot", "unknown")]
        public void BadLeagueRowsAreRejectedBeforeApplying(string value, string replacement)
        {
            string file = Path.Combine(path, BalanceTables.Leagues);
            File.WriteAllText(file, File.ReadAllText(file).Replace(value, replacement));
            var error = Assert.Throws<InvalidDataException>(() => BalanceTables.Read(path, crops));
            StringAssert.Contains("Рейтинг.md, строка", error.Message);
            Assert.AreEqual(1, crops["carrot"].SeedPrice);
        }

        [Test]
        public void NewMutationsRespectAttackTypeWeightsAndReloadOnExistingSeeds()
        {
            var crop = crops["carrot"];
            var plant = new Variety(crop, "spreader", "overexpression", "predator", "vampire", "toxicity");
            BalanceTables.Read(path, crops).ApplyDefinitions();
            Assert.AreEqual(5, plant.SeedYield);
            Assert.AreEqual(1563, plant.Battle.Ability.Power);
            Assert.Zero(plant.Battle.Poison);
            Assert.Zero(plant.Battle.LifeSteal);
            var supportSeed = crop.MutationPool.CreateSeed(plant, _ => 0);
            CollectionAssert.AreEquivalent(new[] { "spreader", "overexpression", "fertility" }, supportSeed.Mutations);
            var field = new Field(2);
            field.PlaceRipe(0, plant);
            field.PlaceRipe(1, new Variety(crop, "fertility"));
            Assert.IsTrue(field.TryCross(0, 1, 0, out var crossed));
            Assert.IsTrue(crossed.Seeds[0].Variety.Matches(supportSeed));
            Variety Roll(int total, int choice) => crop.MutationPool.CreateSeed(new Variety(crop), limit =>
            {
                if (limit == 100) return 0;
                Assert.AreEqual(total, limit);
                return choice;
            });
            Assert.AreEqual("spreader", Roll(120, 109).Mutations[0]);
            Assert.AreEqual("overexpression", Roll(120, 110).Mutations[0]);
            File.WriteAllText(AbilityFile, Abilities.Replace("Блокировка | 1,25", "Поджог | 6"));
            File.WriteAllText(MutationFile, Mutations.Replace("spreader | 2", "spreader | 1")
                .Replace("toxicity | 1 | 10", "toxicity | 4 | 20"));
            BalanceTables.Read(path, crops).ApplyDefinitions();
            Assert.AreEqual(4, plant.SeedYield);
            Assert.AreEqual(5, plant.Battle.Damage);
            Assert.AreEqual(8, plant.Battle.Ability.Power);
            Assert.AreEqual(4, plant.Battle.Poison);
            Assert.AreEqual(25, plant.Battle.LifeSteal);
            Assert.AreEqual("toxicity", Roll(160, 129).Mutations[0]);
            Assert.AreEqual("vampire", Roll(160, 130).Mutations[0]);
            Assert.AreEqual("predator", Roll(160, 140).Mutations[0]);
        }

        [TestCase("vampire | 25%", "vampire | 101%")]
        [TestCase("spreader | 2", "spreader | 9999")]
        [TestCase("overexpression | 25%", "overexpression | 10001%")]
        [TestCase("toxicity | 1", "toxicity | -1")]
        [TestCase("predator | 3", "predator | 2147483647")]
        [TestCase("predator", "unknown")]
        [TestCase("spreader", "vampire")]
        [TestCase("Красный", "Фиолетовый")]
        [TestCase("Красный", "Голубой")]
        [TestCase("100%", "102%")]
        [TestCase("10 | 50%", "0 | 50%")]
        public void InvalidNewMutationsKeepWorkingBalance(string value, string replacement)
        {
            File.WriteAllText(AbilityFile, Abilities.Replace("Блокировка | 1,25", "Удар | 0"));
            BalanceTables.Read(path, crops).ApplyDefinitions();
            var pool = crops["carrot"].MutationPool;
            File.WriteAllText(MutationFile, Mutations.Replace(value, replacement));
            Assert.Throws<InvalidDataException>(() => BalanceTables.Read(path, crops).ApplyDefinitions());
            Assert.AreSame(pool, crops["carrot"].MutationPool);
        }

        [Test]
        public void OnlySuccessfulHarvestAwardsExperienceAndUnlocksPurchases()
        {
            var field = new Field(3, _ => 0);
            var carrot = new Variety(crops["carrot"], "fertility");
            var cabbage = crops["cabbage"];
            field.PlaceRipe(0, carrot);
            field.PlaceRipe(1, carrot);
            field.PlaceRipe(2, new Variety(cabbage));
            BalanceTables.Read(path, crops).Apply(field, 0);
            field.FruitStorage.Add(new Variety(cabbage), 5);
            for (int i = 0; i < 5; i++) Assert.IsTrue(field.TrySellFruit(field.FruitStorage.Slots[0]));
            Assert.AreEqual(100, field.Coins);
            Assert.AreEqual(0, field.Experience);
            Assert.IsTrue(field.TryHarvest(0, 0, out var first));
            Assert.AreEqual(6, first.FruitCount);
            Assert.AreEqual(10, first.ExperienceGained);
            Assert.IsFalse(field.TryHarvest(0, 0));
            Assert.IsTrue(field.TryPlant(0, field.SeedStorage.Slots[0], 0));
            Assert.IsFalse(field.TryHarvest(0, 1));
            Assert.IsFalse(field.TryBuySeed(cabbage));
            Assert.AreEqual(100, field.Coins);
            Assert.AreEqual(10, field.LevelProgress);
            Assert.IsTrue(field.TryHarvest(1, 1, out var second));
            Assert.AreEqual(1, second.PreviousLevel);
            Assert.AreEqual(2, second.Level);
            Assert.AreEqual(0, field.LevelProgress);
            Assert.IsTrue(field.TryBuySeed(cabbage));
            Assert.IsTrue(field.TryHarvest(2, 1));
            Assert.AreEqual(18, field.LevelProgress);
            Assert.AreEqual(30, field.LevelCost);

            File.WriteAllText(LevelFile, Levels.Replace("20", "15"));
            BalanceTables.Read(path, crops).Apply(field, 1);
            Assert.AreEqual(38, field.Experience);
            Assert.AreEqual(23, field.LevelProgress);
            Assert.IsTrue(field.TryHarvest(0, 20, out var last));
            Assert.AreEqual(7, last.ExperienceGained);
            Assert.IsTrue(field.AtMaxLevel);
            Assert.AreEqual(3, field.Level);
            field.PlaceRipe(0, carrot);
            Assert.IsTrue(field.TryHarvest(0, 21, out var extra));
            Assert.AreEqual(0, extra.ExperienceGained);
            Assert.AreEqual(45, field.Experience);
        }

        [Test]
        public void CrossingCountsBothPlotsAndCarriesSurplusAcrossLevels()
        {
            var field = new Field(2);
            var plant = new Variety(crops["carrot"], "fertility");
            field.PlaceRipe(0, plant);
            field.PlaceRipe(1, plant);
            File.WriteAllText(LevelFile, Levels.Replace("20", "5").Replace("30", "10") + "\n| 4 | 25 | 16 |");
            BalanceTables.Read(path, crops).Apply(field, 0);
            Assert.IsFalse(field.TryCross(0, 0, 0, out _));
            Assert.IsTrue(field.TryCross(0, 1, 0, out var result));
            Assert.AreEqual(20, result.ExperienceGained);
            Assert.AreEqual(3, field.Level);
            Assert.AreEqual(5, field.LevelProgress);
            Assert.IsFalse(field.TryCross(0, 1, 0, out _));
            Assert.AreEqual(20, field.Experience);
        }

        [Test]
        public void ExpansionsFollowTheNearCornerAndPreserveOlderCrops()
        {
            var field = new Field(16);
            var plant = new Variety(crops["carrot"]);
            BalanceTables.Read(path, crops).Apply(field, 0);
            field.SeedStorage.Add(plant, 2);
            int[] Plantable() => Enumerable.Range(0, field.Count).Where(field.CanPlant).ToArray();
            CollectionAssert.AreEqual(new[] { 0, 1, 4, 5 }, Plantable());
            Assert.IsFalse(field.TryPlant(2, field.SeedStorage.Slots[0], 0));
            Assert.AreEqual(2, field.Seeds);
            field.RestoreProgress(0, 0, 0, 20);
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 4, 5, 6, 8, 9, 10 }, Plantable());
            field.RestoreProgress(0, 0, 0, 50);
            Assert.AreEqual(16, Plantable().Length);
            Assert.IsTrue(field.TryPlant(15, field.SeedStorage.Slots[0], 0));
            field.RestoreProgress(0, 0, 0, 0);
            Assert.IsFalse(field.IsLocked(15));
            Assert.IsTrue(field.TryHarvest(15, 20));
            Assert.IsTrue(field.IsLocked(15));
            Assert.IsFalse(field.TryPlant(15, field.SeedStorage.Slots[0], 21));
        }

        [TestCase("0 | 4", "0 | 9")]
        [TestCase("20 | 9", "20 | 16")]
        [TestCase("30 | 16", "30 | 9")]
        [TestCase("30 | 16", "30 | 4")]
        [TestCase("1 | 0", "1 | 1")]
        [TestCase("2 | 20", "3 | 20")]
        [TestCase("3 | 30", "2 | 30")]
        [TestCase("3 | 30", "3 | 20")]
        [TestCase("3 | 30", "3 | -2")]
        public void InvalidLevelTableKeepsCurrentProgress(string value, string replacement)
        {
            var field = new Field(1, new Variety(crops["carrot"]), 0);
            BalanceTables.Read(path, crops).Apply(field, 0);
            Assert.IsTrue(field.TryHarvest(0, 0));
            File.WriteAllText(LevelFile, Levels.Replace(value, replacement));
            var error = Assert.Throws<InvalidDataException>(() => BalanceTables.Read(path, crops).Apply(field, 1));
            StringAssert.Contains(BalanceTables.Levels, error.Message);
            Assert.AreEqual(10, field.LevelProgress);
            Assert.AreEqual(20, field.LevelCost);
        }

        [TestCase("Броня", "Нет")]
        [TestCase("1,25", "0")]
        [TestCase("13", "-1")]
        [TestCase("0%", "101%")]
        [TestCase("cabbage", "carrot")]
        [TestCase("poison", "other")]
        [TestCase("0,7", "0,0001")]
        [TestCase("1 | 2 |", "1 | 0 |")]
        public void InvalidAbilityKeepsPreviousEffects(string value, string replacement)
        {
            var field = new Field(1);
            BalanceTables.Read(path, crops).Apply(field, 0);
            Assert.AreEqual(1250, crops["carrot"].Battle.Ability.Power);
            Assert.AreEqual(700, field.Effects.burn.IntervalMs);
            Assert.AreEqual(3, field.Effects.poison.Damage);
            File.WriteAllText(AbilityFile, Abilities.Replace(value, replacement));
            var error = Assert.Throws<InvalidDataException>(() => BalanceTables.Read(path, crops).Apply(field, 1));
            StringAssert.Contains(BalanceTables.Abilities, error.Message);
            Assert.AreEqual(13, crops["cabbage"].Battle.Ability.Power);
            Assert.AreEqual(2, field.Effects.poison.Ticks);
        }

        [Test]
        public void BedColorsFollowTheMutationIdsWhenReloaded()
        {
            File.WriteAllText(MutationFile, Mutations.Replace("Золотой", "#33CCBB").Replace("Фиолетовый", "Золотой"));
            BalanceTables.Read(path, crops).Apply(new Field(1), 0);
            var pool = crops["carrot"].MutationPool;
            Assert.AreEqual(new Color32(255, 202, 25, 255), pool.Find("fertility").BedColor);
            Assert.AreEqual(new Color32(51, 204, 187, 255), pool.Find("gold_rush").BedColor);
        }

        [TestCase("неизвестный")]
        [TestCase("Фиолетовый")]
        public void BadOrRepeatedColorRejectsTheTable(string value)
        {
            File.WriteAllText(MutationFile, Mutations.Replace("Золотой", value));
            var error = Assert.Throws<InvalidDataException>(() => BalanceTables.Read(path, crops));
            StringAssert.Contains("Цвет грядки", error.Message);
        }

        [Test]
        public void LiveReloadKeepsRipePlantsElapsedTimeInventoryAndPastRewards()
        {
            var carrot = crops["carrot"];
            var field = new Field(4, _ => 99);
            var plant = new Variety(carrot, "fertility");
            field.PlaceRipe(0, plant);
            field.PlaceRipe(1, plant);
            Assert.IsTrue(field.TryHarvest(0, 0, out var receipt));
            field.SeedStorage.Add(plant, 2);
            var slot = field.SeedStorage.Slots[0];
            Assert.IsTrue(field.TryPlant(2, slot, 1));
            Assert.IsTrue(field.TryPlant(3, slot, 5));
            BalanceTables.Read(path, crops).Apply(field, 7);
            Assert.AreEqual(1, field.Progress(1, 7));
            Assert.AreEqual(1, field.Progress(2, 7));
            Assert.AreEqual(2 / 12.5, field.Progress(3, 7), 0.00001);
            Assert.AreEqual(2, receipt.FruitCount);
            Assert.AreEqual(2, field.Harvest);
            Assert.AreEqual(2, field.Seeds);
            Assert.AreSame(slot, field.SeedStorage.Slots[0]);
            Assert.AreEqual("Морковка", carrot.Name);
            Assert.AreEqual(50, carrot.SeedPrice);
            Assert.AreEqual(7, carrot.BattleBuyPrice);
            Assert.AreEqual(5, carrot.BattleSellPrice);
            Assert.AreEqual(9, carrot.BattlePool);
            Assert.AreEqual(4, crops["cabbage"].BattlePool);
            Assert.Zero(crops["cabbage"].BattleSellPrice);
            Assert.AreEqual(5250, carrot.Battle.IntervalMs);
            Assert.AreEqual(2, crops["cabbage"].Battle.Growth);
            Assert.AreEqual(3, crops["cabbage"].Battle.Damage);
            Assert.AreEqual(10, field.FruitStorage.Slots[0].Variety.SalePrice);
            Assert.AreEqual(20, new Variety(carrot, "gold_rush").SalePrice);
            Assert.AreEqual("Плодовитость", slot.Variety.MutationNames);
            Assert.AreEqual(6, slot.Variety.FruitYield);
            Assert.AreEqual(2.5, crops["cabbage"].GrowthSeconds);
            Assert.AreEqual(ProduceIcon.Cabbage, crops["cabbage"].Icon);
            Assert.AreEqual(40, carrot.MutationPool.Find("fertility").InheritanceChance);
            Assert.IsTrue(field.TryHarvest(1, 7, out var next));
            Assert.AreEqual(6, next.FruitCount);
            Assert.AreEqual(3, next.Seeds[0].Count);
            Assert.AreEqual("Золотая лихорадка", next.Seeds[0].Variety.MutationNames);
            Assert.AreEqual(4, next.Seeds[0].Variety.FruitYield);
        }

        [Test]
        public void DailyRewardsRollOnlyUnlockedSeedsAndFollowExpansions()
        {
            var rolls = new Queue<int>(new[] { 0, 2, 2, 3, 0, 3 });
            int calls = 0;
            var field = new Field(16, limit =>
            {
                Assert.AreEqual(calls++ < 2 ? 3 : 4, limit);
                return rolls.Dequeue();
            });
            foreach (var crop in crops.Values) field.RegisterCrop(crop);
            BalanceTables.Read(path, crops).Apply(field, 0);
            Assert.IsTrue(field.TryClaimDailyReward(100, out var first));
            Assert.AreEqual(2, first.Single().Count);
            Assert.AreSame(crops["carrot"], first[0].Variety.Crop);
            Assert.IsEmpty(first[0].Variety.Mutations);
            Assert.IsFalse(field.TryClaimDailyReward(100, out _));
            Assert.IsFalse(field.TryClaimDailyReward(99, out _));
            field.RestoreProgress(0, 0, 0, 20);
            field.HasChanges = false;
            Assert.IsTrue(field.TryClaimDailyReward(101, out _));
            Assert.IsTrue(field.HasChanges);
            Assert.AreEqual(3, field.Clocks);
            field.RestoreProgress(0, 0, 3, 50);
            Assert.IsTrue(field.TryClaimDailyReward(102, out var third));
            Assert.AreEqual(2, third.Count);
            Assert.AreEqual(2, third.Single(s => s.Variety.Crop == crops["cabbage"]).Count);
            Assert.AreEqual(6, field.Seeds);
            Assert.IsEmpty(rolls);
        }

        [Test]
        public void TelevisionDrawsOneUnlockedCropAndScalesBothBonusChances()
        {
            var rolls = new Queue<int>(new[] { 2, 0, 3, 1500, 3, 3000 });
            var field = new Field(16, limit =>
            {
                var ticket = rolls.Dequeue();
                Assert.Less(ticket, limit);
                return ticket;
            });
            foreach (var crop in crops.Values) field.RegisterCrop(crop);
            BalanceTables.Read(path, crops).Apply(field, 0);
            Assert.AreEqual(3, field.GrantTelevisionReward(TvReward.Seeds, out var first));
            Assert.AreSame(crops["carrot"], first);
            field.RestoreProgress(0, 0, 0, 20);
            Assert.AreEqual(2, field.GrantTelevisionReward(TvReward.Seeds, out var second));
            Assert.AreSame(crops["cabbage"], second);
            Assert.AreEqual(1, field.GrantTelevisionReward(TvReward.Seeds, out var third));
            Assert.AreSame(second, third);
            Assert.AreEqual(6, field.Seeds);
            Assert.IsTrue(field.SeedStorage.Slots.All(s => s.Count == 3 && s.Variety.Mutations.Count == 0));
            Assert.AreEqual(3, field.Television.SeedCount(first, 1500));
            Assert.AreEqual(2, field.Television.SeedCount(first, 3000));
            Assert.AreEqual(1, field.Television.SeedCount(first, 6000));
            Assert.Zero(field.Daily.Streak);
            Assert.IsEmpty(rolls);
        }

        [Test]
        public void DailyRewardsResetAfterMissAndAfterSevenClaims()
        {
            var field = new Field(16, _ => 0);
            field.RegisterCrop(crops["carrot"]);
            BalanceTables.Read(path, crops).Apply(field, 0);
            field.Daily = new DailyProgress(102, 3);
            Assert.IsTrue(field.TryClaimDailyReward(104, out _));
            Assert.AreEqual(1, field.Daily.Streak);
            for (int day = 2; day <= 7; day++)
            {
                Assert.IsTrue(field.TryClaimDailyReward(103 + day, out _));
                Assert.AreEqual(day, field.Daily.Streak);
            }
            Assert.IsTrue(field.TryClaimDailyReward(111, out _));
            Assert.AreEqual(1, field.Daily.Streak);
            Assert.AreEqual(10, field.Seeds);
            Assert.AreEqual(6, field.Clocks);
        }

        [Test]
        public void DailyRewardsRejectOverflowWithoutConsumingTheDay()
        {
            var field = new Field(16);
            field.RegisterCrop(crops["carrot"]);
            BalanceTables.Read(path, crops).Apply(field, 0);
            field.SeedStorage.Add(new Variety(crops["carrot"]), int.MaxValue);
            Assert.IsFalse(field.TryClaimDailyReward(22, out _));
            Assert.AreEqual(0, field.Daily.Streak);
            field.Daily = new DailyProgress(22, 1);
            field.RestoreProgress(0, 0, int.MaxValue - 1, 0);
            Assert.IsFalse(field.TryClaimDailyReward(23, out _));
            Assert.AreEqual(1, field.Daily.Streak);
        }

        [TestCase("| 7 | Семена | 2 | 3 | 4 |", "")]
        [TestCase("| 7 |", "| 6 |")]
        [TestCase("Часы", "Монеты")]
        [TestCase("Семена | 2", "Семена | 0")]
        public void InvalidDailyRewardsLeaveLastValidSchedule(string from, string to)
        {
            var field = new Field(16);
            BalanceTables.Read(path, crops).Apply(field, 0);
            var original = field.DailyRewards;
            string file = Path.Combine(path, BalanceTables.Rewards);
            File.WriteAllText(file, File.ReadAllText(file).Replace(from, to));
            var error = Assert.Throws<InvalidDataException>(() => BalanceTables.Read(path, crops).Apply(field, 0));
            StringAssert.Contains(BalanceTables.Rewards, error.Message);
            Assert.AreSame(original, field.DailyRewards);
        }

        [TestCase("7 | 5 | 3", "7 | 5 | 0")]
        [TestCase("7 | 5 | 3", "7 | 5 | 2147483647")]
        [TestCase("11 | 0 | 1", "11 | 0 | -1")]
        [TestCase("2.5", "0")]
        [TestCase("2.5", "NaN")]
        [TestCase("2 | 2 | 18", "2 | 4 | 18")]
        [TestCase("2 | 2 | 18", "2 | 2 | 0")]
        [TestCase("0 | 1 | 10", "0 | 2 | 10")]
        [TestCase("2.5", "Infinity")]
        [TestCase("100%", "101%")]
        [TestCase("cabbage", "carrot")]
        [TestCase("cabbage", "unknown")]
        [TestCase("Семян за сбор", "Семена")]
        [TestCase("3 | 12", "0 | 12")]
        [TestCase("3 | 12", "99999999 | 12")]
        [TestCase("Капуста", "Капу|ста")]
        [TestCase("50 | 10", "0 | 10")]
        [TestCase("50 | 10", "50 | -10")]
        [TestCase("7 | 5", "0 | 5")]
        [TestCase("7 | 5", "7 | -1")]
        [TestCase("7 | 5", "7 | 1,5")]
        [TestCase("Цена продажи в бою", "Продажа")]
        [TestCase("Пул боевого магазина", "Пул")]
        [TestCase("8 | 9 |", "8 | -1 |")]
        [TestCase("8 | 9 |", "8 | 1,5 |")]
        [TestCase("8 | 9 |", "8 | 2147483647 |")]
        [TestCase("5,25", "0")]
        [TestCase("5,25", "0.0001")]
        [TestCase("5,25 | 0", "5 | -1")]
        [TestCase("1 | 5,25", "0 | 5,25")]
        [TestCase("6 | 8 |", "0 | 8 |")]
        [TestCase("6 | 8 |", "6 | -1 |")]
        public void InvalidPlantDoesNotPartiallyUpdate(string value, string replacement)
        {
            File.WriteAllText(PlantFile, Plants.Replace(value, replacement));
            var error = Assert.Throws<InvalidDataException>(() => BalanceTables.Read(path, crops));
            StringAssert.Contains(BalanceTables.Plants, error.Message);
            Assert.AreEqual(5, crops["carrot"].GrowthSeconds);
            Assert.AreEqual(1, crops["carrot"].MutationPool.Find("fertility").Weight);
        }

        [TestCase("60", "0")]
        [TestCase("60", "2147483647")]
        [TestCase("40 %", "-1%")]
        [TestCase("fertility | 2", "fertility | -2")]
        [TestCase("fertility | 2", "fertility | 2147483647")]
        [TestCase("gold_rush", "fertility")]
        [TestCase("fertility", "other")]
        [TestCase("gold_rush | 2", "gold_rush | 0")]
        [TestCase("gold_rush | 2", "gold_rush | 1,5")]
        [TestCase("Золотой | 3", "Золотой | -1")]
        [TestCase("Золотой | 3", "Золотой | 1,5")]
        [TestCase("Фиолетовый | 0", "Фиолетовый | 5")]
        [TestCase("Удобрений за раунд", "Удобрения")]
        public void InvalidMutationIdentifiesTheFile(string value, string replacement)
        {
            File.WriteAllText(MutationFile, Mutations.Replace(value, replacement));
            var error = Assert.Throws<InvalidDataException>(() => BalanceTables.Read(path, crops));
            StringAssert.Contains(BalanceTables.Mutations, error.Message);
        }

        [Test]
        public void MissingFileKeepsDefaultsAndCanBeRetried()
        {
            File.Delete(MutationFile);
            Assert.Throws<InvalidDataException>(() => BalanceTables.Read(path, crops));
            Assert.AreEqual(5, crops["carrot"].GrowthSeconds);
            File.WriteAllText(MutationFile, Mutations);
            BalanceTables.Read(path, crops).Apply(new Field(1), 0);
            Assert.AreEqual(12.5, crops["carrot"].GrowthSeconds);
        }

        [Test]
        public void ProjectBuildUsesVaultAndPortableBuildUsesPackagedFiles()
        {
            string root = Directory.GetParent(Application.dataPath).FullName;
            var inProject = Path.Combine(root, "Build-Test", "Farm_Data");
            Assert.AreEqual(BalanceTables.DirectoryFor(Application.dataPath, true), BalanceTables.DirectoryFor(inProject, false));
            var portable = Path.Combine(path, "Build-Test", "Farm_Data");
            Assert.AreEqual(Path.Combine(portable, "StreamingAssets", "Balance"), BalanceTables.DirectoryFor(portable, false));
        }
    }
}
