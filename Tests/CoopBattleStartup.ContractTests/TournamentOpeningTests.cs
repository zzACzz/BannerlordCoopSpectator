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
        Check(!opening.CanOpenArena(), "Fighters without captured skills cannot open an arena.");
        foreach (CoopTournamentParticipant participant in opening.Participants)
            participant.Skills = new int[CoopTournamentOpening.SkillIds.Length];
        foreach (CoopTournamentMatch match in opening.Rounds.SelectMany(round => round))
            match.WeaponCodes = Enumerable.Repeat("weapons", match.Teams[0].Capacity).ToArray();
        Check(opening.CanOpenArena(), "A complete capture is eligible for an arena.");
        CoopTournamentParticipant hero = opening.Participants[1];
        hero.IsHero = true;
        hero.Athletics = 300;
        hero.Endurance = 10;
        hero.HitPoints = 150;
        hero.PerkIds = new[] { "AthleticsMorningExercise" };
        Check(opening.CanOpenArena(), "A capture with a combat profile is eligible for an arena.");
        hero.Athletics = 5000;
        Check(!opening.CanOpenArena(), "An out-of-range profile skill cannot open an arena.");
        hero.Athletics = 300;
        hero.PerkIds = new[] { " " };
        Check(!opening.CanOpenArena(), "A blank perk id cannot open an arena.");
        hero.PerkIds = Enumerable.Repeat("Perk", CoopTournamentOpening.MaximumPerks + 1).ToArray();
        Check(!opening.CanOpenArena(), "An oversized perk list cannot open an arena.");
        hero.PerkIds = null;
        Check(opening.CanOpenArena(), "A fighter without perks is eligible for an arena.");
        CoopTournamentAudienceLook Look() => new CoopTournamentAudienceLook { Body = "body", ArmorCode = "", Weight = 0.1f };
        opening.Audience = Enumerable.Range(0, CoopTournamentOpening.MaximumAudienceLooks).Select(_ => Look()).ToArray();
        Check(opening.CanOpenArena(), "A capture with a full audience is eligible for an arena.");
        opening.Audience = opening.Audience.Concat(new[] { Look() }).ToArray();
        Check(!opening.CanOpenArena(), "An oversized audience cannot open an arena.");
        opening.Audience = new[] { Look() };
        opening.Audience[0].Body = " ";
        Check(!opening.CanOpenArena(), "A spectator without a body cannot open an arena.");
        opening.Audience = new[] { Look() };
        opening.Audience[0].Weight = 0f;
        Check(!opening.CanOpenArena(), "A spectator without a pick weight cannot open an arena.");
        opening.Audience = new CoopTournamentAudienceLook[] { null };
        Check(!opening.CanOpenArena(), "A missing spectator entry cannot open an arena.");
        opening.Audience = null;
        Check(opening.CanOpenArena(), "A capture without an audience is eligible for an arena.");
        opening.Rounds[3][0].WeaponCodes = Array.Empty<string>();
        Check(!opening.CanOpenArena(), "Every match needs equipment for each slot.");
    }

    private static void ValidateScreenPresentation()
    {
        var session = new CoopTournamentSession(CreateOpening());
        var rounds = session.DescribeRounds();
        Check(rounds.Length == 4 && rounds[0][0].State == 1 && rounds[0].Skip(1).All(match => match.State == 0) &&
            rounds[0][0].Teams.SelectMany(team => team.Ids).SequenceEqual(session.CurrentMatch.Teams.SelectMany(team => team.ParticipantIds)) &&
            rounds[3].Length == 1 && rounds[3][0].Teams.All(team => team.Ids.Length == 0 && team.Capacity > 0),
            "The bracket marks the pending match as current and keeps future seats empty.");
        Check(session.TryStart(1, true) && session.DescribeRounds()[0][0].State == 3, "A running match is active.");
        FinishMatch(session);
        rounds = session.DescribeRounds();
        Check(rounds[0][0].State == 2 && rounds[0][0].Winners.Length > 0 && rounds[0][1].State == 1, "A finished match lists its qualifiers.");
    }

    private static void ValidateSimulation()
    {
        CoopTournamentOpening opening = CreateOpening();
        int hero = opening.HostParticipantId;
        var session = new CoopTournamentSession(opening.CopyForReplay());
        var random = new Random(7);
        // The strongest fighter by id wins every exchange: one blow removes a weaker target.
        Func<int, float[]> power = id => new[] { 100f * id, 150f * id };
        Check(!session.TrySimulate(session.MatchNumber, false, power, random.Next), "Only the host can skip a match.");
        Check(!session.TrySimulate(session.MatchNumber + 1, true, power, random.Next), "A stale match number is rejected.");
        int matches = 0;
        bool heroForfeited = false;
        while (session.CurrentMatch != null)
        {
            CoopTournamentMatch match = session.CurrentMatch;
            bool heroHere = session.HeroInCurrentMatch;
            int[] heroTeam = heroHere ? match.Teams.First(team => team.ParticipantIds.Contains(hero)).ParticipantIds.ToArray() : new int[0];
            int number = session.MatchNumber;
            Check(session.TrySimulate(number, true, power, random.Next) && !session.Running, "A pending match is simulated to its end.");
            if (heroHere)
            {
                heroForfeited = true;
                Check(session.HostEliminatedRound.HasValue && !session.DescribeRounds().SelectMany(round => round)
                    .Where(described => described.State == 2).SelectMany(described => described.Winners).Intersect(heroTeam).Any(),
                    "The hero forfeits a skipped match.");
            }
            matches++;
            Check(matches <= 15, "The simulation finishes the bracket.");
        }
        Check(matches == opening.Rounds.Sum(round => round.Length) && session.WinnerId != 0 && session.WinnerId != hero && heroForfeited,
            "Leaving simulates every remaining match and the hero cannot win.");
        CoopTournamentResult result = session.CreateResult();
        Check(result.TryValidate(opening, out int? eliminated) && eliminated.HasValue, "A simulated tournament produces a valid campaign result.");

        var stalled = new CoopTournamentSession(opening.CopyForReplay());
        Check(stalled.TrySimulate(1, true, id => new[] { 0f, 1f }, new Random(3).Next) && stalled.MatchNumber == 2,
            "Fighters that cannot hurt each other still finish a match.");
        var broken = new CoopTournamentSession(opening.CopyForReplay());
        bool rejected = false;
        try { broken.TrySimulate(1, true, id => null, new Random(1).Next); }
        catch (InvalidOperationException) { rejected = true; }
        Check(rejected || broken.MatchNumber == 2, "Missing power data is not silently treated as a fight.");
    }

    private static void ValidateBets()
    {
        CoopTournamentOpening opening = CreateOpening();
        int hero = opening.HostParticipantId;
        opening.MaximumBet = 150;
        opening.HeroGold = 400;
        opening.LeaderboardMax = 5;
        foreach (CoopTournamentParticipant participant in opening.Participants)
            participant.Level = 10 + participant.Id;
        var session = new CoopTournamentSession(opening.CopyForReplay());
        // Reach the hero's first match by letting the first team win the earlier ones.
        while (!session.HeroInCurrentMatch)
        {
            Check(!session.CanBet && !session.TryPlaceBet(session.MatchNumber, true, 10), "No bet is taken before a match without the hero.");
            session.TryStart(session.MatchNumber, true);
            FinishMatch(session);
        }
        float odd = session.BetOdd;
        Check(odd >= 1.1f && odd <= 4f && Math.Abs(odd * 10f - (float)Math.Round(odd * 10f)) < 0.001f, "The odd is clamped and rounded down to tenths.");
        Check(session.CanBet && session.MaximumBetNow == 150 && !session.TryPlaceBet(session.MatchNumber, false, 10) &&
            !session.TryPlaceBet(session.MatchNumber, true, 0) && !session.TryPlaceBet(session.MatchNumber, true, 151) &&
            !session.TryPlaceBet(session.MatchNumber + 1, true, 10), "Only the host can bet a valid amount on the pending match.");
        Check(session.TryPlaceBet(session.MatchNumber, true, 100) && session.Betted == 100 && session.Expected == (int)(odd * 100) &&
            session.MaximumBetNow == 50 && session.TryPlaceBet(session.MatchNumber, true, 50) && !session.CanBet &&
            session.Expected == (int)(odd * 100) + (int)(odd * 50), "Bets add up to the round limit and each is paid at the round's odd.");
        int expected = session.Expected;
        int heroMatch = session.MatchNumber;
        // Hero's team wins: remove every other team.
        void Win()
        {
            session.TryStart(session.MatchNumber, true);
            CoopTournamentMatch match = session.CurrentMatch;
            int[] own = match.Teams.First(team => team.ParticipantIds.Contains(hero)).ParticipantIds;
            bool ended = false;
            foreach (int id in match.ParticipantIds.Where(id => !own.Contains(id)).ToArray())
                ended = session.RemoveFighter(id);
            // A final or duel round can leave team mates facing each other only in later rounds.
            Check(ended, "Removing the other teams ends the match.");
            session.Advance();
        }
        Win();
        Check(session.Expected == expected && !session.HostEliminatedRound.HasValue, "A won match keeps the expected winnings.");
        while (session.CurrentMatch != null)
        {
            if (session.HeroInCurrentMatch)
            {
                if (session.MaximumBetNow > 0)
                    Check(session.TryPlaceBet(session.MatchNumber, true, session.MaximumBetNow), "A new round reopens the limit within the hero's gold.");
                if (session.HostEliminatedRound.HasValue) break;
                Win();
            }
            else
            {
                session.TryStart(session.MatchNumber, true);
                FinishMatch(session);
            }
        }
        Check(session.Betted <= opening.HeroGold && session.Betted > 150, "Total bets never exceed the hero's gold.");
        CoopTournamentResult result = session.CreateResult();
        bool heroWon = session.WinnerId == hero;
        Check(result.TryValidate(opening, out _, out int stake, out int payout) && stake == session.Betted &&
            payout == (heroWon ? session.Expected : 0) && (!heroWon || payout > stake), "The host recomputes stake and winnings from the result.");
        int[][] bets = result.Bets;
        result.Bets = bets.Concat(new[] { new[] { heroMatch, 10 } }).ToArray();
        Check(!result.TryValidate(opening, out _), "A bet outside its match is rejected.");
        result.Bets = bets.Select((bet, index) => index == 0 ? new[] { bet[0], 100000 } : bet).ToArray();
        Check(!result.TryValidate(opening, out _), "A bet above the limit is rejected.");
        result.Bets = null;
        Check(!result.TryValidate(opening, out _), "A result without the bet list is rejected.");

        var lost = new CoopTournamentSession(opening.CopyForReplay());
        while (!lost.HeroInCurrentMatch) { lost.TryStart(lost.MatchNumber, true); FinishMatch(lost); }
        Check(lost.TryPlaceBet(lost.MatchNumber, true, 100) && lost.TrySimulate(lost.MatchNumber, true, id => new[] { 1f, 1f }, new Random(5).Next) &&
            lost.HostEliminatedRound.HasValue && lost.Expected == 0 && lost.Betted == 100 && lost.BetOdd == 0f && !lost.CanBet,
            "An eliminated hero keeps the stake as lost and wins nothing.");
    }

    private static void ValidateSeatSelection()
    {
        CoopTournamentOpening opening = CreateOpening();
        var session = new CoopTournamentSession(opening);
        int hero = opening.HostParticipantId;
        int[] first = session.CurrentMatch.Teams[0].ParticipantIds;
        int other = session.CurrentMatch.Teams[1].ParticipantIds[0];
        int mate = first.First(id => id != hero);
        Check(first.Contains(hero) && session.SeatFor(10, true) == hero, "The host starts on the hero seat.");
        Check(!session.TrySelectSeat(1, 20, false, hero), "A guest cannot take the hero seat while the host holds it.");
        Check(session.TrySelectSeat(1, 20, false, other) && session.SeatFor(20, false) == other, "A guest picks an exact fighter.");
        Check(!session.TrySelectSeat(1, 21, false, other), "Two players cannot share a fighter.");
        Check(!session.TrySelectSeat(1, 10, true, other), "The host cannot take an occupied fighter.");
        Check(!session.TrySelectSeat(1, 21, false, 99) && !session.TrySelectSeat(2, 21, false, mate),
            "Unknown fighters and stale matches are rejected.");
        Check(session.TrySelectSeat(1, 10, true, mate) && session.SeatFor(10, true) == mate, "The host can move to another fighter.");
        var seats = session.DescribeSeats(21, false);
        Check(seats.Length == session.CurrentMatch.ParticipantIds.Length &&
            seats.Single(seat => seat.Id == hero).Owner == 0 && seats.Single(seat => seat.Id == hero).IsHero &&
            seats.Single(seat => seat.Id == mate).Owner == 1 && seats.Single(seat => seat.Id == other).Owner == 1,
            "The menu lists every fighter with its availability.");
        Check(session.TrySelectSeat(1, 21, false, hero) && session.SeatFor(21, false) == hero, "A vacated hero seat opens to guests.");
        Check(!session.TrySelectSeat(1, 10, true, hero), "The host cannot evict a guest from the hero seat.");
        Check(session.Release(21) && session.TrySelectSeat(1, 10, true, hero) && session.SeatFor(10, true) == hero,
            "The host can return to the free hero seat.");
        Check(session.TrySelectTeam(1, 10, true, -1) && session.SeatFor(10, true) == 0, "The host can spectate.");
        Check(session.TrySelectTeam(1, 10, true, 0) && session.SeatFor(10, true) == hero, "Choosing the hero team returns the host to the hero.");
        Check(session.DescribeSeats(10, true).Single(seat => seat.Id == hero).Owner == 2, "The asking player sees the own seat.");
        Check(session.TrySelectSeat(1, 10, true, mate) && session.TryStart(1, true) && !session.TrySelectSeat(1, 22, false, hero),
            "Seats are locked after the start.");
        // The hero seat is bot-driven here; campaign elimination still follows it.
        foreach (int id in session.CurrentMatch.Teams.Skip(1).SelectMany(team => team.ParticipantIds).ToArray())
            session.RemoveFighter(id);
        session.Advance();
        Check(session.HostEliminatedRound == null && session.SeatFor(10, true) == (session.CurrentMatch.ParticipantIds.Contains(hero) ? hero : 0),
            "The next match returns the host to the hero seat by default.");
    }

    private static void ValidateArenaSession()
    {
        ValidateSeatSelection();
        ValidateScreenPresentation();
        ValidateSimulation();
        ValidateBets();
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
