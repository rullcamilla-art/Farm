using System;
using System.Collections.Generic;
using System.Linq;

namespace Farm
{
    // One definition per crop type. Display names need not be unique.
    public sealed class CropType
    {
        public string Name { get; }
        public double GrowthSeconds { get; }
        public int SeedYield { get; }
        public int CropYield { get; }
        public int MutationChance { get; }
        public MutationPool MutationPool { get; }
        public ProduceIcon Icon { get; }

        public CropType(string name, double growthSeconds, int seedYield, int cropYield, int mutationChance,
            ProduceIcon icon = default, MutationPool mutationPool = null)
        {
            if (!(growthSeconds > 0) || double.IsInfinity(growthSeconds))
                throw new ArgumentOutOfRangeException(nameof(growthSeconds));
            if (seedYield < 1 || cropYield < 1)
                throw new ArgumentException("Crop yields must be positive.");
            if (mutationChance < 0 || mutationChance > 100)
                throw new ArgumentOutOfRangeException(nameof(mutationChance));
            Name = name;
            GrowthSeconds = growthSeconds;
            SeedYield = seedYield;
            CropYield = cropYield;
            MutationChance = mutationChance;
            MutationPool = mutationPool;
            Icon = icon;
        }
    }

    public sealed class Variety
    {
        public CropType Crop { get; }
        public IReadOnlyList<string> Mutations { get; }
        public string MutationNames { get; }
        public int FruitYield { get; }

        public Variety(CropType crop, params string[] mutations)
        {
            Crop = crop ?? throw new ArgumentNullException(nameof(crop));
            Mutations = Array.AsReadOnly(mutations.Distinct().OrderBy(m => m, StringComparer.Ordinal).ToArray());
            MutationNames = string.Join(", ", Mutations.Select(id => crop.MutationPool?.Find(id)?.DisplayName ?? id));
            FruitYield = crop.CropYield + Mutations.Sum(id => crop.MutationPool?.Find(id)?.ExtraFruits ?? 0);
        }

        public bool Matches(Variety other) =>
            Crop == other.Crop && Mutations.SequenceEqual(other.Mutations);
    }

    public sealed class Storage
    {
        public sealed class Slot
        {
            public Variety Variety { get; }
            public int Count { get; internal set; }

            internal Slot(Variety variety) => Variety = variety;
        }

        readonly List<Slot> slots = new();
        readonly bool keepMutations;
        public IReadOnlyList<Slot> Slots { get; }
        public int Total { get; private set; }

        public Storage(bool keepMutations = true)
        {
            this.keepMutations = keepMutations;
            Slots = slots.AsReadOnly();
        }

        public void Add(Variety variety, int count)
        {
            if (variety == null) throw new ArgumentNullException(nameof(variety));
            if (count < 1) throw new ArgumentOutOfRangeException(nameof(count));
            if (!keepMutations && variety.Mutations.Count > 0) variety = new Variety(variety.Crop);
            var slot = slots.Find(s => s.Variety.Matches(variety));
            if (slot == null)
            {
                slot = new Slot(variety);
                slots.Add(slot);
            }
            slot.Count += count;
            Total += count;
        }

        public bool TryTakeOne(Slot slot)
        {
            if (!slots.Contains(slot)) return false;
            if (--slot.Count == 0) slots.Remove(slot);
            Total--;
            return true;
        }
    }
}
