using System;
using System.Collections.Generic;
using System.Linq;

namespace Farm
{
    public sealed class MutationPool
    {
        readonly Mutation[] entries;
        readonly Dictionary<string, Mutation> byId = new(StringComparer.Ordinal);
        readonly int totalWeight;
        readonly int supportWeight;

        public MutationPool(params Mutation[] entries)
        {
            if (entries == null || entries.Length == 0)
                throw new ArgumentException("The mutation table is empty.");
            this.entries = entries.ToArray();
            foreach (var entry in entries)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.Id) ||
                    string.IsNullOrWhiteSpace(entry.DisplayName))
                    throw new ArgumentException("Each mutation needs an ID and a display name.");
                if (!byId.TryAdd(entry.Id, entry))
                    throw new ArgumentException($"Duplicate mutation ID: {entry.Id}.");
                if (entry.Weight <= 0 || entry.InheritanceChance < 0 ||
                    entry.InheritanceChance > 100 || entry.ExtraFruits < 0 || entry.SaleMultiplier < 1 || entry.Power < 0 ||
                    entry.FertilizerPerRound < 0 || entry.Id != Mutation.GoldRush && entry.FertilizerPerRound != 0)
                    throw new ArgumentException($"Invalid mutation parameters: {entry.Id}.");
                totalWeight = checked(totalWeight + entry.Weight);
                if (!entry.RequiresAttack) supportWeight += entry.Weight;
            }
        }

        public IEnumerable<string> Ids => byId.Keys;
        public Mutation Find(string id) => byId.TryGetValue(id, out var entry) ? entry : null;

        int EligibleWeight(bool attacks) => attacks ? totalWeight : supportWeight;

        // Per seed from an unmutated plant, before any compost bonus.
        internal double BaseChancePercent(CropType crop, Mutation mutation, int leagueBonus = 0)
        {
            bool attacks = crop.Battle?.Ability.Attacks == true;
            if (!attacks && mutation.RequiresAttack) return 0;
            return (double)Math.Min(100, crop.MutationChance + leagueBonus) * mutation.Weight / EligibleWeight(attacks);
        }

        public Variety CreateSeed(Variety plant, Func<int, int> roll) => CreateSeed(plant, roll, null);

        internal Variety CreateSeed(Variety plant, Func<int, int> roll, CompostRules compost, int leagueBonus = 0)
        {
            var seed = Inherit(plant, roll, compost?.Inheritance ?? 0);
            int bonus = plant.Mutations.Count == 0 ? compost?.Mutation ?? 0 : 0;
            if (roll(100) >= Math.Min(100, seed.Crop.MutationChance + leagueBonus + bonus)) return seed;
            bool attacks = seed.Crop.Battle?.Ability.Attacks == true;
            int weight = EligibleWeight(attacks);
            if (weight == 0) return seed;
            int choice = roll(weight);
            foreach (var entry in entries)
            {
                if (!attacks && entry.RequiresAttack) continue;
                choice -= entry.Weight;
                if (choice >= 0) continue;
                if (seed.Mutations.Contains(entry.Id)) return seed;
                return new Variety(seed.Crop, seed.Mutations.Append(entry.Id).ToArray());
            }
            throw new InvalidOperationException("Mutation roll outside the table.");
        }

        Variety Inherit(Variety plant, Func<int, int> roll, int bonus)
        {
            if (plant.Mutations.Count == 0) return plant;
            var inherited = plant.Mutations.Where(id =>
            {
                if (!plant.Crop.CanInherit(id)) return false;
                int chance = Math.Min(100, (Find(id)?.InheritanceChance ?? 100) + bonus);
                return chance == 100 || roll(100) < chance;
            }).ToArray();
            return inherited.Length == plant.Mutations.Count ? plant : new Variety(plant.Crop, inherited);
        }
    }
}
