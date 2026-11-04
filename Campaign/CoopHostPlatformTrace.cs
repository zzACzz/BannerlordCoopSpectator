using System;
using System.Linq;
using System.Reflection;
using CoopSpectator.Infrastructure;

namespace CoopSpectator.Campaign
{
    // Bounded, explicit native-platform investigation only. No initialization,
    // shutdown, ticket creation, login retry, engine writes or per-frame calls.
    internal static class CoopHostPlatformTrace
    {
        internal static void Observe(string stage)
        {
            if (Environment.GetEnvironmentVariable("COOPSPECTATOR_HOST_PLATFORM_TRACE") != "1") return;
            try
            {
                var assemblies = AppDomain.CurrentDomain.GetAssemblies();
                var api = assemblies.FirstOrDefault(a => a.GetName().Name == "Steamworks.NET")?.GetType("Steamworks.SteamAPI");
                object running = api?.GetMethod("IsSteamRunning", BindingFlags.Public | BindingFlags.Static,
                    null, Type.EmptyTypes, null)?.Invoke(null, null);
                var platforms = assemblies.FirstOrDefault(a => a.GetName().Name == "TaleWorlds.PlatformService")?.GetType("TaleWorlds.PlatformService.PlatformServices");
                object service = platforms?.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
                object initialized = service?.GetType().GetProperty("Initialized", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(service);
                ModLogger.Info("HostPlatformTrace: stage=" + stage + " running=" + (running ?? "unavailable") +
                    " service=" + service?.GetType().FullName + " initialized=" + (initialized ?? "unavailable") +
                    " cwd=" + Environment.CurrentDirectory);
            }
            catch (Exception ex) { ModLogger.Info("HostPlatformTrace: " + stage + " unavailable: " + ex.GetType().Name); }
        }
    }
}
