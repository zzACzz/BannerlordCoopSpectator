using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace CoopSpectator.Infrastructure
{
    // Pure rules of the start without a script helper (the Nexus Mods package).
    // Its launcher is a plain batch file: it cannot call the resource preparation
    // of the mod, so it starts the game once with a short module list and the mod
    // prepares the resources itself, reports the outcome in a file and exits.
    internal static class CoopClientContentPreparationContract
    {
        // Set by the launcher to "Base" or "Naval" for the preparation start.
        internal const string PrepareVariable = "COOPSPECTATOR_PREPARE";
        // Set by the launcher for every start: the file the mod reports to.
        internal const string ResultVariable = "COOPSPECTATOR_LAUNCH_RESULT";

        internal const string Prepared = "prepared";
        internal const string Stale = "stale";
        internal const string Failed = "failed";

        private const string ResultPrefix = "CoopWarhost_launch_";
        private const string ResultSuffix = ".txt";

        internal static bool TryParseProfile(string value, out bool naval)
        {
            naval = string.Equals(value, "Naval", StringComparison.Ordinal);
            return naval || string.Equals(value, "Base", StringComparison.Ordinal);
        }

        // The launcher names the file, so the mod accepts only a name of its own
        // pattern directly inside one of the user's temporary folders.
        internal static bool TryAcceptResultPath(string path, IEnumerable<string> temporaryRoots, out string accepted)
        {
            accepted = null;
            if (string.IsNullOrWhiteSpace(path) || path.Length > 240 || temporaryRoots == null)
                return false;
            string full, directory, name;
            try
            {
                if (!Path.IsPathRooted(path)) return false;
                full = Path.GetFullPath(path);
                directory = Trim(Path.GetDirectoryName(full));
                name = Path.GetFileName(full);
            }
            catch (Exception)
            {
                return false;
            }
            if (string.IsNullOrEmpty(directory) || !IsResultName(name)) return false;
            foreach (string root in temporaryRoots)
            {
                if (string.IsNullOrWhiteSpace(root)) continue;
                string candidate;
                try { candidate = Trim(Path.GetFullPath(root)); }
                catch (Exception) { continue; }
                if (string.Equals(candidate, directory, StringComparison.OrdinalIgnoreCase))
                {
                    accepted = full;
                    return true;
                }
            }
            return false;
        }

        // One line, "state|detail". The batch file prints the detail, so every
        // character with a meaning for the command interpreter is replaced.
        internal static string FormatResult(string state, string detail)
        {
            if (state != Prepared && state != Stale && state != Failed)
                throw new ArgumentException("Unknown launch result state.", nameof(state));
            var text = new StringBuilder(state);
            if (string.IsNullOrWhiteSpace(detail)) return text.ToString();
            text.Append('|');
            int written = 0;
            foreach (char c in detail)
            {
                if (written++ >= 400) break;
                bool safe = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') ||
                    " .,:;_-\\/'()".IndexOf(c) >= 0;
                text.Append(safe ? c : ' ');
            }
            return text.ToString();
        }

        // The engine writes "safely_exited = 0" into its configuration when it
        // starts and "= 1" when it closes normally; a 0 found at the next start
        // makes it offer safe mode. A start that ends on purpose restores the 1.
        // Returns null unless the text holds exactly one such line set to 0.
        internal static string MarkSafelyExited(string engineConfiguration)
        {
            const string open = "safely_exited = 0", closed = "safely_exited = 1";
            if (string.IsNullOrEmpty(engineConfiguration)) return null;
            int found = -1, count = 0;
            for (int at = engineConfiguration.IndexOf(open, StringComparison.Ordinal); at >= 0;
                at = engineConfiguration.IndexOf(open, at + open.Length, StringComparison.Ordinal))
            {
                int end = at + open.Length;
                bool lineStart = at == 0 || engineConfiguration[at - 1] == '\n';
                bool lineEnd = end == engineConfiguration.Length || engineConfiguration[end] == '\r' || engineConfiguration[end] == '\n';
                if (!lineStart || !lineEnd) continue;
                found = at;
                count++;
            }
            if (count != 1) return null;
            return engineConfiguration.Substring(0, found) + closed + engineConfiguration.Substring(found + open.Length);
        }

        private static bool IsResultName(string name)
        {
            if (name == null || !name.StartsWith(ResultPrefix, StringComparison.Ordinal) ||
                !name.EndsWith(ResultSuffix, StringComparison.Ordinal))
                return false;
            string middle = name.Substring(ResultPrefix.Length, name.Length - ResultPrefix.Length - ResultSuffix.Length);
            if (middle.Length < 3 || middle.Length > 16) return false;
            int separators = 0;
            foreach (char c in middle)
            {
                if (c == '_') separators++;
                else if (c < '0' || c > '9') return false;
            }
            return separators == 1 && middle[0] != '_' && middle[middle.Length - 1] != '_';
        }

        private static string Trim(string directory) =>
            directory?.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }
}
