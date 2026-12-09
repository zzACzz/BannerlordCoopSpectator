using System;

namespace CoopSpectator.Infrastructure
{
    // The stock launcher hides the official Multiplayer module in single-player
    // mode, so its module list never contains it even though this mod depends
    // on it. This pure rule rewrites such a command line for one relaunch.
    internal static class CoopStockLauncherRelaunchContract
    {
        internal const string ModulesMarker = "_MODULES_";
        internal const string RequiredModule = "Multiplayer";
        internal const string OwnModule = "CoopSpectator";

        internal static bool TryBuildArguments(string commandLine, out string arguments)
        {
            arguments = null;
            if (string.IsNullOrWhiteSpace(commandLine))
                return false;

            int start = commandLine.IndexOf(ModulesMarker, StringComparison.Ordinal);
            if (start < 0)
                return false;
            int listStart = start + ModulesMarker.Length;
            int end = commandLine.IndexOf(ModulesMarker, listStart, StringComparison.Ordinal);
            if (end < 0)
                return false;

            string[] modules = commandLine.Substring(listStart, end - listStart)
                .Split(new[] { '*' }, StringSplitOptions.RemoveEmptyEntries);
            int own = Array.FindIndex(modules, id => string.Equals(id, OwnModule, StringComparison.Ordinal));
            if (own < 0 ||
                Array.Exists(modules, id => string.Equals(id, RequiredModule, StringComparison.OrdinalIgnoreCase)))
            {
                return false;
            }

            string list = string.Empty;
            for (int i = 0; i < modules.Length; i++)
            {
                if (i == own)
                    list += "*" + RequiredModule;
                list += "*" + modules[i];
            }

            arguments =
                commandLine.Substring(0, listStart) + list + "*" +
                commandLine.Substring(end);
            return true;
        }
    }
}
