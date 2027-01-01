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
        public struct SpentSeed
        {
            public Item item;
            public int count, selected;
        }

        [Serializable]
        public struct ShopPurchase
        {
            public string crop;
            public int count;
        }

        [Serializable]
        public struct Bed
        {
            public Item item;
            public int cell, age;
        }

        public bool active;
        public string runId, opponentId;
        public string[] met;
        public int startRating, opponentRating, opponentDifference;
        public double growthMinutes;
        public FarmSnapshot.Stack[] leagueSeeds;
        public BattlePhase phase;
        public int round, elapsed, lives;
        public long funds;
        public Seed[] bag;
        public SpentSeed[] spent;
        public string[] shop;
        public ShopPurchase[] purchases;
        public Item[] personalShop;
        public bool frozen, personalFrozen;
        public int rerolls;
        public Bed[] player, enemy;
        public SideState playerCombat, enemyCombat;
    }

    public sealed partial class Tournament
    {
        static TournamentState.Bed[] Board(IReadOnlyList<Fighter> fighters, IReadOnlyDictionary<CropType, string> ids)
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

        internal TournamentState Capture(IReadOnlyDictionary<CropType, string> ids)
        {
            return new TournamentState
            {
                runId = runId, startRating = StartRating, met = met.ToArray(),
                opponentId = OpponentId, opponentRating = OpponentRating,
                opponentDifference = opponentDifference,
                growthMinutes = GrowthMinutes,
                leagueSeeds = LeagueSeeds.Slots.Select(slot => new FarmSnapshot.Stack
                {
                    item = new Item(slot.Variety, ids), count = slot.Count
                }).ToArray(),
                active = true, phase = Phase, round = Round, lives = Lives, funds = Funds,
                bag = Bag.Select(slot => new TournamentState.Seed
                {
                    item = new Item(slot.Variety, ids), count = slot.Count, fromFarm = FromFarm(slot)
                }).ToArray(),
                spent = Spent.Select(slot => new TournamentState.SpentSeed
                {
                    item = new Item(slot.Variety, ids), count = slot.Count, selected = Returning(slot)
                }).ToArray(),
                player = Board(Player, ids), enemy = Board(Enemy, ids),
                shop = Shop.Select(c => c == null ? "" : ids[c]).ToArray(),
                purchases = purchased.Select(pair => new TournamentState.ShopPurchase
                {
                    crop = ids[pair.Key], count = pair.Value
                }).ToArray(),
                personalShop = PersonalShop.Select(s => s == null ? default : new Item(s.Variety, ids)).ToArray(),
                frozen = Frozen, personalFrozen = PersonalFrozen, rerolls = Rerolls,
                elapsed = Fight?.ElapsedMs ?? 0,
                playerCombat = Fight?.Player.Capture() ?? default,
                enemyCombat = Fight?.Enemy.Capture() ?? default
            };
        }

        internal void Restore(TournamentState state, IReadOnlyDictionary<string, CropType> crops, int version)
        {
            bool legacy = version < 3;
            if ((uint)state.phase >= (uint)BattlePhase.Finished || (uint)state.round > RoundLimit ||
                (state.phase == BattlePhase.Packing) != (state.round == 0) || state.funds < 0 ||
                state.shop == null || state.bag == null || state.player == null || state.enemy == null)
                throw new InvalidDataException("Invalid tournament.");
            Round = state.round;
            if (version >= 5)
            {
                if (!Guid.TryParseExact(state.runId, "N", out _) || state.startRating < 0 ||
                    state.opponentRating < 0 || state.met == null || state.met.Length > Round ||
                    Math.Abs((long)state.opponentDifference) > 300 * state.met.Length ||
                    state.met.Any(id => !Guid.TryParseExact(id, "N", out _) || id == field.Profile.id) ||
                    state.met.Distinct().Count() != state.met.Length ||
                    !string.IsNullOrEmpty(state.opponentId) && !state.met.Contains(state.opponentId))
                    throw new InvalidDataException("Invalid tournament matchmaking state.");
                runId = state.runId;
                StartRating = state.startRating;
                met.AddRange(state.met);
                OpponentId = state.opponentId;
                OpponentRating = state.opponentRating;
                opponentDifference = state.opponentDifference;
            }
            if (version >= 12)
            {
                if (!(state.growthMinutes >= 0 && state.growthMinutes <= int.MaxValue) ||
                    state.leagueSeeds == null || state.leagueSeeds.Length > 5)
                    throw new InvalidDataException("Invalid league rewards.");
                GrowthMinutes = state.growthMinutes;
                foreach (var stack in state.leagueSeeds)
                {
                    if (stack.count < 1 || stack.count > 50000)
                        throw new InvalidDataException("Invalid league seed count.");
                    LeagueSeeds.Add(stack.item.Resolve(crops), stack.count);
                }
            }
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
                var source = stock.Slots.FirstOrDefault(s => s.Variety.Matches(variety));
                if (source == null || source.Count < seed.fromFarm || !reserved.TryAdd(source, seed.fromFarm))
                    throw new InvalidDataException("Missing reserved seeds.");
                held += seed.fromFarm;
            }
            if (Bag.Count != state.bag.Length) throw new InvalidDataException("Duplicate bag slot.");

            // Older boards do not distinguish random purchases from the player's own seeds.
            if (version >= 10)
            {
                if (state.spent == null || (Training || Round == 0) && state.spent.Length != 0)
                    throw new InvalidDataException("Invalid tournament spending.");
                foreach (var seed in state.spent)
                {
                    if (seed.count < 1 || seed.count > int.MaxValue - spent.Total ||
                        seed.selected < 0 || seed.selected > seed.count)
                        throw new InvalidDataException("Invalid spent seed count.");
                    spent.Add(seed.item.Resolve(crops), seed.count);
                    if (seed.selected > 0) returning[Spent[Spent.Count - 1]] = seed.selected;
                }
                if (Spent.Count != state.spent.Length || Round == 1 && spent.Total > SeedLimit - held)
                    throw new InvalidDataException("Invalid spent seed slots.");
                // A lower balance limit after a restart should only reset the pending choice.
                if (ReturnCount > ReturnLimit) returning.Clear();
            }

            // Older saves cannot distinguish random purchases from other seeds on the board.
            if (version >= 13)
            {
                if (state.purchases == null || (Training || Round < 2) && state.purchases.Length != 0)
                    throw new InvalidDataException("Invalid shop purchases.");
                foreach (var entry in state.purchases)
                {
                    if (string.IsNullOrEmpty(entry.crop) || entry.count <= 0)
                        throw new InvalidDataException("Invalid shop purchase.");
                    if (!crops.TryGetValue(entry.crop, out var crop))
                        throw new NotSupportedException($"Unknown shop purchase {entry.crop}");
                    if (!purchased.TryAdd(crop, entry.count))
                        throw new InvalidDataException("Duplicate shop purchase.");
                }
            }

            int count = legacy ? Rules.OfferCount(Round) : state.shop.Length;
            if (legacy ? state.shop.Length != 5 :
                state.personalShop?.Length != count || count > MaxOffers || (Round < 2) != (count == 0) ||
                state.rerolls < 0 || state.rerolls == int.MaxValue)
                throw new InvalidDataException("Invalid shop.");
            offers = new CropType[count];
            personal = new Storage.Slot[count];
            Rerolls = state.rerolls;
            Frozen = state.frozen;
            PersonalFrozen = state.personalFrozen;
            for (int i = 0; i < count; i++)
            {
                if (i < state.shop.Length && !string.IsNullOrEmpty(state.shop[i]) &&
                    !crops.TryGetValue(state.shop[i], out offers[i]))
                    throw new NotSupportedException($"Unknown offer {state.shop[i]}");
                // A lower limit after rebalancing can invalidate some of the displayed copies.
                var offer = offers[i];
                if (!Training && offer != null && (offer.UnlockLevel > (field?.Level ?? 1) ||
                    offers.Count(c => c == offer) > Remaining(offer)))
                    offers[i] = null;
                if (legacy) continue;
                var item = state.personalShop[i];
                if (string.IsNullOrEmpty(item.crop)) continue;
                var variety = item.Resolve(crops);
                var slot = stock.Slots.FirstOrDefault(s => s.Variety.Matches(variety));
                if (slot == null || slot.Count <= Selected(slot) + personal.Count(s => s == slot))
                    throw new InvalidDataException("Missing shop seeds.");
                personal[i] = slot;
            }

            if (legacy && count > 0) Refill(false, true);
            if (!offers.Any(c => c != null)) Frozen = false;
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
