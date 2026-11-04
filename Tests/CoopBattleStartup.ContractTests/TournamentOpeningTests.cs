using System;
using System.Linq;
using CoopSpectator.Infrastructure;

internal static class TournamentOpeningTests
{
    internal static void Run()
    {
        CoopTournamentOpening opening = CreateOpening();
        Check(opening.IsValid(), "Native four-team opening with duplicate troop types must be valid.");

        opening.Rounds[0][1].Teams[0].ParticipantIds[0] = 1;
        opening.Rounds[0][1].ParticipantIds[0] = 1;
        Check(!opening.IsValid(), "The same seat cannot appear in two opening matches.");

        opening = CreateOpening();
        opening.Rounds[0][0].ParticipantIds[1] = opening.Rounds[0][0].ParticipantIds[0];
        Check(!opening.IsValid(), "Native scoring order must include every member exactly once.");

        opening = CreateOpening();
        opening.Rounds[1][0].Teams[0].ParticipantIds = new[] { 1 };
        Check(!opening.IsValid(), "A later round cannot be populated before qualification.");

        opening = CreateOpening();
        opening.HostParticipantId = 0;
        Check(!opening.IsValid(), "The host must have a reserved seat.");

        ValidateArenaSession();
        ValidateArenaCapture();
        ValidateFinalResult();
    }

    private static void ValidateFinalResult()
    {
        CoopTournamentOpening opening = CreateOpening();
        var session = new CoopTournamentSession(opening.CopyForReplay());
        while (session.CurrentMatch != null)
        {
            Check(session.TryStart(session.MatchNumber, true), "Each match must start before final publication.");
            FinishMatch(session);
        }
        CoopTournamentResult result = session.CreateResult();
        Check(result.TryValidate(opening, out int? eliminatedRound) && eliminatedRound.HasValue,
            "The final must replay and identify when the host was eliminated.");
        Check(opening.IsValid(), "Replaying the final must leave the protected opening pristine.");

        int winner = result.WinnerId;
        result.WinnerId = winner == 1 ? 2 : 1;
        Check(!result.TryValidate(opening, out _), "A forged winner must be rejected.");
        result.WinnerId = winner;
        result.CampaignId = "different-campaign";
        Check(!result.TryValidate(opening, out _), "Another campaign cannot consume the result.");
        result.CampaignId = opening.CampaignId;
        result.ResultId = Guid.NewGuid().ToString("N");
        Check(!result.TryValidate(opening, out _), "The same tournament cannot publish another result ID.");
        result.ResultId = opening.ResultId;
        int[] firstMatch = result.Removals[0];
        result.Removals[0] = firstMatch.Select(_ => firstMatch[0]).ToArray();
        Check(!result.TryValidate(opening, out _), "Repeated removals in a result must be rejected.");
        result.Removals[0] = firstMatch;
        result.Removals = result.Removals.Take(result.Removals.Length - 1).ToArray();
        Check(!result.TryValidate(opening, out _), "A result with no final match must be rejected.");
    }

    private static void ValidateArenaCapture()
    {
        CoopTournamentOpening opening = CreateOpening();
        Check(!opening.CanOpenArena(), "A bracket alone cannot start a network arena.");
        opening.CultureId = "empire";
        opening.HostSteamId = 1;
        foreach (CoopTournamentParticipant participant in opening.Participants)
        {
            participant.Body = "body";
            participant.ArmorCode = "armor";
        }
        foreach (CoopTournamentMatch match in opening.Rounds.SelectMany(round => round))
            match.WeaponCodes = Enumerable.Repeat("weapons", match.Teams[0].Capacity).ToArray();
        Check(opening.CanOpenArena(), "A complete capture is eligible for an arena.");
        opening.Rounds[3][0].WeaponCodes = Array.Empty<string>();
        Check(!opening.CanOpenArena(), "Every match needs equipment for each slot.");
    }

    private static void ValidateArenaSession()
    {
        CoopTournamentOpening opening = CreateOpening();
        var session = new CoopTournamentSession(opening);
        Check(!session.TryStart(1, false), "A guest cannot start a match.");
        Check(session.SeatFor(10, true) == 2, "The host controls the campaign hero.");
        Check(session.TrySelectTeam(1, 20, false, 0), "A guest can choose an available team.");
        Check(session.SeatFor(20, false) == 1, "The guest cannot claim the host seat.");
        Check(!session.TrySelectTeam(1, 21, false, 0), "A second guest cannot take an occupied seat.");
        Check(session.Release(20) && session.TrySelectTeam(1, 21, false, 0), "Disconnect releases the seat.");
        Check(session.TryStart(1, true), "The host can start the selected match.");
        Check(!session.TrySelectTeam(1, 21, false, 1), "Seats are locked after the start.");
        Check(!session.RemoveFighter(3) && !session.RemoveFighter(3), "Duplicate removal is ignored.");
        FinishMatch(session);
        Check(opening.Rounds[1][0].ParticipantIds.Length == 4, "Qualified seats appear in the next round.");
        Check(opening.Rounds[1][0].Teams[0].ParticipantIds.SequenceEqual(new[] { 1, 2 }),
            "Qualifiers retain their team color when the next match has room.");
        Check(session.SeatFor(21, false) == 0 && !session.TrySelectTeam(1, 21, false, 0),
            "The next match has fresh reservations and rejects stale menu commands.");

        while (session.CurrentMatch != null)
        {
            Check(session.TryStart(session.MatchNumber, true), "Each remaining match can be started.");
            FinishMatch(session);
        }
        Check(session.WinnerId == 1 && session.RoundIndex == 3, "The four-round bracket has one champion.");
        Check(!session.TryStart(session.MatchNumber, true), "The champion state is terminal.");
    }

    private static void FinishMatch(CoopTournamentSession session)
    {
        foreach (int id in session.CurrentMatch.Teams.Skip(1).SelectMany(team => team.ParticipantIds))
            session.RemoveFighter(id);
        session.Advance();
    }

    private static CoopTournamentOpening CreateOpening()
    {
        return new CoopTournamentOpening
        {
            OpeningId = Guid.NewGuid().ToString("N"),
            Session = Guid.NewGuid().ToString("N"),
            CampaignId = "campaign",
            SettlementId = "town",
            ArenaScene = "arena",
            PrizeId = "sword",
            HostParticipantId = 2,
            Participants = Enumerable.Range(1, 16).Select(id => new CoopTournamentParticipant
            {
                Id = id,
                CharacterId = id == 2 ? "main_hero" : "troop",
                Name = id == 2 ? "Host" : "Arena fighter"
            }).ToArray(),
            Rounds = new[]
            {
                new[] { Match(4, 2, 1), Match(4, 2, 9) },
                new[] { Match(2, 2), Match(2, 2) },
                new[] { Match(4, 1) },
                new[] { Match(2, 1) }
            }
        };
    }

    private static CoopTournamentMatch Match(int teamCount, int teamSize, int firstParticipant = 0)
    {
        int[] Seats(int start, int count) => firstParticipant == 0
            ? Array.Empty<int>()
            : Enumerable.Range(start, count).ToArray();

        return new CoopTournamentMatch
        {
            QualifiesByTeamScore = teamSize > 1,
            QualifyingParticipants = teamCount * teamSize / 2,
            ParticipantIds = Seats(firstParticipant, teamCount * teamSize),
            Teams = Enumerable.Range(0, teamCount).Select(team => new CoopTournamentTeam
            {
                Color = 0xff000001u + (uint)team,
                Capacity = teamSize,
                ParticipantIds = Seats(firstParticipant + team * teamSize, teamSize)
            }).ToArray()
        };
    }

    private static void Check(bool result, string message)
    {
        if (!result)
            throw new InvalidOperationException(message);
    }
}
