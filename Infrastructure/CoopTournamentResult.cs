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
        // Each entry is { match number, amount }, in the order the host placed them.
        public int[][] Bets { get; set; }

        internal bool TryValidate(CoopTournamentOpening opening, out int? hostEliminatedRound) =>
            TryValidate(opening, out hostEliminatedRound, out _, out _);

        // stake: gold the hero wagered; payout: gold won, non-zero only if the hero's seat won.
        internal bool TryValidate(CoopTournamentOpening opening, out int? hostEliminatedRound, out int stake, out int payout)
        {
            hostEliminatedRound = null;
            stake = payout = 0;
            if (Bets == null || Bets.Length > 64 || Bets.Any(bet => bet?.Length != 2))
                return false;
            if (opening?.IsValid() != true || OpeningId != opening.OpeningId || CampaignId != opening.CampaignId ||
                ResultId != opening.ResultId || WinnerId < 1 || WinnerId > CoopTournamentOpening.ParticipantCount ||
                Removals?.Length != opening.Rounds.Sum(round => round.Length))
                return false;

            // Qualification mutates the bracket. Keep the protected opening pristine.
            var replay = new CoopTournamentSession(opening.CopyForReplay());
            int nextBet = 0;
            foreach (int[] removals in Removals)
            {
                // Bets are replayed under the same rules the server applied.
                while (nextBet < Bets.Length && Bets[nextBet][0] == replay.MatchNumber)
                    if (!replay.TryPlaceBet(replay.MatchNumber, true, Bets[nextBet++][1]))
                        return false;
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
            if (replay.WinnerId != WinnerId || nextBet != Bets.Length)
                return false;
            stake = replay.Betted;
            payout = replay.Expected;
            hostEliminatedRound = replay.HostEliminatedRound;
            return true;
        }
    }
}
