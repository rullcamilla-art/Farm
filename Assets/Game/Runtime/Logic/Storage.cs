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
        public int BattleBuyPrice { get; private set; }
        public int BattleSellPrice { get; private set; }
        internal int BattlePool { get; private set; }
        public int UnlockLevel { get; private set; }
        internal int DailyWeight { get; private set; }
        internal int CompostSeedWeight { get; private set; }
        internal int CompostFruitWeight { get; private set; }
        public int HarvestExperience { get; private set; }
        public AttackStats Battle { get; private set; }
        public MutationPool MutationPool { get; private set; }
        internal bool CanInherit(string id) => Battle?.Ability.Attacks == true || MutationPool?.Find(id)?.RequiresAttack != true;
        public ProduceIcon Icon { get; }
        public CropArt Art { get; }

        public CropType(string name, double growthSeconds, int seedYield, int cropYield, int mutationChance,
            ProduceIcon icon = default, MutationPool mutationPool = null, int seedPrice = 1, int fruitPrice = 1,
            AttackStats battle = null, CropArt art = null, int unlockLevel = 1, int harvestExperience = 1,
            int battleBuyPrice = 2, int battleSellPrice = 1, int dailyWeight = 1,
            int compostSeedWeight = 2, int compostFruitWeight = 2, int battlePool = 12)
        {
            if (!(growthSeconds > 0) || double.IsInfinity(growthSeconds))
                throw new ArgumentOutOfRangeException(nameof(growthSeconds));
            if (seedYield < 1 || cropYield < 1)
                throw new ArgumentException("Crop yields must be positive.");
            if (mutationChance < 0 || mutationChance > 100)
                throw new ArgumentOutOfRangeException(nameof(mutationChance));
            if (seedPrice < 1 || fruitPrice < 1)
                throw new ArgumentException("Prices must be positive.");
            if (battleBuyPrice < 1 || battleSellPrice < 0)
                throw new ArgumentException("Invalid battle shop prices.");
            if (battlePool < 0) throw new ArgumentOutOfRangeException(nameof(battlePool));
            BattlePool = battlePool;
            if (unlockLevel < 1 || harvestExperience < 1)
                throw new ArgumentException("Unlock level and harvest experience must be positive.");
            UnlockLevel = unlockLevel;
            if (dailyWeight < 0) throw new ArgumentOutOfRangeException(nameof(dailyWeight));
            DailyWeight = dailyWeight;
            if (compostSeedWeight < 1 || compostFruitWeight < 1)
                throw new ArgumentException("Compost weights must be positive.");
            CompostSeedWeight = compostSeedWeight;
            CompostFruitWeight = compostFruitWeight;
            HarvestExperience = harvestExperience;
            SeedPrice = seedPrice;
            Battle = battle;
            FruitPrice = fruitPrice;
            BattleBuyPrice = battleBuyPrice;
            BattleSellPrice = battleSellPrice;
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
            UnlockLevel = next.UnlockLevel;
            DailyWeight = next.DailyWeight;
            CompostSeedWeight = next.CompostSeedWeight;
            CompostFruitWeight = next.CompostFruitWeight;
            HarvestExperience = next.HarvestExperience;
            Battle = next.Battle;
            FruitPrice = next.FruitPrice;
            BattleBuyPrice = next.BattleBuyPrice;
            BattleSellPrice = next.BattleSellPrice;
            BattlePool = next.BattlePool;
            MutationPool = next.MutationPool;
        }
    }

    public sealed class Variety
    {
        public CropType Crop { get; }
        public IReadOnlyList<string> Mutations { get; }
        public string MutationNames => string.Join(", ", Mutations.Select(id => Crop.MutationPool?.Find(id)?.DisplayName ?? id));
        public int FruitYield => Crop.CropYield + Mutations.Sum(id => Crop.MutationPool?.Find(id)?.ExtraFruits ?? 0);
        public int SeedYield => checked(Crop.SeedYield + Power(Mutation.Spreader));
        int Power(string id) => Mutations.Contains(id) ? Crop.MutationPool?.Find(id)?.Power ?? 0 : 0;

        internal static long Boost(long value, int percent) => (value * (100L + percent) + 50) / 100;

        // Resolve against current definitions so F5 also updates seeds already in storage.
        public AttackStats Battle
        {
            get
            {
                var stats = Crop.Battle;
                if (stats == null || Mutations.Count == 0) return stats;
                var ability = stats.Ability;
                int boost = Power(Mutation.Overexpression);
                int damage = ability.Attacks
                    ? checked((int)Boost((long)stats.Damage + Power(Mutation.Predator), boost)) : stats.Damage;
                var enhanced = new Ability(ability.Action, checked((int)Boost(ability.Power, boost)), ability.Chance);
                return new AttackStats(damage, stats.IntervalMs, stats.Growth, enhanced,
                    ability.Attacks ? Power(Mutation.Toxicity) : 0, ability.Attacks ? Power(Mutation.Vampire) : 0);
            }
        }
        public bool IsGolden => Mutations.Contains(Mutation.GoldRush);
        public int FertilizerPerRound => IsGolden ? Crop.MutationPool?.Find(Mutation.GoldRush)?.FertilizerPerRound ?? 0 : 0;
        public long SalePrice => Mutations.Aggregate((long)Crop.FruitPrice,
            (price, id) => checked(price * (Crop.MutationPool?.Find(id)?.SaleMultiplier ?? 1)));

        // Yield bonuses have already been applied when the fruit enters storage.
        internal Variety AsFruit() => Mutations.Count == 0 ? this : new Variety(Crop,
            Mutations.Where(id => id == Mutation.GoldRush || Crop.MutationPool?.Find(id)?.SaleMultiplier > 1).ToArray());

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
        internal event Action Changed;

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
            Changed?.Invoke();
        }

        public bool TryTakeOne(Slot slot) => TryTake(slot, 1);

        internal bool TryTake(Slot slot, int count)
        {
            if (count < 1 || !slots.Contains(slot) || count > slot.Count) return false;
            slot.Count -= count;
            if (slot.Count == 0) slots.Remove(slot);
            Total -= count;
            Changed?.Invoke();
            return true;
        }
    }
}
