using System;
using System.Collections.Generic;
using System.IO;

namespace Farm
{
    internal enum CompostKind { None, Seed, Fruit }

    internal sealed class CompostRules
    {
        internal sealed class Tier
        {
            public readonly int Unlock, Price, Slots, Seconds, Capacity;
            public readonly bool AllPlots;

            public Tier(int unlock, int price, int slots, int seconds, int capacity, bool allPlots) =>
                (Unlock, Price, Slots, Seconds, Capacity, AllPlots) = (unlock, price, slots, seconds, capacity, allPlots);
        }

        public readonly Tier[] Tiers;
        public readonly int Mutation, Inheritance, Growth;
        readonly int perMutation;

        public CompostRules(Tier[] tiers, int perMutation, int mutation, int inheritance, int growth)
        {
            Tiers = tiers;
            this.perMutation = perMutation;
            Mutation = mutation;
            Inheritance = inheritance;
            Growth = growth;
        }

        public long Weight(Variety plant, CompostKind kind) =>
            (kind == CompostKind.Seed ? plant.Crop.CompostSeedWeight : plant.Crop.CompostFruitWeight) +
            (long)(kind == CompostKind.Seed ? plant.Mutations.Count : plant.IsGolden ? 1 : 0) * perMutation;
    }

    internal sealed class Composter
    {
        internal sealed class Bin
        {
            public CompostKind Kind { get; internal set; }
            public int Fill { get; internal set; }
            public int Capacity { get; internal set; }
            public double Finish { get; internal set; }
            public int Duration { get; internal set; }
            public bool Full => Duration > 0;
            public double Remaining(double now) => Full ? Math.Max(0, Finish - now) : 0;
            public bool Ready(double now) => Full && now >= Finish;
        }

        readonly Field field;
        readonly List<Bin> bins = new();
        public IReadOnlyList<Bin> Bins => bins;
        public CompostRules Rules { get; private set; }
        public int Level { get; private set; }
        public CompostRules.Tier Current => Level == 0 ? null : Rules.Tiers[Level - 1];
        public CompostRules.Tier Next => Rules != null && Level < Rules.Tiers.Length ? Rules.Tiers[Level] : null;
        public bool CanBuy => Next != null && field.Level >= Next.Unlock && field.Coins >= field.ShopPrice(Next.Price);
        public int Seeds { get; private set; }
        public int Fruits { get; private set; }

        public Composter(Field field) => this.field = field;

        public void Configure(CompostRules rules)
        {
            Rules = rules;
            // Keep occupied bins even if the designer reduces the number of slots.
            int slots = Current?.Slots ?? 0;
            while (bins.Count > slots)
            {
                int empty = bins.FindLastIndex(bin => bin.Kind == CompostKind.None);
                if (empty < 0) break;
                bins.RemoveAt(empty);
            }
            while (bins.Count < slots) bins.Add(new Bin());
        }

        internal void Upgrade()
        {
            Level++;
            Configure(Rules);
            field.HasChanges = true;
        }

        public int LoadLimit(int index, CompostKind kind, Storage.Slot slot)
        {
            if ((uint)index >= bins.Count || slot == null ||
                kind != CompostKind.Seed && kind != CompostKind.Fruit) return 0;
            var bin = bins[index];
            if (bin.Full || bin.Kind != CompostKind.None && bin.Kind != kind) return 0;
            int space = bin.Kind == CompostKind.None ? Current.Capacity : bin.Capacity - bin.Fill;
            long weight = Rules.Weight(slot.Variety, kind);
            int available = kind == CompostKind.Seed ? field.Available(slot) : slot.Count;
            return Math.Min(available, 1 + (int)((space - 1) / weight));
        }

        public bool Load(int index, CompostKind kind, Storage.Slot slot, int count, double now)
        {
            if (count < 1 || count > LoadLimit(index, kind, slot)) return false;
            var source = kind == CompostKind.Seed ? field.SeedStorage : field.FruitStorage;
            if (!source.TryTake(slot, count)) return false;
            var bin = bins[index];
            if (bin.Kind == CompostKind.None) bin.Capacity = Current.Capacity;
            bin.Kind = kind;
            bin.Fill = (int)Math.Min(bin.Capacity, bin.Fill + count * Rules.Weight(slot.Variety, kind));
            if (bin.Fill == bin.Capacity)
            {
                bin.Duration = Current.Seconds;
                bin.Finish = now + bin.Duration;
            }
            return true;
        }

        public bool Collect(int index, double now)
        {
            if ((uint)index >= bins.Count || !bins[index].Ready(now)) return false;
            if (bins[index].Kind == CompostKind.Seed)
            {
                if (Seeds == int.MaxValue) return false;
                Seeds++;
            }
            else
            {
                if (Fruits == int.MaxValue) return false;
                Fruits++;
            }
            bins[index] = new Bin();
            Configure(Rules);
            field.HasChanges = true;
            return true;
        }

        public bool CanApply(int plot, double now) =>
            CanApply(plot, CompostKind.Seed, now) || CanApply(plot, CompostKind.Fruit, now);

        public bool CanApply(int plot, CompostKind kind, double now) =>
            (kind == CompostKind.Seed && Seeds > 0 || kind == CompostKind.Fruit && Fruits > 0) &&
            (uint)plot < field.Count && CanFertilize(plot, now);

        bool CanFertilize(int plot, double now) =>
            field.CompostAt(plot) == CompostKind.None && field.RemainingSeconds(plot, now) > 0;

        public bool Apply(int plot, CompostKind kind, double now)
        {
            if (!CanApply(plot, kind, now)) return false;
            if (kind == CompostKind.Seed) Seeds--;
            else Fruits--;
            if (Current.AllPlots)
            {
                for (int i = 0; i < field.Count; i++)
                    if (CanFertilize(i, now)) field.Fertilize(i, kind, now);
            }
            else field.Fertilize(plot, kind, now);
            return true;
        }

        internal void Restore(int level, int seeds, int fruits, FarmSnapshot.Batch[] batches, double now, double offline)
        {
            if (level < 0 || level > (Rules?.Tiers.Length ?? 0) || seeds < 0 || fruits < 0 ||
                batches == null || batches.Length > 3 || level == 0 && (batches.Length + (long)seeds + fruits != 0))
                throw new InvalidDataException("Invalid composter.");
            Level = level;
            Seeds = seeds;
            Fruits = fruits;
            foreach (var b in batches)
            {
                if (b.kind != CompostKind.None && b.kind != CompostKind.Seed && b.kind != CompostKind.Fruit ||
                    b.fill < 0 || b.fill > b.capacity || (b.kind == CompostKind.None) != (b.fill == 0) ||
                    b.fill == 0 && b.capacity != 0 || b.duration < 0 ||
                    (b.duration > 0) != (b.fill > 0 && b.fill == b.capacity) ||
                    !(b.remaining >= 0 && b.remaining <= b.duration))
                    throw new InvalidDataException("Invalid compost batch.");
                bins.Add(new Bin { Kind = b.kind, Fill = b.fill, Capacity = b.capacity,
                    Duration = b.duration, Finish = now + Math.Max(0, b.remaining - offline) });
            }
            if (Level > 0) Configure(Rules);
        }
    }
}
