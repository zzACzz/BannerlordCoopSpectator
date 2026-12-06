using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Xml;

namespace CoopSpectator.Infrastructure
{
    public enum ExactCampaignCraftingRuntimeDecision
    {
        SkipStandaloneCampaign = 0,
        UsePreloadedCatalog = 1,
        RejectUnavailableCatalog = 2
    }

    public static class ExactCampaignCraftingRuntimeSafetyContract
    {
        public static ExactCampaignCraftingRuntimeDecision Evaluate(
            bool isCampaignRuntime,
            bool isNetworkSessionActive,
            bool isPreloadedCatalogReady)
        {
            if (isCampaignRuntime && !isNetworkSessionActive)
                return ExactCampaignCraftingRuntimeDecision.SkipStandaloneCampaign;

            return isPreloadedCatalogReady
                ? ExactCampaignCraftingRuntimeDecision.UsePreloadedCatalog
                : ExactCampaignCraftingRuntimeDecision.RejectUnavailableCatalog;
        }

        public static bool IsCanonicalCraftingPiece(
            bool belongsToTemplate,
            bool resolvesToSameObject,
            bool isReady,
            bool isValid)
        {
            return belongsToTemplate && resolvesToSameObject && isReady && isValid;
        }

        public static bool ShouldAllowCampaignSmithyPieceSelection(
            bool isCampaignSmithy,
            bool belongsToTemplate,
            bool resolvesToSameObject,
            bool isReady,
            bool isValid)
        {
            return !isCampaignSmithy || IsCanonicalCraftingPiece(
                belongsToTemplate,
                resolvesToSameObject,
                isReady,
                isValid);
        }

        public static bool ShouldRetryRejectedCraftedMirror(bool wasRejected)
        {
            return !wasRejected;
        }

        public static bool ShouldUseSafeWeaponSlotFallback(bool craftedMirrorResolved)
        {
            return !craftedMirrorResolved;
        }
    }

    public sealed class ExactCampaignItemCatalogSelection
    {
        public ExactCampaignItemCatalogSelection(
            XmlDocument document,
            int candidateCount,
            int selectedCount,
            int skippedExistingCount,
            int skippedDuplicateCount,
            int skippedInvalidCount,
            int skippedCampaignStoryBannerCount)
        {
            Document = document;
            CandidateCount = candidateCount;
            SelectedCount = selectedCount;
            SkippedExistingCount = skippedExistingCount;
            SkippedDuplicateCount = skippedDuplicateCount;
            SkippedInvalidCount = skippedInvalidCount;
            SkippedCampaignStoryBannerCount = skippedCampaignStoryBannerCount;
        }

        public XmlDocument Document { get; }

        public int CandidateCount { get; }

        public int SelectedCount { get; }

        public int SkippedExistingCount { get; }

        public int SkippedDuplicateCount { get; }

        public int SkippedInvalidCount { get; }
        public int SkippedCampaignStoryBannerCount { get; }
    }

    public static class ExactCampaignItemCatalogLoadPolicy
    {
        private static readonly HashSet<string> CampaignStoryBannerItemIds =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "dragon_banner",
                "dragon_banner_center",
                "dragon_banner_dragonhead",
                "dragon_banner_handle"
            };

        public static ExactCampaignItemCatalogSelection SelectMissingItems(
            XmlDocument mergedItemsDocument,
            Func<string, bool> isItemAlreadyLoaded,
            bool excludeCampaignStoryBannerItems = false)
        {
            var selectedDocument = new XmlDocument();
            XmlElement selectedRoot = selectedDocument.CreateElement("Items");
            selectedDocument.AppendChild(selectedRoot);

            int candidateCount = 0;
            int selectedCount = 0;
            int skippedExistingCount = 0;
            int skippedDuplicateCount = 0;
            int skippedInvalidCount = 0;
            int skippedCampaignStoryBannerCount = 0;
            var observedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            XmlElement sourceRoot = mergedItemsDocument?.DocumentElement;
            if (sourceRoot == null ||
                !string.Equals(sourceRoot.Name, "Items", StringComparison.Ordinal))
            {
                return new ExactCampaignItemCatalogSelection(
                    selectedDocument,
                    candidateCount,
                    selectedCount,
                    skippedExistingCount,
                    skippedDuplicateCount,
                    skippedInvalidCount,
                    skippedCampaignStoryBannerCount);
            }

            foreach (XmlNode sourceNode in sourceRoot.ChildNodes)
            {
                if (!(sourceNode is XmlElement sourceElement) ||
                    (!string.Equals(sourceElement.Name, "Item", StringComparison.Ordinal) &&
                     !string.Equals(sourceElement.Name, "CraftedItem", StringComparison.Ordinal)))
                {
                    continue;
                }

                candidateCount++;
                string itemId = sourceElement.GetAttribute("id")?.Trim();
                if (string.IsNullOrWhiteSpace(itemId))
                {
                    skippedInvalidCount++;
                    continue;
                }

                if (!observedIds.Add(itemId))
                {
                    skippedDuplicateCount++;
                    continue;
                }

                if (excludeCampaignStoryBannerItems && CampaignStoryBannerItemIds.Contains(itemId))
                {
                    skippedCampaignStoryBannerCount++;
                    continue;
                }

                if (isItemAlreadyLoaded != null && isItemAlreadyLoaded(itemId))
                {
                    skippedExistingCount++;
                    continue;
                }

                selectedRoot.AppendChild(selectedDocument.ImportNode(sourceElement, deep: true));
                selectedCount++;
            }

            return new ExactCampaignItemCatalogSelection(
                selectedDocument,
                candidateCount,
                selectedCount,
                skippedExistingCount,
                skippedDuplicateCount,
                skippedInvalidCount,
                skippedCampaignStoryBannerCount);
        }

        public static bool TryComputeNetworkIdentityDigest(
            IEnumerable<KeyValuePair<uint, string>> entries,
            out string digest)
        {
            digest = null;
            if (entries == null)
                return false;

            var names = new HashSet<string>(StringComparer.Ordinal);
            var sorted = new SortedDictionary<uint, string>();
            foreach (KeyValuePair<uint, string> entry in entries)
            {
                if (entry.Key == 0 || string.IsNullOrWhiteSpace(entry.Value) ||
                    sorted.ContainsKey(entry.Key) || !names.Add(entry.Value))
                    return false;

                sorted.Add(entry.Key, entry.Value);
            }

            if (sorted.Count == 0)
                return false;

            try
            {
                // BinaryWriter writes fixed-width IDs and length-prefixed UTF-8 names.
                using (var bytes = new MemoryStream())
                {
                    using (var writer = new BinaryWriter(bytes, new UTF8Encoding(false, true), leaveOpen: true))
                    {
                        writer.Write(sorted.Count);
                        foreach (KeyValuePair<uint, string> entry in sorted)
                        {
                            writer.Write(entry.Key);
                            writer.Write(entry.Value);
                        }
                    }

                    bytes.Position = 0;
                    using (SHA256 hash = SHA256.Create())
                        digest = BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
                }

                return true;
            }
            catch (EncoderFallbackException)
            {
                return false;
            }
        }
    }
}
