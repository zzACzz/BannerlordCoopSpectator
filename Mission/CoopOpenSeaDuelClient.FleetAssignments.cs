#if !COOPSPECTATOR_DEDICATED
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using CoopSpectator.Infrastructure;
using CoopSpectator.Network.Messages;
using HarmonyLib;
using NetworkMessages.FromServer;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;
using CoopSpectator.UI;

namespace CoopSpectator.MissionBehaviors
{
    internal sealed partial class CoopOpenSeaDuelClient
    {
        private PropertyInfo _replicaFormation;
        private MethodInfo _setReplicaFormation, _getReplicaAssignment, _clearReplicaAssignment;
        private MethodInfo _removeReplicaShip, _makeReplicaAssignment;
        private MethodInfo _setReplicaRemoved;
        private PropertyInfo _assignmentShip;
        private CoopOpenSeaFleetAssignments _pendingFleetAssignments;
        private CoopOpenSeaFleetAssignments _pendingCaptains;
        private int _fleetAssignmentRevision;
        private bool _fleetAssignmentFailed;

        private void PrepareFleetAssignments()
        {
            var assignment = _naval.GetType("NavalDLC.ShipAssignment", true);
            _replicaFormation = _controls.ShipType.GetProperty("Formation");
            _setReplicaFormation = AccessTools.DeclaredMethod(_controls.ShipType, "SetFormation");
            _getReplicaAssignment = AccessTools.DeclaredMethod(_controls.ShipsLogicType, "GetShipAssignment",
                new[] { typeof(TeamSideEnum), typeof(FormationClass) });
            _clearReplicaAssignment = AccessTools.DeclaredMethod(assignment, "Clear");
            _assignmentShip = assignment.GetProperty("MissionShip");
            _removeReplicaShip = AccessTools.DeclaredMethod(_controls.ShipsLogicType, "RemoveShipAux");
            _makeReplicaAssignment = AccessTools.DeclaredMethod(assignment, "Create");
            _setReplicaRemoved = AccessTools.DeclaredMethod(_controls.ShipType, "SetRemoved", new[] { typeof(bool) });
            if (new MemberInfo[] { _replicaFormation, _setReplicaFormation, _getReplicaAssignment,
                _clearReplicaAssignment, _assignmentShip, _removeReplicaShip, _makeReplicaAssignment,
                _setReplicaRemoved }.Any(m => m == null))
                throw new MissingMemberException("The original naval assignment lifecycle differs.");
        }

        private void InstallFleetAssignments(Harmony harmony)
        {
            harmony.Patch(AccessTools.DeclaredMethod(typeof(MissionNetworkComponent), "HandleServerEventRemoveMissionObject"),
                prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(BeforeRemoveReplica)));
            harmony.Patch(_removeReplicaShip,
                transpiler: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(AdaptReplicaRemovalPool)));
        }

        private static IEnumerable<CodeInstruction> AdaptReplicaRemovalPool(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var calls = code.Where(i => i.operand is MethodInfo method && method.Name == "get_IsDeploymentMode" &&
                method.DeclaringType.FullName == "NavalDLC.Missions.MissionLogics.NavalShipsLogic").ToArray();
            if (calls.Length != 1) throw new InvalidOperationException("Original naval removal pooling contract differs.");
            calls[0].opcode = OpCodes.Call;
            calls[0].operand = AccessTools.DeclaredMethod(typeof(CoopOpenSeaDuelClient), nameof(ReplicaRemovalDeploymentMode));
            return code;
        }

        private static bool ReplicaRemovalDeploymentMode(MissionBehavior logic)
        {
            var owner = Active;
            // Native RemoveMissionObject requests deletion even before H start.
            // A client replica must not enter the singleplayer deployment pool.
            return owner != null && ReferenceEquals(owner._shipsLogic, logic) ? false :
                (bool)logic.GetType().GetProperty("IsDeploymentMode").GetValue(logic);
        }

        private bool ExistingReplica(ClientShip ship) => ship?.Root != null && !ship.Removed && ship.Root.GameEntity.IsValid;
        private bool LiveReplica(ClientShip ship) => ExistingReplica(ship) && !ship.InReserve;

        private Formation CurrentReplicaFormation(ClientShip ship)
        {
            if (!LiveReplica(ship) || ship.Origin.HitPoints <= 0f) return null;
            var formation = (Formation)_replicaFormation.GetValue(ship.Root);
            var team = formation?.Team;
            return team != null && ReferenceEquals(team.Mission, Mission) &&
                (ReferenceEquals(team, Mission.AttackerTeam) || ReferenceEquals(team, Mission.DefenderTeam)) &&
                formation.Index >= 0 && formation.Index < (int)FormationClass.NumberOfRegularFormations &&
                ReferenceEquals(team.GetFormation((FormationClass)formation.Index), formation) ? formation : null;
        }

        private void HandleFleetAssignments(GameNetworkMessage raw)
        {
            var state = (CoopOpenSeaFleetAssignments)raw;
            if (!GameNetwork.IsClient || !ReferenceEquals(Mission.Current, Mission) || Mission.MissionEnded || _fleetAssignmentFailed ||
                state?.IsValid() != true || state.OpeningId != _openingId ||
                state.Revision <= Math.Max(_fleetAssignmentRevision, _pendingFleetAssignments?.Revision ?? 0) ||
                state.Ships.Length != _ships.Length || state.Ships.Any(item =>
                    !_ships.Any(ship => ship.ObjectId == item.ObjectId && (!ship.Removed || item.Removed))) ||
                (_pendingFleetAssignments != null && _pendingFleetAssignments.Ships.Any(previous => previous.Removed &&
                    state.Ships.Any(item => item.ObjectId == previous.ObjectId && !item.Removed)))) return;
            _pendingFleetAssignments = state;
            ApplyFleetAssignments();
        }

        private void ApplyFleetAssignments()
        {
            var state = _pendingFleetAssignments;
            if (state == null || _fleetAssignmentFailed || !GameNetwork.IsClient || !ReferenceEquals(Mission.Current, Mission) || Mission.MissionEnded) return;
            var pairs = state.Ships.Select(item => (State: item, Ship: _ships.Single(s => s.ObjectId == item.ObjectId))).ToArray();
            // A missing removed root is valid on reconnect. For an existing root,
            // wait for the original deletion message; this snapshot never deletes.
            if (pairs.Any(p => p.State.Removed ? p.Ship.Root != null && !p.Ship.Removed :
                !p.State.InReserve && !ExistingReplica(p.Ship))) return;
            try
            {
                var changes = pairs.Where(p => !p.State.Removed && ExistingReplica(p.Ship)).Select(p => {
                    var team = p.State.Side == BattleSideEnum.None ? null :
                        p.State.Side == BattleSideEnum.Attacker ? Mission.AttackerTeam : Mission.DefenderTeam;
                    var next = team?.GetFormation((FormationClass)p.State.Formation);
                    if (p.State.Side != BattleSideEnum.None && (team == null || next == null || !ReferenceEquals(next.Team, team)))
                        throw new InvalidOperationException("The replica destination formation is unavailable.");
                    var previous = (Formation)_replicaFormation.GetValue(p.Ship.Root);
                    object assignment = previous == null ? null :
                        _getReplicaAssignment.Invoke(_shipsLogic, new object[] { previous.Team.TeamSide, previous.FormationIndex });
                    if (assignment != null && !ReferenceEquals(_assignmentShip.GetValue(assignment), p.Ship.Root))
                        throw new InvalidOperationException("The original replica assignment no longer owns this root.");
                    return (p.Ship, Previous: previous, Next: next, Assignment: assignment);
                }).Where(p => !ReferenceEquals(p.Previous, p.Next)).ToArray();

                // Validate all destinations first, then release all old bindings
                // before joining any destination. Capture can reuse a live slot.
                foreach (var change in changes)
                {
                    if (change.Previous?.Captain != null) change.Previous.Captain = null;
                    _setReplicaFormation.Invoke(change.Ship.Root, new object[] { null });
                    if (change.Assignment != null) _clearReplicaAssignment.Invoke(change.Assignment, null);
                }
                foreach (var change in changes.Where(c => c.Next != null))
                {
                    object assignment = _assignShip.Invoke(_shipsLogic, new object[] {
                        change.Next.Team.TeamSide, change.Next.FormationIndex, change.Ship.Origin });
                    _bindShip.Invoke(assignment, new object[] { change.Ship.Root });
                    _setReplicaFormation.Invoke(change.Ship.Root, new object[] { change.Next });
                }
                foreach (var pair in pairs)
                {
                    if (pair.State.Removed) pair.Ship.Removed = true;
                    else SetReplicaReserve(pair.Ship, pair.State.InReserve);
                    pair.Ship.DeploymentCommanderIndex = pair.State.CommanderIndex;
                    ShowCrewSpirit(pair.Ship, pair.State);
                    pair.Ship.DeploymentCrewLocked = pair.State.CrewLocked;
                    pair.Ship.DeploymentBelowDeck = pair.State.BelowDeck;
                }
                RefreshReplicaAgentFormations();
                _fleetAssignmentRevision = state.Revision;
                _pendingCaptains = state;
                _pendingFleetAssignments = null;
                _lastCrewSide = BattleSideEnum.None;
                Mission.GetMissionBehavior<CoopNavalOrderView>()?.MarkCrewPanelDirty();
            }
            catch (Exception ex) { FailFleetAssignments(ex); }
        }

        private void SetReplicaReserve(ClientShip ship, bool reserve)
        {
            if (ship.InReserve == reserve && (!reserve || ship.Root == null || ship.Root.IsDisabled)) return;
            ship.InReserve = reserve;
            if (!ExistingReplica(ship)) return;
            var ships = (IList)_replicaShips.GetValue(_shipsLogic);
            _setReplicaRemoved.Invoke(ship.Root, new object[] { reserve });
            if (reserve)
            {
                ships.Remove(ship.Root);
                ship.Piloted = false;
                ship.Root.SetDisabledAndMakeInvisible(isParentObject: true);
            }
            else
            {
                if (!ships.Contains(ship.Root)) ships.Add(ship.Root);
                ship.Root.SetEnabledAndMakeVisible(isParentObject: true);
                ship.Entity.DisableDynamicBodySimulation();
            }
        }

        private void ApplyReplicaCaptains()
        {
            var state = _pendingCaptains;
            if (state == null || _fleetAssignmentFailed || Mission.MissionEnded ||
                _pendingFleetAssignments != null) return;
            try
            {
                bool waiting = false;
                foreach (var item in state.Ships)
                {
                    var ship = _ships.Single(candidate => candidate.ObjectId == item.ObjectId);
                    var formation = CurrentReplicaFormation(ship);
                    if (formation == null) continue;
                    if (!PresentPickedCaptain(formation, item.CommanderIndex)) waiting = true;
                    Agent captain = null;
                    if (item.CaptainIndex >= 0)
                    {
                        captain = Mission.MissionNetworkHelper.GetAgentFromIndex(item.CaptainIndex, canBeNull: true);
                        if (captain?.IsActive() != true || !ReferenceEquals(captain.Team, formation.Team) ||
                            !ReferenceEquals(captain.Formation, formation))
                        {
                            waiting = true;
                            if (formation.Captain?.Index != item.CaptainIndex) formation.Captain = null;
                            continue;
                        }
                    }
                    if (!ReferenceEquals(formation.Captain, captain))
                    {
                        formation.Captain = captain;
                        Mission.GetMissionBehavior<CoopNavalOrderView>()?.MarkCrewPanelDirty();
                    }
                }
                if (!waiting) _pendingCaptains = null;
            }
            catch (Exception ex) { FailFleetAssignments(ex); }
        }

        // Fleet battle with the host option for crew morale: tell the player once when
        // most of a ship's crew starts to waver and once when it has lost heart.
        private void ShowCrewSpirit(ClientShip ship, CoopOpenSeaShipAssignment state)
        {
            if (state.CrewSpirit <= ship.ShownCrewSpirit) return;
            ship.ShownCrewSpirit = state.CrewSpirit;
            var own = Mission.MainAgent?.Team;
            string crew = own == null ? "The crew of " : own.Side == state.Side ? "Your crew of " : "The enemy crew of ";
            string text = crew + ship.Origin.Name + (state.CrewSpirit >= (int)CoopNavalCrewSpirit.Broken
                ? " has lost heart: its fighters hit and shoot at half strength."
                : " is wavering: its fighters hit and shoot a quarter weaker.");
            TaleWorlds.Library.InformationManager.DisplayMessage(new TaleWorlds.Library.InformationMessage(text));
        }

        // The client repeats the captain perks that move its own fighter. The server
        // also stops naming a captain while he is fallen or away; then the pick itself stays.
        private bool PresentPickedCaptain(Formation formation, int commanderIndex)
        {
            if (commanderIndex < 0)
            {
                if (!Mission.IsDeploymentFinished) CoopNavalShipCaptains.Choose(formation, null);
                return true;
            }
            var captain = Mission.MissionNetworkHelper.GetAgentFromIndex(commanderIndex, canBeNull: true);
            if (captain?.IsActive() != true || !ReferenceEquals(captain.Formation, formation)) return false;
            CoopNavalShipCaptains.Choose(formation, captain);
            return true;
        }

        private void FailFleetAssignments(Exception ex)
        {
            if (_fleetAssignmentFailed) return;
            _fleetAssignmentFailed = true;
            ModLogger.Error("CoopOpenSea: original fleet assignment could not be presented.", ex);
        }

        private static bool BeforeRemoveReplica(GameNetworkMessage baseMessage)
        {
            var owner = Active;
            var message = baseMessage as RemoveMissionObject;
            var ship = message == null ? null : owner?.Find(message.ObjectId);
            if (ship == null) return true;
            return owner.RemoveReplica(ship);
        }

        private bool RemoveReplica(ClientShip ship)
        {
            if (ship.Removed) return false;
            ship.Removed = true;
            ship.Piloted = false;
            ship.DesiredBridges = Array.Empty<CoopOpenSeaBridgeLink>();
            if (ReferenceEquals(_nativeInputShip, ship)) { _nativeInputShip = null; _nativeRecord = null; }
            if (ship.Root == null || !ship.Root.GameEntity.IsValid) return true;
            if (ship.InReserve)
            {
                ship.Root.GameEntity.Remove(82);
                return false;
            }
            try
            {
                var formation = (Formation)_replicaFormation.GetValue(ship.Root);
                object assignment;
                if (formation != null)
                {
                    assignment = _getReplicaAssignment.Invoke(_shipsLogic,
                        new object[] { formation.Team.TeamSide, formation.FormationIndex });
                    if (!ReferenceEquals(_assignmentShip.GetValue(assignment), ship.Root))
                        throw new InvalidOperationException("The removed replica does not own its native assignment.");
                }
                else
                {
                    // The original remover takes an assignment container even
                    // for a captured, now-abandoned hull. This temporary holder
                    // is never registered and grants no formation or authority.
                    assignment = _makeReplicaAssignment.Invoke(null,
                        new object[] { TeamSideEnum.None, (FormationClass)ship.Slot, null });
                    _bindShip.Invoke(assignment, new object[] { ship.Root });
                }
                _removeReplicaShip.Invoke(_shipsLogic, new[] { assignment });
                ship.Bridges.Clear();
                RefreshReplicaAgentFormations();
                return false;
            }
            catch (Exception ex)
            {
                FailFleetAssignments(ex);
                return true; // Preserve the native physical deletion on failure.
            }
        }
    }
}
#endif
