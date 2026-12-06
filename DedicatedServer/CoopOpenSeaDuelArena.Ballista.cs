using System;
using System.Collections.Generic;
using System.Linq;
using CoopSpectator.Infrastructure;
using CoopSpectator.Network.Messages;
using HarmonyLib;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.DedicatedServer
{
    internal sealed partial class CoopOpenSeaDuelArena
    {
        private readonly Dictionary<RangedSiegeWeapon, Agent> _helmBallistaShots = new Dictionary<RangedSiegeWeapon, Agent>();

        private void InstallHullFireImpactPublication(Harmony harmony)
        {
            var hit = AccessTools.DeclaredMethod(_controls.ShipType, "OnHit", new[] {
                typeof(Agent), typeof(int), typeof(Vec3), typeof(Vec3), typeof(MissionWeapon).MakeByRefType(),
                typeof(int), typeof(TaleWorlds.Engine.ScriptComponentBehavior), typeof(bool).MakeByRefType(),
                typeof(float).MakeByRefType(), typeof(float).MakeByRefType(), typeof(float).MakeByRefType()
            });
            if (hit?.ReturnType != typeof(bool)) throw new MissingMethodException(_controls.ShipType.FullName, "OnHit");
            harmony.Patch(hit,
                prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(BeforeHullFireImpact)),
                postfix: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(AfterHullFireImpact)));
        }

        private static void BeforeHullFireImpact(MissionObject __instance, out bool __state)
        {
            var arena = OwnedDeployment(Mission.Current);
            __state = arena?._battleStarted == true && !arena._resultPublished &&
                arena._controls.HullFireHitPoints(__instance) > 0f;
        }

        private static void AfterHullFireImpact(MissionObject __instance, Vec3 impactPosition, bool reportDamage,
            float fireDamage, float modifiedFireDamage, bool __state)
        {
            if (!ReportsHullFireImpact(__state, reportDamage, fireDamage, modifiedFireDamage)) return;
            var arena = OwnedDeployment(Mission.Current);
            if (arena?._battleStarted != true || arena._resultPublished) return;
            var ship = arena._fleet.FirstOrDefault(candidate => ReferenceEquals(candidate.Root, __instance));
            if (!arena.IsLiveFleetShip(ship) || ship.FireImpactSequence == int.MaxValue) return;
            var localPosition = __instance.GameEntity.GetGlobalFrame().TransformToLocal(impactPosition);
            var hit = new CoopOpenSeaHullFireImpact {
                Sequence = ship.FireImpactSequence + 1, LocalPosition = new[] { localPosition.x, localPosition.y, localPosition.z }
            };
            if (!hit.IsValid()) return;
            ship.FireImpactSequence = hit.Sequence;
            if (ship.FireImpacts.Count == 8) ship.FireImpacts.Dequeue();
            ship.FireImpacts.Enqueue((arena.Mission.CurrentTime, hit));
        }

        // Native OnHit only applies fire damage while the hull still has fire hit points.
        private static bool ReportsHullFireImpact(bool hadFireHitPoints, bool reportDamage,
            float fireDamage, float modifiedFireDamage) =>
            hadFireHitPoints && reportDamage && fireDamage > 0f && fireDamage + modifiedFireDamage > 40f;

        private static void InstallHelmBallistaCredit(Harmony harmony)
        {
            var type = typeof(RangedSiegeWeapon);
            var shoot = AccessTools.DeclaredMethod(type, nameof(RangedSiegeWeapon.Shoot));
            var launch = AccessTools.DeclaredMethod(type, "ShootProjectile");
            if (shoot?.ReturnType != typeof(bool) || launch?.ReturnType != typeof(void) || launch.GetParameters().Length != 0)
                throw new System.MissingMethodException(type.FullName, "Shoot/ShootProjectile");
            harmony.Patch(shoot, postfix: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(ClearPreviousBallistaCredit)));
            harmony.Patch(launch, prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(ApplyHelmBallistaCredit)));
        }

        private static void ClearPreviousBallistaCredit(RangedSiegeWeapon __instance, bool __result)
        {
            if (__result) OwnedDeployment(Mission.Current)?._helmBallistaShots.Remove(__instance);
        }

        private static void ApplyHelmBallistaCredit(RangedSiegeWeapon __instance)
        {
            var arena = OwnedDeployment(Mission.Current);
            if (arena == null || !arena._helmBallistaShots.TryGetValue(__instance, out var helmsman)) return;
            arena._helmBallistaShots.Remove(__instance);

            // Native campaign credits Agent.Main at launch. The dedicated
            // mission uses the author of the accepted shot instead. Set it
            // here because a failed native Shoot attempt can reset the field.
            arena._controls.CreditBallistaProjectile(__instance, helmsman);
        }

        private bool CanManBallista(FleetShip ship, RangedSiegeWeapon weapon, Agent actor)
        {
            if (IsNativeRaid || !_battleStarted || actor?.Team == null || !IsLiveFleetShip(ship) || ship.Origin.HitPoints <= 0f ||
                !ReferenceEquals(CurrentShipFormation(ship)?.Team, actor.Team) ||
                !CoopOpenSeaNativeControls.BallistaAvailable(weapon)) return false;

            var gunner = weapon.PilotAgent;
            return gunner == null || (gunner.IsAIControlled && CoopOpenSeaNativeControls.CanReplaceBallistaGunner(gunner, actor));
        }

        internal bool ReceiveBallistaInput(NetworkCommunicator peer, CoopOpenSeaBallistaInput input)
        {
            var state = PeerState(peer);
            if (OwnedDeployment(Mission) != this || !_battleStarted || state?.ReplicasReady != true ||
                input?.IsValid() != true || input.OpeningId != Binding.OpeningId ||
                input.Sequence <= state.LastBallistaSequence) return false;

            if (!input.Aiming)
            {
                // A release can arrive after the agent has left the helm.
                foreach (var prior in _fleet)
                {
                    if (!ReferenceEquals(prior.BallistaPeer, peer) || prior.Root?.Id != input.Ship ||
                        _controls.Ballista(prior.Root)?.Id != input.Weapon) continue;
                    state.LastBallistaSequence = input.Sequence;
                    ReleaseBallista(prior);
                    return true;
                }
                return false;
            }
            var ship = FindPilotedShip(peer);
            if (ship == null || input.Ship != ship.Root.Id) return false;
            var weapon = _controls.Ballista(ship.Root);
            if (!CoopOpenSeaNativeControls.BallistaAvailable(weapon) || input.Weapon != weapon.Id) return false;
            state.LastBallistaSequence = input.Sequence;
            var gunner = weapon.PilotAgent;
            var actor = peer.ControlledAgent;
            if (!CanHelmAimBallista(gunner, actor))
                return false;

            float now = Mission.CurrentTime;
            if (!ReferenceEquals(ship.BallistaPeer, peer) || now - ship.BallistaInputAt > 0.5f)
            {
                ReleaseBallista(ship);
                _controls.SetBallistaControl(ship.Root, true);
                ship.BallistaPeer = peer;
            }
            ship.BallistaInputAt = now;
            if (ship.BallistaShot.HasValue) return !input.Fire;
            if (input.Fire && !CanFireBallista(weapon, gunner)) return false;
            weapon.AimAtRotation(input.Horizontal, input.Vertical);
            if (!input.Fire) return true;

            // AimAtRotation queues clamped input for the next weapon ticks.
            // Shoot changes the state immediately and freezes further aim.
            var target = _controls.BallistaTargetRotation(weapon);
            ship.BallistaShot = (gunner, target.Horizontal, target.Vertical, now + 0.75f);
            return FireBallistaWhenAligned(ship, weapon, gunner, actor);
        }

        private static bool CanHelmAimBallista(Agent gunner, Agent actor) =>
            gunner?.IsAIControlled == true && CoopOpenSeaNativeControls.CanReplaceBallistaGunner(gunner, actor);

        private void UpdateBallista(FleetShip ship)
        {
            var peer = ship.BallistaPeer;
            if (peer == null) return;
            var actor = RemoteHelmActor(peer);
            if (!_battleStarted || Mission.CurrentTime - ship.BallistaInputAt > 0.5f ||
                !IsCurrentPilot(ship, actor))
            {
                ReleaseBallista(ship);
                return;
            }
            var weapon = _controls.Ballista(ship.Root);
            if (!CoopOpenSeaNativeControls.BallistaAvailable(weapon) ||
                !CanHelmAimBallista(weapon.PilotAgent, actor))
            {
                ReleaseBallista(ship);
                return;
            }
            if (ship.BallistaShot.HasValue) FireBallistaWhenAligned(ship, weapon, weapon.PilotAgent, actor);
        }

        private bool FireBallistaWhenAligned(FleetShip ship, RangedSiegeWeapon weapon, Agent gunner, Agent helmsman)
        {
            var shot = ship.BallistaShot.Value;
            if (Mission.CurrentTime >= shot.ExpiresAt || !ReferenceEquals(gunner, shot.Gunner) || !CanFireBallista(weapon, gunner))
            {
                ship.BallistaShot = null;
                return false;
            }
            var rotation = _controls.BallistaRotation(weapon);
            const float tolerance = 0.01f;
            if (!(MathF.Abs(MBMath.GetSmallestDifferenceBetweenTwoAngles(rotation.Horizontal, shot.Horizontal)) <= tolerance &&
                MathF.Abs(MBMath.GetSmallestDifferenceBetweenTwoAngles(rotation.Vertical, shot.Vertical)) <= tolerance))
                return true;
            ship.BallistaShot = null;
            if (helmsman == null || !weapon.Shoot()) return false;
            _helmBallistaShots[weapon] = helmsman;
            return true;
        }

        // Idle includes the loaded bolt. AmmoCount only counts spares.
        private static bool CanFireBallista(RangedSiegeWeapon weapon, Agent gunner) =>
            weapon.State == RangedSiegeWeapon.WeaponState.Idle && !gunner.IsInBeingStruckAction;

        private void ReleaseBallista(FleetShip ship)
        {
            ship.BallistaShot = null;
            if (ship.BallistaPeer == null) return;
            ship.BallistaPeer = null;
            if (IsLiveFleetShip(ship)) _controls.SetBallistaControl(ship.Root, false);
        }
    }
}
