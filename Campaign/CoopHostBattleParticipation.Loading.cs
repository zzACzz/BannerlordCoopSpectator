using HarmonyLib;
using TaleWorlds.Engine;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View.Screens;
using TaleWorlds.ScreenSystem;

namespace CoopSpectator.Campaign
{
#if HAS_GAMEMODE
    internal static partial class CoopHostBattleParticipation
    {
        // Main-thread presentation ownership only. Never suppress loading changes
        // in an unrelated campaign, manual multiplayer join or recovery process.
        private static bool HoldsLoading => Enabled && _current?.LoadingHeld == true;

        private sealed partial class Transition
        {
            internal bool LoadingHeld;
            private Mission _presentedMission;
            private bool _missionScreenEnding;

            private void HoldLoading()
            {
                if (LoadingHeld) return;
                LoadingHeld = true;
                LoadingWindow.EnableGlobalLoadingWindow();
            }

            private void ReleaseLoading()
            {
                if (!LoadingHeld) return;
                LoadingHeld = false; // Permit the original manager and native notifications.
                LoadingWindow.DisableGlobalLoadingWindow();
            }

            private void UpdateLoadingPresentation()
            {
                if (_contract.Phase != Infrastructure.CoopHostBattlePhase.InBattle)
                {
                    HoldLoading();
                    return;
                }
                // Peer/instance admission alone does not mean the scene renders.
                // Use the original mission screen's render-start acknowledgement.
                if (!_missionScreenEnding && _join?.Connected == true &&
                    ScreenManager.TopScreen is MissionScreen screen &&
                    ReferenceEquals(screen.Mission, Mission.Current) && screen.MissionLoadingWindowDisabled())
                {
                    _presentedMission = screen.Mission;
                    ReleaseLoading();
                }
            }

            internal void BeforeMissionScreenFinalizes(MissionScreen screen)
            {
                if (_presentedMission == null || !ReferenceEquals(screen.Mission, _presentedMission) || Held) return;
                _missionScreenEnding = true;
                _presentedMission = null;
                // Run before the stock screen enables loading and the next lobby
                // can disable it, even if no application tick occurs in between.
                HoldLoading();
            }
        }

        [HarmonyPatch(typeof(LoadingWindow), nameof(LoadingWindow.DisableGlobalLoadingWindow))]
        private static class LoadingDisablePatch
        {
            private static bool Prefix() => !HoldsLoading;
        }

        [HarmonyPatch(typeof(MissionScreen), "OnFinalize")]
        private static class MissionScreenFinalizingPatch
        {
            private static void Prefix(MissionScreen __instance)
            {
                if (Enabled) _current?.BeforeMissionScreenFinalizes(__instance);
            }
        }
    }
#endif
}
