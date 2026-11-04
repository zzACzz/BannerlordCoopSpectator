using System.Linq;

namespace CoopSpectator.Infrastructure
{
    internal sealed class CoopTournamentResult
    {
        internal const string OpeningFile = "host_tournament_opening.json";
        internal const string ResultFile = "host_tournament_result.json";
        public string OpeningId { get; set; }
        public string CampaignId { get; set; }
        public string ResultId { get; set; }
        public int WinnerId { get; set; }
        public int[][] Removals { get; set; }

        internal bool TryValidate(CoopTournamentOpening opening, out int? hostEliminatedRound)
        {
            hostEliminatedRound = null;
            if (opening?.IsValid() != true || OpeningId != opening.OpeningId || CampaignId != opening.CampaignId ||
                ResultId != opening.ResultId || WinnerId < 1 || WinnerId > CoopTournamentOpening.ParticipantCount ||
                Removals?.Length != opening.Rounds.Sum(round => round.Length))
                return false;

            // Qualification mutates the bracket. Keep the protected opening pristine.
            var replay = new CoopTournamentSession(opening.CopyForReplay());
            foreach (int[] removals in Removals)
            {
                int[] seats = replay.CurrentMatch?.ParticipantIds;
                if (seats == null || removals == null || removals.Length == 0 || removals.Length > seats.Length ||
                    removals.Distinct().Count() != removals.Length || removals.Any(id => !seats.Contains(id)) ||
                    !replay.TryStart(replay.MatchNumber, host: true))
                    return false;

                bool ended = false;
                foreach (int id in removals)
                    ended = replay.RemoveFighter(id);
                if (!ended)
                    return false;
                replay.Advance();
            }
            if (replay.WinnerId != WinnerId)
                return false;
            hostEliminatedRound = replay.HostEliminatedRound;
            return true;
        }
    }
}
