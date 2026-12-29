using System;
using System.Collections.Generic;
using System.Linq;

namespace Farm
{
    // One definition per crop type. Display names need not be unique.
    public sealed class CropType
    {
        public string Name { get; private set; }
        public double GrowthSeconds { get; private set; }
        public int SeedYield { get; private set; }
        public int CropYield { get; private set; }
        public int MutationChance { get; private set; }
        public int SeedPrice { get; private set; }
        public int FruitPrice { get; private set; }
        public AttackStats Battle { get; private set; }
        public MutationPool MutationPool { get; private set; }
        public ProduceIcon Icon { get; }
        public CropArt Art { get; }

        public CropType(string name, double growthSeconds, int seedYield, int cropYield, int mutationChance,
            ProduceIcon icon = default, MutationPool mutationPool = null, int seedPrice = 1, int fruitPrice = 1,
            AttackStats battle = null, CropArt art = null)
        {
            if (!(growthSeconds > 0) || double.IsInfinity(growthSeconds))
                throw new ArgumentOutOfRangeException(nameof(growthSeconds));
            if (seedYield < 1 || cropYield < 1)
                throw new ArgumentException("Crop yields must be positive.");
            if (mutationChance < 0 || mutationChance > 100)
                throw new ArgumentOutOfRangeException(nameof(mutationChance));
            if (seedPrice < 1 || fruitPrice < 1)
                throw new ArgumentException("Prices must be positive.");
            SeedPrice = seedPrice;
            Battle = battle;
            FruitPrice = fruitPrice;
            Name = name;
            GrowthSeconds = growthSeconds;
            SeedYield = seedYield;
            CropYield = cropYield;
            MutationChance = mutationChance;
            MutationPool = mutationPool;
            Icon = icon;
            Art = art;
        }

        // Keep the identity used by storage slots, planted varieties and models.
        internal void ApplyBalance(CropType next)
        {
            Name = next.Name;
            GrowthSeconds = next.GrowthSeconds;
            SeedYield = next.SeedYield;
            CropYield = next.CropYield;
            MutationChance = next.MutationChance;
            SeedPrice = next.SeedPrice;
            Battle = next.Battle;
            FruitPrice = next.FruitPrice;
            MutationPool = next.MutationPool;
        }
    }

    public sealed class Variety
    {
        const string GoldRush = "gold_rush";
        public CropType Crop { get; }
        public IReadOnlyList<string> Mutations { get; }
        public string MutationNames => string.Join(", ", Mutations.Select(id => Crop.MutationPool?.Find(id)?.DisplayName ?? id));
        public int FruitYield => Crop.CropYield + Mutations.Sum(id => Crop.MutationPool?.Find(id)?.ExtraFruits ?? 0);
        public bool IsGolden => Mutations.Contains(GoldRush);
        public long SalePrice => Mutations.Aggregate((long)Crop.FruitPrice,
            (price, id) => checked(price * (Crop.MutationPool?.Find(id)?.SaleMultiplier ?? 1)));

        // Yield bonuses have already been applied when the fruit enters storage.
        internal Variety AsFruit() => Mutations.Count == 0 ? this : new Variety(Crop,
            Mutations.Where(id => id == GoldRush || Crop.MutationPool?.Find(id)?.SaleMultiplier > 1).ToArray());

        public Variety(CropType crop, params string[] mutations)
        {
            Crop = crop ?? throw new ArgumentNullException(nameof(crop));
            Mutations = Array.AsReadOnly(mutations.Distinct().OrderBy(m => m, StringComparer.Ordinal).ToArray());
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
            if (!keepMutations) variety = variety.AsFruit();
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
