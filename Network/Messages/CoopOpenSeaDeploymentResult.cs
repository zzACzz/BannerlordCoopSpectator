using System;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace CoopSpectator.Network.Messages
{
    internal enum CoopOpenSeaDeploymentStatus { Applied, Unavailable, CrewChanged, Capacity, SourceEmpty, Failed }

    [DefineGameNetworkMessageTypeForMod(GameNetworkMessageSendType.FromServer)]
    public sealed class CoopOpenSeaDeploymentResult : GameNetworkMessage
    {
        private static readonly CompressionInfo.Integer SequenceRange = new CompressionInfo.Integer(0, int.MaxValue, true);
        private static readonly CompressionInfo.Integer StatusRange = new CompressionInfo.Integer(0, 5, true);
        private static readonly CompressionInfo.Integer CapacityRange = new CompressionInfo.Integer(0, CoopOpenSeaOrderMessage.MaxCrewTransfer, true);

        public CoopOpenSeaDeploymentResult() { }

        internal CoopOpenSeaDeploymentResult(string opening, int sequence, CoopOpenSeaDeploymentStatus status, int available = 0)
        {
            OpeningId = opening;
            Sequence = sequence;
            Status = status;
            Available = available;
        }

        internal string OpeningId { get; private set; }
        internal int Sequence { get; private set; }
        internal CoopOpenSeaDeploymentStatus Status { get; private set; }
        internal int Available { get; private set; }

        internal bool IsValid() => Guid.TryParseExact(OpeningId, "N", out _) && Sequence > 0 &&
            Status >= CoopOpenSeaDeploymentStatus.Applied && Status <= CoopOpenSeaDeploymentStatus.Failed &&
            Available >= 0 && Available <= CoopOpenSeaOrderMessage.MaxCrewTransfer &&
            (Status == CoopOpenSeaDeploymentStatus.Capacity || Available == 0);

        protected override bool OnRead()
        {
            bool valid = true;
            OpeningId = ReadStringFromPacket(ref valid);
            Sequence = ReadIntFromPacket(SequenceRange, ref valid);
            Status = (CoopOpenSeaDeploymentStatus)ReadIntFromPacket(StatusRange, ref valid);
            Available = ReadIntFromPacket(CapacityRange, ref valid);
            return valid && IsValid();
        }

        protected override void OnWrite()
        {
            WriteStringToPacket(OpeningId);
            WriteIntToPacket(Sequence, SequenceRange);
            WriteIntToPacket((int)Status, StatusRange);
            WriteIntToPacket(Available, CapacityRange);
        }

        protected override MultiplayerMessageFilter OnGetLogFilter() => MultiplayerMessageFilter.Mission;
        protected override string OnGetLogFormat() => "Owned naval deployment result";
    }

    [DefineGameNetworkMessageTypeForMod(GameNetworkMessageSendType.FromServer)]
    public sealed class CoopOpenSeaCrewAssignment : GameNetworkMessage
    {
        private static readonly CompressionInfo.Integer AgentRange = new CompressionInfo.Integer(0, 65535, true);
        internal string OpeningId { get; private set; }
        internal int AgentIndex { get; private set; }
        internal bool Manual { get; private set; }
        internal bool Reserved { get; private set; }
        internal bool OffFleet { get; private set; }
        // A hidden fighter that waits below a ship's deck: it has a ship.
        internal bool BelowDeck { get; private set; }

        public CoopOpenSeaCrewAssignment() { }

        internal CoopOpenSeaCrewAssignment(string openingId, int agent, bool manual, bool reserved)
            : this(openingId, agent, manual, reserved, false) { }

        internal CoopOpenSeaCrewAssignment(string openingId, int agent, bool manual, bool reserved, bool offFleet)
            : this(openingId, agent, manual, reserved, offFleet, false) { }

        internal CoopOpenSeaCrewAssignment(string openingId, int agent, bool manual, bool reserved, bool offFleet,
            bool belowDeck)
        {
            OpeningId = openingId;
            AgentIndex = agent;
            Manual = manual;
            Reserved = reserved;
            OffFleet = offFleet;
            BelowDeck = belowDeck;
        }

        internal bool IsValid() => Guid.TryParseExact(OpeningId, "N", out _) && AgentIndex >= 0 &&
            AgentIndex <= 65535 && (!Reserved || Manual && !OffFleet) && (!BelowDeck || OffFleet);

        protected override bool OnRead()
        {
            bool valid = true;
            OpeningId = ReadStringFromPacket(ref valid);
            AgentIndex = ReadIntFromPacket(AgentRange, ref valid);
            Manual = ReadBoolFromPacket(ref valid);
            Reserved = ReadBoolFromPacket(ref valid);
            OffFleet = ReadBoolFromPacket(ref valid);
            BelowDeck = ReadBoolFromPacket(ref valid);
            return valid && IsValid();
        }

        protected override void OnWrite()
        {
            WriteStringToPacket(OpeningId);
            WriteIntToPacket(AgentIndex, AgentRange);
            WriteBoolToPacket(Manual);
            WriteBoolToPacket(Reserved);
            WriteBoolToPacket(OffFleet);
            WriteBoolToPacket(BelowDeck);
        }

        protected override MultiplayerMessageFilter OnGetLogFilter() => MultiplayerMessageFilter.Mission;
        protected override string OnGetLogFormat() => "Owned naval crew assignment";
    }
}
