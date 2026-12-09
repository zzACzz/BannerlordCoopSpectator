using System;
using System.Collections.Generic;
using System.Text;

namespace CoopSpectator.Infrastructure
{
    // One line of the host's left-side campaign message list.
    public sealed class CoopCampaignMapFeedEntry
    {
        public int Sequence { get; set; }
        public uint Color { get; set; }
        public string Text { get; set; } = string.Empty;

        public CoopCampaignMapFeedEntry Clone() =>
            new CoopCampaignMapFeedEntry { Sequence = Sequence, Color = Color, Text = Text };
    }

    public static class CoopCampaignMapFeedCodec
    {
        public const int MaxEntries = 6;
        public const int MaxTextLength = 200;
        public const int MaxTextBytes = 3 * MaxTextLength;
        public const int MaximumEntryBytes = 10 + MaxTextBytes;
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);

        // Null when nothing displayable remains.
        public static string Normalize(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var builder = new StringBuilder(Math.Min(text.Length, MaxTextLength));
            bool space = false;
            foreach (char value in text)
            {
                if (char.IsControl(value) || char.IsWhiteSpace(value)) { space = builder.Length > 0; continue; }
                if (char.IsSurrogate(value)) continue;
                if (space) { if (builder.Length >= MaxTextLength - 1) break; builder.Append(' '); space = false; }
                if (builder.Length >= MaxTextLength) break;
                builder.Append(value);
            }
            return builder.Length == 0 ? null : builder.ToString();
        }

        public static bool IsValid(CoopCampaignMapFeedEntry entry) =>
            entry != null && entry.Sequence > 0 && entry.Text != null &&
            entry.Text.Length <= MaxTextLength && Normalize(entry.Text) == entry.Text;

        public static bool TryEncodeEntry(CoopCampaignMapFeedEntry entry, out byte[] bytes)
        {
            bytes = null;
            if (!IsValid(entry)) return false;
            byte[] text = Utf8.GetBytes(entry.Text);
            if (text.Length == 0 || text.Length > MaxTextBytes) return false;
            bytes = new byte[10 + text.Length];
            WriteInt(bytes, 0, entry.Sequence);
            WriteInt(bytes, 4, unchecked((int)entry.Color));
            bytes[8] = (byte)(text.Length >> 8);
            bytes[9] = (byte)text.Length;
            Buffer.BlockCopy(text, 0, bytes, 10, text.Length);
            return true;
        }

        public static bool TryDecodeEntry(byte[] bytes, int offset, int length, out CoopCampaignMapFeedEntry entry)
        {
            entry = null;
            if (bytes == null || offset < 0 || length < 11 || length > MaximumEntryBytes ||
                offset > bytes.Length - length) return false;
            int textLength = (bytes[offset + 8] << 8) | bytes[offset + 9];
            if (textLength != length - 10) return false;
            string text;
            try { text = Utf8.GetString(bytes, offset + 10, textLength); }
            catch (ArgumentException) { return false; }
            var candidate = new CoopCampaignMapFeedEntry {
                Sequence = ReadInt(bytes, offset), Color = unchecked((uint)ReadInt(bytes, offset + 4)), Text = text };
            if (!IsValid(candidate)) return false;
            entry = candidate;
            return true;
        }

        // Single-line text for the host bridge file; empty for no entries.
        public static bool TryEncodeBatch(IList<CoopCampaignMapFeedEntry> entries, out string encoded)
        {
            encoded = string.Empty;
            if (entries == null || entries.Count == 0) return true;
            if (entries.Count > MaxEntries) return false;
            var parts = new List<byte[]>(entries.Count);
            int total = 1, previous = 0;
            foreach (var entry in entries)
            {
                if (entry == null || entry.Sequence <= previous || !TryEncodeEntry(entry, out var part)) return false;
                previous = entry.Sequence;
                parts.Add(part);
                total += 2 + part.Length;
            }
            var bytes = new byte[total];
            bytes[0] = (byte)parts.Count;
            int offset = 1;
            foreach (var part in parts)
            {
                bytes[offset] = (byte)(part.Length >> 8);
                bytes[offset + 1] = (byte)part.Length;
                Buffer.BlockCopy(part, 0, bytes, offset + 2, part.Length);
                offset += 2 + part.Length;
            }
            encoded = Convert.ToBase64String(bytes);
            return true;
        }

        public static bool TryDecodeBatch(string encoded, out CoopCampaignMapFeedEntry[] entries)
        {
            entries = Array.Empty<CoopCampaignMapFeedEntry>();
            if (string.IsNullOrEmpty(encoded)) return true;
            if (encoded.Length > 4 * (1 + MaxEntries * (2 + MaximumEntryBytes))) return false;
            byte[] bytes;
            try { bytes = Convert.FromBase64String(encoded); }
            catch (FormatException) { return false; }
            if (bytes.Length < 1 || bytes[0] == 0 || bytes[0] > MaxEntries) return false;
            var result = new CoopCampaignMapFeedEntry[bytes[0]];
            int offset = 1, previous = 0;
            for (int i = 0; i < result.Length; i++)
            {
                if (offset > bytes.Length - 2) return false;
                int length = (bytes[offset] << 8) | bytes[offset + 1];
                offset += 2;
                if (!TryDecodeEntry(bytes, offset, length, out result[i]) || result[i].Sequence <= previous) return false;
                previous = result[i].Sequence;
                offset += length;
            }
            if (offset != bytes.Length) return false;
            entries = result;
            return true;
        }

        public static CoopCampaignMapFeedEntry[] Clone(CoopCampaignMapFeedEntry[] entries)
        {
            if (entries == null || entries.Length == 0) return Array.Empty<CoopCampaignMapFeedEntry>();
            var result = new CoopCampaignMapFeedEntry[entries.Length];
            for (int i = 0; i < entries.Length; i++) result[i] = entries[i]?.Clone();
            return result;
        }

        private static void WriteInt(byte[] bytes, int offset, int value)
        {
            bytes[offset] = (byte)(value >> 24); bytes[offset + 1] = (byte)(value >> 16);
            bytes[offset + 2] = (byte)(value >> 8); bytes[offset + 3] = (byte)value;
        }

        private static int ReadInt(byte[] bytes, int offset) =>
            (bytes[offset] << 24) | (bytes[offset + 1] << 16) | (bytes[offset + 2] << 8) | bytes[offset + 3];
    }

    // Host side. A message stays in the published tail for a short window so
    // that a skipped bridge read does not lose it; receivers drop repeats by
    // sequence. Thread-safe: the game may raise messages off the main thread.
    public sealed class CoopCampaignMapFeedBuffer
    {
        public const int WindowMilliseconds = 4000;
        private readonly object _gate = new object();
        private readonly List<KeyValuePair<long, CoopCampaignMapFeedEntry>> _entries =
            new List<KeyValuePair<long, CoopCampaignMapFeedEntry>>();
        private int _sequence;

        public void Add(string text, uint color, long nowMilliseconds)
        {
            string normalized = CoopCampaignMapFeedCodec.Normalize(text);
            if (normalized == null) return;
            lock (_gate)
            {
                if (_sequence == int.MaxValue) return;
                _entries.Add(new KeyValuePair<long, CoopCampaignMapFeedEntry>(nowMilliseconds,
                    new CoopCampaignMapFeedEntry { Sequence = ++_sequence, Color = color, Text = normalized }));
                // A burst keeps only what one publication can carry.
                if (_entries.Count > CoopCampaignMapFeedCodec.MaxEntries)
                    _entries.RemoveRange(0, _entries.Count - CoopCampaignMapFeedCodec.MaxEntries);
            }
        }

        public CoopCampaignMapFeedEntry[] Capture(long nowMilliseconds)
        {
            lock (_gate)
            {
                _entries.RemoveAll(pair => nowMilliseconds - pair.Key > WindowMilliseconds || nowMilliseconds < pair.Key);
                var result = new CoopCampaignMapFeedEntry[_entries.Count];
                for (int i = 0; i < result.Length; i++) result[i] = _entries[i].Value.Clone();
                return result;
            }
        }
    }

    // Receiver side (server relay and guest): admits each sequence once per
    // host session.
    public sealed class CoopCampaignMapFeedCursor
    {
        private string _session;
        private int _last;

        public bool TryAdvance(string session, CoopCampaignMapFeedEntry entry)
        {
            if (string.IsNullOrEmpty(session) || !CoopCampaignMapFeedCodec.IsValid(entry)) return false;
            if (!string.Equals(session, _session, StringComparison.Ordinal)) { _session = session; _last = 0; }
            if (entry.Sequence <= _last) return false;
            _last = entry.Sequence;
            return true;
        }
    }
}
