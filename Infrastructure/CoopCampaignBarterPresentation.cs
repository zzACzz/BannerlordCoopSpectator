using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace CoopSpectator.Infrastructure
{
    // Read-only copy of the host's native barter panel bindings.
    public sealed class CoopCampaignBarterPresentation
    {
        public string WindowId;
        public CoopCampaignPresentationValue Root;
        public bool IsValid() => CoopCampaignBarterCodec.TryEncode(this, out _);
        public CoopCampaignBarterPresentation Clone()
        {
            if (!CoopCampaignBarterCodec.TryEncode(this, out var bytes) || !CoopCampaignBarterCodec.TryDecode(bytes, out var copy))
                throw new ArgumentException("Invalid barter presentation.");
            return copy;
        }
        // The native movie binds both offer lists and both party names.
        internal bool HasBarterRoot() => Root?.Kind == CoopCampaignPresentationValueKind.Node && Root.Properties != null &&
            Has("LeftOfferList", CoopCampaignPresentationValueKind.List) && Has("RightOfferList", CoopCampaignPresentationValueKind.List) &&
            Has("LeftNameLbl", CoopCampaignPresentationValueKind.Text) && Has("RightNameLbl", CoopCampaignPresentationValueKind.Text);
        private bool Has(string key, CoopCampaignPresentationValueKind kind) =>
            Root.Properties.TryGetValue(key, out var value) && value?.Kind == kind;
    }

    public static class CoopCampaignBarterCodec
    {
        private const int Magic = 0x43425431; // CBT1, shared prepared-value encoding.
        public const int MaximumBytes = CoopCampaignAftermathCodec.MaximumBytes;
        public const int MinimumBytes = 25;
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        public static bool TryEncode(CoopCampaignBarterPresentation source, out byte[] bytes)
        {
            bytes = null;
            if (source == null || !Guid.TryParseExact(source.WindowId, "N", out var id) || id == Guid.Empty ||
                source.WindowId != id.ToString("N") || !source.HasBarterRoot()) return false;
            try
            {
                using (var stream = new MemoryStream())
                using (var writer = new BinaryWriter(stream, Utf8, true))
                {
                    writer.Write(Magic); writer.Write(id.ToByteArray());
                    int budget = CoopCampaignAftermathCodec.MaximumValues;
                    CoopCampaignAftermathCodec.Write(writer, source.Root, 0, ref budget,
                        new HashSet<CoopCampaignPresentationValue>(), new Dictionary<string, int>(StringComparer.Ordinal));
                    writer.Flush(); if (stream.Length > MaximumBytes) return false;
                    bytes = stream.ToArray(); return true;
                }
            }
            catch (Exception ex) when (ex is ArgumentException || ex is IOException || ex is InvalidDataException || ex is OverflowException) { return false; }
        }
        public static bool TryDecode(byte[] bytes, out CoopCampaignBarterPresentation result)
        {
            result = null;
            if (bytes == null || bytes.Length < MinimumBytes || bytes.Length > MaximumBytes) return false;
            try
            {
                using (var stream = new MemoryStream(bytes, false))
                using (var reader = new BinaryReader(stream, Utf8, true))
                {
                    if (reader.ReadInt32() != Magic) return false;
                    var id = new Guid(reader.ReadBytes(16)); if (id == Guid.Empty) return false;
                    int budget = CoopCampaignAftermathCodec.MaximumValues;
                    var root = CoopCampaignAftermathCodec.Read(reader, 0, ref budget, new List<string>(), new HashSet<string>(StringComparer.Ordinal));
                    var copy = new CoopCampaignBarterPresentation { WindowId = id.ToString("N"), Root = root };
                    if (stream.Position != stream.Length || !copy.HasBarterRoot()) return false;
                    result = copy; return true;
                }
            }
            catch (Exception ex) when (ex is ArgumentException || ex is IOException || ex is InvalidDataException || ex is OverflowException) { return false; }
        }
    }
}
