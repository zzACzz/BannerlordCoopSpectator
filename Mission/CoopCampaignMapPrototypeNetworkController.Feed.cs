using CoopSpectator.Infrastructure;
using CoopSpectator.Network.Messages;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace CoopSpectator.MissionBehaviors
{
    public sealed partial class CoopCampaignMapPrototypeNetworkController
    {
        private readonly CoopCampaignMapFeedCursor _serverFeedCursor = new CoopCampaignMapFeedCursor();

        // The host repeats each line for a short window; the cursor forwards it
        // once. A peer that joins later starts with the next line.
        private void BroadcastFeed(CoopCampaignMapPrototypeHostSnapshot snapshot)
        {
            if (snapshot?.Feed == null || GameNetwork.NetworkPeers == null) return;
            foreach (var entry in snapshot.Feed)
            {
                if (!_serverFeedCursor.TryAdvance(snapshot.SessionId, entry)) continue;
                foreach (NetworkCommunicator peer in GameNetwork.NetworkPeers)
                {
                    if (peer == null || peer.IsServerPeer || !peer.IsConnectionActive || !peer.IsSynchronized) continue;
                    GameNetwork.BeginModuleEventAsServer(peer);
                    GameNetwork.WriteMessage(new CoopCampaignMapFeedMessage(entry));
                    GameNetwork.EndModuleEventAsServer();
                }
            }
        }

        private static void HandleServerFeed(GameNetworkMessage baseMessage)
        {
            var message = baseMessage as CoopCampaignMapFeedMessage;
            if (message == null || message.ProtocolVersion != CoopCampaignMapPrototypeContract.ProtocolVersion ||
                !CoopCampaignMapFeedCodec.IsValid(message.Entry)) return;
            InformationManager.DisplayMessage(
                new InformationMessage(message.Entry.Text, Color.FromUint(message.Entry.Color)));
        }
    }
}
