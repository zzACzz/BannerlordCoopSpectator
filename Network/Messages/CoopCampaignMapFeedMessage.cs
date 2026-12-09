using System;
using CoopSpectator.Infrastructure;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace CoopSpectator.Network.Messages
{
    // One line of the host's left-side campaign message list, relayed once.
    [DefineGameNetworkMessageTypeForMod(GameNetworkMessageSendType.FromServer)]
    public sealed class CoopCampaignMapFeedMessage : GameNetworkMessage
    {
        private static readonly CompressionInfo.Integer ProtocolCompression =
            new CompressionInfo.Integer(0, CoopCampaignMapPrototypeContract.ProtocolCompressionMaximum, true);
        private byte[] _bytes = Array.Empty<byte>();
        public int ProtocolVersion { get; private set; }
        public CoopCampaignMapFeedEntry Entry { get; private set; }
        public CoopCampaignMapFeedMessage() { }
        public CoopCampaignMapFeedMessage(CoopCampaignMapFeedEntry entry)
        {
            if (!CoopCampaignMapFeedCodec.TryEncodeEntry(entry, out _bytes))
                throw new ArgumentException("Invalid campaign feed entry.", nameof(entry));
            ProtocolVersion = CoopCampaignMapPrototypeContract.ProtocolVersion;
            Entry = entry.Clone();
        }
        protected override bool OnRead()
        {
            bool valid = true;
            ProtocolVersion = ReadIntFromPacket(ProtocolCompression, ref valid);
            if (!valid || ProtocolVersion != CoopCampaignMapPrototypeContract.ProtocolVersion) return false;
            var buffer = new byte[CoopCampaignMapFeedCodec.MaximumEntryBytes];
            int length = ReadByteArrayFromPacket(buffer, 0, buffer.Length, ref valid);
            if (!valid || length <= 0 || length > buffer.Length ||
                !CoopCampaignMapFeedCodec.TryDecodeEntry(buffer, 0, length, out var entry)) return false;
            _bytes = new byte[length]; Buffer.BlockCopy(buffer, 0, _bytes, 0, length);
            Entry = entry; return true;
        }
        protected override void OnWrite()
        {
            WriteIntToPacket(ProtocolVersion, ProtocolCompression);
            WriteByteArrayToPacket(_bytes, 0, _bytes.Length);
        }
        protected override MultiplayerMessageFilter OnGetLogFilter() => MultiplayerMessageFilter.Mission;
        protected override string OnGetLogFormat() => "CoopCampaignMapFeed";
    }
}
