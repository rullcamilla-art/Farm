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
        const int Version = 2;

        [Serializable]
        internal struct Item
        {
            public string crop;
            public string[] mutations;

            public Item(Variety variety, IReadOnlyDictionary<CropType, string> ids)
            {
                crop = ids[variety.Crop];
                mutations = variety.Mutations.ToArray();
            }

            public Variety Resolve(IReadOnlyDictionary<string, CropType> crops)
            {
                if (string.IsNullOrEmpty(crop) || !crops.TryGetValue(crop, out var type))
                    throw new InvalidDataException($"Unknown crop: {crop}");
                if (mutations == null || mutations.Any(id => string.IsNullOrEmpty(id) || type.MutationPool?.Find(id) == null)
                    || mutations.Distinct().Count() != mutations.Length)
                    throw new InvalidDataException($"Invalid mutations for {crop}");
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
        }

        public int version;
        public long utcTicks, coins, experience;
        public int brushes, clocks;
        public Stack[] seeds, fruits;
        public Plant[] plants;
        public TournamentState tournament;

        public static string Capture(Field field, IReadOnlyDictionary<CropType, string> ids, double now, DateTime utc)
        {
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
                    plot = i, item = new Item(variety, ids),
                    ageSeconds = progress * variety.Crop.GrowthSeconds, ripe = progress >= 1
                });
            }

            return JsonUtility.ToJson(new FarmSnapshot
            {
                version = Version, utcTicks = utc.Ticks, coins = field.Coins, brushes = field.Brushes, clocks = field.Clocks,
                experience = field.Experience, seeds = Pack(field.SeedStorage), fruits = Pack(field.FruitStorage),
                plants = occupied.ToArray(), tournament = field.CurrentTournament?.Capture(ids) ?? default
            });
        }

        public static Field Restore(string json, Func<Field> create, IReadOnlyDictionary<string, CropType> crops,
            double now, DateTime utc, Func<Field, Tournament> createTournament)
        {
            var data = JsonUtility.FromJson<FarmSnapshot>(json);
            if (data == null || data.version < 1) throw new InvalidDataException("Invalid farm save.");
            if (data.version > Version) throw new NotSupportedException($"Farm save version {data.version}");
            if (data.utcTicks <= 0 || data.utcTicks > DateTime.MaxValue.Ticks || data.coins < 0 ||
                data.brushes < 0 || data.clocks < 0 || data.experience < 0 ||
                data.seeds == null || data.fruits == null || data.plants == null)
                throw new InvalidDataException("Invalid farm data.");

            // Build a separate field. A rejected file must leave no items behind for the backup.
            var field = create();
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

            double offline = Math.Max(0, (utc.Ticks - data.utcTicks) / (double)TimeSpan.TicksPerSecond);
            foreach (var plant in data.plants)
            {
                if ((uint)plant.plot >= field.Count || !field.IsEmpty(plant.plot) ||
                    !(plant.ageSeconds >= 0) || double.IsInfinity(plant.ageSeconds))
                    throw new InvalidDataException($"Invalid plot {plant.plot}");
                var variety = plant.item.Resolve(crops);
                double age = plant.ageSeconds + offline;
                if (plant.ripe || age >= variety.Crop.GrowthSeconds) field.PlaceRipe(plant.plot, variety);
                else field.Place(plant.plot, variety, now - age);
            }
            if (data.tournament.active)
            {
                // In v1 a loss could only be present on the current result screen.
                if (data.version == 1)
                {
                    bool lost = data.tournament.phase == BattlePhase.Result && data.tournament.playerCombat.hp == 0;
                    data.tournament.lives = TournamentRules.StartingLives - (lost ? 1 : 0);
                }
                var tournament = createTournament(field);
                tournament.Restore(data.tournament, crops);
                field.SetTournament(tournament);
            }
            field.HasChanges = false;
            return field;
        }
    }
}
