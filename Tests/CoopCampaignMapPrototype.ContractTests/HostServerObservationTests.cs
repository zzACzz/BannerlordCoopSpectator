using System;
using System.IO;
using CoopSpectator.Infrastructure;

internal static class HostServerObservationTests
{
    private const string Session = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private static void Check(bool value, string label)
    { if (!value) throw new Exception("Host server acknowledgement: " + label); }
    private static CoopCampaignMissionEnvelope Binding(string scenario) => new CoopCampaignMissionEnvelope {
        Host = new CoopMissionProcessIdentity { Id = 10, StartUtcTicks = 100, Path = Path.GetFullPath("host.exe") },
        Dedicated = new CoopMissionProcessIdentity { Id = 20, StartUtcTicks = 200, Path = Path.GetFullPath("server.exe") },
        CampaignId = Session, Epoch = Session, BattleId = scenario, BattleInstanceId = "instance-1",
        Scene = "battle_terrain_001", GameType = "Battle", RosterSha256 = new string('A', 64),
        Pulse = 1, SentTimestamp = 100,
        Intent = new CoopCampaignMissionIntent { Session = Session, Revision = 1,
            Kind = CoopCampaignMissionIntentKind.Battle, BattleKey = new string('A', 64) } };
    internal static void Run()
    {
        foreach (string scenario in new[] { "field", "village", "siege", "sally-out", "siege-ambush", "relief", "hall", "day", "night" })
        {
            var expected = Binding(scenario);
            Func<CoopHostBattleServerObservation> fresh = () => new CoopHostBattleServerObservation {
                Binding = CoopCampaignMissionChannel.Decode(CoopCampaignMissionChannel.Encode(expected)),
                Sequence = 1, BattleReady = true, MissionInstance = "native-mission",
                LobbyServerName = CoopHostBattleServerIdentity.Tag("Player server", Session), Port = 7210,
                CompletedBattleKey = expected.RosterSha256, ResultSha256 = new string('B', 64) };
            var frame = fresh();
            Check(frame.Matches(expected, 101, 1), scenario + " exact acknowledgement");
            Check(!frame.Matches(expected, 116, 1), scenario + " stale acknowledgement");
            Check(!frame.Matches(expected, 99, 1), scenario + " future timestamp");
            Action<CoopCampaignMissionEnvelope>[] changes = {
                e => e.Host.StartUtcTicks++, e => e.Dedicated.StartUtcTicks++, e => e.Dedicated.Id++,
                e => e.Dedicated.Path += ".other", e => e.CampaignId = "other", e => e.Epoch = "other",
                e => e.Intent.Session = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb", e => e.BattleId += "other",
                e => e.BattleInstanceId += "other", e => e.Scene += "other", e => e.GameType += "other",
                e => e.RosterSha256 = new string('C', 64), e => e.Intent.BattleKey = new string('C', 64) };
            foreach (var change in changes)
            { frame = fresh(); change(frame.Binding); Check(!frame.Matches(expected, 101, 1), scenario + " rejects changed binding"); }
        }
        string session = Guid.NewGuid().ToString("N");
        string root = CoopCampaignMissionChannel.DirectoryFor(session);
        try
        {
            var expected = Binding("wire"); expected.Intent.Session = session;
            var frame = new CoopHostBattleServerObservation { Binding = expected, Sequence = 42,
                BattleReady = true, MissionInstance = "owned-native-instance", Port = 7210,
                LobbyServerName = CoopHostBattleServerIdentity.Tag("AC_COOP", session),
                CompletedBattleKey = expected.RosterSha256, ResultSha256 = new string('B', 64) };
            frame.Write();
            var read = CoopHostBattleServerObservation.Read(session);
            Check(read != null && read.Matches(expected, 101, 1) && read.Sequence == 42 && read.Port == 7210 &&
                read.BattleReady && read.MissionInstance == frame.MissionInstance && read.ResultSha256 == frame.ResultSha256 &&
                read.CompletedBattleKey == frame.CompletedBattleKey && read.LobbyServerName == frame.LobbyServerName, "wire roundtrip");
            Check(CoopHostBattleServerIdentity.Tag(frame.LobbyServerName, session) == frame.LobbyServerName, "idempotent native registration tag");
            Check(!CoopHostBattleServerIdentity.Matches(frame.LobbyServerName, Session), "another session cannot select a tagged server");
            string path = Path.Combine(root, "host_battle_observation.bin");
            byte[] bytes = File.ReadAllBytes(path);
            File.WriteAllBytes(path, new byte[] { 1, 2, 3 });
            Check(CoopHostBattleServerObservation.Read(session) == null, "partial file rejected");
            using (var stream = new FileStream(path, FileMode.Create)) { stream.Write(bytes); stream.WriteByte(1); }
            Check(CoopHostBattleServerObservation.Read(session) == null, "trailing bytes rejected");
        }
        finally
        {
            // This test owns exactly one freshly generated session directory.
            string path = Path.Combine(root, "host_battle_observation.bin");
            if (File.Exists(path)) File.Delete(path);
            if (Directory.Exists(root)) Directory.Delete(root);
        }
    }
}
