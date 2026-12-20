using System;
using System.Linq;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace CoopSpectator.Network.Messages
{
    internal sealed class CoopOpenSeaShipAssignment
    {
        internal readonly int ObjectId;
        internal readonly BattleSideEnum Side;
        internal readonly int Formation;
        internal readonly bool Removed;
        internal readonly bool InReserve;
        internal readonly int CaptainIndex;
        internal readonly int CommanderIndex;
        internal readonly bool CrewLocked;
        // Troops waiting below this ship's deck. Sent for deployment only.
        internal readonly int BelowDeck;
        internal const int MaxBelowDeck = 1023;
        // The lowest fighting spirit most of this ship's crew has reached so far
        // (CoopNavalCrewSpirit: 0 steady, 1 wavering, 2 broken); it never goes back.
        internal readonly int CrewSpirit;
        internal const int MaxCrewSpirit = 2;

        internal CoopOpenSeaShipAssignment(int objectId, BattleSideEnum side, int formation, bool removed, int captainIndex)
            : this(objectId, side, formation, removed, captainIndex, false) { }

        internal CoopOpenSeaShipAssignment(int objectId, BattleSideEnum side, int formation, bool removed, int captainIndex, bool inReserve)
            : this(objectId, side, formation, removed, captainIndex, inReserve, -1, false) { }

        internal CoopOpenSeaShipAssignment(int objectId, BattleSideEnum side, int formation, bool removed, int captainIndex,
            bool inReserve, int commanderIndex, bool crewLocked)
            : this(objectId, side, formation, removed, captainIndex, inReserve, commanderIndex, crewLocked, 0) { }

        internal CoopOpenSeaShipAssignment(int objectId, BattleSideEnum side, int formation, bool removed, int captainIndex,
            bool inReserve, int commanderIndex, bool crewLocked, int belowDeck)
            : this(objectId, side, formation, removed, captainIndex, inReserve, commanderIndex, crewLocked, belowDeck, 0) { }

        internal CoopOpenSeaShipAssignment(int objectId, BattleSideEnum side, int formation, bool removed, int captainIndex,
            bool inReserve, int commanderIndex, bool crewLocked, int belowDeck, int crewSpirit)
        { ObjectId = objectId; Side = side; Formation = formation; Removed = removed; CaptainIndex = captainIndex;
            InReserve = inReserve; CommanderIndex = commanderIndex; CrewLocked = crewLocked; BelowDeck = belowDeck;
            CrewSpirit = crewSpirit; }

        internal bool IsValid() => ObjectId >= 0 && CaptainIndex >= -1 && CommanderIndex >= -1 &&
            BelowDeck >= 0 && BelowDeck <= MaxBelowDeck && CrewSpirit >= 0 && CrewSpirit <= MaxCrewSpirit &&
            (Side != BattleSideEnum.None || CrewSpirit == 0) &&
            (!InReserve || !Removed && Side == BattleSideEnum.None) &&
            (Side == BattleSideEnum.None ? Formation == -1 && CaptainIndex == -1 && CommanderIndex == -1 && !CrewLocked &&
                BelowDeck == 0 : !Removed &&
                (Side == BattleSideEnum.Attacker || Side == BattleSideEnum.Defender) && Formation >= 0 && Formation < 8);

        internal bool Same(CoopOpenSeaShipAssignment other) => other != null &&
            ObjectId == other.ObjectId && Side == other.Side && Formation == other.Formation &&
            Removed == other.Removed && CaptainIndex == other.CaptainIndex && InReserve == other.InReserve &&
            CommanderIndex == other.CommanderIndex && CrewLocked == other.CrewLocked && BelowDeck == other.BelowDeck &&
            CrewSpirit == other.CrewSpirit;
    }

    [DefineGameNetworkMessageTypeForMod(GameNetworkMessageSendType.FromServer)]
    public sealed class CoopOpenSeaFleetAssignments : GameNetworkMessage
    {
        internal const int MaxShips = 16;
        private static readonly CompressionInfo.Integer IdentityRange = new CompressionInfo.Integer(0, int.MaxValue, true);
        private static readonly CompressionInfo.Integer CountRange = new CompressionInfo.Integer(0, MaxShips, true);
        private static readonly CompressionInfo.Integer SideRange = new CompressionInfo.Integer(-1, 1, true);
        private static readonly CompressionInfo.Integer FormationRange = new CompressionInfo.Integer(-1, 7, true);
        private static readonly CompressionInfo.Integer CaptainRange = new CompressionInfo.Integer(-1, int.MaxValue, true);
        private static readonly CompressionInfo.Integer BelowDeckRange =
            new CompressionInfo.Integer(0, CoopOpenSeaShipAssignment.MaxBelowDeck, true);
        private static readonly CompressionInfo.Integer CrewSpiritRange =
            new CompressionInfo.Integer(0, CoopOpenSeaShipAssignment.MaxCrewSpirit, true);

        public CoopOpenSeaFleetAssignments() { }
        internal CoopOpenSeaFleetAssignments(string opening, int revision, CoopOpenSeaShipAssignment[] ships)
        { OpeningId = opening; Revision = revision; Ships = ships; }
        internal string OpeningId { get; private set; }
        internal int Revision { get; private set; }
        internal CoopOpenSeaShipAssignment[] Ships { get; private set; }

        internal bool IsValid() => Guid.TryParseExact(OpeningId, "N", out _) && Revision > 0 &&
            Ships != null && Ships.Length > 0 && Ships.Length <= MaxShips && Ships.All(s => s?.IsValid() == true) &&
            Ships.Select(s => s.ObjectId).Distinct().Count() == Ships.Length &&
            Ships.Where(s => s.CaptainIndex >= 0).GroupBy(s => s.CaptainIndex).All(group => group.Count() == 1) &&
            Ships.Where(s => s.CommanderIndex >= 0).GroupBy(s => s.CommanderIndex)
                .All(group => group.Select(s => s.Side).Distinct().Count() == 1) &&
            Ships.Where(s => s.Side != BattleSideEnum.None).Select(s => ((int)s.Side, s.Formation)).Distinct().Count() ==
                Ships.Count(s => s.Side != BattleSideEnum.None);

        protected override bool OnRead()
        {
            bool valid = true;
            OpeningId = ReadStringFromPacket(ref valid);
            Revision = ReadIntFromPacket(IdentityRange, ref valid);
            int count = ReadIntFromPacket(CountRange, ref valid);
            Ships = new CoopOpenSeaShipAssignment[Math.Max(0, Math.Min(MaxShips, count))];
            for (int i = 0; i < Ships.Length; i++)
            {
                // Plain captured IDs are validated against the exact manifest.
                // Consume every field even after mission-over; native object-ID
                // resolution must not truncate this packet during shutdown.
                int id = ReadIntFromPacket(IdentityRange, ref valid);
                var side = (BattleSideEnum)ReadIntFromPacket(SideRange, ref valid);
                int formation = ReadIntFromPacket(FormationRange, ref valid);
                bool removed = ReadBoolFromPacket(ref valid);
                int captain = ReadIntFromPacket(CaptainRange, ref valid);
                bool inReserve = ReadBoolFromPacket(ref valid);
                int commander = ReadIntFromPacket(CaptainRange, ref valid);
                bool locked = ReadBoolFromPacket(ref valid);
                int belowDeck = ReadIntFromPacket(BelowDeckRange, ref valid);
                int crewSpirit = ReadIntFromPacket(CrewSpiritRange, ref valid);
                Ships[i] = new CoopOpenSeaShipAssignment(id, side, formation, removed, captain, inReserve, commander, locked,
                    belowDeck, crewSpirit);
            }
            return valid && count == Ships.Length && IsValid();
        }

        protected override void OnWrite()
        {
            WriteStringToPacket(OpeningId);
            WriteIntToPacket(Revision, IdentityRange);
            WriteIntToPacket(Ships.Length, CountRange);
            foreach (var ship in Ships)
            {
                WriteIntToPacket(ship.ObjectId, IdentityRange);
                WriteIntToPacket((int)ship.Side, SideRange);
                WriteIntToPacket(ship.Formation, FormationRange);
                WriteBoolToPacket(ship.Removed);
                WriteIntToPacket(ship.CaptainIndex, CaptainRange);
                WriteBoolToPacket(ship.InReserve);
                WriteIntToPacket(ship.CommanderIndex, CaptainRange);
                WriteBoolToPacket(ship.CrewLocked);
                WriteIntToPacket(ship.BelowDeck, BelowDeckRange);
                WriteIntToPacket(ship.CrewSpirit, CrewSpiritRange);
            }
        }
        protected override MultiplayerMessageFilter OnGetLogFilter() => MultiplayerMessageFilter.Mission;
        protected override string OnGetLogFormat() => "Owned naval fleet assignments";
    }
}
