param(
    [Parameter(Mandatory=$true)][string]$CandidateDirectory,
    [string]$GameRoot = 'C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord'
)
# A player who is not the host loads the War Sails battle code without its submodules
# (CoopNavalClientRuntime). The game lists every type of every loaded assembly in places
# that do not survive one unloadable class; the lobby client's message converters are
# such a place, and the multiplayer login is then never sent (endless loading, 2026-12-31).
# This check builds that player's assembly set with the game's own strict resolution and
# runs the same listings. It reads files only; no game code is started.
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSEdition -ne 'Desktop') { throw 'Run this compiled net472 check with Windows PowerShell 5.1.' }
$code = @'
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml;
public static class NavalGuestTypeScan
{
    public static string Run(string game, string candidate)
    {
        string bin = Path.Combine(game, "bin", "Win64_Shipping_Client");
        string own = Path.Combine(game, "Modules", "CoopSpectator", "bin", "Win64_Shipping_Client");
        // The game answers only with an assembly that is already loaded (AssemblyLoader.OnAssemblyResolve).
        // Its application folder is probed by the runtime itself; here that is this handler's second step.
        // The third stands for the mod's own folder, where its installed copy finds its libraries.
        AppDomain.CurrentDomain.AssemblyResolve += (sender, args) =>
        {
            foreach (Assembly loaded in AppDomain.CurrentDomain.GetAssemblies()) if (loaded.FullName == args.Name) return loaded;
            string file = new AssemblyName(args.Name).Name + ".dll";
            foreach (string folder in new[] { bin, own })
                if (File.Exists(Path.Combine(folder, file))) return Assembly.LoadFrom(Path.Combine(folder, file));
            return null;
        };
        // The stock modules of a player who joins: their client submodules, as Module.LoadSubModules loads them.
        foreach (string module in new[] { "Native", "SandBoxCore", "SandBox", "Multiplayer" })
        {
            string folder = Path.Combine(game, "Modules", module);
            var document = new XmlDocument { XmlResolver = null };
            document.Load(Path.Combine(folder, "SubModule.xml"));
            foreach (XmlNode sub in document.SelectNodes("/Module/SubModules/SubModule"))
            {
                if (sub.SelectNodes("Tags/Tag[@key='DedicatedServerType' and @value!='none']").Count != 0) continue;
                var names = sub.SelectNodes("Assemblies/Assembly").Cast<XmlNode>().Select(node => node.Attributes["value"].Value).ToList();
                names.Add(sub.SelectSingleNode("DLLName").Attributes["value"].Value);
                foreach (string name in names)
                {
                    string path = Path.Combine(folder, "bin", "Win64_Shipping_Client", name);
                    if (!File.Exists(path)) path = Path.Combine(bin, name);
                    if (File.Exists(path)) Assembly.LoadFrom(path); // console-only platform files are absent on a PC
                }
            }
        }
        Assembly mod = Assembly.LoadFrom(Path.Combine(candidate, "CoopSpectator.dll"));
        string before = Broken();
        if (before != null) throw new InvalidOperationException("The stock set is already unlistable, the check proves nothing: " + before);
        MethodInfo load = mod.GetType("CoopSpectator.Infrastructure.CoopNavalClientRuntime", true).GetMethod("LoadAssemblies",
            BindingFlags.Static | BindingFlags.NonPublic, null, new[] { typeof(string) }, null);
        if (load == null) throw new MissingMethodException("CoopNavalClientRuntime.LoadAssemblies(string)");
        try { load.Invoke(null, new object[] { game }); }
        catch (TargetInvocationException ex) { throw new InvalidOperationException("The runtime's own check refused: " + ex.InnerException.Message); }
        string after = Broken();
        if (after != null) throw new InvalidOperationException("With the War Sails battle code loaded: " + after);
        Assembly diamond = AppDomain.CurrentDomain.GetAssemblies().Single(a => a.GetName().Name == "TaleWorlds.Diamond");
        Type[] converters = diamond.GetTypes().Where(type => type.Name.EndsWith("JsonConverter", StringComparison.Ordinal)).ToArray();
        if (!converters.Any(type => type.Name == "MessageJsonConverter"))
            throw new InvalidOperationException("TaleWorlds.Diamond has no MessageJsonConverter any more: find what the login serializes with.");
        foreach (Type converter in converters)
        {
            try { RuntimeHelpers.RunClassConstructor(converter.TypeHandle); }
            catch (Exception ex)
            {
                throw new InvalidOperationException("The lobby client's " + converter.Name + " cannot start: " +
                    (ex.InnerException ?? ex).GetType().Name + ": " + (ex.InnerException ?? ex).Message);
            }
        }
        int naval = AppDomain.CurrentDomain.GetAssemblies().Count(a => !a.IsDynamic &&
            (a.GetName().Name.StartsWith("NavalDLC", StringComparison.Ordinal) || a.GetName().Name.StartsWith("StoryMode", StringComparison.Ordinal)));
        return "every type of " + AppDomain.CurrentDomain.GetAssemblies().Count(a => !a.GlobalAssemblyCache && !a.IsDynamic) +
            " loaded assemblies is listable (" + naval + " of War Sails and StoryMode), and " + converters.Length +
            " lobby message converters start";
    }

    private static string Broken()
    {
        foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies().Where(a => !a.GlobalAssemblyCache && !a.IsDynamic))
        {
            try { assembly.GetTypes(); }
            catch (ReflectionTypeLoadException ex)
            {
                return assembly.GetName().Name + " cannot list its types: " +
                    string.Join(" | ", ex.LoaderExceptions.Where(cause => cause != null).Select(cause => cause.Message).Distinct().Take(3));
            }
        }
        return null;
    }
}
'@
Add-Type -TypeDefinition $code -ReferencedAssemblies System.Xml, System.Core
$result = [NavalGuestTypeScan]::Run($GameRoot, (Resolve-Path -LiteralPath $CandidateDirectory).Path)
"PASS a player who is not the host: $result; the game's strict assembly resolution was used, no game code was started."
