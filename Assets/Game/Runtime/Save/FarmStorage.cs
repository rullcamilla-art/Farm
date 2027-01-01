using System;
using System.IO;
using System.Text;

namespace Farm
{
    internal interface IFarmStorage
    {
        // Only a missing entry returns null. A failed read must never start a new profile.
        string Read(string path);
        void Commit(string path, string json, string previous, bool recovered);
    }

    internal sealed class FileFarmStorage : IFarmStorage
    {
        public string Read(string path)
        {
            try { return File.ReadAllText(path, new UTF8Encoding(false, true)); }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }

        static void WriteThrough(string path, string json)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush(true);
        }

        public void Commit(string path, string json, string previous, bool recovered)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp", backup = path + ".bak";
            // A recovered .tmp may be the only readable copy. Preserve it until commit.
            string staging = recovered ? path + ".new" : temp;
            if (!recovered && Read(path) != previous) throw new IOException("Farm changed in another session.");
            WriteThrough(staging, json);
            if (previous != null && !recovered)
            {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                File.Replace(staging, path, backup);
                return;
#else
                File.Delete(backup);
                File.Move(path, backup);
                try { File.Move(staging, path); }
                catch (IOException)
                {
                    if (!File.Exists(path)) File.Move(backup, path);
                    throw;
                }
                return;
#endif
            }
            if (recovered)
            {
                // Never truncate the known-good backup while repairing a bad primary.
                if (!File.Exists(backup)) WriteThrough(backup, previous);
                File.Delete(path);
            }
            File.Move(staging, path);
            if (recovered) File.Delete(temp);
        }
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    internal sealed class BrowserFarmStorage : IFarmStorage
    {
        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern string FarmRead(string key);
        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern int FarmCommit(string key, string json, string previous, int recovered);

        static string Key(string path) => "com.maxim.farm/" + Path.GetFileName(path);
        readonly FileFarmStorage legacy = new();
        readonly string primary;
        bool import;

        public BrowserFarmStorage(string primary) => this.primary = primary;

        public string Read(string path)
        {
            // Only consult the old IDBFS profile if the browser has neither current slot.
            string result = FarmRead(Key(path));
            if (path == primary) import = result == "-" && FarmRead(Key(path) + ".bak") == "-";
            if (import && (path == primary || path == primary + ".tmp" || path == primary + ".bak")) return legacy.Read(path);
            if (result == "-") return null;
            if (string.IsNullOrEmpty(result) || result[0] != '+')
                throw new IOException("Browser storage unavailable.");
            return result.Substring(1);
        }

        public void Commit(string path, string json, string previous, bool recovered)
        {
            if (FarmCommit(Key(path), json, previous, recovered || import && previous != null ? 1 : 0) != 1)
                throw new IOException("Browser storage write failed.");
            import = false;
        }
    }
#endif
}
