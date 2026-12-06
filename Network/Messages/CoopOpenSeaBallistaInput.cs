using System;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace CoopSpectator.Network.Messages
{
    [DefineGameNetworkMessageTypeForMod(GameNetworkMessageSendType.FromClient)]
    public sealed class CoopOpenSeaBallistaInput : GameNetworkMessage
    {
        private static readonly CompressionInfo.Integer SequenceRange = new CompressionInfo.Integer(0, int.MaxValue, true);

        public CoopOpenSeaBallistaInput() { }

        internal CoopOpenSeaBallistaInput(string opening, MissionObjectId ship, MissionObjectId weapon, int sequence,
            float horizontal, float vertical, bool aiming, bool fire)
        {
            OpeningId = opening;
            Ship = ship;
            Weapon = weapon;
            Sequence = sequence;
            Horizontal = horizontal;
            Vertical = vertical;
            Aiming = aiming;
            Fire = fire;
        }

        internal string OpeningId { get; private set; }
        internal MissionObjectId Ship { get; private set; }
        internal MissionObjectId Weapon { get; private set; }
        internal int Sequence { get; private set; }
        internal float Horizontal { get; private set; }
        internal float Vertical { get; private set; }
        internal bool Aiming { get; private set; }
        internal bool Fire { get; private set; }

        internal bool IsValid() => Guid.TryParseExact(OpeningId, "N", out _) &&
            Ship.CreatedAtRuntime && Ship.Id >= 0 && Weapon.CreatedAtRuntime && Weapon.Id >= 0 &&
            Ship != Weapon && Sequence > 0 && IsAngle(Horizontal) && IsAngle(Vertical) && (!Fire || Aiming);

        private static bool IsAngle(float value) => value >= -(float)Math.PI && value <= (float)Math.PI;

        protected override bool OnRead()
        {
            bool valid = true;
            OpeningId = ReadStringFromPacket(ref valid);
            Ship = ReadMissionObjectIdFromPacket(ref valid);
            Weapon = ReadMissionObjectIdFromPacket(ref valid);
            Sequence = ReadIntFromPacket(SequenceRange, ref valid);
            Horizontal = ReadFloatFromPacket(CompressionBasic.RadianCompressionInfo, ref valid);
            Vertical = ReadFloatFromPacket(CompressionBasic.RadianCompressionInfo, ref valid);
            Aiming = ReadBoolFromPacket(ref valid);
            Fire = ReadBoolFromPacket(ref valid);
            return valid && IsValid();
        }

        protected override void OnWrite()
        {
            WriteStringToPacket(OpeningId);
            WriteMissionObjectIdToPacket(Ship);
            WriteMissionObjectIdToPacket(Weapon);
            WriteIntToPacket(Sequence, SequenceRange);
            WriteFloatToPacket(Horizontal, CompressionBasic.RadianCompressionInfo);
            WriteFloatToPacket(Vertical, CompressionBasic.RadianCompressionInfo);
            WriteBoolToPacket(Aiming);
            WriteBoolToPacket(Fire);
        }

        protected override MultiplayerMessageFilter OnGetLogFilter() => MultiplayerMessageFilter.Mission;
        protected override string OnGetLogFormat() => "Owned naval ballista input";
    }
}
