using System;
using CoopSpectator.Infrastructure;
using CoopSpectator.MissionBehaviors;
using CoopSpectator.Network.Messages;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade.View.MissionViews;
using TaleWorlds.ScreenSystem;

namespace CoopSpectator.UI
{
    internal sealed class CoopTournamentMenuView : MissionView
    {
        private CoopTournamentMenuState _rendered;
        private GauntletLayer _layer;
        private GauntletMovieIdentifier _movie;
        private CoopTournamentMenuVM _viewModel;
        private CoopCampaignAftermathVM _screenVm;
        private bool _screenUnavailable;

        public override void OnMissionScreenTick(float dt)
        {
            base.OnMissionScreenTick(dt);
            CoopTournamentMenuNetwork network = Mission.GetMissionBehavior<CoopTournamentMenuNetwork>();
            CoopTournamentMenuState state = network?.ClientMenu;
            if (_layer?.IsActive == true && ReferenceEquals(ScreenManager.FocusedLayer, _layer) &&
                _layer.Input.IsKeyReleased(InputKey.Escape))
            {
                MissionScreen.OnEscape();
                return;
            }
            if (state == null || ReferenceEquals(state, _rendered) ||
                !ReferenceEquals(ScreenManager.TopScreen, MissionScreen) ||
                Mission.GetMissionBehavior<MissionEscapeMenuView>()?.IsActive == true)
                return;

            _rendered = state;
            ReleaseMenu();
            CoopTournamentJoinTrace.Log("view received menu match=" + state.Match + " running=" + state.Running + " screen=" + (state.Screen != null));
            if (state.Running)
                return;

            Action<CoopTournamentAction, int> send = (action, team) => network.SendCommand(action, state.Match, team);
            if (state.Screen != null && !_screenUnavailable)
            {
                try
                {
                    // Stock campaign tournament layout on a detached binding tree.
                    _screenVm = new CoopCampaignAftermathVM();
                    _screenVm.Apply(CoopTournamentScreenPresentation.Build(state.Screen, state.Seats, state.FreeSeats,
                        state.CanManage, state.CanClose, state.Complete, state.Status,
                        string.IsNullOrEmpty(state.Selected) ? "Spectating" : "Fighter: " + state.Selected,
                        state.CanSkip, state.CanLeave, state.Bet));
                    ApplyNativeTexts(_screenVm);
                    try
                    {
                        var prize = TaleWorlds.ObjectSystem.MBObjectManager.Instance?.GetObject<TaleWorlds.Core.ItemObject>(state.Screen.PrizeId);
                        if (prize?.Name != null) _screenVm.SetLocal("PrizeItemName", prize.Name.ToString());
                    }
                    catch (Exception) { }
                    float odd = state.Bet?.Odd ?? 0f;
                    int maximum = state.Bet?.CanBet == true ? state.Bet.Maximum : 0;
                    CoopCampaignAftermathVM screen = _screenVm;
                    _screenVm.BindLocalHandlers((vm, name, args) => HandleScreenCommand(vm, name, send), (vm, name, value) =>
                    {
                        // Writable values of the root screen: the bet window toggle and the wager slider.
                        if (ReferenceEquals(vm, screen) && name == "IsBetWindowEnabled" && value is bool open)
                        {
                            vm.SetLocal("IsBetWindowEnabled", open);
                            return true;
                        }
                        if (!ReferenceEquals(vm, screen) || name != "WageredDenars" || !(value is int wager))
                            return false;
                        wager = Math.Max(0, Math.Min(maximum, wager));
                        vm.SetLocal("WageredDenars", wager);
                        vm.SetLocal("ExpectedBetDenars", (int)(odd * wager));
                        return true;
                    });
                    _layer = new GauntletLayer("CoopTournamentMenu", 17, false) { IsFocusLayer = true };
                    MissionScreen.AddLayer(_layer);
                    _movie = _layer.LoadMovie("CoopTournament", _screenVm);
                    _layer.InputRestrictions.SetInputRestrictions(true, InputUsageMask.All);
                    ScreenManager.TrySetFocus(_layer);
                    CoopTournamentJoinTrace.Log("view opened campaign-style screen match=" + state.Match);
                    return;
                }
                catch (Exception ex)
                {
                    _screenUnavailable = true;
                    ModLogger.Error("The campaign-style tournament screen could not open; using the plain menu.", ex);
                    ReleaseMenu();
                }
            }

            try
            {
                _viewModel = new CoopTournamentMenuVM(state, send);
                _layer = new GauntletLayer("CoopTournamentMenu", 17, false) { IsFocusLayer = true };
                MissionScreen.AddLayer(_layer);
                _movie = _layer.LoadMovie("CoopTournamentMenu", _viewModel);
                _layer.InputRestrictions.SetInputRestrictions(true, InputUsageMask.All);
                ScreenManager.TrySetFocus(_layer);
            }
            catch (Exception ex)
            {
                ModLogger.Error("The tournament menu could not open.", ex);
                ReleaseMenu();
            }
        }

        private static bool HandleScreenCommand(CoopCampaignAftermathVM vm, string name, Action<CoopTournamentAction, int> send)
        {
            switch (name)
            {
                case "ExecuteJoinTournament": send(CoopTournamentAction.Fight, -1); return true;
                case "ExecuteWatchRound": send(CoopTournamentAction.Watch, -1); return true;
                case "ExecuteBet":
                    if (vm.GetPropertyValue("WageredDenars") is int wager && wager > 0 &&
                        vm.GetPropertyValue("IsBetButtonEnabled") is bool allowed && allowed)
                        send(CoopTournamentAction.PlaceBet, wager);
                    return true;
                case "ExecuteSkipRound": send(CoopTournamentAction.SkipRound, -1); return true;
                case "ExecuteSkipAllRounds": send(CoopTournamentAction.SkipAll, -1); return true;
                case "ExecuteLeave":
                    if (!(vm.GetPropertyValue("LeaveForfeits") is bool forfeits) || !forfeits)
                    {
                        send(CoopTournamentAction.Close, -1);
                        return true;
                    }
                    // Same confirmation as the campaign: leaving simulates every remaining match.
                    TaleWorlds.Library.InformationManager.ShowInquiry(new TaleWorlds.Library.InquiryData(
                        NativeText("str_forfeit", "Forfeit"),
                        NativeText("str_tournament_forfeit_game", "Leave the tournament? The remaining matches are decided without you."),
                        true, true, NativeText("str_yes", "Yes"), NativeText("str_no", "No"),
                        () => send(CoopTournamentAction.Leave, -1), null), false, false);
                    return true;
                case "ExecuteClose": send(CoopTournamentAction.Close, -1); return true;
                case "ExecuteSpectate": send(CoopTournamentAction.SelectTeam, -1); return true;
                case "ExecuteJoin":
                    if (vm.GetPropertyValue("TeamIndex") is int team) send(CoopTournamentAction.SelectTeam, team);
                    return true;
                case "ExecuteSelect":
                    if (vm.GetPropertyValue("SeatId") is int seat) send(CoopTournamentAction.SelectSeat, seat);
                    return true;
                // Skip, bet, encyclopedia and tooltips have no target here.
                default: return true;
            }
        }

        private static void ApplyNativeTexts(CoopCampaignAftermathVM vm)
        {
            // Localized stock captions where the client has them; English otherwise.
            TrySetText(vm, "TournamentPrizeText", "str_tournament_prize");
            TrySetText(vm, "LeaveText", "str_tournament_leave");
            TrySetText(vm, "SkipRoundText", "str_tournament_skip_round");
            TrySetText(vm, "BetText", "str_bet");
            TrySetText(vm, "BetTitleText", "str_wager");
            TrySetText(vm, "BetDescriptionText", "str_tournament_bet_description");
            TrySetText(vm, "CurrentWagerText", "str_tournament_current_wager");
            TrySetText(vm, "AcceptText", "str_accept");
            TrySetText(vm, "CancelText", "str_cancel");
            TrySetNumberText(vm, "BettedDenarsText", "{=L9GnQvsq}Stake: {BETTED_DENARS}", "BETTED_DENARS", "BettedDenars");
            TrySetNumberText(vm, "OverallExpectedDenarsText", "{=xzzSaN4b}Expected: {OVERALL_EXPECTED_DENARS}", "OVERALL_EXPECTED_DENARS", "OverallExpectedDenars");
            TrySetNumberText(vm, "TotalDenarsText", "{=yF5fpwNE}Total: {TOTAL}", "TOTAL", "TotalDenars");
            try
            {
                if (vm.GetPropertyValue("BetOddPercent") is int percent && percent > 0)
                {
                    TaleWorlds.Core.GameTexts.SetVariable("NORMALIZED_EXPECTED_GOLD", percent);
                    TaleWorlds.Core.GameTexts.SetVariable("GOLD_ICON", "{=!}<img src=\"General\\Icons\\Coin@2x\" extend=\"6\">");
                    if (TaleWorlds.Core.GameTexts.TryGetText("str_tournament_bet_odd", out TaleWorlds.Localization.TextObject odds))
                        vm.SetLocal("BetOddsText", odds.ToString());
                }
            }
            catch (Exception) { }
        }

        private static void TrySetNumberText(CoopCampaignAftermathVM vm, string key, string template, string variable, string source)
        {
            try
            {
                if (!(vm.GetPropertyValue(source) is int number))
                    return;
                var text = new TaleWorlds.Localization.TextObject(template);
                text.SetTextVariable(variable, number);
                vm.SetLocal(key, text.ToString());
            }
            catch (Exception) { }
        }

        private static string NativeText(string textId, string fallback)
        {
            try
            {
                if (TaleWorlds.Core.GameTexts.TryGetText(textId, out TaleWorlds.Localization.TextObject text))
                    return text.ToString();
            }
            catch (Exception) { }
            return fallback;
        }

        private static void TrySetText(CoopCampaignAftermathVM vm, string key, string textId)
        {
            try
            {
                if (TaleWorlds.Core.GameTexts.TryGetText(textId, out TaleWorlds.Localization.TextObject text))
                    vm.SetLocal(key, text.ToString());
            }
            catch (Exception) { }
        }

        public override void OnMissionScreenFinalize()
        {
            ReleaseMenu();
            base.OnMissionScreenFinalize();
        }

        private void ReleaseMenu()
        {
            if (_layer != null)
            {
                _layer.InputRestrictions.ResetInputRestrictions();
                ScreenManager.TryLoseFocus(_layer);
                if (_movie != null)
                    _layer.ReleaseMovie(_movie);
                MissionScreen.RemoveLayer(_layer);
            }
            _viewModel?.OnFinalize();
            _viewModel = null;
            _screenVm?.OnFinalize();
            _screenVm = null;
            _movie = null;
            _layer = null;
        }
    }

    internal sealed class CoopTournamentMenuVM : ViewModel
    {
        private readonly Action<CoopTournamentAction, int> _send;

        public CoopTournamentMenuVM(CoopTournamentMenuState state, Action<CoopTournamentAction, int> send)
        {
            _send = send;
            foreach (string line in state.Bracket)
                Bracket.Add(new CoopTournamentBracketRowVM(line));
            Status = state.Status;
            Selection = string.IsNullOrEmpty(state.Selected) ? "Spectating" : "Fighter: " + state.Selected;
            CanManage = state.CanManage && !state.Complete;
            CanClose = state.CanClose;
            // Everyone, the host included, picks a side and then a fighter.
            CanSelect = !state.Complete;
            if (CanSelect)
                for (int team = 0; team < state.FreeSeats.Length; team++)
                    Teams.Add(new CoopTournamentTeamVM(team, state.FreeSeats[team], state.Seats, send));
        }

        [DataSourceProperty] public MBBindingList<CoopTournamentBracketRowVM> Bracket { get; } =
            new MBBindingList<CoopTournamentBracketRowVM>();
        [DataSourceProperty] public string Status { get; }
        [DataSourceProperty] public string Selection { get; }
        [DataSourceProperty] public bool CanManage { get; }
        [DataSourceProperty] public bool CanClose { get; }
        [DataSourceProperty] public bool CanSelect { get; }
        [DataSourceProperty] public MBBindingList<CoopTournamentTeamVM> Teams { get; } =
            new MBBindingList<CoopTournamentTeamVM>();

        public void ExecuteFight() => _send(CoopTournamentAction.Fight, -1);
        public void ExecuteWatch() => _send(CoopTournamentAction.Watch, -1);
        public void ExecuteClose() => _send(CoopTournamentAction.Close, -1);
        public void ExecuteSpectate() => _send(CoopTournamentAction.SelectTeam, -1);
    }

    internal sealed class CoopTournamentBracketRowVM : ViewModel
    {
        public CoopTournamentBracketRowVM(string label) => Label = label;
        [DataSourceProperty] public string Label { get; }
    }

    internal sealed class CoopTournamentTeamVM : ViewModel
    {
        private readonly int _team;
        private readonly Action<CoopTournamentAction, int> _send;

        public CoopTournamentTeamVM(int team, int freeSeats, CoopTournamentSeatState[] seats,
            Action<CoopTournamentAction, int> send)
        {
            _team = team;
            _send = send;
            Label = "Team " + (team + 1) + " · " + freeSeats + " free";
            HasSeat = freeSeats > 0;
            if (seats != null)
                foreach (CoopTournamentSeatState seat in seats)
                    if (seat.Team == team)
                        Seats.Add(new CoopTournamentSeatVM(seat, send));
        }

        [DataSourceProperty] public string Label { get; }
        [DataSourceProperty] public bool HasSeat { get; }
        [DataSourceProperty] public MBBindingList<CoopTournamentSeatVM> Seats { get; } =
            new MBBindingList<CoopTournamentSeatVM>();
        public void ExecuteJoin() => _send(CoopTournamentAction.SelectTeam, _team);
    }

    internal sealed class CoopTournamentSeatVM : ViewModel
    {
        private readonly int _id;
        private readonly Action<CoopTournamentAction, int> _send;

        public CoopTournamentSeatVM(CoopTournamentSeatState seat, Action<CoopTournamentAction, int> send)
        {
            _id = seat.Id;
            _send = send;
            string name = (seat.Name ?? string.Empty) + (seat.IsHero ? " (hero)" : string.Empty);
            Label = seat.Owner == 2 ? "> " + name + " <" : seat.Owner == 1 ? name + " · taken" : name;
            // The hero seat is offered to its owner only; the server decides.
            CanPick = seat.Owner != 1;
        }

        [DataSourceProperty] public string Label { get; }
        [DataSourceProperty] public bool CanPick { get; }
        public void ExecuteSelect() => _send(CoopTournamentAction.SelectSeat, _id);
    }
}
