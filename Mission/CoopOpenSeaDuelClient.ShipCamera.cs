#if !COOPSPECTATOR_DEDICATED
using System;
using System.Linq;
using System.Reflection;
using CoopSpectator.GameMode;
using CoopSpectator.Infrastructure;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.MissionBehaviors
{
    internal sealed partial class CoopOpenSeaDuelClient
    {
        // The original ship view remembers the helm, and the ballista aimed from a ship,
        // that the local fighter took, and drives the ship camera while it remembers it.
        // It forgets them only when it sees that fighter leave the station as the main
        // agent. A client takes main-agent status from a killed fighter before the
        // fighter leaves its station, and a fighter handed to AI or left for another one
        // stays at the helm, so the ship camera stayed for the next fighter. This releases
        // the station the way the original view does once the main agent no longer uses it.
        private MissionBehavior _shipControlView;
        private PropertyInfo _viewHelm, _viewHelmBallista, _viewAimedBallista;
        private MethodInfo _shipBallistaMode;
        private float _nextShipControlViewSearch;
        private bool _shipCameraReleaseFailed;

        private void ReleaseStaleShipCamera()
        {
            if (_shipCameraReleaseFailed || !GameNetwork.IsClient) return;
            try
            {
                if (_shipControlView == null && !FindShipControlView()) return;
                var main = Mission.MainAgent;
                var used = main?.IsActive() == true ? main.CurrentlyUsedGameObject as StandingPoint : null;

                if (_viewHelm.GetValue(_shipControlView) is UsableMachine helm &&
                    (used == null || !helm.StandingPoints.Contains(used)))
                {
                    (_viewHelmBallista.GetValue(_shipControlView) as RangedSiegeWeapon)?.SetPlayerForceUse(false);
                    _viewHelm.SetValue(_shipControlView, null);
                    _viewHelmBallista.SetValue(_shipControlView, null);
                    Mission.SetListenerAndAttenuationPosBlendFactor(0f);
                    ModLogger.Info("CoopOpenSea: released the ship camera of a helm the local fighter no longer holds. Agent=" +
                        (main?.Index ?? -1));
                }

                if (_viewAimedBallista.GetValue(_shipControlView) is RangedSiegeWeapon ballista &&
                    (used == null || !ballista.StandingPoints.Contains(used)))
                {
                    var ship = _ships.FirstOrDefault(candidate => candidate.Root != null &&
                        ReferenceEquals(_controls.Ballista(candidate.Root), ballista));
                    if (ship != null) _shipBallistaMode.Invoke(ship.Root, new object[] { false });
                    _viewAimedBallista.SetValue(_shipControlView, null);
                    ModLogger.Info("CoopOpenSea: released the ballista camera of a ship the local fighter no longer aims from. Agent=" +
                        (main?.Index ?? -1));
                }
            }
            catch (Exception ex)
            {
                _shipCameraReleaseFailed = true;
                ModLogger.Error("CoopOpenSea: the original ship camera could not be released; it may stay after the fighter leaves the helm.", ex);
            }
        }

        private bool FindShipControlView()
        {
            if (Mission.CurrentTime < _nextShipControlViewSearch) return false;
            _nextShipControlViewSearch = Mission.CurrentTime + 1f;
            var viewType = CoopOpenSeaClientViews.ResolveLoadedType("NavalDLC.View.MissionViews.MissionShipControlView, NavalDLC.View");
            var view = Mission.MissionBehaviors.FirstOrDefault(viewType.IsInstanceOfType);
            if (view == null) return false;

            const BindingFlags instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var helm = viewType.GetProperty("ControllerMachine", instance);
            var helmBallista = viewType.GetProperty("RangedSiegeWeapon", instance);
            var aimedBallista = viewType.GetProperty("DirectlyControlledRangedSiegeWeapon", instance);
            var mode = _controls.ShipType.GetMethod("OnSetRangedWeaponControlMode", new[] { typeof(bool) });
            if (helm?.SetMethod == null || !typeof(UsableMachine).IsAssignableFrom(helm.PropertyType) ||
                helmBallista?.SetMethod == null || helmBallista.PropertyType != typeof(RangedSiegeWeapon) ||
                aimedBallista?.SetMethod == null || aimedBallista.PropertyType != typeof(RangedSiegeWeapon) || mode == null)
                throw new MissingMemberException("The original ship control view contract differs.");
            _viewHelm = helm;
            _viewHelmBallista = helmBallista;
            _viewAimedBallista = aimedBallista;
            _shipBallistaMode = mode;
            _shipControlView = view;
            return true;
        }
    }
}
#endif
