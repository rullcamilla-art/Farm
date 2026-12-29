using System;
using System.Collections.Generic;
using System.Linq;

namespace Farm
{
    public sealed class HarvestResult
    {
        public Variety Plant { get; }
        public int FruitCount { get; }
        public IReadOnlyList<Storage.Slot> Fruits { get; }
        public IReadOnlyList<Storage.Slot> Seeds { get; }
        public bool IsCross { get; }

        internal HarvestResult(Variety plant, Storage seeds, Variety other = null)
        {
            Plant = plant;
            IsCross = other != null;
            var fruits = new Storage(keepMutations: false);
            fruits.Add(plant, plant.FruitYield);
            if (IsCross) fruits.Add(other, other.FruitYield);
            Fruits = fruits.Slots;
            FruitCount = fruits.Total;
            Seeds = seeds.Slots;
        }
    }

    public sealed class Field
    {
        readonly (Variety variety, double start)[] plots;
        readonly Func<int, int> roll;
        readonly List<CropType> crops = new();
        public IReadOnlyList<CropType> Crops => crops;

        public Storage SeedStorage { get; } = new();
        public Storage FruitStorage { get; } = new(keepMutations: false);
        public int Seeds => SeedStorage.Total;
        public int Harvest => FruitStorage.Total;
        public long Coins { get; private set; }
        public const int BrushPrice = 50;
        public int Brushes { get; private set; } = 3;
        public bool CanBuyBrush => Coins >= BrushPrice && Brushes < int.MaxValue;
        public int Count => plots.Length;

        public Field(int plots, double growthSeconds, int seedYield, int cropYield, int ripePlot)
            : this(plots, new Variety(new CropType("", growthSeconds, seedYield, cropYield, 0)), ripePlot) { }

        public Field(int plots, Variety initial, int ripePlot) : this(plots)
        {
            PlaceRipe(ripePlot, initial);
        }

        public Field(int plots, Func<int, int> roll = null)
        {
            if (plots <= 0) throw new ArgumentOutOfRangeException(nameof(plots));
            this.plots = new (Variety, double)[plots];
            this.roll = roll ?? new Random().Next;
        }

        internal void RegisterCrop(CropType crop)
        {
            if (!crops.Contains(crop)) crops.Add(crop);
        }

        public void PlaceRipe(int plot, Variety initial)
        {
            if (plot < 0 || plot >= Count) throw new ArgumentOutOfRangeException(nameof(plot));
            if (initial == null) throw new ArgumentNullException(nameof(initial));
            if (!IsEmpty(plot)) throw new InvalidOperationException($"Plot {plot} is already occupied.");
            plots[plot] = (initial, double.NegativeInfinity);
            RegisterCrop(initial.Crop);
        }

        internal void KeepRipePlants(double now)
        {
            for (int i = 0; i < plots.Length; i++)
                if (Progress(i, now) >= 1)
                    plots[i].start = double.NegativeInfinity;
        }

        public Variety PlantedAt(int plot) => plots[plot].variety;
        public bool IsEmpty(int plot) => plots[plot].variety == null;

        public bool IsParent(int plot, double now) =>
            plot >= 0 && plot < Count && Progress(plot, now) >= 1 && PlantedAt(plot).Mutations.Count > 0;

        public bool CanCross(int first, int second, double now) =>
            Brushes > 0 && first != second && IsParent(first, now) && IsParent(second, now) &&
            PlantedAt(first).Crop == PlantedAt(second).Crop;

        public bool HasPartner(int plot, double now)
        {
            if (!IsParent(plot, now)) return false;
            for (int i = 0; i < Count; i++)
                if (CanCross(plot, i, now)) return true;
            return false;
        }

        public bool TryBuyBrush()
        {
            if (!CanBuyBrush) return false;
            Coins -= BrushPrice;
            Brushes++;
            return true;
        }

        public bool CanBuySeed(CropType crop) =>
            crops.Contains(crop) && Coins >= crop.SeedPrice && Seeds < int.MaxValue;

        public bool TryBuySeed(CropType crop)
        {
            if (!CanBuySeed(crop)) return false;
            SeedStorage.Add(new Variety(crop), 1);
            Coins -= crop.SeedPrice;
            return true;
        }

        public bool TrySellFruit(Storage.Slot slot)
        {
            if (slot == null) return false;
            long price = slot.Variety.SalePrice;
            if (Coins > long.MaxValue - price || !FruitStorage.TryTakeOne(slot)) return false;
            Coins += price;
            return true;
        }
        public double Progress(int plot, double now) => IsEmpty(plot) ? 0 :
            Math.Clamp((now - plots[plot].start) / plots[plot].variety.Crop.GrowthSeconds, 0, 1);

        public bool TryPlant(int plot, Storage.Slot seed, double now)
        {
            if (!IsEmpty(plot) || !SeedStorage.TryTakeOne(seed)) return false;
            plots[plot] = (seed.Variety, now);
            return true;
        }

        public bool TryHarvest(int plot, double now) => TryHarvest(plot, now, out _);

        public bool TryCross(int first, int second, double now, out HarvestResult result)
        {
            result = null;
            if (!CanCross(first, second, now)) return false;
            var a = PlantedAt(first);
            var b = PlantedAt(second);
            if ((long)Harvest + a.FruitYield + b.FruitYield > int.MaxValue ||
                Seeds > int.MaxValue - a.Crop.SeedYield) return false;

            var seeds = new Storage();
            var offspring = new Variety(a.Crop, a.Mutations.Union(b.Mutations).ToArray());
            seeds.Add(offspring, a.Crop.SeedYield);
            result = new HarvestResult(a, seeds, b);
            Store(result);
            plots[first] = plots[second] = default;
            Brushes--;
            return true;
        }

        public bool TryHarvest(int plot, double now, out HarvestResult result)
        {
            result = null;
            if (Progress(plot, now) < 1) return false;
            var plant = plots[plot].variety;
            var crop = plant.Crop;
            var seeds = new Storage();
            for (int i = 0; i < crop.SeedYield; i++)
                seeds.Add(crop.MutationPool?.CreateSeed(plant, roll) ?? plant, 1);

            result = new HarvestResult(plant, seeds);
            Store(result);
            plots[plot] = default;
            return true;
        }

        void Store(HarvestResult result)
        {
            foreach (var slot in result.Fruits) FruitStorage.Add(slot.Variety, slot.Count);
            foreach (var slot in result.Seeds) SeedStorage.Add(slot.Variety, slot.Count);
        }

        public bool TryUse(int plot, double now) => IsEmpty(plot)
            ? SeedStorage.Slots.Count == 1 && TryPlant(plot, SeedStorage.Slots[0], now)
            : TryHarvest(plot, now);
    }
}
