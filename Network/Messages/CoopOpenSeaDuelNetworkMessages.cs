using System;
using System.Collections.Generic;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;
using CoopSpectator.Infrastructure;

namespace CoopSpectator.Network.Messages
{
    [DefineGameNetworkMessageTypeForMod(GameNetworkMessageSendType.FromClient)]
    public sealed class CoopOpenSeaHelmInput : GameNetworkMessage
    {
        private static readonly CompressionInfo.Integer Axis = new CompressionInfo.Integer(-1, 2, true);
        private static readonly CompressionInfo.Integer Level = new CompressionInfo.Integer(0, 2, true);
        private static readonly CompressionInfo.Integer RudderRange = new CompressionInfo.Integer(-10000, 10000, true);
        private static readonly CompressionInfo.Integer RevisionRange = new CompressionInfo.Integer(0, int.MaxValue, true);

        public CoopOpenSeaHelmInput() { }

        internal CoopOpenSeaHelmInput(string openingId, MissionObjectId objectId, int controlRevision,
            int lateral, int longitudinal, int doubleTap, float rudder, int sail, int oarsmen, bool board)
        {
            OpeningId = openingId;
            ObjectId = objectId;
            ControlRevision = controlRevision;
            Lateral = lateral;
            Longitudinal = longitudinal;
            DoubleTap = doubleTap;
            Rudder = rudder;
            Sail = sail;
            Oarsmen = oarsmen;
            Board = board;
            if (!IsValid()) throw new ArgumentException("Invalid native naval input.");
        }

        internal string OpeningId { get; private set; }
        internal MissionObjectId ObjectId { get; private set; }
        internal int ControlRevision { get; private set; }
        internal int Lateral { get; private set; }
        internal int Longitudinal { get; private set; }
        internal int DoubleTap { get; private set; }
        internal float Rudder { get; private set; }
        internal int Sail { get; private set; }
        internal int Oarsmen { get; private set; }
        internal bool Board { get; private set; }

        internal bool IsValid() => Guid.TryParseExact(OpeningId, "N", out _) && ObjectId.CreatedAtRuntime &&
            ObjectId.Id >= 0 && ControlRevision >= 0 && Lateral >= -1 && Lateral <= 2 &&
            Longitudinal >= -1 && Longitudinal <= 2 && DoubleTap >= -1 && DoubleTap <= 2 &&
            !float.IsNaN(Rudder) && Rudder >= -1f && Rudder <= 1f && Sail >= 0 && Sail <= 2 && Oarsmen >= 0 && Oarsmen <= 2;

        internal bool MatchesShip(MissionObjectId ship, int minimumRevision) =>
            IsValid() && ObjectId == ship && ControlRevision >= minimumRevision;

        protected override bool OnRead()
        {
            bool valid = true;
            OpeningId = ReadStringFromPacket(ref valid);
            ObjectId = ReadMissionObjectIdFromPacket(ref valid);
            ControlRevision = ReadIntFromPacket(RevisionRange, ref valid);
            Lateral = ReadIntFromPacket(Axis, ref valid);
            Longitudinal = ReadIntFromPacket(Axis, ref valid);
            DoubleTap = ReadIntFromPacket(Axis, ref valid);
            Rudder = ReadIntFromPacket(RudderRange, ref valid) / 10000f;
            Sail = ReadIntFromPacket(Level, ref valid);
            Oarsmen = ReadIntFromPacket(Level, ref valid);
            Board = ReadBoolFromPacket(ref valid);
            return valid && IsValid();
        }

        protected override void OnWrite()
        {
            WriteStringToPacket(OpeningId);
            WriteMissionObjectIdToPacket(ObjectId);
            WriteIntToPacket(ControlRevision, RevisionRange);
            WriteIntToPacket(Lateral, Axis);
            WriteIntToPacket(Longitudinal, Axis);
            WriteIntToPacket(DoubleTap, Axis);
            WriteIntToPacket((int)Math.Round(Rudder * 10000f), RudderRange);
            WriteIntToPacket(Sail, Level);
            WriteIntToPacket(Oarsmen, Level);
            WriteBoolToPacket(Board);
        }

        protected override MultiplayerMessageFilter OnGetLogFilter() => MultiplayerMessageFilter.MissionObjectsDetailed;
        protected override string OnGetLogFormat() => "Open sea helm input";
    }

    [DefineGameNetworkMessageTypeForMod(GameNetworkMessageSendType.FromClient)]
    public sealed class CoopOpenSeaReplicasReady : GameNetworkMessage
    {
        public CoopOpenSeaReplicasReady() { }

        internal CoopOpenSeaReplicasReady(string openingId) => OpeningId = openingId;

        internal string OpeningId { get; private set; }

        protected override bool OnRead()
        {
            bool valid = true;
            OpeningId = ReadStringFromPacket(ref valid);
            return valid && Guid.TryParseExact(OpeningId, "N", out _);
        }

        protected override void OnWrite() => WriteStringToPacket(OpeningId);
        protected override MultiplayerMessageFilter OnGetLogFilter() => MultiplayerMessageFilter.Mission;
        protected override string OnGetLogFormat() => "Open sea ship replicas ready";
    }

    internal readonly struct CoopOpenSeaBridgeLink
    {
        internal readonly MissionObjectId Ship;
        internal readonly int Source;
        internal readonly int Target;

        internal CoopOpenSeaBridgeLink(MissionObjectId ship, int source, int target)
        {
            Ship = ship;
            Source = source;
            Target = target;
        }
    }

    [DefineGameNetworkMessageTypeForMod(GameNetworkMessageSendType.FromServer)]
    public sealed class CoopOpenSeaDuelManifestChunk : GameNetworkMessage
    {
        internal const int ChunkBytes = 512;
        internal const int MaxChunks = CoopOpenSeaDuelManifest.MaxBytes / ChunkBytes;
        private static readonly CompressionInfo.Integer ChunkNumber = new CompressionInfo.Integer(0, MaxChunks, true);

        public CoopOpenSeaDuelManifestChunk() { }

        internal CoopOpenSeaDuelManifestChunk(string openingId, int index, int count, byte[] data)
        {
            OpeningId = openingId;
            Index = index;
            Count = count;
            Data = data;
        }

        internal string OpeningId { get; private set; }
        internal int Index { get; private set; }
        internal int Count { get; private set; }
        internal byte[] Data { get; private set; }

        protected override bool OnRead()
        {
            bool valid = true;
            OpeningId = ReadStringFromPacket(ref valid);
            Index = ReadIntFromPacket(ChunkNumber, ref valid);
            Count = ReadIntFromPacket(ChunkNumber, ref valid);
            var buffer = new byte[ChunkBytes];
            int length = ReadByteArrayFromPacket(buffer, 0, buffer.Length, ref valid);
            if (!valid || !Guid.TryParseExact(OpeningId, "N", out _) || Count <= 0 ||
                Index < 0 || Index >= Count || length <= 0 || length > ChunkBytes ||
                (Index < Count - 1 && length != ChunkBytes))
                return false;
            Array.Resize(ref buffer, length);
            Data = buffer;
            return true;
        }

        protected override void OnWrite()
        {
            WriteStringToPacket(OpeningId);
            WriteIntToPacket(Index, ChunkNumber);
            WriteIntToPacket(Count, ChunkNumber);
            WriteByteArrayToPacket(Data, 0, Data.Length);
        }

        protected override MultiplayerMessageFilter OnGetLogFilter() => MultiplayerMessageFilter.Mission;
        protected override string OnGetLogFormat() => "Open sea ship manifest fragment";
    }

    [DefineGameNetworkMessageTypeForMod(GameNetworkMessageSendType.FromServer)]
    public sealed class CoopOpenSeaShipUpdate : GameNetworkMessage
    {
        private static readonly CompressionInfo.Integer RevisionRange = new CompressionInfo.Integer(1, int.MaxValue, true);
        private static readonly CompressionInfo.Integer RatioRange = new CompressionInfo.Integer(0, 10000, true);
        private static readonly CompressionInfo.Integer DeckOffsetRange = new CompressionInfo.Integer(0, 49, true);
        private static readonly CompressionInfo.Integer ControlRevisionRange = new CompressionInfo.Integer(0, int.MaxValue, true);
        private static readonly CompressionInfo.Integer ControlLevelRange = new CompressionInfo.Integer(0, 2, true);

        public CoopOpenSeaShipUpdate() { }

        internal CoopOpenSeaShipUpdate(MissionObjectId objectId, int revision, MatrixFrame frame, float hull, float sail,
            bool piloted, CoopOpenSeaBridgeLink[] bridges, int controlRevision, int sailInput, int oarsmen, bool oarsLocked)
        {
            ObjectId = objectId;
            Revision = revision;
            Frame = frame;
            Hull = hull;
            Sail = sail;
            Piloted = piloted;
            Bridges = bridges;
            ControlRevision = controlRevision;
            SailInput = sailInput;
            Oarsmen = oarsmen;
            OarsLocked = oarsLocked;
        }

        internal MissionObjectId ObjectId { get; private set; }
        internal int Revision { get; private set; }
        internal MatrixFrame Frame { get; private set; }
        internal float Hull { get; private set; }
        internal float Sail { get; private set; }
        internal bool Piloted { get; private set; }
        internal CoopOpenSeaBridgeLink[] Bridges { get; private set; }
        internal int ControlRevision { get; private set; }
        internal int SailInput { get; private set; }
        internal int Oarsmen { get; private set; }
        internal bool OarsLocked { get; private set; }

        protected override bool OnRead()
        {
            bool valid = true;
            ObjectId = ReadMissionObjectIdFromPacket(ref valid);
            Revision = ReadIntFromPacket(RevisionRange, ref valid);
            Frame = ReadMatrixFrameFromPacket(ref valid);
            Hull = ReadIntFromPacket(RatioRange, ref valid) / 10000f;
            Sail = ReadIntFromPacket(RatioRange, ref valid) / 10000f;
            Piloted = ReadBoolFromPacket(ref valid);
            ControlRevision = ReadIntFromPacket(ControlRevisionRange, ref valid);
            SailInput = ReadIntFromPacket(ControlLevelRange, ref valid);
            Oarsmen = ReadIntFromPacket(ControlLevelRange, ref valid);
            OarsLocked = ReadBoolFromPacket(ref valid);
            int count = ReadIntFromPacket(DeckOffsetRange, ref valid);
            if (!valid || count < 0 || count > 49)
                return false;
            // The engine reads its end marker even when OnRead rejects a message.
            // Mission-over IDs become null; still consume the entire bounded payload.
            bool contentValid = ObjectId.CreatedAtRuntime && ObjectId.Id >= 0 && Revision > 0 &&
                ControlRevision >= 0 && SailInput >= 0 && SailInput <= 2 && Oarsmen >= 0 && Oarsmen <= 2;
            Bridges = new CoopOpenSeaBridgeLink[count];
            var sourceOffsets = new HashSet<int>();
            for (int index = 0; index < count; index++)
            {
                var targetShip = ReadMissionObjectIdFromPacket(ref valid);
                int source = ReadIntFromPacket(DeckOffsetRange, ref valid);
                int target = ReadIntFromPacket(DeckOffsetRange, ref valid);
                if (!valid || !targetShip.CreatedAtRuntime || targetShip.Id < 0 || targetShip == ObjectId ||
                    source <= 0 || source > 49 || target <= 0 || target > 49 || !sourceOffsets.Add(source))
                    contentValid = false;
                Bridges[index] = new CoopOpenSeaBridgeLink(targetShip, source, target);
            }
            return valid && contentValid;
        }

        protected override void OnWrite()
        {
            WriteMissionObjectIdToPacket(ObjectId);
            WriteIntToPacket(Revision, RevisionRange);
            WriteMatrixFrameToPacket(Frame);
            WriteIntToPacket((int)Math.Round(Hull * 10000f), RatioRange);
            WriteIntToPacket((int)Math.Round(Sail * 10000f), RatioRange);
            WriteBoolToPacket(Piloted);
            WriteIntToPacket(ControlRevision, ControlRevisionRange);
            WriteIntToPacket(SailInput, ControlLevelRange);
            WriteIntToPacket(Oarsmen, ControlLevelRange);
            WriteBoolToPacket(OarsLocked);
            WriteIntToPacket(Bridges.Length, DeckOffsetRange);
            foreach (var bridge in Bridges)
            {
                WriteMissionObjectIdToPacket(bridge.Ship);
                WriteIntToPacket(bridge.Source, DeckOffsetRange);
                WriteIntToPacket(bridge.Target, DeckOffsetRange);
            }
        }

        protected override MultiplayerMessageFilter OnGetLogFilter() => MultiplayerMessageFilter.MissionObjectsDetailed;
        protected override string OnGetLogFormat() => "Open sea ship state";
    }

    [DefineGameNetworkMessageTypeForMod(GameNetworkMessageSendType.FromServer)]
    public sealed class CoopOpenSeaVisualChunk : GameNetworkMessage
    {
        internal const int ChunkBytes = 512;
        internal const int MaxChunks = CoopOpenSeaShipVisualState.MaxBytes / ChunkBytes;
        private static readonly CompressionInfo.Integer RevisionRange = new CompressionInfo.Integer(1, int.MaxValue, true);
        private static readonly CompressionInfo.Integer ChunkRange = new CompressionInfo.Integer(0, MaxChunks, true);
        public CoopOpenSeaVisualChunk() { }

        internal CoopOpenSeaVisualChunk(string opening, MissionObjectId root, int revision, int index, int count, byte[] data)
        {
            OpeningId = opening; ObjectId = root; Revision = revision; Index = index; Count = count; Data = data;
            if (!IsValid()) throw new ArgumentException("Invalid naval visual fragment.");
        }

        internal string OpeningId { get; private set; }
        internal MissionObjectId ObjectId { get; private set; }
        internal int Revision { get; private set; }
        internal int Index { get; private set; }
        internal int Count { get; private set; }
        internal byte[] Data { get; private set; }

        internal bool IsValid() => Guid.TryParseExact(OpeningId, "N", out _) && ObjectId.CreatedAtRuntime &&
            ObjectId.Id >= 0 && Revision > 0 && Count > 0 && Count <= MaxChunks && Index >= 0 && Index < Count &&
            Data != null && Data.Length > 0 && Data.Length <= ChunkBytes && (Index == Count - 1 || Data.Length == ChunkBytes);

        protected override bool OnRead()
        {
            bool valid = true;
            OpeningId = ReadStringFromPacket(ref valid);
            ObjectId = ReadMissionObjectIdFromPacket(ref valid);
            Revision = ReadIntFromPacket(RevisionRange, ref valid);
            Index = ReadIntFromPacket(ChunkRange, ref valid);
            Count = ReadIntFromPacket(ChunkRange, ref valid);
            var bytes = new byte[ChunkBytes];
            int length = ReadByteArrayFromPacket(bytes, 0, bytes.Length, ref valid);
            if (!valid || length < 0 || length > bytes.Length) return false;
            Array.Resize(ref bytes, length); Data = bytes;
            return IsValid();
        }

        protected override void OnWrite()
        {
            WriteStringToPacket(OpeningId);
            WriteMissionObjectIdToPacket(ObjectId);
            WriteIntToPacket(Revision, RevisionRange);
            WriteIntToPacket(Index, ChunkRange);
            WriteIntToPacket(Count, ChunkRange);
            WriteByteArrayToPacket(Data, 0, Data.Length);
        }

        protected override MultiplayerMessageFilter OnGetLogFilter() => MultiplayerMessageFilter.MissionObjectsDetailed;
        protected override string OnGetLogFormat() => "Open sea authoritative visual fragment";
    }
}
