using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Xml;

namespace CoopSpectator.DedicatedHelper
{
    // Renderer-free input to the original deck length calculation. Dimensions
    // come from exact official mesh metadata, not a nominal 4/6/8m label.
    internal sealed partial class CoopNavalOarGeometry
    {
        private readonly Dictionary<string, float> _lengths = new Dictionary<string, float>(StringComparer.Ordinal);

        internal bool TryGetLength(string entityPath, out float length) => _lengths.TryGetValue(entityPath, out length);

        internal static CoopNavalOarGeometry Read(string gameRoot)
        {
            string packages = Path.Combine(gameRoot, "Modules", "NavalDLC", "AssetPackages");
            var meshes = new Dictionary<string, float>(StringComparer.Ordinal);
            foreach (var group in Records.GroupBy(record => record.Package))
            {
                var metadata = CoopNavalAssetPackages.ReadMetadata(Path.Combine(packages, group.Key), group.Select(r => r.Name).ToArray());
                foreach (var record in group)
                {
                    byte[] bytes = metadata[record.Name];
                    using (var sha = SHA256.Create())
                        if (bytes.Length != record.Length || BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "") != record.Hash)
                            throw new IOException("Unsupported authored oar metadata: " + record.Name);
                    float length = float.MinValue;
                    foreach (int offset in record.Offsets)
                        for (int axis = 0; axis < 3; axis++)
                            length = Math.Max(length, BitConverter.ToSingle(bytes, offset + 16 + axis * 4));
                    if (float.IsNaN(length) || float.IsInfinity(length) || length <= 0f || length > 20f)
                        throw new IOException("Invalid authored oar length.");
                    meshes.Add(record.Name, length);
                }
            }

            var result = new CoopNavalOarGeometry();
            var folders = new List<string>();
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null,
                ConformanceLevel = ConformanceLevel.Fragment, MaxCharactersInDocument = 128L * 1024 * 1024 };
            using (var reader = XmlReader.Create(Path.Combine(packages, CoopNavalAssetPackages.PackedPrefabsFile), settings))
                while (reader.Read())
                {
                    if (reader.Name == "prefab_folder")
                    {
                        if (reader.NodeType == XmlNodeType.Element && !reader.IsEmptyElement) folders.Add(reader.GetAttribute("name"));
                        else if (reader.NodeType == XmlNodeType.EndElement) folders.RemoveAt(folders.Count - 1);
                    }
                    if (reader.NodeType != XmlNodeType.Element || reader.Name != "prefab_file" || folders.Count == 0) continue;
                    var document = new XmlDocument { XmlResolver = null };
                    using (var subtree = reader.ReadSubtree()) document.Load(subtree);
                    if (document.SelectSingleNode("//script[@name='ShipOarDeck']") == null) continue;
                    foreach (XmlNode entity in document.SelectNodes("/prefab_file/entity"))
                        result.ReadEntity(entity, string.Join("/", folders), meshes);
                }
            if (result._lengths.Count == 0) throw new IOException("Missing authored oar prefab bindings.");
            return result;
        }

        private void ReadEntity(XmlNode entity, string parent, Dictionary<string, float> meshes)
        {
            string name = entity.Attributes?["name"]?.Value;
            if (string.IsNullOrEmpty(name) || name.Contains("/")) throw new IOException("Invalid oar entity path.");
            string path = parent + "/" + name;
            var components = entity.SelectNodes("components/meta_mesh_component").Cast<XmlNode>().ToArray();
            if (components.Any(component => meshes.ContainsKey(component.Attributes?["name"]?.Value ?? "")))
            {
                if (components.Any(component => !meshes.ContainsKey(component.Attributes?["name"]?.Value ?? "")))
                    throw new IOException("Mixed oar geometry binding: " + path);
                float length = components.Max(component => meshes[component.Attributes["name"].Value]);
                if (_lengths.ContainsKey(path)) throw new IOException("Ambiguous oar geometry binding: " + path);
                _lengths.Add(path, length);
            }
            foreach (XmlNode child in entity.SelectNodes("children/entity")) ReadEntity(child, path, meshes);
        }

        private sealed class Record
        {
            internal readonly string Package, Name, Hash;
            internal readonly int Length;
            internal readonly int[] Offsets;
            internal Record(string package, string name, int length, string hash, params int[] offsets)
            { Package = package; Name = name; Length = length; Hash = hash; Offsets = offsets; }
        }
    }
}
