using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Farm
{
    internal readonly struct DailyProgress
    {
        internal readonly int LastDate, Streak;

        internal DailyProgress(int lastDate, int streak)
        {
            if (lastDate < 0 || lastDate > DateTime.MaxValue.Ticks / TimeSpan.TicksPerDay ||
                streak < 0 || streak > DailyReward.Days || (lastDate == 0) != (streak == 0))
                throw new InvalidDataException("Invalid daily reward progress.");
            LastDate = lastDate;
            Streak = streak;
        }

        internal bool Available(int today) => today > LastDate;

        // Keep the claimed card selected until midnight, including after day seven.
        internal int Day(int today) => !Available(today) ? Streak :
            today == LastDate + 1 && Streak < DailyReward.Days ? Streak + 1 : 1;
    }

    internal readonly struct DailyReward
    {
        internal const int Days = 7;
        internal readonly bool Seeds;
        readonly int small, medium, large;

        internal DailyReward(bool seeds, int small, int medium, int large)
        {
            Seeds = seeds;
            this.small = small;
            this.medium = medium;
            this.large = large;
        }

        internal int Count(int plots) => plots >= 16 ? large : plots >= 9 ? medium : small;

        internal static Storage DrawSeeds(IReadOnlyList<CropType> crops, int level, int count, Func<int,int> roll)
        {
            var eligible = crops.Where(c => c.UnlockLevel <= level && c.DailyWeight > 0).ToArray();
            int total = eligible.Sum(c => c.DailyWeight);
            if (total == 0) return null;
            var result = new Storage();
            for (int i = 0; i < count; i++)
            {
                int ticket = roll(total);
                foreach (var crop in eligible)
                {
                    ticket -= crop.DailyWeight;
                    if (ticket >= 0) continue;
                    result.Add(new Variety(crop), 1);
                    break;
                }
            }
            return result;
        }
    }
}
