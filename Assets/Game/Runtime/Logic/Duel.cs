using System;
using System.Collections.Generic;
using System.IO;
using static Farm.TournamentRules;

namespace Farm
{
    // One stack per effect and hero. Refreshing its lifetime never postpones the next tick.
    public sealed class PeriodicDamage
    {
        readonly PeriodicStats stats;
        int ticks;
        public long Points { get; private set; }
        internal long Next { get; private set; } = long.MaxValue;

        internal PeriodicDamage(PeriodicStats stats) => this.stats = stats;

        internal EffectState Capture() => new() { points = Points, next = Next, ticks = ticks };

        internal void Restore(EffectState state, int elapsed)
        {
            if (state.points < 0 || state.next <= elapsed ||
                (state.points == 0 ? state.next != long.MaxValue : state.ticks <= 0 || stats == null))
                throw new InvalidDataException("Invalid periodic damage.");
            Points = state.points;
            Next = state.next;
            ticks = state.ticks;
        }

        internal void Add(int points, int now)
        {
            if (points <= 0) return;
            if (stats == null) throw new InvalidOperationException("Missing periodic damage settings");
            if (Points == 0) Next = (long)now + stats.IntervalMs;
            Points += points;
            ticks = stats.Ticks;
        }

        internal void Remove(int points)
        {
            Points = Math.Max(0, Points - points);
            if (Points == 0) Next = long.MaxValue;
        }

        internal long Tick(int now)
        {
            if (Next != now) return 0;
            Next += stats.IntervalMs;
            ticks--;
            return Math.Min(MaxHealth, Points) * stats.Damage;
        }

        internal void Expire()
        {
            if (ticks > 0) return;
            Points = 0;
            Next = long.MaxValue;
        }
    }

    public sealed class CombatPlant
    {
        public AttackStats Stats { get; }
        public Ability Ability => Stats.Ability;
        public int Speed { get; internal set; } = 100;
        public int BlockMs { get; internal set; }
        public int LastCounterMs { get; internal set; } = -1000;
        // Units of 1% of a millisecond keep partial progress exact as auras turn on and off.
        long work;
        long Cost => Stats.IntervalMs * 100L;
        public float Progress => (float)work / Cost;
        public long WaitMs => (Cost - work + Speed - 1) / Speed;
        internal bool Ready { get; private set; }

        internal CombatPlant(AttackStats stats) => Stats = stats;

        internal TimerState Capture() => new() { active = true, work = work, block = BlockMs, counter = LastCounterMs };

        internal void Restore(TimerState state, int elapsed)
        {
            if (state.work < 0 || state.block < 0 || state.counter < -1000 || state.counter > elapsed)
                throw new InvalidDataException("Invalid combat timer.");
            work = Math.Min(state.work, Cost - 1);
            BlockMs = state.block;
            LastCounterMs = state.counter;
        }

        internal void Advance(int dt)
        {
            Ready = false;
            if (BlockMs > 0) { BlockMs -= dt; return; }
            if (Ability.Passive) return;
            work += (long)dt * Speed;
            if (work < Cost) return;
            Ready = true;
            work %= Cost;
        }
    }

    public sealed class CombatSide
    {
        readonly CombatPlant[] plants = new CombatPlant[Cells];
        int healing;
        public CombatPlant this[int cell] => plants[cell];
        public int Hp { get; private set; } = MaxHealth;
        public long Armor { get; private set; }
        public PeriodicDamage Burn { get; }
        public PeriodicDamage Poison { get; }

        internal CombatSide(IReadOnlyList<Fighter> field, (PeriodicStats burn, PeriodicStats poison) effects)
        {
            Burn = new PeriodicDamage(effects.burn);
            Poison = new PeriodicDamage(effects.poison);
            for (int i = 0; i < field.Count; i++)
                if (field[i]?.Remaining == 0) plants[i] = new CombatPlant(field[i].Variety.Battle);
            RefreshSpeed();
        }

        internal SideState Capture()
        {
            var timers = Array.ConvertAll(plants, plant => plant?.Capture() ?? default);
            return new SideState
            {
                hp = Hp, armor = Armor, burn = Burn.Capture(), poison = Poison.Capture(), timers = timers
            };
        }

        internal void Restore(SideState state, int elapsed)
        {
            if ((uint)state.hp > MaxHealth || state.armor < 0 || state.timers?.Length != Cells)
                throw new InvalidDataException("Invalid combat side.");
            Hp = state.hp;
            Armor = state.armor;
            Burn.Restore(state.burn, elapsed);
            Poison.Restore(state.poison, elapsed);
            for (int i = 0; i < Cells; i++)
                if (state.timers[i].active) plants[i]?.Restore(state.timers[i], elapsed);
            RefreshSpeed();
        }

        // Empty cells can show the same range during placement as a mature plant in battle.
        internal int SpeedBonusFrom(int source, int target)
        {
            var berry = plants[source];
            if (berry == null || berry.BlockMs > 0 || !berry.Ability.Passive) return 0;
            int dx = Math.Abs(source % BoardSize - target % BoardSize);
            int dy = Math.Abs(source / BoardSize - target / BoardSize);
            return berry.Ability.Action switch
            {
                BattleAction.Cross when dx + dy == 1 => berry.Ability.Power,
                BattleAction.Diagonal when dx == 1 && dy == 1 => berry.Ability.Power,
                _ => 0
            };
        }

        internal void RefreshSpeed()
        {
            for (int target = 0; target < Cells; target++)
            {
                var plant = plants[target];
                if (plant == null || plant.Ability.Passive) continue;
                int bonus = 0;
                for (int source = 0; source < Cells; source++)
                    bonus += SpeedBonusFrom(source, target);
                plant.Speed = 100 + bonus;
            }
        }

        internal int Next(int now, int limit)
        {
            long wait = Math.Min(limit - now, Math.Min(Burn.Next, Poison.Next) - now);
            foreach (var plant in plants)
            {
                if (plant == null) continue;
                if (plant.BlockMs > 0) wait = Math.Min(wait, plant.BlockMs);
                else if (!plant.Ability.Passive) wait = Math.Min(wait, plant.WaitMs);
            }
            return now + (int)wait;
        }

        internal void Advance(int dt, int now, int heat)
        {
            LoseHealth(heat + Burn.Tick(now) + Poison.Tick(now));
            foreach (var plant in plants)
            {
                if (plant == null) continue;
                plant.Advance(dt);
                if (plant.Ready && plant.Ability.Action == BattleAction.Armor)
                    Armor += plant.Ability.Power;
            }
        }

        void LoseHealth(long amount) => Hp = (int)Math.Max(0, Hp - amount);

        // Only the part spent on armor is multiplied. Unused base damage can reach HP.
        int Hit(long damage, int bonus = 0)
        {
            long absorbed = Math.Min(Armor, damage * (100L + bonus) / 100);
            Armor -= absorbed;
            long spent = (absorbed * 100 + 99 + bonus) / (100L + bonus);
            int loss = (int)Math.Min(Hp, damage - spent);
            LoseHealth(loss);
            return loss;
        }

        internal long Attack(CombatSide target, int now, Func<int,int> roll)
        {
            long response = 0;
            foreach (var plant in plants)
            {
                if (plant == null || !plant.Ready) continue;
                var ability = plant.Ability;
                if (!ability.Attacks) continue;
                int loss = target.Hit(plant.Stats.Damage,
                    ability.Action == BattleAction.BreakArmor ? ability.Power : 0);
                if (ability.Action == BattleAction.Ignite) target.Burn.Add(ability.Power, now);
                target.Poison.Add(plant.Stats.Poison, now);
                if (loss > 0)
                {
                    healing += (loss * plant.Stats.LifeSteal + 50) / 100;
                    response += target.Counter(loss, now, roll);
                }
            }
            return response;
        }

        long Counter(int damage, int now, Func<int,int> roll)
        {
            long result = 0;
            foreach (var plant in plants)
            {
                if (plant == null || plant.BlockMs > 0 || plant.Ability.Action != BattleAction.Counter) continue;
                if (roll(100) >= plant.Ability.Chance) continue;
                result += (damage * (long)plant.Ability.Power + 50) / 100;
                plant.LastCounterMs = now;
            }
            return result;
        }

        internal void Resolve(CombatSide target, long reflected, Func<int,int> roll)
        {
            if (reflected > 0) Hit(reflected);
            // Resolve healing after simultaneous hits and counters, without reviving a defeated hero.
            if (Hp > 0) Hp = Math.Min(MaxHealth, Hp + healing);
            healing = 0;
            foreach (var plant in plants)
            {
                if (plant == null || !plant.Ready) continue;
                var ability = plant.Ability;
                if (ability.Action == BattleAction.Block) target.Block(ability.Power, roll);
                if (ability.Action == BattleAction.Extinguish) Burn.Remove(ability.Power);
            }
            Burn.Expire();
            Poison.Expire();
        }

        void Block(int duration, Func<int,int> roll)
        {
            int count = 0;
            foreach (var plant in plants)
                if (plant != null) count++;
            if (count == 0) return;
            int index = roll(count);
            foreach (var plant in plants)
            {
                if (plant == null || index-- != 0) continue;
                plant.BlockMs = Math.Max(plant.BlockMs, duration);
                return;
            }
        }
    }

    public sealed class Duel
    {
        readonly Func<int,int> roll;
        public CombatSide Player { get; }
        public CombatSide Enemy { get; }
        public int ElapsedMs { get; private set; }
        public int PlayerHp => Player.Hp;
        public int EnemyHp => Enemy.Hp;
        public bool Ended => PlayerHp == 0 || EnemyHp == 0;
        public bool Won => Ended && PlayerHp > 0;
        public int Drought => Math.Max(0, ElapsedMs / 1000 - DroughtStart);

        public Duel(IReadOnlyList<Fighter> player, IReadOnlyList<Fighter> enemy, Func<int,int> roll = null,
            (PeriodicStats burn, PeriodicStats poison) effects = default)
        {
            this.roll = roll ?? new Random().Next;
            Player = new CombatSide(player, effects);
            Enemy = new CombatSide(enemy, effects);
        }

        internal void Restore(int elapsed, SideState player, SideState enemy)
        {
            if (elapsed < 0 || elapsed > 60000) throw new InvalidDataException("Invalid fight time.");
            ElapsedMs = elapsed;
            Player.Restore(player, elapsed);
            Enemy.Restore(enemy, elapsed);
        }

        public void AddPoison(bool toPlayer, int points) =>
            (toPlayer ? Player : Enemy).Poison.Add(points, ElapsedMs);

        public void AdvanceTo(int targetMs)
        {
            while (!Ended && ElapsedMs < targetMs)
            {
                int limit = Math.Min(targetMs, (ElapsedMs / 1000 + 1) * 1000);
                int next = Player.Next(ElapsedMs, Enemy.Next(ElapsedMs, limit));
                int dt = next - ElapsedMs;
                ElapsedMs = next;
                int heat = next % 1000 == 0 ? Drought : 0;

                // Both sides finish the same instant, even on lethal hits or mutual blocks.
                Player.Advance(dt, next, heat);
                Enemy.Advance(dt, next, heat);
                long toPlayer = Player.Attack(Enemy, next, roll);
                long toEnemy = Enemy.Attack(Player, next, roll);
                Player.Resolve(Enemy, toPlayer, roll);
                Enemy.Resolve(Player, toEnemy, roll);
                Player.RefreshSpeed();
                Enemy.RefreshSpeed();
            }
        }
    }
}
