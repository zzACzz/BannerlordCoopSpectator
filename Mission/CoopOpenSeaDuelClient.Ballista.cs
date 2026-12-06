#if !COOPSPECTATOR_DEDICATED
using System;
using CoopSpectator.Infrastructure;
using CoopSpectator.Network.Messages;
using HarmonyLib;
using NetworkMessages.FromServer;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace CoopSpectator.MissionBehaviors
{
    internal sealed partial class CoopOpenSeaDuelClient
    {
        private ClientShip _lastBallistaShip;
        private int _ballistaSequence;
        private float _nextBallistaAim;

        private void InstallReplicaBallista(Harmony harmony)
        {
            harmony.Patch(AccessTools.DeclaredMethod(typeof(MissionNetworkComponent), "HandleServerEventSetMachineTargetRotation"),
                prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(BeforeBallistaTargetRotation)));
        }

        private static bool BeforeBallistaTargetRotation(GameNetworkMessage __0)
        {
            var owner = Active;
            var ship = owner?._lastBallistaShip;
            if (ship == null || !(__0 is SetMachineTargetRotation update) ||
                !ReferenceEquals(ship, owner.ConfirmedLocalShip())) return true;
            var weapon = owner._controls.Ballista(ship.Root);
            // The native view drives aim locally. Do not replay its delayed
            // echo over the same operator's input.
            return weapon?.PlayerForceUse != true || !weapon.Id.Equals(update.UsableMachineId);
        }

        private bool CanReplaceReplicaBallistaGunner(Agent actor, StandingPoint point)
        {
            if (!_readySent || _orderAuthority?.Phase != CoopBattlePhase.BattleActive || Mission.MissionEnded ||
                !ReferenceEquals(actor, Mission.MainAgent) || actor?.IsActive() != true ||
                !ReferenceEquals(actor.Mission, Mission) || !ReplicaStations.TryGetValue(point, out var station) ||
                !ReferenceEquals(station.Owner, this) || !LiveReplica(station.Ship) ||
                !ReferenceEquals(CurrentReplicaFormation(station.Ship)?.Team, actor.Team)) return false;

            var weapon = _controls.Ballista(station.Ship.Root);
            return CoopOpenSeaNativeControls.BallistaAvailable(weapon) && ReferenceEquals(point, weapon.PilotStandingPoint) &&
                CoopOpenSeaNativeControls.CanReplaceBallistaGunner(point.UserAgent, actor);
        }

        private void PlaceReplicaBallistaGunner(ClientShip ship, StandingPoint point, Agent gunner)
        {
            if (ReferenceEquals(gunner, Mission.MainAgent) || gunner.MissionPeer != null ||
                !point.LockUserFrames || !point.GameEntity.IsValid ||
                !ReferenceEquals(_controls.Ballista(ship.Root)?.PilotStandingPoint, point)) return;

            // Occupancy replication applies the use animation without the initial
            // three-dimensional placement. The station tick only updates its XY target.
            var position = point.GetUserFrameForAgent(gunner).Origin.GetVec3WithoutValidity();
            if (FiniteShipVector(position) && gunner.Position.DistanceSquared(position) > 0.25f)
                gunner.TeleportToPosition(position);
        }

        internal bool IsDirectBallistaDisplayStale(RangedSiegeWeapon weapon)
        {
            var point = weapon.PilotStandingPoint;
            if (point == null || !ReplicaStations.TryGetValue(point, out var station) || !ReferenceEquals(station.Owner, this))
                return false;

            // The stock view caches the last weapon from the local use callback.
            // Network occupancy and local possession can already have moved on.
            var actor = Mission.MainAgent;
            return Mission.MissionEnded || !LiveReplica(station.Ship) || actor?.IsActive() != true ||
                !ReferenceEquals(weapon.PilotAgent, actor) || !ReferenceEquals(actor.CurrentlyUsedGameObject, point);
        }

        internal bool CanControlBallista()
        {
            var ship = ConfirmedLocalShip();
            if (_orderAuthority?.Phase != CoopBattlePhase.BattleActive || ship == null) return false;
            var weapon = _controls.Ballista(ship.Root);
            if (!CoopOpenSeaNativeControls.BallistaAvailable(weapon)) return false;
            var gunner = weapon.PilotAgent;
            var player = Mission.MainAgent;
            // Replica bots use Controller.None. A mission peer identifies a
            // human occupant even when its controller is also None.
            return player?.Team != null && gunner?.IsActive() == true &&
                !ReferenceEquals(gunner, player) && gunner.MissionPeer == null && ReferenceEquals(gunner.Team, player.Team);
        }

        internal void CaptureBallistaAim(bool aiming)
        {
            var ship = aiming && CanControlBallista() ? ConfirmedLocalShip() : null;
            if (!ReferenceEquals(_lastBallistaShip, ship))
            {
                if (LiveReplica(_lastBallistaShip))
                    SendBallistaInput(_lastBallistaShip, aiming: false, fire: false);
                _lastBallistaShip = ship;
                _nextBallistaAim = 0f;
            }
            if (ship == null || Mission.CurrentTime < _nextBallistaAim) return;
            if (SendBallistaInput(ship, aiming: true, fire: false))
                _nextBallistaAim = Mission.CurrentTime + 0.1f;
        }

        internal void CaptureBallistaShot(MissionObject root)
        {
            var ship = ConfirmedLocalShip();
            if (ship == null || !ReferenceEquals(ship.Root, root) || !CanControlBallista()) return;
            if (SendBallistaInput(ship, aiming: true, fire: true))
                _nextBallistaAim = Mission.CurrentTime + 0.1f;
        }

        private bool SendBallistaInput(ClientShip ship, bool aiming, bool fire)
        {
            if (!ReferenceEquals(Active, this) || Mission.MissionEnded || !_readySent ||
                GameNetwork.MyPeer?.IsSynchronized != true || _ballistaSequence == int.MaxValue) return false;
            var weapon = _controls.Ballista(ship.Root);
            if (weapon == null) return false;
            var rotation = aiming ? _controls.BallistaRotation(weapon) : (Horizontal: 0f, Vertical: 0f);
            var input = new CoopOpenSeaBallistaInput(_openingId, ship.Root.Id, weapon.Id, _ballistaSequence + 1,
                rotation.Horizontal, rotation.Vertical, aiming, fire);
            if (!input.IsValid()) return false;
            _ballistaSequence = input.Sequence;
            GameNetwork.BeginModuleEventAsClient();
            try { GameNetwork.WriteMessage(input); }
            finally { GameNetwork.EndModuleEventAsClient(); }
            return true;
        }
    }
}
#endif
