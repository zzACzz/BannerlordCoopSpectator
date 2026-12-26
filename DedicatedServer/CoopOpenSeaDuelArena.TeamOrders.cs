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
        private float _nextSeaClock;
        private bool _seaClockFailed;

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
            if (agent == null || _orderAuthorityFailed || !CanAcceptNavalOrders) return 0;
            if (IsNativeRaid) return ResolveRaidOrderRole(agent, entry, out indices);
            var team = agent.Team;
            if (team == null || !ReferenceEquals(team, team.Side == BattleSideEnum.Attacker ? Mission.AttackerTeam : Mission.DefenderTeam) ||
                !CoopMissionNetworkBridge.TryResolveAuthorizedFormationIndices(Mission, team, entry, out var allowed, out string authority))
                return 0;

            int role = authority == "campaign-commander" ? 1 : authority == "delegated-captain" ? 2 : 0;
            var fleet = _fleet.Select(ship => (Ship: ship, Formation: CurrentShipFormation(ship)))
                .Where(pair => ReferenceEquals(pair.Formation?.Team, team)).ToArray();
            // Captains take over their ships when the battle starts.
            var captains = fleet.Select(pair => (pair.Formation.Index,
                Captain: _battleStarted ? GetDeploymentCommander(pair.Ship, pair.Formation) : null))
                .Where(pair => pair.Captain != null).ToArray();
            return CoopOpenSeaFleetCommand.Resolve(role, allowed, _battleStarted,
                captains.Where(pair => !ReferenceEquals(pair.Captain, agent)).Select(pair => pair.Index),
                captains.Where(pair => ReferenceEquals(pair.Captain, agent)).Select(pair => pair.Index),
                fleet.Select(pair => pair.Formation.Index), out indices);
        }

        // A raid is commanded on land with the stock order controller, as in
        // campaign, while the stock raid controller sails every ship. The
        // seaborne side deploys by ship like a fleet: a ship's crew is one
        // formation, and a captain commands his ships once the battle starts.
        private int ResolveRaidOrderRole(Agent agent, string entry, out int[] indices)
        {
            indices = Array.Empty<int>();
            var team = agent.Team;
            if (string.IsNullOrWhiteSpace(entry) || team == null ||
                !ReferenceEquals(team, team.Side == BattleSideEnum.Attacker ? Mission.AttackerTeam : Mission.DefenderTeam)) return 0;

            // A landed crew keeps its formation after the hull is abandoned.
            foreach (var ship in _fleet)
                if (CurrentShipFormation(ship) is Formation crew) ship.RaidFormation = crew;
            var captains = _fleet.Where(ship => _battleStarted && ReferenceEquals(ship.RaidFormation?.Team, team))
                .Select(ship => (ship.RaidFormation.Index, Captain: RaidCaptain(ship, team)))
                .Where(pair => pair.Captain != null).ToArray();
            bool commander = BattleCommanderResolver.ResolveCommanderEntry(BattleSnapshotRuntimeState.GetState(),
                ToCampaignSide(team.Side))?.EntryId == entry;
            var formations = team.FormationsIncludingEmpty.Where(formation => ReferenceEquals(formation.Team, team) &&
                formation.Index >= 0 && formation.Index < (int)FormationClass.NumberOfRegularFormations)
                .Select(formation => formation.Index).ToArray();
            return CoopOpenSeaFleetCommand.Resolve(commander ? 1 : 0, commander ? formations : Array.Empty<int>(), _battleStarted,
                captains.Where(pair => !ReferenceEquals(pair.Captain, agent)).Select(pair => pair.Index),
                captains.Where(pair => ReferenceEquals(pair.Captain, agent)).Select(pair => pair.Index),
                formations, out indices);
        }

        private Agent RaidCaptain(FleetShip ship, Team team)
        {
            var captain = ship.DeploymentCommander;
            return captain?.IsActive() == true && ReferenceEquals(captain.Team, team) &&
                _active.TryGetValue(captain, out var record) && record.Crew.Entry.IsHero &&
                captain.Origin is CoopOpenSeaTroopOrigin origin && _ownedOrigins.Contains(origin) ? captain : null;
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

                    var boundaries = !IsNativeRaid && role == 1 && phase == CoopBattlePhase.Deployment && indices.Length > 1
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
            CoopServerSeaWaves.Stop(Mission);
            try { ReleaseAllOrderRoles(false); }
            finally { base.OnEndMission(); }
        }

        public override void OnRemoveBehavior()
        {
            CoopServerSeaWaves.Stop(Mission);
            base.OnRemoveBehavior();
        }

        // A client reports the clock its sea moves by; the server's sea follows the host's. A
        // report that is not used is still a valid message, so the peer is not dropped. With
        // the test switch wave_clock_follow the server follows nobody.
        internal bool ReceiveWaveClock(NetworkCommunicator peer, CoopOpenSeaWaveClock report)
        {
            if (report?.IsValid() != true || !IsNavalParticipant(peer)) return false;
            if (IsHost(peer) && peer.IsSynchronized && !CoopDebugConfig.WaveClockFollow)
                CoopServerSeaWaves.ReceiveClientClock(Mission, report.Seconds, (float)peer.AveragePingInMilliseconds);
            return true;
        }

        // Every two seconds each player but the host, whose clock the server's sea follows,
        // is told the server's sea clock and moves its own waves to it (CoopClientSeaClock).
        // The message leaves with the ship states of this tick, so nothing is added for the
        // road. With the test switch wave_clock_follow the host is told as well. Nothing is
        // sent while the server has no waves of its own.
        private void SendSeaClock()
        {
            if (_seaClockFailed || Mission.CurrentTime < _nextSeaClock) return;
            _nextSeaClock = Mission.CurrentTime + 2f;
            if (!CoopServerSeaWaves.TryGetSeaSeconds(Mission, out float seconds)) return;
            var clock = new CoopOpenSeaSeaClock(seconds);
            if (!clock.IsValid()) return;
            bool hostToo = CoopDebugConfig.WaveClockFollow;
            try
            {
                foreach (var peer in GameNetwork.NetworkPeers)
                {
                    if (!IsSynchronizedNavalPeer(peer) || (!hostToo && IsHost(peer))) continue;
                    GameNetwork.BeginModuleEventAsServer(peer);
                    GameNetwork.WriteMessage(clock);
                    GameNetwork.EndModuleEventAsServer();
                }
            }
            catch (Exception ex)
            {
                // A failed packet write may leave the native event open, so it is not retried.
                _seaClockFailed = true;
                ModLogger.Error("CoopOpenSea: the server's sea clock could not be sent; players keep their own wave clocks.", ex);
            }
        }

        // The first ship of each side that is still afloat (switch naval_waves).
        private void TraceSeaWaves()
        {
            foreach (var side in _fleet.Select(ship => ship.Side).Distinct().ToArray())
            {
                var ship = _fleet.FirstOrDefault(item => item.Side == side && item.Root != null &&
                    item.Root.GameEntity.IsValid && IsLiveFleetShip(item));
                if (ship != null)
                    CoopServerSeaWaves.Trace(Mission, ship.Captured?.Name?.ToString() ?? "?", side.ToString(),
                        ship.Root.GameEntity.GetGlobalFrame());
            }
        }
    }
}
