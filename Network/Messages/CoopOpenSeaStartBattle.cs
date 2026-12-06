using System;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace CoopSpectator.Network.Messages
{
    [DefineGameNetworkMessageTypeForMod(GameNetworkMessageSendType.FromClient)]
    public sealed class CoopOpenSeaStartBattle : GameNetworkMessage
    {
        private static readonly CompressionInfo.Integer IndexRange = new CompressionInfo.Integer(-1, int.MaxValue, true);
        private static readonly CompressionInfo.Integer SideRange = new CompressionInfo.Integer(-1, 1, true);
        internal string OpeningId { get; private set; }
        internal int OwnerIndex { get; private set; }
        internal string EntryId { get; private set; }
        internal BattleSideEnum Side { get; private set; }

        public CoopOpenSeaStartBattle() { }
        internal CoopOpenSeaStartBattle(string openingId, int ownerIndex, string entryId, BattleSideEnum side)
        {
            OpeningId = openingId; OwnerIndex = ownerIndex; EntryId = entryId; Side = side;
            if (!IsValid()) throw new ArgumentException("Invalid owned naval battle start.");
        }

        internal bool IsValid() => Guid.TryParseExact(OpeningId, "N", out _) && OwnerIndex >= 0 &&
            !string.IsNullOrWhiteSpace(EntryId) && EntryId.Length <= 512 &&
            (Side == BattleSideEnum.Attacker || Side == BattleSideEnum.Defender);

        protected override bool OnRead()
        {
            bool valid = true;
            OpeningId = ReadStringFromPacket(ref valid);
            OwnerIndex = ReadIntFromPacket(IndexRange, ref valid);
            EntryId = ReadStringFromPacket(ref valid);
            Side = (BattleSideEnum)ReadIntFromPacket(SideRange, ref valid);
            return valid && IsValid();
        }
        protected override void OnWrite()
        {
            WriteStringToPacket(OpeningId);
            WriteIntToPacket(OwnerIndex, IndexRange);
            WriteStringToPacket(EntryId);
            WriteIntToPacket((int)Side, SideRange);
        }
        protected override MultiplayerMessageFilter OnGetLogFilter() => MultiplayerMessageFilter.Mission;
        protected override string OnGetLogFormat() => "Owned naval battle start";
    }
}
