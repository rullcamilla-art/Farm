using System;

namespace Farm
{
    public sealed class Field
    {
        readonly double?[] plantedAt;
        readonly double duration;
        readonly int seedsPerHarvest;
        readonly int cropsPerHarvest;

        public int Seeds { get; private set; }
        public int Harvest { get; private set; }
        public int Count => plantedAt.Length;

        public Field(int plots, double growthSeconds, int seedYield, int cropYield, int ripePlot)
        {
            if (plots <= 0 || ripePlot < 0 || ripePlot >= plots)
                throw new ArgumentOutOfRangeException(nameof(ripePlot));
            if (!(growthSeconds > 0) || double.IsInfinity(growthSeconds))
                throw new ArgumentOutOfRangeException(nameof(growthSeconds));
            if (seedYield < 1 || cropYield < 1)
                throw new ArgumentException("Crop yields must be positive.");

            plantedAt = new double?[plots];
            duration = growthSeconds;
            seedsPerHarvest = seedYield;
            cropsPerHarvest = cropYield;
            plantedAt[ripePlot] = -duration;
        }

        public bool IsEmpty(int plot) => !plantedAt[plot].HasValue;

        public double Progress(int plot, double now) => plantedAt[plot] is double start
            ? Math.Clamp((now - start) / duration, 0, 1) : 0;

        public bool TryUse(int plot, double now)
        {
            if (IsEmpty(plot))
            {
                if (Seeds == 0) return false;
                Seeds--;
                plantedAt[plot] = now;
            }
            else
            {
                if (Progress(plot, now) < 1) return false;
                Harvest += cropsPerHarvest;
                Seeds += seedsPerHarvest;
                plantedAt[plot] = null;
            }
            return true;
        }
    }
}
