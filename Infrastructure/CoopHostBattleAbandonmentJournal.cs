using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;

namespace CoopSpectator.Infrastructure
{
    // Durable rejection survives reloading the PRE-battle service file itself.
    // It never supplies an outcome or claims that a result was applied.
    internal static class CoopHostBattleAbandonmentJournal
    {
        private sealed class Data
        {
            public int Schema = 1;
            public string Campaign;
            public List<string> Instances = new List<string>();
        }
        private static string FilePath(string root, string campaign)
        {
            if (!Guid.TryParseExact(campaign, "N", out _) || !Path.IsPathRooted(root))
                throw new ArgumentException("An absolute control root and exact campaign id are required.");
            return Path.Combine(root, "HostCampaignCheckpoints", campaign, "abandoned.json");
        }
        internal static List<string> Read(string root, string campaign)
        {
            string path = FilePath(root, campaign);
            if (!File.Exists(path)) return new List<string>();
            byte[] bytes;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
            {
                if (stream.Length < 1 || stream.Length > 8192) throw new InvalidDataException("Abandonment journal size bound.");
                bytes = new byte[(int)stream.Length];
                int read = 0;
                while (read < bytes.Length) { int count = stream.Read(bytes, read, bytes.Length - read); if (count == 0) throw new EndOfStreamException(); read += count; }
            }
            var data = JsonConvert.DeserializeObject<Data>(Encoding.UTF8.GetString(bytes));
            if (data == null || data.Schema != 1 || data.Campaign != campaign || data.Instances == null ||
                data.Instances.Count > CoopBattleResultCampaignGuardContract.MaxRememberedResultIds ||
                data.Instances.Any(id => !Guid.TryParseExact(id, "N", out _)) ||
                data.Instances.Distinct(StringComparer.Ordinal).Count() != data.Instances.Count)
                throw new InvalidDataException("Abandonment journal identity is invalid.");
            return data.Instances;
        }
        internal static void Record(string root, CoopHostBattleIdentity identity)
        {
            if (identity == null) throw new ArgumentNullException(nameof(identity));
            var entries = Read(root, identity.CampaignId);
            if (entries.Contains(identity.BattleInstanceId)) return;
            entries.Add(identity.BattleInstanceId);
            entries = entries.Skip(Math.Max(0, entries.Count - CoopBattleResultCampaignGuardContract.MaxRememberedResultIds)).ToList();
            string path = FilePath(root, identity.CampaignId);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(temporary, Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(
                    new Data { Campaign = identity.CampaignId, Instances = entries })));
                if (File.Exists(path)) File.Replace(temporary, path, null); else File.Move(temporary, path);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
}
