using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CoopSpectator.Infrastructure;

internal static class Program
{
    private static int checks;
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception(name);
        checks++; Console.WriteLine("PASS " + name);
    }
    private static void Write(string root, string path, string text)
    {
        string file = Path.Combine(root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllText(file, text, new System.Text.UTF8Encoding(false));
    }
    private static int Main(string[] args)
    {
        string output = args.Length == 0 ? Path.Combine(Path.GetTempPath(), "CoopContentProfileTests") : args[0];
        string root = Path.GetFullPath(Path.Combine(output, "fixture-" + Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(root);
        // Retain the exact small fixture for repeatability; no user installation writes.
        Console.WriteLine("Fixture=" + root);
        foreach (string module in new[] { "Native", "SandBoxCore", "Sandbox", "NavalDLC" })
        {
            Write(root, "Modules/" + module + "/SubModule.xml", "<Module><Id value='" + module +
                "'/><Xmls><XmlNode><XmlName id='Items' path='items'/></XmlNode></Xmls></Module>");
            Write(root, "Modules/" + module + "/ModuleData/items.xml", "<Items><Item id='" + module + "'/></Items>");
        }
        Write(root, CoopCampaignContentProfile.MapVisualSourceRelativePath, "<prefabs/>");
        foreach (string module in new[] { "Sandbox", "NavalDLC" })
        {
            Write(root, "Modules/" + module + "/SceneObj/Main_map/scene.xscene", "scene-" + module);
            Write(root, "Modules/" + module + "/SceneObj/Main_map/z.bin", "last");
            Write(root, "Modules/" + module + "/SceneObj/Main_map/A.bin", "first");
        }
        Write(root, CoopCampaignContentProfile.NavalNestedPrefabsRelativePath, "<entity name='boat'/>");
        foreach (string name in new[] { "NavalDLC.dll", "NavalDLC.View.dll" })
            Write(root, "Modules/NavalDLC/bin/Win64_Shipping_Client/" + name, "assembly-" + name);
        foreach (string name in new[] { "coopspectator_crafting_pieces.xml", "coopspectator_items.xml", "coopspectator_campaign_mirror_items.xml" })
            Write(root, "Modules/CoopSpectator/ModuleData/" + name, "<catalog name='" + name + "'/>");
        // Creation order, lexical order and read-completion order deliberately differ.
        foreach (string name in new[] { "z-last", "B-second", "a-first", "middle", "other" })
            Write(root, "Modules/NavalDLC/AssetPackages/" + name + ".tpac", name + new string('x', name == "a-first" ? 524288 : 17));
        // Golden identities recorded from the original sequential implementation.
        string naval = "naval-v1:e128c7f09dd2ca465be4f99f9829f892e3ca455f4401e79f255dd507bb0e305b";
        string basic = "base-v1:d9ab8fb2df9c1ccd0e163007fcaab09a9dba83be9b60bd2e2f202eba2c50ef15";
        Console.WriteLine("GoldenNaval=" + naval + " GoldenBase=" + basic);
        Check(CoopCampaignContentProfile.Compute(root, true) == naval, "original naval byte identity and ordered packages");
        Check(CoopCampaignContentProfile.Compute(root, false) == basic, "original base byte identity");
        string[] concurrent = new string[8];
        Parallel.For(0, concurrent.Length, i => concurrent[i] = CoopCampaignContentProfile.Compute(root, true));
        Check(concurrent.All(p => p == naval), "concurrent invocations have isolated deterministic results");

        string package = Path.Combine(root, "Modules/NavalDLC/AssetPackages/B-second.tpac");
        byte[] content = File.ReadAllBytes(package); var stamp = File.GetLastWriteTimeUtc(package);
        byte[] changed = (byte[])content.Clone(); changed[0] ^= 1;
        File.WriteAllBytes(package, changed); File.SetLastWriteTimeUtc(package, stamp);
        string changedProfile = CoopCampaignContentProfile.Compute(root, true);
        Check(changedProfile != naval,
            "equal-length equal-timestamp content change is still hashed");
        Check(CoopCampaignContentProfile.Compute(root, false) == basic, "naval changes do not contaminate base profiles");
        File.WriteAllBytes(package, content); File.SetLastWriteTimeUtc(package, stamp);
        Check(CoopCampaignContentProfile.Compute(root, true) == naval, "restored content has no stale cache");

        using (var locked = File.Open(package, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            bool currentFailed = false;
            try { CoopCampaignContentProfile.Compute(root, true); }
            catch (IOException ex) { currentFailed = ex.Message.Contains("B-second.tpac"); }
            Check(currentFailed, "locked file fails closed with actionable filename");
        }
        Check(CoopCampaignContentProfile.Compute(root, true) == naval, "locked-file failure releases worker handles");
        string renamed = package + ".saved"; File.Move(package, renamed);
        Check(CoopCampaignContentProfile.Compute(root, true) != naval, "removed inventory member changes identity");
        File.Move(renamed, package);
        string packed = Path.Combine(root, CoopCampaignContentProfile.NavalNestedPrefabsRelativePath);
        File.Move(packed, packed + ".saved");
        bool missing = false;
        try { CoopCampaignContentProfile.Compute(root, true); } catch (IOException) { missing = true; }
        Check(missing, "missing required input never returns partial identity");
        File.Move(packed + ".saved", packed);
        Check(CoopCampaignContentProfile.Compute(root, true) == naval, "failure leaves independent next capture valid");
        string copied = Path.Combine(output, "fixture-relocated-" + Guid.NewGuid().ToString("N"));
        foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
        {
            string target = Path.Combine(copied, file.Substring(root.Length + 1));
            Directory.CreateDirectory(Path.GetDirectoryName(target)); File.Copy(file, target);
        }
        Check(CoopCampaignContentProfile.Compute(copied, true) == naval, "absolute installation location does not alter identity");
        Console.WriteLine("PASS checks=" + checks);
        return 0;
    }
}
