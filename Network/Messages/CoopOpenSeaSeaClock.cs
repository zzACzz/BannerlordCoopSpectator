using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace CoopSpectator.Network.Messages
{
    // The dedicated server computes its waves on one clock (CoopServerSeaWaves) and the
    // ships it sends ride those waves. A client whose own wave clock is another one draws
    // the ships out of step with its sea, so the server tells its sea clock to every player
    // whose clock it does not follow itself, and that client moves its waves to it
    // (CoopClientSeaClock). The message leaves with the ship states of the same tick and
    // takes the same road, so the receiver uses the value as it arrives.
    [DefineGameNetworkMessageTypeForMod(GameNetworkMessageSendType.FromServer)]
    public sealed class CoopOpenSeaSeaClock : GameNetworkMessage
    {
        // Seconds of the clock the server's last wave step used.
        internal float Seconds { get; private set; }

        public CoopOpenSeaSeaClock() { }
        internal CoopOpenSeaSeaClock(float seconds) { Seconds = seconds; }

        internal bool IsValid() => !float.IsNaN(Seconds) && !float.IsInfinity(Seconds) && Seconds >= 0f;

        protected override bool OnRead()
        {
            bool valid = true;
            Seconds = ReadFloatFromPacket(CompressionInfo.Float.FullPrecision, ref valid);
            return valid && IsValid();
        }

        protected override void OnWrite() => WriteFloatToPacket(Seconds, CompressionInfo.Float.FullPrecision);
        protected override MultiplayerMessageFilter OnGetLogFilter() => MultiplayerMessageFilter.Mission;
        protected override string OnGetLogFormat() => "Sea clock of the server";
    }
}
