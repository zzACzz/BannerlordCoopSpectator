using System;
using System.IO;

namespace CoopSpectator.Infrastructure
{
    // Server acknowledgement is separate from host intent. A host command is
    // never evidence that the native dedicated mission has actually opened.
    internal sealed class CoopHostBattleServerObservation
    {
        internal CoopCampaignMissionEnvelope Binding;
        internal long Sequence;
        internal bool BattleReady;
        internal string MissionInstance, CompletedBattleKey, Failure;
        internal string LobbyServerName;
        internal string ResultSha256;
        internal int Port;

        internal bool Matches(CoopCampaignMissionEnvelope expected, long now, long frequency)
        {
            var actual = Binding;
            return actual != null && expected != null && Sequence > 0 &&
                CoopCampaignMissionChannel.IsFresh(actual, now, frequency) &&
                actual.Host.Matches(expected.Host) && actual.Dedicated.Matches(expected.Dedicated) &&
                actual.Intent.Session == expected.Intent.Session && actual.Epoch == expected.Epoch &&
                actual.CampaignId == expected.CampaignId && actual.BattleId == expected.BattleId &&
                actual.BattleInstanceId == expected.BattleInstanceId && actual.Scene == expected.Scene &&
                actual.GameType == expected.GameType && actual.RosterSha256 == expected.RosterSha256 &&
                actual.Intent.BattleKey == expected.Intent.BattleKey;
        }

        internal void Write()
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                byte[] binding = CoopCampaignMissionChannel.Encode(Binding);
                writer.Write(0x48425301); writer.Write(binding.Length); writer.Write(binding);
                writer.Write(Sequence); writer.Write(BattleReady);
                writer.Write(MissionInstance ?? ""); writer.Write(CompletedBattleKey ?? "");
                writer.Write(Failure ?? ""); writer.Flush();
                writer.Write(LobbyServerName ?? ""); writer.Write(Port); writer.Flush();
                writer.Write(ResultSha256 ?? ""); writer.Flush();
                if (stream.Length > CoopCampaignMissionChannel.MaxEnvelopeBytes)
                    throw new InvalidDataException("Server observation size bound.");
                CoopCampaignMissionChannel.WriteAtomic(Path.Combine(
                    CoopCampaignMissionChannel.DirectoryFor(Binding.Intent.Session), "host_battle_observation.bin"), stream.ToArray());
            }
        }

        internal static CoopHostBattleServerObservation Read(string session)
        {
            try
            {
                using (var stream = new MemoryStream(CoopCampaignMissionChannel.ReadBounded(Path.Combine(
                    CoopCampaignMissionChannel.DirectoryFor(session), "host_battle_observation.bin"),
                    CoopCampaignMissionChannel.MaxEnvelopeBytes), false))
                using (var reader = new BinaryReader(stream))
                {
                    if (reader.ReadInt32() != 0x48425301) return null;
                    int length = reader.ReadInt32();
                    if (length < 1 || length > stream.Length - stream.Position) return null;
                    var value = new CoopHostBattleServerObservation {
                        Binding = CoopCampaignMissionChannel.Decode(reader.ReadBytes(length)),
                        Sequence = reader.ReadInt64(), BattleReady = reader.ReadBoolean(),
                        MissionInstance = reader.ReadString(), CompletedBattleKey = reader.ReadString(),
                        Failure = reader.ReadString(), LobbyServerName = reader.ReadString(), Port = reader.ReadInt32(),
                        ResultSha256 = reader.ReadString() };
                    if (stream.Position != stream.Length || value.Binding.Intent.Session != session ||
                        value.MissionInstance.Length > 256 || value.CompletedBattleKey.Length > 256 ||
                        value.Failure.Length > 256 || value.LobbyServerName.Length > 256 || value.ResultSha256.Length > 64 ||
                        value.Port < 0 || value.Port > 65535) return null;
                    return value;
                }
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (ArgumentException) { return null; }
        }
    }
}
