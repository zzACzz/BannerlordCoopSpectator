#if !COOPSPECTATOR_DEDICATED
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CoopSpectator.Infrastructure;
using CoopSpectator.Network.Messages;
using CoopSpectator.UI;
using HarmonyLib;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace CoopSpectator.MissionBehaviors
{
    internal sealed partial class CoopOpenSeaDuelClient
    {
        private int _orderSequence;
        private readonly Dictionary<int, float> _pendingDeploymentResults = new Dictionary<int, float>();
        private readonly HashSet<int> _crewTransferResults = new HashSet<int>();
        private readonly Dictionary<int, CoopOpenSeaCrewAssignment> _crewAssignments = new Dictionary<int, CoopOpenSeaCrewAssignment>();
        private int _pendingCrewPanelOrder;
        private float _nextDeploymentResultExpiry;

        private static void InstallNavalOrderTransport(Harmony harmony, Assembly naval)
        {
            var type = naval.GetType("NavalDLC.Missions.AI.TeamAI.NavalOrderController", true);
            var methods = new[] { "SetOrder", "SetOrderWithPosition", "SetOrderWithTwoPositions",
                "SetOrderWithFormation", "SetOrderWithAgent", "SetOrderWithOrderableObject" };
            foreach (string name in methods)
                harmony.Patch(AccessTools.DeclaredMethod(type, name) ?? throw new MissingMethodException(type.FullName, name),
                    prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), "BeforeNaval" + name));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(OrderController), "IsFormationSelectable",
                    new[] { typeof(Formation), typeof(Agent) }) ??
                    throw new MissingMethodException(typeof(OrderController).FullName, "IsFormationSelectable"),
                postfix: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(AllowEmptyDeploymentShip)));
            var helper = naval.GetType("NavalDLC.NavalDLCHelpers", true);
            harmony.Patch(AccessTools.DeclaredMethod(helper, "IsAgentCaptainOfFormationShip",
                    new[] { typeof(Agent), typeof(Formation) }) ??
                    throw new MissingMethodException(helper.FullName, "IsAgentCaptainOfFormationShip"),
                prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(BeforePlayerShipTest)));
            InstallDelegateCommandToggle(harmony);
        }

        private const string ToggleOrderType =
            "TaleWorlds.MountAndBlade.ViewModelCollection.Order.Visual.Default.Orders.ToggleOrders.GenericToggleVisualOrder";
        private static MethodInfo _togglePositiveOrder;
        private Formation _delegatedOwnShip;

        // The stock crew-order menu offers "Delegate Command" for the player's
        // own ship only outside multiplayer. An optional presentation contract:
        // a changed stock menu leaves the naval mission usable without it.
        private static void InstallDelegateCommandToggle(Harmony harmony)
        {
            try
            {
                var provider = AccessTools.TypeByName("NavalDLC.View.VisualOrders.NavalTroopVisualOrderProvider");
                var toggle = AccessTools.TypeByName(ToggleOrderType);
                var orders = provider == null ? null : AccessTools.DeclaredMethod(provider, "GetOrders", Type.EmptyTypes);
                var state = toggle == null ? null : AccessTools.DeclaredMethod(toggle, "OnGetFormationHasOrder", new[] { typeof(Formation) });
                var positive = toggle == null ? null : AccessTools.PropertyGetter(toggle, "PositiveOrder");
                if (orders == null || state == null || positive?.ReturnType != typeof(OrderType))
                    throw new MissingMethodException("The stock crew-order menu contract differs.");
                harmony.Patch(orders, transpiler: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(ShowDelegateCommandToggle)));
                _togglePositiveOrder = positive;
                harmony.Patch(state, postfix: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(AfterToggleOrderState)));
            }
            catch (Exception ex)
            {
                ModLogger.Error("CoopOpenSea: the delegate-command order is unavailable.", ex);
            }
        }

        private static IEnumerable<CodeInstruction> ShowDelegateCommandToggle(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var calls = code.Where(i => i.Calls(AccessTools.PropertyGetter(typeof(GameNetwork), nameof(GameNetwork.IsMultiplayer)))).ToArray();
            if (calls.Length != 2) throw new InvalidOperationException("The stock crew-order menu contract differs.");
            foreach (var call in calls)
                call.operand = AccessTools.Method(typeof(CoopOpenSeaDuelClient), nameof(HidesDelegateCommandToggle));
            return code;
        }

        private static bool HidesDelegateCommandToggle()
        {
            if (!GameNetwork.IsMultiplayer) return false;
            var mission = Mission.Current;
            var owner = GameNetwork.IsClient ? mission?.GetMissionBehavior<CoopOpenSeaDuelClient>() : null;
            return owner == null || !ReferenceEquals(owner.Mission, mission) || owner._isRaid;
        }

        // Formation AI state is not replicated. The menu reads the state this
        // client last requested for its own ship.
        private static void AfterToggleOrderState(object __instance, Formation formation, ref bool? __result)
        {
            if (!GameNetwork.IsClient || formation == null || _togglePositiveOrder == null ||
                (OrderType)_togglePositiveOrder.Invoke(__instance, null) != OrderType.AIControlOn) return;
            var mission = Mission.Current;
            var owner = mission?.GetMissionBehavior<CoopOpenSeaDuelClient>();
            if (owner == null || !ReferenceEquals(owner.Mission, mission)) return;
            __result = owner._isRaid ? owner.IsRaidFormationDelegated(formation) : owner.IsOwnShipDelegated(formation);
        }

        private readonly HashSet<Formation> _delegatedRaidFormations = new HashSet<Formation>();
        private int _delegatedRaidRevision;

        // Stock rule: any other order returns a delegated formation to its
        // commander. The server binds a changed role as player-commanded.
        internal void NoteRaidOrder(OrderType order, IEnumerable<Formation> formations)
        {
            if (!_isRaid || formations == null || !TryGetOrderAuthority(out _, out var authority) ||
                authority.Phase != CoopBattlePhase.BattleActive) return;
            if (_delegatedRaidRevision != authority.Revision) _delegatedRaidFormations.Clear();
            _delegatedRaidRevision = authority.Revision;
            foreach (var formation in formations.ToArray())
            {
                if (order == OrderType.AIControlOn) _delegatedRaidFormations.Add(formation);
                else _delegatedRaidFormations.Remove(formation);
            }
        }

        private bool IsRaidFormationDelegated(Formation formation) =>
            _delegatedRaidRevision == _orderAuthority?.Revision && _delegatedRaidFormations.Contains(formation);

        // Stock rules: taking the helm, leaving the ship or any other order to
        // the own ship returns command to the player.
        private bool IsOwnShipDelegated(Formation formation)
        {
            if (_delegatedOwnShip == null) return false;
            var main = Agent.Main;
            var ship = _ships.FirstOrDefault(s => ReferenceEquals(CurrentReplicaFormation(s), _delegatedOwnShip));
            if (main?.IsActive() != true || !ReferenceEquals(main.Formation, _delegatedOwnShip) || ship?.Root == null ||
                _orderAuthority?.Phase != CoopBattlePhase.BattleActive || ReferenceEquals(_controls.Helm(ship.Root)?.PilotAgent, main))
                _delegatedOwnShip = null;
            return _delegatedOwnShip != null && ReferenceEquals(_delegatedOwnShip, formation);
        }

        // The stock test assumes the player sails formation 0. A commander who
        // moved to another ship then got crew orders for the ship left behind
        // and ship orders for the one boarded. Own ship = current formation.
        private static bool BeforePlayerShipTest(Agent agent, Formation formation, ref bool __result)
        {
            if (!GameNetwork.IsClient || agent == null || formation == null || !ReferenceEquals(agent, Agent.Main)) return true;
            var mission = Mission.Current;
            var owner = mission?.GetMissionBehavior<CoopOpenSeaDuelClient>();
            if (owner == null || !ReferenceEquals(owner.Mission, mission) || owner._isRaid) return true;
            __result = owner.IsCurrentPlayerShip(agent, formation);
            return false;
        }

        private bool IsCurrentPlayerShip(Agent agent, Formation formation) =>
            agent.IsActive() && ReferenceEquals(agent.Formation, formation) &&
            _ships.Any(ship => ReferenceEquals(CurrentReplicaFormation(ship), formation));

        // The stock rule needs a living crew member. During fleet placement a
        // ship emptied through the crew panel must stay selectable by its
        // number, or its crew can never be moved back. Selection is local:
        // the server ignores stock selection packets in an owned naval mission.
        private static void AllowEmptyDeploymentShip(OrderController __instance, Formation formation,
            Agent selectorAgent, ref bool __result)
        {
            if (__result || formation == null || selectorAgent == null) return;
            var owner = NavalOrderOwner(__instance);
            if (owner != null) __result = owner.IsEmptyDeploymentShip(__instance, formation, selectorAgent);
        }

        private bool IsEmptyDeploymentShip(OrderController controller, Formation formation, Agent selector) =>
            formation.CountOfUnits == 0 && IsFleetDeploymentPresented &&
            TryGetOrderAuthority(out var commander, out var authority) &&
            ReferenceEquals(selector, commander) && ReferenceEquals(controller.Owner, commander) &&
            ReferenceEquals(formation.Team, commander.Team) && authority.Formations.Contains(formation.Index) &&
            _ships.Any(ship => ReferenceEquals(CurrentReplicaFormation(ship), formation));

        private static CoopOpenSeaDuelClient NavalOrderOwner(OrderController controller)
        {
            if (!GameNetwork.IsClient) return null;
            var mission = Mission.Current;
            if (mission == null || controller?.Team == null || !ReferenceEquals(controller.Team.Mission, mission)) return null;
            var owner = mission.GetMissionBehavior<CoopOpenSeaDuelClient>();
            return owner != null && ReferenceEquals(owner.Mission, mission) ? owner : null;
        }

        // Return false for every exact-owned call, including rejected/stale UI
        // calls: falling through would run authoritative ship algorithms locally.
        private bool SendNavalOrder(OrderController controller, CoopOpenSeaOrderKind kind, OrderType order,
            Vec3 position = default, Vec3 secondPosition = default, Formation formation = null,
            Agent agent = null)
        {
            if (!TryGetOrderAuthority(out var controlled, out var authority) ||
                !ReferenceEquals(controller.Owner, controlled) ||
                !ReferenceEquals(controller.Team, controlled.Team) || _orderSequence == int.MaxValue ||
                !CoopOpenSeaOrderMessage.Supports(kind, order) || !CoopOpenSeaOrderMessage.IsFinitePosition(position) ||
                !CoopOpenSeaOrderMessage.IsFinitePosition(secondPosition)) return false;
            if (order == OrderType.LookAtDirection && !CanPlaceDeploymentShips(controller.Team)) return false;
            if (controller.SelectedFormations == null) return false;
            // The server rejects a whole order naming a crewless ship. Keep
            // "all ships" orders working while an emptied ship is selected.
            var formations = controller.SelectedFormations.Where(f => f.CountOfUnits > 0).ToArray();
            if (formations.Length == 0) formations = controller.SelectedFormations.ToArray();
            if (formations.Length == 0 || formations.Length > CoopOpenSeaOrderMessage.MaxSelectedShips) return false;
            var selected = formations.Select(f => ReferenceEquals(f.Team, controller.Team) && authority.Formations.Contains(f.Index) ?
                _ships.FirstOrDefault(s => ReferenceEquals(CurrentReplicaFormation(s), f)) : null).ToArray();
            if (selected.Any(s => s?.Root == null || s.Revision <= 0) || selected.Distinct().Count() != selected.Length) return false;
            bool ownShip = formations.Length == 1 && IsCurrentPlayerShip(controlled, formations[0]);
            bool delegation = order == OrderType.AIControlOn || order == OrderType.AIControlOff;
            if (delegation && (!ownShip || authority.Phase != CoopBattlePhase.BattleActive)) return false;
            var targetId = new MissionObjectId(-1);
            if (kind == CoopOpenSeaOrderKind.Formation)
            {
                var ship = _ships.FirstOrDefault(s =>
                    formation != null && ReferenceEquals(formation.Team?.Mission, Mission) &&
                    ReferenceEquals(formation.Team, formation.Team.Side == TaleWorlds.Core.BattleSideEnum.Attacker ? Mission.AttackerTeam : Mission.DefenderTeam) &&
                    ReferenceEquals(CurrentReplicaFormation(s), formation));
                if (ship?.Root == null || ship.Revision <= 0) return false;
                targetId = ship.Root.Id;
            }
            if (kind == CoopOpenSeaOrderKind.Agent && (agent?.IsActive() != true || !ReferenceEquals(agent.Team, controller.Team))) return false;
            var command = new CoopOpenSeaOrderMessage(_openingId, controlled.Index, ++_orderSequence, kind, order,
                selected.Select(s => s.Root.Id).ToArray(), targetId, kind == CoopOpenSeaOrderKind.Agent ? agent.Index : -1,
                position, secondPosition);
            SendNavalCommand(command, command.IsPlacement && authority.Phase == CoopBattlePhase.Deployment);
            if (ownShip) _delegatedOwnShip = order == OrderType.AIControlOn ? formations[0] : null;
            return false;
        }

        private void SendNavalCommand(CoopOpenSeaOrderMessage command, bool expectResult)
        {
            if (expectResult)
            {
                float expires = Mission.CurrentTime + 5f;
                if (_pendingDeploymentResults.Count == 0) _nextDeploymentResultExpiry = expires;
                _pendingDeploymentResults.Add(command.Sequence, expires);
                if (command.IsCrewTransfer) _crewTransferResults.Add(command.Sequence);
            }
            GameNetwork.BeginModuleEventAsClient();
            try { GameNetwork.WriteMessage(command); }
            finally { GameNetwork.EndModuleEventAsClient(); }
        }

        private void HandleDeploymentResult(GameNetworkMessage raw)
        {
            if (!GameNetwork.IsClient || !ReferenceEquals(Mission.Current, Mission) || Mission.MissionEnded ||
                !(raw is CoopOpenSeaDeploymentResult result) || result.OpeningId != _openingId ||
                !result.IsValid() || !_pendingDeploymentResults.Remove(result.Sequence)) return;
            bool crewTransfer = _crewTransferResults.Remove(result.Sequence);
            bool panelOrder = _pendingCrewPanelOrder == result.Sequence;
            if (panelOrder) _pendingCrewPanelOrder = 0;
            Mission.GetMissionBehavior<CoopNavalOrderView>()?.MarkCrewPanelDirty();
            var message = crewTransfer && result.Status == CoopOpenSeaDeploymentStatus.Applied ?
                new TextObject("{=coop_naval_crew_applied}Crew transferred.") :
                panelOrder && result.Status == CoopOpenSeaDeploymentStatus.Applied ?
                    new TextObject("{=coop_naval_crew_panel_applied}Deployment updated.") : DeploymentResultText(result);
            if (message != null) MBInformationManager.AddQuickInformation(message);
        }

        private void ExpireDeploymentResult()
        {
            if (_pendingDeploymentResults.Count == 0) return;
            if (Mission.MissionEnded)
            {
                _pendingDeploymentResults.Clear();
                _crewTransferResults.Clear();
                return;
            }
            float now = Mission.CurrentTime;
            if (now < _nextDeploymentResultExpiry) return;
            var expired = _pendingDeploymentResults.Where(request => request.Value <= now).Select(request => request.Key).ToArray();
            foreach (int sequence in expired)
            {
                _pendingDeploymentResults.Remove(sequence);
                _crewTransferResults.Remove(sequence);
                if (_pendingCrewPanelOrder == sequence) _pendingCrewPanelOrder = 0;
            }
            if (expired.Length > 0) Mission.GetMissionBehavior<CoopNavalOrderView>()?.MarkCrewPanelDirty();
            if (_pendingDeploymentResults.Count > 0) _nextDeploymentResultExpiry = _pendingDeploymentResults.Values.Min();
            if (expired.Length > 0 && _orderAuthority?.Phase == CoopBattlePhase.Deployment)
                MBInformationManager.AddQuickInformation(new TextObject("{=coop_naval_order_unconfirmed}Deployment order was not confirmed."));
        }

        private static TextObject DeploymentResultText(CoopOpenSeaDeploymentResult result)
        {
            switch (result.Status)
            {
                case CoopOpenSeaDeploymentStatus.Applied: return null;
                case CoopOpenSeaDeploymentStatus.Capacity:
                    if (result.Available == 0)
                        return new TextObject("{=coop_naval_order_no_places}There are no free places for more crew. Unseat some crew, unlock a locked ship or return a removed ship to the battle.");
                    return new TextObject("{=coop_naval_order_capacity}The destination ship can take {COUNT} more crew.")
                        .SetTextVariable("COUNT", result.Available);
                case CoopOpenSeaDeploymentStatus.SourceEmpty:
                    return new TextObject("{=coop_naval_order_source_empty}Leave at least one active crew member on the source ship.");
                case CoopOpenSeaDeploymentStatus.CrewChanged:
                    return new TextObject("{=coop_naval_order_crew_changed}Some selected fighters are no longer available. Select the crew again.");
                case CoopOpenSeaDeploymentStatus.Failed:
                    return new TextObject("{=coop_naval_order_failed}The game could not complete the deployment order.");
                default:
                    return new TextObject("{=coop_naval_order_unavailable}That deployment order is unavailable for this selection or position.");
            }
        }

        // Raid hulls follow the landing routes authored in the scene; a raid
        // fleet is deployed by captain and crew only.
        internal bool CanPlaceDeploymentShips(Team team) => !_isRaid && HasDeploymentFleet(team);

        private bool HasDeploymentFleet(Team team) =>
            team != null && ReferenceEquals(team, Mission.PlayerTeam) &&
            _orderAuthority?.Phase == CoopBattlePhase.Deployment && !Mission.MissionEnded &&
            _ships.Count(ship => ReferenceEquals(CurrentReplicaFormation(ship)?.Team, team) ||
                ship.InReserve && !ship.Removed && ship.Side == team.Side) >= 2;

        internal bool CanManageDeploymentShips(Team team) =>
            _orderAuthority?.Role == 1 && HasDeploymentFleet(team);

        internal void OpenDeploymentCaptainSelection(OrderController controller)
        {
            if (!TryGetSelectedDeploymentShip(controller, out var destination, out _))
            {
                MBInformationManager.AddQuickInformation(new TextObject("{=coop_naval_captain_single}Select one ship to assign its captain."));
                return;
            }
            Mission.GetMissionBehavior<CoopNavalOrderView>()?.OpenCrewPanel(destination.ObjectId);
        }

        private bool TryGetSelectedDeploymentShip(OrderController controller, out ClientShip ship, out Formation formation)
        {
            ship = null;
            formation = null;
            if (!CanManageDeploymentShips(controller.Team) || !TryGetOrderAuthority(out var actor, out var authority) ||
                !ReferenceEquals(actor, controller.Owner) || controller.SelectedFormations.Count != 1) return false;
            formation = controller.SelectedFormations[0];
            if (!ReferenceEquals(formation.Team, controller.Team) || !authority.Formations.Contains(formation.Index)) return false;
            var selected = formation;
            ship = _ships.FirstOrDefault(candidate => ReferenceEquals(CurrentReplicaFormation(candidate), selected));
            return ship != null;
        }

        private static string GetDeploymentCrewEntry(Agent agent) =>
            CoopMissionSpawnLogic.TryGetMaterializedBattleResultEntryId(agent, out string entryId) ? entryId : null;

        // A replica agent is built from a multiplayer template, so its own name is the
        // template's. The campaign name lives in the roster entry.
        internal static string DeploymentDisplayName(Agent agent) =>
            BattleSnapshotRuntimeState.ResolveEntryDisplayName(
                BattleSnapshotRuntimeState.GetEntryState(GetDeploymentCrewEntry(agent)), agent.Name.ToString());

        private bool IsPlayerOccupant(Agent agent) =>
            agent != null && (ReferenceEquals(agent, Mission.MainAgent) || agent.MissionPeer != null);

        private void SendDeploymentCaptain(OrderController controller, ClientShip destination, Formation formation, Agent candidate)
        {
            if (_pendingCrewPanelOrder != 0 || _orderSequence == int.MaxValue ||
                !TryGetOrderAuthority(out var actor, out var authority) || authority.Role != 1 ||
                !ReferenceEquals(actor, controller.Owner) || !CanManageDeploymentShips(controller.Team) ||
                !authority.Formations.Contains(formation.Index) ||
                !ReferenceEquals(CurrentReplicaFormation(destination), formation) ||
                (candidate?.Index ?? -1) == destination.DeploymentCommanderIndex) return;
            var source = MissionObjectId.Invalid;
            if (candidate != null)
            {
                if (!IsDeploymentHero(candidate, formation.Team)) return;
                var ship = _ships.FirstOrDefault(item => ReferenceEquals(CurrentReplicaFormation(item), candidate.Formation));
                if (ship == null) return;
                source = ship.Root.Id;
            }
            var command = new CoopOpenSeaOrderMessage(_openingId, actor.Index, ++_orderSequence,
                CoopOpenSeaOrderKind.DeploymentCaptain, OrderType.Transfer, new[] { destination.Root.Id },
                source, candidate?.Index ?? -1, Vec3.Zero, Vec3.Zero);
            _pendingCrewPanelOrder = command.Sequence;
            SendNavalCommand(command, true);
            Mission.GetMissionBehavior<CoopNavalOrderView>()?.MarkCrewPanelDirty();
        }

        private bool IsDeploymentHero(Agent agent, Team team) =>
            agent?.IsActive() == true && agent.IsHuman && agent.Formation != null &&
            ReferenceEquals(agent.Team, team) && !_offFleetReplicaCrew.Contains(agent.Index) &&
            BattleSnapshotRuntimeState.GetEntryState(GetDeploymentCrewEntry(agent))?.IsHero == true;

        internal void OpenDeploymentShipAssignment(OrderController controller)
        {
            if (!TryGetSelectedDeploymentShip(controller, out var ship, out var source))
            {
                MBInformationManager.AddQuickInformation(new TextObject("{=coop_naval_transfer_single}Select one ship to reassign."));
                return;
            }
            var choices = new List<InquiryElement>();
            foreach (var formation in controller.Team.FormationsIncludingEmpty)
            {
                if (formation.Index == source.Index || formation.Index < 0 ||
                    formation.Index >= (int)FormationClass.NumberOfRegularFormations ||
                    !ReferenceEquals(formation.Team, source.Team)) continue;
                var other = _ships.FirstOrDefault(candidate => ReferenceEquals(CurrentReplicaFormation(candidate), formation));
                if (other == null ? formation.CountOfUnits != 0 || formation.Captain != null :
                    !_orderAuthority.Formations.Contains(formation.Index)) continue;
                var label = new TextObject(other == null ? "{=coop_naval_transfer_slot}Formation {NUMBER} (empty)" :
                    "{=coop_naval_transfer_swap}Formation {NUMBER} (swap with {SHIP})")
                    .SetTextVariable("NUMBER", formation.Index + 1);
                if (other != null) label.SetTextVariable("SHIP", other.Origin.Name);
                choices.Add(new InquiryElement((formation, other), label.ToString(), null));
            }
            if (choices.Count == 0)
            {
                MBInformationManager.AddQuickInformation(new TextObject("{=coop_naval_transfer_none}No formation is available."));
                return;
            }
            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                new TextObject("{=coop_naval_transfer_ship}Reassign Ship").ToString(),
                new TextObject("{=coop_naval_transfer_target}Choose a formation for {SHIP}.").SetTextVariable("SHIP", ship.Origin.Name).ToString(),
                choices, true, 1, 1, GameTexts.FindText("str_done").ToString(), GameTexts.FindText("str_cancel").ToString(),
                selected =>
                {
                    if (selected.Count == 1 && selected[0].Identifier is ValueTuple<Formation, ClientShip> choice &&
                        TryGetSelectedDeploymentShip(controller, out var current, out var currentFormation) &&
                        ReferenceEquals(current, ship) && ReferenceEquals(currentFormation, source))
                        SendDeploymentShip(controller.Owner, current, choice.Item1, choice.Item2);
                }, null), false, true);
        }

        private void SendDeploymentShip(Agent actor, ClientShip ship, Formation destination, ClientShip other)
        {
            if (_orderSequence == int.MaxValue ||
                !ReferenceEquals(other, _ships.FirstOrDefault(candidate => ReferenceEquals(CurrentReplicaFormation(candidate), destination))))
                return;
            var command = new CoopOpenSeaOrderMessage(_openingId, actor.Index, ++_orderSequence,
                CoopOpenSeaOrderKind.DeploymentShip, OrderType.Transfer, new[] { ship.Root.Id },
                other?.Root.Id ?? MissionObjectId.Invalid, destination.Index, Vec3.Zero, Vec3.Zero);
            SendNavalCommand(command, true);
        }

        internal void OpenDeploymentCrewTransfer(OrderController controller)
        {
            if (!TryGetSelectedDeploymentShip(controller, out var source, out _))
            {
                MBInformationManager.AddQuickInformation(new TextObject("{=coop_naval_crew_single}Select the ship to transfer crew from."));
                return;
            }
            Mission.GetMissionBehavior<CoopNavalOrderView>()?.OpenCrewPanel(source.ObjectId);
        }

        private void HandleCrewAssignment(GameNetworkMessage raw)
        {
            if (!GameNetwork.IsClient || !ReferenceEquals(Mission, Mission.Current) || Mission.MissionEnded ||
                !(raw is CoopOpenSeaCrewAssignment assignment) || !assignment.IsValid() || assignment.OpeningId != _openingId) return;
            if (assignment.Manual) _crewAssignments[assignment.AgentIndex] = assignment;
            else _crewAssignments.Remove(assignment.AgentIndex);
            if (assignment.OffFleet) _offFleetReplicaCrew.Add(assignment.AgentIndex);
            else if (_offFleetReplicaCrew.Remove(assignment.AgentIndex))
            {
                var agent = Mission.MissionNetworkHelper.GetAgentFromIndex(assignment.AgentIndex, canBeNull: true);
                if (agent?.IsActive() == true) agent.AgentVisuals.SetVisible(true);
            }
            if (assignment.BelowDeck) _belowDeckReplicaCrew.Add(assignment.AgentIndex);
            else _belowDeckReplicaCrew.Remove(assignment.AgentIndex);
            Mission.GetMissionBehavior<CoopNavalOrderView>()?.MarkCrewPanelDirty();
        }

        private readonly HashSet<int> _offFleetReplicaCrew = new HashSet<int>();
        // Hidden fighters that wait below a ship's deck: they have a ship.
        private readonly HashSet<int> _belowDeckReplicaCrew = new HashSet<int>();

        private bool IsUnassignedCrew(Agent agent) => agent?.IsActive() == true && agent.IsHuman &&
            _offFleetReplicaCrew.Contains(agent.Index) && !_belowDeckReplicaCrew.Contains(agent.Index);

        private int UnassignedCrewCount(Team team) => _offFleetReplicaCrew.Count(index =>
            Mission.MissionNetworkHelper.GetAgentFromIndex(index, canBeNull: true) is Agent agent &&
            IsUnassignedCrew(agent) && ReferenceEquals(agent.Team, team));

        private void HideOffFleetReplicaCrew()
        {
            foreach (int index in _offFleetReplicaCrew)
            {
                var agent = Mission.MissionNetworkHelper.GetAgentFromIndex(index, canBeNull: true);
                if (agent?.IsActive() == true) agent.AgentVisuals.SetVisible(false);
            }
            if (!Mission.IsDeploymentFinished) return;
            _offFleetReplicaCrew.Clear();
            _belowDeckReplicaCrew.Clear();
        }

        private bool IsReservedCrew(Agent agent) =>
            _crewAssignments.TryGetValue(agent.Index, out var assignment) && assignment.Reserved;

        internal bool RefreshCrewPanel(CoopNavalCrewPanelVM panel)
        {
            if (!IsFleetDeploymentPresented || !TryGetOrderAuthority(out var commander, out var authority)) return false;
            var controller = commander.Team.PlayerOrderController;
            var fleet = _ships.Select(ship => (Ship: ship, Formation: CurrentReplicaFormation(ship)))
                .Where(pair => ReferenceEquals(pair.Formation?.Team, commander.Team) &&
                    authority.Formations.Contains(pair.Formation.Index))
                .OrderBy(pair => pair.Formation.Index).ToArray();
            var selected = fleet.FirstOrDefault(pair => pair.Ship.ObjectId == panel.SelectedShip);
            var reserve = _ships.Where(ship => ship.InReserve && !ship.Removed && ship.Side == commander.Team.Side)
                .OrderBy(ship => ship.Slot).ToArray();
            var selectedReserve = reserve.FirstOrDefault(ship => ship.ObjectId == panel.SelectedShip);
            if (selected.Ship == null && selectedReserve == null) return false;
            bool waiting = _pendingCrewPanelOrder != 0;
            var activeFighters = Mission.AllAgents.Where(agent => agent.IsHuman && agent.IsActive() &&
                ReferenceEquals(agent.Team, commander.Team) && !_offFleetReplicaCrew.Contains(agent.Index))
                .ToLookup(agent => agent.Formation);
            var unassigned = _isRaid ? Array.Empty<Agent>() : Mission.AllAgents.Where(agent => IsUnassignedCrew(agent) &&
                ReferenceEquals(agent.Team, commander.Team)).OrderBy(agent => agent.Index).ToArray();
            // Emptying leaves one fighter aboard, so a ship held by a single fighter
            // has nobody to give unless troops wait below its deck.
            bool canUnseatAll = !_isRaid && fleet.Any(pair => !pair.Ship.DeploymentCrewLocked &&
                (pair.Formation.CountOfUnits > 1 || pair.Ship.DeploymentBelowDeck > 0));
            var captains = fleet.SelectMany(pair => activeFighters[pair.Formation])
                .Where(agent => IsDeploymentHero(agent, commander.Team))
                .ToDictionary(agent => agent.Index);
            var ships = fleet.Select(pair => new CoopNavalCrewShipVM(pair.Ship.ObjectId,
                pair.Ship.Origin.Name.ToString(), pair.Formation.CountOfUnits,
                pair.Formation.Index + 1, activeFighters[pair.Formation].Count(IsReservedCrew), pair.Ship.DeploymentCrewLocked, id =>
                {
                    if (!panel.Waiting && TryGetOrderAuthority(out var actor, out var current) &&
                        ReferenceEquals(actor, commander) && ReferenceEquals(controller.Owner, commander) &&
                        ReferenceEquals(CurrentReplicaFormation(pair.Ship), pair.Formation) &&
                        current.Formations.Contains(pair.Formation.Index))
                    {
                        controller.ClearSelectedFormations();
                        controller.SelectFormation(pair.Formation);
                        panel.SelectShip(id);
                    }
                },
                captains.TryGetValue(pair.Ship.DeploymentCommanderIndex, out var captain) ? captain : null,
                waiting ? (Action)null : () => SendDeploymentCaptain(controller, pair.Ship, pair.Formation, panel.SelectedCaptain),
                waiting ? (Action)null : () => SendCrewPanelAction(pair.Ship.ObjectId, CoopOpenSeaOrderKind.DeploymentSetCrewLock))
                {
                    Capacity = pair.Ship.Origin.MainDeckCrewCapacity, BelowDeck = pair.Ship.DeploymentBelowDeck,
                    TooFewCrew = !_isRaid && fleet.Length > 1 && pair.Formation.CountOfUnits < MinimumShipCrew
                })
                .Concat(reserve.Select(ship => new CoopNavalCrewShipVM(ship.ObjectId,
                    ship.Origin.Name.ToString(), null, ship.Slot + 1, 0, false, panel.SelectShip, null, null, null))).ToArray();
            var fighters = new List<CoopNavalCrewFighterVM>();
            var selectedPartners = new List<CoopNavalCrewChoiceVM>();
            if (selectedReserve != null)
            {
                panel.UpdateTransferPartners(selectedPartners);
                panel.Refresh(ships, Array.Empty<CoopNavalCrewChoiceVM>(), fighters, captains.Values, waiting,
                    selectedReserve.Origin.Name.ToString(), false, false, restoreShip: true,
                    unassigned: unassigned.Length, canUnseatAll: canUnseatAll);
                return true;
            }
            var choices = new List<CoopNavalCrewChoiceVM>();
            foreach (var pair in fleet)
            {
                bool aboard = ReferenceEquals(pair.Ship, selected.Ship);
                // Other cards keep the selected ship as their common endpoint.
                // The selected card has an explicitly named partner in larger fleets.
                var partner = !aboard ? selected : fleet.Length == 2
                    ? fleet.First(item => !ReferenceEquals(item.Ship, pair.Ship)) : default;
                if (partner.Ship != null && !pair.Ship.DeploymentCrewLocked && !partner.Ship.DeploymentCrewLocked)
                {
                    var choice = CreateCrewChoice(controller, commander, pair.Ship, pair.Formation,
                        partner.Ship, partner.Formation);
                    if (choice != null) choices.Add(choice);
                    if (!aboard && fleet.Length > 2)
                    {
                        var selectedChoice = CreateCrewChoice(controller, commander, selected.Ship, selected.Formation,
                            pair.Ship, pair.Formation, panel);
                        if (selectedChoice != null) selectedPartners.Add(selectedChoice);
                    }
                }

                var groups = activeFighters[pair.Formation]
                    .Where(agent => aboard || !IsReservedCrew(agent))
                    .Select(agent => (Agent: agent, Entry: BattleSnapshotRuntimeState.GetEntryState(GetDeploymentCrewEntry(agent))))
                    .GroupBy(item =>
                    {
                        var type = string.IsNullOrEmpty(item.Entry?.OriginalCharacterId)
                            ? item.Entry?.CharacterId : item.Entry.OriginalCharacterId;
                        // A fighter a player controls gets a row of its own, like a hero: the
                        // server moves such a fighter only one at a time.
                        return (Type: type, Individual: item.Entry?.IsHero != false || string.IsNullOrEmpty(type) ||
                            IsPlayerOccupant(item.Agent) ? item.Agent.Index : -1);
                    });
                foreach (var group in groups)
                {
                    var sample = group.First();
                    var troopName = BattleSnapshotRuntimeState.ResolveEntryDisplayName(sample.Entry, sample.Agent.Name.ToString());
                    var eligible = group.Select(item => item.Agent)
                        .Where(agent => CanTransferDeploymentCrew(agent, pair.Formation))
                        .OrderBy(agent => agent.Index).ToArray();
                    bool individual = group.Key.Individual >= 0;
                    int leaveAboard = individual && ReferenceEquals(sample.Agent, commander) ? 0 : 1;
                    int max = Math.Min(Math.Min(eligible.Length, pair.Formation.CountOfUnits - leaveAboard),
                        Math.Min(CoopOpenSeaOrderMessage.MaxCrewTransfer,
                            selected.Ship.Origin.MainDeckCrewCapacity - selected.Formation.CountOfUnits));
                    void Transfer(int count)
                    {
                        var movers = eligible.Take(count).ToArray();
                        if (panel.SelectedShip != selected.Ship.ObjectId || count < 1 || count > max ||
                            !TryResolveCrewTransfer(controller, commander, pair.Ship, pair.Formation, selected.Ship, selected.Formation) ||
                            movers.Any(agent => !CanTransferDeploymentCrew(agent, pair.Formation)))
                        {
                            CancelStaleCrewPanel();
                            return;
                        }
                        SendDeploymentCrew(controller, pair.Ship, selected.Ship, movers, individual
                            ? CoopOpenSeaOrderKind.DeploymentAssignFighter : CoopOpenSeaOrderKind.DeploymentAssignTroopType);
                    }
                    var transfer = !aboard && !waiting && max > 0 && !pair.Ship.DeploymentCrewLocked &&
                        !selected.Ship.DeploymentCrewLocked ? (Action<int>)Transfer : null;
                    // The selected ship's own fighters can be taken off it instead. A fighter
                    // a player controls stays aboard, and so does the last fighter.
                    var leaving = eligible.Where(agent => !IsPlayerOccupant(agent)).ToArray();
                    int unseatMax = aboard && !_isRaid && !waiting && !pair.Ship.DeploymentCrewLocked
                        ? Math.Max(0, Math.Min(Math.Min(leaving.Length, pair.Formation.CountOfUnits - 1),
                            CoopOpenSeaOrderMessage.MaxCrewTransfer)) : 0;
                    void Unseat(int count)
                    {
                        var movers = leaving.Take(count).ToArray();
                        if (panel.SelectedShip != selected.Ship.ObjectId || count < 1 || count > unseatMax ||
                            !ReferenceEquals(CurrentReplicaFormation(pair.Ship), pair.Formation) ||
                            movers.Any(agent => !CanTransferDeploymentCrew(agent, pair.Formation)))
                        {
                            CancelStaleCrewPanel();
                            return;
                        }
                        SendDeploymentPool(CoopOpenSeaOrderKind.DeploymentUnseatCrew, pair.Ship, movers);
                    }
                    fighters.Add(new CoopNavalCrewFighterVM(troopName, pair.Formation.Index + 1, aboard,
                        group.Count(), group.Count(item => IsReservedCrew(item.Agent)),
                        aboard ? unseatMax : Math.Max(0, max),
                        aboard ? (unseatMax > 0 ? (Action<int>)Unseat : null) : transfer, sample.Agent));
                }
            }
            // Fighters without a ship are offered for the selected ship's free deck places.
            int seats = selected.Ship.DeploymentCrewLocked ? 0 : Math.Max(0, Math.Min(
                selected.Ship.Origin.MainDeckCrewCapacity - selected.Formation.CountOfUnits,
                selected.Ship.Origin.TotalCrewCapacity - selected.Formation.CountOfUnits - selected.Ship.DeploymentBelowDeck));
            var waitingGroups = unassigned
                .Select(agent => (Agent: agent, Entry: BattleSnapshotRuntimeState.GetEntryState(GetDeploymentCrewEntry(agent))))
                .GroupBy(item =>
                {
                    var type = string.IsNullOrEmpty(item.Entry?.OriginalCharacterId)
                        ? item.Entry?.CharacterId : item.Entry.OriginalCharacterId;
                    return (Type: type, Individual: item.Entry?.IsHero != false || string.IsNullOrEmpty(type) ? item.Agent.Index : -1);
                });
            foreach (var waitingGroup in waitingGroups)
            {
                var first = waitingGroup.First();
                var candidates = waitingGroup.Select(item => item.Agent).ToArray();
                int seatMax = Math.Min(Math.Min(candidates.Length, seats), CoopOpenSeaOrderMessage.MaxCrewTransfer);
                void Seat(int count)
                {
                    var movers = candidates.Take(count).ToArray();
                    if (panel.SelectedShip != selected.Ship.ObjectId || count < 1 || count > seatMax ||
                        !ReferenceEquals(CurrentReplicaFormation(selected.Ship), selected.Formation) ||
                        movers.Any(agent => !IsUnassignedCrew(agent)))
                    {
                        CancelStaleCrewPanel();
                        return;
                    }
                    SendDeploymentPool(CoopOpenSeaOrderKind.DeploymentSeatCrew, selected.Ship, movers);
                }
                fighters.Add(new CoopNavalCrewFighterVM(
                    BattleSnapshotRuntimeState.ResolveEntryDisplayName(first.Entry, first.Agent.Name.ToString()),
                    0, false, candidates.Length, 0, Math.Max(0, seatMax),
                    !waiting && seatMax > 0 ? (Action<int>)Seat : null, first.Agent, unassigned: true));
            }
            var selectedSlider = panel.UpdateTransferPartners(selectedPartners);
            if (selectedSlider != null) choices.Add(selectedSlider);
            panel.Refresh(ships, choices, fighters, captains.Values, waiting, DeploymentShipLabel(selected.Ship, selected.Formation),
                !_isRaid && activeFighters[selected.Formation].Any(agent => _crewAssignments.ContainsKey(agent.Index) && !IsReservedCrew(agent)),
                !_isRaid && activeFighters[selected.Formation].Any(IsReservedCrew),
                reserveShip: !_isRaid && fleet.Length > 1 && !selected.Ship.DeploymentCrewLocked && !IsPlayerOccupant(selected.Formation.Captain) &&
                    !IsPlayerOccupant(_controls.Helm(selected.Ship.Root).PilotAgent) &&
                    !activeFighters[selected.Formation].Any(agent => IsPlayerOccupant(agent) || IsReservedCrew(agent)),
                hasReserve: !_isRaid, unassigned: unassigned.Length,
                canUnseatShip: !_isRaid && !selected.Ship.DeploymentCrewLocked &&
                    (selected.Formation.CountOfUnits > 1 || selected.Ship.DeploymentBelowDeck > 0),
                canUnseatAll: canUnseatAll);
            return true;
        }

        internal void SendCrewPanelAction(int shipId, CoopOpenSeaOrderKind kind)
        {
            if (_pendingCrewPanelOrder != 0 || _orderSequence == int.MaxValue || !IsFleetDeploymentPresented ||
                !TryGetOrderAuthority(out var commander, out var authority)) return;
            if (_isRaid && kind != CoopOpenSeaOrderKind.DeploymentSetCrewLock)
            {
                MBInformationManager.AddQuickInformation(new TextObject(
                    "{=coop_naval_raid_fixed_ships}Raid ships follow fixed landing routes. Assign captains and crews instead."));
                return;
            }
            var ship = _ships.FirstOrDefault(candidate => candidate.ObjectId == shipId);
            var formation = CurrentReplicaFormation(ship);
            if (kind == CoopOpenSeaOrderKind.DeploymentRestoreShip)
            {
                if (ship?.InReserve != true || ship.Removed || ship.Side != commander.Team.Side) return;
            }
            else if (!ReferenceEquals(formation?.Team, commander.Team) || !authority.Formations.Contains(formation.Index)) return;
            _pendingCrewPanelOrder = ++_orderSequence;
            int lockValue = kind == CoopOpenSeaOrderKind.DeploymentSetCrewLock ? (ship.DeploymentCrewLocked ? 0 : 1) : -1;
            SendNavalCommand(new CoopOpenSeaOrderMessage(_openingId, commander.Index, _orderSequence, kind,
                OrderType.Transfer, new[] { new MissionObjectId(ship.ObjectId, true) }, MissionObjectId.Invalid, lockValue, Vec3.Zero, Vec3.Zero), true);
            Mission.GetMissionBehavior<CoopNavalOrderView>()?.MarkCrewPanelDirty();
        }

        private void SendDeploymentPool(CoopOpenSeaOrderKind kind, ClientShip ship, Agent[] agents, int scope = -1)
        {
            if (_pendingCrewPanelOrder != 0 || _orderSequence == int.MaxValue ||
                !TryGetOrderAuthority(out var commander, out _)) return;
            var command = new CoopOpenSeaOrderMessage(_openingId, commander.Index, ++_orderSequence, kind, OrderType.Transfer,
                new[] { new MissionObjectId(ship.ObjectId, true) }, MissionObjectId.Invalid, scope, Vec3.Zero, Vec3.Zero,
                agents?.Select(agent => agent.Index).ToArray());
            _pendingCrewPanelOrder = command.Sequence;
            SendNavalCommand(command, true);
            Mission.GetMissionBehavior<CoopNavalOrderView>()?.MarkCrewPanelDirty();
        }

        // The crew panel's buttons for fighters without a ship.
        internal void SendCrewPoolAction(int shipId, CoopOpenSeaOrderKind kind, bool wholeFleet)
        {
            if (_isRaid || !IsFleetDeploymentPresented || !TryGetOrderAuthority(out var commander, out var authority)) return;
            bool Commanded(ClientShip candidate) => CurrentReplicaFormation(candidate) is Formation formation &&
                ReferenceEquals(formation.Team, commander.Team) && authority.Formations.Contains(formation.Index);
            var ship = _ships.FirstOrDefault(candidate => candidate.ObjectId == shipId && Commanded(candidate));
            // An order for the whole fleet travels with any commanded ship.
            if (ship == null && (wholeFleet || kind == CoopOpenSeaOrderKind.DeploymentSeatRest))
                ship = _ships.FirstOrDefault(Commanded);
            if (ship == null) return;
            SendDeploymentPool(kind, ship, null,
                kind == CoopOpenSeaOrderKind.DeploymentUnseatShip ? (wholeFleet ? 1 : 0) : -1);
        }

        internal int CrewPanelShipForSelection(OrderController controller) =>
            TryGetSelectedDeploymentShip(controller, out var ship, out _) ? ship.ObjectId : -1;

        internal int DefaultCrewPanelShip(OrderController controller) =>
            _ships.FirstOrDefault(ship => CurrentReplicaFormation(ship) is Formation formation &&
                ReferenceEquals(formation.Team, controller.Team) &&
                _orderAuthority.Formations.Contains(formation.Index))?.ObjectId ?? -1;

        private void CancelStaleCrewPanel()
        {
            Mission.GetMissionBehavior<CoopNavalOrderView>()?.MarkCrewPanelDirty();
            MBInformationManager.AddQuickInformation(new TextObject("{=coop_naval_crew_count_changed}The crew counts changed. Review the current distribution."));
        }

        private CoopNavalCrewChoiceVM CreateCrewChoice(OrderController controller, Agent commander,
            ClientShip ship, Formation formation, ClientShip other, Formation otherFormation,
            CoopNavalCrewPanelVM panel = null)
        {
            int current = formation.CountOfUnits;
            int otherCount = otherFormation.CountOfUnits;
            var outgoing = GetRegularDeploymentCrew(formation);
            var incoming = GetRegularDeploymentCrew(otherFormation);
            int canSend = Math.Max(0, Math.Min(outgoing.Length,
                Math.Min(current - 1, other.Origin.MainDeckCrewCapacity - otherCount)));
            int canReceive = Math.Max(0, Math.Min(incoming.Length,
                Math.Min(otherCount - 1, ship.Origin.MainDeckCrewCapacity - current)));
            if (canSend == 0 && canReceive == 0) return null;

            return new CoopNavalCrewChoiceVM(
                DeploymentShipLabel(ship, formation), DeploymentShipLabel(other, otherFormation), current, otherCount,
                current - canSend, current + canReceive,
                count =>
                {
                    int delta = count - current;
                    if (delta == 0 || delta < -canSend || delta > canReceive) return;
                    var donors = delta > 0 ? otherFormation : formation;
                    var movers = (delta > 0 ? incoming : outgoing).Take(Math.Abs(delta)).ToArray();
                    if ((panel != null && (panel.SelectedShip != ship.ObjectId || panel.TransferPartnerShip != other.ObjectId)) ||
                        !TryResolveCrewTransfer(controller, commander, ship, formation, other, otherFormation) ||
                        formation.CountOfUnits != current || otherFormation.CountOfUnits != otherCount ||
                        movers.Any(agent => !CanCountDeploymentCrew(agent, donors)))
                    {
                        CancelStaleCrewPanel();
                        return;
                    }
                    SendDeploymentCrew(controller, delta > 0 ? other : ship, delta > 0 ? ship : other, movers);
                }, ship.Origin.MainDeckCrewCapacity) { ShipId = ship.ObjectId, PartnerShipId = other.ObjectId };
        }

        private Agent[] GetRegularDeploymentCrew(Formation formation) => Mission.AllAgents
            .Where(agent => CanCountDeploymentCrew(agent, formation)).OrderBy(agent => agent.Index)
            .Take(CoopOpenSeaOrderMessage.MaxCrewTransfer).ToArray();

        private static string DeploymentShipLabel(ClientShip ship, Formation formation) =>
            new TextObject("{=coop_naval_crew_ship_label}{NUMBER}. {SHIP}").SetTextVariable("NUMBER", formation.Index + 1)
                .SetTextVariable("SHIP", ship.Origin.Name).ToString();

        private bool CanCountDeploymentCrew(Agent agent, Formation formation) =>
            CanTransferDeploymentCrew(agent, formation) && !IsPlayerOccupant(agent) && agent.Character?.IsHero != true &&
            BattleSnapshotRuntimeState.GetEntryState(GetDeploymentCrewEntry(agent))?.IsHero != true;

        private void SendDeploymentCrew(OrderController controller, ClientShip source, ClientShip destination, Agent[] agents,
            CoopOpenSeaOrderKind kind = CoopOpenSeaOrderKind.DeploymentCrew)
        {
            if (_pendingCrewPanelOrder != 0 || _orderSequence == int.MaxValue) return;
            var command = new CoopOpenSeaOrderMessage(_openingId, controller.Owner.Index, ++_orderSequence,
                kind,
                OrderType.Transfer, new[] { source.Root.Id }, destination.Root.Id,
                -1, Vec3.Zero, Vec3.Zero, agents.Select(agent => agent.Index).ToArray());
            _pendingCrewPanelOrder = command.Sequence;
            SendNavalCommand(command, true);
            Mission.GetMissionBehavior<CoopNavalOrderView>()?.MarkCrewPanelDirty();
        }

        private bool TryResolveCrewTransfer(OrderController controller, Agent commander, ClientShip source, Formation formation,
            ClientShip destination, Formation target) =>
            CanManageDeploymentShips(controller.Team) && TryGetOrderAuthority(out var current, out var authority) &&
            ReferenceEquals(current, commander) && ReferenceEquals(controller.Owner, commander) &&
            ReferenceEquals(controller, commander.Team.PlayerOrderController) &&
            !source.DeploymentCrewLocked && !destination.DeploymentCrewLocked &&
            ReferenceEquals(CurrentReplicaFormation(source), formation) &&
            ReferenceEquals(CurrentReplicaFormation(destination), target) &&
            ReferenceEquals(formation.Team, controller.Team) && ReferenceEquals(target.Team, controller.Team) &&
            authority.Formations.Contains(formation.Index) && authority.Formations.Contains(target.Index);

        // Any fighter may change ships: heroes, a ship's captain, fighters that players
        // control. Only the commander's own locks hold a fighter: a closed ship and a
        // fighter kept on its ship.
        private bool CanTransferDeploymentCrew(Agent agent, Formation formation) =>
            agent?.IsActive() == true && agent.IsHuman && ReferenceEquals(agent.Team, formation.Team) &&
            ReferenceEquals(agent.Formation, formation) && !IsReservedCrew(agent);

        private static bool BeforeNavalSetOrder(OrderController __instance, OrderType __0)
        {
            var owner = NavalOrderOwner(__instance);
            return owner == null || owner.SendNavalOrder(__instance, CoopOpenSeaOrderKind.Simple, __0);
        }
        private static bool BeforeNavalSetOrderWithPosition(OrderController __instance, OrderType __0, WorldPosition __1)
        {
            var owner = NavalOrderOwner(__instance);
            return owner == null || owner.SendNavalOrder(__instance, CoopOpenSeaOrderKind.Position, __0, __1.GetGroundVec3());
        }
        private static bool BeforeNavalSetOrderWithTwoPositions(OrderController __instance, OrderType __0, WorldPosition __1, WorldPosition __2)
        {
            var owner = NavalOrderOwner(__instance);
            return owner == null || owner.SendNavalOrder(__instance, CoopOpenSeaOrderKind.TwoPositions, __0, __1.GetGroundVec3(), __2.GetGroundVec3());
        }
        private static bool BeforeNavalSetOrderWithFormation(OrderController __instance, OrderType __0, Formation __1)
        {
            var owner = NavalOrderOwner(__instance);
            return owner == null || owner.SendNavalOrder(__instance, CoopOpenSeaOrderKind.Formation, __0, formation: __1);
        }
        private static bool BeforeNavalSetOrderWithAgent(OrderController __instance, OrderType __0, Agent __1)
        {
            var owner = NavalOrderOwner(__instance);
            return owner == null || owner.SendNavalOrder(__instance, CoopOpenSeaOrderKind.Agent, __0, agent: __1);
        }
        private static bool BeforeNavalSetOrderWithOrderableObject(OrderController __instance, IOrderable __0)
        {
            // Shipping MissionShip does not implement IOrderable. The stock
            // override's cast therefore cannot express an admitted ship target.
            // Do not execute that unsupported path on replicas or serialize a
            // fabricated target. FollowMe uses the original simple-order path.
            return NavalOrderOwner(__instance) == null;
        }
    }
}
#endif
