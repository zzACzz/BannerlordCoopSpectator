using System;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace CoopSpectator.Network.Messages
{
    internal enum CoopTournamentAction
    {
        SelectTeam,
        Fight,
        Watch,
        Close,
        SelectSeat,
        SkipRound,
        SkipAll,
        Leave,
        PlaceBet
    }

    [DefineGameNetworkMessageTypeForMod(GameNetworkMessageSendType.FromClient)]
    public sealed class CoopTournamentCommandMessage : GameNetworkMessage
    {
        private static readonly CompressionInfo.Integer ActionRange = new CompressionInfo.Integer(0, 8, true);
        private static readonly CompressionInfo.Integer MatchRange = new CompressionInfo.Integer(1, 15, true);
        private static readonly CompressionInfo.Integer TeamRange = new CompressionInfo.Integer(-1, 65535, true);

        public CoopTournamentCommandMessage() { }
        internal CoopTournamentCommandMessage(CoopTournamentAction action, int match, int team)
        {
            Action = action;
            Match = match;
            Team = team;
        }

        internal CoopTournamentAction Action { get; private set; }
        internal int Match { get; private set; }
        internal int Team { get; private set; }

        protected override bool OnRead()
        {
            bool valid = true;
            Action = (CoopTournamentAction)ReadIntFromPacket(ActionRange, ref valid);
            Match = ReadIntFromPacket(MatchRange, ref valid);
            Team = ReadIntFromPacket(TeamRange, ref valid);
            // Team carries a participant id (1..16) for SelectSeat, an amount for PlaceBet, a team index otherwise.
            return valid && Match >= 1 && Match <= 15 &&
                Action >= CoopTournamentAction.SelectTeam && Action <= CoopTournamentAction.PlaceBet &&
                (Action == CoopTournamentAction.SelectSeat ? Team >= 1 && Team <= 16 :
                    Action == CoopTournamentAction.PlaceBet ? Team >= 1 && Team <= 65535 : Team >= -1 && Team <= 3);
        }

        protected override void OnWrite()
        {
            WriteIntToPacket((int)Action, ActionRange);
            WriteIntToPacket(Match, MatchRange);
            WriteIntToPacket(Team, TeamRange);
        }

        protected override MultiplayerMessageFilter OnGetLogFilter() => MultiplayerMessageFilter.Mission;
        protected override string OnGetLogFormat() => "Coop tournament command " + Action;
    }

    [DefineGameNetworkMessageTypeForMod(GameNetworkMessageSendType.FromServer)]
    public sealed class CoopTournamentMenuChunkMessage : GameNetworkMessage
    {
        internal const int ChunkBytes = 256;
        internal const int MaxChunks = 96;
        internal const int MenuKind = 0;
        // The spawned fighter's combat profile, sent only to the peer that controls it.
        internal const int FighterProfileKind = 1;
        // Townsfolk looks for the stands, sent once to every joining client.
        internal const int AudienceKind = 2;
        private static readonly CompressionInfo.Integer KindRange = new CompressionInfo.Integer(0, 2, true);
        private static readonly CompressionInfo.Integer RevisionRange = new CompressionInfo.Integer(1, int.MaxValue, true);
        private static readonly CompressionInfo.Integer ChunkRange = new CompressionInfo.Integer(0, MaxChunks, true);

        public CoopTournamentMenuChunkMessage() { }
        internal CoopTournamentMenuChunkMessage(int kind, int revision, int index, int count, byte[] bytes, int length)
        {
            Kind = kind;
            Revision = revision;
            Index = index;
            Count = count;
            Data = new byte[length];
            Buffer.BlockCopy(bytes, index * ChunkBytes, Data, 0, length);
        }

        internal int Kind { get; private set; }
        internal int Revision { get; private set; }
        internal int Index { get; private set; }
        internal int Count { get; private set; }
        internal byte[] Data { get; private set; }

        protected override bool OnRead()
        {
            bool valid = true;
            Kind = ReadIntFromPacket(KindRange, ref valid);
            Revision = ReadIntFromPacket(RevisionRange, ref valid);
            Index = ReadIntFromPacket(ChunkRange, ref valid);
            Count = ReadIntFromPacket(ChunkRange, ref valid);
            var buffer = new byte[ChunkBytes];
            int length = ReadByteArrayFromPacket(buffer, 0, buffer.Length, ref valid);
            if (!valid || Revision <= 0 || Count < 1 || Count > MaxChunks || Index < 0 ||
                Index >= Count || length < 1 || length > ChunkBytes)
                return false;
            Data = new byte[length];
            Buffer.BlockCopy(buffer, 0, Data, 0, length);
            return true;
        }

        protected override void OnWrite()
        {
            WriteIntToPacket(Kind, KindRange);
            WriteIntToPacket(Revision, RevisionRange);
            WriteIntToPacket(Index, ChunkRange);
            WriteIntToPacket(Count, ChunkRange);
            WriteByteArrayToPacket(Data, 0, Data.Length);
        }

        protected override MultiplayerMessageFilter OnGetLogFilter() => MultiplayerMessageFilter.Mission;
        protected override string OnGetLogFormat() => "Coop tournament chunk kind " + Kind + " revision " + Revision;
    }
}
