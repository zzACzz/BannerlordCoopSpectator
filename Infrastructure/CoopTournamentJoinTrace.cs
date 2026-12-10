using System;
using System.IO;

namespace CoopSpectator.Infrastructure
{
    // Default-off trace for the host's entry into a tournament mission.
    // Enabled only by COOPSPECTATOR_TOURNAMENT_JOIN_TRACE=1 or by the flag file
    // %TEMP%\CoopSpectator\tournament_join_trace.flag. Managed state only.
    internal static class CoopTournamentJoinTrace
    {
        internal static readonly bool Enabled = Read();

        internal static void Log(string message)
        {
            if (Enabled)
                ModLogger.Info("TournamentJoinTrace: " + message);
        }

        private static bool Read()
        {
            try
            {
                return Environment.GetEnvironmentVariable("COOPSPECTATOR_TOURNAMENT_JOIN_TRACE") == "1" ||
                    File.Exists(Path.Combine(Path.GetTempPath(), "CoopSpectator", "tournament_join_trace.flag"));
            }
            catch (Exception) { return false; }
        }
    }
}
