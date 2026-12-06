using System;
using System.IO;
using System.Linq;
using System.Text;
using CoopSpectator.DedicatedHelper;

internal static class NavalAssetPackageTests
{
    // Independent small writer. Distinct opaque metadata, dependency records,
    // checksums and compressed bytes must survive without interpretation.
    internal static void Seed(string game)
    {
        string path = Path.Combine(game, "Modules", "NavalDLC", "AssetPackages", "fixture.tpac");
        File.WriteAllBytes(path, Image(true));
    }

    internal static void Run(string root)
    {
        string source = Path.Combine(root, "package-source"), output = Path.Combine(root, "package-output");
        Directory.CreateDirectory(source);
        string input = Path.Combine(source, "fixture.tpac"); byte[] original = Image(true);
        File.WriteAllBytes(input, original);
        CoopNavalAssetPackages.Build(source, output);
        string projected = Path.Combine(output, "fixture.tpac");
        Check(File.ReadAllBytes(projected).SequenceEqual(Image(false)), "Exact independent dedicated bytes differ.");
        CoopNavalAssetPackages.Verify(source, output);
        byte[] valid = File.ReadAllBytes(projected);
        byte[] changed = (byte[])valid.Clone(); changed[changed.Length - 1] ^= 1;
        File.WriteAllBytes(projected, changed);
        Reject(() => CoopNavalAssetPackages.Verify(source, output), "Changed payload accepted.");
        File.WriteAllBytes(projected, valid);
        File.WriteAllText(Path.Combine(output, "foreign.txt"), "preserve");
        Reject(() => CoopNavalAssetPackages.Verify(source, output), "Foreign output accepted.");
        File.Delete(Path.Combine(output, "foreign.txt"));
        byte[] unknown = (byte[])original.Clone(); unknown[36] ^= 1;
        File.WriteAllBytes(input, unknown);
        Reject(() => CoopNavalAssetPackages.Verify(source, output), "Unknown source asset type accepted.");
        File.WriteAllBytes(input, original.Take(40).ToArray());
        Reject(() => CoopNavalAssetPackages.Verify(source, output), "Truncated source accepted.");
        byte[] tooLarge = (byte[])original.Clone(); Array.Copy(BitConverter.GetBytes(uint.MaxValue),0,tooLarge,28,4);
        File.WriteAllBytes(input,tooLarge);
        Reject(() => CoopNavalAssetPackages.Verify(source, output), "Excessive index allocation accepted.");
        File.WriteAllBytes(input,original);
        CoopNavalAssetPackages.Verify(source,output);
        Check(File.ReadAllBytes(input).SequenceEqual(original), "Source bytes changed.");
        string packedSource = Path.Combine(source, CoopNavalAssetPackages.PackedPrefabsFile);
        string packedOutput = Path.Combine(root, "packed-package-output");
        Reject(() => CoopNavalAssetPackages.Build(source, packedOutput, true), "Missing packed source accepted.");
        Check(!Directory.Exists(packedOutput), "Missing source created partial staging.");
        byte[] packedBytes = new byte[] { 239, 187, 191 }.Concat(Encoding.UTF8.GetBytes(
            "<prefab_files>\r\n<prefab_file name='ship'><entity name='ship'/></prefab_file></prefab_files>\r\n<prefab_folders/>\r\n")).ToArray();
        File.WriteAllBytes(packedSource, packedBytes);
        CoopNavalAssetPackages.Build(source, packedOutput, true);
        string packedFile = Path.Combine(packedOutput, CoopNavalAssetPackages.PackedPrefabsFile);
        Check(File.ReadAllBytes(packedFile).SequenceEqual(packedBytes), "Packed XML BOM/newlines/authored bytes differ.");
        Check(File.ReadAllBytes(Path.Combine(packedOutput, "fixture.tpac")).SequenceEqual(valid), "Packed copy changed TPAC projection.");
        CoopNavalAssetPackages.Verify(source, packedOutput, true);
        Reject(() => CoopNavalAssetPackages.Verify(source, packedOutput), "TPAC-only validation adopted an extra packed file.");
        File.Delete(packedFile);
        Reject(() => CoopNavalAssetPackages.Verify(source, packedOutput, true), "Missing packed output accepted.");
        byte[] badPacked = (byte[])packedBytes.Clone(); badPacked[badPacked.Length - 1] ^= 1;
        File.WriteAllBytes(packedFile, badPacked);
        Reject(() => CoopNavalAssetPackages.Verify(source, packedOutput, true), "Same-size modified packed output accepted.");
        File.WriteAllBytes(packedFile, packedBytes);
        File.WriteAllBytes(packedSource, badPacked);
        Reject(() => CoopNavalAssetPackages.Verify(source, packedOutput, true), "Changed packed source accepted.");
        File.WriteAllBytes(packedSource, new byte[0]);
        Reject(() => CoopNavalAssetPackages.Verify(source, packedOutput, true), "Empty packed source accepted.");
        using (var large = new FileStream(packedSource, FileMode.Create, FileAccess.Write)) large.SetLength(128L * 1024 * 1024 + 1);
        Reject(() => CoopNavalAssetPackages.Verify(source, packedOutput, true), "Oversized packed source accepted.");
        File.WriteAllBytes(packedSource, packedBytes);
        CoopNavalAssetPackages.Verify(source, packedOutput, true);
        Check(File.ReadAllBytes(packedSource).SequenceEqual(packedBytes), "Packed source was modified.");
        Console.WriteLine("PASS dedicated TPAC: independent exact bytes, opaque payload/dependency preservation, source type/truncation/bounds and output corruption/inventory guards.");
        Console.WriteLine("PASS packed prefab copy: exact BOM/newlines/source bytes, unchanged TPAC, missing/modified/empty/oversized source/output and strict opt-in inventory.");
    }

    private static byte[] Image(bool client)
    {
        byte[] payload = { 0xF1, 0x3A, 0x5C, 0x77, 0xA2 };
        Guid physics = new Guid("e8528e0e-64b6-4e61-bae0-7569c0452aea");
        Guid identity = new Guid("11111111-2222-3333-4444-555555555555");
        byte[] Entry(Guid type, string name, long offset, bool segment)
        {
            using (var buffer = new MemoryStream()) using (var writer = new BinaryWriter(buffer, Encoding.UTF8))
            {
                writer.Write(type.ToByteArray());writer.Write((segment ? identity : Guid.Empty).ToByteArray());
                writer.Write(7U);byte[] encoded=Encoding.UTF8.GetBytes(name);writer.Write(encoded.Length);writer.Write(encoded);
                writer.Write(3UL);writer.Write(new byte[]{31,22,13});writer.Write(0xAABBCCDD11223344UL);
                writer.Write(segment ? 1 : 0);
                if (segment)
                {
                    writer.Write(offset);writer.Write(23UL);writer.Write((ulong)payload.Length);
                    writer.Write(identity.ToByteArray());writer.Write(Guid.Empty.ToByteArray());
                    writer.Write(0x1234567890ABCDEFUL);writer.Write(3U);writer.Write((byte)1);
                }
                writer.Write(1);writer.Write(Enumerable.Range(0,48).Select(i=>(byte)i).ToArray());
                return buffer.ToArray();
            }
        }
        byte[] material=client ? Entry(new Guid("1db01393-6902-4f19-83ba-b37a39830717"),"render-only",0,false) : new byte[0];
        byte[] record=Entry(physics,"real-shape",0,true);
        record=Entry(physics,"real-shape",36+material.Length+record.Length,true);
        using (var stream = new MemoryStream()) using (var writer = new BinaryWriter(stream))
        {
            writer.Write(0x43415054U);writer.Write(2U);writer.Write(Guid.Empty.ToByteArray());writer.Write(client ? 2U : 1U);
            writer.Write((uint)(material.Length+record.Length));writer.Write(0U);
            writer.Write(material);writer.Write(record);writer.Write(payload);return stream.ToArray();
        }
    }
    private static void Check(bool condition,string text) { if(!condition)throw new InvalidOperationException(text); }
    private static void Reject(Action action,string text) { try{action();}catch(IOException){return;}throw new InvalidOperationException(text); }
}
