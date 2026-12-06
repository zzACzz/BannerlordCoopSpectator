using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Xml;

namespace CoopSpectator.DedicatedHelper
{
    // Exact supported shipping records. Offsets were independently deserialized
    // through every submesh and the complete metadata tail before admission.
    internal sealed class CoopNavalAuthoredGeometry
    {
        internal sealed class Bounds
        {
            private readonly float[] values;
            internal Bounds(float[] source) { values = (float[])source.Clone(); }
            internal float this[int index] => values[index];
        }
        internal Bounds Square { get; private set; }
        internal Bounds Lateen { get; private set; }
        internal Bounds Boarding { get; private set; }

        internal static CoopNavalAuthoredGeometry Read(string gameRoot)
        {
            string packages = Path.Combine(Path.GetFullPath(gameRoot), "Modules", "NavalDLC", "AssetPackages");
            if (!Directory.Exists(packages) || WindowsDirectoryJunction.IsReparsePoint(packages))
                throw new IOException("Authored geometry requires the ordinary official package directory.");
            return new CoopNavalAuthoredGeometry {
                Square = ReadRecord(packages, "meshes_shared_2.tpac", "square_sail_a", 458,
                    "EFD5BA17E2873632DCCC21467698B6183B31A3E2613A923D6A96B7D0AC82C5E4", new[] { 300 }),
                Lateen = ReadRecord(packages, "meshes_shared_3.tpac", "lateen_sail_a", 460,
                    "24EA5D3CC197C652097FCCB3344943BD8DD32254302BAE8EDFC7AF0C62EC8BA1", new[] { 302 }),
                Boarding = ReadRecord(packages, "meshes_shared_3.tpac", "boarding_bridge_segment_a", 2060,
                    "B045C68660B5E9A667F18FC6B17D010CB095CDC1142F6231EE9AB48D0CB64BC8",
                    new[] { 249, 581, 913, 1245, 1572, 1899 })
            };
        }

        internal static void VerifyPrefabBindings(string gameRoot)
        {
            var expected = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string size in new[] { "small", "medium", "large" })
            {
                expected.Add("sail_square_" + size + "_nested", "square_sail_a");
                expected.Add("lateen_sail_" + size + "_nested", "lateen_sail_a");
            }
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null,
                ConformanceLevel = ConformanceLevel.Fragment, MaxCharactersInDocument = 128L * 1024 * 1024 };
            using (var reader = XmlReader.Create(Path.Combine(gameRoot,
                "Modules", "NavalDLC", "AssetPackages", "nested_prefabs_packed.xml"), settings))
                while (reader.Read())
                {
                    if (reader.NodeType != XmlNodeType.Element || reader.Name != "prefab_file") continue;
                    string name = reader.GetAttribute("name");
                    if (!expected.TryGetValue(name ?? string.Empty, out string mesh)) continue;
                    if (!seen.Add(name)) throw new IOException("Duplicate authored sail prefab.");
                    var document = new XmlDocument { XmlResolver = null };
                    using (var subtree = reader.ReadSubtree()) document.Load(subtree);
                    var entities = document.SelectNodes("//entity[tags/tags/tag[@name='sail_mesh_entity']]");
                    if (entities.Count != 1) throw new IOException("Ambiguous authored sail entity.");
                    XmlNode entity = entities[0], skeleton = entity.SelectSingleNode("skeleton");
                    var components = skeleton?.SelectNodes("components/meta_mesh_component");
                    if (entity.Attributes?["name"]?.Value != "sail_mesh" || skeleton?.Attributes?["name"]?.Value != mesh + "_skeleton" ||
                        components == null || components.Count != 1 || components[0].Attributes?["name"]?.Value != mesh ||
                        components[0].SelectNodes(".//transform").Count != 0 ||
                        components[0].SelectNodes("*[not(self::prefab_link or self::children)]").Count != 0 ||
                        components[0].SelectNodes("children/*[not(self::mesh)] | children/mesh/*[not(self::misc)] | children/mesh/misc/*[not(self::vector_argument_x or self::material or self::factor_color or self::factor_color2)]").Count != 0 ||
                        components[0].SelectNodes("children/mesh").Cast<XmlNode>().Any(child => child.Attributes?["name"]?.Value != mesh))
                        throw new IOException("Unsupported authored sail skeleton/mesh binding: " + name);
                }
            if (seen.Count != expected.Count) throw new IOException("Missing authored sail prefab bindings.");
        }

        private static Bounds ReadRecord(string directory, string package, string name, int length,
            string expectedHash, int[] offsets)
        {
            byte[] metadata = CoopNavalAssetPackages.ReadMetadata(Path.Combine(directory, package), name)[name];
            using (var sha = SHA256.Create())
                if (metadata.Length != length || BitConverter.ToString(sha.ComputeHash(metadata)).Replace("-", "") != expectedHash)
                    throw new IOException("Unsupported authored geometry metadata: " + name);
            float[] combined = null;
            foreach (int offset in offsets)
            {
                if (offset < 0 || offset + 52 > metadata.Length) throw new IOException("Invalid authored bounds offset.");
                var box = new float[13];
                Buffer.BlockCopy(metadata, offset, box, 0, 52);
                if (box.Any(v => float.IsNaN(v) || float.IsInfinity(v)) || box[3] != 1f || box[7] != 1f || box[11] != 1f ||
                    box[4] <= box[0] || box[5] < box[1] || box[6] < box[2] || box[12] < 0f)
                    throw new IOException("Invalid authored geometry bounds: " + name);
                if (combined == null) combined = box;
                else for (int axis = 0; axis < 3; axis++)
                {
                    combined[axis] = Math.Min(combined[axis], box[axis]);
                    combined[axis + 4] = Math.Max(combined[axis + 4], box[axis + 4]);
                }
            }
            if (combined == null) throw new IOException("Empty authored geometry.");
            if (offsets.Length > 1)
            {
                // Only min/max are consumed by the boarding caller. Complete the
                // union using the stock bounding-box center/radius convention.
                for (int axis = 0; axis < 3; axis++) combined[axis + 8] = (combined[axis] + combined[axis + 4]) * 0.5f;
                float x = combined[4] - combined[8], y = combined[5] - combined[9], z = combined[6] - combined[10];
                combined[12] = (float)Math.Sqrt(x * x + y * y + z * z);
            }
            return new Bounds(combined);
        }
    }
}
