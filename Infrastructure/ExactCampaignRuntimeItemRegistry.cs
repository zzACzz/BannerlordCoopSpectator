using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Xml;
using CoopSpectator.Network.Messages;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ObjectSystem;

namespace CoopSpectator.Infrastructure
{
    public static class ExactCampaignRuntimeItemRegistry
    {
        private sealed class ExactItemDefinition
        {
            public string ItemId { get; set; }
            public string NodeName { get; set; }
            public string XmlPath { get; set; }
            public string ModuleId { get; set; }
        }

        private sealed class CraftedItemDependencySet
        {
            public string TemplateId { get; set; }
            public string ModifierGroupId { get; set; }
            public List<string> PieceIds { get; } = new List<string>();
        }

        private static readonly object Sync = new object();
        private static readonly string[] SourceModuleIds =
        {
            "SandBoxCore",
            "SandBox",
            "Native",
            "StoryMode",
            "CoopSpectator"
        };

        private static readonly (string ModuleId, string RelativeModuleDataPath)[] SupplementalItemXmlSources =
        {
            ("CoopSpectator", "coopspectator_items.xml")
        };

        private static readonly Dictionary<string, ExactItemDefinition> DefinitionsById =
            new Dictionary<string, ExactItemDefinition>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, XmlDocument> XmlDocumentsByPath =
            new Dictionary<string, XmlDocument>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Dictionary<string, List<string>>> WeaponDescriptionAvailablePieceIdsByDescriptionId =
            new Dictionary<string, Dictionary<string, List<string>>>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> LoadedExactItemIds =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string> MirrorItemIdsByOriginalId =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string> OriginalItemIdsByMirrorId =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> LoadedMirrorItemIds =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string> CraftedMirrorItemIdsByKey =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> LoadedCraftedMirrorItemIds =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> RejectedCraftedMirrorKeys =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private static bool _indexBuilt;
        private static string _indexSummary = "not-built";
        private static bool _craftingSupportLoaded;
        private static bool _craftingSupportReady;
        private static bool _detachedPortraitPreparationFaulted;
        private static string _craftingSupportSummary = "not-loaded";
        private const string MirrorItemIdPrefix = "cs_mirror_";
        private const string CraftedMirrorItemIdPrefix = "cs_crafted_";
        private const int Bannerlord148CampaignCraftingPieceCount = 805;
        private const int Bannerlord148MultiplayerCraftingPieceCount = 435;
        private const int Bannerlord148CraftingTemplateCount = 12;
        private const int Bannerlord148WeaponDescriptionCount = 22;

        public static void EnsureLoadedFromState(BattleRuntimeState runtimeState, string source)
        {
            if (!ExperimentalFeatures.EnableExactCampaignRuntimeItemRegistry || runtimeState == null)
                return;

            if (ShouldSkipStandaloneCampaignMaterialization())
                return;

            ExactCampaignObjectCatalogBootstrap.EnsureLoaded("exact-runtime-item-registry:" + (source ?? "unknown"));

            MBObjectManager objectManager = Game.Current?.ObjectManager ?? MBObjectManager.Instance;
            if (objectManager == null)
                return;

            lock (Sync)
            {
                EnsureIndexBuilt();

                List<string> requestedItemIds = CollectBattleEquipmentItemIds(runtimeState)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(itemId => itemId, StringComparer.Ordinal)
                    .ToList();
                List<string> supportItemIds = CollectSupportExactItemIds();
                List<string> requestedAndSupportItemIds = requestedItemIds
                    .Concat(supportItemIds)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(itemId => itemId, StringComparer.Ordinal)
                    .ToList();
                if (requestedAndSupportItemIds.Count == 0)
                    return;

                int itemCountBefore = TryGetItemCount(objectManager);
                List<string> missingBefore = requestedAndSupportItemIds
                    .Where(itemId => TryResolveItem(objectManager, itemId) == null)
                    .ToList();

                var loadedThisPass = new List<string>();
                var unresolvedThisPass = new List<string>();
                foreach (string itemId in missingBefore)
                {
                    if (!DefinitionsById.TryGetValue(itemId, out ExactItemDefinition definition))
                    {
                        unresolvedThisPass.Add(itemId + "=definition-missing");
                        continue;
                    }

                    if (TryRegisterExactItem(objectManager, definition, out string successSummary, out string failureSummary))
                    {
                        if (!string.IsNullOrWhiteSpace(successSummary))
                            loadedThisPass.Add(successSummary);
                    }
                    else if (!string.IsNullOrWhiteSpace(failureSummary))
                    {
                        unresolvedThisPass.Add(failureSummary);
                    }
                }

                int itemCountAfter = TryGetItemCount(objectManager);
                List<string> missingAfter = requestedAndSupportItemIds
                    .Where(itemId => TryResolveItem(objectManager, itemId) == null)
                    .ToList();

                ModLogger.Info(
                    "ExactCampaignRuntimeItemRegistry: ensured exact campaign item availability for battle snapshot equipment. " +
                    "Source=" + (source ?? "unknown") +
                    " Requested=" + requestedItemIds.Count +
                    " SupportRequested=" + supportItemIds.Count +
                    " MissingBefore=" + missingBefore.Count +
                    " LoadedThisPass=" + loadedThisPass.Count +
                    " MissingAfter=" + missingAfter.Count +
                    " ItemCountBefore=" + itemCountBefore +
                    " ItemCountAfter=" + itemCountAfter +
                    " IndexSummary={" + _indexSummary + "}");

                if (loadedThisPass.Count > 0)
                {
                    ModLogger.Info(
                        "ExactCampaignRuntimeItemRegistry: loaded exact battle equipment item ids = [" +
                        string.Join(", ", loadedThisPass) +
                        "].");
                }

                if (unresolvedThisPass.Count > 0 || missingAfter.Count > 0)
                {
                    var unresolvedSummary = new List<string>(unresolvedThisPass);
                    foreach (string unresolvedItemId in missingAfter)
                    {
                        if (!unresolvedSummary.Any(entry => entry.StartsWith(unresolvedItemId + "=", StringComparison.OrdinalIgnoreCase)))
                            unresolvedSummary.Add(unresolvedItemId + "=still-unresolved-after-load");
                    }

                    ModLogger.Info(
                        "ExactCampaignRuntimeItemRegistry: unresolved exact battle equipment item ids = [" +
                        string.Join(", ", unresolvedSummary.OrderBy(entry => entry, StringComparer.Ordinal)) +
                        "].");
                }

                if (runtimeState.Snapshot?.CraftedWeapons != null &&
                    runtimeState.Snapshot.CraftedWeapons.Count > 0)
                {
                    EnsureCraftedMirrorItemsLoadedFromSnapshotLocked(objectManager, runtimeState.Snapshot, source);
                }

                if (CoopTestBattleOptions.IsCampaignMirrorSnapshot(runtimeState.Snapshot))
                    EnsureMirrorItemsLoadedFromStateLocked(objectManager, runtimeState, source);
            }
        }

        public static void Reset(string reason)
        {
            lock (Sync)
            {
                ModLogger.Info(
                    "ExactCampaignRuntimeItemRegistry: preserving loaded exact items across snapshot clear. " +
                    "Reason=" + (reason ?? "unknown") +
                    " LoadedExactItems=" + LoadedExactItemIds.Count);
            }
        }

        internal static bool TryGetNetworkIdentityDigest(BattleSnapshotMessage snapshot, out string digest, out string reason)
        {
            digest = string.Empty;
            reason = "crafted-weapon-definitions-unavailable";
            if (snapshot?.CraftedWeapons == null || snapshot.CraftedWeapons.Count == 0)
                return false;

            reason = "item-registry-unavailable";
            MBObjectManager objectManager = Game.Current?.ObjectManager;
            if (objectManager == null)
                return false;

            lock (Sync)
            {
                foreach (CraftedWeaponSnapshotMessage weapon in snapshot.CraftedWeapons)
                {
                    if (!TryResolveCraftedMirrorItem(weapon?.Key, out string mirrorId, out reason))
                        return false;

                    ItemObject mirror = TryResolveItem(objectManager, mirrorId);
                    string expectedId = string.IsNullOrWhiteSpace(weapon.MirrorItemId)
                        ? BuildCraftedMirrorItemId(weapon.Key.Trim())
                        : weapon.MirrorItemId.Trim();
                    if (mirror == null || mirror.Id.InternalValue == 0 ||
                        !string.Equals(mirror.StringId, expectedId, StringComparison.Ordinal))
                    {
                        reason = "invalid-registered-crafted-mirror:" + expectedId;
                        return false;
                    }
                }

                try
                {
                    var items = objectManager.GetObjectTypeList<ItemObject>();
                    if (!ExactCampaignItemCatalogLoadPolicy.TryComputeNetworkIdentityDigest(
                            items?.Select(item => new KeyValuePair<uint, string>(
                                item?.Id.InternalValue ?? 0u, item?.StringId)),
                            out digest))
                    {
                        reason = "invalid-registered-item-identities";
                        return false;
                    }
                }
                catch (Exception ex)
                {
                    reason = "item-registry-read-failed:" + ex.GetType().Name;
                    return false;
                }

                reason = string.Empty;
                return true;
            }
        }

        public static bool TryEnsureMirrorItem(
            string originalItemId,
            string source,
            out string mirrorItemId,
            out string failureSummary)
        {
            mirrorItemId = null;
            failureSummary = null;
            if (string.IsNullOrWhiteSpace(originalItemId))
                return false;

            MBObjectManager objectManager = Game.Current?.ObjectManager ?? MBObjectManager.Instance;
            if (objectManager == null)
            {
                failureSummary = originalItemId + "=object-manager-null";
                return false;
            }

            lock (Sync)
            {
                EnsureIndexBuilt();
                return TryEnsureMirrorItemLocked(
                    objectManager,
                    originalItemId,
                    source,
                    out mirrorItemId,
                    out failureSummary);
            }
        }

        public static bool TryResolveMirrorItemId(string originalItemId, out string mirrorItemId)
        {
            mirrorItemId = null;
            if (string.IsNullOrWhiteSpace(originalItemId))
                return false;

            MBObjectManager objectManager = Game.Current?.ObjectManager ?? MBObjectManager.Instance;
            if (objectManager == null)
                return false;

            lock (Sync)
            {
                if (!MirrorItemIdsByOriginalId.TryGetValue(originalItemId, out string mappedMirrorItemId) ||
                    string.IsNullOrWhiteSpace(mappedMirrorItemId))
                {
                    return false;
                }

                if (TryResolveItem(objectManager, mappedMirrorItemId) == null)
                    return false;

                RecordStaticMirrorMappingLocked(originalItemId, mappedMirrorItemId);
                mirrorItemId = mappedMirrorItemId;
                return true;
            }
        }

        public static bool TryResolveOriginalItemIdByMirrorId(
            string mirrorItemId,
            out string originalItemId)
        {
            originalItemId = null;
            if (string.IsNullOrWhiteSpace(mirrorItemId))
                return false;

            lock (Sync)
            {
                return OriginalItemIdsByMirrorId.TryGetValue(mirrorItemId.Trim(), out originalItemId) &&
                       !string.IsNullOrWhiteSpace(originalItemId);
            }
        }

        public static bool TryResolvePreloadedMirrorItem(
            string originalItemId,
            out string mirrorItemId,
            out string failureSummary)
        {
            mirrorItemId = null;
            failureSummary = null;
            if (string.IsNullOrWhiteSpace(originalItemId))
            {
                failureSummary = "null=invalid-static-mirror-input";
                return false;
            }

            MBObjectManager objectManager = Game.Current?.ObjectManager ?? MBObjectManager.Instance;
            if (objectManager == null)
            {
                failureSummary = originalItemId + "=object-manager-null";
                return false;
            }

            lock (Sync)
            {
                return TryResolvePreloadedMirrorItemLocked(
                    objectManager,
                    originalItemId,
                    out mirrorItemId,
                    out failureSummary);
            }
        }

        // Same unregistered ItemObject path as native smithy preview. These
        // objects are owned by a portrait request and never enter the game item
        // registry, battle snapshot, crafting-key lookup or network serialization.
        internal static bool TryCreateDetachedPortraitWeapon(CoopCampaignCraftedVisualWeapon definition, out ItemObject item)
        {
            item = null;
            if (_detachedPortraitPreparationFaulted || !GameNetwork.IsClient ||
                !ExperimentalFeatures.EnableCampaignMapPrototype || definition == null || !definition.IsValid()) return false;
            var manager = Game.Current?.ObjectManager ?? MBObjectManager.Instance;
            if (manager == null) return false;
            lock (Sync)
            {
                if (!CoopItemRegistryCounter.TryRead(manager, out uint before)) return false;
                ItemObject prepared = null;
                try
                {
                    EnsureIndexBuilt();
                    EnsureCraftingSupportLoaded(manager);
                    if (_craftingSupportReady)
                    {
                        var template = TryResolveObject<CraftingTemplate>(manager, definition.TemplateId);
                        var modifier = string.IsNullOrEmpty(definition.ModifierGroupId) ? template?.ItemModifierGroup :
                            TryResolveObject<ItemModifierGroup>(manager, definition.ModifierGroupId);
                        var snapshot = new CraftedWeaponSnapshotMessage {
                            Key = definition.Key, OriginalItemId = definition.OriginalId, MirrorItemId = definition.MirrorId,
                            Name = definition.Name, CraftingTemplateId = definition.TemplateId, CultureId = definition.CultureId,
                            ModifierGroupId = definition.ModifierGroupId, WeaponDesignHash = definition.DesignHash,
                            IsCraftedByPlayer = true, Pieces = definition.OrderedPieces().Select(p => new CraftedWeaponPieceSnapshotMessage {
                                PieceId = p.Id, PieceType = p.Type, ScalePercentage = p.Scale }).ToList() };
                        if (template != null && (string.IsNullOrEmpty(definition.ModifierGroupId) || modifier != null))
                        {
                            var pieces = BuildCraftedWeaponDesignElements(manager, template, snapshot, out _);
                            if (pieces != null && TryValidateCraftedWeaponDesignElements(manager, template, pieces, out _))
                            {
                                var owned = new ItemObject(definition.MirrorId);
                                TryMarkItemObjectAsPlayerCrafted(ref owned);
                                var generated = Crafting.CreatePreCraftedWeaponOnDeserialize(owned, pieces,
                                    definition.TemplateId, CreateCraftedWeaponName(snapshot, definition.MirrorId), modifier);
                                if (ReferenceEquals(owned, generated) && generated.Id.InternalValue == 0 && IsRuntimeWeaponItemUsable(generated))
                                { ApplyCraftedItemMetadata(manager, generated, snapshot); prepared = generated; }
                            }
                        }
                    }
                }
                catch (Exception) { prepared = null; }
                // Fail closed, never decrement a counter or unregister an item
                // to conceal a changed native contract. Only this owned preview
                // preparation is disabled; existing battle materialization stays.
                if (!CoopItemRegistryCounter.TryRead(manager, out uint after) || before != after)
                {
                    _detachedPortraitPreparationFaulted = true;
                    ModLogger.Info("Detached portrait preparation disabled: item registry counter changed unexpectedly.");
                    return false;
                }
                if (prepared == null || prepared.Id.InternalValue != 0) return false;
                item = prepared; return true;
            }
        }

        public static bool TryResolveCraftedMirrorItem(
            string craftedWeaponKey,
            out string mirrorItemId,
            out string failureSummary)
        {
            mirrorItemId = null;
            failureSummary = null;
            if (string.IsNullOrWhiteSpace(craftedWeaponKey))
            {
                failureSummary = "null=invalid-crafted-mirror-input";
                return false;
            }

            MBObjectManager objectManager = Game.Current?.ObjectManager ?? MBObjectManager.Instance;
            if (objectManager == null)
            {
                failureSummary = craftedWeaponKey + "=object-manager-null";
                return false;
            }

            lock (Sync)
            {
                string trimmedKey = craftedWeaponKey.Trim();
                if (RejectedCraftedMirrorKeys.Contains(trimmedKey))
                {
                    failureSummary = trimmedKey + "=crafted-mirror-rejected-cached";
                    return false;
                }

                if (!CraftedMirrorItemIdsByKey.TryGetValue(trimmedKey, out string mappedMirrorItemId) ||
                    string.IsNullOrWhiteSpace(mappedMirrorItemId))
                {
                    failureSummary = trimmedKey + "=crafted-mirror-not-preloaded";
                    return false;
                }

                ItemObject mappedMirrorItem = TryResolveItem(objectManager, mappedMirrorItemId);
                if (!IsRuntimeWeaponItemUsable(mappedMirrorItem))
                {
                    failureSummary = trimmedKey + "=" + mappedMirrorItemId + "=crafted-mirror-unusable";
                    return false;
                }

                mirrorItemId = mappedMirrorItemId;
                return true;
            }
        }

        public static bool TryResolveItemModifier(
            string modifierId,
            out ItemModifier itemModifier,
            out string failureSummary)
        {
            itemModifier = null;
            failureSummary = null;
            if (string.IsNullOrWhiteSpace(modifierId))
                return true;

            MBObjectManager objectManager = Game.Current?.ObjectManager ?? MBObjectManager.Instance;
            if (objectManager == null)
            {
                failureSummary = modifierId + "=object-manager-null";
                return false;
            }

            lock (Sync)
            {
                itemModifier = TryResolveObject<ItemModifier>(objectManager, modifierId.Trim());
                if (itemModifier != null)
                    return true;

                failureSummary = modifierId + "=item-modifier-unresolved";
                return false;
            }
        }

        private static void EnsureCraftedMirrorItemsLoadedFromSnapshotLocked(
            MBObjectManager objectManager,
            BattleSnapshotMessage snapshot,
            string source)
        {
            if (objectManager == null || snapshot?.CraftedWeapons == null || snapshot.CraftedWeapons.Count == 0)
                return;

            EnsureCraftingSupportLoaded(objectManager);

            List<CraftedWeaponSnapshotMessage> requestedCraftedWeapons = snapshot.CraftedWeapons
                .Where(craftedWeapon => craftedWeapon != null && !string.IsNullOrWhiteSpace(craftedWeapon.Key))
                .GroupBy(craftedWeapon => craftedWeapon.Key, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.First())
                .OrderBy(craftedWeapon => craftedWeapon.Key, StringComparer.Ordinal)
                .ToList();
            if (requestedCraftedWeapons.Count == 0)
                return;

            int itemCountBefore = TryGetItemCount(objectManager);
            var craftedItemsKnownBefore = new HashSet<string>(LoadedCraftedMirrorItemIds, StringComparer.OrdinalIgnoreCase);
            var resolvedThisPass = new List<string>();
            var unresolvedThisPass = new List<string>();
            foreach (CraftedWeaponSnapshotMessage craftedWeapon in requestedCraftedWeapons)
            {
                if (TryEnsureCraftedMirrorItemLocked(
                        objectManager,
                        craftedWeapon,
                        source,
                        out string mirrorItemId,
                        out string failureSummary))
                {
                    if (!craftedItemsKnownBefore.Contains(mirrorItemId))
                        resolvedThisPass.Add(craftedWeapon.Key + "=" + mirrorItemId);
                    LoadedCraftedMirrorItemIds.Add(mirrorItemId);
                }
                else if (!string.IsNullOrWhiteSpace(failureSummary))
                {
                    RejectedCraftedMirrorKeys.Add(craftedWeapon.Key.Trim());
                    unresolvedThisPass.Add(failureSummary);
                }
            }

            int itemCountAfter = TryGetItemCount(objectManager);
            ModLogger.Info(
                "ExactCampaignRuntimeItemRegistry: checked crafted campaign mirror item availability. " +
                "Source=" + (source ?? "unknown") +
                " Requested=" + requestedCraftedWeapons.Count +
                " MirroredTotal=" + CraftedMirrorItemIdsByKey.Count +
                " ResolvedThisPass=" + resolvedThisPass.Count +
                " Unresolved=" + unresolvedThisPass.Count +
                " ItemCountBefore=" + itemCountBefore +
                " ItemCountAfter=" + itemCountAfter +
                " CraftingSupport={" + _craftingSupportSummary + "}");

            if (resolvedThisPass.Count > 0)
            {
                ModLogger.Info(
                    "ExactCampaignRuntimeItemRegistry: crafted campaign mirror item mappings resolved = [" +
                    string.Join(", ", resolvedThisPass.OrderBy(entry => entry, StringComparer.Ordinal).Take(40)) +
                    (resolvedThisPass.Count > 40 ? ", ..." : string.Empty) +
                    "].");
            }

            if (unresolvedThisPass.Count > 0)
            {
                ModLogger.Info(
                    "ExactCampaignRuntimeItemRegistry: unresolved crafted campaign mirror item ids = [" +
                    string.Join(", ", unresolvedThisPass.OrderBy(entry => entry, StringComparer.Ordinal).Take(40)) +
                    (unresolvedThisPass.Count > 40 ? ", ..." : string.Empty) +
                    "].");
            }
        }

        private static bool TryEnsureCraftedMirrorItemLocked(
            MBObjectManager objectManager,
            CraftedWeaponSnapshotMessage craftedWeapon,
            string source,
            out string mirrorItemId,
            out string failureSummary)
        {
            mirrorItemId = null;
            failureSummary = null;
            if (objectManager == null || craftedWeapon == null || string.IsNullOrWhiteSpace(craftedWeapon.Key))
            {
                failureSummary = "invalid-crafted-mirror-input";
                return false;
            }

            string craftedKey = craftedWeapon.Key.Trim();
            if (!ExactCampaignCraftingRuntimeSafetyContract.ShouldRetryRejectedCraftedMirror(
                    RejectedCraftedMirrorKeys.Contains(craftedKey)))
            {
                failureSummary = craftedKey + "=crafted-mirror-rejected-cached";
                return false;
            }

            EnsureCraftingSupportLoaded(objectManager);
            ExactCampaignCraftingRuntimeDecision supportDecision =
                ExactCampaignCraftingRuntimeSafetyContract.Evaluate(
                    isCampaignRuntime: false,
                    isNetworkSessionActive: GameNetwork.IsSessionActive,
                    isPreloadedCatalogReady: _craftingSupportReady);
            if (supportDecision != ExactCampaignCraftingRuntimeDecision.UsePreloadedCatalog)
            {
                failureSummary = craftedKey + "=preloaded-crafting-catalog-unavailable:" + _craftingSupportSummary;
                return false;
            }

            string generatedMirrorItemId = !string.IsNullOrWhiteSpace(craftedWeapon.MirrorItemId)
                ? craftedWeapon.MirrorItemId.Trim()
                : BuildCraftedMirrorItemId(craftedKey);

            if (CraftedMirrorItemIdsByKey.TryGetValue(craftedKey, out string existingMirrorItemId) &&
                !string.IsNullOrWhiteSpace(existingMirrorItemId) &&
                IsRuntimeWeaponItemUsable(TryResolveItem(objectManager, existingMirrorItemId)))
            {
                mirrorItemId = existingMirrorItemId;
                LoadedCraftedMirrorItemIds.Add(existingMirrorItemId);
                return true;
            }

            ItemObject alreadyRegisteredMirror = TryResolveItem(objectManager, generatedMirrorItemId);
            if (alreadyRegisteredMirror != null)
            {
                if (!IsRuntimeWeaponItemUsable(alreadyRegisteredMirror))
                {
                    failureSummary = craftedKey + "=" + generatedMirrorItemId + "=preexisting-crafted-mirror-unusable";
                    return false;
                }

                CraftedMirrorItemIdsByKey[craftedKey] = generatedMirrorItemId;
                LoadedCraftedMirrorItemIds.Add(generatedMirrorItemId);
                mirrorItemId = generatedMirrorItemId;
                return true;
            }

            if (string.IsNullOrWhiteSpace(craftedWeapon.CraftingTemplateId))
            {
                failureSummary = craftedKey + "=crafting-template-missing";
                return false;
            }

            CraftingTemplate craftingTemplate = TryResolveObject<CraftingTemplate>(objectManager, craftedWeapon.CraftingTemplateId);
            if (craftingTemplate == null)
            {
                failureSummary = craftedKey + "=crafting-template-unresolved:" + craftedWeapon.CraftingTemplateId;
                return false;
            }

            ItemModifierGroup itemModifierGroup = null;
            if (!string.IsNullOrWhiteSpace(craftedWeapon.ModifierGroupId))
            {
                itemModifierGroup = TryResolveObject<ItemModifierGroup>(objectManager, craftedWeapon.ModifierGroupId);
                if (itemModifierGroup == null)
                {
                    failureSummary = craftedKey + "=crafted-modifier-group-unresolved:" + craftedWeapon.ModifierGroupId;
                    return false;
                }
            }
            else
            {
                itemModifierGroup = craftingTemplate.ItemModifierGroup;
            }

            WeaponDesignElement[] usedPieces = BuildCraftedWeaponDesignElements(
                objectManager,
                craftingTemplate,
                craftedWeapon,
                out string pieceFailure);
            if (usedPieces == null)
            {
                failureSummary = craftedKey + "=" + (pieceFailure ?? "crafted-piece-build-failed");
                return false;
            }

            if (!TryValidateCraftedWeaponDesignElements(
                    objectManager,
                    craftingTemplate,
                    usedPieces,
                    out string designFailure))
            {
                failureSummary = craftedKey + "=" + designFailure;
                return false;
            }

            ItemObject createdItem = null;
            try
            {
                createdItem = objectManager.CreateObject<ItemObject>(generatedMirrorItemId);
                TryMarkItemObjectAsMultiplayerItem(createdItem);
                if (craftedWeapon.IsCraftedByPlayer)
                    TryMarkItemObjectAsPlayerCrafted(ref createdItem);

                ItemObject generatedItem = Crafting.CreatePreCraftedWeaponOnDeserialize(
                    createdItem,
                    usedPieces,
                    craftedWeapon.CraftingTemplateId,
                    CreateCraftedWeaponName(craftedWeapon, generatedMirrorItemId),
                    itemModifierGroup);

                if (!IsRuntimeWeaponItemUsable(generatedItem))
                {
                    objectManager.UnregisterObject(createdItem);
                    failureSummary =
                        craftedKey + "=" + generatedMirrorItemId +
                        "=crafted-generation-returned-unusable-weapon" +
                        BuildCraftedGenerationCompatibilitySuffix(objectManager, craftingTemplate, usedPieces);
                    return false;
                }

                ApplyCraftedItemMetadata(objectManager, generatedItem, craftedWeapon);
                CraftedMirrorItemIdsByKey[craftedKey] = generatedMirrorItemId;
                LoadedCraftedMirrorItemIds.Add(generatedMirrorItemId);
                mirrorItemId = generatedMirrorItemId;
                ModLogger.Info(
                    "ExactCampaignRuntimeItemRegistry: registered crafted campaign mirror item. " +
                    "Key=" + craftedKey +
                    " Original=" + (craftedWeapon.OriginalItemId ?? "null") +
                    " Mirror=" + generatedMirrorItemId +
                    " Template=" + craftedWeapon.CraftingTemplateId +
                    " ModifierGroup=" + (craftedWeapon.ModifierGroupId ?? "(template-default)") +
                    " Pieces=" + (craftedWeapon.Pieces?.Count ?? 0) +
                    " CanonicalPieces=true" +
                    " Source=" + (source ?? "unknown"));
                return true;
            }
            catch (Exception ex)
            {
                if (createdItem != null)
                {
                    try
                    {
                        objectManager.UnregisterObject(createdItem);
                    }
                    catch
                    {
                    }
                }

                failureSummary = craftedKey + "=" + generatedMirrorItemId + "=crafted-mirror-failed:" + ex.GetType().Name + ":" + ex.Message;
                return false;
            }
        }

        private static void EnsureMirrorItemsLoadedFromStateLocked(
            MBObjectManager objectManager,
            BattleRuntimeState runtimeState,
            string source)
        {
            if (objectManager == null || runtimeState == null)
                return;

            List<string> requestedItemIds = CollectBattleEquipmentItemIds(runtimeState)
                .Where(itemId => !string.IsNullOrWhiteSpace(itemId))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(itemId => itemId, StringComparer.Ordinal)
                .ToList();
            if (requestedItemIds.Count == 0)
                return;

            int itemCountBefore = TryGetItemCount(objectManager);
            var mirrorItemsKnownBefore = new HashSet<string>(LoadedMirrorItemIds, StringComparer.OrdinalIgnoreCase);
            var resolvedThisPass = new List<string>();
            var unresolvedThisPass = new List<string>();
            foreach (string itemId in requestedItemIds)
            {
                if (TryResolvePreloadedMirrorItemLocked(
                        objectManager,
                        itemId,
                        out string mirrorItemId,
                        out string failureSummary))
                {
                    if (!mirrorItemsKnownBefore.Contains(mirrorItemId))
                        resolvedThisPass.Add(itemId + "=" + mirrorItemId);
                    LoadedMirrorItemIds.Add(mirrorItemId);
                }
                else if (!string.IsNullOrWhiteSpace(failureSummary))
                {
                    unresolvedThisPass.Add(failureSummary);
                }
            }

            int itemCountAfter = TryGetItemCount(objectManager);
            ModLogger.Info(
                "ExactCampaignRuntimeItemRegistry: checked static campaign mirror item availability. " +
                "Source=" + (source ?? "unknown") +
                " Requested=" + requestedItemIds.Count +
                " MirroredTotal=" + MirrorItemIdsByOriginalId.Count +
                " ResolvedThisPass=" + resolvedThisPass.Count +
                " Unresolved=" + unresolvedThisPass.Count +
                " ItemCountBefore=" + itemCountBefore +
                " ItemCountAfter=" + itemCountAfter +
                " IndexSummary={" + _indexSummary + "}");

            if (resolvedThisPass.Count > 0)
            {
                ModLogger.Info(
                    "ExactCampaignRuntimeItemRegistry: static campaign mirror item mappings resolved = [" +
                    string.Join(", ", resolvedThisPass.OrderBy(entry => entry, StringComparer.Ordinal).Take(80)) +
                    (resolvedThisPass.Count > 80 ? ", ..." : string.Empty) +
                    "].");
            }

            if (unresolvedThisPass.Count > 0)
            {
                ModLogger.Info(
                    "ExactCampaignRuntimeItemRegistry: unresolved campaign mirror item ids = [" +
                    string.Join(", ", unresolvedThisPass.OrderBy(entry => entry, StringComparer.Ordinal).Take(80)) +
                    (unresolvedThisPass.Count > 80 ? ", ..." : string.Empty) +
                    "].");
            }
        }

        private static bool TryResolvePreloadedMirrorItemLocked(
            MBObjectManager objectManager,
            string originalItemId,
            out string mirrorItemId,
            out string failureSummary)
        {
            mirrorItemId = null;
            failureSummary = null;
            if (objectManager == null || string.IsNullOrWhiteSpace(originalItemId))
            {
                failureSummary = (originalItemId ?? "null") + "=invalid-static-mirror-input";
                return false;
            }

            string trimmedOriginalItemId = originalItemId.Trim();
            if (MirrorItemIdsByOriginalId.TryGetValue(trimmedOriginalItemId, out string existingMirrorItemId) &&
                !string.IsNullOrWhiteSpace(existingMirrorItemId) &&
                TryResolveItem(objectManager, existingMirrorItemId) != null)
            {
                RecordStaticMirrorMappingLocked(trimmedOriginalItemId, existingMirrorItemId);
                mirrorItemId = existingMirrorItemId;
                LoadedMirrorItemIds.Add(existingMirrorItemId);
                return true;
            }

            string generatedMirrorItemId = BuildMirrorItemId(trimmedOriginalItemId);
            ItemObject preloadedMirrorItem = TryResolveItem(objectManager, generatedMirrorItemId);
            if (preloadedMirrorItem == null)
            {
                failureSummary = trimmedOriginalItemId + "=" + generatedMirrorItemId + "=static-mirror-missing";
                return false;
            }

            RecordStaticMirrorMappingLocked(trimmedOriginalItemId, generatedMirrorItemId);
            LoadedMirrorItemIds.Add(generatedMirrorItemId);
            mirrorItemId = generatedMirrorItemId;
            return true;
        }

        private static bool TryEnsureMirrorItemLocked(
            MBObjectManager objectManager,
            string originalItemId,
            string source,
            out string mirrorItemId,
            out string failureSummary)
        {
            mirrorItemId = null;
            failureSummary = null;
            if (objectManager == null || string.IsNullOrWhiteSpace(originalItemId))
            {
                failureSummary = (originalItemId ?? "null") + "=invalid-mirror-input";
                return false;
            }

            string trimmedOriginalItemId = originalItemId.Trim();
            if (MirrorItemIdsByOriginalId.TryGetValue(trimmedOriginalItemId, out string existingMirrorItemId) &&
                !string.IsNullOrWhiteSpace(existingMirrorItemId) &&
                TryResolveItem(objectManager, existingMirrorItemId) != null)
            {
                RecordStaticMirrorMappingLocked(trimmedOriginalItemId, existingMirrorItemId);
                mirrorItemId = existingMirrorItemId;
                LoadedMirrorItemIds.Add(existingMirrorItemId);
                return true;
            }

            string generatedMirrorItemId = BuildMirrorItemId(trimmedOriginalItemId);
            ItemObject alreadyRegisteredMirror = TryResolveItem(objectManager, generatedMirrorItemId);
            if (alreadyRegisteredMirror != null)
            {
                RecordStaticMirrorMappingLocked(trimmedOriginalItemId, generatedMirrorItemId);
                LoadedMirrorItemIds.Add(generatedMirrorItemId);
                mirrorItemId = generatedMirrorItemId;
                return true;
            }

            if (!DefinitionsById.TryGetValue(trimmedOriginalItemId, out ExactItemDefinition definition))
            {
                failureSummary = trimmedOriginalItemId + "=definition-missing";
                return false;
            }

            XmlDocument sourceDocument = GetOrLoadXmlDocument(definition.XmlPath);
            if (sourceDocument?.DocumentElement == null)
            {
                failureSummary = trimmedOriginalItemId + "=source-document-missing";
                return false;
            }

            XmlNode sourceNode = FindItemNodeById(sourceDocument, trimmedOriginalItemId);
            if (sourceNode == null)
            {
                failureSummary = trimmedOriginalItemId + "=node-missing@" + Path.GetFileName(definition.XmlPath);
                return false;
            }

            XmlNode mirrorNode = sourceNode.CloneNode(deep: true);
            SetXmlAttribute(mirrorNode, "id", generatedMirrorItemId);
            if (string.Equals(mirrorNode.Name, "Item", StringComparison.Ordinal) ||
                string.Equals(mirrorNode.Name, "CraftedItem", StringComparison.Ordinal))
            {
                SetXmlAttribute(mirrorNode, "multiplayer_item", "true");
            }

            CraftedItemDependencySet craftedDependencies = null;
            bool isCraftedItemNode = string.Equals(mirrorNode.Name, "CraftedItem", StringComparison.Ordinal);
            if (isCraftedItemNode)
            {
                EnsureCraftingSupportLoaded(objectManager);
                if (!_craftingSupportReady)
                {
                    failureSummary =
                        trimmedOriginalItemId + "=" + generatedMirrorItemId +
                        "=preloaded-crafting-catalog-unavailable:" + _craftingSupportSummary;
                    return false;
                }

                craftedDependencies = TryCollectCraftedItemDependencies(mirrorNode);
            }

            try
            {
                XmlDocument singleItemDocument = BuildSingleItemDocument(mirrorNode);
                objectManager.LoadXml(singleItemDocument);
            }
            catch (Exception ex)
            {
                failureSummary =
                    trimmedOriginalItemId + "=" + generatedMirrorItemId +
                    "=mirror-load-failed@" + Path.GetFileName(definition.XmlPath) +
                    ":" + ex.GetType().Name +
                    BuildCraftedDependencyStatusSuffix(objectManager, craftedDependencies);
                return false;
            }

            ItemObject mirrorItem = TryResolveItem(objectManager, generatedMirrorItemId);
            bool manualCraftedFallbackUsed = false;
            string manualSummary = null;
            string manualFailure = null;
            if (mirrorItem == null && isCraftedItemNode)
            {
                var mirrorDefinition = new ExactItemDefinition
                {
                    ItemId = generatedMirrorItemId,
                    NodeName = definition.NodeName,
                    XmlPath = definition.XmlPath,
                    ModuleId = definition.ModuleId
                };
                if (TryRegisterCraftedItemManually(
                        objectManager,
                        mirrorDefinition,
                        mirrorNode,
                        craftedDependencies,
                        out manualSummary,
                        out manualFailure))
                {
                    mirrorItem = TryResolveItem(objectManager, generatedMirrorItemId);
                    manualCraftedFallbackUsed = mirrorItem != null;
                }
            }

            if (mirrorItem == null)
            {
                failureSummary =
                    trimmedOriginalItemId + "=" + generatedMirrorItemId +
                    "=mirror-not-registered@" + Path.GetFileName(definition.XmlPath) +
                    "/node:" + definition.NodeName +
                    (!string.IsNullOrWhiteSpace(manualFailure) ? "/manual:" + manualFailure : string.Empty) +
                    BuildCraftedDependencyStatusSuffix(objectManager, craftedDependencies);
                return false;
            }

            RecordStaticMirrorMappingLocked(trimmedOriginalItemId, generatedMirrorItemId);
            LoadedMirrorItemIds.Add(generatedMirrorItemId);
            mirrorItemId = generatedMirrorItemId;
            ModLogger.Info(
                "ExactCampaignRuntimeItemRegistry: registered campaign mirror item. " +
                "Original=" + trimmedOriginalItemId +
                " Mirror=" + generatedMirrorItemId +
                " Node=" + definition.NodeName +
                " Module=" + definition.ModuleId +
                " File=" + Path.GetFileName(definition.XmlPath) +
                " ManualCraftedFallback=" + manualCraftedFallbackUsed +
                " ManualSummary=" + (manualSummary ?? "none") +
                " Source=" + (source ?? "unknown"));
            return true;
        }

        private static void RecordStaticMirrorMappingLocked(string originalItemId, string mirrorItemId)
        {
            if (string.IsNullOrWhiteSpace(originalItemId) || string.IsNullOrWhiteSpace(mirrorItemId))
                return;

            string trimmedOriginalItemId = originalItemId.Trim();
            string trimmedMirrorItemId = mirrorItemId.Trim();
            MirrorItemIdsByOriginalId[trimmedOriginalItemId] = trimmedMirrorItemId;
            OriginalItemIdsByMirrorId[trimmedMirrorItemId] = trimmedOriginalItemId;
        }

        private static string BuildMirrorItemId(string originalItemId)
        {
            string normalized = NormalizeMirrorIdToken(originalItemId);
            if (string.IsNullOrWhiteSpace(normalized))
                normalized = "unknown";

            return MirrorItemIdPrefix + normalized + "_" + ComputeStableMirrorHash(originalItemId);
        }

        private static string BuildCraftedMirrorItemId(string craftedWeaponKey)
        {
            string normalized = NormalizeMirrorIdToken(craftedWeaponKey);
            if (string.IsNullOrWhiteSpace(normalized))
                normalized = "unknown";

            return CraftedMirrorItemIdPrefix + normalized + "_" + ComputeStableMirrorHash(craftedWeaponKey);
        }

        private static string NormalizeMirrorIdToken(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;

            var builder = new StringBuilder(value.Length);
            foreach (char character in value.Trim())
            {
                if ((character >= 'a' && character <= 'z') ||
                    (character >= 'A' && character <= 'Z') ||
                    (character >= '0' && character <= '9') ||
                    character == '_')
                {
                    builder.Append(char.ToLowerInvariant(character));
                }
                else
                {
                    builder.Append('_');
                }
            }

            return builder.ToString();
        }

        private static string ComputeStableMirrorHash(string value)
        {
            unchecked
            {
                uint hash = 2166136261u;
                string normalized = (value ?? string.Empty).Trim().ToLowerInvariant();
                for (int i = 0; i < normalized.Length; i++)
                {
                    hash ^= normalized[i];
                    hash *= 16777619u;
                }

                return hash.ToString("x8", System.Globalization.CultureInfo.InvariantCulture);
            }
        }

        private static void SetXmlAttribute(XmlNode node, string attributeName, string value)
        {
            if (node?.Attributes == null ||
                node.OwnerDocument == null ||
                string.IsNullOrWhiteSpace(attributeName))
            {
                return;
            }

            XmlAttribute attribute = node.Attributes[attributeName];
            if (attribute == null)
            {
                attribute = node.OwnerDocument.CreateAttribute(attributeName);
                node.Attributes.Append(attribute);
            }

            attribute.Value = value ?? string.Empty;
        }

        private static void EnsureIndexBuilt()
        {
            if (_indexBuilt)
                return;

            var scannedFiles = new List<string>();
            int duplicateCount = 0;

            foreach (string moduleId in SourceModuleIds)
            {
                string itemsDirectory = ModulePathHelper.GetSiblingModuleDataFilePath(moduleId, "items");
                if (string.IsNullOrWhiteSpace(itemsDirectory) || !Directory.Exists(itemsDirectory))
                    continue;

                foreach (string xmlPath in Directory.GetFiles(itemsDirectory, "*.xml", SearchOption.TopDirectoryOnly)
                    .OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
                {
                    int indexedInFile = IndexDefinitionsFromXml(moduleId, xmlPath, out int duplicatesInFile);
                    scannedFiles.Add(Path.GetFileName(xmlPath) + "=" + indexedInFile);
                    duplicateCount += duplicatesInFile;
                }
            }

            foreach ((string moduleId, string relativeModuleDataPath) in SupplementalItemXmlSources)
            {
                string xmlPath = ModulePathHelper.GetSiblingModuleDataFilePath(moduleId, relativeModuleDataPath);
                if (string.IsNullOrWhiteSpace(xmlPath) || !File.Exists(xmlPath))
                    continue;

                int indexedInFile = IndexDefinitionsFromXml(moduleId, xmlPath, out int duplicatesInFile);
                scannedFiles.Add(Path.GetFileName(xmlPath) + "=" + indexedInFile);
                duplicateCount += duplicatesInFile;
            }

            if (CoopCampaignContentRuntime.UsesNavalResources)
            {
                string navalRoot = Path.Combine(CoopCampaignContentRuntime.GameRoot, "Modules", "NavalDLC");
                var navalDescriptor = CoopCampaignContentProfile.ReadDescriptor(navalRoot, "NavalDLC");
                foreach (XmlNode entry in navalDescriptor.SelectNodes("/Module/Xmls/XmlNode[XmlName[@id='Items']]"))
                    foreach (string xmlPath in CoopCampaignContentProfile.ResolveDataFiles(navalRoot, entry.SelectSingleNode("XmlName/@path")?.Value))
                    {
                        int indexed = IndexDefinitionsFromXml("NavalDLC", xmlPath, out int duplicates);
                        scannedFiles.Add("NavalDLC/" + Path.GetFileName(xmlPath) + "=" + indexed);
                        duplicateCount += duplicates;
                    }
            }

            _indexBuilt = true;
            _indexSummary =
                "IndexedItems=" + DefinitionsById.Count +
                " DuplicateIdsIgnored=" + duplicateCount +
                " Files=[" + string.Join(", ", scannedFiles) + "]";

            ModLogger.Info(
                "ExactCampaignRuntimeItemRegistry: built exact campaign item index. " +
                _indexSummary);
        }

        private static int IndexDefinitionsFromXml(string moduleId, string xmlPath, out int duplicatesInFile)
        {
            duplicatesInFile = 0;
            XmlDocument xmlDocument = GetOrLoadXmlDocument(xmlPath);
            if (xmlDocument?.DocumentElement == null)
                return 0;

            int indexedInFile = 0;
            XmlNodeList nodes = xmlDocument.DocumentElement.ChildNodes;
            if (nodes == null)
                return 0;

            foreach (XmlNode node in nodes)
            {
                if (node?.NodeType != XmlNodeType.Element || node.Attributes == null)
                    continue;

                XmlAttribute idAttribute = node.Attributes["id"];
                if (idAttribute == null || string.IsNullOrWhiteSpace(idAttribute.Value))
                    continue;

                if (!string.Equals(node.Name, "Item", StringComparison.Ordinal) &&
                    !string.Equals(node.Name, "CraftedItem", StringComparison.Ordinal))
                {
                    continue;
                }

                if (DefinitionsById.ContainsKey(idAttribute.Value))
                {
                    duplicatesInFile++;
                    continue;
                }

                DefinitionsById[idAttribute.Value] = new ExactItemDefinition
                {
                    ItemId = idAttribute.Value,
                    NodeName = node.Name,
                    XmlPath = xmlPath,
                    ModuleId = moduleId
                };
                indexedInFile++;
            }

            return indexedInFile;
        }

        private static XmlDocument GetOrLoadXmlDocument(string xmlPath)
        {
            if (string.IsNullOrWhiteSpace(xmlPath))
                return null;

            if (XmlDocumentsByPath.TryGetValue(xmlPath, out XmlDocument existingDocument))
                return existingDocument;

            try
            {
                var xmlDocument = new XmlDocument();
                xmlDocument.Load(xmlPath);
                XmlDocumentsByPath[xmlPath] = xmlDocument;
                return xmlDocument;
            }
            catch (Exception ex)
            {
                ModLogger.Info(
                    "ExactCampaignRuntimeItemRegistry: failed to load source xml document. " +
                    "XmlPath=" + xmlPath +
                    " Error=" + ex.GetType().Name + ":" + ex.Message);
                XmlDocumentsByPath[xmlPath] = null;
                return null;
            }
        }

        private static bool TryRegisterExactItem(
            MBObjectManager objectManager,
            ExactItemDefinition definition,
            out string successSummary,
            out string failureSummary)
        {
            successSummary = null;
            failureSummary = null;
            if (objectManager == null || definition == null || string.IsNullOrWhiteSpace(definition.ItemId))
            {
                failureSummary = (definition?.ItemId ?? "null") + "=invalid-definition";
                return false;
            }

            ItemObject directItem = TryResolveItem(objectManager, definition.ItemId);
            if (directItem != null)
            {
                LoadedExactItemIds.Add(definition.ItemId);
                successSummary =
                    definition.ItemId + "=" + directItem.StringId +
                    "(already-direct,node:" + definition.NodeName +
                    ",file:" + Path.GetFileName(definition.XmlPath) + ")";
                return true;
            }

            XmlDocument sourceDocument = GetOrLoadXmlDocument(definition.XmlPath);
            if (sourceDocument?.DocumentElement == null)
            {
                failureSummary = definition.ItemId + "=source-document-missing";
                return false;
            }

            XmlNode sourceNode = FindItemNodeById(sourceDocument, definition.ItemId);
            if (sourceNode == null)
            {
                failureSummary =
                    definition.ItemId + "=node-missing@" + Path.GetFileName(definition.XmlPath);
                return false;
            }

            CraftedItemDependencySet craftedDependencies = null;
            bool isCraftedItemNode = string.Equals(sourceNode.Name, "CraftedItem", StringComparison.Ordinal);
            if (isCraftedItemNode)
            {
                EnsureCraftingSupportLoaded(objectManager);
                if (!_craftingSupportReady)
                {
                    failureSummary =
                        definition.ItemId + "=preloaded-crafting-catalog-unavailable:" + _craftingSupportSummary;
                    return false;
                }

                craftedDependencies = TryCollectCraftedItemDependencies(sourceNode);
            }

            try
            {
                XmlDocument singleItemDocument = BuildSingleItemDocument(sourceNode);
                objectManager.LoadXml(singleItemDocument);
            }
            catch (Exception ex)
            {
                failureSummary =
                    definition.ItemId + "=load-failed@" + Path.GetFileName(definition.XmlPath) +
                    ":" + ex.GetType().Name +
                    BuildCraftedDependencyStatusSuffix(objectManager, craftedDependencies);
                return false;
            }

            ItemObject exactItem = TryResolveItem(objectManager, definition.ItemId);
            bool manualCraftedFallbackUsed = false;
            string manualSummary = null;
            string manualFailure = null;
            if (exactItem == null)
            {
                if (isCraftedItemNode &&
                    TryRegisterCraftedItemManually(objectManager, definition, sourceNode, craftedDependencies, out manualSummary, out manualFailure))
                {
                    exactItem = TryResolveItem(objectManager, definition.ItemId);
                    manualCraftedFallbackUsed = exactItem != null;
                    if (exactItem == null)
                    {
                        failureSummary =
                            definition.ItemId + "=manual-crafted-registered-but-not-direct@" + Path.GetFileName(definition.XmlPath) +
                            "/node:" + definition.NodeName +
                            "/manual:" + (manualSummary ?? "none") +
                            BuildCraftedDependencyStatusSuffix(objectManager, craftedDependencies);
                        return false;
                    }
                }
                else
                {
                    failureSummary =
                        definition.ItemId + "=load-no-direct-item@" + Path.GetFileName(definition.XmlPath) +
                        "/node:" + definition.NodeName +
                        (!string.IsNullOrWhiteSpace(manualFailure) ? "/manual:" + manualFailure : string.Empty) +
                        BuildCraftedDependencyStatusSuffix(objectManager, craftedDependencies);
                    return false;
                }
            }

            LoadedExactItemIds.Add(definition.ItemId);
            if (manualCraftedFallbackUsed)
            {
                successSummary =
                    definition.ItemId + "=" + exactItem.StringId +
                    "(manual-crafted,module:" + definition.ModuleId +
                    ",file:" + Path.GetFileName(definition.XmlPath) + ")";
            }
            else
            {
                successSummary =
                    definition.ItemId + "=" + exactItem.StringId +
                "(node:" + definition.NodeName +
                ",module:" + definition.ModuleId +
                ",file:" + Path.GetFileName(definition.XmlPath) + ")";
            }
            return true;
        }

        private static bool TryRegisterCraftedItemManually(
            MBObjectManager objectManager,
            ExactItemDefinition definition,
            XmlNode sourceNode,
            CraftedItemDependencySet dependencySet,
            out string successSummary,
            out string failureSummary)
        {
            successSummary = null;
            failureSummary = null;
            if (objectManager == null || definition == null || sourceNode == null)
            {
                failureSummary = "invalid-manual-crafted-input";
                return false;
            }

            string templateId = dependencySet?.TemplateId ?? sourceNode.Attributes?["crafting_template"]?.Value;
            if (string.IsNullOrWhiteSpace(templateId))
            {
                failureSummary = "crafted-template-missing";
                return false;
            }

            CraftingTemplate craftingTemplate = TryResolveObject<CraftingTemplate>(objectManager, templateId);
            if (craftingTemplate == null)
            {
                failureSummary = "crafted-template-unresolved:" + templateId;
                return false;
            }

            string modifierGroupId = dependencySet?.ModifierGroupId ?? sourceNode.Attributes?["modifier_group"]?.Value;
            ItemModifierGroup itemModifierGroup = null;
            if (!string.IsNullOrWhiteSpace(modifierGroupId))
            {
                itemModifierGroup = TryResolveObject<ItemModifierGroup>(objectManager, modifierGroupId);
                if (itemModifierGroup == null)
                {
                    failureSummary = "crafted-modifier-group-unresolved:" + modifierGroupId;
                    return false;
                }
            }
            else
            {
                itemModifierGroup = craftingTemplate.ItemModifierGroup;
            }

            WeaponDesignElement[] usedPieces = BuildCraftedWeaponDesignElements(objectManager, craftingTemplate, sourceNode, out string pieceFailure);
            if (usedPieces == null)
            {
                failureSummary = pieceFailure ?? "crafted-piece-build-failed";
                return false;
            }

            if (!TryValidateCraftedWeaponDesignElements(
                    objectManager,
                    craftingTemplate,
                    usedPieces,
                    out string designFailure))
            {
                failureSummary = designFailure;
                return false;
            }

            ItemObject createdItem = null;
            try
            {
                createdItem = objectManager.CreateObject<ItemObject>(definition.ItemId);
                TryMarkItemObjectAsMultiplayerItem(createdItem);
                TextObject craftedWeaponName = CreateCraftedWeaponName(sourceNode, definition.ItemId);
                ItemObject generatedItem = Crafting.CreatePreCraftedWeaponOnDeserialize(
                    createdItem,
                    usedPieces,
                    templateId,
                    craftedWeaponName,
                    itemModifierGroup);

                if (!IsRuntimeWeaponItemUsable(generatedItem))
                {
                    objectManager.UnregisterObject(createdItem);
                    failureSummary =
                        "crafted-generation-returned-unusable-weapon" +
                        BuildCraftedGenerationCompatibilitySuffix(objectManager, craftingTemplate, usedPieces);
                    return false;
                }

                ApplyCraftedItemMetadata(objectManager, generatedItem, sourceNode);
                successSummary =
                    definition.ItemId + "=" + generatedItem.StringId +
                    "(manual-crafted/template:" + templateId +
                    "/modifier:" + (modifierGroupId ?? "(template-default)") +
                    "/canonical-pieces:true)";
                return true;
            }
            catch (Exception ex)
            {
                if (createdItem != null)
                {
                    try
                    {
                        objectManager.UnregisterObject(createdItem);
                    }
                    catch
                    {
                    }
                }

                failureSummary = "manual-crafted-failed:" + ex.GetType().Name + ":" + ex.Message;
                return false;
            }
        }

        private static string BuildCraftedGenerationCompatibilitySuffix(
            MBObjectManager objectManager,
            CraftingTemplate craftingTemplate,
            WeaponDesignElement[] usedPieces)
        {
            if (objectManager == null || craftingTemplate == null || usedPieces == null)
                return string.Empty;

            var pieceState = new List<string>();
            foreach (WeaponDesignElement usedPiece in usedPieces)
            {
                if (usedPiece == null)
                {
                    pieceState.Add("null-piece");
                    continue;
                }

                string pieceId = usedPiece.CraftingPiece?.StringId ?? "(null)";
                bool inTemplate = craftingTemplate.Pieces != null &&
                    craftingTemplate.Pieces.Contains(usedPiece.CraftingPiece);
                pieceState.Add(pieceId + "=" + (inTemplate ? "template-piece" : "non-template-instance"));
            }

            var matchingWeaponDescriptions = new List<string>();
            var stringOnlyMatchingWeaponDescriptions = new List<string>();
            var xmlCompatibleWeaponDescriptions = new List<string>();
            if (craftingTemplate.WeaponDescriptions != null)
            {
                HashSet<string> xmlCompatibleWeaponDescriptionIds =
                    GetXmlCompatibleWeaponDescriptionIds(objectManager, craftingTemplate, usedPieces);

                foreach (WeaponDescription weaponDescription in craftingTemplate.WeaponDescriptions)
                {
                    if (weaponDescription?.AvailablePieces == null)
                        continue;

                    int remainingReferenceMatches = usedPieces.Count(usedPiece => usedPiece != null && usedPiece.IsValid);
                    int remainingStringMatches = remainingReferenceMatches;
                    foreach (CraftingPiece availablePiece in weaponDescription.AvailablePieces)
                    {
                        if (availablePiece == null)
                            continue;

                        int pieceTypeIndex = (int)availablePiece.PieceType;
                        if (pieceTypeIndex < 0 || pieceTypeIndex >= usedPieces.Length)
                            continue;

                        WeaponDesignElement usedPiece = usedPieces[pieceTypeIndex];
                        if (usedPiece?.CraftingPiece == availablePiece)
                            remainingReferenceMatches--;

                        if (usedPiece?.CraftingPiece != null &&
                            string.Equals(usedPiece.CraftingPiece.StringId, availablePiece.StringId, StringComparison.OrdinalIgnoreCase))
                        {
                            remainingStringMatches--;
                        }

                        if (remainingReferenceMatches <= 0 && remainingStringMatches <= 0)
                            break;
                    }

                    if (remainingReferenceMatches <= 0)
                        matchingWeaponDescriptions.Add(weaponDescription.StringId);

                    if (remainingReferenceMatches > 0 && remainingStringMatches <= 0)
                        stringOnlyMatchingWeaponDescriptions.Add(weaponDescription.StringId);

                    if (!string.IsNullOrWhiteSpace(weaponDescription.StringId) &&
                        xmlCompatibleWeaponDescriptionIds.Contains(weaponDescription.StringId))
                    {
                        xmlCompatibleWeaponDescriptions.Add(weaponDescription.StringId);
                    }
                }
            }

            return
                "/compat:pieces=[" + string.Join(", ", pieceState) + "]" +
                "/compat:weaponDescriptions=[" + string.Join(", ", matchingWeaponDescriptions) + "]" +
                "/compat:stringOnlyWeaponDescriptions=[" + string.Join(", ", stringOnlyMatchingWeaponDescriptions) + "]" +
                "/compat:xmlWeaponDescriptions=[" + string.Join(", ", xmlCompatibleWeaponDescriptions) + "]";
        }

        private static bool TryValidateCraftedWeaponDesignElements(
            MBObjectManager objectManager,
            CraftingTemplate craftingTemplate,
            WeaponDesignElement[] usedPieces,
            out string failureSummary)
        {
            failureSummary = null;
            if (objectManager == null ||
                craftingTemplate?.WeaponDescriptions == null ||
                craftingTemplate.Pieces == null ||
                craftingTemplate.Pieces.Count == 0 ||
                usedPieces == null ||
                usedPieces.Length != 4)
            {
                failureSummary = "crafted-design-validation-input-invalid";
                return false;
            }

            int validPieceCount = 0;
            for (int pieceTypeIndex = 0; pieceTypeIndex < usedPieces.Length; pieceTypeIndex++)
            {
                WeaponDesignElement usedPiece = usedPieces[pieceTypeIndex];
                if (usedPiece == null)
                {
                    failureSummary = "crafted-design-null-element:" + pieceTypeIndex;
                    return false;
                }

                if (!usedPiece.IsValid)
                    continue;

                CraftingPiece craftingPiece = usedPiece.CraftingPiece;
                if (craftingPiece == null || string.IsNullOrWhiteSpace(craftingPiece.StringId))
                {
                    failureSummary = "crafted-design-piece-missing:" + pieceTypeIndex;
                    return false;
                }

                CraftingPiece resolvedPiece = TryResolveObject<CraftingPiece>(objectManager, craftingPiece.StringId);
                bool isCanonical = ExactCampaignCraftingRuntimeSafetyContract.IsCanonicalCraftingPiece(
                    belongsToTemplate: craftingTemplate.Pieces.Contains(craftingPiece),
                    resolvesToSameObject: ReferenceEquals(resolvedPiece, craftingPiece),
                    isReady: craftingPiece.IsReady,
                    isValid: craftingPiece.IsValid);
                if (!isCanonical)
                {
                    failureSummary = "crafted-design-piece-noncanonical:" + craftingPiece.StringId;
                    return false;
                }

                validPieceCount++;
            }

            if (validPieceCount == 0)
            {
                failureSummary = "crafted-design-has-no-valid-pieces";
                return false;
            }

            bool hasCompatibleWeaponDescription = craftingTemplate.WeaponDescriptions.Any(weaponDescription =>
            {
                if (weaponDescription?.AvailablePieces == null)
                    return false;

                int remainingMatches = validPieceCount;
                foreach (CraftingPiece availablePiece in weaponDescription.AvailablePieces)
                {
                    if (availablePiece == null)
                        continue;

                    int availablePieceTypeIndex = (int)availablePiece.PieceType;
                    if (availablePieceTypeIndex < 0 || availablePieceTypeIndex >= usedPieces.Length)
                        continue;

                    if (ReferenceEquals(usedPieces[availablePieceTypeIndex]?.CraftingPiece, availablePiece))
                        remainingMatches--;

                    if (remainingMatches <= 0)
                        return true;
                }

                return false;
            });
            if (!hasCompatibleWeaponDescription)
            {
                failureSummary = "crafted-design-has-no-canonical-weapon-description";
                return false;
            }

            return true;
        }

        private static HashSet<string> GetXmlCompatibleWeaponDescriptionIds(
            MBObjectManager objectManager,
            CraftingTemplate craftingTemplate,
            WeaponDesignElement[] usedPieces)
        {
            var compatibleIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (objectManager == null || craftingTemplate?.WeaponDescriptions == null || usedPieces == null)
                return compatibleIds;

            Dictionary<string, List<string>> availablePieceIdsByDescriptionId =
                GetWeaponDescriptionAvailablePieceIdsByDescriptionId();
            if (availablePieceIdsByDescriptionId == null || availablePieceIdsByDescriptionId.Count == 0)
                return compatibleIds;

            var usedPieceIdsByType = new Dictionary<CraftingPiece.PieceTypes, string>();
            foreach (WeaponDesignElement usedPiece in usedPieces)
            {
                CraftingPiece templatePiece = usedPiece?.CraftingPiece;
                if (templatePiece == null || string.IsNullOrWhiteSpace(templatePiece.StringId))
                    continue;

                usedPieceIdsByType[templatePiece.PieceType] = templatePiece.StringId;
            }

            foreach (WeaponDescription weaponDescription in craftingTemplate.WeaponDescriptions)
            {
                if (weaponDescription == null ||
                    string.IsNullOrWhiteSpace(weaponDescription.StringId) ||
                    !availablePieceIdsByDescriptionId.TryGetValue(weaponDescription.StringId, out List<string> availablePieceIds))
                {
                    continue;
                }

                var availablePieceIdsByType = new Dictionary<CraftingPiece.PieceTypes, HashSet<string>>();
                foreach (string availablePieceId in availablePieceIds)
                {
                    CraftingPiece availablePiece = TryResolveObject<CraftingPiece>(objectManager, availablePieceId);
                    if (availablePiece == null || string.IsNullOrWhiteSpace(availablePiece.StringId))
                        continue;

                    if (!availablePieceIdsByType.TryGetValue(availablePiece.PieceType, out HashSet<string> pieceIdsForType))
                    {
                        pieceIdsForType = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        availablePieceIdsByType[availablePiece.PieceType] = pieceIdsForType;
                    }

                    pieceIdsForType.Add(availablePiece.StringId);
                }

                bool allUsedPiecesCompatible = true;
                foreach (KeyValuePair<CraftingPiece.PieceTypes, string> usedPieceEntry in usedPieceIdsByType)
                {
                    CraftingPiece.PieceTypes pieceType = usedPieceEntry.Key;
                    string usedPieceId = usedPieceEntry.Value;
                    if (!availablePieceIdsByType.TryGetValue(pieceType, out HashSet<string> pieceIdsForType) ||
                        !pieceIdsForType.Contains(usedPieceId))
                    {
                        allUsedPiecesCompatible = false;
                        break;
                    }
                }

                if (allUsedPiecesCompatible)
                    compatibleIds.Add(weaponDescription.StringId);
            }

            return compatibleIds;
        }

        private static Dictionary<string, List<string>> GetWeaponDescriptionAvailablePieceIdsByDescriptionId()
        {
            const string cacheKey = "Native/weapon_descriptions.xml";
            if (WeaponDescriptionAvailablePieceIdsByDescriptionId.TryGetValue(cacheKey, out Dictionary<string, List<string>> cached))
                return cached;

            string xmlPath = ModulePathHelper.GetSiblingModuleDataFilePath("Native", "weapon_descriptions.xml");
            XmlDocument xmlDocument = GetOrLoadXmlDocument(xmlPath);
            if (xmlDocument?.DocumentElement == null)
                return null;

            var descriptionMap = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (XmlNode node in xmlDocument.DocumentElement.ChildNodes)
            {
                if (!string.Equals(node?.Name, "WeaponDescription", StringComparison.Ordinal) || node.Attributes == null)
                    continue;

                string descriptionId = node.Attributes["id"]?.Value;
                if (string.IsNullOrWhiteSpace(descriptionId))
                    continue;

                XmlNode availablePiecesNode = null;
                foreach (XmlNode childNode in node.ChildNodes)
                {
                    if (string.Equals(childNode?.Name, "AvailablePieces", StringComparison.Ordinal))
                    {
                        availablePiecesNode = childNode;
                        break;
                    }
                }

                if (availablePiecesNode == null)
                    continue;

                var availablePieceIds = new List<string>();
                foreach (XmlNode availablePieceNode in availablePiecesNode.ChildNodes)
                {
                    if (!string.Equals(availablePieceNode?.Name, "AvailablePiece", StringComparison.Ordinal) ||
                        availablePieceNode.Attributes == null)
                    {
                        continue;
                    }

                    string pieceId = availablePieceNode.Attributes["id"]?.Value;
                    if (!string.IsNullOrWhiteSpace(pieceId))
                        availablePieceIds.Add(pieceId);
                }

                descriptionMap[descriptionId] = availablePieceIds;
            }

            WeaponDescriptionAvailablePieceIdsByDescriptionId[cacheKey] = descriptionMap;
            return descriptionMap;
        }

        private static WeaponDesignElement[] BuildCraftedWeaponDesignElements(
            MBObjectManager objectManager,
            CraftingTemplate craftingTemplate,
            XmlNode sourceNode,
            out string failureSummary)
        {
            failureSummary = null;
            if (objectManager == null || sourceNode == null)
            {
                failureSummary = "crafted-pieces-input-invalid";
                return null;
            }

            WeaponDesignElement[] usedPieces = CreateEmptyCraftedWeaponDesignElements();
            XmlNode piecesNode = null;
            foreach (XmlNode childNode in sourceNode.ChildNodes)
            {
                if (string.Equals(childNode?.Name, "Pieces", StringComparison.Ordinal))
                {
                    piecesNode = childNode;
                    break;
                }
            }

            if (piecesNode == null)
            {
                failureSummary = "crafted-pieces-node-missing";
                return null;
            }

            foreach (XmlNode pieceNode in piecesNode.ChildNodes)
            {
                if (!string.Equals(pieceNode?.Name, "Piece", StringComparison.Ordinal) || pieceNode.Attributes == null)
                    continue;

                string pieceId = pieceNode.Attributes["id"]?.Value;
                string pieceTypeName = pieceNode.Attributes["Type"]?.Value;
                if (string.IsNullOrWhiteSpace(pieceId) || string.IsNullOrWhiteSpace(pieceTypeName))
                {
                    failureSummary = "crafted-piece-attr-missing";
                    return null;
                }

                CraftingPiece craftingPiece = TryResolveCraftingPieceForTemplate(objectManager, craftingTemplate, pieceId);
                if (craftingPiece == null)
                {
                    failureSummary = "crafted-piece-unresolved:" + pieceId;
                    return null;
                }

                if (!Enum.TryParse(pieceTypeName, out CraftingPiece.PieceTypes pieceType))
                {
                    failureSummary = "crafted-piece-type-unresolved:" + pieceTypeName;
                    return null;
                }

                WeaponDesignElement designElement = WeaponDesignElement.CreateUsablePiece(craftingPiece);
                string scaleFactorText = pieceNode.Attributes["scale_factor"]?.Value;
                if (!string.IsNullOrWhiteSpace(scaleFactorText) && int.TryParse(scaleFactorText, out int scaleFactor))
                    designElement.SetScale(scaleFactor);

                usedPieces[(int)pieceType] = designElement;
            }

            return usedPieces;
        }

        private static WeaponDesignElement[] BuildCraftedWeaponDesignElements(
            MBObjectManager objectManager,
            CraftingTemplate craftingTemplate,
            CraftedWeaponSnapshotMessage craftedWeapon,
            out string failureSummary)
        {
            failureSummary = null;
            if (objectManager == null || craftedWeapon?.Pieces == null || craftedWeapon.Pieces.Count == 0)
            {
                failureSummary = "crafted-snapshot-pieces-missing";
                return null;
            }

            WeaponDesignElement[] usedPieces = CreateEmptyCraftedWeaponDesignElements();
            foreach (CraftedWeaponPieceSnapshotMessage pieceSnapshot in craftedWeapon.Pieces)
            {
                if (pieceSnapshot == null ||
                    string.IsNullOrWhiteSpace(pieceSnapshot.PieceId) ||
                    string.IsNullOrWhiteSpace(pieceSnapshot.PieceType))
                {
                    failureSummary = "crafted-snapshot-piece-attr-missing";
                    return null;
                }

                CraftingPiece craftingPiece = TryResolveCraftingPieceForTemplate(objectManager, craftingTemplate, pieceSnapshot.PieceId);
                if (craftingPiece == null)
                {
                    failureSummary = "crafted-snapshot-piece-unresolved:" + pieceSnapshot.PieceId;
                    return null;
                }

                if (!Enum.TryParse(pieceSnapshot.PieceType, out CraftingPiece.PieceTypes pieceType))
                {
                    failureSummary = "crafted-snapshot-piece-type-unresolved:" + pieceSnapshot.PieceType;
                    return null;
                }

                int pieceTypeIndex = (int)pieceType;
                if (pieceTypeIndex < 0 || pieceTypeIndex >= usedPieces.Length)
                {
                    failureSummary = "crafted-snapshot-piece-type-out-of-range:" + pieceSnapshot.PieceType;
                    return null;
                }

                WeaponDesignElement designElement = WeaponDesignElement.CreateUsablePiece(craftingPiece);
                if (pieceSnapshot.ScalePercentage > 0)
                    designElement.SetScale(pieceSnapshot.ScalePercentage);

                usedPieces[pieceTypeIndex] = designElement;
            }

            return usedPieces;
        }

        private static CraftingPiece TryResolveCraftingPieceForTemplate(
            MBObjectManager objectManager,
            CraftingTemplate craftingTemplate,
            string pieceId)
        {
            if (string.IsNullOrWhiteSpace(pieceId))
                return null;

            if (objectManager == null || craftingTemplate?.Pieces == null)
                return null;

            CraftingPiece templatePiece = craftingTemplate.Pieces
                .FirstOrDefault(piece =>
                    piece != null &&
                    string.Equals(piece.StringId, pieceId, StringComparison.OrdinalIgnoreCase));
            if (templatePiece == null)
                return null;

            CraftingPiece resolvedPiece = TryResolveObject<CraftingPiece>(objectManager, pieceId);
            return ExactCampaignCraftingRuntimeSafetyContract.IsCanonicalCraftingPiece(
                    belongsToTemplate: true,
                    resolvesToSameObject: ReferenceEquals(resolvedPiece, templatePiece),
                    isReady: templatePiece.IsReady,
                    isValid: templatePiece.IsValid)
                ? templatePiece
                : null;
        }

        private static WeaponDesignElement[] CreateEmptyCraftedWeaponDesignElements()
        {
            var usedPieces = new WeaponDesignElement[4];
            for (int pieceTypeIndex = 0; pieceTypeIndex < usedPieces.Length; pieceTypeIndex++)
            {
                usedPieces[pieceTypeIndex] = WeaponDesignElement.GetInvalidPieceForType(
                    (CraftingPiece.PieceTypes)pieceTypeIndex);
            }

            return usedPieces;
        }

        private static TextObject CreateCraftedWeaponName(XmlNode sourceNode, string fallbackId)
        {
            string rawName = sourceNode?.Attributes?["name"]?.InnerText;
            if (!string.IsNullOrWhiteSpace(rawName))
                return new TextObject(rawName);

            return new TextObject("{=!}" + (fallbackId ?? "crafted_weapon"));
        }

        private static TextObject CreateCraftedWeaponName(CraftedWeaponSnapshotMessage craftedWeapon, string fallbackId)
        {
            string rawName = craftedWeapon?.Name;
            if (!string.IsNullOrWhiteSpace(rawName))
            {
                return rawName.StartsWith("{=", StringComparison.Ordinal)
                    ? new TextObject(rawName)
                    : new TextObject("{=!}" + rawName);
            }

            return new TextObject("{=!}" + (fallbackId ?? "crafted_weapon"));
        }

        private static void ApplyCraftedItemMetadata(
            MBObjectManager objectManager,
            ItemObject itemObject,
            XmlNode sourceNode)
        {
            if (objectManager == null || itemObject == null || sourceNode?.Attributes == null)
                return;

            TryMarkItemObjectAsMultiplayerItem(itemObject);

            try
            {
                BasicCultureObject culture = objectManager.ReadObjectReferenceFromXml("culture", typeof(BasicCultureObject), sourceNode) as BasicCultureObject;
                if (culture != null)
                    SetPropertyValue(itemObject, "Culture", culture);
            }
            catch
            {
            }

            try
            {
                MethodInfo calculateEffectiveness = typeof(ItemObject).GetMethod("CalculateEffectiveness", BindingFlags.Instance | BindingFlags.NonPublic);
                if (calculateEffectiveness != null)
                {
                    object effectiveness = calculateEffectiveness.Invoke(itemObject, Array.Empty<object>());
                    if (effectiveness is float effectivenessValue)
                        SetPropertyValue(itemObject, "Effectiveness", effectivenessValue);
                }
            }
            catch
            {
            }

            try
            {
                if (sourceNode.Attributes["value"] != null && int.TryParse(sourceNode.Attributes["value"].Value, out int explicitValue))
                {
                    SetPropertyValue(itemObject, "Value", explicitValue);
                }
                else
                {
                    MethodInfo determineValue = typeof(ItemObject).GetMethod("DetermineValue", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    determineValue?.Invoke(itemObject, Array.Empty<object>());
                }
            }
            catch
            {
            }

            try
            {
                MethodInfo determineCategory = typeof(ItemObject).GetMethod("DetermineItemCategoryForItem", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                determineCategory?.Invoke(itemObject, Array.Empty<object>());
            }
            catch
            {
            }
        }

        private static void ApplyCraftedItemMetadata(
            MBObjectManager objectManager,
            ItemObject itemObject,
            CraftedWeaponSnapshotMessage craftedWeapon)
        {
            if (objectManager == null || itemObject == null || craftedWeapon == null)
                return;

            TryMarkItemObjectAsMultiplayerItem(itemObject);

            try
            {
                BasicCultureObject culture = TryResolveObject<BasicCultureObject>(objectManager, craftedWeapon.CultureId);
                if (culture != null)
                    SetPropertyValue(itemObject, "Culture", culture);
            }
            catch
            {
            }

            try
            {
                MethodInfo calculateEffectiveness = typeof(ItemObject).GetMethod("CalculateEffectiveness", BindingFlags.Instance | BindingFlags.NonPublic);
                if (calculateEffectiveness != null)
                {
                    object effectiveness = calculateEffectiveness.Invoke(itemObject, Array.Empty<object>());
                    if (effectiveness is float effectivenessValue)
                        SetPropertyValue(itemObject, "Effectiveness", effectivenessValue);
                }
            }
            catch
            {
            }

            try
            {
                MethodInfo determineValue = typeof(ItemObject).GetMethod("DetermineValue", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                determineValue?.Invoke(itemObject, Array.Empty<object>());
            }
            catch
            {
            }

            try
            {
                MethodInfo determineCategory = typeof(ItemObject).GetMethod("DetermineItemCategoryForItem", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                determineCategory?.Invoke(itemObject, Array.Empty<object>());
            }
            catch
            {
            }
        }

        private static void TryMarkItemObjectAsMultiplayerItem(ItemObject itemObject)
        {
            if (itemObject == null)
                return;

            try
            {
                SetPropertyValue(itemObject, "MultiplayerItem", true);
            }
            catch
            {
            }
        }

        private static void TryMarkItemObjectAsPlayerCrafted(ref ItemObject itemObject)
        {
            if (itemObject == null)
                return;

            try
            {
                MethodInfo initAsPlayerCraftedItem = typeof(ItemObject).GetMethod(
                    "InitAsPlayerCraftedItem",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                if (initAsPlayerCraftedItem == null)
                    return;

                object[] arguments = { itemObject };
                initAsPlayerCraftedItem.Invoke(null, arguments);
                if (arguments[0] is ItemObject updatedItemObject)
                    itemObject = updatedItemObject;
            }
            catch
            {
            }
        }

        private static void SetPropertyValue(object target, string propertyName, object value)
        {
            if (target == null || string.IsNullOrWhiteSpace(propertyName))
                return;

            PropertyInfo propertyInfo = target.GetType().GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            propertyInfo?.SetValue(target, value);
        }

        private static void EnsureCraftingSupportLoaded(MBObjectManager objectManager)
        {
            if (_craftingSupportLoaded || objectManager == null)
                return;

            int craftingPieceCount = TryGetObjectTypeCount<CraftingPiece>(objectManager);
            int craftingTemplateCount = TryGetObjectTypeCount<CraftingTemplate>(objectManager);
            int weaponDescriptionCount = TryGetObjectTypeCount<WeaponDescription>(objectManager);
            int requiredCraftingPieceCount =
                Bannerlord148CampaignCraftingPieceCount + Bannerlord148MultiplayerCraftingPieceCount;

            _craftingSupportReady =
                craftingPieceCount >= requiredCraftingPieceCount &&
                craftingTemplateCount >= Bannerlord148CraftingTemplateCount &&
                weaponDescriptionCount >= Bannerlord148WeaponDescriptionCount;

            int missingNavalPieces = 0;
            if (CoopCampaignContentRuntime.UsesNavalResources)
            {
                string file = Path.Combine(CoopCampaignContentRuntime.GameRoot, "Modules", "NavalDLC", "ModuleData", "naval_crafting_pieces.xml");
                var document = CoopCampaignContentProfile.ReadXml(file);
                foreach (XmlElement piece in document.SelectNodes("/CraftingPieces/CraftingPiece"))
                    if (TryResolveObject<CraftingPiece>(objectManager, piece.GetAttribute("id")) == null) missingNavalPieces++;
                _craftingSupportReady &= missingNavalPieces == 0;
            }

            _craftingSupportLoaded = true;
            _craftingSupportSummary =
                "PreloadedOnly=true" +
                " Ready=" + _craftingSupportReady +
                " CraftingPieces=" + craftingPieceCount + "/" + requiredCraftingPieceCount +
                " CraftingTemplates=" + craftingTemplateCount + "/" + Bannerlord148CraftingTemplateCount +
                " WeaponDescriptions=" + weaponDescriptionCount + "/" + Bannerlord148WeaponDescriptionCount +
                " MissingNavalCraftingPieces=" + missingNavalPieces;

            ModLogger.Info(
                "ExactCampaignRuntimeItemRegistry: validated preloaded crafted-item support catalogs without mutation. " +
                _craftingSupportSummary);
        }

        private static XmlDocument BuildSingleItemDocument(XmlNode sourceNode)
        {
            var singleItemDocument = new XmlDocument();
            XmlElement root = singleItemDocument.CreateElement("Items");
            singleItemDocument.AppendChild(root);
            XmlNode importedNode = singleItemDocument.ImportNode(sourceNode, deep: true);
            root.AppendChild(importedNode);
            return singleItemDocument;
        }

        private static XmlNode FindItemNodeById(XmlDocument xmlDocument, string itemId)
        {
            if (xmlDocument?.DocumentElement == null || string.IsNullOrWhiteSpace(itemId))
                return null;

            foreach (XmlNode node in xmlDocument.DocumentElement.ChildNodes)
            {
                if (node?.NodeType != XmlNodeType.Element || node.Attributes == null)
                    continue;

                XmlAttribute idAttribute = node.Attributes["id"];
                if (idAttribute == null)
                    continue;

                if (string.Equals(idAttribute.Value, itemId, StringComparison.OrdinalIgnoreCase))
                    return node;
            }

            return null;
        }

        private static CraftedItemDependencySet TryCollectCraftedItemDependencies(XmlNode sourceNode)
        {
            if (sourceNode?.Attributes == null || !string.Equals(sourceNode.Name, "CraftedItem", StringComparison.Ordinal))
                return null;

            var dependencySet = new CraftedItemDependencySet
            {
                TemplateId = sourceNode.Attributes["crafting_template"]?.Value,
                ModifierGroupId = sourceNode.Attributes["modifier_group"]?.Value
            };

            foreach (XmlNode childNode in sourceNode.ChildNodes)
            {
                if (!string.Equals(childNode?.Name, "Pieces", StringComparison.Ordinal))
                    continue;

                foreach (XmlNode pieceNode in childNode.ChildNodes)
                {
                    if (!string.Equals(pieceNode?.Name, "Piece", StringComparison.Ordinal) || pieceNode.Attributes == null)
                        continue;

                    string pieceId = pieceNode.Attributes["id"]?.Value;
                    if (!string.IsNullOrWhiteSpace(pieceId) &&
                        !dependencySet.PieceIds.Contains(pieceId, StringComparer.OrdinalIgnoreCase))
                    {
                        dependencySet.PieceIds.Add(pieceId);
                    }
                }
            }

            return dependencySet;
        }

        private static string BuildCraftedDependencyStatusSuffix(
            MBObjectManager objectManager,
            CraftedItemDependencySet dependencySet)
        {
            if (objectManager == null || dependencySet == null)
                return string.Empty;

            bool templatePresent = TryResolveObject<CraftingTemplate>(objectManager, dependencySet.TemplateId) != null;
            bool modifierPresent = string.IsNullOrWhiteSpace(dependencySet.ModifierGroupId) ||
                TryResolveObject<ItemModifierGroup>(objectManager, dependencySet.ModifierGroupId) != null;
            var pieceStates = new List<string>();
            foreach (string pieceId in dependencySet.PieceIds.OrderBy(id => id, StringComparer.Ordinal))
            {
                bool piecePresent = TryResolveObject<CraftingPiece>(objectManager, pieceId) != null;
                pieceStates.Add(pieceId + "=" + (piecePresent ? "present" : "missing"));
            }

            return
                "/craftingSupport={" + _craftingSupportSummary + "}" +
                "/template:" + (dependencySet.TemplateId ?? "(none)") + "=" + (templatePresent ? "present" : "missing") +
                "/modifier:" + (dependencySet.ModifierGroupId ?? "(none)") + "=" + (modifierPresent ? "present" : "missing") +
                "/pieces:[" + string.Join(", ", pieceStates) + "]";
        }

        private static IEnumerable<string> CollectBattleEquipmentItemIds(BattleRuntimeState runtimeState)
        {
            if (runtimeState?.EntriesById == null)
                yield break;

            foreach (RosterEntryState entry in runtimeState.EntriesById.Values
                .Where(candidate => candidate != null)
                .OrderBy(entry => entry.EntryId, StringComparer.Ordinal))
            {
                foreach (string itemId in EnumerateEntryEquipmentSlots(entry))
                {
                    if (!string.IsNullOrWhiteSpace(itemId))
                        yield return itemId;
                }
            }
        }

        private static List<string> CollectSupportExactItemIds()
        {
            // Do not bulk-register every synthetic `cs_exact_*` item globally.
            // Campaign UI preview chains such as Party/Inventory use the shared
            // item catalog when building CharacterTableau equipment lookups; if
            // we pre-load all exact stand-in horses/armor there, vanilla preview
            // code starts seeing synthetic items like `cs_exact_sumpter_horse`
            // in fresh campaigns before any battle exact-transfer path is active.
            //
            // The runtime registry still loads every exact item that is actually
            // referenced by the current battle snapshot via CollectBattleEquipmentItemIds().
            // Crafted-item dependencies are resolved inside TryRegisterExactCraftedItem(),
            // so keeping this support list empty is the narrowest safe baseline.
            return new List<string>();
        }

        private static IEnumerable<string> EnumerateEntryEquipmentSlots(RosterEntryState entryState)
        {
            if (entryState == null)
                yield break;

            yield return entryState.CombatItem0Id;
            yield return entryState.CombatItem1Id;
            yield return entryState.CombatItem2Id;
            yield return entryState.CombatItem3Id;
            yield return entryState.CombatHeadId;
            yield return entryState.CombatBodyId;
            yield return entryState.CombatLegId;
            yield return entryState.CombatGlovesId;
            yield return entryState.CombatCapeId;
            yield return entryState.CombatHorseId;
            yield return entryState.CombatHorseHarnessId;
        }

        private static ItemObject TryResolveItem(MBObjectManager objectManager, string itemId)
        {
            if (objectManager == null || string.IsNullOrWhiteSpace(itemId))
                return null;

            try
            {
                return objectManager.GetObject<ItemObject>(itemId);
            }
            catch
            {
                return null;
            }
        }

        private static bool IsRuntimeWeaponItemUsable(ItemObject itemObject)
        {
            return itemObject?.WeaponComponent != null &&
                   itemObject.Weapons != null &&
                   itemObject.Weapons.Count > 0;
        }

        private static bool ShouldSkipStandaloneCampaignMaterialization()
        {
            bool isCampaignRuntime = IsCampaignRuntimeActive();
            ExactCampaignCraftingRuntimeDecision decision =
                ExactCampaignCraftingRuntimeSafetyContract.Evaluate(
                    isCampaignRuntime,
                    GameNetwork.IsSessionActive,
                    isPreloadedCatalogReady: true);
            return decision == ExactCampaignCraftingRuntimeDecision.SkipStandaloneCampaign;
        }

        private static bool IsCampaignRuntimeActive()
        {
            const string campaignTypeName = "TaleWorlds.CampaignSystem.Campaign";
            const string campaignAssemblyName = "TaleWorlds.CampaignSystem";

            try
            {
                Type campaignType = Type.GetType(
                    campaignTypeName + ", " + campaignAssemblyName,
                    throwOnError: false);
                if (campaignType == null)
                {
                    campaignType = AppDomain.CurrentDomain.GetAssemblies()
                        .Where(assembly => assembly != null)
                        .Where(assembly => string.Equals(
                            assembly.GetName()?.Name,
                            campaignAssemblyName,
                            StringComparison.Ordinal))
                        .Select(assembly => assembly.GetType(
                            campaignTypeName,
                            throwOnError: false,
                            ignoreCase: false))
                        .FirstOrDefault(type => type != null);
                }

                PropertyInfo currentProperty = campaignType?.GetProperty(
                    "Current",
                    BindingFlags.Public | BindingFlags.Static);
                return currentProperty?.GetValue(null, null) != null;
            }
            catch
            {
                return false;
            }
        }

        private static T TryResolveObject<T>(MBObjectManager objectManager, string objectId)
            where T : MBObjectBase
        {
            if (objectManager == null || string.IsNullOrWhiteSpace(objectId))
                return null;

            try
            {
                return objectManager.GetObject<T>(objectId);
            }
            catch
            {
                return null;
            }
        }

        private static int TryGetItemCount(MBObjectManager objectManager)
        {
            if (objectManager == null)
                return -1;

            try
            {
                return objectManager.GetObjectTypeList<ItemObject>()?.Count ?? -1;
            }
            catch
            {
                return -1;
            }
        }

        private static int TryGetObjectTypeCount<T>(MBObjectManager objectManager)
            where T : MBObjectBase
        {
            if (objectManager == null)
                return -1;

            try
            {
                MBReadOnlyList<T> objects = objectManager.GetObjectTypeList<T>();
                return objects?.Count ?? -1;
            }
            catch
            {
                return -1;
            }
        }
    }
}
