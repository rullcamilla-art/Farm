using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Farm
{
    [Serializable]
    sealed class FarmSnapshot
    {
        internal const int Version = 13;

        [Serializable]
        internal struct Item
        {
            public string crop;
            public string[] mutations;

            public Item(Variety variety, IReadOnlyDictionary<CropType, string> ids)
            {
                if (!ids.TryGetValue(variety.Crop, out crop) || string.IsNullOrEmpty(crop) ||
                    variety.Mutations.Any(id => variety.Crop.MutationPool?.Find(id) == null))
                    throw new InvalidDataException("Cannot save an unregistered variety.");
                mutations = variety.Mutations.ToArray();
            }

            public Variety Resolve(IReadOnlyDictionary<string, CropType> crops)
            {
                if (string.IsNullOrEmpty(crop) || mutations == null || mutations.Any(string.IsNullOrEmpty)
                    || mutations.Distinct().Count() != mutations.Length)
                    throw new InvalidDataException($"Invalid mutations for {crop}");
                // Missing catalog entries are not proof that the player's file is damaged.
                if (!crops.TryGetValue(crop, out var type) || mutations.Any(id => type.MutationPool?.Find(id) == null))
                    throw new NotSupportedException($"Missing crop or mutation for {crop}.");
                return new Variety(type, mutations);
            }
        }

        [Serializable]
        internal struct Stack
        {
            public Item item;
            public int count;
        }

        [Serializable]
        internal struct Plant
        {
            public int plot;
            public Item item;
            public double ageSeconds;
            public bool ripe;
            public CompostKind compost;
        }

        [Serializable]
        internal struct Batch
        {
            public CompostKind kind;
            public int fill, capacity, duration;
            public double remaining;
        }

        public int composterLevel, seedCompost, fruitCompost;
        public Batch[] batches;
        public int version;
        public long utcTicks, coins, experience;
        public int brushes, clocks;
        public int dailyDate, dailyStreak;
        public int tvHour, tvClockViews, tvDay, tvSeedViews;
        public TutorialProgress tutorial;
        public Stack[] seeds, fruits, battleSeeds;
        public Plant[] plants;
        public TournamentState tournament;
        public TournamentProfile profile;

        public static string Capture(Field field, IReadOnlyDictionary<CropType, string> ids, double now, DateTime utc)
        {
            FarmClock.Validate(now, utc);
            if (!field.Profile.Valid || field.Coins < 0 || field.Experience < 0 || field.Brushes < 0 || field.Clocks < 0)
                throw new InvalidDataException("Invalid farm progress.");
            Stack[] Pack(Storage storage) => storage.Slots.Select(slot => new Stack
            {
                item = new Item(slot.Variety, ids), count = slot.Count
            }).ToArray();

            var occupied = new List<Plant>();
            for (int i = 0; i < field.Count; i++)
            {
                if (field.IsEmpty(i)) continue;
                var variety = field.PlantedAt(i);
                double progress = field.Progress(i, now);
                occupied.Add(new Plant
                {
                    plot = i, item = new Item(variety, ids), compost = field.CompostAt(i),
                    ageSeconds = progress * variety.Crop.GrowthSeconds, ripe = progress >= 1
                });
            }

            string json = JsonUtility.ToJson(new FarmSnapshot
            {
                version = Version, utcTicks = utc.Ticks, coins = field.Coins, brushes = field.Brushes, clocks = field.Clocks,
                experience = field.Experience, tutorial = field.Tutorial,
                dailyDate = field.Daily.LastDate, dailyStreak = field.Daily.Streak,
                tvHour = field.Television.Hour, tvClockViews = field.Television.ClockViews,
                tvDay = field.Television.Day, tvSeedViews = field.Television.SeedViews,
                seeds = Pack(field.SeedStorage), fruits = Pack(field.FruitStorage),
                battleSeeds = Pack(field.BattleStorage),
                composterLevel = field.Composter.Level, seedCompost = field.Composter.Seeds, fruitCompost = field.Composter.Fruits,
                batches = field.Composter.Bins.Select(bin => new Batch { kind = bin.Kind, fill = bin.Fill,
                    capacity = bin.Capacity, duration = bin.Duration, remaining = bin.Remaining(now) }).ToArray(),
                plants = occupied.ToArray(), profile = field.Profile,
                tournament = field.CurrentTournament?.Capture(ids) ?? default
            });
            return json.Insert(1, Checksum(json));
        }

        // FNV-1a on the exact serialized characters detects accidental damage, not cheating.
        static string Checksum(string json)
        {
            uint hash = 2166136261;
            foreach (char c in json) hash = unchecked((hash ^ c) * 16777619);
            return $"\"checksum\":\"{hash:x8}\",";
        }

        internal static FarmSnapshot Decode(string json)
        {
            var data = JsonUtility.FromJson<FarmSnapshot>(json);
            if (data == null || data.version < 1) throw new InvalidDataException("Invalid farm save.");
            if (data.version > Version) throw new NotSupportedException($"Farm save version {data.version}");
            if (data.version >= 6 || json.StartsWith("{\"checksum\":", StringComparison.Ordinal))
            {
                int length = "\"checksum\":\"00000000\",".Length;
                if (json.Length <= length || !json.StartsWith("{" + Checksum(json.Remove(1, length)), StringComparison.Ordinal))
                    throw new InvalidDataException("Farm checksum mismatch.");
            }
            if (data.utcTicks <= 0 || data.utcTicks > DateTime.MaxValue.Ticks || data.coins < 0 ||
                data.brushes < 0 || data.clocks < 0 || data.experience < 0 ||
                data.seeds == null || data.fruits == null || data.plants == null)
                throw new InvalidDataException("Invalid farm data.");
            if (data.version < 11) data.ExpandBattleBoards();
            return data;
        }

        // Keep row and column together for active battles and other farms' replay snapshots.
        void ExpandBattleBoards()
        {
            const int oldSize = 4;
            static int NewCell(int cell) => cell / oldSize * TournamentRules.BoardSize + cell % oldSize;

            static void MoveBeds(TournamentState.Bed[] beds)
            {
                if (beds == null) return;
                for (int i = 0; i < beds.Length; i++)
                {
                    int cell = beds[i].cell;
                    beds[i].cell = (uint)cell < oldSize * oldSize ? NewCell(cell) : -1;
                }
            }

            static TimerState[] MoveTimers(TimerState[] timers)
            {
                if (timers?.Length != oldSize * oldSize)
                    throw new InvalidDataException("Invalid legacy combat timers.");
                var result = new TimerState[TournamentRules.Cells];
                for (int i = 0; i < timers.Length; i++) result[NewCell(i)] = timers[i];
                return result;
            }

            if (profile?.boards != null)
                foreach (var board in profile.boards) MoveBeds(board.beds);
            if (!tournament.active) return;
            MoveBeds(tournament.player);
            MoveBeds(tournament.enemy);
            if (tournament.phase is BattlePhase.Fighting or BattlePhase.Result)
            {
                tournament.playerCombat.timers = MoveTimers(tournament.playerCombat.timers);
                tournament.enemyCombat.timers = MoveTimers(tournament.enemyCombat.timers);
            }
        }

        public static Field Restore(string json, Func<Field> create, IReadOnlyDictionary<string, CropType> crops,
            double now, DateTime utc, Func<Field, Tournament> createTournament)
        {
            FarmClock.Validate(now, utc);
            var data = Decode(json);

            // Build a separate field. A rejected file must leave no items behind for the backup.
            var field = create();
            if (data.version >= 9)
            {
                field.Daily = new DailyProgress(data.dailyDate, data.dailyStreak);
                field.Television.Restore(data.tvHour, data.tvClockViews, data.tvDay, data.tvSeedViews);
            }
            if (data.version >= 7)
            {
                if ((data.tutorial & ~TutorialProgress.All) != 0 ||
                    data.tutorial != TutorialProgress.None && (data.tutorial & TutorialProgress.Started) == 0)
                    throw new InvalidDataException("Invalid tutorial progress.");
                field.Tutorial = data.tutorial;
            }
            if (data.version >= 5)
            {
                if (data.profile == null || !data.profile.Valid)
                    throw new InvalidDataException("Invalid tournament profile.");
                field.Profile = data.profile;
            }
            field.RestoreProgress(data.coins, data.brushes, data.clocks, data.experience);
            void Unpack(Stack[] stacks, Storage storage)
            {
                foreach (var stack in stacks)
                {
                    if (stack.count < 1 || stack.count > int.MaxValue - storage.Total)
                        throw new InvalidDataException("Invalid storage count.");
                    storage.Add(stack.item.Resolve(crops), stack.count);
                }
                if (storage.Slots.Count != stacks.Length)
                    throw new InvalidDataException("Duplicate storage slot.");
            }
            Unpack(data.seeds, field.SeedStorage);
            Unpack(data.fruits, field.FruitStorage);
            if (data.version >= 3)
            {
                if (data.battleSeeds == null) throw new InvalidDataException("Missing battle storage.");
                Unpack(data.battleSeeds, field.BattleStorage);
            }

            double offline = FarmClock.Offline(data.utcTicks, utc);
            if (data.version >= 4)
                field.Composter.Restore(data.composterLevel, data.seedCompost, data.fruitCompost, data.batches, now, offline);
            foreach (var plant in data.plants)
            {
                if ((uint)plant.plot >= field.Count || !field.IsEmpty(plant.plot) ||
                    !(plant.ageSeconds >= 0) || double.IsInfinity(plant.ageSeconds))
                    throw new InvalidDataException($"Invalid plot {plant.plot}");
                var variety = plant.item.Resolve(crops);
                double age = plant.ageSeconds + offline;
                var compost = data.version >= 4 ? plant.compost : CompostKind.None;
                if (compost != CompostKind.None && (field.Composter.Level == 0 ||
                    compost != CompostKind.Seed && compost != CompostKind.Fruit))
                    throw new InvalidDataException($"Invalid compost on plot {plant.plot}");
                double start = plant.ripe || age >= variety.Crop.GrowthSeconds ? double.NegativeInfinity : now - age;
                field.Place(plant.plot, variety, start, compost);
            }
            if (data.version == 7 && field.TutorialEnabled && !field.HasTutorial(TutorialProgress.IntroComplete) &&
                !data.tournament.active && field.BattleStorage.Total == 0)
            {
                int carrots = field.SeedStorage.Slots.Where(s => s.Variety.Crop.Icon == ProduceIcon.Carrot).Sum(s => s.Count)
                    + Enumerable.Range(0, field.Count).Count(i => field.PlantedAt(i)?.Crop.Icon == ProduceIcon.Carrot);
                if (carrots >= 2)
                {
                    field.CompleteTutorial(TutorialProgress.Guided);
                    field.RestoreProgress(field.Coins, field.Brushes, Math.Max(15, field.Clocks), field.Experience);
                }
            }
            if (data.tournament.active)
            {
                // In v1 a loss could only be present on the current result screen.
                if (data.version == 1)
                {
                    bool lost = data.tournament.phase == BattlePhase.Result && data.tournament.playerCombat.hp == 0;
                    data.tournament.lives = TournamentRules.StartingLives - (lost ? 1 : 0);
                }
                if (data.version < 3 && data.tournament.bag != null)
                {
                    // The old bag reserved seeds directly in the ordinary farm inventory.
                    foreach (var seed in data.tournament.bag)
                    {
                        if (seed.fromFarm == 0) continue;
                        var variety = seed.item.Resolve(crops);
                        var slot = field.SeedStorage.Slots.FirstOrDefault(s => s.Variety.Matches(variety));
                        if (!field.TransferSeeds(slot, seed.fromFarm, true))
                            throw new InvalidDataException("Missing legacy bag seeds.");
                    }
                }
                var tournament = createTournament(field);
                tournament.Restore(data.tournament, crops, data.version);
                field.SetTournament(tournament);
            }
            field.HasChanges = data.version < Version;
            field.GrantLeagueSeeds();
            return field;
        }
    }
}
