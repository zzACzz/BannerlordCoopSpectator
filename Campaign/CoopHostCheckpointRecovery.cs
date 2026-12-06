using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using CoopSpectator.Infrastructure;
using CoopSpectator.Infrastructure.Automation;
using Newtonsoft.Json;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.MountAndBlade;
using CampaignWorld = TaleWorlds.CampaignSystem.Campaign;
using Path = System.IO.Path;

namespace CoopSpectator.Campaign
{
    // Explicit restoration of an exact interrupted native checkpoint, never a new
    // save or a default campaign takeover. No multiplayer/login/server is opened.
    internal static class CoopHostCheckpointRecovery
    {
#if HAS_GAMEMODE
        private static readonly bool Enabled =
            Environment.GetEnvironmentVariable("COOPSPECTATOR_HOST_CHECKPOINT_RECOVERY") == "1";
        private enum Stage { Waiting, EndingCampaign, RestoringCampaign, Passed, Failed }
        private static Stage _stage;
        private static CoopHostCampaignCheckpointRecord _request;
        private static CoopHostBattleIdentity _identity;
        private static CoopHostCampaignCheckpoint _checkpoint;
        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        private static string _statusPath;
        private static double _since, _mapSince = -1;
        private static bool _initialized, _loadingHeld;
        private sealed class Status
        {
            public string Stage, Reason, Session, Opening, SaveName, SaveSha256;
            public int ProcessId;
            public bool NoSaveIssued = true;
            public double ElapsedSeconds;
        }
        internal static bool OwnsContext => Enabled && _stage != Stage.Passed && _stage != Stage.Failed;

        internal static void Tick()
        {
            if (!Enabled || _stage == Stage.Passed || _stage == Stage.Failed) return;
            try
            {
                if (!_initialized)
                {
                    _initialized = true;
                    string root = Environment.GetEnvironmentVariable("COOPSPECTATOR_HOST_CHECKPOINT_RECOVERY_ROOT");
                    if (string.IsNullOrWhiteSpace(root) || !Path.IsPathRooted(root) || !Directory.Exists(root) ||
                        (File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0)
                        throw new InvalidOperationException("An existing ordinary absolute recovery run directory is required.");
                    string statusPath = Path.Combine(root, "checkpoint-recovery-status.json");
                    if (File.Exists(statusPath)) throw new InvalidOperationException("Recovery run directory was already used.");
                    _statusPath = statusPath;
                    _request = JsonConvert.DeserializeObject<CoopHostCampaignCheckpointRecord>(Encoding.UTF8.GetString(
                        CoopCampaignMissionChannel.ReadBounded(Path.Combine(root, "checkpoint-recovery-request.json"), 16384)));
                    if (_request == null) throw new InvalidDataException("Missing recovery request.");
                    _identity = new CoopHostBattleIdentity(_request.Session, _request.CampaignId, _request.BattleId,
                        _request.BattleInstanceId, _request.RosterSha256);
                    // Tournament results have a separate persistence boundary. They may
                    // not be discarded by this no-result abandonment recovery path.
                    if (_request.BattleId == CoopTournamentOpening.BattleIdFor(_request.BattleInstanceId) ||
                        !CoopHostCampaignCheckpointContract.CanResume(_identity, _request, _request.SaveSha256,
                            _request.UniqueGameId, _request.CampaignId, _request.BattleInstanceId, true))
                        throw new InvalidDataException("Recovery request is completed, foreign, malformed or carries tournament progress.");
                    if (ExperimentalFeatures.EnableAutomaticCampaignMissions || CoopHostBattleParticipation.Enabled)
                        throw new InvalidOperationException("Battle capture and automatic mission dispatch must be disabled during checkpoint recovery.");
                    WriteStatus("WaitingForExactCampaign");
                }
                if (GameNetwork.IsSessionActive || GameNetwork.IsClient || GameNetwork.IsServer ||
                    CoopCampaignMissionHost.OwnsCommands || CoopHostBattleParticipation.OwnsContext ||
                    CoopHostModeCycleProbe.OwnsContext)
                    throw new InvalidOperationException("Another native mission/network owner is active.");
                double now = Clock.Elapsed.TotalSeconds;
                if (_stage != Stage.Waiting && now - _since > 300)
                    throw new TimeoutException("Native checkpoint recovery acknowledgement exceeded 300 seconds.");
                switch (_stage)
                {
                    case Stage.Waiting:
                        if (CampaignWorld.Current == null || Mission.Current != null ||
                            !(GameStateManager.Current?.ActiveState is MapState) || MBGameManager.Current?.IsLoaded != true)
                        { _mapSince = -1; return; }
                        if (_mapSince < 0) { _mapSince = now; return; }
                        if (now - _mapSince < 5) return;
                        RejectPendingResult();
                        _checkpoint = CoopHostCampaignCheckpoint.AdoptInterrupted(_request);
                        _checkpoint.HoldInterruptedCampaign();
                        _loadingHeld = true;
                        Enter(Stage.EndingCampaign);
                        _checkpoint.ReleaseLiveReferences();
                        MBGameManager.EndGame(); // Issued once; never retried after a partial native call.
                        return;
                    case Stage.EndingCampaign:
                        if (!AtRoot()) return;
                        Enter(Stage.RestoringCampaign);
                        MBGameManager.StartNewGame(_checkpoint.CreateResumeManager());
                        return;
                    case Stage.RestoringCampaign:
                        if (CampaignWorld.Current == null || MBGameManager.Current?.IsLoaded != true ||
                            !(GameStateManager.Current?.ActiveState is MapState)) return;
                        if (!_checkpoint.TryVerifyResumedCampaign()) return;
                        RejectPendingResult();
                        CoopHostBattleAbandonmentJournal.Record(CoopAutomationRuntimeBridge.ResolveCoopFolderPath(), _identity);
                        if (!BattleResultWritebackJournalBehavior.TryAbandonHostBattle(_identity))
                            throw new InvalidOperationException("The restored native journal did not quarantine the interrupted opening.");
                        _checkpoint.Complete();
                        _checkpoint = null;
                        Enter(Stage.Passed);
                        ReleaseLoading();
                        UiFeedback.ShowMessageDeferred("Coop: interrupted campaign checkpoint restored; progress verified.");
                        return;
                }
            }
            catch (Exception ex)
            {
                _stage = Stage.Failed;
                _checkpoint?.Dispose();
                ReleaseLoading();
                WriteStatus("Failed", ex.GetType().Name + ": " + ex.Message);
                ModLogger.Info("HostCheckpointRecovery: stopped; protected native service retained. " + ex.Message);
                UiFeedback.ShowMessageDeferred("Coop: checkpoint recovery stopped; protected progress was retained.");
            }
        }

        private static void ReleaseLoading()
        {
            if (!_loadingHeld) return;
            _loadingHeld = false;
            LoadingWindow.DisableGlobalLoadingWindow();
        }

        private static void RejectPendingResult()
        {
            string path = CoopBattleResultBridgeFile.GetResultFilePath();
            if (!File.Exists(path)) return;
            var result = JsonConvert.DeserializeObject<CoopBattleResultBridgeFile.BattleResultSnapshot>(Encoding.UTF8.GetString(
                CoopCampaignMissionChannel.ReadBounded(path, 64 * 1024 * 1024)));
            if (result == null || string.IsNullOrWhiteSpace(result.BattleInstanceId) ||
                result.BattleInstanceId == _identity.BattleInstanceId)
                throw new InvalidDataException("A pending or ambiguous authoritative result requires its original result recovery path.");
        }

        private static bool AtRoot() => Game.Current == null && MBGameManager.Current == null && Mission.Current == null &&
            ReferenceEquals(GameStateManager.Current, Module.CurrentModule.GlobalGameStateManager);
        private static void Enter(Stage stage) { _stage = stage; _since = Clock.Elapsed.TotalSeconds; WriteStatus(stage.ToString()); }
        private static void WriteStatus(string stage, string reason = null)
        {
            if (_statusPath == null) return;
            CoopCampaignMissionChannel.WriteAtomic(_statusPath, Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(new Status {
                Stage = stage, Reason = reason, ProcessId = Process.GetCurrentProcess().Id,
                Session = _request?.Session, Opening = _request?.BattleInstanceId,
                SaveName = _request?.SaveName, SaveSha256 = _request?.SaveSha256,
                ElapsedSeconds = Clock.Elapsed.TotalSeconds })));
        }
#else
        internal static bool OwnsContext => false;
        internal static void Tick() { }
#endif
    }
}
