using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using CoopSpectator.Infrastructure;
using CoopSpectator.Infrastructure.Automation;
using HarmonyLib;
using Newtonsoft.Json;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.ModuleManager;
using TaleWorlds.MountAndBlade;
using TaleWorlds.SaveSystem;
using TaleWorlds.SaveSystem.Load;
using CampaignWorld = TaleWorlds.CampaignSystem.Campaign;
using Path = System.IO.Path;

namespace CoopSpectator.Campaign
{
    // Main-thread, transition-owned service save. It deliberately does not call
    // MBSaveLoad.SaveAsCurrentGame/LoadSaveGameData: those change the user's
    // active slot, and SaveHandler.SaveAs redirects Ironman to the ordinary slot.
    internal sealed class CoopHostCampaignCheckpoint : IDisposable
    {
        // Both owned restore paths run on the game thread. The arm is consumed
        // by the first tick of the exact game returned by the native save loader.
        private static CoopHostCampaignCheckpoint _captureOwner;
        private static readonly bool TraceResumeProgress =
            Environment.GetEnvironmentVariable("COOPSPECTATOR_HOST_RESUME_PROGRESS_TRACE") == "1";
        private static readonly string[] ProgressKeys = {
            "UniqueGameId", "MainHeroLevel", "MainHeroGold", "MainPartyFood", "ClanInfluence", "ClanFiefs",
            "MainPartyShipCount", "MainPartyHealthyMemberCount", "MainPartyPrisonerMemberCount",
            "MainPartyWoundedMemberCount", "CharacterName", "DayLong", "IronmanMode", "HealthPercentage"
        };
        private readonly CoopHostBattleIdentity _identity;
        private readonly string _directory, _manifestPath;
        private readonly ConstructorInfo _managerConstructor;
        private readonly FileStream _lease;
        private readonly CoopHostCampaignCheckpointRecord _manifest;
        private string _pendingResultPath;
        private string PendingResultName => CoopHostCampaignCheckpointContract.ResultFileName(_identity.BattleInstanceId);
        private Game _game;
        private CampaignWorld _campaign;
        private GameStateManager _states;
        private TaleWorlds.Core.GameState _activeState;
        private CampaignTimeControlMode _timeMode;
        private Dictionary<string, string> _fingerprint;
        private Game _resumingGame;
        private MBGameManager _resumingManager;
        private Dictionary<string, string> _preTickFingerprint;
        private Exception _captureFailure;
        private bool _saving, _protected, _inputHeld, _disposed;

        internal bool IsProtected => _protected;
        internal string SaveName => _manifest.SaveName;
        internal string SaveSha256 => _manifest.SaveSha256;

        internal CoopHostCampaignCheckpoint(CoopHostBattleIdentity identity) : this(identity, null) { }

        private CoopHostCampaignCheckpoint(CoopHostBattleIdentity identity, CoopHostCampaignCheckpointRecord interrupted)
        {
            _identity = identity ?? throw new ArgumentNullException(nameof(identity));
            _game = Game.Current;
            _campaign = CampaignWorld.Current;
            _states = _game?.GameStateManager;
            _activeState = _states?.ActiveState;
            if (_game == null || _campaign == null || !ReferenceEquals(_game.GameType, _campaign) ||
                _states == null || !ReferenceEquals(GameStateManager.Current, _states) ||
                Mission.Current != null || _campaign.SaveHandler.IsSaving ||
                !BattleResultWritebackJournalBehavior.TryGetActiveCampaignId(out string campaignId) ||
                campaignId != identity.CampaignId)
                throw new InvalidOperationException("The exact idle campaign is required before checkpointing.");
            _managerConstructor = _game.GameManager.GetType().GetConstructor(new[] { typeof(LoadResult) });
            if (_managerConstructor == null || !typeof(MBGameManager).IsAssignableFrom(_game.GameManager.GetType()))
                throw new InvalidOperationException("The campaign manager has no public native saved-game constructor.");
            // Resolve the serialized world owner before creating files or
            // unloading anything. The exclusive lease spans ordinary reloads
            // with different result-journal CampaignIds for the same world.
            string uniqueGameId = _campaign.UniqueGameId;
            string storageKey = CoopHostCampaignCheckpointContract.StorageKey(uniqueGameId);
            _directory = Path.Combine(CoopAutomationRuntimeBridge.ResolveCoopFolderPath(),
                "HostCampaignCheckpoints", "v2", storageKey);
            Directory.CreateDirectory(_directory);
            _manifestPath = Path.Combine(_directory, "checkpoint.json");
            _lease = new FileStream(Path.Combine(_directory, "checkpoint.lock"), FileMode.OpenOrCreate,
                FileAccess.ReadWrite, FileShare.None);
            try
            {
                string saveName = CoopHostCampaignCheckpointContract.SaveName(uniqueGameId);
                bool manifestExists = File.Exists(_manifestPath);
                CoopHostCampaignCheckpointRecord prior = manifestExists ?
                    JsonConvert.DeserializeObject<CoopHostCampaignCheckpointRecord>(
                        System.Text.Encoding.UTF8.GetString(CoopCampaignMissionChannel.ReadBounded(_manifestPath, 16384))) : null;
                bool exists = new FileDriver().IsSaveGameFileExists(saveName);
                string actualHash = exists ? ReadSaveHash(saveName) : null;
                if (interrupted != null)
                {
                    // Only an explicit recovery owner may attach an unresolved record.
                    // Re-read under the lease; no serialization, replacement or completion.
                    if (!(_activeState is TaleWorlds.CampaignSystem.GameState.MapState) ||
                        !CoopHostCampaignCheckpointContract.CanAdoptInterrupted(interrupted, prior, actualHash,
                            uniqueGameId, _game.GameManager.GetType().AssemblyQualifiedName, MBSaveLoad.ActiveSaveSlotName))
                        throw new InvalidOperationException("The interrupted native checkpoint does not own this idle campaign.");
                    _manifest = prior;
                    if (File.Exists(Path.Combine(_directory, PendingResultName)) || Directory.EnumerateFiles(_directory,
                        "pending-result-" + _identity.BattleInstanceId + "-*.json").Any())
                        throw new InvalidOperationException("A retained authoritative result prevents no-result checkpoint recovery.");
                    MetaData saved = new FileDriver().LoadMetaData(saveName);
                    ValidateMetadata(saved);
                    _fingerprint = Fingerprint(saved);
                    var current = Fingerprint(_campaign.SaveHandler.GetSaveMetaData());
                    if (!CoopHostCampaignCheckpointContract.SameProgress(_fingerprint, current))
                        throw new InvalidOperationException("The ordinary campaign differs from the protected native progress.");
                    _protected = true;
                    return;
                }
                if (Environment.GetEnvironmentVariable("COOPSPECTATOR_HOST_CHECKPOINT_RECOVERY") != "1" &&
                    CoopHostCampaignCheckpointContract.IsAbandoned(uniqueGameId, prior))
                {
                    RetireAbandoned(prior, saveName, exists, actualHash);
                    if (!exists) { prior = null; manifestExists = false; }
                }
                if (manifestExists && prior == null || !CoopHostCampaignCheckpointContract.CanReplace(
                    uniqueGameId, exists, prior, actualHash))
                    throw new InvalidOperationException("The service checkpoint is unowned, changed or unresolved.");
                _manifest = new CoopHostCampaignCheckpointRecord {
                    Schema = CoopHostCampaignCheckpointContract.Schema, StorageKey = storageKey,
                    Session = identity.Session, CampaignId = identity.CampaignId,
                    BattleId = identity.BattleId, BattleInstanceId = identity.BattleInstanceId,
                    RosterSha256 = identity.RosterSha256, SaveName = saveName,
                    ManagerType = _game.GameManager.GetType().AssemblyQualifiedName,
                    OriginalSaveSlot = MBSaveLoad.ActiveSaveSlotName, UniqueGameId = uniqueGameId };
            }
            catch { _lease.Dispose(); throw; }
        }

        // Runs under the exclusive lease: the previous owner process is gone.
        // Its battle is closed without a result and its pre-battle save is
        // kept as an ordinary loadable copy for replay or a bug report.
        private void RetireAbandoned(CoopHostCampaignCheckpointRecord prior, string saveName, bool saveExists, string actualHash)
        {
            string kept = null;
            if (saveExists)
            {
                try
                {
                    string source = FileDriver.GetSaveFilePath(saveName + ".sav").FileFullPath;
                    kept = CoopHostCampaignCheckpointContract.InterruptedSaveName(File.GetLastWriteTime(source));
                    File.Copy(source, FileDriver.GetSaveFilePath(kept + ".sav").FileFullPath, true);
                    foreach (string expired in CoopHostCampaignCheckpointContract.ExpiredInterruptedSaves(
                        Directory.GetFiles(Path.GetDirectoryName(source), CoopHostCampaignCheckpointContract.InterruptedSavePrefix + "*.sav")
                            .Select(Path.GetFileNameWithoutExtension)))
                        File.Delete(FileDriver.GetSaveFilePath(expired + ".sav").FileFullPath);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    kept = null;
                    ModLogger.Info("HostCampaignCheckpoint: interrupted pre-battle save was not copied: " + ex.Message);
                }
            }
            foreach (string pending in Directory.GetFiles(_directory, CoopHostCampaignCheckpointContract.ResultFilePattern)
                .Concat(Directory.GetFiles(_directory, CoopHostCampaignCheckpointContract.LegacyResultFilePattern)))
            {
                string retired = Path.Combine(_directory, "retired");
                Directory.CreateDirectory(retired);
                string target = Path.Combine(retired, Path.GetFileName(pending));
                if (File.Exists(target)) File.Delete(target);
                File.Move(pending, target);
            }
            bool quarantined = false;
            try
            {
                var abandoned = new CoopHostBattleIdentity(prior.Session, prior.CampaignId, prior.BattleId,
                    prior.BattleInstanceId, prior.RosterSha256);
                CoopHostBattleAbandonmentJournal.Record(CoopAutomationRuntimeBridge.ResolveCoopFolderPath(), abandoned);
                BattleResultWritebackJournalBehavior.TryAbandonHostBattle(abandoned);
                quarantined = true;
            }
            catch (ArgumentException) { } // A malformed record names no battle whose result could arrive.
            if (saveExists)
            {
                prior.Completed = true;
                prior.SaveSha256 = actualHash;
                CoopCampaignMissionChannel.WriteAtomic(_manifestPath,
                    System.Text.Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(prior)));
            }
            else File.Delete(_manifestPath);
            ModLogger.Info("HostCampaignCheckpoint: abandoned battle retired instance=" + prior.BattleInstanceId +
                " quarantined=" + quarantined + " keptSave=" + (kept ?? "none"));
            UiFeedback.ShowMessageDeferred(kept == null
                ? "Coop: the previous interrupted battle was closed without a result."
                : "Coop: the previous interrupted battle was closed without a result. Its pre-battle save was kept as " + kept + ".");
        }

        internal void Save(Action<bool, string> completed) => SaveCore(completed, afterResult: false);

        internal static CoopHostCampaignCheckpoint AdoptInterrupted(CoopHostCampaignCheckpointRecord request)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            var identity = new CoopHostBattleIdentity(request.Session, request.CampaignId, request.BattleId,
                request.BattleInstanceId, request.RosterSha256);
            return new CoopHostCampaignCheckpoint(identity, request);
        }

        internal void HoldInterruptedCampaign()
        {
            if (!_protected || _saving || _disposed || _inputHeld || !ReferenceEquals(Game.Current, _game) ||
                !ReferenceEquals(CampaignWorld.Current, _campaign) ||
                !ReferenceEquals(GameStateManager.Current?.ActiveState, _activeState))
                throw new InvalidOperationException("The exact interrupted campaign owner changed before recovery.");
            _timeMode = _campaign.TimeControlMode;
            _campaign.TimeControlMode = CampaignTimeControlMode.Stop;
            _states.RegisterActiveStateDisableRequest(this);
            _inputHeld = true;
            LoadingWindow.EnableGlobalLoadingWindow();
        }

        internal void BeginTournamentResult(string resultId)
        {
            if (_disposed || _saving || !_protected ||
                !CoopHostCampaignCheckpointContract.CanBeginTournamentResult(_identity, _manifest, resultId))
                throw new InvalidOperationException("The tournament result does not own this checkpoint.");
            _manifest.ApplyingTournamentResultId = resultId;
            WriteManifest();
        }

        internal void SaveTournamentResult(Action<bool, string> completed)
        {
            if (_manifest.ApplyingTournamentResultId == null ||
                !BattleResultWritebackJournalBehavior.IsConsumed(_manifest.ApplyingTournamentResultId))
                throw new InvalidOperationException("The tournament reward has not been recorded.");
            _game = Game.Current;
            _campaign = CampaignWorld.Current;
            _states = _game?.GameStateManager;
            _activeState = _states?.ActiveState;
            if (_campaign == null || _campaign.UniqueGameId != _manifest.UniqueGameId ||
                _campaign.SaveHandler.IsSaving || !ReferenceEquals(_game?.GameType, _campaign) ||
                !ReferenceEquals(GameStateManager.Current, _states) || Mission.Current != null ||
                !(_activeState is TaleWorlds.CampaignSystem.GameState.MapState))
                throw new InvalidOperationException("The restored campaign is not ready to save tournament rewards.");
            SaveCore(completed, afterResult: true);
        }

        private void SaveCore(Action<bool, string> completed, bool afterResult)
        {
            if (_disposed || _saving || _protected != afterResult) throw new InvalidOperationException("Checkpoint is not ready to save.");
            if (!ReferenceEquals(Game.Current, _game) || !ReferenceEquals(CampaignWorld.Current, _campaign))
                throw new InvalidOperationException("Campaign changed before checkpoint.");
            _saving = true;
            _timeMode = _campaign.TimeControlMode;
            _campaign.TimeControlMode = CampaignTimeControlMode.Stop;
            _states.RegisterActiveStateDisableRequest(this);
            _inputHeld = true;
            LoadingWindow.EnableGlobalLoadingWindow();
            try
            {
                _campaign.WaitAsyncTasks();
                CampaignEventDispatcher.Instance.OnSaveStarted();
                CampaignEventDispatcher.Instance.OnBeforeSave();
                CampaignSaveMetaDataArgs args = _campaign.SaveHandler.GetSaveMetaData();
                _fingerprint = Fingerprint(args);
                MetaData metadata = BuildMetadata(args);
                ValidateMetadata(metadata);
                // Record unresolved ownership BEFORE the native writer can replace
                // a previous completed service save. A failed write never unloads.
                WriteManifest();
                _game.Save(metadata, _manifest.SaveName, new FileDriver(), result =>
                {
                    _saving = false;
                    bool success = false;
                    string reason = null;
                    try
                    {
                        if (result != SaveResult.Success || !ReferenceEquals(Game.Current, _game) ||
                            !ReferenceEquals(CampaignWorld.Current, _campaign) ||
                            !ReferenceEquals(_activeState, GameStateManager.Current?.ActiveState))
                            throw new InvalidOperationException("Native checkpoint did not complete in its campaign.");
                        _manifest.SaveSha256 = ReadSaveHash(_manifest.SaveName);
                        MetaData saved = new FileDriver().LoadMetaData(_manifest.SaveName);
                        ValidateMetadata(saved);
                        if (MBSaveLoad.ActiveSaveSlotName != _manifest.OriginalSaveSlot)
                            throw new InvalidOperationException("Native checkpoint changed the ordinary save slot.");
                        WriteManifest();
                        _protected = success = true;
                    }
                    catch (Exception ex) { reason = ex.Message; }
                    finally { CampaignEventDispatcher.Instance.OnSaveOver(success, _manifest.SaveName); }
                    if (!success || afterResult) ReleaseInput(true);
                    completed(success, reason);
                });
            }
            catch
            {
                _saving = false;
                ReleaseInput(true);
                throw;
            }
        }

        // Only after verified serialization and immediately before stock EndGame.
        internal void ReleaseLiveReferences()
        {
            if (!_protected || _saving) throw new InvalidOperationException("Unverified checkpoint cannot unload.");
            ReleaseInput(false);
            _game = null; _campaign = null; _states = null; _activeState = null;
        }

        internal MBGameManager CreateResumeManager()
        {
            if (!_protected || _disposed || _resumingGame != null || _captureOwner != null ||
                Game.Current != null || MBGameManager.Current != null ||
                Mission.Current != null || GameNetwork.IsSessionActive)
                throw new InvalidOperationException("Native game/network teardown must precede checkpoint load.");
            string before = ReadSaveHash(_manifest.SaveName);
            ValidateMetadata(new FileDriver().LoadMetaData(_manifest.SaveName));
            if (before != _manifest.SaveSha256) throw new InvalidOperationException("Service checkpoint bytes changed.");
            LoadResult loaded = SaveManager.Load(_manifest.SaveName, new FileDriver(), loadAsLateInitialize: true);
            if (loaded?.Successful != true || !(loaded.Root is Game loadedGame) ||
                !(loadedGame.GameType is CampaignWorld) || ReadSaveHash(_manifest.SaveName) != before)
                throw new InvalidOperationException("Exact checkpoint load failed.");
            ValidateMetadata(loaded.MetaData);
            // Public constructor of the exact original manager; no guessed
            // Game.Current, object-manager, campaign, or native-field writes.
            _resumingManager = (MBGameManager)_managerConstructor.Invoke(new object[] { loaded });
            _resumingGame = loadedGame;
            _captureOwner = this;
            return _resumingManager;
        }

        internal bool TryVerifyResumedCampaign()
        {
            if (!_protected || !OwnsResumingCampaign(CampaignWorld.Current) ||
                Game.Current.GameManager.GetType().AssemblyQualifiedName != _manifest.ManagerType ||
                CampaignWorld.Current.UniqueGameId != _manifest.UniqueGameId ||
                MBSaveLoad.ActiveSaveSlotName != _manifest.OriginalSaveSlot)
                throw new InvalidOperationException("Resumed campaign does not match the protected current progress.");
            if (_captureFailure != null)
                throw new InvalidOperationException("The protected campaign could not be observed before its first update.", _captureFailure);
            if (_preTickFingerprint == null)
            {
                if (CampaignWorld.Current.CurrentTickCount != 0)
                    throw new InvalidOperationException("The campaign updated before protected progress was captured.");
                return false; // The map can report ready before its first simulation tick.
            }
            if (!BattleResultWritebackJournalBehavior.TryGetActiveCampaignId(out string campaignId) ||
                !CoopHostCampaignCheckpointContract.CanResume(_identity, _manifest,
                    ReadSaveHash(_manifest.SaveName), CampaignWorld.Current.UniqueGameId, campaignId,
                    new FileDriver().LoadMetaData(_manifest.SaveName)?["CoopHostBattleInstanceId"], true))
                throw new InvalidOperationException("Resumed campaign does not match the protected current progress.");
            if (!CoopHostCampaignCheckpointContract.SameProgress(_fingerprint, _preTickFingerprint))
                throw new InvalidOperationException("Campaign progress changed before its first update (" +
                    string.Join(", ", ProgressKeys.Where(key => ValueChanged(key, _fingerprint, _preTickFingerprint))) + ").");
            DisarmResumeProgressCapture();
            return true;
        }

        private bool OwnsResumingCampaign(CampaignWorld campaign) =>
            !_disposed && campaign != null && ReferenceEquals(CampaignWorld.Current, campaign) &&
            ReferenceEquals(Game.Current, _resumingGame) && ReferenceEquals(_resumingGame?.GameType, campaign) &&
            ReferenceEquals(MBGameManager.Current, _resumingManager) &&
            ReferenceEquals(_resumingGame.GameManager, _resumingManager);

        internal void DisarmResumeProgressCapture()
        {
            if (ReferenceEquals(_captureOwner, this)) _captureOwner = null;
            _resumingManager = null;
            _resumingGame = null;
        }

        internal void RetainAuthoritativeResult(byte[] bytes, string verifiedDigest)
        {
            if (!_protected || _disposed || _saving || _manifest.Completed || bytes == null ||
                bytes.Length == 0 || bytes.Length > CoopCampaignMissionChannel.MaxRosterBytes ||
                CoopCampaignMissionChannel.Digest(bytes) != verifiedDigest)
                throw new InvalidDataException("An exact protected checkpoint and verified authoritative result are required.");

            string path = Path.Combine(_directory, PendingResultName);
            if (!File.Exists(path))
                CoopCampaignMissionChannel.WriteAtomic(path, bytes);
            else if (CoopCampaignMissionChannel.Digest(CoopCampaignMissionChannel.ReadBounded(path,
                    CoopCampaignMissionChannel.MaxRosterBytes)) != verifiedDigest)
                throw new InvalidDataException("An existing retained authoritative result has changed or conflicts.");

            _pendingResultPath = path;
        }

        internal void VerifyRetainedResult(string expectedDigest)
        {
            if (_disposed || _pendingResultPath == null ||
                CoopCampaignMissionChannel.Digest(CoopCampaignMissionChannel.ReadBounded(_pendingResultPath,
                    CoopCampaignMissionChannel.MaxRosterBytes)) != expectedDigest)
                throw new InvalidDataException("The retained authoritative result changed before application.");
        }

        private static bool ValueChanged(string key, Dictionary<string, string> before, Dictionary<string, string> after) =>
            before.TryGetValue(key, out string previous) != after.TryGetValue(key, out string current) || previous != current;

        // The native campaign can dispatch update callbacks even with dt=0 in
        // its first ticks. Capture before dispatch, leaving the stock update and
        // its ordinary derived-state recalculations in charge.
        [HarmonyPatch(typeof(CampaignWorld), "Tick")]
        private static class CaptureResumeProgressPatch
        {
            [HarmonyPriority(Priority.First)]
            private static void Prefix(CampaignWorld __instance, out CoopHostCampaignCheckpoint __state)
            {
                __state = null;
                CoopHostCampaignCheckpoint owner = _captureOwner;
                if (owner == null || !owner.OwnsResumingCampaign(__instance)) return;
                _captureOwner = null;
                try
                {
                    if (__instance.CurrentTickCount != 0)
                        throw new InvalidOperationException("The native campaign already updated.");
                    owner._preTickFingerprint = Fingerprint(__instance.SaveHandler.GetSaveMetaData());
                    if (TraceResumeProgress) __state = owner;
                }
                catch (Exception ex) { owner._captureFailure = ex; }
            }

            private static void Postfix(CampaignWorld __instance, CoopHostCampaignCheckpoint __state)
            {
                if (__state == null || !__state.OwnsResumingCampaign(__instance)) return;
                try
                {
                    var after = Fingerprint(__instance.SaveHandler.GetSaveMetaData());
                    var changes = ProgressKeys.Where(key => ValueChanged(key, __state._fingerprint, __state._preTickFingerprint) ||
                        ValueChanged(key, __state._preTickFingerprint, after)).Select(key => new {
                            Field = key,
                            Saved = __state._fingerprint.TryGetValue(key, out string saved) ? saved : null,
                            Before = __state._preTickFingerprint.TryGetValue(key, out string before) ? before : null,
                            After = after.TryGetValue(key, out string value) ? value : null
                        });
                    ModLogger.Info("HostCampaignCheckpoint: first campaign update instance=" + __state._identity.BattleInstanceId +
                        " progress=" + JsonConvert.SerializeObject(changes));
                }
                catch (Exception ex) { ModLogger.Info("HostCampaignCheckpoint: one-shot progress trace failed: " + ex.Message); }
            }
        }

        internal void Complete()
        {
            if (!_protected || _saving) throw new InvalidOperationException("Checkpoint is not protected.");
            _manifest.Completed = true;
            WriteManifest();
            if (_pendingResultPath != null)
            {
                try { File.Delete(_pendingResultPath); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                { ModLogger.Info("HostCampaignCheckpoint: completed battle result copy retained: " + ex.Message); }
            }
            Dispose();
        }

        internal bool TryAbortBeforeUnload()
        {
            if (_disposed || _saving || _game == null || !ReferenceEquals(Game.Current, _game) ||
                !ReferenceEquals(CampaignWorld.Current, _campaign)) return false;
            try
            {
                if (new FileDriver().IsSaveGameFileExists(_manifest.SaveName))
                {
                    ValidateMetadata(new FileDriver().LoadMetaData(_manifest.SaveName));
                    _manifest.SaveSha256 = ReadSaveHash(_manifest.SaveName);
                    _manifest.Completed = true;
                    WriteManifest();
                }
            }
            catch (Exception ex)
            {
                ModLogger.Info("HostCampaignCheckpoint: unresolved service file retained after pre-unload abort: " + ex.Message);
            }
            finally { ReleaseInput(true); Dispose(); }
            return true;
        }

        private MetaData BuildMetadata(CampaignSaveMetaDataArgs args)
        {
            var metadata = new MetaData();
            var modules = ModuleHelper.GetModuleInfos(args.ModuleNames);
            metadata["Modules"] = string.Join(MBSaveLoad.ModuleCodeSeperator.ToString(), modules.Select(m => m.Id));
            foreach (var module in modules) metadata["Module_" + module.Id] = module.Version.ToString();
            metadata["ApplicationVersion"] = MBSaveLoad.CurrentVersion.ToString();
            metadata["CreationTime"] = DateTime.Now.Ticks.ToString(CultureInfo.InvariantCulture);
            foreach (var pair in args.OtherData) metadata[pair.Key] = pair.Value;
            metadata["CoopHostCampaignId"] = _identity.CampaignId;
            metadata["CoopHostSession"] = _identity.Session;
            metadata["CoopHostBattleInstanceId"] = _identity.BattleInstanceId;
            metadata["CoopHostCheckpointSchema"] = CoopHostCampaignCheckpointContract.Schema.ToString(CultureInfo.InvariantCulture);
            metadata["CoopHostCheckpointStorageKey"] = _manifest.StorageKey;
            if (_manifest.ApplyingTournamentResultId != null)
                metadata["CoopHostTournamentResultId"] = _manifest.ApplyingTournamentResultId;
            return metadata;
        }

        private void ValidateMetadata(MetaData metadata)
        {
            if (metadata == null || metadata["CoopHostCampaignId"] != _identity.CampaignId ||
                metadata["CoopHostSession"] != _identity.Session ||
                metadata["CoopHostBattleInstanceId"] != _identity.BattleInstanceId ||
                metadata["CoopHostCheckpointSchema"] != CoopHostCampaignCheckpointContract.Schema.ToString(CultureInfo.InvariantCulture) ||
                metadata["CoopHostCheckpointStorageKey"] != _manifest.StorageKey ||
                metadata["UniqueGameId"] != _manifest.UniqueGameId ||
                (_manifest.ApplyingTournamentResultId != null &&
                    metadata["CoopHostTournamentResultId"] != _manifest.ApplyingTournamentResultId))
                throw new InvalidDataException("Service checkpoint metadata is stale or foreign.");
        }

        private static Dictionary<string, string> Fingerprint(CampaignSaveMetaDataArgs args)
        {
            return args.OtherData.Where(p => ProgressKeys.Contains(p.Key, StringComparer.Ordinal))
                .ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
        }

        private static Dictionary<string, string> Fingerprint(MetaData metadata)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string key in ProgressKeys)
                if (metadata[key] != null) result.Add(key, metadata[key]);
            return result;
        }

        private static string ReadSaveHash(string saveName)
        {
            byte[] bytes = FileHelper.GetFileContent(FileDriver.GetSaveFilePath(saveName + ".sav"));
            if (bytes == null || bytes.Length == 0) throw new IOException("Native service save is absent or empty.");
            return CoopCampaignMissionChannel.Digest(bytes);
        }

        private void WriteManifest() => CoopCampaignMissionChannel.WriteAtomic(_manifestPath,
            System.Text.Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(_manifest)));

        private void ReleaseInput(bool restoreTime)
        {
            if (_inputHeld)
            {
                _states?.UnregisterActiveStateDisableRequest(this);
                if (restoreTime && ReferenceEquals(CampaignWorld.Current, _campaign)) _campaign.TimeControlMode = _timeMode;
                _inputHeld = false;
            }
            if (restoreTime) LoadingWindow.DisableGlobalLoadingWindow();
        }

        public void Dispose()
        {
            if (_disposed) return;
            if (_saving) throw new InvalidOperationException("A native save still owns the checkpoint lease.");
            DisarmResumeProgressCapture();
            ReleaseInput(false);
            _lease.Dispose(); _disposed = true;
            _game = null; _campaign = null; _states = null; _activeState = null;
        }
    }
}
