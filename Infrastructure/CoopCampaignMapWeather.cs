using System;
using System.Collections.Generic;
using System.IO;

namespace CoopSpectator.Infrastructure
{
    // One War Sails storm that is active on the host's campaign map.
    public struct CoopCampaignMapStorm
    {
        public int Id;
        public float X;
        public float Y;
        public float Radius;
        public int Kind;

        public CoopCampaignMapStorm(int id, float x, float y, float radius, int kind)
        {
            Id = id; X = x; Y = y; Radius = radius; Kind = kind;
        }
    }

    // What the host's campaign map shows as weather. The game keeps a 32x32 grid of
    // weather nodes over the terrain; one cell here is one pixel of its rain mask
    // (index = y * 32 + x), so the guest can hand the same bytes to its own map scene.
    public sealed class CoopCampaignMapWeather
    {
        public const int Dimension = 32;
        public const int CellCount = Dimension * Dimension;
        public const int MaximumStorms = 16;
        public const int MaximumStormKind = 2;
        public const float MaximumTerrainSize = 100000f;

        // Values of the game's MapWeatherModel.WeatherEvent.
        public const int EventClear = 0;
        public const int EventLightRain = 1;
        public const int EventHeavyRain = 2;
        public const int EventSnowy = 3;
        public const int EventBlizzard = 4;
        public const int EventStorm = 5;

        // The game writes only these two non-zero values into the rain mask.
        public const byte MaskWet = 125;
        public const byte MaskHeavy = 200;
        // A storm reaches a camera this far beyond its effect radius (NavalDLCMapWeatherModel).
        public const float StormCameraRadiusFactor = 1.25f;

        public float TerrainWidth { get; set; }
        public float TerrainHeight { get; set; }
        public byte[] Cells { get; set; } = new byte[CellCount];
        public CoopCampaignMapStorm[] Storms { get; set; } = Array.Empty<CoopCampaignMapStorm>();

        // Bits 0-1 wet level, bits 2-3 cloud level, bits 4-6 weather event without storms.
        public static byte Pack(int rainLevel, int cloudLevel, int weatherEvent) =>
            (byte)((rainLevel & 3) | ((cloudLevel & 3) << 2) | ((weatherEvent & 7) << 4));

        public static int RainLevel(byte cell) => cell & 3;
        public static int CloudLevel(byte cell) => (cell >> 2) & 3;
        public static int EventOf(byte cell) => (cell >> 4) & 7;

        public static byte MaskValue(int level) => level == 1 ? MaskWet : level == 2 ? MaskHeavy : (byte)0;
        public static int MaskLevel(byte value) => value == 0 ? 0 : value <= MaskWet ? 1 : 2;

        public static bool IsValidCell(byte cell) =>
            (cell & 0x80) == 0 && RainLevel(cell) <= 2 && CloudLevel(cell) <= 2 && EventOf(cell) <= EventBlizzard;

        public bool IsValid()
        {
            if (!IsSize(TerrainWidth) || !IsSize(TerrainHeight) || Cells == null || Cells.Length != CellCount ||
                Storms == null || Storms.Length > MaximumStorms) return false;
            foreach (byte cell in Cells)
                if (!IsValidCell(cell)) return false;
            for (int i = 0; i < Storms.Length; i++)
            {
                var storm = Storms[i];
                if (storm.Id <= 0 || storm.Kind < 0 || storm.Kind > MaximumStormKind ||
                    !IsCoordinate(storm.X) || !IsCoordinate(storm.Y) ||
                    !(storm.Radius > 0f) || storm.Radius > MaximumTerrainSize) return false;
                for (int j = 0; j < i; j++)
                    if (Storms[j].Id == storm.Id) return false;
            }
            return true;
        }

        // One line for the logs of both ends: what a map draws from this state.
        public string Describe()
        {
            int wet = 0, rain = 0, snow = 0, shadow = 0;
            foreach (byte cell in Cells)
            {
                if (RainLevel(cell) != 0) wet++;
                else if (CloudLevel(cell) != 0) shadow++;
                int weatherEvent = EventOf(cell);
                if (weatherEvent == EventHeavyRain) rain++;
                else if (weatherEvent == EventBlizzard) snow++;
            }
            return "WetCells=" + wet + " CloudShadows=" + shadow + " RainColumns=" + rain +
                " SnowColumns=" + snow + " Storms=" + Storms.Length;
        }

        public CoopCampaignMapWeather Clone() => new CoopCampaignMapWeather
        {
            TerrainWidth = TerrainWidth,
            TerrainHeight = TerrainHeight,
            Cells = Cells == null ? null : (byte[])Cells.Clone(),
            Storms = Storms == null ? null : (CoopCampaignMapStorm[])Storms.Clone()
        };

        // The game's own mapping from a map position to a rain mask pixel.
        public int CellIndex(float x, float y)
        {
            int cellX = Clamp((int)(x / (TerrainWidth / Dimension)));
            int cellY = Clamp((int)(y / (TerrainHeight / Dimension)));
            return cellY * Dimension + cellX;
        }

        // Where the game puts a rain or snow column: the middle of the cell.
        public void CellCentre(int index, out float x, out float y)
        {
            x = (index % Dimension + 0.5f) * (TerrainWidth / Dimension);
            y = (index / Dimension + 0.5f) * (TerrainHeight / Dimension);
        }

        // The weather a camera at this position is in, as the game's weather model answers it:
        // the cell's event, or a storm when the cell is clear and an active storm is near.
        public int EventAt(float x, float y)
        {
            x = Math.Max(0f, Math.Min(TerrainWidth, x));
            y = Math.Max(0f, Math.Min(TerrainHeight, y));
            int weatherEvent = EventOf(Cells[CellIndex(x, y)]);
            if (weatherEvent != EventClear) return weatherEvent;
            foreach (var storm in Storms)
            {
                float dx = storm.X - x, dy = storm.Y - y, reach = storm.Radius * StormCameraRadiusFactor;
                if (dx * dx + dy * dy < reach * reach) return EventStorm;
            }
            return EventClear;
        }

        private static int Clamp(int value) => value < 0 ? 0 : value >= Dimension ? Dimension - 1 : value;
        private static bool IsSize(float value) => value > 1f && value <= MaximumTerrainSize;
        private static bool IsCoordinate(float value) => value >= -MaximumTerrainSize && value <= MaximumTerrainSize;
    }

    // Atomic full-state payload. The cells are run-length coded: weather comes in
    // large patches, so a calm map is a handful of bytes.
    public static class CoopCampaignMapWeatherCodec
    {
        private const int Magic = 0x31574D43; // CMW1
        public const int HeaderBytes = 4 + 4 + 4 + 4 + 1 + 2;
        public const int StormBytes = 4 + 4 + 4 + 4 + 1;
        public const int MaximumBytes = HeaderBytes + 2 * CoopCampaignMapWeather.CellCount +
            StormBytes * CoopCampaignMapWeather.MaximumStorms;
        public const int MaximumEncodedCharacters = ((MaximumBytes + 2) / 3) * 4;

        public static bool TryEncode(int revision, CoopCampaignMapWeather weather, out byte[] payload)
        {
            payload = null;
            if (revision < 0 || weather == null || !weather.IsValid()) return false;
            var runs = new List<byte>();
            int index = 0;
            while (index < CoopCampaignMapWeather.CellCount)
            {
                byte value = weather.Cells[index];
                int length = 1;
                while (length < 255 && index + length < CoopCampaignMapWeather.CellCount &&
                       weather.Cells[index + length] == value) length++;
                runs.Add((byte)length); runs.Add(value);
                index += length;
            }
            using (var stream = new MemoryStream(HeaderBytes + runs.Count + StormBytes * weather.Storms.Length))
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(Magic);
                writer.Write(revision);
                writer.Write(weather.TerrainWidth);
                writer.Write(weather.TerrainHeight);
                writer.Write((byte)weather.Storms.Length);
                writer.Write((ushort)(runs.Count / 2));
                writer.Write(runs.ToArray());
                foreach (var storm in weather.Storms)
                {
                    writer.Write(storm.Id);
                    writer.Write(storm.X); writer.Write(storm.Y); writer.Write(storm.Radius);
                    writer.Write((byte)storm.Kind);
                }
                writer.Flush();
                payload = stream.ToArray();
                return true;
            }
        }

        public static bool TryDecode(byte[] payload, int expectedRevision, out CoopCampaignMapWeather weather)
        {
            weather = null;
            if (expectedRevision < 0 || payload == null || payload.Length < HeaderBytes || payload.Length > MaximumBytes)
                return false;
            using (var stream = new MemoryStream(payload, false))
            using (var reader = new BinaryReader(stream))
            {
                if (reader.ReadInt32() != Magic || reader.ReadInt32() != expectedRevision) return false;
                var result = new CoopCampaignMapWeather
                {
                    TerrainWidth = reader.ReadSingle(),
                    TerrainHeight = reader.ReadSingle()
                };
                int storms = reader.ReadByte();
                int runs = reader.ReadUInt16();
                if (storms > CoopCampaignMapWeather.MaximumStorms ||
                    payload.Length != HeaderBytes + 2 * runs + StormBytes * storms) return false;
                int index = 0;
                for (int run = 0; run < runs; run++)
                {
                    int length = reader.ReadByte();
                    byte value = reader.ReadByte();
                    if (length == 0 || index + length > CoopCampaignMapWeather.CellCount) return false;
                    for (int i = 0; i < length; i++) result.Cells[index++] = value;
                }
                if (index != CoopCampaignMapWeather.CellCount) return false;
                result.Storms = new CoopCampaignMapStorm[storms];
                for (int i = 0; i < storms; i++)
                    result.Storms[i] = new CoopCampaignMapStorm(reader.ReadInt32(), reader.ReadSingle(),
                        reader.ReadSingle(), reader.ReadSingle(), reader.ReadByte());
                // One state has one encoding: a re-encode must give the same bytes.
                if (!TryEncode(expectedRevision, result, out var canonical) || canonical.Length != payload.Length)
                    return false;
                for (int i = 0; i < canonical.Length; i++)
                    if (canonical[i] != payload[i]) return false;
                weather = result;
                return true;
            }
        }

        // The host bridge line. An empty text means the host has no weather to show yet.
        public static bool TryEncodeText(int revision, CoopCampaignMapWeather weather, out string text)
        {
            text = string.Empty;
            if (weather == null) return true;
            if (!TryEncode(revision, weather, out var bytes)) return false;
            text = Convert.ToBase64String(bytes);
            return true;
        }

        public static bool TryDecodeText(string text, int revision, out CoopCampaignMapWeather weather)
        {
            weather = null;
            if (string.IsNullOrEmpty(text)) return true;
            if (text.Length > MaximumEncodedCharacters) return false;
            try
            {
                var bytes = Convert.FromBase64String(text);
                return Convert.ToBase64String(bytes) == text && TryDecode(bytes, revision, out weather);
            }
            catch (FormatException) { return false; }
        }
    }

    // One mission-owned pending state. Reset at every session boundary.
    public sealed class CoopCampaignMapWeatherAssembler
    {
        private CoopCampaignMapCatalogChunkAccumulator _pending;
        private int _latest;
        private int _completed;

        public bool TryAccept(int revision, int logicalBytes, int wireBytes, int count,
            CoopCampaignMapCatalogCompressionKind compression, string hash, int index, byte[] chunk,
            out bool completed, out CoopCampaignMapWeather weather)
        {
            completed = false; weather = null;
            if (revision <= 0 || revision < _latest || revision <= _completed ||
                logicalBytes < CoopCampaignMapWeatherCodec.HeaderBytes ||
                logicalBytes > CoopCampaignMapWeatherCodec.MaximumBytes ||
                wireBytes > CoopCampaignMapWeatherCodec.MaximumBytes ||
                !CoopCampaignMapConversationPayloadCodec.IsValidEnvelope(revision, logicalBytes,
                    wireBytes, count, compression, hash, index, chunk)) return false;
            if (_pending == null || revision > _latest)
            {
                if (!CoopCampaignMapCatalogChunkAccumulator.TryCreate(1, revision, logicalBytes,
                    wireBytes, count, compression, hash, out var next, out _)) return false;
                _pending = next; _latest = revision;
            }
            if (_pending.LogicalByteCount != logicalBytes || _pending.WireByteCount != wireBytes ||
                _pending.ChunkCount != count || _pending.CompressionKind != compression ||
                !string.Equals(_pending.PayloadHash, hash, StringComparison.Ordinal) ||
                !_pending.TryAccept(index, count, chunk, out _)) return false;
            if (!_pending.IsComplete) return true;
            if (!_pending.TryComplete(out var bytes, out _) ||
                !CoopCampaignMapWeatherCodec.TryDecode(bytes, revision, out var decoded))
            { _pending = null; return false; }
            _completed = revision; _pending = null;
            completed = true; weather = decoded;
            return true;
        }

        public void Reset() { _pending = null; _latest = 0; _completed = 0; }
    }
}
