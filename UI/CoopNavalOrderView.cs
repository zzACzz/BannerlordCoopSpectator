using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CoopSpectator.GameMode;
using CoopSpectator.Infrastructure;
using CoopSpectator.MissionBehaviors;
using HarmonyLib;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View.MissionViews;
using TaleWorlds.MountAndBlade.View.MissionViews.Order;
using TaleWorlds.MountAndBlade.View.MissionViews.Singleplayer;
using TaleWorlds.MountAndBlade.ViewModelCollection.Order;
using TaleWorlds.ScreenSystem;

namespace CoopSpectator.UI
{
    // Own the lifecycle, not the menu implementation. The original naval view,
    // view models, visual providers, input handlers and order controller execute.
    internal sealed partial class CoopNavalOrderView : MissionView
    {
        private readonly Dictionary<Team, OrderController[]> _controllers = new Dictionary<Team, OrderController[]>();
        private CoopOpenSeaOrderRole _role;
        private MissionView _orderView;
        private int _revision;
        private bool _failed;
        private bool _ending;
        private bool _isDeploymentOrderView;
        private Agent _deploymentShownFor;
        private readonly List<GameEntity> _deploymentMarkers = new List<GameEntity>();
        private MissionDeploymentBoundaryMarker _boundaryRenderer;
        private Vec2[][] _shownBoundaries;
        private FieldInfo _dataSourceField, _layerField, _movieField;

        public override void OnMissionScreenTick(float dt)
        {
            base.OnMissionScreenTick(dt);
            if (_ending || _failed || MissionScreen == null) return;
            try
            {
                var owner = Mission?.GetMissionBehavior<CoopOpenSeaDuelClient>();
                bool selectingFighter = Mission?.GetMissionBehavior<CoopMissionSelectionView>()?.IsBattleSelectionOpen == true;
                if (selectingFighter ||
                    owner == null || !owner.TryGetOrderAuthority(out var agent, out var authority))
                {
                    if (selectingFighter || owner?.IsFleetDeploymentPresented != true)
                        _crewPanelSelectionToRestore = -1;
                    else if (_crewPanel != null)
                        _crewPanelSelectionToRestore = _crewPanel.SelectedShip;
                    ReleaseOrders();
                    ClearDeploymentBoundaries();
                    _deploymentShownFor = null;
                    return;
                }
                bool deployment = owner.IsFleetDeploymentPresented;
                if (!deployment)
                {
                    _crewPanelDismissed = false;
                    _crewPanelSelectionToRestore = -1;
                    CloseCrewPanel();
                    StopWatchingShipChoice();
                }
                if (_crewPanelLayer?.Input.IsKeyReleased(TaleWorlds.InputSystem.InputKey.Escape) == true &&
                    ReferenceEquals(ScreenManager.FocusedLayer, _crewPanelLayer))
                    DismissCrewPanel();
                TryShowDeploymentBoundaries(deployment ? authority.Boundaries : null);
                if (!deployment) _deploymentShownFor = null;
                if (_orderView != null && _revision == authority.Revision && ReferenceEquals(_role?.Agent, agent) &&
                    ReferenceEquals(_role.Team, agent.Team) && ReferenceEquals(_role.Controller, agent.Team.PlayerOrderController) &&
                    ReferenceEquals(_role.Controller.Owner, agent) && _isDeploymentOrderView == deployment)
                {
                    ShowFleetDeployment(owner, agent);
                    if (deployment) UpdateCrewPanel(owner);
                    return;
                }
                int previouslySelectedShip = deployment ? _crewPanel?.SelectedShip ?? _crewPanelSelectionToRestore : -1;
                _crewPanelSelectionToRestore = -1;
                ReleaseOrders();
                var placer = Mission.GetMissionBehavior<OrderTroopPlacer>();
                if (placer?.OrderFlag == null) return;
                EnsureControllers(agent.Team);
                _role = new CoopOpenSeaOrderRole(agent.Team, agent, authority.Formations, authority.Role == 1, false);
                if (Mission.IsNavalRaidBattle)
                {
                    _heardController = _role.Controller;
                    _heardController.OnOrderIssued += HearRaidOrder;
                }
                _revision = authority.Revision;
                _isDeploymentOrderView = deployment;
                var creator = CoopOpenSeaClientViews.ResolveLoadedType("TaleWorlds.MountAndBlade.View.NavalViewCreator, NavalDLC.View");
                var factory = creator.GetMethod("CreateNavalOrderUIHandler", new[] { typeof(Mission) }) ??
                    throw new MissingMethodException(creator.FullName, "CreateNavalOrderUIHandler");
                _orderView = factory.Invoke(null, new object[] { Mission }) as MissionView;
                if (_orderView?.GetType().FullName != "NavalDLC.GauntletUI.MissionViews.MissionGauntletNavalOrderUIHandler")
                    throw new InvalidOperationException("The original naval order UI override is unavailable.");
                // AddMissionView invokes OnCreated and screen initialization, not
                // these behavior callbacks. The audited UI inherits their no-ops.
                foreach (string name in new[] { "OnBehaviorInitialize", "EarlyStart", "AfterStart" })
                    if (_orderView.GetType().GetMethod(name)?.DeclaringType != typeof(MissionBehavior))
                        throw new InvalidOperationException("The native order UI behavior lifecycle changed: " + name);
                _dataSourceField = RequireField(_orderView.GetType(), "_dataSource", typeof(MissionOrderVM));
                _layerField = RequireField(_orderView.GetType(), "_gauntletLayer", typeof(GauntletLayer));
                _movieField = RequireField(_orderView.GetType(), "_movie", typeof(GauntletMovieIdentifier));
                MissionScreen.AddMissionView(_orderView);
                _orderView.OnMissionScreenActivate();
                ShowFleetDeployment(owner, agent);
                if (previouslySelectedShip >= 0) OpenCrewPanel(previouslySelectedShip);
            }
            catch (Exception ex)
            {
                _failed = true;
                try { ReleaseOrders(); }
                catch (Exception cleanup) { ModLogger.Error("CoopOpenSea: native order UI cleanup failed.", cleanup); }
                ModLogger.Error("CoopOpenSea: native order UI could not bind to the selected commander.", ex);
            }
        }

        private void TryShowDeploymentBoundaries(Vec2[][] boundaries)
        {
            try { ShowDeploymentBoundaries(boundaries); }
            catch (Exception ex)
            {
                ClearDeploymentBoundaries();
                _shownBoundaries = boundaries;
                ModLogger.Error("CoopOpenSea: could not show the authoritative deployment boundary.", ex);
            }
        }

        private void ShowDeploymentBoundaries(Vec2[][] boundaries)
        {
            if (ReferenceEquals(_shownBoundaries, boundaries)) return;
            ClearDeploymentBoundaries();
            _shownBoundaries = boundaries;
            if (boundaries == null || boundaries.Length == 0) return;

            var type = CoopOpenSeaClientViews.ResolveLoadedType(
                "NavalDLC.View.MissionViews.NavalMissionDeploymentBoundaryMarker, NavalDLC.View");
            var render = type.GetMethod("MarkLine", BindingFlags.Instance | BindingFlags.NonPublic,
                null, new[] { typeof(Vec3), typeof(Vec3), typeof(List<GameEntity>), typeof(Banner) }, null);
            if (render == null) throw new MissingMethodException(type.FullName, "MarkLine");
            if (_boundaryRenderer == null)
                _boundaryRenderer = (MissionDeploymentBoundaryMarker)Activator.CreateInstance(type, "buoy_small_a", "buoy_big_a", 20f);
            foreach (var polygon in boundaries)
            {
                for (int i = 0; i < polygon.Length; i++)
                {
                    var start = polygon[i];
                    var end = polygon[(i + 1) % polygon.Length];
                    if ((start - end).LengthSquared <= 0.001f) continue;
                    render.Invoke(_boundaryRenderer, new object[] { new Vec3(start, 0f), new Vec3(end, 0f), _deploymentMarkers, Mission.PlayerTeam.Banner });
                }
            }
        }

        private void ClearDeploymentBoundaries()
        {
            foreach (var marker in _deploymentMarkers) marker.Remove(103);
            _deploymentMarkers.Clear();
            _shownBoundaries = null;
        }

        private float _nextDeploymentOrderOpen;

        private void ShowFleetDeployment(CoopOpenSeaDuelClient owner, Agent agent)
        {
            if (!owner.IsFleetDeploymentPresented || !agent.Team.HasBots ||
                !(_dataSourceField.GetValue(_orderView) is MissionOrderVM orders) || !orders.PlayerHasAnyTroopUnderThem)
                return;

            // The order bar is the only way to choose a ship here. A new order view
            // starts with it closed, and the original deployment closes it when the
            // last ship is deselected, so it is opened again whenever it is closed.
            if (!orders.IsToggleOrderShown && Mission.CurrentTime >= _nextDeploymentOrderOpen)
            {
                _nextDeploymentOrderOpen = Mission.CurrentTime + 0.5f;
                _ownShipSelectionChange = true;
                try { orders.OpenToggleOrder(fromHold: false, displayMessage: false); }
                finally { _ownShipSelectionChange = false; }
                if (orders.IsToggleOrderShown) orders.IsTroopListShown = _crewPanel == null;
            }
            if (ReferenceEquals(_deploymentShownFor, agent) || !orders.IsToggleOrderShown ||
                MissionScreen.CombatCamera == null || !owner.TryGetFleetDeploymentView(out var target, out var eye)) return;

            var up = (eye - target).NormalizedCopy();
            var side = Vec3.CrossProduct(Vec3.Up, up).NormalizedCopy();
            MissionScreen.UpdateFreeCamera(new MatrixFrame(new Mat3(side, Vec3.CrossProduct(up, side), up), eye));
            _deploymentShownFor = agent;
            MBInformationManager.AddQuickInformation(new TextObject(Mission.IsNavalRaidBattle
                ? "{=coop_naval_raid_deployment}Raid deployment. Assign captains and crews to your ships. Press H when ready to return to your fighter."
                : "{=coop_naval_fleet_placement}Fleet deployment. Select a ship to position it or assign its crew. Press H when ready to return to your fighter."));
        }

        private OrderController _heardController;

        private void HearRaidOrder(OrderType order, MBReadOnlyList<Formation> formations, OrderController controller,
            params object[] parameters) =>
            Mission?.GetMissionBehavior<CoopOpenSeaDuelClient>()?.NoteRaidOrder(order, formations);

        private void EnsureControllers(Team team)
        {
            // A raid keeps the stock land controllers; their orders travel in stock packets.
            if (Mission.IsNavalRaidBattle) return;
            if (_controllers.TryGetValue(team, out var controllers))
            {
                if (!ReferenceEquals(team.MasterOrderController, controllers[0]) || !ReferenceEquals(team.PlayerOrderController, controllers[1]))
                    throw new InvalidOperationException("Another owner replaced the naval client order controllers.");
                return;
            }
            var type = CoopOpenSeaClientViews.ResolveLoadedType("NavalDLC.Missions.AI.TeamAI.NavalOrderController, NavalDLC");
            controllers = CoopOpenSeaOrderRole.CreateClientControllers(Mission, team, type);
            team.SetCustomOrderController(controllers[0], controllers[1]);
            _controllers.Add(team, controllers);
        }

        private void ReleaseOrders()
        {
            CloseCrewPanel();
            StopWatchingShipChoice();
            _lastCrewPanelSelection = -1;
            if (_heardController != null) _heardController.OnOrderIssued -= HearRaidOrder;
            _heardController = null;
            var view = _orderView;
            _orderView = null;
            try
            {
                if (view == null || view.MissionScreen == null) return;
                var screen = view.MissionScreen;
                var mission = view.Mission;
                var data = _dataSourceField?.GetValue(view) as MissionOrderVM;
                var layer = _layerField?.GetValue(view) as GauntletLayer;
                var movie = _movieField?.GetValue(view) as GauntletMovieIdentifier;
                try
                {
                    data?.TryCloseToggleOrder(false);
                }
                finally
                {
                    try
                    {
                        try { view.OnMissionScreenDeactivate(); }
                        finally
                        {
                            try { if (layer != null && movie != null) layer.ReleaseMovie(movie); }
                            finally { view.OnMissionScreenFinalize(); }
                        }
                    }
                    finally
                    {
                        try
                        {
                            screen.UnregisterRadialMenuObject(view);
                            if (layer != null)
                            {
                                try
                                {
                                    layer.InputRestrictions.ResetInputRestrictions();
                                    layer.IsFocusLayer = false;
                                    ScreenManager.TryLoseFocus(layer);
                                }
                                finally { screen.RemoveLayer(layer); }
                            }
                        }
                        finally
                        {
                            try { screen.UnregisterView(view); } // Skips stale per-frame container copies.
                            finally { if (mission?.MissionBehaviors.Contains(view) == true) mission.RemoveMissionBehavior(view); }
                        }
                    }
                }
            }
            finally
            {
                if (_role != null)
                {
                    // Avoid the public client ClearSelectedFormations network
                    // message after local possession has already changed sides.
                    try
                    {
                        if (ReferenceEquals(_role.Controller.Owner, _role.Agent))
                        {
                            var selected = AccessTools.Field(typeof(OrderController), "_selectedFormations")
                                .GetValue(_role.Controller) as TaleWorlds.Library.MBList<Formation>;
                            selected?.Clear();
                        }
                        _role.Release(false);
                    }
                    finally { _role = null; }
                }
                _revision = 0;
            }
        }

        public override void OnMissionScreenFinalize()
        {
            _ending = true;
            try { ClearDeploymentBoundaries(); }
            finally
            {
                try { ReleaseOrders(); }
                finally { _controllers.Clear(); base.OnMissionScreenFinalize(); }
            }
        }

        private static FieldInfo RequireField(Type type, string name, Type expected)
        {
            var field = AccessTools.Field(type, name);
            if (field?.FieldType != expected) throw new MissingFieldException(type.FullName, name);
            return field;
        }
    }
}
