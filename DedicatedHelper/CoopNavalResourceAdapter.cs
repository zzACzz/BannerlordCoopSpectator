using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using CoopSpectator.Infrastructure;

namespace CoopSpectator.DedicatedHelper
{
    // Generates a resource-only optional module. Official SubModule.xml and bin
    // stay untouched; no Naval campaign/UI submodule is instantiated in MP/DS.
    public static class CoopNavalResourceAdapter
    {
        private const int MaximumNestedFiles = 2048;
        private static readonly string[] ResourceDirectories = { "AssetPackages", "Atmospheres", "GUI",
            "Music", "NavMeshPrefabs", "Prefabs", "SceneObj", "Sounds", "TileSets", "Videos" };
        private static readonly HashSet<string> CatalogKinds = new HashSet<string>(StringComparer.Ordinal) {
            "Items", "CraftingPieces", "CraftingTemplates", "WeaponDescriptions", "SPCultures" };

        public static string Prepare(string gameRoot, string installationRoot)
            => PrepareCore(gameRoot, installationRoot, false);

        public static string PrepareClient(string gameRoot, string installationRoot)
            => PrepareCore(gameRoot, installationRoot, true);

        internal static void ValidateClientCatalog(string gameRoot, string catalogRoot)
        {
            string source = WindowsDirectoryJunction.ResolveDirectory(Path.Combine(gameRoot, "Modules", "NavalDLC"));
            ValidateOwned(catalogRoot, source, true);
            if (File.ReadAllLines(Path.Combine(catalogRoot, "warhost-resources.txt"))[2] != CoopCampaignContentProfile.Compute(gameRoot, true))
                throw new IOException("Naval client catalog does not match the current official resources.");
        }

        // Read-only: true when the installed client catalog is the mod's own and
        // matches the current official War Sails resources.
        internal static bool IsClientCatalogCurrent(string gameRoot)
        {
            try
            {
                gameRoot = WindowsDirectoryJunction.ResolveDirectory(gameRoot);
                string target = Path.Combine(gameRoot, "Modules", CoopCampaignContentProfile.NavalClientCatalogId);
                if (!WindowsDirectoryJunction.Exists(target)) return false;
                ValidateClientCatalog(gameRoot, target);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static string PrepareCore(string gameRoot, string installationRoot, bool catalogOnly)
        {
            gameRoot = WindowsDirectoryJunction.ResolveDirectory(gameRoot);
            installationRoot = WindowsDirectoryJunction.ResolveDirectory(installationRoot);
            string modules = Path.Combine(installationRoot, "Modules");
            if (!Directory.Exists(modules) || WindowsDirectoryJunction.IsReparsePoint(modules))
                throw new IOException("Module adapter requires an ordinary Modules directory.");
            string source = WindowsDirectoryJunction.ResolveDirectory(Path.Combine(gameRoot, "Modules", "NavalDLC"));
            string profile = CoopCampaignContentProfile.Compute(gameRoot, true);
            string adapterId = catalogOnly ? CoopCampaignContentProfile.NavalClientCatalogId : CoopCampaignContentProfile.NavalAdapterId;
            string target = Path.Combine(modules, adapterId);
            using (var fileLock = new FileStream(Path.Combine(installationRoot, "CoopSpectator.naval-resources.lock"),
                FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            {
                if (WindowsDirectoryJunction.Exists(target))
                {
                    string installedProfile = ValidateOwned(target, source, catalogOnly, reusingProfile: profile);
                    if (installedProfile == profile) return profile;
                }
                RequireAdapterPathBudget(installationRoot, target, source, catalogOnly);
                string backupRoot = Path.Combine(installationRoot, "CoopSpectator.SharedModuleBackups");
                if (WindowsDirectoryJunction.Exists(backupRoot) && WindowsDirectoryJunction.IsReparsePoint(backupRoot))
                    throw new IOException("Adapter backups must not use an unknown link.");
                Directory.CreateDirectory(backupRoot);
                string transaction = Path.Combine(backupRoot, "Naval-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfff") + "-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(transaction);
                string staged = NewStage(installationRoot);
                string prior = Path.Combine(transaction, "previous-adapter");
                if (!IsChildPath(modules, target) || !IsChildPath(Path.Combine(installationRoot, StageDirectory), staged) || !IsChildPath(backupRoot, prior))
                    throw new IOException("Adapter transaction paths escape their installation boundary.");
                Directory.CreateDirectory(staged);
                bool moved = false, installed = false;
                try
                {
                    Build(staged, source, profile, catalogOnly);
                    ValidateOwned(staged, source, catalogOnly);
                    if (Directory.Exists(target)) { Directory.Move(target, prior); moved = true; }
                    Directory.Move(staged, target);
                    installed = true;
                    File.WriteAllText(Path.Combine(transaction, "RESTORE.txt"), "State=committed\nAdapter=" + target +
                        "\nSource=" + source + "\nPrevious=" + (moved ? prior : "none") + "\n", new UTF8Encoding(false));
                    return profile;
                }
                catch
                {
                    // Never recursively delete linked resources, even on failure.
                    // Staging stays outside Modules for diagnosis/manual recovery.
                    if (installed) { ValidateOwned(target, source, catalogOnly); Directory.Move(target, staged); }
                    if (moved && !WindowsDirectoryJunction.Exists(target)) Directory.Move(prior, target);
                    throw;
                }
            }
        }

        private static void Build(string staged, string source, string profile, bool catalogOnly)
        {
            foreach (string name in catalogOnly ? new string[0] : ResourceDirectories)
            {
                string directory = Path.Combine(source, name);
                if (Directory.Exists(directory)) WindowsDirectoryJunction.Create(Path.Combine(staged, name), directory);
            }
            foreach (string required in catalogOnly ? new string[0] : new[] { "AssetPackages", "SceneObj" })
                if (!Directory.Exists(Path.Combine(staged, required))) throw new IOException("Naval resources are incomplete: " + required);
            if (!catalogOnly)
                CoopNavalAssetPackages.Build(Path.Combine(source, "AssetPackages"),
                    Path.Combine(staged, CoopCampaignContentProfile.NavalDedicatedPackagesDirectory), includePackedPrefabs: true);
            string sourceData = Path.Combine(source, "ModuleData"), localData = Path.Combine(staged, "ModuleData");
            Directory.CreateDirectory(localData);
            string[] metadata = Directory.GetFiles(sourceData, "*", SearchOption.TopDirectoryOnly);
            if (metadata.Length > 128 || metadata.Sum(p => new FileInfo(p).Length) > 16L * 1024 * 1024)
                throw new IOException("Naval metadata exceeds the bounded local projection budget.");
            if (!catalogOnly) foreach (string file in metadata) File.Copy(file, Path.Combine(localData, Path.GetFileName(file)));
            foreach (string directory in catalogOnly ? new string[0] : Directory.GetDirectories(sourceData))
            {
                if (Path.GetFileName(directory).Equals("WarhostPrepared", StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Official module occupies the adapter's private metadata namespace.");
                WindowsDirectoryJunction.Create(Path.Combine(localData, Path.GetFileName(directory)), directory);
            }
            string prepared = Path.Combine(localData, "WarhostPrepared");
            Directory.CreateDirectory(Path.Combine(prepared, "XSLT"));
            XmlDocument official = CoopCampaignContentProfile.ReadDescriptor(source, "NavalDLC");
            var descriptor = new XmlDocument { XmlResolver = null };
            descriptor.LoadXml("<Module><Name value='Warhost Naval resources'/><Id value='" +
                (catalogOnly ? CoopCampaignContentProfile.NavalClientCatalogId : CoopCampaignContentProfile.NavalAdapterId) +
                "'/><Version value='v1.0.0'/><SingleplayerModule value='false'/><MultiplayerModule value='true'/>" +
                "<DependedModules><DependedModule Id='Native'/><DependedModule Id='SandBoxCore'/><DependedModule Id='Sandbox'/>" +
                "<DependedModule Id='Multiplayer'/></DependedModules><SubModules/><Xmls/></Module>");
            int index = 0;
            foreach (XmlNode entry in official.SelectNodes("/Module/Xmls/XmlNode"))
            {
                string kind = entry.SelectSingleNode("XmlName/@id")?.Value;
                if (!CatalogKinds.Contains(kind ?? string.Empty)) continue;
                foreach (string file in CoopCampaignContentProfile.ResolveDataFiles(source, entry.SelectSingleNode("XmlName/@path")?.Value))
                {
                    bool stylesheet = string.Equals(Path.GetExtension(file), ".xslt", StringComparison.OrdinalIgnoreCase);
                    string name = (stylesheet ? "XSLT/" : "") + "catalog-" + index++;
                    string output = Path.Combine(prepared, name.Replace('/', Path.DirectorySeparatorChar) + (stylesheet ? ".xslt" : ".xml"));
                    XmlDocument data = CoopCampaignContentProfile.ReadXml(file);
                    if (kind == "Items" && !stylesheet)
                        foreach (XmlElement item in data.SelectNodes("/Items/*")) item.SetAttribute("multiplayer_item", "true");
                    data.Save(output);
                    var xmlNode = descriptor.CreateElement("XmlNode");
                    var xmlName = descriptor.CreateElement("XmlName");
                    xmlName.SetAttribute("id", kind); xmlName.SetAttribute("path", "WarhostPrepared/" + name);
                    xmlNode.AppendChild(xmlName);
                    var types = descriptor.CreateElement("IncludedGameTypes");
                    foreach (string gameType in new[] { "MultiplayerGame", "EditorGame" })
                    {
                        var type = descriptor.CreateElement("GameType"); type.SetAttribute("value", gameType); types.AppendChild(type);
                    }
                    xmlNode.AppendChild(types); descriptor.SelectSingleNode("/Module/Xmls").AppendChild(xmlNode);
                }
            }
            descriptor.Save(Path.Combine(staged, "SubModule.xml"));
            var lines = new List<string> { CoopCampaignContentProfile.AdapterFormat, source, profile };
            foreach (string file in new[] { Path.Combine(staged, "SubModule.xml") }.Concat(
                Directory.GetFiles(localData, "*", SearchOption.TopDirectoryOnly)).Concat(
                Directory.GetFiles(prepared, "*", SearchOption.AllDirectories))
                .OrderBy(p => p, StringComparer.Ordinal))
                lines.Add(file.Substring(staged.Length + 1) + "|" + Hash(file));
            File.WriteAllLines(Path.Combine(staged, "warhost-resources.txt"), lines, new UTF8Encoding(false));
        }

        private static string ValidateOwned(string root, string source, bool catalogOnly, string reusingProfile = null)
        {
            if (WindowsDirectoryJunction.IsReparsePoint(root)) throw new IOException("Resource adapter root must not be a link: " + root);
            var descriptor = CoopCampaignContentProfile.ReadDescriptor(root, catalogOnly ?
                CoopCampaignContentProfile.NavalClientCatalogId : CoopCampaignContentProfile.NavalAdapterId);
            if (descriptor.SelectNodes("/Module/SubModules/SubModule").Count != 0)
                throw new IOException("Resource adapter must not load gameplay submodules.");
            string marker = Path.Combine(root, "warhost-resources.txt");
            if (!File.Exists(marker) || new FileInfo(marker).Length > 1024 * 1024) throw new IOException("Foreign adapter directory preserved: " + root);
            string[] lines = File.ReadAllLines(marker);
            if (lines.Length < 4 || lines.Length > MaximumNestedFiles + 256 || lines[0] != CoopCampaignContentProfile.AdapterFormat ||
                !WindowsDirectoryJunction.SamePath(lines[1], source) || !CoopCampaignContentProfile.IsNaval(lines[2]))
                throw new IOException("Adapter ownership/source identity is invalid: " + root);
            string localData = Path.Combine(root, "ModuleData"), prepared = Path.Combine(localData, "WarhostPrepared");
            if (WindowsDirectoryJunction.IsReparsePoint(localData) || WindowsDirectoryJunction.IsReparsePoint(prepared) ||
                WindowsDirectoryJunction.IsReparsePoint(Path.Combine(prepared, "XSLT")))
                throw new IOException("Adapter private metadata must not be linked.");
            foreach (string directory in Directory.GetDirectories(prepared))
                if (!string.Equals(Path.GetFileName(directory), "XSLT", StringComparison.Ordinal) ||
                    WindowsDirectoryJunction.IsReparsePoint(directory) || Directory.GetDirectories(directory).Length != 0)
                    throw new IOException("Unexpected adapter private metadata directory.");
            var recorded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string nested = Path.Combine(root, "NestedPrefabs");
            if (WindowsDirectoryJunction.Exists(nested))
            {
                if (catalogOnly || WindowsDirectoryJunction.IsReparsePoint(nested) ||
                    Directory.GetDirectories(nested).Any(path => WindowsDirectoryJunction.IsReparsePoint(path) || Directory.GetDirectories(path).Length != 0))
                    throw new IOException("Adapter nested prefab storage must be private and bounded.");
            }
            foreach (string line in lines.Skip(3))
            {
                string[] pair = line.Split('|');
                if (pair.Length != 2 || Path.IsPathRooted(pair[0]) || pair[0].Contains("..") ||
                    (pair[0] != "SubModule.xml" && !pair[0].StartsWith("ModuleData\\", StringComparison.Ordinal) &&
                     (catalogOnly || !pair[0].StartsWith("NestedPrefabs\\", StringComparison.Ordinal))) ||
                    !IsChildPath(root, Path.Combine(root, pair[0])))
                    throw new IOException("Invalid adapter file identity.");
                if (!recorded.Add(pair[0])) throw new IOException("Duplicate adapter file identity.");
                string file = Path.Combine(root, pair[0]);
                if (WindowsDirectoryJunction.IsReparsePoint(file) || Hash(file) != pair[1])
                    throw new IOException("Modified adapter data preserved: " + file);
            }
            var actual = new HashSet<string>(new[] { Path.Combine(root, "SubModule.xml") }.Concat(
                Directory.GetFiles(localData, "*", SearchOption.TopDirectoryOnly)).Concat(
                Directory.GetFiles(prepared, "*", SearchOption.AllDirectories)).Concat(
                Directory.Exists(nested) ? Directory.GetFiles(nested, "*", SearchOption.AllDirectories) : new string[0])
                .Select(p => p.Substring(root.Length + 1)),
                StringComparer.OrdinalIgnoreCase);
            if (!actual.SetEquals(recorded)) throw new IOException("Unexpected adapter metadata files preserved.");
            if (catalogOnly && (Directory.GetDirectories(root).Any(p => Path.GetFileName(p) != "ModuleData") ||
                Directory.GetDirectories(localData).Any(p => Path.GetFileName(p) != "WarhostPrepared") ||
                Directory.GetFiles(localData).Length != 0))
                throw new IOException("Client catalog must not duplicate official resources or load bin assemblies.");
            // Reuse needs the current package layout. A different owned profile
            // can still have the old layout and is only eligible for migration.
            ValidateDedicatedPackages(root, source, catalogOnly, required: reusingProfile == null || lines[2] == reusingProfile);
            foreach (string name in catalogOnly ? new string[0] : ResourceDirectories)
                if (Directory.Exists(Path.Combine(source, name)) &&
                    (!WindowsDirectoryJunction.IsReparsePoint(Path.Combine(root, name)) ||
                     !WindowsDirectoryJunction.SamePath(WindowsDirectoryJunction.ReadTarget(Path.Combine(root, name)),
                         WindowsDirectoryJunction.ResolveDirectory(Path.Combine(source, name)))))
                    throw new IOException("Adapter resource link mismatch: " + name);
            foreach (string directory in catalogOnly ? new string[0] : Directory.GetDirectories(Path.Combine(source, "ModuleData")))
            {
                string local = Path.Combine(root, "ModuleData", Path.GetFileName(directory));
                if (!WindowsDirectoryJunction.IsReparsePoint(local) ||
                    !WindowsDirectoryJunction.SamePath(WindowsDirectoryJunction.ReadTarget(local), WindowsDirectoryJunction.ResolveDirectory(directory)))
                    throw new IOException("Adapter metadata directory link mismatch: " + local);
            }
            return lines[2];
        }

        private static void ValidateDedicatedPackages(string root, string source, bool catalogOnly, bool required)
        {
            if (catalogOnly) return;
            string packages = Path.Combine(root, CoopCampaignContentProfile.NavalDedicatedPackagesDirectory);
            if (!WindowsDirectoryJunction.Exists(packages))
            {
                if (required) throw new IOException("The naval adapter is missing its dedicated asset packages.");
                return; // Fully owned predecessor only; current-profile reuse requires it.
            }
            if (WindowsDirectoryJunction.IsReparsePoint(packages))
            {
                if (required || !WindowsDirectoryJunction.SamePath(WindowsDirectoryJunction.ReadTarget(packages),
                    WindowsDirectoryJunction.ResolveDirectory(Path.Combine(source, "AssetPackages"))))
                    throw new IOException("Client or foreign package alias cannot serve dedicated assets.");
                return; // Exact owned predecessor alias; only transactional regeneration may migrate it.
            }
            // An existing DsAssetPackages folder selects the native packed reader;
            // it never falls back to loose NestedPrefabs when the XML is missing.
            // Only predecessor validation may admit the old TPAC-only directory.
            CoopNavalAssetPackages.Verify(Path.Combine(source, "AssetPackages"), packages,
                includePackedPrefabs: required || File.Exists(Path.Combine(packages, CoopNavalAssetPackages.PackedPrefabsFile)));
        }

        internal const string StageDirectory = "CoopStage";

        // The dedicated packed reader serves every nested prefab from
        // DsAssetPackages/nested_prefabs_packed.xml and never opens loose
        // NestedPrefabs files once that directory exists, so none are written.
        // Staging must never be deeper than the installed adapter: file calls in
        // the game process reject paths of 260 characters or more.
        internal static string NewStage(string installationRoot)
        {
            string root = Path.Combine(installationRoot, StageDirectory);
            if (WindowsDirectoryJunction.Exists(root) && (!Directory.Exists(root) || WindowsDirectoryJunction.IsReparsePoint(root)))
                throw new IOException("Adapter staging must be an ordinary directory: " + root);
            string staged = Path.Combine(root, Guid.NewGuid().ToString("N").Substring(0, 8));
            if (!IsChildPath(root, staged) || WindowsDirectoryJunction.Exists(staged))
                throw new IOException("Adapter staging path is unavailable: " + staged);
            return staged;
        }

        internal static void RequirePathBudget(string installationRoot, string root, IEnumerable<string> relatives)
        {
            foreach (string relative in relatives)
            {
                string file = Path.Combine(root, relative);
                if (file.Length >= 260 || file.LastIndexOf(Path.DirectorySeparatorChar) >= 248)
                    throw new IOException("The installation path is too long for the co-op resources. Move this installation to a shorter folder: " + installationRoot);
            }
        }

        // Runs before any directory is created, moved or linked.
        private static void RequireAdapterPathBudget(string installationRoot, string target, string source, bool catalogOnly)
        {
            var relatives = new List<string> { Path.Combine("ModuleData", "WarhostPrepared", "XSLT", "catalog-9999.xslt") };
            if (!catalogOnly)
            {
                string packages = Path.Combine(source, "AssetPackages"), data = Path.Combine(source, "ModuleData");
                if (!Directory.Exists(packages) || !Directory.Exists(data)) throw new IOException("Naval resources are incomplete.");
                foreach (string file in Directory.GetFiles(packages, "*.tpac").Concat(new[] { CoopNavalAssetPackages.PackedPrefabsFile }))
                {
                    string relative = Path.Combine(CoopCampaignContentProfile.NavalDedicatedPackagesDirectory, Path.GetFileName(file));
                    relatives.Add(relative);
                    RequireNativeXmlPathBudget(installationRoot, relative);
                }
                foreach (string file in Directory.GetFiles(data, "*", SearchOption.TopDirectoryOnly))
                    relatives.Add(Path.Combine("ModuleData", Path.GetFileName(file)));
            }
            RequirePathBudget(installationRoot, target, relatives);
        }

        internal static void RequireNativeXmlPathBudget(string installationRoot, string relative)
        {
            if (Path.IsPathRooted(relative) || relative.Contains(".."))
                throw new IOException("Invalid native naval XML path.");
            // Shipping TiXmlHelper opens this unnormalized relative spelling.
            // A legacy process can reject it even when the normalized file exists.
            string raw = Path.Combine(Path.GetFullPath(installationRoot), "bin", "Win64_Shipping_Server",
                "..", "..", "Modules", CoopCampaignContentProfile.NavalAdapterId, relative);
            if (raw.Length >= 260)
                throw new IOException("Native naval XML path exceeds the legacy loader capacity; use a shorter dedicated installation path: " + relative);
        }

        private static bool IsChildPath(string root, string path) => Path.GetFullPath(path).StartsWith(
            Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

        private static string Hash(string file)
        {
            using (var stream = File.OpenRead(file)) using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", string.Empty);
        }
    }
}
