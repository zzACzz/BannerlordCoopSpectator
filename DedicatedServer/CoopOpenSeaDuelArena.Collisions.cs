using System;
using System.Globalization;
using System.Linq;
using CoopSpectator.Infrastructure;
using HarmonyLib;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.DedicatedServer
{
    internal sealed partial class CoopOpenSeaDuelArena
    {
        // Measures whether the server registers hull collisions and rams at all.
        // The original applies this damage on the mission tick and limits it to
        // one application per two seconds for each pair of ships, so one log
        // line per application stays rare.
        private void InstallCollisionDamageTrace(Harmony harmony)
        {
            var deal = AccessTools.DeclaredMethod(_controls.ShipType, "DealCollisionDamage",
                new[] { _controls.ShipType, typeof(bool), typeof(Vec3), typeof(float) });
            if (deal?.ReturnType != typeof(void))
                throw new MissingMethodException(_controls.ShipType.FullName, "DealCollisionDamage");
            harmony.Patch(deal,
                prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(BeforeCollisionDamage)),
                postfix: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(AfterCollisionDamage)));
        }

        private static void BeforeCollisionDamage(MissionObject __instance, out float __state)
        {
            var target = OwnedDeployment(Mission.Current)?._fleet
                .FirstOrDefault(candidate => ReferenceEquals(candidate.Root, __instance));
            __state = target?.Origin.HitPoints ?? float.NaN;
        }

        private static void AfterCollisionDamage(MissionObject __instance, MissionObject hitterShip,
            bool isRamDamage, float damage, float __state)
        {
            if (float.IsNaN(__state)) return;
            var arena = OwnedDeployment(Mission.Current);
            var target = arena?._fleet.FirstOrDefault(candidate => ReferenceEquals(candidate.Root, __instance));
            if (target == null) return;
            var hitter = hitterShip == null ? null :
                arena._fleet.FirstOrDefault(candidate => ReferenceEquals(candidate.Root, hitterShip));
            ModLogger.Info("CoopOpenSea: ship collision damage. Hitter=" +
                (hitter == null ? "none" : hitter.Side + ":" + hitter.Slot + ":" + hitter.Captured.HullId) +
                " Target=" + target.Side + ":" + target.Slot + ":" + target.Captured.HullId +
                " Ram=" + isRamDamage +
                " Raw=" + damage.ToString("0.#", CultureInfo.InvariantCulture) +
                " Hull=" + __state.ToString("0.#", CultureInfo.InvariantCulture) + "->" +
                target.Origin.HitPoints.ToString("0.#", CultureInfo.InvariantCulture) +
                " BattleStarted=" + arena._battleStarted +
                " Time=" + arena.Mission.CurrentTime.ToString("0.0", CultureInfo.InvariantCulture) + ".");
        }

        // Clients do not simulate hulls, so they cannot hear or feel an impact
        // on their own. The original handles each sufficiently strong impact
        // here, on the mission tick, at most once per two seconds for a ship.
        private void InstallCollisionImpactPublication(Harmony harmony)
        {
            Type logic = _naval.GetType(Logics + "ShipCollisionOutcomeLogic", true);
            var handle = AccessTools.DeclaredMethod(logic, "HandleAgentActions",
                new[] { _controls.ShipType, typeof(Vec3), typeof(Vec2), typeof(float) });
            if (handle?.ReturnType != typeof(void))
                throw new MissingMethodException(logic.FullName, "HandleAgentActions");
            harmony.Patch(handle, prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(PublishCollisionImpact)));
        }

        private static void PublishCollisionImpact(MissionObject ship, Vec3 collisionGlobalPosition, float impactFactor)
        {
            var arena = OwnedDeployment(Mission.Current);
            if (arena?._battleStarted != true || arena._resultPublished || ship == null) return;
            var target = arena._fleet.FirstOrDefault(candidate => ReferenceEquals(candidate.Root, ship));
            if (!arena.IsLiveFleetShip(target) || target.CollisionImpactSequence == int.MaxValue) return;
            var localPosition = ship.GameEntity.GetGlobalFrame().TransformToLocal(collisionGlobalPosition);
            var impact = new CoopOpenSeaCollisionImpact {
                Sequence = target.CollisionImpactSequence + 1,
                LocalPosition = new[] { localPosition.x, localPosition.y, localPosition.z },
                Force = Math.Min(impactFactor, CoopOpenSeaCollisionImpact.MaxForce)
            };
            if (!impact.IsValid()) return;
            target.CollisionImpactSequence = impact.Sequence;
            if (target.CollisionImpacts.Count == 8) target.CollisionImpacts.Dequeue();
            target.CollisionImpacts.Enqueue((arena.Mission.CurrentTime, impact));
            ModLogger.Info("CoopOpenSea: ship collision impact. Ship=" + target.Side + ":" + target.Slot + ":" +
                target.Captured.HullId + " Force=" + impactFactor.ToString("0.##", CultureInfo.InvariantCulture) +
                " Time=" + arena.Mission.CurrentTime.ToString("0.0", CultureInfo.InvariantCulture) + ".");
        }
    }
}
