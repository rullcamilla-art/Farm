using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Farm.Tests
{
    public class BalanceTests
    {
        const string Plants = @"# Баланс

| ID | Растение | Семян за сбор | Время роста, с | Шанс мутации | Плодов за сбор | Стоимость покупки семян | Стоимость продажи плода | Урон атаки | Скорость атаки, с/атака | Время роста в бою, раунды | Уровень для открытия | опыт при взращивании | Цена покупки в бою | Цена продажи в бою |
|---|---|---:|---:|---:|---:|---:|---:|---|---|---|---|---|---|---|
| carrot | [[Морковка]] | 3 | 12,5 | 100% | 4 | 50 | 10 | 1 | 5,25 | 0 | 1 | 10 | 7 | 5 |
| cabbage | Капуста | 1 | 2.5 | 0 | 2 | 100 | 20 | 3 | 10 | 2 | 2 | 18 | 11 | 0 |

Примечание";
        const string Levels = @"| Уровень | Опыт с прошлого уровня |
|---|---|
| 1 | 0 |
| 2 | 20 |
| 3 | 30 |";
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
            File.WriteAllText(LevelFile, Levels);
            Directory.CreateDirectory(Path.GetDirectoryName(AbilityFile));
            File.WriteAllText(AbilityFile, Abilities);
            File.WriteAllText(MutationFile, Mutations);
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
            File.Delete(LevelFile);
            File.Delete(MutationFile);
            File.Delete(AbilityFile);
            Directory.Delete(Path.GetDirectoryName(AbilityFile));
            Directory.Delete(path);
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
            File.WriteAllText(LevelFile, Levels.Replace("20", "5").Replace("30", "10") + "\n| 4 | 25 |");
            BalanceTables.Read(path, crops).Apply(field, 0);
            Assert.IsFalse(field.TryCross(0, 0, 0, out _));
            Assert.IsTrue(field.TryCross(0, 1, 0, out var result));
            Assert.AreEqual(20, result.ExperienceGained);
            Assert.AreEqual(3, field.Level);
            Assert.AreEqual(5, field.LevelProgress);
            Assert.IsFalse(field.TryCross(0, 1, 0, out _));
            Assert.AreEqual(20, field.Experience);
        }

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
        [TestCase("5,25", "0")]
        [TestCase("5,25", "0.0001")]
        [TestCase("5,25 | 0", "5 | -1")]
        [TestCase("1 | 5,25", "0 | 5,25")]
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
