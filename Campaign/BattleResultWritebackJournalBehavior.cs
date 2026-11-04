using System;
using System.Collections.Generic;
using CoopSpectator.Infrastructure;
using TaleWorlds.CampaignSystem;

namespace CoopSpectator.Campaign
{
    public sealed class BattleResultWritebackJournalBehavior : CampaignBehaviorBase
    {
        private readonly object _sync = new object();
        private string _campaignId;
        private List<string> _consumedResultIds = new List<string>();
        private List<string> _abandonedHostBattleInstances = new List<string>();
        private readonly HashSet<string> _abandonedHostBattleInstanceSet = new HashSet<string>(StringComparer.Ordinal);
        private bool _durableAbandonmentLoaded;
        private readonly HashSet<string> _consumedResultIdSet = new HashSet<string>(StringComparer.Ordinal);

        public override void RegisterEvents()
        {
        }

        public override void SyncData(IDataStore dataStore)
        {
            if (dataStore == null)
                return;

            lock (_sync)
            {
                if (dataStore.IsSaving)
                    EnsureCampaignIdLocked();

                dataStore.SyncData("CoopSpectatorBattleResultCampaignId", ref _campaignId);
                dataStore.SyncData("CoopSpectatorConsumedBattleResultIds", ref _consumedResultIds);
                dataStore.SyncData("CoopSpectatorAbandonedHostBattleInstances", ref _abandonedHostBattleInstances);
                if (dataStore.IsLoading) _durableAbandonmentLoaded = false;

                EnsureCampaignIdLocked();
                RebuildJournalLocked();
            }
        }

        public static bool TryGetActiveCampaignId(out string campaignId)
        {
            campaignId = null;
            BattleResultWritebackJournalBehavior behavior = ResolveActiveBehavior();
            if (behavior == null)
                return false;

            lock (behavior._sync)
            {
                behavior.EnsureCampaignIdLocked();
                campaignId = behavior._campaignId;
                return CoopBattleResultCampaignGuardContract.IsValidCampaignId(campaignId);
            }
        }

        public static bool IsConsumed(string resultId)
        {
            if (string.IsNullOrWhiteSpace(resultId))
                return false;

            BattleResultWritebackJournalBehavior behavior = ResolveActiveBehavior();
            if (behavior == null)
                return false;

            lock (behavior._sync)
                return behavior._consumedResultIdSet.Contains(resultId);
        }

        internal static bool IsAbandonedHostBattle(string instance)
        {
            var behavior = ResolveActiveBehavior();
            if (behavior == null || string.IsNullOrEmpty(instance)) return false;
            lock (behavior._sync)
            {
                behavior.EnsureCampaignIdLocked();
                if (!behavior._durableAbandonmentLoaded)
                {
                    behavior._abandonedHostBattleInstances.AddRange(CoopHostBattleAbandonmentJournal.Read(
                        CoopSpectator.Infrastructure.Automation.CoopAutomationRuntimeBridge.ResolveCoopFolderPath(), behavior._campaignId));
                    behavior.RebuildJournalLocked();
                    behavior._durableAbandonmentLoaded = true;
                }
                return behavior._abandonedHostBattleInstanceSet.Contains(instance);
            }
        }

        internal static bool TryAbandonHostBattle(CoopHostBattleIdentity identity)
        {
            var behavior = ResolveActiveBehavior();
            if (behavior == null || identity == null) return false;
            lock (behavior._sync)
            {
                if (behavior._campaignId != identity.CampaignId) return false;
                behavior._abandonedHostBattleInstances.Add(identity.BattleInstanceId);
                behavior.RebuildJournalLocked();
                return behavior._abandonedHostBattleInstanceSet.Contains(identity.BattleInstanceId);
            }
        }

        public static void MarkConsumed(string resultId)
        {
            TryMarkConsumedAfterSuccess(resultId);
        }

        public static bool TryMarkConsumedAfterSuccess(string resultId)
        {
            if (string.IsNullOrWhiteSpace(resultId))
                return false;

            BattleResultWritebackJournalBehavior behavior = ResolveActiveBehavior();
            if (behavior == null)
                return false;

            lock (behavior._sync)
            {
                if (behavior._consumedResultIdSet.Contains(resultId))
                    return true;

                behavior._consumedResultIds.Add(resultId);
                behavior.RebuildJournalLocked();
                return behavior._consumedResultIdSet.Contains(resultId);
            }
        }

        private static BattleResultWritebackJournalBehavior ResolveActiveBehavior()
        {
            TaleWorlds.CampaignSystem.Campaign campaign =
                TaleWorlds.CampaignSystem.Campaign.Current;
            if (campaign == null)
                return null;

            try
            {
                return campaign.GetCampaignBehavior<BattleResultWritebackJournalBehavior>();
            }
            catch
            {
                return null;
            }
        }

        private void EnsureCampaignIdLocked()
        {
            if (!CoopBattleResultCampaignGuardContract.IsValidCampaignId(_campaignId))
                _campaignId = Guid.NewGuid().ToString("N");
        }

        private void RebuildJournalLocked()
        {
            _abandonedHostBattleInstances = CoopBattleResultCampaignGuardContract.NormalizeJournal(
                _abandonedHostBattleInstances).FindAll(CoopBattleResultCampaignGuardContract.IsValidCampaignId);
            _abandonedHostBattleInstanceSet.Clear();
            foreach (string instance in _abandonedHostBattleInstances) _abandonedHostBattleInstanceSet.Add(instance);
            _consumedResultIds = CoopBattleResultCampaignGuardContract.NormalizeJournal(
                _consumedResultIds);

            _consumedResultIdSet.Clear();
            foreach (string resultId in _consumedResultIds)
                _consumedResultIdSet.Add(resultId);
        }
    }
}
