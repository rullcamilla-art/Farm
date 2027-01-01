using System;

namespace Farm
{
    internal enum LeagueIcon { Seed, Sprout, Bud, Bloom, Harvest }

    internal sealed class League
    {
        internal readonly string Name;
        internal readonly LeagueIcon Icon;
        internal readonly int Flag, Threshold, Discount, MutationBonus, SeedCount;
        internal readonly double Minutes;
        internal readonly CropType Reward;

        internal League(int id, string name, LeagueIcon icon, int threshold, double minutes, int discount,
            int mutationBonus, CropType reward, int seedCount)
        {
            Flag = 1 << (id - 1);
            Name = name;
            Icon = icon;
            Threshold = threshold;
            Minutes = minutes;
            Discount = discount;
            MutationBonus = mutationBonus;
            Reward = reward;
            SeedCount = seedCount;
        }

        internal int Price(int price) => Math.Max(1, (int)(((long)price * (100 - Discount) + 50) / 100));
    }
}
