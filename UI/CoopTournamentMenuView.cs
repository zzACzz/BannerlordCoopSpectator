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
            if (state.Running)
                return;

            try
            {
                _viewModel = new CoopTournamentMenuVM(state,
                    (action, team) => network.SendCommand(action, state.Match, team));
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
                if (_movie != null)
                    _layer.ReleaseMovie(_movie);
                MissionScreen.RemoveLayer(_layer);
            }
            _viewModel?.OnFinalize();
            _viewModel = null;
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
            CanSelect = !state.CanManage && !state.Complete;
            if (CanSelect)
                for (int team = 0; team < state.FreeSeats.Length; team++)
                    Teams.Add(new CoopTournamentTeamVM(team, state.FreeSeats[team], send));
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

        public CoopTournamentTeamVM(int team, int freeSeats, Action<CoopTournamentAction, int> send)
        {
            _team = team;
            _send = send;
            Label = "Team " + (team + 1) + " · " + freeSeats + " free";
            HasSeat = freeSeats > 0;
        }

        [DataSourceProperty] public string Label { get; }
        [DataSourceProperty] public bool HasSeat { get; }
        public void ExecuteJoin() => _send(CoopTournamentAction.SelectTeam, _team);
    }
}
