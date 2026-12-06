using System;
using System.Reflection;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.Infrastructure
{
    internal sealed partial class CoopOpenSeaNativeControls
    {
        private PropertyInfo _shipBallista;
        private MethodInfo _ballistaControlMode;
        private FieldInfo _ballistaHorizontal, _ballistaVertical;
        private FieldInfo _ballistaTargetHorizontal, _ballistaTargetVertical;
        private FieldInfo _ballistaLastShooter;

        private void InitializeBallistaContract()
        {
            _shipBallista = ShipType.GetProperty("ShipSiegeWeapon");
            _ballistaControlMode = ShipType.GetMethod("OnSetRangedWeaponControlMode", new[] { typeof(bool) });
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            _ballistaHorizontal = typeof(RangedSiegeWeapon).GetField("CurrentDirection", flags);
            _ballistaVertical = typeof(RangedSiegeWeapon).GetField("CurrentReleaseAngle", flags);
            _ballistaTargetHorizontal = typeof(RangedSiegeWeapon).GetField("_inputTargetX", flags);
            _ballistaTargetVertical = typeof(RangedSiegeWeapon).GetField("_inputTargetY", flags);
            _ballistaLastShooter = typeof(RangedSiegeWeapon).GetField("LastShooterAgent", flags);
            if (_shipBallista?.PropertyType != typeof(RangedSiegeWeapon) || _ballistaControlMode?.ReturnType != typeof(void) ||
                _ballistaHorizontal?.FieldType != typeof(float) || _ballistaVertical?.FieldType != typeof(float) ||
                _ballistaTargetHorizontal?.FieldType != typeof(float) || _ballistaTargetVertical?.FieldType != typeof(float) ||
                _ballistaLastShooter?.FieldType != typeof(Agent) || _ballistaLastShooter.IsInitOnly)
                throw new MissingMemberException("The original naval ballista contract differs.");
        }

        internal RangedSiegeWeapon Ballista(MissionObject ship) => (RangedSiegeWeapon)_shipBallista.GetValue(ship);

        internal void SetBallistaControl(MissionObject ship, bool active) =>
            _ballistaControlMode.Invoke(ship, new object[] { active });

        internal (float Horizontal, float Vertical) BallistaRotation(RangedSiegeWeapon weapon) =>
            ((float)_ballistaHorizontal.GetValue(weapon), (float)_ballistaVertical.GetValue(weapon));

        internal (float Horizontal, float Vertical) BallistaTargetRotation(RangedSiegeWeapon weapon) =>
            ((float)_ballistaTargetHorizontal.GetValue(weapon), (float)_ballistaTargetVertical.GetValue(weapon));

#if COOPSPECTATOR_DEDICATED
        internal void CreditBallistaProjectile(RangedSiegeWeapon weapon, Agent helmsman) =>
            _ballistaLastShooter.SetValue(weapon, helmsman);
#endif

        internal static bool BallistaAvailable(RangedSiegeWeapon weapon) =>
            weapon != null && !weapon.IsDisabled && !weapon.IsDestroyed && !weapon.IsDeactivated;

        internal static bool CanReplaceBallistaGunner(Agent gunner, Agent actor) =>
            gunner?.IsActive() == true && gunner.MissionPeer == null && !ReferenceEquals(gunner, actor) &&
            actor?.Team != null && ReferenceEquals(gunner.Team, actor.Team);
    }
}
