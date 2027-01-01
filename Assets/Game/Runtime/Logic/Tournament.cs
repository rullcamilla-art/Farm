using System;
using System.Collections.Generic;
using System.Linq;
using static Farm.TournamentRules;

namespace Farm
{
    public sealed class Fighter
    {
        public Variety Variety { get; }
        public CropType Crop => Variety.Crop;
        public int Age { get; }
        public int Remaining => Math.Max(0, Crop.Battle.Growth - Age);
        public Fighter(CropType crop, int age = 0) : this(new Variety(crop), age) { }
        public Fighter(Variety variety, int age = 0) { Variety = variety; Age = age; }
    }

    public enum BattlePhase { Packing, Planning, Fighting, Result, Finished }

    public sealed partial class Tournament
    {
        readonly Storage stock;
        readonly Field field;
        readonly Func<int, int> roll;
        readonly (PeriodicStats burn, PeriodicStats poison) effects;
        readonly Fighter[] player = new Fighter[Cells];
        CropType[] offers = Array.Empty<CropType>();
        readonly Dictionary<CropType, int> purchased = new();
        Storage.Slot[] personal = Array.Empty<Storage.Slot>();
        // Packed seeds stay in battle storage until planted, even in a suspended series.
        readonly Dictionary<Storage.Slot, int> reserved = new();
        readonly Storage spent = new();
        readonly Dictionary<Storage.Slot, int> returning = new();
        internal bool HasChanges { get; set; }
        Storage bag = new();
        public TournamentRules Rules { get; }
        public BattlePhase Phase { get; private set; }
        public int Round { get; private set; }
        public int Lives { get; private set; } = StartingLives;
        public long Funds { get; private set; }
        public int Packed => bag.Total;
        public IReadOnlyList<Storage.Slot> Bag => bag.Slots;
        public IReadOnlyList<Fighter> Player { get; }
        public IReadOnlyList<Fighter> Enemy { get; private set; }
        public IReadOnlyList<CropType> Shop => offers;
        public IReadOnlyList<Storage.Slot> PersonalShop => personal;
        public bool Frozen { get; private set; }
        public bool PersonalFrozen { get; private set; }
        public int Rerolls { get; private set; }
        public int RerollPrice => Rules.RerollPrice(Rerolls);
        public bool HasStock => stock.Slots.Any(s => s.Count > Selected(s));
        internal bool HasRandomStock => Training || Rules.Unlocked(field?.Level ?? 1).Any(c => Remaining(c) > 0);
        int Remaining(CropType crop) => Math.Max(0, crop.BattlePool - purchased.GetValueOrDefault(crop));
        public Duel Fight { get; private set; }
        public bool Shopping => Phase == BattlePhase.Planning && Round > 1;
        public bool Training { get; }
        public int RoundLimit => Training ? 3 : Rounds;
        public bool CanAdvance => Phase == BattlePhase.Result && Lives > 0 && Round < RoundLimit;
        public bool WonTournament => Phase == BattlePhase.Result && Lives > 0 && Round == RoundLimit;
        // Count plants that were mature during this fight, before advancing growth for the next one.
        public long GoldIncome => CanAdvance
            ? player.Where(p => p?.Remaining == 0).Sum(p => (long)p.Variety.FertilizerPerRound) : 0;
        public long RoundIncome => CanAdvance ? Income(Round) + GoldIncome : 0;

        public Tournament(Field field, TournamentRules rules, Func<int,int> roll)
            : this(field.BattleStorage, rules, roll, field.Effects)
        {
            this.field = field;
            Training = field.Guided;
            StartRating = field.Rating;
        }

        public Tournament(Storage stock, TournamentRules rules, Func<int,int> roll,
            (PeriodicStats burn, PeriodicStats poison) effects = default)
        {
            this.stock = stock;
            Rules = rules;
            this.roll = roll;
            this.effects = effects;
            Player = Array.AsReadOnly(player);
        }

        public int Selected(Storage.Slot seed) => reserved.TryGetValue(seed, out int n) ? n : 0;

        public IReadOnlyList<Storage.Slot> Spent => spent.Slots;
        public int ReturnLimit => Phase == BattlePhase.Result && !CanAdvance && !Training &&
            field != null && field.Rating > StartRating
            ? Math.Min(Math.Min(spent.Total, Rules.SeedReturns(Round, OpponentBonus, Lives)), int.MaxValue - stock.Total) : 0;
        public int ReturnCount => returning.Values.Sum();
        public int Returning(Storage.Slot seed) => returning.TryGetValue(seed, out int n) ? n : 0;

        public bool SelectReturn(Storage.Slot seed, bool add)
        {
            if (ReturnLimit == 0 || !Spent.Contains(seed)) return false;
            int n = Returning(seed);
            if (add ? n >= seed.Count || ReturnCount >= ReturnLimit : n == 0) return false;
            returning[seed] = add ? n + 1 : n - 1;
            HasChanges = true;
            return true;
        }

        // Only a withdrawal from the player's stock counts, even when purchases merge in the bag.
        bool Spend(Storage.Slot source)
        {
            if (!stock.TryTakeOne(source)) return false;
            if (!Training) spent.Add(source.Variety, 1);
            return true;
        }

        public bool Pack(Storage.Slot seed, bool add)
        {
            if (Phase != BattlePhase.Packing || !stock.Slots.Contains(seed)) return false;
            int n = Selected(seed);
            if (add)
            {
                if (Packed >= SeedLimit || n >= seed.Count) return false;
                bag.Add(seed.Variety, 1);
                reserved[seed] = n + 1;
            }
            else
            {
                if (n == 0) return false;
                bag.TryTakeOne(Bag.First(s => s.Variety.Matches(seed.Variety)));
                if (n == 1) reserved.Remove(seed);
                else reserved[seed] = n - 1;
            }
            HasChanges = true;
            return true;
        }

        public bool NextRound()
        {
            if (Phase == BattlePhase.Packing)
            {
                if (Packed == 0 || Training && (Packed != SeedLimit ||
                    Bag.Where(s => s.Variety.Crop.Icon == ProduceIcon.Pea).Sum(s => s.Count) != 3 ||
                    Bag.Where(s => s.Variety.Crop.Icon == ProduceIcon.Carrot).Sum(s => s.Count) != 2)) return false;
            }
            else if (CanAdvance)
            {
                Funds += RoundIncome;
                for (int i = 0; i < Cells; i++)
                    if (player[i] != null && player[i].Remaining > 0)
                        player[i] = new Fighter(player[i].Variety, player[i].Age + 1);
                OpenShop(Round + 1);
            }
            else return false;
            Round++;
            if (Training)
            {
                var board = new Fighter[Cells];
                const int center = Cells / 2;
                board[center] = new Fighter(Rules.Crops["pea"]);
                if (Round >= 2) board[center+1] = new Fighter(Rules.Crops["carrot"], 1);
                if (Round >= 3) board[center+BoardSize] = new Fighter(Rules.Crops["pea"]);
                Enemy = Array.AsReadOnly(board);
            }
            else SelectOpponent();
            Fight = null;
            Phase = BattlePhase.Planning;
            HasChanges = true;
            return true;
        }

        public int FromFarm(Storage.Slot seed)
        {
            foreach (var pair in reserved)
                if (pair.Key.Variety.Matches(seed.Variety)) return pair.Value;
            return 0;
        }

        public bool Plant(Storage.Slot seed, int cell)
        {
            if (Phase != BattlePhase.Planning || (uint)cell >= Cells || player[cell] != null ||
                !Bag.Contains(seed)) return false;
            // Spend temporary purchases before identical farm seeds.
            if (seed.Count == FromFarm(seed))
            {
                var source = reserved.Keys.First(s => s.Variety.Matches(seed.Variety));
                if (!Spend(source)) return false;
                if (--reserved[source] == 0) reserved.Remove(source);
            }
            bag.TryTakeOne(seed);
            player[cell] = new Fighter(seed.Variety);
            HasChanges = true;
            return true;
        }

        public bool Move(int from, int to)
        {
            if (Phase != BattlePhase.Planning || (uint)from >= Cells || (uint)to >= Cells ||
                player[from] == null || from == to) return false;
            (player[from], player[to]) = (player[to], player[from]);
            HasChanges = true;
            return true;
        }

        public bool CanSell(int cell) => Shopping && (uint)cell < Cells && player[cell] != null;

        internal int SellPrice(int cell) => player[cell].Remaining == 0 ? player[cell].Crop.BattleSellPrice : 0;

        public bool Sell(int cell)
        {
            if (!CanSell(cell)) return false;
            Funds += SellPrice(cell);
            player[cell] = null;
            HasChanges = true;
            return true;
        }

        void OpenShop(int round)
        {
            int count = Rules.OfferCount(round);
            Array.Resize(ref offers, count);
            Array.Resize(ref personal, count);
            Refill(false, Frozen);
            Refill(true, PersonalFrozen);
            Frozen = PersonalFrozen = false;
            Rerolls = 0;
        }

        void Refill(bool own, bool keep)
        {
            if (!own)
            {
                if (Training)
                {
                    for (int i = 0; i < offers.Length; i++)
                        if (!keep || offers[i] == null)
                            offers[i] = Rules.Crops[(i + Rerolls) % 2 == 0 ? "pea" : "carrot"];
                    return;
                }
                Draw(offers, Rules.Unlocked(field?.Level ?? 1), Remaining, keep);
                return;
            }
            Draw(personal, stock.Slots, s => s.Count - Selected(s), keep);
        }

        // Each displayed seed reserves one copy only until the next refresh or purchase.
        void Draw<T>(T[] slots, IReadOnlyList<T> pool, Func<T, int> count, bool keep) where T : class
        {
            if (!keep) Array.Clear(slots, 0, slots.Length);
            var available = pool.Select(s => count(s) - slots.Count(p => p == s)).ToArray();
            int remaining = available.Sum();
            for (int i = 0; i < slots.Length && remaining > 0; i++)
            {
                if (slots[i] != null) continue;
                int ticket = roll(remaining--);
                int j = 0;
                while (ticket >= available[j])
                {
                    ticket -= available[j];
                    j++;
                }
                slots[i] = pool[j];
                available[j]--;
            }
        }

        // The player can withdraw seeds from a suspended tournament's shop.
        internal void TrimOffers(Storage.Slot seed)
        {
            int left = seed.Count - Selected(seed);
            for (int i = 0; i < personal.Length; i++)
                if (personal[i] == seed && left-- <= 0) personal[i] = null;
        }

        public bool CanToggleFreeze(bool own) => Shopping && Round < RoundLimit &&
            (own ? PersonalFrozen || personal.Any(s => s != null) : Frozen || offers.Any(c => c != null));

        public bool ToggleFreeze(bool own)
        {
            if (!CanToggleFreeze(own)) return false;
            if (own) PersonalFrozen = !PersonalFrozen;
            else Frozen = !Frozen;
            HasChanges = true;
            return true;
        }

        public bool Reroll(bool own = false)
        {
            if (!Shopping || Funds < RerollPrice || !(own ? HasStock : HasRandomStock)) return false;
            Funds -= RerollPrice;
            Rerolls++;
            Refill(own, false);
            HasChanges = true;
            return true;
        }

        public bool Buy(int index, bool own = false)
        {
            if (!Shopping || (uint)index >= offers.Length || Packed == int.MaxValue) return false;
            var source = personal[index];
            var crop = own ? source?.Variety.Crop : offers[index];
            if (crop == null || crop.BattleBuyPrice > Funds) return false;
            if (own)
            {
                if (source.Count <= Selected(source) || !Spend(source)) return false;
                personal[index] = null;
                bag.Add(source.Variety, 1);
            }
            else
            {
                if (!Training)
                {
                    if (Remaining(crop) == 0) return false;
                    purchased[crop] = purchased.GetValueOrDefault(crop) + 1;
                }
                offers[index] = null;
                if (!offers.Any(c => c != null)) Frozen = false;
                bag.Add(new Variety(crop), 1);
            }
            Funds -= crop.BattleBuyPrice;
            HasChanges = true;
            return true;
        }

        public bool StartFight()
        {
            if (Phase != BattlePhase.Planning) return false;
            Fight = new Duel(Player, Enemy, roll, effects);
            if (!Training) RecordBoard();
            Phase = BattlePhase.Fighting;
            HasChanges = true;
            return true;
        }

        public void AdvanceTo(int elapsedMs)
        {
            if (Phase != BattlePhase.Fighting) return;
            Fight.AdvanceTo(elapsedMs);
            if (Fight.Ended)
            {
                if (!Fight.Won) Lives--;
                Phase = BattlePhase.Result;
                if (!Training && !CanAdvance)
                    Settle(RoundPoints + OpponentBonus + LifeBonus, completed: true);
                HasChanges = true;
            }
        }

        public bool Finish()
        {
            if (Phase == BattlePhase.Fighting || Phase == BattlePhase.Finished) return false;
            if (ReturnCount != ReturnLimit) return false;
            if (Training)
            {
                if (Phase != BattlePhase.Result || Round != RoundLimit) return false;
                field.Graduate();
            }
            else if (Phase == BattlePhase.Planning || CanAdvance) Settle(-SurrenderCost);
            foreach (var pair in returning)
                if (pair.Value > 0) stock.Add(pair.Key.Variety, pair.Value);
            returning.Clear();
            reserved.Clear();
            bag = new Storage();
            Array.Clear(offers, 0, offers.Length);
            Array.Clear(personal, 0, personal.Length);
            Funds = 0;
            Phase = BattlePhase.Finished;
            return true;
        }
    }
}
