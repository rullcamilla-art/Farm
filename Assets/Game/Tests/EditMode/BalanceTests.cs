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

| ID | Растение | Семян за сбор | Время роста, с | Шанс мутации | Плодов за сбор | Стоимость покупки семян | Стоимость продажи плода | Урон атаки | Скорость атаки, с/атака | Время роста в бою, раунды |
|---|---|---:|---:|---:|---:|---:|---:|---|---|---|
| carrot | [[Морковка]] | 3 | 12,5 | 100% | 4 | 50 | 10 | 1 | 5,25 | 0 |
| cabbage | Капуста | 1 | 2.5 | 0 | 2 | 100 | 20 | 3 | 10 | 2 |

Примечание";
        const string Mutations = @"| Мутация | Вес | Доп. плоды | Шанс наследования | ID | Множитель продажи плода |
|---|---|---|---|---|---|
| [[Плодовитость]] | 60 | 2 | 40 % | fertility | 1 |
| Бонус | 40 | 3 | 100 | bonus | 2 |";

        string path;
        Dictionary<string, CropType> crops;
        string PlantFile => Path.Combine(path, BalanceTables.Plants);
        string MutationFile => Path.Combine(path, BalanceTables.Mutations);

        [SetUp]
        public void SetUp()
        {
            path = Directory.CreateDirectory(Path.Combine("Temp", Guid.NewGuid().ToString("N"))).FullName;
            File.WriteAllText(PlantFile, Plants);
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
            File.Delete(MutationFile);
            Directory.Delete(path);
        }

        [Test]
        public void BedColorsFollowTheMutationIdsWhenReloaded()
        {
            File.WriteAllText(MutationFile, @"| Мутация | Цвет грядки | Вес | Доп. плоды | Шанс наследования | ID | Множитель продажи плода |
|---|---|---|---|---|---|---|
| Плодовитость | Золотой | 60 | 2 | 40 % | fertility | 1 |
| Бонус | #33CCBB | 40 | 3 | 100 | bonus | 2 |");
            BalanceTables.Read(path, crops).Apply(new Field(1), 0);
            var pool = crops["carrot"].MutationPool;
            Assert.AreEqual(new Color32(255, 202, 25, 255), pool.Find("fertility").BedColor);
            Assert.AreEqual(new Color32(51, 204, 187, 255), pool.Find("bonus").BedColor);
        }

        [TestCase("неизвестный")]
        [TestCase("Фиолетовый")]
        public void BadOrRepeatedColorRejectsTheTable(string value)
        {
            File.WriteAllText(MutationFile, $@"| Мутация | Вес | Доп. плоды | Шанс наследования | ID | Множитель продажи плода | Цвет грядки |
|---|---|---|---|---|---|---|
| Плодовитость | 60 | 2 | 40 % | fertility | 1 | Фиолетовый |
| Бонус | 40 | 3 | 100 | bonus | 2 | {value} |");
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
            Assert.AreEqual(5250, carrot.Battle.IntervalMs);
            Assert.AreEqual(2, crops["cabbage"].Battle.Growth);
            Assert.AreEqual(3, crops["cabbage"].Battle.Damage);
            Assert.AreEqual(10, field.FruitStorage.Slots[0].Variety.SalePrice);
            Assert.AreEqual(20, new Variety(carrot, "bonus").SalePrice);
            Assert.AreEqual("Плодовитость", slot.Variety.MutationNames);
            Assert.AreEqual(6, slot.Variety.FruitYield);
            Assert.AreEqual(2.5, crops["cabbage"].GrowthSeconds);
            Assert.AreEqual(ProduceIcon.Cabbage, crops["cabbage"].Icon);
            Assert.AreEqual(40, carrot.MutationPool.Find("fertility").InheritanceChance);
            Assert.IsTrue(field.TryHarvest(1, 7, out var next));
            Assert.AreEqual(6, next.FruitCount);
            Assert.AreEqual(3, next.Seeds[0].Count);
            Assert.AreEqual("Бонус", next.Seeds[0].Variety.MutationNames);
            Assert.AreEqual(7, next.Seeds[0].Variety.FruitYield);
        }

        [TestCase("2.5", "0")]
        [TestCase("2.5", "NaN")]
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
        [TestCase("2 |", "-2 |")]
        [TestCase("bonus", "fertility")]
        [TestCase("fertility", "other")]
        [TestCase("bonus | 2", "bonus | 0")]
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
