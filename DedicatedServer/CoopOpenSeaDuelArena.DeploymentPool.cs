using System;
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
        // Fighters without a ship. The original deployment keeps such a pool itself: a
        // fighter in it is hidden, takes no part and is left out when the battle starts.
        // The commander fills it and empties it by hand; nothing is seated silently.
        private MethodInfo _poolShipCrew, _poolUnseat, _poolSeat, _poolContains, _belowDeckCount;
        private bool _belowDeckCountResolved;

        // Hidden fighters that already wait below a ship's deck: they have a ship and
        // only lack a place to stand.
        private readonly HashSet<Agent> _belowDeckBodies = new HashSet<Agent>();

        private void PrepareDeploymentPool()
        {
            if (_poolUnseat != null) return;
            PrepareShipReserve();
            var ship = _controls.ShipType;
            var teamCrew = _naval.GetType(Logics + "NavalTeamAgents", true);
            var shipCrew = _naval.GetType(Logics + "NavalShipAgents", true);
            const BindingFlags instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            _poolShipCrew = teamCrew.GetMethod("TryGetShipAgents", instance, null, new[] { ship, shipCrew.MakeByRefType() }, null);
            _poolSeat = teamCrew.GetMethod("ReassignAgentAux", instance, null, new[] { shipCrew, typeof(Agent) }, null);
            _poolContains = teamCrew.GetMethod("IsTroopUnassigned", instance, null, new[] { typeof(IAgentOriginBase) }, null);
            var unseat = teamCrew.GetMethod("UnassignAgentAux", instance, null, new[] { shipCrew, typeof(Agent) }, null);
            BelowDeckCount(null);
            if (_poolShipCrew?.ReturnType != typeof(bool) || _poolSeat?.ReturnType != typeof(Agent) ||
                _poolContains?.ReturnType != typeof(bool) || unseat?.ReturnType != typeof(void) || _belowDeckCount == null)
                throw new MissingMethodException("The original naval unassigned crew contract differs.");
            _poolUnseat = unseat;
        }

        // Read for every fleet state sent to clients, so a changed original contract
        // reports no hold instead of failing the battle.
        private int BelowDeckCount(FleetShip ship)
        {
            if (!_belowDeckCountResolved)
            {
                _belowDeckCountResolved = true;
                var count = _navalAgents?.GetType().GetMethod("GetReservedTroopsCountOfShip", new[] { _controls.ShipType });
                _belowDeckCount = count?.ReturnType == typeof(int) ? count : null;
            }
            return ship == null || _belowDeckCount == null ? 0 :
                (int)_belowDeckCount.Invoke(_navalAgents, new object[] { ship.Root });
        }

        private object PoolTeamCrew(Team team)
        {
            object[] args = { team.TeamSide, null };
            if (!(bool)_crewTeam.Invoke(_navalAgents, args) || args[1] == null)
                throw new InvalidOperationException("The original naval team has no crew context.");
            return args[1];
        }

        private object PoolShipCrew(object teamCrew, FleetShip ship)
        {
            object[] args = { ship.Root, null };
            if (!(bool)_poolShipCrew.Invoke(teamCrew, args) || args[1] == null)
                throw new InvalidOperationException("The original naval ship has no crew context.");
            return args[1];
        }

        private bool IsUnassignedOrigin(object teamCrew, IAgentOriginBase origin) =>
            origin != null && (bool)_poolContains.Invoke(teamCrew, new object[] { origin });

        // A fighter a player controls stays aboard: the commander's orders depend on
        // the commander's own seated fighter, and another player would lose theirs.
        // A fighter the commander pinned to the ship stays as well.
        private bool CanUnseatDeploymentAgent(Agent agent) =>
            agent?.IsActive() == true && _active.ContainsKey(agent) && !HumanControlledCrew(agent) &&
            !_reservedDeploymentCrew.Contains(agent);

        private CoopOpenSeaDeploymentStatus ReceiveDeploymentPool(Team team, FleetShip ship, Formation formation,
            int[] authorized, CoopOpenSeaOrderMessage command, out int available)
        {
            available = 0;
            if (IsNativeRaid || !CanEditDeploymentCrew(team, formation)) return CoopOpenSeaDeploymentStatus.Unavailable;
            try
            {
                PrepareDeploymentPool();
                if (!(bool)_nativeCrewDeploymentMode.GetValue(_navalAgents) || !AssignmentMatches(formation, ship))
                    return CoopOpenSeaDeploymentStatus.Unavailable;
                var teamCrew = PoolTeamCrew(team);
                var fleet = _fleet.Where(item => ReferenceEquals(CurrentShipFormation(item)?.Team, team)).ToArray();
                CoopOpenSeaDeploymentStatus status;
                int moved = 0;
                switch (command.Kind)
                {
                    case CoopOpenSeaOrderKind.DeploymentUnseatShip:
                        var targets = (command.TargetAgent == 1 ? fleet : new[] { ship })
                            .Where(item => !item.DeploymentCrewLocked &&
                                authorized.Contains(CurrentShipFormation(item).Index)).ToArray();
                        foreach (var target in targets) moved += ClearDeploymentShip(team, teamCrew, target);
                        status = moved > 0 ? CoopOpenSeaDeploymentStatus.Applied : CoopOpenSeaDeploymentStatus.Unavailable;
                        break;
                    case CoopOpenSeaOrderKind.DeploymentUnseatCrew:
                        status = UnseatDeploymentCrew(team, teamCrew, ship, command.Crew);
                        moved = command.Crew.Length;
                        break;
                    case CoopOpenSeaOrderKind.DeploymentSeatCrew:
                        status = SeatDeploymentCrew(team, teamCrew, ship, command.Crew, out available);
                        moved = command.Crew.Length;
                        break;
                    case CoopOpenSeaOrderKind.DeploymentSeatRest:
                        moved = SeatRemainingCrew(team, teamCrew, fleet, authorized);
                        // Nobody found a place: every ship is full or closed.
                        status = moved > 0 ? CoopOpenSeaDeploymentStatus.Applied : CoopOpenSeaDeploymentStatus.Capacity;
                        break;
                    default:
                        return CoopOpenSeaDeploymentStatus.Unavailable;
                }
                if (status != CoopOpenSeaDeploymentStatus.Applied) return status;
                RefreshBelowDeckBodies(team, teamCrew);
                PublishFleetAssignments(GameNetwork.NetworkPeers.Where(peer => IsSynchronizedNavalPeer(peer) &&
                    PeerState(peer) != null).ToArray());
                _nextOrderAuthorityCheck = _nextShipUpdate = 0f;
                ModLogger.Info("CoopOpenSea: unassigned crew changed. Order=" + command.Kind + " Side=" + team.Side +
                    " Fighters=" + moved + " Unassigned=" + _offFleetCrew.Count(agent => ReferenceEquals(agent.Team, team) &&
                        !_belowDeckBodies.Contains(agent)) + " Opening=" + Binding.OpeningId);
                return status;
            }
            catch (Exception ex)
            {
                Failure = "naval-deployment-crew-pool-failed";
                ModLogger.Error("CoopOpenSea: the original unassigned crew operation failed.", ex);
                return CoopOpenSeaDeploymentStatus.Failed;
            }
        }

        private void UnseatDeploymentAgent(object teamCrew, object shipCrew, FleetShip ship, Agent agent)
        {
            if (ReferenceEquals(ship.DeploymentCommander, agent)) ship.DeploymentCommander = null;
            _poolUnseat.Invoke(teamCrew, new[] { shipCrew, agent });
            if (agent.Formation != null || !IsUnassignedOrigin(teamCrew, agent.Origin))
                throw new InvalidOperationException("The original crew pool did not take the unseated fighter.");
            _manuallyAssignedCrew.Remove(agent);
            _offFleetCrew.Add(agent);
            PublishCrewAssignment(agent);
        }

        // Empties a ship: the deck and, pass by pass, the hold. A fighter below deck has
        // no body and would take a freed place on the deck by itself, so it is brought up
        // and unseated too. Many rules of a fleet battle count on a crewed ship, so one
        // fighter stays when nobody else holds the ship.
        private int ClearDeploymentShip(Team team, object teamCrew, FleetShip ship)
        {
            var shipCrew = PoolShipCrew(teamCrew, ship);
            int deckCapacity = (int)_mainDeckCapacity.GetValue(ship.Root);
            int moved = 0;
            for (int pass = 0; pass < 32; pass++)
            {
                var deck = ReadDeploymentCrew(ship).ToArray();
                var movers = deck.Where(CanUnseatDeploymentAgent).ToList();
                if (movers.Count > 0 && movers.Count == deck.Length)
                    movers.Remove(movers.OrderBy(agent => agent.Character?.IsHero == true)
                        .ThenBy(agent => agent.Character?.Level ?? 0).ThenBy(agent => agent.Index).First());
                foreach (var mover in movers) UnseatDeploymentAgent(teamCrew, shipCrew, ship, mover);
                moved += movers.Count;

                int below = BelowDeckCount(ship);
                if (below == 0 || ReadDeploymentCrew(ship).Count >= deckCapacity) break;
                SetDeploymentCrewCount(ship, (int)_totalCrewCapacity.GetValue(ship.Root));
                SpawnWaitingDeploymentCrew(team);
                if (BelowDeckCount(ship) >= below) break;
            }
            SetDeploymentCrewCount(ship, Math.Max(1, DeploymentCrewCount(ship)));
            return moved;
        }

        private CoopOpenSeaDeploymentStatus UnseatDeploymentCrew(Team team, object teamCrew, FleetShip ship, int[] indices)
        {
            if (ship.DeploymentCrewLocked) return CoopOpenSeaDeploymentStatus.Unavailable;
            var deck = ReadDeploymentCrew(ship).ToArray();
            var movers = indices.Select(index => deck.FirstOrDefault(agent => agent.Index == index)).ToArray();
            if (movers.Any(agent => !CanUnseatDeploymentAgent(agent))) return CoopOpenSeaDeploymentStatus.CrewChanged;
            if (movers.Length >= deck.Length) return CoopOpenSeaDeploymentStatus.SourceEmpty;
            int total = DeploymentCrewCount(ship), desired = ReadDesiredDeploymentCrew(team, ship);
            var shipCrew = PoolShipCrew(teamCrew, ship);
            foreach (var mover in movers) UnseatDeploymentAgent(teamCrew, shipCrew, ship, mover);
            SetDeploymentCrewCount(ship, Math.Max(total - movers.Length, desired - movers.Length));
            return CoopOpenSeaDeploymentStatus.Applied;
        }

        private CoopOpenSeaDeploymentStatus SeatDeploymentCrew(Team team, object teamCrew, FleetShip ship, int[] indices,
            out int available)
        {
            available = 0;
            if (ship.DeploymentCrewLocked) return CoopOpenSeaDeploymentStatus.Unavailable;
            var movers = indices.Select(index => _offFleetCrew.FirstOrDefault(agent => agent.Index == index)).ToArray();
            if (movers.Any(agent => agent?.IsActive() != true || !ReferenceEquals(agent.Team, team) ||
                !_active.ContainsKey(agent) || !IsUnassignedOrigin(teamCrew, agent.Origin)))
                return CoopOpenSeaDeploymentStatus.CrewChanged;
            int free = FreeDeploymentDeckSeats(ship);
            if (movers.Length > free)
            {
                available = free;
                return CoopOpenSeaDeploymentStatus.Capacity;
            }

            int total = DeploymentCrewCount(ship), desired = ReadDesiredDeploymentCrew(team, ship);
            SetDeploymentCrewCount(ship, Math.Max(total + movers.Length,
                Math.Min((int)_totalCrewCapacity.GetValue(ship.Root), desired + movers.Length)));
            var shipCrew = PoolShipCrew(teamCrew, ship);
            var formation = CurrentShipFormation(ship);
            var frames = new MatrixFrame[movers.Length];
            for (int i = 0; i < movers.Length; i++)
            {
                var mover = movers[i];
                if (!ReferenceEquals(_poolSeat.Invoke(teamCrew, new[] { shipCrew, mover }), mover) ||
                    !ReferenceEquals(mover.Formation, formation) || !_active.TryGetValue(mover, out var seated) ||
                    !ReferenceEquals(seated.Ship, ship))
                    throw new InvalidOperationException("The original crew pool did not seat the selected fighter.");
                _offFleetCrew.Remove(mover);
                _belowDeckBodies.Remove(mover);
                _manuallyAssignedCrew.Add(mover);
                PublishCrewAssignment(mover);
                frames[i] = (MatrixFrame)_nextCrewFrame.Invoke(ship.Root, null);
                _teleportCrew.Invoke(null, new object[] { mover, frames[i] });
            }
            PublishDeploymentCrewFrames(movers, frames);
            return CoopOpenSeaDeploymentStatus.Applied;
        }

        // The original allocation fills decks first and holds after them. A locked ship
        // and a ship of another commander take nobody: such a ship asks for no more crew
        // than it has while the others are filled.
        private int SeatRemainingCrew(Team team, object teamCrew, FleetShip[] fleet, int[] authorized)
        {
            bool Closed(FleetShip item) => item.DeploymentCrewLocked || !authorized.Contains(CurrentShipFormation(item).Index);
            int Waiting() => _offFleetCrew.Count(agent => ReferenceEquals(agent.Team, team) &&
                IsUnassignedOrigin(teamCrew, agent.Origin));
            int before = Waiting();
            var closed = fleet.Where(Closed)
                .Select(item => (Ship: item, Desired: ReadDesiredDeploymentCrew(team, item))).ToArray();
            foreach (var ship in fleet.Where(item => !Closed(item)))
                SetDeploymentCrewCount(ship, (int)_totalCrewCapacity.GetValue(ship.Root));
            foreach (var item in closed) SetDeploymentCrewCount(item.Ship, DeploymentCrewCount(item.Ship));
            try
            {
                _allocateWaitingCrew.Invoke(_navalAgents, new object[] { team.TeamSide, false });
                SpawnWaitingDeploymentCrew(team);
            }
            finally
            {
                foreach (var item in closed)
                    SetDeploymentCrewCount(item.Ship, Math.Max(item.Desired, DeploymentCrewCount(item.Ship)));
            }
            return before - Waiting();
        }

        private void RefreshBelowDeckBodies(Team team, object teamCrew)
        {
            foreach (var agent in _offFleetCrew.Where(agent => ReferenceEquals(agent.Team, team)).ToArray())
            {
                bool below = agent.IsActive() && !IsUnassignedOrigin(teamCrew, agent.Origin);
                if (below ? _belowDeckBodies.Add(agent) : _belowDeckBodies.Remove(agent)) PublishCrewAssignment(agent);
            }
            _belowDeckBodies.RemoveWhere(agent => !_offFleetCrew.Contains(agent));
        }
    }
}
