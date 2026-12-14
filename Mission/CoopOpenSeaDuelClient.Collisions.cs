#if !COOPSPECTATOR_DEDICATED
using System;
using CoopSpectator.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.MissionBehaviors
{
    // The server simulates the hulls and reports each strong impact. The
    // original plays the sound and shakes the camera in the process that
    // simulates, so the replica side repeats both from the reported impact.
    internal sealed partial class CoopOpenSeaDuelClient
    {
        private const float CollisionShakeSeconds = 2f;
        private int _collisionSound = int.MinValue;
        private float _collisionSoundAt = float.MinValue;
        private Vec3 _collisionSoundPosition;
        private float _collisionShakeStart;
        private float _collisionShakeClock;
        private float _collisionShakeIntensity;
        private Vec2 _collisionShakeVelocity;

        private void PresentReplicaCollisionImpacts(ClientShip ship, CoopOpenSeaShipVisualState state)
        {
            foreach (var impact in state.CollisionImpacts)
            {
                if (impact.Sequence <= ship.LastCollisionImpact) continue;
                ship.LastCollisionImpact = impact.Sequence;
                if (ship.Entity == null) continue;
                float now = Mission.CurrentTime;
                Vec3 position = ship.Entity.GetGlobalFrame().TransformToParent(
                    new Vec3(impact.LocalPosition[0], impact.LocalPosition[1], impact.LocalPosition[2]));
                // Both hulls report the same contact; the original plays one sound for it.
                if (now - _collisionSoundAt > 0.5f || position.DistanceSquared(_collisionSoundPosition) > 400f)
                {
                    if (_collisionSound == int.MinValue)
                        _collisionSound = SoundManager.GetEventGlobalIndex("event:/physics/vessel/ship_ramming");
                    var force = new SoundEventParameter("Force", Math.Min(impact.Force * 0.1f, 0.5f));
                    MBSoundEvent.PlaySound(_collisionSound, ref force, position);
                    _collisionSoundAt = now;
                    _collisionSoundPosition = position;
                }
                if (!MainAgentStandsOn(ship)) continue;
                var heading = new Vec2(state.Kinematics[0], state.Kinematics[1]);
                heading.Normalize();
                _collisionShakeStart = now;
                _collisionShakeClock = 0f;
                _collisionShakeIntensity = MathF.Clamp(impact.Force * 0.3f, 1f, 3f);
                _collisionShakeVelocity = heading * impact.Force * 0.5f;
            }
        }

        // Replica crews are not tracked per deck here; the hull's own extent is enough
        // to tell whose deck the local hero stands on.
        private bool MainAgentStandsOn(ClientShip ship)
        {
            Agent hero = Mission.MainAgent;
            if (hero?.IsActive() != true) return false;
            Vec3 local = ship.Entity.GetGlobalFrame().TransformToLocal(hero.Position);
            return Math.Abs(local.x) <= 6f && Math.Abs(local.y) <= 30f && Math.Abs(local.z) <= 15f;
        }

        // Same curve as the original collision outcome logic.
        private void TickCollisionShake(float dt)
        {
            if (!(_collisionShakeStart > 0f)) return;
            float elapsed = Mission.CurrentTime - _collisionShakeStart;
            if (elapsed >= 0f && elapsed < CollisionShakeSeconds)
            {
                float phase = elapsed / CollisionShakeSeconds;
                float decay = 1f - MathF.Pow(phase, 0.4f);
                float offset = decay * _collisionShakeIntensity * 0.6f;
                float rotation = offset * 0.02f;
                _collisionShakeClock += dt * 15f * decay;
                if (offset <= 0f) return;
                Vec3 noise = MBPerlin.NoiseVec3(_collisionShakeClock);
                float push = 9.821568f * phase - 32.17632f * phase * phase + 41.68837f * phase * phase * phase -
                    25.76999f * phase * phase * phase * phase + 6.436929f * phase * phase * phase * phase * phase;
                Mission.SetCustomCameraLocalOffset2(new Vec3(noise.x * offset, 0f, noise.z * offset));
                Mission.SetCustomCameraGlobalOffset(new Vec3(_collisionShakeVelocity * push, 0f));
                Mission.SetCustomCameraLocalRotationalOffset(new Vec3(noise.x * rotation, noise.y * rotation, 0f));
                return;
            }
            _collisionShakeStart = 0f;
            Mission.SetCustomCameraLocalOffset2(Vec3.Zero);
            Mission.SetCustomCameraGlobalOffset(Vec3.Zero);
            Mission.SetCustomCameraLocalRotationalOffset(Vec3.Zero);
        }
    }
}
#endif
