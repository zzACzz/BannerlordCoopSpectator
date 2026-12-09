using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;

namespace CoopSpectator.Infrastructure
{
    // The in-save journal cannot tell a crash before saving from the player loading
    // a save made before the battle: both lack the entry, and the shared result file
    // would be applied to a world where that battle never happened. This record lives
    // outside saves and retires a result once it has been applied successfully.
    internal static class CoopBattleResultAppliedJournal
    {
        private sealed class Data
        {
            public int Schema = 1;
            public string Campaign;
            public List<string> Results = new List<string>();
        }

        private static string FilePath(string root, string campaign)
        {
            if (!Guid.TryParseExact(campaign, "N", out _) || !Path.IsPathRooted(root))
                throw new ArgumentException("An absolute control root and exact campaign id are required.");
            return Path.Combine(root, "HostCampaignCheckpoints", campaign, "applied-results.json");
        }

        internal static bool IsValidKey(string key)
        {
            if (CoopBattleResultCampaignGuardContract.IsValidResultId(key)) return true;
            const string legacy = "legacy:";
            return key != null && key.StartsWith(legacy, StringComparison.Ordinal) &&
                Guid.TryParseExact(key.Substring(legacy.Length), "N", out _);
        }

        internal static List<string> Read(string root, string campaign)
        {
            string path = FilePath(root, campaign);
            if (!File.Exists(path)) return new List<string>();
            byte[] bytes;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
            {
                if (stream.Length < 1 || stream.Length > 32768) throw new InvalidDataException("Applied result journal size bound.");
                bytes = new byte[(int)stream.Length];
                int read = 0;
                while (read < bytes.Length) { int count = stream.Read(bytes, read, bytes.Length - read); if (count == 0) throw new EndOfStreamException(); read += count; }
            }
            var data = JsonConvert.DeserializeObject<Data>(Encoding.UTF8.GetString(bytes));
            if (data == null || data.Schema != 1 || data.Campaign != campaign || data.Results == null ||
                data.Results.Count > CoopBattleResultCampaignGuardContract.MaxRememberedResultIds ||
                data.Results.Any(key => !IsValidKey(key)) ||
                data.Results.Distinct(StringComparer.Ordinal).Count() != data.Results.Count)
                throw new InvalidDataException("Applied result journal identity is invalid.");
            return data.Results;
        }

        internal static void Record(string root, string campaign, string key)
        {
            if (!IsValidKey(key)) throw new ArgumentException("A valid result journal key is required.", nameof(key));
            var entries = Read(root, campaign);
            if (entries.Contains(key)) return;
            entries.Add(key);
            entries = entries.Skip(Math.Max(0, entries.Count - CoopBattleResultCampaignGuardContract.MaxRememberedResultIds)).ToList();
            string path = FilePath(root, campaign);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(temporary, Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(
                    new Data { Campaign = campaign, Results = entries })));
                if (File.Exists(path)) File.Replace(temporary, path, null); else File.Move(temporary, path);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
}
