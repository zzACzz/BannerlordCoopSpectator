using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.Infrastructure
{
    internal sealed partial class CoopOpenSeaNativeControls
    {
        private FieldInfo _rowingActuators, _oarTupleValue, _oarOwner, _oarSide, _oarGate;
        private FieldInfo _oarVisualPhase, _oarExtraction, _oarRetracting;
        private FieldInfo[] _rowingLists, _rowingControllers, _rowingCycle;
        private PropertyInfo _mannedOars;
        private FieldInfo _oarSitting, _oarLastPilot;
#if !COOPSPECTATOR_DEDICATED
        private FieldInfo _oarSitDownAction;
#endif
        internal Type OarMachineType { get; private set; }

        private static FieldInfo RowingField(Type owner, string name, Type expected = null)
        {
            var field = owner.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field == null || (expected != null && field.FieldType != expected))
                throw new MissingMemberException("The native rowing presentation field differs: " + owner.FullName + "." + name);
            return field;
        }

        private void InitializeRowingPresentationContract(Assembly naval)
        {
            OarMachineType = naval.GetType("NavalDLC.Missions.Objects.UsableMachines.ShipOarMachine", true);
            _mannedOars = ShipType.GetProperty("ShipOarMachines");
            _oarSitting = RowingField(OarMachineType, "_isPilotSitting", typeof(bool));
            _oarLastPilot = RowingField(OarMachineType, "_lastPilotAgent", typeof(Agent));
#if !COOPSPECTATOR_DEDICATED
            _oarSitDownAction = RowingField(OarMachineType, "_rowSitDownActionIndex", typeof(ActionIndexCache));
#endif
            if (_mannedOars == null || !typeof(IEnumerable).IsAssignableFrom(_mannedOars.PropertyType))
                throw new MissingMemberException("The original manned oar inventory differs.");
            var actuators = naval.GetType("NavalDLC.Missions.ShipActuators.ShipActuators", true);
            var phase = naval.GetType("NavalDLC.Missions.ShipActuators.OarSidePhaseController", true);
            var oar = naval.GetType("NavalDLC.Missions.ShipActuators.MissionOar", true);
            _rowingActuators = RowingField(ShipType, "_actuators", actuators);
            _rowingLists = new[] { RowingField(actuators, "_leftSideOars"), RowingField(actuators, "_rightSideOars") };
            _rowingControllers = new[] { RowingField(actuators, "_leftOarsPhaseController", phase),
                RowingField(actuators, "_rightOarsPhaseController", phase) };
            if (_rowingLists.Any(field => !typeof(IEnumerable).IsAssignableFrom(field.FieldType) || !field.FieldType.IsGenericType) ||
                _rowingLists[0].FieldType != _rowingLists[1].FieldType)
                throw new MissingMemberException("The native rowing inventory differs.");
            _oarTupleValue = RowingField(_rowingLists[0].FieldType.GetGenericArguments()[0], "Item2", oar);
            _oarOwner = RowingField(oar, "<OwnerShip>k__BackingField", ShipType);
            _oarSide = RowingField(oar, "_sidePhaseData", phase);
            _oarGate = RowingField(oar, "_oarGateOffset", typeof(Vec3));
            _oarVisualPhase = RowingField(oar, "<VisualPhase>k__BackingField", typeof(float));
            _oarExtraction = RowingField(oar, "<Extraction>k__BackingField", typeof(float));
            _oarRetracting = RowingField(oar, "<IsRetracting>k__BackingField", typeof(bool));
            _rowingCycle = new[] { "Phase", "VisualPhase", "PhaseRate", "NeededRevolutionRate", "CycleArcSizeMult",
                "VisualVerticalBaseAngleOffsetFromShipRoll" }.Select(name => RowingField(phase, "<" + name + ">k__BackingField", typeof(float))).ToArray();
        }

        internal sealed class RowingMap
        {
            internal object[] Controllers;
            internal object[][] Oars;
        }

        internal UsableMachine[] MannedOars(MissionObject root) =>
            ((IEnumerable)_mannedOars.GetValue(root)).Cast<UsableMachine>().ToArray();

        private CoopOpenSeaOarSeatState[] CaptureOarSeats(MissionObject root) => MannedOars(root).Select(machine =>
        {
            if (!machine.Id.CreatedAtRuntime) throw new InvalidOperationException("An oar seat lacks its authoritative identity.");
            var pilot = machine.PilotAgent;
            return new CoopOpenSeaOarSeatState { Id = machine.Id.Id, Pilot = pilot?.Index ?? -1,
                Sitting = pilot != null && ReferenceEquals(pilot, _oarLastPilot.GetValue(machine)) && (bool)_oarSitting.GetValue(machine) };
        }).ToArray();

        internal UsableMachine[] ValidateOarSeats(MissionObject root, CoopOpenSeaShipVisualState state)
        {
            if (state?.IsValid() != true || !root.Id.CreatedAtRuntime || root.Id.Id != state.RootId)
                throw new InvalidOperationException("The oar seat state belongs to another root.");
            var machines = MannedOars(root);
            if (machines.Length != state.Seats.Length || machines.Where((machine, index) =>
                !machine.Id.CreatedAtRuntime || machine.Id.Id != state.Seats[index].Id).Any())
                throw new InvalidOperationException("The original oar seat inventory differs.");
            return machines;
        }

#if !COOPSPECTATOR_DEDICATED
        internal void PlaceReplicaOarPilot(UsableMachine machine, Agent pilot)
        {
            var action = (ActionIndexCache)_oarSitDownAction.GetValue(machine);
            var displacement = MBAnimation.GetAnimationDisplacementAtProgress(
                MBActionSet.GetAnimationIndexOfAction(pilot.ActionSet, in action), 1f);
            var frame = machine.PilotStandingPoint.GameEntity.GetGlobalFrame();
            frame.rotation.Orthonormalize();
            var position = frame.TransformToParent(displacement);
            var direction = frame.rotation.f.AsVec2.Normalized();
            // Only the original initial pose operations, not server force/AI setup.
            pilot.TeleportToPosition(position);
            pilot.SetMovementDirection(in direction);
            var target = position.AsVec2;
            var facing = direction.ToVec3();
            pilot.SetTargetPositionAndDirection(in target, in facing);
        }

        internal void MirrorOarSeat(UsableMachine machine, Agent pilot, bool sitting)
        {
            _oarLastPilot.SetValue(machine, pilot);
            _oarSitting.SetValue(machine, sitting);
        }
#endif

        private RowingMap ReadRowingMap(MissionObject root)
        {
            object actuators = _rowingActuators.GetValue(root);
            if (actuators == null) throw new InvalidOperationException("The native rowing actuator is not initialized.");
            var map = new RowingMap { Controllers = new object[2], Oars = new object[2][] };
            for (int side = 0; side < 2; side++)
            {
                map.Controllers[side] = _rowingControllers[side].GetValue(actuators);
                var list = _rowingLists[side].GetValue(actuators) as IEnumerable;
                if (map.Controllers[side] == null || list == null)
                    throw new InvalidOperationException("The native rowing side is not initialized.");
                map.Oars[side] = list.Cast<object>().Select(tuple => _oarTupleValue.GetValue(tuple)).ToArray();
                if (map.Oars[side].Any(oar => oar == null || !ReferenceEquals(_oarOwner.GetValue(oar), root) ||
                    !ReferenceEquals(_oarSide.GetValue(oar), map.Controllers[side])))
                    throw new InvalidOperationException("An oar does not belong to its admitted ship and side.");
            }
            if (map.Oars.Sum(side => side.Length) > CoopOpenSeaShipVisualState.MaxOars)
                throw new InvalidOperationException("The native rowing inventory exceeds its bound.");
            return map;
        }

        private CoopOpenSeaRowingSideState[] CaptureRowingState(MissionObject root)
        {
            var map = ReadRowingMap(root);
            return Enumerable.Range(0, 2).Select(side => new CoopOpenSeaRowingSideState {
                Cycle = _rowingCycle.Select(field => (float)field.GetValue(map.Controllers[side])).ToArray(),
                Oars = map.Oars[side].Select(oar => {
                    var gate = (Vec3)_oarGate.GetValue(oar);
                    return new[] { gate.x, gate.y, gate.z, (float)_oarVisualPhase.GetValue(oar),
                        (float)_oarExtraction.GetValue(oar), (bool)_oarRetracting.GetValue(oar) ? 1f : 0f };
                }).ToArray() }).ToArray();
        }

        internal RowingMap ValidateRowingMap(MissionObject root, CoopOpenSeaShipVisualState state)
        {
            if (state?.IsValid() != true || !root.Id.CreatedAtRuntime || root.Id.Id != state.RootId)
                throw new InvalidOperationException("The rowing visual state belongs to another root.");
            var map = ReadRowingMap(root);
            for (int side = 0; side < 2; side++)
            {
                if (map.Oars[side].Length != state.Rowing[side].Oars.Length)
                    throw new InvalidOperationException("The native rowing side inventory differs.");
                for (int slot = 0; slot < map.Oars[side].Length; slot++)
                {
                    var gate = (Vec3)_oarGate.GetValue(map.Oars[side][slot]);
                    var pose = state.Rowing[side].Oars[slot];
                    if (Math.Abs(gate.x - pose[0]) > 0.01f || Math.Abs(gate.y - pose[1]) > 0.01f || Math.Abs(gate.z - pose[2]) > 0.01f)
                        throw new InvalidOperationException("The native rowing slot identity differs." +
                            (Environment.GetEnvironmentVariable("COOPSPECTATOR_NAVAL_CLIENT_CONTROL_TRACE") == "1" ?
                                " root=" + root.Id.Id + " side=" + side + " slot=" + slot +
                                " local=" + string.Join(",", new[] { gate.x, gate.y, gate.z }.Select(value =>
                                    value.ToString("R", System.Globalization.CultureInfo.InvariantCulture))) +
                                " server=" + string.Join(",", pose.Take(3).Select(value =>
                                    value.ToString("R", System.Globalization.CultureInfo.InvariantCulture))) : string.Empty));
                }
            }
            return map;
        }

#if !COOPSPECTATOR_DEDICATED
        internal void ApplyReplicaRowingVisuals(RowingMap map, CoopOpenSeaRowingSideState[] state)
        {
            // Only previously validated managed presentation fields. The original
            // ShipOarMachine/unmanned deck tick owns geometry and agent animation.
            for (int side = 0; side < 2; side++)
            {
                for (int field = 0; field < _rowingCycle.Length; field++)
                    _rowingCycle[field].SetValue(map.Controllers[side], state[side].Cycle[field]);
                for (int slot = 0; slot < map.Oars[side].Length; slot++)
                {
                    var oar = map.Oars[side][slot]; var pose = state[side].Oars[slot];
                    _oarVisualPhase.SetValue(oar, pose[3]);
                    _oarExtraction.SetValue(oar, pose[4]);
                    _oarRetracting.SetValue(oar, pose[5] != 0f);
                }
            }
        }
#endif
    }
}
