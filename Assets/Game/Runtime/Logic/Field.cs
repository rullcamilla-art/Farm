using System;
using System.Collections.Generic;

namespace Farm
{
    public sealed class HarvestResult
    {
        public Variety Plant { get; }
        public IReadOnlyList<Storage.Slot> Seeds { get; }

        internal HarvestResult(Variety plant, Storage seeds)
        {
            Plant = plant;
            Seeds = seeds.Slots;
        }
    }

    public sealed class Field
    {
        readonly (Variety variety, double start)[] plots;
        readonly Func<int, int> roll;

        public Storage SeedStorage { get; } = new();
        public Storage FruitStorage { get; } = new(keepMutations: false);
        public int Seeds => SeedStorage.Total;
        public int Harvest => FruitStorage.Total;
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

        public void PlaceRipe(int plot, Variety initial)
        {
            if (plot < 0 || plot >= Count) throw new ArgumentOutOfRangeException(nameof(plot));
            if (initial == null) throw new ArgumentNullException(nameof(initial));
            if (!IsEmpty(plot)) throw new InvalidOperationException($"Plot {plot} is already occupied.");
            plots[plot] = (initial, -initial.Crop.GrowthSeconds);
        }

        public Variety PlantedAt(int plot) => plots[plot].variety;
        public bool IsEmpty(int plot) => plots[plot].variety == null;

        public double Progress(int plot, double now) => IsEmpty(plot) ? 0 :
            Math.Clamp((now - plots[plot].start) / plots[plot].variety.Crop.GrowthSeconds, 0, 1);

        public bool TryPlant(int plot, Storage.Slot seed, double now)
        {
            if (!IsEmpty(plot) || !SeedStorage.TryTakeOne(seed)) return false;
            plots[plot] = (seed.Variety, now);
            return true;
        }

        public bool TryHarvest(int plot, double now) => TryHarvest(plot, now, out _);

        public bool TryHarvest(int plot, double now, out HarvestResult result)
        {
            result = null;
            if (Progress(plot, now) < 1) return false;
            var plant = plots[plot].variety;
            var crop = plant.Crop;
            var seeds = new Storage();
            for (int i = 0; i < crop.SeedYield; i++)
                seeds.Add(crop.MutationPool?.CreateSeed(plant, roll) ?? plant, 1);

            FruitStorage.Add(plant, plant.FruitYield);
            foreach (var slot in seeds.Slots)
                SeedStorage.Add(slot.Variety, slot.Count);
            result = new HarvestResult(plant, seeds);
            plots[plot] = default;
            return true;
        }

        public bool TryUse(int plot, double now) => IsEmpty(plot)
            ? SeedStorage.Slots.Count == 1 && TryPlant(plot, SeedStorage.Slots[0], now)
            : TryHarvest(plot, now);
    }
}
