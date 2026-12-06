using System;
using System.Collections.Generic;
using CoopSpectator.GameMode;
using CoopSpectator.Infrastructure;
using CoopSpectator.MissionBehaviors;
using HarmonyLib;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.Patches
{
    public static class ExactCampaignPreSpawnLoadoutPatch
    {
        private static readonly HashSet<string> LoggedEntryIds = new HashSet<string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, bool> EquipmentInjectedByEntryId = new Dictionary<string, bool>(StringComparer.Ordinal);
        private static readonly Dictionary<string, ExactCreateAgentPayloadDiagnosticDecision> PayloadDiagnosticByEntryId =
            new Dictionary<string, ExactCreateAgentPayloadDiagnosticDecision>(StringComparer.Ordinal);
        public static bool IsOperationalOnCurrentProcess { get; private set; }

        public static void Apply(Harmony harmony)
        {
            IsOperationalOnCurrentProcess = false;
            EquipmentInjectedByEntryId.Clear();
            PayloadDiagnosticByEntryId.Clear();
            try
            {
                var target = AccessTools.Method(
                    typeof(Mission),
                    nameof(Mission.SpawnAgent),
                    new[] { typeof(AgentBuildData), typeof(bool), typeof(Equipment), typeof(ItemObject) });
                var prefix = AccessTools.Method(
                    typeof(ExactCampaignPreSpawnLoadoutPatch),
                    nameof(Mission_SpawnAgent_Prefix));
                var postfix = AccessTools.Method(
                    typeof(ExactCampaignPreSpawnLoadoutPatch),
                    nameof(Mission_SpawnAgent_Postfix));
                if (target == null || prefix == null || postfix == null)
                {
                    ModLogger.Info("ExactCampaignPreSpawnLoadoutPatch: Mission.SpawnAgent target not found. Skip.");
                    return;
                }

                harmony.Patch(target, prefix: new HarmonyMethod(prefix), postfix: new HarmonyMethod(postfix));
                IsOperationalOnCurrentProcess = true;
                ModLogger.Info("ExactCampaignPreSpawnLoadoutPatch: prefix/postfix applied to Mission.SpawnAgent.");
            }
            catch (Exception ex)
            {
                IsOperationalOnCurrentProcess = false;
                ModLogger.Error("ExactCampaignPreSpawnLoadoutPatch.Apply failed.", ex);
            }
        }

        private static bool ShouldRunOnCurrentMission()
        {
            Mission mission = Mission.Current;
            if (mission == null)
                return false;

#if COOPSPECTATOR_DEDICATED
            // Coastal scenes share the battle_terrain_ prefix. The owned naval
            // spawner already supplies its complete equipment and ship formation;
            // the land materializer must not reinterpret its campaign origins.
            if (mission.GetMissionBehavior<DedicatedServer.CoopOpenSeaDuelArena>() != null)
                return false;
#endif

            string sceneName = mission.SceneName ?? string.Empty;
            return MissionMultiplayerCoopBattleMode.IsBattleMapSceneName(sceneName) ||
                   SceneRuntimeClassifier.IsExactCampaignArmyMaterializationScene(sceneName);
        }

        private static void Mission_SpawnAgent_Prefix(
            Mission __instance,
            AgentBuildData agentBuildData,
            bool spawnFromAgentVisuals,
            ref Equipment agentSpawnEquipment)
        {
            if (!ExperimentalFeatures.EnableExactCampaignPreSpawnLoadoutInjection ||
                !GameNetwork.IsServer ||
                !ShouldRunOnCurrentMission())
                return;

            if (!(agentBuildData?.AgentOrigin is ExactCampaignSnapshotAgentOrigin exactOrigin))
                return;

            if (string.IsNullOrWhiteSpace(exactOrigin.EntryId))
                return;

            RosterEntryState entryState = BattleSnapshotRuntimeState.GetEntryState(exactOrigin.EntryId);
            if (entryState == null)
                return;

            if (CoopTestBattleOptions.IsCampaignMirrorSnapshot(BattleSnapshotRuntimeState.GetCurrent()))
            {
                EquipmentInjectedByEntryId[exactOrigin.EntryId] =
                    agentBuildData?.AgentOverridenSpawnEquipment != null;
                return;
            }

            bool isPlayerControlledOrigin = ((IAgentOriginBase)exactOrigin).IsUnderPlayersCommand;
            bool contractPlayerControlledOrigin =
                isPlayerControlledOrigin &&
                entryState != null &&
                (entryState.IsHero ||
                 !string.IsNullOrWhiteSpace(entryState.HeroId) ||
                 string.Equals(entryState.OriginalCharacterId, "main_hero", StringComparison.OrdinalIgnoreCase));
            bool useDedicatedSafeStringIdExactEquipmentPath =
                CoopMissionSpawnLogic.UseDedicatedSafeStringIdExactEquipmentPathOnServer();
            ExactCreateAgentServerPreSpawnContractState resolvedContract =
                ExactCreateAgentServerPreSpawnContractResolver.Resolve(
                    entryState,
                    contractPlayerControlledOrigin,
                    (int)exactOrigin.Side,
                    ResolveFormationIndex(entryState, exactOrigin.Side),
                    useDedicatedSafeStringIdExactEquipmentPath);
            ExactTransferSpawnContract exactTransferContract = resolvedContract?.Contract;
            ExactTransferValidationResult exactTransferValidation = resolvedContract?.Validation;
            ExactTransferContractRuntimeCache.RegisterPreSpawnContract(
                exactTransferContract,
                exactTransferValidation,
                "ExactCampaignPreSpawnLoadoutPatch.Mission.SpawnAgent");
            string exactEntryCompatibilitySummary = resolvedContract?.ExactEntryCompatibilitySummary;
            string weaponDecisionReason = resolvedContract?.WeaponDecisionReason;
            string capeDecisionReason = resolvedContract?.CapeDecisionReason;
            bool includeWeapons = resolvedContract?.IncludeWeapons == true;
            bool includeCape = resolvedContract?.IncludeCape == true;
            bool includeArmorVisuals = resolvedContract?.IncludeArmorVisuals == true;
            bool includeMountVisuals = resolvedContract?.IncludeMountVisuals == true;
            bool useContractDrivenPreSpawnPath = resolvedContract?.UseContractDrivenPreSpawnPath == true;
            bool canInjectBodyPropertiesAtCreateAgentTime = resolvedContract?.IncludeBodyProperties == true;
            ExactCreateAgentPayloadDiagnosticDecision payloadDiagnostic =
                resolvedContract?.PayloadDiagnostic ??
                new ExactCreateAgentPayloadDiagnosticDecision
                {
                    IsActive = false,
                    Reason = "resolved-contract-absent",
                    EntryId = exactOrigin.EntryId
                };
            PayloadDiagnosticByEntryId[exactOrigin.EntryId] = payloadDiagnostic;
            bool injectEquipment =
                resolvedContract?.InjectEquipment == true &&
                exactTransferValidation?.IsValid == true;
            Equipment exactEquipment = injectEquipment
                ? BuildPreSpawnEquipment(
                    agentBuildData,
                    agentSpawnEquipment,
                    exactTransferContract,
                    includeWeapons,
                    includeArmorVisuals,
                    includeCape,
                    includeMountVisuals)
                : null;
            EquipmentInjectedByEntryId[exactOrigin.EntryId] = injectEquipment && exactEquipment != null;
            string preSpawnUsageSummary = "not-applied";
            if (exactEquipment != null)
            {
                agentBuildData.Equipment(exactEquipment);
                // A caller-supplied loadout bypasses the engine's selection step.
                // Reapply its slot rules and let SpawnAgent keep the caller's banner.
                if (agentSpawnEquipment != null)
                    agentSpawnEquipment = __instance.DecideAgentSpawnEquipment(agentBuildData, out _);
                if (includeWeapons)
                {
                    TryApplySlotPreservingPreSpawnMissionEquipment(
                        agentBuildData,
                        exactEquipment,
                        entryState,
                        out preSpawnUsageSummary);
                }
            }

            ExactCreateAgentCorridorDiagnostics.ObserveServerPreSpawnPayload(
                exactOrigin,
                entryState,
                exactTransferContract,
                payloadDiagnostic,
                exactEquipment,
                agentBuildData,
                injectEquipment,
                spawnFromAgentVisuals);

            CoopMissionSpawnLogic.TraceServerPreSpawnExactHeroContract(
                exactOrigin,
                entryState,
                exactEquipment,
                injectEquipment,
                includeWeapons,
                includeCape,
                weaponDecisionReason,
                capeDecisionReason,
                spawnFromAgentVisuals,
                ExactTransferContractRuntimeCache.BuildContractSummary(exactOrigin.EntryId) + " " + payloadDiagnostic.ToSummary(),
                ExactTransferContractRuntimeCache.BuildValidationSummary(exactOrigin.EntryId),
                ExactTransferContractRuntimeCache.BuildRuntimeStateSummary(exactOrigin.EntryId));

            BodyProperties bodyProperties = default;
            bool hasBody = canInjectBodyPropertiesAtCreateAgentTime && (useContractDrivenPreSpawnPath
                ? TryResolveContractBodyProperties(exactTransferContract, out bodyProperties)
                : TryResolveEntryBodyProperties(entryState, out bodyProperties));
            if (hasBody)
                agentBuildData.BodyProperties(bodyProperties);

            if (hasBody && HasHeroIdentity(entryState))
            {
                bool isFemale = useContractDrivenPreSpawnPath
                    ? exactTransferContract?.Body?.IsFemale ?? entryState.HeroIsFemale
                    : entryState.HeroIsFemale;
                int? age = useContractDrivenPreSpawnPath
                    ? exactTransferContract?.Body?.Age
                    : entryState.HeroAge > 0.01f
                        ? (int?)Math.Max(1, Math.Min(120, (int)Math.Round(entryState.HeroAge)))
                        : null;
                agentBuildData.IsFemale(isFemale);
                if (age.HasValue)
                {
                    agentBuildData.Age(age.Value);
                }
            }

            if (!LoggedEntryIds.Add(exactOrigin.EntryId))
                return;

            ModLogger.Info(
                "ExactCampaignPreSpawnLoadoutPatch: injected snapshot loadout into Mission.SpawnAgent. " +
                "EntryId=" + exactOrigin.EntryId +
                " TroopId=" + exactOrigin.TroopId +
                " Hero=" + entryState.IsHero +
                " PlayerControlledOrigin=" + isPlayerControlledOrigin +
                " ContractPlayerControlledOrigin=" + contractPlayerControlledOrigin +
                " InjectEquipment=" + (exactEquipment != null) +
                " UseDedicatedSafeStringIdExactEquipmentPath=" + useDedicatedSafeStringIdExactEquipmentPath +
                " IncludeWeapons=" + includeWeapons +
                " WeaponDecision=" + weaponDecisionReason +
                " IncludeCape=" + includeCape +
                " CapeDecision=" + capeDecisionReason +
                " UseContractDrivenPreSpawnPath=" + useContractDrivenPreSpawnPath +
                " " + payloadDiagnostic.ToSummary() +
                " " + ExactTransferContractRuntimeCache.BuildValidationSummary(exactOrigin.EntryId) +
                " " + exactEntryCompatibilitySummary +
                " SpawnFromAgentVisuals=" + spawnFromAgentVisuals +
                " Equipment=" + (exactEquipment != null ? SummarizeEquipment(exactEquipment) : "(native-template)") +
                " InitialWield=" + preSpawnUsageSummary +
                " Body=" + (!bodyProperties.Equals(default(BodyProperties))));
        }

        private static void Mission_SpawnAgent_Postfix(AgentBuildData agentBuildData, bool spawnFromAgentVisuals, Agent __result)
        {
            if (!ExperimentalFeatures.EnableExactCampaignPreSpawnLoadoutInjection ||
                !GameNetwork.IsServer ||
                !ShouldRunOnCurrentMission())
                return;

            if (!(agentBuildData?.AgentOrigin is ExactCampaignSnapshotAgentOrigin exactOrigin))
                return;

            if (string.IsNullOrWhiteSpace(exactOrigin.EntryId))
                return;

            if (!PayloadDiagnosticByEntryId.TryGetValue(exactOrigin.EntryId, out ExactCreateAgentPayloadDiagnosticDecision payloadDiagnostic))
            {
                payloadDiagnostic = new ExactCreateAgentPayloadDiagnosticDecision
                {
                    IsActive = false,
                    Reason = "postfix-no-diagnostic-state",
                    EntryId = exactOrigin.EntryId,
                    TroopId = exactOrigin.TroopId
                };
            }

            CoopMissionSpawnLogic.QueueExactCampaignNativeSpawnedAgentRegistration(
                __result,
                exactOrigin.EntryId,
                exactOrigin.Side,
                "ExactCampaignPreSpawnLoadoutPatch.Mission.SpawnAgent");
            ExactCreateAgentCorridorDiagnostics.ObserveServerSpawnResult(
                exactOrigin,
                payloadDiagnostic,
                agentBuildData,
                __result,
                spawnFromAgentVisuals,
                WasEquipmentInjectedForEntry(exactOrigin.EntryId));
            if (ExperimentalFeatures.EnableVerboseDiagnostics)
            {
                string details =
                    "EntryId=" + exactOrigin.EntryId +
                    " TroopId=" + exactOrigin.TroopId +
                    " AgentIndex=" + (__result?.Index.ToString() ?? "null") +
                    " SpawnFromAgentVisuals=" + spawnFromAgentVisuals +
                    " EquipmentInjected=" + WasEquipmentInjectedForEntry(exactOrigin.EntryId) +
                    " " + payloadDiagnostic.ToSummary();
                ModLogger.Verbose(
                    "ExactCampaignPreSpawnLoadoutPatch: Mission.SpawnAgent result. " +
                    details);
                ExactBattleAgentSpawnTraceBridgeFile.AppendRecord(
                    "pre-spawn-payload-result|" + details);
                ExactBattleRuntimeBundleBridgeFile.AppendContractEvent(
                    "server-pre-spawn-payload-result",
                    details);
            }
        }

        public static bool WasEquipmentInjectedForEntry(string entryId)
        {
            if (string.IsNullOrWhiteSpace(entryId))
                return false;

            return EquipmentInjectedByEntryId.TryGetValue(entryId, out bool injected) && injected;
        }

        private static bool ShouldIncludeWeaponsForPreSpawnInjection(
            ExactCampaignSnapshotAgentOrigin exactOrigin,
            bool isPlayerControlledOrigin,
            RosterEntryState entryState,
            out string exactEntryCompatibilitySummary,
            out string decisionReason)
        {
            exactEntryCompatibilitySummary = "ExactEntryContract=(none)";
            if (exactOrigin == null || entryState == null)
            {
                decisionReason = "entry state unavailable";
                return false;
            }

            bool supportsStrictExactHeroContract = CoopMissionSpawnLogic.EvaluateExactRuntimePreSpawnWeaponInjectionContract(
                entryState,
                out exactEntryCompatibilitySummary,
                out decisionReason);
            if (supportsStrictExactHeroContract)
            {
                if (isPlayerControlledOrigin)
                    decisionReason = "player-controlled strict exact personal hero contract";

                return true;
            }

            // Only strict exact hero entries may carry pre-spawn weapons through Mission.SpawnAgent.
            // Bulk native MP agents must keep weapon injection disabled until their runtime path is
            // proven safe, otherwise CreateAgent / SetWieldedItemIndex can desync the client.
            if (isPlayerControlledOrigin)
            {
                if (!HasExactPersonalHeroIdentity(entryState))
                {
                    decisionReason =
                        "player-controlled origin keeps native template spawn equipment because entry is not an exact personal hero";
                }
                else
                {
                    decisionReason =
                        "player-controlled exact personal hero contract rejected: " +
                        (decisionReason ?? "unknown");
                }
            }

            return false;
        }

        private static bool HasHeroIdentity(RosterEntryState entryState)
        {
            return entryState != null &&
                   (entryState.IsHero ||
                    !string.IsNullOrWhiteSpace(entryState.HeroId) ||
                    !string.IsNullOrWhiteSpace(entryState.HeroRole) ||
                    !string.IsNullOrWhiteSpace(entryState.HeroTemplateId) ||
                    !string.IsNullOrWhiteSpace(entryState.HeroBodyProperties));
        }

        private static bool HasExactPersonalHeroIdentity(RosterEntryState entryState)
        {
            return entryState != null &&
                   (entryState.IsHero ||
                    !string.IsNullOrWhiteSpace(entryState.HeroId) ||
                    string.Equals(entryState.OriginalCharacterId, "main_hero", StringComparison.OrdinalIgnoreCase));
        }

        private static int ResolveFormationIndex(RosterEntryState entryState, BattleSideEnum side)
        {
            return CoopMissionSpawnLogic.ResolveExactCampaignFormationIndex(
                entryState,
                Mission.Current,
                side);
        }

        private static bool TryResolveEntryBodyProperties(
            RosterEntryState entryState,
            out BodyProperties bodyProperties)
        {
            bodyProperties = default;
            if (string.IsNullOrWhiteSpace(entryState?.HeroBodyProperties))
                return false;

            try
            {
                return BodyProperties.FromString(entryState.HeroBodyProperties, out bodyProperties);
            }
            catch
            {
                return false;
            }
        }

        private static bool TryResolveContractBodyProperties(
            ExactTransferSpawnContract contract,
            out BodyProperties bodyProperties)
        {
            bodyProperties = default;
            if (contract?.Body == null || !contract.Body.HasExactBodyProperties)
                return false;

            bodyProperties = contract.Body.BodyProperties;
            return true;
        }

        private static Equipment BuildPreSpawnEquipment(
            AgentBuildData agentBuildData,
            Equipment agentSpawnEquipment,
            ExactTransferSpawnContract exactTransferContract,
            bool includeWeapons,
            bool includeArmorVisuals,
            bool includeCape,
            bool includeMountVisuals)
        {
            bool mountOnlyHybrid =
                !includeWeapons &&
                !includeArmorVisuals &&
                !includeCape &&
                includeMountVisuals;
            if (mountOnlyHybrid)
                return BuildMountOnlyHybridPreSpawnEquipment(agentBuildData, agentSpawnEquipment, exactTransferContract);

            Equipment equipment = exactTransferContract?.Equipment?.SpawnEquipment?.Clone(false);
            if (equipment == null)
                return null;

            if (!includeWeapons)
            {
                equipment[EquipmentIndex.Weapon0] = default(EquipmentElement);
                equipment[EquipmentIndex.Weapon1] = default(EquipmentElement);
                equipment[EquipmentIndex.Weapon2] = default(EquipmentElement);
                equipment[EquipmentIndex.Weapon3] = default(EquipmentElement);
            }

            if (!includeArmorVisuals)
            {
                equipment[EquipmentIndex.Head] = default(EquipmentElement);
                equipment[EquipmentIndex.Body] = default(EquipmentElement);
                equipment[EquipmentIndex.Leg] = default(EquipmentElement);
                equipment[EquipmentIndex.Gloves] = default(EquipmentElement);
            }

            if (!includeCape)
                equipment[EquipmentIndex.Cape] = default(EquipmentElement);

            if (!includeMountVisuals)
            {
                equipment[EquipmentIndex.Horse] = default(EquipmentElement);
                equipment[EquipmentIndex.HorseHarness] = default(EquipmentElement);
            }

            return equipment;
        }

        private static bool TryApplySlotPreservingPreSpawnMissionEquipment(
            AgentBuildData agentBuildData,
            Equipment equipment,
            RosterEntryState entryState,
            out string summary)
        {
            summary = "semantic-initial-wield-unresolved";
            if (agentBuildData == null || equipment == null || entryState == null)
                return false;

            try
            {
                if (!ExactWeaponSlotMaterializationPolicy.TryResolveInitialWield(
                        equipment,
                        entryState,
                        out ExactWeaponSlotResolution resolution))
                {
                    return false;
                }

                MissionEquipment missionEquipment = new MissionEquipment(
                    equipment,
                    agentBuildData.AgentBanner);
                if (!ExactWeaponSlotMaterializationPolicy.TryApplyPreSpawnUsage(
                        missionEquipment,
                        resolution,
                        out string usageSummary))
                {
                    summary = usageSummary;
                    return false;
                }

                agentBuildData.MissionEquipment(missionEquipment);
                summary = resolution.Summary;
                return true;
            }
            catch (Exception ex)
            {
                summary = "pre-spawn-mission-equipment-failed:" + ex.GetType().Name;
                return false;
            }
        }

        private static Equipment BuildMountOnlyHybridPreSpawnEquipment(
            AgentBuildData agentBuildData,
            Equipment agentSpawnEquipment,
            ExactTransferSpawnContract exactTransferContract)
        {
            Equipment baseEquipment = agentSpawnEquipment?.Clone(false) ?? CloneNativePreSpawnEquipment(agentBuildData);
            if (baseEquipment == null)
                return null;

            Equipment exactMountEquipment = exactTransferContract?.Equipment?.SpawnEquipment;
            if (exactMountEquipment == null)
                return null;

            CopyEquipmentSlot(baseEquipment, exactMountEquipment, EquipmentIndex.Horse);
            CopyEquipmentSlot(baseEquipment, exactMountEquipment, EquipmentIndex.HorseHarness);
            return baseEquipment;
        }

        private static Equipment CloneNativePreSpawnEquipment(AgentBuildData agentBuildData)
        {
            try
            {
                if (agentBuildData?.AgentOverridenSpawnEquipment != null)
                    return agentBuildData.AgentOverridenSpawnEquipment.Clone(false);

                BasicCharacterObject character = agentBuildData?.AgentCharacter;
                return character?.FirstBattleEquipment?.Clone(false) ??
                       character?.Equipment?.Clone(false);
            }
            catch
            {
                return null;
            }
        }

        private static void CopyEquipmentSlot(
            Equipment targetEquipment,
            Equipment sourceEquipment,
            EquipmentIndex slot)
        {
            if (targetEquipment == null || sourceEquipment == null)
                return;

            targetEquipment[slot] = sourceEquipment[slot];
        }

        private static string SummarizeEquipment(Equipment equipment)
        {
            if (equipment == null)
                return "(none)";

            var parts = new List<string>();
            AppendEquipmentSummary(parts, equipment, EquipmentIndex.Weapon0, "Item0");
            AppendEquipmentSummary(parts, equipment, EquipmentIndex.Weapon1, "Item1");
            AppendEquipmentSummary(parts, equipment, EquipmentIndex.Weapon2, "Item2");
            AppendEquipmentSummary(parts, equipment, EquipmentIndex.Weapon3, "Item3");
            AppendEquipmentSummary(parts, equipment, EquipmentIndex.Head, "Head");
            AppendEquipmentSummary(parts, equipment, EquipmentIndex.Body, "Body");
            AppendEquipmentSummary(parts, equipment, EquipmentIndex.Leg, "Leg");
            AppendEquipmentSummary(parts, equipment, EquipmentIndex.Gloves, "Gloves");
            AppendEquipmentSummary(parts, equipment, EquipmentIndex.Cape, "Cape");
            AppendEquipmentSummary(parts, equipment, EquipmentIndex.Horse, "Horse");
            AppendEquipmentSummary(parts, equipment, EquipmentIndex.HorseHarness, "HorseHarness");
            return parts.Count > 0 ? string.Join(", ", parts) : "(empty)";
        }

        private static void AppendEquipmentSummary(
            List<string> parts,
            Equipment equipment,
            EquipmentIndex slot,
            string label)
        {
            EquipmentElement element = equipment[slot];
            if (element.IsEmpty || element.Item == null)
                return;

            parts.Add(label + "=" + element.Item.StringId);
        }
    }
}
