using System;
using System.Reflection;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.Infrastructure
{
    internal sealed partial class CoopOpenSeaNativeControls
    {
        internal Type HelmMachineType { get; private set; }
        private MethodInfo _helmVacant, _shipsConnected;
        private PropertyInfo _canTakeOver;
        private FieldInfo _captureTimer;
        private FieldInfo _rudderVisual, _rudderPull;
#if !COOPSPECTATOR_DEDICATED
        private FieldInfo _helmDisabledForPlayers;
#endif

        private void InitializeHelmContract(Assembly naval)
        {
            HelmMachineType = naval.GetType(Machines + "ShipControllerMachine", true);
            _helmVacant = HelmMachineType.GetMethod("IsAttachedShipVacant", Type.EmptyTypes);
            _shipsConnected = ShipType.GetMethod("AreShipsConnected", new[] { ShipType, ShipType });
            _canTakeOver = ShipType.GetProperty("CanBeTakenOver");
            _captureTimer = HelmMachineType.GetField("_captureTimer", BindingFlags.Instance | BindingFlags.NonPublic);
            _rudderVisual = RowingField(_rowingActuators.FieldType, "<VisualRudderLocalRotation>k__BackingField", typeof(float));
            _rudderPull = RowingField(_rowingActuators.FieldType, "<VisualRudderPullDirection>k__BackingField", typeof(int));
#if !COOPSPECTATOR_DEDICATED
            _helmDisabledForPlayers = typeof(UsableMissionObject).GetField("_isDisabledForPlayers", BindingFlags.Instance | BindingFlags.NonPublic);
            if (_helmDisabledForPlayers?.FieldType != typeof(bool)) throw new MissingMemberException("The original helm permission field differs.");
#endif
            if (_helmVacant?.ReturnType != typeof(bool) || _shipsConnected?.ReturnType != typeof(bool) ||
                _canTakeOver?.PropertyType != typeof(bool) || _captureTimer?.FieldType != typeof(float))
                throw new MissingMemberException("The original helm capture contract differs.");
        }

        internal bool CanTakeOver(MissionObject source, MissionObject target) =>
            source != null && !ReferenceEquals(source, target) && (bool)_canTakeOver.GetValue(target) &&
            (bool)_helmVacant.Invoke(Helm(target), null) && (bool)_shipsConnected.Invoke(null, new object[] { source, target });

        private CoopOpenSeaHelmState CaptureHelm(MissionObject root)
        {
            var machine = Helm(root);
            if (!machine.Id.CreatedAtRuntime) throw new InvalidOperationException("The helm lacks its authoritative identity.");
            var actuators = _rowingActuators.GetValue(root);
            return new CoopOpenSeaHelmState { Id = machine.Id.Id, Pilot = machine.PilotAgent?.Index ?? -1,
                Vacant = (bool)_helmVacant.Invoke(machine, null), Capturable = (bool)_canTakeOver.GetValue(root),
                Timer = Math.Max(-1f, (float)_captureTimer.GetValue(machine)),
                Rudder = (float)_rudderVisual.GetValue(actuators), Pull = (int)_rudderPull.GetValue(actuators) };
        }

        internal UsableMachine ValidateHelm(MissionObject root, CoopOpenSeaShipVisualState state)
        {
            var machine = Helm(root);
            if (state?.IsValid() != true || !root.Id.CreatedAtRuntime || root.Id.Id != state.RootId ||
                !machine.Id.CreatedAtRuntime || machine.Id.Id != state.Helm.Id)
                throw new InvalidOperationException("The original helm inventory differs.");
            return machine;
        }

#if !COOPSPECTATOR_DEDICATED
        internal void MirrorHelmTimer(UsableMachine machine, float timer) => _captureTimer.SetValue(machine, timer);
        internal void MirrorHelmVisuals(MissionObject root, CoopOpenSeaHelmState state)
        {
            var actuators = _rowingActuators.GetValue(root);
            _rudderVisual.SetValue(actuators, state.Rudder);
            _rudderPull.SetValue(actuators, state.Pull);
            // Original private auto-setter only updates the managed bool.
            _canTakeOver.SetValue(root, state.Capturable);
        }
        internal void MirrorHelmPermission(StandingPoint point, bool allowed)
        {
            if (allowed) point.SetUsableByPlayerOrAI(); else point.SetUsableByAIOnly();
            // The original setter can release a user after network shutdown.
            // This is presentation only; native occupancy remains server-owned.
            _helmDisabledForPlayers.SetValue(point, !allowed);
        }
#endif
    }
}
