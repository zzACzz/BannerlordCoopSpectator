using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Objects.Usables;

namespace CoopSpectator.Infrastructure
{
    internal sealed partial class CoopOpenSeaNativeControls
    {
        private MethodInfo _boardingTarget, _setBoardingTarget, _connectionBlocked, _permanentConnectionBlocked, _bridgeTo;
        private PropertyInfo _climbingMachines;
        private static readonly ConditionalWeakTable<ClimbingMachine, object> PreparedClimbingMachines =
            new ConditionalWeakTable<ClimbingMachine, object>();
        private static readonly ConditionalWeakTable<StandingPoint, ClimbingMachine> PreparedClimbingPoints =
            new ConditionalWeakTable<StandingPoint, ClimbingMachine>();
        private PropertyInfo _boardingAvailable, _sinking;
        private FieldInfo _boardingTargetField;
        private FieldInfo _cutLooseActive;
        private MethodInfo _hasBridge, _disconnectionBlocked, _setCutLoose, _enemiesOnBridge;
        private PropertyInfo _shipTeam, _enemyOnShip, _targetAttachment;
        private FieldInfo _raidJumpOffAction;
        private PropertyInfo _raidRampPhysics;
        private MethodInfo _enableRaidBlockers;

        private void InitializeBoardingContract()
        {
            var orderType = _shipOrder.PropertyType;
            _boardingTarget = orderType.GetMethod("GetBoardingTargetShip", Type.EmptyTypes);
            _setBoardingTarget = orderType.GetMethod("SetBoardingTargetShip", new[] { ShipType });
            _boardingAvailable = orderType.GetProperty("IsBoardingAvailable");
            _boardingTargetField = orderType.GetField("_boardingTargetShip", BindingFlags.Instance | BindingFlags.NonPublic);
            _connectionBlocked = ShipType.GetMethod("IsConnectionBlocked", Type.EmptyTypes);
            _permanentConnectionBlocked = ShipType.GetMethod("IsConnectionPermanentlyBlocked", Type.EmptyTypes);
            _bridgeTo = ShipType.GetMethod("GetIsThereActiveBridgeTo", new[] { ShipType });
            _sinking = ShipType.GetProperty("IsSinking");
            _climbingMachines = ShipType.GetProperty("ClimbingMachines");
            _cutLooseActive = orderType.GetField("_cutLooseOrderActive", BindingFlags.Instance | BindingFlags.NonPublic);
            _setCutLoose = orderType.GetMethod("SetCutLoose", new[] { typeof(bool) });
            _hasBridge = ShipType.GetMethod("GetIsAnyBridgeActive", Type.EmptyTypes);
            _disconnectionBlocked = ShipType.GetMethod("IsDisconnectionBlocked", Type.EmptyTypes);
            _shipTeam = ShipType.GetProperty("Team");
            _enemyOnShip = orderType.GetProperty("IsEnemyOnShip");
            _targetAttachment = _connectedTarget?.PropertyType.GetProperty("CurrentAttachment");
            _enemiesOnBridge = _currentAttachment?.PropertyType.GetMethod("EnemySideAgentsOnTheBridge", new[] { typeof(BattleSideEnum) });
            if (_boardingTarget?.ReturnType != ShipType || _setBoardingTarget?.ReturnType != typeof(void) ||
                _boardingAvailable?.PropertyType != typeof(bool) || !_boardingAvailable.CanWrite ||
                _boardingTargetField?.FieldType != ShipType || _connectionBlocked?.ReturnType != typeof(bool) ||
                _permanentConnectionBlocked?.ReturnType != typeof(bool) || _bridgeTo?.ReturnType != typeof(bool) ||
                _sinking?.PropertyType != typeof(bool) || _climbingMachines == null ||
                !typeof(IEnumerable).IsAssignableFrom(_climbingMachines.PropertyType) ||
                _cutLooseActive?.FieldType != typeof(bool) || _setCutLoose?.ReturnType != typeof(void) ||
                _hasBridge?.ReturnType != typeof(bool) || _disconnectionBlocked?.ReturnType != typeof(bool) ||
                _shipTeam?.PropertyType != typeof(Team) || _enemyOnShip?.PropertyType != typeof(bool) ||
                _targetAttachment?.PropertyType != _currentAttachment?.PropertyType || _enemiesOnBridge?.ReturnType != typeof(bool))
                throw new MissingMemberException("The native helm boarding contract differs.");
        }

        internal static void InstallClimbingLifecycle(Harmony harmony)
        {
            harmony.Patch(AccessTools.DeclaredMethod(typeof(ClimbingMachine), nameof(ClimbingMachine.OnDeploymentFinished)),
                prefix: new HarmonyMethod(typeof(CoopOpenSeaNativeControls), nameof(FinishClimbingMachineOnce)));
        }

        private static bool FinishClimbingMachineOnce(ClimbingMachine __instance) =>
            !PreparedClimbingMachines.TryGetValue(__instance, out _);

        internal void PrepareClimbingMachines(MissionObject root)
        {
            foreach (ClimbingMachine machine in (IEnumerable)_climbingMachines.GetValue(root))
            {
                if (PreparedClimbingMachines.TryGetValue(machine, out _)) continue;
                machine.OnDeploymentFinished();
                PreparedClimbingMachines.Add(machine, new object());
                foreach (var point in machine.StandingPoints)
                    PreparedClimbingPoints.Add(point, machine);
            }
        }

        internal static ClimbingMachine PreparedClimbingMachine(StandingPoint point) =>
            PreparedClimbingPoints.TryGetValue(point, out var machine) ? machine : null;

        internal CoopOpenSeaBoardingState CaptureBoardingState(MissionObject ship)
        {
            var order = Order(ship);
            var target = _boardingTarget.Invoke(order, null) as MissionObject;
            return new CoopOpenSeaBoardingState {
                Target = target?.Id.Id ?? -1,
                Available = (bool)_boardingAvailable.GetValue(order),
                Blocked = (bool)_connectionBlocked.Invoke(ship, null),
                PermanentlyBlocked = (bool)_permanentConnectionBlocked.Invoke(ship, null),
                CutLoose = GetCutLooseState(ship)
            };
        }

        internal CoopOpenSeaCutLooseState GetCutLooseState(MissionObject ship)
        {
            if (ship == null || ship.IsDisabled || (bool)_sinking.GetValue(ship) ||
                !(bool)_hasBridge.Invoke(ship, null) || !(_shipTeam.GetValue(ship) is Team team))
                return CoopOpenSeaCutLooseState.NoBridge;
            var order = Order(ship);
            if ((bool)_cutLooseActive.GetValue(order)) return CoopOpenSeaCutLooseState.Releasing;
            object[] side = { team.Side };
            if ((bool)_enemyOnShip.GetValue(order) ||
                HasEnemiesOnBridge((IEnumerable)_attachmentMachines.GetValue(ship), _currentAttachment, side) ||
                HasEnemiesOnBridge((IEnumerable)_attachmentPoints.GetValue(ship), _targetAttachment, side))
                return CoopOpenSeaCutLooseState.EnemiesNearby;
            return (bool)_disconnectionBlocked.Invoke(ship, null) ? CoopOpenSeaCutLooseState.TemporarilyBlocked :
                CoopOpenSeaCutLooseState.Ready;
        }

        private bool HasEnemiesOnBridge(IEnumerable machines, PropertyInfo currentAttachment, object[] side)
        {
            foreach (var machine in machines)
            {
                var attachment = currentAttachment.GetValue(machine);
                if (attachment != null && (bool)_enemiesOnBridge.Invoke(attachment, side)) return true;
            }
            return false;
        }

        internal void PrepareRaidLandingCapture()
        {
            _raidJumpOffAction = AccessTools.DeclaredField(_targetOwner.DeclaringType, "_actionForJumpingOff");
            if (_raidJumpOffAction?.FieldType != typeof(ActionIndexCache))
                throw new MissingMemberException("The native raid jump action is unavailable.");
        }

        internal bool TryGetRaidAttachmentPoint(MissionObject machine, out MissionObject ship, out StandingPoint point)
        {
            ship = null;
            point = null;
            if (!(machine is UsableMachine usable) || !_targetOwner.DeclaringType.IsInstanceOfType(machine))
                return false;
            ship = _targetOwner.GetValue(machine) as MissionObject;
            point = usable.PilotStandingPoint;
            return ship != null && point != null;
        }

        private UsableMachine[] ReadRaidAttachmentMachines(MissionObject ship)
        {
            if (ship == null || !ShipType.IsInstanceOfType(ship) || !ship.Id.CreatedAtRuntime)
                throw new InvalidOperationException("The raid landing points do not have an owned ship root.");

            var machines = ((IEnumerable)_attachmentPoints.GetValue(ship)).Cast<UsableMachine>().ToArray();
            var pointIds = new HashSet<int>();
            foreach (var machine in machines)
            {
                if (!TryGetRaidAttachmentPoint(machine, out var root, out var point) || !ReferenceEquals(root, ship) ||
                    !point.Id.CreatedAtRuntime || point.Id.Id < 0 || !pointIds.Add(point.Id.Id))
                    throw new InvalidOperationException("The native raid attachment points do not match their ship.");
            }
            return machines;
        }

        internal int[] CaptureRaidJumpPointIds(MissionObject ship, out StandingPoint[] points)
        {
            var machines = ReadRaidAttachmentMachines(ship);
            points = machines.Select(machine => machine.PilotStandingPoint).ToArray();
            var selected = machines.Where(machine => ((ActionIndexCache)_raidJumpOffAction.GetValue(machine))
                .Equals(ActionIndexCache.act_raid_jump)).Select(machine => machine.PilotStandingPoint.Id.Id)
                .OrderBy(id => id).ToArray();
            if (selected.Length > 8)
                throw new InvalidOperationException("The native raid landing selected too many attachment points.");
            return selected;
        }

        internal StandingPoint[] ValidateRaidLandingPointIds(MissionObject ship, int[] ids)
        {
            var points = ReadRaidAttachmentMachines(ship).Select(machine => machine.PilotStandingPoint).ToArray();
            if (ids == null || ids.Any(id => !points.Any(point => point.Id.Id == id)))
                throw new InvalidOperationException("The raid landing selected an attachment point from another ship.");
            return points;
        }

        internal static void LockRaidLandingPointFrames(StandingPoint[] points)
        {
            foreach (var point in points)
                point.LockUserFrames = true;
        }

        internal void PrepareRaidLandingPresentation()
        {
            _raidRampPhysics = _connectedTarget.PropertyType.GetProperty("RampPhysicsList",
                BindingFlags.Instance | BindingFlags.NonPublic);
            _enableRaidBlockers = ShipType.GetMethod("EnableBlockers", Type.EmptyTypes);
            if (_raidRampPhysics == null || !typeof(IEnumerable<GameEntity>).IsAssignableFrom(_raidRampPhysics.PropertyType) ||
                _enableRaidBlockers?.ReturnType != typeof(void))
                throw new MissingMemberException("The native raid landing geometry is unavailable.");
        }

        internal void PresentRaidLanding(MissionObject ship)
        {
            var ramps = ((IEnumerable)_attachmentPoints.GetValue(ship)).Cast<object>()
                .SelectMany(machine => (IEnumerable<GameEntity>)_raidRampPhysics.GetValue(machine)).ToArray();
            var children = new List<WeakGameEntity>();
            ship.GameEntity.GetChildrenRecursive(ref children);
            _enableRaidBlockers.Invoke(ship, null);
            // Mirror the native terrain-facing geometry without changing
            // attachment-machine users, the crew, or the replica controller.
            const BodyFlags hiddenAtLanding = BodyFlags.AILimiter | BodyFlags.Barrier | BodyFlags.Barrier3D;
            foreach (var child in children)
                if (child.IsValid && (child.BodyFlag & hiddenAtLanding) != 0)
                    child.SetVisibilityExcludeParents(false);
            foreach (var ramp in ramps)
                if (ramp?.WeakEntity.IsValid == true)
                    ramp.SetVisibilityExcludeParents(true);
        }

        internal void CutLoose(MissionObject ship) => _setCutLoose.Invoke(Order(ship), new object[] { true });

        internal bool CanRequestBoarding(MissionObject ship, MissionObject target)
        {
            if (ship == null || ship.IsDisabled || (bool)_sinking.GetValue(ship) ||
                !(bool)_boardingAvailable.GetValue(Order(ship))) return false;
            if (target == null) return _boardingTarget.Invoke(Order(ship), null) != null;
            return !ReferenceEquals(ship, target) && !target.IsDisabled && !(bool)_sinking.GetValue(target) &&
                (bool)_boardingAvailable.GetValue(Order(target)) &&
                !(bool)_connectionBlocked.Invoke(target, null) &&
                !(bool)_permanentConnectionBlocked.Invoke(target, null) &&
                !(bool)_bridgeTo.Invoke(ship, new object[] { target }) &&
                ship.GameEntity.GlobalPosition.Distance(target.GameEntity.GlobalPosition) <= 50f;
        }

        internal void SetBoardingTarget(MissionObject ship, MissionObject target) =>
            _setBoardingTarget.Invoke(Order(ship), new object[] { target });

        // Presentation only. The native setter assigns detachments and stations;
        // it must only execute on the authoritative server.
        internal void MirrorBoardingState(MissionObject ship, CoopOpenSeaBoardingState state, MissionObject target)
        {
            var order = Order(ship);
            _boardingAvailable.SetValue(order, state?.Available == true);
            _boardingTargetField.SetValue(order, target);
            _cutLooseActive.SetValue(order, state?.CutLoose == CoopOpenSeaCutLooseState.Releasing);
        }
    }
}
