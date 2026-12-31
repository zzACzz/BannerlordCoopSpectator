using System;
using System.Collections.Generic;
using System.Linq;
using CoopSpectator.Infrastructure;
using CoopSpectator.Network.Messages;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace CoopSpectator.MissionBehaviors
{
    // Rain, snow and storms of the host's campaign map. One full state per change,
    // in the same chunked envelope as battle markers.
    public sealed partial class CoopCampaignMapPrototypeNetworkController
    {
        private static readonly CoopCampaignMapWeatherAssembler WeatherAssembler = new CoopCampaignMapWeatherAssembler();
        // Null until the first state arrives. The revision lets a view notice a new one.
        public static CoopCampaignMapWeather CurrentClientWeather { get; private set; }
        public static int CurrentClientWeatherRevision { get; private set; }
        private readonly Dictionary<int, ConversationSendState> _weatherSends = new Dictionary<int, ConversationSendState>();
        private byte[] _weatherContents;
        private int _weatherRevision;
        private CoopCampaignMapCatalogChunkedPayload _weatherPayload;

        private static void HandleWeatherChunk(GameNetworkMessage message)
        {
            if (!(message is CoopCampaignMapWeatherChunkMessage part) || !GameNetwork.IsClient) return;
            if (WeatherAssembler.TryAccept(part.Revision, part.LogicalBytes, part.WireBytes,
                part.ChunkCount, part.Compression, part.PayloadHash, part.ChunkIndex, part.PayloadBytes,
                out var completed, out var weather) && completed)
            {
                CurrentClientWeather = weather;
                CurrentClientWeatherRevision = part.Revision;
            }
        }

        // A host frame without weather (an older host, or a capture that failed) keeps
        // the last known state: weather changes slowly and must not flicker off.
        private void UpdateServerWeather(CoopCampaignMapWeather weather, bool force = false)
        {
            if (weather == null) return;
            // Compare at a fixed revision so map movement alone does not restart sends.
            if (!CoopCampaignMapWeatherCodec.TryEncode(1, weather, out var content)) return;
            if (!force && _weatherContents != null && _weatherContents.SequenceEqual(content)) return;
            if (_weatherRevision == int.MaxValue) return;
            _weatherRevision++;
            if (!CoopCampaignMapWeatherCodec.TryEncode(_weatherRevision, weather, out var bytes) ||
                !CoopCampaignMapCatalogChunkCodec.TryEncode(bytes, out var prepared, out _)) return;
            _weatherContents = content; _weatherPayload = prepared;
            _weatherSends.Clear();
            if (GameNetwork.NetworkPeers != null)
                foreach (var peer in GameNetwork.NetworkPeers)
                    if (peer != null && !_weatherSends.ContainsKey(peer.Index)) SendWeather(peer);
        }

        private void SendWeather(NetworkCommunicator peer)
        {
            if (_weatherPayload == null || peer == null || peer.IsServerPeer ||
                !peer.IsConnectionActive || !peer.IsSynchronized) return;
            _weatherSends[peer.Index] = new ConversationSendState
            { Peer = peer, Revision = _weatherRevision, Payload = _weatherPayload };
        }

        private void TickWeatherTransports()
        {
            if (_weatherSends.Count == 0) return;
            foreach (var send in new List<ConversationSendState>(_weatherSends.Values))
            {
                var peer = FindNetworkPeer(send.Peer.Index);
                if (!ReferenceEquals(peer, send.Peer) || !peer.IsConnectionActive || !peer.IsSynchronized)
                { _weatherSends.Remove(send.Peer.Index); continue; }
                try
                {
                    // A moving storm changes the state about once a second. Finish
                    // this bounded payload in one tick so a newer one cannot starve it.
                    int chunkBudget = (CoopCampaignMapWeatherCodec.MaximumBytes +
                        CoopCampaignMapCatalogChunkCodec.MaxChunkBytes - 1) /
                        CoopCampaignMapCatalogChunkCodec.MaxChunkBytes;
                    for (int budget = 0; budget < chunkBudget && send.NextChunk < send.Payload.ChunkCount; budget++)
                    {
                        GameNetwork.BeginModuleEventAsServer(peer);
                        GameNetwork.WriteMessage(new CoopCampaignMapWeatherChunkMessage(send.Revision, send.Payload, send.NextChunk));
                        GameNetwork.EndModuleEventAsServer();
                        send.NextChunk++;
                    }
                    if (send.NextChunk == send.Payload.ChunkCount)
                    {
                        _weatherSends.Remove(peer.Index);
                        if (send.Revision != _weatherRevision) SendWeather(peer);
                    }
                }
                catch (Exception ex)
                {
                    _weatherSends.Remove(peer.Index);
                    ModLogger.Info("Weather transfer failed: " + ex.GetType().Name);
                }
            }
        }

        private static void ResetClientWeather()
        { WeatherAssembler.Reset(); CurrentClientWeather = null; CurrentClientWeatherRevision = 0; }

        private void ResetServerWeather()
        { _weatherSends.Clear(); _weatherContents = null; _weatherPayload = null; _weatherRevision = 0; }
    }
}
