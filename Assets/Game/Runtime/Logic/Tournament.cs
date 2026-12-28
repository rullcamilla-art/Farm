using System;
using System.Collections.Generic;
using System.Linq;
using static Farm.TournamentRules;

namespace Farm
{
    public sealed class Fighter
    {
        public CropType Crop { get; }
        public int Age { get; }
        public int Remaining => Math.Max(0, Crop.Battle.Growth - Age);
        public Fighter(CropType crop, int age = 0) { Crop = crop; Age = age; }
    }

    // Events at the same millisecond resolve together, including drought and lethal hits.
    public sealed class Duel
    {
        readonly IReadOnlyList<Fighter> player, enemy;
        public int ElapsedMs { get; private set; }
        public int PlayerHp { get; private set; } = MaxHealth;
        public int EnemyHp { get; private set; } = MaxHealth;
        public bool Ended => PlayerHp == 0 || EnemyHp == 0;
        public bool Won => Ended && PlayerHp > 0;
        public int Drought => Math.Max(0, ElapsedMs / 1000 - DroughtStart);

        public Duel(IReadOnlyList<Fighter> player, IReadOnlyList<Fighter> enemy)
        {
            this.player = player;
            this.enemy = enemy;
        }

        public void AdvanceTo(int targetMs)
        {
            while (!Ended && ElapsedMs < targetMs)
            {
                int next = Math.Min(targetMs, (ElapsedMs / 1000 + 1) * 1000);
                FindNext(player, ref next);
                FindNext(enemy, ref next);
                ElapsedMs = next;
                int heat = next % 1000 == 0 ? Drought : 0;
                PlayerHp = Math.Max(0, PlayerHp - heat - Damage(enemy));
                EnemyHp = Math.Max(0, EnemyHp - heat - Damage(player));
            }
        }

        void FindNext(IReadOnlyList<Fighter> side, ref int next)
        {
            for (int i = 0; i < side.Count; i++)
            {
                if (side[i] == null || side[i].Remaining > 0) continue;
                int interval = side[i].Crop.Battle.IntervalMs;
                int wait = interval - ElapsedMs % interval;
                if (wait < next - ElapsedMs) next = ElapsedMs + wait;
            }
        }

        int Damage(IReadOnlyList<Fighter> side)
        {
            int damage = 0;
            for (int i = 0; i < side.Count; i++)
            {
                var plant = side[i];
                if (plant == null || plant.Remaining > 0) continue;
                var stats = plant.Crop.Battle;
                if (ElapsedMs % stats.IntervalMs == 0)
                    damage += Math.Min(MaxHealth, stats.Damage);
            }
            return damage;
        }
    }

    public enum BattlePhase { Packing, Planning, Fighting, Result, Finished }

    public sealed class Tournament
    {
        readonly Storage farm;
        readonly Func<int, int> roll;
        readonly Fighter[] player = new Fighter[Cells];
        readonly CropType[] offers = new CropType[Offers];
        // The farm is locked during play. Reservations remain there until actually planted.
        readonly Dictionary<Storage.Slot, int> reserved = new();
        Storage bag = new();
        public TournamentRules Rules { get; }
        public BattlePhase Phase { get; private set; }
        public int Round { get; private set; }
        public int Funds { get; private set; }
        public int Packed => bag.Total;
        public IReadOnlyList<Storage.Slot> Bag => bag.Slots;
        public IReadOnlyList<Fighter> Player { get; }
        public IReadOnlyList<Fighter> Enemy { get; private set; }
        public IReadOnlyList<CropType> Shop { get; }
        public Duel Fight { get; private set; }
        public bool Shopping => Phase == BattlePhase.Planning && Round > 1;
        public bool CanAdvance => Phase == BattlePhase.Result && Fight.Won && Round < Rounds;

        public Tournament(Storage farm, TournamentRules rules, Func<int,int> roll)
        {
            this.farm = farm;
            Rules = rules;
            this.roll = roll;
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
                Funds += Income(Round);
                for (int i = 0; i < Cells; i++)
                    if (player[i] != null && player[i].Remaining > 0)
                        player[i] = new Fighter(player[i].Crop, player[i].Age + 1);
                Refill();
            }
            else return false;
            Enemy = Rules.Enemy(++Round, roll);
            Fight = null;
            Phase = BattlePhase.Planning;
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
            player[cell] = new Fighter(seed.Variety.Crop);
            return true;
        }

        public bool Move(int from, int to)
        {
            if (Phase != BattlePhase.Planning || (uint)from >= Cells || (uint)to >= Cells ||
                player[from] == null || from == to) return false;
            (player[from], player[to]) = (player[to], player[from]);
            return true;
        }

        public bool Sell(int cell)
        {
            if (!Shopping || (uint)cell >= Cells || player[cell] == null) return false;
            Funds += Rules.Price(player[cell].Crop) / 2;
            player[cell] = null;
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
            return true;
        }

        public bool StartFight()
        {
            if (Phase != BattlePhase.Planning) return false;
            Fight = new Duel(Player, Enemy);
            Phase = BattlePhase.Fighting;
            return true;
        }

        public void AdvanceTo(int elapsedMs)
        {
            if (Phase != BattlePhase.Fighting) return;
            Fight.AdvanceTo(elapsedMs);
            if (Fight.Ended) Phase = BattlePhase.Result;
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
