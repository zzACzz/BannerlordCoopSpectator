using System;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace CoopSpectator.Network.Messages
{
    [DefineGameNetworkMessageTypeForMod(GameNetworkMessageSendType.FromClient)]
    public sealed class CoopOpenSeaBoardingOrder : GameNetworkMessage
    {
        private static readonly CompressionInfo.Integer Number = new CompressionInfo.Integer(0, int.MaxValue, true);
        public CoopOpenSeaBoardingOrder() { }
        internal CoopOpenSeaBoardingOrder(string opening, int actor, int sequence, MissionObjectId ship, MissionObjectId target)
        {
            OpeningId = opening; Actor = actor; Sequence = sequence; Ship = ship; Target = target;
            if (!IsValid()) throw new ArgumentException("Invalid naval boarding order.");
        }
        internal string OpeningId { get; private set; }
        internal int Actor { get; private set; }
        internal int Sequence { get; private set; }
        internal MissionObjectId Ship { get; private set; }
        internal MissionObjectId Target { get; private set; }
        // Self denotes release of existing connections. The -1 target still cancels an attempted boarding.
        internal bool IsCutLoose => Target == Ship;
        internal bool IsValid() => Guid.TryParseExact(OpeningId, "N", out _) && Actor >= 0 && Actor <= 65535 &&
            Sequence > 0 && Ship.CreatedAtRuntime && Ship.Id >= 0 &&
            (Target.Id == -1 || (Target.CreatedAtRuntime && Target.Id >= 0));
        protected override bool OnRead()
        {
            bool valid = true;
            OpeningId = ReadStringFromPacket(ref valid);
            Actor = ReadIntFromPacket(Number, ref valid);
            Sequence = ReadIntFromPacket(Number, ref valid);
            Ship = ReadMissionObjectIdFromPacket(ref valid);
            Target = ReadMissionObjectIdFromPacket(ref valid);
            return valid && IsValid();
        }
        protected override void OnWrite()
        {
            WriteStringToPacket(OpeningId);
            WriteIntToPacket(Actor, Number);
            WriteIntToPacket(Sequence, Number);
            WriteMissionObjectIdToPacket(Ship);
            WriteMissionObjectIdToPacket(Target);
        }
        protected override MultiplayerMessageFilter OnGetLogFilter() => MultiplayerMessageFilter.Mission;
        protected override string OnGetLogFormat() => "Owned naval helm boarding order";
    }
}
