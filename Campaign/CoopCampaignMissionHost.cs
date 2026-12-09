using System;
using System.Diagnostics;
using System.IO;
using CoopSpectator.Infrastructure;
using CoopSpectator.Network.Messages;
using Newtonsoft.Json;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.Campaign
{
    // All entry points run on the campaign main thread. The launcher attaches the
    // exact process it owns; no discovery or adoption of an existing server.
    internal static class CoopCampaignMissionHost
    {
        private static CoopCampaignMissionEnvelope _state;
        private static TaleWorlds.CampaignSystem.Campaign _campaign;
        private static CoopCampaignMissionIntent _lastIntent;
        private static long _revision, _pulse, _nextPulse;
        private static bool _faulted, _finalApplied = true;
        private static string _appliedBattleKey = "";
        private static CoopCampaignReloadFrame _reload;
        private static long _reloadOrdinal;
        private static CoopHostBattleIdentity _hostCheckpoint;
        private static bool _holdHostBattle;
        public static bool OwnsCommands => _state != null;
        // A faulted owner must keep command ownership (no legacy fallback), but
        // cannot justify rebuilding a large roster every frame after save reload.
        public static bool CanAttemptBattleStart => _state == null ||
            (!_faulted && _reload == null && _hostCheckpoint == null && _campaign != null && ReferenceEquals(_campaign, TaleWorlds.CampaignSystem.Campaign.Current));

        internal static CoopCampaignMissionEnvelope CaptureBattleBinding()
        {
            if (!CanAttemptBattleStart || _state?.Dedicated == null || !_state.Dedicated.IsAlive() ||
                string.IsNullOrEmpty(_state.RosterSha256))
                throw new InvalidOperationException("The owned dedicated battle binding is unavailable.");
            return CoopCampaignMissionChannel.Decode(CoopCampaignMissionChannel.Encode(_state));
        }

        internal static bool OwnsAppliedFollowup(CoopHostBattleIdentity identity) =>
            identity != null && CanAttemptBattleStart && _state != null && !_finalApplied &&
            _state.Intent.Session == identity.Session && _state.CampaignId == identity.CampaignId &&
            _state.BattleInstanceId == identity.BattleInstanceId &&
            _state.RosterSha256 == identity.RosterSha256 && _appliedBattleKey == identity.RosterSha256;

        internal static void DetachForHostCheckpoint(CoopHostBattleIdentity identity)
        {
            var bound = CaptureBattleBinding();
            if (identity == null || identity.Session != bound.Intent.Session || identity.CampaignId != bound.CampaignId ||
                identity.BattleId != bound.BattleId || identity.BattleInstanceId != bound.BattleInstanceId ||
                identity.RosterSha256 != bound.RosterSha256 || _hostCheckpoint != null)
                throw new InvalidOperationException("Host checkpoint identity does not own this battle.");
            _hostCheckpoint = identity;
            _campaign = null; // No live campaign owner survives the normal teardown.
        }

        internal static void PublishProtectedHostBattle(CoopHostBattleIdentity identity)
        {
            if (_hostCheckpoint == null || !_hostCheckpoint.Matches(identity) || !_holdHostBattle)
                throw new InvalidOperationException("Only the protected checkpoint owner may publish this battle.");
            _holdHostBattle = false;
            _nextPulse = 0;
            Tick();
        }

        internal static void RebindHostCheckpoint(CoopHostBattleIdentity identity)
        {
            if (_hostCheckpoint == null || !_hostCheckpoint.Matches(identity) || _state == null || _reload != null ||
                TaleWorlds.CampaignSystem.Campaign.Current == null ||
                !BattleResultWritebackJournalBehavior.TryGetActiveCampaignId(out string campaignId) || campaignId != identity.CampaignId)
                throw new InvalidOperationException("Restored host campaign binding is unavailable.");
            _campaign = TaleWorlds.CampaignSystem.Campaign.Current;
            _hostCheckpoint = null;
            _holdHostBattle = false;
            _nextPulse = 0;
            RefreshWoundedHostMenu();
        }

        // Stock menus evaluate option conditions only on Refresh. The wounded-host
        // attack condition depends on CanAttemptBattleStart, which turns true after
        // the menu of a loaded or restored world is already open.
        private static void RefreshWoundedHostMenu()
        {
            try
            {
                if (TaleWorlds.CampaignSystem.Hero.MainHero?.IsWounded == true && CanAttemptBattleStart)
                    TaleWorlds.CampaignSystem.Campaign.Current?.CurrentMenuContext?.Refresh();
            }
            catch (Exception ex)
            {
                ModLogger.Error("CampaignMissionHost: could not refresh the wounded host menu.", ex);
            }
        }

        internal static void AbandonHostCheckpoint(CoopHostBattleIdentity identity)
        {
            RebindHostCheckpoint(identity);
            // A verified restore without an outcome abandons only this owned
            // server stage through the existing native teardown/reset handshake.
            _campaign = null;
            ObserveCampaignLoaded();
        }

        internal static void CancelPreparedHostBattle(CoopHostBattleIdentity identity = null)
        {
            if (!_holdHostBattle || _state == null) return;
            if (_hostCheckpoint != null)
            {
                if (identity == null || !_hostCheckpoint.Matches(identity) ||
                    TaleWorlds.CampaignSystem.Campaign.Current == null ||
                    !BattleResultWritebackJournalBehavior.TryGetActiveCampaignId(out string activeId) || activeId != identity.CampaignId) return;
                _campaign = TaleWorlds.CampaignSystem.Campaign.Current;
                _hostCheckpoint = null;
            }
            _state.BattleId = _state.BattleInstanceId = _state.Scene = _state.GameType = _state.RosterSha256 = "";
            _state.Intent = new CoopCampaignMissionIntent { Session = _state.Intent.Session };
            _appliedBattleKey = ""; _finalApplied = true; _holdHostBattle = false;
            _nextPulse = 0;
            RefreshWoundedHostMenu();
        }

        internal static void ObserveCampaignLoaded()
        {
            var campaign = TaleWorlds.CampaignSystem.Campaign.Current;
            // The checkpoint owner verifies and explicitly rebinds its exact
            // restored campaign. Ordinary reload must still create a new epoch.
            if (_hostCheckpoint != null) return;
            if (_state == null || campaign == null || ReferenceEquals(_campaign, campaign)) return;
            if (_state.Dedicated == null || !_state.Dedicated.IsAlive() ||
                !BattleResultWritebackJournalBehavior.TryGetActiveCampaignId(out string campaignId))
            { Fail("reload-owned-binding-unavailable"); return; }
            _reload = new CoopCampaignReloadFrame { Binding = new CoopCampaignMissionEnvelope {
                Host = _state.Host, Dedicated = _state.Dedicated, CampaignId = campaignId,
                Epoch = Guid.NewGuid().ToString("N"), Pulse = 1,
                Intent = new CoopCampaignMissionIntent { Session = _state.Intent.Session,
                    Revision = checked(++_reloadOrdinal), Kind = CoopCampaignMissionIntentKind.Hold } } };
            _campaign = campaign; _faulted = false; _nextPulse = 0;
            ModLogger.Info("CampaignMissionHost: loaded world queued for owned-session reset.");
        }

        public static void Prepare(ProcessStartInfo start)
        {
            start.EnvironmentVariables.Remove(CoopCampaignMissionChannel.SessionEnvironment);
            if (!ExperimentalFeatures.EnableAutomaticCampaignMissions) return;
            Reset();
            if (TaleWorlds.CampaignSystem.Campaign.Current == null ||
                !BattleResultWritebackJournalBehavior.TryGetActiveCampaignId(out string campaignId))
                throw new InvalidOperationException("Automatic missions require an active campaign binding.");
            _campaign = TaleWorlds.CampaignSystem.Campaign.Current;
            string session = Guid.NewGuid().ToString("N");
            using (var process = Process.GetCurrentProcess())
                _state = new CoopCampaignMissionEnvelope { CampaignId = campaignId, Epoch = Guid.NewGuid().ToString("N"), Host = CoopMissionProcessIdentity.Capture(process),
                    Intent = new CoopCampaignMissionIntent { Session = session } };
            CoopCampaignMissionChannel.HostSession = session;
            start.EnvironmentVariables[CoopCampaignMissionChannel.SessionEnvironment] = session;
        }

        public static void Attach(Process dedicated)
        {
            if (_state == null) return;
            try { _state.Dedicated = CoopMissionProcessIdentity.Capture(dedicated); }
            catch { Fail("dedicated-identity-unavailable"); return; }
            // The server may be started while the encounter menu is already open.
            RefreshWoundedHostMenu();
        }

        public static void Reset()
        {
            // A former session's pulse expires; never delete a path owned by another process.
            _state = null; _campaign = null; _lastIntent = null;
            _revision = _pulse = _nextPulse = 0; _faulted = false;
            _appliedBattleKey = ""; _finalApplied = true;
            _reload = null; _reloadOrdinal = 0;
            _hostCheckpoint = null;
            _holdHostBattle = false;
            CoopCampaignMissionChannel.HostSession = null;
        }

        public static bool QueueBattle(bool publishImmediately = true)
        {
            if (_state == null || !CanAttemptBattleStart) return false;
            try
            {
                byte[] bytes = CoopCampaignMissionChannel.ReadBounded(BattleRosterFileHelper.GetRosterFilePath(), CoopCampaignMissionChannel.MaxRosterBytes);
                var dto = JsonConvert.DeserializeObject<BattleRosterFileDto>(System.Text.Encoding.UTF8.GetString(bytes));
                BattleSnapshotMessage battle = dto?.Snapshot;
                if (battle == null || battle.CampaignId != _state.CampaignId || string.IsNullOrEmpty(battle.BattleId) ||
                    string.IsNullOrEmpty(battle.BattleInstanceId) || battle.Sides == null || battle.Sides.Count == 0 ||
                    !CoopCampaignMissionChannel.IsToken(battle.MultiplayerScene) || !CoopCampaignMissionChannel.IsToken(battle.MultiplayerGameType)) return false;
                string key = CoopCampaignMissionChannel.Digest(bytes);
                if (_state.Intent.BattleKey == key) return true;
                if (!string.IsNullOrEmpty(_state.Intent.BattleKey) && _appliedBattleKey != _state.Intent.BattleKey)
                    return false;
                CoopCampaignMissionChannel.WriteAtomic(Path.Combine(
                    CoopCampaignMissionChannel.DirectoryFor(_state.Intent.Session), "host_roster.json"), bytes);
                _state.BattleId = battle.BattleId; _state.BattleInstanceId = battle.BattleInstanceId;
                _state.Scene = battle.MultiplayerScene; _state.GameType = battle.MultiplayerGameType;
                _state.RosterSha256 = key; _state.Intent.BattleKey = key;
                _holdHostBattle = !publishImmediately;
                _finalApplied = false;
                _nextPulse = 0;
                Tick();
                return !_faulted;
            }
            catch (Exception) { Fail("battle-intent-publication-failed"); return false; }
        }

        internal static bool QueueTournament(CoopTournamentOpening opening)
        {
            if (_state?.Dedicated?.IsAlive() != true || !CanAttemptBattleStart || !_finalApplied ||
                opening?.CanOpenArena() != true || !opening.CreationTicks.HasValue ||
                opening.Session != _state.Intent.Session || opening.CampaignId != _state.CampaignId ||
                !CoopCampaignMissionChannel.IsToken(opening.ArenaScene))
                return false;

            byte[] bytes = System.Text.Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(opening));
            if (bytes.Length > CoopTournamentOpening.MaxBytes)
                return false;
            CoopCampaignMissionChannel.WriteAtomic(Path.Combine(
                CoopCampaignMissionChannel.DirectoryFor(opening.Session), CoopTournamentResult.OpeningFile), bytes);
            _state.BattleId = opening.BattleId;
            _state.BattleInstanceId = opening.OpeningId;
            _state.Scene = opening.ArenaScene;
            _state.GameType = CoopTournamentOpening.GameModeId;
            _state.RosterSha256 = _state.Intent.BattleKey = CoopCampaignMissionChannel.Digest(bytes);
            _holdHostBattle = true;
            _finalApplied = false;
            _nextPulse = 0;
            return true;
        }

        internal static void ObserveTournamentApplied(CoopHostBattleIdentity identity, string resultId)
        {
            // The restored save is already verified. A vanished server has no
            // mission left to acknowledge and cannot invalidate the local result.
            if (_state?.Dedicated?.IsAlive() != true) return;
            if (!CanAttemptBattleStart || _state.GameType != CoopTournamentOpening.GameModeId ||
                identity.Session != _state.Intent.Session || identity.CampaignId != _state.CampaignId ||
                identity.BattleId != _state.BattleId || identity.BattleInstanceId != _state.BattleInstanceId ||
                identity.RosterSha256 != _state.Intent.BattleKey ||
                resultId != CoopTournamentOpening.ResultIdFor(identity.BattleInstanceId) ||
                !BattleResultWritebackJournalBehavior.IsConsumed(resultId))
                throw new InvalidOperationException("The applied tournament no longer owns the dedicated stage.");

            _appliedBattleKey = _state.Intent.BattleKey;
            _finalApplied = true;
            _nextPulse = 0;
        }

        // Called only at the validated applied-result journal boundary, not on file read.
        public static void ObserveApplied(CoopBattleResultBridgeFile.BattleResultSnapshot result, bool followupPending)
        {
            if (_state == null || _reload != null || !CanAttemptBattleStart || result == null || result.CampaignId != _state.CampaignId ||
                result.BattleId != _state.BattleId || result.BattleInstanceId != _state.BattleInstanceId) return;
            _appliedBattleKey = _state.Intent.BattleKey;
            _finalApplied = result.IsFinalStage && !followupPending;
            _nextPulse = 0;
        }

        public static void Tick()
        {
            if (_state == null || _faulted || _state.Dedicated == null) return;
            long now = Stopwatch.GetTimestamp();
            if (now < _nextPulse) return;
            _nextPulse = now + Stopwatch.Frequency;
            try
            {
                // Loading temporarily removes/replaces Campaign.Current. Wait for
                // its session-launched callback instead of faulting the process pair.
                if (_hostCheckpoint == null && !ReferenceEquals(_campaign, TaleWorlds.CampaignSystem.Campaign.Current)) return;
                if (!_state.Dedicated.IsAlive()) { Fail("dedicated-identity-lost"); return; }
                if (_reload != null)
                {
                    _reload.Binding.SentTimestamp = now;
                    _reload.Binding.Pulse = checked(_reload.Binding.Pulse + 1);
                    CoopCampaignMissionReloadChannel.Write(_reload);
                    var acknowledgement = CoopCampaignMissionReloadChannel.Read(_state.Intent.Session, true);
                    if (!_reload.Matches(acknowledgement) ||
                        !CoopCampaignMissionChannel.IsFresh(acknowledgement.Binding, now, Stopwatch.Frequency)) return;
                    _state.CampaignId = _reload.Binding.CampaignId; _state.Epoch = _reload.Binding.Epoch;
                    _state.BattleId = _state.BattleInstanceId = _state.Scene = _state.GameType = _state.RosterSha256 = "";
                    _state.Intent = new CoopCampaignMissionIntent { Session = _state.Intent.Session };
                    _appliedBattleKey = ""; _finalApplied = true; _lastIntent = null; _reload = null;
                    ModLogger.Info("CampaignMissionHost: owned-session reset acknowledged; loaded world active.");
                    RefreshWoundedHostMenu();
                }
                if (_hostCheckpoint == null && (!BattleResultWritebackJournalBehavior.TryGetActiveCampaignId(out string campaignId) || campaignId != _state.CampaignId))
                { Fail("loaded-campaign-binding-unavailable"); return; }
                // Once final results are applied, Loot-mode screens are map-backed
                // read-only presentation too. The existing final/applied-key gates
                // still forbid returning during an intermediate siege/hideout stage.
                bool onMap = _hostCheckpoint == null && Mission.Current == null &&
                    (GameStateManager.Current?.ActiveState is TaleWorlds.CampaignSystem.GameState.MapState ||
                     CoopCampaignAftermathCapture.IsAftermathState(GameStateManager.Current?.ActiveState));
                bool awaitingBattle = !string.IsNullOrEmpty(_state.Intent.BattleKey) && _appliedBattleKey != _state.Intent.BattleKey;
                var intent = new CoopCampaignMissionIntent {
                    Session = _state.Intent.Session, BattleKey = _state.Intent.BattleKey ?? "",
                    Kind = awaitingBattle && !_holdHostBattle ? CoopCampaignMissionIntentKind.Battle : onMap && _finalApplied ? CoopCampaignMissionIntentKind.Map : CoopCampaignMissionIntentKind.Hold,
                    HostOnGlobalMap = onMap, AftermathApplied = !string.IsNullOrEmpty(_appliedBattleKey),
                    AppliedBattleKey = _appliedBattleKey, FollowupStagePending = !_finalApplied };
                if (_lastIntent == null || !_lastIntent.SameContent(intent)) _revision = checked(_revision + 1);
                intent.Revision = _revision;
                _state.Intent = intent;
                _state.Pulse = checked(++_pulse); _state.SentTimestamp = now;
                CoopCampaignMissionChannel.Write(_state);
                _lastIntent = intent.Copy();
            }
            catch (Exception) { Fail("intent-publication-failed"); }
        }

        private static void Fail(string reason)
        {
            if (_faulted) return;
            _faulted = true;
            ModLogger.Info("CampaignMissionHost: stopped automatic transitions: " + reason);
            UiFeedback.ShowMessageDeferred("Coop: automatic mission transitions stopped (" + reason + "). Restart the owned server after inspection.");
        }
    }
}
