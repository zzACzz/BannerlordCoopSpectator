using System;
using System.Collections.Generic;
using System.Linq;
using CoopSpectator.Infrastructure;
using CoopSpectator.MissionBehaviors;
using CoopSpectator.Network.Messages;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.DedicatedServer
{
    internal sealed partial class CoopOpenSeaDuelArena
    {
        private int _orderAuthorityRevision;
        private float _nextOrderAuthorityCheck;
        private bool _orderAuthorityFailed;
        private bool _orderAuthorityTransportFailed;

        private CoopBattlePhase NavalPresentationPhase =>
            _resultPublished || Failure != null || Mission.MissionEnded ? CoopBattlePhase.BattleEnded :
            _battleStarted ? CoopBattlePhase.BattleActive :
            _crewSpawned && _nativeDeployment?.TeamSetupOver == true ? CoopBattlePhase.Deployment : CoopBattlePhase.Loading;

        private bool CanAcceptNavalOrders
        {
            get
            {
                var phase = CoopBattlePhaseRuntimeState.GetPhase();
                return !_finishingDeployment && (_battleStarted ? phase == CoopBattlePhase.BattleActive :
                    _crewSpawned && _nativeDeployment?.TeamSetupOver == true &&
                    phase >= CoopBattlePhase.SideSelection && phase < CoopBattlePhase.BattleActive);
            }
        }

        private int ResolveNavalOrderRole(Agent agent, string entry, out int[] indices)
        {
            indices = Array.Empty<int>();
            // The stock raid controller owns the approach and landing movement, but the
            // client still needs a phase stamp to start the battle after fighter selection.
            if (IsNativeRaid || agent == null || _orderAuthorityFailed || !CanAcceptNavalOrders) return 0;
            var team = agent.Team;
            if (team == null || !ReferenceEquals(team, team.Side == BattleSideEnum.Attacker ? Mission.AttackerTeam : Mission.DefenderTeam) ||
                !CoopMissionNetworkBridge.TryResolveAuthorizedFormationIndices(Mission, team, entry, out var allowed, out string authority))
                return 0;

            int role = authority == "campaign-commander" ? 1 : authority == "delegated-captain" ? 2 : 0;
            var fleet = _fleet.Select(ship => (Ship: ship, Formation: CurrentShipFormation(ship)))
                .Where(pair => ReferenceEquals(pair.Formation?.Team, team));
            if (_battleStarted)
            {
                var delegated = fleet.Select(pair => (pair.Formation.Index,
                    Captain: GetDeploymentCommander(pair.Ship, pair.Formation)))
                    .Where(pair => pair.Captain != null).ToArray();
                allowed.RemoveAll(index => delegated.Any(pair => pair.Index == index && !ReferenceEquals(pair.Captain, agent)));
                if (role != 1)
                {
                    allowed.AddRange(delegated.Where(pair => ReferenceEquals(pair.Captain, agent)).Select(pair => pair.Index));
                    if (allowed.Count > 0) role = 2;
                }
            }
            if (role == 0) return 0;
            indices = fleet.Where(pair => allowed.Contains(pair.Formation.Index)).Select(pair => pair.Formation.Index)
                .Distinct().OrderBy(index => index).ToArray();
            return indices.Length == 0 ? 0 : role;
        }

        private void UpdateAutonomousNavalCommander(FleetShip ship)
        {
            if (!_battleStarted || ship.DeploymentCommander == null) return;
            var formation = CurrentShipFormation(ship);
            var captain = GetDeploymentCommander(ship, formation);
            if (captain?.IsAIControlled != true || captain.MissionPeer != null || formation.CountOfUnits == 0 ||
                HumanControlledCrew(_controls.Helm(ship.Root).PilotAgent))
            {
                ship.AutonomousCommander = null;
                return;
            }
            if (ReferenceEquals(ship.AutonomousCommander, captain)) return;

            // Start a stock ship order once per AI handoff. This assignment
            // owns the hull even while the companion is AI-controlled.
            _controls.EngageClosestEnemy(ship.Root);
            ship.AutonomousCommander = captain;
        }

        // Stock "Delegate Command" for the captain's own ship. On the server
        // every unpiloted hull already has an AI controller, so delegation is
        // the formation's AI flag plus one stock ship order per handoff.
        private void DelegatePlayerShip(FleetShip ship, Formation formation)
        {
            if (ship?.Root == null || !formation.IsAIControlled || HumanControlledCrew(_controls.Helm(ship.Root).PilotAgent)) return;
            _controls.EngageClosestEnemy(ship.Root);
            ship.PlayerDelegated = true;
            ModLogger.Info("CoopOpenSea: own ship command delegated to AI, formation " + formation.Index + ".");
        }

        // Stock returns command when the player takes the helm or issues any
        // other order to the formation; the ship then stops, as in campaign.
        private void UpdateDelegatedPlayerShip(FleetShip ship)
        {
            if (!ship.PlayerDelegated) return;
            var formation = CurrentShipFormation(ship);
            bool piloted = ship.Root != null && HumanControlledCrew(_controls.Helm(ship.Root).PilotAgent);
            if (!piloted && formation?.IsAIControlled == true && formation.CountOfUnits > 0) return;
            ship.PlayerDelegated = false;
            if (piloted && formation?.IsAIControlled == true) formation.SetControlledByAI(false);
            else if (!piloted && ship.Root != null && IsLiveFleetShip(ship)) _controls.StopShip(ship.Root);
            ModLogger.Info("CoopOpenSea: own ship command returned to the player" + (piloted ? " at the helm." : "."));
        }

        private void UpdateNavalOrderAuthority()
        {
            if (Mission == null || !ReferenceEquals(Mission.Current, Mission) || !GameNetwork.IsServer || _orderAuthorityTransportFailed ||
                Mission.CurrentTime < _nextOrderAuthorityCheck)
                return;
            _nextOrderAuthorityCheck = Mission.CurrentTime + 0.1f;
            bool publishing = false;
            try
            {
                var candidates = new List<(NetworkCommunicator Peer, NavalPeerState State, Agent Agent, int Role, int[] Indices)>();
                var claimedFormations = new HashSet<(Team, int)>();
                var claimedCommanders = new HashSet<Team>();
                // A fallback commander can be a troop stack. Keep the current
                // controller when another player possesses a unit of that stack.
                foreach (var pair in _navalPeers.OrderByDescending(pair => pair.Value.OrderRole != null)
                    .ThenBy(pair => pair.Key.Index))
                {
                    if (!pair.Value.ReplicasReady || !IsSynchronizedNavalPeer(pair.Key))
                    {
                        ReleaseOrderRole(pair.Value, !Mission.MissionEnded);
                        continue;
                    }

                    var agent = ResolveSelectedNavalActor(pair.Key);
                    int role = ResolveNavalOrderRole(agent, pair.Value.EntryId, out int[] indices);
                    if (role != 0 && (indices.Any(index => claimedFormations.Contains((agent.Team, index))) ||
                        (role == 1 && claimedCommanders.Contains(agent.Team))))
                    {
                        role = 0;
                        indices = Array.Empty<int>();
                    }
                    if (role != 0)
                    {
                        if (role == 1) claimedCommanders.Add(agent.Team);
                        foreach (int index in indices) claimedFormations.Add((agent.Team, index));
                    }
                    candidates.Add((pair.Key, pair.Value, role == 0 ? null : agent, role, indices));
                }

                // Release changed bindings before granting replacements. This
                // preserves the original owner when a formation is reassigned.
                foreach (var candidate in candidates)
                    if (!OrderRoleMatches(candidate.State.OrderRole, candidate.Agent, candidate.Role, candidate.Indices))
                        ReleaseOrderRole(candidate.State, !Mission.MissionEnded);

                var phase = NavalPresentationPhase;
                foreach (var candidate in candidates)
                {
                    var state = candidate.State;
                    var agent = candidate.Agent;
                    int role = candidate.Role;
                    int[] indices = candidate.Indices;
                    if (role > 0 && state.OrderRole == null)
                    {
                        // Delegated captains own their formations. The team-wide
                        // controller and role fields belong to the commander.
                        state.OrderRole = new CoopOpenSeaOrderRole(agent.Team, agent, indices, role == 1, true,
                            ownsTeamRole: role == 1);
                    }

                    var prior = state.PublishedOrderAuthority;
                    int owner = agent?.Index ?? -1;
                    string entry = agent == null ? string.Empty : state.EntryId;
                    var side = agent?.Team.Side ?? BattleSideEnum.None;
                    if (prior != null && prior.OwnerIndex == owner && prior.EntryId == entry && prior.Side == side &&
                        prior.Role == role && prior.Phase == phase && prior.Formations.SequenceEqual(indices))
                        continue;

                    var boundaries = role == 1 && phase == CoopBattlePhase.Deployment && indices.Length > 1
                        ? ReadDeploymentBoundaries(agent.Team) : Array.Empty<Vec2[]>();
                    var presentation = new CoopOpenSeaOrderAuthority(Binding.OpeningId, checked(++_orderAuthorityRevision),
                        owner, entry, side, role, indices, phase, boundaries);
                    if (!presentation.IsValid()) throw new InvalidOperationException("The server naval order authority is invalid.");
                    publishing = true;
                    GameNetwork.BeginModuleEventAsServer(candidate.Peer);
                    GameNetwork.WriteMessage(presentation);
                    GameNetwork.EndModuleEventAsServer();
                    publishing = false;
                    state.PublishedOrderAuthority = presentation;
                }
            }
            catch (Exception ex)
            {
                _orderAuthorityFailed = true;
                try { ReleaseAllOrderRoles(!Mission.MissionEnded); }
                catch (Exception cleanup) { ex = new AggregateException(ex, cleanup); }
                // The following tick sends role-zero updates. A failed packet
                // write may leave the native event open, so do not retry it.
                if (publishing) _orderAuthorityTransportFailed = true;
                ModLogger.Error("CoopOpenSea: commander ownership could not be established.", ex);
            }
        }

        private Vec2[][] ReadDeploymentBoundaries(Team team)
        {
            var boundaries = _deployment.GetDeploymentBoundaries(team).Where(boundary => boundary.Item2.Count >= 3)
                .Select(boundary => boundary.Item2.ToArray()).ToArray();
            if (CoopOpenSeaOrderAuthority.AreBoundariesValid(boundaries)) return boundaries;
            ModLogger.Info("CoopOpenSea: the deployment boundary exceeds the presentation packet limit.");
            return Array.Empty<Vec2[]>();
        }

        private static bool OrderRoleMatches(CoopOpenSeaOrderRole binding, Agent agent, int role, int[] indices) =>
            role != 0 && binding != null && agent != null && ReferenceEquals(binding.Agent, agent) &&
            ReferenceEquals(binding.Team, agent.Team) && binding.IsGeneral == (role == 1) &&
            ReferenceEquals(binding.Controller, agent.Team.PlayerOrderController) &&
            (!binding.OwnsTeamRole || ReferenceEquals(binding.Controller.Owner, agent)) &&
            binding.FormationIndices.SequenceEqual(indices);

        private static void ReleaseOrderRole(NavalPeerState state, bool authoritative)
        {
            var role = state.OrderRole;
            state.OrderRole = null;
            role?.Release(authoritative);
        }

        private void ReleaseAllOrderRoles(bool authoritative)
        {
            List<Exception> errors = null;
            foreach (var state in _navalPeers.Values)
            {
                try { ReleaseOrderRole(state, authoritative); }
                catch (Exception ex)
                {
                    if (errors == null) errors = new List<Exception>();
                    errors.Add(ex);
                }
            }
            if (errors != null) throw new AggregateException("Naval commander cleanup failed.", errors);
        }

        protected override void OnEndMission()
        {
            try { ReleaseAllOrderRoles(false); }
            finally { base.OnEndMission(); }
        }
    }
}
