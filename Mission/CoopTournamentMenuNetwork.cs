using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using CoopSpectator.Infrastructure;
using CoopSpectator.Network.Messages;
using Newtonsoft.Json;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace CoopSpectator.MissionBehaviors
{
    internal sealed class CoopTournamentMenuState
    {
        public string OpeningId;
        public int Match;
        public bool CanManage;
        public bool CanClose;
        public bool Running;
        public bool Complete;
        public string[] Bracket;
        public string Status;
        public string Selected;
        public int[] FreeSeats;
    }

    internal sealed class CoopTournamentMenuNetwork : MissionNetwork
    {
        private readonly HashSet<NetworkCommunicator> _pendingMenus = new HashSet<NetworkCommunicator>();
        private int _revision = 1;
        private int _incomingRevision;
        private byte[][] _chunks;
        private int _receivedChunks;

        internal CoopTournamentMenuState ClientMenu { get; private set; }

        protected override void AddRemoveMessageHandlers(GameNetwork.NetworkMessageHandlerRegistererContainer registerer)
        {
            if (GameNetwork.IsServer)
                registerer.RegisterBaseHandler<CoopTournamentCommandMessage>(ReceiveCommand);
            if (GameNetwork.IsClient)
                registerer.RegisterBaseHandler<CoopTournamentMenuChunkMessage>(ReceiveMenu);
        }

        internal void SendCommand(CoopTournamentAction action, int match, int team)
        {
            if (!GameNetwork.IsClient || ClientMenu?.Match != match || GameNetwork.MyPeer?.IsSynchronized != true)
                return;
            GameNetwork.BeginModuleEventAsClient();
            GameNetwork.WriteMessage(new CoopTournamentCommandMessage(action, match, team));
            GameNetwork.EndModuleEventAsClient();
        }

        private bool ReceiveCommand(NetworkCommunicator peer, GameNetworkMessage raw)
        {
            if (peer?.IsSynchronized == true && peer.IsConnectionActive)
                Mission.GetMissionBehavior<CoopTournamentArena>()?.HandleCommand(peer, (CoopTournamentCommandMessage)raw);
            return true;
        }

        protected override void HandleNewClientAfterSynchronized(NetworkCommunicator peer)
        {
            base.HandleNewClientAfterSynchronized(peer);
            if (GameNetwork.IsServer && peer != null && !peer.IsServerPeer)
                _pendingMenus.Add(peer);
        }

        public override void OnMissionTick(float dt)
        {
            if (_pendingMenus.Count == 0)
                return;
            foreach (NetworkCommunicator peer in _pendingMenus.Where(peer => peer.IsSynchronized).ToArray())
            {
                _pendingMenus.Remove(peer);
                SendMenu(peer);
            }
        }

        protected override void HandleEarlyPlayerDisconnect(NetworkCommunicator peer)
        {
            if (GameNetwork.IsServer && peer != null)
            {
                _pendingMenus.Remove(peer);
                Mission.GetMissionBehavior<CoopTournamentArena>()?.OnPeerLeaving(peer);
            }
            base.HandleEarlyPlayerDisconnect(peer);
        }

        internal void PublishMenu()
        {
            _revision++;
            foreach (NetworkCommunicator peer in GameNetwork.NetworkPeers)
                SendMenu(peer);
        }

        private void SendMenu(NetworkCommunicator peer)
        {
            if (peer == null || peer.IsServerPeer || !peer.IsConnectionActive || !peer.IsSynchronized)
                return;
            var arena = Mission.GetMissionBehavior<CoopTournamentArena>();
            CoopTournamentMenuState state = arena?.CreateMenu(peer);
            if (state == null)
                return;
            byte[] bytes = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(state));
            int chunkSize = CoopTournamentMenuChunkMessage.ChunkBytes;
            int count = (bytes.Length + chunkSize - 1) / chunkSize;
            if (count > CoopTournamentMenuChunkMessage.MaxChunks)
                return;
            for (int index = 0; index < count; index++)
            {
                int length = Math.Min(chunkSize, bytes.Length - index * chunkSize);
                GameNetwork.BeginModuleEventAsServer(peer);
                GameNetwork.WriteMessage(new CoopTournamentMenuChunkMessage(_revision, index, count, bytes, length));
                GameNetwork.EndModuleEventAsServer();
            }
        }

        private void ReceiveMenu(GameNetworkMessage raw)
        {
            var message = (CoopTournamentMenuChunkMessage)raw;
            if (message.Revision < _incomingRevision)
                return;
            if (message.Revision > _incomingRevision)
            {
                _incomingRevision = message.Revision;
                _chunks = new byte[message.Count][];
                _receivedChunks = 0;
            }
            if (_chunks == null || _chunks.Length != message.Count || _chunks[message.Index] != null)
                return;
            _chunks[message.Index] = message.Data;
            if (++_receivedChunks != _chunks.Length)
                return;

            try
            {
                var state = JsonConvert.DeserializeObject<CoopTournamentMenuState>(
                    Encoding.UTF8.GetString(_chunks.SelectMany(chunk => chunk).ToArray()));
                if (state?.Match >= 1 && state.Match <= 15 && Guid.TryParseExact(state.OpeningId, "N", out _) &&
                    state.Bracket?.Length > 0 &&
                    state.FreeSeats != null && state.FreeSeats.Length <= 4)
                    ClientMenu = state;
            }
            catch (JsonException ex)
            {
                ModLogger.Error("Tournament menu update was malformed.", ex);
            }
            finally
            {
                _chunks = null;
            }
        }
    }
}
