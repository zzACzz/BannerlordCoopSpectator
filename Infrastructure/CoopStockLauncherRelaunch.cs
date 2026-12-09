using System;
using System.Diagnostics;
using System.IO;

namespace CoopSpectator.Infrastructure
{
    // The stock launcher starts a campaign without the official Multiplayer
    // module. The supported start is Warhost.cmd, so this only records the fact
    // for a player-facing notice. The automatic restart is OFF by default: it
    // keeps the launcher's module order (War Sails after the mod), which was
    // never battle-tested. COOPSPECTATOR_STOCK_RELAUNCH=1 enables it for tests.
    internal static class CoopStockLauncherRelaunch
    {
        private const string GuardVariable = "COOPSPECTATOR_RELAUNCHED";
        private const string EnableVariable = "COOPSPECTATOR_STOCK_RELAUNCH";

        internal static bool MultiplayerModuleMissing { get; private set; }

        internal static void RelaunchIfMultiplayerModuleMissing()
        {
            try
            {
                if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable(GuardVariable)))
                    return;

                string commandLine = TaleWorlds.Engine.Utilities.GetFullCommandLineString();
                if (!CoopStockLauncherRelaunchContract.TryBuildArguments(commandLine, out string arguments))
                    return;

                MultiplayerModuleMissing = true;
                if (Environment.GetEnvironmentVariable(EnableVariable) != "1")
                {
                    ModLogger.Info(
                        "StockLauncherRelaunch: the official Multiplayer module is not loaded; " +
                        "automatic restart is disabled. Start the mod with Warhost.cmd.");
                    return;
                }

                string binaries = AppDomain.CurrentDomain.BaseDirectory;
                string executable = Path.Combine(binaries, "Bannerlord.exe");
                string official = Path.GetFullPath(Path.Combine(
                    binaries, "..", "..", "Modules", "Multiplayer", "SubModule.xml"));
                if (!File.Exists(executable) || !File.Exists(official))
                {
                    ModLogger.Info(
                        "StockLauncherRelaunch: skipped, required files are missing. " +
                        "Executable=" + File.Exists(executable) + " MultiplayerModule=" + File.Exists(official) + ".");
                    return;
                }

                var start = new ProcessStartInfo(executable, arguments)
                {
                    WorkingDirectory = binaries,
                    UseShellExecute = false
                };
                start.EnvironmentVariables[GuardVariable] = "1";
                ModLogger.Info(
                    "StockLauncherRelaunch: the launcher omitted the official Multiplayer module; restarting once. " +
                    "Arguments=" + arguments);
                using (Process.Start(start))
                {
                }

                // A hard exit: a managed shutdown this early runs native teardown
                // of a half-loaded game and can raise the crash reporter.
                Process.GetCurrentProcess().Kill();
            }
            catch (Exception ex)
            {
                ModLogger.Info("StockLauncherRelaunch: failed, continuing without restart: " + ex.Message);
            }
        }
    }
}
