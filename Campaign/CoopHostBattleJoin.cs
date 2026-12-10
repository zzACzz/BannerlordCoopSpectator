using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using CoopSpectator.Infrastructure;
using CoopSpectator.DedicatedHelper;
using CoopSpectator.Multiplayer.Automation;
using CoopSpectator.MissionBehaviors;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.Campaign
{
#if HAS_GAMEMODE
    // Production ownership around the existing native lobby API adapter. Test
    // automation configuration/controllers are never enabled by this owner.
    internal sealed partial class CoopHostBattleJoin
    {
        private readonly CoopCampaignMissionEnvelope _binding;
        private readonly string _password;
        private object _client;
        private Task _login, _list, _join;
        private bool _loginIssued, _joinIssued, _accepted, _release, _missionCloseIssued;
        private bool _quitIssued, _logoutIssued;
        private double _nextTrace;
        private readonly CoopHostPendingTasks _logins = new CoopHostPendingTasks();
        private LobbyState _nativeLobby;
        private Game _nativeGame;
        private bool _loginInFlight;
        private readonly List<string> _loginFeedback = new List<string>();
        private static CoopHostBattleJoin _feedbackOwner;
        private double _nextList;
        private readonly bool _traceLists = Environment.GetEnvironmentVariable("COOPSPECTATOR_HOST_PLATFORM_TRACE") == "1";
        private int _traceReports;
        private string _lastListTrace;
        internal string Failure { get; private set; }
        internal bool IsReleased => (_login == null || _login.IsCompleted) && _logins.Settled &&
            (_list == null || _list.IsCompleted) && (_join == null || _join.IsCompleted) &&
            Mission.Current == null && !GameNetwork.IsSessionActive && !GameNetwork.IsClient &&
            (_nativeLobby == null || !_nativeLobby.IsLoggingIn) &&
            (!(GameStateManager.Current?.ActiveState is LobbyState activeLobby) || !activeLobby.IsLoggingIn) &&
            CoopLobbyAutomationDriver.IsPlatformSessionReleased(_client);
        internal bool IsQuiescent => IsReleased && GameStateManager.Current?.ActiveState is LobbyState &&
            (_nativeGame == null || ReferenceEquals(_nativeGame, Game.Current));
        internal bool Connected => _accepted && !_release && GameNetwork.IsClient &&
            GameNetwork.MyPeer?.IsSynchronized == true && Mission.Current?.SceneName == _binding.Scene &&
            Mission.Current.CurrentState == Mission.State.Continuing &&
            (_binding.GameType == CoopTournamentOpening.GameModeId
                ? Mission.Current.GetMissionBehavior<CoopTournamentMenuNetwork>()?.ClientMenu?.OpeningId == _binding.BattleInstanceId
                : BattleSnapshotRuntimeState.GetCurrent()?.BattleInstanceId == _binding.BattleInstanceId);

        internal CoopHostBattleJoin(CoopCampaignMissionEnvelope binding, string password)
        {
            _binding = binding; _password = password ?? "";
            if (_feedbackOwner != null) throw new InvalidOperationException("Another host login owner is active.");
            _feedbackOwner = this;
        }

        internal void Release()
        {
            _release = true;
            RetireLobbyPresentation(_nativeLobby);
        }

        internal void Tick(CoopHostBattleServerObservation server, double now)
        {
            if (_release) { TickRelease(); return; }
            if (CoopTournamentJoinTrace.Enabled && _binding.GameType == CoopTournamentOpening.GameModeId && now >= _nextTrace)
            {
                _nextTrace = now + 5;
                Mission mission = Mission.Current;
                var menu = mission?.GetMissionBehavior<CoopTournamentMenuNetwork>();
                CoopTournamentJoinTrace.Log("connected=" + Connected + " accepted=" + _accepted + " failure=" + (Failure ?? "none") +
                    " isClient=" + GameNetwork.IsClient + " synchronized=" + (GameNetwork.MyPeer?.IsSynchronized == true) +
                    " scene=" + (mission?.SceneName ?? "none") + " expectedScene=" + _binding.Scene +
                    " missionState=" + (mission == null ? "none" : mission.CurrentState.ToString()) +
                    " menuBehavior=" + (menu != null) + " menuOpening=" + (menu?.ClientMenu?.OpeningId ?? "none") +
                    " expectedOpening=" + _binding.BattleInstanceId);
            }
            if (Failure != null || Connected) return;
            if (_nativeGame != null && !ReferenceEquals(_nativeGame, Game.Current))
            { Failure = "native-game-owner-changed"; return; }
            // The exact issued Task still owns its completion when the native
            // handler has already moved from LobbyState to a loading/mission state.
            if (_join != null)
            {
                if (!_join.IsCompleted) return;
                if (!CoopLobbyAutomationDriver.TryReadJoinResult(_join, out bool accepted, out _) || !accepted)
                    Failure = "native-join-rejected";
                else _accepted = true;
                _join = null;
                return;
            }
            if (_joinIssued) return;
            if (!(GameStateManager.Current?.ActiveState is LobbyState activeLobby)) return;
            if (!CoopLobbyAutomationDriver.TryGetLobbyClient(out var client, out string state, out _)) return;
            if (_client != null && !ReferenceEquals(_client, client))
            { Failure = "native-lobby-owner-changed"; return; }
            if (_nativeLobby != null && !ReferenceEquals(_nativeLobby, activeLobby))
            { Failure = "native-lobby-state-owner-changed"; return; }
            if (!CoopLobbyAutomationDriver.TryGetPlatformLoginContext(client, out var context, out string contextCode, out _))
            { Failure = "native-platform-context-" + contextCode; return; }
            _client = client;
            _nativeGame = Game.Current;
            _nativeLobby = activeLobby;
            if (!TryInstallLobbyPresentationGuards())
            { Failure = "native-lobby-presentation-type-unavailable"; return; }
            if (_login != null)
            {
                if (!_login.IsCompleted || !_logins.Settled) return;
                _loginInFlight = false;
                if (_login.IsCanceled || _login.IsFaulted || _logins.Failed) { Failure = "native-platform-login-failed"; return; }
                _login = null;
                _logins.ClearCompleted();
                if (!CoopLobbyAutomationDriver.TryGetLobbyClient(out var afterLogin, out state, out _) || !ReferenceEquals(afterLogin, _client))
                { Failure = "native-platform-login-owner-lost"; return; }
                if (state == "Idle") { Failure = "native-platform-login-not-authenticated"; return; }
            }
            if (!CoopLobbyAutomationDriver.IsReadyForServerList(_client, state))
            {
                if (!_loginIssued && state == "Idle")
                {
                    if (context.IsLoggingIn) return; // A captured stock request must settle first.
                    _loginIssued = true;
                    _nativeLobby = GameStateManager.Current?.ActiveState as LobbyState;
                    _feedbackOwner = this;
                    _loginInFlight = true;
                    if (!CoopLobbyAutomationDriver.TryStartPlatformLogin(context, out _login, out _, out _))
                    {
                        _loginInFlight = false;
                        Failure = "native-platform-login-not-issued";
                    }
                }
                return;
            }
            if (!_loginIssued)
            { Failure = "native-lobby-session-not-issued-by-owner"; return; }
            if (_list == null)
            {
                if (now < _nextList || server == null || !server.BattleReady ||
                    !CoopHostBattleServerIdentity.Matches(server.LobbyServerName, _binding.Intent.Session)) return;
                _nextList = now + 3;
                if (!CoopLobbyAutomationDriver.TryStartServerListRequest(_client, out _list, out _))
                    Failure = "native-server-list-not-issued";
                return;
            }
            if (!_list.IsCompleted) return;
            Task completed = _list; _list = null;
            if (!CoopLobbyAutomationDriver.TryReadServerListResult(completed, out var servers, out _))
            { Failure = "native-server-list-failed"; return; }
            if (server == null || !server.BattleReady || !string.IsNullOrEmpty(server.Failure)) return;
            TraceServerList(servers, server);
            var matches = servers.Where(entry => entry.Descriptor.ServerName == server.LobbyServerName &&
                CoopHostBattleServerIdentity.Matches(entry.Descriptor.ServerName, _binding.Intent.Session) &&
                entry.Descriptor.Port == server.Port && entry.Descriptor.Map == _binding.Scene &&
                entry.Descriptor.GameType == _binding.GameType).ToList();
            if (matches.Count == 0) return;
            if (matches.Count != 1) { Failure = "owned-lobby-server-ambiguous"; return; }
            var localSettings = DedicatedHelperLauncher.GetCurrentLaunchSettings();
            localSettings.ServerName = server.LobbyServerName;
            HostSelfJoinRedirectState.PersistHostSession(localSettings, server.Port);
            _joinIssued = true;
            if (!CoopLobbyAutomationDriver.TryStartJoinRequest(_client, matches[0].NativeServerId,
                _password, out _join, out _)) Failure = "native-join-not-issued";
        }

        private void TickRelease()
        {
            // A late RequestJoinCustomGame may still open a mission. Keep its
            // native owner alive until every issued request has settled.
            if ((_login != null && !_login.IsCompleted) || !_logins.Settled || (_list != null && !_list.IsCompleted) ||
                (_join != null && !_join.IsCompleted) || _nativeLobby?.IsLoggingIn == true ||
                GameStateManager.Current?.ActiveState is LobbyState activeLobby && activeLobby.IsLoggingIn) return;
            if (_nativeGame != null && Game.Current != null && !ReferenceEquals(_nativeGame, Game.Current))
            { Failure = "native-game-owner-changed-before-release"; return; }
            if (_client != null && (!CoopLobbyAutomationDriver.TryGetLobbyClient(out var currentClient, out _, out _) ||
                !ReferenceEquals(_client, currentClient)))
            { Failure = "native-client-owner-changed-before-release"; return; }
            _loginInFlight = false;
            // Dismiss only feedback created by our exact native login request.
            // Native inquiries otherwise survive game teardown into the campaign.
            lock (_loginFeedback)
            {
                foreach (string messageId in _loginFeedback) _nativeLobby?.DismissFeedback(messageId);
                _loginFeedback.Clear();
            }
            if (!_quitIssued && _joinIssued &&
                _client?.GetType().GetProperty("CurrentState")?.GetValue(_client)?.ToString() == "InCustomGame")
            {
                _quitIssued = true;
                _client.GetType().GetMethod("QuitFromCustomGame", Type.EmptyTypes)?.Invoke(_client, null);
            }
            if (Mission.Current != null)
            {
                if (!_missionCloseIssued && Mission.Current.CurrentState == Mission.State.Continuing)
                { _missionCloseIssued = true; BannerlordNetwork.EndMultiplayerLobbyMission(); }
                return;
            }
            if (GameNetwork.IsSessionActive || GameNetwork.IsClient)
            { GameNetwork.EndMultiplayer(); return; }
            // LobbyState.OnFinalize only removes its handler; it does not logout.
            // Retire the owned authenticated session while its native tick owner
            // is still alive, then await OnDisconnected -> Idle before EndGame.
            if (!CoopLobbyAutomationDriver.IsPlatformSessionReleased(_client))
            {
                if (!_logoutIssued)
                {
                    _logoutIssued = true;
                    if (!CoopLobbyAutomationDriver.TryStartPlatformLogout(_client, out _))
                    { Failure = "native-platform-logout-not-issued"; return; }
                }
                return;
            }
            _logins.ClearCompleted();
            if (ReferenceEquals(_feedbackOwner, this)) _feedbackOwner = null;
        }

        private void TraceServerList(List<CoopObservedLobbyServer> servers, CoopHostBattleServerObservation server)
        {
            if (!_traceLists || _traceReports >= 3) return;
            string name = server.LobbyServerName;
            int suffix = name.LastIndexOf(" [coop-", StringComparison.Ordinal);
            string baseName = suffix < 0 ? name : name.Substring(0, suffix);
            var candidates = servers.Where(entry => entry.Descriptor.ServerName == name ||
                entry.Descriptor.ServerName == baseName || entry.Descriptor.ServerName.StartsWith(baseName + " [coop-", StringComparison.Ordinal))
                .OrderBy(entry => entry.Descriptor.ServerName == name ? 0 : entry.Descriptor.ServerName == baseName ? 1 : 2)
                .Take(3).ToList();
            string report = "exactName=" + servers.Count(entry => entry.Descriptor.ServerName == name) +
                " expected=" + TraceText(name) + "/" + server.Port + "/" + TraceText(_binding.Scene) + "/" + TraceText(_binding.GameType);
            foreach (var entry in candidates)
                report += " observed=" + TraceText(entry.Descriptor.ServerName) + "/" + entry.Descriptor.Port +
                    "/" + TraceText(entry.Descriptor.Map) + "/" + TraceText(entry.Descriptor.GameType) +
                    " uniqueMap=" + TraceText(entry.Descriptor.UniqueMapId);
            if (report == _lastListTrace) return;
            _lastListTrace = report; _traceReports++;
            ModLogger.Info("HostJoinTrace: received=" + servers.Count + " " + report);
        }

        private static string TraceText(string value) => new string((value ?? "").Take(96)
            .Select(character => char.IsControl(character) ? '?' : character).ToArray());

        // LobbyState.OnInitialize starts its own normal login before the manager
        // reports IsLoaded. Capture that exact Task rather than issuing another.
        [HarmonyPatch(typeof(LobbyState), nameof(LobbyState.TryLogin), new Type[] { })]
        private static class NativeLoginPatch
        {
            private static void Prefix(LobbyState __instance)
            {
                var owner = _feedbackOwner;
                if (owner == null || owner._release || !(Game.Current?.GameType is MultiplayerGame) ||
                    owner._nativeGame != null && !ReferenceEquals(owner._nativeGame, Game.Current) ||
                    owner._nativeLobby != null && !ReferenceEquals(owner._nativeLobby, __instance)) return;
                owner._nativeGame = Game.Current;
                owner._nativeLobby = __instance;
                if (!CoopLobbyAutomationDriver.TryGetLobbyClient(out owner._client, out _, out _))
                    owner.Failure = "native-login-client-missing";
                owner._loginIssued = true;
                owner._loginInFlight = true;
            }

            private static void Postfix(LobbyState __instance, Task __result)
            {
                var owner = _feedbackOwner;
                if (owner == null || !ReferenceEquals(owner._nativeLobby, __instance)) return;
                if (__result == null) owner.Failure = "native-login-task-missing";
                else
                {
                    owner._logins.Add(__result);
                    if (owner._login == null) owner._login = __result;
                }
            }
        }

        [HarmonyPatch(typeof(LobbyState), nameof(LobbyState.ShowFeedback), new[] { typeof(string), typeof(string) })]
        private static class LoginFeedbackPatch
        {
            private static void Postfix(LobbyState __instance, string __result)
            {
                var owner = _feedbackOwner;
                if (owner == null || !owner._loginInFlight || !ReferenceEquals(owner._nativeLobby, __instance) ||
                    string.IsNullOrEmpty(__result)) return;
                lock (owner._loginFeedback) owner._loginFeedback.Add(__result);
            }
        }
    }
#endif
}
