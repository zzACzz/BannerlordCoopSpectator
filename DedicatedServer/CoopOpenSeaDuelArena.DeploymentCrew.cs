using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CoopSpectator.Infrastructure;
using CoopSpectator.Network.Messages;
using HarmonyLib;
using NetworkMessages.FromServer;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.DedicatedServer
{
    internal sealed partial class CoopOpenSeaDuelArena
    {
        private MethodInfo _moveCrew, _totalCrew, _crewTeam, _desiredCrew, _setDesiredCrew, _nextCrewFrame, _teleportCrew;
        private PropertyInfo _mainDeckCapacity, _totalCrewCapacity;
        private readonly HashSet<Agent> _manuallyAssignedCrew = new HashSet<Agent>();
        private readonly HashSet<Agent> _reservedDeploymentCrew = new HashSet<Agent>();
        private bool _raidLandingContractReported;

        private bool CanEditDeploymentCrew(Team team, Formation formation) =>
            !_battleStarted && !_finishingDeployment && !Mission.IsDeploymentFinished && !Mission.MissionEnded &&
            Failure == null && !_resultPublished && _nativeDeployment?.TeamSetupOver == true &&
            _isResultDeployment?.Invoke() == true && formation != null && ReferenceEquals(formation.Team, team);

        private bool SetDeploymentCrewLock(Team team, FleetShip ship, Formation formation, bool locked)
        {
            if (!CanEditDeploymentCrew(team, formation)) return false;
            ship.DeploymentCrewLocked = locked;
            _nextShipUpdate = 0f;
            return true;
        }

        private bool SetCrewReservation(Team team, FleetShip ship, Formation formation, bool reserve)
        {
            if (!CanEditDeploymentCrew(team, formation)) return false;
            try
            {
                PrepareDeploymentTransfer();
                if (!AssignmentMatches(formation, ship)) return false;
                foreach (var agent in ReadDeploymentCrew(ship))
                {
                    if (reserve && _manuallyAssignedCrew.Contains(agent) && agent.IsActive())
                    {
                        if (_reservedDeploymentCrew.Add(agent)) PublishCrewAssignment(agent);
                    }
                    if (!reserve && _reservedDeploymentCrew.Remove(agent)) PublishCrewAssignment(agent);
                }
                return true;
            }
            catch (Exception ex)
            {
                Failure = "naval-deployment-crew-reservation-failed";
                ModLogger.Error("CoopOpenSea: crew reservation failed.", ex);
                return false;
            }
        }

        private bool TryAutoPlaceFleet(Team team, int[] authorized)
        {
            var ships = _fleet.Where(ship => CurrentShipFormation(ship)?.Team == team).ToArray();
            if (_deployment == null || ships.Length == 0 || !CanEditDeploymentCrew(team, CurrentShipFormation(ships[0])) ||
                ships.Any(ship => !authorized.Contains(CurrentShipFormation(ship).Index))) return false;
            try
            {
                PrepareShipPlacement();
                if (!_deployment.RemakeDeploymentPlan(team)) return false;
                var plans = ships.Select(ship => _deployment.GetFormationPlan(team, CurrentShipFormation(ship).FormationIndex)).ToArray();
                if (plans.Any(plan => plan == null || !plan.HasFrame())) return false;
                var frames = plans.Select(plan => plan.GetFrame()).ToArray();
                var others = _fleet.Where(ship => !ships.Contains(ship) && IsLiveFleetShip(ship)).ToArray();
                if (frames.Any(frame => !IsDeploymentDestination(team, frame.origin.AsVec2)) ||
                    !AreDeploymentHeadingsSeparated(ships.Concat(others).ToArray(),
                        frames.Concat(others.Select(DeploymentFrame)).ToArray())) return false;
                for (int i = 0; i < ships.Length; i++) PlaceDeploymentShip(ships[i], frames[i]);
                foreach (var ship in ships)
                {
                    ship.PlacementRevision = checked(ship.PlacementRevision + 1);
                    PublishPlacedShip(ship);
                }
                _nextShipUpdate = 0f;
                return true;
            }
            catch (Exception ex)
            {
                Failure = "naval-deployment-auto-placement-failed";
                ModLogger.Error("CoopOpenSea: fleet auto-placement failed.", ex);
                return false;
            }
        }

        private CoopOpenSeaDeploymentStatus ReceiveDeploymentCrew(NavalPeerState state, Team team, FleetShip source, Formation from,
            int[] authorized, CoopOpenSeaOrderMessage command, out int available, Agent commander)
        {
            available = 0;
            if (!CanEditDeploymentCrew(team, from) || source.DeploymentCrewLocked) return CoopOpenSeaDeploymentStatus.Unavailable;

            var target = _fleet.FirstOrDefault(ship => ship.Root?.Id == command.TargetShip);
            var to = CurrentShipFormation(target);
            if (to == null || target.DeploymentCrewLocked || !ReferenceEquals(to.Team, team) || ReferenceEquals(from, to) ||
                !authorized.Contains(to.Index)) return CoopOpenSeaDeploymentStatus.Unavailable;

            state.LastOrderSequence = command.Sequence;
            try
            {
                PrepareDeploymentCrew();
                if (!AssignmentMatches(from, source) || !AssignmentMatches(to, target)) return CoopOpenSeaDeploymentStatus.Unavailable;
                var fromCrew = ReadDeploymentCrew(source)?.ToArray();
                var toCrew = ReadDeploymentCrew(target)?.ToArray();
                if (fromCrew == null || toCrew == null) return CoopOpenSeaDeploymentStatus.Unavailable;

                var movers = command.Crew.Select(index => fromCrew.FirstOrDefault(agent => agent.Index == index)).ToArray();
                bool single = command.Kind == CoopOpenSeaOrderKind.DeploymentAssignFighter;
                bool byType = command.Kind == CoopOpenSeaOrderKind.DeploymentAssignTroopType;
                // A ship keeps at least one fighter, except that the commander may leave
                // with the fighter they control themselves.
                if (command.Crew.Length >= fromCrew.Length &&
                    !(single && fromCrew.Length == 1 && movers[0] != null && ReferenceEquals(movers[0], commander)))
                    return CoopOpenSeaDeploymentStatus.SourceEmpty;
                if (movers.Any(agent => agent?.IsActive() != true ||
                    !ReferenceEquals(agent.Team, team) || !ReferenceEquals(agent.Formation, from) ||
                    !_active.TryGetValue(agent, out var record) ||
                    !ReferenceEquals(record.Ship, source) || _reservedDeploymentCrew.Contains(agent) ||
                    // Any fighter may change ships. A fighter a player controls and the
                    // captain placed in the ship's captain slot move only one at a time, so
                    // a group transfer never carries them along.
                    ((HumanControlledCrew(agent) || ReferenceEquals(agent, source.DeploymentCommander)) && !single) ||
                    (!single && record.Crew.Entry.IsHero))) return CoopOpenSeaDeploymentStatus.CrewChanged;
                if (byType)
                {
                    var type = CoopOpenSeaDuelCrew.CharacterId(_active[movers[0]].Crew.Entry);
                    if (string.IsNullOrEmpty(type) || movers.Any(agent =>
                        !string.Equals(type, CoopOpenSeaDuelCrew.CharacterId(_active[agent].Crew.Entry), StringComparison.Ordinal)))
                        return CoopOpenSeaDeploymentStatus.CrewChanged;
                }

                int count = movers.Length;
                int sourceTotal = DeploymentCrewCount(source);
                int targetTotal = DeploymentCrewCount(target);
                int targetCapacity = (int)_totalCrewCapacity.GetValue(target.Root);
                if (sourceTotal < fromCrew.Length || targetTotal < toCrew.Length) return CoopOpenSeaDeploymentStatus.Unavailable;
                int free = Math.Min((int)_mainDeckCapacity.GetValue(target.Root) - toCrew.Length, targetCapacity - targetTotal);
                if (count > free)
                {
                    available = Math.Max(0, free);
                    return CoopOpenSeaDeploymentStatus.Capacity;
                }

                object[] teamArgs = { team.TeamSide, null };
                if (!(bool)_crewTeam.Invoke(_navalAgents, teamArgs)) return CoopOpenSeaDeploymentStatus.Unavailable;
                var teamCrew = teamArgs[1];
                int sourceDesired = (int)_desiredCrew.Invoke(teamCrew, new object[] { source.Root });
                int targetDesired = (int)_desiredCrew.Invoke(teamCrew, new object[] { target.Root });
                var frames = new MatrixFrame[count];

                // Native transfer makes room against desired count as well as
                // physical capacity. Raise it before transfer so no existing
                // deck or reserve troop has to be evicted.
                SetDeploymentCrewCount(target, Math.Max(targetTotal + count, Math.Min(targetCapacity, targetDesired + count)));
                SetDeploymentCrewCount(source, Math.Max(sourceTotal - count, sourceDesired - count));
                for (int i = 0; i < count; i++)
                {
                    var mover = movers[i];
                    // A player-held station, the helm included, is not released by the
                    // original transfer the way an AI station is.
                    if (HumanControlledCrew(mover) && mover.CurrentlyUsedGameObject != null)
                        mover.StopUsingGameObject(true, Agent.StopUsingGameObjectFlags.AutoAttachAfterStoppingUsingGameObject);
                    if (!(bool)_moveCrew.Invoke(_navalAgents, new object[] { mover, target.Root }) ||
                        !ReferenceEquals(mover.Formation, to) || !_active.TryGetValue(mover, out var moved) ||
                        !ReferenceEquals(moved.Ship, target))
                        throw new InvalidOperationException("Native transfer did not retain the selected crew member.");
                    frames[i] = (MatrixFrame)_nextCrewFrame.Invoke(target.Root, null);
                    _teleportCrew.Invoke(null, new object[] { mover, frames[i] });
                }
                if (DeploymentCrewCount(source) != sourceTotal - count || DeploymentCrewCount(target) != targetTotal + count)
                    throw new InvalidOperationException("Native transfer changed the total number of assigned troops.");
                if (!new HashSet<Agent>(ReadDeploymentCrew(source)).SetEquals(fromCrew.Except(movers)) ||
                    !new HashSet<Agent>(ReadDeploymentCrew(target)).SetEquals(toCrew.Concat(movers)))
                    throw new InvalidOperationException("Native transfer changed crew outside the selected group.");
                foreach (var mover in movers)
                {
                    // As in the original transfer, a captain who leaves frees the slot.
                    if (ReferenceEquals(source.DeploymentCommander, mover)) source.DeploymentCommander = null;
                    bool changed = single || byType ? _manuallyAssignedCrew.Add(mover) : _manuallyAssignedCrew.Remove(mover);
                    if (changed) PublishCrewAssignment(mover);
                }
                PublishDeploymentCrewFrames(movers, frames);
                if (IsNativeRaid) RetargetRaidLanding(movers, to);
                _nextOrderAuthorityCheck = 0f;
                _nextShipUpdate = 0f;
                return CoopOpenSeaDeploymentStatus.Applied;
            }
            catch (Exception ex)
            {
                Failure = "naval-deployment-crew-transfer-failed";
                ModLogger.Error("CoopOpenSea: original crew transfer failed.", ex);
                return CoopOpenSeaDeploymentStatus.Failed;
            }
        }

        // The stock raid controller gives each troop its ship's shore point
        // when the troop is built; a moved troop lands with its new ship.
        // The transfer is already applied: a changed stock contract leaves
        // the troop its first shore point instead of failing the battle.
        private void RetargetRaidLanding(Agent[] movers, Formation crew)
        {
            var jumps = AccessTools.DeclaredField(_raidController.GetType(), "_jumpingFrames")?.GetValue(_raidController) as MatrixFrame[];
            var type = _naval.GetType("NavalDLC.Missions.AgentNavalAIComponent", false);
            var activate = type == null ? null : AccessTools.DeclaredMethod(type, "ActivateSwimToShore", new[] { typeof(MatrixFrame) });
            if (jumps == null || activate == null || crew.Index < 0 || crew.Index >= jumps.Length)
            {
                if (!_raidLandingContractReported)
                    ModLogger.Error("CoopOpenSea: the original raid landing contract differs; moved crews keep their first shore point.", null);
                _raidLandingContractReported = true;
                return;
            }
            foreach (var mover in movers)
            {
                var component = mover.IsAIControlled ? mover.Components.FirstOrDefault(item => item.GetType() == type) : null;
                if (component != null) activate.Invoke(component, new object[] { jumps[crew.Index] });
            }
        }

        private void PublishCrewAssignment(Agent agent)
        {
            foreach (var peer in GameNetwork.NetworkPeers.Where(IsSynchronizedNavalPeer))
                if (PeerState(peer)?.ReplicasReady == true) SendCrewAssignment(peer, agent);
        }

        private void SendCrewAssignment(NetworkCommunicator peer, Agent agent)
        {
            GameNetwork.BeginModuleEventAsServer(peer);
            try
            {
                GameNetwork.WriteMessage(new CoopOpenSeaCrewAssignment(Binding.OpeningId, agent.Index,
                    _manuallyAssignedCrew.Contains(agent), _reservedDeploymentCrew.Contains(agent), _offFleetCrew.Contains(agent),
                    _offFleetCrew.Contains(agent) && _belowDeckBodies.Contains(agent)));
            }
            finally { GameNetwork.EndModuleEventAsServer(); }
        }

        private void PrepareDeploymentCrew()
        {
            if (_moveCrew != null) return;
            PrepareDeploymentTransfer();
            var ship = _controls.ShipType;
            var agents = _navalAgents.GetType();
            var teamAgents = _naval.GetType(Logics + "NavalTeamAgents", true);
            const BindingFlags instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var move = agents.GetMethod("TransferAgentToShip", new[] { typeof(Agent), ship });
            _totalCrew = agents.GetMethod("GetTotalTroopCountOfShip", instance, null, new[] { ship, typeof(bool) }, null);
            _crewTeam = agents.GetMethod("GetTeamAgents", instance, null,
                new[] { typeof(TeamSideEnum), teamAgents.MakeByRefType() }, null);
            _desiredCrew = teamAgents.GetMethod("GetDesiredTroopCountOfShip", instance, null, new[] { ship }, null);
            _setDesiredCrew = agents.GetMethod("SetDesiredTroopCountOfShip", new[] { ship, typeof(int) });
            _mainDeckCapacity = ship.GetProperty("CrewSizeOnMainDeck");
            _totalCrewCapacity = ship.GetProperty("TotalCrewCapacity");
            _nextCrewFrame = ship.GetMethod("GetNextOuterInnerSpawnGlobalFrame", Type.EmptyTypes);
            _teleportCrew = agents.GetMethod("TeleportAgentToFrame", BindingFlags.Static | BindingFlags.NonPublic, null,
                new[] { typeof(Agent), typeof(MatrixFrame).MakeByRefType() }, null);
            if (move?.ReturnType != typeof(bool) || _totalCrew?.ReturnType != typeof(int) ||
                _crewTeam?.ReturnType != typeof(bool) || _desiredCrew?.ReturnType != typeof(int) ||
                _setDesiredCrew?.ReturnType != typeof(void) || _mainDeckCapacity?.PropertyType != typeof(int) ||
                _totalCrewCapacity?.PropertyType != typeof(int) || _nextCrewFrame?.ReturnType != typeof(MatrixFrame) ||
                _teleportCrew?.ReturnType != typeof(void))
                throw new MissingMethodException("The original naval crew allocation contract differs.");
            _moveCrew = move;
        }

        private int DeploymentCrewCount(FleetShip ship) => (int)_totalCrew.Invoke(_navalAgents, new object[] { ship.Root, false });

        private void SetDeploymentCrewCount(FleetShip ship, int desired) =>
            _setDesiredCrew.Invoke(_navalAgents, new object[] { ship.Root, desired });

        private static void PublishDeploymentCrewFrames(Agent[] agents, MatrixFrame[] frames)
        {
            for (int i = 0; i < agents.Length; i++)
            {
                GameNetwork.BeginBroadcastModuleEvent();
                try
                {
                    GameNetwork.WriteMessage(new AgentTeleportToFrame(agents[i].Index,
                        frames[i].origin, frames[i].rotation.f.AsVec2.Normalized()));
                }
                finally { GameNetwork.EndBroadcastModuleEvent(GameNetwork.EventBroadcastFlags.AddToMissionRecord); }
            }
        }
    }
}
