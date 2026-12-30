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
        readonly Storage farm;
        readonly Func<int, int> roll;
        readonly (PeriodicStats burn, PeriodicStats poison) effects;
        readonly Fighter[] player = new Fighter[Cells];
        readonly CropType[] offers = new CropType[Offers];
        // Reservations stay in farm storage until planted, including while a series is suspended.
        readonly Dictionary<Storage.Slot, int> reserved = new();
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
        public IReadOnlyList<CropType> Shop { get; }
        public Duel Fight { get; private set; }
        public bool Shopping => Phase == BattlePhase.Planning && Round > 1;
        public bool CanAdvance => Phase == BattlePhase.Result && Lives > 0 && Round < Rounds;
        public bool WonTournament => Phase == BattlePhase.Result && Lives > 0 && Round == Rounds;
        // Count plants that were mature during this fight, before advancing growth for the next one.
        public long GoldIncome => CanAdvance
            ? player.Where(p => p?.Remaining == 0).Sum(p => (long)p.Variety.FertilizerPerRound) : 0;
        public long RoundIncome => CanAdvance ? Income(Round) + GoldIncome : 0;

        public Tournament(Storage farm, TournamentRules rules, Func<int,int> roll,
            (PeriodicStats burn, PeriodicStats poison) effects = default)
        {
            this.farm = farm;
            Rules = rules;
            this.roll = roll;
            this.effects = effects;
            Player = Array.AsReadOnly(player);
            Shop = Array.AsReadOnly(offers);
        }

        public int Selected(Storage.Slot seed) => reserved.TryGetValue(seed, out int n) ? n : 0;

        public bool Pack(Storage.Slot seed, bool add)
        {
            if (Phase != BattlePhase.Packing || !farm.Slots.Contains(seed)) return false;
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
                reserved[seed] = n - 1;
            }
            HasChanges = true;
            return true;
        }

        public bool NextRound()
        {
            if (Phase == BattlePhase.Packing)
            {
                if (Packed == 0) return false;
            }
            else if (CanAdvance)
            {
                Funds += RoundIncome;
                for (int i = 0; i < Cells; i++)
                    if (player[i] != null && player[i].Remaining > 0)
                        player[i] = new Fighter(player[i].Variety, player[i].Age + 1);
                Refill();
            }
            else return false;
            Enemy = Rules.Enemy(++Round, roll);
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
                if (!farm.TryTakeOne(source)) return false;
                reserved[source]--;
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

        public bool Sell(int cell)
        {
            if (!Shopping || (uint)cell >= Cells || player[cell] == null) return false;
            Funds += Rules.Price(player[cell].Crop) / 2;
            player[cell] = null;
            HasChanges = true;
            return true;
        }

        void Refill()
        {
            for (int i = 0; i < offers.Length; i++) offers[i] = Rules.Offer(roll);
        }

        public bool Reroll()
        {
            if (!Shopping || Funds < 1) return false;
            Funds--;
            Refill();
            HasChanges = true;
            return true;
        }

        public bool Buy(int index)
        {
            if (!Shopping || (uint)index >= Offers || offers[index] == null) return false;
            var crop = offers[index];
            if (Rules.Price(crop) > Funds) return false;
            Funds -= Rules.Price(crop);
            bag.Add(new Variety(crop), 1);
            offers[index] = null;
            HasChanges = true;
            return true;
        }

        public bool StartFight()
        {
            if (Phase != BattlePhase.Planning) return false;
            Fight = new Duel(Player, Enemy, roll, effects);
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
                HasChanges = true;
            }
        }

        public bool Finish()
        {
            if (Phase == BattlePhase.Fighting || Phase == BattlePhase.Finished) return false;
            reserved.Clear();
            bag = new Storage();
            Array.Clear(offers, 0, offers.Length);
            Funds = 0;
            Phase = BattlePhase.Finished;
            return true;
        }
    }
}
