using System;
using System.IO;
using CoopSpectator.Infrastructure;
using CoopSpectator.Network.Messages;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace CoopSpectator.Network
{
    public sealed partial class CoopPreMissionTopologyNetworkComponent
    {
        private string _navalOpeningId;
        private byte[][] _navalParts;
        private int _navalPartsReceived;
        private CoopOpenSeaDuelManifest _navalManifest;

#if COOPSPECTATOR_DEDICATED
        private static bool HandleNavalReplicasReady(NetworkCommunicator peer, GameNetworkMessage raw) =>
            Mission.Current?.GetMissionBehavior<DedicatedServer.CoopOpenSeaDuelArena>()?.AcknowledgeReplicas(
                peer, ((CoopOpenSeaReplicasReady)raw).OpeningId) == true;

        private static bool HandleNavalHelmInput(NetworkCommunicator peer, GameNetworkMessage raw) =>
            Mission.Current?.GetMissionBehavior<DedicatedServer.CoopOpenSeaDuelArena>()?.ReceiveHelmInput(
                peer, (CoopOpenSeaHelmInput)raw) == true;

        private static bool HandleNavalOrder(NetworkCommunicator peer, GameNetworkMessage raw) =>
            Mission.Current?.GetMissionBehavior<DedicatedServer.CoopOpenSeaDuelArena>()?.ReceiveNavalOrder(
                peer, (CoopOpenSeaOrderMessage)raw) == true;

        private static bool HandleNavalBoardingOrder(NetworkCommunicator peer, GameNetworkMessage raw) =>
            Mission.Current?.GetMissionBehavior<DedicatedServer.CoopOpenSeaDuelArena>()?.ReceiveBoardingOrder(
                peer, (CoopOpenSeaBoardingOrder)raw) == true;

        private static bool HandleNavalBallistaInput(NetworkCommunicator peer, GameNetworkMessage raw) =>
            Mission.Current?.GetMissionBehavior<DedicatedServer.CoopOpenSeaDuelArena>()?.ReceiveBallistaInput(
                peer, (CoopOpenSeaBallistaInput)raw) == true;

        private static bool HandleNavalBattleStart(NetworkCommunicator peer, GameNetworkMessage raw) =>
            Mission.Current?.GetMissionBehavior<DedicatedServer.CoopOpenSeaDuelArena>()?.ReceiveBattleStart(
                peer, (CoopOpenSeaStartBattle)raw) == true;

        private static bool HandleNavalWaveClock(NetworkCommunicator peer, GameNetworkMessage raw) =>
            Mission.Current?.GetMissionBehavior<DedicatedServer.CoopOpenSeaDuelArena>()?.ReceiveWaveClock(
                peer, (CoopOpenSeaWaveClock)raw) == true;
#endif

        private void HandleNavalManifest(GameNetworkMessage raw)
        {
            var part = (CoopOpenSeaDuelManifestChunk)raw;
            if (_navalManifest?.OpeningId == part.OpeningId)
                return;
            if (_navalOpeningId != part.OpeningId)
            {
                ClearNavalManifest();
                _navalOpeningId = part.OpeningId;
                _navalParts = new byte[part.Count][];
            }
            if (_navalParts == null || _navalParts.Length != part.Count || _navalParts[part.Index] != null)
                return;
            _navalParts[part.Index] = part.Data;
            if (++_navalPartsReceived != _navalParts.Length)
                return;

            try
            {
                using (var stream = new MemoryStream())
                {
                    foreach (byte[] bytes in _navalParts)
                        stream.Write(bytes, 0, bytes.Length);
                    var manifest = CoopOpenSeaDuelManifest.Decode(stream.ToArray());
                    if (manifest?.OpeningId == _navalOpeningId)
                        _navalManifest = manifest;
                    else
                        ModLogger.Info("CoopOpenSea: malformed pre-mission ship manifest.");
                }
            }
            finally
            {
                _navalParts = null;
                _navalOpeningId = null;
                _navalPartsReceived = 0;
            }
            TryStartPendingClientMissionLoad();
        }

        private void ClearNavalManifest()
        {
            _navalOpeningId = null;
            _navalManifest = null;
            _navalParts = null;
            _navalPartsReceived = 0;
        }

        internal static bool TryGetNavalManifest(CoopPreMissionTopologyContract contract,
            out CoopOpenSeaDuelManifest manifest, out CoopOpenSeaOpening opening)
        {
            opening = null;
            manifest = GameNetwork.GetNetworkComponent<CoopPreMissionTopologyNetworkComponent>()?._navalManifest;
            return manifest != null && CoopOpenSeaSceneBinding.TryDecodeForScenario(contract?.ScenarioContext, out var binding) &&
                manifest.TryBind(binding, contract.RuntimeScene, contract.ScenarioContext.ContentProfileId, out opening) &&
                opening.ScenarioKind == contract.ScenarioContext.ScenarioKind &&
                string.Equals(opening.PlayerSide, contract.PlayerSide, StringComparison.OrdinalIgnoreCase) &&
                opening.MatchesCampaignBattleType(contract.ScenarioContext.CampaignBattleType);
        }

        private static bool TrySendNavalManifest(NetworkCommunicator peer, CoopPreMissionTopologyContractMessage topology)
        {
            if (!CoopOpenSeaOpening.IsNavalScenario(topology.ScenarioContext?.ScenarioKind))
                return true;
#if COOPSPECTATOR_DEDICATED
            var arena = Mission.Current?.GetMissionBehavior<DedicatedServer.CoopOpenSeaDuelArena>();
            if (arena?.ManifestBytes == null || !DedicatedServer.CoopOpenSeaDuelArena.IsNavalParticipant(peer) ||
                !CoopOpenSeaSceneBinding.TryDecodeForScenario(topology.ScenarioContext, out var binding) ||
                arena.Binding.OpeningId != binding.OpeningId || arena.Binding.Digest != binding.Digest)
                return false;

            byte[] bytes = arena.ManifestBytes;
            int size = CoopOpenSeaDuelManifestChunk.ChunkBytes;
            int count = (bytes.Length + size - 1) / size;
            for (int index = 0; index < count; index++)
            {
                int offset = index * size;
                var chunk = new byte[Math.Min(size, bytes.Length - offset)];
                Buffer.BlockCopy(bytes, offset, chunk, 0, chunk.Length);
                GameNetwork.BeginModuleEventAsServer(peer);
                GameNetwork.WriteMessage(new CoopOpenSeaDuelManifestChunk(binding.OpeningId, index, count, chunk));
                GameNetwork.EndModuleEventAsServer();
            }
            arena.RecordManifestDelivery(peer);
            return true;
#else
            return false;
#endif
        }
    }
}
