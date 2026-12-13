using System;
using CoopSpectator.GameMode;
using CoopSpectator.Infrastructure;
using CoopSpectator.MissionBehaviors;
using HarmonyLib;
using NetworkMessages.FromServer;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ObjectSystem;

namespace CoopSpectator.Patches
{
    public static class ExactCampaignNetworkObjectBootstrapPatch
    {
        private static readonly object MissionCatalogBootstrapSync = new object();
        private static Mission _missionCatalogBootstrapMission;
        private static bool _missionCatalogBootstrapAttempted;

        public static void Apply(Harmony harmony)
        {
            try
            {
                PatchOnRead(
                    harmony,
                    typeof(CreateAgent),
                    nameof(CreateAgent_OnRead_Prefix),
                    nameof(CreateAgent_OnRead_Postfix));
                PatchOnWrite(harmony, typeof(CreateAgent), nameof(CreateAgent_OnWrite_Prefix));
                PatchOnRead(harmony, typeof(SynchronizeAgentSpawnEquipment), nameof(SynchronizeAgentSpawnEquipment_OnRead_Prefix));
                PatchOnRead(harmony, typeof(CreateAgentVisuals), nameof(CreateAgentVisuals_OnRead_Prefix));
                ModLogger.Info("ExactCampaignNetworkObjectBootstrapPatch: applied CreateAgent OnRead/OnWrite diagnostics and network message OnRead bootstrap prefixes.");
            }
            catch (Exception ex)
            {
                ModLogger.Error("ExactCampaignNetworkObjectBootstrapPatch.Apply failed.", ex);
            }
        }

        private static void PatchOnRead(Harmony harmony, Type targetType, string prefixName, string postfixName = null)
        {
            var target = AccessTools.Method(targetType, "OnRead");
            var prefix = AccessTools.Method(typeof(ExactCampaignNetworkObjectBootstrapPatch), prefixName);
            var postfix = string.IsNullOrWhiteSpace(postfixName)
                ? null
                : AccessTools.Method(typeof(ExactCampaignNetworkObjectBootstrapPatch), postfixName);
            if (target == null || prefix == null || (!string.IsNullOrWhiteSpace(postfixName) && postfix == null))
            {
                ModLogger.Info(
                    "ExactCampaignNetworkObjectBootstrapPatch: target not found. " +
                    "Type=" + (targetType?.FullName ?? "null") +
                    " Prefix=" + prefixName +
                    " Postfix=" + (postfixName ?? "null"));
                return;
            }

            harmony.Patch(
                target,
                prefix: new HarmonyMethod(prefix),
                postfix: postfix != null ? new HarmonyMethod(postfix) : null);
        }

        private static void PatchOnWrite(Harmony harmony, Type targetType, string prefixName)
        {
            var target = AccessTools.Method(targetType, "OnWrite");
            var prefix = AccessTools.Method(typeof(ExactCampaignNetworkObjectBootstrapPatch), prefixName);
            if (target == null || prefix == null)
            {
                ModLogger.Info(
                    "ExactCampaignNetworkObjectBootstrapPatch: OnWrite target not found. " +
                    "Type=" + (targetType?.FullName ?? "null") +
                    " Prefix=" + prefixName);
                return;
            }

            harmony.Patch(target, prefix: new HarmonyMethod(prefix));
        }

        private static void CreateAgent_OnRead_Prefix()
        {
            EnsureLoadedForCurrentMission("CreateAgent.OnRead");
        }

        private static void CreateAgent_OnRead_Postfix(CreateAgent __instance, bool __result)
        {
            try
            {
                if (__instance == null)
                    return;

                CreateAgentItemReferenceSummary.Observe(__instance);
                bool snapshotReady = CoopMissionNetworkBridge.IsClientCurrentBattleSnapshotApplied(out string snapshotReadinessSummary);
                ExactCreateAgentCorridorDiagnostics.ObserveClientCreateAgentOnRead(
                    __instance,
                    __result,
                    snapshotReady,
                    snapshotReadinessSummary,
                    "CreateAgent.OnRead postfix");
            }
            catch (Exception ex)
            {
                ModLogger.Info("ExactCampaignNetworkObjectBootstrapPatch: CreateAgent.OnRead postfix failed open: " + ex.Message);
            }
        }

        private static void CreateAgent_OnWrite_Prefix(CreateAgent __instance)
        {
            try
            {
                ExactCreateAgentCorridorDiagnostics.TrySanitizeServerCreateAgentToServerSpawnBaseline(
                    __instance,
                    out string _);
                CreateAgentItemReferenceSummary.Observe(__instance);
                ExactCreateAgentCorridorDiagnostics.ObserveServerCreateAgentOnWrite(
                    __instance,
                    "CreateAgent.OnWrite prefix");
            }
            catch (Exception ex)
            {
                ModLogger.Info("ExactCampaignNetworkObjectBootstrapPatch: CreateAgent.OnWrite prefix failed open: " + ex.Message);
            }
        }

        private static void SynchronizeAgentSpawnEquipment_OnRead_Prefix()
        {
            EnsureLoadedForCurrentMission("SynchronizeAgentSpawnEquipment.OnRead");
        }

        private static void CreateAgentVisuals_OnRead_Prefix()
        {
            EnsureLoadedForCurrentMission("CreateAgentVisuals.OnRead");
        }

        private static void EnsureLoadedForCurrentMission(string source)
        {
            try
            {
                if (!GameNetwork.IsClient || !GameNetwork.IsSessionActive)
                    return;

                Mission mission = Mission.Current;
                string sceneName = mission?.SceneName;
                if (string.IsNullOrWhiteSpace(sceneName))
                    return;

                // Village scenes (land raids and naval raids) are included: their crews exist from mission start,
                // so CreateAgent is decoded before the battle snapshot loads the campaign catalog, and an item
                // reference that is not registered at decode time becomes an empty slot for the whole battle.
                if (!MissionMultiplayerCoopBattleMode.IsBattleMapSceneName(sceneName) ||
                    !SceneRuntimeClassifier.IsExactCampaignBattleScene(sceneName))
                {
                    return;
                }

                lock (MissionCatalogBootstrapSync)
                {
                    if (!ReferenceEquals(_missionCatalogBootstrapMission, mission))
                    {
                        _missionCatalogBootstrapMission = mission;
                        _missionCatalogBootstrapAttempted = false;
                    }

                    if (_missionCatalogBootstrapAttempted)
                        return;
                }

                bool catalogsReady = ExactCampaignObjectCatalogBootstrap.EnsureLoaded(
                    "client-network-onread:" + source + ":" + sceneName);
                if (!catalogsReady)
                    return;

                lock (MissionCatalogBootstrapSync)
                {
                    if (ReferenceEquals(_missionCatalogBootstrapMission, mission))
                        _missionCatalogBootstrapAttempted = true;
                }
            }
            catch (Exception ex)
            {
                ModLogger.Info(
                    "ExactCampaignNetworkObjectBootstrapPatch: EnsureLoaded failed open. " +
                    "Source=" + source +
                    " Error=" + ex.Message);
            }
        }
    }

    // Bounded production diagnostic: one log line per mission and side, written at mission end, counting
    // which kind of item references CreateAgent carried. Neither log of the 2026-12-12 naked-troops run
    // recorded what the server sent, so the cause could not be closed from logs. The counters only read
    // managed message fields on the agent-creation path and change no game state.
    internal static class CreateAgentItemReferenceSummary
    {
        private const string MirrorItemIdPrefix = "cs_mirror_";
        private static readonly object Sync = new object();
        private static Mission _mission;
        private static string _sceneName = string.Empty;
        private static int _messages;
        private static int _mirror;
        private static int _multiplayer;
        private static int _campaignOnly;
        private static int _empty;
        private static int _itemCountAtFirstMessage = -1;

        internal static void Observe(CreateAgent createAgent)
        {
            if (createAgent == null)
                return;

            try
            {
                Mission mission = Mission.Current;
                if (mission == null)
                    return;

                lock (Sync)
                {
                    if (!ReferenceEquals(_mission, mission))
                    {
                        FlushLocked("mission-change");
                        _mission = mission;
                        _sceneName = mission.SceneName ?? string.Empty;
                        _itemCountAtFirstMessage = TryGetItemCount();
                    }

                    _messages++;
                    MissionEquipment missionEquipment = createAgent.MissionEquipment;
                    for (EquipmentIndex slot = EquipmentIndex.WeaponItemBeginSlot;
                         slot < EquipmentIndex.NumAllWeaponSlots;
                         slot++)
                    {
                        CountLocked(missionEquipment != null ? missionEquipment[slot].Item : null);
                    }

                    Equipment spawnEquipment = createAgent.SpawnEquipment;
                    for (EquipmentIndex slot = EquipmentIndex.NumAllWeaponSlots;
                         slot < EquipmentIndex.NumEquipmentSetSlots;
                         slot++)
                    {
                        CountLocked(spawnEquipment != null ? spawnEquipment[slot].Item : null);
                    }
                }
            }
            catch
            {
                // Diagnostics must never affect message handling.
            }
        }

        internal static void Flush(string source)
        {
            lock (Sync)
            {
                FlushLocked(source);
                _mission = null;
            }
        }

        private static void CountLocked(ItemObject item)
        {
            if (item == null)
                _empty++;
            else if ((item.StringId ?? string.Empty).StartsWith(MirrorItemIdPrefix, StringComparison.Ordinal))
                _mirror++;
            else if (item.MultiplayerItem)
                _multiplayer++;
            else
                _campaignOnly++;
        }

        private static void FlushLocked(string source)
        {
            if (_messages > 0)
            {
                ModLogger.Info(
                    "CreateAgentItemReferenceSummary: " +
                    "Side=" + (GameNetwork.IsServer ? "server-written" : "client-decoded") +
                    " Scene=" + _sceneName +
                    " Messages=" + _messages +
                    " MirrorItems=" + _mirror +
                    " MultiplayerItems=" + _multiplayer +
                    " CampaignOnlyItems=" + _campaignOnly +
                    " EmptySlots=" + _empty +
                    " ItemCountAtFirstMessage=" + _itemCountAtFirstMessage +
                    " Source=" + (source ?? "unknown"));
            }

            _messages = 0;
            _mirror = 0;
            _multiplayer = 0;
            _campaignOnly = 0;
            _empty = 0;
            _itemCountAtFirstMessage = -1;
            _sceneName = string.Empty;
        }

        private static int TryGetItemCount()
        {
            try
            {
                MBObjectManager objectManager = Game.Current?.ObjectManager ?? MBObjectManager.Instance;
                return objectManager?.GetObjectTypeList<ItemObject>()?.Count ?? -1;
            }
            catch
            {
                return -1;
            }
        }
    }
}
