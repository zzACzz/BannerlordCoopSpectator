using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace CoopSpectator.Network.Messages
{
    // The engine moves a sea's waves by its tactical timer,
    // which every machine counts on its own from its own mission ticks, so the same sea is
    // seconds apart on a client and on the server. A client reports that timer here and
    // the server computes its waves on the reported clock (CoopServerSeaWaves).
    [DefineGameNetworkMessageTypeForMod(GameNetworkMessageSendType.FromClient)]
    public sealed class CoopOpenSeaWaveClock : GameNetworkMessage
    {
        // Seconds of MBCommon.GetTotalMissionTime() on the sender.
        internal float Seconds { get; private set; }

        public CoopOpenSeaWaveClock() { }
        internal CoopOpenSeaWaveClock(float seconds) { Seconds = seconds; }

        internal bool IsValid() => !float.IsNaN(Seconds) && !float.IsInfinity(Seconds) && Seconds >= 0f;

        protected override bool OnRead()
        {
            bool valid = true;
            Seconds = ReadFloatFromPacket(CompressionInfo.Float.FullPrecision, ref valid);
            return valid && IsValid();
        }

        protected override void OnWrite() => WriteFloatToPacket(Seconds, CompressionInfo.Float.FullPrecision);
        protected override MultiplayerMessageFilter OnGetLogFilter() => MultiplayerMessageFilter.Mission;
        protected override string OnGetLogFormat() => "Sea wave clock";
    }
}
