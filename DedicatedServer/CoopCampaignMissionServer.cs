using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using CoopSpectator.Campaign;
using CoopSpectator.Infrastructure;
using CoopSpectator.Infrastructure.Hideout;
using CoopSpectator.MissionBehaviors;
using CoopSpectator.Network;
using Newtonsoft.Json;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.DedicatedServer
{
    // Production main-thread adapter, independent of test automation. Native commands
    // retain ListedServer's LoadMission/topology flow; never call StartMultiplayerGame.
    internal static class CoopCampaignMissionServer
    {
        private static string _session, _failure, _instance, _completedBattleKey;
        private static CoopCampaignMissionLifecycle _lifecycle;
        private static CoopCampaignMissionEnvelope _battle;
        private static CoopMissionProcessIdentity _self;
        private static CoopCampaignMissionAdmission _admission;
        private static Mission _ownedMission;
        private static bool _ownedMap, _opening, _initialized;
        private static long _sequence, _origin, _nextTick;
        private static MethodInfo _idle, _startMission, _endMission, _updateLobby;
        private static FieldInfo _nativeBattleIndex;
        private static PropertyInfo _managerInstance, _listedServer, _registered, _playing;
        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        private static double _lastFreshAt;
        private static CoopCampaignMissionOpening<Mission> _dispatchOpening;
        private static CoopTournamentOpening _dispatchTournament;
        private static CoopOpenSeaDuelArena _dispatchOpenSeaDuel;
        private static Mission _closingMission;
        private static bool _dispatchClosing;
        private static readonly CoopCampaignMissionReload Reload = new CoopCampaignMissionReload();
        private static CoopCampaignReloadFrame _reloadFrame;
        private static CoopMissionProcessIdentity _boundHost;
        private static string _hostResultSha256;
        private static string _registeredHostServerName;

        internal static void InstallHostRegistrationIdentity()
        {
            if (!ExperimentalFeatures.EnableHostBattleParticipation ||
                !Guid.TryParseExact(Environment.GetEnvironmentVariable(CoopCampaignMissionChannel.SessionEnvironment), "N", out _)) return;
            Type server = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a =>
                a.GetName().Name == "TaleWorlds.MountAndBlade.Diamond")?.GetType("TaleWorlds.MountAndBlade.Diamond.CustomBattleServer", true);
            // The full 1.5.7 route adds streamer credentials/capacity. Keep the
            // original registration payload intact; only tag its server name.
            MethodInfo register = server?.GetMethod("RegisterGame", BindingFlags.Instance | BindingFlags.Public,
                null, new[] { typeof(int), typeof(string), typeof(string), typeof(string), typeof(int),
                    typeof(string), typeof(string), typeof(int), typeof(string), typeof(string),
                    typeof(string), typeof(string), typeof(int), typeof(string), typeof(int) }, null);
            if (register == null) throw new InvalidOperationException("The exact native custom-server registration route is unavailable.");
            new Harmony("com.coopspectator.dedicated.host-registration").Patch(register,
                prefix: new HarmonyMethod(typeof(CoopCampaignMissionServer), nameof(TagHostRegistration)));
        }

        private static void TagHostRegistration(ref string serverName)
        {
            serverName = CoopHostBattleServerIdentity.Tag(serverName,
                Environment.GetEnvironmentVariable(CoopCampaignMissionChannel.SessionEnvironment));
            _registeredHostServerName = serverName;
        }

        private static bool IsOwnedBattle(Mission mission) => _lifecycle != null && !_ownedMap &&
            mission != null && ReferenceEquals(mission, _ownedMission);

        internal static bool IsOwnedNavalBattle(Mission mission) => IsOwnedBattle(mission) &&
            mission.GetMissionBehavior<CoopOpenSeaDuelArena>() != null;

        // Only this session's adapter can authorize a completed battle close.
        // Native warmup must not reset the scene while the host applies its result.
        private static bool AllowWarmupTick(MultiplayerWarmupComponent __instance) =>
            !IsOwnedBattle(__instance.Mission) || _completedBattleKey != _battle?.Intent.BattleKey;

        private static bool AllowLobbyEnding(MissionLobbyComponent __instance) =>
            !IsOwnedBattle(__instance.Mission) ||
            (_dispatchClosing && ReferenceEquals(__instance.Mission, _closingMission));

        private static void SelectCloseTimer(MultiplayerTimerComponent __instance, ref float duration)
        {
            // Zero removes presentation pacing, not a persistence/readiness gate.
            // Keep native Ending broadcast, UDP tick, UnloadMission and teardown.
            if (_dispatchClosing && ReferenceEquals(__instance.Mission, _closingMission) &&
                __instance.Mission.GetMissionBehavior<MissionLobbyComponent>()?.CurrentMultiplayerState ==
                    MissionLobbyComponent.MultiplayerGameState.Ending)
                duration = 0f;
        }

        private static void InstallCloseGuards()
        {
            var harmony = new Harmony("com.coopspectator.dedicated.owned-mission-close");
            harmony.Patch(AccessTools.Method(typeof(MultiplayerWarmupComponent), "OnPreDisplayMissionTick"),
                prefix: new HarmonyMethod(typeof(CoopCampaignMissionServer), nameof(AllowWarmupTick)));
            harmony.Patch(AccessTools.Method(typeof(MissionLobbyComponent), "SetStateEndingAsServer"),
                prefix: new HarmonyMethod(typeof(CoopCampaignMissionServer), nameof(AllowLobbyEnding)));
            harmony.Patch(AccessTools.Method(typeof(MultiplayerTimerComponent), "StartTimerAsServer"),
                prefix: new HarmonyMethod(typeof(CoopCampaignMissionServer), nameof(SelectCloseTimer)));
        }

        // Called by the existing OpenNew postfix; no native state mutation.
        internal static void ObserveNativeOpening(Mission mission)
        {
            _dispatchOpening?.Observe(mission, System.Threading.Thread.CurrentThread.ManagedThreadId);
        }

        public static void Tick()
        {
            if (!ExperimentalFeatures.EnableAutomaticCampaignMissions) return;
            long now = Stopwatch.GetTimestamp();
            if (now < _nextTick) return;
            _nextTick = now + Stopwatch.Frequency / 4;
            try
            {
                if (!_initialized)
                {
                    _initialized = true;
                    _session = Environment.GetEnvironmentVariable(CoopCampaignMissionChannel.SessionEnvironment);
                    if (string.IsNullOrEmpty(_session)) return; // Manual server: no ownership to adopt.
                    InstallCloseGuards();
                    _lifecycle = new CoopCampaignMissionLifecycle(_session, CoopCampaignMissionLifecycle.NativeTransitionTimeoutSeconds);
                    using (var process = Process.GetCurrentProcess()) _self = CoopMissionProcessIdentity.Capture(process);
                    _admission = new CoopCampaignMissionAdmission(_session, _self);
                    CoopCampaignMissionChannel.ResultPublished = OnResultPublished;
                }
                if (_lifecycle == null) return;
                object manager = GetManager();
                bool ready = manager != null && (bool)_idle.Invoke(manager, null) && ListedReady(manager);
                object active = GameStateManager.Current?.ActiveState;
                Mission mission = Mission.Current;
                bool canStart = ready && mission == null && active != null && active.GetType().GetInterfaces().Any(
                    type => type.FullName == "TaleWorlds.MountAndBlade.ListedServer.IIntermissionState");
                bool owned = mission != null && ReferenceEquals(mission, _ownedMission);
                bool canEnd = GetCloseRoute(ready, active, mission, owned) != CoopCampaignMissionCloseRoute.Unavailable;
                if (_opening && owned && mission.CurrentState == Mission.State.Continuing) _opening = false;
                // OpenNew can return before Mission.Current is assigned. That
                // gap is not teardown/intermission and must never earn a reset ack.
                if (ProcessReload(now, manager, mission, owned, canStart && !_opening, canEnd && !_opening)) return;
                if (_failure != null) return;
                CoopCampaignMissionEnvelope envelope = ReadAdmitted(now);
                if (envelope != null) { _lastFreshAt = Clock.Elapsed.TotalSeconds; _boundHost = envelope.Host; }
                else if (Clock.Elapsed.TotalSeconds - _lastFreshAt > 300)
                { Fail("host-session-expired"); return; }
                if (owned && _ownedMap && !_opening)
                    CoopOpenSeaServerCatalog.Observe(envelope);
                bool readyObservation = !_opening || (owned && mission.CurrentState == Mission.State.Continuing);
                if (_opening && readyObservation) _opening = false;
                var observed = new CoopCampaignMissionObservation {
                    Session = _session, Sequence = checked(++_sequence), Fresh = readyObservation,
                    Kind = mission == null ? CoopCampaignObservedMissionKind.Intermission : !owned ? CoopCampaignObservedMissionKind.Other :
                        _ownedMap ? CoopCampaignObservedMissionKind.Map : CoopCampaignObservedMissionKind.Battle,
                    MissionInstance = owned ? _instance : mission == null ? null : "unowned",
                    OriginCommand = owned ? _origin : 0, BattleKey = owned && !_ownedMap ? _battle?.Intent.BattleKey : null,
                    CanStart = canStart, CanEnd = canEnd, CompletedBattleKey = _completedBattleKey };
                if (envelope != null && _registeredHostServerName != null)
                {
                    var naval = owned ? mission.GetMissionBehavior<CoopOpenSeaDuelArena>() : null;
                    var acknowledgement = CoopCampaignMissionChannel.Decode(CoopCampaignMissionChannel.Encode(envelope));
                    acknowledgement.SentTimestamp = now;
                    acknowledgement.Pulse = _sequence;
                    new CoopHostBattleServerObservation {
                        Binding = acknowledgement, Sequence = _sequence,
                        BattleReady = (naval == null || (naval.ManifestBytes != null && naval.Failure == null)) &&
                            readyObservation && owned && !_ownedMap && !_opening &&
                            mission.CurrentState == Mission.State.Continuing &&
                            _battle?.Intent.BattleKey == envelope.Intent.BattleKey &&
                            _battle?.BattleInstanceId == envelope.BattleInstanceId,
                        MissionInstance = owned ? _instance : null,
                        CompletedBattleKey = _completedBattleKey,
                        Failure = naval != null && readyObservation
                            ? naval.Failure
                            : owned && mission.GetMissionBehavior<CoopTournamentArena>()?.Failed == true
                                ? "owned-tournament-arena-failed" : null,
                        LobbyServerName = _registeredHostServerName, Port = ReadLobbyPort(manager),
                        ResultSha256 = _hostResultSha256 }.Write();
                }
                var decision = _lifecycle.Step(envelope?.Intent, observed, Clock.Elapsed.TotalSeconds);
                if (decision.Action == CoopCampaignMissionAction.Fault) { Fail(decision.Reason); return; }
                if (decision.Action == CoopCampaignMissionAction.Wait) return;
                if (decision.Action == CoopCampaignMissionAction.EndMap || decision.Action == CoopCampaignMissionAction.EndBattle)
                {
                    bool closingMap = decision.Action == CoopCampaignMissionAction.EndMap;
                    if (!owned || _ownedMap != closingMap || decision.MissionInstance != _instance || !canEnd ||
                        (!closingMap && (decision.BattleKey != _completedBattleKey || decision.BattleKey != _battle?.Intent.BattleKey)))
                        throw new InvalidOperationException("mission-close-identity-mismatch");
                    _closingMission = mission;
                    _dispatchClosing = true;
                    try { CloseOwnedMission(manager, mission); }
                    finally { _dispatchClosing = false; _closingMission = null; }
                }
                else
                {
                    if (!canStart || envelope == null) throw new InvalidOperationException("start-readiness-lost");
                    Start(decision, envelope);
                }
                ModLogger.Info("CampaignMissionServer: dispatched " + decision.Action + " command=" + decision.Command);
            }
            catch (Exception ex)
            {
                if (_failure == null)
                    ModLogger.Error("CampaignMissionServer: automatic transition failed.", ex);
                Fail("adapter-" + ex.GetType().Name);
            }
        }

        private static CoopCampaignMissionEnvelope ReadAdmitted(long now)
        {
            var value = _admission.Admit(CoopCampaignMissionChannel.Read(_session), now, Stopwatch.Frequency, host => host.IsAlive());
            return value;
        }

        private static int ReadLobbyPort(object manager)
        {
            object adapter = _listedServer?.GetValue(manager);
            object server = adapter?.GetType().GetProperty("DedicatedCustomGameServer")?.GetValue(adapter);
            return server?.GetType().FullName == "TaleWorlds.MountAndBlade.Diamond.CustomBattleServer" &&
                server.GetType().GetProperty("Port")?.GetValue(server) is int port ? port : 0;
        }

        private static bool ProcessReload(long now, object manager, Mission mission, bool owned, bool canStart, bool canEnd)
        {
            var request = CoopCampaignMissionReloadChannel.Read(_session, false);
            if (request != null && _self.Matches(request.Binding.Dedicated) && request.Binding.Host.IsAlive() &&
                (_boundHost == null || _boundHost.Matches(request.Binding.Host)) &&
                CoopCampaignMissionChannel.IsFresh(request.Binding, now, Stopwatch.Frequency) && Reload.Request(request.Request))
            {
                _boundHost = request.Binding.Host;
                if (Reload.IsPending) { _reloadFrame = request; _failure = null; }
                else PublishReloadAcknowledgement(request, now); // Completed duplicate: never re-close/re-clear.
            }
            if (!Reload.IsPending) return false;
            if (_reloadFrame == null || !_reloadFrame.Binding.Host.IsAlive() ||
                !CoopCampaignMissionChannel.IsFresh(_reloadFrame.Binding, now, Stopwatch.Frequency)) return true;
            var decision = Reload.Step(mission == null ? CoopCampaignObservedMissionKind.Intermission :
                !owned ? CoopCampaignObservedMissionKind.Other : _ownedMap ? CoopCampaignObservedMissionKind.Map : CoopCampaignObservedMissionKind.Battle,
                owned ? _instance : mission == null ? null : "unowned", owned, canEnd, canStart);
            if (decision.Action == CoopCampaignReloadAction.Fault) { Fail(decision.Reason); return true; }
            if (decision.Action == CoopCampaignReloadAction.EndOwnedMission)
            {
                if (!owned || !canEnd || decision.MissionInstance != _instance)
                    throw new InvalidOperationException("reload-close-identity-mismatch");
                _closingMission = mission; _dispatchClosing = true;
                try { CloseOwnedMission(manager, mission); }
                finally { _dispatchClosing = false; _closingMission = null; }
                ModLogger.Info("CampaignMissionServer: closing abandoned owned mission for save reload.");
            }
            else if (decision.Action == CoopCampaignReloadAction.Acknowledge)
            {
                // No old native mission remains. Preserve dynamic native resources
                // until this boundary; discard only the retired battle's state.
                if (mission != null || !canStart || !_reloadFrame.Request.Same(decision.Request))
                    throw new InvalidOperationException("reload-cleanup-readiness-lost");
                BattleSnapshotRuntimeState.Clear("campaign-save-reload");
                CoopPreMissionTopologyRuntimeState.Clear("campaign-save-reload");
                CoopCampaignMissionChannel.WriteAtomic(BattleRosterFileHelper.GetRosterFilePath(), System.Text.Encoding.UTF8.GetBytes("{}"));
                _battle = null; _ownedMission = null; _ownedMap = false; _opening = false;
                _completedBattleKey = null; _hostResultSha256 = null; _instance = null; _origin = _sequence = 0; _dispatchOpening = null;
                _lifecycle = new CoopCampaignMissionLifecycle(_session, CoopCampaignMissionLifecycle.NativeTransitionTimeoutSeconds);
                _admission = new CoopCampaignMissionAdmission(_session, _self,
                    decision.Request.Epoch, decision.Request.CampaignId, _boundHost);
                PublishReloadAcknowledgement(_reloadFrame, now);
                if (!Reload.Commit(decision.Request)) throw new InvalidOperationException("reload-commit-identity-lost");
                _reloadFrame = null; _lastFreshAt = Clock.Elapsed.TotalSeconds;
                ModLogger.Info("CampaignMissionServer: cleared abandoned state and acknowledged loaded world.");
            }
            return true;
        }

        private static void PublishReloadAcknowledgement(CoopCampaignReloadFrame request, long now)
        {
            var previous = CoopCampaignMissionReloadChannel.Read(_session, true);
            if (request.Matches(previous) && CoopCampaignMissionChannel.IsFresh(previous.Binding, now, Stopwatch.Frequency)) return;
            var binding = CoopCampaignMissionChannel.Decode(CoopCampaignMissionChannel.Encode(request.Binding));
            binding.SentTimestamp = now;
            CoopCampaignMissionReloadChannel.Write(new CoopCampaignReloadFrame { Acknowledgement = true, Binding = binding });
        }

        private static void Start(CoopCampaignMissionDecision decision, CoopCampaignMissionEnvelope value)
        {
            bool map = decision.Action == CoopCampaignMissionAction.StartMap;
            bool tournament = !map && value.GameType == CoopTournamentOpening.GameModeId;
            bool naval = !map && value.GameType == CoopOpenSeaOpening.DuelGameModeId;
            CoopTournamentOpening tournamentOpening = null;
            CoopOpenSeaDuelArena navalArena = null;
            string scene = CoopCampaignMapPrototypeContract.MissionBootstrapScene;
            string gameType = CoopCampaignMapPrototypeContract.GameModeId;
            if (tournament)
            {
                byte[] bytes = CoopCampaignMissionChannel.ReadBounded(Path.Combine(
                    CoopCampaignMissionChannel.DirectoryFor(_session), CoopTournamentResult.OpeningFile), CoopTournamentOpening.MaxBytes);
                if (CoopCampaignMissionChannel.Digest(bytes) != value.RosterSha256 || decision.BattleKey != value.RosterSha256)
                    throw new InvalidDataException("Tournament opening digest mismatch.");
                tournamentOpening = JsonConvert.DeserializeObject<CoopTournamentOpening>(System.Text.Encoding.UTF8.GetString(bytes));
                if (tournamentOpening?.CanOpenArena() != true || !tournamentOpening.CreationTicks.HasValue ||
                    tournamentOpening.Session != _session || tournamentOpening.CampaignId != value.CampaignId ||
                    tournamentOpening.BattleId != value.BattleId || tournamentOpening.OpeningId != value.BattleInstanceId ||
                    tournamentOpening.ArenaScene != value.Scene)
                    throw new InvalidDataException("Tournament opening identity mismatch.");
                scene = value.Scene;
                gameType = value.GameType;
                BattleSnapshotRuntimeState.Clear("owned-tournament");
                CoopPreMissionTopologyRuntimeState.Clear("owned-tournament");
            }
            else if (!map)
            {
                byte[] bytes = CoopCampaignMissionChannel.ReadBounded(
                    Path.Combine(CoopCampaignMissionChannel.DirectoryFor(_session), "host_roster.json"), CoopCampaignMissionChannel.MaxRosterBytes);
                if (CoopCampaignMissionChannel.Digest(bytes) != value.RosterSha256 || decision.BattleKey != value.RosterSha256)
                    throw new InvalidDataException("Roster digest mismatch.");
                var roster = JsonConvert.DeserializeObject<BattleRosterFileDto>(System.Text.Encoding.UTF8.GetString(bytes));
                var battle = roster?.Snapshot;
                if (battle == null || battle.BattleId != value.BattleId || battle.BattleInstanceId != value.BattleInstanceId ||
                    battle.CampaignId != value.CampaignId || battle.MultiplayerScene != value.Scene || battle.MultiplayerGameType != value.GameType ||
                    battle.Sides == null || battle.Sides.Count == 0) throw new InvalidDataException("Roster identity mismatch.");
                scene = value.Scene; gameType = value.GameType;
                bool day = CoopHideoutBossPhaseContract.IsHideoutScenario(battle.ScenarioContext?.ScenarioKind);
                bool night = CoopHideoutAmbushContract.IsHideoutAmbushScenario(battle.ScenarioContext?.ScenarioKind);
                if (naval)
                {
                    var prepared = CoopOpenSeaServerCatalog.PrepareDuel(battle, _session);
                    if (!CoopOpenSeaSceneBinding.TryDecodeForScenario(battle.ScenarioContext, out var binding))
                        throw new InvalidDataException("The naval scene binding is missing.");
                    navalArena = new CoopOpenSeaDuelArena(prepared.Opening, binding, prepared.Attacker, prepared.Defender,
                        prepared.OpeningJson, battle);
                }
                else if (day || night || gameType == CoopHideoutBossPhaseContract.GameModeId || gameType == CoopHideoutAmbushContract.GameModeId)
                {
                    if (!((day && gameType == CoopHideoutBossPhaseContract.GameModeId) ||
                        (night && gameType == CoopHideoutAmbushContract.GameModeId)) ||
                        !CoopHideoutBossPhaseContract.TryNormalizeDayHideoutSceneName(scene, out string normalized) || normalized != scene)
                        throw new InvalidDataException("Hideout scene contract mismatch.");
                }
                else if (gameType != CoopGameModeIds.OfficialBattle && gameType != CoopGameModeIds.CoopBattle)
                    throw new InvalidDataException("Unsupported battle mode; no fallback.");
                // Pin this exact stage for every existing native roster/topology reader.
                // A later campaign capture writes host_roster.json, never this active file.
                CoopCampaignMissionChannel.WriteAtomic(BattleRosterFileHelper.GetRosterFilePath(), bytes);
                BattleSnapshotRuntimeState.SetCurrent(battle, "automatic-mission-pinned-roster");
            }
            GameNetwork.HandleConsoleCommand("add_map_to_usable_maps " + scene + " " + gameType);
            GameNetwork.HandleConsoleCommand("GameType " + gameType);
            GameNetwork.HandleConsoleCommand("Map " + scene);
            if (MultiplayerOptions.OptionType.Map.GetStrValue() != scene || MultiplayerOptions.OptionType.GameType.GetStrValue() != gameType)
                throw new InvalidOperationException("Native options not applied.");
            if (!map)
            {
                MultiplayerOptions.OptionType.WarmupTimeLimitInSeconds.SetValue(MultiplayerOptions.OptionType.WarmupTimeLimitInSeconds.GetMinimumValue());
                MultiplayerOptions.OptionType.RoundPreparationTimeLimit.SetValue(MultiplayerOptions.OptionType.RoundPreparationTimeLimit.GetMinimumValue());
                MultiplayerOptions.OptionType.MapTimeLimit.SetValue(MultiplayerOptions.OptionType.MapTimeLimit.GetMaximumValue());
                MultiplayerOptions.OptionType.RoundTimeLimit.SetValue(MultiplayerOptions.OptionType.RoundTimeLimit.GetMaximumValue());
                if (CoopPreMissionTopologyNetworkComponent.RequiresPreMissionContract(gameType, scene))
                {
                    int previousIndex = (int)_nativeBattleIndex.GetValue(GetManager());
                    if (previousIndex < 0 || previousIndex > 10) throw new InvalidOperationException("Native battle index out of range.");
                    var topology = GameNetwork.GetNetworkComponent<CoopPreMissionTopologyNetworkComponent>();
                    if (topology == null || !topology.TryPublishPreparedMission(previousIndex == 10 ? 0 : previousIndex + 1))
                        throw new InvalidOperationException("Pre-mission topology not published.");
                }
            }
            // OpenNew returns the object synchronously, but Mission.Current is set
            // only by the later Mission.Initialize. Capture the exact return inside
            // this dispatch, not an unrelated later Current or matching scene.
            if (_dispatchOpening != null) throw new InvalidOperationException("Nested mission dispatch.");
            int thread = System.Threading.Thread.CurrentThread.ManagedThreadId;
            var capture = new CoopCampaignMissionOpening<Mission>(thread);
            Mission opened;
            _dispatchOpening = capture;
            try
            {
                // StartMissionAux loads the physical scene without publishing its
                // lobby metadata. Use the stock rotation's complete update route
                // (current mode/map/count plus native unique-map identifier) first.
                _updateLobby.Invoke(GetManager(), null);
                _dispatchTournament = tournamentOpening;
                _dispatchOpenSeaDuel = navalArena;
                _startMission.Invoke(GetManager(), null);
                opened = capture.Complete(thread);
            }
            finally { _dispatchOpening = null; _dispatchTournament = null; _dispatchOpenSeaDuel = null; }
            if (opened == null || ReferenceEquals(opened, _ownedMission) || opened.SceneName != scene ||
                (map != (opened.GetMissionBehavior<CoopCampaignMapPrototypeNetworkController>() != null)) ||
                (tournament && opened.GetMissionBehavior<CoopTournamentArena>()?.OpeningId != value.BattleInstanceId) ||
                (naval && opened.GetMissionBehavior<CoopOpenSeaDuelArena>()?.Binding.OpeningId != value.BattleInstanceId))
                throw new InvalidOperationException("Native opening origin not proven.");
            _ownedMission = opened; _ownedMap = map; _opening = true;
            _instance = Guid.NewGuid().ToString("N"); _origin = decision.Command;
            _battle = map ? null : value;
            if (tournament)
                _completedBattleKey = _hostResultSha256 = null;
        }

        internal static CoopOpenSeaDuelArena TakeOpenSeaDuel(string scene)
        {
            var arena = _dispatchOpenSeaDuel;
            if (_dispatchOpening == null || arena == null || arena.Scene != scene)
                throw new InvalidOperationException("The naval duel must come from the owned campaign dispatcher.");
            _dispatchOpenSeaDuel = null;
            return arena;
        }

        internal static CoopTournamentOpening TakeTournamentOpening(string scene)
        {
            var opening = _dispatchTournament;
            if (_dispatchOpening == null || opening?.ArenaScene != scene)
                return null;
            _dispatchTournament = null;
            return opening;
        }

        internal static void PublishTournamentResult(Mission mission, CoopTournamentResult result)
        {
            if (_failure != null || Reload.IsPending || !IsOwnedBattle(mission) ||
                _battle?.GameType != CoopTournamentOpening.GameModeId || _completedBattleKey != null ||
                result.OpeningId != _battle.BattleInstanceId || result.ResultId != CoopTournamentOpening.ResultIdFor(_battle.BattleInstanceId) ||
                result.CampaignId != _battle.CampaignId)
                throw new InvalidOperationException("The final does not own this tournament mission.");

            byte[] bytes = System.Text.Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(result));
            CoopCampaignMissionChannel.WriteAtomic(Path.Combine(
                CoopCampaignMissionChannel.DirectoryFor(_session), CoopTournamentResult.ResultFile), bytes);
            _hostResultSha256 = CoopCampaignMissionChannel.Digest(bytes);
            _completedBattleKey = _battle.Intent.BattleKey;
        }

        private static void OnResultPublished(object mission, string campaign, string battle, string instance)
        {
            if (_failure == null && !Reload.IsPending && !_ownedMap && ReferenceEquals(mission, _ownedMission) && _battle != null &&
                _battle.GameType != CoopTournamentOpening.GameModeId &&
                campaign == _battle.CampaignId && battle == _battle.BattleId && instance == _battle.BattleInstanceId)
            {
                _hostResultSha256 = CoopCampaignMissionChannel.Digest(CoopCampaignMissionChannel.ReadBounded(
                    CoopBattleResultBridgeFile.GetResultFilePath(), CoopCampaignMissionChannel.MaxRosterBytes));
                _completedBattleKey = _battle.Intent.BattleKey;
            }
        }

        private static CoopCampaignMissionCloseRoute GetCloseRoute(bool ready, object active, Mission mission, bool owned)
        {
            var lobby = mission?.GetMissionBehavior<MissionLobbyComponent>();
            return CoopCampaignMissionClosePolicy.Select(ready, active is MissionState, owned, lobby != null,
                mission?.MissionEnded == true, mission?.CurrentState == Mission.State.Continuing,
                lobby?.CurrentMultiplayerState == MissionLobbyComponent.MultiplayerGameState.Ending);
        }

        private static void CloseOwnedMission(object manager, Mission mission)
        {
            if (!_dispatchClosing || !ReferenceEquals(mission, _closingMission) ||
                !ReferenceEquals(mission, _ownedMission) || !ReferenceEquals(Mission.Current, mission))
                throw new InvalidOperationException("mission-close-ownership-lost");
            var route = GetCloseRoute(ListedReady(manager) && (bool)_idle.Invoke(manager, null),
                GameStateManager.Current?.ActiveState, mission, true);
            if (route == CoopCampaignMissionCloseRoute.ListedManager) _endMission.Invoke(manager, null);
            else if (route == CoopCampaignMissionCloseRoute.EndedMissionLobby)
            {
                // Same native Ending/timer/UDP/UnloadMission path as the listed
                // manager, which rejects MissionEnded before reaching this call.
                // Never clear MissionEnded, replay results or unload directly.
                mission.GetMissionBehavior<MissionLobbyComponent>().SetStateEndingAsServer();
            }
            else throw new InvalidOperationException("mission-close-readiness-lost");
        }

        private static object GetManager()
        {
            if (_managerInstance == null)
            {
                var assembly = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "TaleWorlds.MountAndBlade.ListedServer");
                Type type = assembly?.GetType("TaleWorlds.MountAndBlade.ListedServer.ServerSideIntermissionManager");
                if (type == null) return null;
                _managerInstance = type.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
                _idle = type.GetMethod("IsNewTaskAssignable", BindingFlags.Instance | BindingFlags.NonPublic);
                _startMission = type.GetMethod("StartMission", Type.EmptyTypes);
                _endMission = type.GetMethod("EndMission", Type.EmptyTypes);
                _updateLobby = type.GetMethod("UpdateCustomGameDataOnLobby", BindingFlags.Instance | BindingFlags.NonPublic,
                    null, Type.EmptyTypes, null);
                _nativeBattleIndex = type.GetField("_currentAutomatedBattleIndex", BindingFlags.Instance | BindingFlags.NonPublic);
                _listedServer = type.GetProperty("ListedServer");
                _registered = _listedServer?.PropertyType.GetProperty("IsRegistered");
                _playing = _listedServer?.PropertyType.GetProperty("IsPlaying");
                if (_managerInstance == null || _idle == null || _registered == null || _playing == null ||
                    _nativeBattleIndex == null || _nativeBattleIndex.FieldType != typeof(int) ||
                    _startMission == null || _endMission == null || _updateLobby == null || _updateLobby.ReturnType != typeof(void) ||
                    _idle.ReturnType != typeof(bool) ||
                    _idle.GetParameters().Length != 0 || _startMission.ReturnType != typeof(void) || _endMission.ReturnType != typeof(void))
                    throw new InvalidOperationException("Native lifecycle contract unavailable.");
            }
            return _managerInstance.GetValue(null, null);
        }
        private static bool ListedReady(object manager)
        {
            object listed = _listedServer.GetValue(manager, null);
            return listed != null && (bool)_registered.GetValue(listed, null) && (bool)_playing.GetValue(listed, null);
        }
        private static void Fail(string reason)
        {
            if (_failure != null) return;
            _failure = reason;
            ModLogger.Info("CampaignMissionServer: automatic transitions stopped: " + reason);
            // Leave any current mission alone. No blind retry, process termination,
            // adoption of a different server or legacy-command fallback.
        }
    }
}
