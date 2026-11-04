using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using CoopSpectator.Infrastructure;
using CoopSpectator.Infrastructure.Automation;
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
        private readonly CoopHostBattleIdentity _identity;
        private readonly string _directory, _manifestPath;
        private readonly ConstructorInfo _managerConstructor;
        private readonly FileStream _lease;
        private readonly CoopHostCampaignCheckpointRecord _manifest;
        private Game _game;
        private CampaignWorld _campaign;
        private GameStateManager _states;
        private TaleWorlds.Core.GameState _activeState;
        private CampaignTimeControlMode _timeMode;
        private Dictionary<string, string> _fingerprint;
        private bool _saving, _protected, _inputHeld, _disposed;

        internal bool IsProtected => _protected;
        internal string SaveName => _manifest.SaveName;
        internal string SaveSha256 => _manifest.SaveSha256;

        internal CoopHostCampaignCheckpoint(CoopHostBattleIdentity identity)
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

        internal void Save(Action<bool, string> completed) => SaveCore(completed, afterResult: false);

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
            if (!_protected || _disposed || Game.Current != null || MBGameManager.Current != null ||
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
            return (MBGameManager)_managerConstructor.Invoke(new object[] { loaded });
        }

        internal void VerifyResumedCampaign()
        {
            if (!_protected || CampaignWorld.Current == null || Game.Current == null ||
                Game.Current.GameManager.GetType().AssemblyQualifiedName != _manifest.ManagerType ||
                CampaignWorld.Current.UniqueGameId != _manifest.UniqueGameId ||
                !BattleResultWritebackJournalBehavior.TryGetActiveCampaignId(out string campaignId) ||
                !CoopHostCampaignCheckpointContract.CanResume(_identity, _manifest,
                    ReadSaveHash(_manifest.SaveName), CampaignWorld.Current.UniqueGameId, campaignId,
                    new FileDriver().LoadMetaData(_manifest.SaveName)?["CoopHostBattleInstanceId"], true) ||
                MBSaveLoad.ActiveSaveSlotName != _manifest.OriginalSaveSlot)
                throw new InvalidOperationException("Resumed campaign does not match the protected current progress.");
            var current = Fingerprint(CampaignWorld.Current.SaveHandler.GetSaveMetaData());
            if (_fingerprint.Count != current.Count || _fingerprint.Any(pair =>
                !current.TryGetValue(pair.Key, out string value) || value != pair.Value))
                throw new InvalidOperationException("Campaign progress fingerprint changed across the mode cycle.");
        }

        internal void Complete()
        {
            if (!_protected || _saving) throw new InvalidOperationException("Checkpoint is not protected.");
            _manifest.Completed = true;
            WriteManifest();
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
            var keys = new HashSet<string>(new[] { "UniqueGameId", "MainHeroLevel", "MainHeroGold", "MainPartyFood",
                "ClanInfluence", "ClanFiefs", "MainPartyShipCount", "MainPartyHealthyMemberCount",
                "MainPartyPrisonerMemberCount", "MainPartyWoundedMemberCount", "CharacterName", "DayLong",
                "IronmanMode", "HealthPercentage" }, StringComparer.Ordinal);
            return args.OtherData.Where(p => keys.Contains(p.Key)).ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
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
            ReleaseInput(false);
            _lease.Dispose(); _disposed = true;
            _game = null; _campaign = null; _states = null; _activeState = null;
        }
    }
}
