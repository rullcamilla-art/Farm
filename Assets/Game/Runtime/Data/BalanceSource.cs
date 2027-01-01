using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine.Networking;

namespace Farm
{
    // One immutable set of input lines per validation attempt, including multi-table files.
    public sealed class BalanceSource
    {
        [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
        public static readonly IReadOnlyDictionary<string, string> Markdown = new Dictionary<string, string>
        {
            [BalanceTables.Plants] = "plants.txt",
            [BalanceTables.Rewards] = "rewards.txt",
            [BalanceTables.Levels] = "levels.txt",
            [BalanceTables.Leagues] = "leagues.txt",
            [BalanceTables.Mutations] = "mutations.txt",
            [BalanceTables.Abilities] = "abilities.txt",
            [BalanceTables.ComposterFile] = "composter.txt",
            [BalanceTables.HumusFile] = "humus.txt"
        };

        readonly Dictionary<string, string[]> files = new();
        internal string[] this[string file] => files[file];

        internal void Add(string name, byte[] bytes)
        {
            string text;
            try { text = new UTF8Encoding(false, true).GetString(bytes); }
            catch (DecoderFallbackException e)
            {
                int line = 1;
                for (int i = 0; i < e.Index; i++) if (bytes[i] == 10) line++;
                throw new InvalidDataException($"{name}, строка {line} - требуется UTF-8", e);
            }
            files.Add(name, text.TrimStart('\uFEFF').Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'));
        }

        internal void ReadFile(string directory, string name)
        {
            byte[] bytes;
            try { bytes = File.ReadAllBytes(Path.Combine(directory, name)); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                throw new InvalidDataException($"{name}, строка 1 - ошибка чтения", e);
            }
            Add(name, bytes);
        }

        public static BalanceSource Local(string directory, string streamingAssets, bool tournament = true)
        {
            var source = new BalanceSource();
            foreach (var name in Markdown.Keys) source.ReadFile(directory, name);
            if (streamingAssets != null && tournament) source.ReadFile(streamingAssets, TournamentRules.FileName);
            return source;
        }

        // Android jar URLs and Web URLs are not filesystem paths.
        internal IEnumerator Fetch(string root, Action<string> failed)
        {
            var paths = new Dictionary<string, string>();
            foreach (var pair in Markdown) paths.Add(pair.Key, BalanceTables.Folder + "/" + pair.Value);
            paths.Add(TournamentRules.FileName, TournamentRules.FileName);
            foreach (var pair in paths)
            {
                using var request = UnityWebRequest.Get(root.TrimEnd('/') + "/" + pair.Value);
                request.timeout = 30;
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    failed($"{pair.Key}, строка 1 - {request.error}");
                    yield break;
                }
                try { Add(pair.Key, request.downloadHandler.data ?? Array.Empty<byte>()); }
                catch (InvalidDataException e) { failed(e.Message); yield break; }
            }
        }
    }
}
