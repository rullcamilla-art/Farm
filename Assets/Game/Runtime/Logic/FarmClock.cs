using System;
using System.IO;
using UnityEngine;

namespace Farm
{
    internal static class FarmClock
    {
        // UTC crosses sessions. In-session growth uses the same monotonic clock as the UI.
        [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
        internal static Func<DateTime> UtcNow = () => DateTime.UtcNow;
        internal static double Seconds => Time.realtimeSinceStartupAsDouble;
        internal static int LocalDay => (int)(UtcNow().ToLocalTime().Ticks / TimeSpan.TicksPerDay);

        internal static void Validate(double now, DateTime utc)
        {
            if (!(now >= 0) || double.IsInfinity(now) || utc.Ticks <= 0)
                throw new IOException("Invalid farm clock.");
        }

        internal static double Offline(long savedTicks, DateTime utc)
        {
            if (savedTicks <= 0 || savedTicks > DateTime.MaxValue.Ticks)
                throw new InvalidDataException("Invalid farm timestamp.");
            return Math.Max(0, utc.Ticks - savedTicks) / (double)TimeSpan.TicksPerSecond;
        }
    }
}
