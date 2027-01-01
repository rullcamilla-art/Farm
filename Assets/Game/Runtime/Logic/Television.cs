using System;
using System.IO;
using System.Linq;

namespace Farm
{
    internal enum TvReward { Clocks, Seeds }

    // The adapter must report the final result on the game thread, including cancellation
    // and errors. Only the provider's reward event qualifies as a completed view.
    internal interface IRewardedVideo
    {
        bool Ready { get; }
        void Show(TvReward reward, Action<bool> finished);
    }

    internal sealed class Television
    {
        internal const int Limit = 3;
        internal const int ClocksPerView = 2;
        internal const int MaxSeeds = 3;
        readonly Field field;
        internal IRewardedVideo Video { get; set; }
        internal bool Watching { get; private set; }
        internal int Hour { get; private set; }
        internal int Day { get; private set; }
        internal int ClockViews { get; private set; }
        internal int SeedViews { get; private set; }

        internal Television(Field owner) => field = owner;

        internal void Restore(int hour, int clockViews, int day, int seedViews)
        {
            if (hour < 0 || hour > DateTime.MaxValue.Ticks / TimeSpan.TicksPerHour ||
                day < 0 || day > DateTime.MaxValue.Ticks / TimeSpan.TicksPerDay ||
                (uint)clockViews > Limit || (uint)seedViews > Limit ||
                (hour == 0) != (clockViews == 0) || (day == 0) != (seedViews == 0))
                throw new InvalidDataException("Invalid television reward counters.");
            Hour = hour;
            Day = day;
            ClockViews = clockViews;
            SeedViews = seedViews;
        }

        // The cheapest, most common seed has a 40% chance of two and 20% of three.
        // Scale both chances together, independently of the player's unlocks.
        internal int SeedCount(CropType selected, int ticket)
        {
            var pool = field.Crops.Where(c => c.DailyWeight > 0);
            double frequency = (double)selected.DailyWeight / pool.Max(c => c.DailyWeight);
            double price = (double)pool.Min(c => c.SeedPrice) / selected.SeedPrice;
            double scale = Math.Sqrt(frequency * price);
            return ticket < 2000 * scale ? 3 : ticket < 6000 * scale ? 2 : 1;
        }

        internal int Remaining(TvReward reward, DateTime local)
        {
            bool clocks = reward == TvReward.Clocks;
            int last = clocks ? Hour : Day;
            long period = local.Ticks / (clocks ? TimeSpan.TicksPerHour : TimeSpan.TicksPerDay);
            return period > last ? Limit : period < last ? 0 : Limit - (clocks ? ClockViews : SeedViews);
        }

        internal bool CanWatch(TvReward reward, DateTime local)
        {
            if (Watching || field.Guided || Video?.Ready != true || Remaining(reward, local) == 0) return false;
            return reward == TvReward.Clocks ? field.Clocks <= int.MaxValue - ClocksPerView :
                field.Seeds <= int.MaxValue - MaxSeeds;
        }

        internal void Watch(TvReward reward, Action<CropType, int> finished)
        {
            if (!CanWatch(reward, FarmClock.UtcNow().ToLocalTime())) return;
            Watching = true;
            bool handled = false;
            try { Video.Show(reward, Finish); }
            catch (Exception) when (!handled) { Finish(false); }

            void Finish(bool earned)
            {
                if (handled) return;
                handled = true;
                Watching = false;
                var local = FarmClock.UtcNow().ToLocalTime();
                int left = Remaining(reward, local);
                CropType crop = null;
                int count = earned && left > 0 ? field.GrantTelevisionReward(reward, out crop) : 0;
                if (count > 0)
                {
                    if (reward == TvReward.Clocks)
                    {
                        Hour = (int)(local.Ticks / TimeSpan.TicksPerHour);
                        ClockViews = Limit - left + 1;
                    }
                    else
                    {
                        Day = (int)(local.Ticks / TimeSpan.TicksPerDay);
                        SeedViews = Limit - left + 1;
                    }
                }
                finished(crop, count);
            }
        }
    }
}
