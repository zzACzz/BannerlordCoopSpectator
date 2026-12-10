using System;
using System.Collections.Generic;
using System.Linq;

namespace CoopSpectator.Infrastructure
{
    internal sealed class CoopTournamentSeatState
    {
        public int Id;
        public int Team;
        public string Name;
        public bool IsHero;
        public int Owner;
    }

    internal sealed class CoopTournamentScreenTeam
    {
        public uint Color;
        public int Capacity;
        public int[] Ids;
    }

    // State follows the native TournamentMatchState: 0 unfinished, 1 current, 2 over, 3 active.
    internal sealed class CoopTournamentScreenMatch
    {
        public int State;
        public int[] Winners;
        public CoopTournamentScreenTeam[] Teams;
    }

    // Sent to the host only.
    internal sealed class CoopTournamentBetState
    {
        public float Odd;
        public int Betted;
        public int Expected;
        public int Gold;
        public int Maximum;
        public bool CanBet;
    }

    internal sealed class CoopTournamentScreenState
    {
        public int HeroId;
        public int Round;
        public int WinnerId;
        public string PrizeId;
        public string PrizeName;
        public string[] Names;
        public string[] Portraits;
        public string WinnerBody;
        public string WinnerArmor;
        public bool WinnerFemale;
        public CoopTournamentScreenMatch[][] Rounds;
    }

    internal sealed class CoopTournamentSession
    {
        private readonly Dictionary<int, int> _reservedSeats = new Dictionary<int, int>();
        private readonly Dictionary<CoopTournamentMatch, int[]> _results = new Dictionary<CoopTournamentMatch, int[]>();
        private readonly HashSet<int> _alive = new HashSet<int>();
        private readonly Dictionary<int, int> _scores = new Dictionary<int, int>();
        private readonly List<int[]> _completedRemovals = new List<int[]>();
        private readonly List<int> _removals = new List<int>();
        private readonly List<int[]> _bets = new List<int[]>();
        private int _matchIndex;
        private int _roundBetted;
        private bool _hostVacatedHeroSeat;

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

        // The campaign hero's seat belongs to the host by default. The host may
        // move to another seat or spectate; the hero seat then opens to guests or
        // a bot. Campaign rewards always follow the hero seat, never its driver.
        public int SeatFor(int peer, bool host)
        {
            if (_reservedSeats.TryGetValue(peer, out int seat))
                return seat;
            int hero = Opening.HostParticipantId;
            return host && !_hostVacatedHeroSeat && CurrentMatch?.ParticipantIds.Contains(hero) == true &&
                !_reservedSeats.ContainsValue(hero) ? hero : 0;
        }

        public int FreeSeats(int teamIndex)
        {
            return CurrentMatch.Teams[teamIndex].ParticipantIds.Count(IsFree);
        }

        public bool TrySelectTeam(int matchNumber, int peer, bool host, int teamIndex)
        {
            if (matchNumber != MatchNumber || CurrentMatch == null || Running || teamIndex < -1)
                return false;
            if (teamIndex == -1)
            {
                bool changed = _reservedSeats.Remove(peer);
                if (host && !_hostVacatedHeroSeat) { _hostVacatedHeroSeat = true; changed = true; }
                return changed;
            }
            if (teamIndex >= CurrentMatch.Teams.Length)
                return false;

            int[] candidates = CurrentMatch.Teams[teamIndex].ParticipantIds;
            if (candidates.Contains(SeatFor(peer, host)))
                return false;

            int hero = Opening.HostParticipantId;
            int seat = host && candidates.Contains(hero) && !_reservedSeats.ContainsValue(hero)
                ? hero : candidates.FirstOrDefault(IsFree);
            return seat != 0 && TrySelectSeat(matchNumber, peer, host, seat);
        }

        public bool TrySelectSeat(int matchNumber, int peer, bool host, int seat)
        {
            if (matchNumber != MatchNumber || CurrentMatch == null || Running ||
                !CurrentMatch.ParticipantIds.Contains(seat) || SeatFor(peer, host) == seat)
                return false;
            if (host && seat == Opening.HostParticipantId)
            {
                if (_reservedSeats.ContainsValue(seat))
                    return false;
                _reservedSeats.Remove(peer);
                _hostVacatedHeroSeat = false;
                return true;
            }
            if (!IsFree(seat))
                return false;
            _reservedSeats[peer] = seat;
            if (host)
                _hostVacatedHeroSeat = true;
            return true;
        }

        // Owner: 0 free, 1 taken by another player, 2 the asking player's seat.
        public CoopTournamentSeatState[] DescribeSeats(int peer, bool host)
        {
            if (CurrentMatch == null)
                return Array.Empty<CoopTournamentSeatState>();
            int own = SeatFor(peer, host);
            var seats = new List<CoopTournamentSeatState>();
            for (int team = 0; team < CurrentMatch.Teams.Length; team++)
                foreach (int id in CurrentMatch.Teams[team].ParticipantIds)
                    seats.Add(new CoopTournamentSeatState
                    {
                        Id = id, Team = team, Name = Name(id), IsHero = id == Opening.HostParticipantId,
                        Owner = id == own ? 2 : IsFree(id) ? 0 : 1
                    });
            return seats.ToArray();
        }

        public CoopTournamentScreenMatch[][] DescribeRounds()
        {
            CoopTournamentMatch current = CurrentMatch;
            return Opening.Rounds.Select(round => round.Select(match => new CoopTournamentScreenMatch
            {
                State = _results.ContainsKey(match) ? 2 : ReferenceEquals(match, current) ? (Running ? 3 : 1) : 0,
                Winners = _results.TryGetValue(match, out int[] winners) ? winners.ToArray() : Array.Empty<int>(),
                Teams = match.Teams.Select(team => new CoopTournamentScreenTeam
                {
                    Color = team.Color, Capacity = team.Capacity, Ids = team.ParticipantIds.ToArray()
                }).ToArray()
            }).ToArray()).ToArray();
        }

        private bool IsFree(int seat) => !_reservedSeats.ContainsValue(seat) &&
            (seat != Opening.HostParticipantId || _hostVacatedHeroSeat);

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

        public int Betted { get; private set; }
        // What the hero's seat wins if it takes the tournament; zero once it is eliminated.
        public int Expected { get; private set; }
        public int MaximumBetNow => HostEliminatedRound.HasValue || CurrentMatch == null ? 0 :
            Math.Max(0, Math.Min(Opening.MaximumBet - _roundBetted, Opening.HeroGold - Betted));
        // Native rule: bets are taken only right before a match the hero is in.
        public bool CanBet => !Running && HeroInCurrentMatch && MaximumBetNow > 0;

        public bool TryPlaceBet(int matchNumber, bool host, int amount)
        {
            if (!host || matchNumber != MatchNumber || !CanBet || amount < 1 || amount > MaximumBetNow || _bets.Count >= 64)
                return false;
            Betted += amount;
            _roundBetted += amount;
            Expected += (int)(BetOdd * amount);
            _bets.Add(new[] { matchNumber, amount });
            return true;
        }

        // Port of the native TournamentBehavior.CalculateBet for the current round.
        public float BetOdd
        {
            get
            {
                if (CurrentMatch == null || HostEliminatedRound.HasValue)
                    return 0f;
                int hero = Opening.HostParticipantId;
                int max = Opening.LeaderboardMax;
                CoopTournamentParticipant self = Opening.Participants[hero - 1];
                float own = 30f + self.Level + Math.Max(0, self.LeaderboardWins * 12 - max * 2);
                float all = 0f, mates = 0f, rivals = 0f;
                float Strength(int id)
                {
                    CoopTournamentParticipant fighter = Opening.Participants[id - 1];
                    return fighter.Level + Math.Max(0, fighter.LeaderboardWins * 8 - max * 2);
                }
                foreach (CoopTournamentMatch match in Opening.Rounds[RoundIndex])
                    foreach (CoopTournamentTeam team in match.Teams)
                    {
                        float sum = team.ParticipantIds.Where(id => id != hero).Sum(Strength);
                        if (team.ParticipantIds.Contains(hero))
                        {
                            mates = sum;
                            rivals += match.Teams.Where(other => !ReferenceEquals(other, team))
                                .SelectMany(other => other.ParticipantIds).Sum(Strength);
                        }
                        all += sum;
                    }
                float match1 = (mates + own) / (rivals + mates + own);
                float rest = own / (mates + own + 0.5f * (all - (mates + rivals)));
                float odd = (float)Math.Pow(1f / (match1 * rest), 0.75);
                odd = odd < 1.1f || float.IsNaN(odd) ? 1.1f : odd > 4f ? 4f : odd;
                return (int)(odd * 10f) / 10f;
            }
        }

        public bool HeroInCurrentMatch => CurrentMatch?.ParticipantIds.Contains(Opening.HostParticipantId) == true;

        // Port of the native skipped-match simulation (TournamentFightMissionController.Simulate):
        // the campaign hero's team forfeits first, then fighters trade their attack
        // power against a random opponent's defence until one team is left.
        // power(id) returns { attack, defence }; random(n) returns 0..n-1.
        public bool TrySimulate(int matchNumber, bool host, Func<int, float[]> power, Func<int, int> random)
        {
            if (power == null || random == null || !TryStart(matchNumber, host))
                return false;
            CoopTournamentMatch match = CurrentMatch;
            var alive = match.ParticipantIds.ToList();
            var team = new Dictionary<int, int>();
            for (int index = 0; index < match.Teams.Length; index++)
                foreach (int id in match.Teams[index].ParticipantIds)
                    team[id] = index;
            bool ended = false;
            int hero = Opening.HostParticipantId;
            if (alive.Contains(hero))
                foreach (int id in match.Teams[team[hero]].ParticipantIds)
                {
                    alive.Remove(id);
                    ended = RemoveFighter(id);
                }
            var attack = new Dictionary<int, float>();
            var defence = new Dictionary<int, float>();
            foreach (int id in alive)
            {
                float[] values = power(id);
                if (values?.Length != 2)
                    throw new InvalidOperationException("The simulation power of a fighter is unavailable.");
                attack[id] = values[0];
                defence[id] = values[1];
            }
            int turn = 0;
            // 4096 blows per fighter is far above what the native numbers need;
            // past it the weakest defence falls so that a match always ends.
            int guard = alive.Count * 4096;
            while (!ended)
            {
                turn = (turn + 1) % alive.Count;
                int attacker = alive[turn];
                int targetIndex;
                do targetIndex = random(alive.Count);
                while (targetIndex < 0 || targetIndex >= alive.Count || team[alive[targetIndex]] == team[attacker]);
                int target = alive[targetIndex];
                if (guard-- > 0 && defence[target] - attack[attacker] > 0f)
                {
                    defence[target] -= attack[attacker];
                    continue;
                }
                alive.RemoveAt(targetIndex);
                ended = RemoveFighter(target);
                if (targetIndex < turn)
                    turn--;
            }
            Advance();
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
            {
                HostEliminatedRound = RoundIndex;
                Expected = 0;
            }
            _completedRemovals.Add(_removals.ToArray());
            _removals.Clear();
            Running = false;
            _reservedSeats.Clear();
            _hostVacatedHeroSeat = false;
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
            _roundBetted = 0;
        }

        internal CoopTournamentResult CreateResult()
        {
            if (WinnerId == 0)
                throw new InvalidOperationException("The tournament final has not finished.");
            return new CoopTournamentResult
            {
                OpeningId = Opening.OpeningId, CampaignId = Opening.CampaignId,
                ResultId = Opening.ResultId, WinnerId = WinnerId, Removals = _completedRemovals.ToArray(),
                Bets = _bets.ToArray()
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
