using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace CoopSpectator.Infrastructure
{
    // Presentation only: what the campaign map itself uses to build the ship of a
    // party at sea (NavalMobilePartyVisual.AddShipVisual) or its raft. No hull
    // statistics, crew, cargo or campaign object identifiers cross here.
    public sealed class CoopCampaignMapShip
    {
        public const string RaftPrefab = "raft";
        public const int MaxPieces = 24;
        public const int MaxIdentifierCharacters = 64;
        public const float MinimumScale = 0.01f;
        public const float MaximumScale = 100f;

        // Scene prefab of the flagship (MissionShipObject.Prefab), or RaftPrefab.
        public string Prefab { get; set; } = string.Empty;
        // ShipHull.MapVisualScale; 1 for a raft.
        public float Scale { get; set; } = 1f;
        public int Seed { get; set; }
        public string SailPattern { get; set; } = string.Empty;
        public uint SailColor1 { get; set; } = uint.MaxValue;
        public uint SailColor2 { get; set; } = uint.MaxValue;
        public string BannerCode { get; set; } = string.Empty;
        // Each item is { slot tag, piece id } (ShipVisualSlotInfo).
        public List<string[]> Pieces { get; set; } = new List<string[]>();

        public bool IsRaft => Prefab == RaftPrefab;

        public CoopCampaignMapShip Clone()
        {
            var copy = (CoopCampaignMapShip)MemberwiseClone();
            copy.Pieces = new List<string[]>();
            if (Pieces != null)
                foreach (string[] piece in Pieces) copy.Pieces.Add((string[])piece?.Clone());
            return copy;
        }

        public static bool IsValid(CoopCampaignMapShip value)
        {
            if (value == null || !IsIdentifier(value.Prefab, false) || !IsIdentifier(value.SailPattern, true) ||
                float.IsNaN(value.Scale) || value.Scale < MinimumScale || value.Scale > MaximumScale ||
                !IsBannerCode(value.BannerCode) || value.Pieces == null || value.Pieces.Count > MaxPieces)
                return false;
            foreach (string[] piece in value.Pieces)
                if (piece == null || piece.Length != 2 || !IsIdentifier(piece[0], false) ||
                    !IsIdentifier(piece[1], false)) return false;
            return !value.IsRaft || (value.Pieces.Count == 0 && value.SailPattern.Length == 0 &&
                value.BannerCode.Length == 0);
        }

        // Names of prefabs, tags and patterns only: never a path or a file name.
        public static bool IsIdentifier(string text, bool allowEmpty)
        {
            if (text == null || text.Length > MaxIdentifierCharacters) return false;
            if (text.Length == 0) return allowEmpty;
            foreach (char c in text)
                if (!(c >= 'a' && c <= 'z') && !(c >= 'A' && c <= 'Z') && !(c >= '0' && c <= '9') && c != '_')
                    return false;
            return true;
        }

        private static bool IsBannerCode(string code)
        {
            if (code == null || code.Length > CoopCampaignMapPrototypeContract.MaxBannerCodeCharacters) return false;
            foreach (char c in code)
                if (!(c >= '0' && c <= '9') && c != '.' && c != '-') return false;
            return true;
        }
    }

    // Inner presentation only. Caller must bind it to a disclosed catalog entity.
    public static class CoopCampaignMapShipCodec
    {
        private const int Magic = 0x43534831; // CSH1
        // Magic, scale, seed, two colours, piece count, three text lengths.
        private const int FixedBytes = 5 * 4 + 1 + 3 * 4;
        public const int MaximumBytes = FixedBytes + 2 * CoopCampaignMapShip.MaxIdentifierCharacters +
            CoopCampaignMapPrototypeContract.MaxBannerCodeCharacters +
            CoopCampaignMapShip.MaxPieces * (8 + 2 * CoopCampaignMapShip.MaxIdentifierCharacters);
        public const int MaximumEncodedCharacters = ((MaximumBytes + 2) / 3) * 4;
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);

        public static bool TryEncodeText(CoopCampaignMapShip value, out string encoded)
        {
            encoded = null;
            if (!TryEncode(value, out byte[] bytes)) return false;
            encoded = Convert.ToBase64String(bytes);
            return true;
        }

        public static bool TryDecodeText(string encoded, out CoopCampaignMapShip value)
        {
            value = null;
            if (string.IsNullOrEmpty(encoded) || encoded.Length > MaximumEncodedCharacters) return false;
            try
            {
                byte[] bytes = Convert.FromBase64String(encoded);
                return Convert.ToBase64String(bytes) == encoded && TryDecode(bytes, out value);
            }
            catch (FormatException) { return false; }
        }

        public static bool TryEncode(CoopCampaignMapShip value, out byte[] bytes)
        {
            bytes = null;
            if (!CoopCampaignMapShip.IsValid(value)) return false;
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, Utf8, true))
            {
                writer.Write(Magic);
                writer.Write(value.Scale);
                writer.Write(value.Seed);
                writer.Write(value.SailColor1);
                writer.Write(value.SailColor2);
                writer.Write((byte)value.Pieces.Count);
                WriteText(writer, value.Prefab);
                WriteText(writer, value.SailPattern);
                WriteText(writer, value.BannerCode);
                foreach (string[] piece in value.Pieces)
                {
                    WriteText(writer, piece[0]);
                    WriteText(writer, piece[1]);
                }
                writer.Flush();
                bytes = stream.ToArray();
                return bytes.Length <= MaximumBytes;
            }
        }

        public static bool TryDecode(byte[] bytes, out CoopCampaignMapShip value)
        {
            value = null;
            if (bytes == null || bytes.Length < FixedBytes || bytes.Length > MaximumBytes) return false;
            try
            {
                using (var stream = new MemoryStream(bytes, false))
                using (var reader = new BinaryReader(stream, Utf8, true))
                {
                    if (reader.ReadInt32() != Magic) return false;
                    var result = new CoopCampaignMapShip
                    {
                        Scale = reader.ReadSingle(), Seed = reader.ReadInt32(),
                        SailColor1 = reader.ReadUInt32(), SailColor2 = reader.ReadUInt32()
                    };
                    int pieces = reader.ReadByte();
                    if (pieces > CoopCampaignMapShip.MaxPieces) return false;
                    result.Prefab = ReadText(reader, CoopCampaignMapShip.MaxIdentifierCharacters);
                    result.SailPattern = ReadText(reader, CoopCampaignMapShip.MaxIdentifierCharacters);
                    result.BannerCode = ReadText(reader, CoopCampaignMapPrototypeContract.MaxBannerCodeCharacters);
                    for (int i = 0; i < pieces; i++)
                        result.Pieces.Add(new[]
                        {
                            ReadText(reader, CoopCampaignMapShip.MaxIdentifierCharacters),
                            ReadText(reader, CoopCampaignMapShip.MaxIdentifierCharacters)
                        });
                    if (stream.Position != stream.Length || !CoopCampaignMapShip.IsValid(result)) return false;
                    value = result;
                    return true;
                }
            }
            catch (ArgumentException) { return false; }
            catch (IOException) { return false; }
        }

        private static void WriteText(BinaryWriter writer, string text)
        {
            byte[] raw = Utf8.GetBytes(text);
            writer.Write(raw.Length);
            writer.Write(raw);
        }

        private static string ReadText(BinaryReader reader, int maximum)
        {
            int length = reader.ReadInt32();
            if (length < 0 || length > maximum) throw new InvalidDataException("Ship text length.");
            byte[] raw = reader.ReadBytes(length);
            if (raw.Length != length) throw new EndOfStreamException();
            return Utf8.GetString(raw);
        }
    }

    // One presentation text per catalog entity; its meaning follows the figure kind:
    // a siege tent, a ship or raft, or nothing.
    public static class CoopCampaignMapPartyPresentation
    {
        public const int MaximumEncodedCharacters = CoopCampaignMapShipCodec.MaximumEncodedCharacters;

        public static bool IsShipKind(CoopCampaignMapPrototypePartyVisualKind kind) =>
            kind == CoopCampaignMapPrototypePartyVisualKind.Ship ||
            kind == CoopCampaignMapPrototypePartyVisualKind.Raft;

        public static bool IsValidForEntity(string encoded, CoopCampaignMapPrototypeEntityKind kind,
            CoopCampaignMapPrototypePartyVisualKind visualKind, bool hasActors)
        {
            if (!IsShipKind(visualKind))
                return CoopCampaignMapSiegeTentCodec.IsValidForEntity(encoded, kind, visualKind, hasActors);
            return kind != CoopCampaignMapPrototypeEntityKind.Settlement && !hasActors &&
                CoopCampaignMapShipCodec.TryDecodeText(encoded, out CoopCampaignMapShip ship) &&
                ship.IsRaft == (visualKind == CoopCampaignMapPrototypePartyVisualKind.Raft);
        }
    }
}
