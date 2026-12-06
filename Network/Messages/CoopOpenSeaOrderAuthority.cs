using System;
using System.Linq;
using CoopSpectator.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace CoopSpectator.Network.Messages
{
    // Presentation authority originates only from the server's current crew
    // ledger. Commands remain independently validated by the server receiver.
    [DefineGameNetworkMessageTypeForMod(GameNetworkMessageSendType.FromServer)]
    public sealed class CoopOpenSeaOrderAuthority : GameNetworkMessage
    {
        private static readonly CompressionInfo.Integer IndexRange = new CompressionInfo.Integer(-1, int.MaxValue, true);
        private static readonly CompressionInfo.Integer RevisionRange = new CompressionInfo.Integer(0, int.MaxValue, true);
        private static readonly CompressionInfo.Integer SideRange = new CompressionInfo.Integer(-1, 1, true);
        private static readonly CompressionInfo.Integer RoleRange = new CompressionInfo.Integer(0, 3, true);
        private static readonly CompressionInfo.Integer FormationRange = new CompressionInfo.Integer(0, 63, true);
        private static readonly CompressionInfo.Integer CountRange = new CompressionInfo.Integer(0, 64, true);
        private static readonly CompressionInfo.Integer PhaseRange = new CompressionInfo.Integer(0, 70, true);
        private const int MaxBoundaryPoints = 128;
        private static readonly CompressionInfo.Integer BoundaryRange = new CompressionInfo.Integer(0, MaxBoundaryPoints, true);

        public CoopOpenSeaOrderAuthority() { }
        internal CoopOpenSeaOrderAuthority(string opening, int revision, int ownerIndex, string entry,
            BattleSideEnum side, int role, int[] formations)
            : this(opening, revision, ownerIndex, entry, side, role, formations, CoopBattlePhase.BattleActive) { }

        internal CoopOpenSeaOrderAuthority(string opening, int revision, int ownerIndex, string entry,
            BattleSideEnum side, int role, int[] formations, CoopBattlePhase phase, Vec2[][] boundaries = null)
        {
            OpeningId = opening; Revision = revision; OwnerIndex = ownerIndex;
            EntryId = entry ?? string.Empty; Side = side; Role = role;
            Formations = formations ?? Array.Empty<int>();
            Phase = phase;
            Boundaries = boundaries ?? Array.Empty<Vec2[]>();
        }

        internal string OpeningId { get; private set; }
        internal int Revision { get; private set; }
        internal int OwnerIndex { get; private set; }
        internal string EntryId { get; private set; }
        internal BattleSideEnum Side { get; private set; }
        internal int Role { get; private set; } // 0 revoked, 1 campaign commander, 2 delegated captain.
        internal int[] Formations { get; private set; }
        internal CoopBattlePhase Phase { get; private set; }
        internal Vec2[][] Boundaries { get; private set; } = Array.Empty<Vec2[]>();

        internal bool IsValid() => Guid.TryParseExact(OpeningId, "N", out _) && Revision > 0 &&
            Formations != null && Formations.Length <= 64 && EntryId != null && EntryId.Length <= 256 &&
            AreBoundariesValid(Boundaries) && (Boundaries.Length == 0 || (Role == 1 && Phase == CoopBattlePhase.Deployment)) &&
            (Phase == CoopBattlePhase.Loading || Phase == CoopBattlePhase.Deployment ||
                Phase == CoopBattlePhase.BattleActive || Phase == CoopBattlePhase.BattleEnded) &&
            (Role == 0 ? OwnerIndex == -1 && EntryId.Length == 0 && Side == BattleSideEnum.None && Formations.Length == 0 :
                (Role == 1 || Role == 2) && (Phase == CoopBattlePhase.Deployment || Phase == CoopBattlePhase.BattleActive) &&
                OwnerIndex >= 0 && !string.IsNullOrWhiteSpace(EntryId) &&
                (Side == BattleSideEnum.Attacker || Side == BattleSideEnum.Defender) && Formations.Length > 0 &&
                Formations.All(index => index >= 0 && index < (int)FormationClass.NumberOfRegularFormations) &&
                Formations.Distinct().Count() == Formations.Length);

        internal static bool AreBoundariesValid(Vec2[][] boundaries) => boundaries != null && boundaries.Length <= MaxBoundaryPoints / 3 &&
            boundaries.All(points => points != null && points.Length >= 3 && points.Length <= MaxBoundaryPoints &&
                points.All(point => !float.IsNaN(point.x) && !float.IsInfinity(point.x) &&
                    !float.IsNaN(point.y) && !float.IsInfinity(point.y))) &&
            boundaries.Sum(points => points.Length) <= MaxBoundaryPoints;

        protected override bool OnRead()
        {
            bool valid = true;
            OpeningId = ReadStringFromPacket(ref valid);
            Revision = ReadIntFromPacket(RevisionRange, ref valid);
            OwnerIndex = ReadIntFromPacket(IndexRange, ref valid);
            EntryId = ReadStringFromPacket(ref valid);
            Side = (BattleSideEnum)ReadIntFromPacket(SideRange, ref valid);
            Role = ReadIntFromPacket(RoleRange, ref valid);
            Phase = (CoopBattlePhase)ReadIntFromPacket(PhaseRange, ref valid);
            int count = ReadIntFromPacket(CountRange, ref valid);
            Formations = new int[Math.Max(0, Math.Min(64, count))];
            for (int i = 0; i < Formations.Length; i++) Formations[i] = ReadIntFromPacket(FormationRange, ref valid);
            int polygonCount = ReadIntFromPacket(BoundaryRange, ref valid);
            if (!valid || polygonCount > MaxBoundaryPoints / 3) return false;
            Boundaries = new Vec2[polygonCount][];
            int total = 0;
            for (int i = 0; i < Boundaries.Length; i++)
            {
                int pointCount = ReadIntFromPacket(BoundaryRange, ref valid);
                if (!valid || pointCount < 3 || pointCount > MaxBoundaryPoints - total) return false;
                total += pointCount;
                var points = new Vec2[pointCount];
                for (int j = 0; j < points.Length; j++)
                    points[j] = ReadVec3FromPacket(CompressionBasic.PositionCompressionInfo, ref valid).AsVec2;
                Boundaries[i] = points;
            }
            return valid && count == Formations.Length && IsValid();
        }

        protected override void OnWrite()
        {
            WriteStringToPacket(OpeningId);
            WriteIntToPacket(Revision, RevisionRange);
            WriteIntToPacket(OwnerIndex, IndexRange);
            WriteStringToPacket(EntryId);
            WriteIntToPacket((int)Side, SideRange);
            WriteIntToPacket(Role, RoleRange);
            WriteIntToPacket((int)Phase, PhaseRange);
            WriteIntToPacket(Formations.Length, CountRange);
            foreach (int index in Formations) WriteIntToPacket(index, FormationRange);
            WriteIntToPacket(Boundaries.Length, BoundaryRange);
            foreach (var points in Boundaries)
            {
                WriteIntToPacket(points.Length, BoundaryRange);
                foreach (var point in points) WriteVec3ToPacket(new Vec3(point, 0f), CompressionBasic.PositionCompressionInfo);
            }
        }

        protected override MultiplayerMessageFilter OnGetLogFilter() => MultiplayerMessageFilter.Mission;
        protected override string OnGetLogFormat() => "Owned naval order authority";
    }
}
