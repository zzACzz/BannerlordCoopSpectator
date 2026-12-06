using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;

namespace CoopSpectator.Infrastructure
{
    internal sealed class CoopOpenSeaDuelManifest
    {
        internal const int MaxBytes = 64 * 1024;
        private const int MaxExpandedBytes = 3 * CoopOpenSeaOpening.MaxBytes;
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        public string OpeningId { get; set; }
        public string OpeningJson { get; set; }
        public int[] AttackerObjectIds { get; set; }
        public int[] DefenderObjectIds { get; set; }
        public int HostObjectId { get; set; } = -1;

        internal byte[] Encode()
        {
            byte[] bytes = Utf8.GetBytes(JsonConvert.SerializeObject(this));
            if (bytes.Length <= MaxBytes) return bytes;
            if (bytes.Length > MaxExpandedBytes)
                throw new InvalidDataException("The expanded naval manifest exceeds its bound.");

            bytes = CoopOpenSeaWirePayload.Compress(bytes);
            if (bytes.Length > MaxBytes)
                throw new InvalidDataException("The compressed naval manifest exceeds its transfer bound.");
            return bytes;
        }

        internal static CoopOpenSeaDuelManifest Decode(byte[] bytes)
        {
            try
            {
                bytes = CoopOpenSeaWirePayload.Expand(bytes, MaxBytes, MaxExpandedBytes);
                return bytes == null ? null : JsonConvert.DeserializeObject<CoopOpenSeaDuelManifest>(Utf8.GetString(bytes));
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is DecoderFallbackException || ex is JsonException)
            {
                return null;
            }
        }

        internal bool MatchesFleet(CoopOpenSeaOpening opening)
        {
            if (opening == null || AttackerObjectIds?.Length != opening.Attacker.Length ||
                DefenderObjectIds?.Length != opening.Defender.Length)
                return false;
            var all = AttackerObjectIds.Concat(DefenderObjectIds).ToArray();
            var hostSide = opening.PlayerSide == "Attacker" ? AttackerObjectIds : DefenderObjectIds;
            if (!all.All(id => id >= 0) || all.Distinct().Count() != all.Length ||
                (opening.HasShoreHost ? HostObjectId != -1 : !hostSide.Contains(HostObjectId)) ||
                ShipObjects?.Length != all.Length)
                return false;
            var roots = new HashSet<int>();
            var objects = new HashSet<int>();
            foreach (var map in ShipObjects)
            {
                if (map?.IsValid() != true || !all.Contains(map.RootId) || !roots.Add(map.RootId))
                    return false;
                foreach (int id in map.ObjectIds)
                    if (!objects.Add(id))
                        return false;
            }
            return true;
        }

        internal bool TryBind(CoopOpenSeaSceneBinding binding, string scene, string profile,
            out CoopOpenSeaOpening opening)
        {
            opening = null;
            if (binding == null || OpeningId != binding.OpeningId ||
                string.IsNullOrEmpty(OpeningJson) || Utf8.GetByteCount(OpeningJson) > CoopOpenSeaOpening.MaxBytes)
                return false;

            byte[] openingBytes = Utf8.GetBytes(OpeningJson);
            if (CoopCampaignMissionChannel.Digest(openingBytes) != binding.Digest)
                return false;

            try
            {
                var decoded = JsonConvert.DeserializeObject<CoopOpenSeaOpening>(OpeningJson);
                if (!binding.MatchesOpening(decoded, binding.Digest) || decoded.OpeningId != OpeningId ||
                    decoded.Scene != scene || decoded.ContentProfileId != profile || !MatchesFleet(decoded))
                    return false;
                opening = decoded;
                return true;
            }
            catch (JsonException)
            {
                return false;
            }
        }
        public CoopOpenSeaShipObjectMap[] ShipObjects { get; set; }

        internal CoopOpenSeaShipObjectMap GetShipObjects(int rootId)
        {
            foreach (var map in ShipObjects)
                if (map.RootId == rootId)
                    return map;
            throw new InvalidOperationException("The naval manifest has no object map for this ship.");
        }

    }

    internal sealed class CoopOpenSeaShipObjectMap
    {
        internal const int MaxObjects = 2048;
        public int RootId { get; set; }
        public string LayoutSha256 { get; set; }
        public int[] ObjectIds { get; set; }

        internal bool IsValid()
        {
            if (RootId < 0 || ObjectIds == null || ObjectIds.Length == 0 ||
                ObjectIds.Length > MaxObjects || ObjectIds[0] != RootId || LayoutSha256?.Length != 64)
                return false;
            foreach (char c in LayoutSha256)
                if (!(c >= '0' && c <= '9') && !(c >= 'a' && c <= 'f') && !(c >= 'A' && c <= 'F'))
                    return false;
            var ids = new HashSet<int>();
            foreach (int id in ObjectIds)
                if (id < 0 || !ids.Add(id))
                    return false;
            return true;
        }
    }
}
