using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using CoopSpectator.DedicatedHelper;
using CoopSpectator.Infrastructure;

internal static class NavalNestedPrefabTests
{
    internal const string Packed = "<?xml version='1.0'?><prefab_files>" +
        "<prefab_file name='shared_deck'><entity name='shared_deck'>\n\t<prefab_link><instance guid='{11111111-1111-1111-1111-111111111111}'/></prefab_link>" +
        "<transform><position type_name='vec3' value='1, 2, 3'/></transform><scripts><script name='ShipAttachmentPointMachine'><variables>" +
        "<variable name='RelatedShipNavmeshOffset' type_name='int' value='3'/></variables></script></scripts></entity></prefab_file></prefab_files>" +
        "<prefab_folders><prefab_folder name='test_ship'><prefab_file name='test_ship'><entity name='test_ship'><scripts>" +
        "<script name='MissionShip'/></scripts><children><entity name='deck'><prefab_link><instance guid='{22222222-2222-2222-2222-222222222222}'/>" +
        "<prefab guid='{11111111-1111-1111-1111-111111111111}'/></prefab_link></entity></children></entity></prefab_file>" +
        "<prefab_file name='sail'><entity name='sail'><physics><body_flags><body_flag name='moveable'/></body_flags></physics></entity>" +
        "</prefab_file></prefab_folder></prefab_folders>";

    internal static void Seed(string game)
    {
        string file = Path.Combine(game, CoopCampaignContentProfile.NavalNestedPrefabsRelativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllText(file, Packed);
    }

    internal static void Run(string game, string adapter, string root)
    {
        CheckNativePathBudget();
        string nested = Path.Combine(adapter, "NestedPrefabs");
        Check(Directory.GetFiles(nested, "*.xml", SearchOption.AllDirectories).Length == 3, "all packed definitions projected");
        Check(!WindowsDirectoryJunction.IsReparsePoint(nested), "private native prefab storage");
        var source = new XmlDocument { PreserveWhitespace = true };
        source.LoadXml("<source>" + Packed.Substring(Packed.IndexOf("<prefab_files>", StringComparison.Ordinal)) + "</source>");
        foreach (var entry in new[] { ("shared_deck.xml", "shared_deck"), ("test_ship/test_ship.xml", "test_ship"), ("test_ship/sail.xml", "sail") })
        {
            var projected = new XmlDocument { PreserveWhitespace = true }; projected.Load(Path.Combine(nested, entry.Item1));
            Check(projected.DocumentElement.Name == "prefab_definition" &&
                projected.SelectSingleNode("/prefab_definition/entity").OuterXml ==
                source.SelectSingleNode("//prefab_file[@name='" + entry.Item2 + "']/entity").OuterXml,
                "authored hierarchy, GUID links, transforms, physics and script variables preserved: " + entry.Item2);
        }
        string sourceFile = Path.Combine(game, CoopCampaignContentProfile.NavalNestedPrefabsRelativePath);
        string baseId = CoopCampaignContentProfile.Compute(game, false), navalId = CoopCampaignContentProfile.Compute(game, true);
        File.AppendAllText(sourceFile, "\n");
        Check(CoopCampaignContentProfile.Compute(game, false) == baseId && CoopCampaignContentProfile.Compute(game, true) != navalId,
            "packed bytes covered by naval profile only");
        File.WriteAllText(sourceFile, Packed);

        var write = typeof(CoopNavalResourceAdapter).GetMethod("WriteNestedPrefabs", BindingFlags.NonPublic | BindingFlags.Static);
        int index = 0;
        foreach (string bad in new[] {
            Packed.Replace("name='shared_deck'", "name='../escape'"),
            Packed.Replace("<prefab_folders>", "<prefab_files>"),
            Packed.Replace("<prefab_file name='sail'>", "<prefab_file name='TEST_SHIP'>"),
            Packed.Replace("<prefab_file name='sail'>", "<prefab_file name='sail'><entity name='extra'/>"),
            Packed.Replace("<prefab_file name='test_ship'>", "<prefab_file name='other_root'>"),
            "<!DOCTYPE x [<!ENTITY x SYSTEM 'file:///forbidden'>]>" + Packed
        })
        {
            string sourceRoot = Path.Combine(root, "invalid-nested-" + ++index);
            Directory.CreateDirectory(Path.Combine(sourceRoot, "AssetPackages"));
            File.WriteAllText(Path.Combine(sourceRoot, "AssetPackages", "nested_prefabs_packed.xml"), bad);
            string staged = Path.Combine(root, "invalid-stage-" + index);
            try { write.Invoke(null, new object[] { staged, sourceRoot }); }
            catch (TargetInvocationException ex) when (ex.InnerException is IOException || ex.InnerException is XmlException) { continue; }
            throw new InvalidOperationException("Unsafe nested prefab input accepted: " + index);
        }
        string fileToPreserve = Path.Combine(nested, "test_ship", "sail.xml");
        File.AppendAllText(fileToPreserve, "\n");
        try { CoopNavalResourceAdapter.Prepare(game, Path.GetDirectoryName(Path.GetDirectoryName(adapter))); }
        catch (IOException)
        {
            Check(File.ReadAllText(fileToPreserve).EndsWith("\n", StringComparison.Ordinal), "modified private prefab preserved");
            // Restore only this fixture's exact previous content for following tests.
            File.WriteAllText(fileToPreserve, File.ReadAllText(fileToPreserve).TrimEnd('\n', '\r'));
            Console.WriteLine("PASS nested naval prefabs: native loose format, exact payloads, naval-only identity, invalid-input rejection and modified-file preservation.");
            return;
        }
        throw new InvalidOperationException("Modified nested prefab adapter was accepted.");
    }

    private static void CheckNativePathBudget()
    {
        const string installed = @"C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Dedicated Server";
        const string name = "naval_storyline_quest_4_player_medit_ship_nested";
        string relative = Path.Combine("NestedPrefabs", name, name + ".xml");
        int oldLength = Path.Combine(installed, "bin", "Win64_Shipping_Server", "..", "..", "Modules",
            CoopCampaignContentProfile.LegacyNavalAdapterId, relative).Length;
        Check(oldLength == 263, "actual failed native path reproduced without normalizing away dot segments");
        CoopNavalResourceAdapter.RequireNativeXmlPathBudget(installed, relative);
        string boundaryRoot = @"C:\native-path-";
        int rawLength = Path.Combine(boundaryRoot, "bin", "Win64_Shipping_Server", "..", "..", "Modules",
            CoopCampaignContentProfile.NavalAdapterId, relative).Length;
        boundaryRoot += new string('x', 259 - rawLength);
        CoopNavalResourceAdapter.RequireNativeXmlPathBudget(boundaryRoot, relative);
        try { CoopNavalResourceAdapter.RequireNativeXmlPathBudget(boundaryRoot + "x", relative); }
        catch (IOException) { return; }
        throw new InvalidOperationException("A 260-character raw native path was accepted.");
    }

    private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
}
