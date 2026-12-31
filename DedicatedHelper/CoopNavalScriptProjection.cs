using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using CoopSpectator.Infrastructure;

namespace CoopSpectator.DedicatedHelper
{
    // File-only projection. The official assembly and all native libraries stay unchanged.
    public static partial class CoopNavalScriptProjection
    {
        public const string Format = CoopCampaignContentProfile.NavalServerScriptsFormat;
        private const string LegacyImageHash = "942F8A9DBCD899AAFA38728BD51AA05EC0092B76D7BBD06CC6FCAF3FCCC80E6E";
        private const string LegacyProfile = "naval-v1:6a84f485c33a6193f71877ed685d529acf3a777c53fc87144100244f8f4bb2c4";
        private const string LegacyV2ImageHash = "9B6139207062CF8CD3BD8A30448C3C5EA34AB066724171870749628135A199BB";
        private const string LegacyV2Profile = "naval-v1:7ab3e7d1f4807dcf5d553518af98e32db5f51004d75834fb2b3eba74f4874c07";
        private const string LegacyV3ImageHash = "301CAEADED372B4104DA0C33A1451D1E5C847532AF553050D7F31C8E181392A2";
        private const string LegacyV3Profile = "naval-v1:c0dbac49bc08a6216a9ac1125a3e931e89f30faa7199dbe996db7bed97aa326d";
        private const string LegacyV3PackedProfile = "naval-v1:0f054c0e0e806583be975425bcbb62090f58dc6837ba44c9c45aeeef1a8108d1";
        private const string LegacyV4ImageHash = "6D185BD8C2B623BC68AF5890710BE803725B32766C40B7A02FE3AC5B8FB3DA16";
        private const string LegacyV4Profile = "naval-v1:e9f770c8ee8bfd1b7941f2aa2d98377f66f55e40b418b31cbd3bac3dd46df137";
        private const string LegacyV5ImageHash = "E457BAB648EF0BF7EC4118BBDC333C641A48A32AF46AC13CABB0198E5E44F42B";
        private const string LegacyV5Profile = "naval-v1:85bb8ef43044a22452ad508de67af84e4e266ca2b2598fa042e1becbc6c9e007";
        private const string LegacyV6ImageHash = "43B3FD49460349B08F9469E6F8E2A3ED8C7D181741C144BA679EA40BD2829C40";
        private const string LegacyV6Profile = "naval-v1:64ce78c4fa69825f905becedaea65521508c79ae074ee0eb289be9e6683f3929";
        private const string LegacyOfficialHash = "146E16DE9AC242EF63047CC337C858FFAF24A7B153F7BD7E18F1CCCA1D268A94";
        private const string LegacyEngineHash = "C058E290DAE37577014791B27142B40F71EF70385D6BE05CCB87336F01FD1062";
        // Game 1.5.8: War Sails' NavalDLC.dll and the dedicated server's TaleWorlds.Engine.dll.
        private const string OfficialHash = "1C21BF8BB6330BD730BE0B06DED79E3085B702E79023E78FAF091C722D860BFB";
        private const string EngineHash = "223CCAEE44996684F16F650B49EF7247C4A59377F557A6065C88294B14EDE737";
        // Game 1.5.7: an image this mod made from that pair is still its own and is replaced.
        private const string PreviousOfficialHash = "6294D1BD181C4A7366D4BAFCA4FBF446A1E9523512A33ECB3D818AA19C8CCB45";
        private const string PreviousEngineHash = "65BA9FAB8EEA683B382C654E52AE58CF9D0F4A93757CFC4D785DF0653D4BA4C0";
        private const string SupportedGame = " This build of Coop Warhost is made for game v1.5.8. Update the game, War Sails and" +
            " the Dedicated Server in Steam to that version, or install the Coop Warhost build made for your game version.";
        private const string PackedHash = "AF57EB40173599434D7B1E49A33987DE94ACFF8E372E96B4D4AECDA8F274A309";
        private const string Marker = "warhost-scripts.txt";

        public static string Prepare(string gameRoot, string serverRoot) => PrepareCore(gameRoot, serverRoot, null);

        // The launcher has just fully verified the resources in this same
        // preparation call. Reuse their identity without reading every package twice.
        internal static string PrepareWithVerifiedResources(string gameRoot, string serverRoot, string profile)
        {
            if (!CoopCampaignContentProfile.IsNaval(profile)) throw new ArgumentException("Invalid verified naval resources profile.", nameof(profile));
            return PrepareCore(gameRoot, serverRoot, profile);
        }

        private static string PrepareCore(string gameRoot, string serverRoot, string profile)
        {
            string target = Target(serverRoot);
            byte[] image = Build(gameRoot, serverRoot);
            string receipt = Receipt(gameRoot, image, profile);
            string backupRoot = Path.Combine(serverRoot, "CoopSpectator.SharedModuleBackups");
            OrdinaryPath(serverRoot, backupRoot);
            Directory.CreateDirectory(backupRoot);
            using (var held = new FileStream(Path.Combine(backupRoot, "naval-scripts.lock"),
                FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            {
                if (Directory.Exists(target))
                {
                    ValidateInventory(target, gameRoot, Hash(image));
                    if (File.ReadAllText(Path.Combine(target, Marker)) == receipt &&
                        Hash(File.ReadAllBytes(Path.Combine(target, "NavalDLC.dll"))) == Hash(image))
                        return Path.Combine(target, "NavalDLC.dll");
                }
                string transaction = Path.Combine(backupRoot, "NavalScripts-" + Guid.NewGuid().ToString("N"));
                string staged = Path.Combine(transaction, "pending"), previous = Path.Combine(transaction, "previous");
                OrdinaryPath(serverRoot, transaction);
                Directory.CreateDirectory(staged);
                File.WriteAllBytes(Path.Combine(staged, "NavalDLC.dll"), image);
                File.WriteAllText(Path.Combine(staged, Marker), receipt, new UTF8Encoding(false));
                ValidateInventory(staged);
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                bool moved = false, installed = false;
                try
                {
                    if (Directory.Exists(target)) { Directory.Move(target, previous); moved = true; }
                    Directory.Move(staged, target); installed = true;
                    File.WriteAllText(Path.Combine(transaction, "RESTORE.txt"),
                        "Target=" + target + "\nPrevious=" + (moved ? previous : "none") + "\n", new UTF8Encoding(false));
                }
                catch
                {
                    if (installed) Directory.Move(target, staged);
                    if (moved && !Directory.Exists(target)) Directory.Move(previous, target);
                    throw;
                }
                return Path.Combine(target, "NavalDLC.dll");
            }
        }

        public static string Verify(string gameRoot, string serverRoot) => Verify(gameRoot, serverRoot, out _);

        internal static string Verify(string gameRoot, string serverRoot, out (string Profile, string[] Catalogs) verifiedContent)
        {
            string target = Target(serverRoot);
            ValidateInventory(target);
            byte[] expected = Build(gameRoot, serverRoot);
            string profile = CoopCampaignContentProfile.Compute(gameRoot, true, null, out string[] catalogs);
            if (File.ReadAllText(Path.Combine(target, Marker)) != Receipt(gameRoot, expected, profile) ||
                Hash(File.ReadAllBytes(Path.Combine(target, "NavalDLC.dll"))) != Hash(expected))
                throw new IOException("The private naval script projection does not match its verified inputs.");
            verifiedContent = (profile, catalogs);
            return Path.Combine(target, "NavalDLC.dll");
        }

        private static byte[] Build(string gameRoot, string serverRoot)
        {
            string source = Path.Combine(gameRoot, "Modules", "NavalDLC", "bin", "Win64_Shipping_Client", "NavalDLC.dll");
            string engine = Path.Combine(serverRoot, "bin", "Win64_Shipping_Server", "TaleWorlds.Engine.dll");
            byte[] sourceImage = File.ReadAllBytes(source);
            if (Hash(sourceImage) != OfficialHash) throw new IOException("Unsupported official naval script source: " + source + "." + SupportedGame);
            RequireHash(engine, EngineHash, SupportedGame);
            RequireHash(Path.Combine(gameRoot, CoopCampaignContentProfile.NavalNestedPrefabsRelativePath), PackedHash, SupportedGame);
            CoopNavalAuthoredGeometry.Read(gameRoot);
            CoopNavalAuthoredGeometry.VerifyPrefabBindings(gameRoot);
            // This identity root has exactly one untransformed meta-mesh and no physics,
            // children or scripts. Only this shape admits the real mesh-bounds bridge shim.
            XmlNode entity = null;
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null, ConformanceLevel = ConformanceLevel.Fragment,
                MaxCharactersInDocument = 128L * 1024 * 1024 };
            using (var reader = XmlReader.Create(Path.Combine(gameRoot,
                CoopCampaignContentProfile.NavalNestedPrefabsRelativePath), settings))
                while (reader.Read())
                    if (reader.NodeType == XmlNodeType.Element && reader.Name == "entity" &&
                        reader.GetAttribute("name") == "ship_connection_plank_no_physics_a")
                    {
                        if (entity != null) throw new IOException("Duplicate boarding plank prefab identity.");
                        var document = new XmlDocument { XmlResolver = null };
                        using (var subtree = reader.ReadSubtree()) document.Load(subtree);
                        entity = document.DocumentElement;
                    }
            if (entity == null) throw new IOException("Missing boarding plank prefab identity.");
            if (entity.Attributes.Count != 1 || entity.SelectNodes("*").Count != 2 ||
                entity.SelectSingleNode("prefab_link") == null || entity.SelectNodes("components/*").Count != 1 ||
                entity.SelectSingleNode("components/meta_mesh_component/@name")?.Value != "boarding_bridge_segment_a" ||
                entity.SelectNodes("components/meta_mesh_component/*").Count != 1 ||
                entity.SelectSingleNode("components/meta_mesh_component/prefab_link") == null)
                throw new IOException("The boarding plank is not the admitted single-mesh identity root.");
            return Rewrite(sourceImage);
        }

        private static string Receipt(string gameRoot, byte[] image, string profile = null) => Format + "\n" +
            Path.GetFullPath(gameRoot).TrimEnd('\\', '/') + "\n" + (profile ?? CoopCampaignContentProfile.Compute(gameRoot, true)) +
            "\n" + OfficialHash + "\n" + EngineHash + "\n" + Hash(image) + "\n";

        private static string Target(string serverRoot)
        {
            string target = Path.Combine(Path.GetFullPath(serverRoot), "Modules", "CoopSpectatorDedicated",
                "ModuleData", "NavalServerScripts");
            OrdinaryPath(serverRoot, target);
            return target;
        }

        private static void OrdinaryPath(string root, string target)
        {
            root = Path.GetFullPath(root).TrimEnd('\\', '/');
            target = Path.GetFullPath(target);
            if (!target.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new IOException("The naval script path escapes its installation.");
            for (string current = target; current != null; current = Path.GetDirectoryName(current))
            {
                if ((File.Exists(current) || Directory.Exists(current)) &&
                    (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("The private naval script path contains a reparse point: " + current);
                if (string.Equals(current, root, StringComparison.OrdinalIgnoreCase)) return;
            }
            throw new IOException("The naval script installation root is invalid.");
        }

        private static void ValidateInventory(string directory, string migratingGameRoot = null, string currentImageHash = null)
        {
            if (!Directory.Exists(directory) || Directory.GetDirectories(directory).Length != 0 ||
                !Directory.GetFiles(directory).Select(Path.GetFileName).OrderBy(p => p, StringComparer.Ordinal)
                    .SequenceEqual(new[] { "NavalDLC.dll", Marker }))
                throw new IOException("Unowned or incomplete private naval scripts directory.");
            foreach (string file in Directory.GetFiles(directory))
                if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("A naval script projection file is a reparse point.");
            string receipt = File.ReadAllText(Path.Combine(directory, Marker));
            if (receipt.Split('\n').FirstOrDefault() == Format)
            {
                if (currentImageHash != null)
                {
                    // The image embeds this mod's assembly version, so a mod update
                    // changes its hash. Ownership is proven by the file matching its
                    // own receipt, not the image this build would produce; a stale
                    // owned image is then replaced (and backed up) by PrepareCore.
                    string[] parts = receipt.Split('\n');
                    if (parts.Length != 7 || parts[1] != Path.GetFullPath(migratingGameRoot).TrimEnd('\\', '/') ||
                        !CoopCampaignContentProfile.IsNaval(parts[2]) ||
                        !((parts[3] == OfficialHash && parts[4] == EngineHash) ||
                          (parts[3] == PreviousOfficialHash && parts[4] == PreviousEngineHash)) ||
                        parts[5].Length != 64 || parts[6] != string.Empty ||
                        Hash(File.ReadAllBytes(Path.Combine(directory, "NavalDLC.dll"))) != parts[5])
                        throw new IOException("Modified current private naval scripts are preserved.");
                }
                return;
            }
            // Only Prepare may migrate the exact previously shipped private image.
            // Unknown or altered legacy ownership must never authorize a takeover.
            string legacy = migratingGameRoot == null ? null : "naval-dedicated-scripts-v1\n" +
                Path.GetFullPath(migratingGameRoot).TrimEnd('\\', '/') + "\n" + LegacyProfile +
                "\n" + LegacyOfficialHash + "\n" + LegacyEngineHash + "\n" + LegacyImageHash + "\n";
            string v2 = migratingGameRoot == null ? null : "naval-dedicated-scripts-v2\n" +
                Path.GetFullPath(migratingGameRoot).TrimEnd('\\', '/') + "\n" + LegacyV2Profile +
                "\n" + LegacyOfficialHash + "\n" + LegacyEngineHash + "\n" + LegacyV2ImageHash + "\n";
            string imageHash = Hash(File.ReadAllBytes(Path.Combine(directory, "NavalDLC.dll")));
            bool v3 = migratingGameRoot != null && imageHash == LegacyV3ImageHash &&
                new[] { LegacyV3Profile, LegacyV3PackedProfile }.Any(profile => receipt == "naval-dedicated-scripts-v3\n" +
                    Path.GetFullPath(migratingGameRoot).TrimEnd('\\', '/') + "\n" + profile +
                    "\n" + LegacyOfficialHash + "\n" + LegacyEngineHash + "\n" + LegacyV3ImageHash + "\n");
            bool v4 = migratingGameRoot != null && imageHash == LegacyV4ImageHash &&
                receipt == "naval-dedicated-scripts-v4\n" +
                    Path.GetFullPath(migratingGameRoot).TrimEnd('\\', '/') + "\n" + LegacyV4Profile +
                    "\n" + LegacyOfficialHash + "\n" + LegacyEngineHash + "\n" + LegacyV4ImageHash + "\n";
            bool v5 = migratingGameRoot != null && imageHash == LegacyV5ImageHash &&
                receipt == "naval-dedicated-scripts-v5\n" +
                    Path.GetFullPath(migratingGameRoot).TrimEnd('\\', '/') + "\n" + LegacyV5Profile +
                    "\n" + LegacyOfficialHash + "\n" + LegacyEngineHash + "\n" + LegacyV5ImageHash + "\n";
            bool v6 = migratingGameRoot != null && imageHash == LegacyV6ImageHash &&
                receipt == "naval-dedicated-scripts-v6\n" +
                    Path.GetFullPath(migratingGameRoot).TrimEnd('\\', '/') + "\n" + LegacyV6Profile +
                    "\n" + LegacyOfficialHash + "\n" + LegacyEngineHash + "\n" + LegacyV6ImageHash + "\n";
            if (!((receipt == legacy && imageHash == LegacyImageHash) || (receipt == v2 && imageHash == LegacyV2ImageHash) || v3 || v4 || v5 || v6))
                throw new IOException("Unknown private naval script owner.");
        }

        private static void RequireHash(string path, string expected, string advice)
        {
            using (var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var sha = SHA256.Create())
                if (BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "") != expected)
                    throw new IOException("Unsupported naval compatibility input: " + path + "." + advice);
        }

        private static string Hash(byte[] bytes)
        {
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
        }
    }
}
