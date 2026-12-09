using System;
using System.Linq;
using CoopSpectator.Infrastructure;

internal static class FeedTransportTests
{
    internal static void Run()
    {
        Check(CoopCampaignMapFeedCodec.Normalize("  Peace\r\n was\tsigned  ") == "Peace was signed", "whitespace is folded");
        Check(CoopCampaignMapFeedCodec.Normalize(" \r\n") == null && CoopCampaignMapFeedCodec.Normalize(null) == null, "empty text is dropped");
        string cut = CoopCampaignMapFeedCodec.Normalize(new string('я', 500));
        Check(cut.Length == CoopCampaignMapFeedCodec.MaxTextLength && CoopCampaignMapFeedCodec.Normalize(cut) == cut, "long text is cut once");

        var entry = new CoopCampaignMapFeedEntry { Sequence = 7, Color = 0xFFAA3311, Text = "Замок захоплено" };
        Check(CoopCampaignMapFeedCodec.TryEncodeEntry(entry, out var bytes) &&
              bytes.Length <= CoopCampaignMapFeedCodec.MaximumEntryBytes &&
              CoopCampaignMapFeedCodec.TryDecodeEntry(bytes, 0, bytes.Length, out var decoded) &&
              decoded.Sequence == 7 && decoded.Color == 0xFFAA3311 && decoded.Text == entry.Text, "entry roundtrip");
        Check(CoopCampaignMapFeedCodec.TryEncodeEntry(new CoopCampaignMapFeedEntry { Sequence = 1, Text = cut }, out var largest) &&
              largest.Length <= CoopCampaignMapFeedCodec.MaximumEntryBytes, "largest entry fits the packet buffer");
        Check(!CoopCampaignMapFeedCodec.TryDecodeEntry(bytes, 0, bytes.Length - 1, out _), "truncated entry is rejected");
        Check(!CoopCampaignMapFeedCodec.TryEncodeEntry(new CoopCampaignMapFeedEntry { Sequence = 0, Text = "x" }, out _) &&
              !CoopCampaignMapFeedCodec.TryEncodeEntry(new CoopCampaignMapFeedEntry { Sequence = 1, Text = "a\nb" }, out _), "invalid entries are rejected");

        var buffer = new CoopCampaignMapFeedBuffer();
        buffer.Add("first", 1, 1000);
        buffer.Add("\t", 1, 1000);
        buffer.Add("second", 2, 2000);
        var tail = buffer.Capture(2500);
        Check(tail.Length == 2 && tail[0].Sequence == 1 && tail[1].Sequence == 2 && tail[1].Text == "second", "buffer keeps order and skips empty lines");
        Check(buffer.Capture(1000 + CoopCampaignMapFeedBuffer.WindowMilliseconds + 1).Single().Text == "second", "old lines leave the tail");
        for (int i = 0; i < 20; i++) buffer.Add("burst " + i, 0, 9000);
        var burst = buffer.Capture(9000);
        Check(burst.Length == CoopCampaignMapFeedCodec.MaxEntries && burst.Last().Text == "burst 19", "a burst is bounded to the newest lines");

        Check(CoopCampaignMapFeedCodec.TryEncodeBatch(burst, out var encoded) && !encoded.Contains("\n") &&
              CoopCampaignMapFeedCodec.TryDecodeBatch(encoded, out var restored) &&
              restored.Select(x => x.Sequence + ":" + x.Text).SequenceEqual(burst.Select(x => x.Sequence + ":" + x.Text)), "batch roundtrip");
        Check(CoopCampaignMapFeedCodec.TryEncodeBatch(null, out var none) && none == string.Empty &&
              CoopCampaignMapFeedCodec.TryDecodeBatch(string.Empty, out var empty) && empty.Length == 0, "empty batch");
        Check(!CoopCampaignMapFeedCodec.TryDecodeBatch("not base64!", out _) &&
              !CoopCampaignMapFeedCodec.TryDecodeBatch(encoded.Substring(0, encoded.Length - 4), out _), "damaged batch is rejected");
        Check(!CoopCampaignMapFeedCodec.TryEncodeBatch(new[] { burst[1], burst[0] }, out _), "unordered batch is rejected");

        var cursor = new CoopCampaignMapFeedCursor();
        Check(cursor.TryAdvance("a", tail[0]) && cursor.TryAdvance("a", tail[1]) &&
              !cursor.TryAdvance("a", tail[1]) && !cursor.TryAdvance("a", tail[0]), "each line is admitted once");
        Check(cursor.TryAdvance("b", tail[0]) && !cursor.TryAdvance("", tail[1]), "a new host session starts over");

        var host = Program.CreateHostSnapshot(DateTime.UtcNow);
        host.Feed = tail;
        Check(host.Clone().Feed.Length == 2 && !ReferenceEquals(host.Clone().Feed[0], tail[0]), "snapshot deep clone");
        string[] lines = CoopCampaignMapPrototypeBridgeCodec.Serialize(host);
        Check(CoopCampaignMapPrototypeBridgeCodec.TryParse(lines, out var parsed, out var reason) &&
              parsed.Feed.Length == 2 && parsed.Feed[1].Text == "second", "bridge roundtrip: " + reason);
        // A bridge file from a build without the feed, or with a damaged feed,
        // must still publish the map.
        Check(CoopCampaignMapPrototypeBridgeCodec.TryParse(lines.Where(x => !x.StartsWith("Feed=")).ToArray(), out var legacy, out reason) &&
              legacy.Feed.Length == 0, "missing feed is tolerated: " + reason);
        Check(CoopCampaignMapPrototypeBridgeCodec.TryParse(lines.Select(x => x.StartsWith("Feed=") ? "Feed=???" : x).ToArray(), out var damaged, out reason) &&
              damaged.Feed.Length == 0, "damaged feed is tolerated: " + reason);
    }

    private static void Check(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException("Campaign feed transport: " + label);
    }
}
