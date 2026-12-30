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
            if (Path.GetFileName(path) == "farm-editor.json" || !Directory.Exists(directory)) return profiles;
            for (int slot = 1; slot <= 99; slot++)
            {
                string file = Path.Combine(directory, slot == 1 ? "farm.json" : $"farm-{slot}.json");
                if (file == path || !File.Exists(file)) continue;
                try
                {
                    var data = JsonUtility.FromJson<FarmSnapshot>(File.ReadAllText(file));
                    if (data?.version == FarmSnapshot.Version && data.profile?.Valid == true)
                        profiles.Add(data.profile);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
                {
                    Debug.LogWarning($"Skipping unreadable opponent profile {slot}: {ex.Message}");
                }
            }
            return profiles;
        }

        public FarmSave(string path, IReadOnlyDictionary<string, CropType> crops)
        {
            this.path = path;
            this.crops = crops;
            ids = crops.ToDictionary(pair => pair.Value, pair => pair.Key);
        }

        public Field Load(Func<Field> create, Func<Field, Tournament> createTournament, double now, DateTime utc)
        {
            Field Read(string file)
            {
                string json;
                try { json = File.ReadAllText(file); }
                catch (FileNotFoundException) { return null; }
                catch (DirectoryNotFoundException) { return null; }
                return FarmSnapshot.Restore(json, create, crops, now, utc, createTournament);
            }
            try
            {
                var primary = Read(path);
                if (primary != null) return primary;
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is ArgumentException)
            {
                if (!File.Exists(path + ".bak")) throw;
            }
            var backup = Read(path + ".bak");
            Recovered = backup != null;
            return backup;
        }

        public void Write(Field field, double now, DateTime utc)
        {
            string json = FarmSnapshot.Capture(field, ids, now, utc);
            string temp = path + ".tmp";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(temp, json);
            // After recovery keep the known good backup until a new primary is in place.
            if (File.Exists(path)) File.Replace(temp, path, Recovered ? null : path + ".bak");
            else File.Move(temp, path);
            Recovered = false;
            field.HasChanges = false;
            if (field.CurrentTournament != null) field.CurrentTournament.HasChanges = false;
        }
    }
}
