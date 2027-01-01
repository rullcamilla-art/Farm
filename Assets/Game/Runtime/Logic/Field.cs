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

    internal sealed class Purchase
    {
        internal readonly Dictionary<CropType, int> Seeds = new();
        internal int Brushes, Clocks;
        internal long SeedCount => Seeds.Values.Sum(n => (long)n);
        internal long Count => SeedCount + Brushes + Clocks;
    }

    public sealed class Field
    {
        readonly (Variety variety, double start, CompostKind compost)[] plots;
        internal Composter Composter { get; }
        internal Television Television { get; }
        internal CompostKind CompostAt(int plot) => plots[plot].compost;
        readonly Func<int, int> roll;
        readonly List<CropType> crops = new();
        public IReadOnlyList<CropType> Crops => crops;
        IReadOnlyList<long> thresholds = new long[] { 0 };
        int ninePlotsLevel = 1, fullFieldLevel = 1;
        public long Experience { get; private set; }
        public int Level { get; private set; } = 1;
        internal int MaxLevel => thresholds.Count;
        internal long ExperienceForLevel(int level) => level == 1 ? 0 : thresholds[level - 1] - thresholds[level - 2];
        public bool AtMaxLevel => Level == thresholds.Count;
        public long LevelProgress => Experience - thresholds[Level - 1];
        public long LevelCost => AtMaxLevel ? 0 : ExperienceForLevel(Level + 1);
        public (PeriodicStats burn, PeriodicStats poison) Effects { get; internal set; }

        public Storage SeedStorage { get; } = new();
        public Storage BattleStorage { get; } = new();
        public Storage FruitStorage { get; } = new(keepMutations: false);
        public int Seeds => SeedStorage.Total;
        public int Harvest => FruitStorage.Total;
        public long Coins { get; private set; }
        public const int BrushPrice = 50;
        public int Brushes { get; private set; } = 3;
        public bool CanBuyBrush => Coins >= ShopPrice(BrushPrice) && Brushes < int.MaxValue;
        public const int ClockPrice = 1;
        public const int ClockMinutes = 10;
        public const int ClockSeconds = ClockMinutes * 60;
        public int Clocks { get; private set; }
        internal DailyProgress Daily { get; set; }
        internal IReadOnlyList<DailyReward> DailyRewards { get; set; } = Array.Empty<DailyReward>();
        public bool CanBuyClock => Coins >= ShopPrice(ClockPrice) && Clocks < int.MaxValue;
        public int Count => plots.Length;
        internal bool HasChanges { get; set; }
        internal TutorialProgress Tutorial { get; set; }
        internal bool TutorialEnabled => HasTutorial(TutorialProgress.Started) && !HasTutorial(TutorialProgress.Skipped);
        internal bool Guided => TutorialEnabled && HasTutorial(TutorialProgress.Guided) && !HasTutorial(TutorialProgress.Graduated);

        internal void BeginTutorial()
        {
            Tutorial = TutorialProgress.Started | TutorialProgress.Guided;
            Clocks = 15;
            MarkChanged();
        }

        internal void Graduate()
        {
            if (!Guided) return;
            SeedStorage.Add(new Variety(crops.Single(c => c.Icon == ProduceIcon.Pea)), 3);
            SeedStorage.Add(new Variety(crops.Single(c => c.Icon == ProduceIcon.Carrot)), 5);
            CompleteTutorial(TutorialProgress.Graduated | TutorialProgress.IntroComplete);
        }

        internal int TrainingNeed(ProduceIcon crop)
        {
            int goal = crop == ProduceIcon.Pea ? 3 : crop == ProduceIcon.Carrot ? 2 : 0;
            foreach (var slot in BattleStorage.Slots)
                if (slot.Variety.Crop.Icon == crop) goal -= slot.Count;
            return goal;
        }
        internal bool HasTutorial(TutorialProgress flag) => (Tutorial & flag) == flag;

        internal void CompleteTutorial(TutorialProgress flag)
        {
            if (!TutorialEnabled || HasTutorial(flag)) return;
            Tutorial |= flag;
            MarkChanged();
        }
        internal TournamentProfile Profile { get; set; } = new();
        internal IReadOnlyList<TournamentProfile> Opponents { get; set; } = Array.Empty<TournamentProfile>();
        public int Rating => Profile.rating;
        internal IReadOnlyList<League> Leagues { get; set; } = Array.Empty<League>();
        internal League LeagueAt(int rating)
        {
            for (int i = Leagues.Count - 1; i >= 0; i--)
                if (rating >= Leagues[i].Threshold) return Leagues[i];
            return null;
        }

        internal League CurrentLeague => LeagueAt(Rating);
        internal int ShopPrice(int price) => CurrentLeague?.Price(price) ?? price;
        internal int MutationBonus => CurrentLeague?.MutationBonus ?? 0;
        internal int MutationChance(CropType crop) => Math.Min(100, crop.MutationChance + MutationBonus);

        internal void GrantLeagueSeeds(Storage receipt = null)
        {
            foreach (var league in Leagues)
            {
                if (league.Threshold > Rating) break;
                if ((Profile.leagueAwards & league.Flag) != 0 || league.SeedCount == 0 ||
                    league.SeedCount > int.MaxValue - Seeds) continue;
                var seeds = new Variety(league.Reward);
                SeedStorage.Add(seeds, league.SeedCount);
                receipt?.Add(seeds, league.SeedCount);
                Profile.leagueAwards |= league.Flag;
            }
        }

        internal void AdvanceFarm(double minutes, double now)
        {
            if (minutes <= 0) return;
            for (int i = 0; i < Count; i++)
                if (!IsEmpty(i)) AdvanceGrowth(i, now, minutes * 60d);
            MarkChanged();
        }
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
            Television = new Television(this);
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
            Level = 1;
            UpdateLevel();
        }

        internal void RegisterCrop(CropType crop)
        {
            if (!crops.Contains(crop)) crops.Add(crop);
        }

        internal void ApplyLevels(IReadOnlyList<long> levels, int ninePlots = 1, int fullField = 1)
        {
            thresholds = levels;
            ninePlotsLevel = ninePlots;
            fullFieldLevel = fullField;
            Level = 1;
            UpdateLevel();
        }

        // The scene numbers rows from the near corner, four beds per row.
        internal int PlotUnlockLevel(int plot)
        {
            if (Count != 16) return 1;
            int ring = Math.Max(plot % 4, plot / 4);
            return ring < 2 ? 1 : ring == 2 ? ninePlotsLevel : fullFieldLevel;
        }

        // Old saves and balance reloads can leave a crop outside the current square.
        internal bool IsLocked(int plot) => IsEmpty(plot) && Level < PlotUnlockLevel(plot);
        internal bool CanPlant(int plot) => (uint)plot < Count && IsEmpty(plot) && Level >= PlotUnlockLevel(plot);

        internal int OpenPlotsAt(int level) =>
            Count != 16 || level >= fullFieldLevel ? Count : level >= ninePlotsLevel ? 9 : 4;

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
            Coins -= ShopPrice(Composter.Next.Price);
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
            Coins -= ShopPrice(BrushPrice);
            Brushes++;
            MarkChanged();
            return true;
        }

        internal bool TryClaimDailyReward(int today, out IReadOnlyList<Storage.Slot> seeds)
        {
            seeds = null;
            if (Guided || !Daily.Available(today) || DailyRewards.Count != DailyReward.Days) return false;
            int day = Daily.Day(today);
            var reward = DailyRewards[day - 1];
            int count = reward.Count(OpenPlotsAt(Level));
            if (reward.Seeds)
            {
                if (Seeds > int.MaxValue - count) return false;
                var drawn = DailyReward.DrawSeeds(Crops, Level, count, roll);
                if (drawn == null) return false;
                seeds = drawn.Slots;
                foreach (var slot in seeds) SeedStorage.Add(slot.Variety, slot.Count);
            }
            else
            {
                if (Clocks > int.MaxValue - count) return false;
                Clocks += count;
            }
            Daily = new DailyProgress(today, day);
            MarkChanged();
            return true;
        }

        internal int GrantTelevisionReward(TvReward reward, out CropType crop)
        {
            crop = null;
            if (reward == TvReward.Clocks)
            {
                if (Clocks > int.MaxValue - Television.ClocksPerView) return 0;
                Clocks += Television.ClocksPerView;
                MarkChanged();
                return Television.ClocksPerView;
            }
            var drawn = DailyReward.DrawSeeds(Crops, Level, 1, roll);
            if (drawn == null) return 0;
            var seed = drawn.Slots[0].Variety;
            int count = Television.SeedCount(seed.Crop, roll(10000));
            if (Seeds > int.MaxValue - count) return 0;
            crop = seed.Crop;
            SeedStorage.Add(seed, count);
            return count;
        }

        public bool TryBuyClock()
        {
            if (!CanBuyClock) return false;
            Coins -= ShopPrice(ClockPrice);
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
            crops.Contains(crop) && Level >= crop.UnlockLevel && Coins >= ShopPrice(crop.SeedPrice) && Seeds < int.MaxValue;

        public bool TryBuySeed(CropType crop)
        {
            if (!CanBuySeed(crop)) return false;
            SeedStorage.Add(new Variety(crop), 1);
            Coins -= ShopPrice(crop.SeedPrice);
            if (crop.Icon == ProduceIcon.Pea) CompleteTutorial(TutorialProgress.PeaBought);
            return true;
        }

        internal bool TryPurchaseTotal(Purchase order, out long total)
        {
            total = 0;
            if (order == null || order.Brushes < 0 || order.Brushes > int.MaxValue - Brushes ||
                order.Clocks < 0 || order.Clocks > int.MaxValue - Clocks) return false;
            long cost = (long)order.Brushes * ShopPrice(BrushPrice) + (long)order.Clocks * ShopPrice(ClockPrice);
            int space = int.MaxValue - Seeds;
            foreach (var (crop, count) in order.Seeds)
            {
                if (!crops.Contains(crop) || Level < crop.UnlockLevel || count < 1 || count > space) return false;
                space -= count;
                cost += (long)ShopPrice(crop.SeedPrice) * count;
            }
            total = cost;
            return cost > 0 && cost <= Coins;
        }

        internal bool TryBuy(Purchase order)
        {
            if (!TryPurchaseTotal(order, out long total)) return false;
            Coins -= total;
            Brushes += order.Brushes;
            Clocks += order.Clocks;
            foreach (var (crop, count) in order.Seeds)
            {
                SeedStorage.Add(new Variety(crop), count);
                if (crop.Icon == ProduceIcon.Pea) CompleteTutorial(TutorialProgress.PeaBought);
            }
            MarkChanged();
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
            CompleteTutorial(TutorialProgress.FruitSold);
            return true;
        }
        public double Progress(int plot, double now) => IsEmpty(plot) ? 0 :
            Math.Clamp((now - plots[plot].start) / plots[plot].variety.Crop.GrowthSeconds, 0, 1);

        public bool TryPlant(int plot, Storage.Slot seed, double now)
        {
            if (!CanPlant(plot) || seed == null || Available(seed) <= 0 || !SeedStorage.TryTakeOne(seed)) return false;
            plots[plot] = (seed.Variety, now, CompostKind.None);
            if (seed.Variety.Crop.Icon == ProduceIcon.Carrot)
                CompleteTutorial(HasTutorial(TutorialProgress.CarrotPlanted)
                    ? TutorialProgress.BothCarrotsPlanted : TutorialProgress.CarrotPlanted);
            if (seed.Variety.Crop.Icon == ProduceIcon.Pea) CompleteTutorial(TutorialProgress.PeaPlanted);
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
                seeds.Add(crop.MutationPool?.CreateSeed(plant, roll, boost, MutationBonus) ?? plant, 1);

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
