using System;

namespace CoopSpectator.Infrastructure
{
    internal static class CoopHostBattleServerIdentity
    {
        internal static string Tag(string name, string session)
        {
            if (!Guid.TryParseExact(session, "N", out _) || string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("An owned server name and session are required.");
            string suffix = " [coop-" + session + "]";
            return name.EndsWith(suffix, StringComparison.Ordinal) ? name : name + suffix;
        }
        internal static bool Matches(string name, string session) =>
            Guid.TryParseExact(session, "N", out _) && name != null &&
            name.EndsWith(" [coop-" + session + "]", StringComparison.Ordinal);
    }
}
