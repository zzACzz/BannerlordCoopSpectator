#if !COOPSPECTATOR_DEDICATED
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using CoopSpectator.DedicatedHelper;

namespace CoopSpectator.Infrastructure
{
    // The start without a script helper (the Nexus Mods package). The GitHub
    // launcher prepares the campaign resources with a script before the game
    // starts and never sets the two variables read here, so for it this class
    // only holds the "a multiplayer client runs" marker.
    //
    // Preparation start: the launcher sets COOPSPECTATOR_PREPARE and loads no
    // helper module. The mod builds the helper modules, writes the outcome and
    // ends the process; the launcher then starts the game with the full list.
    // Ordinary start of that launcher: when the helper modules no longer match
    // the game files (a game update), the mod writes "stale" and ends the
    // process, and the launcher runs the preparation start once.
    internal static class CoopClientContentPreparation
    {
        private const string ClientMarkerName = @"Local\CoopWarhostMultiplayerClient";
        private static Mutex _clientMarker;

        internal static void RunBeforeSubmoduleConstruction()
        {
            string[] arguments = Environment.GetCommandLineArgs();
            if (!arguments.Any(a => string.Equals(a, "/multiplayer", StringComparison.OrdinalIgnoreCase)) ||
                arguments.Any(a => string.Equals(a, "/singleplayer", StringComparison.OrdinalIgnoreCase)))
                return;
            object dedicated = TaleWorlds.MountAndBlade.Module.CurrentModule?.StartupInfo?.DedicatedServerType;
            if (dedicated == null || !string.Equals(dedicated.ToString(), "None", StringComparison.OrdinalIgnoreCase))
                return;

            string request = Environment.GetEnvironmentVariable(CoopClientContentPreparationContract.PrepareVariable);
            bool reports = CoopClientContentPreparationContract.TryAcceptResultPath(
                Environment.GetEnvironmentVariable(CoopClientContentPreparationContract.ResultVariable),
                new[] { Path.GetTempPath(), Environment.GetEnvironmentVariable("TMP"), Environment.GetEnvironmentVariable("TEMP") },
                out string resultPath);

            if (!string.IsNullOrEmpty(request))
            {
                // This process loads a module list that cannot join a battle, so it
                // never continues to the lobby, whatever the outcome.
                string state = CoopClientContentPreparationContract.Failed, detail;
                try
                {
                    Prepare(request);
                    state = CoopClientContentPreparationContract.Prepared;
                    detail = null;
                }
                catch (Exception ex)
                {
                    detail = ex.Message;
                    ModLogger.Info("ClientContentPreparation: failed: " + ex);
                }
                if (reports) Report(resultPath, state, detail);
                EndProcess();
                return;
            }

            HoldClientMarker();
            if (!reports) return;
            bool stale;
            try
            {
                string root = GameRoot();
                bool naval = ModulePathHelper.GetActiveModulePaths().Any(module =>
                    module.Key == CoopCampaignContentProfile.NavalClientCatalogId || module.Key == "NavalDLC");
                stale = !CoopMapVisualResourceAdapter.IsCurrent(root) ||
                    (naval && !CoopNavalResourceAdapter.IsClientCatalogCurrent(root));
            }
            catch (Exception ex)
            {
                // Unknown state: let the ordinary start checks decide.
                ModLogger.Info("ClientContentPreparation: the resource check did not run: " + ex.Message);
                return;
            }
            if (!stale) return;
            ModLogger.Info("ClientContentPreparation: campaign resources are out of date; asking the launcher to prepare them.");
            Report(resultPath, CoopClientContentPreparationContract.Stale, null);
            EndProcess();
        }

        private static void Prepare(string request)
        {
            if (!CoopClientContentPreparationContract.TryParseProfile(request, out bool naval))
                throw new IOException("Unknown content profile requested by the launcher.");
            string root = GameRoot();
            if (ModulePathHelper.GetActiveModulePaths().Any(module =>
                    module.Key == CoopCampaignContentProfile.MapVisualAdapterId ||
                    module.Key == CoopCampaignContentProfile.NavalClientCatalogId))
                throw new IOException("The preparation start must not load the resources it rebuilds.");
            if (CoopMapVisualResourceAdapter.IsCurrent(root) &&
                (!naval || CoopNavalResourceAdapter.IsClientCatalogCurrent(root)))
                return;
            if (Mutex.TryOpenExisting(ClientMarkerName, out Mutex other))
            {
                other.Dispose();
                throw new IOException("Another Bannerlord multiplayer client is running. Close it and start Warhost.cmd again.");
            }
            CoopMapVisualResourceAdapter.Prepare(root, root);
            if (naval) CoopNavalResourceAdapter.PrepareClient(root, root);
            ModLogger.Info("ClientContentPreparation: campaign resources prepared. Naval=" + naval + ".");
        }

        private static void MarkSafelyExited()
        {
            try
            {
                string path = new TaleWorlds.Library.PlatformFilePath(
                    TaleWorlds.Engine.EngineFilePaths.ConfigsPath, "engine_config.txt").FileFullPath;
                if (!File.Exists(path) || new FileInfo(path).Length > 256 * 1024 || WindowsDirectoryJunction.IsReparsePoint(path))
                    return;
                // No byte-order mark: the engine parses this file natively.
                var encoding = new UTF8Encoding(false);
                string updated = CoopClientContentPreparationContract.MarkSafelyExited(File.ReadAllText(path, encoding));
                if (updated != null) File.WriteAllText(path, updated, encoding);
            }
            catch (Exception ex)
            {
                ModLogger.Info("ClientContentPreparation: could not restore the engine's normal-exit mark: " + ex.Message);
            }
        }

        private static string GameRoot() =>
            Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", ".."));

        private static void HoldClientMarker()
        {
            try
            {
                if (_clientMarker == null) _clientMarker = new Mutex(false, ClientMarkerName);
            }
            catch (Exception ex)
            {
                ModLogger.Info("ClientContentPreparation: the client marker is unavailable: " + ex.Message);
            }
        }

        private static void Report(string path, string state, string detail)
        {
            try
            {
                if (WindowsDirectoryJunction.Exists(path) &&
                    (Directory.Exists(path) || WindowsDirectoryJunction.IsReparsePoint(path)))
                    throw new IOException("The launch result path is not an ordinary file.");
                File.WriteAllText(path, CoopClientContentPreparationContract.FormatResult(state, detail) + "\r\n",
                    new ASCIIEncoding());
            }
            catch (Exception ex)
            {
                ModLogger.Info("ClientContentPreparation: could not write the launch result: " + ex.Message);
            }
        }

        // A hard exit, as in CoopStockLauncherRelaunch: a managed shutdown this
        // early runs native teardown of a half-loaded game. The engine would
        // take it for a crash and offer safe mode at the next start, so its own
        // "closed normally" mark is restored first.
        private static void EndProcess()
        {
            MarkSafelyExited();
            try
            {
                Process.GetCurrentProcess().Kill();
            }
            catch (Exception)
            {
                Environment.Exit(3);
            }
        }
    }
}
#endif
