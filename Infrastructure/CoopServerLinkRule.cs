using System;

namespace CoopSpectator.Infrastructure
{
    /// <summary>
    /// Tells a player when the server says nothing. Without it a dead link looks like a frozen map
    /// or an endless waiting screen, and the game returns to the server list with no reason given
    /// (two-PC run of 2026-12-27). Pure rule: the caller reads the game's state and shows the text.
    /// The texts say only what is known (silence), because a server that is loading a scene is
    /// silent for a while too.
    /// </summary>
    internal static class CoopServerLinkRule
    {
        /// <summary>Seconds from the start of a join to the server's first message.</summary>
        internal const double AnswerWithin = 8d;
        /// <summary>Seconds without a packet from the server once the player is in.</summary>
        internal const double SilenceLimit = 10d;
        /// <summary>The silence has to be seen for this long in a row: right after a scene load the counter can be stale for a moment.</summary>
        internal const double SilenceHeld = 1d;
        /// <summary>A packet this fresh means the server is heard again.</summary>
        internal const double HeardWithin = 2d;

        internal enum Phase
        {
            Idle,
            Joining,
            NoAnswer,
            Linked,
            Silent
        }

        internal enum Notice
        {
            None,
            NoAnswer,
            Silent,
            Back
        }

        internal struct State
        {
            internal Phase Phase;
            internal double Since;
            internal double SilentSince;
        }

        internal static State Start(double now) => new State { Phase = Phase.Joining, Since = now, SilentSince = -1d };

        /// <param name="state">Kept by the caller between calls.</param>
        /// <param name="now">Seconds on any clock that only moves forward.</param>
        /// <param name="session">This game is a client of a server right now.</param>
        /// <param name="hasPeer">The server has answered: the player's own peer exists.</param>
        /// <param name="sinceLastPacket">Seconds since the last packet from the server; read only when <paramref name="hasPeer"/>.</param>
        internal static Notice Step(ref State state, double now, bool session, bool hasPeer, double sinceLastPacket)
        {
            if (!session)
            {
                state = default(State);
                return Notice.None;
            }

            switch (state.Phase)
            {
                case Phase.Idle:
                    // A session nobody announced: start counting from now.
                    state = Start(now);
                    if (hasPeer) state.Phase = Phase.Linked;
                    return Notice.None;

                case Phase.Joining:
                    if (hasPeer)
                    {
                        state.Phase = Phase.Linked;
                        return Notice.None;
                    }
                    if (now - state.Since < AnswerWithin) return Notice.None;
                    state.Phase = Phase.NoAnswer;
                    return Notice.NoAnswer;

                case Phase.NoAnswer:
                    if (!hasPeer) return Notice.None;
                    state.Phase = Phase.Linked;
                    state.SilentSince = -1d;
                    return Notice.Back;

                case Phase.Linked:
                    if (!hasPeer || !(sinceLastPacket > SilenceLimit))
                    {
                        state.SilentSince = -1d;
                        return Notice.None;
                    }
                    if (state.SilentSince < 0d)
                    {
                        state.SilentSince = now;
                        return Notice.None;
                    }
                    if (now - state.SilentSince < SilenceHeld) return Notice.None;
                    state.Phase = Phase.Silent;
                    return Notice.Silent;

                case Phase.Silent:
                    if (!hasPeer || !(sinceLastPacket < HeardWithin)) return Notice.None;
                    state.Phase = Phase.Linked;
                    state.SilentSince = -1d;
                    return Notice.Back;
            }

            return Notice.None;
        }

        internal static bool IsThisPc(string address)
        {
            string trimmed = (address ?? string.Empty).Trim();
            return trimmed == "127.0.0.1" || trimmed == "::1" ||
                   string.Equals(trimmed, "localhost", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>The player-facing text: what happened and what to check.</summary>
        internal static string Text(Notice notice, string address, int port)
        {
            string server = string.IsNullOrWhiteSpace(address) ? "the server" : "the server at " + address.Trim() + ":" + port;
            string check = IsThisPc(address)
                ? "check that the dedicated server window is still open."
                : "check that the VPN is connected on both PCs and that the host started the server with their own VPN address.";
            switch (notice)
            {
                case Notice.NoAnswer:
                    return "No answer from " + server + " for " + (int)AnswerWithin + " seconds. If this lasts, " + check;
                case Notice.Silent:
                    return "Nothing received from " + server + " for " + (int)SilenceLimit + " seconds. If this lasts, the connection is lost: " +
                           (IsThisPc(address) ? check : "check your VPN or internet connection.");
                case Notice.Back:
                    return "The server answers again.";
                default:
                    return string.Empty;
            }
        }
    }
}
