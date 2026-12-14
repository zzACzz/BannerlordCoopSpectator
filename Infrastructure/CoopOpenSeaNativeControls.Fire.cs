using System;
using System.Reflection;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.Infrastructure
{
    internal sealed partial class CoopOpenSeaNativeControls
    {
        private PropertyInfo _fireHitPoints, _maxFireHitPoints;
        private MethodInfo _isSailBurning, _startSailFire, _startHullFire, _registerHullFireImpact;
        private FieldInfo _hullFireStarted;
        private Type _burningSystem;

        private void InitializeFirePresentation(Assembly naval)
        {
            _fireHitPoints = ShipType.GetProperty("FireHitPoints");
            _maxFireHitPoints = ShipType.GetProperty("MaxFireHealth");
            _burningSystem = naval.GetType("ShipBurningSystem", true);
            _startHullFire = _burningSystem.GetMethod("StartFire", Type.EmptyTypes);
            _registerHullFireImpact = _burningSystem.GetMethod("RegisterBlow", new[] { typeof(Vec3) });
            _hullFireStarted = _burningSystem.GetField("_fireStarted", BindingFlags.Instance | BindingFlags.NonPublic);
            var sail = naval.GetType("NavalDLC.Missions.ShipActuators.MissionSail", true);
            _isSailBurning = sail.GetMethod("IsBurning", Type.EmptyTypes);
            _startSailFire = sail.GetMethod("StartFire", Type.EmptyTypes);
            if (_fireHitPoints?.PropertyType != typeof(float) || _maxFireHitPoints?.PropertyType != typeof(float) ||
                _startHullFire?.ReturnType != typeof(void) ||
                _hullFireStarted?.FieldType != typeof(bool) || _isSailBurning?.ReturnType != typeof(bool) ||
                _startSailFire?.ReturnType != typeof(void) || _registerHullFireImpact?.ReturnType != typeof(void))
                throw new MissingMemberException("The original naval fire presentation contract differs.");
        }

        internal float HullFireHitPoints(MissionObject ship) => (float)_fireHitPoints.GetValue(ship);

        private bool IsHullBurning(MissionObject ship) => HullFireHitPoints(ship) <= 0f;

        // Zero exactly when the original treats the hull as burning.
        private float HullFireHealth(MissionObject ship)
        {
            float current = HullFireHitPoints(ship);
            if (!(current > 0f)) return 0f;
            float maximum = (float)_maxFireHitPoints.GetValue(ship);
            return maximum > current ? Math.Max(current / maximum, float.Epsilon) : 1f;
        }

        private bool AreSailsIgnited(MissionObject[] sails)
        {
            foreach (var sail in sails)
                if ((bool)_isSailBurning.Invoke(sail, null)) return true;
            return false;
        }

#if !COOPSPECTATOR_DEDICATED
        internal void ApplyReplicaHullFire(MissionObject ship)
        {
            var system = FindHullFire(ship.GameEntity);
            if (system != null && !(bool)_hullFireStarted.GetValue(system))
                _startHullFire.Invoke(system, null);
        }

        internal void ApplyReplicaHullFireImpact(MissionObject ship, CoopOpenSeaHullFireImpact impact)
        {
            var system = FindHullFire(ship.GameEntity);
            if (system == null) return;
            var frame = ship.GameEntity.GetGlobalFrame();
            _registerHullFireImpact.Invoke(system, new object[] { frame.TransformToParent(Vector(impact.LocalPosition)) });
        }

        internal void ApplyReplicaSailFire(MissionObject[] sails, CoopOpenSeaSailVisualState[] poses)
        {
            for (int index = 0; index < sails.Length; index++)
            {
                var sail = sails[index];
                if ((bool)_isSailBurning.Invoke(sail, null)) continue;
                // Native StartFire selects the folded or unfurled material once.
                // Use the admitted pose before the next visual frame tick.
                _visualEnabled.SetValue(_sailVisual.GetValue(sail), poses[index].Target > 0.5f);
                _startSailFire.Invoke(sail, null);
            }
        }

        private ScriptComponentBehavior FindHullFire(WeakGameEntity entity)
        {
            if (!entity.IsValid) return null;
            foreach (var script in entity.GetScriptComponents())
                if (_burningSystem.IsInstanceOfType(script)) return script;
            foreach (var child in entity.GetChildren())
            {
                var system = FindHullFire(child);
                if (system != null) return system;
            }
            return null;
        }
#endif
    }
}
