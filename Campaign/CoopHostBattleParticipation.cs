using System;
using System.Diagnostics;
using System.Text;
using CoopSpectator.DedicatedHelper;
using CoopSpectator.Infrastructure;
using CoopSpectator.Network.Messages;
using HarmonyLib;
using Newtonsoft.Json;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.Campaign
{
    internal static class CoopHostBattleParticipation
    {
        // Native acceptance starts with the audited base field/village boundary.
        // Keep opt-in until the full scenario/content acceptance matrix passes.
        internal static readonly bool Enabled =
            Environment.GetEnvironmentVariable("COOPSPECTATOR_HOST_BATTLE_PARTICIPATION") == "1";
#if HAS_GAMEMODE
        private static Transition _current;
        private static CoopHostBattleIdentity _pendingWallIdentity;
        private static CoopBattleResultBridgeFile.BattleResultSnapshot _pendingWallResult;
        private static string _pendingWallSettlement;
        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        internal static bool OwnsContext => _current != null;
        internal static bool AllowEncounterUpdate => _current == null || _current.Applying;

        internal static void ReserveTournament(CoopTournamentOpening opening)
        {
            if (_current != null || !CoopCampaignMissionHost.QueueTournament(opening))
                throw new InvalidOperationException("The owned dedicated server could not reserve the tournament.");
            _current = new Transition { Tournament = opening };
        }

        internal static void ReserveOpening(MissionInitializerRecord record, MapEvent battle,
            CoopHostSiegeOpening siege = null, CoopHostHideoutOpening hideout = null, CoopHostHallOpening hall = null)
        {
            if (_current != null) throw new InvalidOperationException("An owned host battle is already pending.");
            if (string.IsNullOrWhiteSpace(record.SceneName) || battle == null ||
                !(GameStateManager.Current?.ActiveState is TaleWorlds.CampaignSystem.GameState.MapState))
                throw new InvalidOperationException("The exact map-backed native opening is required.");
            var previousWallResult = hall != null &&
                battle.MapEventSettlement?.StringId == _pendingWallSettlement &&
                CoopCampaignMissionHost.OwnsAppliedFollowup(_pendingWallIdentity)
                ? _pendingWallResult : null;
            _current = new Transition
            {
                Initializer = record,
                OpeningBattle = battle,
                SiegeOpening = siege,
                HideoutOpening = hideout,
                HallOpening = hall,
                PreviousWallResult = previousWallResult
            };
        }

        internal static void RejectOpening(string reason)
        {
            ModLogger.Info("HostBattleParticipation: opening stopped: " + reason);
            UiFeedback.ShowMessageDeferred("Coop: battle preparation stopped; the current campaign was retained.");
        }

        internal static void Tick(BattleDetector detector)
        {
            if (!Enabled || _current == null || detector == null || _current.Held) return;
            try { _current.Tick(detector, Clock.Elapsed.TotalSeconds); }
            catch (Exception ex) { _current.Stop(ex.GetType().Name + ": " + ex.Message); }
        }

        private sealed class Transition
        {
            internal MissionInitializerRecord Initializer;
            internal MapEvent OpeningBattle;
            internal CoopHostSiegeOpening SiegeOpening;
            internal CoopHostHideoutOpening HideoutOpening;
            internal CoopHostHallOpening HallOpening;
            internal CoopTournamentOpening Tournament;
            internal CoopBattleResultBridgeFile.BattleResultSnapshot PreviousWallResult;
            internal bool Applying, Held;
            private CoopHostBattleIdentity _identity;
            private CoopCampaignMissionEnvelope _binding;
            private CoopHostBattleParticipationContract _contract;
            private CoopHostCampaignCheckpoint _checkpoint;
            private BattleSnapshotMessage _snapshot;
            private CoopBattleResultBridgeFile.BattleResultSnapshot _result;
            private CoopTournamentResult _tournamentResult;
            private int? _hostEliminatedTournamentRound;
            private string ResultId => _tournamentResult?.ResultId ?? _result?.ResultId;
            private string _resultDigest, _failure, _journaled;
            private long _sequence, _serverSequence;
            private CoopHostBattleServerObservation _server;
            private CoopHostBattleJoin _join;
            private bool _protected, _joinRequested, _mpStarted, _releaseRequested, _endIssued;
            private bool _released, _restoreRequested, _resumeStarted, _restored, _rebound;
            private bool _dedicatedAlive, _wasConnected;
            private bool _campaignContextReleased;
            private bool _campaignEndIssued;
            private bool _multiplayerAdmitted;
            private CoopHostBattlePhase? _lastLoggedPhase;
            private long _nextServerRead;

            internal void Tick(BattleDetector detector, double now)
            {
                if (_identity == null)
                {
                    if (Tournament == null)
                    {
                        if (Mission.Current != null || !ReferenceEquals(OpeningBattle, MapEvent.PlayerMapEvent))
                            throw new InvalidOperationException("The reserved native encounter changed before capture.");
                        BattleStartMessage payload = detector.CaptureHostOpening(
                            Initializer, OpeningBattle, SiegeOpening, HideoutOpening, HallOpening, PreviousWallResult);
                        _snapshot = JsonConvert.DeserializeObject<BattleSnapshotMessage>(JsonConvert.SerializeObject(payload.Snapshot));
                        if (!CoopCampaignMissionHost.QueueBattle(publishImmediately: false))
                            throw new InvalidOperationException("The owned server did not admit the held battle stage.");
                    }
                    _binding = CoopCampaignMissionHost.CaptureBattleBinding();
                    _identity = new CoopHostBattleIdentity(_binding.Intent.Session, _binding.CampaignId,
                        _binding.BattleId, _binding.BattleInstanceId, _binding.RosterSha256);
                    _checkpoint = new CoopHostCampaignCheckpoint(_identity);
                    CoopHostPlatformTrace.Observe("battle-before-save");
                    _contract = new CoopHostBattleParticipationContract(_identity, 180);
                }

                ReadServerAndResult();
                PumpNativeLifetime(detector, now);
                if (_join?.Connected == true) _wasConnected = true;
                if (_wasConnected && ResultId == null && !_releaseRequested &&
                    (!GameNetwork.IsClient || Mission.Current == null || GameNetwork.MyPeer == null))
                    _failure = "owned-battle-disconnected";
                var observed = new CoopHostBattleObservation {
                    Identity = _identity, Sequence = checked(++_sequence), ProgressProtected = _protected,
                    DedicatedAlive = _dedicatedAlive, DedicatedBattleReady = _server?.BattleReady == true,
                    ConnectedToExpectedBattle = _join?.Connected == true, NetworkReleased = _released,
                    CampaignRestored = _restored, Failed = _failure != null || _join?.Failure != null,
                    FailureReason = _failure ?? _join?.Failure,
                    AuthoritativeResultId = ResultId, JournaledResultId = _journaled };
                var decision = _contract.Step(observed, now);
                if (_lastLoggedPhase != _contract.Phase)
                {
                    _lastLoggedPhase = _contract.Phase;
                    ModLogger.Info("HostBattleParticipation: " + _contract.Phase + " instance=" + _identity.BattleInstanceId);
                }
                switch (decision.Action)
                {
                    case CoopHostBattleAction.ProtectCampaign:
                        _checkpoint.Save((saved, reason) =>
                        {
                            try
                            {
                                if (Held) { _checkpoint.TryAbortBeforeUnload(); CoopCampaignMissionHost.CancelPreparedHostBattle(); _current = null; return; }
                                if (!saved) { _failure = reason ?? "native-checkpoint-failed"; return; }
                                _protected = true;
                                CoopHostPlatformTrace.Observe("battle-before-campaign-end");
                                CoopCampaignMissionHost.DetachForHostCheckpoint(_identity);
                                OpeningBattle = null;
                                SiegeOpening = null;
                                HideoutOpening = null;
                                HallOpening = null;
                                CoopCampaignMapPrototypePublisherBehavior.ResetApplicationTickPublisher();
                                CoopCampaignMapTooltipHost.SuspendForHostCheckpoint();
                                _checkpoint.ReleaseLiveReferences();
                                _campaignEndIssued = true;
                                MBGameManager.EndGame();
                            }
                            catch (Exception ex) { Stop("checkpoint-completion: " + ex.Message); }
                        });
                        break;
                    case CoopHostBattleAction.PublishBattle:
                        CoopCampaignMissionHost.PublishProtectedHostBattle(_identity);
                        break;
                    case CoopHostBattleAction.JoinOwnedBattle:
                        _joinRequested = true;
                        break;
                    case CoopHostBattleAction.ReleaseNetwork:
                        _releaseRequested = true;
                        _join?.Release();
                        break;
                    case CoopHostBattleAction.RestoreCampaign:
                        _restoreRequested = true;
                        _releaseRequested = true;
                        _join?.Release();
                        break;
                    case CoopHostBattleAction.ApplyResult:
                        if (!_rebound) { CoopCampaignMissionHost.RebindHostCheckpoint(_identity); _rebound = true; }
                        Applying = true;
                        try
                        {
                            if (Tournament != null)
                            {
                                CoopHostTournamentOpening.ApplyResult(Tournament, _tournamentResult, _hostEliminatedTournamentRound,
                                    () => _checkpoint.BeginTournamentResult(_tournamentResult.ResultId));
                                _checkpoint.SaveTournamentResult((saved, reason) =>
                                {
                                    if (!saved) { Stop(reason ?? "tournament-result-save-failed"); return; }
                                    _journaled = _tournamentResult.ResultId;
                                });
                            }
                            else
                            {
                                if (!detector.ApplyRestoredHostResult(_snapshot, _result, PreviousWallResult))
                                    throw new InvalidOperationException("Native aftermath did not acknowledge the exact result journal.");
                                _journaled = _result.ResultId;
                            }
                        }
                        finally { Applying = false; }
                        break;
                }
                if (_contract.Phase == CoopHostBattlePhase.Completed)
                {
                    _checkpoint.Complete();
                    if (Tournament != null)
                        CoopCampaignMissionHost.ObserveTournamentApplied(_identity, _journaled);
                    bool waitingForHall = Tournament == null && CoopHostSiegeOpening.IsSupportedSnapshot(_snapshot) &&
                        _result.DefenderPushedBack && !_result.IsFinalStage && _result.PlayerSide == "Attacker";
                    _pendingWallIdentity = waitingForHall ? _identity : null;
                    _pendingWallResult = waitingForHall ? _result : null;
                    _pendingWallSettlement = waitingForHall ? _snapshot.ScenarioContext.SiegeContext.SettlementId : null;
                    LoadingWindow.DisableGlobalLoadingWindow();
                    ModLogger.Info("HostBattleParticipation: exact result applied; campaign restored. Instance=" + _identity.BattleInstanceId);
                    _current = null;
                }
                else if (_contract.Phase == CoopHostBattlePhase.RecoveryHold)
                {
                    if (_restored && ResultId == null)
                    {
                        // Native close can publish an empty/partial finalizer
                        // result later. Persist rejection before releasing the
                        // ordinary audit poller or authorizing server teardown.
                        CoopHostBattleAbandonmentJournal.Record(
                            CoopSpectator.Infrastructure.Automation.CoopAutomationRuntimeBridge.ResolveCoopFolderPath(), _identity);
                        if (!BattleResultWritebackJournalBehavior.TryAbandonHostBattle(_identity))
                            throw new InvalidOperationException("Could not quarantine the abandoned host battle.");
                        CoopCampaignMissionHost.AbandonHostCheckpoint(_identity);
                        if (Tournament == null)
                        {
                            Applying = true;
                            try { PlayerEncounter.Update(); }
                            finally { Applying = false; }
                        }
                        _checkpoint.Complete();
                        LoadingWindow.DisableGlobalLoadingWindow();
                        _current = null;
                        UiFeedback.ShowMessageDeferred("Coop: campaign restored without a battle outcome. The encounter can be retried.");
                    }
                    else if (!_protected && _checkpoint?.TryAbortBeforeUnload() == true)
                    {
                        CoopCampaignMissionHost.CancelPreparedHostBattle();
                        _current = null;
                        RejectOpening(_contract.FailureReason);
                    }
                    else Stop(_contract.FailureReason);
                }
            }

            private void ReadServerAndResult()
            {
                long now = Stopwatch.GetTimestamp();
                if (now < _nextServerRead) return;
                _nextServerRead = now + Stopwatch.Frequency / 4;
                _dedicatedAlive = _binding.Dedicated.IsAlive();
                var server = CoopHostBattleServerObservation.Read(_identity.Session);
                if (server == null || !server.Matches(_binding, now, Stopwatch.Frequency) ||
                    server.Sequence < _serverSequence || !_dedicatedAlive) { _server = null; return; }
                _serverSequence = server.Sequence; _server = server;
                if (!string.IsNullOrEmpty(server.Failure)) _failure = server.Failure;
                if (_failure != null) return;
                if (server.CompletedBattleKey != _identity.RosterSha256 || string.IsNullOrEmpty(server.ResultSha256)) return;
                if (Tournament != null && _resultDigest == server.ResultSha256)
                    return;
                string path = Tournament == null ? CoopBattleResultBridgeFile.GetResultFilePath() :
                    System.IO.Path.Combine(CoopCampaignMissionChannel.DirectoryFor(_identity.Session), CoopTournamentResult.ResultFile);
                byte[] bytes = CoopCampaignMissionChannel.ReadBounded(path,
                    Tournament == null ? CoopCampaignMissionChannel.MaxRosterBytes : CoopTournamentOpening.MaxBytes);
                string digest = CoopCampaignMissionChannel.Digest(bytes);
                if (digest != server.ResultSha256) return; // Incomplete/replaced publication is never applied.
                if (_resultDigest != null && _resultDigest != digest)
                    throw new InvalidOperationException("The authoritative result changed after admission.");
                if (Tournament != null)
                {
                    var final = JsonConvert.DeserializeObject<CoopTournamentResult>(Encoding.UTF8.GetString(bytes));
                    if (final == null || !final.TryValidate(Tournament, out _hostEliminatedTournamentRound))
                        throw new InvalidOperationException("The authoritative final does not match the protected tournament.");
                    _tournamentResult = final; _resultDigest = digest;
                    return;
                }
                var result = JsonConvert.DeserializeObject<CoopBattleResultBridgeFile.BattleResultSnapshot>(Encoding.UTF8.GetString(bytes));
                if (result == null || result.IsSynthetic || result.CampaignId != _identity.CampaignId ||
                    result.BattleId != _identity.BattleId || result.BattleInstanceId != _identity.BattleInstanceId ||
                    result.MapScene != _snapshot.MapScene || result.Entries == null || result.Entries.Count == 0 ||
                    !CoopBattleResultCampaignGuardContract.IsValidResultId(result.ResultId))
                    throw new InvalidOperationException("The authoritative result does not match the protected battle.");
                _result = result; _resultDigest = digest;
            }

            private void PumpNativeLifetime(BattleDetector detector, double now)
            {
                if (!_protected) return;
                if (AtRoot() && !_campaignContextReleased)
                { CoopHostPlatformTrace.Observe("battle-campaign-ended"); detector.ReleaseHostCampaignContext(); _campaignContextReleased = true; }
                if (_releaseRequested)
                {
                    _join?.Release();
                    _join?.Tick(_server, now);
                    if (AtRoot()) _released = _join == null || _join.IsReleased;
                    else if (!_endIssued && Game.Current?.GameType is MultiplayerGame && MBGameManager.Current?.IsLoaded == true &&
                        (_join?.IsQuiescent == true || _join == null && GameStateManager.Current?.ActiveState is LobbyState))
                    { _endIssued = true; MBGameManager.EndGame(); }
                }
                else if (_joinRequested)
                {
                    if (!_mpStarted && AtRoot())
                    {
                        _join = new CoopHostBattleJoin(_binding, DedicatedHelperLauncher.GetCurrentLaunchSettings().ServerPassword);
                        _mpStarted = true;
                        MBGameManager.StartNewGame(new MultiplayerGameManager());
                    }
                    if (Game.Current?.GameType is MultiplayerGame && MBGameManager.Current?.IsLoaded == true)
                    {
                        if (!_multiplayerAdmitted && GameStateManager.Current?.ActiveState is LobbyState)
                        {
                            CoopCampaignContentRuntime.GetLocalId(); // Admit the new native game's actual catalog owner.
                            CoopHostPlatformTrace.Observe("battle-multiplayer-loaded");
                            _multiplayerAdmitted = true;
                        }
                        _join?.Tick(_server, now);
                    }
                }
                if (_restoreRequested && _released && !_resumeStarted && AtRoot())
                { _resumeStarted = true; MBGameManager.StartNewGame(_checkpoint.CreateResumeManager()); }
                if (_resumeStarted && !_restored && TaleWorlds.CampaignSystem.Campaign.Current != null &&
                    MBGameManager.Current?.IsLoaded == true && GameStateManager.Current?.ActiveState is TaleWorlds.CampaignSystem.GameState.MapState)
                { _checkpoint.VerifyResumedCampaign(); CoopHostPlatformTrace.Observe("battle-campaign-restored"); _restored = true; }
            }

            internal void Stop(string reason)
            {
                _failure = reason ?? "host-transition-failed";
                if (!_campaignEndIssued && (_checkpoint == null || _checkpoint.TryAbortBeforeUnload()))
                {
                    CoopCampaignMissionHost.CancelPreparedHostBattle(_identity);
                    OpeningBattle = null;
                    _current = null;
                    RejectOpening(reason);
                    return;
                }
                // Native transition failure enters the existing recovery owner.
                // An unknown/partially applied aftermath must never be retried.
                Held = _contract == null || _contract.Phase == CoopHostBattlePhase.RecoveryHold ||
                    _contract.Phase == CoopHostBattlePhase.ApplyingAftermath || _contract.Phase == CoopHostBattlePhase.Completed;
                ModLogger.Info("HostBattleParticipation: " + (Held ? "held: " : "recovering: ") + reason);
                UiFeedback.ShowMessageDeferred("Coop: transition stopped; its service checkpoint was retained for recovery.");
            }
        }

        private static bool AtRoot() => Game.Current == null && MBGameManager.Current == null && Mission.Current == null &&
            ReferenceEquals(GameStateManager.Current, Module.CurrentModule.GlobalGameStateManager);
#else
        internal static bool OwnsContext => false;
        internal static bool AllowEncounterUpdate => true;
        internal static void ReserveOpening(MissionInitializerRecord record, MapEvent battle,
            CoopHostSiegeOpening siege = null, CoopHostHideoutOpening hideout = null, CoopHostHallOpening hall = null) { }
        internal static void RejectOpening(string reason) { }
        internal static void Tick(BattleDetector detector) { }
#endif
    }

    [HarmonyPatch(typeof(PlayerEncounter), nameof(PlayerEncounter.Update))]
    internal static class CoopHostBattleEncounterUpdatePatch
    {
        private static bool Prefix() => CoopHostBattleParticipation.AllowEncounterUpdate;
    }
}
