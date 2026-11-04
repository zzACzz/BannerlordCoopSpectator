using System;
using System.Collections.Generic;
using System.Linq;

namespace CoopSpectator.Infrastructure
{
    internal sealed class CoopTournamentSession
    {
        private readonly Dictionary<int, int> _reservedSeats = new Dictionary<int, int>();
        private readonly Dictionary<CoopTournamentMatch, int[]> _results = new Dictionary<CoopTournamentMatch, int[]>();
        private readonly HashSet<int> _alive = new HashSet<int>();
        private readonly Dictionary<int, int> _scores = new Dictionary<int, int>();
        private readonly List<int[]> _completedRemovals = new List<int[]>();
        private readonly List<int> _removals = new List<int>();
        private int _matchIndex;

        public CoopTournamentSession(CoopTournamentOpening opening)
        {
            if (opening?.IsValid() != true)
                throw new ArgumentException("Invalid tournament bracket.", nameof(opening));
            Opening = opening;
        }

        public CoopTournamentOpening Opening { get; }
        public int RoundIndex { get; private set; }
        public int MatchNumber { get; private set; } = 1;
        public bool Running { get; private set; }
        public int WinnerId { get; private set; }
        public int? HostEliminatedRound { get; private set; }
        public CoopTournamentMatch CurrentMatch => WinnerId == 0 ? Opening.Rounds[RoundIndex][_matchIndex] : null;

        public int SeatFor(int peer, bool host) => host
            ? (CurrentMatch?.ParticipantIds.Contains(Opening.HostParticipantId) == true ? Opening.HostParticipantId : 0)
            : (_reservedSeats.TryGetValue(peer, out int seat) ? seat : 0);

        public int FreeSeats(int teamIndex)
        {
            return CurrentMatch.Teams[teamIndex].ParticipantIds.Count(IsFree);
        }

        public bool TrySelectTeam(int matchNumber, int peer, bool host, int teamIndex)
        {
            if (matchNumber != MatchNumber || CurrentMatch == null || Running || host || teamIndex < -1)
                return false;
            if (teamIndex == -1)
                return _reservedSeats.Remove(peer);
            if (teamIndex >= CurrentMatch.Teams.Length)
                return false;

            int[] candidates = CurrentMatch.Teams[teamIndex].ParticipantIds;
            if (candidates.Contains(SeatFor(peer, false)))
                return false;

            int seat = candidates.FirstOrDefault(IsFree);
            if (seat == 0)
                return false;
            _reservedSeats[peer] = seat;
            return true;
        }

        private bool IsFree(int seat) => seat != Opening.HostParticipantId && !_reservedSeats.ContainsValue(seat);

        public bool Release(int peer) => _reservedSeats.Remove(peer);

        public bool TryStart(int matchNumber, bool host)
        {
            if (!host || matchNumber != MatchNumber || Running || CurrentMatch == null)
                return false;

            foreach (int id in CurrentMatch.ParticipantIds)
            {
                _scores.Add(id, 0);
                _alive.Add(id);
            }
            Running = true;
            return true;
        }

        public bool RemoveFighter(int participantId)
        {
            if (!Running || !_alive.Remove(participantId))
                return false;

            _removals.Add(participantId);
            CoopTournamentTeam[] teams = CurrentMatch.Teams;
            CoopTournamentTeam eliminated = teams.First(team => team.ParticipantIds.Contains(participantId));
            if (!eliminated.ParticipantIds.Any(_alive.Contains))
            {
                foreach (CoopTournamentTeam remaining in teams.Where(team => team.ParticipantIds.Any(_alive.Contains)))
                {
                    foreach (int id in remaining.ParticipantIds)
                        _scores[id]++;
                }
            }
            return teams.Count(team => team.ParticipantIds.Any(_alive.Contains)) <= 1;
        }

        public void Advance()
        {
            CoopTournamentMatch match = CurrentMatch;
            if (!Running || match.Teams.Count(team => team.ParticipantIds.Any(_alive.Contains)) > 1)
                throw new InvalidOperationException("The active match is still in progress.");
            int[] winners;
            if (match.QualifiesByTeamScore)
            {
                winners = match.Teams.OrderByDescending(team => team.ParticipantIds.Sum(id => _scores[id]))
                    .SelectMany(team => team.ParticipantIds.OrderByDescending(id => _scores[id]))
                    .Take(match.QualifyingParticipants).ToArray();
            }
            else
            {
                var best = new HashSet<int>(match.ParticipantIds.OrderByDescending(id => _scores[id])
                    .Take(match.QualifyingParticipants));
                // The native individual-score path passes winners on in participant order.
                winners = match.ParticipantIds.Where(best.Contains).ToArray();
            }

            _results.Add(match, winners);
            if (match.ParticipantIds.Contains(Opening.HostParticipantId) && !winners.Contains(Opening.HostParticipantId))
                HostEliminatedRound = RoundIndex;
            _completedRemovals.Add(_removals.ToArray());
            _removals.Clear();
            Running = false;
            _reservedSeats.Clear();
            _alive.Clear();
            _scores.Clear();
            if (RoundIndex == Opening.Rounds.Length - 1)
            {
                WinnerId = winners.Single();
                return;
            }

            QualifyForNextRound(match, winners);
            MatchNumber++;
            _matchIndex++;
            if (_matchIndex < Opening.Rounds[RoundIndex].Length)
                return;

            RoundIndex++;
            _matchIndex = 0;
        }

        internal CoopTournamentResult CreateResult()
        {
            if (WinnerId == 0)
                throw new InvalidOperationException("The tournament final has not finished.");
            return new CoopTournamentResult
            {
                OpeningId = Opening.OpeningId, CampaignId = Opening.CampaignId,
                ResultId = Opening.ResultId, WinnerId = WinnerId, Removals = _completedRemovals.ToArray()
            };
        }

        private void QualifyForNextRound(CoopTournamentMatch match, int[] winners)
        {
            foreach (int id in winners)
            {
                CoopTournamentMatch next = Opening.Rounds[RoundIndex + 1].First(candidate =>
                    candidate.Teams.Any(team => team.ParticipantIds.Length < team.Capacity));
                uint color = match.Teams.First(team => team.ParticipantIds.Contains(id)).Color;
                CoopTournamentTeam assigned = next.Teams.FirstOrDefault(team =>
                    team.Color == color && team.ParticipantIds.Length < team.Capacity)
                    ?? next.Teams.First(team => team.ParticipantIds.Length < team.Capacity);
                assigned.ParticipantIds = assigned.ParticipantIds.Concat(new[] { id }).ToArray();
                next.ParticipantIds = next.ParticipantIds.Concat(new[] { id }).ToArray();
            }
        }

        public string[] DescribeBracket()
        {
            var lines = new List<string>();
            for (int roundIndex = 0; roundIndex < Opening.Rounds.Length; roundIndex++)
            {
                CoopTournamentMatch[] matches = Opening.Rounds[roundIndex];
                for (int matchIndex = 0; matchIndex < matches.Length; matchIndex++)
                {
                    CoopTournamentMatch match = matches[matchIndex];
                    lines.Add("Round " + (roundIndex + 1) + " · Match " + (matchIndex + 1) +
                        (ReferenceEquals(match, CurrentMatch) ? "  ◀" : string.Empty));
                    if (match.ParticipantIds.Length == 0)
                        continue;
                    for (int index = 0; index < match.Teams.Length; index++)
                    {
                        int[] seats = match.Teams[index].ParticipantIds;
                        if (seats.Length != 0)
                            lines.Add("   Team " + (index + 1) + "   " + string.Join(", ", seats.Select(Name)));
                    }
                    if (_results.TryGetValue(match, out int[] winners))
                        lines.Add("   Qualified   " + string.Join(", ", winners.Select(Name)));
                }
            }
            return lines.ToArray();
        }

        public string Name(int id)
        {
            const int maxMenuNameLength = 48;
            string name = Opening.Participants[id - 1].Name;
            if (name.Length <= maxMenuNameLength)
                return name;
            int length = maxMenuNameLength - 1;
            if (char.IsHighSurrogate(name[length - 1]))
                length--;
            return name.Substring(0, length) + "…";
        }
    }
}
