using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using static Farm.TournamentRules;
using Item = Farm.FarmSnapshot.Item;

namespace Farm
{
    [Serializable]
    struct EffectState
    {
        public long points, next;
        public int ticks;
    }

    [Serializable]
    struct TimerState
    {
        public bool active;
        public long work;
        public int block, counter;
    }

    [Serializable]
    struct SideState
    {
        public int hp;
        public long armor;
        public EffectState burn, poison;
        public TimerState[] timers;
    }

    [Serializable]
    struct TournamentState
    {
        [Serializable]
        public struct Seed
        {
            public Item item;
            public int count, fromFarm;
        }

        [Serializable]
        public struct Bed
        {
            public Item item;
            public int cell, age;
        }

        public bool active;
        public BattlePhase phase;
        public int round, elapsed, lives;
        public long funds;
        public Seed[] bag;
        public string[] shop;
        public Bed[] player, enemy;
        public SideState playerCombat, enemyCombat;
    }

    public sealed partial class Tournament
    {
        internal TournamentState Capture(IReadOnlyDictionary<CropType, string> ids)
        {
            TournamentState.Bed[] Board(IReadOnlyList<Fighter> fighters)
            {
                var occupied = new List<TournamentState.Bed>();
                if (fighters != null)
                    for (int i = 0; i < Cells; i++)
                        if (fighters[i] != null)
                            occupied.Add(new TournamentState.Bed
                            {
                                cell = i, age = fighters[i].Age, item = new Item(fighters[i].Variety, ids)
                            });
                return occupied.ToArray();
            }

            return new TournamentState
            {
                active = true, phase = Phase, round = Round, lives = Lives, funds = Funds,
                bag = Bag.Select(slot => new TournamentState.Seed
                {
                    item = new Item(slot.Variety, ids), count = slot.Count, fromFarm = FromFarm(slot)
                }).ToArray(),
                player = Board(Player), enemy = Board(Enemy),
                shop = Shop.Select(c => c == null ? "" : ids[c]).ToArray(),
                elapsed = Fight?.ElapsedMs ?? 0,
                playerCombat = Fight?.Player.Capture() ?? default,
                enemyCombat = Fight?.Enemy.Capture() ?? default
            };
        }

        internal void Restore(TournamentState state, IReadOnlyDictionary<string, CropType> crops)
        {
            if ((uint)state.phase >= (uint)BattlePhase.Finished || (uint)state.round > Rounds ||
                (state.phase == BattlePhase.Packing) != (state.round == 0) || state.funds < 0 ||
                state.shop?.Length != Offers || state.bag == null || state.player == null || state.enemy == null)
                throw new InvalidDataException("Invalid tournament.");
            Round = state.round;
            Lives = state.lives;
            bool lost = state.phase == BattlePhase.Result && state.playerCombat.hp == 0;
            int beforeFight = Lives + (lost ? 1 : 0);
            if (Lives < 0 || beforeFight < 1 || beforeFight > StartingLives ||
                StartingLives - beforeFight > Math.Max(0, Round - 1))
                throw new InvalidDataException("Invalid tournament lives.");
            Funds = state.funds;
            Phase = state.phase;
            int held = 0;
            foreach (var seed in state.bag)
            {
                if (seed.count <= 0 || seed.count > int.MaxValue - Packed || seed.fromFarm < 0 ||
                    seed.fromFarm > seed.count || seed.fromFarm > SeedLimit - held ||
                    (Round <= 1 && seed.fromFarm != seed.count))
                    throw new InvalidDataException("Invalid tournament bag.");
                var variety = seed.item.Resolve(crops);
                bag.Add(variety, seed.count);
                if (seed.fromFarm == 0) continue;
                var source = farm.Slots.FirstOrDefault(s => s.Variety.Matches(variety));
                if (source == null || source.Count < seed.fromFarm || !reserved.TryAdd(source, seed.fromFarm))
                    throw new InvalidDataException("Missing reserved seeds.");
                held += seed.fromFarm;
            }
            if (Bag.Count != state.bag.Length) throw new InvalidDataException("Duplicate bag slot.");

            for (int i = 0; i < Offers; i++)
                if (!string.IsNullOrEmpty(state.shop[i]) && !crops.TryGetValue(state.shop[i], out offers[i]))
                    throw new InvalidDataException($"Unknown offer {state.shop[i]}");

            if (Phase == BattlePhase.Packing) return;
            void Fill(Fighter[] board, TournamentState.Bed[] beds)
            {
                foreach (var bed in beds)
                {
                    if ((uint)bed.cell >= Cells || board[bed.cell] != null || bed.age < 0)
                        throw new InvalidDataException($"Invalid tournament cell {bed.cell}");
                    board[bed.cell] = new Fighter(bed.item.Resolve(crops), bed.age);
                }
            }
            Fill(player, state.player);
            var opponent = new Fighter[Cells];
            Fill(opponent, state.enemy);
            Enemy = Array.AsReadOnly(opponent);
            if (Phase == BattlePhase.Planning) return;

            Fight = new Duel(Player, Enemy, roll, effects);
            Fight.Restore(state.elapsed, state.playerCombat, state.enemyCombat);
            if (Fight.Ended != (Phase == BattlePhase.Result))
                throw new InvalidDataException("Invalid fight result.");
        }
    }
}
