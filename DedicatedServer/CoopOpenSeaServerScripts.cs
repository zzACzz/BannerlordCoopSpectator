using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CoopSpectator.Infrastructure;
using CoopSpectator.DedicatedHelper;
using TaleWorlds.DotNet;
using TaleWorlds.Engine;
using TaleWorlds.MountAndBlade.Objects;
using Path = System.IO.Path;

namespace CoopSpectator.DedicatedServer
{
    internal static class CoopOpenSeaServerScripts
    {
        internal static bool IsRegistered { get; private set; }
        internal static string Failure { get; private set; }
        private static (string Profile, string[] Catalogs) _verifiedContent;

        internal static string GetVerifiedResourceProfile(string privateModuleData)
        {
            if (!IsRegistered) return null;
            if (!CoopCampaignContentProfile.ReadPrivateCatalogRecords(privateModuleData)
                .SequenceEqual(_verifiedContent.Catalogs, StringComparer.Ordinal))
                throw new IOException("Dedicated naval catalogs differ from the verified game content.");
            return _verifiedContent.Profile;
        }

        internal static void RegisterIfRequested()
        {
            if (!CoopOpenSeaOpening.CaptureEnabled || IsRegistered)
                return;

            try
            {
                if (!CoopCampaignContentRuntime.UsesNavalResources)
                    return;

                int count = RegisterFromModules(Path.Combine(CoopCampaignContentRuntime.GameRoot, "Modules"), out var verifiedContent);
                _verifiedContent = verifiedContent;
                IsRegistered = true;
                Failure = null;
                ModLogger.Info("CoopOpenSea: registered " + count + " official naval scene scripts.");
            }
            catch (Exception ex)
            {
                Failure = ex is ReflectionTypeLoadException loadError
                    ? string.Join(" | ", loadError.LoaderExceptions.Where(error => error != null)
                        .Select(error => error.Message).Distinct())
                    : ex.Message;
                ModLogger.Error("CoopOpenSea: naval scene script registration failed. " + Failure, ex);
            }
        }

        private static int RegisterFromModules(string modules, out (string Profile, string[] Catalogs) verifiedContent)
        {
            var story = LoadOfficialAssembly(modules, "StoryMode", out _);
            var naval = LoadOfficialAssembly(modules, "NavalDLC", out verifiedContent);
            if (!naval.GetReferencedAssemblies().Any(reference => reference.FullName == story.FullName))
                throw new InvalidOperationException("The naval assembly does not reference this StoryMode identity.");

            var scripts = naval.GetTypes().Where(type =>
                !type.IsAbstract && !type.ContainsGenericParameters &&
                typeof(ScriptComponentBehavior).IsAssignableFrom(type))
                .ToDictionary(type => type.Name, StringComparer.Ordinal);
            // The stock ship factory adds this core script dynamically. It is
            // not part of NavalDLC's assembly and must have the exact engine owner.
            scripts.Add(nameof(ShipVisual), typeof(ShipVisual));
            foreach (string required in new[]
            {
                "NavalDLC.Missions.Objects.MissionShip",
                "NavalDLC.Missions.NavalPhysics.NavalPhysics",
                "NavalDLC.Missions.Objects.UsableMachines.ShipControllerMachine"
            })
            {
                if (!scripts.Values.Any(type => type.FullName == required))
                    throw new InvalidOperationException("The official naval scene script is missing: " + required + ".");
            }

            var registered = SandBoxSceneScriptTypeRegistrar.GetRegisteredEngineTypesOrThrow();
            bool shipVisualWasMissing = !registered.ContainsKey(nameof(ShipVisual));
            var missing = new Dictionary<string, Type>(StringComparer.Ordinal);
            foreach (var script in scripts)
            {
                if (!registered.TryGetValue(script.Key, out Type existing))
                    missing.Add(script.Key, script.Value);
                else if (existing != script.Value)
                    throw new InvalidOperationException("A different assembly owns the scene script " + script.Key + ".");
            }
            if (missing.Count != 0)
            {
                Managed.AddTypes(missing);
                registered = SandBoxSceneScriptTypeRegistrar.GetRegisteredEngineTypesOrThrow();
            }
            if (scripts.Any(script => !registered.TryGetValue(script.Key, out Type actual) || actual != script.Value))
                throw new InvalidOperationException("The engine did not register the official naval scripts.");

            ModLogger.Info("CoopOpenSea: core ShipVisual engine script ready; added=" + shipVisualWasMissing + ".");
            return scripts.Count;
        }

        private static Assembly LoadOfficialAssembly(string modules, string id, out (string Profile, string[] Catalogs) verifiedContent)
        {
            verifiedContent = default;
            string module = Path.Combine(modules, id);
            CoopCampaignContentProfile.ReadDescriptor(module, id);
            string path = Path.GetFullPath(Path.Combine(module, "bin", "Win64_Shipping_Client", id + ".dll"));
            if (id == "NavalDLC")
                path = CoopNavalScriptProjection.Verify(CoopCampaignContentRuntime.GameRoot,
                    Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..")), out verifiedContent);
            var identity = AssemblyName.GetAssemblyName(path);
            if (!string.Equals(identity.Name, id, StringComparison.Ordinal))
                throw new InvalidDataException("Unexpected assembly identity at " + path + ".");

            var assembly = AppDomain.CurrentDomain.GetAssemblies()
                .SingleOrDefault(candidate => candidate.GetName().Name == id) ?? Assembly.LoadFrom(path);
            if (assembly.FullName != identity.FullName || string.IsNullOrEmpty(assembly.Location) ||
                !string.Equals(Path.GetFullPath(assembly.Location), path, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("A different installation supplied " + id + ".");
            return assembly;
        }
    }
}
