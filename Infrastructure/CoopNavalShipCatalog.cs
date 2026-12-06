using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;

namespace CoopSpectator.Infrastructure
{
    internal static class CoopNavalShipCatalog
    {
        internal static CoopNavalShipOrigin CreateShipOrigin(MBObjectManager manager, CoopOpenSeaShip ship)
        {
            var hull = manager.GetObject<ShipHull>(ship.HullId);
            var missionShip = manager.GetObject<MissionShipObject>(ship.MissionShipObjectId);
            if (hull?.MissionShipObjectId != ship.MissionShipObjectId ||
                missionShip == null || string.IsNullOrWhiteSpace(missionShip.Prefab) ||
                !CoopOpenSeaOpening.IsFinite(missionShip.Mass) || missionShip.Mass <= 0f)
                throw new InvalidDataException("The captured hull does not resolve to its native ship prefab: " + ship.HullId + ".");

            var upgrades = new Dictionary<string, ShipUpgradePiece>(StringComparer.Ordinal);
            foreach (var upgrade in ship.Upgrades)
            {
                var piece = manager.GetObject<ShipUpgradePiece>(upgrade.PieceId);
                if (hull.AvailableSlots == null || !hull.AvailableSlots.TryGetValue(upgrade.Slot, out ShipSlot slot) ||
                    piece == null || slot?.MatchingPieces.Contains(piece) != true)
                    throw new InvalidDataException("An equipped ship upgrade is missing from the native catalog: " + upgrade.PieceId + ".");
                upgrades.Add(upgrade.Slot, piece);
            }
            if (!string.IsNullOrEmpty(missionShip.ShipPhysicsReferenceId))
            {
                var physics = manager.GetObject<ShipPhysicsReference>(missionShip.ShipPhysicsReferenceId);
                if (physics == null)
                    throw new InvalidDataException("The ship's declared physics reference is missing: " + missionShip.ShipPhysicsReferenceId + ".");
                missionShip.SetPhysicsReference(physics);
            }
            return new CoopNavalShipOrigin(ship, hull, upgrades);
        }

        internal static void Load(MBObjectManager manager, string root)
        {
            // Validate every required source before changing the game-owned registry.
            var documents = ReadOfficialCatalogs(root);
            RegisterTypes(manager);
            LoadCatalogs(manager, documents);
        }

        private static List<XmlDocument> ReadOfficialCatalogs(string root)
        {
            var descriptor = CoopCampaignContentProfile.ReadDescriptor(root, "NavalDLC");
            string schemas = Path.GetFullPath(Path.Combine(root, "..", "..", "XmlSchemas"));
            var documents = new List<XmlDocument>();
            foreach (string kind in new[] { "SiegeEngines", "ShipUpgradePieces", "ShipSlots", "ShipHulls", "ShipPhysicsReferences", "MissionShips" })
            {
                var entry = descriptor.SelectNodes("/Module/Xmls/XmlNode/XmlName").Cast<XmlNode>()
                    .SingleOrDefault(node => node.Attributes?["id"]?.Value == kind);
                string relative = entry?.Attributes?["path"]?.Value;
                if (string.IsNullOrEmpty(relative))
                    throw new InvalidDataException("Missing official naval catalog: " + kind + ".");
                string[] files = CoopCampaignContentProfile.ResolveDataFiles(root, relative);
                if (files.Length != 1 || !string.Equals(Path.GetExtension(files[0]), ".xml", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Unexpected official naval catalog layout: " + kind + ".");
                XmlDocument document = CoopCampaignContentProfile.ReadXml(files[0]);
                string rootName = kind == "SiegeEngines" ? "SiegeEngineTypes" : kind;
                if (document.DocumentElement?.Name != rootName)
                    throw new InvalidDataException("Unexpected official naval catalog root: " + kind + ".");

                // The game's XML loader fills schema defaults before deserializing objects.
                document.Schemas.XmlResolver = null;
                using (var schema = XmlReader.Create(Path.Combine(schemas, kind + ".xsd"),
                    new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                    document.Schemas.Add(null, schema);
                document.Validate(null);
                documents.Add(document);
            }
            return documents;
        }

        private static void LoadCatalogs(MBObjectManager manager, List<XmlDocument> documents)
        {
            // Native ship deserializers read decimal XML attributes using the current culture.
            CultureInfo previous = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
                var engines = documents[0];
                var engineRows = engines.DocumentElement.SelectNodes("SiegeEngineType").Cast<XmlElement>().ToArray();
                var engineIds = engineRows.Select(row => row.GetAttribute("id")).ToArray();
                foreach (var row in engineRows)
                {
                    // The stock host may already have loaded the official naval types.
                    if (manager.GetObject<SiegeEngineType>(row.GetAttribute("id"))?.IsReady == true)
                        engines.DocumentElement.RemoveChild(row);
                }
                foreach (XmlDocument document in documents)
                    manager.LoadXml(document);
                if (engineIds.Any(id => manager.GetObject<SiegeEngineType>(id)?.IsReady != true))
                    throw new InvalidDataException("An official naval siege engine is missing from the native catalog.");
                foreach (XmlElement row in documents[1].DocumentElement.SelectNodes("ShipUpgradePiece[@siege_engine]"))
                {
                    string id = row.GetAttribute("id");
                    string reference = row.GetAttribute("siege_engine");
                    var engine = manager.GetObject<ShipUpgradePiece>(id)?.SiegeEngine;
                    if (engine?.IsReady != true || reference != "SiegeEngineType." + engine.StringId)
                        throw new InvalidDataException("A naval ship upgrade did not bind its official siege engine: " + id + ".");
                }
            }
            finally
            {
                CultureInfo.CurrentCulture = previous;
            }
        }

        private static void RegisterTypes(MBObjectManager manager)
        {
            var registrations = new[]
            {
                (Id: 57u, Type: typeof(MissionShipObject)),
                (Id: 58u, Type: typeof(ShipHull)),
                (Id: 59u, Type: typeof(ShipSlot)),
                (Id: 60u, Type: typeof(ShipUpgradePiece)),
                (Id: 64u, Type: typeof(ShipPhysicsReference))
            };
            string[] registered = manager.GetObjectTypeIds().Split('\n');
            if (manager.NumRegisteredTypes + registrations.Length > manager.MaxRegisteredTypes ||
                registrations.Any(type => registered.Any(line =>
                    line.StartsWith(type.Id + " - ", StringComparison.Ordinal) ||
                    line.Contains("[" + type.Type.FullName + "]"))))
                throw new InvalidOperationException("A naval object type or its native numeric identifier already has an owner.");

            manager.RegisterType<MissionShipObject>("MissionShip", "MissionShips", 57u);
            manager.RegisterType<ShipHull>("ShipHull", "ShipHulls", 58u);
            manager.RegisterType<ShipSlot>("ShipSlot", "ShipSlots", 59u);
            manager.RegisterType<ShipUpgradePiece>("ShipUpgradePiece", "ShipUpgradePieces", 60u);
            manager.RegisterType<ShipPhysicsReference>("ShipPhysicsReference", "ShipPhysicsReferences", 64u);
        }
    }
}
