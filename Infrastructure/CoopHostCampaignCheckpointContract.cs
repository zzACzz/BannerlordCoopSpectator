using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace CoopSpectator.Infrastructure
{
    // Persisted storage ownership is separate from the current result journal.
    // Missing schema/key fields must not silently become a valid v2 record.
    internal sealed class CoopHostCampaignCheckpointRecord
    {
        public int Schema;
        public string StorageKey, UniqueGameId;
        public string Session, CampaignId, BattleId, BattleInstanceId, RosterSha256;
        public string SaveName, SaveSha256, ManagerType, OriginalSaveSlot;
        public string ApplyingTournamentResultId;
        public bool Completed;
    }

    // Admission rules only. This does not save, load, delete, enumerate saves,
    // change the active save slot, or authorize unloading a live campaign.
    internal static class CoopHostCampaignCheckpointContract
    {
        internal const int Schema = 2;

        internal static string StorageKey(string uniqueGameId)
        {
            if (!IsSupportedWorldIdentity(uniqueGameId))
                throw new ArgumentException("An unambiguous native campaign world identity is required.");
            // The installed Campaign saves a case-sensitive 12-character ID.
            // Hash only the storage owner; never make the result CampaignId
            // deterministic when an older save lacks its consumed-result journal.
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(
                    "CoopSpectator/HostCampaignCheckpoint/v2\0" + uniqueGameId))).Replace("-", "");
        }

        internal static string SaveName(string uniqueGameId) => "coop_host_v2_" + StorageKey(uniqueGameId);

        internal static bool CanReplace(string uniqueGameId, bool saveExists,
            CoopHostCampaignCheckpointRecord recorded, string actualSha256)
        {
            if (!IsSupportedWorldIdentity(uniqueGameId)) return false;
            if (recorded == null) return !saveExists && actualSha256 == null;
            return saveExists && recorded.Completed && MatchesStorage(recorded, uniqueGameId) &&
                HasBattleIdentity(recorded) && IsSha256(recorded.SaveSha256) && recorded.SaveSha256 == actualSha256;
        }

        // An unresolved record whose exclusive lease is free has no live owner:
        // its process ended mid-battle. The battle is lost, not the campaign.
        internal static bool IsAbandoned(string uniqueGameId, CoopHostCampaignCheckpointRecord recorded) =>
            recorded != null && !recorded.Completed && MatchesStorage(recorded, uniqueGameId);

        // Retained authoritative result. The name stays short: storage key and
        // content digest together exceeded the 260-character Windows path limit.
        // The content is verified against its digest on every read instead.
        internal const string ResultFilePattern = "result-*.json";
        internal const string LegacyResultFilePattern = "pending-result-*.json";
        internal static string ResultFileName(string battleInstanceId) => "result-" + battleInstanceId + ".json";

        internal const string InterruptedSavePrefix = "coop_interrupted_";
        internal const int MaxInterruptedSaves = 5;

        // Player-visible copy of the pre-battle state, named by battle start.
        internal static string InterruptedSaveName(DateTime battleStart) =>
            InterruptedSavePrefix + battleStart.ToString("yyyyMMdd_HHmmss", System.Globalization.CultureInfo.InvariantCulture);

        internal static string[] ExpiredInterruptedSaves(IEnumerable<string> saveNames) =>
            (saveNames ?? new string[0]).Where(name => name != null &&
                    name.StartsWith(InterruptedSavePrefix, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(name => name, StringComparer.OrdinalIgnoreCase)
                .Skip(MaxInterruptedSaves).ToArray();

        internal static bool CanResume(CoopHostBattleIdentity expected, CoopHostCampaignCheckpointRecord recorded,
            string actualSha256, string loadedUniqueGameId, string loadedCampaignId,
            string loadedBattleInstanceId, bool loadSuccessful)
        {
            return loadSuccessful && expected != null && recorded != null && !recorded.Completed &&
                recorded.ApplyingTournamentResultId == null &&
                MatchesStorage(recorded, loadedUniqueGameId) && MatchesBattle(recorded, expected) &&
                IsSha256(recorded.SaveSha256) && recorded.SaveSha256 == actualSha256 &&
                loadedCampaignId == expected.CampaignId &&
                loadedBattleInstanceId == expected.BattleInstanceId;
        }

        internal static bool CanAdoptInterrupted(CoopHostCampaignCheckpointRecord request,
            CoopHostCampaignCheckpointRecord recorded, string actualSha256, string nativeWorld,
            string nativeManagerType, string ordinarySlot)
        {
            if (request == null || recorded == null || request.Completed || request.ApplyingTournamentResultId != null ||
                string.IsNullOrWhiteSpace(ordinarySlot) || string.IsNullOrWhiteSpace(nativeManagerType)) return false;
            CoopHostBattleIdentity expected;
            try { expected = new CoopHostBattleIdentity(request.Session, request.CampaignId, request.BattleId,
                request.BattleInstanceId, request.RosterSha256); }
            catch (ArgumentException) { return false; }
            return CanResume(expected, recorded, actualSha256, nativeWorld, request.CampaignId, request.BattleInstanceId, true) &&
                request.Schema == recorded.Schema && request.StorageKey == recorded.StorageKey &&
                request.UniqueGameId == recorded.UniqueGameId && request.SaveName == recorded.SaveName &&
                request.SaveSha256 == recorded.SaveSha256 && request.ManagerType == recorded.ManagerType &&
                request.OriginalSaveSlot == recorded.OriginalSaveSlot && recorded.ManagerType == nativeManagerType &&
                recorded.OriginalSaveSlot == ordinarySlot;
        }

        internal static bool SameProgress(IDictionary<string, string> saved, IDictionary<string, string> current) =>
            saved != null && current != null && saved.Count > 0 && saved.Count == current.Count &&
            saved.All(pair => current.TryGetValue(pair.Key, out string value) && value == pair.Value);

        internal static bool CanBeginTournamentResult(CoopHostBattleIdentity expected,
            CoopHostCampaignCheckpointRecord record, string resultId) =>
            expected != null && record != null && !record.Completed && record.ApplyingTournamentResultId == null &&
            MatchesBattle(record, expected) && expected.BattleId == CoopTournamentOpening.BattleIdFor(expected.BattleInstanceId) &&
            resultId == CoopTournamentOpening.ResultIdFor(expected.BattleInstanceId);

        private static bool MatchesStorage(CoopHostCampaignCheckpointRecord record, string uniqueGameId) =>
            record.Schema == Schema && IsSupportedWorldIdentity(uniqueGameId) &&
            record.UniqueGameId == uniqueGameId && record.StorageKey == StorageKey(uniqueGameId) &&
            record.SaveName == SaveName(uniqueGameId);

        private static bool HasBattleIdentity(CoopHostCampaignCheckpointRecord record)
        {
            try
            {
                new CoopHostBattleIdentity(record.Session, record.CampaignId, record.BattleId,
                    record.BattleInstanceId, record.RosterSha256);
                return true;
            }
            catch (ArgumentException) { return false; }
        }

        private static bool MatchesBattle(CoopHostCampaignCheckpointRecord record, CoopHostBattleIdentity expected) =>
            record.Session == expected.Session && record.CampaignId == expected.CampaignId &&
            record.BattleId == expected.BattleId && record.BattleInstanceId == expected.BattleInstanceId &&
            record.RosterSha256 == expected.RosterSha256;

        private static bool IsSupportedWorldIdentity(string value)
        {
            // Installed MiscHelper.GenerateCampaignId(12) uses exactly this
            // alphabet. In particular, the legacy shared sentinel "oldSave"
            // cannot authorize a stable slot. Do not trim, fold case or fall
            // back to a random/user-entered identity on ambiguous old saves.
            if (value == null || value.Length != 12) return false;
            foreach (char c in value)
                if (!(c >= 'A' && c <= 'Z') && !(c >= 'a' && c <= 'z') && !(c >= '0' && c <= '9')) return false;
            return true;
        }

        private static bool IsSha256(string value)
        {
            if (value == null || value.Length != 64) return false;
            foreach (char c in value)
                if (!(c >= '0' && c <= '9') && !(c >= 'A' && c <= 'F')) return false;
            return true;
        }
    }
}
