using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using CoopSpectator.Infrastructure;
using CoopSpectator.Network.Messages;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.DedicatedServer
{
    internal sealed partial class CoopOpenSeaDuelArena
    {
        private PropertyInfo _nativeShipFormation;
        private CoopOpenSeaFleetAssignments _publishedFleetAssignments;

        // Side/Slot on FleetShip are immutable campaign provenance. The original
        // capture/transfer/removal algorithms own the current root assignment.
        private bool IsLiveFleetShip(FleetShip ship) =>
            ship?.Root != null && _fleet.Contains(ship) && _ships != null && _allNativeShips != null &&
            ((IEnumerable)_allNativeShips.GetValue(_ships)).Cast<MissionObject>()
                .Any(root => ReferenceEquals(root, ship.Root)) && ship.Root.GameEntity.IsValid;

        private Formation CurrentShipFormation(FleetShip ship)
        {
            return ship?.Origin == null || ship.Origin.HitPoints <= 0f ? null : LiveShipFormation(ship);
        }

        private Formation LiveShipFormation(FleetShip ship)
        {
            if (!IsLiveFleetShip(ship)) return null;
            var formation = (Formation)_nativeShipFormation.GetValue(ship.Root);
            var team = formation?.Team;
            return team != null && ReferenceEquals(team.Mission, Mission) &&
                (ReferenceEquals(team, Mission.AttackerTeam) || ReferenceEquals(team, Mission.DefenderTeam)) &&
                formation.Index >= 0 && formation.Index < (int)FormationClass.NumberOfRegularFormations &&
                ReferenceEquals(team.GetFormation((FormationClass)formation.Index), formation) ? formation : null;
        }

        // Sent with every fleet state: a changed original contract reports no hold
        // instead of failing the battle.
        private bool _belowDeckCountFailed;

        private int PublishedBelowDeckCount(FleetShip ship)
        {
            try { return Math.Min(CoopOpenSeaShipAssignment.MaxBelowDeck, BelowDeckCount(ship)); }
            catch (Exception ex)
            {
                if (!_belowDeckCountFailed) ModLogger.Error("CoopOpenSea: the original below-deck crew count is unavailable.", ex);
                _belowDeckCountFailed = true;
                return 0;
            }
        }

        private void PublishFleetAssignments(NetworkCommunicator[] peers)
        {
            var ships = _fleet.Select(ship => {
                bool live = IsLiveFleetShip(ship);
                bool inReserve = !live && !_battleStarted && ship.Reserve != null && NativePoolContains(ship);
                var formation = live ? LiveShipFormation(ship) : null;
                if (live && _nativeShipFormation.GetValue(ship.Root) != null && formation == null)
                    throw new InvalidOperationException("The original naval root has a foreign formation.");
                var captain = formation?.Captain;
                int captainIndex = captain?.IsActive() == true && ReferenceEquals(captain.Formation, formation) &&
                    ReferenceEquals(captain.Team, formation.Team) ? captain.Index : -1;
                return new CoopOpenSeaShipAssignment(ship.Root.Id.Id, formation?.Team.Side ?? BattleSideEnum.None,
                    formation?.Index ?? -1, !live && !inReserve, captainIndex, inReserve,
                    GetDeploymentCommander(ship, formation)?.Index ?? -1,
                    formation != null && !_battleStarted && ship.DeploymentCrewLocked,
                    formation != null && !_battleStarted && !IsNativeRaid && _crewSpawned ? PublishedBelowDeckCount(ship) : 0,
                    formation != null ? ship.CrewSpirit : 0);
            }).ToArray();
            bool changed = _publishedFleetAssignments == null || _publishedFleetAssignments.Ships.Length != ships.Length ||
                !_publishedFleetAssignments.Ships.Zip(ships, (a, b) => a.Same(b)).All(same => same);
            if (changed)
            {
                var state = new CoopOpenSeaFleetAssignments(Binding.OpeningId,
                    checked((_publishedFleetAssignments?.Revision ?? 0) + 1), ships);
                if (!state.IsValid()) throw new InvalidOperationException("The native fleet assignments are invalid.");
                _publishedFleetAssignments = state;
            }
            foreach (var peer in peers)
            {
                var state = PeerState(peer);
                if (state.FleetRevision == _publishedFleetAssignments.Revision) continue;
                GameNetwork.BeginModuleEventAsServer(peer);
                GameNetwork.WriteMessage(_publishedFleetAssignments);
                GameNetwork.EndModuleEventAsServer();
                state.FleetRevision = _publishedFleetAssignments.Revision;
            }
        }

    }
}
