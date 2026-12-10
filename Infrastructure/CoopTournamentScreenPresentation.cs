using System;
using System.Collections.Generic;

namespace CoopSpectator.Infrastructure
{
    // Builds the binding tree of the stock tournament movie (TournamentVM shape)
    // from the server's bracket. Display only: no campaign or mission objects.
    internal static class CoopTournamentScreenPresentation
    {
        internal const string PortraitProvider = "CharacterImageTextureProvider";
        internal const string ItemProvider = "ItemImageTextureProvider";

        internal static CoopCampaignPresentationValue Build(CoopTournamentScreenState screen,
            CoopTournamentSeatState[] seats, int[] freeSeats, bool canManage, bool canClose, bool complete,
            string status, string selection, bool canSkip = false, bool canLeave = false, CoopTournamentBetState bet = null)
        {
            if (screen?.Rounds == null || screen.Names == null || screen.Portraits == null ||
                screen.Names.Length != screen.Portraits.Length)
                throw new ArgumentException("Invalid tournament screen state.");
            var root = CoopCampaignPresentationValue.Node();
            Set(root, "TournamentTitle", Text(status ?? string.Empty));
            Set(root, "IsCurrentMatchActive", Flag(false));
            Set(root, "IsTournamentIncomplete", Flag(!complete));
            Set(root, "IsOver", Flag(complete));
            Set(root, "CanPlayerJoin", Flag(canManage && !complete));
            Set(root, "CanWatch", Flag(canManage && !complete));
            Set(root, "CanSkip", Flag(canSkip));
            Set(root, "CanBet", Flag(bet != null));
            Set(root, "CanLeave", Flag(canClose || canLeave));
            Set(root, "LeaveForfeits", Flag(!canClose && canLeave));
            Set(root, "CanClose", Flag(canClose));
            Set(root, "CanSelect", Flag(!complete));
            Set(root, "Selection", Text(selection ?? string.Empty));
            Set(root, "ActiveRoundIndex", Number(screen.Round));
            Set(root, "JoinTournamentText", Text("Start match"));
            Set(root, "WatchRoundText", Text("Run with bots"));
            Set(root, "SkipRoundText", Text("Skip round"));
            Set(root, "LeaveText", Text("Leave"));
            Set(root, "BetText", Text("Bet"));
            Set(root, "BetTitleText", Text("Wager"));
            Set(root, "BetDescriptionText", Text("Bet on your hero winning the tournament."));
            Set(root, "BetOddsText", Text(bet == null ? string.Empty : "Odds: " + bet.Odd.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)));
            Set(root, "CurrentWagerText", Text("Current wager"));
            Set(root, "BettedDenarsText", Text("Stake: " + (bet?.Betted ?? 0)));
            Set(root, "OverallExpectedDenarsText", Text("Expected: " + (bet?.Expected ?? 0)));
            Set(root, "TotalDenarsText", Text("Total: " + (bet?.Gold ?? 0)));
            Set(root, "AcceptText", Text("Accept"));
            Set(root, "CancelText", Text("Cancel"));
            foreach (string key in new[] { "CurrentExpectedDenarsText", "TournamentWinnerTitle" })
                Set(root, key, Text(string.Empty));
            Set(root, "MaximumBetValue", Number(bet?.Maximum ?? 0));
            Set(root, "BetOddPercent", Number(bet == null ? 0 : (int)(bet.Odd * 100f)));
            Set(root, "BettedDenars", Number(bet?.Betted ?? 0));
            Set(root, "OverallExpectedDenars", Number(bet?.Expected ?? 0));
            Set(root, "TotalDenars", Number(bet?.Gold ?? 0));
            Set(root, "WageredDenars", Number(0));
            Set(root, "ExpectedBetDenars", Number(0));
            Set(root, "IsBetWindowEnabled", Flag(false));
            Set(root, "IsBetButtonEnabled", Flag(bet?.CanBet == true && bet.Maximum > 0));
            Set(root, "InitializationOver", Flag(true));
            Set(root, "DoneInputKey", InputKey());
            Set(root, "CancelInputKey", InputKey());
            Set(root, "SkipAllRoundsHint", CoopCampaignPresentationValue.Node());
            Set(root, "BattleRewards", List());

            bool prize = !string.IsNullOrEmpty(screen.PrizeId);
            Set(root, "HasPrizeItem", Flag(prize));
            Set(root, "TournamentPrizeText", Text("Prize"));
            Set(root, "PrizeItemName", Text(screen.PrizeName ?? string.Empty));
            Set(root, "PrizeVisual", Image(prize ? screen.PrizeId : string.Empty, prize ? ItemProvider : string.Empty));

            CoopCampaignPresentationValue current = null;
            for (int round = 0; round < 4; round++)
            {
                var node = CoopCampaignPresentationValue.Node();
                CoopTournamentScreenMatch[] matches = round < screen.Rounds.Length ? screen.Rounds[round] : null;
                Set(node, "IsValid", Flag(matches != null));
                Set(node, "Name", Text(round == 3 ? "Final" : "Round " + (round + 1)));
                Set(node, "Count", Number(matches?.Length ?? 0));
                for (int index = 0; index < 8; index++)
                {
                    CoopTournamentScreenMatch match = matches != null && index < matches.Length ? matches[index] : null;
                    var built = Match(screen, match);
                    Set(node, "Match" + (index + 1), built);
                    if (match != null && (match.State == 1 || match.State == 3))
                        current = Match(screen, match);
                }
                Set(root, "Round" + (round + 1), node);
            }
            Set(root, "CurrentMatch", current ?? Match(screen, null));

            bool hasWinner = complete && screen.WinnerId >= 1 && screen.WinnerId <= screen.Names.Length;
            var winner = Participant(screen, hasWinner ? screen.WinnerId : 0, 0xFFFFFFFF, false);
            var character = CoopCampaignPresentationValue.Node();
            Set(character, "BannerCodeText", Text(string.Empty));
            Set(character, "CharStringId", Text(string.Empty));
            Set(character, "EquipmentCode", Text(hasWinner ? screen.WinnerArmor ?? string.Empty : string.Empty));
            Set(character, "BodyProperties", Text(hasWinner ? screen.WinnerBody ?? string.Empty : string.Empty));
            Set(character, "IsFemale", Flag(hasWinner && screen.WinnerFemale));
            Set(character, "Race", Number(0));
            Set(character, "StanceIndex", Number(3));
            Set(character, "MountCreationKey", Text(string.Empty));
            Set(character, "ArmorColor1", Unsigned(0xFFFFFFFF));
            Set(character, "ArmorColor2", Unsigned(0xFFFFFFFF));
            Set(winner, "Character", character);
            Set(root, "TournamentWinner", winner);
            Set(root, "WinnerIntro", Text(hasWinner ? "Winner: " + screen.Names[screen.WinnerId - 1] : string.Empty));
            // False selects the stock cup flags; no clan banner texture is requested.
            Set(root, "IsWinnerHero", Flag(false));
            Set(root, "WinnerBanner", Image(string.Empty, string.Empty));

            var teams = List();
            if (!complete && freeSeats != null)
                for (int team = 0; team < freeSeats.Length; team++)
                {
                    var column = CoopCampaignPresentationValue.Node();
                    Set(column, "TeamIndex", Number(team));
                    Set(column, "Label", Text("Team " + (team + 1) + " · " + freeSeats[team] + " free"));
                    Set(column, "HasSeat", Flag(freeSeats[team] > 0));
                    var rows = List();
                    if (seats != null)
                        foreach (CoopTournamentSeatState seat in seats)
                        {
                            if (seat == null || seat.Team != team) continue;
                            var row = CoopCampaignPresentationValue.Node();
                            string name = (seat.Name ?? string.Empty) + (seat.IsHero ? " (hero)" : string.Empty);
                            Set(row, "SeatId", Number(seat.Id));
                            Set(row, "Label", Text(seat.Owner == 2 ? "> " + name + " <" : seat.Owner == 1 ? name + " · taken" : name));
                            Set(row, "CanPick", Flag(seat.Owner != 1));
                            rows.Items.Add(row);
                        }
                    Set(column, "Seats", rows);
                    teams.Items.Add(column);
                }
            Set(root, "Teams", teams);
            return root;
        }

        private static CoopCampaignPresentationValue Match(CoopTournamentScreenState screen, CoopTournamentScreenMatch match)
        {
            var node = CoopCampaignPresentationValue.Node();
            Set(node, "IsValid", Flag(match != null));
            Set(node, "State", Number(match?.State ?? 0));
            Set(node, "Count", Number(match?.Teams?.Length ?? 0));
            for (int index = 0; index < 4; index++)
            {
                CoopTournamentScreenTeam team = match?.Teams != null && index < match.Teams.Length ? match.Teams[index] : null;
                var built = CoopCampaignPresentationValue.Node();
                Set(built, "IsValid", Flag(team != null));
                Set(built, "Score", Number(0));
                Set(built, "Count", Number(team?.Capacity ?? 0));
                for (int slot = 0; slot < 8; slot++)
                {
                    int id = team?.Ids != null && slot < team.Ids.Length ? team.Ids[slot] : 0;
                    bool qualified = id != 0 && match.Winners != null && Array.IndexOf(match.Winners, id) >= 0;
                    var participant = Participant(screen, id, team?.Color ?? 0xFFFFFFFF, qualified);
                    // Native shows an empty row for every seat a team can still receive.
                    Set(participant, "IsInitialized", Flag(team != null && slot < team.Capacity));
                    Set(built, "Participant" + (slot + 1), participant);
                }
                Set(node, "Team" + (index + 1), built);
            }
            return node;
        }

        private static CoopCampaignPresentationValue Participant(CoopTournamentScreenState screen, int id, uint color, bool qualified)
        {
            bool valid = id >= 1 && id <= screen.Names.Length;
            var node = CoopCampaignPresentationValue.Node();
            Set(node, "IsValid", Flag(valid));
            Set(node, "IsInitialized", Flag(true));
            Set(node, "IsDead", Flag(false));
            Set(node, "IsMainHero", Flag(valid && id == screen.HeroId));
            Set(node, "IsQualifiedForNextRound", Flag(qualified));
            Set(node, "State", Number(!valid ? 0 : id == screen.HeroId ? 2 : 1));
            Set(node, "TeamColor", new CoopCampaignPresentationValue { Kind = CoopCampaignPresentationValueKind.Color, Number = color });
            Set(node, "Score", Text(string.Empty));
            Set(node, "Name", Text(valid ? screen.Names[id - 1] ?? string.Empty : string.Empty));
            string portrait = valid ? screen.Portraits[id - 1] ?? string.Empty : string.Empty;
            Set(node, "Visual", Image(portrait, portrait.Length == 0 ? string.Empty : PortraitProvider));
            return node;
        }

        private static CoopCampaignPresentationValue Image(string id, string provider)
        {
            var node = CoopCampaignPresentationValue.Node();
            Set(node, "Id", Text(id)); Set(node, "TextureProviderName", Text(provider)); Set(node, "AdditionalArgs", Text(string.Empty));
            return node;
        }
        private static CoopCampaignPresentationValue InputKey()
        {
            var node = CoopCampaignPresentationValue.Node();
            Set(node, "KeyID", Text(string.Empty)); Set(node, "IsVisible", Flag(false));
            return node;
        }
        private static void Set(CoopCampaignPresentationValue node, string key, CoopCampaignPresentationValue value) => node.Properties[key] = value;
        private static CoopCampaignPresentationValue Flag(bool value) => new CoopCampaignPresentationValue { Kind = CoopCampaignPresentationValueKind.Boolean, Number = value ? 1 : 0 };
        private static CoopCampaignPresentationValue Number(int value) => new CoopCampaignPresentationValue { Kind = CoopCampaignPresentationValueKind.Integer, Number = value };
        private static CoopCampaignPresentationValue Unsigned(uint value) => new CoopCampaignPresentationValue { Kind = CoopCampaignPresentationValueKind.Unsigned, Number = value };
        private static CoopCampaignPresentationValue Text(string value) => new CoopCampaignPresentationValue { Kind = CoopCampaignPresentationValueKind.Text, Text = value };
        private static CoopCampaignPresentationValue List() => new CoopCampaignPresentationValue {
            Kind = CoopCampaignPresentationValueKind.List, Items = new List<CoopCampaignPresentationValue>() };
    }
}
