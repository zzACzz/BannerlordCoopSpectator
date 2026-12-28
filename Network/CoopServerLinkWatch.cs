using System;
using System.Diagnostics;
using System.Globalization;
using CoopSpectator.Infrastructure;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.Network
{
    /// <summary>
    /// Client side of <see cref="CoopServerLinkRule"/>: reads whether the server has answered and how
    /// long it has been silent, and shows one message per change. Works on the campaign map, in every
    /// battle type and while joining, because it runs from the application tick and not from a mission.
    /// </summary>
    internal static class CoopServerLinkWatch
    {
        private const double CheckEvery = 0.25d;

        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        private static CoopServerLinkRule.State _state;
        private static string _address = string.Empty;
        private static int _port;
        private static double _nextCheck;
        private static bool _failed;

        /// <summary>The game starts connecting to a server (GameNetwork.StartMultiplayerOnClient).</summary>
        internal static void JoinStarted(string address, int port)
        {
            _address = address ?? string.Empty;
            _port = port;
            _state = CoopServerLinkRule.Start(Clock.Elapsed.TotalSeconds);
            _nextCheck = 0d;
        }

        internal static void FrameTick()
        {
            if (_failed) return;
            try
            {
                bool session = GameNetwork.IsClient;
                if (!session && _state.Phase == CoopServerLinkRule.Phase.Idle) return;

                double now = Clock.Elapsed.TotalSeconds;
                if (now < _nextCheck) return;
                _nextCheck = now + CheckEvery;

                bool hasPeer = session && GameNetwork.MyPeer != null;
                // The game's own counter (MissionLobbyComponent reads it for its connection warning).
                // Asked only while a server has answered, so the client's network side exists.
                double silent = hasPeer ? GameNetwork.ElapsedTimeSinceLastUdpPacketArrived() : 0d;
                CoopServerLinkRule.Notice notice = CoopServerLinkRule.Step(ref _state, now, session, hasPeer, silent);
                if (notice == CoopServerLinkRule.Notice.None) return;

                ModLogger.Info(
                    "CoopServerLinkWatch: " + notice + ". Server=" + _address + ":" + _port +
                    " Silent=" + silent.ToString("0.0", CultureInfo.InvariantCulture) +
                    " Mission=" + (Mission.Current?.SceneName ?? "none") + ".");
                InformationManager.DisplayMessage(new InformationMessage(
                    CoopServerLinkRule.Text(notice, _address, _port),
                    notice == CoopServerLinkRule.Notice.Back ? Colors.Green : Colors.Red));
            }
            catch (Exception ex)
            {
                // A watch that cannot read the game must not disturb it: say so once and stop.
                _failed = true;
                ModLogger.Error("CoopServerLinkWatch: stopped after an error.", ex);
            }
        }
    }
}
