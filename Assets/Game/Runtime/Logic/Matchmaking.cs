using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using static Farm.TournamentRules;

namespace Farm
{
    [Serializable]
    sealed class TournamentProfile
    {
        public const int InitialRating = 1000, BalanceVersion = 1;
        const int HistoryLimit = 30, PerRound = 5;

        [Serializable]
        public struct Snapshot
        {
            public string runId;
            public int round, rating, balance;
            public long utcTicks;
            public TournamentState.Bed[] beds;

            public Fighter[] Resolve(IReadOnlyDictionary<string, CropType> crops)
            {
                if (beds == null || beds.Length == 0 || beds.Length > Cells ||
                    !Guid.TryParseExact(runId, "N", out _) || rating < 0 || balance != BalanceVersion)
                    return null;
                var board = new Fighter[Cells];
                foreach (var bed in beds)
                {
                    if ((uint)bed.cell >= Cells || board[bed.cell] != null || bed.age < 0 || bed.age >= round)
                        return null;
                    Variety plant;
                    try { plant = bed.item.Resolve(crops); }
                    catch (Exception ex) when (ex is InvalidDataException || ex is NotSupportedException) { return null; }
                    if (plant.Crop.Battle == null || bed.age > plant.Crop.Battle.Growth ||
                        plant.Mutations.Any(id => !plant.Crop.CanInherit(id))) return null;
                    board[bed.cell] = new Fighter(plant, bed.age);
                }
                return board;
            }
        }

        public string id = Guid.NewGuid().ToString("N");
        public int rating = InitialRating;
        public int leagueAwards;
        public List<string> recent = new();
        public List<Snapshot> boards = new();
        public bool Valid => Guid.TryParseExact(id, "N", out _) && rating >= 0 && (leagueAwards & ~31) == 0 &&
            recent != null && recent.Count <= HistoryLimit && boards != null && boards.Count <= PerRound * Rounds;

        public void Record(Snapshot snapshot)
        {
            if (snapshot.beds.Length == 0) return;
            boards.RemoveAll(s => s.round == snapshot.round && s.runId == snapshot.runId);
            while (boards.Count(s => s.round == snapshot.round) >= PerRound)
                boards.RemoveAt(boards.FindIndex(s => s.round == snapshot.round));
            boards.Add(snapshot);
        }

        public void Remember(string opponent)
        {
            recent.Remove(opponent);
            recent.Add(opponent);
            if (recent.Count > HistoryLimit) recent.RemoveAt(0);
        }
    }

    public sealed partial class Tournament
    {
        string runId = Guid.NewGuid().ToString("N");
        readonly List<string> met = new();
        public int StartRating { get; private set; } = TournamentProfile.InitialRating;
        public string OpponentId { get; private set; }
        public int OpponentRating { get; private set; }
        public bool HasPlayerOpponent => !string.IsNullOrEmpty(OpponentId);
        public int SurrenderCost => Math.Min(20, StartRating);
        int opponentDifference;
        // A reserve board contributes zero difference, but still counts as a round.
        public int OpponentBonus => Round == 0 ? 0 : Math.Clamp(
            (int)Math.Round(opponentDifference / (25.0 * Round), MidpointRounding.AwayFromZero),
            -MaxOpponentBonus, MaxOpponentBonus);
        public int RoundPoints => RatingPoints(Round);
        public int LifeBonus => WonTournament ? 5 * Lives : 0;

        internal double GrowthMinutes { get; private set; }
        internal Storage LeagueSeeds { get; } = new();

        void Settle(int change, bool completed = false)
        {
            if (field == null) return;
            field.Profile.rating = (int)Math.Clamp((long)StartRating + change, 0, int.MaxValue);
            if (completed && field.CurrentLeague != null)
            {
                GrowthMinutes = field.CurrentLeague.Minutes * Round;
                field.AdvanceFarm(GrowthMinutes, FarmClock.Seconds);
                field.GrantLeagueSeeds(LeagueSeeds);
            }
            field.HasChanges = true;
        }

        void RecordBoard()
        {
            // A custom/test fighter without a stable crop ID cannot be replayed by another profile.
            if (field == null || Player.Any(f => f != null && !Rules.Ids.ContainsKey(f.Crop))) return;
            field.Profile.Record(new TournamentProfile.Snapshot
            {
                runId = runId, round = Round, rating = StartRating, balance = TournamentProfile.BalanceVersion,
                utcTicks = FarmClock.UtcNow().Ticks, beds = Board(Player, Rules.Ids)
            });
        }

        static int Band(int distance) => distance switch
        {
            <= 50 => 0, <= 100 => 1, <= 200 => 2, <= 300 => 3, _ => 4
        };

        void SelectOpponent()
        {
            OpponentId = null;
            OpponentRating = 0;
            var candidates = new List<(string id, int rating, Fighter[] board)>();
            int best = 4;
            if (field != null)
                foreach (var other in field.Opponents)
                {
                    if (other.id == field.Profile.id || met.Contains(other.id)) continue;
                    foreach (var snapshot in other.boards)
                    {
                        if (snapshot.round != Round || snapshot.rating < 0) continue;
                        int band = Band(Math.Abs(snapshot.rating - StartRating));
                        if (band == 4 || band > best) continue;
                        var board = snapshot.Resolve(Rules.Crops);
                        if (board == null) continue;
                        if (band < best) candidates.Clear();
                        best = band;
                        candidates.Add((other.id, snapshot.rating, board));
                    }
                }

            if (candidates.Count == 0)
            {
                Enemy = Rules.Enemy(Round, roll);
                return;
            }

            // Give each author one draw regardless of how many boards they recorded.
            var authors = candidates.GroupBy(c => c.id).ToArray();
            int Weight(string id) => field.Profile.recent.Contains(id) ? 1 : 4;
            int ticket = roll(authors.Sum(a => Weight(a.Key)));
            var author = authors.First(a => (ticket -= Weight(a.Key)) < 0);
            var selected = author.ElementAt(roll(author.Count()));
            OpponentId = selected.id;
            OpponentRating = selected.rating;
            opponentDifference += OpponentRating - StartRating;
            Enemy = Array.AsReadOnly(selected.board);
            met.Add(OpponentId);
            field.Profile.Remember(OpponentId);
        }
    }
}
