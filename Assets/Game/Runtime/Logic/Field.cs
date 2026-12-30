using System;
using System.Collections.Generic;
using System.Linq;

namespace Farm
{
    public sealed class HarvestResult
    {
        public Variety Plant { get; }
        public int FruitCount { get; }
        public IReadOnlyList<Storage.Slot> Fruits { get; }
        public IReadOnlyList<Storage.Slot> Seeds { get; }
        public bool IsCross { get; }
        public long ExperienceGained { get; internal set; }
        public int PreviousLevel { get; internal set; }
        public int Level { get; internal set; }

        internal HarvestResult(Variety plant, Storage seeds, Variety other = null)
        {
            Plant = plant;
            IsCross = other != null;
            var fruits = new Storage(keepMutations: false);
            fruits.Add(plant, plant.FruitYield);
            if (IsCross) fruits.Add(other, other.FruitYield);
            Fruits = fruits.Slots;
            FruitCount = fruits.Total;
            Seeds = seeds.Slots;
        }
    }

    public sealed class Field
    {
        readonly (Variety variety, double start, CompostKind compost)[] plots;
        internal Composter Composter { get; }
        internal CompostKind CompostAt(int plot) => plots[plot].compost;
        readonly Func<int, int> roll;
        readonly List<CropType> crops = new();
        public IReadOnlyList<CropType> Crops => crops;
        IReadOnlyList<long> thresholds = new long[] { 0 };
        public long Experience { get; private set; }
        public int Level { get; private set; } = 1;
        public bool AtMaxLevel => Level == thresholds.Count;
        public long LevelProgress => Experience - thresholds[Level - 1];
        public long LevelCost => AtMaxLevel ? 0 : thresholds[Level] - thresholds[Level - 1];
        public (PeriodicStats burn, PeriodicStats poison) Effects { get; internal set; }

        public Storage SeedStorage { get; } = new();
        public Storage BattleStorage { get; } = new();
        public Storage FruitStorage { get; } = new(keepMutations: false);
        public int Seeds => SeedStorage.Total;
        public int Harvest => FruitStorage.Total;
        public long Coins { get; private set; }
        public const int BrushPrice = 50;
        public int Brushes { get; private set; } = 3;
        public bool CanBuyBrush => Coins >= BrushPrice && Brushes < int.MaxValue;
        public const int ClockPrice = 1;
        public const int ClockMinutes = 10;
        public const int ClockSeconds = ClockMinutes * 60;
        public int Clocks { get; private set; }
        public bool CanBuyClock => Coins >= ClockPrice && Clocks < int.MaxValue;
        public int Count => plots.Length;
        internal bool HasChanges { get; set; }
        internal TournamentProfile Profile { get; set; } = new();
        internal IReadOnlyList<TournamentProfile> Opponents { get; set; } = Array.Empty<TournamentProfile>();
        public int Rating => Profile.rating;
        public Tournament CurrentTournament { get; private set; }
        internal void SetTournament(Tournament tournament)
        {
            CurrentTournament = tournament;
            MarkChanged();
        }

        public int Available(Storage.Slot seed) => seed.Count - (CurrentTournament?.Selected(seed) ?? 0);

        public bool TransferSeeds(Storage.Slot seed, int count, bool toBattle)
        {
            var source = toBattle ? SeedStorage : BattleStorage;
            var target = toBattle ? BattleStorage : SeedStorage;
            if (seed == null || count < 1 || count > Available(seed) || count > int.MaxValue - target.Total ||
                !source.TryTake(seed, count)) return false;
            target.Add(seed.Variety, count);
            if (!toBattle) CurrentTournament?.TrimOffers(seed);
            return true;
        }

        public Field(int plots, double growthSeconds, int seedYield, int cropYield, int ripePlot)
            : this(plots, new Variety(new CropType("", growthSeconds, seedYield, cropYield, 0)), ripePlot) { }

        public Field(int plots, Variety initial, int ripePlot) : this(plots)
        {
            PlaceRipe(ripePlot, initial);
        }

        public Field(int plots, Func<int, int> roll = null)
        {
            if (plots <= 0) throw new ArgumentOutOfRangeException(nameof(plots));
            this.plots = new (Variety, double, CompostKind)[plots];
            Composter = new Composter(this);
            this.roll = roll ?? new Random().Next;
            SeedStorage.Changed += MarkChanged;
            BattleStorage.Changed += MarkChanged;
            FruitStorage.Changed += MarkChanged;
        }

        void MarkChanged() => HasChanges = true;

        internal void RestoreProgress(long coins, int brushes, int clocks, long experience)
        {
            Coins = coins;
            Brushes = brushes;
            Clocks = clocks;
            Experience = experience;
            UpdateLevel();
        }

        internal void RegisterCrop(CropType crop)
        {
            if (!crops.Contains(crop)) crops.Add(crop);
        }

        internal void ApplyLevels(IReadOnlyList<long> levels)
        {
            thresholds = levels;
            Level = 1;
            UpdateLevel();
        }

        void UpdateLevel()
        {
            while (!AtMaxLevel && Experience >= thresholds[Level]) Level++;
        }

        public void PlaceRipe(int plot, Variety initial) => Place(plot, initial, double.NegativeInfinity);

        internal void Place(int plot, Variety initial, double start, CompostKind compost = CompostKind.None)
        {
            if (plot < 0 || plot >= Count) throw new ArgumentOutOfRangeException(nameof(plot));
            if (initial == null) throw new ArgumentNullException(nameof(initial));
            if (!IsEmpty(plot)) throw new InvalidOperationException($"Plot {plot} is already occupied.");
            plots[plot] = (initial, start, compost);
            RegisterCrop(initial.Crop);
            MarkChanged();
        }

        internal void KeepRipePlants(double now)
        {
            for (int i = 0; i < plots.Length; i++)
                if (Progress(i, now) >= 1)
                    plots[i].start = double.NegativeInfinity;
        }

        public Variety PlantedAt(int plot) => plots[plot].variety;
        public bool IsEmpty(int plot) => plots[plot].variety == null;

        public bool IsParent(int plot, double now) =>
            plot >= 0 && plot < Count && Progress(plot, now) >= 1 && PlantedAt(plot).Mutations.Count > 0;

        public bool CanCross(int first, int second, double now) =>
            Brushes > 0 && first != second && IsParent(first, now) && IsParent(second, now) &&
            PlantedAt(first).Crop == PlantedAt(second).Crop;

        public bool HasPartner(int plot, double now)
        {
            if (!IsParent(plot, now)) return false;
            for (int i = 0; i < Count; i++)
                if (CanCross(plot, i, now)) return true;
            return false;
        }

        internal bool TryBuyComposter()
        {
            if (!Composter.CanBuy) return false;
            Coins -= Composter.Next.Price;
            Composter.Upgrade();
            return true;
        }

        internal void Fertilize(int plot, CompostKind kind, double now)
        {
            plots[plot].compost = kind;
            if (kind == CompostKind.Fruit)
                AdvanceGrowth(plot, now, PlantedAt(plot).Crop.GrowthSeconds * (Composter.Rules.Growth / 100d));
            MarkChanged();
        }

        void AdvanceGrowth(int plot, double now, double seconds) =>
            plots[plot].start = RemainingSeconds(plot, now) <= seconds
                ? double.NegativeInfinity : plots[plot].start - seconds;

        public bool TryBuyBrush()
        {
            if (!CanBuyBrush) return false;
            Coins -= BrushPrice;
            Brushes++;
            MarkChanged();
            return true;
        }

        public bool TryBuyClock()
        {
            if (!CanBuyClock) return false;
            Coins -= ClockPrice;
            Clocks++;
            MarkChanged();
            return true;
        }

        public double RemainingSeconds(int plot, double now) => IsEmpty(plot) ? 0 :
            Math.Max(0, PlantedAt(plot).Crop.GrowthSeconds - (now - plots[plot].start));

        public bool CanUseClock(int plot, double now) =>
            Clocks > 0 && plot >= 0 && plot < Count && RemainingSeconds(plot, now) > 0;

        public bool TryUseClock(int plot, double now)
        {
            if (!CanUseClock(plot, now)) return false;
            AdvanceGrowth(plot, now, ClockSeconds);
            Clocks--;
            MarkChanged();
            return true;
        }

        public bool CanBuySeed(CropType crop) =>
            crops.Contains(crop) && Level >= crop.UnlockLevel && Coins >= crop.SeedPrice && Seeds < int.MaxValue;

        public bool TryBuySeed(CropType crop)
        {
            if (!CanBuySeed(crop)) return false;
            SeedStorage.Add(new Variety(crop), 1);
            Coins -= crop.SeedPrice;
            return true;
        }

        public bool TrySellFruit(Storage.Slot slot) =>
            slot != null && TrySellFruits(new Dictionary<Storage.Slot, int> { [slot] = 1 });

        public bool TrySaleTotal(IReadOnlyDictionary<Storage.Slot, int> amounts, out long total)
        {
            total = 0;
            if (amounts == null || amounts.Count == 0) return false;
            long sum = 0;
            foreach (var (slot, count) in amounts)
            {
                if (!FruitStorage.Slots.Contains(slot) || count < 1 || count > slot.Count) return false;
                long price = slot.Variety.SalePrice;
                if (price > (long.MaxValue - Coins - sum) / count) return false;
                sum += price * count;
            }
            total = sum;
            return true;
        }

        public bool TrySellFruits(IReadOnlyDictionary<Storage.Slot, int> amounts)
        {
            // Validate the entire selection before removing any fruit.
            if (!TrySaleTotal(amounts, out long total)) return false;
            foreach (var (slot, count) in amounts) FruitStorage.TryTake(slot, count);
            Coins += total;
            return true;
        }
        public double Progress(int plot, double now) => IsEmpty(plot) ? 0 :
            Math.Clamp((now - plots[plot].start) / plots[plot].variety.Crop.GrowthSeconds, 0, 1);

        public bool TryPlant(int plot, Storage.Slot seed, double now)
        {
            if (!IsEmpty(plot) || seed == null || Available(seed) <= 0 || !SeedStorage.TryTakeOne(seed)) return false;
            plots[plot] = (seed.Variety, now, CompostKind.None);
            return true;
        }

        public bool TryHarvest(int plot, double now) => TryHarvest(plot, now, out _);

        public bool TryCross(int first, int second, double now, out HarvestResult result)
        {
            result = null;
            if (!CanCross(first, second, now)) return false;
            var a = PlantedAt(first);
            var b = PlantedAt(second);
            var inherited = a.Mutations.Union(b.Mutations).Where(a.Crop.CanInherit);
            var offspring = new Variety(a.Crop, inherited.ToArray());
            int seedCount = offspring.SeedYield;
            if ((long)Harvest + a.FruitYield + b.FruitYield > int.MaxValue ||
                Seeds > int.MaxValue - seedCount) return false;

            var seeds = new Storage();
            seeds.Add(offspring, seedCount);
            result = new HarvestResult(a, seeds, b);
            Store(result);
            plots[first] = plots[second] = default;
            Brushes--;
            return true;
        }

        public bool TryHarvest(int plot, double now, out HarvestResult result)
        {
            result = null;
            if (Progress(plot, now) < 1) return false;
            var plant = plots[plot].variety;
            var crop = plant.Crop;
            int seedCount = plant.SeedYield;
            if (Harvest > int.MaxValue - plant.FruitYield || Seeds > int.MaxValue - seedCount) return false;
            var seeds = new Storage();
            var boost = plots[plot].compost == CompostKind.Seed ? Composter.Rules : null;
            for (int i = 0; i < seedCount; i++)
                seeds.Add(crop.MutationPool?.CreateSeed(plant, roll, boost) ?? plant, 1);

            result = new HarvestResult(plant, seeds);
            Store(result);
            plots[plot] = default;
            return true;
        }

        void Store(HarvestResult result)
        {
            foreach (var slot in result.Fruits) FruitStorage.Add(slot.Variety, slot.Count);
            foreach (var slot in result.Seeds) SeedStorage.Add(slot.Variety, slot.Count);
            result.PreviousLevel = Level;
            long reward = result.Plant.Crop.HarvestExperience * (result.IsCross ? 2L : 1L);
            result.ExperienceGained = Math.Min(reward, Math.Max(0, thresholds[^1] - Experience));
            Experience += result.ExperienceGained;
            UpdateLevel();
            result.Level = Level;
        }

        public bool TryUse(int plot, double now) => IsEmpty(plot)
            ? SeedStorage.Slots.Count == 1 && TryPlant(plot, SeedStorage.Slots[0], now)
            : TryHarvest(plot, now);
    }
}
