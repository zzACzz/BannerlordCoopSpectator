using System;
using System.Reflection;
using CoopSpectator.GameMode;
using CoopSpectator.Infrastructure;
using CoopSpectator.MissionBehaviors;
using CoopSpectator.UI;
using HarmonyLib;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.Patches
{
    /// <summary>
    /// Suppresses the native Battle/TDM round countdown and warmup banner in the
    /// multiplayer HUD when a coop battle-map runtime is active. This keeps the
    /// rest of the native HUD alive while removing misleading round/timer UI.
    /// </summary>
    public static class BattleMapHudSuppressionPatch
    {
        private const string HudVmTypeName = "TaleWorlds.MountAndBlade.Multiplayer.ViewModelCollection.HUDExtensions.MissionMultiplayerHUDExtensionVM";
        private static readonly BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static string _lastSuppressionLogKey = string.Empty;
        private static string _lastBannerSuppressionLogKey = string.Empty;
        private static string _lastBannerLayoutFailureLogKey = string.Empty;
        private static bool _gauntletLayerLoadMoviePatchApplied;

        private static Type _hudVmType;
        private static FieldInfo _missionField;
        private static PropertyInfo _isRoundCountdownAvailableProperty;
        private static PropertyInfo _isRoundCountdownSuspendedProperty;
        private static PropertyInfo _remainingRoundTimeProperty;
        private static PropertyInfo _warnRemainingTimeProperty;
        private static PropertyInfo _isInWarmupProperty;
        private static PropertyInfo _warmupInfoTextProperty;
        private static PropertyInfo _isGeneralWarningCountdownActiveProperty;
        private static PropertyInfo _generalWarningCountdownProperty;
        private static PropertyInfo _showTeamHeaderProperty;
        private static PropertyInfo _showPowerLevelsProperty;
        private static PropertyInfo _showCommanderInfoProperty;

        public static void Apply(Harmony harmony)
        {
            try
            {
                _hudVmType = AccessTools.TypeByName(HudVmTypeName);
                TryPatchGauntletLayerLoadMovie(harmony);
                if (_hudVmType == null)
                {
                    ModLogger.Info("BattleMapHudSuppressionPatch: MissionMultiplayerHUDExtensionVM type not found. Skip.");
                    return;
                }

                CacheMembers();

                MethodBase constructor = AccessTools.Constructor(_hudVmType, new[] { typeof(Mission) });
                MethodInfo refreshValues = AccessTools.Method(_hudVmType, "RefreshValues");
                MethodInfo tick = AccessTools.Method(_hudVmType, "Tick", new[] { typeof(float) });

                MethodInfo constructorPostfix = typeof(BattleMapHudSuppressionPatch).GetMethod(
                    nameof(MissionMultiplayerHudExtensionVM_Constructor_Postfix),
                    BindingFlags.Static | BindingFlags.NonPublic);
                MethodInfo refreshValuesPostfix = typeof(BattleMapHudSuppressionPatch).GetMethod(
                    nameof(MissionMultiplayerHudExtensionVM_RefreshValues_Postfix),
                    BindingFlags.Static | BindingFlags.NonPublic);
                MethodInfo tickPostfix = typeof(BattleMapHudSuppressionPatch).GetMethod(
                    nameof(MissionMultiplayerHudExtensionVM_Tick_Postfix),
                    BindingFlags.Static | BindingFlags.NonPublic);

                if (constructor != null && constructorPostfix != null)
                {
                    harmony.Patch(constructor, postfix: new HarmonyMethod(constructorPostfix));
                    ModLogger.Info("BattleMapHudSuppressionPatch: postfix applied to MissionMultiplayerHUDExtensionVM ctor(Mission).");
                }
                else
                {
                    ModLogger.Info("BattleMapHudSuppressionPatch: ctor(Mission) not found on MissionMultiplayerHUDExtensionVM. Skip.");
                }

                if (refreshValues != null && refreshValuesPostfix != null)
                {
                    harmony.Patch(refreshValues, postfix: new HarmonyMethod(refreshValuesPostfix));
                    ModLogger.Info("BattleMapHudSuppressionPatch: postfix applied to MissionMultiplayerHUDExtensionVM.RefreshValues.");
                }
                else
                {
                    ModLogger.Info("BattleMapHudSuppressionPatch: RefreshValues not found on MissionMultiplayerHUDExtensionVM. Skip.");
                }

                if (tick != null && tickPostfix != null)
                {
                    harmony.Patch(tick, postfix: new HarmonyMethod(tickPostfix));
                    ModLogger.Info("BattleMapHudSuppressionPatch: postfix applied to MissionMultiplayerHUDExtensionVM.Tick(float).");
                }
                else
                {
                    ModLogger.Info("BattleMapHudSuppressionPatch: Tick(float) not found on MissionMultiplayerHUDExtensionVM. Skip.");
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error("BattleMapHudSuppressionPatch.Apply failed.", ex);
            }
        }

        private static void TryPatchGauntletLayerLoadMovie(Harmony harmony)
        {
            if (_gauntletLayerLoadMoviePatchApplied || harmony == null)
                return;

            MethodInfo loadMovie = AccessTools.Method(
                typeof(GauntletLayer),
                nameof(GauntletLayer.LoadMovie),
                new[] { typeof(string), typeof(ViewModel) });

            MethodInfo postfix = typeof(BattleMapHudSuppressionPatch).GetMethod(
                nameof(GauntletLayer_LoadMovie_Postfix),
                BindingFlags.Static | BindingFlags.NonPublic);
            if (loadMovie == null || postfix == null)
            {
                ModLogger.Info("BattleMapHudSuppressionPatch: GauntletLayer.LoadMovie(string, ViewModel) not found. Native team-banner suppression skipped.");
                return;
            }

            harmony.Patch(loadMovie, postfix: new HarmonyMethod(postfix));
            _gauntletLayerLoadMoviePatchApplied = true;
            ModLogger.Info("BattleMapHudSuppressionPatch: postfix applied to GauntletLayer.LoadMovie(string, ViewModel).");
        }

        private static void CacheMembers()
        {
            if (_hudVmType == null)
                return;

            _missionField = _hudVmType.GetField("_mission", InstanceFlags);
            _isRoundCountdownAvailableProperty = _hudVmType.GetProperty("IsRoundCountdownAvailable", InstanceFlags);
            _isRoundCountdownSuspendedProperty = _hudVmType.GetProperty("IsRoundCountdownSuspended", InstanceFlags);
            _remainingRoundTimeProperty = _hudVmType.GetProperty("RemainingRoundTime", InstanceFlags);
            _warnRemainingTimeProperty = _hudVmType.GetProperty("WarnRemainingTime", InstanceFlags);
            _isInWarmupProperty = _hudVmType.GetProperty("IsInWarmup", InstanceFlags);
            _warmupInfoTextProperty = _hudVmType.GetProperty("WarmupInfoText", InstanceFlags);
            _isGeneralWarningCountdownActiveProperty = _hudVmType.GetProperty("IsGeneralWarningCountdownActive", InstanceFlags);
            _generalWarningCountdownProperty = _hudVmType.GetProperty("GeneralWarningCountdown", InstanceFlags);
            _showTeamHeaderProperty = _hudVmType.GetProperty("ShowTeamHeader", InstanceFlags);
            _showPowerLevelsProperty = _hudVmType.GetProperty("ShowPowerLevels", InstanceFlags);
            _showCommanderInfoProperty = _hudVmType.GetProperty("ShowCommanderInfo", InstanceFlags);
        }

        private static void MissionMultiplayerHudExtensionVM_Constructor_Postfix(object __instance)
        {
            TryApplySuppression(__instance, "ctor");
        }

        private static void MissionMultiplayerHudExtensionVM_RefreshValues_Postfix(object __instance)
        {
            TryApplySuppression(__instance, "refresh-values");
        }

        private static void MissionMultiplayerHudExtensionVM_Tick_Postfix(object __instance, float dt)
        {
            TryApplySuppression(__instance, "tick");
        }

        private static void GauntletLayer_LoadMovie_Postfix(
            string movieName,
            ViewModel dataSource,
            GauntletMovieIdentifier __result)
        {
            try
            {
                Mission mission = ResolveMission(dataSource);
                bool isNativeHudViewModel =
                    dataSource != null &&
                    string.Equals(
                        dataSource.GetType().FullName,
                        HudVmTypeName,
                        StringComparison.Ordinal);
                bool isCoopBattlePowerMission =
                    mission?.GetMissionBehavior<CoopBattlePowerNetworkController>() != null;
                if (!CoopMultiplayerHudContract.ShouldSuppressNativeTeamBanners(
                        movieName,
                        isNativeHudViewModel,
                        isCoopBattlePowerMission))
                {
                    return;
                }

                CoopBattlePowerScoreView powerView = mission.GetMissionBehavior<CoopBattlePowerScoreView>();
                if (powerView?.ReplacesNativeBattleHeader == true)
                {
                    BindNativeBattleHeader(powerView, dataSource, mission);
                    return;
                }

                TryHideNativeTeamBannerWidgets(__result, mission);
            }
            catch (Exception ex)
            {
                ModLogger.Info(
                    "BattleMapHudSuppressionPatch: native team-banner suppression failed: " +
                    ex.GetType().Name + ":" + ex.Message + ".");
            }
        }

        private static void BindNativeBattleHeader(
            CoopBattlePowerScoreView powerView,
            ViewModel dataSource,
            Mission mission)
        {
            // HUDExtension binds these independently. They control the top
            // team header, the stock power bar, and the multiplayer morale row.
            Action<bool> setHeader = CreateVisibilityBinding(_showTeamHeaderProperty, dataSource);
            Action<bool> setPower = CreateVisibilityBinding(_showPowerLevelsProperty, dataSource);
            Action<bool> setCommanderInfo = CreateVisibilityBinding(_showCommanderInfoProperty, dataSource);
            if (setHeader == null || setPower == null || setCommanderInfo == null)
            {
                LogBannerLayoutFailureOnce(mission);
                return;
            }

            powerView.BindNativeBattleHeader(replaced =>
            {
                setHeader(replaced);
                setPower(replaced);
                setCommanderInfo(replaced);
            });
        }

        private static Action<bool> CreateVisibilityBinding(PropertyInfo property, ViewModel dataSource)
        {
            MethodInfo getter = property?.GetGetMethod();
            MethodInfo setter = property?.GetSetMethod();
            if (property?.PropertyType != typeof(bool) || getter == null || setter == null)
                return null;

            var read = (Func<bool>)getter.CreateDelegate(typeof(Func<bool>), dataSource);
            var write = (Action<bool>)setter.CreateDelegate(typeof(Action<bool>), dataSource);
            bool replaced = false;
            bool restoreVisible = false;
            return replace =>
            {
                bool visible = read();
                if (replace)
                {
                    // Native peer/representative setup can enable a row after
                    // the replacement starts. Remember that before hiding it.
                    restoreVisible = visible || (replaced && restoreVisible);
                    replaced = true;
                    if (visible)
                        write(false);
                }
                else if (replaced)
                {
                    replaced = false;
                    if (!visible && restoreVisible)
                        write(true);
                }
            };
        }

        private static void TryHideNativeTeamBannerWidgets(GauntletMovieIdentifier movieIdentifier, Mission mission)
        {
            object movie = GetPropertyValue(movieIdentifier, "Movie");
            Widget rootWidget = GetPropertyValue(movie, "RootWidget") as Widget;
            Widget headerWidget = rootWidget?.GetChild(0);
            Widget allyBannerWidget = headerWidget?.GetChild(1);
            Widget enemyBannerWidget = headerWidget?.GetChild(3);

            bool layoutMatches =
                headerWidget is ListPanel &&
                CoopMultiplayerHudContract.IsExpectedNativeTeamBannerLayout(
                    headerIsListPanel: true,
                    headerChildCount: headerWidget.ChildCount,
                    allyBannerChildCount: allyBannerWidget?.ChildCount ?? -1,
                    allyBannerWidth: allyBannerWidget?.SuggestedWidth ?? float.NaN,
                    allyBannerHeight: allyBannerWidget?.SuggestedHeight ?? float.NaN,
                    enemyBannerChildCount: enemyBannerWidget?.ChildCount ?? -1,
                    enemyBannerWidth: enemyBannerWidget?.SuggestedWidth ?? float.NaN,
                    enemyBannerHeight: enemyBannerWidget?.SuggestedHeight ?? float.NaN);
            if (!layoutMatches)
            {
                LogBannerLayoutFailureOnce(mission);
                return;
            }

            allyBannerWidget.IsVisible = false;
            enemyBannerWidget.IsVisible = false;

            string sceneName = mission?.SceneName ?? "unknown";
            if (string.Equals(
                    _lastBannerSuppressionLogKey,
                    sceneName,
                    StringComparison.Ordinal))
            {
                return;
            }

            _lastBannerSuppressionLogKey = sceneName;
            ModLogger.Info(
                "BattleMapHudSuppressionPatch: suppressed native ally/enemy banner circles for coop combat HUD. " +
                "Scene=" + sceneName + ".");
        }

        private static void LogBannerLayoutFailureOnce(Mission mission)
        {
            string sceneName = mission?.SceneName ?? "unknown";
            if (string.Equals(
                    _lastBannerLayoutFailureLogKey,
                    sceneName,
                    StringComparison.Ordinal))
            {
                return;
            }

            _lastBannerLayoutFailureLogKey = sceneName;
            ModLogger.Info(
                "BattleMapHudSuppressionPatch: native HUDExtension team-banner layout did not match the validated contract; no widgets were hidden. " +
                "Scene=" + sceneName + ".");
        }

        private static object GetPropertyValue(object instance, string propertyName)
        {
            if (instance == null || string.IsNullOrEmpty(propertyName))
                return null;

            try
            {
                return instance.GetType()
                    .GetProperty(propertyName, InstanceFlags)
                    ?.GetValue(instance, null);
            }
            catch
            {
                return null;
            }
        }

        private static void TryApplySuppression(object instance, string source)
        {
            Mission mission = ResolveMission(instance);
            if (!MissionMultiplayerCoopBattleMode.IsBattleMapSceneName(mission?.SceneName))
                return;

            SetProperty(_isRoundCountdownAvailableProperty, instance, false);
            SetProperty(_isRoundCountdownSuspendedProperty, instance, true);
            SetProperty(_remainingRoundTimeProperty, instance, string.Empty);
            SetProperty(_warnRemainingTimeProperty, instance, false);
            SetProperty(_isInWarmupProperty, instance, false);
            SetProperty(_warmupInfoTextProperty, instance, string.Empty);
            SetProperty(_isGeneralWarningCountdownActiveProperty, instance, false);
            SetProperty(_generalWarningCountdownProperty, instance, 0);

            string logKey = (mission?.SceneName ?? "unknown") + "|" + source;
            if (string.Equals(_lastSuppressionLogKey, logKey, StringComparison.Ordinal))
                return;

            _lastSuppressionLogKey = logKey;
            ModLogger.Info(
                "BattleMapHudSuppressionPatch: suppressed native round/warmup HUD for coop battle-map runtime. " +
                "Scene=" + (mission?.SceneName ?? "unknown") +
                " Source=" + source + ".");
        }

        private static Mission ResolveMission(object instance)
        {
            if (_missionField == null || instance == null)
                return Mission.Current;

            try
            {
                return _missionField.GetValue(instance) as Mission ?? Mission.Current;
            }
            catch
            {
                return Mission.Current;
            }
        }

        private static void SetProperty(PropertyInfo property, object instance, object value)
        {
            if (property == null || instance == null || !property.CanWrite)
                return;

            try
            {
                property.SetValue(instance, value, null);
            }
            catch
            {
            }
        }
    }
}
