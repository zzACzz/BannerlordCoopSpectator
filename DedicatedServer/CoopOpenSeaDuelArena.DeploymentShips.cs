using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CoopSpectator.Infrastructure;
using CoopSpectator.Network.Messages;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.DedicatedServer
{
    internal sealed partial class CoopOpenSeaDuelArena
    {
        private MethodInfo _transferDeploymentShip, _getDeploymentAssignment, _getDeploymentCrew;
        private PropertyInfo _deploymentAssignedRoot, _deploymentAssignedOrigin;
        private FieldInfo _originalShipPool;
        private MethodInfo _poolDeploymentShip, _setDeploymentAssignment, _findFreeDeploymentFrame;
        private MethodInfo _readBelowDeckCrew, _placeBelowDeckCrew, _allocateWaitingCrew, _spawnWaitingCrew;
        private PropertyInfo _nativeShipDeploymentMode, _nativeCrewDeploymentMode;
        private FleetShip _restoringReserve;
        private readonly HashSet<Agent> _offFleetCrew = new HashSet<Agent>();

        private sealed class DeploymentShipReserve
        {
            internal Team Team;
            internal int Slot, DesiredCrew;
            internal MatrixFrame Frame;
            internal Agent[] DeckCrew;
            internal IAgentOriginBase[] BelowDeckCrew;
        }

        private bool NativePoolContains(FleetShip ship) => _originalShipPool != null &&
            ((IList)_originalShipPool.GetValue(_ships)).Contains(ship.Root);

        private bool ChangeDeploymentShipReserve(Team team, FleetShip ship, int[] authorized, List<int> slots, bool restore)
        {
            if (ship == null || ship.Side != team.Side || restore != (ship.Reserve != null)) return false;
            var active = _fleet.Where(item => ReferenceEquals(CurrentShipFormation(item)?.Team, team)).ToArray();
            if (!CanEditDeploymentCrew(team, active.Select(CurrentShipFormation).FirstOrDefault()) ||
                active.Any(item => !authorized.Contains(CurrentShipFormation(item).Index))) return false;
            try
            {
                PrepareShipReserve();
                if (!(bool)_nativeShipDeploymentMode.GetValue(_ships) || !(bool)_nativeCrewDeploymentMode.GetValue(_navalAgents))
                    return false;
                return restore ? RestoreDeploymentShip(team, ship, active, slots) : ReserveDeploymentShip(team, ship, active);
            }
            catch (Exception ex)
            {
                Failure = "naval-deployment-fleet-reserve-failed";
                ModLogger.Error("CoopOpenSea: the original deployment ship reserve operation failed.", ex);
                return false;
            }
        }

        private void PrepareShipReserve()
        {
            if (_poolDeploymentShip != null) return;
            PrepareDeploymentCrew();
            PrepareShipPlacement();
            var logic = _controls.ShipsLogicType;
            var ship = _controls.ShipType;
            var agents = _navalAgents.GetType();
            _originalShipPool = logic.GetField("_removedShipsPool", BindingFlags.Instance | BindingFlags.NonPublic);
            if (_originalShipPool == null || !typeof(IList).IsAssignableFrom(_originalShipPool.FieldType))
                throw new MissingFieldException(logic.FullName, "_removedShipsPool");
            _nativeShipDeploymentMode = logic.GetProperty("IsDeploymentMode");
            _nativeCrewDeploymentMode = agents.GetProperty("IsDeploymentMode");
            if (_nativeShipDeploymentMode?.PropertyType != typeof(bool) || _nativeCrewDeploymentMode?.PropertyType != typeof(bool))
                throw new MissingMemberException("The original naval deployment pool is unavailable.");
            _setDeploymentAssignment = RequireMethod(logic, "SetShipAssignment", typeof(TeamSideEnum), typeof(FormationClass), typeof(IShipOrigin));
            _findFreeDeploymentFrame = RequireMethod(logic, "GetCollisionFreeShipFrame",
                typeof(MatrixFrame).MakeByRefType(), typeof(Vec2).MakeByRefType(), typeof(MatrixFrame).MakeByRefType(),
                typeof(bool), _deploymentBoundary.GetType(), typeof(Team), typeof(float), typeof(int), typeof(float), typeof(int));
            _readBelowDeckCrew = RequireMethod(agents, "FillReservedTroopsOfShip", ship, typeof(MBList<IAgentOriginBase>));
            _placeBelowDeckCrew = RequireMethod(agents, "AddReservedTroopToShip", typeof(IAgentOriginBase), ship);
            _allocateWaitingCrew = RequireMethod(agents, "AssignTroops", typeof(TeamSideEnum), typeof(bool));
            _spawnWaitingCrew = RequireMethod(agents, "SpawnNextBatch", typeof(TeamSideEnum), typeof(bool), typeof(MBList<Agent>));
            _poolDeploymentShip = RequireMethod(logic, "RemoveShip", typeof(Formation));
        }

        private bool ReserveDeploymentShip(Team team, FleetShip ship, FleetShip[] active)
        {
            var formation = CurrentShipFormation(ship);
            if (ship.DeploymentCrewLocked || !active.Contains(ship) || active.Length < 2 || !AssignmentMatches(formation, ship)) return false;
            var crew = ReadDeploymentCrew(ship).ToArray();
            if (HumanControlledCrew(formation.Captain) || HumanControlledCrew(_controls.Helm(ship.Root).PilotAgent) ||
                crew.Any(agent => HumanControlledCrew(agent) || _reservedDeploymentCrew.Contains(agent))) return false;

            var belowDeck = new MBList<IAgentOriginBase>();
            _readBelowDeckCrew.Invoke(_navalAgents, new object[] { ship.Root, belowDeck });
            var reserve = new DeploymentShipReserve {
                Team = team, Slot = formation.Index, Frame = DeploymentFrame(ship), DeckCrew = crew,
                BelowDeckCrew = belowDeck.ToArray(), DesiredCrew = ReadDesiredDeploymentCrew(team, ship)
            };
            var remaining = crew.ToList();
            foreach (var target in active.Where(item => !ReferenceEquals(item, ship) && !item.DeploymentCrewLocked))
            {
                var movers = remaining.Take(FreeDeploymentDeckSeats(target)).ToArray();
                MoveReserveDeckCrew(team, ship, target, movers);
                remaining.RemoveRange(0, movers.Length);
            }
            // Fighters below deck get a body before the ship leaves, so everyone left
            // without a ship can be seen and seated by hand.
            PrepareDeploymentPool();
            var teamCrew = PoolTeamCrew(team);
            ClearDeploymentShip(team, teamCrew, ship);
            remaining = ReadDeploymentCrew(ship).ToList();
            _poolDeploymentShip.Invoke(_ships, new object[] { formation });
            if (!NativePoolContains(ship) || IsLiveFleetShip(ship) || !IsVacantDeploymentFormation(formation))
                throw new InvalidOperationException("The original deployment pool did not retain the removed hull.");
            ship.Reserve = reserve;
            foreach (var agent in remaining)
            {
                _offFleetCrew.Add(agent);
                PublishCrewAssignment(agent);
            }
            RefreshBelowDeckBodies(team, teamCrew);
            PublishFleetAssignments(GameNetwork.NetworkPeers.Where(peer => IsSynchronizedNavalPeer(peer) &&
                PeerState(peer) != null).ToArray());
            _nextOrderAuthorityCheck = _nextShipUpdate = 0f;
            return true;
        }

        private bool RestoreDeploymentShip(Team team, FleetShip ship, FleetShip[] active, List<int> slots)
        {
            var reserve = ship.Reserve;
            if (!ReferenceEquals(reserve.Team, team) || !NativePoolContains(ship)) return false;
            var formation = slots.OrderBy(index => index == reserve.Slot ? -1 : index)
                .Select(index => team.GetFormation((FormationClass)index))
                .FirstOrDefault(candidate => candidate?.PlayerOwner == null && IsVacantDeploymentFormation(candidate));
            if (formation == null) return false;
            var frame = reserve.Frame;
            if (!IsDeploymentFrameFree(team, ship, frame))
            {
                object[] search = { frame, DeploymentDimensions(ship), null, true, _deploymentBoundary, team, 2f, 60, 1f,
                    _deploymentShipIndex.GetValue(ship.Root) };
                if (!(bool)_findFreeDeploymentFrame.Invoke(_ships, search)) return false;
                frame = (MatrixFrame)search[2];
            }
            if (!IsDeploymentDestination(team, frame.origin.AsVec2) || !IsDeploymentFrameFree(team, ship, frame))
                return false;

            var donors = active.Where(source => !source.DeploymentCrewLocked)
                .Select(source => (Source: source, Crew: ReadDeploymentCrew(source).ToArray()))
                .Select(item => (item.Source, Crew: item.Crew.Where(agent => !HumanControlledCrew(agent) &&
                    !_reservedDeploymentCrew.Contains(agent) &&
                    (reserve.DeckCrew.Contains(agent) || !_manuallyAssignedCrew.Contains(agent)) &&
                    !ReferenceEquals(agent, CurrentShipFormation(item.Source).Captain))
                    .OrderByDescending(reserve.DeckCrew.Contains).Take(item.Crew.Length - 1).ToArray()))
                .ToArray();
            // Only fighters still without a ship return with it: the commander may have
            // seated the others elsewhere meanwhile.
            PrepareDeploymentPool();
            var teamCrew = PoolTeamCrew(team);
            var waiting = reserve.DeckCrew.Where(agent => _offFleetCrew.Contains(agent) &&
                IsUnassignedOrigin(teamCrew, agent.Origin)).ToArray();
            var belowDeck = reserve.BelowDeckCrew.Where(origin => IsUnassignedOrigin(teamCrew, origin)).ToArray();
            if (waiting.Length == 0 && belowDeck.Length == 0 && donors.All(item => item.Crew.Length == 0))
                return false;
            _setDeploymentAssignment.Invoke(_ships, new object[] { team.TeamSide, formation.FormationIndex, ship.Origin });
            try
            {
                _restoringReserve = ship;
                var restored = _spawnShip.Invoke(_ships, new object[] { formation, frame, true, false });
                if (!ReferenceEquals(restored, ship.Root) || NativePoolContains(ship) || !AssignmentMatches(formation, ship))
                    throw new InvalidOperationException("The original deployment pool returned a different hull.");
            }
            finally { _restoringReserve = null; }
            ship.Reserve = null;
            SetDeploymentCrewCount(ship, Math.Max(1, reserve.DesiredCrew));
            foreach (var origin in waiting.Select(agent => agent.Origin).Concat(belowDeck).Distinct())
                if (!(bool)_placeBelowDeckCrew.Invoke(_navalAgents, new object[] { origin, ship.Root }))
                    throw new InvalidOperationException("Could not return the original waiting crew to the restored hull.");
            SpawnWaitingDeploymentCrew(team);
            foreach (var donor in donors)
            {
                var returning = donor.Crew.Where(reserve.DeckCrew.Contains).Take(FreeDeploymentDeckSeats(ship)).ToArray();
                MoveReserveDeckCrew(team, donor.Source, ship, returning);
            }
            if (ReadDeploymentCrew(ship).Count == 0)
            {
                var donor = donors.First(item => item.Crew.Length > 0);
                MoveReserveDeckCrew(team, donor.Source, ship, donor.Crew.Take(1).ToArray());
            }
            ship.PlacementRevision = checked(ship.PlacementRevision + 1);
            RefreshBelowDeckBodies(team, teamCrew);
            PublishFleetAssignments(GameNetwork.NetworkPeers.Where(peer => IsSynchronizedNavalPeer(peer) &&
                PeerState(peer) != null).ToArray());
            PublishPlacedShip(ship);
            _nextOrderAuthorityCheck = _nextShipUpdate = 0f;
            return true;
        }

        private int ReadDesiredDeploymentCrew(Team team, FleetShip ship)
        {
            object[] args = { team.TeamSide, null };
            if (!(bool)_crewTeam.Invoke(_navalAgents, args))
                throw new InvalidOperationException("The original naval team has no crew context.");
            return (int)_desiredCrew.Invoke(args[1], new object[] { ship.Root });
        }

        private int FreeDeploymentDeckSeats(FleetShip ship) => Math.Max(0, Math.Min(
            (int)_mainDeckCapacity.GetValue(ship.Root) - ReadDeploymentCrew(ship).Count,
            (int)_totalCrewCapacity.GetValue(ship.Root) - DeploymentCrewCount(ship)));

        private void MoveReserveDeckCrew(Team team, FleetShip source, FleetShip target, Agent[] movers)
        {
            if (movers.Length == 0) return;
            int sourceTotal = DeploymentCrewCount(source), targetTotal = DeploymentCrewCount(target);
            int targetCapacity = (int)_totalCrewCapacity.GetValue(target.Root);
            SetDeploymentCrewCount(target, Math.Max(targetTotal + movers.Length,
                Math.Min(targetCapacity, ReadDesiredDeploymentCrew(team, target) + movers.Length)));
            SetDeploymentCrewCount(source, Math.Max(sourceTotal - movers.Length, ReadDesiredDeploymentCrew(team, source) - movers.Length));
            var frames = new MatrixFrame[movers.Length];
            for (int i = 0; i < movers.Length; i++)
            {
                if (!(bool)_moveCrew.Invoke(_navalAgents, new object[] { movers[i], target.Root }) ||
                    !ReferenceEquals(movers[i].Formation, CurrentShipFormation(target)))
                    throw new InvalidOperationException("The original naval crew transfer did not preserve a reserve fighter.");
                frames[i] = (MatrixFrame)_nextCrewFrame.Invoke(target.Root, null);
                _teleportCrew.Invoke(null, new object[] { movers[i], frames[i] });
            }
            PublishDeploymentCrewFrames(movers, frames);
        }

        private void SpawnWaitingDeploymentCrew(Team team)
        {
            var spawned = new MBList<Agent>();
            _spawnWaitingCrew.Invoke(_navalAgents, new object[] { team.TeamSide, false, spawned });
            foreach (var agent in spawned)
            {
                _belowDeckBodies.Remove(agent);
                if (_offFleetCrew.Remove(agent)) PublishCrewAssignment(agent);
                if (!_active.TryGetValue(agent, out var entry)) continue;
                var frame = (MatrixFrame)_nextCrewFrame.Invoke(entry.Ship.Root, null);
                _teleportCrew.Invoke(null, new object[] { agent, frame });
                PublishDeploymentCrewFrames(new[] { agent }, new[] { frame });
            }
        }

        private bool ReceiveDeploymentShip(NavalPeerState state, Agent commander, FleetShip ship, Formation source,
            List<int> available, CoopOpenSeaOrderMessage command)
        {
            var team = commander.Team;
            if (_battleStarted || _finishingDeployment || Mission.IsDeploymentFinished || Mission.MissionEnded ||
                Failure != null || _resultPublished || _nativeDeployment?.TeamSetupOver != true ||
                _isResultDeployment?.Invoke() != true || !ReferenceEquals(source?.Team, team) ||
                _fleet.Count(item => ReferenceEquals(CurrentShipFormation(item)?.Team, team)) < 2) return false;

            var destination = team.GetFormation((FormationClass)command.DestinationFormation);
            if (ReferenceEquals(source, destination) || !ReferenceEquals(destination?.Team, team) ||
                !available.Contains(destination.Index) ||
                (destination.PlayerOwner != null && !ReferenceEquals(destination.PlayerOwner, commander))) return false;

            state.LastOrderSequence = command.Sequence;
            try
            {
                PrepareDeploymentTransfer();
                if (!AssignmentMatches(source, ship)) return false;
                var other = _fleet.FirstOrDefault(item => ReferenceEquals(CurrentShipFormation(item), destination));
                if (other == null ? command.TargetShip.Id != -1 || !IsVacantDeploymentFormation(destination) :
                    other.Root.Id != command.TargetShip || !AssignmentMatches(destination, other)) return false;

                Formation spare = null;
                if (other != null)
                {
                    // The native transfer expects an empty destination. Use a
                    // vacant regular formation so neither hull is removed.
                    spare = team.FormationsIncludingEmpty.FirstOrDefault(formation =>
                        formation != null && formation.PlayerOwner == null && available.Contains(formation.Index) &&
                        IsVacantDeploymentFormation(formation));
                    if (spare == null) return false;
                }
                var otherCrew = Array.Empty<Agent>();
                if (!TryReadTransferCrew(ship, source, commander, out var crew) ||
                    (other != null && !TryReadTransferCrew(other, destination, commander, out otherCrew))) return false;

                var captain = source.Captain;
                var otherCaptain = destination.Captain;
                if (other != null) TransferDeploymentShip(other, destination, spare);
                TransferDeploymentShip(ship, source, destination);
                if (other != null) TransferDeploymentShip(other, spare, source);
                if (!AssignmentMatches(destination, ship) || !ReferenceEquals(CurrentShipFormation(ship), destination) ||
                    !ReferenceEquals(destination.Captain, captain) || crew.Any(agent => !ReferenceEquals(agent.Formation, destination)) ||
                    (other == null ? !IsVacantDeploymentFormation(source) :
                        !AssignmentMatches(source, other) || !ReferenceEquals(CurrentShipFormation(other), source) ||
                        !ReferenceEquals(source.Captain, otherCaptain) || otherCrew.Any(agent => !ReferenceEquals(agent.Formation, source)) ||
                        !IsVacantDeploymentFormation(spare)))
                    throw new InvalidOperationException("The native ship transfer did not preserve the fleet and crew.");
                _nextOrderAuthorityCheck = 0f;
                _nextShipUpdate = 0f;
                return true;
            }
            catch (Exception ex)
            {
                Failure = "naval-deployment-transfer-failed";
                ModLogger.Error("CoopOpenSea: original ship assignment failed.", ex);
                return false;
            }
        }

        private void PrepareDeploymentTransfer()
        {
            if (_transferDeploymentShip != null) return;
            var logic = _controls.ShipsLogicType;
            var getAssignment = logic.GetMethod("GetShipAssignment", new[] { typeof(TeamSideEnum), typeof(FormationClass) });
            var transfer = logic.GetMethod("TransferShipToFormation", new[] { typeof(IShipOrigin), typeof(Formation), typeof(Formation) });
            var getCrew = _navalAgents.GetType().GetMethod("GetActiveAgentsOfShip", new[] { _controls.ShipType });
            _deploymentAssignedRoot = getAssignment?.ReturnType.GetProperty("MissionShip");
            _deploymentAssignedOrigin = getAssignment?.ReturnType.GetProperty("ShipOrigin");
            if (transfer?.ReturnType != typeof(void) || _deploymentAssignedRoot?.PropertyType != _controls.ShipType ||
                _deploymentAssignedOrigin?.PropertyType != typeof(IShipOrigin) ||
                getCrew?.ReturnType != typeof(MBReadOnlyList<Agent>))
                throw new MissingMethodException("The original naval ship transfer contract differs.");
            _getDeploymentCrew = getCrew;
            _getDeploymentAssignment = getAssignment;
            _transferDeploymentShip = transfer;
        }

        private object DeploymentAssignment(Formation formation) => _getDeploymentAssignment.Invoke(_ships,
            new object[] { formation.Team.TeamSide, formation.FormationIndex });

        private bool AssignmentMatches(Formation formation, FleetShip ship)
        {
            var assignment = DeploymentAssignment(formation);
            return ReferenceEquals(_deploymentAssignedRoot.GetValue(assignment), ship.Root) &&
                ReferenceEquals(_deploymentAssignedOrigin.GetValue(assignment), ship.Origin);
        }

        private bool IsVacantDeploymentFormation(Formation formation)
        {
            if (formation == null || formation.Index < 0 || formation.Index >= (int)FormationClass.NumberOfRegularFormations ||
                formation.CountOfUnits != 0 || formation.Captain != null) return false;
            var assignment = DeploymentAssignment(formation);
            return _deploymentAssignedRoot.GetValue(assignment) == null && _deploymentAssignedOrigin.GetValue(assignment) == null;
        }

        private MBReadOnlyList<Agent> ReadDeploymentCrew(FleetShip ship) =>
            (MBReadOnlyList<Agent>)_getDeploymentCrew.Invoke(_navalAgents, new object[] { ship.Root });

        private bool TryReadTransferCrew(FleetShip ship, Formation formation, Agent commander, out Agent[] crew)
        {
            crew = ReadDeploymentCrew(ship)?.ToArray();
            return crew != null && (formation.Captain == null || crew.Contains(formation.Captain)) &&
                !HumanControlledCrew(_controls.Helm(ship.Root).PilotAgent) &&
                crew.All(agent => ReferenceEquals(agent.Formation, formation) &&
                    (!HumanControlledCrew(agent) || ReferenceEquals(agent, commander) && agent.CurrentlyUsedGameObject == null));
        }

        private void TransferDeploymentShip(FleetShip ship, Formation source, Formation destination) =>
            _transferDeploymentShip.Invoke(_ships, new object[] { ship.Origin, source, destination });
    }
}
