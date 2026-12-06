using System;
using System.Reflection;
using CoopSpectator.Infrastructure.Hideout;
using CoopSpectator.MissionBehaviors;
using HarmonyLib;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.Patches
{
    /// <summary>
    /// Keeps native lobby death bookkeeping available when an owned co-op spawning
    /// controller deliberately replaces the stock SpawnComponent. The period is
    /// bookkeeping only; this guard never creates or respawns an agent.
    /// </summary>
    public static class CoopMissionLobbySpawnPeriodGuardPatch
    {
        private static readonly object ApplyLock = new object();
        private static bool _applied;

        public static void Apply(Harmony harmony)
        {
            if (harmony == null)
                throw new ArgumentNullException(nameof(harmony));

            lock (ApplyLock)
            {
                if (_applied)
                    return;

                MethodInfo target = AccessTools.Method(
                    typeof(MissionLobbyComponent),
                    nameof(MissionLobbyComponent.GetSpawnPeriodDurationForPeer),
                    new[] { typeof(MissionPeer) });
                MethodInfo prefix = AccessTools.Method(
                    typeof(CoopMissionLobbySpawnPeriodGuardPatch),
                    nameof(MissionLobbyComponent_GetSpawnPeriodDurationForPeer_Prefix));
                if (target == null || prefix == null)
                {
                    throw new MissingMethodException(
                        "Unable to resolve the owned co-op spawn-period guard target.");
                }

                harmony.Patch(target, prefix: new HarmonyMethod(prefix));
                _applied = true;
            }
        }

        private static bool MissionLobbyComponent_GetSpawnPeriodDurationForPeer_Prefix(
            ref int __result)
        {
            Mission mission = Mission.Current;
            bool hasIsolatedHideoutController =
                mission?.GetMissionBehavior<CoopExactCampaignHideoutMissionController>() != null;
            bool hasSpawnComponent = mission?.GetMissionBehavior<SpawnComponent>() != null;
            bool hasOwnedSpawnController =
                mission?.GetMissionBehavior<CoopMissionSpawnLogic>() != null ||
                mission?.GetMissionBehavior<CoopTournamentArena>() != null;
#if COOPSPECTATOR_DEDICATED
            hasOwnedSpawnController |=
                mission?.GetMissionBehavior<DedicatedServer.CoopOpenSeaDuelArena>() != null;
#endif
            bool useOwnedSpawnPeriod = GameNetwork.IsServer && hasOwnedSpawnController && !hasSpawnComponent;
            if (!useOwnedSpawnPeriod && !CoopHideoutAmbushContract.ShouldUseMissingSpawnComponentFallback(
                    GameNetwork.IsServer,
                    hasIsolatedHideoutController,
                    hasSpawnComponent))
            {
                return true;
            }

            __result = 0;
            return false;
        }
    }
}
