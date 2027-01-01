using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;

[assembly: InternalsVisibleTo("Game.Tests.EditMode")]
[assembly: InternalsVisibleTo("Game.Tests.PlayMode")]

namespace Farm
{
    sealed class FarmSave
    {
        readonly string path;
        readonly IFarmStorage storage;
        string previous;
        bool blocked;
        readonly IReadOnlyDictionary<string, CropType> crops;
        readonly Dictionary<CropType, string> ids;
        public bool Recovered { get; private set; }

        internal static string ProfileName(string[] args, bool editor)
        {
            if (editor) return "farm-editor.json";
            int index = Array.IndexOf(args, "-farmProfile");
            if (index >= 0 && index + 1 < args.Length && int.TryParse(args[index + 1], out int slot) &&
                slot >= 2 && slot <= 99) return $"farm-{slot}.json";
            return "farm.json";
        }

        // A local opponent contributes only its immutable formations. Never restore its farm or its battle.
        internal List<TournamentProfile> ReadOpponents()
        {
            var profiles = new List<TournamentProfile>();
            string directory = Path.GetDirectoryName(path);
            string own = Path.GetFileName(path);
            if (own == "farm-editor.json") return profiles;
            for (int slot = 1; slot <= 99; slot++)
            {
                string name = slot == 1 ? "farm.json" : $"farm-{slot}.json";
                if (name == own) continue;
                string file = Path.Combine(directory, name);
                try
                {
                    string json = storage.Read(file);
                    if (json == null) continue;
                    var data = FarmSnapshot.Decode(json);
                    if (data.version >= 5 && data.profile?.Valid == true)
                        profiles.Add(data.profile);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                    ex is ArgumentException || ex is InvalidDataException || ex is NotSupportedException)
                {
                    Debug.LogWarning($"Skipping unreadable opponent profile {slot}: {ex.Message}");
                }
            }
            return profiles;
        }

        public FarmSave(string path, IReadOnlyDictionary<string, CropType> crops, IFarmStorage storage = null)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            this.storage = storage ?? new BrowserFarmStorage(path);
#else
            this.storage = storage ?? new FileFarmStorage();
#endif
            this.path = path;
            this.crops = crops;
            ids = crops.ToDictionary(pair => pair.Value, pair => pair.Key);
        }

        public Field Load(Func<Field> create, Func<Field, Tournament> createTournament, double now, DateTime utc)
        {
            blocked = true;
            Recovered = false;
            previous = null;
            Exception invalid = null;
            foreach (string suffix in new[] { "", ".tmp", ".bak" })
            {
                try
                {
                    string json = storage.Read(path + suffix);
                    if (json == null) continue;
                    var field = FarmSnapshot.Restore(json, create, crops, now, utc, createTournament);
                    previous = json;
                    Recovered = suffix.Length != 0;
                    blocked = false;
                    return field;
                }
                catch (Exception e) when (e is InvalidDataException || e is ArgumentException || e is OverflowException)
                {
                    invalid ??= e;
                }
            }
            if (invalid != null) throw new InvalidDataException("No valid farm snapshot.", invalid);
            blocked = false;
            return null;
        }

        public void Write(Field field, double now, DateTime utc)
        {
            if (blocked) throw new IOException("Farm load failed. Writing is disabled.");
            string json = FarmSnapshot.Capture(field, ids, now, utc);
            storage.Commit(path, json, previous, Recovered);
            previous = json;
            Recovered = false;
            field.HasChanges = false;
            if (field.CurrentTournament != null) field.CurrentTournament.HasChanges = false;
        }
    }
}
