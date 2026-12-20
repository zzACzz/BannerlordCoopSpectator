using System;
using System.Collections.Generic;
using System.Linq;
using CoopSpectator.Network.Messages;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ObjectSystem;

namespace CoopSpectator.Infrastructure
{
    public sealed class BattleSnapshotProjectionState
    {
        public BattleSnapshotMessage Snapshot { get; set; }
        public List<BattleSideProjectionState> Sides { get; set; } = new List<BattleSideProjectionState>();
        public Dictionary<string, BattleSideProjectionState> SidesByKey { get; set; } = new Dictionary<string, BattleSideProjectionState>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, BattlePartyProjectionState> PartiesById { get; set; } = new Dictionary<string, BattlePartyProjectionState>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, BattleRosterEntryProjectionState> EntriesById { get; set; } = new Dictionary<string, BattleRosterEntryProjectionState>(StringComparer.OrdinalIgnoreCase);
        public List<string> FlatTroopIds { get; set; } = new List<string>();
    }

    public sealed class BattleRuntimeState
    {
        public BattleSnapshotMessage Snapshot { get; set; }
        public int BattleSizeBudget { get; set; }
        public int RequestedBattleSize { get; set; }
        public int ResolvedBattleSize { get; set; }
        public bool RemoveCorpsesImmediately { get; set; }
        public bool CullRiderlessMounts { get; set; }
        public bool NavalCrewMorale { get; set; }
        public int ReinforcementWaveCount { get; set; }
        public string BattleSizeBudgetSource { get; set; }
        public float PlayerTroopsReceivedDamageMultiplier { get; set; } = 1f;
        public BattleScenarioContextMessage ScenarioContext { get; set; }
        public List<BattleSideState> Sides { get; set; } = new List<BattleSideState>();
        public Dictionary<string, BattleSideState> SidesByKey { get; set; } = new Dictionary<string, BattleSideState>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, BattlePartyState> PartiesById { get; set; } = new Dictionary<string, BattlePartyState>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, RosterEntryState> EntriesById { get; set; } = new Dictionary<string, RosterEntryState>(StringComparer.OrdinalIgnoreCase);
        public List<string> FlatTroopIds { get; set; } = new List<string>();
    }

    public sealed class BattleSideState
    {
        public string SideId { get; set; }
        public string SideText { get; set; }
        public string CanonicalSideKey { get; set; }
        public string LeaderPartyId { get; set; }
        public string CultureId { get; set; }
        public uint Color { get; set; }
        public uint Color2 { get; set; }
        public string BannerCode { get; set; }
        public string AppearanceSource { get; set; }
        public float SideMorale { get; set; }
        public bool IsPlayerSide { get; set; }
        public int TotalManCount { get; set; }
        public List<string> MissionReadyEntryOrder { get; set; } = new List<string>();
        public List<BattlePartyState> Parties { get; set; } = new List<BattlePartyState>();
        public List<RosterEntryState> Entries { get; set; } = new List<RosterEntryState>();
        public List<string> TroopIds { get; set; } = new List<string>();
    }

    public sealed class BattlePartyState
    {
        public string PartyId { get; set; }
        public string PartyName { get; set; }
        public string SideId { get; set; }
        public string CombatGroupId { get; set; }
        public bool IsMainParty { get; set; }
        public bool HasMobileParty { get; set; }
        public int TotalManCount { get; set; }
        public BattlePartyModifierState Modifiers { get; set; } = new BattlePartyModifierState();
        public List<RosterEntryState> Entries { get; set; } = new List<RosterEntryState>();
        public List<string> TroopIds { get; set; } = new List<string>();
    }

    public sealed class BattlePartyModifierState
    {
        public string LeaderHeroId { get; set; }
        public string OwnerHeroId { get; set; }
        public string ScoutHeroId { get; set; }
        public string QuartermasterHeroId { get; set; }
        public string EngineerHeroId { get; set; }
        public string SurgeonHeroId { get; set; }
        public bool LeaderKingdomHasFraternalFleetDoctrine { get; set; }
        public float Morale { get; set; }
        public float RecentEventsMorale { get; set; }
        public float MoraleChange { get; set; }
        public int ContributionToBattle { get; set; }
        public int LeaderLeadershipSkill { get; set; }
        public int LeaderTacticsSkill { get; set; }
        public int ScoutScoutingSkill { get; set; }
        public int QuartermasterStewardSkill { get; set; }
        public int EngineerEngineeringSkill { get; set; }
        public int LeaderMedicineSkill { get; set; }
        public int SurgeonMedicineSkill { get; set; }
        public int SurvivalMedicineSkill { get; set; }
        public List<string> PartyLeaderPerkIds { get; set; } = new List<string>();
        public List<string> ArmyCommanderPerkIds { get; set; } = new List<string>();
        public List<string> CaptainPerkIds { get; set; } = new List<string>();
        public List<string> ScoutPerkIds { get; set; } = new List<string>();
        public List<string> QuartermasterPerkIds { get; set; } = new List<string>();
        public List<string> EngineerPerkIds { get; set; } = new List<string>();
        public List<string> SurgeonPerkIds { get; set; } = new List<string>();
    }

    public sealed class RosterEntryState
    {
        public string EntryId { get; set; }
        public string SideId { get; set; }
        public string PartyId { get; set; }
        public string CharacterId { get; set; }
        public string OriginalCharacterId { get; set; }
        public string CampaignFormationClass { get; set; }
        public string SpawnTemplateId { get; set; }
        public string TroopName { get; set; }
        public string CultureId { get; set; }
        public string HeroId { get; set; }
        public string HeroRole { get; set; }
        public string HeroOccupationId { get; set; }
        public string HeroClanId { get; set; }
        public string HeroTemplateId { get; set; }
        public string HeroBodyProperties { get; set; }
        public int HeroLevel { get; set; }
        public float HeroAge { get; set; }
        public bool HeroIsFemale { get; set; }
        public int CharacterLevel { get; set; }
        public float HeroTotalArmorSum { get; set; }
        public bool IsPlayerCharacter { get; set; }
        public bool IsPlayerClanHero { get; set; }
        public bool HeroCanDieInBattle { get; set; } = true;
        public bool ForceUnconscious { get; set; }
        public int Count { get; set; }
        public int WoundedCount { get; set; }
        public bool IsHero { get; set; }
        public bool IsMounted { get; set; }
        public bool IsRanged { get; set; }
        public bool HasShield { get; set; }
        public bool HasThrown { get; set; }
        public int AttributeVigor { get; set; }
        public int AttributeControl { get; set; }
        public int AttributeEndurance { get; set; }
        public int SkillOneHanded { get; set; }
        public int SkillTwoHanded { get; set; }
        public int SkillPolearm { get; set; }
        public int SkillBow { get; set; }
        public int SkillCrossbow { get; set; }
        public int SkillThrowing { get; set; }
        public int SkillRiding { get; set; }
        public int SkillAthletics { get; set; }
        public int SkillRoguery { get; set; }
        public int SkillMariner { get; set; }
        public int SkillShipmaster { get; set; }
        public bool IsMariner { get; set; }
        public int BaseHitPoints { get; set; }
        public int CurrentHitPoints { get; set; }
        public List<string> PerkIds { get; set; } = new List<string>();
        public List<CaptainPerkEffectSnapshotMessage> CaptainPerkEffects { get; set; } = new List<CaptainPerkEffectSnapshotMessage>();
        public string CombatItem0Id { get; set; }
        public int? CombatItem0Amount { get; set; }
        public string CombatItem0CraftedWeaponKey { get; set; }
        public string CombatItem0ModifierId { get; set; }
        public string CombatItem1Id { get; set; }
        public int? CombatItem1Amount { get; set; }
        public string CombatItem1CraftedWeaponKey { get; set; }
        public string CombatItem1ModifierId { get; set; }
        public string CombatItem2Id { get; set; }
        public int? CombatItem2Amount { get; set; }
        public string CombatItem2CraftedWeaponKey { get; set; }
        public string CombatItem2ModifierId { get; set; }
        public string CombatItem3Id { get; set; }
        public int? CombatItem3Amount { get; set; }
        public string CombatItem3CraftedWeaponKey { get; set; }
        public string CombatItem3ModifierId { get; set; }
        public string CombatHeadId { get; set; }
        public string CombatBodyId { get; set; }
        public string CombatLegId { get; set; }
        public string CombatGlovesId { get; set; }
        public string CombatCapeId { get; set; }
        public string CombatHorseId { get; set; }
        public string CombatHorseHarnessId { get; set; }
        public bool ServerCreateContractResolved { get; set; }
        public bool ServerCreateUseStringIdExactEquipmentPath { get; set; }
        public bool ServerCreateInjectEquipment { get; set; }
        public bool ServerCreatePreSpawnIncludesWeapons { get; set; }
        public bool ServerCreatePreSpawnIncludesArmorVisuals { get; set; }
        public bool ServerCreatePreSpawnIncludesCapeVisual { get; set; }
        public bool ServerCreatePreSpawnIncludesMountVisuals { get; set; }
        public bool ServerCreatePayloadDiagnosticActive { get; set; }
        public string ServerCreateRequestedProfile { get; set; }
        public string ServerCreateEffectiveProfile { get; set; }
        public int Tier { get; set; }
    }

    public sealed class BattleSideProjectionState
    {
        public string SideId { get; set; }
        public string SideText { get; set; }
        public string CanonicalSideKey { get; set; }
        public string LeaderPartyId { get; set; }
        public string CultureId { get; set; }
        public uint Color { get; set; }
        public uint Color2 { get; set; }
        public string BannerCode { get; set; }
        public string AppearanceSource { get; set; }
        public float SideMorale { get; set; }
        public bool IsPlayerSide { get; set; }
        public int TotalManCount { get; set; }
        public List<string> MissionReadyEntryOrder { get; set; } = new List<string>();
        public List<BattlePartyProjectionState> Parties { get; set; } = new List<BattlePartyProjectionState>();
        public List<BattleRosterEntryProjectionState> Entries { get; set; } = new List<BattleRosterEntryProjectionState>();
        public List<string> TroopIds { get; set; } = new List<string>();
    }

    public sealed class BattlePartyProjectionState
    {
        public string PartyId { get; set; }
        public string PartyName { get; set; }
        public string SideId { get; set; }
        public string CombatGroupId { get; set; }
        public bool IsMainParty { get; set; }
        public bool HasMobileParty { get; set; }
        public int TotalManCount { get; set; }
        public BattlePartyModifierProjectionState Modifiers { get; set; } = new BattlePartyModifierProjectionState();
        public List<BattleRosterEntryProjectionState> Entries { get; set; } = new List<BattleRosterEntryProjectionState>();
        public List<string> TroopIds { get; set; } = new List<string>();
    }

    public sealed class BattlePartyModifierProjectionState
    {
        public string LeaderHeroId { get; set; }
        public string OwnerHeroId { get; set; }
        public string ScoutHeroId { get; set; }
        public string QuartermasterHeroId { get; set; }
        public string EngineerHeroId { get; set; }
        public string SurgeonHeroId { get; set; }
        public bool LeaderKingdomHasFraternalFleetDoctrine { get; set; }
        public float Morale { get; set; }
        public float RecentEventsMorale { get; set; }
        public float MoraleChange { get; set; }
        public int ContributionToBattle { get; set; }
        public int LeaderLeadershipSkill { get; set; }
        public int LeaderTacticsSkill { get; set; }
        public int ScoutScoutingSkill { get; set; }
        public int QuartermasterStewardSkill { get; set; }
        public int EngineerEngineeringSkill { get; set; }
        public int LeaderMedicineSkill { get; set; }
        public int SurgeonMedicineSkill { get; set; }
        public int SurvivalMedicineSkill { get; set; }
        public List<string> PartyLeaderPerkIds { get; set; } = new List<string>();
        public List<string> ArmyCommanderPerkIds { get; set; } = new List<string>();
        public List<string> CaptainPerkIds { get; set; } = new List<string>();
        public List<string> ScoutPerkIds { get; set; } = new List<string>();
        public List<string> QuartermasterPerkIds { get; set; } = new List<string>();
        public List<string> EngineerPerkIds { get; set; } = new List<string>();
        public List<string> SurgeonPerkIds { get; set; } = new List<string>();
    }

    public sealed class BattleRosterEntryProjectionState
    {
        public string EntryId { get; set; }
        public string SideId { get; set; }
        public string PartyId { get; set; }
        public string CharacterId { get; set; }
        public string OriginalCharacterId { get; set; }
        public string CampaignFormationClass { get; set; }
        public string SpawnTemplateId { get; set; }
        public string TroopName { get; set; }
        public string CultureId { get; set; }
        public string HeroId { get; set; }
        public string HeroRole { get; set; }
        public string HeroOccupationId { get; set; }
        public string HeroClanId { get; set; }
        public string HeroTemplateId { get; set; }
        public string HeroBodyProperties { get; set; }
        public int HeroLevel { get; set; }
        public float HeroAge { get; set; }
        public bool HeroIsFemale { get; set; }
        public int CharacterLevel { get; set; }
        public float HeroTotalArmorSum { get; set; }
        public bool IsPlayerCharacter { get; set; }
        public bool IsPlayerClanHero { get; set; }
        public bool HeroCanDieInBattle { get; set; } = true;
        public bool ForceUnconscious { get; set; }
        public int Count { get; set; }
        public int WoundedCount { get; set; }
        public bool IsHero { get; set; }
        public bool IsMounted { get; set; }
        public bool IsRanged { get; set; }
        public bool HasShield { get; set; }
        public bool HasThrown { get; set; }
        public int AttributeVigor { get; set; }
        public int AttributeControl { get; set; }
        public int AttributeEndurance { get; set; }
        public int SkillOneHanded { get; set; }
        public int SkillTwoHanded { get; set; }
        public int SkillPolearm { get; set; }
        public int SkillBow { get; set; }
        public int SkillCrossbow { get; set; }
        public int SkillThrowing { get; set; }
        public int SkillRiding { get; set; }
        public int SkillAthletics { get; set; }
        public int SkillRoguery { get; set; }
        public int SkillMariner { get; set; }
        public int SkillShipmaster { get; set; }
        public bool IsMariner { get; set; }
        public int BaseHitPoints { get; set; }
        public int CurrentHitPoints { get; set; }
        public List<string> PerkIds { get; set; } = new List<string>();
        public List<CaptainPerkEffectSnapshotMessage> CaptainPerkEffects { get; set; } = new List<CaptainPerkEffectSnapshotMessage>();
        public string CombatItem0Id { get; set; }
        public int? CombatItem0Amount { get; set; }
        public string CombatItem0CraftedWeaponKey { get; set; }
        public string CombatItem0ModifierId { get; set; }
        public string CombatItem1Id { get; set; }
        public int? CombatItem1Amount { get; set; }
        public string CombatItem1CraftedWeaponKey { get; set; }
        public string CombatItem1ModifierId { get; set; }
        public string CombatItem2Id { get; set; }
        public int? CombatItem2Amount { get; set; }
        public string CombatItem2CraftedWeaponKey { get; set; }
        public string CombatItem2ModifierId { get; set; }
        public string CombatItem3Id { get; set; }
        public int? CombatItem3Amount { get; set; }
        public string CombatItem3CraftedWeaponKey { get; set; }
        public string CombatItem3ModifierId { get; set; }
        public string CombatHeadId { get; set; }
        public string CombatBodyId { get; set; }
        public string CombatLegId { get; set; }
        public string CombatGlovesId { get; set; }
        public string CombatCapeId { get; set; }
        public string CombatHorseId { get; set; }
        public string CombatHorseHarnessId { get; set; }
        public bool ServerCreateContractResolved { get; set; }
        public bool ServerCreateUseStringIdExactEquipmentPath { get; set; }
        public bool ServerCreateInjectEquipment { get; set; }
        public bool ServerCreatePreSpawnIncludesWeapons { get; set; }
        public bool ServerCreatePreSpawnIncludesArmorVisuals { get; set; }
        public bool ServerCreatePreSpawnIncludesCapeVisual { get; set; }
        public bool ServerCreatePreSpawnIncludesMountVisuals { get; set; }
        public bool ServerCreatePayloadDiagnosticActive { get; set; }
        public string ServerCreateRequestedProfile { get; set; }
        public string ServerCreateEffectiveProfile { get; set; }
        public int Tier { get; set; }
    }

    public static class BattleSnapshotRuntimeState
    {
        private static readonly object Sync = new object();
        private static readonly HashSet<string> LoggedMissionSafeFallbackEntryIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> LoggedSelectionDisplayNameResolutionKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static BattleSnapshotMessage _current;
        private static BattleSnapshotProjectionState _projection;
        private static BattleRuntimeState _state;
        private static string _source;
        private static DateTime _updatedUtc;

        public static void SetCurrent(BattleSnapshotMessage snapshot, string source)
        {
            if (snapshot?.Sides == null || snapshot.Sides.Count == 0)
                return;

            BattleRuntimeState runtimeState;
            lock (Sync)
            {
                _current = snapshot;
                _projection = BuildProjection(snapshot);
                _state = BuildState(_projection);
                LoggedMissionSafeFallbackEntryIds.Clear();
                LoggedSelectionDisplayNameResolutionKeys.Clear();
                runtimeState = _state;
                _source = source ?? "unknown";
                _updatedUtc = DateTime.UtcNow;
            }

            ExactCampaignObjectCatalogBootstrap.EnsureLoaded("battle-snapshot-runtime:" + (_source ?? "unknown"));
            ExactCampaignRuntimeItemRegistry.EnsureLoadedFromState(runtimeState, _source);
            ExactCampaignRuntimeObjectRegistry.SyncFromState(runtimeState, _source);

            int annotatedServerCreateContractEntries = 0;
            if (GameNetwork.IsServer &&
                TryAnnotateDedicatedServerCreateTimeContracts(
                    snapshot,
                    _projection,
                    runtimeState,
                    _source,
                    out annotatedServerCreateContractEntries))
            {
                lock (Sync)
                {
                    _updatedUtc = DateTime.UtcNow;
                }
            }

            int snapshotServerCreateResolvedEntries = CountSnapshotEntriesWithResolvedServerCreateContract(snapshot);
            int projectionServerCreateResolvedEntries = CountProjectionEntriesWithResolvedServerCreateContract(_projection);
            int runtimeServerCreateResolvedEntries = CountRuntimeEntriesWithResolvedServerCreateContract(runtimeState);

            ModLogger.Info(
                "BattleSnapshotRuntimeState: snapshot updated. " +
                "Source=" + (_source ?? "unknown") +
                " Sides=" + (snapshot.Sides?.Count ?? 0) +
                " Entries=" + (_projection?.EntriesById?.Count ?? 0) +
                " ServerCreateContractAnnotated=" + annotatedServerCreateContractEntries +
                " SnapshotServerCreateResolved=" + snapshotServerCreateResolvedEntries +
                " ProjectionServerCreateResolved=" + projectionServerCreateResolvedEntries +
                " RuntimeServerCreateResolved=" + runtimeServerCreateResolvedEntries +
                " BattleId=" + (snapshot.BattleId ?? "null"));

            if (ExperimentalFeatures.EnableBattleSelectionDisplayNameDiagnostics)
                LogSelectionDisplayNameSnapshot(runtimeState, _source);
        }

        public static BattleSnapshotMessage GetCurrent()
        {
            lock (Sync)
            {
                return _current;
            }
        }

        public static string GetSource()
        {
            lock (Sync)
            {
                return _source;
            }
        }

        public static DateTime GetUpdatedUtc()
        {
            lock (Sync)
            {
                return _updatedUtc;
            }
        }

        public static BattleSnapshotProjectionState GetProjection()
        {
            lock (Sync)
            {
                return _projection;
            }
        }

        public static BattleRuntimeState GetState()
        {
            lock (Sync)
            {
                return _state;
            }
        }

        public static void ApplyResolvedBattleSize(
            int requestedBattleSize,
            int resolvedBattleSize,
            string source)
        {
            requestedBattleSize = Math.Max(1, requestedBattleSize);
            resolvedBattleSize = Math.Max(1, resolvedBattleSize);

            lock (Sync)
            {
                if (_current != null)
                {
                    _current.RequestedBattleSize = requestedBattleSize;
                    _current.ResolvedBattleSize = resolvedBattleSize;
                    _current.BattleSizeBudget = resolvedBattleSize;
                    _current.BattleSizeBudgetSource = source ?? _current.BattleSizeBudgetSource;
                }

                if (_state != null)
                {
                    _state.RequestedBattleSize = requestedBattleSize;
                    _state.ResolvedBattleSize = resolvedBattleSize;
                    _state.BattleSizeBudget = resolvedBattleSize;
                    _state.BattleSizeBudgetSource = source ?? _state.BattleSizeBudgetSource;
                }

                _updatedUtc = DateTime.UtcNow;
            }
        }

        public static BattleScenarioContextMessage GetScenarioContext()
        {
            lock (Sync)
            {
                return _state?.ScenarioContext ?? _current?.ScenarioContext;
            }
        }

        public static BattleSideState GetSideState(string canonicalSideKey)
        {
            if (string.IsNullOrWhiteSpace(canonicalSideKey))
                return null;

            lock (Sync)
            {
                if (_state?.SidesByKey == null)
                    return null;

                _state.SidesByKey.TryGetValue(canonicalSideKey, out BattleSideState sideState);
                return sideState;
            }
        }

        public static BattleSideState GetSideState(BattleSideEnum side)
        {
            if (side == BattleSideEnum.Attacker)
                return GetSideState("attacker");
            if (side == BattleSideEnum.Defender)
                return GetSideState("defender");

            return null;
        }

        public static string ResolveSideCultureId(BattleSideEnum side, string fallback = null)
        {
            BattleSideState sideState = GetSideState(side);
            return !string.IsNullOrWhiteSpace(sideState?.CultureId)
                ? sideState.CultureId
                : fallback;
        }

        public static string ResolveSideBannerCode(BattleSideEnum side, string fallback = null)
        {
            BattleSideState sideState = GetSideState(side);
            return !string.IsNullOrWhiteSpace(sideState?.BannerCode)
                ? sideState.BannerCode
                : fallback;
        }

        public static uint ResolveSideColor(BattleSideEnum side, uint fallback = 0u)
        {
            BattleSideState sideState = GetSideState(side);
            return sideState != null && sideState.Color != 0u
                ? sideState.Color
                : fallback;
        }

        public static uint ResolveSideColor2(BattleSideEnum side, uint fallback = 0u)
        {
            BattleSideState sideState = GetSideState(side);
            return sideState != null && sideState.Color2 != 0u
                ? sideState.Color2
                : fallback;
        }

        public static void Clear(string reason)
        {
            string previousBattleId;
            int previousEntryCount;

            lock (Sync)
            {
                previousBattleId = _current?.BattleId ?? string.Empty;
                previousEntryCount = _projection?.EntriesById?.Count ?? 0;
                _current = null;
                _projection = null;
                _state = null;
                LoggedMissionSafeFallbackEntryIds.Clear();
                _source = reason ?? "cleared";
                _updatedUtc = DateTime.UtcNow;
            }

            ExactCampaignRuntimeItemRegistry.Reset(reason);
            ExactCampaignRuntimeObjectRegistry.Clear(reason);

            ModLogger.Info(
                "BattleSnapshotRuntimeState: snapshot cleared. " +
                "Source=" + (_source ?? "unknown") +
                " PreviousBattleId=" + (string.IsNullOrWhiteSpace(previousBattleId) ? "null" : previousBattleId) +
                " PreviousEntries=" + previousEntryCount + ".");
        }

        public static List<string> FlattenTroopIds(BattleSnapshotMessage snapshot)
        {
            if (snapshot?.Sides == null || snapshot.Sides.Count == 0)
                return new List<string>();

            return snapshot.Sides
                .Where(side => side?.Troops != null)
                .SelectMany(side => side.Troops)
                .Select(troop => ResolveSpawnTemplateId(troop))
                .Where(characterId => !string.IsNullOrWhiteSpace(characterId))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public static BattleRosterEntryProjectionState GetEntry(string entryId)
        {
            if (string.IsNullOrWhiteSpace(entryId))
                return null;

            lock (Sync)
            {
                if (_projection?.EntriesById == null)
                    return null;

                _projection.EntriesById.TryGetValue(entryId, out BattleRosterEntryProjectionState entry);
                return entry;
            }
        }

        public static RosterEntryState GetEntryState(string entryId)
        {
            if (string.IsNullOrWhiteSpace(entryId))
                return null;

            lock (Sync)
            {
                if (_state?.EntriesById == null)
                    return null;

                _state.EntriesById.TryGetValue(entryId, out RosterEntryState entry);
                return entry;
            }
        }

        private static int CountSnapshotEntriesWithResolvedServerCreateContract(BattleSnapshotMessage snapshot)
        {
            if (snapshot?.Sides == null || snapshot.Sides.Count == 0)
                return 0;

            int count = 0;
            foreach (BattleSideSnapshotMessage side in snapshot.Sides.Where(candidate => candidate != null))
            {
                count += CountTroopsWithResolvedServerCreateContract(side.Troops);
                if (side.Parties == null)
                    continue;

                foreach (BattlePartySnapshotMessage party in side.Parties.Where(candidate => candidate != null))
                {
                    count += CountTroopsWithResolvedServerCreateContract(party.Troops);
                }
            }

            return count;
        }

        private static int CountProjectionEntriesWithResolvedServerCreateContract(BattleSnapshotProjectionState projection)
        {
            return projection?.EntriesById?.Values.Count(entry => entry?.ServerCreateContractResolved == true) ?? 0;
        }

        private static int CountRuntimeEntriesWithResolvedServerCreateContract(BattleRuntimeState runtimeState)
        {
            return runtimeState?.EntriesById?.Values.Count(entry => entry?.ServerCreateContractResolved == true) ?? 0;
        }

        private static int CountTroopsWithResolvedServerCreateContract(List<TroopStackInfo> troops)
        {
            return troops?.Count(troop => troop?.ServerCreateContractResolved == true) ?? 0;
        }

        private static void LogSelectionDisplayNameSnapshot(BattleRuntimeState runtimeState, string source)
        {
            try
            {
                if (runtimeState?.EntriesById == null)
                    return;

                List<RosterEntryState> entries = runtimeState.EntriesById.Values
                    .Where(entry => entry != null)
                    .ToList();
                List<RosterEntryState> nonHeroEntries = entries
                    .Where(entry => !entry.IsHero)
                    .ToList();
                List<RosterEntryState> missingTroopNameEntries = nonHeroEntries
                    .Where(entry => string.IsNullOrWhiteSpace(entry.TroopName))
                    .Take(6)
                    .ToList();
                List<RosterEntryState> unusableTroopNameEntries = nonHeroEntries
                    .Where(entry =>
                        !string.IsNullOrWhiteSpace(entry.TroopName) &&
                        string.IsNullOrWhiteSpace(NormalizeDisplayNameCandidate(entry.TroopName)))
                    .Take(6)
                    .ToList();

                int missingTroopNameCount = nonHeroEntries.Count(entry => string.IsNullOrWhiteSpace(entry.TroopName));
                int unusableTroopNameCount = nonHeroEntries.Count(entry =>
                    !string.IsNullOrWhiteSpace(entry.TroopName) &&
                    string.IsNullOrWhiteSpace(NormalizeDisplayNameCandidate(entry.TroopName)));

                ModLogger.Info(
                    "BattleSnapshotRuntimeState: selection display-name snapshot. " +
                    "Source=" + (source ?? "unknown") +
                    " Role=" + (GameNetwork.IsServer ? "Server" : "Client") +
                    " TotalEntries=" + entries.Count +
                    " NonHeroEntries=" + nonHeroEntries.Count +
                    " MissingTroopName=" + missingTroopNameCount +
                    " UnusableTroopName=" + unusableTroopNameCount);

                string sampleKind = missingTroopNameEntries.Count > 0
                    ? "MissingTroopName"
                    : "UnusableTroopName";
                IEnumerable<RosterEntryState> sampleEntries = missingTroopNameEntries.Count > 0
                    ? missingTroopNameEntries
                    : unusableTroopNameEntries;

                foreach (RosterEntryState sampleEntry in sampleEntries)
                {
                    ModLogger.Info(
                        "BattleSnapshotRuntimeState: selection display-name sample. " +
                        "Kind=" + sampleKind +
                        " EntryId=" + ShortenDiagnosticValue(sampleEntry?.EntryId, 96) +
                        " TroopName=" + ShortenDiagnosticValue(sampleEntry?.TroopName, 96) +
                        " OriginalCharacterId=" + ShortenDiagnosticValue(sampleEntry?.OriginalCharacterId, 64) +
                        " SpawnTemplateId=" + ShortenDiagnosticValue(sampleEntry?.SpawnTemplateId, 64) +
                        " CharacterId=" + ShortenDiagnosticValue(sampleEntry?.CharacterId, 64));
                }
            }
            catch (Exception ex)
            {
                ModLogger.Info("BattleSnapshotRuntimeState: selection display-name snapshot diagnostics failed open: " + ex.Message);
            }
        }

        public static string ResolveEntryDisplayName(RosterEntryState entryState, string fallbackId)
        {
            string resolvedName = NormalizeDisplayNameCandidate(entryState?.TroopName);
            if (!string.IsNullOrWhiteSpace(resolvedName))
            {
                TryLogSelectionDisplayNameResolution(entryState, fallbackId, resolvedName, "TroopName", entryState?.TroopName);
                return resolvedName;
            }

            foreach (string candidateId in BuildDisplayNameCandidateIds(entryState, fallbackId))
            {
                BasicCharacterObject character = TryResolveBasicCharacterObject(candidateId);
                resolvedName = NormalizeDisplayNameCandidate(character?.Name?.ToString());
                if (!string.IsNullOrWhiteSpace(resolvedName))
                {
                    TryLogSelectionDisplayNameResolution(entryState, fallbackId, resolvedName, "CharacterObject", candidateId);
                    return resolvedName;
                }
            }

            foreach (string candidateId in BuildDisplayNameCandidateIds(entryState, fallbackId))
            {
                resolvedName = NormalizeDisplayNameCandidate(PrettifyIdentifierToken(candidateId));
                if (!string.IsNullOrWhiteSpace(resolvedName))
                {
                    TryLogSelectionDisplayNameResolution(entryState, fallbackId, resolvedName, "PrettifiedFallback", candidateId);
                    return resolvedName;
                }
            }

            TryLogSelectionDisplayNameResolution(entryState, fallbackId, "Unknown Unit", "UnknownUnit", fallbackId);
            return "Unknown Unit";
        }

        private static void TryLogSelectionDisplayNameResolution(
            RosterEntryState entryState,
            string fallbackId,
            string resolvedName,
            string branch,
            string candidateId)
        {
            if (!ExperimentalFeatures.EnableBattleSelectionDisplayNameDiagnostics)
                return;

            try
            {
                string key =
                    (entryState?.EntryId ?? "null") + "|" +
                    (fallbackId ?? string.Empty) + "|" +
                    (branch ?? string.Empty) + "|" +
                    (candidateId ?? string.Empty) + "|" +
                    (resolvedName ?? string.Empty);

                bool shouldLog;
                lock (Sync)
                    shouldLog = LoggedSelectionDisplayNameResolutionKeys.Add(key);

                if (!shouldLog)
                    return;

                ModLogger.Info(
                    "BattleSnapshotRuntimeState: resolved entry display name. " +
                    "EntryId=" + ShortenDiagnosticValue(entryState?.EntryId, 96) +
                    " HasEntryState=" + (entryState != null) +
                    " SideId=" + (entryState?.SideId ?? "null") +
                    " IsHero=" + (entryState?.IsHero ?? false) +
                    " TroopName=" + ShortenDiagnosticValue(entryState?.TroopName, 96) +
                    " Branch=" + (branch ?? "null") +
                    " CandidateSource=" + ResolveDisplayNameCandidateDebugSource(entryState, fallbackId, candidateId) +
                    " CandidateId=" + ShortenDiagnosticValue(candidateId, 96) +
                    " ResolvedName=" + ShortenDiagnosticValue(resolvedName, 96) +
                    " FallbackId=" + ShortenDiagnosticValue(fallbackId, 96));
            }
            catch (Exception ex)
            {
                ModLogger.Info("BattleSnapshotRuntimeState: entry display-name resolution diagnostics failed open: " + ex.Message);
            }
        }

        public static string TryResolveEntryId(string canonicalSideKey, string troopId)
        {
            if (string.IsNullOrWhiteSpace(canonicalSideKey) || string.IsNullOrWhiteSpace(troopId))
                return null;

            lock (Sync)
            {
                if (_state?.SidesByKey == null ||
                    !_state.SidesByKey.TryGetValue(canonicalSideKey, out BattleSideState sideState) ||
                    sideState?.Entries == null)
                {
                    return null;
                }

                RosterEntryState entry = sideState.Entries.FirstOrDefault(candidate =>
                    candidate != null &&
                    string.Equals(ResolveSpawnTemplateId(candidate), troopId, StringComparison.OrdinalIgnoreCase));
                return entry?.EntryId;
            }
        }

        public static BasicCharacterObject TryResolveCharacterObject(string entryId)
        {
            BasicCharacterObject runtimeCharacter = ExactCampaignRuntimeObjectRegistry.TryResolveCharacter(entryId);
            if (runtimeCharacter != null)
                return runtimeCharacter;

            BattleRosterEntryProjectionState entry = GetEntry(entryId);
            if (!string.IsNullOrWhiteSpace(entry?.OriginalCharacterId))
            {
                BasicCharacterObject originalCharacter = TryResolveBasicCharacterObject(entry.OriginalCharacterId);
                if (originalCharacter != null)
                    return originalCharacter;
            }

            if (!string.IsNullOrWhiteSpace(entry?.HeroTemplateId))
            {
                BasicCharacterObject heroTemplateCharacter = TryResolveBasicCharacterObject(entry.HeroTemplateId);
                if (heroTemplateCharacter != null)
                    return heroTemplateCharacter;
            }

            string spawnTemplateId = ResolveSpawnTemplateId(entry);
            if (string.IsNullOrWhiteSpace(spawnTemplateId))
                return null;

            BasicCharacterObject spawnTemplateCharacter = TryResolveBasicCharacterObject(spawnTemplateId);
            if (spawnTemplateCharacter != null)
                return spawnTemplateCharacter;

            return TryResolveMissionSafeFallbackCharacter(entryId, entry, spawnTemplateId);
        }

        private static BasicCharacterObject TryResolveBasicCharacterObject(string characterId)
        {
            if (string.IsNullOrWhiteSpace(characterId))
                return null;

            try
            {
                MBObjectManager objectManager = Game.Current?.ObjectManager ?? MBObjectManager.Instance;
                return objectManager?.GetObject<BasicCharacterObject>(characterId);
            }
            catch
            {
                return null;
            }
        }

        private static BasicCharacterObject TryResolveMissionSafeFallbackCharacter(
            string entryId,
            BattleRosterEntryProjectionState entry,
            string spawnTemplateId)
        {
            foreach (string fallbackCharacterId in BuildMissionSafeResolvableFallbackCharacterIds(entry, spawnTemplateId))
            {
                BasicCharacterObject fallbackCharacter = TryResolveBasicCharacterObject(fallbackCharacterId);

                bool shouldLog;
                lock (Sync)
                    shouldLog = LoggedMissionSafeFallbackEntryIds.Add(entryId ?? spawnTemplateId ?? fallbackCharacterId);

                if (shouldLog)
                {
                    ModLogger.Info(
                        "BattleSnapshotRuntimeState: resolved mission-safe fallback character for battle entry. " +
                        "EntryId=" + (entryId ?? "null") +
                        " RequestedTemplate=" + (spawnTemplateId ?? "null") +
                        " FallbackCharacterId=" + fallbackCharacterId +
                        " Culture=" + (entry?.CultureId ?? "null") +
                        " Mounted=" + (entry?.IsMounted ?? false) +
                        " Ranged=" + (entry?.IsRanged ?? false) +
                        " Shield=" + (entry?.HasShield ?? false) +
                        " Thrown=" + (entry?.HasThrown ?? false) +
                        " Hero=" + (entry?.IsHero ?? false));
                }

                return fallbackCharacter;
            }

            return null;
        }

        private static IEnumerable<string> BuildDisplayNameCandidateIds(RosterEntryState entryState, string fallbackId)
        {
            var yielded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (!string.IsNullOrWhiteSpace(entryState?.OriginalCharacterId))
            {
                if (yielded.Add(entryState.OriginalCharacterId))
                    yield return entryState.OriginalCharacterId;
            }

            if (!string.IsNullOrWhiteSpace(entryState?.HeroTemplateId))
            {
                if (yielded.Add(entryState.HeroTemplateId))
                    yield return entryState.HeroTemplateId;
            }

            if (!string.IsNullOrWhiteSpace(entryState?.SpawnTemplateId))
            {
                if (yielded.Add(entryState.SpawnTemplateId))
                    yield return entryState.SpawnTemplateId;
            }

            if (!string.IsNullOrWhiteSpace(entryState?.CharacterId))
            {
                if (yielded.Add(entryState.CharacterId))
                    yield return entryState.CharacterId;
            }

            if (!string.IsNullOrWhiteSpace(entryState?.EntryId))
            {
                foreach (string token in ExtractDisplayNameFallbackTokens(entryState.EntryId))
                {
                    if (!yielded.Add(token))
                        continue;

                    yield return token;
                }
            }

            if (!string.IsNullOrWhiteSpace(fallbackId))
            {
                foreach (string token in ExtractDisplayNameFallbackTokens(fallbackId))
                {
                    if (!yielded.Add(token))
                        continue;

                    yield return token;
                }
            }
        }

        private static string ResolveDisplayNameCandidateDebugSource(
            RosterEntryState entryState,
            string fallbackId,
            string candidateId)
        {
            if (string.IsNullOrWhiteSpace(candidateId))
                return "None";

            if (string.Equals(candidateId, entryState?.OriginalCharacterId, StringComparison.OrdinalIgnoreCase))
                return "OriginalCharacterId";

            if (string.Equals(candidateId, entryState?.HeroTemplateId, StringComparison.OrdinalIgnoreCase))
                return "HeroTemplateId";

            if (string.Equals(candidateId, entryState?.SpawnTemplateId, StringComparison.OrdinalIgnoreCase))
                return "SpawnTemplateId";

            if (string.Equals(candidateId, entryState?.CharacterId, StringComparison.OrdinalIgnoreCase))
                return "CharacterId";

            if (ExtractDisplayNameFallbackTokens(entryState?.EntryId)
                .Any(token => string.Equals(token, candidateId, StringComparison.OrdinalIgnoreCase)))
            {
                return "EntryIdToken";
            }

            if (ExtractDisplayNameFallbackTokens(fallbackId)
                .Any(token => string.Equals(token, candidateId, StringComparison.OrdinalIgnoreCase)))
            {
                return "FallbackIdToken";
            }

            return "UnknownCandidate";
        }

        private static IEnumerable<string> ExtractDisplayNameFallbackTokens(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                yield break;

            string trimmed = value.Trim();
            if (trimmed.IndexOf('|') < 0)
            {
                yield return trimmed;
                yield break;
            }

            string[] parts = trimmed.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = parts.Length - 1; i >= 0; i--)
            {
                string part = parts[i]?.Trim();
                if (string.IsNullOrWhiteSpace(part))
                    continue;

                yield return part;
            }
        }

        private static string NormalizeDisplayNameCandidate(string candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate))
                return null;

            string trimmed = candidate.Trim();
            if (trimmed.Length <= 0)
                return null;

            if (trimmed.IndexOf('|') >= 0)
                return null;

            if (LooksLikeGeneratedShellDisplayName(trimmed))
                return null;

            return LooksLikeOpaqueIdentifier(trimmed) ? null : trimmed;
        }

        private static bool LooksLikeGeneratedShellDisplayName(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return false;

            string trimmed = value.Trim();
            if (!trimmed.EndsWith("Shell", StringComparison.OrdinalIgnoreCase))
                return false;

            if (trimmed.StartsWith("{=!}", StringComparison.Ordinal))
                return true;

            if (trimmed.StartsWith("Foot ", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("Mounted ", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            string[] tokens = trimmed.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            bool hasLoadoutRoleToken = false;
            bool hasHexVariantToken = false;

            foreach (string token in tokens)
            {
                if (string.IsNullOrWhiteSpace(token))
                    continue;

                if (token.Equals("Melee", StringComparison.OrdinalIgnoreCase) ||
                    token.Equals("Bow", StringComparison.OrdinalIgnoreCase) ||
                    token.Equals("Crossbow", StringComparison.OrdinalIgnoreCase) ||
                    token.Equals("Thrown", StringComparison.OrdinalIgnoreCase) ||
                    token.Equals("Polearm", StringComparison.OrdinalIgnoreCase) ||
                    token.Equals("Unarmed", StringComparison.OrdinalIgnoreCase) ||
                    token.Equals("Shield", StringComparison.OrdinalIgnoreCase) ||
                    token.Equals("No", StringComparison.OrdinalIgnoreCase) ||
                    token.IndexOf("1H", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    token.IndexOf("2H", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    hasLoadoutRoleToken = true;
                }

                if (token.Length >= 8 && token.All(Uri.IsHexDigit))
                    hasHexVariantToken = true;
            }

            return hasLoadoutRoleToken || hasHexVariantToken;
        }

        private static bool LooksLikeOpaqueIdentifier(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return true;

            string trimmed = value.Trim();
            if (trimmed.IndexOf('|') >= 0)
                return true;

            if (trimmed.StartsWith("mp_", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("spc_", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("CharacterObject_", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return trimmed.IndexOf('_') >= 0 && !trimmed.Contains(" ");
        }

        private static string PrettifyIdentifierToken(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
                return null;

            string trimmed = token.Trim();
            if (trimmed.Length <= 0)
                return null;

            if (trimmed.StartsWith("mp_", StringComparison.OrdinalIgnoreCase))
                trimmed = trimmed.Substring(3);
            else if (trimmed.StartsWith("spc_", StringComparison.OrdinalIgnoreCase))
                trimmed = trimmed.Substring(4);

            if (trimmed.EndsWith("_troop", StringComparison.OrdinalIgnoreCase))
                trimmed = trimmed.Substring(0, trimmed.Length - "_troop".Length);
            else if (trimmed.EndsWith("_hero", StringComparison.OrdinalIgnoreCase))
                trimmed = trimmed.Substring(0, trimmed.Length - "_hero".Length);

            if (trimmed.StartsWith("CharacterObject_", StringComparison.OrdinalIgnoreCase))
                return null;

            string prettified = trimmed.Replace('_', ' ').Trim();
            if (prettified.Length <= 0)
                return null;

            return string.Join(" ", prettified
                .Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(word =>
                {
                    if (word.Length == 1)
                        return char.ToUpperInvariant(word[0]).ToString();

                    return char.ToUpperInvariant(word[0]) + word.Substring(1);
                }));
        }

        private static string ShortenDiagnosticValue(string value, int maxChars)
        {
            if (string.IsNullOrEmpty(value) || value.Length <= maxChars)
                return value ?? "null";

            return value.Substring(0, maxChars) + "...";
        }

        public static string TryResolveMissionSafeFallbackCharacterId(RosterEntryState entryState, string spawnTemplateId = null)
        {
            if (entryState == null)
                return null;

            var projectionState = new BattleRosterEntryProjectionState
            {
                EntryId = entryState.EntryId,
                CharacterId = entryState.CharacterId,
                OriginalCharacterId = entryState.OriginalCharacterId,
                CampaignFormationClass = entryState.CampaignFormationClass,
                SpawnTemplateId = entryState.SpawnTemplateId,
                CultureId = entryState.CultureId,
                IsHero = entryState.IsHero,
                IsMounted = entryState.IsMounted,
                IsRanged = entryState.IsRanged,
                HasShield = entryState.HasShield,
                HasThrown = entryState.HasThrown
            };

            return TryResolveMissionSafeFallbackCharacterId(
                projectionState,
                !string.IsNullOrWhiteSpace(spawnTemplateId) ? spawnTemplateId : entryState.SpawnTemplateId ?? entryState.CharacterId);
        }

        public static string TryResolveMissionSafeFallbackCharacterId(BattleRosterEntryProjectionState entryState, string spawnTemplateId = null)
        {
            if (entryState == null)
                return null;

            string resolvedSpawnTemplateId =
                !string.IsNullOrWhiteSpace(spawnTemplateId)
                    ? spawnTemplateId
                    : entryState.SpawnTemplateId ?? entryState.CharacterId;
            return BuildMissionSafeResolvableFallbackCharacterIds(entryState, resolvedSpawnTemplateId).FirstOrDefault();
        }

        private static IEnumerable<string> BuildMissionSafeResolvableFallbackCharacterIds(
            BattleRosterEntryProjectionState entry,
            string spawnTemplateId)
        {
            foreach (string fallbackCharacterId in BuildMissionSafeFallbackCharacterIds(entry, spawnTemplateId))
            {
                if (TryResolveBasicCharacterObject(fallbackCharacterId) != null)
                    yield return fallbackCharacterId;
            }
        }

        private static IEnumerable<string> BuildMissionSafeFallbackCharacterIds(
            BattleRosterEntryProjectionState entry,
            string spawnTemplateId)
        {
            var candidateIds = new List<string>();
            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string[] genericCultureFallbackTokens =
            {
                "empire",
                "vlandia",
                "battania",
                "sturgia",
                "khuzait",
                "aserai"
            };
            string cultureToken = ExtractFallbackCultureToken(entry, spawnTemplateId);
            bool preferHeroVariant =
                !string.IsNullOrWhiteSpace(spawnTemplateId) &&
                spawnTemplateId.EndsWith("_hero", StringComparison.OrdinalIgnoreCase);
            bool isMounted = entry?.IsMounted ?? false;
            bool isRanged = entry?.IsRanged ?? false;
            bool hasShield = entry?.HasShield ?? false;
            bool hasThrown = entry?.HasThrown ?? false;
            bool wantsHorseArcherFallback =
                !string.IsNullOrWhiteSpace(spawnTemplateId) &&
                spawnTemplateId.IndexOf("_horse_archer_", StringComparison.OrdinalIgnoreCase) >= 0;
            bool wantsSkirmisherFallback =
                !string.IsNullOrWhiteSpace(spawnTemplateId) &&
                spawnTemplateId.IndexOf("_skirmisher_", StringComparison.OrdinalIgnoreCase) >= 0;

            void AddCandidate(string candidateId)
            {
                if (string.IsNullOrWhiteSpace(candidateId) || !seenIds.Add(candidateId))
                    return;

                candidateIds.Add(candidateId);
            }

            void AddRolePair(string baseId)
            {
                if (string.IsNullOrWhiteSpace(baseId))
                    return;

                if (preferHeroVariant)
                {
                    AddCandidate(baseId + "_hero");
                    AddCandidate(baseId + "_troop");
                }
                else
                {
                    AddCandidate(baseId + "_troop");
                    AddCandidate(baseId + "_hero");
                }
            }

            if (!string.IsNullOrWhiteSpace(spawnTemplateId) &&
                spawnTemplateId.Trim().StartsWith("mp_", StringComparison.OrdinalIgnoreCase))
            {
                AddCandidate(spawnTemplateId.Trim());
            }

            if (!string.IsNullOrWhiteSpace(cultureToken))
            {
                if (wantsHorseArcherFallback || (isMounted && isRanged))
                    AddRolePair("mp_coop_light_horse_archer_" + cultureToken);

                if (wantsSkirmisherFallback || (hasThrown && !isMounted && !isRanged))
                {
                    AddRolePair("mp_light_infantry_" + cultureToken);
                    AddRolePair("mp_shock_infantry_" + cultureToken);
                    AddRolePair("mp_heavy_infantry_" + cultureToken);
                }

                if (isMounted)
                {
                    AddRolePair("mp_light_cavalry_" + cultureToken);
                    AddRolePair("mp_heavy_cavalry_" + cultureToken);
                }

                if (isRanged)
                {
                    AddRolePair("mp_heavy_ranged_" + cultureToken);
                    AddRolePair("mp_light_ranged_" + cultureToken);
                }

                if (hasShield)
                {
                    AddRolePair("mp_light_infantry_" + cultureToken);
                    AddRolePair("mp_heavy_infantry_" + cultureToken);
                }
                else
                {
                    AddRolePair("mp_shock_infantry_" + cultureToken);
                    AddRolePair("mp_light_infantry_" + cultureToken);
                }
            }

            foreach (string fallbackCultureToken in genericCultureFallbackTokens)
            {
                if (string.Equals(fallbackCultureToken, cultureToken, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (wantsHorseArcherFallback || (isMounted && isRanged))
                    AddRolePair("mp_coop_light_horse_archer_" + fallbackCultureToken);

                if (wantsSkirmisherFallback || (hasThrown && !isMounted && !isRanged))
                {
                    AddRolePair("mp_light_infantry_" + fallbackCultureToken);
                    AddRolePair("mp_shock_infantry_" + fallbackCultureToken);
                }

                if (isMounted)
                {
                    AddRolePair("mp_light_cavalry_" + fallbackCultureToken);
                    AddRolePair("mp_heavy_cavalry_" + fallbackCultureToken);
                }

                if (isRanged)
                {
                    AddRolePair("mp_heavy_ranged_" + fallbackCultureToken);
                    AddRolePair("mp_light_ranged_" + fallbackCultureToken);
                }

                if (hasShield)
                {
                    AddRolePair("mp_light_infantry_" + fallbackCultureToken);
                    AddRolePair("mp_heavy_infantry_" + fallbackCultureToken);
                }
                else
                {
                    AddRolePair("mp_shock_infantry_" + fallbackCultureToken);
                    AddRolePair("mp_light_infantry_" + fallbackCultureToken);
                }
            }

            AddCandidate("imperial_infantryman");
            AddCandidate("mp_coop_light_infantry_empire_troop");
            AddCandidate("mp_light_infantry_empire_troop");
            AddCandidate("mp_light_infantry_empire_hero");

            return candidateIds;
        }

        private static string ExtractFallbackCultureToken(BattleRosterEntryProjectionState entry, string spawnTemplateId)
        {
            string cultureId = entry?.CultureId;
            if (!string.IsNullOrWhiteSpace(cultureId))
                return cultureId.Trim().ToLowerInvariant();

            if (string.IsNullOrWhiteSpace(spawnTemplateId))
                return null;

            string[] knownCultureTokens =
            {
                "empire",
                "vlandia",
                "battania",
                "sturgia",
                "khuzait",
                "aserai"
            };

            string normalizedTemplateId = spawnTemplateId.Trim().ToLowerInvariant();
            return knownCultureTokens.FirstOrDefault(token =>
                normalizedTemplateId.IndexOf("_" + token + "_", StringComparison.Ordinal) >= 0);
        }

        private static bool TryAnnotateDedicatedServerCreateTimeContracts(
            BattleSnapshotMessage snapshot,
            BattleSnapshotProjectionState projection,
            BattleRuntimeState runtimeState,
            string source,
            out int annotatedEntryCount)
        {
            annotatedEntryCount = 0;
            if (snapshot?.Sides == null ||
                projection?.EntriesById == null ||
                runtimeState?.EntriesById == null ||
                runtimeState.EntriesById.Count == 0)
            {
                return false;
            }

            Dictionary<string, List<TroopStackInfo>> troopsByEntryId = BuildSnapshotTroopLookup(snapshot);
            bool useDedicatedSafeStringIdExactEquipmentPath =
                MissionBehaviors.CoopMissionSpawnLogic.UseDedicatedSafeStringIdExactEquipmentPathOnServer();
            bool includeExactCampaignArmyHeroes =
                Mission.Current != null &&
                SceneRuntimeClassifier.IsExactCampaignArmyMaterializationScene(
                    Mission.Current.SceneName ?? string.Empty);
            var samples = new List<string>();

            foreach (RosterEntryState entryState in runtimeState.EntriesById.Values
                         .Where(entry =>
                             entry != null &&
                             !string.IsNullOrWhiteSpace(entry.EntryId) &&
                             (!entry.IsHero || includeExactCampaignArmyHeroes)))
            {
                ExactCreateAgentServerPreSpawnContractState resolvedContract =
                    ExactCreateAgentServerPreSpawnContractResolver.Resolve(
                        entryState,
                        contractPlayerControlledOrigin: entryState.IsHero,
                        teamIndex: -1,
                        formationIndex: -1,
                        useDedicatedSafeStringIdExactEquipmentPath: useDedicatedSafeStringIdExactEquipmentPath);
                if (resolvedContract == null || !resolvedContract.ContractResolved)
                    continue;

                ApplyServerCreateContract(entryState, resolvedContract);
                if (projection.EntriesById.TryGetValue(entryState.EntryId, out BattleRosterEntryProjectionState projectionEntry) &&
                    projectionEntry != null)
                {
                    ApplyServerCreateContract(projectionEntry, resolvedContract);
                }

                if (troopsByEntryId.TryGetValue(entryState.EntryId, out List<TroopStackInfo> troopsForEntry) &&
                    troopsForEntry != null)
                {
                    foreach (TroopStackInfo troop in troopsForEntry.Where(candidate => candidate != null))
                        ApplyServerCreateContract(troop, resolvedContract);
                }

                annotatedEntryCount++;
                if (samples.Count < 8)
                {
                    samples.Add(
                        entryState.EntryId +
                        "{Inject=" + resolvedContract.InjectEquipment +
                        ",Weapons=" + resolvedContract.ActualPreSpawnIncludesWeapons +
                        ",Cape=" + resolvedContract.ActualPreSpawnIncludesCapeVisual +
                        ",Mount=" + resolvedContract.ActualPreSpawnIncludesMountVisuals +
                        ",Profile=" + (resolvedContract.EffectiveProfile ?? "null") + "}");
                }
            }

            if (annotatedEntryCount <= 0)
                return false;

            ModLogger.Info(
                "BattleSnapshotRuntimeState: annotated dedicated server create-time contract into battle snapshot. " +
                "Source=" + (source ?? "unknown") +
                " AnnotatedEntries=" + annotatedEntryCount +
                " Sample=[" + string.Join("; ", samples) + "]");
            return true;
        }

        private static Dictionary<string, List<TroopStackInfo>> BuildSnapshotTroopLookup(BattleSnapshotMessage snapshot)
        {
            var troopsByEntryId = new Dictionary<string, List<TroopStackInfo>>(StringComparer.OrdinalIgnoreCase);
            if (snapshot?.Sides == null)
                return troopsByEntryId;

            foreach (BattleSideSnapshotMessage side in snapshot.Sides.Where(candidate => candidate != null))
            {
                foreach (BattlePartySnapshotMessage party in side.Parties?.Where(candidate => candidate != null) ?? Enumerable.Empty<BattlePartySnapshotMessage>())
                {
                    foreach (TroopStackInfo troop in party.Troops?.Where(candidate => candidate != null) ?? Enumerable.Empty<TroopStackInfo>())
                    {
                        if (!string.IsNullOrWhiteSpace(troop.EntryId))
                            AddSnapshotTroopLookupEntry(troopsByEntryId, troop.EntryId, troop);
                    }
                }

                foreach (TroopStackInfo troop in side.Troops?.Where(candidate => candidate != null) ?? Enumerable.Empty<TroopStackInfo>())
                {
                    if (!string.IsNullOrWhiteSpace(troop.EntryId))
                        AddSnapshotTroopLookupEntry(troopsByEntryId, troop.EntryId, troop);
                }
            }

            return troopsByEntryId;
        }

        private static void AddSnapshotTroopLookupEntry(
            Dictionary<string, List<TroopStackInfo>> troopsByEntryId,
            string entryId,
            TroopStackInfo troop)
        {
            if (troopsByEntryId == null ||
                string.IsNullOrWhiteSpace(entryId) ||
                troop == null)
            {
                return;
            }

            if (!troopsByEntryId.TryGetValue(entryId, out List<TroopStackInfo> troopsForEntry) ||
                troopsForEntry == null)
            {
                troopsForEntry = new List<TroopStackInfo>();
                troopsByEntryId[entryId] = troopsForEntry;
            }

            troopsForEntry.Add(troop);
        }

        private static void ApplyServerCreateContract(RosterEntryState entryState, ExactCreateAgentServerPreSpawnContractState resolvedContract)
        {
            if (entryState == null || resolvedContract == null)
                return;

            entryState.ServerCreateContractResolved = resolvedContract.ContractResolved;
            entryState.ServerCreateUseStringIdExactEquipmentPath = resolvedContract.UseDedicatedSafeStringIdExactEquipmentPath;
            entryState.ServerCreateInjectEquipment = resolvedContract.InjectEquipment;
            entryState.ServerCreatePreSpawnIncludesWeapons = resolvedContract.ActualPreSpawnIncludesWeapons;
            entryState.ServerCreatePreSpawnIncludesArmorVisuals = resolvedContract.ActualPreSpawnIncludesArmorVisuals;
            entryState.ServerCreatePreSpawnIncludesCapeVisual = resolvedContract.ActualPreSpawnIncludesCapeVisual;
            entryState.ServerCreatePreSpawnIncludesMountVisuals = resolvedContract.ActualPreSpawnIncludesMountVisuals;
            entryState.ServerCreatePayloadDiagnosticActive = resolvedContract.PayloadDiagnosticActive;
            entryState.ServerCreateRequestedProfile = resolvedContract.RequestedProfile;
            entryState.ServerCreateEffectiveProfile = resolvedContract.EffectiveProfile;
        }

        private static void ApplyServerCreateContract(BattleRosterEntryProjectionState entryState, ExactCreateAgentServerPreSpawnContractState resolvedContract)
        {
            if (entryState == null || resolvedContract == null)
                return;

            entryState.ServerCreateContractResolved = resolvedContract.ContractResolved;
            entryState.ServerCreateUseStringIdExactEquipmentPath = resolvedContract.UseDedicatedSafeStringIdExactEquipmentPath;
            entryState.ServerCreateInjectEquipment = resolvedContract.InjectEquipment;
            entryState.ServerCreatePreSpawnIncludesWeapons = resolvedContract.ActualPreSpawnIncludesWeapons;
            entryState.ServerCreatePreSpawnIncludesArmorVisuals = resolvedContract.ActualPreSpawnIncludesArmorVisuals;
            entryState.ServerCreatePreSpawnIncludesCapeVisual = resolvedContract.ActualPreSpawnIncludesCapeVisual;
            entryState.ServerCreatePreSpawnIncludesMountVisuals = resolvedContract.ActualPreSpawnIncludesMountVisuals;
            entryState.ServerCreatePayloadDiagnosticActive = resolvedContract.PayloadDiagnosticActive;
            entryState.ServerCreateRequestedProfile = resolvedContract.RequestedProfile;
            entryState.ServerCreateEffectiveProfile = resolvedContract.EffectiveProfile;
        }

        private static void ApplyServerCreateContract(TroopStackInfo entryState, ExactCreateAgentServerPreSpawnContractState resolvedContract)
        {
            if (entryState == null || resolvedContract == null)
                return;

            entryState.ServerCreateContractResolved = resolvedContract.ContractResolved;
            entryState.ServerCreateUseStringIdExactEquipmentPath = resolvedContract.UseDedicatedSafeStringIdExactEquipmentPath;
            entryState.ServerCreateInjectEquipment = resolvedContract.InjectEquipment;
            entryState.ServerCreatePreSpawnIncludesWeapons = resolvedContract.ActualPreSpawnIncludesWeapons;
            entryState.ServerCreatePreSpawnIncludesArmorVisuals = resolvedContract.ActualPreSpawnIncludesArmorVisuals;
            entryState.ServerCreatePreSpawnIncludesCapeVisual = resolvedContract.ActualPreSpawnIncludesCapeVisual;
            entryState.ServerCreatePreSpawnIncludesMountVisuals = resolvedContract.ActualPreSpawnIncludesMountVisuals;
            entryState.ServerCreatePayloadDiagnosticActive = resolvedContract.PayloadDiagnosticActive;
            entryState.ServerCreateRequestedProfile = resolvedContract.RequestedProfile;
            entryState.ServerCreateEffectiveProfile = resolvedContract.EffectiveProfile;
        }

        private static BattleSnapshotProjectionState BuildProjection(BattleSnapshotMessage snapshot)
        {
            var projection = new BattleSnapshotProjectionState
            {
                Snapshot = snapshot
            };

            if (snapshot?.Sides == null || snapshot.Sides.Count == 0)
                return projection;

            foreach (BattleSideSnapshotMessage sideSnapshot in snapshot.Sides.Where(side => side != null))
            {
                var sideProjection = new BattleSideProjectionState
                {
                    SideId = sideSnapshot.SideId,
                    SideText = sideSnapshot.SideText,
                    CanonicalSideKey = NormalizeSideKey(sideSnapshot.SideText ?? sideSnapshot.SideId),
                    LeaderPartyId = sideSnapshot.LeaderPartyId,
                    CultureId = sideSnapshot.CultureId,
                    Color = sideSnapshot.Color,
                    Color2 = sideSnapshot.Color2,
                    BannerCode = sideSnapshot.BannerCode,
                    AppearanceSource = sideSnapshot.AppearanceSource,
                    SideMorale = sideSnapshot.SideMorale,
                    IsPlayerSide = sideSnapshot.IsPlayerSide,
                    TotalManCount = sideSnapshot.TotalManCount,
                    MissionReadyEntryOrder = sideSnapshot.MissionReadyEntryOrder != null
                        ? sideSnapshot.MissionReadyEntryOrder
                            .Where(entryId => !string.IsNullOrWhiteSpace(entryId))
                            .ToList()
                        : new List<string>()
                };
                projection.Sides.Add(sideProjection);
                projection.SidesByKey[sideProjection.CanonicalSideKey] = sideProjection;

                foreach (BattlePartySnapshotMessage partySnapshot in sideSnapshot.Parties.Where(party => party != null))
                {
                    string partyId = string.IsNullOrWhiteSpace(partySnapshot.PartyId)
                        ? "party_" + projection.PartiesById.Count
                        : partySnapshot.PartyId;
                    var partyProjection = new BattlePartyProjectionState
                    {
                        PartyId = partyId,
                        PartyName = partySnapshot.PartyName,
                        SideId = sideProjection.CanonicalSideKey,
                        CombatGroupId = string.IsNullOrWhiteSpace(partySnapshot.CombatGroupId)
                            ? sideProjection.CanonicalSideKey + "|party|" + partyId
                            : partySnapshot.CombatGroupId,
                        IsMainParty = partySnapshot.IsMainParty,
                        HasMobileParty = partySnapshot.HasMobileParty,
                        TotalManCount = partySnapshot.TotalManCount,
                        Modifiers = BuildPartyModifierProjection(partySnapshot.Modifiers)
                    };
                    sideProjection.Parties.Add(partyProjection);
                    projection.PartiesById[partyProjection.PartyId] = partyProjection;

                    foreach (TroopStackInfo troop in partySnapshot.Troops.Where(entry => entry != null))
                    {
                        BattleRosterEntryProjectionState entryProjection = BuildEntryProjection(troop, sideProjection.CanonicalSideKey, partyProjection.PartyId, projection.EntriesById.Count);
                        if (entryProjection == null)
                            continue;

                        if (projection.EntriesById.TryGetValue(entryProjection.EntryId, out BattleRosterEntryProjectionState existingPartyEntry))
                        {
                            MergeServerCreateContract(existingPartyEntry, entryProjection);
                            continue;
                        }

                        projection.EntriesById[entryProjection.EntryId] = entryProjection;
                        partyProjection.Entries.Add(entryProjection);
                        sideProjection.Entries.Add(entryProjection);
                    }

                    partyProjection.TroopIds = partyProjection.Entries
                        .Select(entry => ResolveSpawnTemplateId(entry))
                        .Where(characterId => !string.IsNullOrWhiteSpace(characterId))
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();
                }

                foreach (TroopStackInfo troop in sideSnapshot.Troops.Where(entry => entry != null))
                {
                    string entryId = ResolveEntryId(troop, sideProjection.CanonicalSideKey, troop.PartyId, projection.EntriesById.Count);
                    if (projection.EntriesById.TryGetValue(entryId, out BattleRosterEntryProjectionState existingSideEntry))
                    {
                        BattleRosterEntryProjectionState duplicateEntryProjection = BuildEntryProjection(troop, sideProjection.CanonicalSideKey, troop.PartyId, projection.EntriesById.Count);
                        if (duplicateEntryProjection != null)
                            MergeServerCreateContract(existingSideEntry, duplicateEntryProjection);
                        continue;
                    }

                    BattleRosterEntryProjectionState entryProjection = BuildEntryProjection(troop, sideProjection.CanonicalSideKey, troop.PartyId, projection.EntriesById.Count);
                    if (entryProjection == null)
                        continue;

                    projection.EntriesById[entryProjection.EntryId] = entryProjection;
                    sideProjection.Entries.Add(entryProjection);
                }

                sideProjection.TroopIds = sideProjection.Entries
                    .Select(entry => ResolveSpawnTemplateId(entry))
                    .Where(characterId => !string.IsNullOrWhiteSpace(characterId))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }

            projection.FlatTroopIds = projection.Sides
                .SelectMany(side => side.TroopIds)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            return projection;
        }

        private static void MergeServerCreateContract(
            BattleRosterEntryProjectionState target,
            BattleRosterEntryProjectionState source)
        {
            if (target == null ||
                source == null ||
                target.ServerCreateContractResolved ||
                !source.ServerCreateContractResolved)
            {
                return;
            }

            target.ServerCreateContractResolved = source.ServerCreateContractResolved;
            target.ServerCreateUseStringIdExactEquipmentPath = source.ServerCreateUseStringIdExactEquipmentPath;
            target.ServerCreateInjectEquipment = source.ServerCreateInjectEquipment;
            target.ServerCreatePreSpawnIncludesWeapons = source.ServerCreatePreSpawnIncludesWeapons;
            target.ServerCreatePreSpawnIncludesArmorVisuals = source.ServerCreatePreSpawnIncludesArmorVisuals;
            target.ServerCreatePreSpawnIncludesCapeVisual = source.ServerCreatePreSpawnIncludesCapeVisual;
            target.ServerCreatePreSpawnIncludesMountVisuals = source.ServerCreatePreSpawnIncludesMountVisuals;
            target.ServerCreatePayloadDiagnosticActive = source.ServerCreatePayloadDiagnosticActive;
            target.ServerCreateRequestedProfile = source.ServerCreateRequestedProfile;
            target.ServerCreateEffectiveProfile = source.ServerCreateEffectiveProfile;
        }

        private static BattleRuntimeState BuildState(BattleSnapshotProjectionState projection)
        {
            var state = new BattleRuntimeState
            {
                Snapshot = projection?.Snapshot,
                BattleSizeBudget = projection?.Snapshot?.BattleSizeBudget ?? 0,
                RequestedBattleSize = projection?.Snapshot?.RequestedBattleSize ?? 0,
                ResolvedBattleSize = projection?.Snapshot?.ResolvedBattleSize ?? 0,
                RemoveCorpsesImmediately = projection?.Snapshot?.RemoveCorpsesImmediately ?? false,
                CullRiderlessMounts = projection?.Snapshot?.CullRiderlessMounts ?? false,
                NavalCrewMorale = projection?.Snapshot?.NavalCrewMorale ?? false,
                ReinforcementWaveCount = projection?.Snapshot?.ReinforcementWaveCount ?? 0,
                BattleSizeBudgetSource = projection?.Snapshot?.BattleSizeBudgetSource,
                PlayerTroopsReceivedDamageMultiplier = projection?.Snapshot?.PlayerTroopsReceivedDamageMultiplier ?? 1f,
                ScenarioContext = projection?.Snapshot?.ScenarioContext?.Clone()
            };

            if (projection == null)
                return state;

            foreach (BattleSideProjectionState sideProjection in projection.Sides.Where(side => side != null))
            {
                var sideState = new BattleSideState
                {
                    SideId = sideProjection.SideId,
                    SideText = sideProjection.SideText,
                    CanonicalSideKey = sideProjection.CanonicalSideKey,
                    LeaderPartyId = sideProjection.LeaderPartyId,
                    CultureId = sideProjection.CultureId,
                    Color = sideProjection.Color,
                    Color2 = sideProjection.Color2,
                    BannerCode = sideProjection.BannerCode,
                    AppearanceSource = sideProjection.AppearanceSource,
                    SideMorale = sideProjection.SideMorale,
                    IsPlayerSide = sideProjection.IsPlayerSide,
                    TotalManCount = sideProjection.TotalManCount,
                    MissionReadyEntryOrder = sideProjection.MissionReadyEntryOrder != null
                        ? new List<string>(sideProjection.MissionReadyEntryOrder)
                        : new List<string>()
                };
                state.Sides.Add(sideState);
                state.SidesByKey[sideState.CanonicalSideKey] = sideState;

                foreach (BattlePartyProjectionState partyProjection in sideProjection.Parties.Where(party => party != null))
                {
                    var partyState = new BattlePartyState
                    {
                        PartyId = partyProjection.PartyId,
                        PartyName = partyProjection.PartyName,
                        SideId = partyProjection.SideId,
                        CombatGroupId = partyProjection.CombatGroupId,
                        IsMainParty = partyProjection.IsMainParty,
                        HasMobileParty = partyProjection.HasMobileParty,
                        TotalManCount = partyProjection.TotalManCount,
                        Modifiers = BuildPartyModifierState(partyProjection.Modifiers)
                    };
                    sideState.Parties.Add(partyState);
                    state.PartiesById[partyState.PartyId] = partyState;
                }

                foreach (BattleRosterEntryProjectionState entryProjection in sideProjection.Entries.Where(entry => entry != null))
                {
                    var entryState = new RosterEntryState
                    {
                        EntryId = entryProjection.EntryId,
                        SideId = entryProjection.SideId,
                        PartyId = entryProjection.PartyId,
                        CharacterId = entryProjection.CharacterId,
                        OriginalCharacterId = entryProjection.OriginalCharacterId,
                        CampaignFormationClass = entryProjection.CampaignFormationClass,
                        SpawnTemplateId = entryProjection.SpawnTemplateId,
                        TroopName = entryProjection.TroopName,
                        CultureId = entryProjection.CultureId,
                        HeroId = entryProjection.HeroId,
                        HeroRole = entryProjection.HeroRole,
                        HeroOccupationId = entryProjection.HeroOccupationId,
                        HeroClanId = entryProjection.HeroClanId,
                        HeroTemplateId = entryProjection.HeroTemplateId,
                        HeroBodyProperties = entryProjection.HeroBodyProperties,
                        HeroLevel = entryProjection.HeroLevel,
                        HeroAge = entryProjection.HeroAge,
                        HeroIsFemale = entryProjection.HeroIsFemale,
                        CharacterLevel = entryProjection.CharacterLevel,
                        HeroTotalArmorSum = entryProjection.HeroTotalArmorSum,
                        IsPlayerCharacter = entryProjection.IsPlayerCharacter,
                        IsPlayerClanHero = entryProjection.IsPlayerClanHero,
                        HeroCanDieInBattle = entryProjection.HeroCanDieInBattle,
                        ForceUnconscious = entryProjection.ForceUnconscious,
                        Count = entryProjection.Count,
                        WoundedCount = entryProjection.WoundedCount,
                        IsHero = entryProjection.IsHero,
                        IsMounted = entryProjection.IsMounted,
                        IsRanged = entryProjection.IsRanged,
                        HasShield = entryProjection.HasShield,
                        HasThrown = entryProjection.HasThrown,
                        AttributeVigor = entryProjection.AttributeVigor,
                        AttributeControl = entryProjection.AttributeControl,
                        AttributeEndurance = entryProjection.AttributeEndurance,
                        SkillOneHanded = entryProjection.SkillOneHanded,
                        SkillTwoHanded = entryProjection.SkillTwoHanded,
                        SkillPolearm = entryProjection.SkillPolearm,
                        SkillBow = entryProjection.SkillBow,
                        SkillCrossbow = entryProjection.SkillCrossbow,
                        SkillThrowing = entryProjection.SkillThrowing,
                        SkillRiding = entryProjection.SkillRiding,
                        SkillAthletics = entryProjection.SkillAthletics,
                        SkillRoguery = entryProjection.SkillRoguery,
                        SkillMariner = entryProjection.SkillMariner,
                        SkillShipmaster = entryProjection.SkillShipmaster,
                        IsMariner = entryProjection.IsMariner,
                        BaseHitPoints = entryProjection.BaseHitPoints,
                        CurrentHitPoints = entryProjection.CurrentHitPoints,
                        PerkIds = entryProjection.PerkIds != null ? new List<string>(entryProjection.PerkIds) : new List<string>(),
                        CaptainPerkEffects = CloneCaptainPerkEffects(entryProjection.CaptainPerkEffects),
                        CombatItem0Id = entryProjection.CombatItem0Id,
                        CombatItem0Amount = entryProjection.CombatItem0Amount,
                        CombatItem0CraftedWeaponKey = entryProjection.CombatItem0CraftedWeaponKey,
                        CombatItem0ModifierId = entryProjection.CombatItem0ModifierId,
                        CombatItem1Id = entryProjection.CombatItem1Id,
                        CombatItem1Amount = entryProjection.CombatItem1Amount,
                        CombatItem1CraftedWeaponKey = entryProjection.CombatItem1CraftedWeaponKey,
                        CombatItem1ModifierId = entryProjection.CombatItem1ModifierId,
                        CombatItem2Id = entryProjection.CombatItem2Id,
                        CombatItem2Amount = entryProjection.CombatItem2Amount,
                        CombatItem2CraftedWeaponKey = entryProjection.CombatItem2CraftedWeaponKey,
                        CombatItem2ModifierId = entryProjection.CombatItem2ModifierId,
                        CombatItem3Id = entryProjection.CombatItem3Id,
                        CombatItem3Amount = entryProjection.CombatItem3Amount,
                        CombatItem3CraftedWeaponKey = entryProjection.CombatItem3CraftedWeaponKey,
                        CombatItem3ModifierId = entryProjection.CombatItem3ModifierId,
                        CombatHeadId = entryProjection.CombatHeadId,
                        CombatBodyId = entryProjection.CombatBodyId,
                        CombatLegId = entryProjection.CombatLegId,
                        CombatGlovesId = entryProjection.CombatGlovesId,
                        CombatCapeId = entryProjection.CombatCapeId,
                        CombatHorseId = entryProjection.CombatHorseId,
                        CombatHorseHarnessId = entryProjection.CombatHorseHarnessId,
                        ServerCreateContractResolved = entryProjection.ServerCreateContractResolved,
                        ServerCreateUseStringIdExactEquipmentPath = entryProjection.ServerCreateUseStringIdExactEquipmentPath,
                        ServerCreateInjectEquipment = entryProjection.ServerCreateInjectEquipment,
                        ServerCreatePreSpawnIncludesWeapons = entryProjection.ServerCreatePreSpawnIncludesWeapons,
                        ServerCreatePreSpawnIncludesArmorVisuals = entryProjection.ServerCreatePreSpawnIncludesArmorVisuals,
                        ServerCreatePreSpawnIncludesCapeVisual = entryProjection.ServerCreatePreSpawnIncludesCapeVisual,
                        ServerCreatePreSpawnIncludesMountVisuals = entryProjection.ServerCreatePreSpawnIncludesMountVisuals,
                        ServerCreatePayloadDiagnosticActive = entryProjection.ServerCreatePayloadDiagnosticActive,
                        ServerCreateRequestedProfile = entryProjection.ServerCreateRequestedProfile,
                        ServerCreateEffectiveProfile = entryProjection.ServerCreateEffectiveProfile,
                        Tier = entryProjection.Tier
                    };
                    sideState.Entries.Add(entryState);
                    state.EntriesById[entryState.EntryId] = entryState;

                    if (!string.IsNullOrWhiteSpace(entryState.PartyId) &&
                        state.PartiesById.TryGetValue(entryState.PartyId, out BattlePartyState partyState))
                    {
                        partyState.Entries.Add(entryState);
                    }
                }

                sideState.TroopIds = sideState.Entries
                    .Select(entry => ResolveSpawnTemplateId(entry))
                    .Where(characterId => !string.IsNullOrWhiteSpace(characterId))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }

            foreach (BattlePartyState partyState in state.PartiesById.Values)
            {
                partyState.TroopIds = partyState.Entries
                    .Select(entry => entry.CharacterId)
                    .Where(characterId => !string.IsNullOrWhiteSpace(characterId))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }

            state.FlatTroopIds = state.Sides
                .SelectMany(side => side.TroopIds)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            return state;
        }

        private static BattleRosterEntryProjectionState BuildEntryProjection(TroopStackInfo troop, string canonicalSideKey, string fallbackPartyId, int ordinal)
        {
            string spawnTemplateId = ResolveSpawnTemplateId(troop);
            if (troop == null || string.IsNullOrWhiteSpace(spawnTemplateId))
                return null;

            return new BattleRosterEntryProjectionState
            {
                EntryId = ResolveEntryId(troop, canonicalSideKey, fallbackPartyId, ordinal),
                SideId = canonicalSideKey,
                PartyId = string.IsNullOrWhiteSpace(troop.PartyId) ? fallbackPartyId : troop.PartyId,
                CharacterId = spawnTemplateId,
                OriginalCharacterId = ResolveOriginalCharacterId(troop),
                CampaignFormationClass = troop.CampaignFormationClass,
                SpawnTemplateId = spawnTemplateId,
                TroopName = troop.TroopName,
                CultureId = troop.CultureId,
                HeroId = troop.HeroId,
                HeroRole = troop.HeroRole,
                HeroOccupationId = troop.HeroOccupationId,
                HeroClanId = troop.HeroClanId,
                HeroTemplateId = troop.HeroTemplateId,
                HeroBodyProperties = troop.HeroBodyProperties,
                HeroLevel = troop.HeroLevel,
                HeroAge = troop.HeroAge,
                HeroIsFemale = troop.HeroIsFemale,
                CharacterLevel = troop.CharacterLevel,
                HeroTotalArmorSum = troop.HeroTotalArmorSum,
                IsPlayerCharacter = troop.IsPlayerCharacter,
                IsPlayerClanHero = troop.IsPlayerClanHero,
                HeroCanDieInBattle = troop.HeroCanDieInBattle,
                ForceUnconscious = troop.ForceUnconscious,
                Count = troop.Count,
                WoundedCount = troop.WoundedCount,
                IsHero = troop.IsHero,
                IsMounted = troop.IsMounted,
                IsRanged = troop.IsRanged,
                HasShield = troop.HasShield,
                HasThrown = troop.HasThrown,
                AttributeVigor = troop.AttributeVigor,
                AttributeControl = troop.AttributeControl,
                AttributeEndurance = troop.AttributeEndurance,
                SkillOneHanded = troop.SkillOneHanded,
                SkillTwoHanded = troop.SkillTwoHanded,
                SkillPolearm = troop.SkillPolearm,
                SkillBow = troop.SkillBow,
                SkillCrossbow = troop.SkillCrossbow,
                SkillThrowing = troop.SkillThrowing,
                SkillRiding = troop.SkillRiding,
                SkillAthletics = troop.SkillAthletics,
                SkillRoguery = troop.SkillRoguery,
                SkillMariner = troop.SkillMariner,
                SkillShipmaster = troop.SkillShipmaster,
                IsMariner = troop.IsMariner,
                BaseHitPoints = troop.BaseHitPoints,
                CurrentHitPoints = troop.CurrentHitPoints,
                PerkIds = troop.PerkIds != null ? new List<string>(troop.PerkIds) : new List<string>(),
                CaptainPerkEffects = CloneCaptainPerkEffects(troop.CaptainPerkEffects),
                CombatItem0Id = troop.CombatItem0Id,
                CombatItem0Amount = troop.CombatItem0Amount,
                CombatItem0CraftedWeaponKey = troop.CombatItem0CraftedWeaponKey,
                CombatItem0ModifierId = troop.CombatItem0ModifierId,
                CombatItem1Id = troop.CombatItem1Id,
                CombatItem1Amount = troop.CombatItem1Amount,
                CombatItem1CraftedWeaponKey = troop.CombatItem1CraftedWeaponKey,
                CombatItem1ModifierId = troop.CombatItem1ModifierId,
                CombatItem2Id = troop.CombatItem2Id,
                CombatItem2Amount = troop.CombatItem2Amount,
                CombatItem2CraftedWeaponKey = troop.CombatItem2CraftedWeaponKey,
                CombatItem2ModifierId = troop.CombatItem2ModifierId,
                CombatItem3Id = troop.CombatItem3Id,
                CombatItem3Amount = troop.CombatItem3Amount,
                CombatItem3CraftedWeaponKey = troop.CombatItem3CraftedWeaponKey,
                CombatItem3ModifierId = troop.CombatItem3ModifierId,
                CombatHeadId = troop.CombatHeadId,
                CombatBodyId = troop.CombatBodyId,
                CombatLegId = troop.CombatLegId,
                CombatGlovesId = troop.CombatGlovesId,
                CombatCapeId = troop.CombatCapeId,
                CombatHorseId = troop.CombatHorseId,
                CombatHorseHarnessId = troop.CombatHorseHarnessId,
                ServerCreateContractResolved = troop.ServerCreateContractResolved,
                ServerCreateUseStringIdExactEquipmentPath = troop.ServerCreateUseStringIdExactEquipmentPath,
                ServerCreateInjectEquipment = troop.ServerCreateInjectEquipment,
                ServerCreatePreSpawnIncludesWeapons = troop.ServerCreatePreSpawnIncludesWeapons,
                ServerCreatePreSpawnIncludesArmorVisuals = troop.ServerCreatePreSpawnIncludesArmorVisuals,
                ServerCreatePreSpawnIncludesCapeVisual = troop.ServerCreatePreSpawnIncludesCapeVisual,
                ServerCreatePreSpawnIncludesMountVisuals = troop.ServerCreatePreSpawnIncludesMountVisuals,
                ServerCreatePayloadDiagnosticActive = troop.ServerCreatePayloadDiagnosticActive,
                ServerCreateRequestedProfile = troop.ServerCreateRequestedProfile,
                ServerCreateEffectiveProfile = troop.ServerCreateEffectiveProfile,
                Tier = troop.Tier
            };
        }

        private static List<CaptainPerkEffectSnapshotMessage> CloneCaptainPerkEffects(
            IEnumerable<CaptainPerkEffectSnapshotMessage> effects)
        {
            return effects?
                .Where(effect => effect != null && !string.IsNullOrWhiteSpace(effect.PerkId))
                .Select(effect => new CaptainPerkEffectSnapshotMessage
                {
                    PerkId = effect.PerkId,
                    Bonus = effect.Bonus,
                    IncrementType = effect.IncrementType
                })
                .ToList() ?? new List<CaptainPerkEffectSnapshotMessage>();
        }

        private static BattlePartyModifierProjectionState BuildPartyModifierProjection(BattlePartyModifierSnapshotMessage modifierSnapshot)
        {
            if (modifierSnapshot == null)
                return new BattlePartyModifierProjectionState();

            return new BattlePartyModifierProjectionState
            {
                LeaderHeroId = modifierSnapshot.LeaderHeroId,
                OwnerHeroId = modifierSnapshot.OwnerHeroId,
                ScoutHeroId = modifierSnapshot.ScoutHeroId,
                QuartermasterHeroId = modifierSnapshot.QuartermasterHeroId,
                EngineerHeroId = modifierSnapshot.EngineerHeroId,
                SurgeonHeroId = modifierSnapshot.SurgeonHeroId,
                LeaderKingdomHasFraternalFleetDoctrine = modifierSnapshot.LeaderKingdomHasFraternalFleetDoctrine,
                Morale = modifierSnapshot.Morale,
                RecentEventsMorale = modifierSnapshot.RecentEventsMorale,
                MoraleChange = modifierSnapshot.MoraleChange,
                ContributionToBattle = modifierSnapshot.ContributionToBattle,
                LeaderLeadershipSkill = modifierSnapshot.LeaderLeadershipSkill,
                LeaderTacticsSkill = modifierSnapshot.LeaderTacticsSkill,
                ScoutScoutingSkill = modifierSnapshot.ScoutScoutingSkill,
                QuartermasterStewardSkill = modifierSnapshot.QuartermasterStewardSkill,
                EngineerEngineeringSkill = modifierSnapshot.EngineerEngineeringSkill,
                LeaderMedicineSkill = modifierSnapshot.LeaderMedicineSkill,
                SurgeonMedicineSkill = modifierSnapshot.SurgeonMedicineSkill,
                SurvivalMedicineSkill = modifierSnapshot.SurvivalMedicineSkill,
                PartyLeaderPerkIds = modifierSnapshot.PartyLeaderPerkIds != null ? new List<string>(modifierSnapshot.PartyLeaderPerkIds) : new List<string>(),
                ArmyCommanderPerkIds = modifierSnapshot.ArmyCommanderPerkIds != null ? new List<string>(modifierSnapshot.ArmyCommanderPerkIds) : new List<string>(),
                CaptainPerkIds = modifierSnapshot.CaptainPerkIds != null ? new List<string>(modifierSnapshot.CaptainPerkIds) : new List<string>(),
                ScoutPerkIds = modifierSnapshot.ScoutPerkIds != null ? new List<string>(modifierSnapshot.ScoutPerkIds) : new List<string>(),
                QuartermasterPerkIds = modifierSnapshot.QuartermasterPerkIds != null ? new List<string>(modifierSnapshot.QuartermasterPerkIds) : new List<string>(),
                EngineerPerkIds = modifierSnapshot.EngineerPerkIds != null ? new List<string>(modifierSnapshot.EngineerPerkIds) : new List<string>(),
                SurgeonPerkIds = modifierSnapshot.SurgeonPerkIds != null ? new List<string>(modifierSnapshot.SurgeonPerkIds) : new List<string>()
            };
        }

        private static BattlePartyModifierState BuildPartyModifierState(BattlePartyModifierProjectionState modifierProjection)
        {
            if (modifierProjection == null)
                return new BattlePartyModifierState();

            return new BattlePartyModifierState
            {
                LeaderHeroId = modifierProjection.LeaderHeroId,
                OwnerHeroId = modifierProjection.OwnerHeroId,
                ScoutHeroId = modifierProjection.ScoutHeroId,
                QuartermasterHeroId = modifierProjection.QuartermasterHeroId,
                EngineerHeroId = modifierProjection.EngineerHeroId,
                SurgeonHeroId = modifierProjection.SurgeonHeroId,
                LeaderKingdomHasFraternalFleetDoctrine = modifierProjection.LeaderKingdomHasFraternalFleetDoctrine,
                Morale = modifierProjection.Morale,
                RecentEventsMorale = modifierProjection.RecentEventsMorale,
                MoraleChange = modifierProjection.MoraleChange,
                ContributionToBattle = modifierProjection.ContributionToBattle,
                LeaderLeadershipSkill = modifierProjection.LeaderLeadershipSkill,
                LeaderTacticsSkill = modifierProjection.LeaderTacticsSkill,
                ScoutScoutingSkill = modifierProjection.ScoutScoutingSkill,
                QuartermasterStewardSkill = modifierProjection.QuartermasterStewardSkill,
                EngineerEngineeringSkill = modifierProjection.EngineerEngineeringSkill,
                LeaderMedicineSkill = modifierProjection.LeaderMedicineSkill,
                SurgeonMedicineSkill = modifierProjection.SurgeonMedicineSkill,
                SurvivalMedicineSkill = modifierProjection.SurvivalMedicineSkill,
                PartyLeaderPerkIds = modifierProjection.PartyLeaderPerkIds != null ? new List<string>(modifierProjection.PartyLeaderPerkIds) : new List<string>(),
                ArmyCommanderPerkIds = modifierProjection.ArmyCommanderPerkIds != null ? new List<string>(modifierProjection.ArmyCommanderPerkIds) : new List<string>(),
                CaptainPerkIds = modifierProjection.CaptainPerkIds != null ? new List<string>(modifierProjection.CaptainPerkIds) : new List<string>(),
                ScoutPerkIds = modifierProjection.ScoutPerkIds != null ? new List<string>(modifierProjection.ScoutPerkIds) : new List<string>(),
                QuartermasterPerkIds = modifierProjection.QuartermasterPerkIds != null ? new List<string>(modifierProjection.QuartermasterPerkIds) : new List<string>(),
                EngineerPerkIds = modifierProjection.EngineerPerkIds != null ? new List<string>(modifierProjection.EngineerPerkIds) : new List<string>(),
                SurgeonPerkIds = modifierProjection.SurgeonPerkIds != null ? new List<string>(modifierProjection.SurgeonPerkIds) : new List<string>()
            };
        }

        private static string ResolveEntryId(TroopStackInfo troop, string canonicalSideKey, string fallbackPartyId, int ordinal)
        {
            if (!string.IsNullOrWhiteSpace(troop?.EntryId))
                return troop.EntryId;

            string partyId = string.IsNullOrWhiteSpace(troop?.PartyId) ? fallbackPartyId : troop.PartyId;
            string originalCharacterId = ResolveOriginalCharacterId(troop) ?? "unknown";
            string characterId = ResolveSpawnTemplateId(troop) ?? "unknown";
            return (canonicalSideKey ?? "unknown") + "|" + (partyId ?? "party") + "|" + originalCharacterId + "|" + characterId + "|" + ordinal;
        }

        private static string ResolveSpawnTemplateId(TroopStackInfo troop)
        {
            if (troop == null)
                return null;

            return !string.IsNullOrWhiteSpace(troop.SpawnTemplateId)
                ? troop.SpawnTemplateId
                : troop.CharacterId;
        }

        private static string ResolveSpawnTemplateId(BattleRosterEntryProjectionState entry)
        {
            if (entry == null)
                return null;

            return !string.IsNullOrWhiteSpace(entry.SpawnTemplateId)
                ? entry.SpawnTemplateId
                : entry.CharacterId;
        }

        private static string ResolveSpawnTemplateId(RosterEntryState entry)
        {
            if (entry == null)
                return null;

            return !string.IsNullOrWhiteSpace(entry.SpawnTemplateId)
                ? entry.SpawnTemplateId
                : entry.CharacterId;
        }

        private static string ResolveOriginalCharacterId(TroopStackInfo troop)
        {
            if (troop == null)
                return null;

            return !string.IsNullOrWhiteSpace(troop.OriginalCharacterId)
                ? troop.OriginalCharacterId
                : troop.CharacterId;
        }

        private static string NormalizeSideKey(string sideText)
        {
            if (string.Equals(sideText, "Attacker", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(sideText, "attacker", StringComparison.OrdinalIgnoreCase))
            {
                return "attacker";
            }

            if (string.Equals(sideText, "Defender", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(sideText, "defender", StringComparison.OrdinalIgnoreCase))
            {
                return "defender";
            }

            return string.IsNullOrWhiteSpace(sideText) ? "unknown" : sideText.Trim().ToLowerInvariant();
        }
    }
}
