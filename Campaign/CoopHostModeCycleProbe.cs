using System;
using System.Diagnostics;
using System.IO;
using CoopSpectator.Infrastructure;
using Newtonsoft.Json;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.MountAndBlade;
using Path = System.IO.Path;

namespace CoopSpectator.Campaign
{
    // Explicit once-per-process feasibility check. No mission, spawner, login,
    // dedicated launch, battle result writeback or production activation.
    internal static class CoopHostModeCycleProbe
    {
#if HAS_GAMEMODE
        private static readonly bool Enabled =
            Environment.GetEnvironmentVariable("COOPSPECTATOR_HOST_MODE_CYCLE_PROBE") == "1";
        private enum Stage { Waiting, Saving, EndingCampaign, OpeningMultiplayer, Lobby,
            EndingMultiplayer, RestoringCampaign, Passed, Failed }
        private static Stage _stage;
        private static double _since, _mapReadySince = -1;
        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        private static CoopHostCampaignCheckpoint _checkpoint;
        private static string _statusPath;
        private static bool _initialized;
        internal static bool OwnsContext => Enabled && _stage != Stage.Waiting &&
            _stage != Stage.Passed && _stage != Stage.Failed;

        internal static void Tick()
        {
            if (!Enabled || _stage == Stage.Passed || _stage == Stage.Failed) return;
            try
            {
                if (!_initialized)
                {
                    _initialized = true;
                    string root = Environment.GetEnvironmentVariable("COOPSPECTATOR_HOST_MODE_CYCLE_RUN_ROOT");
                    if (string.IsNullOrWhiteSpace(root) || !Path.IsPathRooted(root) || !Directory.Exists(root))
                        throw new InvalidOperationException("An existing absolute owned probe root is required.");
                    string statusPath = Path.Combine(root, "mode-cycle-status.json");
                    if (File.Exists(statusPath)) throw new InvalidOperationException("Probe root was already used.");
                    _statusPath = statusPath;
                    WriteStatus("WaitingForCampaign");
                }
                double now = Clock.Elapsed.TotalSeconds;
                if (_stage != Stage.Waiting && now - _since > 300)
                    throw new TimeoutException("Native mode-cycle acknowledgement exceeded 300 seconds.");
                switch (_stage)
                {
                    case Stage.Waiting:
                        if (TaleWorlds.CampaignSystem.Campaign.Current == null || Mission.Current != null ||
                            !(GameStateManager.Current?.ActiveState is TaleWorlds.CampaignSystem.GameState.MapState) ||
                            MBGameManager.Current?.IsLoaded != true || CoopCampaignMissionHost.OwnsCommands)
                        { _mapReadySince = -1; return; }
                        if (_mapReadySince < 0) { _mapReadySince = now; return; }
                        if (now - _mapReadySince < 5) return;
                        if (!BattleResultWritebackJournalBehavior.TryGetActiveCampaignId(out string campaignId)) return;
                        var identity = new CoopHostBattleIdentity(Guid.NewGuid().ToString("N"), campaignId,
                            "native-mode-cycle-probe", Guid.NewGuid().ToString("N"), new string('0', 64));
                        _checkpoint = new CoopHostCampaignCheckpoint(identity);
                        CoopHostPlatformTrace.Observe("probe-before-save");
                        Enter(Stage.Saving);
                        _checkpoint.Save((saved, reason) =>
                        {
                            if (_stage != Stage.Saving) { _checkpoint.TryAbortBeforeUnload(); return; }
                            if (!saved) { Fail(reason ?? "Native save failed."); return; }
                            Enter(Stage.EndingCampaign);
                            CoopHostPlatformTrace.Observe("probe-before-campaign-end");
                            _checkpoint.ReleaseLiveReferences();
                            MBGameManager.EndGame();
                        });
                        return;
                    case Stage.Saving: return;
                    case Stage.EndingCampaign:
                        if (!AtNativeRoot()) return;
                        CoopHostPlatformTrace.Observe("probe-campaign-ended");
                        Enter(Stage.OpeningMultiplayer);
                        MBGameManager.StartNewGame(new MultiplayerGameManager());
                        return;
                    case Stage.OpeningMultiplayer:
                        if (!(Game.Current?.GameType is MultiplayerGame) || MBGameManager.Current?.IsLoaded != true ||
                            !(GameStateManager.Current?.ActiveState is LobbyState)) return;
                        Enter(Stage.Lobby);
                        CoopHostPlatformTrace.Observe("probe-multiplayer-loaded");
                        return;
                    case Stage.Lobby:
                        if (now - _since < 2) return;
                        Enter(Stage.EndingMultiplayer);
                        MBGameManager.EndGame();
                        return;
                    case Stage.EndingMultiplayer:
                        if (!AtNativeRoot() || GameNetwork.IsSessionActive) return;
                        Enter(Stage.RestoringCampaign);
                        MBGameManager.StartNewGame(_checkpoint.CreateResumeManager());
                        return;
                    case Stage.RestoringCampaign:
                        if (TaleWorlds.CampaignSystem.Campaign.Current == null || MBGameManager.Current?.IsLoaded != true ||
                            !(GameStateManager.Current?.ActiveState is TaleWorlds.CampaignSystem.GameState.MapState)) return;
                        if (!_checkpoint.TryVerifyResumedCampaign()) return;
                        CoopHostPlatformTrace.Observe("probe-campaign-restored");
                        _checkpoint.Complete();
                        _checkpoint = null;
                        Enter(Stage.Passed);
                        LoadingWindow.DisableGlobalLoadingWindow();
                        UiFeedback.ShowMessageDeferred("Coop: native campaign mode cycle passed; original progress verified.");
                        return;
                }
            }
            catch (Exception ex) { Fail(ex.GetType().Name + ": " + ex.Message); }
        }

        private static bool AtNativeRoot() => Game.Current == null && MBGameManager.Current == null &&
            Mission.Current == null && ReferenceEquals(GameStateManager.Current, Module.CurrentModule.GlobalGameStateManager);

        private static void Enter(Stage stage)
        {
            _stage = stage; _since = Clock.Elapsed.TotalSeconds;
            ModLogger.Info("HostModeCycleProbe: " + stage);
            WriteStatus(stage.ToString());
        }

        private static void Fail(string reason)
        {
            _stage = Stage.Failed;
            _checkpoint?.DisarmResumeProgressCapture();
            _checkpoint?.TryAbortBeforeUnload();
            ModLogger.Info("HostModeCycleProbe: stopped: " + reason);
            // Do not destroy/replace an unexpected native game. The unresolved
            // checkpoint and its exact ownership proof remain available.
            WriteStatus("Failed", reason);
            UiFeedback.ShowMessageDeferred("Coop: mode cycle stopped; the service checkpoint was retained.");
        }

        private static void WriteStatus(string stage, string reason = null)
        {
            if (_statusPath == null) return;
            CoopCampaignMissionChannel.WriteAtomic(_statusPath, System.Text.Encoding.UTF8.GetBytes(
                JsonConvert.SerializeObject(new { Stage = stage, Reason = reason,
                    ProcessId = Process.GetCurrentProcess().Id, SaveName = _checkpoint?.SaveName,
                    SaveSha256 = _checkpoint?.SaveSha256, ElapsedSeconds = Clock.Elapsed.TotalSeconds })));
        }
#else
        internal static bool OwnsContext => false;
        internal static void Tick() { }
#endif
    }
}
