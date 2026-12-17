using System;
using System.Linq;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace CoopSpectator.Network.Messages
{
    internal enum CoopOpenSeaOrderKind
    {
        Simple, Position, TwoPositions, Formation, Agent, DeploymentCaptain, DeploymentShip, DeploymentCrew,
        DeploymentAssignFighter, DeploymentReserveCrew, DeploymentReleaseCrew, DeploymentAutoPlace,
        DeploymentReserveShip, DeploymentRestoreShip, DeploymentAssignTroopType, DeploymentSetCrewLock,
        // Fighters without a ship: empty a ship (or every ship), unseat chosen fighters,
        // seat chosen fighters, seat everyone left by the original allocation.
        DeploymentUnseatShip, DeploymentUnseatCrew, DeploymentSeatCrew, DeploymentSeatRest
    }

    [DefineGameNetworkMessageTypeForMod(GameNetworkMessageSendType.FromClient)]
    public sealed class CoopOpenSeaOrderMessage : GameNetworkMessage
    {
        internal const int MaxSelectedShips = 64;
        internal const int MaxCrewTransfer = 64;
        private static readonly CompressionInfo.Integer CountRange = new CompressionInfo.Integer(0, MaxSelectedShips, true);
        private static readonly CompressionInfo.Integer KindRange = new CompressionInfo.Integer(0, (int)CoopOpenSeaOrderKind.DeploymentSeatRest, true);
        private static readonly CompressionInfo.Integer OrderRange = new CompressionInfo.Integer(0, 63, true);
        private static readonly CompressionInfo.Integer IdRange = new CompressionInfo.Integer(-1, int.MaxValue, true);
        private static readonly CompressionInfo.Integer SequenceRange = new CompressionInfo.Integer(0, int.MaxValue, true);
        private static readonly CompressionInfo.Integer CrewCountRange = new CompressionInfo.Integer(0, MaxCrewTransfer, true);

        public CoopOpenSeaOrderMessage() { }
        internal CoopOpenSeaOrderMessage(string openingId, int ownerIndex, int sequence, CoopOpenSeaOrderKind kind,
            OrderType order, MissionObjectId[] ships, MissionObjectId targetShip, int targetAgent,
            Vec3 position, Vec3 secondPosition)
            : this(openingId, ownerIndex, sequence, kind, order, ships, targetShip, targetAgent, position, secondPosition, null) { }

        internal CoopOpenSeaOrderMessage(string openingId, int ownerIndex, int sequence, CoopOpenSeaOrderKind kind,
            OrderType order, MissionObjectId[] ships, MissionObjectId targetShip, int targetAgent,
            Vec3 position, Vec3 secondPosition, int[] crew)
        {
            OpeningId = openingId; OwnerIndex = ownerIndex; Sequence = sequence; Kind = kind; Order = order;
            Ships = ships?.ToArray(); TargetShip = targetShip; TargetAgent = targetAgent;
            Position = position; SecondPosition = secondPosition;
            Crew = crew?.ToArray() ?? Array.Empty<int>();
            if (!IsValid()) throw new ArgumentException("Invalid owned naval order.");
        }

        internal string OpeningId { get; private set; }
        internal int OwnerIndex { get; private set; }
        internal int Sequence { get; private set; }
        internal CoopOpenSeaOrderKind Kind { get; private set; }
        internal OrderType Order { get; private set; }
        internal MissionObjectId[] Ships { get; private set; }
        internal MissionObjectId TargetShip { get; private set; }
        internal int TargetAgent { get; private set; }
        // The deployment ship order reuses this integer slot for a formation index.
        internal int DestinationFormation => TargetAgent;
        internal Vec3 Position { get; private set; }
        internal Vec3 SecondPosition { get; private set; }
        internal int[] Crew { get; private set; } = Array.Empty<int>();
        internal bool IsCrewTransfer => Kind == CoopOpenSeaOrderKind.DeploymentCrew ||
            Kind == CoopOpenSeaOrderKind.DeploymentAssignFighter || Kind == CoopOpenSeaOrderKind.DeploymentAssignTroopType;
        internal bool IsCrewPool => Kind >= CoopOpenSeaOrderKind.DeploymentUnseatShip && Kind <= CoopOpenSeaOrderKind.DeploymentSeatRest;
        internal bool HasCrewList => IsCrewTransfer || Kind == CoopOpenSeaOrderKind.DeploymentUnseatCrew ||
            Kind == CoopOpenSeaOrderKind.DeploymentSeatCrew;
        internal bool IsDeploymentManagement => Kind >= CoopOpenSeaOrderKind.DeploymentCaptain && Kind <= CoopOpenSeaOrderKind.DeploymentSeatRest;
        internal bool IsPlacement => Kind == CoopOpenSeaOrderKind.Position || Kind == CoopOpenSeaOrderKind.TwoPositions;

        internal bool IsValid() => Guid.TryParseExact(OpeningId, "N", out _) && OwnerIndex >= 0 && Sequence > 0 &&
            Ships != null && Ships.Length > 0 && Ships.Length <= MaxSelectedShips &&
            Ships.All(IsShipId) && Ships.Distinct().Count() == Ships.Length && Supports(Kind, Order) &&
            IsFinitePosition(Position) && IsFinitePosition(SecondPosition) && HasValidTarget() &&
            (HasCrewList ?
                Crew.Length > 0 && Crew.Length <= (Kind == CoopOpenSeaOrderKind.DeploymentAssignFighter ? 1 : MaxCrewTransfer) &&
                Crew.All(index => index >= 0) &&
                Crew.Distinct().Count() == Crew.Length : Crew.Length == 0);

        private bool HasValidTarget()
        {
            switch (Kind)
            {
                case CoopOpenSeaOrderKind.Formation:
                    return IsShipId(TargetShip) && TargetAgent == -1;
                case CoopOpenSeaOrderKind.Agent:
                    return TargetShip.Id == -1 && TargetAgent >= 0;
                case CoopOpenSeaOrderKind.DeploymentCaptain:
                    return Ships.Length == 1 && (TargetAgent == -1 ? TargetShip.Id == -1 : TargetAgent >= 0 && IsShipId(TargetShip));
                case CoopOpenSeaOrderKind.DeploymentShip:
                    return Ships.Length == 1 && DestinationFormation >= 0 &&
                        DestinationFormation < (int)FormationClass.NumberOfRegularFormations &&
                        (TargetShip.Id == -1 || (IsShipId(TargetShip) && TargetShip != Ships[0]));
                case CoopOpenSeaOrderKind.DeploymentCrew:
                case CoopOpenSeaOrderKind.DeploymentAssignFighter:
                case CoopOpenSeaOrderKind.DeploymentAssignTroopType:
                    return Ships.Length == 1 && IsShipId(TargetShip) && TargetShip != Ships[0] && TargetAgent == -1;
                case CoopOpenSeaOrderKind.DeploymentReserveCrew:
                case CoopOpenSeaOrderKind.DeploymentReleaseCrew:
                case CoopOpenSeaOrderKind.DeploymentAutoPlace:
                case CoopOpenSeaOrderKind.DeploymentReserveShip:
                case CoopOpenSeaOrderKind.DeploymentRestoreShip:
                    return Ships.Length == 1 && TargetShip.Id == -1 && TargetAgent == -1;
                case CoopOpenSeaOrderKind.DeploymentUnseatCrew:
                case CoopOpenSeaOrderKind.DeploymentSeatCrew:
                case CoopOpenSeaOrderKind.DeploymentSeatRest:
                    return Ships.Length == 1 && TargetShip.Id == -1 && TargetAgent == -1;
                // The integer slot says whether one ship (0) or the whole fleet (1) is emptied.
                case CoopOpenSeaOrderKind.DeploymentUnseatShip:
                case CoopOpenSeaOrderKind.DeploymentSetCrewLock:
                    return Ships.Length == 1 && TargetShip.Id == -1 && (TargetAgent == 0 || TargetAgent == 1);
                default:
                    return TargetShip.Id == -1 && TargetAgent == -1;
            }
        }

        private static bool IsShipId(MissionObjectId id) => id.CreatedAtRuntime && id.Id >= 0;
        internal static bool IsFinitePosition(Vec3 p) => !float.IsNaN(p.x) && !float.IsInfinity(p.x) &&
            !float.IsNaN(p.y) && !float.IsInfinity(p.y) && !float.IsNaN(p.z) && !float.IsInfinity(p.z);

        internal static bool Supports(CoopOpenSeaOrderKind kind, OrderType order)
        {
            switch (kind)
            {
                case CoopOpenSeaOrderKind.Simple:
                    return order == OrderType.Charge || order == OrderType.StandYourGround || order == OrderType.FollowMe ||
                        order == OrderType.Mount || order == OrderType.Dismount ||
                        (order >= OrderType.Retreat && order <= OrderType.LookAtEnemy && order != OrderType.LookAtDirection) ||
                        (order >= OrderType.ArrangementLine && order <= OrderType.ArrangementScatter) ||
                        (order >= OrderType.FormDeep && order <= OrderType.AIControlOff);
                case CoopOpenSeaOrderKind.Position: return order == OrderType.Move || order == OrderType.LookAtDirection;
                case CoopOpenSeaOrderKind.TwoPositions:
                    return order == OrderType.MoveToLineSegment || order == OrderType.MoveToLineSegmentWithHorizontalLayout;
                case CoopOpenSeaOrderKind.Formation:
                    return order == OrderType.Charge || order == OrderType.Advance || order == OrderType.Dismount;
                case CoopOpenSeaOrderKind.Agent: return order == OrderType.FollowMe;
                case CoopOpenSeaOrderKind.DeploymentCaptain: return order == OrderType.Transfer;
                case CoopOpenSeaOrderKind.DeploymentShip:
                case CoopOpenSeaOrderKind.DeploymentAssignFighter:
                case CoopOpenSeaOrderKind.DeploymentAssignTroopType:
                case CoopOpenSeaOrderKind.DeploymentReserveCrew:
                case CoopOpenSeaOrderKind.DeploymentReleaseCrew:
                case CoopOpenSeaOrderKind.DeploymentAutoPlace:
                case CoopOpenSeaOrderKind.DeploymentReserveShip:
                case CoopOpenSeaOrderKind.DeploymentRestoreShip:
                case CoopOpenSeaOrderKind.DeploymentSetCrewLock:
                case CoopOpenSeaOrderKind.DeploymentUnseatShip:
                case CoopOpenSeaOrderKind.DeploymentUnseatCrew:
                case CoopOpenSeaOrderKind.DeploymentSeatCrew:
                case CoopOpenSeaOrderKind.DeploymentSeatRest:
                case CoopOpenSeaOrderKind.DeploymentCrew: return order == OrderType.Transfer;
                default: return false;
            }
        }

        protected override bool OnRead()
        {
            bool valid = true;
            OpeningId = ReadStringFromPacket(ref valid);
            OwnerIndex = ReadIntFromPacket(IdRange, ref valid);
            Sequence = ReadIntFromPacket(SequenceRange, ref valid);
            Kind = (CoopOpenSeaOrderKind)ReadIntFromPacket(KindRange, ref valid);
            Order = (OrderType)ReadIntFromPacket(OrderRange, ref valid);
            int count = ReadIntFromPacket(CountRange, ref valid);
            // Bounded allocation even if a failing reader supplies an invalid count.
            Ships = new MissionObjectId[Math.Max(0, Math.Min(MaxSelectedShips, count))];
            for (int i = 0; i < Ships.Length; i++) Ships[i] = ReadMissionObjectIdFromPacket(ref valid);
            TargetShip = ReadMissionObjectIdFromPacket(ref valid);
            TargetAgent = ReadIntFromPacket(IdRange, ref valid);
            Position = ReadVec3FromPacket(CompressionBasic.PositionCompressionInfo, ref valid);
            SecondPosition = ReadVec3FromPacket(CompressionBasic.PositionCompressionInfo, ref valid);
            if (HasCrewList)
            {
                int crewCount = ReadIntFromPacket(CrewCountRange, ref valid);
                Crew = new int[Math.Max(0, Math.Min(MaxCrewTransfer, crewCount))];
                for (int i = 0; i < Crew.Length; i++) Crew[i] = ReadIntFromPacket(IdRange, ref valid);
                valid &= crewCount == Crew.Length;
            }
            return valid && count == Ships.Length && IsValid();
        }

        protected override void OnWrite()
        {
            WriteStringToPacket(OpeningId);
            WriteIntToPacket(OwnerIndex, IdRange);
            WriteIntToPacket(Sequence, SequenceRange);
            WriteIntToPacket((int)Kind, KindRange);
            WriteIntToPacket((int)Order, OrderRange);
            WriteIntToPacket(Ships.Length, CountRange);
            foreach (var id in Ships) WriteMissionObjectIdToPacket(id);
            WriteMissionObjectIdToPacket(TargetShip);
            WriteIntToPacket(TargetAgent, IdRange);
            WriteVec3ToPacket(Position, CompressionBasic.PositionCompressionInfo);
            WriteVec3ToPacket(SecondPosition, CompressionBasic.PositionCompressionInfo);
            if (HasCrewList)
            {
                WriteIntToPacket(Crew.Length, CrewCountRange);
                foreach (int index in Crew) WriteIntToPacket(index, IdRange);
            }
        }

        protected override MultiplayerMessageFilter OnGetLogFilter() => MultiplayerMessageFilter.Mission;
        protected override string OnGetLogFormat() => "Owned naval order";
    }
}
