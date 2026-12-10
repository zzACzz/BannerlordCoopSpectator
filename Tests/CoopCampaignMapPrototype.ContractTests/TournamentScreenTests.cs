using System;
using System.Linq;
using CoopSpectator.Infrastructure;

internal static class TournamentScreenTests
{
    private static void Check(bool condition, string label) { if (!condition) throw new Exception("Tournament screen: " + label); }

    private static CoopTournamentScreenState Screen(int state, int winner) => new CoopTournamentScreenState
    {
        HeroId = 2, Round = 0, WinnerId = winner, PrizeId = "prize_item", PrizeName = string.Empty,
        Names = Enumerable.Range(1, 16).Select(id => "Fighter " + id).ToArray(),
        Portraits = Enumerable.Range(1, 16).Select(id => id == 3 ? string.Empty : "code" + id).ToArray(),
        WinnerBody = "body", WinnerArmor = "armor",
        Rounds = new[]
        {
            new[]
            {
                new CoopTournamentScreenMatch { State = state, Winners = state == 2 ? new[] { 1 } : new int[0], Teams = new[]
                {
                    new CoopTournamentScreenTeam { Color = 0xFF112233, Capacity = 2, Ids = new[] { 1, 2 } },
                    new CoopTournamentScreenTeam { Color = 0xFF445566, Capacity = 2, Ids = new[] { 3, 4 } }
                } },
                new CoopTournamentScreenMatch { State = 0, Winners = new int[0], Teams = new[]
                {
                    new CoopTournamentScreenTeam { Color = 0xFF112233, Capacity = 2, Ids = new[] { 5, 6 } },
                    new CoopTournamentScreenTeam { Color = 0xFF445566, Capacity = 2, Ids = new[] { 7, 8 } }
                } }
            },
            new[]
            {
                new CoopTournamentScreenMatch { State = 0, Winners = new int[0], Teams = new[]
                {
                    new CoopTournamentScreenTeam { Color = 0xFF112233, Capacity = 1, Ids = new int[0] },
                    new CoopTournamentScreenTeam { Color = 0xFF445566, Capacity = 1, Ids = new int[0] }
                } }
            }
        }
    };

    private static CoopTournamentSeatState[] Seats() => new[]
    {
        new CoopTournamentSeatState { Id = 1, Team = 0, Name = "Fighter 1", Owner = 1 },
        new CoopTournamentSeatState { Id = 2, Team = 0, Name = "Fighter 2", IsHero = true, Owner = 2 },
        new CoopTournamentSeatState { Id = 3, Team = 1, Name = "Fighter 3", Owner = 0 },
        new CoopTournamentSeatState { Id = 4, Team = 1, Name = "Fighter 4", Owner = 0 }
    };

    internal static void Run()
    {
        var root = CoopTournamentScreenPresentation.Build(Screen(1, 0), Seats(), new[] { 0, 2 }, true, false, false, "Round 1", "Fighter: Fighter 2");
        var match = root.Properties["Round1"].Properties["Match1"];
        var first = match.Properties["Team1"].Properties["Participant1"];
        var hero = match.Properties["Team1"].Properties["Participant2"];
        Check(match.Properties["IsValid"].Number == 1 && match.Properties["State"].Number == 1 &&
            first.Properties["IsValid"].Number == 1 && first.Properties["Name"].Text == "Fighter 1" &&
            first.Properties["Visual"].Properties["Id"].Text == "code1" &&
            first.Properties["Visual"].Properties["TextureProviderName"].Text == CoopTournamentScreenPresentation.PortraitProvider &&
            first.Properties["State"].Number == 1 && first.Properties["TeamColor"].Number == 0xFF112233 &&
            hero.Properties["IsMainHero"].Number == 1 && hero.Properties["State"].Number == 2,
            "A bracket row carries the fighter name, portrait, team color and hero mark.");
        var missing = match.Properties["Team2"].Properties["Participant1"].Properties["Visual"];
        Check(missing.Properties["Id"].Text.Length == 0 && missing.Properties["TextureProviderName"].Text.Length == 0,
            "A fighter without a portrait requests no texture.");
        var future = root.Properties["Round2"].Properties["Match1"].Properties["Team1"];
        Check(future.Properties["Participant1"].Properties["IsValid"].Number == 0 && future.Properties["Participant1"].Properties["IsInitialized"].Number == 1 &&
            future.Properties["Participant2"].Properties["IsInitialized"].Number == 0 &&
            root.Properties["Round2"].Properties["Match2"].Properties["IsValid"].Number == 0 &&
            root.Properties["Round3"].Properties["IsValid"].Number == 0 && root.Properties["Round4"].Properties["Match8"].Properties["Team4"].Properties.ContainsKey("Participant8") &&
            root.Properties["CurrentMatch"].Properties["State"].Number == 1, "Future seats are empty rows and unused slots stay bound but invalid.");
        Check(root.Properties["CanPlayerJoin"].Number == 1 && root.Properties["CanWatch"].Number == 1 && root.Properties["CanLeave"].Number == 0 &&
            root.Properties["CanSkip"].Number == 0 && root.Properties["CanBet"].Number == 0 && root.Properties["IsOver"].Number == 0 &&
            root.Properties["HasPrizeItem"].Number == 1 && root.Properties["PrizeVisual"].Properties["TextureProviderName"].Text == CoopTournamentScreenPresentation.ItemProvider,
            "The host sees the match controls and the prize; skip and bets stay hidden.");
        var teams = root.Properties["Teams"].Items;
        Check(teams.Count == 2 && teams[0].Properties["HasSeat"].Number == 0 && teams[1].Properties["HasSeat"].Number == 1 &&
            teams[0].Properties["Seats"].Items.Count == 2 && teams[0].Properties["Seats"].Items[0].Properties["CanPick"].Number == 0 &&
            teams[0].Properties["Seats"].Items[1].Properties["CanPick"].Number == 1 &&
            (int)teams[1].Properties["Seats"].Items[1].Properties["SeatId"].Number == 4 && (int)teams[1].Properties["TeamIndex"].Number == 1,
            "The selection panel lists each team's fighters and blocks taken ones.");
        var guest = CoopTournamentScreenPresentation.Build(Screen(3, 0), Seats(), new[] { 0, 2 }, false, false, false, "Round 1", "Spectating");
        Check(guest.Properties["CanPlayerJoin"].Number == 0 && guest.Properties["CanWatch"].Number == 0 && guest.Properties["CanSelect"].Number == 1 &&
            guest.Properties["CurrentMatch"].Properties["State"].Number == 3, "A guest cannot start matches but can choose a fighter.");
        var over = CoopTournamentScreenPresentation.Build(Screen(2, 1), new CoopTournamentSeatState[0], new int[0], true, true, true, "Winner", string.Empty);
        Check(over.Properties["IsOver"].Number == 1 && over.Properties["IsTournamentIncomplete"].Number == 0 && over.Properties["CanLeave"].Number == 1 &&
            over.Properties["CanSelect"].Number == 0 && over.Properties["Teams"].Items.Count == 0 && over.Properties["CanPlayerJoin"].Number == 0 &&
            over.Properties["TournamentWinner"].Properties["Name"].Text == "Fighter 1" &&
            over.Properties["TournamentWinner"].Properties["Character"].Properties["EquipmentCode"].Text == "armor" &&
            over.Properties["Round1"].Properties["Match1"].Properties["Team1"].Properties["Participant1"].Properties["IsQualifiedForNextRound"].Number == 1 &&
            over.Properties["WinnerIntro"].Text.Contains("Fighter 1"), "The finished tournament shows its winner and only Leave.");
        var skip = CoopTournamentScreenPresentation.Build(Screen(1, 0), Seats(), new[] { 0, 2 }, true, false, false, "Round 1", "", true, true);
        Check(skip.Properties["CanSkip"].Number == 1 && skip.Properties["CanLeave"].Number == 1 && skip.Properties["LeaveForfeits"].Number == 1 &&
            root.Properties["LeaveForfeits"].Number == 0 && over.Properties["LeaveForfeits"].Number == 0,
            "Skip and a forfeiting Leave appear only when the server allows them.");
        var bet = CoopTournamentScreenPresentation.Build(Screen(1, 0), Seats(), new[] { 0, 2 }, true, false, false, "Round 1", "", false, true,
            new CoopTournamentBetState { Odd = 2.5f, Betted = 40, Expected = 100, Gold = 360, Maximum = 110, CanBet = true });
        Check(bet.Properties["CanBet"].Number == 1 && bet.Properties["IsBetButtonEnabled"].Number == 1 && bet.Properties["MaximumBetValue"].Number == 110 &&
            bet.Properties["BetOddPercent"].Number == 250 && bet.Properties["BettedDenarsText"].Text.Contains("40") &&
            bet.Properties["OverallExpectedDenarsText"].Text.Contains("100") && bet.Properties["TotalDenarsText"].Text.Contains("360") &&
            root.Properties["CanBet"].Number == 0 && root.Properties["IsBetButtonEnabled"].Number == 0,
            "The bet box shows the host's stake, winnings and limit; guests get none.");
        bool rejected = false;
        try { CoopTournamentScreenPresentation.Build(new CoopTournamentScreenState(), null, null, false, false, false, "", ""); }
        catch (ArgumentException) { rejected = true; }
        Check(rejected, "A screen without bracket data is rejected.");
    }
}
