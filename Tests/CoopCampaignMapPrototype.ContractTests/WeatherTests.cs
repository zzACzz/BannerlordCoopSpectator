using System;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using CoopSpectator.Infrastructure;

// Rain, snow and storms of the host's campaign map on their way to a guest.
internal static class WeatherTests
{
    public static void Run()
    {
        void Check(bool value, string name) { if (!value) throw new Exception("Map weather: " + name); }
        string root = Environment.GetEnvironmentVariable("COOPSPECTATOR_REPOSITORY_ROOT");

        // A calm map.
        var calm = new CoopCampaignMapWeather { TerrainWidth = 1024f, TerrainHeight = 1600f };
        bool calmEncoded = CoopCampaignMapWeatherCodec.TryEncode(3, calm, out var calmBytes);
        Check(calm.IsValid() && calmEncoded &&
            calmBytes.Length == CoopCampaignMapWeatherCodec.HeaderBytes + 2 * 5, "a calm map is five runs");
        Check(CoopCampaignMapWeatherCodec.TryDecode(calmBytes, 3, out var calmBack) &&
            calmBack.Cells.All(cell => cell == 0) && calmBack.Storms.Length == 0 &&
            calmBack.TerrainWidth == 1024f && calmBack.TerrainHeight == 1600f, "calm round trip");
        Check(!CoopCampaignMapWeatherCodec.TryDecode(calmBytes, 4, out _), "revision binding");

        // Cell packing and the game's two mask values.
        byte rainy = CoopCampaignMapWeather.Pack(1, 1, CoopCampaignMapWeather.EventHeavyRain);
        byte blizzard = CoopCampaignMapWeather.Pack(1, 2, CoopCampaignMapWeather.EventBlizzard);
        byte shadow = CoopCampaignMapWeather.Pack(0, 2, CoopCampaignMapWeather.EventClear);
        Check(CoopCampaignMapWeather.RainLevel(rainy) == 1 && CoopCampaignMapWeather.CloudLevel(blizzard) == 2 &&
            CoopCampaignMapWeather.EventOf(blizzard) == CoopCampaignMapWeather.EventBlizzard &&
            CoopCampaignMapWeather.IsValidCell(rainy) && CoopCampaignMapWeather.IsValidCell(shadow), "cell packing");
        Check(CoopCampaignMapWeather.MaskValue(0) == 0 && CoopCampaignMapWeather.MaskValue(1) == 125 &&
            CoopCampaignMapWeather.MaskValue(2) == 200 && CoopCampaignMapWeather.MaskLevel(0) == 0 &&
            CoopCampaignMapWeather.MaskLevel(125) == 1 && CoopCampaignMapWeather.MaskLevel(200) == 2, "mask values of the game");
        Check(!CoopCampaignMapWeather.IsValidCell(0x80) && !CoopCampaignMapWeather.IsValidCell(3) &&
            !CoopCampaignMapWeather.IsValidCell(3 << 2) &&
            !CoopCampaignMapWeather.IsValidCell(CoopCampaignMapWeather.Pack(0, 0, CoopCampaignMapWeather.EventStorm)),
            "out-of-range cells are refused; a storm is never a cell event");

        // Position mapping is the game's: pixel = y * 32 + x, columns stand in the cell middle.
        var weather = calm.Clone();
        Check(weather.CellIndex(0f, 0f) == 0 && weather.CellIndex(33f, 0f) == 1 && weather.CellIndex(0f, 51f) == 32 &&
            weather.CellIndex(-5f, 99999f) == 31 * 32 && weather.CellIndex(1024f, 1600f) == 1023, "position to mask pixel");
        weather.CellCentre(33, out float centreX, out float centreY);
        Check(centreX == 48f && centreY == 75f, "column in the middle of its cell");

        weather.Cells[weather.CellIndex(100f, 100f)] = rainy;
        weather.Cells[weather.CellIndex(500f, 900f)] = blizzard;
        weather.Cells[weather.CellIndex(700f, 100f)] = shadow;
        weather.Storms = new[]
        {
            new CoopCampaignMapStorm(7, 900f, 1400f, 40f, 2),
            new CoopCampaignMapStorm(9, 100f, 100f, 40f, 0)
        };
        Check(weather.IsValid(), "mixed weather fixture");
        Check(weather.EventAt(100f, 100f) == CoopCampaignMapWeather.EventHeavyRain, "rain cell wins over a storm above it");
        Check(weather.EventAt(500f, 900f) == CoopCampaignMapWeather.EventBlizzard, "blizzard cell");
        Check(weather.EventAt(700f, 100f) == CoopCampaignMapWeather.EventClear, "a cloud shadow is not weather");
        Check(weather.EventAt(900f + 49f, 1400f) == CoopCampaignMapWeather.EventStorm &&
            weather.EventAt(900f + 51f, 1400f) == CoopCampaignMapWeather.EventClear, "a storm reaches 1.25 of its radius");
        Check(weather.EventAt(5000f, 5000f) == CoopCampaignMapWeather.EventClear, "a camera beyond the terrain is clamped");

        bool encoded = CoopCampaignMapWeatherCodec.TryEncode(11, weather, out var bytes);
        Check(encoded && bytes.Length < 80, "mixed weather stays small");
        bool decoded = CoopCampaignMapWeatherCodec.TryDecode(bytes, 11, out var back);
        Check(decoded, "mixed round trip");
        Check(back.Cells.SequenceEqual(weather.Cells) && back.Storms.Length == 2 && back.Storms[0].Id == 7 &&
            back.Storms[0].X == 900f && back.Storms[0].Y == 1400f && back.Storms[0].Radius == 40f &&
            back.Storms[0].Kind == 2 && back.Storms[1].Id == 9, "mixed round trip content");
        var copy = weather.Clone();
        copy.Cells[0] = rainy; copy.Storms[0].X = 1f;
        Check(weather.Cells[0] == 0 && weather.Storms[0].X == 900f, "deep clone");

        // The noisiest possible map still fits the bound.
        var noisy = calm.Clone();
        for (int i = 0; i < noisy.Cells.Length; i++) noisy.Cells[i] = i % 2 == 0 ? rainy : blizzard;
        noisy.Storms = Enumerable.Range(1, CoopCampaignMapWeather.MaximumStorms)
            .Select(id => new CoopCampaignMapStorm(id, id, id, 10f, id % 3)).ToArray();
        Check(CoopCampaignMapWeatherCodec.TryEncode(1, noisy, out var noisyBytes) &&
            noisyBytes.Length == CoopCampaignMapWeatherCodec.MaximumBytes &&
            CoopCampaignMapWeatherCodec.TryDecode(noisyBytes, 1, out var noisyBack) &&
            noisyBack.Cells.SequenceEqual(noisy.Cells) && noisyBack.Storms.Length == 16, "worst case is exactly the bound");

        // Refusals.
        foreach (var broken in new Func<CoopCampaignMapWeather>[]
        {
            () => { var w = weather.Clone(); w.Cells[5] = 0x80; return w; },
            () => { var w = weather.Clone(); w.Cells = new byte[10]; return w; },
            () => { var w = weather.Clone(); w.TerrainWidth = float.NaN; return w; },
            () => { var w = weather.Clone(); w.TerrainHeight = 0f; return w; },
            () => { var w = weather.Clone(); w.Storms[1].Id = 7; return w; },
            () => { var w = weather.Clone(); w.Storms[0].Id = 0; return w; },
            () => { var w = weather.Clone(); w.Storms[0].Kind = 3; return w; },
            () => { var w = weather.Clone(); w.Storms[0].Radius = 0f; return w; },
            () => { var w = weather.Clone(); w.Storms[0].X = float.PositiveInfinity; return w; },
            () => { var w = weather.Clone(); w.Storms = new CoopCampaignMapStorm[17]; return w; },
            () => { var w = weather.Clone(); w.Storms = null; return w; }
        })
        {
            var candidate = broken();
            Check(!candidate.IsValid() && !CoopCampaignMapWeatherCodec.TryEncode(1, candidate, out _), "invalid weather is refused");
        }
        Check(!CoopCampaignMapWeatherCodec.TryEncode(-1, weather, out _) &&
            !CoopCampaignMapWeatherCodec.TryEncode(1, null, out _), "encode guards");
        Check(!CoopCampaignMapWeatherCodec.TryDecode(null, 11, out _) &&
            !CoopCampaignMapWeatherCodec.TryDecode(bytes.Take(bytes.Length - 1).ToArray(), 11, out _) &&
            !CoopCampaignMapWeatherCodec.TryDecode(bytes.Concat(new byte[] { 0 }).ToArray(), 11, out _), "cut or padded payload");
        var wrongMagic = (byte[])bytes.Clone(); wrongMagic[0] ^= 1;
        Check(!CoopCampaignMapWeatherCodec.TryDecode(wrongMagic, 11, out _), "magic");
        // The same calm map written as six runs instead of five is not the one encoding.
        var split = new MemoryStream();
        split.Write(calmBytes, 0, CoopCampaignMapWeatherCodec.HeaderBytes - 2);
        split.Write(BitConverter.GetBytes((ushort)6), 0, 2);
        foreach (int length in new[] { 255, 255, 255, 255, 2, 2 }) { split.WriteByte((byte)length); split.WriteByte(0); }
        Check(!CoopCampaignMapWeatherCodec.TryDecode(split.ToArray(), 3, out _), "non-canonical runs are refused");
        var shortRuns = (byte[])calmBytes.Clone();
        shortRuns[CoopCampaignMapWeatherCodec.HeaderBytes] = 254;
        Check(!CoopCampaignMapWeatherCodec.TryDecode(shortRuns, 3, out _), "runs must cover the grid exactly");

        // Host bridge: the weather line is optional and never rejects the frame.
        Check(CoopCampaignMapWeatherCodec.TryEncodeText(1, null, out string none) && none == string.Empty &&
            CoopCampaignMapWeatherCodec.TryDecodeText(string.Empty, 1, out var nothing) && nothing == null, "no weather is an empty line");
        Check(CoopCampaignMapWeatherCodec.TryEncodeText(1, noisy, out string longest) &&
            longest.Length == CoopCampaignMapWeatherCodec.MaximumEncodedCharacters, "text bound");
        var host = Program.CreateHostSnapshot(DateTime.UtcNow);
        host.Weather = weather.Clone();
        Check(CoopCampaignMapPrototypeContract.TryValidateHostSnapshot(host, DateTime.UtcNow, TimeSpan.FromSeconds(5), out _),
            "host frame with weather is valid");
        var lines = CoopCampaignMapPrototypeBridgeCodec.Serialize(host);
        Check(lines.Count(line => line.StartsWith("Weather=", StringComparison.Ordinal)) == 1 &&
            CoopCampaignMapPrototypeBridgeCodec.TryParse(lines, out var parsed, out _) && parsed.Weather != null &&
            parsed.Weather.Cells.SequenceEqual(weather.Cells) && parsed.Weather.Storms.Length == 2, "bridge round trip");
        Check(CoopCampaignMapPrototypeBridgeCodec.TryParse(
                lines.Where(line => !line.StartsWith("Weather=", StringComparison.Ordinal)).ToArray(), out parsed, out _) &&
            parsed.Weather == null, "a frame without the weather line still parses");
        Check(CoopCampaignMapPrototypeBridgeCodec.TryParse(
                lines.Select(line => line.StartsWith("Weather=", StringComparison.Ordinal) ? "Weather=!!" : line).ToArray(),
                out parsed, out _) && parsed.Weather == null, "unreadable weather never rejects the frame");
        Check(host.Clone().Weather != null && !ReferenceEquals(host.Clone().Weather, host.Weather), "snapshot clone copies weather");
        host.Weather.Cells[0] = 0x80;
        Check(!CoopCampaignMapPrototypeContract.TryValidateHostSnapshot(host, DateTime.UtcNow, TimeSpan.FromSeconds(5), out string reason) &&
            reason == "weather", "server refuses invalid weather");
        host.Weather = null;
        Check(CoopCampaignMapPrototypeContract.TryValidateHostSnapshot(host, DateTime.UtcNow, TimeSpan.FromSeconds(5), out _) &&
            CoopCampaignMapPrototypeBridgeCodec.TryParse(CoopCampaignMapPrototypeBridgeCodec.Serialize(host), out parsed, out _) &&
            parsed.Weather == null, "unknown weather travels as none");

        // Chunked delivery.
        Check(CoopCampaignMapCatalogChunkCodec.TryEncode(noisyBytes, out var payload, out _), "chunk encode");
        int budget = (CoopCampaignMapWeatherCodec.MaximumBytes + CoopCampaignMapCatalogChunkCodec.MaxChunkBytes - 1) /
            CoopCampaignMapCatalogChunkCodec.MaxChunkBytes;
        Check(payload.ChunkCount <= budget, "the largest state fits the single-tick send budget");
        var assembler = new CoopCampaignMapWeatherAssembler();
        bool complete = false; CoopCampaignMapWeather assembled = null;
        for (int i = payload.ChunkCount - 1; i >= 0; i--)
        {
            Check(assembler.TryAccept(1, payload.LogicalByteCount, payload.WireByteCount, payload.ChunkCount,
                payload.CompressionKind, payload.PayloadHash, i, payload.Chunks[i], out complete, out assembled), "reverse chunk order");
            Check(complete == (i == 0), "no partial weather");
        }
        Check(complete && assembled.Cells.SequenceEqual(noisy.Cells), "assembled state");
        Check(!assembler.TryAccept(1, payload.LogicalByteCount, payload.WireByteCount, payload.ChunkCount,
            payload.CompressionKind, payload.PayloadHash, 0, payload.Chunks[0], out _, out _), "completed replay rejected");
        CoopCampaignMapWeatherCodec.TryEncode(2, calm, out var newer);
        CoopCampaignMapCatalogChunkCodec.TryEncode(newer, out var newerPayload, out _);
        Check(assembler.TryAccept(2, newerPayload.LogicalByteCount, newerPayload.WireByteCount, newerPayload.ChunkCount,
            newerPayload.CompressionKind, newerPayload.PayloadHash, 0, newerPayload.Chunks[0], out complete, out assembled) &&
            complete && assembled.Cells.All(cell => cell == 0), "a newer state replaces the old one");
        assembler.Reset();
        Check(assembler.TryAccept(1, payload.LogicalByteCount, payload.WireByteCount, payload.ChunkCount,
            payload.CompressionKind, payload.PayloadHash, 0, payload.Chunks[0], out _, out _), "session reset permits a new sequence");

        // Wiring guards. These prove the code is connected, not that the game draws rain.
        string Source(params string[] parts) => File.ReadAllText(Path.Combine(new[] { root }.Concat(parts).ToArray()));
        string controller = Source("Mission", "CoopCampaignMapPrototypeNetworkController.cs");
        string channel = Source("Mission", "CoopCampaignMapPrototypeNetworkController.Weather.cs");
        Check(controller.Contains("RegisterBaseHandler<CoopCampaignMapWeatherChunkMessage>(HandleWeatherChunk);") &&
            controller.Contains("TickWeatherTransports();") &&
            controller.Contains("UpdateServerWeather(snapshot.Weather, !sameSession);") &&
            controller.Contains("SendWeather(networkPeer);") && controller.Contains("ResetServerWeather();") &&
            controller.Contains("ResetClientWeather();"), "weather channel is connected on server and client");
        Check(channel.Contains("if (weather == null) return;") && channel.Contains("budget < chunkBudget") &&
            channel.Contains("CoopCampaignMapWeatherCodec.MaximumBytes +"), "a frame without weather keeps the last one; bounded send");
        string message = Source("Network", "Messages", "CoopCampaignMapWeatherNetworkMessages.cs");
        Check(message.Contains("LogicalBytes <= CoopCampaignMapWeatherCodec.MaximumBytes") &&
            message.Contains("ProtocolVersion != CoopCampaignMapPrototypeContract.ProtocolVersion"), "message bounds");
        string publisher = Source("Campaign", "CoopCampaignMapPrototypePublisherBehavior.cs");
        string capture = Source("Campaign", "CoopCampaignMapWeatherCapture.cs");
        Check(publisher.Contains("Weather = CoopCampaignMapWeatherCapture.Capture(),"), "host publishes weather with the map frame");
        Check(capture.Contains("private const double IntervalSeconds = 1d;") &&
            capture.Contains("AccessTools.Field(typeof(MapWeatherVisualManager), \"_rainData\")") &&
            capture.Contains("model.GetWeatherEventInPosition(position)") &&
            capture.Contains("AccessTools.TypeByName(\"NavalDLC.Map.Storm\")") &&
            !capture.Contains(".SetValue(") && !capture.Contains("SetLandscapeRainMaskData"),
            "host capture is rate limited and read only");
        string view = Source("UI", "CoopCampaignMapPrototypeMissionView.cs");
        string drawing = Source("UI", "CoopCampaignMapPrototypeMissionView.Weather.cs");
        Check(view.Contains("TickMapWeather(dt);") && view.Contains("ReleaseMapWeather();"), "guest view ticks and releases weather");
        Check(drawing.Contains("CoopCampaignMapPrototypeSceneLoadPatch.HasRainMask(_mapScene, CoopCampaignMapWeather.Dimension)") &&
            drawing.IndexOf("HasRainMask(_mapScene", StringComparison.Ordinal) <
            drawing.IndexOf("_mapScene.SetLandscapeRainMaskData(", StringComparison.Ordinal),
            "the mask goes only to a scene that owns a rain texture");
        Check(drawing.Contains("_weatherFailed = true;") && drawing.Contains("MBMapScene.ApplyRainColorGrade = false;") &&
            drawing.Contains("\"campaign_rain_prefab\"") && drawing.Contains("\"campaign_snow_prefab\"") &&
            drawing.Contains("\"map_camera_rain_prefab\"") && drawing.Contains("\"map_camera_storm_prefab\"") &&
            drawing.Contains("\"psys_mapicon_typhoon\""), "guest uses the game's own weather prefabs and fails soft");
        string patch = Source("Patches", "CoopCampaignMapPrototypeSceneLoadPatch.cs");
        Check(patch.Contains("_rainMaskScene = scene.Pointer;") && patch.Contains("internal static bool HasRainMask("),
            "the patch records which scene owns the rain texture");
        // One summary text for the logs of both ends.
        Check(weather.Describe() == "WetCells=2 CloudShadows=1 RainColumns=1 SnowColumns=1 Storms=2" &&
            calm.Describe() == "WetCells=0 CloudShadows=0 RainColumns=0 SnowColumns=0 Storms=0", "summary text");
        Check(capture.Contains("LogSummary(_cached);") && capture.Contains("if (summary == _loggedSummary) return;") &&
            drawing.Contains("if (summary != _weatherLoggedSummary)"), "summary lines are written on change only");

        // Live run of 2026-12-29: storms never left the host, because
        // NavalDLCManager.Instance is a field and the capture asked for a property.
        Check(capture.Contains("AccessTools.Field(naval, \"Instance\")") &&
            !capture.Contains("AccessTools.Property(naval, \"Instance\")") &&
            capture.Contains("War Sails storms are not published"), "storm capture reads the field and reports a gap");
        ValidateStormMembers(Check);

        // The same run: a multiplayer game has no campaign map sound bank.
        Check(drawing.Contains("SoundEvent.GetEventIdFromString(path)") && drawing.Contains("return id < 0 ? null :") &&
            !drawing.Contains("SoundManager.CreateEvent("), "no sound event is created for a name this game lacks");

        // The same run: the guest crashed at the sea parley. Point-light shadow
        // resolution zero is only safe where static shadows are off.
        string tableau = Source("UI", "CoopCampaignMapConversationTableauView.cs");
        Check(tableau.Contains("_scene.DisableStaticShadows(_missionScene == null);") &&
            tableau.Contains("_view.SetPointlightResolutionMultiplier(_missionScene == null ? 0f : 1f);") &&
            !tableau.Contains("SetPointlightResolutionMultiplier(0f)"), "mission scenes keep the point-light shadow atlas");

        // The next run: the guest crashed at the same parley, in a storm. Rain
        // particles ray-cast into the scene's physics world, which only a scene
        // read with InitPhysicsWorld has. Every mission scene sets the host's
        // rain density, so none of them may be read without that world.
        Check(tableau.Contains("InitPhysicsWorld = _missionScene != null,") &&
            !tableau.Contains("InitPhysicsWorld = false") &&
            tableau.Contains("_scene.SetRainDensity(_missionScene.Rain);"),
            "a mission scene that gets rain is read with its physics world");
        Console.WriteLine("Map weather codec, bridge, chunk and wiring checks passed.");
    }

    // Reads the installed War Sails library as metadata only, nothing is loaded
    // or run. Without the game on this machine the check is skipped, and says so.
    private static void ValidateStormMembers(Action<bool, string> check)
    {
        string game = Environment.GetEnvironmentVariable("COOPSPECTATOR_GAME_ROOT");
        if (string.IsNullOrEmpty(game))
            game = @"C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord";
        string library = Path.Combine(game, "Modules", "NavalDLC", "bin", "Win64_Shipping_Client", "NavalDLC.dll");
        if (!File.Exists(library))
        {
            Console.WriteLine("Map weather: War Sails is not installed here, storm member check skipped.");
            return;
        }
        using var stream = File.OpenRead(library);
        using var pe = new PEReader(stream);
        MetadataReader reader = pe.GetMetadataReader();
        bool Has(string space, string type, string member, bool field)
        {
            foreach (TypeDefinitionHandle handle in reader.TypeDefinitions)
            {
                TypeDefinition definition = reader.GetTypeDefinition(handle);
                if (reader.GetString(definition.Namespace) != space || reader.GetString(definition.Name) != type) continue;
                return field
                    ? definition.GetFields().Any(f => reader.GetString(reader.GetFieldDefinition(f).Name) == member)
                    : definition.GetProperties().Any(p => reader.GetString(reader.GetPropertyDefinition(p).Name) == member);
            }
            return false;
        }
        check(Has("NavalDLC", "NavalDLCManager", "Instance", true) && Has("NavalDLC", "NavalDLCManager", "StormManager", false) &&
            Has("NavalDLC.Map", "StormManager", "SpawnedStorms", false) && Has("NavalDLC.Map", "Storm", "IsActive", false) &&
            Has("NavalDLC.Map", "Storm", "CurrentPosition", false) && Has("NavalDLC.Map", "Storm", "EffectRadius", false) &&
            Has("NavalDLC.Map", "Storm", "StormType", true), "installed War Sails has the storm members the capture reads");
    }
}
