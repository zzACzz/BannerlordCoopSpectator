using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace CoopSpectator.DedicatedHelper
{
    // File-only projection. Reproduces all 69 comparable stock dedicated TPACs
    // byte-for-byte. Retained records and compressed payloads are never decoded.
    internal static class CoopNavalAssetPackages
    {
        internal const string Format = "naval-dedicated-packages-v3";
        internal const string PackedPrefabsFile = "nested_prefabs_packed.xml";
        private const int MaximumIndex = 64 * 1024 * 1024;
        private static readonly HashSet<Guid> Retained = Ids(
            "e8528e0e-64b6-4e61-bae0-7569c0452aea", // PhysicsShape
            "bafab007-7e3f-453f-bac6-e7640043112b", // SkeletalAnimation
            "506509c8-e563-4ca4-b166-a53b92e913a7", // AnimationClip
            "c635a3d5-eabb-45dd-883e-aa57e4196113", // Skeleton
            "6de14d67-dd9a-45be-9463-0281c3d8dd51", // Particle
            "cc373411-785f-4ef0-95a2-d5cf54b24536"); // VectorField
        private static readonly HashSet<Guid> Removed = Ids(
            "3eba3679-debd-4c7a-8634-f121f6325e33", // Geometry import information
            "1db01393-6902-4f19-83ba-b37a39830717", // Material
            "a08f8b97-197c-4bea-b95b-53846cae834e", // Metamesh
            "cab5ba7b-818e-4432-8e37-03e291d9b8c0", // MorphAnimation
            "b46528df-0344-4ff9-80f2-e30cd6c4fcc3", // Shader
            "c974cbcb-5f1c-49f6-9a32-2b5b6c92c2e8", // Texture
            "b938ca7b-e08e-497c-b30c-07314931809a"); // GPU particles: all 18 absent in stock server particles.tpac.

        internal static void Build(string source, string target, bool includePackedPrefabs = false)
        {
            if (WindowsDirectoryJunction.Exists(target)) throw new IOException("Package staging already exists.");
            string[] files = Inputs(source);
            string packed = includePackedPrefabs ? PackedSource(source) : null;
            Directory.CreateDirectory(target);
            foreach (string file in files)
            {
                using (var output = new FileStream(Path.Combine(target, Path.GetFileName(file)),
                    FileMode.CreateNew, FileAccess.Write, FileShare.None)) Write(file, output);
            }
            if (packed != null)
                using (var input = File.Open(packed, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var output = File.Open(Path.Combine(target, PackedPrefabsFile),
                    FileMode.CreateNew, FileAccess.Write, FileShare.None)) input.CopyTo(output);
        }

        internal static void Verify(string source, string target, bool includePackedPrefabs = false)
        {
            if (!Directory.Exists(target) || WindowsDirectoryJunction.IsReparsePoint(target) ||
                Directory.GetDirectories(target).Length != 0)
                throw new IOException("Dedicated packages must be an ordinary owned directory.");
            string[] inputs = Inputs(source), actual = Directory.GetFiles(target);
            string packed = includePackedPrefabs ? PackedSource(source) : null;
            var expectedNames = inputs.Select(Path.GetFileName).Concat(packed == null ?
                new string[0] : new[] { PackedPrefabsFile });
            if (!new HashSet<string>(expectedNames, StringComparer.OrdinalIgnoreCase)
                .SetEquals(actual.Select(Path.GetFileName))) throw new IOException("Unexpected dedicated package inventory.");
            foreach (string input in inputs)
            {
                string file = Path.Combine(target, Path.GetFileName(input));
                if (WindowsDirectoryJunction.IsReparsePoint(file)) throw new IOException("Dedicated package is a link.");
                using (var expectedHash = SHA256.Create())
                using (var sink = new CryptoStream(Stream.Null, expectedHash, CryptoStreamMode.Write))
                {
                    Write(input, sink); sink.FlushFinalBlock();
                    using (var actualHash = SHA256.Create()) using (var stream = File.OpenRead(file))
                        if (!expectedHash.Hash.SequenceEqual(actualHash.ComputeHash(stream)))
                            throw new IOException("Dedicated package differs from its exact source projection: " + file);
                }
            }
            if (packed != null)
            {
                string file = Path.Combine(target, PackedPrefabsFile);
                if (WindowsDirectoryJunction.IsReparsePoint(file) || new FileInfo(file).Length != new FileInfo(packed).Length)
                    throw new IOException("Dedicated packed prefab storage differs from its source.");
                using (var expectedHash = SHA256.Create()) using (var actualHash = SHA256.Create())
                using (var input = File.Open(packed, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var output = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.Read))
                    if (!expectedHash.ComputeHash(input).SequenceEqual(actualHash.ComputeHash(output)))
                        throw new IOException("Dedicated packed prefabs differ from their exact source.");
            }
        }

        private static string PackedSource(string source)
        {
            string file = Path.Combine(source, PackedPrefabsFile);
            if (!File.Exists(file) || WindowsDirectoryJunction.IsReparsePoint(file) ||
                new FileInfo(file).Length == 0 || new FileInfo(file).Length > 128L * 1024 * 1024)
                throw new IOException("Packed prefab source must be an ordinary bounded file.");
            return file;
        }

        private static string[] Inputs(string source)
        {
            if (!Directory.Exists(source) || WindowsDirectoryJunction.IsReparsePoint(source))
                throw new IOException("Package source must be an ordinary official directory.");
            string[] files = Directory.GetFiles(source, "*.tpac").OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToArray();
            if (files.Length == 0 || files.Length > 256 || files.Sum(p => new FileInfo(p).Length) > 64L * 1024 * 1024 * 1024 ||
                files.Any(WindowsDirectoryJunction.IsReparsePoint)) throw new IOException("Unsupported package source inventory.");
            return files;
        }

        private sealed class Segment
        {
            internal long Offset, Length;
            internal int Descriptor;
        }
        private sealed class Item
        {
            internal byte[] Index;
            internal List<Segment> Segments;
        }

        internal static Dictionary<string, byte[]> ReadMetadata(string source, params string[] names)
        {
            if (WindowsDirectoryJunction.IsReparsePoint(source)) throw new IOException("Geometry package is a link.");
            var wanted = new HashSet<string>(names, StringComparer.Ordinal);
            if (wanted.Count != names.Length || wanted.Count == 0 || wanted.Count > 16)
                throw new IOException("Unsupported geometry metadata request.");
            var result = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            Write(source, Stream.Null, wanted, (name, bytes) => {
                if (result.ContainsKey(name)) throw new IOException("Duplicate geometry metadata identity.");
                result.Add(name, bytes);
            });
            if (result.Count != wanted.Count) throw new IOException("Missing authored geometry metadata.");
            return result; // Published only after the complete directory/payload validation.
        }

        private static void Write(string source, Stream output, HashSet<string> metadataNames = null,
            Action<string, byte[]> observeMetadata = null)
        {
            using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var initial = new BinaryReader(input, Encoding.UTF8, true))
            {
                byte[] header = Exact(initial, 36);
                if (BitConverter.ToUInt32(header, 0) != 0x43415054 || BitConverter.ToUInt32(header, 4) != 2 ||
                    BitConverter.ToUInt32(header, 32) != 0) throw new IOException("Unsupported TPAC header.");
                uint count = BitConverter.ToUInt32(header, 24), length = BitConverter.ToUInt32(header, 28);
                if (count > 100000 || length > MaximumIndex || 36L + length > input.Length)
                    throw new IOException("TPAC directory exceeds its bound.");
                byte[] directory = Exact(initial, checked((int)length));
                var items = new List<Item>(); var identities = new HashSet<Guid>();
                var intervals = new List<Segment>();
                using (var data = new MemoryStream(directory, false))
                using (var reader = new BinaryReader(data, new UTF8Encoding(false, true)))
                {
                    for (int i = 0; i < count; i++)
                    {
                        int start = checked((int)data.Position);
                        Guid type = new Guid(Exact(reader, 16)), identity = new Guid(Exact(reader, 16));
                        if (!Retained.Contains(type) && !Removed.Contains(type))
                            throw new IOException("Unknown TPAC asset type " + type + " in " + source);
                        if (!identities.Add(identity)) throw new IOException("Duplicate TPAC asset " + identity + " in " + source);
                        reader.ReadUInt32(); // Preserve asset version unchanged.
                        uint name = reader.ReadUInt32();
                        if (name == 0 || name > 65536) throw new IOException("Invalid TPAC asset name.");
                        string assetName = new UTF8Encoding(false, true).GetString(Exact(reader, checked((int)name)));
                        ulong metadata = reader.ReadUInt64();
                        int metadataStart = checked((int)data.Position);
                        Skip(data, metadata); reader.ReadUInt64(); // Metadata/checksum unchanged.
                        if (metadataNames != null && metadataNames.Contains(assetName))
                        {
                            if (type != new Guid("a08f8b97-197c-4bea-b95b-53846cae834e"))
                                throw new IOException("Authored geometry identity has the wrong asset type.");
                            byte[] bytes = new byte[checked((int)metadata)];
                            Buffer.BlockCopy(directory, metadataStart, bytes, 0, bytes.Length);
                            observeMetadata(assetName, bytes);
                        }
                        uint segments = reader.ReadUInt32();
                        if (segments > 65536 || intervals.Count + (long)segments > 1000000)
                            throw new IOException("Excessive TPAC segments.");
                        var retainedSegments = new List<Segment>();
                        for (int j = 0; j < segments; j++)
                        {
                            int descriptor = checked((int)data.Position) - start;
                            ulong offset = reader.ReadUInt64(), actual = reader.ReadUInt64(), stored = reader.ReadUInt64();
                            if (offset < 36UL + length || offset > (ulong)input.Length ||
                                stored > (ulong)input.Length - offset || actual > 4UL * 1024 * 1024 * 1024)
                                throw new IOException("Out-of-range TPAC segment.");
                            Skip(data, 44); // Owner/type GUIDs and unchanged reserved values.
                            if (reader.ReadByte() > 1) throw new IOException("Unsupported TPAC compression.");
                            var segment = new Segment { Offset = checked((long)offset), Length = checked((long)stored), Descriptor = descriptor };
                            intervals.Add(segment); retainedSegments.Add(segment);
                        }
                        uint dependencies = reader.ReadUInt32();
                        if (dependencies > 100000) throw new IOException("Excessive TPAC dependencies.");
                        Skip(data, dependencies * 48UL);
                        if (Retained.Contains(type))
                        {
                            byte[] entry = new byte[checked((int)data.Position) - start];
                            Buffer.BlockCopy(directory, start, entry, 0, entry.Length);
                            items.Add(new Item { Index = entry, Segments = retainedSegments });
                        }
                    }
                    if (data.Position != data.Length) throw new IOException("Unexpected TPAC directory tail.");
                }
                long end = 36L + length;
                foreach (Segment segment in intervals.OrderBy(s => s.Offset))
                {
                    if (segment.Offset < end && segment.Length != 0) throw new IOException("Overlapping TPAC segments.");
                    end = Math.Max(end, checked(segment.Offset + segment.Length));
                }
                long indexLength = items.Sum(i => (long)i.Index.Length), next = 36 + indexLength;
                Buffer.BlockCopy(BitConverter.GetBytes(items.Count), 0, header, 24, 4);
                Buffer.BlockCopy(BitConverter.GetBytes(checked((uint)indexLength)), 0, header, 28, 4);
                output.Write(header, 0, header.Length);
                foreach (Item item in items)
                {
                    foreach (Segment segment in item.Segments)
                    {
                        Buffer.BlockCopy(BitConverter.GetBytes(next), 0, item.Index, segment.Descriptor, 8);
                        next = checked(next + segment.Length);
                    }
                    output.Write(item.Index, 0, item.Index.Length);
                }
                byte[] buffer = new byte[1024 * 1024];
                foreach (Segment segment in items.SelectMany(i => i.Segments))
                {
                    input.Position = segment.Offset; long remaining = segment.Length;
                    while (remaining > 0)
                    {
                        int read = input.Read(buffer, 0, (int)Math.Min(remaining, buffer.Length));
                        if (read == 0) throw new EndOfStreamException("Truncated TPAC payload.");
                        output.Write(buffer, 0, read); remaining -= read;
                    }
                }
            }
        }

        private static byte[] Exact(BinaryReader reader, int length)
        {
            byte[] bytes = reader.ReadBytes(length);
            if (bytes.Length != length) throw new EndOfStreamException("Truncated TPAC directory.");
            return bytes;
        }
        private static void Skip(Stream stream, ulong length)
        {
            if (length > (ulong)(stream.Length - stream.Position)) throw new IOException("Truncated TPAC record.");
            stream.Position += checked((long)length);
        }
        private static HashSet<Guid> Ids(params string[] values) => new HashSet<Guid>(values.Select(Guid.Parse));
    }
}
