using System; // Підключаємо базові типи .NET (Exception)
using System.Collections;
using System.Collections.Generic; // Підключаємо List<> для списків у DTO
using CoopSpectator.DedicatedHelper; // SendStartMission / SendEndMission до Dedicated Helper (Етап 3b)
using CoopSpectator.Infrastructure; // Підключаємо логер і UI feedback
using CoopSpectator.Network; // Підключаємо NetworkRole для перевірки ролі
using CoopSpectator.Network.Messages; // Підключаємо DTO + кодек для BATTLE_START:{json}
using TaleWorlds.CampaignSystem; // Підключаємо Campaign (для доступу до поточної кампанії)
using TaleWorlds.CampaignSystem.Party; // Підключаємо MobileParty (партія гравця в кампанії)
using TaleWorlds.MountAndBlade; // Підключаємо Mission (детекція входу в місію/битву)
using System.Reflection; // Reflection для mission-safe fallback ids героїв/лордів із кампанії.
using System.Linq;
using System.Globalization;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.Map;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using Helpers;
using TaleWorlds.ObjectSystem;
using CoopSpectator.Campaign.Capture;
using CoopSpectator.Campaign.Hideout;
using CoopSpectator.Campaign.LandBattle;
using CoopSpectator.Campaign.LordsHall;
using CoopSpectator.Campaign.Relief;
using CoopSpectator.Campaign.SallyOut;
using CoopSpectator.Campaign.SiegeAmbush;
using CoopSpectator.Campaign.SiegeAssault;
using CoopSpectator.Infrastructure.LordsHall;
using CoopSpectator.Infrastructure.Hideout;
using CoopSpectator.Infrastructure.Relief;
using CoopSpectator.Infrastructure.SallyOut;
using CoopSpectator.Infrastructure.SiegeAmbush;

namespace CoopSpectator.Campaign // Тримаємо battle/campaign логіку в одному namespace
{ // Починаємо блок простору імен
    /// <summary> // Документуємо клас
    /// Детектор старту битви/місії у хоста: // Пояснюємо, що ми детектимо
    /// коли `Mission.Current` переходить з null → не-null, // Описуємо основний сигнал
    /// ми відправляємо клієнтам `BATTLE_START:{json}`. // Описуємо результат
    /// </summary> // Завершуємо XML-коментар
    public sealed partial class BattleDetector // Оголошуємо sealed сервіс-клас (стан + простий tick)
    { // Починаємо блок класу
        private const string SyntheticAllCampaignTroopsBattleId = "synthetic_all_campaign_troops";
        private const string SyntheticLiveHeroesBattleId = "synthetic_live_heroes";
        private const int SyntheticHeroCompanionLimit = 12;
        private const int SyntheticHeroLordLimit = 12;
        private bool _wasInMissionLastTick; // Пам'ятаємо стан попереднього тіку: чи вже була активна місія
        private bool _hasSentBattleStartForThisMission; // Прапорець, щоб не відправляти BATTLE_START багато разів за одну місію
        private bool _hasSuppressedBattleStartForUnsupportedMission;
        private string _lastConsumedBattleResultKey;
        private string _lastMissionExitRequestedBattleResultKey;
        private string _lastMissionExitFailedBattleResultKey;
        private string _battleResultCampaignContextId;
        private TaleWorlds.CampaignSystem.Campaign _battleResultCampaignContext;
        private CoopBattleResultApplicationLease _battleResultApplicationLease;
        private bool _battleResultApplicationLeaseIsLegacy;
        private string _preExitBattleResultWritebackAppliedKey;
        private BattleResultWritebackSummary _preExitBattleResultWritebackSummary;
        private readonly CoopBattleResultApplicationGate _battleResultApplicationGate =
            new CoopBattleResultApplicationGate();
        private string _cachedHostAftermathRewardResultKey;
        private BattleResultWritebackSummary.RewardProjectionSummary _cachedHostAftermathRewardProjection;
        private string _cachedHostAftermathRewardAuditResultKey;
        private RewardStateAuditSnapshot _cachedHostAftermathRewardAuditSnapshot;
        private string _cachedHostAftermathLootResultKey;
        private BattleResultWritebackSummary.LootAftermathSummary _cachedHostAftermathLootSummary;
        private string _cachedHostAftermathMainPartyPreviewResultKey;
        private string _cachedHostAftermathFinalSiegeDefenderPreviewResultKey;
        private string _cachedHostAftermathFinalLandBattleDefeatedSidePreviewResultKey;
        private bool _cachedHostAftermathMainPartyPreviewHeroHpApplied;
        private readonly Dictionary<string, int> _cachedHostAftermathMainPartyPreviewHeroHitPointsByHeroId = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private string _cachedFinalLandBattleEndHealingResultKey;
        private readonly Dictionary<string, int> _cachedFinalLandBattleEndHealingByHeroId = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private DateTime _missionEnteredUtc;
        private DateTime _nextMissionBattleResultPollUtc;
        private DateTime _nextBattleStartAttemptUtc;
        private DateTime _nextBattleStartWaitLogUtc;
        private static string _activeBattleInstanceId;
        private static readonly List<string> _pendingLordsHallCaptainEntryIds = new List<string>();
        private static readonly List<FrozenCaptainCombatGroupSnapshotMessage> _pendingLordsHallCaptainCombatGroups = new List<FrozenCaptainCombatGroupSnapshotMessage>();
        private static readonly List<CoopBattleResultBridgeFile.BattleResultEntrySnapshot> _pendingLordsHallPrisonerEntries = new List<CoopBattleResultBridgeFile.BattleResultEntrySnapshot>();
        private static readonly List<CoopBattleResultBridgeFile.BattleResultEntrySnapshot> _pendingLordsHallCasualtyEntries = new List<CoopBattleResultBridgeFile.BattleResultEntrySnapshot>();
        private static string _pendingLordsHallSettlementId = string.Empty;
        private static SyntheticRosterMode _syntheticRosterMode;
        private static readonly Dictionary<string, object> CachedDefaultSkillObjects = new Dictionary<string, object>(StringComparer.Ordinal);
        private static readonly Dictionary<string, object> CachedDefaultCharacterAttributeObjects = new Dictionary<string, object>(StringComparer.Ordinal);
        private static List<object> _cachedPerkObjects;
        private static List<CoopTestBattleMultiplayerSeed> _cachedCoopTestBattleXmlSeeds;
        private static bool _cachedCoopTestBattleXmlSeedsLoaded;
        private static readonly object CoopTestBattleXmlSeedCacheLock = new object();
        private static Dictionary<string, string> _cachedCoopTestBattleXmlItemCraftingTemplates;
        private static bool _cachedCoopTestBattleXmlItemCraftingTemplatesLoaded;
        private static readonly object CoopTestBattleXmlItemTemplateCacheLock = new object();
        private const string CoopRoleMatrixStreamTestBastardSwordId = "mp_coop_test_bastard_sword";
        private const int CoopRoleMatrixStreamLogicalMatrixCount = 14640;
        private const string CoopShieldBannersBaseCharacterId = "mp_coop_heavy_infantry_empire_troop";
        private const string CoopShieldBannersWeaponId = "mp_empire_spatha";
        private const string CoopShieldBannersAttackerBannerCode = "11.163.166.1528.1528.764.764.1.0.0.133.171.171.483.483.764.764.0.0.0";
        private const string CoopShieldBannersDefenderBannerCode = "35.116.116.1528.1528.766.740.1.0.0.510.19.171.1528.353.758.658.0.0.0.510.19.171.1528.398.760.845.0.0.0";
        private const uint CoopShieldBannersAttackerColor = 0xFF744C38u;
        private const uint CoopShieldBannersAttackerColor2 = 0xFFFFB53Eu;
        private const uint CoopShieldBannersDefenderColor = 0xFF2F4F7Fu;
        private const uint CoopShieldBannersDefenderColor2 = 0xFFE6F2FFu;
        private static string _lastRoleMatrixStreamMissingRoleLogKey = string.Empty;

        private static readonly CoopTestBattleShieldBannerCase[] CoopShieldBannerAttackerCases =
        {
            new CoopTestBattleShieldBannerCase("kite_druzhinnik", "Druzhinnik Kite", "cs_mirror_steel_druzhinnik_kite_shield_ba59e959", "sturgia", true),
            new CoopTestBattleShieldBannerCase("kite_leaf", "Leaf Kite", "cs_mirror_sturgia_infantry_shield_a_fb5378c8", "sturgia", true),
            new CoopTestBattleShieldBannerCase("round_heavy", "Heavy Round", "cs_mirror_heavy_round_shield_0a3b91c5", "sturgia", true),
            new CoopTestBattleShieldBannerCase("heater_flat", "Flat Heater", "cs_mirror_flat_heater_shield_08d567b2", "vlandia", true)
        };

        private static readonly CoopTestBattleShieldBannerCase[] CoopShieldBannerDefenderCases =
        {
            new CoopTestBattleShieldBannerCase("adarga_large", "Large Adarga", "cs_mirror_large_adarga_fb43111b", "aserai", true),
            new CoopTestBattleShieldBannerCase("adarga", "Adarga", "cs_mirror_adarga_f404925f", "aserai", true),
            new CoopTestBattleShieldBannerCase("heater_small", "Small Heater", "cs_mirror_small_heater_shield_ed6bb42c", "vlandia", true),
            new CoopTestBattleShieldBannerCase("targe_battania", "Battania Targe", "cs_mirror_battania_shield_targe_a_1b5bdb5f", "battania", true)
        };

        private enum SyntheticRosterMode
        {
            None = 0,
            AllCampaignTroops = 1,
            LiveHeroes = 2
        }

        private sealed class CampaignSceneSelectionContext
        {
            public string BattleSceneName { get; set; }
            public string WorldMapSceneName { get; set; }
            public int MapPatchSceneIndex { get; set; } = -1;
            public float MapPatchNormalizedX { get; set; }
            public float MapPatchNormalizedY { get; set; }
            public bool IsFixedSiegeScene { get; set; }
            public string Source { get; set; }
        }

        private sealed class CampaignBattleSpawnBudgetContext
        {
            public int BattleSizeBudget { get; set; }
            public int RequestedBattleSize { get; set; }
            public bool RemoveCorpsesImmediately { get; set; }
            public bool CullRiderlessMounts { get; set; }
            public bool NavalCrewMorale { get; set; }
            public int ReinforcementWaveCount { get; set; }
            public string Source { get; set; }
        }

        private sealed class BattleSideAppearanceSnapshot
        {
            public string CultureId { get; set; }
            public uint Color { get; set; }
            public uint Color2 { get; set; }
            public string BannerCode { get; set; }
            public string Source { get; set; }

            public bool HasAnyData =>
                !string.IsNullOrWhiteSpace(CultureId) ||
                Color != 0u ||
                Color2 != 0u ||
                !string.IsNullOrWhiteSpace(BannerCode);
        }

        private sealed class CoopTestBattleShieldBannerCase
        {
            public CoopTestBattleShieldBannerCase(
                string caseId,
                string label,
                string shieldId,
                string cultureId,
                bool usesTableau)
            {
                CaseId = caseId;
                Label = label;
                ShieldId = shieldId;
                CultureId = cultureId;
                UsesTableau = usesTableau;
            }

            public string CaseId { get; }
            public string Label { get; }
            public string ShieldId { get; }
            public string CultureId { get; }
            public bool UsesTableau { get; }
        }

        private sealed class EncounterPartyWritebackState
        {
            public string PartyId { get; set; }
            public PartyBase PartyBase { get; set; }
            public MobileParty MobileParty { get; set; }
            public TroopRoster MemberRoster { get; set; }
            public CharacterObject CaptainCharacter { get; set; }
            public bool IsMainParty { get; set; }
        }

        private sealed class BattleResultCharacterAggregate
        {
            public string SideId { get; set; }
            public string PartyId { get; set; }
            public string IdentityKey { get; set; }
            public string HeroId { get; set; }
            public string OriginalCharacterId { get; set; }
            public string CharacterId { get; set; }
            public string TroopName { get; set; }
            public bool IsHero { get; set; }
            public int SnapshotCount { get; set; }
            public int SnapshotWoundedCount { get; set; }
            public int ActiveCount { get; set; }
            public int RemovedCount { get; set; }
            public int KilledCount { get; set; }
            public int UnconsciousCount { get; set; }
            public int RoutedCount { get; set; }
            public int OtherRemovedCount { get; set; }
            public int ScoreHitCount { get; set; }
            public float DamageDealt { get; set; }
            public float DamageTaken { get; set; }

            public int DesiredCount => IsHero
                ? Math.Max(0, SnapshotCount)
                : Math.Max(0, SnapshotCount - Math.Max(0, KilledCount));

            public int DesiredWoundedCount => IsHero
                ? Math.Max(0, SnapshotWoundedCount)
                : Math.Max(0, Math.Min(DesiredCount, SnapshotWoundedCount + Math.Max(0, UnconsciousCount)));

            public bool HeroShouldBeKilled => IsHero && ActiveCount <= 0 && KilledCount > 0;

            public bool HeroShouldBeWounded => IsHero && ActiveCount <= 0 && KilledCount <= 0 && UnconsciousCount > 0;
        }

        private sealed class BattleResultWritebackSummary
        {
            public sealed class LootItemEntrySummary
            {
                public string ItemId { get; set; }
                public int Amount { get; set; }
            }

            public sealed class RewardProjectionSummary
            {
                public bool Ready { get; set; }
                public bool UsedCommittedMapEventResults { get; set; }
                public bool UsedMapEventContribution { get; set; }
                public bool MainPartyOnWinnerSide { get; set; }
                public bool UsedSnapshotContribution { get; set; }
                public string Source { get; set; }
                public string WinnerSide { get; set; }
                public string MainPartySide { get; set; }
                public float WinnerRenownValue { get; set; }
                public float WinnerInfluenceValue { get; set; }
                public float ContributionShare { get; set; }
                public float ProjectedRenown { get; set; }
                public float ProjectedInfluence { get; set; }
                public float ProjectedMoraleChange { get; set; }
                public int ProjectedGoldGain { get; set; }
                public int ProjectedGoldLoss { get; set; }
                public int ProjectedGoldDelta => ProjectedGoldGain - ProjectedGoldLoss;
            }

            public sealed class RewardApplySummary
            {
                public bool Attempted { get; set; }
                public bool Applied { get; set; }
                public bool SkippedCommittedResults { get; set; }
                public bool AuditReady { get; set; }
                public bool AppliedGold { get; set; }
                public bool AppliedMorale { get; set; }
                public bool AppliedRenown { get; set; }
                public bool AppliedInfluence { get; set; }
                public int GoldDeltaApplied { get; set; }
                public float MoraleApplied { get; set; }
                public float RenownApplied { get; set; }
                public float InfluenceApplied { get; set; }
                public int ActualGoldDelta { get; set; }
                public float ActualMoraleDelta { get; set; }
                public float ActualRenownDelta { get; set; }
                public float ActualInfluenceDelta { get; set; }
                public string AuditSource { get; set; }
                public string Source { get; set; }
            }

            public sealed class LootAftermathSummary
            {
                public bool Ready { get; set; }
                public string Source { get; set; }
                public string PrisonerSource { get; set; }
                public int LootMemberCount { get; set; }
                public int LootPrisonerCount { get; set; }
                public int LootItemStacks { get; set; }
                public int LootItemUnits { get; set; }
                public string LootMemberSample { get; set; }
                public string LootPrisonerSample { get; set; }
                public string LootItemSample { get; set; }
                public List<LootTroopEntrySummary> PrisonerEntries { get; } = new List<LootTroopEntrySummary>();
                public List<LootItemEntrySummary> ItemEntries { get; } = new List<LootItemEntrySummary>();
            }

            public sealed class LootTroopEntrySummary
            {
                public string CharacterId { get; set; }
                public int Amount { get; set; }
            }

            public sealed class LootApplySummary
            {
                public bool Attempted { get; set; }
                public bool Applied { get; set; }
                public bool SkippedCommittedResults { get; set; }
                public string Source { get; set; }
                public int PrisonerStacksApplied { get; set; }
                public int PrisonerUnitsApplied { get; set; }
                public int ItemStacksApplied { get; set; }
                public int ItemUnitsApplied { get; set; }
            }

            public int Aggregates { get; set; }
            public int EncounterParties { get; set; }
            public int ResolvedPartyAggregates { get; set; }
            public int RegularTroopsAdjusted { get; set; }
            public int HeroWoundsApplied { get; set; }
            public int HeroDeathsApplied { get; set; }
            public int HeroHitPointsAdjusted { get; set; }
            public int HeroHitPointLossApplied { get; set; }
            public int TroopXpApplied { get; set; }
            public float HeroSkillXpApplied { get; set; }
            public float HeroRawXpApplied { get; set; }
            public Dictionary<string, float> HeroSkillXpByHeroAndSkill { get; } =
                new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
            public int UnresolvedPartyAggregates { get; set; }
            public int UnresolvedCombatEvents { get; set; }
            public RewardProjectionSummary RewardProjection { get; } = new RewardProjectionSummary();
            public RewardApplySummary RewardApply { get; } = new RewardApplySummary();
            public LootAftermathSummary LootAftermath { get; } = new LootAftermathSummary();
            public LootApplySummary LootApply { get; } = new LootApplySummary();
            public List<string> AdjustedSamples { get; } = new List<string>();
            public List<string> UnresolvedSamples { get; } = new List<string>();
        }

        private sealed class FallbackCombatXpParticipant
        {
            public CharacterObject Character { get; set; }
            public Hero Hero { get; set; }
            public int Weight { get; set; }
            public List<CaptainPerkEffectSnapshotMessage> GlobalCaptainPerkEffects { get; set; } = new List<CaptainPerkEffectSnapshotMessage>();
        }

        private sealed class TroopCombatXpAccumulator
        {
            public EncounterPartyWritebackState PartyState { get; set; }
            public CharacterObject Character { get; set; }
            public int RawXp { get; set; }
            public int? CalculatedBattleXp { get; set; }
        }

        private sealed class HeroXpAuditSnapshot
        {
            public Hero Hero { get; set; }
            public int TotalXp { get; set; }
            public Dictionary<string, float> SkillXpById { get; set; }
        }

        private sealed class RewardStateAuditSnapshot
        {
            public string LeaderHeroId { get; set; }
            public string ClanId { get; set; }
            public int Gold { get; set; }
            public float ClanRenown { get; set; }
            public float ClanInfluence { get; set; }
            public float RecentEventsMorale { get; set; }
            public string Source { get; set; }
        }

        private static void ResetCombatProfileLookupCaches()
        {
            CachedDefaultSkillObjects.Clear();
            CachedDefaultCharacterAttributeObjects.Clear();
            _cachedPerkObjects = null;
        }

        public static bool IsSyntheticAllCampaignTroopsRosterEnabled()
        {
            return _syntheticRosterMode == SyntheticRosterMode.AllCampaignTroops;
        }

        public static string SetSyntheticAllCampaignTroopsRosterEnabled(bool enabled)
        {
            _syntheticRosterMode = enabled ? SyntheticRosterMode.AllCampaignTroops : SyntheticRosterMode.None;
            string summary = enabled
                ? BuildSyntheticAllCampaignTroopsPreviewSummary()
                : "disabled";
            ModLogger.Info(
                "BattleDetector: synthetic all-campaign-troops test roster " +
                (enabled ? "enabled" : "disabled") +
                ". Summary=" + summary + ".");
            return summary;
        }

        public static bool IsSyntheticLiveHeroesRosterEnabled()
        {
            return _syntheticRosterMode == SyntheticRosterMode.LiveHeroes;
        }

        public static string SetSyntheticLiveHeroesRosterEnabled(bool enabled)
        {
            _syntheticRosterMode = enabled ? SyntheticRosterMode.LiveHeroes : SyntheticRosterMode.None;
            string summary = enabled
                ? BuildSyntheticLiveHeroesPreviewSummary()
                : "disabled";
            ModLogger.Info(
                "BattleDetector: synthetic live-heroes test roster " +
                (enabled ? "enabled" : "disabled") +
                ". Summary=" + summary + ".");
            return summary;
        }

        public static string GetSyntheticRosterStatusSummary()
        {
            switch (_syntheticRosterMode)
            {
                case SyntheticRosterMode.AllCampaignTroops:
                    return "ALL_CAMPAIGN_TROOPS";
                case SyntheticRosterMode.LiveHeroes:
                    return "LIVE_HEROES";
                default:
                    return "OFF";
            }
        }

        public static bool IsCoopTestBattleEnabled()
        {
            return CoopTestBattleOptions.Enabled;
        }

        public static string SetCoopTestBattleEnabled(bool enabled)
        {
            CoopTestBattleOptions.SetEnabled(enabled);
            if (enabled)
                _syntheticRosterMode = SyntheticRosterMode.None;

            string summary = enabled
                ? BuildCoopTestBattlePreviewSummary()
                : "disabled";
            ModLogger.Info(
                "BattleDetector: coop test battle " +
                (enabled ? "enabled" : "disabled") +
                ". Summary=" + summary + ".");
            return summary;
        }

        public static string GetCoopTestBattleStatusSummary()
        {
            return CoopTestBattleOptions.GetStatusSummary();
        }

        public void Tick() // Метод, який треба викликати кожен кадр з головного потоку (наприклад з SubModule.OnApplicationTick)
        { // Починаємо блок методу
            RefreshBattleResultCampaignContext();

            // No stale result polling or roster work while the loaded world is
            // waiting for the old owned mission to finish teardown.
            if (!CoopCampaignMissionHost.CanAttemptBattleStart) return;

            if (GameNetwork.IsClient) // MP-клієнт не повинен керувати dedicated helper під час join/load місії.
            {
                bool isHostedCampaignBattleClient = IsHostedLocalCampaignBattleClient();
                bool isInMissionForClient = Mission.Current != null;
                if (isHostedCampaignBattleClient && isInMissionForClient)
                    TryHandleBattleResultMissionExit();

                _wasInMissionLastTick = isInMissionForClient;
                if (!isInMissionForClient)
                {
                    _hasSentBattleStartForThisMission = false;
                    _hasSuppressedBattleStartForUnsupportedMission = false;
                    ResetMissionExitState();
                    _nextBattleStartAttemptUtc = DateTime.MinValue;
                    _nextBattleStartWaitLogUtc = DateTime.MinValue;
                }
                return;
            }
            if (Mission.Current != null && _wasInMissionLastTick)
                TryHandleBattleResultMissionExit();

            bool isInMissionNow = IsCooperativeBattleMission(Mission.Current); // Визначаємо чи зараз є активна бойова місія

            if (!isInMissionNow) // Якщо місії немає, значить ми не в битві (або вже вийшли з неї)
            { // Починаємо блок if
                TryMaintainMainPartyBattleResultPreviewAfterMissionExit();
                if (TaleWorlds.CampaignSystem.Campaign.Current != null)
                    TryConsumeBattleResultWritebackAudit();
                TryResetPendingLordsHallStageStateIfOrphaned();
                ResetMissionExitState();
                if (_wasInMissionLastTick && ShouldNotifyDedicatedHelper()) // Щойно вийшли з місії — сказати Dedicated Helper end_mission (якщо ми не спектатор-клієнт)
                { // Починаємо блок if
                    // Dedicated mission teardown is now driven by the dedicated process after authoritative battle completion.
                } // Завершуємо блок if
                _wasInMissionLastTick = false; // Оновлюємо стан "було в місії" на false
                _hasSentBattleStartForThisMission = false; // Скидаємо прапорець, щоб наступна місія могла знову надіслати BATTLE_START
                _hasSuppressedBattleStartForUnsupportedMission = false;
                _nextBattleStartAttemptUtc = DateTime.MinValue;
                _nextBattleStartWaitLogUtc = DateTime.MinValue;
                ResetIfMissionEnded(); // Тримаємо стан консистентним
                return; // Виходимо, бо поки що нема старту битви для відправки
            } // Завершуємо блок if

            if (_wasInMissionLastTick) // Якщо ми вже були в місії на попередньому тіку, значить "старт" вже минув
            { // Починаємо блок if
                TryStartMissionForCurrentRole();
                return; // Виходимо, щоб не відправляти повторно
            } // Завершуємо блок if

            _wasInMissionLastTick = true; // Фіксуємо, що ми щойно увійшли в місію
            // Діагностика: лог при вході в місію (битва в кампанії або інша сцена), щоб перевірити чи Tick бачить Mission.Current
            TryResetPendingLordsHallStageStateIfOrphaned();
            _missionEnteredUtc = DateTime.UtcNow;
            _activeBattleInstanceId = Guid.NewGuid().ToString("N");
            _lastMissionExitRequestedBattleResultKey = null;
            _lastMissionExitFailedBattleResultKey = null;
            _cachedHostAftermathRewardResultKey = null;
            _cachedHostAftermathRewardProjection = null;
            _cachedHostAftermathRewardAuditResultKey = null;
            _cachedHostAftermathRewardAuditSnapshot = null;
            _cachedHostAftermathLootResultKey = null;
            _cachedHostAftermathLootSummary = null;
            _cachedHostAftermathMainPartyPreviewResultKey = null;
            _cachedHostAftermathFinalSiegeDefenderPreviewResultKey = null;
            _cachedHostAftermathFinalLandBattleDefeatedSidePreviewResultKey = null;
            _cachedHostAftermathMainPartyPreviewHeroHpApplied = false;
            _cachedHostAftermathMainPartyPreviewHeroHitPointsByHeroId.Clear();
            _cachedFinalLandBattleEndHealingResultKey = null;
            _cachedFinalLandBattleEndHealingByHeroId.Clear();
            _nextMissionBattleResultPollUtc = DateTime.MinValue;
            _nextBattleStartAttemptUtc = DateTime.MinValue;
            _nextBattleStartWaitLogUtc = DateTime.MinValue;
            TryAttachCampaignBattleDamageDiagnosticsMissionLogic();
            ModLogger.Info("BattleDetector: mission entered (Mission.Current set). Notifying dedicated if applicable.");
            TryStartMissionForCurrentRole();
        } // Завершуємо блок методу

        private static bool IsCooperativeBattleMission(Mission mission)
        {
            if (mission == null)
                return false;

            try
            {
                MapEvent battle =
                    PlayerEncounter.Battle ??
                    PlayerEncounter.EncounteredBattle ??
                    MobileParty.MainParty?.MapEvent;
                if (battle != null)
                    return true;
            }
            catch
            {
            }

            string sceneName = SafeMissionSceneName(mission);
            bool isExplicitBattleRuntime =
                GameNetwork.IsClient ||
                GameNetwork.IsServer ||
                CoopTestBattleOptions.Enabled;
            return isExplicitBattleRuntime &&
                   SceneRuntimeClassifier.IsSceneAwareBattleRuntimeScene(sceneName);
        }

        private static bool ShouldSendBattleStart() // Перевіряємо чи поточний інстанс гри має право надсилати BATTLE_START
        { // Починаємо блок методу
            if (CoopRuntime.Network == null) // Перевіряємо що NetworkManager ініціалізований
            { // Починаємо блок if
                return false; // Повертаємо false, бо без мережі немає куди надсилати
            } // Завершуємо блок if

            if (!CoopRuntime.Network.IsRunning) // Перевіряємо що мережа реально запущена (сервер активний)
            { // Починаємо блок if
                return false; // Повертаємо false, бо сервер ще не стартував
            } // Завершуємо блок if

            if (CoopRuntime.Network.Role != NetworkRole.Server) // Перевіряємо що ми саме хост/сервер
            { // Починаємо блок if
                return false; // Повертаємо false, бо клієнт не має розсилати battle події
            } // Завершуємо блок if

            return true; // Повертаємо true, бо ми сервер і можемо надсилати BATTLE_START
        } // Завершуємо блок методу

        /// <summary>Чи треба повідомляти Dedicated Helper (start_mission/end_mission). True для хоста кампанії або TCP-сервера, false для спектатор-клієнта.</summary>
        private static bool ShouldNotifyDedicatedHelper()
        {
            if (CoopRuntime.Network == null) return true; // Нема мережі — це кампанія-хост, дедик на цій машині керується тут
            if (CoopRuntime.Network.Role == NetworkRole.Client) return false; // Спектатор не керує дедиком
            return true; // Сервер або інший випадок — керуємо
        }

        private void ResetIfMissionEnded() // Helper: тримаємо внутрішній стан коректним, коли місія завершилась
        { // Починаємо блок методу
            if (IsCooperativeBattleMission(Mission.Current)) // Якщо бойова місія активна, ми нічого не скидаємо
            { // Починаємо блок if
                return; // Виходимо, бо ми все ще в місії
            } // Завершуємо блок if

            _wasInMissionLastTick = false; // Скидаємо "було в місії" — ми вже не в місії
            _hasSentBattleStartForThisMission = false; // Дозволяємо наступній місії знову відправити BATTLE_START
            _hasSuppressedBattleStartForUnsupportedMission = false;
            _nextBattleStartAttemptUtc = DateTime.MinValue;
            _nextBattleStartWaitLogUtc = DateTime.MinValue;
        } // Завершуємо блок методу

        private void TryStartMissionForCurrentRole()
        {
            if (_hasSentBattleStartForThisMission || CoopHostOpenSeaOpening.IsNativeCaptureMission(Mission.Current))
                return;

            // Check the owned session before scene validation and expensive
            // participant/equipment capture. All supported battle types share
            // this entry; do not fall back to a different server after save load.
            if (!CoopCampaignMissionHost.CanAttemptBattleStart)
                return;

            if (TryGetUnsupportedCoopMissionReason(out string unsupportedReason, out string unsupportedSummary))
            {
                if (!_hasSuppressedBattleStartForUnsupportedMission)
                {
                    _hasSuppressedBattleStartForUnsupportedMission = true;
                    _nextBattleStartAttemptUtc = DateTime.MaxValue;
                    _nextBattleStartWaitLogUtc = DateTime.MaxValue;
                    UiFeedback.ShowMessageDeferred(unsupportedReason == CoopUnownedNavalMission.Reason
                        ? CoopUnownedNavalMission.PlayerMessage
                        : "Coop: цей бій тимчасово не підтримується. Грай його локально на хості.");
                    ModLogger.Info(
                        "BattleDetector: suppressed coop battle start for unsupported mission. " +
                        "Reason=" + (unsupportedReason ?? "unknown") + " " +
                        (unsupportedSummary ?? "Summary=none") + ".");
                }

                return;
            }

            DateTime nowUtc = DateTime.UtcNow;
            if (_nextBattleStartAttemptUtc != DateTime.MinValue && nowUtc < _nextBattleStartAttemptUtc)
                return;

            bool started = false;
            if (ShouldSendBattleStart())
                started = TrySendBattleStart();
            else if (ShouldNotifyDedicatedHelper())
                started = TryStartDedicatedMissionForCampaignHost();

            if (started)
            {
                _nextBattleStartAttemptUtc = DateTime.MinValue;
                _nextBattleStartWaitLogUtc = DateTime.MinValue;
            }
            else
            {
                _nextBattleStartAttemptUtc = nowUtc.AddMilliseconds(750);
            }
        }

        private static bool TryGetUnsupportedCoopMissionReason(out string reason, out string summary)
        {
            reason = null;
            summary = null;

            try
            {
                Mission mission = Mission.Current;
                MapEvent battle = PlayerEncounter.Battle ?? PlayerEncounter.EncounteredBattle ?? MobileParty.MainParty?.MapEvent;
                Settlement encounterSettlement = ResolveEncounterSettlementSafe(battle);
                string missionScene = mission?.SceneName ?? string.Empty;
                bool isHideoutBattle = battle?.IsHideoutBattle ?? false;
                bool isHideoutSettlement = encounterSettlement?.IsHideout ?? false;
                bool isSiegeAssault = battle?.IsSiegeAssault ?? false;
                bool isSiegeAmbush = battle?.IsSiegeAmbush ?? false;
                bool isBlockadeBattle = battle?.IsBlockade ?? false;
                bool isBlockadeSallyOutBattle = battle?.IsBlockadeSallyOut ?? false;

                summary =
                    "MissionScene=" + (string.IsNullOrWhiteSpace(missionScene) ? "null" : missionScene) +
                    " BattleType=" + (battle != null ? battle.EventType.ToString() : "none") +
                    " IsHideoutBattle=" + isHideoutBattle +
                    " IsHideoutSettlement=" + isHideoutSettlement +
                    " IsSiegeAssault=" + isSiegeAssault +
                    " IsSiegeAmbush=" + isSiegeAmbush +
                    " IsBlockade=" + isBlockadeBattle +
                    " IsBlockadeSallyOut=" + isBlockadeSallyOutBattle +
                    " SiegeState=" + (encounterSettlement?.CurrentSiegeState.ToString() ?? "none") +
                    " Settlement=" + (encounterSettlement?.StringId ?? "none") +
                    " EncounteredParty=" + (TryGetStringId(PlayerEncounter.EncounteredParty) ?? "none");

                if (IsUnownedNavalMission(mission))
                {
                    reason = CoopUnownedNavalMission.Reason;
                    return true;
                }

                if (isHideoutBattle || isHideoutSettlement || LooksLikeUnsupportedHideoutScene(missionScene))
                {
                    bool dayHideoutValid =
                        TryValidateSupportedDayHideoutAssaultMission(
                            mission,
                            out string dayHideoutDiagnostics);
                    bool nightHideoutValid =
                        HideoutAmbushCampaignBattleAdapter.TryValidateActiveMission(
                            battle,
                            encounterSettlement,
                            mission,
                            out string nightHideoutDiagnostics);
                    if (!dayHideoutValid && !nightHideoutValid)
                    {
                        reason = "hideout-coop-contract-invalid";
                        summary +=
                            " DayHideoutDiagnostics={" + dayHideoutDiagnostics + "}" +
                            " NightHideoutDiagnostics={" + nightHideoutDiagnostics + "}";
                        return true;
                    }

                    summary += nightHideoutValid
                        ? " HideoutMode=isolated-night-ambush"
                        : " HideoutMode=isolated-day-assault";
                }

                if (isBlockadeBattle || isBlockadeSallyOutBattle)
                {
                    reason = "blockade";
                    return true;
                }

                if (SallyOutCampaignBattleAdapter.IsCampaignBattle(battle) &&
                    !SallyOutCampaignBattleAdapter.TryValidateActiveMission(
                        battle,
                        encounterSettlement,
                        mission,
                        out _,
                        out string sallyOutDiagnostics))
                {
                    reason = "sally-out-contract-invalid";
                    summary += " SallyOutDiagnostics={" + sallyOutDiagnostics + "}";
                    return true;
                }

                if (SiegeAmbushCampaignBattleAdapter.IsCampaignBattle(battle) &&
                    !SiegeAmbushCampaignBattleAdapter.TryValidateActiveMission(
                        battle,
                        encounterSettlement,
                        mission,
                        out _,
                        out string siegeAmbushDiagnostics))
                {
                    reason = "siege-ambush-contract-invalid";
                    summary +=
                        " SiegeAmbushDiagnostics={" +
                        siegeAmbushDiagnostics + "}";
                    return true;
                }

                if (ExactReliefCampaignBattleAdapter.IsCampaignBattle(battle) &&
                    !ExactReliefCampaignBattleAdapter.TryValidateActiveMission(
                        battle,
                        encounterSettlement,
                        mission,
                        out _,
                        out string reliefDiagnostics))
                {
                    reason = "relief-contract-invalid";
                    summary +=
                        " ReliefDiagnostics={" +
                        reliefDiagnostics + "}";
                    return true;
                }

                if (LordsHallCampaignBattleAdapter.IsCampaignStage(battle, encounterSettlement) &&
                    !LordsHallCampaignBattleAdapter.TryValidateActiveMission(
                        battle,
                        encounterSettlement,
                        mission,
                        out _,
                        out string lordsHallDiagnostics))
                {
                    reason = "lords-hall-contract-invalid";
                    summary += " LordsHallDiagnostics={" + lordsHallDiagnostics + "}";
                    return true;
                }

                return false;
            }
            catch (Exception ex)
            {
                summary = "exception=" + ex.Message;
                return false;
            }
        }

        // Reached only by a native mission that owns no protected opening: a
        // reserved naval battle never opens the stock mission on the host.
        private static bool IsUnownedNavalMission(Mission mission) =>
            CoopUnownedNavalMission.Matches(
                mission?.MissionBehaviors?.Select(behavior => behavior?.GetType().FullName));

        private static bool LooksLikeUnsupportedHideoutScene(string sceneName)
        {
            if (string.IsNullOrWhiteSpace(sceneName))
                return false;

            string normalized = sceneName.Trim().ToLowerInvariant();
            return normalized.Contains("hideout") ||
                   normalized.Contains("bandit_lair") ||
                   normalized.Contains("banditlair");
        }

        private static bool TryValidateSupportedDayHideoutAssaultMission(
            Mission mission,
            out string diagnostics)
        {
            diagnostics = "Mission=missing";
            if (mission?.MissionBehaviors == null)
                return false;

            const string dayControllerType =
                "SandBox.Missions.MissionLogics.Hideout.HideoutMissionController";
            const string ambushControllerType =
                "SandBox.Missions.MissionLogics.Hideout.HideoutAmbushMissionController";

            MissionBehavior dayController = mission.MissionBehaviors.FirstOrDefault(behavior =>
                string.Equals(
                    behavior?.GetType().FullName,
                    dayControllerType,
                    StringComparison.Ordinal));
            bool hasDayController = dayController != null;
            bool hasAmbushController = mission.MissionBehaviors.Any(behavior =>
                string.Equals(
                    behavior?.GetType().FullName,
                    ambushControllerType,
                    StringComparison.Ordinal));
            bool hasBossFightEntity = false;
            try
            {
                hasBossFightEntity = mission.Scene?.FindEntityWithTag(
                    CoopHideoutBossPhaseContract.BossFightEntityTag) != null;
            }
            catch
            {
            }
            bool hasSelectedRosterContract = dayController?.GetType().GetMethod(
                "GetAllTroopsForSide",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                binder: null,
                types: new[] { typeof(BattleSideEnum) },
                modifiers: null) != null;

            diagnostics =
                "DayController=" + hasDayController +
                " AmbushController=" + hasAmbushController +
                " BossFightEntityReadyAtGate=" + hasBossFightEntity +
                " SelectedRosterContract=" + hasSelectedRosterContract +
                " Scene=" + (mission.SceneName ?? "null");
            return CoopHideoutBossPhaseContract.CanEnterDayHideoutCampaignBridge(
                hasDayController,
                hasAmbushController,
                hasSelectedRosterContract);
        }

        private static bool TryApplyVanillaHideoutSelectedRoster(
            BattleSnapshotMessage snapshot,
            string playerSideText,
            out string diagnostics)
        {
            diagnostics = "not-started";
            if (snapshot?.Sides == null)
            {
                diagnostics = "snapshot-missing";
                return false;
            }

            try
            {
                if (!Enum.TryParse(playerSideText, ignoreCase: true, out BattleSideEnum playerSide))
                {
                    string snapshotPlayerSide = snapshot.Sides
                        .FirstOrDefault(side => side?.IsPlayerSide == true)?.SideText;
                    if (!Enum.TryParse(snapshotPlayerSide, ignoreCase: true, out playerSide))
                    {
                        diagnostics = "player-side-unresolved:" + (playerSideText ?? "null");
                        return false;
                    }
                }

                BattleSideSnapshotMessage playerSideSnapshot = snapshot.Sides.FirstOrDefault(side =>
                    side?.IsPlayerSide == true ||
                    string.Equals(side?.SideText, playerSide.ToString(), StringComparison.OrdinalIgnoreCase));
                if (playerSideSnapshot?.Parties == null)
                {
                    diagnostics = "player-side-snapshot-missing";
                    return false;
                }

                List<string> selectedEntryOrder = playerSideSnapshot.MissionReadyEntryOrder?
                    .Where(entryId => !string.IsNullOrWhiteSpace(entryId))
                    .ToList() ?? new List<string>();
                int selectedTotal = selectedEntryOrder.Count;
                if (selectedTotal <= 0)
                {
                    diagnostics = "selected-entry-order-empty";
                    return false;
                }

                var remainingSelectedByEntryId = selectedEntryOrder
                    .GroupBy(entryId => entryId, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(
                        group => group.Key,
                        group => group.Count(),
                        StringComparer.OrdinalIgnoreCase);
                var availableByEntryId = playerSideSnapshot.Parties
                    .Where(party => party?.Troops != null)
                    .SelectMany(party => party.Troops)
                    .Where(troop => troop != null && !string.IsNullOrWhiteSpace(troop.EntryId))
                    .GroupBy(troop => troop.EntryId, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(
                        group => group.Key,
                        group => group.Sum(troop => Math.Max(0, troop.Count - troop.WoundedCount)),
                        StringComparer.OrdinalIgnoreCase);
                string unavailableEntryId = remainingSelectedByEntryId.Keys.FirstOrDefault(entryId =>
                    !availableByEntryId.TryGetValue(entryId, out int available) ||
                    available < remainingSelectedByEntryId[entryId]);
                if (!string.IsNullOrWhiteSpace(unavailableEntryId))
                {
                    availableByEntryId.TryGetValue(unavailableEntryId, out int available);
                    diagnostics =
                        "selected-entry-unavailable:" + unavailableEntryId +
                        " selected=" + remainingSelectedByEntryId[unavailableEntryId] +
                        " available=" + available;
                    return false;
                }

                foreach (BattlePartySnapshotMessage party in playerSideSnapshot.Parties)
                {
                    var retainedTroops = new List<TroopStackInfo>();
                    foreach (TroopStackInfo troop in party?.Troops ?? new List<TroopStackInfo>())
                    {
                        if (troop == null ||
                            string.IsNullOrWhiteSpace(troop.EntryId) ||
                            !remainingSelectedByEntryId.TryGetValue(troop.EntryId, out int remaining) ||
                            remaining <= 0)
                        {
                            continue;
                        }

                        int take = Math.Min(
                            remaining,
                            Math.Max(0, troop.Count - troop.WoundedCount));
                        if (take <= 0)
                            continue;

                        troop.Count = take;
                        troop.WoundedCount = 0;
                        retainedTroops.Add(troop);
                        remainingSelectedByEntryId[troop.EntryId] = remaining - take;
                    }

                    if (party != null)
                    {
                        party.Troops = retainedTroops;
                        party.TotalManCount = retainedTroops.Sum(troop => troop.Count);
                    }
                }

                playerSideSnapshot.Parties = playerSideSnapshot.Parties
                    .Where(party => party?.Troops?.Count > 0)
                    .ToList();
                playerSideSnapshot.Troops = playerSideSnapshot.Parties
                    .SelectMany(party => party.Troops)
                    .ToList();
                playerSideSnapshot.TotalManCount = playerSideSnapshot.Troops.Sum(troop => troop.Count);
                if (!playerSideSnapshot.Parties.Any(party =>
                        string.Equals(
                            party.PartyId,
                            playerSideSnapshot.LeaderPartyId,
                            StringComparison.Ordinal)))
                {
                    playerSideSnapshot.LeaderPartyId =
                        playerSideSnapshot.Parties.FirstOrDefault()?.PartyId;
                }
                playerSideSnapshot.MissionReadyEntryOrder = selectedEntryOrder;

                diagnostics =
                    "selected=" + selectedTotal +
                    " projected=" + playerSideSnapshot.TotalManCount +
                    " parties=" + playerSideSnapshot.Parties.Count;
                ModLogger.Info(
                    "BattleDetector: projected vanilla hideout selected roster into isolated coop snapshot. " +
                    "Diagnostics={" + diagnostics + "}.");
                return playerSideSnapshot.TotalManCount == selectedTotal;
            }
            catch (Exception ex)
            {
                diagnostics = "exception:" + ex.GetType().Name + ":" + ex.Message;
                return false;
            }
        }

        private static bool LooksLikeUnsupportedKeepScene(string sceneName)
        {
            if (string.IsNullOrWhiteSpace(sceneName))
                return false;

            string normalized = sceneName.Trim().ToLowerInvariant();
            return normalized.Contains("lordshall") ||
                   normalized.Contains("lords_hall") ||
                   normalized.Contains("lords-hall") ||
                   normalized.Contains(" keep") ||
                   normalized.Contains("_keep") ||
                   normalized.Contains("keep_");
        }

        private void RefreshBattleResultCampaignContext()
        {
            string activeCampaignId = null;
            BattleResultWritebackJournalBehavior.TryGetActiveCampaignId(
                out activeCampaignId);

            if (ReferenceEquals(_battleResultCampaignContext, TaleWorlds.CampaignSystem.Campaign.Current) && string.Equals(
                    _battleResultCampaignContextId,
                    activeCampaignId,
                    StringComparison.Ordinal))
            {
                return;
            }

            _battleResultApplicationGate.Reset();
            _battleResultApplicationLease = null;
            _battleResultApplicationLeaseIsLegacy = false;
            _preExitBattleResultWritebackAppliedKey = null;
            _preExitBattleResultWritebackSummary = null;
            _navalProgressionStartedKey = null;
            _lastConsumedBattleResultKey = null;
            _activeBattleInstanceId = null;
            _wasInMissionLastTick = false;
            _hasSentBattleStartForThisMission = false;
            _hasSuppressedBattleStartForUnsupportedMission = false;
            ResetMissionExitState();
            ClearPendingLordsHallStageState();
            _battleResultCampaignContextId = activeCampaignId;
            _battleResultCampaignContext = TaleWorlds.CampaignSystem.Campaign.Current;
        }

        private static void TryAttachCampaignBattleDamageDiagnosticsMissionLogic()
        {
            try
            {
                Mission mission = Mission.Current;
                if (mission == null || TaleWorlds.CampaignSystem.Campaign.Current == null)
                    return;

                if (GameNetwork.IsClient)
                    return;

                if (mission.GetMissionBehavior<CampaignBattleDamageDiagnosticsMissionLogic>() != null)
                    return;

                if (TryGetCurrentBattleObject() == null)
                    return;

                mission.AddMissionBehavior(new CampaignBattleDamageDiagnosticsMissionLogic());
                ModLogger.Info(
                    "BattleDetector: attached CampaignBattleDamageDiagnosticsMissionLogic. " +
                    "Scene=" + (mission.SceneName ?? "null") +
                    " Mode=" + mission.Mode + ".");
            }
            catch (Exception ex)
            {
                ModLogger.Info("BattleDetector: failed to attach CampaignBattleDamageDiagnosticsMissionLogic. " + ex.Message);
            }
        }

        // Runs every campaign tick while a stale result file exists, so the file
        // answer is cached per campaign and key; the journal only ever grows.
        private string _retiredResultLookupScope;
        private bool _retiredResultLookupValue;

        private bool IsBattleResultRetiredOutsideSave(string journalKey)
        {
            if (!BattleResultWritebackJournalBehavior.TryGetActiveCampaignId(out string campaignId) ||
                string.IsNullOrEmpty(journalKey))
                return false;

            string scope = campaignId + "\n" + journalKey;
            if (string.Equals(scope, _retiredResultLookupScope, StringComparison.Ordinal))
                return _retiredResultLookupValue;

            bool retired = false;
            try
            {
                retired = CoopBattleResultAppliedJournal.Read(
                    CoopSpectator.Infrastructure.Automation.CoopAutomationRuntimeBridge.ResolveCoopFolderPath(),
                    campaignId).Contains(journalKey);
            }
            catch (Exception ex)
            {
                ModLogger.Error("BattleDetector: could not read the applied battle result journal.", ex);
            }

            _retiredResultLookupScope = scope;
            _retiredResultLookupValue = retired;
            if (retired)
                ModLogger.Info(
                    "BattleDetector: ignored a battle_result already applied before this save was loaded. ResultKey=" +
                    journalKey + ".");
            return retired;
        }

        private void RetireBattleResultOutsideSave(string journalKey)
        {
            try
            {
                if (!BattleResultWritebackJournalBehavior.TryGetActiveCampaignId(out string campaignId))
                    return;
                CoopBattleResultAppliedJournal.Record(
                    CoopSpectator.Infrastructure.Automation.CoopAutomationRuntimeBridge.ResolveCoopFolderPath(),
                    campaignId, journalKey);
                _retiredResultLookupScope = campaignId + "\n" + journalKey;
                _retiredResultLookupValue = true;
            }
            catch (Exception ex)
            {
                ModLogger.Error("BattleDetector: could not record the applied battle result outside the save.", ex);
            }
        }

        private void TryConsumeBattleResultWritebackAudit()
        {
            try
            {
                CoopBattleResultBridgeFile.BattleResultSnapshot result = _hostRestoredResult ?? CoopBattleResultBridgeFile.ReadResult(logRead: false);
                if (result == null)
                    return;

                CoopBattleResultCampaignEvaluation campaignEvaluation =
                    EvaluateBattleResultForActiveCampaign(
                        result,
                        requireModernBattleInstanceMatch: false,
                        allowReservedLegacyContinuation: true);
                if (campaignEvaluation.Decision ==
                    CoopBattleResultCampaignDecision.AlreadyApplied)
                {
                    _lastConsumedBattleResultKey = campaignEvaluation.JournalKey;
                    CoopCampaignMissionHost.ObserveApplied(result, ShouldDeferFinalBattleAftermath(result));
                    if (_battleResultApplicationGate.IsOwned(
                            _battleResultApplicationLease) &&
                        string.Equals(
                            _battleResultApplicationLease.JournalKey,
                            campaignEvaluation.JournalKey,
                            StringComparison.Ordinal))
                    {
                        CompleteBattleResultApplicationLease();
                    }

                    return;
                }

                if (!campaignEvaluation.IsAllowed ||
                    result.Entries == null ||
                    result.Entries.Count == 0)
                {
                    return;
                }

                // A loaded save made before the battle has no journal entry for a
                // result that was already applied once. The explicit checkpoint
                // restore re-applies its own result on purpose.
                if (!ReferenceEquals(result, _hostRestoredResult) &&
                    IsBattleResultRetiredOutsideSave(campaignEvaluation.JournalKey))
                {
                    return;
                }

                if (!TryEnsureBattleResultApplicationLease(campaignEvaluation))
                    return;

                string resultKey = campaignEvaluation.JournalKey;

                RewardStateAuditSnapshot rewardAuditBefore =
                    string.Equals(_cachedHostAftermathRewardAuditResultKey, resultKey, StringComparison.Ordinal)
                        ? CloneRewardStateAuditSnapshot(_cachedHostAftermathRewardAuditSnapshot)
                        : null;
                bool nativeFinalLandBattleAftermathConsumed =
                    ExactLandBattleCampaignBattleAdapter.WasFinalEncounterCompletionConsumed(resultKey);

                BattleResultWritebackSummary writebackSummary =
                    string.Equals(
                        _preExitBattleResultWritebackAppliedKey,
                        resultKey,
                        StringComparison.Ordinal) &&
                    _preExitBattleResultWritebackSummary != null
                        ? _preExitBattleResultWritebackSummary
                        : ApplyBattleResultWriteback(
                            result,
                            string.Equals(_cachedHostAftermathRewardResultKey, resultKey, StringComparison.Ordinal)
                                ? CloneRewardProjectionSummary(_cachedHostAftermathRewardProjection)
                                : null,
                            string.Equals(_cachedHostAftermathLootResultKey, resultKey, StringComparison.Ordinal)
                                ? CloneLootAftermathSummary(_cachedHostAftermathLootSummary)
                                : null,
                            string.Equals(_cachedHostAftermathMainPartyPreviewResultKey, resultKey, StringComparison.Ordinal) &&
                            _cachedHostAftermathMainPartyPreviewHeroHpApplied,
                            nativeFinalLandBattleAftermathConsumed);
                if (ShouldDeferFinalBattleAftermath(result))
                {
                    CapturePendingLordsHallStageState(result);
                }
                else if (LordsHallResultBridge.IsLordsHallResult(result))
                {
                    ClearPendingLordsHallStageState();
                }
                ApplyRewardStateAuditDeltas(rewardAuditBefore, writebackSummary);

                if (!BattleResultWritebackJournalBehavior.TryMarkConsumedAfterSuccess(resultKey))
                {
                    throw new InvalidOperationException(
                        "The active campaign could not persist the battle result journal entry.");
                }

                _lastConsumedBattleResultKey = resultKey;
                RetireBattleResultOutsideSave(resultKey);
                CompleteBattleResultApplicationLease();
                CoopCampaignMissionHost.ObserveApplied(result, ShouldDeferFinalBattleAftermath(result));

                int removedTotal = result.Entries?.Sum(entry => entry?.RemovedCount ?? 0) ?? 0;
                int killedTotal = result.Entries?.Sum(entry => entry?.KilledCount ?? 0) ?? 0;
                int unconsciousTotal = result.Entries?.Sum(entry => entry?.UnconsciousCount ?? 0) ?? 0;
                int activeTotal = result.Entries?.Sum(entry => entry?.ActiveCount ?? 0) ?? 0;
                int combatEventCount = result.CombatEvents?.Count ?? 0;
                int droppedCombatEventCount = result.DroppedCombatEventCount;
                float damageTotal = result.Entries?.Sum(entry => entry?.DamageDealt ?? 0f) ?? 0f;
                int hitTotal = result.Entries?.Sum(entry => entry?.ScoreHitCount ?? 0) ?? 0;
                IEnumerable<string> entrySummary = (result.Entries ?? new List<CoopBattleResultBridgeFile.BattleResultEntrySnapshot>())
                    .Where(entry => entry != null && (entry.RemovedCount > 0 || entry.ActiveCount > 0 || entry.MaterializedSpawnCount > 0 || entry.ScoreHitCount > 0 || entry.DamageDealt > 0.01f))
                    .OrderByDescending(entry => entry.RemovedCount)
                    .ThenByDescending(entry => entry.KillsInflictedCount)
                    .ThenByDescending(entry => entry.DamageDealt)
                    .ThenByDescending(entry => entry.MaterializedSpawnCount)
                    .Take(24)
                    .Select(entry =>
                        (entry.SideId ?? "side") + "/" +
                        (entry.EntryId ?? "entry") +
                        ": Spawned=" + entry.MaterializedSpawnCount +
                        " Active=" + entry.ActiveCount +
                        " Removed=" + entry.RemovedCount +
                        " Killed=" + entry.KilledCount +
                        " Unconscious=" + entry.UnconsciousCount +
                        " Hits=" + entry.ScoreHitCount +
                        " Damage=" + entry.DamageDealt.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) +
                        " KillsBy=" + entry.KillsInflictedCount +
                        (entry.IsHero ? " Hero=True" : string.Empty));

                ModLogger.Info(
                    "BattleDetector: consumed battle_result writeback audit. " +
                    "BattleId=" + (result.BattleId ?? "null") +
                    " WinnerSide=" + (result.WinnerSide ?? "none") +
                    " Entries=" + (result.Entries?.Count ?? 0) +
                    " Removed=" + removedTotal +
                    " Killed=" + killedTotal +
                    " Unconscious=" + unconsciousTotal +
                    " Active=" + activeTotal +
                    " Hits=" + hitTotal +
                    " Damage=" + damageTotal.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) +
                    " CombatEvents=" + combatEventCount +
                " DroppedCombatEvents=" + droppedCombatEventCount +
                " Writeback[Aggregates=" + writebackSummary.Aggregates +
                " EncounterParties=" + writebackSummary.EncounterParties +
                " Resolved=" + writebackSummary.ResolvedPartyAggregates +
                " TroopsAdjusted=" + writebackSummary.RegularTroopsAdjusted +
                " HeroDeaths=" + writebackSummary.HeroDeathsApplied +
                " HeroWounds=" + writebackSummary.HeroWoundsApplied +
                " HeroHpAdjusted=" + writebackSummary.HeroHitPointsAdjusted +
                " HeroHpLoss=" + writebackSummary.HeroHitPointLossApplied +
                " TroopXp=" + writebackSummary.TroopXpApplied +
                " HeroSkillXp=" + writebackSummary.HeroSkillXpApplied.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) +
                " HeroRawXp=" + writebackSummary.HeroRawXpApplied.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) +
                " HeroSkillXpBreakdown=[" + FormatHeroSkillXpBreakdown(writebackSummary) + "]" +
                " RewardProjection[Ready=" + writebackSummary.RewardProjection.Ready +
                " Source=" + (writebackSummary.RewardProjection.Source ?? "none") +
                " Committed=" + writebackSummary.RewardProjection.UsedCommittedMapEventResults +
                " MapEventContribution=" + writebackSummary.RewardProjection.UsedMapEventContribution +
                " MainPartyOnWinnerSide=" + writebackSummary.RewardProjection.MainPartyOnWinnerSide +
                " WinnerSide=" + (writebackSummary.RewardProjection.WinnerSide ?? "none") +
                " MainPartySide=" + (writebackSummary.RewardProjection.MainPartySide ?? "none") +
                " Share=" + writebackSummary.RewardProjection.ContributionShare.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) +
                " Renown=" + writebackSummary.RewardProjection.ProjectedRenown.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) +
                " Influence=" + writebackSummary.RewardProjection.ProjectedInfluence.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) +
                " Morale=" + writebackSummary.RewardProjection.ProjectedMoraleChange.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) +
                " GoldDelta=" + writebackSummary.RewardProjection.ProjectedGoldDelta +
                " Gain=" + writebackSummary.RewardProjection.ProjectedGoldGain +
                " Loss=" + writebackSummary.RewardProjection.ProjectedGoldLoss +
                " SnapshotContribution=" + writebackSummary.RewardProjection.UsedSnapshotContribution + "]" +
                " RewardApply[Attempted=" + writebackSummary.RewardApply.Attempted +
                " Applied=" + writebackSummary.RewardApply.Applied +
                " SkippedCommitted=" + writebackSummary.RewardApply.SkippedCommittedResults +
                " Audit=" + writebackSummary.RewardApply.AuditReady +
                " Source=" + (writebackSummary.RewardApply.Source ?? "none") +
                " Gold=" + writebackSummary.RewardApply.GoldDeltaApplied +
                " Morale=" + writebackSummary.RewardApply.MoraleApplied.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) +
                " Renown=" + writebackSummary.RewardApply.RenownApplied.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) +
                " Influence=" + writebackSummary.RewardApply.InfluenceApplied.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) +
                " ActualGold=" + writebackSummary.RewardApply.ActualGoldDelta +
                " ActualMorale=" + writebackSummary.RewardApply.ActualMoraleDelta.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) +
                " ActualRenown=" + writebackSummary.RewardApply.ActualRenownDelta.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) +
                " ActualInfluence=" + writebackSummary.RewardApply.ActualInfluenceDelta.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) +
                " AuditSource=" + (writebackSummary.RewardApply.AuditSource ?? "none") + "]" +
                " LootAftermath[Ready=" + writebackSummary.LootAftermath.Ready +
                " Source=" + (writebackSummary.LootAftermath.Source ?? "none") +
                " PrisonerSource=" + (writebackSummary.LootAftermath.PrisonerSource ?? "none") +
                " Members=" + writebackSummary.LootAftermath.LootMemberCount +
                " Prisoners=" + writebackSummary.LootAftermath.LootPrisonerCount +
                " ItemStacks=" + writebackSummary.LootAftermath.LootItemStacks +
                " ItemUnits=" + writebackSummary.LootAftermath.LootItemUnits +
                " MemberSample=" + (writebackSummary.LootAftermath.LootMemberSample ?? "none") +
                " PrisonerSample=" + (writebackSummary.LootAftermath.LootPrisonerSample ?? "none") +
                " ItemSample=" + (writebackSummary.LootAftermath.LootItemSample ?? "none") + "]" +
                " LootApply[Attempted=" + writebackSummary.LootApply.Attempted +
                " Applied=" + writebackSummary.LootApply.Applied +
                " SkippedCommitted=" + writebackSummary.LootApply.SkippedCommittedResults +
                " Source=" + (writebackSummary.LootApply.Source ?? "none") +
                " PrisonerStacks=" + writebackSummary.LootApply.PrisonerStacksApplied +
                " PrisonerUnits=" + writebackSummary.LootApply.PrisonerUnitsApplied +
                " ItemStacks=" + writebackSummary.LootApply.ItemStacksApplied +
                " ItemUnits=" + writebackSummary.LootApply.ItemUnitsApplied + "]" +
                " UnresolvedAggregates=" + writebackSummary.UnresolvedPartyAggregates +
                " UnresolvedEvents=" + writebackSummary.UnresolvedCombatEvents +
                    " AdjustedSamples=[" + string.Join("; ", writebackSummary.AdjustedSamples) + "]" +
                    " UnresolvedSamples=[" + string.Join("; ", writebackSummary.UnresolvedSamples) + "]]" +
                    " Summary=[" + string.Join("; ", entrySummary) + "].");
            }
            catch (Exception ex)
            {
                FailBattleResultApplicationLease();
                ModLogger.Info("BattleDetector: failed to consume battle_result audit: " + ex.Message);
            }
        }

        private static BattleResultWritebackSummary ApplyBattleResultWriteback(
            CoopBattleResultBridgeFile.BattleResultSnapshot result,
            BattleResultWritebackSummary.RewardProjectionSummary cachedRewardProjection = null,
            BattleResultWritebackSummary.LootAftermathSummary cachedLootAftermath = null,
            bool skipMainPartyHeroHitPointWriteback = false,
            bool nativeFinalLandBattleAftermathConsumed = false)
        {
            var summary = new BattleResultWritebackSummary();
            if (result?.Entries == null || result.Entries.Count == 0 || TaleWorlds.CampaignSystem.Campaign.Current == null)
                return summary;

            Dictionary<string, EncounterPartyWritebackState> encounterParties = ResolveEncounterPartyWritebackStates();
            summary.EncounterParties = encounterParties.Count;

            Dictionary<string, BattleResultCharacterAggregate> aggregates = BuildBattleResultCharacterAggregates(result);
            summary.Aggregates = aggregates.Count;
            foreach (BattleResultCharacterAggregate aggregate in aggregates.Values
                         .OrderBy(group => group.PartyId, StringComparer.OrdinalIgnoreCase)
                         .ThenBy(group => group.HeroId, StringComparer.OrdinalIgnoreCase)
                         .ThenBy(group => group.OriginalCharacterId, StringComparer.OrdinalIgnoreCase)
                         .ThenBy(group => group.CharacterId, StringComparer.OrdinalIgnoreCase))
            {
                if (aggregate == null)
                    continue;

                if (!encounterParties.TryGetValue(aggregate.PartyId ?? string.Empty, out EncounterPartyWritebackState partyState) ||
                    partyState?.MemberRoster == null)
                {
                    summary.UnresolvedPartyAggregates++;
                    AddWritebackSample(
                        summary.UnresolvedSamples,
                        "MissingParty:" + (aggregate.PartyId ?? "null") + "/" + (aggregate.TroopName ?? aggregate.IdentityKey ?? "entry"));
                    continue;
                }

                summary.ResolvedPartyAggregates++;
                bool normalizeUnclassifiedDefenderRemoval =
                    FinalSiegeDefenderEliminationContract.ShouldNormalizeDefenderRemoval(
                        result.BattleStage,
                        result.WinnerSide,
                        result.DefenderPushedBack,
                        result.IsFinalStage,
                        result.CompletionReason,
                        aggregate.SideId);
                TryApplyAggregateToPartyRoster(
                    partyState,
                    aggregate,
                    summary,
                    skipMainPartyHeroHitPointWriteback && partyState.IsMainParty,
                    normalizeUnclassifiedDefenderRemoval);
            }

            TryApplyCombatXpWriteback(result, encounterParties, summary);
            if (SiegeAmbushScenarioContract.IsSiegeAmbushResult(result))
            {
                AddWritebackSample(
                    summary.AdjustedSamples,
                    "SiegeAmbush:native-siege-continuation-no-standard-aftermath");
                return summary;
            }
            if (ShouldDeferFinalBattleAftermath(result))
            {
                AddWritebackSample(summary.AdjustedSamples, "IntermediateSiegeStage:final-aftermath-deferred");
                return summary;
            }
            if (ShouldUseNativeFinalLordsHallAftermath(result))
            {
                AddWritebackSample(summary.AdjustedSamples, "FinalLordsHall:native-map-event-aftermath");
                return summary;
            }
            if (nativeFinalLandBattleAftermathConsumed)
            {
                AddWritebackSample(summary.AdjustedSamples, "FinalLandBattle:native-map-event-aftermath");
                return summary;
            }
            TryBuildMainPartyRewardProjection(result, encounterParties, summary, cachedRewardProjection);
            TryApplyMainPartyRewardWriteback(encounterParties, summary);
            TryBuildMainPartyLootAftermathAudit(summary, cachedLootAftermath);
            TryBuildMainPartyPrisonerFallbackFromBattleResult(result, encounterParties, summary);
            TryApplyMainPartyPrisonerLootWriteback(encounterParties, summary);
            TryApplyMainPartyItemLootWriteback(encounterParties, summary);
            return summary;
        }

        private static Dictionary<string, EncounterPartyWritebackState> ResolveEncounterPartyWritebackStates()
        {
            var states = new Dictionary<string, EncounterPartyWritebackState>(StringComparer.OrdinalIgnoreCase);

            try
            {
                object battle = TryGetCurrentBattleObject();
                foreach (object sideObject in new[] { TryGetPropertyValue(battle, "AttackerSide"), TryGetPropertyValue(battle, "DefenderSide") })
                {
                    foreach (object partyObject in EnumerateBattleParties(sideObject))
                    {
                        object partyBaseLike = UnwrapPartyBase(partyObject);
                        TryRegisterEncounterPartyWritebackState(states, partyBaseLike);
                    }
                }
            }
            catch (Exception ex)
            {
                ModLogger.Info("BattleDetector: failed to enumerate encounter parties for writeback: " + ex.Message);
            }

            TryRegisterEncounterPartyWritebackState(states, MobileParty.MainParty?.Party ?? (object)MobileParty.MainParty);
            return states;
        }

        private static void TryRegisterEncounterPartyWritebackState(
            IDictionary<string, EncounterPartyWritebackState> states,
            object partyBaseLike,
            PartyBase raidSettlementParty = null)
        {
            if (states == null || partyBaseLike == null)
                return;

            object unwrapped = UnwrapPartyBase(partyBaseLike) ?? partyBaseLike;
            PartyBase partyBase = unwrapped as PartyBase;
            MobileParty mobileParty = TryGetPropertyValue(unwrapped, "MobileParty") as MobileParty;
            if (mobileParty == null && partyBase != null)
                mobileParty = partyBase.MobileParty;

            string partyId =
                TryGetStringId(unwrapped) ??
                TryGetStringId(partyBase) ??
                TryGetStringId(mobileParty);
            if (string.IsNullOrWhiteSpace(partyId) && partyBase != null && ReferenceEquals(partyBase, raidSettlementParty))
                partyId = partyBase.Id;
            if (string.IsNullOrWhiteSpace(partyId))
                return;

            TroopRoster memberRoster = TryGetPropertyValue(unwrapped, "MemberRoster") as TroopRoster;
            if (memberRoster == null && partyBase != null)
                memberRoster = partyBase.MemberRoster;
            if (memberRoster == null)
                return;

            Hero captainHero =
                TryResolveHeroObject(TryGetPropertyValue(mobileParty, "LeaderHero")) ??
                TryResolveHeroObject(TryGetPropertyValue(partyBase, "LeaderHero"));

            states[partyId] = new EncounterPartyWritebackState
            {
                PartyId = partyId,
                PartyBase = partyBase ?? mobileParty?.Party,
                MobileParty = mobileParty,
                MemberRoster = memberRoster,
                CaptainCharacter = captainHero?.CharacterObject,
                IsMainParty =
                    string.Equals(partyId, MobileParty.MainParty?.StringId, StringComparison.OrdinalIgnoreCase) ||
                    ReferenceEquals(mobileParty, MobileParty.MainParty) ||
                    ReferenceEquals(partyBase, MobileParty.MainParty?.Party)
            };
        }

        private static Dictionary<string, BattleResultCharacterAggregate> BuildBattleResultCharacterAggregates(
            CoopBattleResultBridgeFile.BattleResultSnapshot result)
        {
            var aggregates = new Dictionary<string, BattleResultCharacterAggregate>(StringComparer.OrdinalIgnoreCase);

            foreach (CoopBattleResultBridgeFile.BattleResultEntrySnapshot entry in result.Entries.Where(entry => entry != null))
            {
                string identityKey = BuildBattleResultIdentityKey(entry.PartyId, entry.HeroId, entry.OriginalCharacterId, entry.CharacterId);
                if (string.IsNullOrWhiteSpace(identityKey))
                    continue;

                if (!aggregates.TryGetValue(identityKey, out BattleResultCharacterAggregate aggregate))
                {
                    aggregate = new BattleResultCharacterAggregate
                    {
                        SideId = entry.SideId,
                        PartyId = entry.PartyId ?? string.Empty,
                        IdentityKey = identityKey,
                        HeroId = entry.HeroId,
                        OriginalCharacterId = entry.OriginalCharacterId,
                        CharacterId = entry.CharacterId,
                        TroopName = entry.TroopName,
                        IsHero = entry.IsHero
                    };
                    aggregates[identityKey] = aggregate;
                }

                aggregate.SnapshotCount += Math.Max(0, entry.SnapshotCount);
                aggregate.SnapshotWoundedCount += Math.Max(0, entry.SnapshotWoundedCount);
                aggregate.ActiveCount += Math.Max(0, entry.ActiveCount);
                aggregate.RemovedCount += Math.Max(0, entry.RemovedCount);
                aggregate.KilledCount += Math.Max(0, entry.KilledCount);
                aggregate.UnconsciousCount += Math.Max(0, entry.UnconsciousCount);
                aggregate.RoutedCount += Math.Max(0, entry.RoutedCount);
                aggregate.OtherRemovedCount += Math.Max(0, entry.OtherRemovedCount);
                aggregate.ScoreHitCount += Math.Max(0, entry.ScoreHitCount);
                aggregate.DamageDealt += Math.Max(0f, entry.DamageDealt);
                aggregate.DamageTaken += Math.Max(0f, entry.DamageTaken);
            }

            return aggregates;
        }

        private static string BuildBattleResultIdentityKey(string partyId, string heroId, string originalCharacterId, string characterId)
        {
            string identity =
                !string.IsNullOrWhiteSpace(heroId) ? "hero:" + heroId :
                !string.IsNullOrWhiteSpace(originalCharacterId) ? "orig:" + originalCharacterId :
                !string.IsNullOrWhiteSpace(characterId) ? "char:" + characterId :
                null;
            return identity == null ? null : (partyId ?? string.Empty) + "|" + identity;
        }

        private static void TryApplyAggregateToPartyRoster(
            EncounterPartyWritebackState partyState,
            BattleResultCharacterAggregate aggregate,
            BattleResultWritebackSummary summary,
            bool skipHeroHitPointsWriteback = false,
            bool normalizeUnclassifiedRemovalAsWounded = false)
        {
            if (partyState?.MemberRoster == null || aggregate == null)
                return;

            if (!TryResolvePartyRosterCharacter(
                    partyState.MemberRoster,
                    aggregate.HeroId,
                    aggregate.OriginalCharacterId,
                    aggregate.CharacterId,
                    out CharacterObject rosterCharacter,
                    out Hero rosterHero,
                    out int rosterIndex,
                    out int currentCount,
                    out int currentWounded))
            {
                summary.UnresolvedPartyAggregates++;
                AddWritebackSample(
                    summary.UnresolvedSamples,
                    "MissingTroop:" + (partyState.PartyId ?? "null") + "/" + (aggregate.TroopName ?? aggregate.IdentityKey ?? "entry"));
                return;
            }

            if (aggregate.IsHero)
            {
                if (aggregate.HeroShouldBeKilled &&
                    TryApplyHeroDeathWriteback(
                        rosterHero,
                        summary,
                        out string heroDeathSample))
                {
                    AddWritebackSample(summary.AdjustedSamples, heroDeathSample);
                }
                else if ((aggregate.HeroShouldBeWounded ||
                          FinalSiegeDefenderEliminationContract.ShouldWoundUnclassifiedRemovedHero(
                              aggregate.ActiveCount,
                              aggregate.KilledCount,
                              aggregate.UnconsciousCount,
                              aggregate.OtherRemovedCount,
                              normalizeUnclassifiedRemovalAsWounded)) &&
                    TryApplyHeroWoundWriteback(
                        rosterHero,
                        summary,
                        out string heroWoundSample))
                {
                    AddWritebackSample(summary.AdjustedSamples, heroWoundSample);
                }
                else if (!skipHeroHitPointsWriteback &&
                         TryApplyHeroHitPointsWriteback(rosterHero, aggregate, summary, out string heroHitPointSample))
                {
                    AddWritebackSample(summary.AdjustedSamples, heroHitPointSample);
                }

                return;
            }

            int desiredCount = Math.Max(0, aggregate.DesiredCount);
            int desiredWounded =
                FinalSiegeDefenderEliminationContract.ResolveDesiredWoundedCount(
                    desiredCount,
                    aggregate.SnapshotWoundedCount,
                    aggregate.UnconsciousCount,
                    aggregate.OtherRemovedCount,
                    normalizeUnclassifiedRemovalAsWounded);
            bool changed = false;

            if (currentCount != desiredCount)
            {
                partyState.MemberRoster.AddToCounts(rosterCharacter, desiredCount - currentCount, false, 0, 0, true, -1);
                changed = true;
            }

            int updatedIndex = partyState.MemberRoster.FindIndexOfTroop(rosterCharacter);
            if (updatedIndex >= 0)
            {
                int updatedWounded = partyState.MemberRoster.GetElementWoundedNumber(updatedIndex);
                if (updatedWounded != desiredWounded)
                {
                    // SetElementWoundedNumber mutates the row but leaves TroopRoster's cached
                    // wounded totals stale. The delta path updates both representations.
                    partyState.MemberRoster.AddToCountsAtIndex(
                        updatedIndex,
                        0,
                        desiredWounded - updatedWounded,
                        0,
                        removeDepleted: false);
                    changed = true;
                }
            }

            if (!changed)
                return;

            summary.RegularTroopsAdjusted++;
            AddWritebackSample(
                summary.AdjustedSamples,
                (partyState.PartyId ?? "party") + "/" +
                (aggregate.TroopName ?? rosterCharacter?.StringId ?? aggregate.IdentityKey ?? "troop") +
                " Current=" + currentCount + "/" + currentWounded +
                " -> Desired=" + desiredCount + "/" + desiredWounded +
                " Killed=" + aggregate.KilledCount +
                " Wounded=" + aggregate.UnconsciousCount);
        }

        private static bool TryResolvePartyRosterCharacter(
            TroopRoster roster,
            string heroId,
            string originalCharacterId,
            string characterId,
            out CharacterObject rosterCharacter,
            out Hero rosterHero,
            out int rosterIndex,
            out int currentCount,
            out int currentWounded)
        {
            rosterCharacter = null;
            rosterHero = null;
            rosterIndex = -1;
            currentCount = 0;
            currentWounded = 0;

            if (roster == null)
                return false;

            var troopRoster = roster.GetTroopRoster();
            if (troopRoster == null)
                return false;

            for (int i = 0; i < troopRoster.Count; i++)
            {
                TroopRosterElement element = troopRoster[i];
                CharacterObject candidate = element.Character;
                if (candidate == null)
                    continue;

                Hero candidateHero = candidate.HeroObject;
                bool matchesHero =
                    !string.IsNullOrWhiteSpace(heroId) &&
                    string.Equals(candidateHero?.StringId, heroId, StringComparison.OrdinalIgnoreCase);
                bool matchesOriginal =
                    !string.IsNullOrWhiteSpace(originalCharacterId) &&
                    (string.Equals(candidate.OriginalCharacter?.StringId, originalCharacterId, StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(candidate.StringId, originalCharacterId, StringComparison.OrdinalIgnoreCase));
                bool matchesCharacter =
                    !string.IsNullOrWhiteSpace(characterId) &&
                    string.Equals(candidate.StringId, characterId, StringComparison.OrdinalIgnoreCase);

                if (!matchesHero && !matchesOriginal && !matchesCharacter)
                    continue;

                rosterCharacter = candidate;
                rosterHero = candidateHero;
                rosterIndex = i;
                currentCount = element.Number;
                currentWounded = element.WoundedNumber;
                return true;
            }

            return false;
        }

        private static bool TryApplyHeroDeathWriteback(
            Hero hero,
            BattleResultWritebackSummary summary,
            out string adjustedSample)
        {
            adjustedSample = null;
            if (hero == null || !hero.IsAlive)
                return false;

            try
            {
                bool heroCanDieInBattle = hero.CanDie(
                    KillCharacterAction.KillCharacterActionDetail.DiedInBattle);
                if (!CampaignCasualtyPolicy.AllowsHeroDeath(
                        (int)CampaignOptions.BattleDeath,
                        hero.IsHumanPlayerCharacter,
                        heroCanDieInBattle))
                {
                    return TryApplyHeroWoundWriteback(
                        hero,
                        summary,
                        out adjustedSample);
                }

                KillCharacterAction.ApplyByBattle(hero, null);
                summary.HeroDeathsApplied++;
                adjustedSample = "HeroKilled:" + (hero.StringId ?? "hero");
                return true;
            }
            catch (Exception ex)
            {
                AddWritebackSample(summary.UnresolvedSamples, "HeroDeathFailed:" + (hero.StringId ?? "hero") + "/" + ex.Message);
                return false;
            }
        }

        private static bool TryApplyHeroWoundWriteback(
            Hero hero,
            BattleResultWritebackSummary summary,
            out string adjustedSample)
        {
            adjustedSample = null;
            if (hero == null || !hero.IsAlive || hero.IsWounded)
                return false;

            try
            {
                hero.MakeWounded(null, KillCharacterAction.KillCharacterActionDetail.None);
                summary.HeroWoundsApplied++;
                adjustedSample =
                    "HeroWoundedNoDeathMark:" +
                    (hero.StringId ?? "hero");
                return true;
            }
            catch (Exception ex)
            {
                AddWritebackSample(summary.UnresolvedSamples, "HeroWoundFailed:" + (hero.StringId ?? "hero") + "/" + ex.Message);
                return false;
            }
        }

        private static bool TryApplyHeroHitPointsWriteback(
            Hero hero,
            BattleResultCharacterAggregate aggregate,
            BattleResultWritebackSummary summary,
            out string adjustedSample)
        {
            adjustedSample = null;
            if (hero == null || aggregate == null || !hero.IsAlive || hero.IsWounded)
                return false;

            int hitPointLoss = Math.Max(0, (int)Math.Round(aggregate.DamageTaken, MidpointRounding.AwayFromZero));
            if (hitPointLoss <= 0)
                return false;

            try
            {
                int currentHitPoints = Math.Max(0, hero.HitPoints);
                int maxHitPoints = Math.Max(1, hero.MaxHitPoints);
                int desiredHitPoints = Math.Max(1, Math.Min(maxHitPoints, currentHitPoints - hitPointLoss));
                if (desiredHitPoints >= currentHitPoints)
                    return false;

                hero.HitPoints = desiredHitPoints;
                summary.HeroHitPointsAdjusted++;
                summary.HeroHitPointLossApplied += currentHitPoints - desiredHitPoints;
                adjustedSample =
                    "HeroHp:" +
                    (hero.StringId ?? aggregate.HeroId ?? aggregate.CharacterId ?? "hero") +
                    " " + currentHitPoints + "->" + desiredHitPoints +
                    " Loss=" + (currentHitPoints - desiredHitPoints);
                return true;
            }
            catch (Exception ex)
            {
                AddWritebackSample(summary.UnresolvedSamples, "HeroHpFailed:" + (hero.StringId ?? "hero") + "/" + ex.Message);
                return false;
            }
        }

        private static void TryApplyCombatXpWriteback(
            CoopBattleResultBridgeFile.BattleResultSnapshot result,
            IDictionary<string, EncounterPartyWritebackState> encounterParties,
            BattleResultWritebackSummary summary)
        {
            if (result == null || encounterParties == null)
                return;

            CombatXpModel combatXpModel = TaleWorlds.CampaignSystem.Campaign.Current?.Models?.CombatXpModel;
            if (combatXpModel == null)
                return;

            if (result.DroppedCombatEventCount > 0)
            {
                summary.UnresolvedCombatEvents += result.DroppedCombatEventCount;
                AddWritebackSample(summary.UnresolvedSamples, "DroppedCombatEvents:" + result.DroppedCombatEventCount);
            }

            if (result.CombatEvents == null || result.CombatEvents.Count == 0)
            {
                // An observed battle with no attributed hits (for example,
                // drowning) must not manufacture casualty-pool combat XP.
                if (result.CombatEventCaptureComplete)
                    return;
                foreach (EncounterPartyWritebackState partyState in encounterParties.Values.Where(state => state?.MemberRoster != null && state.PartyBase != null))
                    TryApplyPartyFallbackCombatXpWriteback(result, partyState, combatXpModel, summary);
                return;
            }

            Dictionary<string, CoopBattleResultBridgeFile.BattleResultEntrySnapshot> entriesById =
                (result.Entries ?? new List<CoopBattleResultBridgeFile.BattleResultEntrySnapshot>())
                .Where(entry => entry != null && !string.IsNullOrWhiteSpace(entry.EntryId))
                .GroupBy(entry => entry.EntryId, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

            var troopXpAccumulators = new Dictionary<string, TroopCombatXpAccumulator>(StringComparer.OrdinalIgnoreCase);

            foreach (CoopBattleResultBridgeFile.BattleResultCombatEventSnapshot combatEvent in result.CombatEvents.Where(item => item != null))
            {
                if (string.IsNullOrWhiteSpace(combatEvent.AttackerPartyId) ||
                    !encounterParties.TryGetValue(combatEvent.AttackerPartyId, out EncounterPartyWritebackState partyState) ||
                    partyState?.MemberRoster == null ||
                    partyState.PartyBase == null)
                {
                    summary.UnresolvedCombatEvents++;
                    AddWritebackSample(summary.UnresolvedSamples, "CombatXpMissingParty:" + (combatEvent.AttackerPartyId ?? "null"));
                    continue;
                }

                entriesById.TryGetValue(combatEvent.AttackerEntryId ?? string.Empty, out CoopBattleResultBridgeFile.BattleResultEntrySnapshot attackerEntry);
                string attackerHeroId = attackerEntry?.HeroId;
                string attackerOriginalCharacterId = attackerEntry?.OriginalCharacterId ?? combatEvent.AttackerOriginalCharacterId;
                string attackerCharacterId = attackerEntry?.CharacterId ?? combatEvent.AttackerCharacterId;
                if (!TryResolvePartyRosterCharacter(
                        partyState.MemberRoster,
                        attackerHeroId,
                        attackerOriginalCharacterId,
                        attackerCharacterId,
                        out CharacterObject attackerCharacter,
                        out Hero attackerHero,
                        out _,
                        out _,
                        out _))
                {
                    summary.UnresolvedCombatEvents++;
                    AddWritebackSample(
                        summary.UnresolvedSamples,
                        "CombatXpMissingAttacker:" + (partyState.PartyId ?? "party") + "/" + (attackerHeroId ?? attackerOriginalCharacterId ?? attackerCharacterId ?? "unknown"));
                    continue;
                }

                CharacterObject attackedCharacter = TryResolveCharacterObjectFromIds(
                    combatEvent.VictimOriginalCharacterId,
                    combatEvent.VictimCharacterId);
                if (attackedCharacter == null)
                {
                    summary.UnresolvedCombatEvents++;
                    continue;
                }

                int damage = Math.Max(0, (int)Math.Round(combatEvent.Damage, MidpointRounding.AwayFromZero));
                if (damage <= 0)
                    continue;

                TryReplayCombatEventHeroXp(attackerCharacter, attackedCharacter, partyState, combatEvent, summary,
                    result.OpenSeaFleet != null);
                if (attackerHero != null)
                    continue;

                try
                {
                    ExplainedNumber explained = combatXpModel.GetXpFromHit(
                        attackerCharacter,
                        null,
                        attackedCharacter,
                        partyState.PartyBase,
                        damage,
                        combatEvent.IsFatal,
                        CombatXpModel.MissionTypeEnum.Battle);
                    float exactTroopXp = ApplyFrozenCaptainXpEffects(
                        Math.Max(0f, explained.ResultNumber),
                        attackerEntry?.GlobalCaptainPerkEffects);
                    int troopXp = Math.Max(0, (int)Math.Round(exactTroopXp, MidpointRounding.AwayFromZero));
                    if (troopXp > 0)
                        AccumulateTroopCombatXp(troopXpAccumulators, partyState, attackerCharacter, troopXp);
                }
                catch (Exception ex)
                {
                    summary.UnresolvedCombatEvents++;
                    AddWritebackSample(summary.UnresolvedSamples, "TroopCombatXpFailed:" + ex.Message);
                    continue;
                }
            }

            TryApplyAccumulatedTroopCombatXpWriteback(troopXpAccumulators, summary);
        }

        private static void TryApplyPartyFallbackCombatXpWriteback(
            CoopBattleResultBridgeFile.BattleResultSnapshot result,
            EncounterPartyWritebackState partyState,
            CombatXpModel combatXpModel,
            BattleResultWritebackSummary summary)
        {
            if (result?.Entries == null || partyState?.MemberRoster == null || partyState.PartyBase == null)
                return;

            string partyId = partyState.PartyId;
            if (string.IsNullOrWhiteSpace(partyId))
                return;

            var participants = new List<FallbackCombatXpParticipant>();
            int totalWeight = 0;
            bool requireParticipationSignal = HasBattleResultParticipationSignals(result, partyId);
            foreach (CoopBattleResultBridgeFile.BattleResultEntrySnapshot entry in result.Entries.Where(item =>
                         item != null &&
                         string.Equals(item.PartyId, partyId, StringComparison.OrdinalIgnoreCase) &&
                         (!requireParticipationSignal || DidBattleResultEntryParticipate(item)) &&
                         Math.Max(0, item.SnapshotCount) > 0))
            {
                if (!TryResolvePartyRosterCharacter(
                        partyState.MemberRoster,
                        entry.HeroId,
                        entry.OriginalCharacterId,
                        entry.CharacterId,
                        out CharacterObject participantCharacter,
                        out Hero participantHero,
                        out _,
                        out _,
                        out _))
                {
                    continue;
                }

                int weight = Math.Max(1, entry.SnapshotCount);
                participants.Add(new FallbackCombatXpParticipant
                {
                    Character = participantCharacter,
                    Hero = participantHero,
                    Weight = weight,
                    GlobalCaptainPerkEffects = entry.GlobalCaptainPerkEffects ?? new List<CaptainPerkEffectSnapshotMessage>()
                });
                totalWeight += weight;
            }

            if (participants.Count == 0 || totalWeight <= 0)
                return;

            bool anyApplied = false;
            foreach (CoopBattleResultBridgeFile.BattleResultEntrySnapshot enemyEntry in result.Entries.Where(item =>
                         item != null &&
                         !string.Equals(item.PartyId, partyId, StringComparison.OrdinalIgnoreCase)))
            {
                int casualtyCount = Math.Max(0, enemyEntry.KilledCount + enemyEntry.UnconsciousCount);
                if (casualtyCount <= 0)
                    continue;

                CharacterObject attackedCharacter = TryResolveCharacterObjectFromIds(
                    enemyEntry.OriginalCharacterId,
                    enemyEntry.CharacterId,
                    enemyEntry.SpawnTemplateId);
                if (attackedCharacter == null)
                {
                    AddWritebackSample(summary.UnresolvedSamples, "FallbackXpMissingVictim:" + (enemyEntry.TroopName ?? enemyEntry.CharacterId ?? "enemy"));
                    continue;
                }

                int damage = Math.Max(1, TryGetCharacterBaseHitPoints(attackedCharacter));
                foreach (FallbackCombatXpParticipant participant in participants)
                {
                    if (participant?.Character == null)
                        continue;

                    float xpFromCasualty;
                    try
                    {
                        ExplainedNumber explained = combatXpModel.GetXpFromHit(
                            participant.Character,
                            null,
                            attackedCharacter,
                            partyState.PartyBase,
                            damage,
                            true,
                            CombatXpModel.MissionTypeEnum.Battle);
                        xpFromCasualty = ApplyFrozenCaptainXpEffects(
                            Math.Max(0f, explained.ResultNumber),
                            participant.GlobalCaptainPerkEffects);
                    }
                    catch (Exception ex)
                    {
                        AddWritebackSample(summary.UnresolvedSamples, "FallbackCombatXpFailed:" + ex.Message);
                        continue;
                    }

                    if (xpFromCasualty <= 0.01f)
                        continue;

                    float weightedXp = xpFromCasualty * casualtyCount * (participant.Weight / (float)totalWeight);
                    if (weightedXp <= 0.01f)
                        continue;

                    if (participant.Hero != null)
                    {
                        SkillObject bestSkill = TryResolveBestCombatSkillObject(participant.Character);
                        if (bestSkill == null)
                        {
                            summary.UnresolvedCombatEvents++;
                            continue;
                        }

                        try
                        {
                            List<HeroXpAuditSnapshot> beforeSnapshots =
                                CaptureHeroXpAuditSnapshots(participant.Hero);
                            participant.Hero.HeroDeveloper?.AddSkillXp(bestSkill, weightedXp, true, false);
                            if (participant.Hero.HeroDeveloper == null)
                                participant.Hero.AddSkillXp(bestSkill, weightedXp);
                            ApplyHeroXpAuditDeltas(beforeSnapshots, summary);
                            anyApplied = true;
                        }
                        catch (Exception ex)
                        {
                            summary.UnresolvedCombatEvents++;
                            AddWritebackSample(summary.UnresolvedSamples, "FallbackHeroXpFailed:" + (participant.Hero.StringId ?? "hero") + "/" + ex.Message);
                        }

                        continue;
                    }

                    int troopXp = Math.Max(0, (int)Math.Round(weightedXp, MidpointRounding.AwayFromZero));
                    if (troopXp <= 0)
                        continue;

                    try
                    {
                        partyState.MemberRoster.AddXpToTroop(participant.Character, troopXp);
                        summary.TroopXpApplied += troopXp;
                        anyApplied = true;
                    }
                    catch (Exception ex)
                    {
                        summary.UnresolvedCombatEvents++;
                        AddWritebackSample(summary.UnresolvedSamples, "FallbackTroopXpFailed:" + (participant.Character.StringId ?? "troop") + "/" + ex.Message);
                    }
                }
            }

            if (anyApplied)
                AddWritebackSample(summary.AdjustedSamples, "FallbackCombatXp:" + partyId + "/casualty-pool");
        }

        private static bool HasBattleResultParticipationSignals(
            CoopBattleResultBridgeFile.BattleResultSnapshot result,
            string partyId)
        {
            if (result?.Entries == null || string.IsNullOrWhiteSpace(partyId))
                return false;

            return result.Entries.Any(entry =>
                entry != null &&
                string.Equals(entry.PartyId, partyId, StringComparison.OrdinalIgnoreCase) &&
                DidBattleResultEntryParticipate(entry));
        }

        private static bool DidBattleResultEntryParticipate(CoopBattleResultBridgeFile.BattleResultEntrySnapshot entry)
        {
            if (entry == null)
                return false;

            return Math.Max(0, entry.MaterializedSpawnCount) > 0 ||
                   Math.Max(0, entry.ActiveCount) > 0 ||
                   Math.Max(0, entry.RemovedCount) > 0 ||
                   Math.Max(0, entry.ScoreHitCount) > 0 ||
                   Math.Max(0, entry.HitsTakenCount) > 0 ||
                   Math.Max(0, entry.FatalHitCount) > 0 ||
                   Math.Max(0, entry.KillsInflictedCount) > 0 ||
                   Math.Max(0, entry.UnconsciousInflictedCount) > 0 ||
                   Math.Max(0, entry.RoutedInflictedCount) > 0 ||
                   entry.DamageDealt > 0.01f ||
                   entry.DamageTaken > 0.01f;
        }

        private static void TryReplayCombatEventHeroXp(
            CharacterObject attackerCharacter,
            CharacterObject attackedCharacter,
            EncounterPartyWritebackState partyState,
            CoopBattleResultBridgeFile.BattleResultCombatEventSnapshot combatEvent,
            BattleResultWritebackSummary summary,
            bool isNavalBattle)
        {
            Hero attackerHero = attackerCharacter?.HeroObject;
            Hero commanderHero = ResolveCombatEventCommanderHero(combatEvent, partyState);
            if (attackerHero == null && commanderHero == null)
                return;

            CharacterObject captainCharacter = ResolveCombatEventCaptainCharacter(combatEvent, partyState);
            bool needsWeapon = !isNavalBattle || attackerHero != null;
            WeaponComponentData attackerWeapon = needsWeapon ? ResolveCombatEventWeaponData(combatEvent, attackerCharacter) : null;
            bool expectedWeapon = !string.IsNullOrWhiteSpace(combatEvent?.CampaignWeaponItemId) ||
                                  !string.IsNullOrWhiteSpace(combatEvent?.WeaponItemId) ||
                                  !string.IsNullOrWhiteSpace(combatEvent?.WeaponSkillHint) ||
                                  !string.IsNullOrWhiteSpace(combatEvent?.WeaponClassHint);
            if (needsWeapon && attackerWeapon == null && expectedWeapon && combatEvent?.IsHorseCharge != true)
            {
                summary.UnresolvedCombatEvents++;
                AddWritebackSample(
                    summary.UnresolvedSamples,
                    "HeroCombatWeaponUnresolved:" +
                    (combatEvent?.CampaignWeaponItemId ?? combatEvent?.WeaponItemId ?? "unknown") +
                    "/Skill=" + (combatEvent?.WeaponSkillHint ?? "none") +
                    "/Class=" + (combatEvent?.WeaponClassHint ?? "none"));
                return;
            }
            List<HeroXpAuditSnapshot> beforeSnapshots = CaptureHeroXpAuditSnapshots(attackerHero, commanderHero);

            try
            {
                using (CoopCombatXpReplayScope.Enter(isNavalBattle))
                {
                    SkillLevelingManager.OnCombatHit(
                        attackerCharacter,
                        attackedCharacter,
                        captainCharacter,
                        commanderHero,
                        Math.Max(0f, combatEvent.MovementSpeedBonus),
                        Math.Max(0f, combatEvent.ShotDifficulty),
                        attackerWeapon,
                        Math.Max(0f, Math.Min(1f, combatEvent.HitPointRatio)),
                        CombatXpModel.MissionTypeEnum.Battle,
                        combatEvent.IsAttackerMounted,
                        combatEvent.IsTeamKill,
                        combatEvent.IsAttackerUnderCommand,
                        Math.Max(0f, combatEvent.Damage),
                        combatEvent.IsFatal,
                        combatEvent.IsSiegeEngineHit,
                        combatEvent.IsHorseCharge,
                        combatEvent.IsSneakAttack);
                }

                ApplyHeroXpAuditDeltas(beforeSnapshots, summary);
            }
            catch (Exception ex)
            {
                summary.UnresolvedCombatEvents++;
                AddWritebackSample(
                    summary.UnresolvedSamples,
                    "HeroCombatReplayFailed:" +
                    (attackerHero?.StringId ?? attackerCharacter?.StringId ?? "attacker") +
                    "/" + ex.Message);
            }
        }

        private static void AccumulateTroopCombatXp(
            IDictionary<string, TroopCombatXpAccumulator> accumulators,
            EncounterPartyWritebackState partyState,
            CharacterObject attackerCharacter,
            int rawXp)
        {
            if (accumulators == null || partyState == null || attackerCharacter == null || rawXp <= 0)
                return;

            string accumulatorKey = BuildBattleResultIdentityKey(
                partyState.PartyId,
                attackerCharacter.HeroObject?.StringId,
                attackerCharacter.OriginalCharacter?.StringId,
                attackerCharacter.StringId);
            if (string.IsNullOrWhiteSpace(accumulatorKey))
                return;

            if (!accumulators.TryGetValue(accumulatorKey, out TroopCombatXpAccumulator accumulator))
            {
                accumulator = new TroopCombatXpAccumulator
                {
                    PartyState = partyState,
                    Character = attackerCharacter
                };
                accumulators[accumulatorKey] = accumulator;
            }

            accumulator.RawXp += rawXp;
        }

        private static void TryApplyAccumulatedTroopCombatXpWriteback(
            IDictionary<string, TroopCombatXpAccumulator> accumulators,
            BattleResultWritebackSummary summary)
        {
            if (accumulators == null || accumulators.Count == 0)
                return;

            PartyTrainingModel partyTrainingModel = TaleWorlds.CampaignSystem.Campaign.Current?.Models?.PartyTrainingModel;
            if (partyTrainingModel == null)
            {
                AddWritebackSample(summary.UnresolvedSamples, "TroopCombatXpMissingPartyTrainingModel");
                return;
            }

            foreach (IGrouping<string, TroopCombatXpAccumulator> partyGroup in accumulators.Values
                         .Where(bucket => bucket?.PartyState?.PartyBase != null && bucket.Character != null &&
                             bucket.CalculatedBattleXp.GetValueOrDefault(bucket.RawXp) > 0)
                         .GroupBy(bucket => bucket.PartyState.PartyId ?? string.Empty, StringComparer.OrdinalIgnoreCase))
            {
                EncounterPartyWritebackState partyState = partyGroup.FirstOrDefault()?.PartyState;
                if (partyState?.PartyBase == null || partyState.MemberRoster == null)
                    continue;

                int sharedXpToDistribute = 0;
                foreach (TroopCombatXpAccumulator bucket in partyGroup)
                {
                    FlattenedTroopRosterElement rosterElement = new FlattenedTroopRosterElement(
                        bucket.Character,
                        RosterTroopState.Active,
                        0,
                        default(UniqueTroopDescriptor),
                        bucket.RawXp);

                    int battleXp;
                    try
                    {
                        battleXp = bucket.CalculatedBattleXp ?? Math.Max(
                            0,
                            (int)Math.Round(
                                Math.Max(0f, partyTrainingModel.CalculateXpGainFromBattles(rosterElement, partyState.PartyBase).ResultNumber),
                                MidpointRounding.AwayFromZero));
                    }
                    catch (Exception ex)
                    {
                        summary.UnresolvedCombatEvents++;
                        AddWritebackSample(summary.UnresolvedSamples, "TroopBattleXpCalcFailed:" + ex.Message);
                        continue;
                    }

                    if (battleXp <= 0)
                        continue;

                    MobilePartyHelper.CanTroopGainXp(partyState.PartyBase, bucket.Character, out int gainableMaxXp);
                    gainableMaxXp = Math.Min(gainableMaxXp, battleXp);
                    int excessXp = battleXp - gainableMaxXp;

                    if (gainableMaxXp > 0)
                    {
                        if (partyState.MobileParty != null)
                        {
                            try
                            {
                                int sharedXp = Math.Max(0, partyTrainingModel.GenerateSharedXp(bucket.Character, gainableMaxXp, partyState.MobileParty));
                                if (sharedXp > 0)
                                {
                                    sharedXpToDistribute += sharedXp;
                                    if (excessXp > 0)
                                    {
                                        int overflowAbsorbedBySharedXp = Math.Min(sharedXp, excessXp);
                                        sharedXp -= overflowAbsorbedBySharedXp;
                                        excessXp -= overflowAbsorbedBySharedXp;
                                    }

                                    gainableMaxXp -= sharedXp;
                                }
                            }
                            catch (Exception ex)
                            {
                                summary.UnresolvedCombatEvents++;
                                AddWritebackSample(summary.UnresolvedSamples, "TroopSharedXpFailed:" + ex.Message);
                            }
                        }

                        if (gainableMaxXp > 0)
                        {
                            try
                            {
                                partyState.MemberRoster.AddXpToTroop(bucket.Character, gainableMaxXp);
                                summary.TroopXpApplied += gainableMaxXp;
                            }
                            catch (Exception ex)
                            {
                                summary.UnresolvedCombatEvents++;
                                AddWritebackSample(summary.UnresolvedSamples, "TroopXpCommitFailed:" + (bucket.Character.StringId ?? "troop") + "/" + ex.Message);
                            }
                        }
                    }

                    if (excessXp > 0 && (!bucket.CalculatedBattleXp.HasValue ||
                        ((partyState.PartyBase.LeaderHero ?? partyState.PartyBase.Owner)?.IsAlive ?? false)))
                    {
                        List<HeroXpAuditSnapshot> beforeSnapshots = CaptureHeroXpAuditSnapshots(
                            partyState.PartyBase.LeaderHero,
                            TryResolveHeroObject(partyState.PartyBase.Owner));
                        try
                        {
                            SkillLevelingManager.OnBattleEnded(partyState.PartyBase, bucket.Character, excessXp);
                            ApplyHeroXpAuditDeltas(beforeSnapshots, summary);
                        }
                        catch (Exception ex)
                        {
                            summary.UnresolvedCombatEvents++;
                            AddWritebackSample(summary.UnresolvedSamples, "TroopOverflowHeroXpFailed:" + ex.Message);
                        }
                    }
                }

                if (sharedXpToDistribute > 0 && partyState.MobileParty != null)
                {
                    try
                    {
                        MobilePartyHelper.PartyAddSharedXp(partyState.MobileParty, sharedXpToDistribute);
                    }
                    catch (Exception ex)
                    {
                        summary.UnresolvedCombatEvents++;
                        AddWritebackSample(summary.UnresolvedSamples, "PartySharedXpApplyFailed:" + ex.Message);
                    }
                }
            }
        }

        private static CharacterObject ResolveCombatEventCaptainCharacter(
            CoopBattleResultBridgeFile.BattleResultCombatEventSnapshot combatEvent,
            EncounterPartyWritebackState partyState)
        {
            Hero captainHero = TryResolveHeroById(combatEvent?.CaptainHeroId);
            if (captainHero?.CharacterObject != null)
                return captainHero.CharacterObject;

            CharacterObject captainCharacter = TryResolveCharacterObjectFromIds(
                combatEvent?.CaptainOriginalCharacterId,
                combatEvent?.CaptainCharacterId);
            return captainCharacter ?? partyState?.CaptainCharacter;
        }

        private static Hero ResolveCombatEventCommanderHero(
            CoopBattleResultBridgeFile.BattleResultCombatEventSnapshot combatEvent,
            EncounterPartyWritebackState partyState)
        {
            Hero commanderHero = TryResolveHeroById(combatEvent?.CommanderHeroId);
            return commanderHero ?? partyState?.PartyBase?.LeaderHero;
        }

        private static WeaponComponentData ResolveCombatEventWeaponData(
            CoopBattleResultBridgeFile.BattleResultCombatEventSnapshot combatEvent,
            CharacterObject attackerCharacter)
        {
            if (combatEvent == null)
                return null;

            IReadOnlyList<string> candidateItemIds =
                CoopHeroBattleProgressionContract.BuildWeaponResolutionCandidates(
                    combatEvent.CampaignWeaponItemId,
                    combatEvent.WeaponItemId);
            foreach (string candidateItemId in candidateItemIds)
            {
                try
                {
                    ItemObject weaponItem = MBObjectManager.Instance?.GetObject<ItemObject>(candidateItemId);
                    WeaponComponentData resolvedWeapon = SelectCombatEventWeaponComponent(weaponItem, combatEvent);
                    if (resolvedWeapon != null)
                        return resolvedWeapon;
                }
                catch
                {
                }
            }

            Equipment equipment = attackerCharacter?.Equipment;
            if (equipment == null)
                return null;

            for (EquipmentIndex slot = EquipmentIndex.WeaponItemBeginSlot;
                 slot < EquipmentIndex.NumAllWeaponSlots;
                 slot++)
            {
                WeaponComponentData resolvedWeapon =
                    SelectCombatEventWeaponComponent(equipment[slot].Item, combatEvent);
                if (resolvedWeapon != null)
                    return resolvedWeapon;
            }

            return null;
        }

        private static WeaponComponentData SelectCombatEventWeaponComponent(
            ItemObject weaponItem,
            CoopBattleResultBridgeFile.BattleResultCombatEventSnapshot combatEvent)
        {
            if (weaponItem == null)
                return null;

            WeaponComponentData skillMatch = null;
            try
            {
                if (weaponItem.Weapons != null)
                {
                    foreach (WeaponComponentData weapon in weaponItem.Weapons)
                    {
                        if (!DoesCombatEventWeaponSkillMatch(weapon, combatEvent?.WeaponSkillHint))
                            continue;

                        if (!string.IsNullOrWhiteSpace(combatEvent?.WeaponClassHint) &&
                            string.Equals(
                                weapon?.WeaponClass.ToString(),
                                combatEvent.WeaponClassHint,
                                StringComparison.OrdinalIgnoreCase))
                        {
                            return weapon;
                        }

                        if (skillMatch == null)
                            skillMatch = weapon;
                    }
                }
            }
            catch
            {
            }

            if (skillMatch != null)
                return skillMatch;

            WeaponComponentData primaryWeapon = weaponItem.PrimaryWeapon;
            return DoesCombatEventWeaponSkillMatch(primaryWeapon, combatEvent?.WeaponSkillHint)
                ? primaryWeapon
                : null;
        }

        private static bool DoesCombatEventWeaponSkillMatch(
            WeaponComponentData weapon,
            string weaponSkillHint)
        {
            if (weapon == null)
                return false;
            if (string.IsNullOrWhiteSpace(weaponSkillHint))
                return true;

            try
            {
                return string.Equals(
                    weapon.RelevantSkill?.StringId,
                    weaponSkillHint,
                    StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static Hero TryResolveHeroById(string heroId)
        {
            if (string.IsNullOrWhiteSpace(heroId))
                return null;

            if (string.Equals(Hero.MainHero?.StringId, heroId, StringComparison.OrdinalIgnoreCase))
                return Hero.MainHero;

            try
            {
                Hero objectManagerHero = MBObjectManager.Instance?.GetObject<Hero>(heroId);
                if (objectManagerHero != null)
                    return objectManagerHero;
            }
            catch
            {
            }

            try
            {
                return (Hero.AllAliveHeroes ?? Enumerable.Empty<Hero>())
                    .FirstOrDefault(hero => string.Equals(hero?.StringId, heroId, StringComparison.OrdinalIgnoreCase));
            }
            catch
            {
                return null;
            }
        }

        private static List<HeroXpAuditSnapshot> CaptureHeroXpAuditSnapshots(params Hero[] heroes)
        {
            var snapshots = new List<HeroXpAuditSnapshot>();
            var seenHeroIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (heroes == null)
                return snapshots;

            foreach (Hero hero in heroes)
            {
                if (hero?.HeroDeveloper == null || string.IsNullOrWhiteSpace(hero.StringId) || !seenHeroIds.Add(hero.StringId))
                    continue;

                snapshots.Add(new HeroXpAuditSnapshot
                {
                    Hero = hero,
                    TotalXp = hero.HeroDeveloper.TotalXp,
                    SkillXpById = CaptureHeroSkillXp(hero)
                });
            }

            return snapshots;
        }

        private static void ApplyHeroXpAuditDeltas(
            IEnumerable<HeroXpAuditSnapshot> beforeSnapshots,
            BattleResultWritebackSummary summary)
        {
            if (beforeSnapshots == null || summary == null)
                return;

            foreach (HeroXpAuditSnapshot snapshot in beforeSnapshots)
            {
                int afterXp = snapshot?.Hero?.HeroDeveloper?.TotalXp ?? snapshot?.TotalXp ?? 0;
                int beforeXp = snapshot?.TotalXp ?? 0;
                summary.HeroRawXpApplied += Math.Max(0, afterXp - beforeXp);

                Dictionary<string, float> afterSkillXpById = CaptureHeroSkillXp(snapshot?.Hero);
                Dictionary<string, float> skillXpDeltas =
                    CoopHeroBattleProgressionContract.CalculatePositiveSkillXpDeltas(
                        snapshot?.SkillXpById,
                        afterSkillXpById);
                foreach (KeyValuePair<string, float> skillXpDelta in skillXpDeltas)
                {
                    summary.HeroSkillXpApplied += skillXpDelta.Value;
                    string breakdownKey = (snapshot?.Hero?.StringId ?? "hero") + "/" + skillXpDelta.Key;
                    summary.HeroSkillXpByHeroAndSkill.TryGetValue(breakdownKey, out float currentXp);
                    summary.HeroSkillXpByHeroAndSkill[breakdownKey] = currentXp + skillXpDelta.Value;
                }
            }
        }

        private static Dictionary<string, float> CaptureHeroSkillXp(Hero hero)
        {
            var skillXpById = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
            if (hero?.HeroDeveloper == null)
                return skillXpById;

            SkillObject[] auditedSkills =
            {
                DefaultSkills.OneHanded,
                DefaultSkills.TwoHanded,
                DefaultSkills.Polearm,
                DefaultSkills.Bow,
                DefaultSkills.Crossbow,
                DefaultSkills.Throwing,
                DefaultSkills.Riding,
                DefaultSkills.Athletics,
                DefaultSkills.Crafting,
                DefaultSkills.Tactics,
                DefaultSkills.Scouting,
                DefaultSkills.Roguery,
                DefaultSkills.Charm,
                DefaultSkills.Leadership,
                DefaultSkills.Trade,
                DefaultSkills.Steward,
                DefaultSkills.Medicine,
                DefaultSkills.Engineering,
                TryResolveSkillObject("Mariner")
            };
            foreach (SkillObject skill in auditedSkills)
            {
                if (skill == null || string.IsNullOrWhiteSpace(skill.StringId))
                    continue;

                try
                {
                    skillXpById[skill.StringId] = hero.HeroDeveloper.GetSkillXp(skill);
                }
                catch
                {
                }
            }

            return skillXpById;
        }

        private static string FormatHeroSkillXpBreakdown(BattleResultWritebackSummary summary)
        {
            if (summary?.HeroSkillXpByHeroAndSkill == null ||
                summary.HeroSkillXpByHeroAndSkill.Count == 0)
            {
                return "none";
            }

            return string.Join(
                ", ",
                summary.HeroSkillXpByHeroAndSkill
                    .OrderBy(entry => entry.Key, StringComparer.OrdinalIgnoreCase)
                    .Select(entry =>
                        entry.Key + "=" +
                        entry.Value.ToString("0.#", CultureInfo.InvariantCulture)));
        }

        private static void TryBuildMainPartyRewardProjection(
            CoopBattleResultBridgeFile.BattleResultSnapshot result,
            IDictionary<string, EncounterPartyWritebackState> encounterParties,
            BattleResultWritebackSummary summary,
            BattleResultWritebackSummary.RewardProjectionSummary cachedRewardProjection = null)
        {
            BattleResultWritebackSummary.RewardProjectionSummary projection = summary?.RewardProjection;
            if (projection == null || result == null || encounterParties == null)
                return;

            projection.WinnerSide = result.WinnerSide ?? string.Empty;

            string mainPartyId = MobileParty.MainParty?.StringId;
            if (string.IsNullOrWhiteSpace(mainPartyId) ||
                !encounterParties.TryGetValue(mainPartyId, out EncounterPartyWritebackState mainPartyState) ||
                mainPartyState?.PartyBase == null)
            {
                AddWritebackSample(summary.UnresolvedSamples, "RewardProjectionMissingMainParty");
                return;
            }

            BattleSideEnum winnerSide = TryResolveWinnerSideEnum(result.WinnerSide);
            if (winnerSide == BattleSideEnum.None)
            {
                AddWritebackSample(summary.UnresolvedSamples, "RewardProjectionMissingWinnerSide");
                return;
            }

            MapEvent battle = PlayerEncounter.Battle;
            if (battle == null)
            {
                if (TryPopulateRewardProjectionFromCachedSnapshot(cachedRewardProjection, projection))
                {
                    projection.Ready = true;
                    AddWritebackSample(
                        summary.AdjustedSamples,
                        "RewardProjection:cached Share=" + projection.ContributionShare.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) +
                        " Gold=" + projection.ProjectedGoldDelta);
                    return;
                }

                AddWritebackSample(summary.UnresolvedSamples, "RewardProjectionMissingBattle");
                return;
            }

            MapEventSide winnerMapSide = battle.GetMapEventSide(winnerSide);
            MapEventSide defeatedMapSide = battle.GetMapEventSide(winnerSide.GetOppositeSide());
            BattleRewardModel battleRewardModel = TaleWorlds.CampaignSystem.Campaign.Current?.Models?.BattleRewardModel;
            PartyMoraleModel partyMoraleModel = TaleWorlds.CampaignSystem.Campaign.Current?.Models?.PartyMoraleModel;
            if (winnerMapSide == null || defeatedMapSide == null || battleRewardModel == null || partyMoraleModel == null)
            {
                AddWritebackSample(summary.UnresolvedSamples, "RewardProjectionMissingModels");
                return;
            }

            BattleSideEnum mainPartySide = mainPartyState.PartyBase.Side;
            projection.MainPartySide = mainPartySide.ToString();
            projection.MainPartyOnWinnerSide = mainPartySide == winnerSide;
            projection.WinnerRenownValue = Math.Max(0f, winnerMapSide.RenownValue);
            projection.WinnerInfluenceValue = Math.Max(0f, winnerMapSide.InfluenceValue);
            MapEventParty mainPartyMapEventParty = TryFindMapEventParty(
                projection.MainPartyOnWinnerSide ? winnerMapSide : defeatedMapSide,
                mainPartyState.PartyBase);
            projection.ContributionShare = TryResolveRewardContributionShare(
                winnerMapSide,
                mainPartyState.PartyBase,
                projection);

            if (TryPopulateRewardProjectionFromCommittedMapEventParty(mainPartyMapEventParty, projection))
            {
                projection.Ready = true;
                AddWritebackSample(
                    summary.AdjustedSamples,
                    "RewardProjection:" +
                    (projection.MainPartyOnWinnerSide ? "winner" : "loser") +
                    "/committed Share=" + projection.ContributionShare.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) +
                    " Gold=" + projection.ProjectedGoldDelta);
                return;
            }

            if (projection.MainPartyOnWinnerSide)
            {
                try
                {
                    projection.Source = "reward-model-fallback";
                    float victoryFactor = TryCalculateWinnerAftermathScale(battle, defeatedMapSide);
                    projection.ProjectedRenown = Math.Max(
                        0f,
                        battleRewardModel.CalculateRenownGain(
                            mainPartyState.PartyBase,
                            projection.WinnerRenownValue,
                            projection.ContributionShare,
                            victoryFactor,
                            includeDescriptions: false).ResultNumber);

                    projection.ProjectedInfluence = Math.Max(
                        0f,
                        battleRewardModel.CalculateInfluenceGain(
                            mainPartyState.PartyBase,
                            projection.WinnerInfluenceValue,
                            projection.ContributionShare,
                            victoryFactor,
                            includeDescriptions: false).ResultNumber);

                    projection.ProjectedMoraleChange = battleRewardModel.CalculateMoraleGainVictory(
                        mainPartyState.PartyBase,
                        projection.WinnerRenownValue,
                        projection.ContributionShare,
                        includeDescriptions: false).ResultNumber;

                    float goldShare = 0f;
                    foreach (KeyValuePair<MapEventParty, float> chance in battleRewardModel.GetLootGoldChances(winnerMapSide.Parties))
                    {
                        if (chance.Key?.Party == mainPartyState.PartyBase)
                        {
                            goldShare = Math.Max(0f, chance.Value);
                            break;
                        }
                    }

                    int totalPlunderedGold = 0;
                    bool usedCommittedGoldLoss = false;
                    foreach (MapEventParty defeatedParty in defeatedMapSide.Parties)
                    {
                        if (defeatedParty == null)
                            continue;

                        if (defeatedParty.GoldLost > 0)
                        {
                            totalPlunderedGold += Math.Max(0, defeatedParty.GoldLost);
                            usedCommittedGoldLoss = true;
                            continue;
                        }

                        if (defeatedParty.Party == null)
                            continue;

                        totalPlunderedGold += Math.Max(
                            0,
                            battleRewardModel.CalculatePlunderedGoldAmountFromDefeatedParty(defeatedParty.Party));
                    }

                    if (usedCommittedGoldLoss)
                        projection.Source = "reward-model-fallback/committed-gold-loss";

                    projection.ProjectedGoldGain = Math.Max(
                        0,
                        (int)Math.Round(totalPlunderedGold * goldShare, MidpointRounding.AwayFromZero));
                }
                catch (Exception ex)
                {
                    AddWritebackSample(summary.UnresolvedSamples, "RewardProjectionWinnerFailed:" + ex.Message);
                    return;
                }
            }
            else
            {
                try
                {
                    projection.Source = "reward-model-fallback";
                    projection.ProjectedMoraleChange = partyMoraleModel.GetDefeatMoraleChange(mainPartyState.PartyBase);
                    projection.ProjectedGoldLoss = Math.Max(
                        0,
                        battleRewardModel.CalculatePlunderedGoldAmountFromDefeatedParty(mainPartyState.PartyBase));
                }
                catch (Exception ex)
                {
                    AddWritebackSample(summary.UnresolvedSamples, "RewardProjectionDefeatFailed:" + ex.Message);
                    return;
                }
            }

            projection.Ready = true;
            AddWritebackSample(
                summary.AdjustedSamples,
                "RewardProjection:" +
                (projection.MainPartyOnWinnerSide ? "winner" : "loser") +
                " Share=" + projection.ContributionShare.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) +
                " Gold=" + projection.ProjectedGoldDelta);
        }

        private static float TryResolveRewardContributionShare(
            MapEventSide winnerMapSide,
            PartyBase targetParty,
            BattleResultWritebackSummary.RewardProjectionSummary projection)
        {
            if (winnerMapSide == null || targetParty == null)
                return 0f;

            BattleRuntimeState snapshotState = BattleSnapshotRuntimeState.GetState();
            float targetWeight = 0f;
            float totalWeight = 0f;
            bool usedMapEventContribution = false;
            bool usedSnapshotContribution = false;

            foreach (MapEventParty winnerParty in winnerMapSide.Parties)
            {
                PartyBase partyBase = winnerParty?.Party;
                if (partyBase == null)
                    continue;

                float weight = 0f;
                int mapEventContribution = Math.Max(0, winnerParty.ContributionToBattle);
                if (mapEventContribution > 0)
                {
                    weight = mapEventContribution;
                    usedMapEventContribution = true;
                }
                else
                {
                    string partyId = TryGetStringId(partyBase) ?? TryGetStringId(partyBase.MobileParty);
                    if (snapshotState?.PartiesById != null &&
                        !string.IsNullOrWhiteSpace(partyId) &&
                        snapshotState.PartiesById.TryGetValue(partyId, out BattlePartyState snapshotParty) &&
                        snapshotParty != null)
                    {
                        int contribution = Math.Max(0, snapshotParty.Modifiers?.ContributionToBattle ?? 0);
                        if (contribution > 0)
                        {
                            weight = contribution;
                            usedSnapshotContribution = true;
                        }
                        else
                        {
                            weight = Math.Max(1, snapshotParty.TotalManCount);
                        }
                    }
                }

                if (weight <= 0.01f)
                    weight = Math.Max(1, partyBase.MemberRoster?.TotalManCount ?? 0);

                totalWeight += weight;
                if (partyBase == targetParty)
                    targetWeight = weight;
            }

            if (projection != null)
                projection.UsedMapEventContribution = usedMapEventContribution;

            if (projection != null)
                projection.UsedSnapshotContribution = usedSnapshotContribution;

            if (totalWeight <= 0.01f || targetWeight <= 0.01f)
                return 0f;

            return Math.Max(0f, Math.Min(1f, targetWeight / totalWeight));
        }

        private static void TryApplyMainPartyRewardWriteback(
            IDictionary<string, EncounterPartyWritebackState> encounterParties,
            BattleResultWritebackSummary summary)
        {
            BattleResultWritebackSummary.RewardProjectionSummary projection = summary?.RewardProjection;
            BattleResultWritebackSummary.RewardApplySummary rewardApply = summary?.RewardApply;
            if (projection == null || rewardApply == null || encounterParties == null)
                return;

            rewardApply.Attempted = true;
            rewardApply.Source = projection.Source;

            string mainPartyId = MobileParty.MainParty?.StringId;
            if (string.IsNullOrWhiteSpace(mainPartyId) ||
                !encounterParties.TryGetValue(mainPartyId, out EncounterPartyWritebackState mainPartyState) ||
                mainPartyState?.PartyBase == null)
            {
                AddWritebackSample(summary.UnresolvedSamples, "RewardApplyMissingMainParty");
                return;
            }

            if (!projection.Ready)
            {
                AddWritebackSample(summary.UnresolvedSamples, "RewardApplyProjectionNotReady");
                return;
            }

            if (projection.UsedCommittedMapEventResults)
            {
                rewardApply.SkippedCommittedResults = true;
                AddWritebackSample(summary.AdjustedSamples, "RewardApply:skipped-committed");
                return;
            }

            Hero leaderHero = mainPartyState.PartyBase.LeaderHero;
            MobileParty mobileParty = mainPartyState.MobileParty ?? mainPartyState.PartyBase.MobileParty;

            try
            {
                if (projection.ProjectedGoldGain > 0)
                {
                    if (leaderHero != null)
                    {
                        GiveGoldAction.ApplyBetweenCharacters(null, leaderHero, projection.ProjectedGoldGain, disableNotification: true);
                        rewardApply.AppliedGold = true;
                    }
                    else if (mobileParty != null && mobileParty.IsPartyTradeActive)
                    {
                        mobileParty.PartyTradeGold += projection.ProjectedGoldGain;
                        rewardApply.AppliedGold = true;
                    }
                }

                if (projection.ProjectedGoldLoss > 0)
                {
                    if (leaderHero != null)
                    {
                        GiveGoldAction.ApplyBetweenCharacters(leaderHero, null, projection.ProjectedGoldLoss, disableNotification: true);
                        rewardApply.AppliedGold = true;
                    }
                    else if (mobileParty != null && mobileParty.IsPartyTradeActive)
                    {
                        mobileParty.PartyTradeGold -= projection.ProjectedGoldLoss;
                        rewardApply.AppliedGold = true;
                    }
                }

                rewardApply.GoldDeltaApplied = rewardApply.AppliedGold ? projection.ProjectedGoldDelta : 0;

                if (mobileParty != null && Math.Abs(projection.ProjectedMoraleChange) > 0.001f)
                {
                    mobileParty.RecentEventsMorale += projection.ProjectedMoraleChange;
                    rewardApply.AppliedMorale = true;
                    rewardApply.MoraleApplied = projection.ProjectedMoraleChange;
                }

                if (leaderHero != null && projection.ProjectedRenown > 0.001f)
                {
                    GainRenownAction.Apply(leaderHero, projection.ProjectedRenown, doNotNotify: true);
                    rewardApply.AppliedRenown = true;
                    rewardApply.RenownApplied = projection.ProjectedRenown;
                }

                if (leaderHero != null && projection.ProjectedInfluence > 0.001f)
                {
                    GainKingdomInfluenceAction.ApplyForBattle(leaderHero, projection.ProjectedInfluence);
                    rewardApply.AppliedInfluence = true;
                    rewardApply.InfluenceApplied = projection.ProjectedInfluence;
                }
            }
            catch (Exception ex)
            {
                AddWritebackSample(summary.UnresolvedSamples, "RewardApplyFailed:" + ex.Message);
                return;
            }

            rewardApply.Applied =
                rewardApply.AppliedGold ||
                rewardApply.AppliedMorale ||
                rewardApply.AppliedRenown ||
                rewardApply.AppliedInfluence;

            AddWritebackSample(
                summary.AdjustedSamples,
                "RewardApply:" +
                (rewardApply.Applied ? "applied" : "no-op") +
                " Gold=" + rewardApply.GoldDeltaApplied +
                " Morale=" + rewardApply.MoraleApplied.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) +
                " Renown=" + rewardApply.RenownApplied.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) +
                " Influence=" + rewardApply.InfluenceApplied.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
        }

        private static void TryBuildMainPartyLootAftermathAudit(
            BattleResultWritebackSummary summary,
            BattleResultWritebackSummary.LootAftermathSummary cachedLootAftermath = null)
        {
            BattleResultWritebackSummary.LootAftermathSummary lootSummary = summary?.LootAftermath;
            if (lootSummary == null)
                return;

            try
            {
                MapEvent battle = PlayerEncounter.Battle;
                PartyBase mainParty = MobileParty.MainParty?.Party;
                if (battle == null || mainParty == null)
                {
                    if (TryPopulateLootAftermathFromCachedSnapshot(cachedLootAftermath, lootSummary))
                    {
                        AddWritebackSample(
                            summary.AdjustedSamples,
                            "LootAftermath:cached M=" + lootSummary.LootMemberCount +
                            " P=" + lootSummary.LootPrisonerCount +
                            " I=" + lootSummary.LootItemStacks + "/" + lootSummary.LootItemUnits);
                    }
                    return;
                }

                MapEventSide mainPartySide = battle.GetMapEventSide(mainParty.Side);
                MapEventParty mainPartyMapEventParty = TryFindMapEventParty(mainPartySide, mainParty);
                if (mainPartyMapEventParty == null)
                    return;

                lootSummary.Source = "map-event-party-loot-rosters";
                lootSummary.PrisonerSource = lootSummary.Source;
                lootSummary.LootMemberCount = TryCountTroopRosterMembers(mainPartyMapEventParty.RosterToReceiveLootMembers, out string memberSample);
                lootSummary.LootPrisonerCount = TryCountTroopRosterMembers(mainPartyMapEventParty.RosterToReceiveLootPrisoners, lootSummary.PrisonerEntries, out string prisonerSample);
                TryCountItemRoster(mainPartyMapEventParty.RosterToReceiveLootItems, lootSummary.ItemEntries, out int itemStacks, out int itemUnits, out string itemSample);
                lootSummary.LootItemStacks = itemStacks;
                lootSummary.LootItemUnits = itemUnits;
                lootSummary.LootMemberSample = memberSample;
                lootSummary.LootPrisonerSample = prisonerSample;
                lootSummary.LootItemSample = itemSample;
                lootSummary.Ready =
                    lootSummary.LootMemberCount > 0 ||
                    lootSummary.LootPrisonerCount > 0 ||
                    lootSummary.LootItemStacks > 0;

                if (lootSummary.Ready)
                {
                    AddWritebackSample(
                        summary.AdjustedSamples,
                        "LootAftermath:M=" + lootSummary.LootMemberCount +
                        " P=" + lootSummary.LootPrisonerCount +
                        " I=" + lootSummary.LootItemStacks + "/" + lootSummary.LootItemUnits);
                }
            }
            catch (Exception ex)
            {
                AddWritebackSample(summary.UnresolvedSamples, "LootAftermathAuditFailed:" + ex.Message);
            }
        }

        private static void TryBuildMainPartyPrisonerFallbackFromBattleResult(
            CoopBattleResultBridgeFile.BattleResultSnapshot result,
            IDictionary<string, EncounterPartyWritebackState> encounterParties,
            BattleResultWritebackSummary summary)
        {
            BattleResultWritebackSummary.LootAftermathSummary lootSummary = summary?.LootAftermath;
            if (result?.Entries == null || lootSummary == null || encounterParties == null)
                return;

            if (lootSummary.LootPrisonerCount > 0 && lootSummary.PrisonerEntries.Count > 0)
            {
                if (string.IsNullOrWhiteSpace(lootSummary.PrisonerSource))
                    lootSummary.PrisonerSource = lootSummary.Source;
                return;
            }

            string mainPartyId = MobileParty.MainParty?.StringId;
            if (string.IsNullOrWhiteSpace(mainPartyId) ||
                !encounterParties.TryGetValue(mainPartyId, out EncounterPartyWritebackState mainPartyState) ||
                mainPartyState?.PartyBase == null)
            {
                return;
            }

            BattleSideEnum winnerSide = TryResolveBattleSideEnumLoose(result.WinnerSide);
            bool mainPartyOnWinnerSide = false;
            if (summary?.RewardProjection != null && summary.RewardProjection.Ready)
            {
                mainPartyOnWinnerSide = summary.RewardProjection.MainPartyOnWinnerSide;
            }
            else
            {
                BattleSideEnum playerSide = TryResolveBattleSideEnumLoose(result.PlayerSide);
                if (winnerSide != BattleSideEnum.None && playerSide != BattleSideEnum.None)
                {
                    mainPartyOnWinnerSide = playerSide == winnerSide;
                }
                else
                {
                    mainPartyOnWinnerSide = mainPartyState.PartyBase.Side == winnerSide;
                }
            }

            if (winnerSide == BattleSideEnum.None || !mainPartyOnWinnerSide)
                return;

            BattleSideEnum defeatedSide = winnerSide.GetOppositeSide();
            float contributionShare = 1f;
            if (summary.RewardProjection != null &&
                summary.RewardProjection.Ready &&
                summary.RewardProjection.MainPartyOnWinnerSide)
            {
                contributionShare = Math.Max(0f, Math.Min(1f, summary.RewardProjection.ContributionShare));
            }

            var prisonerCountsByCharacterId = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var prisonerNamesByCharacterId = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            int totalUnconscious = 0;

            IEnumerable<CoopBattleResultBridgeFile.BattleResultEntrySnapshot> prisonerSourceEntries =
                result.Entries.Where(item => item != null);
            if (LordsHallResultBridge.IsLordsHallResult(result) &&
                _pendingLordsHallPrisonerEntries.Count > 0)
            {
                prisonerSourceEntries = prisonerSourceEntries.Concat(_pendingLordsHallPrisonerEntries);
            }

            foreach (CoopBattleResultBridgeFile.BattleResultEntrySnapshot entry in prisonerSourceEntries.Where(item => item.UnconsciousCount > 0))
            {
                if (TryResolveBattleSideEnumLoose(entry.SideId) != defeatedSide)
                    continue;

                CharacterObject characterObject = TryResolveCharacterObjectFromIds(
                    entry.OriginalCharacterId,
                    entry.CharacterId,
                    entry.SpawnTemplateId);
                if (characterObject == null)
                {
                    AddWritebackSample(
                        summary.UnresolvedSamples,
                        "MissingPrisonerCharacter:" + (entry.OriginalCharacterId ?? entry.CharacterId ?? entry.TroopName ?? "entry"));
                    continue;
                }

                if (characterObject.IsHero || string.IsNullOrWhiteSpace(characterObject.StringId))
                    continue;

                prisonerCountsByCharacterId[characterObject.StringId] =
                    prisonerCountsByCharacterId.TryGetValue(characterObject.StringId, out int existingCount)
                        ? existingCount + entry.UnconsciousCount
                        : entry.UnconsciousCount;
                prisonerNamesByCharacterId[characterObject.StringId] = characterObject.Name?.ToString() ?? entry.TroopName ?? characterObject.StringId;
                totalUnconscious += entry.UnconsciousCount;
            }

            if (prisonerCountsByCharacterId.Count == 0 || totalUnconscious <= 0)
                return;

            int targetPrisonerCount = totalUnconscious;
            if (contributionShare < 0.999f)
            {
                targetPrisonerCount = Math.Max(
                    0,
                    Math.Min(
                        totalUnconscious,
                        (int)Math.Round(totalUnconscious * contributionShare, MidpointRounding.AwayFromZero)));
            }

            if (targetPrisonerCount <= 0)
                return;

            var allocatedCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            int allocatedTotal = 0;

            if (contributionShare >= 0.999f)
            {
                foreach (KeyValuePair<string, int> pair in prisonerCountsByCharacterId)
                {
                    allocatedCounts[pair.Key] = pair.Value;
                    allocatedTotal += pair.Value;
                }
            }
            else
            {
                var remainders = new List<(string CharacterId, float Remainder, int Count)>();
                foreach (KeyValuePair<string, int> pair in prisonerCountsByCharacterId)
                {
                    float exact = pair.Value * contributionShare;
                    int baseCount = Math.Max(0, (int)Math.Floor(exact));
                    if (baseCount > 0)
                    {
                        allocatedCounts[pair.Key] = baseCount;
                        allocatedTotal += baseCount;
                    }

                    remainders.Add((pair.Key, exact - baseCount, pair.Value));
                }

                int remainingToAllocate = Math.Max(0, targetPrisonerCount - allocatedTotal);
                foreach ((string characterId, float _, int count) in remainders
                             .OrderByDescending(item => item.Remainder)
                             .ThenByDescending(item => item.Count)
                             .ThenBy(item => item.CharacterId, StringComparer.OrdinalIgnoreCase))
                {
                    if (remainingToAllocate <= 0)
                        break;

                    int currentAllocated = allocatedCounts.TryGetValue(characterId, out int existingCount) ? existingCount : 0;
                    if (currentAllocated >= count)
                        continue;

                    allocatedCounts[characterId] = currentAllocated + 1;
                    allocatedTotal++;
                    remainingToAllocate--;
                }
            }

            if (allocatedTotal <= 0)
                return;

            lootSummary.PrisonerEntries.Clear();
            foreach (KeyValuePair<string, int> pair in allocatedCounts.OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase))
            {
                if (pair.Value <= 0)
                    continue;

                lootSummary.PrisonerEntries.Add(new BattleResultWritebackSummary.LootTroopEntrySummary
                {
                    CharacterId = pair.Key,
                    Amount = pair.Value
                });
            }

            lootSummary.LootPrisonerCount = allocatedTotal;
            lootSummary.PrisonerSource = "battle-result-unconscious-fallback";
            lootSummary.Ready = lootSummary.Ready || allocatedTotal > 0;
            lootSummary.LootPrisonerSample = string.Join(
                ",",
                lootSummary.PrisonerEntries.Take(3).Select(entry =>
                {
                    prisonerNamesByCharacterId.TryGetValue(entry.CharacterId, out string sampleName);
                    return (sampleName ?? entry.CharacterId) + "x" + entry.Amount;
                }));

            AddWritebackSample(
                summary.AdjustedSamples,
                "LootAftermath:prisoner-fallback P=" + allocatedTotal +
                " Share=" + contributionShare.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
        }

        private static int TryCountTroopRosterMembers(TroopRoster roster, out string sample)
        {
            return TryCountTroopRosterMembers(roster, null, out sample);
        }

        private static int TryCountTroopRosterMembers(
            TroopRoster roster,
            ICollection<BattleResultWritebackSummary.LootTroopEntrySummary> troopEntries,
            out string sample)
        {
            sample = null;
            troopEntries?.Clear();
            if (roster == null)
                return 0;

            int total = 0;
            try
            {
                var parts = new List<string>();
                foreach (TroopRosterElement element in roster.GetTroopRoster())
                {
                    CharacterObject character = element.Character;
                    int number = Math.Max(0, element.Number);
                    if (character == null || number <= 0)
                        continue;

                    total += number;
                    troopEntries?.Add(new BattleResultWritebackSummary.LootTroopEntrySummary
                    {
                        CharacterId = character.StringId,
                        Amount = number
                    });
                    if (parts.Count < 3)
                        parts.Add((character.StringId ?? character.Name?.ToString() ?? "troop") + "x" + number);
                }

                if (parts.Count > 0)
                    sample = string.Join(",", parts);
            }
            catch
            {
                return total;
            }

            return total;
        }

        private static void TryCountItemRoster(
            object itemRoster,
            ICollection<BattleResultWritebackSummary.LootItemEntrySummary> itemEntries,
            out int stackCount,
            out int unitCount,
            out string sample)
        {
            stackCount = 0;
            unitCount = 0;
            sample = null;
            itemEntries?.Clear();

            IEnumerable enumerable = itemRoster as IEnumerable;
            if (enumerable == null)
                return;

            var parts = new List<string>();
            foreach (object element in enumerable)
            {
                if (element == null)
                    continue;

                int amount = Math.Max(0, TryGetIntProperty(element, "Amount"));
                if (amount <= 0)
                    continue;

                object equipmentElement = TryGetPropertyValue(element, "EquipmentElement");
                string itemId = TryGetEquipmentElementItemId(equipmentElement);
                if (string.IsNullOrWhiteSpace(itemId))
                    itemId = TryGetStringId(TryGetPropertyValue(equipmentElement, "Item"));
                if (string.IsNullOrWhiteSpace(itemId))
                    itemId = "item";

                stackCount++;
                unitCount += amount;
                itemEntries?.Add(new BattleResultWritebackSummary.LootItemEntrySummary
                {
                    ItemId = itemId,
                    Amount = amount
                });
                if (parts.Count < 3)
                    parts.Add(itemId + "x" + amount);
            }

            if (parts.Count > 0)
                sample = string.Join(",", parts);
        }

        private static void TryApplyMainPartyItemLootWriteback(
            IDictionary<string, EncounterPartyWritebackState> encounterParties,
            BattleResultWritebackSummary summary)
        {
            BattleResultWritebackSummary.LootAftermathSummary lootSummary = summary?.LootAftermath;
            BattleResultWritebackSummary.LootApplySummary lootApply = summary?.LootApply;
            if (lootSummary == null || lootApply == null || encounterParties == null)
                return;

            lootApply.Attempted = true;
            lootApply.Source = lootSummary.Source;

            string mainPartyId = MobileParty.MainParty?.StringId;
            if (string.IsNullOrWhiteSpace(mainPartyId) ||
                !encounterParties.TryGetValue(mainPartyId, out EncounterPartyWritebackState mainPartyState))
            {
                AddWritebackSample(summary.UnresolvedSamples, "LootApplyMissingMainParty");
                return;
            }

            if (!lootSummary.Ready)
            {
                AddWritebackSample(summary.UnresolvedSamples, "LootApplyAftermathNotReady");
                return;
            }

            if (lootSummary.ItemEntries == null || lootSummary.ItemEntries.Count == 0 || lootSummary.LootItemUnits <= 0)
            {
                AddWritebackSample(summary.AdjustedSamples, "LootApply:no-items");
                return;
            }

            if (!string.IsNullOrWhiteSpace(lootSummary.Source) &&
                !lootSummary.Source.StartsWith("cached-host-aftermath/", StringComparison.OrdinalIgnoreCase))
            {
                lootApply.SkippedCommittedResults = true;
                AddWritebackSample(summary.AdjustedSamples, "LootApply:skipped-live-map-event");
                return;
            }

            MobileParty targetParty = mainPartyState.MobileParty ?? MobileParty.MainParty;
            ItemRoster itemRoster = targetParty?.ItemRoster;
            if (itemRoster == null)
            {
                AddWritebackSample(summary.UnresolvedSamples, "LootApplyMissingItemRoster");
                return;
            }

            try
            {
                foreach (BattleResultWritebackSummary.LootItemEntrySummary entry in lootSummary.ItemEntries)
                {
                    if (entry == null || string.IsNullOrWhiteSpace(entry.ItemId) || entry.Amount <= 0)
                        continue;

                    ItemObject itemObject = null;
                    try
                    {
                        itemObject = MBObjectManager.Instance?.GetObject<ItemObject>(entry.ItemId);
                    }
                    catch
                    {
                        itemObject = null;
                    }

                    if (itemObject == null)
                    {
                        AddWritebackSample(summary.UnresolvedSamples, "MissingLootItem:" + entry.ItemId);
                        continue;
                    }

                    itemRoster.AddToCounts(itemObject, entry.Amount);
                    lootApply.ItemStacksApplied++;
                    lootApply.ItemUnitsApplied += entry.Amount;
                }
            }
            catch (Exception ex)
            {
                AddWritebackSample(summary.UnresolvedSamples, "LootApplyFailed:" + ex.Message);
                return;
            }

            lootApply.Applied = lootApply.ItemUnitsApplied > 0;
            AddWritebackSample(
                summary.AdjustedSamples,
                "LootApply:" +
                (lootApply.Applied ? "applied" : "no-op") +
                " Prisoners=" + lootApply.PrisonerStacksApplied + "/" + lootApply.PrisonerUnitsApplied +
                " Items=" + lootApply.ItemStacksApplied + "/" + lootApply.ItemUnitsApplied);
        }

        private static void TryApplyMainPartyPrisonerLootWriteback(
            IDictionary<string, EncounterPartyWritebackState> encounterParties,
            BattleResultWritebackSummary summary)
        {
            BattleResultWritebackSummary.LootAftermathSummary lootSummary = summary?.LootAftermath;
            BattleResultWritebackSummary.LootApplySummary lootApply = summary?.LootApply;
            if (lootSummary == null || lootApply == null || encounterParties == null)
                return;

            lootApply.Attempted = true;
            string prisonerSource = !string.IsNullOrWhiteSpace(lootSummary.PrisonerSource)
                ? lootSummary.PrisonerSource
                : lootSummary.Source;
            lootApply.Source = prisonerSource;

            if (!lootSummary.Ready || lootSummary.PrisonerEntries == null || lootSummary.PrisonerEntries.Count == 0 || lootSummary.LootPrisonerCount <= 0)
                return;

            if (!string.IsNullOrWhiteSpace(prisonerSource) &&
                !prisonerSource.StartsWith("cached-host-aftermath/", StringComparison.OrdinalIgnoreCase) &&
                !prisonerSource.StartsWith("battle-result-unconscious-fallback", StringComparison.OrdinalIgnoreCase))
            {
                lootApply.SkippedCommittedResults = true;
                AddWritebackSample(summary.AdjustedSamples, "LootApply:skipped-live-prisoners");
                return;
            }

            string mainPartyId = MobileParty.MainParty?.StringId;
            if (string.IsNullOrWhiteSpace(mainPartyId) ||
                !encounterParties.TryGetValue(mainPartyId, out EncounterPartyWritebackState mainPartyState))
            {
                AddWritebackSample(summary.UnresolvedSamples, "LootApplyMissingMainPartyPrisoners");
                return;
            }

            MobileParty targetParty = mainPartyState.MobileParty ?? MobileParty.MainParty;
            TroopRoster prisonRoster = targetParty?.PrisonRoster;
            if (prisonRoster == null)
            {
                AddWritebackSample(summary.UnresolvedSamples, "LootApplyMissingPrisonRoster");
                return;
            }

            try
            {
                foreach (BattleResultWritebackSummary.LootTroopEntrySummary entry in lootSummary.PrisonerEntries)
                {
                    if (entry == null || string.IsNullOrWhiteSpace(entry.CharacterId) || entry.Amount <= 0)
                        continue;

                    CharacterObject characterObject = null;
                    try
                    {
                        characterObject = MBObjectManager.Instance?.GetObject<CharacterObject>(entry.CharacterId);
                    }
                    catch
                    {
                        characterObject = null;
                    }

                    if (characterObject == null)
                    {
                        AddWritebackSample(summary.UnresolvedSamples, "MissingLootPrisoner:" + entry.CharacterId);
                        continue;
                    }

                    prisonRoster.AddToCounts(characterObject, entry.Amount, false, 0, 0, true, -1);
                    lootApply.PrisonerStacksApplied++;
                    lootApply.PrisonerUnitsApplied += entry.Amount;
                }
            }
            catch (Exception ex)
            {
                AddWritebackSample(summary.UnresolvedSamples, "LootPrisonerApplyFailed:" + ex.Message);
                return;
            }

            lootApply.Applied = lootApply.Applied || lootApply.PrisonerUnitsApplied > 0;
        }

        private static bool TryPopulateLootAftermathFromCachedSnapshot(
            BattleResultWritebackSummary.LootAftermathSummary cachedLootAftermath,
            BattleResultWritebackSummary.LootAftermathSummary targetLootAftermath)
        {
            if (cachedLootAftermath == null || targetLootAftermath == null || !cachedLootAftermath.Ready)
                return false;

            targetLootAftermath.Ready = true;
            targetLootAftermath.Source = "cached-host-aftermath/" + (cachedLootAftermath.Source ?? "unknown");
            targetLootAftermath.PrisonerSource = string.IsNullOrWhiteSpace(cachedLootAftermath.PrisonerSource)
                ? targetLootAftermath.Source
                : "cached-host-aftermath/" + cachedLootAftermath.PrisonerSource;
            targetLootAftermath.LootMemberCount = cachedLootAftermath.LootMemberCount;
            targetLootAftermath.LootPrisonerCount = cachedLootAftermath.LootPrisonerCount;
            targetLootAftermath.LootItemStacks = cachedLootAftermath.LootItemStacks;
            targetLootAftermath.LootItemUnits = cachedLootAftermath.LootItemUnits;
            targetLootAftermath.LootMemberSample = cachedLootAftermath.LootMemberSample;
            targetLootAftermath.LootPrisonerSample = cachedLootAftermath.LootPrisonerSample;
            targetLootAftermath.LootItemSample = cachedLootAftermath.LootItemSample;
            targetLootAftermath.PrisonerEntries.Clear();
            foreach (BattleResultWritebackSummary.LootTroopEntrySummary entry in cachedLootAftermath.PrisonerEntries)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.CharacterId) || entry.Amount <= 0)
                    continue;

                targetLootAftermath.PrisonerEntries.Add(new BattleResultWritebackSummary.LootTroopEntrySummary
                {
                    CharacterId = entry.CharacterId,
                    Amount = entry.Amount
                });
            }
            targetLootAftermath.ItemEntries.Clear();
            foreach (BattleResultWritebackSummary.LootItemEntrySummary entry in cachedLootAftermath.ItemEntries)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.ItemId) || entry.Amount <= 0)
                    continue;

                targetLootAftermath.ItemEntries.Add(new BattleResultWritebackSummary.LootItemEntrySummary
                {
                    ItemId = entry.ItemId,
                    Amount = entry.Amount
                });
            }
            return true;
        }

        private static MapEventParty TryFindMapEventParty(MapEventSide side, PartyBase targetParty)
        {
            if (side == null || targetParty == null)
                return null;

            foreach (MapEventParty party in side.Parties)
            {
                if (party?.Party == targetParty)
                    return party;
            }

            return null;
        }

        private static bool TryPopulateRewardProjectionFromCachedSnapshot(
            BattleResultWritebackSummary.RewardProjectionSummary cachedProjection,
            BattleResultWritebackSummary.RewardProjectionSummary targetProjection)
        {
            if (cachedProjection == null || targetProjection == null || !cachedProjection.Ready)
                return false;

            targetProjection.Ready = true;
            targetProjection.UsedCommittedMapEventResults = cachedProjection.UsedCommittedMapEventResults;
            targetProjection.UsedMapEventContribution = cachedProjection.UsedMapEventContribution;
            targetProjection.MainPartyOnWinnerSide = cachedProjection.MainPartyOnWinnerSide;
            targetProjection.UsedSnapshotContribution = cachedProjection.UsedSnapshotContribution;
            targetProjection.Source = "cached-host-aftermath/" + (cachedProjection.Source ?? "unknown");
            targetProjection.WinnerSide = cachedProjection.WinnerSide;
            targetProjection.MainPartySide = cachedProjection.MainPartySide;
            targetProjection.WinnerRenownValue = cachedProjection.WinnerRenownValue;
            targetProjection.WinnerInfluenceValue = cachedProjection.WinnerInfluenceValue;
            targetProjection.ContributionShare = cachedProjection.ContributionShare;
            targetProjection.ProjectedRenown = cachedProjection.ProjectedRenown;
            targetProjection.ProjectedInfluence = cachedProjection.ProjectedInfluence;
            targetProjection.ProjectedMoraleChange = cachedProjection.ProjectedMoraleChange;
            targetProjection.ProjectedGoldGain = cachedProjection.ProjectedGoldGain;
            targetProjection.ProjectedGoldLoss = cachedProjection.ProjectedGoldLoss;
            return true;
        }

        private static bool TryPopulateRewardProjectionFromCommittedMapEventParty(
            MapEventParty mainPartyMapEventParty,
            BattleResultWritebackSummary.RewardProjectionSummary projection)
        {
            if (mainPartyMapEventParty == null || projection == null)
                return false;

            float committedMoraleChange = TryGetFloatProperty(mainPartyMapEventParty, "GainedMorale", "MoraleChange");

            bool hasCommittedWinnerRewards =
                mainPartyMapEventParty.GainedRenown > 0.001f ||
                mainPartyMapEventParty.GainedInfluence > 0.001f ||
                mainPartyMapEventParty.PlunderedGold > 0 ||
                Math.Abs(committedMoraleChange) > 0.001f;

            bool hasCommittedLoserRewards =
                mainPartyMapEventParty.GoldLost > 0 ||
                Math.Abs(committedMoraleChange) > 0.001f;

            bool hasCommittedAftermath = projection.MainPartyOnWinnerSide
                ? hasCommittedWinnerRewards
                : hasCommittedLoserRewards;
            if (!hasCommittedAftermath)
                return false;

            projection.UsedCommittedMapEventResults = true;
            projection.Source = "committed-map-event-party";
            projection.ProjectedRenown = Math.Max(0f, mainPartyMapEventParty.GainedRenown);
            projection.ProjectedInfluence = Math.Max(0f, mainPartyMapEventParty.GainedInfluence);
            projection.ProjectedMoraleChange = committedMoraleChange;
            projection.ProjectedGoldGain = Math.Max(0, mainPartyMapEventParty.PlunderedGold);
            projection.ProjectedGoldLoss = Math.Max(0, mainPartyMapEventParty.GoldLost);
            return true;
        }

        private static float TryCalculateWinnerAftermathScale(MapEvent battle, MapEventSide defeatedMapSide)
        {
            if (battle == null || defeatedMapSide == null)
                return 1f;

            try
            {
                float defeatedSideStartingStrength = battle.StrengthOfSide[(int)defeatedMapSide.MissionSide];
                if (defeatedSideStartingStrength <= 0.01f)
                    return 1f;

                float defeatedSideRemainingStrength = 0f;
                foreach (MapEventParty defeatedParty in defeatedMapSide.Parties)
                {
                    if (defeatedParty?.Party == null)
                        continue;

                    defeatedSideRemainingStrength += defeatedParty.Party.GetCustomStrength(
                        defeatedParty.Party.Side,
                        MapEvent.PowerCalculationContext.PlainBattle);
                }

                float aftermathScale = Math.Max(0f, defeatedSideStartingStrength - defeatedSideRemainingStrength) / defeatedSideStartingStrength;
                return Math.Max(0f, Math.Min(1f, aftermathScale));
            }
            catch
            {
                return 1f;
            }
        }

        private static CharacterObject TryResolveCharacterObjectFromIds(params string[] ids)
        {
            if (ids == null)
                return null;

            foreach (string id in ids)
            {
                CharacterObject resolved = TryResolveCharacterObjectById(id);
                if (resolved != null)
                    return resolved;
            }

            return null;
        }

        private static CharacterObject TryResolveCharacterObjectById(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || MBObjectManager.Instance == null)
                return null;

            try
            {
                return MBObjectManager.Instance.GetObject<BasicCharacterObject>(id) as CharacterObject;
            }
            catch
            {
                return null;
            }
        }

        private static SkillObject TryResolveSkillObject(string skillHint)
        {
            if (string.IsNullOrWhiteSpace(skillHint))
                return null;

            if (TryGetDefaultSkillObject(skillHint) is SkillObject directSkill)
                return directSkill;

            try
            {
                return MBObjectManager.Instance?.GetObject<SkillObject>(skillHint);
            }
            catch
            {
                return null;
            }
        }

        private static SkillObject TryResolveBestCombatSkillObject(CharacterObject character)
        {
            if (character == null)
                return null;

            string[] candidateSkills = { "OneHanded", "TwoHanded", "Polearm", "Bow", "Crossbow", "Throwing" };
            string bestSkillName = null;
            int bestSkillValue = -1;
            foreach (string candidateSkill in candidateSkills)
            {
                int candidateValue = TryGetCharacterSkillValue(character, candidateSkill);
                if (candidateValue <= bestSkillValue)
                    continue;

                bestSkillValue = candidateValue;
                bestSkillName = candidateSkill;
            }

            return TryResolveSkillObject(bestSkillName);
        }

        private static void AddWritebackSample(ICollection<string> samples, string sample, int maxCount = 12)
        {
            if (samples == null || string.IsNullOrWhiteSpace(sample) || samples.Count >= maxCount)
                return;

            samples.Add(sample);
        }

        private static RewardStateAuditSnapshot CaptureMainPartyRewardStateAuditSnapshot(string source)
        {
            MobileParty mainParty = MobileParty.MainParty;
            PartyBase mainPartyBase = mainParty?.Party;
            Hero leaderHero = mainPartyBase?.LeaderHero ?? Hero.MainHero;
            Clan clan = leaderHero?.Clan ?? Hero.MainHero?.Clan ?? Clan.PlayerClan;

            if (mainParty == null && leaderHero == null && clan == null)
                return null;

            return new RewardStateAuditSnapshot
            {
                LeaderHeroId = leaderHero?.StringId,
                ClanId = TryGetStringId(clan),
                Gold = leaderHero != null ? TryGetIntProperty(leaderHero, "Gold") : 0,
                ClanRenown = clan != null ? TryGetFloatProperty(clan, "Renown") : 0f,
                ClanInfluence = clan != null ? TryGetFloatProperty(clan, "Influence") : 0f,
                RecentEventsMorale = mainParty != null ? TryGetFloatProperty(mainParty, "RecentEventsMorale") : 0f,
                Source = source
            };
        }

        private static RewardStateAuditSnapshot CloneRewardStateAuditSnapshot(RewardStateAuditSnapshot source)
        {
            if (source == null)
                return null;

            return new RewardStateAuditSnapshot
            {
                LeaderHeroId = source.LeaderHeroId,
                ClanId = source.ClanId,
                Gold = source.Gold,
                ClanRenown = source.ClanRenown,
                ClanInfluence = source.ClanInfluence,
                RecentEventsMorale = source.RecentEventsMorale,
                Source = source.Source
            };
        }

        private static void ApplyRewardStateAuditDeltas(
            RewardStateAuditSnapshot beforeSnapshot,
            BattleResultWritebackSummary summary)
        {
            BattleResultWritebackSummary.RewardApplySummary rewardApply = summary?.RewardApply;
            if (beforeSnapshot == null || rewardApply == null)
                return;

            RewardStateAuditSnapshot afterSnapshot = CaptureMainPartyRewardStateAuditSnapshot("post-writeback");
            if (afterSnapshot == null)
            {
                AddWritebackSample(summary.UnresolvedSamples, "RewardAuditMissingAfterSnapshot");
                return;
            }

            rewardApply.AuditReady = true;
            rewardApply.AuditSource = (beforeSnapshot.Source ?? "unknown") + "->" + (afterSnapshot.Source ?? "unknown");
            rewardApply.ActualGoldDelta = afterSnapshot.Gold - beforeSnapshot.Gold;
            rewardApply.ActualMoraleDelta = afterSnapshot.RecentEventsMorale - beforeSnapshot.RecentEventsMorale;
            rewardApply.ActualRenownDelta = afterSnapshot.ClanRenown - beforeSnapshot.ClanRenown;
            rewardApply.ActualInfluenceDelta = afterSnapshot.ClanInfluence - beforeSnapshot.ClanInfluence;

            if (!string.IsNullOrWhiteSpace(beforeSnapshot.LeaderHeroId) &&
                !string.Equals(beforeSnapshot.LeaderHeroId, afterSnapshot.LeaderHeroId, StringComparison.OrdinalIgnoreCase))
            {
                AddWritebackSample(
                    summary.UnresolvedSamples,
                    "RewardAuditLeaderChanged:" + beforeSnapshot.LeaderHeroId + "->" + (afterSnapshot.LeaderHeroId ?? "none"));
            }

            if (!string.IsNullOrWhiteSpace(beforeSnapshot.ClanId) &&
                !string.Equals(beforeSnapshot.ClanId, afterSnapshot.ClanId, StringComparison.OrdinalIgnoreCase))
            {
                AddWritebackSample(
                    summary.UnresolvedSamples,
                    "RewardAuditClanChanged:" + beforeSnapshot.ClanId + "->" + (afterSnapshot.ClanId ?? "none"));
            }

            AddWritebackSample(
                summary.AdjustedSamples,
                "RewardAudit:" +
                " Gold=" + rewardApply.ActualGoldDelta +
                " Morale=" + rewardApply.ActualMoraleDelta.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) +
                " Renown=" + rewardApply.ActualRenownDelta.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) +
                " Influence=" + rewardApply.ActualInfluenceDelta.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
        }

        private static BattleResultWritebackSummary.RewardProjectionSummary CloneRewardProjectionSummary(
            BattleResultWritebackSummary.RewardProjectionSummary source)
        {
            if (source == null)
                return null;

            return new BattleResultWritebackSummary.RewardProjectionSummary
            {
                Ready = source.Ready,
                UsedCommittedMapEventResults = source.UsedCommittedMapEventResults,
                UsedMapEventContribution = source.UsedMapEventContribution,
                MainPartyOnWinnerSide = source.MainPartyOnWinnerSide,
                UsedSnapshotContribution = source.UsedSnapshotContribution,
                Source = source.Source,
                WinnerSide = source.WinnerSide,
                MainPartySide = source.MainPartySide,
                WinnerRenownValue = source.WinnerRenownValue,
                WinnerInfluenceValue = source.WinnerInfluenceValue,
                ContributionShare = source.ContributionShare,
                ProjectedRenown = source.ProjectedRenown,
                ProjectedInfluence = source.ProjectedInfluence,
                ProjectedMoraleChange = source.ProjectedMoraleChange,
                ProjectedGoldGain = source.ProjectedGoldGain,
                ProjectedGoldLoss = source.ProjectedGoldLoss
            };
        }

        private static BattleResultWritebackSummary.LootAftermathSummary CloneLootAftermathSummary(
            BattleResultWritebackSummary.LootAftermathSummary source)
        {
            if (source == null)
                return null;

            var clone = new BattleResultWritebackSummary.LootAftermathSummary
            {
                Ready = source.Ready,
                Source = source.Source,
                PrisonerSource = source.PrisonerSource,
                LootMemberCount = source.LootMemberCount,
                LootPrisonerCount = source.LootPrisonerCount,
                LootItemStacks = source.LootItemStacks,
                LootItemUnits = source.LootItemUnits,
                LootMemberSample = source.LootMemberSample,
                LootPrisonerSample = source.LootPrisonerSample,
                LootItemSample = source.LootItemSample
            };

            foreach (BattleResultWritebackSummary.LootTroopEntrySummary entry in source.PrisonerEntries)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.CharacterId) || entry.Amount <= 0)
                    continue;

                clone.PrisonerEntries.Add(new BattleResultWritebackSummary.LootTroopEntrySummary
                {
                    CharacterId = entry.CharacterId,
                    Amount = entry.Amount
                });
            }

            foreach (BattleResultWritebackSummary.LootItemEntrySummary entry in source.ItemEntries)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.ItemId) || entry.Amount <= 0)
                    continue;

                clone.ItemEntries.Add(new BattleResultWritebackSummary.LootItemEntrySummary
                {
                    ItemId = entry.ItemId,
                    Amount = entry.Amount
                });
            }

            return clone;
        }

        private void TryHandleBattleResultMissionExit()
        {
            Mission mission = Mission.Current;
            if (mission == null && _hostRestoredResult == null ||
                GameNetwork.IsClient && !IsHostedLocalCampaignBattleClient() ||
                TaleWorlds.CampaignSystem.Campaign.Current == null)
                return;

            if (mission != null && mission.CurrentState == Mission.State.Continuing)
                TraceCampaignSceneWeather(mission);

            if (DateTime.UtcNow < _nextMissionBattleResultPollUtc)
                return;

            _nextMissionBattleResultPollUtc = DateTime.UtcNow.AddMilliseconds(250);

            CoopBattleResultBridgeFile.BattleResultSnapshot result = _hostRestoredResult ?? CoopBattleResultBridgeFile.ReadResult(logRead: false);
            if (result == null)
                return;

            CoopBattleResultCampaignEvaluation campaignEvaluation =
                EvaluateBattleResultForActiveCampaign(
                    result,
                    requireModernBattleInstanceMatch: true,
                    allowReservedLegacyContinuation: true);
            if (!campaignEvaluation.IsAllowed)
                return;

            if (result.UpdatedUtc <= _missionEnteredUtc)
                return;

            if (!TryEnsureBattleResultApplicationLease(campaignEvaluation))
                return;

            string resultKey = campaignEvaluation.JournalKey;

            if (string.Equals(_lastMissionExitRequestedBattleResultKey, resultKey, StringComparison.Ordinal))
                return;

            bool deferFinalAftermath = ShouldDeferFinalBattleAftermath(result);
            bool useNativeFinalLordsHallAftermath = ShouldUseNativeFinalLordsHallAftermath(result);
            bool useNativeFinalLandBattleAftermath = ShouldUseNativeFinalLandBattleAftermath(result);
            bool useNativeSiegeAmbushAftermath = ShouldUseNativeSiegeAmbushAftermath(result);
            MapEvent currentBattle = PlayerEncounter.Battle;
            Settlement currentSettlement =
                PlayerEncounter.EncounterSettlement ??
                currentBattle?.MapEventSettlement ??
                MobileParty.MainParty?.CurrentSettlement;
            BattleSnapshotMessage currentSnapshot =
                BattleSnapshotRuntimeState.GetCurrent() ??
                BattleSnapshotRuntimeState.GetState()?.Snapshot;
            bool isFinalHideoutResult =
                ExactHideoutNativeAftermathRuntime.IsFinalHideoutResult(
                    currentBattle,
                    result);
            bool isNightHideoutMission =
                HideoutAmbushCampaignBattleAdapter.IsCampaignStage(
                    currentBattle,
                    currentSettlement,
                    mission);
            bool isNightHideoutSnapshot =
                CoopHideoutAmbushContract.IsHideoutAmbushScenario(
                    currentSnapshot?.ScenarioContext?.ScenarioKind);
            bool snapshotBattleInstanceMatches =
                currentSnapshot != null &&
                !string.IsNullOrWhiteSpace(currentSnapshot.BattleInstanceId) &&
                !string.IsNullOrWhiteSpace(result.BattleInstanceId) &&
                string.Equals(
                    currentSnapshot.BattleInstanceId,
                    result.BattleInstanceId,
                    StringComparison.Ordinal);
            bool suppressNightHideoutAftermath =
                HideoutMannequinIsolation.ShouldSuppressAftermath(
                    isCampaignHostProcess:
                        TaleWorlds.CampaignSystem.Campaign.Current != null &&
                        !GameNetwork.IsClient,
                    isPlayerHideoutBattle:
                        currentBattle?.IsHideoutBattle == true &&
                        currentBattle.IsPlayerMapEvent,
                    isNightHideoutMission: isNightHideoutMission,
                    isNightHideoutSnapshot: isNightHideoutSnapshot,
                    isFinalHideoutResult: isFinalHideoutResult,
                    battleInstanceMatches: snapshotBattleInstanceMatches,
                    out string hideoutMannequinIsolationDiagnostics);
            if (suppressNightHideoutAftermath)
            {
                HideoutMannequinIsolation.LogSuppressionOnce(
                    resultKey,
                    result.BattleInstanceId,
                    hideoutMannequinIsolationDiagnostics);
            }
            bool useExactSiegeAssaultEngineResult =
                ExactSiegeAssaultCampaignBattleAdapter
                    .IsCampaignResultCandidate(
                        PlayerEncounter.Battle,
                        result);
            if (useExactSiegeAssaultEngineResult)
            {
                BattleSnapshotMessage snapshot =
                    BattleSnapshotRuntimeState.GetCurrent() ??
                    BattleSnapshotRuntimeState.GetState()?.Snapshot;
                string siegeAssaultEngineDiagnostics;
                bool enginesApplied = _hostRestoredResult != null
                    ? ExactSiegeAssaultCampaignBattleAdapter.TryApplyRestoredCampaignSiegeEngineResult(
                        PlayerEncounter.Battle, snapshot, result, out siegeAssaultEngineDiagnostics)
                    : ExactSiegeAssaultCampaignBattleAdapter.TryApplyMissionSiegeEngineResult(
                        PlayerEncounter.Battle, snapshot, mission, result, out siegeAssaultEngineDiagnostics);
                if (!enginesApplied)
                {
                    if (!string.Equals(
                            _lastMissionExitFailedBattleResultKey,
                            resultKey,
                            StringComparison.Ordinal))
                    {
                        _lastMissionExitFailedBattleResultKey = resultKey;
                        ModLogger.Info(
                            "BattleDetector: siege-assault mission exit deferred because exact siege-engine result could not be applied. " +
                            "BattleId=" + (result.BattleId ?? "null") +
                            " Diagnostics={" +
                            siegeAssaultEngineDiagnostics + "}.");
                    }

                    return;
                }
            }
            if (useNativeSiegeAmbushAftermath)
            {
                string siegeAmbushEngineDiagnostics;
                bool enginesApplied = _hostRestoredResult != null
                    ? ExactSiegeAssaultCampaignBattleAdapter.TryApplyRestoredCampaignSiegeAmbushEngineResult(
                        currentBattle, currentSnapshot, result, out siegeAmbushEngineDiagnostics)
                    : SiegeAmbushCampaignBattleAdapter.TryApplyMissionSiegeEngineResult(
                        mission, result, out siegeAmbushEngineDiagnostics);
                if (!enginesApplied)
                {
                    if (!string.Equals(
                            _lastMissionExitFailedBattleResultKey,
                            resultKey,
                            StringComparison.Ordinal))
                    {
                        _lastMissionExitFailedBattleResultKey = resultKey;
                        ModLogger.Info(
                            "BattleDetector: siege-ambush mission exit deferred because siege-engine result could not be applied. " +
                            "BattleId=" + (result.BattleId ?? "null") +
                            " Diagnostics={" + siegeAmbushEngineDiagnostics + "}.");
                    }

                    return;
                }

                TryApplySiegeAmbushWritebackBeforeMissionExit(result, resultKey);
            }

            if (!deferFinalAftermath)
            {
                TryCacheHostAftermathRewardAuditSnapshot(resultKey);
                if (!useNativeFinalLordsHallAftermath &&
                    !useNativeFinalLandBattleAftermath &&
                    !useNativeSiegeAmbushAftermath)
                {
                    TryCacheHostAftermathRewardProjection(result, resultKey);
                    TryCacheHostAftermathLootSummary(result, resultKey);
                }
            }
            if (!useNativeSiegeAmbushAftermath)
            {
                if (result.OpenSeaFleet != null && ReferenceEquals(result, _hostRestoredResult))
                {
                    ApplyRestoredNavalProgression(currentBattle, _hostRestoredSnapshot, result, resultKey);
                }
                else
                {
                    if (!suppressNightHideoutAftermath)
                        TryInjectMainPartyBattleResultPreviewIntoLiveEncounter(result, resultKey);

                    TryInjectFinalSiegeDefenderBattleResultPreviewIntoLiveEncounter(result, resultKey);
                    TryInjectFinalLandBattleDefeatedSideBattleResultPreviewIntoLiveEncounter(result, resultKey);
                }
            }
            bool finalSiegeDefenderPreviewApplied = string.Equals(
                _cachedHostAftermathFinalSiegeDefenderPreviewResultKey,
                resultKey,
                StringComparison.Ordinal);
            if (!deferFinalAftermath &&
                !useNativeFinalLordsHallAftermath &&
                !useNativeFinalLandBattleAftermath &&
                !useNativeSiegeAmbushAftermath &&
                !isFinalHideoutResult &&
                !finalSiegeDefenderPreviewApplied)
            {
                // A completed final-siege preview already exposes the wounded defenders to
                // MapEvent.CaptureDefeatedPartyMembers. Pre-populating its loot roster here
                // would make the native capture path add the same prisoners a second time.
                TryInjectMainPartyPrisonerAftermathIntoLiveMapEvent(result);
            }

            bool encounterPrepared = TryPrepareAuthoritativeEncounterResultBridge(result);
            bool finalLandBattleCompletionArmed = false;
            string finalLandBattleCompletionDiagnostics = "not-requested";
            if (encounterPrepared && ShouldCommitFinalLandBattleWinner(result))
            {
                TryCacheFinalLandBattleEndHealing(result, resultKey);
                List<KeyValuePair<Hero, int>> finalHeroHitPoints =
                    _cachedHostAftermathMainPartyPreviewHeroHitPointsByHeroId
                        .Select(pair => new KeyValuePair<Hero, int>(
                            TryResolveCharacterObjectFromIds(pair.Key)?.HeroObject,
                            pair.Value))
                        .Where(pair => pair.Key != null)
                        .ToList();
                List<Hero> finalDefeatedUnconsciousHeroes =
                    BuildFinalDefeatedUnconsciousHeroCandidates(
                        result,
                        includePendingLordsHallStage: false);
                finalLandBattleCompletionArmed =
                    ExactLandBattleCampaignBattleAdapter.TryArmFinalEncounterCompletion(
                        PlayerEncounter.Battle,
                        result,
                        finalHeroHitPoints,
                        finalDefeatedUnconsciousHeroes,
                        out finalLandBattleCompletionDiagnostics);
            }
            if (result.OpenSeaFleet != null && ReferenceEquals(result, _hostRestoredResult) &&
                !finalLandBattleCompletionArmed)
                throw new InvalidOperationException("The restored naval result could not prepare its original encounter continuation.");

            bool finalSiegeHeroCaptureArmed = false;
            string finalSiegeHeroCaptureDiagnostics = "not-requested";
            if (encounterPrepared && ShouldArmFinalSiegeHeroCapture(result))
            {
                List<Hero> finalSiegeDefeatedUnconsciousHeroes =
                    BuildFinalDefeatedUnconsciousHeroCandidates(
                        result,
                        includePendingLordsHallStage:
                            LordsHallResultBridge.IsLordsHallResult(result));
                finalSiegeHeroCaptureArmed = ExactCampaignHeroCaptureRuntime.TryArm(
                    PlayerEncounter.Battle,
                    result,
                    result.BattleStage,
                    finalSiegeDefeatedUnconsciousHeroes,
                    out finalSiegeHeroCaptureDiagnostics);
            }
            bool finalSiegeNativeAftermathArmed = false;
            string finalSiegeNativeAftermathDiagnostics = "not-requested";
            if (encounterPrepared &&
                ExactSiegeAssaultNativeAftermathRuntime.IsFinalSiegeResult(
                    PlayerEncounter.Battle,
                    result))
            {
                IEnumerable<CoopBattleResultBridgeFile.BattleResultEntrySnapshot> previousStageCasualties =
                    LordsHallResultBridge.IsLordsHallResult(result)
                        ? _pendingLordsHallCasualtyEntries
                        : Enumerable.Empty<CoopBattleResultBridgeFile.BattleResultEntrySnapshot>();
                finalSiegeNativeAftermathArmed =
                    ExactSiegeAssaultNativeAftermathRuntime.TryArm(
                        PlayerEncounter.Battle,
                        result,
                        previousStageCasualties,
                        out finalSiegeNativeAftermathDiagnostics);
            }
            bool siegeAmbushNativeAftermathArmed = false;
            string siegeAmbushNativeAftermathDiagnostics = "not-requested";
            if (encounterPrepared && useNativeSiegeAmbushAftermath)
            {
                siegeAmbushNativeAftermathArmed =
                    ExactSiegeAmbushNativeAftermathRuntime.TryArm(
                        PlayerEncounter.Battle,
                        result,
                        out siegeAmbushNativeAftermathDiagnostics);
            }
            bool hideoutNativeAftermathArmed = false;
            string hideoutNativeAftermathDiagnostics = "not-requested";
            if (encounterPrepared && isFinalHideoutResult)
            {
                if (suppressNightHideoutAftermath)
                {
                    hideoutNativeAftermathDiagnostics =
                        "suppressed-by-hideout-mannequin-isolation Mode=" +
                        HideoutMannequinIsolation.RequestedModeName;
                }
                else
                {
                    hideoutNativeAftermathArmed =
                        ExactHideoutNativeAftermathRuntime.TryArm(
                            PlayerEncounter.Battle,
                            result,
                            out hideoutNativeAftermathDiagnostics);
                }
            }
            bool exitRequested = _hostRestoredResult != null || TryRequestLocalMissionExit(mission, "campaign battle_result bridge");
            if (exitRequested)
            {
                bool dedicatedEndMissionRequested = false;
                if (ShouldNotifyDedicatedHelper())
                {
                    try
                    {
                        dedicatedEndMissionRequested = DedicatedServerCommands.SendEndMission();
                    }
                    catch (Exception ex)
                    {
                        ModLogger.Info("DedicatedServerCommands.SendEndMission: " + ex.Message);
                    }
                }

                _lastMissionExitRequestedBattleResultKey = resultKey;
                _lastMissionExitFailedBattleResultKey = null;
                ModLogger.Info(
                    "BattleDetector: battle_result detected during active campaign mission. " +
                    "Requested local mission exit. " +
                    "DedicatedEndMissionRequested=" + dedicatedEndMissionRequested + " " +
                    "EncounterPrepared=" + encounterPrepared + " " +
                    "FinalLandBattleCompletionArmed=" + finalLandBattleCompletionArmed + " " +
                    "FinalLandBattleCompletionDiagnostics=[" + finalLandBattleCompletionDiagnostics + "] " +
                    "FinalSiegeHeroCaptureArmed=" + finalSiegeHeroCaptureArmed + " " +
                    "FinalSiegeHeroCaptureDiagnostics=[" + finalSiegeHeroCaptureDiagnostics + "] " +
                    "FinalSiegeNativeAftermathArmed=" + finalSiegeNativeAftermathArmed + " " +
                    "FinalSiegeNativeAftermathDiagnostics=[" + finalSiegeNativeAftermathDiagnostics + "] " +
                    "SiegeAmbushNativeAftermathArmed=" + siegeAmbushNativeAftermathArmed + " " +
                    "SiegeAmbushNativeAftermathDiagnostics=[" + siegeAmbushNativeAftermathDiagnostics + "] " +
                    "HideoutNativeAftermathArmed=" + hideoutNativeAftermathArmed + " " +
                    "HideoutNativeAftermathDiagnostics=[" + hideoutNativeAftermathDiagnostics + "] " +
                    "BattleId=" + (result.BattleId ?? "null") +
                    " WinnerSide=" + (result.WinnerSide ?? "none") +
                    " MissionScene=" + SafeMissionSceneName(mission) + ".");
                return;
            }

            if (finalSiegeNativeAftermathArmed &&
                ExactSiegeAssaultNativeAftermathRuntime.TryRollback(
                    PlayerEncounter.Battle,
                    resultKey,
                    out string siegeAftermathRollbackDiagnostics))
            {
                finalSiegeNativeAftermathDiagnostics +=
                    " ExitRequestRollback={" +
                    siegeAftermathRollbackDiagnostics + "}";
            }

            if (siegeAmbushNativeAftermathArmed &&
                ExactSiegeAmbushNativeAftermathRuntime.TryRollback(
                    PlayerEncounter.Battle,
                    resultKey,
                    out string siegeAmbushAftermathRollbackDiagnostics))
            {
                siegeAmbushNativeAftermathDiagnostics +=
                    " ExitRequestRollback={" +
                    siegeAmbushAftermathRollbackDiagnostics + "}";
            }

            if (hideoutNativeAftermathArmed &&
                ExactHideoutNativeAftermathRuntime.TryRollback(
                    PlayerEncounter.Battle,
                    resultKey,
                    out string hideoutAftermathRollbackDiagnostics))
            {
                hideoutNativeAftermathDiagnostics +=
                    " ExitRequestRollback={" +
                    hideoutAftermathRollbackDiagnostics + "}";
            }

            if (string.Equals(_lastMissionExitFailedBattleResultKey, resultKey, StringComparison.Ordinal))
                return;

            _lastMissionExitFailedBattleResultKey = resultKey;
            ModLogger.Info(
                "BattleDetector: battle_result detected during active campaign mission, but local mission exit request failed. " +
                "BattleId=" + (result.BattleId ?? "null") +
                " WinnerSide=" + (result.WinnerSide ?? "none") +
                " MissionScene=" + SafeMissionSceneName(mission) + ".");
        }

        private void TryCacheHostAftermathRewardProjection(
            CoopBattleResultBridgeFile.BattleResultSnapshot result,
            string resultKey)
        {
            if (result == null || string.IsNullOrWhiteSpace(resultKey))
                return;

            try
            {
                Dictionary<string, EncounterPartyWritebackState> encounterParties = ResolveEncounterPartyWritebackStates();
                var summary = new BattleResultWritebackSummary();
                TryBuildMainPartyRewardProjection(result, encounterParties, summary);
                if (!summary.RewardProjection.Ready)
                    return;

                _cachedHostAftermathRewardResultKey = resultKey;
                _cachedHostAftermathRewardProjection = CloneRewardProjectionSummary(summary.RewardProjection);

                ModLogger.Info(
                    "BattleDetector: cached host aftermath reward projection before mission exit. " +
                    "BattleId=" + (result.BattleId ?? "null") +
                    " WinnerSide=" + (result.WinnerSide ?? "none") +
                    " Source=" + (summary.RewardProjection.Source ?? "none") +
                    " GoldDelta=" + summary.RewardProjection.ProjectedGoldDelta +
                    " Renown=" + summary.RewardProjection.ProjectedRenown.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) +
                    " Influence=" + summary.RewardProjection.ProjectedInfluence.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) +
                    " Morale=" + summary.RewardProjection.ProjectedMoraleChange.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + ".");
            }
            catch (Exception ex)
            {
                ModLogger.Info("BattleDetector: failed to cache host aftermath reward projection: " + ex.Message);
            }
        }

        private void TryCacheHostAftermathRewardAuditSnapshot(string resultKey)
        {
            if (string.IsNullOrWhiteSpace(resultKey))
                return;

            try
            {
                RewardStateAuditSnapshot snapshot = CaptureMainPartyRewardStateAuditSnapshot("before-mission-exit");
                if (snapshot == null)
                    return;

                _cachedHostAftermathRewardAuditResultKey = resultKey;
                _cachedHostAftermathRewardAuditSnapshot = CloneRewardStateAuditSnapshot(snapshot);

                ModLogger.Info(
                    "BattleDetector: cached host aftermath reward state audit before mission exit. " +
                    "Leader=" + (snapshot.LeaderHeroId ?? "none") +
                    " Clan=" + (snapshot.ClanId ?? "none") +
                    " Gold=" + snapshot.Gold +
                    " Renown=" + snapshot.ClanRenown.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) +
                    " Influence=" + snapshot.ClanInfluence.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) +
                    " Morale=" + snapshot.RecentEventsMorale.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + ".");
            }
            catch (Exception ex)
            {
                ModLogger.Info("BattleDetector: failed to cache host aftermath reward state audit: " + ex.Message);
            }
        }

        private void TryCacheHostAftermathLootSummary(
            CoopBattleResultBridgeFile.BattleResultSnapshot result,
            string resultKey)
        {
            if (result == null || string.IsNullOrWhiteSpace(resultKey))
                return;

            try
            {
                var summary = new BattleResultWritebackSummary();
                TryBuildMainPartyLootAftermathAudit(summary);
                if (!summary.LootAftermath.Ready)
                    return;

                _cachedHostAftermathLootResultKey = resultKey;
                _cachedHostAftermathLootSummary = CloneLootAftermathSummary(summary.LootAftermath);

                ModLogger.Info(
                    "BattleDetector: cached host aftermath loot summary before mission exit. " +
                    "BattleId=" + (result.BattleId ?? "null") +
                    " WinnerSide=" + (result.WinnerSide ?? "none") +
                    " Source=" + (summary.LootAftermath.Source ?? "none") +
                    " Members=" + summary.LootAftermath.LootMemberCount +
                    " Prisoners=" + summary.LootAftermath.LootPrisonerCount +
                    " ItemStacks=" + summary.LootAftermath.LootItemStacks +
                    " ItemUnits=" + summary.LootAftermath.LootItemUnits + ".");
            }
            catch (Exception ex)
            {
                ModLogger.Info("BattleDetector: failed to cache host aftermath loot summary: " + ex.Message);
            }
        }

        private void TryInjectMainPartyPrisonerAftermathIntoLiveMapEvent(
            CoopBattleResultBridgeFile.BattleResultSnapshot result)
        {
            if (result == null)
                return;

            try
            {
                MapEvent battle = PlayerEncounter.Battle;
                PartyBase mainParty = MobileParty.MainParty?.Party;
                if (battle == null || mainParty == null)
                    return;

                MapEventSide mainPartySide = battle.GetMapEventSide(mainParty.Side);
                MapEventParty mainPartyMapEventParty = TryFindMapEventParty(mainPartySide, mainParty);
                if (mainPartyMapEventParty == null)
                    return;

                TroopRoster livePrisonerRoster = mainPartyMapEventParty.RosterToReceiveLootPrisoners;
                int existingPrisonerCount = TryCountTroopRosterMembers(livePrisonerRoster, out _);
                if (existingPrisonerCount > 0)
                {
                    ModLogger.Info(
                        "BattleDetector: live prisoner aftermath injection skipped because MapEventParty already has prisoners. " +
                        "BattleId=" + (result.BattleId ?? "null") +
                        " Existing=" + existingPrisonerCount + ".");
                    return;
                }

                if (livePrisonerRoster == null)
                {
                    ModLogger.Info(
                        "BattleDetector: live prisoner aftermath injection skipped because RosterToReceiveLootPrisoners is null. " +
                        "BattleId=" + (result.BattleId ?? "null") + ".");
                    return;
                }

                Dictionary<string, EncounterPartyWritebackState> encounterParties = ResolveEncounterPartyWritebackStates();
                var summary = new BattleResultWritebackSummary();
                TryBuildMainPartyRewardProjection(result, encounterParties, summary);
                TryBuildMainPartyLootAftermathAudit(summary);
                TryBuildMainPartyPrisonerFallbackFromBattleResult(result, encounterParties, summary);

                if (summary.LootAftermath.LootPrisonerCount <= 0 ||
                    summary.LootAftermath.PrisonerEntries == null ||
                    summary.LootAftermath.PrisonerEntries.Count == 0 ||
                    !string.Equals(summary.LootAftermath.PrisonerSource, "battle-result-unconscious-fallback", StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                int injectedUnits = 0;
                int injectedStacks = 0;
                foreach (BattleResultWritebackSummary.LootTroopEntrySummary entry in summary.LootAftermath.PrisonerEntries)
                {
                    if (entry == null || string.IsNullOrWhiteSpace(entry.CharacterId) || entry.Amount <= 0)
                        continue;

                    CharacterObject characterObject = TryResolveCharacterObjectById(entry.CharacterId);
                    if (characterObject == null)
                    {
                        ModLogger.Info(
                            "BattleDetector: live prisoner aftermath injection missing character. " +
                            "CharacterId=" + entry.CharacterId + ".");
                        continue;
                    }

                    livePrisonerRoster.AddToCounts(characterObject, entry.Amount, false, 0, 0, true, -1);
                    injectedStacks++;
                    injectedUnits += entry.Amount;
                }

                if (injectedUnits <= 0)
                    return;

                ModLogger.Info(
                    "BattleDetector: injected live prisoner aftermath into MapEventParty before mission exit. " +
                    "BattleId=" + (result.BattleId ?? "null") +
                    " WinnerSide=" + (result.WinnerSide ?? "none") +
                    " PrisonerStacks=" + injectedStacks +
                    " PrisonerUnits=" + injectedUnits +
                    " Sample=" + (summary.LootAftermath.LootPrisonerSample ?? "none") + ".");
            }
            catch (Exception ex)
            {
                ModLogger.Info("BattleDetector: failed to inject live prisoner aftermath: " + ex.Message);
            }
        }

        private void TryInjectMainPartyBattleResultPreviewIntoLiveEncounter(
            CoopBattleResultBridgeFile.BattleResultSnapshot result,
            string resultKey)
        {
            if (result == null || string.IsNullOrWhiteSpace(resultKey))
                return;

            if (string.Equals(_cachedHostAftermathMainPartyPreviewResultKey, resultKey, StringComparison.Ordinal))
                return;

            try
            {
                string mainPartyId = MobileParty.MainParty?.StringId;
                if (string.IsNullOrWhiteSpace(mainPartyId))
                    return;

                Dictionary<string, EncounterPartyWritebackState> encounterParties = ResolveEncounterPartyWritebackStates();
                if (!encounterParties.TryGetValue(mainPartyId, out EncounterPartyWritebackState mainPartyState) ||
                    mainPartyState?.MemberRoster == null)
                {
                    return;
                }

                Dictionary<string, BattleResultCharacterAggregate> aggregates = BuildBattleResultCharacterAggregates(result);
                if (aggregates.Count == 0)
                    return;

                var summary = new BattleResultWritebackSummary();
                foreach (BattleResultCharacterAggregate aggregate in aggregates.Values
                             .Where(item => item != null && string.Equals(item.PartyId, mainPartyId, StringComparison.OrdinalIgnoreCase))
                             .OrderBy(item => item.HeroId, StringComparer.OrdinalIgnoreCase)
                             .ThenBy(item => item.OriginalCharacterId, StringComparer.OrdinalIgnoreCase)
                             .ThenBy(item => item.CharacterId, StringComparer.OrdinalIgnoreCase))
                {
                    bool normalizeUnclassifiedDefenderRemoval =
                        FinalSiegeDefenderEliminationContract.ShouldNormalizeDefenderRemoval(
                            result.BattleStage,
                            result.WinnerSide,
                            result.DefenderPushedBack,
                            result.IsFinalStage,
                            result.CompletionReason,
                            aggregate.SideId);
                    TryApplyAggregateToPartyRoster(
                        mainPartyState,
                        aggregate,
                        summary,
                        skipHeroHitPointsWriteback: false,
                        normalizeUnclassifiedRemovalAsWounded:
                            normalizeUnclassifiedDefenderRemoval);
                    if (aggregate.IsHero &&
                        TryResolvePartyRosterCharacter(
                            mainPartyState.MemberRoster,
                            aggregate.HeroId,
                            aggregate.OriginalCharacterId,
                            aggregate.CharacterId,
                            out _,
                            out Hero rosterHero,
                            out _,
                            out _,
                            out _) &&
                        rosterHero != null &&
                        !string.IsNullOrWhiteSpace(rosterHero.StringId))
                    {
                        _cachedHostAftermathMainPartyPreviewHeroHitPointsByHeroId[rosterHero.StringId] = Math.Max(1, rosterHero.HitPoints);
                    }
                }

                if (summary.RegularTroopsAdjusted <= 0 &&
                    summary.HeroDeathsApplied <= 0 &&
                    summary.HeroWoundsApplied <= 0 &&
                    summary.HeroHitPointsAdjusted <= 0)
                {
                    return;
                }

                _cachedHostAftermathMainPartyPreviewResultKey = resultKey;
                _cachedHostAftermathMainPartyPreviewHeroHpApplied = summary.HeroHitPointsAdjusted > 0;

                ModLogger.Info(
                    "BattleDetector: injected main-party battle_result preview into live encounter before mission exit. " +
                    "BattleId=" + (result.BattleId ?? "null") +
                    " WinnerSide=" + (result.WinnerSide ?? "none") +
                    " TroopsAdjusted=" + summary.RegularTroopsAdjusted +
                    " HeroDeaths=" + summary.HeroDeathsApplied +
                    " HeroWounds=" + summary.HeroWoundsApplied +
                    " HeroHpAdjusted=" + summary.HeroHitPointsAdjusted +
                    " HeroHpLoss=" + summary.HeroHitPointLossApplied +
                    " AdjustedSamples=[" + string.Join("; ", summary.AdjustedSamples) + "].");
            }
            catch (Exception ex)
            {
                ModLogger.Info("BattleDetector: failed to inject main-party battle_result preview before mission exit: " + ex.Message);
            }
        }

        private void TryInjectFinalSiegeDefenderBattleResultPreviewIntoLiveEncounter(
            CoopBattleResultBridgeFile.BattleResultSnapshot result,
            string resultKey)
        {
            if (result?.Entries == null ||
                string.IsNullOrWhiteSpace(resultKey) ||
                !LordsHallResultBridge.ShouldIncludeInFinalSiegeDefenderPreview(result))
            {
                return;
            }

            if (string.Equals(
                    _cachedHostAftermathFinalSiegeDefenderPreviewResultKey,
                    resultKey,
                    StringComparison.Ordinal))
            {
                return;
            }

            try
            {
                var defenderPartyIds = new HashSet<string>(
                    result.Entries
                        .Where(entry =>
                            entry != null &&
                            string.Equals(entry.SideId, "Defender", StringComparison.OrdinalIgnoreCase) &&
                            !string.IsNullOrWhiteSpace(entry.PartyId))
                        .Select(entry => entry.PartyId),
                    StringComparer.OrdinalIgnoreCase);
                if (defenderPartyIds.Count == 0)
                    return;

                Dictionary<string, EncounterPartyWritebackState> encounterParties = ResolveEncounterPartyWritebackStates();
                Dictionary<string, BattleResultCharacterAggregate> aggregates = BuildBattleResultCharacterAggregates(result);
                var summary = new BattleResultWritebackSummary
                {
                    Aggregates = aggregates.Count,
                    EncounterParties = encounterParties.Count
                };

                foreach (BattleResultCharacterAggregate aggregate in aggregates.Values
                             .Where(item =>
                                 item != null &&
                                 defenderPartyIds.Contains(item.PartyId ?? string.Empty))
                             .OrderBy(item => item.PartyId, StringComparer.OrdinalIgnoreCase)
                             .ThenBy(item => item.HeroId, StringComparer.OrdinalIgnoreCase)
                             .ThenBy(item => item.OriginalCharacterId, StringComparer.OrdinalIgnoreCase)
                             .ThenBy(item => item.CharacterId, StringComparer.OrdinalIgnoreCase))
                {
                    if (!encounterParties.TryGetValue(
                            aggregate.PartyId ?? string.Empty,
                            out EncounterPartyWritebackState partyState) ||
                        partyState?.MemberRoster == null)
                    {
                        summary.UnresolvedPartyAggregates++;
                        AddWritebackSample(
                            summary.UnresolvedSamples,
                            "MissingDefenderParty:" +
                            (aggregate.PartyId ?? "null") + "/" +
                            (aggregate.TroopName ?? aggregate.IdentityKey ?? "entry"));
                        continue;
                    }

                    // The main-party preview immediately above already applies this same absolute roster state.
                    if (partyState.IsMainParty)
                        continue;

                    bool normalizeUnclassifiedDefenderRemoval =
                        FinalSiegeDefenderEliminationContract.ShouldNormalizeDefenderRemoval(
                            result.BattleStage,
                            result.WinnerSide,
                            result.DefenderPushedBack,
                            result.IsFinalStage,
                            result.CompletionReason,
                            aggregate.SideId);
                    bool shouldWoundUnclassifiedRemovedHero =
                        FinalSiegeDefenderEliminationContract.ShouldWoundUnclassifiedRemovedHero(
                            aggregate.ActiveCount,
                            aggregate.KilledCount,
                            aggregate.UnconsciousCount,
                            aggregate.OtherRemovedCount,
                            normalizeUnclassifiedDefenderRemoval);

                    // Healthy heroes do not affect the casualty preview; avoid applying their partial HP early.
                    if (aggregate.IsHero &&
                        !aggregate.HeroShouldBeKilled &&
                        !aggregate.HeroShouldBeWounded &&
                        !shouldWoundUnclassifiedRemovedHero)
                        continue;

                    summary.ResolvedPartyAggregates++;
                    TryApplyAggregateToPartyRoster(
                        partyState,
                        aggregate,
                        summary,
                        skipHeroHitPointsWriteback: false,
                        normalizeUnclassifiedRemovalAsWounded:
                            normalizeUnclassifiedDefenderRemoval);
                }

                _cachedHostAftermathFinalSiegeDefenderPreviewResultKey = resultKey;
                ModLogger.Info(
                    "BattleDetector: injected final siege defender battle_result preview before mission exit. " +
                    "BattleId=" + (result.BattleId ?? "null") +
                    " ResultKey=" + resultKey +
                    " DefenderParties=" + defenderPartyIds.Count +
                    " RoutedDefenders=" + result.RoutedDefenderCount +
                    " TroopsAdjusted=" + summary.RegularTroopsAdjusted +
                    " HeroDeaths=" + summary.HeroDeathsApplied +
                    " HeroWounds=" + summary.HeroWoundsApplied +
                    " Unresolved=" + summary.UnresolvedPartyAggregates +
                    " AdjustedSamples=[" + string.Join("; ", summary.AdjustedSamples) + "]" +
                    " UnresolvedSamples=[" + string.Join("; ", summary.UnresolvedSamples) + "].");
            }
            catch (Exception ex)
            {
                ModLogger.Info(
                    "BattleDetector: failed to inject final siege defender battle_result preview before mission exit: " +
                    ex.Message);
            }
        }

        private void TryInjectFinalLandBattleDefeatedSideBattleResultPreviewIntoLiveEncounter(
            CoopBattleResultBridgeFile.BattleResultSnapshot result,
            string resultKey)
        {
            if (result?.Entries == null ||
                string.IsNullOrWhiteSpace(resultKey) ||
                !ShouldUseNativeFinalLandBattleAftermath(result))
            {
                return;
            }

            if (string.Equals(
                    _cachedHostAftermathFinalLandBattleDefeatedSidePreviewResultKey,
                    resultKey,
                    StringComparison.Ordinal))
            {
                return;
            }

            try
            {
                BattleSideEnum winnerSide = TryResolveWinnerSideEnum(result.WinnerSide);
                if (winnerSide == BattleSideEnum.None)
                    return;

                BattleSideEnum defeatedSide = winnerSide.GetOppositeSide();
                var defeatedPartyIds = new HashSet<string>(
                    result.Entries
                        .Where(entry =>
                            entry != null &&
                            TryResolveBattleSideEnumLoose(entry.SideId) == defeatedSide &&
                            !string.IsNullOrWhiteSpace(entry.PartyId))
                        .Select(entry => entry.PartyId),
                    StringComparer.OrdinalIgnoreCase);
                if (defeatedPartyIds.Count == 0)
                    return;

                Dictionary<string, EncounterPartyWritebackState> encounterParties = ResolveEncounterPartyWritebackStates();
                Dictionary<string, BattleResultCharacterAggregate> aggregates = BuildBattleResultCharacterAggregates(result);
                var summary = new BattleResultWritebackSummary
                {
                    Aggregates = aggregates.Count,
                    EncounterParties = encounterParties.Count
                };

                foreach (BattleResultCharacterAggregate aggregate in aggregates.Values
                             .Where(item =>
                                 item != null &&
                                 defeatedPartyIds.Contains(item.PartyId ?? string.Empty))
                             .OrderBy(item => item.PartyId, StringComparer.OrdinalIgnoreCase)
                             .ThenBy(item => item.HeroId, StringComparer.OrdinalIgnoreCase)
                             .ThenBy(item => item.OriginalCharacterId, StringComparer.OrdinalIgnoreCase)
                             .ThenBy(item => item.CharacterId, StringComparer.OrdinalIgnoreCase))
                {
                    if (!encounterParties.TryGetValue(
                            aggregate.PartyId ?? string.Empty,
                            out EncounterPartyWritebackState partyState) ||
                        partyState?.MemberRoster == null)
                    {
                        summary.UnresolvedPartyAggregates++;
                        AddWritebackSample(
                            summary.UnresolvedSamples,
                            "MissingLandBattleDefeatedParty:" +
                            (aggregate.PartyId ?? "null") + "/" +
                            (aggregate.TroopName ?? aggregate.IdentityKey ?? "entry"));
                        continue;
                    }

                    // The main-party preview immediately above already applies this same absolute roster state.
                    if (partyState.IsMainParty)
                        continue;

                    // Healthy heroes do not affect the casualty preview; avoid applying their partial HP early.
                    if (aggregate.IsHero && !aggregate.HeroShouldBeKilled && !aggregate.HeroShouldBeWounded)
                        continue;

                    summary.ResolvedPartyAggregates++;
                    TryApplyAggregateToPartyRoster(partyState, aggregate, summary);
                }

                _cachedHostAftermathFinalLandBattleDefeatedSidePreviewResultKey = resultKey;
                ModLogger.Info(
                    "BattleDetector: injected final land-battle defeated-side battle_result preview before mission exit. " +
                    "BattleId=" + (result.BattleId ?? "null") +
                    " ResultKey=" + resultKey +
                    " WinnerSide=" + winnerSide +
                    " DefeatedSide=" + defeatedSide +
                    " DefeatedParties=" + defeatedPartyIds.Count +
                    " TroopsAdjusted=" + summary.RegularTroopsAdjusted +
                    " HeroDeaths=" + summary.HeroDeathsApplied +
                    " HeroWounds=" + summary.HeroWoundsApplied +
                    " Unresolved=" + summary.UnresolvedPartyAggregates +
                    " AdjustedSamples=[" + string.Join("; ", summary.AdjustedSamples) + "]" +
                    " UnresolvedSamples=[" + string.Join("; ", summary.UnresolvedSamples) + "].");
            }
            catch (Exception ex)
            {
                ModLogger.Info(
                    "BattleDetector: failed to inject final land-battle defeated-side battle_result preview before mission exit: " +
                    ex.Message);
            }
        }

        private void TryMaintainMainPartyBattleResultPreviewAfterMissionExit()
        {
            if (string.IsNullOrWhiteSpace(_cachedHostAftermathMainPartyPreviewResultKey) ||
                _cachedHostAftermathMainPartyPreviewHeroHitPointsByHeroId.Count == 0)
            {
                return;
            }

            try
            {
                List<string> reappliedSamples = null;
                foreach (KeyValuePair<string, int> pair in _cachedHostAftermathMainPartyPreviewHeroHitPointsByHeroId)
                {
                    Hero hero = TryResolveCharacterObjectFromIds(pair.Key)?.HeroObject;
                    if (hero == null || !hero.IsAlive || hero.IsWounded)
                        continue;

                    int battleEndHealing = 0;
                    if (string.Equals(
                            _cachedFinalLandBattleEndHealingResultKey,
                            _cachedHostAftermathMainPartyPreviewResultKey,
                            StringComparison.Ordinal))
                    {
                        _cachedFinalLandBattleEndHealingByHeroId.TryGetValue(pair.Key, out battleEndHealing);
                    }

                    int desiredHitPoints = Math.Min(
                        hero.MaxHitPoints,
                        Math.Max(1, pair.Value + Math.Max(0, battleEndHealing)));
                    if (hero.HitPoints == desiredHitPoints)
                        continue;

                    int previousHitPoints = hero.HitPoints;
                    hero.HitPoints = desiredHitPoints;
                    if (reappliedSamples == null)
                        reappliedSamples = new List<string>();

                    reappliedSamples.Add(
                        (hero.StringId ?? pair.Key) +
                        " " + previousHitPoints.ToString(CultureInfo.InvariantCulture) +
                        "->" + desiredHitPoints.ToString(CultureInfo.InvariantCulture));
                }

                if (reappliedSamples == null || reappliedSamples.Count == 0)
                    return;

                ModLogger.Info(
                    "BattleDetector: re-applied cached main-party hero HP preview after mission exit. " +
                    "ResultKey=" + _cachedHostAftermathMainPartyPreviewResultKey +
                    " Samples=[" + string.Join("; ", reappliedSamples) + "].");
            }
            catch (Exception ex)
            {
                ModLogger.Info("BattleDetector: failed to maintain cached main-party hero HP preview after mission exit: " + ex.Message);
            }
        }

        private static bool TryPrepareAuthoritativeEncounterResultBridge(CoopBattleResultBridgeFile.BattleResultSnapshot result)
        {
            if (result == null)
                return false;

            try
            {
                PlayerEncounter encounter = PlayerEncounter.Current;
                if (encounter == null || PlayerEncounter.Battle == null)
                {
                    ModLogger.Info(
                        "BattleDetector: authoritative encounter result bridge skipped because PlayerEncounter/Battle is null. " +
                        "BattleId=" + (result.BattleId ?? "null") +
                        " WinnerSide=" + (result.WinnerSide ?? "none") + ".");
                    return false;
                }

                BattleState winnerBattleState = result.DefenderPushedBack
                    ? BattleState.DefenderPullBack
                    : TryResolveWinnerBattleState(result.WinnerSide);
                if (winnerBattleState == BattleState.None)
                {
                    ModLogger.Info(
                        "BattleDetector: authoritative encounter result bridge skipped because WinnerSide could not be resolved. " +
                        "BattleId=" + (result.BattleId ?? "null") +
                        " WinnerSide=" + (result.WinnerSide ?? "none") + ".");
                    return false;
                }

                bool enemyRetreated = !result.DefenderPushedBack && result.RoutedDefenderCount > 0;
                if (result.OpenSeaFleet != null)
                {
                    if (result.OpenSeaFleet.Outcome?.Matches(result.WinnerSide, result.PlayerSide) != true ||
                        result.PlayerSide != PlayerEncounter.Battle.PlayerSide.ToString())
                        throw new InvalidOperationException("The naval encounter has no validated native retreat outcome.");
                    enemyRetreated = result.OpenSeaFleet.Outcome.EnemyRetreated;
                }
                CampaignBattleResult campaignBattleResult = CampaignBattleResult.GetResult(
                    winnerBattleState,
                    enemyRetreated: enemyRetreated);
                if (campaignBattleResult == null)
                {
                    ModLogger.Info(
                        "BattleDetector: authoritative encounter result bridge skipped because CampaignBattleResult.GetResult returned null. " +
                        "BattleId=" + (result.BattleId ?? "null") +
                        " WinnerSide=" + (result.WinnerSide ?? "none") + ".");
                    return false;
                }

                PlayerEncounter.CampaignBattleResult = campaignBattleResult;
                BattleSideEnum winnerSide = TryResolveWinnerSideEnum(result.WinnerSide);
                bool terminalSiegeWinnerOverridden = false;
                if (winnerSide != BattleSideEnum.None &&
                    FinalSiegeDefenderEliminationContract.IsTerminalDefenderElimination(
                        result.BattleStage,
                        result.WinnerSide,
                        result.DefenderPushedBack,
                        result.IsFinalStage,
                        result.CompletionReason))
                {
                    PlayerEncounter.Battle.SetOverrideWinner(winnerSide);
                    terminalSiegeWinnerOverridden = true;
                }
                bool finalLordsHallWinnerOverridden = false;
                if (ShouldUseNativeFinalLordsHallAftermath(result))
                {
                    if (winnerSide != BattleSideEnum.None)
                    {
                        PlayerEncounter.Battle.SetOverrideWinner(winnerSide);
                        finalLordsHallWinnerOverridden = true;
                    }
                }
                bool landBattleWinnerOverridden = false;
                if (ShouldCommitFinalLandBattleWinner(result) && winnerSide != BattleSideEnum.None)
                {
                    // Exact land battles use the field-battle mission shell, so Bannerlord does not
                    // necessarily commit the terminal battle state before PlayerEncounter.DoWait.
                    // Commit it here; otherwise the native continuation check can reopen the same
                    // encounter from rosters that have not received the authoritative result yet.
                    PlayerEncounter.Battle.SetOverrideWinner(winnerSide);
                    landBattleWinnerOverridden = true;
                }
                string settlementId = BattleSnapshotRuntimeState.GetCurrent()?
                    .ScenarioContext?
                    .SiegeContext?
                    .SettlementId;
                ExactSiegeStageOutcomeRuntimeState.Arm(result, settlementId);
                bool continueReset = TrySetMemberValue(encounter, "_doesBattleContinue", false);

                ModLogger.Info(
                    "BattleDetector: prepared authoritative encounter result bridge. " +
                    "BattleId=" + (result.BattleId ?? "null") +
                    " WinnerSide=" + (result.WinnerSide ?? "none") +
                    " PlayerSide=" + PlayerEncounter.Current.PlayerSide +
                    " CampaignResult[Victory=" + campaignBattleResult.PlayerVictory +
                    " Defeat=" + campaignBattleResult.PlayerDefeat +
                    " EnemyPulledBack=" + campaignBattleResult.EnemyPulledBack +
                    " EnemyRetreated=" + campaignBattleResult.EnemyRetreated + "] " +
                    "TerminalSiegeWinnerOverridden=" + terminalSiegeWinnerOverridden + " " +
                    "FinalLordsHallWinnerOverridden=" + finalLordsHallWinnerOverridden + " " +
                    "LandBattleWinnerOverridden=" + landBattleWinnerOverridden + " " +
                    "ContinueReset=" + continueReset + ".");
                return true;
            }
            catch (Exception ex)
            {
                ModLogger.Info("BattleDetector: failed to prepare authoritative encounter result bridge: " + ex.Message);
                return false;
            }
        }

        private static BattleState TryResolveWinnerBattleState(string winnerSide)
        {
            if (string.IsNullOrWhiteSpace(winnerSide))
                return BattleState.None;

            if (string.Equals(winnerSide, nameof(BattleSideEnum.Attacker), StringComparison.OrdinalIgnoreCase))
                return BattleState.AttackerVictory;

            if (string.Equals(winnerSide, nameof(BattleSideEnum.Defender), StringComparison.OrdinalIgnoreCase))
                return BattleState.DefenderVictory;

            return BattleState.None;
        }

        private static BattleSideEnum TryResolveWinnerSideEnum(string winnerSide)
        {
            if (string.IsNullOrWhiteSpace(winnerSide))
                return BattleSideEnum.None;

            if (string.Equals(winnerSide, nameof(BattleSideEnum.Attacker), StringComparison.OrdinalIgnoreCase))
                return BattleSideEnum.Attacker;

            if (string.Equals(winnerSide, nameof(BattleSideEnum.Defender), StringComparison.OrdinalIgnoreCase))
                return BattleSideEnum.Defender;

            return BattleSideEnum.None;
        }

        private static BattleSideEnum TryResolveBattleSideEnumLoose(string sideText)
        {
            if (string.IsNullOrWhiteSpace(sideText))
                return BattleSideEnum.None;

            if (string.Equals(sideText, "attacker", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(sideText, nameof(BattleSideEnum.Attacker), StringComparison.OrdinalIgnoreCase))
            {
                return BattleSideEnum.Attacker;
            }

            if (string.Equals(sideText, "defender", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(sideText, nameof(BattleSideEnum.Defender), StringComparison.OrdinalIgnoreCase))
            {
                return BattleSideEnum.Defender;
            }

            return BattleSideEnum.None;
        }

        private static bool TryRequestLocalMissionExit(Mission mission, string source)
        {
            if (mission == null)
                return false;

            foreach (string methodName in new[] { "EndMission", "OnEndMissionRequest", "OnEndMissionInternal" })
            {
                try
                {
                    MethodInfo method = mission.GetType().GetMethod(
                        methodName,
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                        null,
                        Type.EmptyTypes,
                        null);
                    if (method == null)
                        continue;

                    method.Invoke(mission, null);
                    ModLogger.Info(
                        "BattleDetector: requested local mission exit via reflection. " +
                        "Method=" + methodName +
                        " Source=" + (source ?? "unknown") + ".");
                    return true;
                }
                catch (Exception ex)
                {
                    ModLogger.Info(
                        "BattleDetector: local mission exit method failed. " +
                        "Method=" + methodName +
                        " Source=" + (source ?? "unknown") +
                        " Error=" + ex.Message);
                }
            }

            return false;
        }

        private static bool IsHostedLocalCampaignBattleClient()
        {
            if (!GameNetwork.IsClient ||
                TaleWorlds.CampaignSystem.Campaign.Current == null ||
                Mission.Current == null)
            {
                return false;
            }

            MapEvent battle =
                PlayerEncounter.Battle ??
                PlayerEncounter.EncounteredBattle ??
                MobileParty.MainParty?.MapEvent;
            if (battle == null)
                return false;

            if (!HostSelfJoinRedirectState.TryResolvePersistedHostedPeerUserName(out string hostedLocalUserName) ||
                string.IsNullOrWhiteSpace(hostedLocalUserName))
            {
                return false;
            }

            NetworkCommunicator myPeer = GameNetwork.MyPeer;
            return myPeer != null &&
                   !myPeer.IsServerPeer &&
                   myPeer.IsConnectionActive &&
                   string.Equals(
                       myPeer.UserName,
                       hostedLocalUserName,
                       StringComparison.OrdinalIgnoreCase);
        }

        private CoopBattleResultCampaignEvaluation EvaluateBattleResultForActiveCampaign(
            CoopBattleResultBridgeFile.BattleResultSnapshot result,
            bool requireModernBattleInstanceMatch,
            bool allowReservedLegacyContinuation)
        {
            if (result?.OpenSeaFleet != null && !ReferenceEquals(result, _hostRestoredResult))
                return new CoopBattleResultCampaignEvaluation
                {
                    Decision = CoopBattleResultCampaignDecision.RejectBattleInstanceMismatch
                };

            bool hasActiveCampaign =
                BattleResultWritebackJournalBehavior.TryGetActiveCampaignId(
                    out string activeCampaignId);
            BattleSnapshotMessage currentSnapshot =
                BattleSnapshotRuntimeState.GetCurrent() ??
                BattleSnapshotRuntimeState.GetState()?.Snapshot;
            bool hasStrongActiveBattleIdentity =
                (Mission.Current != null || _hostRestoredResult != null &&
                    ReferenceEquals(currentSnapshot, _hostRestoredSnapshot)) &&
                !string.IsNullOrWhiteSpace(_activeBattleInstanceId) &&
                !string.IsNullOrWhiteSpace(currentSnapshot?.BattleInstanceId) &&
                string.Equals(
                    _activeBattleInstanceId,
                    currentSnapshot.BattleInstanceId,
                    StringComparison.Ordinal);
            string activeBattleInstanceId = _activeBattleInstanceId;

            if (!hasStrongActiveBattleIdentity &&
                allowReservedLegacyContinuation &&
                _battleResultApplicationLeaseIsLegacy &&
                _battleResultApplicationGate.IsOwned(_battleResultApplicationLease) &&
                TryBuildLegacyResultKey(result, out string reservedLegacyKey) &&
                string.Equals(
                    reservedLegacyKey,
                    _battleResultApplicationLease?.JournalKey,
                    StringComparison.Ordinal))
            {
                hasStrongActiveBattleIdentity = true;
                activeBattleInstanceId = result?.BattleInstanceId;
            }

            return CoopBattleResultCampaignGuardContract.Evaluate(
                result?.CampaignBindingVersion ?? 0,
                hasActiveCampaign,
                activeCampaignId,
                result?.CampaignId,
                result?.ResultId,
                result?.BattleInstanceId,
                hasStrongActiveBattleIdentity,
                activeBattleInstanceId,
                requireModernBattleInstanceMatch,
                BattleResultWritebackJournalBehavior.IsConsumed,
                BattleResultWritebackJournalBehavior.IsAbandonedHostBattle);
        }

        private bool TryEnsureBattleResultApplicationLease(
            CoopBattleResultCampaignEvaluation evaluation)
        {
            if (evaluation == null || !evaluation.IsAllowed ||
                !BattleResultWritebackJournalBehavior.TryGetActiveCampaignId(
                    out string activeCampaignId))
            {
                return false;
            }

            if (_battleResultApplicationGate.IsOwned(_battleResultApplicationLease) &&
                string.Equals(
                    _battleResultApplicationLease.CampaignId,
                    activeCampaignId,
                    StringComparison.Ordinal) &&
                string.Equals(
                    _battleResultApplicationLease.JournalKey,
                    evaluation.JournalKey,
                    StringComparison.Ordinal))
            {
                return true;
            }

            if (_battleResultApplicationLease != null)
                _battleResultApplicationGate.Fail(_battleResultApplicationLease);

            _battleResultApplicationLease = null;
            _battleResultApplicationLeaseIsLegacy = false;
            if (!_battleResultApplicationGate.TryBegin(
                    activeCampaignId,
                    evaluation.JournalKey,
                    out CoopBattleResultApplicationLease lease))
            {
                return false;
            }

            _battleResultApplicationLease = lease;
            _battleResultApplicationLeaseIsLegacy = evaluation.IsLegacy;
            return true;
        }

        private void CompleteBattleResultApplicationLease()
        {
            string completedKey = _battleResultApplicationLease?.JournalKey;
            _battleResultApplicationGate.Complete(_battleResultApplicationLease);
            _battleResultApplicationLease = null;
            _battleResultApplicationLeaseIsLegacy = false;
            if (string.Equals(
                    _preExitBattleResultWritebackAppliedKey,
                    completedKey,
                    StringComparison.Ordinal))
            {
                _preExitBattleResultWritebackAppliedKey = null;
                _preExitBattleResultWritebackSummary = null;
                _navalProgressionStartedKey = null;
            }
        }

        private void FailBattleResultApplicationLease()
        {
            _battleResultApplicationGate.Fail(_battleResultApplicationLease);
            _battleResultApplicationLease = null;
            _battleResultApplicationLeaseIsLegacy = false;
        }

        private static bool IsModernBattleResultCampaignBindingCompatible(
            CoopBattleResultBridgeFile.BattleResultSnapshot result)
        {
            bool hasActiveCampaign =
                BattleResultWritebackJournalBehavior.TryGetActiveCampaignId(
                    out string activeCampaignId);
            CoopBattleResultCampaignEvaluation evaluation =
                CoopBattleResultCampaignGuardContract.Evaluate(
                    result?.CampaignBindingVersion ?? 0,
                    hasActiveCampaign,
                    activeCampaignId,
                    result?.CampaignId,
                    result?.ResultId,
                    result?.BattleInstanceId,
                    hasStrongActiveBattleIdentity: false,
                    activeBattleInstanceId: null,
                    requireModernBattleInstanceMatch: false,
                    isAlreadyApplied: null);
            return evaluation.Decision ==
                   CoopBattleResultCampaignDecision.AllowModern;
        }

        private static bool TryBuildLegacyResultKey(
            CoopBattleResultBridgeFile.BattleResultSnapshot result,
            out string resultKey)
        {
            resultKey = null;
            if (result == null)
                return false;

            if (!string.IsNullOrWhiteSpace(result.ResultId))
            {
                if (!CoopBattleResultCampaignGuardContract.IsValidResultId(result.ResultId))
                    return false;

                resultKey = result.ResultId;
                return true;
            }

            return CoopBattleResultCampaignGuardContract.TryBuildLegacyDeduplicationKey(
                result.BattleInstanceId,
                out resultKey);
        }

        private static bool ShouldDeferFinalBattleAftermath(CoopBattleResultBridgeFile.BattleResultSnapshot result)
        {
            return result?.DefenderPushedBack == true && !result.IsFinalStage;
        }

        private static bool ShouldUseNativeFinalLordsHallAftermath(
            CoopBattleResultBridgeFile.BattleResultSnapshot result)
        {
            return result?.IsFinalStage == true &&
                   !result.DefenderPushedBack &&
                   LordsHallResultBridge.IsLordsHallResult(result) &&
                   TryResolveWinnerSideEnum(result.WinnerSide) != BattleSideEnum.None;
        }

        private static bool ShouldUseNativeFinalLandBattleAftermath(
            CoopBattleResultBridgeFile.BattleResultSnapshot result)
        {
            return ShouldCommitFinalLandBattleWinner(result) &&
                   TryResolveWinnerSideEnum(result?.WinnerSide) != BattleSideEnum.None;
        }

        private static bool ShouldUseNativeSiegeAmbushAftermath(
            CoopBattleResultBridgeFile.BattleResultSnapshot result)
        {
            if (!SiegeAmbushScenarioContract.IsSiegeAmbushResult(result))
                return false;

            MapEvent battle =
                PlayerEncounter.Battle ??
                PlayerEncounter.EncounteredBattle;
            Settlement settlement =
                PlayerEncounter.EncounterSettlement ??
                battle?.MapEventSettlement ??
                MobileParty.MainParty?.CurrentSettlement;
            return SiegeAmbushCampaignBattleAdapter.IsCampaignStage(
                battle,
                settlement);
        }

        private void TryApplySiegeAmbushWritebackBeforeMissionExit(
            CoopBattleResultBridgeFile.BattleResultSnapshot result,
            string resultKey)
        {
            if (result == null || string.IsNullOrWhiteSpace(resultKey))
                return;

            if (BattleResultWritebackJournalBehavior.IsConsumed(resultKey))
                return;

            if (string.Equals(
                    _preExitBattleResultWritebackAppliedKey,
                    resultKey,
                    StringComparison.Ordinal))
            {
                return;
            }

            BattleResultWritebackSummary summary =
                ApplyBattleResultWriteback(result);
            _preExitBattleResultWritebackAppliedKey = resultKey;
            _preExitBattleResultWritebackSummary = summary;
            ModLogger.Info(
                "BattleDetector: applied siege-ambush casualty and combat progression writeback before native mission exit. " +
                "BattleId=" + (result.BattleId ?? "null") +
                " Aggregates=" + summary.Aggregates +
                " Resolved=" + summary.ResolvedPartyAggregates +
                " TroopsAdjusted=" + summary.RegularTroopsAdjusted +
                " HeroDeaths=" + summary.HeroDeathsApplied +
                " HeroWounds=" + summary.HeroWoundsApplied +
                " HeroHpAdjusted=" + summary.HeroHitPointsAdjusted +
                " TroopXp=" + summary.TroopXpApplied +
                " HeroSkillXp=" +
                summary.HeroSkillXpApplied.ToString(
                    "0.#",
                    CultureInfo.InvariantCulture) +
                " HeroRawXp=" +
                summary.HeroRawXpApplied.ToString(
                    "0.#",
                    CultureInfo.InvariantCulture) +
                " HeroSkillXpBreakdown=[" + FormatHeroSkillXpBreakdown(summary) + "].");
        }

        private static bool ShouldArmFinalSiegeHeroCapture(
            CoopBattleResultBridgeFile.BattleResultSnapshot result)
        {
            MapEvent battle = PlayerEncounter.Battle;
            if (battle?.IsSiegeAssault != true ||
                result?.IsFinalStage != true ||
                result.DefenderPushedBack ||
                TryResolveWinnerSideEnum(result.WinnerSide) == BattleSideEnum.None)
            {
                return false;
            }

            return string.Equals(
                       result.BattleStage,
                       "SiegeAssault",
                       StringComparison.OrdinalIgnoreCase) ||
                   LordsHallResultBridge.IsLordsHallResult(result);
        }

        private static List<Hero> BuildFinalDefeatedUnconsciousHeroCandidates(
            CoopBattleResultBridgeFile.BattleResultSnapshot result,
            bool includePendingLordsHallStage)
        {
            var candidates = new HashSet<Hero>();
            var currentStageHeroes = new HashSet<Hero>();
            BattleSideEnum winnerSide = TryResolveWinnerSideEnum(result?.WinnerSide);
            if (winnerSide == BattleSideEnum.None)
                return candidates.ToList();

            BattleSideEnum defeatedSide = winnerSide.GetOppositeSide();
            foreach (BattleResultCharacterAggregate aggregate in
                     BuildBattleResultCharacterAggregates(result).Values)
            {
                if (aggregate == null ||
                    !aggregate.IsHero ||
                    TryResolveBattleSideEnumLoose(aggregate.SideId) != defeatedSide)
                {
                    continue;
                }

                Hero hero = TryResolveCharacterObjectFromIds(
                    aggregate.HeroId,
                    aggregate.OriginalCharacterId,
                    aggregate.CharacterId)?.HeroObject;
                if (hero == null)
                    continue;

                currentStageHeroes.Add(hero);
                if (aggregate.HeroShouldBeWounded)
                    candidates.Add(hero);
            }

            if (!includePendingLordsHallStage)
                return candidates.ToList();

            foreach (CoopBattleResultBridgeFile.BattleResultEntrySnapshot entry in
                     _pendingLordsHallPrisonerEntries.Where(item => item != null))
            {
                if (!entry.IsHero ||
                    entry.UnconsciousCount <= 0 ||
                    TryResolveBattleSideEnumLoose(entry.SideId) != defeatedSide)
                {
                    continue;
                }

                Hero hero = TryResolveCharacterObjectFromIds(
                    entry.HeroId,
                    entry.OriginalCharacterId,
                    entry.CharacterId)?.HeroObject;
                if (hero == null || currentStageHeroes.Contains(hero))
                    continue;

                candidates.Add(hero);
            }

            return candidates.ToList();
        }

        private static bool ShouldCommitFinalLandBattleWinner(
            CoopBattleResultBridgeFile.BattleResultSnapshot result)
        {
            return ExactLandBattleCampaignBattleAdapter.IsFinalEncounterResult(
                PlayerEncounter.Battle,
                result);
        }

        private static void CapturePendingLordsHallStageState(
            CoopBattleResultBridgeFile.BattleResultSnapshot result)
        {
            MapEvent battle = TryGetCurrentMapEventSafe();
            Settlement settlement =
                PlayerEncounter.EncounterSettlement ??
                battle?.MapEventSettlement ??
                MobileParty.MainParty?.CurrentSettlement;
            _pendingLordsHallSettlementId =
                settlement?.StringId ??
                BattleSnapshotRuntimeState.GetCurrent()?.ScenarioContext?.SiegeContext?.SettlementId ??
                string.Empty;

            _pendingLordsHallCaptainEntryIds.Clear();
            _pendingLordsHallCaptainEntryIds.AddRange(
                (result?.FrozenCaptainEntryIds ?? new List<string>())
                .Where(entryId => !string.IsNullOrWhiteSpace(entryId))
                .Distinct(StringComparer.Ordinal));

            _pendingLordsHallCaptainCombatGroups.Clear();
            _pendingLordsHallCaptainCombatGroups.AddRange(
                CloneFrozenCaptainCombatGroups(result?.FrozenCaptainCombatGroups));

            _pendingLordsHallPrisonerEntries.Clear();
            foreach (CoopBattleResultBridgeFile.BattleResultEntrySnapshot entry in
                result?.Entries?.Where(item => item != null && item.UnconsciousCount > 0) ??
                Enumerable.Empty<CoopBattleResultBridgeFile.BattleResultEntrySnapshot>())
            {
                _pendingLordsHallPrisonerEntries.Add(new CoopBattleResultBridgeFile.BattleResultEntrySnapshot
                {
                    EntryId = entry.EntryId,
                    SideId = entry.SideId,
                    PartyId = entry.PartyId,
                    CharacterId = entry.CharacterId,
                    OriginalCharacterId = entry.OriginalCharacterId,
                    SpawnTemplateId = entry.SpawnTemplateId,
                    TroopName = entry.TroopName,
                    HeroId = entry.HeroId,
                    IsHero = entry.IsHero,
                    UnconsciousCount = entry.UnconsciousCount
                });
            }

            _pendingLordsHallCasualtyEntries.Clear();
            foreach (CoopBattleResultBridgeFile.BattleResultEntrySnapshot entry in
                result?.Entries?.Where(item =>
                    item != null &&
                    (item.KilledCount > 0 || item.UnconsciousCount > 0)) ??
                Enumerable.Empty<CoopBattleResultBridgeFile.BattleResultEntrySnapshot>())
            {
                _pendingLordsHallCasualtyEntries.Add(new CoopBattleResultBridgeFile.BattleResultEntrySnapshot
                {
                    EntryId = entry.EntryId,
                    SideId = entry.SideId,
                    PartyId = entry.PartyId,
                    CharacterId = entry.CharacterId,
                    OriginalCharacterId = entry.OriginalCharacterId,
                    SpawnTemplateId = entry.SpawnTemplateId,
                    TroopName = entry.TroopName,
                    HeroId = entry.HeroId,
                    IsHero = entry.IsHero,
                    KilledCount = entry.KilledCount,
                    UnconsciousCount = entry.UnconsciousCount
                });
            }
        }

        private void TryCacheFinalLandBattleEndHealing(
            CoopBattleResultBridgeFile.BattleResultSnapshot result,
            string resultKey)
        {
            _cachedFinalLandBattleEndHealingResultKey = null;
            _cachedFinalLandBattleEndHealingByHeroId.Clear();
            if (!ShouldCommitFinalLandBattleWinner(result) ||
                string.IsNullOrWhiteSpace(resultKey) ||
                _cachedHostAftermathMainPartyPreviewHeroHitPointsByHeroId.Count == 0)
            {
                return;
            }

            try
            {
                PartyBase mainParty = MobileParty.MainParty?.Party;
                if (mainParty == null || TaleWorlds.CampaignSystem.Campaign.Current?.Models?.PartyHealingModel == null)
                    return;

                foreach (KeyValuePair<string, int> pair in _cachedHostAftermathMainPartyPreviewHeroHitPointsByHeroId)
                {
                    Hero hero = TryResolveCharacterObjectFromIds(pair.Key)?.HeroObject;
                    if (hero == null || !hero.IsAlive)
                        continue;

                    int healing = TaleWorlds.CampaignSystem.Campaign.Current.Models.PartyHealingModel
                        .GetBattleEndHealingAmount(mainParty, hero)
                        .RoundedResultNumber;
                    if (healing > 0)
                        _cachedFinalLandBattleEndHealingByHeroId[pair.Key] = healing;
                }

                _cachedFinalLandBattleEndHealingResultKey = resultKey;
            }
            catch (Exception ex)
            {
                _cachedFinalLandBattleEndHealingResultKey = null;
                _cachedFinalLandBattleEndHealingByHeroId.Clear();
                ModLogger.Info("BattleDetector: failed to cache final land-battle end healing: " + ex.Message);
            }
        }

        private static void ClearPendingLordsHallStageState()
        {
            _pendingLordsHallCaptainEntryIds.Clear();
            _pendingLordsHallCaptainCombatGroups.Clear();
            _pendingLordsHallPrisonerEntries.Clear();
            _pendingLordsHallCasualtyEntries.Clear();
            _pendingLordsHallSettlementId = string.Empty;
        }

        private static void TryResetPendingLordsHallStageStateIfOrphaned()
        {
            if (string.IsNullOrWhiteSpace(_pendingLordsHallSettlementId) &&
                _pendingLordsHallCaptainEntryIds.Count == 0 &&
                _pendingLordsHallCaptainCombatGroups.Count == 0 &&
                _pendingLordsHallPrisonerEntries.Count == 0 &&
                _pendingLordsHallCasualtyEntries.Count == 0)
            {
                return;
            }

            MapEvent battle = TryGetCurrentMapEventSafe();
            Settlement settlement =
                PlayerEncounter.EncounterSettlement ??
                battle?.MapEventSettlement ??
                MobileParty.MainParty?.CurrentSettlement;
            if (LordsHallResultBridge.ShouldPreservePendingStage(
                    settlement,
                    battle,
                    _pendingLordsHallSettlementId))
            {
                return;
            }

            ModLogger.Info(
                "BattleDetector: cleared orphaned lords-hall continuation state. " +
                "PendingSettlement=" + (_pendingLordsHallSettlementId ?? "null") +
                " CurrentSettlement=" + (settlement?.StringId ?? "null") +
                " BattleType=" + (battle?.EventType.ToString() ?? "none") + ".");
            ClearPendingLordsHallStageState();
        }

        private static List<FrozenCaptainCombatGroupSnapshotMessage> CloneFrozenCaptainCombatGroups(
            IEnumerable<FrozenCaptainCombatGroupSnapshotMessage> groups)
        {
            return (groups ?? Enumerable.Empty<FrozenCaptainCombatGroupSnapshotMessage>())
                .Where(group => group != null && !string.IsNullOrWhiteSpace(group.CombatGroupId))
                .Select(group => new FrozenCaptainCombatGroupSnapshotMessage
                {
                    CombatGroupId = group.CombatGroupId,
                    Effects = (group.Effects ?? new List<CaptainPerkEffectSnapshotMessage>())
                        .Where(effect => effect != null && !string.IsNullOrWhiteSpace(effect.PerkId))
                        .Select(effect => new CaptainPerkEffectSnapshotMessage
                        {
                            PerkId = effect.PerkId,
                            Bonus = effect.Bonus,
                            IncrementType = effect.IncrementType
                        })
                        .ToList()
                })
                .ToList();
        }

        private static string SafeMissionSceneName(Mission mission)
        {
            if (mission == null)
                return string.Empty;

            try
            {
                return mission.SceneName ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        private void ResetMissionExitState()
        {
            _missionEnteredUtc = DateTime.MinValue;
            _lastMissionExitRequestedBattleResultKey = null;
            _lastMissionExitFailedBattleResultKey = null;
            _cachedHostAftermathRewardResultKey = null;
            _cachedHostAftermathRewardProjection = null;
            _cachedHostAftermathRewardAuditResultKey = null;
            _cachedHostAftermathRewardAuditSnapshot = null;
            _cachedHostAftermathLootResultKey = null;
            _cachedHostAftermathLootSummary = null;
            _cachedHostAftermathMainPartyPreviewResultKey = null;
            _cachedHostAftermathFinalSiegeDefenderPreviewResultKey = null;
            _cachedHostAftermathFinalLandBattleDefeatedSidePreviewResultKey = null;
            _cachedHostAftermathMainPartyPreviewHeroHpApplied = false;
            _cachedHostAftermathMainPartyPreviewHeroHitPointsByHeroId.Clear();
            _cachedFinalLandBattleEndHealingResultKey = null;
            _cachedFinalLandBattleEndHealingByHeroId.Clear();
            _nextMissionBattleResultPollUtc = DateTime.MinValue;
        }

        private bool TrySendBattleStart() // Формуємо повідомлення та надсилаємо клієнтам (best-effort)
        { // Починаємо блок методу
            if (_hasSentBattleStartForThisMission) // Перевіряємо guard-прапорець
            { // Починаємо блок if
                return true; // Виходимо, бо вже відправили для цієї місії
            } // Завершуємо блок if

            try // Захищаємо збір даних від винятків, щоб мод не крашив гру
            { // Починаємо блок try
                BattleStartMessage payload = BuildBattleStartPayload(); // Будуємо DTO з даними про битву/місію
                if (!IsBattleStartPayloadReady(payload, "network-host", out _))
                    return false;

                bool rosterWritten = TryWriteBattleRosterFile(payload); // Variant A: publish before mission admission.
                if (CoopCampaignMissionHost.OwnsCommands && (!rosterWritten || !DedicatedServerCommands.SendStartMission()))
                    return false;
                string wireMessage = BattleStartMessageCodec.BuildBattleStartMessage(payload); // Серіалізуємо DTO в `BATTLE_START:{json}`
                CoopRuntime.Network.BroadcastToClients(wireMessage); // Відправляємо повідомлення всім підключеним клієнтам
                _hasSentBattleStartForThisMission = true;
                UiFeedback.ShowMessageDeferred("Host: BATTLE_START sent to clients."); // Даємо короткий UI-індикатор для дебагу/перевірки
                ModLogger.Info("BATTLE_START broadcasted."); // Логуємо факт відправки в лог гри
                if (!CoopCampaignMissionHost.OwnsCommands)
                    try { DedicatedServerCommands.SendStartMission(); } catch (Exception ex) { ModLogger.Info("DedicatedServerCommands.SendStartMission: " + ex.Message); }
                return true;
            } // Завершуємо блок try
            catch (Exception ex) // Ловимо будь-які винятки (API changes/null, тощо)
            { // Починаємо блок catch
                ModLogger.Error("Failed to send BATTLE_START.", ex); // Логуємо помилку, щоб її можна було діагностувати
                return false;
            } // Завершуємо блок catch
        } // Завершуємо блок методу

        private bool TryStartDedicatedMissionForCampaignHost()
        {
            try
            {
                BattleStartMessage payload = BuildBattleStartPayload();
                if (!IsBattleStartPayloadReady(payload, "campaign-host", out _))
                    return false;

                ModLogger.Info("BattleDetector: not TCP host — sending start_mission to dedicated (campaign host path).");
                bool rosterWritten = TryWriteBattleRosterFile(payload);
                if (CoopCampaignMissionHost.OwnsCommands && !rosterWritten) return false;
                bool sent = DedicatedServerCommands.SendStartMission();
                if (CoopCampaignMissionHost.OwnsCommands && !sent) return false;
                _hasSentBattleStartForThisMission = true;
                ModLogger.Info("BattleDetector: SendStartMission() returned " + sent + ".");
                return true;
            }
            catch (Exception ex)
            {
                ModLogger.Info("DedicatedServerCommands.SendStartMission: " + ex.Message);
                return false;
            }
        }

        private static bool TryWriteBattleRosterFile(BattleStartMessage payload)
        {
            if (payload == null || payload.Troops == null || payload.Troops.Count == 0)
            {
                ModLogger.Info("BattleDetector: skipping battle_roster.json write (payload troops empty).");
                return false;
            }

            try
            {
                var troopIds = new List<string>();
                foreach (TroopStackInfo troop in payload.Troops)
                {
                    if (troop == null || string.IsNullOrWhiteSpace(troop.CharacterId))
                        continue;
                    troopIds.Add(troop.CharacterId);
                }

                bool wrote = BattleRosterFileHelper.WriteRoster(troopIds, payload.Snapshot);
                ModLogger.Info("BattleDetector: battle_roster.json write result = " + wrote + " (troop ids collected = " + troopIds.Count + ", snapshot sides = " + (payload.Snapshot?.Sides?.Count ?? 0) + ").");
                return wrote;
            }
            catch (Exception ex)
            {
                ModLogger.Error("BattleDetector: failed to write battle_roster.json.", ex);
                return false;
            }
        }

        private bool IsBattleStartPayloadReady(BattleStartMessage payload, string source, out string readinessSummary)
        {
            BattleSnapshotMessage snapshot = payload?.Snapshot;
            List<BattleSideSnapshotMessage> sides = snapshot?.Sides?
                .Where(side => side != null)
                .ToList() ?? new List<BattleSideSnapshotMessage>();
            int populatedSideCount = 0;
            bool hasAttacker = false;
            bool hasDefender = false;
            int attackerHealthyCount = 0;
            int defenderHealthyCount = 0;
            int attackerMissionReadyCount = 0;
            int defenderMissionReadyCount = 0;

            foreach (BattleSideSnapshotMessage side in sides)
            {
                int troopCount = side?.Troops?.Count ?? 0;
                if (troopCount <= 0)
                    continue;

                populatedSideCount++;
                int healthyCount = side.Troops
                    .Where(troop => troop != null)
                    .Sum(troop => Math.Max(0, troop.Count - troop.WoundedCount));
                if (string.Equals(side.SideId, "attacker", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(side.SideText, nameof(BattleSideEnum.Attacker), StringComparison.OrdinalIgnoreCase))
                {
                    hasAttacker = true;
                    attackerHealthyCount = healthyCount;
                    attackerMissionReadyCount = side.MissionReadyEntryOrder?
                        .Count(entryId => !string.IsNullOrWhiteSpace(entryId)) ?? 0;
                }
                else if (string.Equals(side.SideId, "defender", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(side.SideText, nameof(BattleSideEnum.Defender), StringComparison.OrdinalIgnoreCase))
                {
                    hasDefender = true;
                    defenderHealthyCount = healthyCount;
                    defenderMissionReadyCount = side.MissionReadyEntryOrder?
                        .Count(entryId => !string.IsNullOrWhiteSpace(entryId)) ?? 0;
                }
            }

            readinessSummary =
                "BattleId=" + (snapshot?.BattleId ?? "null") +
                " SnapshotSides=" + sides.Count +
                " PopulatedSides=" + populatedSideCount +
                " HasAttacker=" + hasAttacker +
                " HasDefender=" + hasDefender +
                " AttackerHealthy=" + attackerHealthyCount +
                " DefenderHealthy=" + defenderHealthyCount +
                " AttackerMissionReady=" + attackerMissionReadyCount +
                " DefenderMissionReady=" + defenderMissionReadyCount +
                " Troops=" + (payload?.Troops?.Count ?? 0);

            bool isCampaignMirrorHeroesSnapshot = CoopTestBattleOptions.IsCampaignMirrorHeroesSnapshot(snapshot);
            bool isCampaignMirrorHeroesCombatSnapshot = CoopTestBattleOptions.IsCampaignMirrorHeroesCombatSnapshot(snapshot);
            bool hasRequiredSides = isCampaignMirrorHeroesCombatSnapshot
                ? sides.Count >= 2 && populatedSideCount >= 2 && hasAttacker && hasDefender
                : isCampaignMirrorHeroesSnapshot
                    ? sides.Count >= 2 && populatedSideCount >= 1 && (payload?.Troops?.Count ?? 0) > 0
                    : sides.Count >= 2 && populatedSideCount >= 2 && hasAttacker && hasDefender;
            bool landBattleHasTwoHealthySides =
                !ExactLandBattleScenarioContract.IsLandBattleScenario(snapshot?.ScenarioContext) ||
                (attackerHealthyCount > 0 && defenderHealthyCount > 0);
            bool nightHideoutHasInitialParticipantOrders =
                !CoopHideoutAmbushContract.IsHideoutAmbushScenario(
                    snapshot?.ScenarioContext?.ScenarioKind) ||
                CoopHideoutAmbushContract.AreNightInitialParticipantOrdersReady(
                    attackerMissionReadyCount,
                    defenderMissionReadyCount);
            bool ready =
                hasRequiredSides &&
                landBattleHasTwoHealthySides &&
                nightHideoutHasInitialParticipantOrders;
            if (!ready && DateTime.UtcNow >= _nextBattleStartWaitLogUtc)
            {
                _nextBattleStartWaitLogUtc = DateTime.UtcNow.AddSeconds(2);
                ModLogger.Info(
                    "BattleDetector: delaying battle start until authoritative snapshot is ready. " +
                    "Source=" + (source ?? "unknown") + " " +
                    readinessSummary + ".");
            }

            return ready;
        }

        private static BattleStartMessage BuildBattleStartPayload() // Будуємо мінімальні дані про старт битви/місії
        { // Починаємо блок методу
            // Mission entry/load can recreate the underlying MBObject instances for skills/attributes.
            // Re-resolve them for each payload build so synthetic snapshots do not keep stale references
            // and collapse all combat-profile values to zero on the second build.
            ResetCombatProfileLookupCaches();

            BattleStartMessage message = new BattleStartMessage(); // Створюємо DTO

            // 1) Scene selection context (campaign battle scene + world map wrapper) // Пояснюємо блок
            CampaignSceneSelectionContext sceneContext = TryBuildCampaignSceneSelectionContextSafe();
            if (_hostCaptureInitializer.HasValue)
                sceneContext.BattleSceneName = _hostCaptureInitializer.Value.SceneName;
            message.MapScene = sceneContext?.BattleSceneName ?? "unknown";
            message.WorldMapScene = sceneContext?.WorldMapSceneName ?? "unknown";
            message.MapPatchSceneIndex = sceneContext?.MapPatchSceneIndex ?? -1;
            message.MapPatchNormalizedX = sceneContext?.MapPatchNormalizedX ?? 0f;
            message.MapPatchNormalizedY = sceneContext?.MapPatchNormalizedY ?? 0f;
            if (_hostCaptureFieldSiege && _hostCaptureInitializer is MissionInitializerRecord fieldSiege)
            {
                message.MapPatchNormalizedX = fieldSiege.PatchCoordinates.x;
                message.MapPatchNormalizedY = fieldSiege.PatchCoordinates.y;
                message.PatchEncounterDirX = fieldSiege.PatchEncounterDir.x;
                message.PatchEncounterDirY = fieldSiege.PatchEncounterDir.y;
                message.HasPatchEncounterDirection = !float.IsNaN(message.PatchEncounterDirX) &&
                    !float.IsNaN(message.PatchEncounterDirY) &&
                    !float.IsInfinity(message.PatchEncounterDirX) &&
                    !float.IsInfinity(message.PatchEncounterDirY) &&
                    fieldSiege.PatchEncounterDir.LengthSquared > 0.000001f;
                message.PatchEncounterDirectionSource = "native-field-siege-initializer";
            }
            else if (CoopHideoutBossPhaseContract.IsSupportedDayHideoutSceneName(message.MapScene))
            {
                message.HasPatchEncounterDirection = false;
                message.PatchEncounterDirX = 0f;
                message.PatchEncounterDirY = 0f;
                message.PatchEncounterDirectionSource = "fixed-day-hideout-scene-no-map-patch";
            }
            else if (SceneRuntimeClassifier.IsVillageBattleScene(message.MapScene))
            {
                message.HasPatchEncounterDirection = false;
                message.PatchEncounterDirX = 0f;
                message.PatchEncounterDirY = 0f;
                message.PatchEncounterDirectionSource = "village-battle-no-map-patch";
            }
            else if (sceneContext?.IsFixedSiegeScene == true)
            {
                message.HasPatchEncounterDirection = false;
                message.PatchEncounterDirX = 0f;
                message.PatchEncounterDirY = 0f;
                message.PatchEncounterDirectionSource = "fixed-siege-scene-no-map-patch";
            }
            else
            {
                message.HasPatchEncounterDirection = TryResolveCampaignPatchEncounterDirectionSafe(
                    out float patchEncounterDirX,
                    out float patchEncounterDirY,
                    out string patchEncounterDirectionSource);
                message.PatchEncounterDirX = patchEncounterDirX;
                message.PatchEncounterDirY = patchEncounterDirY;
                message.PatchEncounterDirectionSource = patchEncounterDirectionSource ?? string.Empty;
            }
            BattleScenarioContextMessage scenarioContext = TryBuildBattleScenarioContextSafe(message.MapScene);
            MultiplayerSceneResolution multiplayerSceneResolution = CampaignToMultiplayerSceneResolver.Resolve(
                message.MapScene,
                scenarioContext);
            message.MultiplayerScene = multiplayerSceneResolution?.RuntimeScene ?? string.Empty;
            message.MultiplayerGameType = multiplayerSceneResolution?.RuntimeGameType ?? string.Empty;
            message.MultiplayerSceneResolverSource = multiplayerSceneResolution?.Source ?? string.Empty;
            bool useCoopTestBattle = CoopTestBattleOptions.Enabled;
            if (useCoopTestBattle)
            {
                scenarioContext = BuildCoopTestBattleScenarioContext(scenarioContext);
                message.MultiplayerScene = CoopTestBattleOptions.RuntimeScene;
                message.MultiplayerGameType = CoopTestBattleOptions.RuntimeGameType;
                message.MultiplayerSceneResolverSource = CoopTestBattleOptions.BuildScenarioSource();
            }

            // 2) Map position (campaign world) // Пояснюємо блок
            float x = 0f; // Дефолтне значення X
            float y = 0f; // Дефолтне значення Y

            try // Пробуємо взяти позицію партії хоста
            { // Починаємо блок try
                var pos = MobileParty.MainParty.GetPosition2D; // Беремо позицію партії гравця на мапі (Vec2)
                x = pos.x; // Записуємо X
                y = pos.y; // Записуємо Y
            } // Завершуємо блок try
            catch (Exception) // Якщо ми не в кампанії або API недоступний — лишаємо 0/0
            { // Починаємо блок catch
            } // Завершуємо блок catch

            message.MapX = x; // Записуємо X у DTO
            message.MapY = y; // Записуємо Y у DTO

            // 3) Player side (best-effort) // Пояснюємо блок
            message.PlayerSide = TryGetPlayerSideTextSafe(); // Пишемо "Attacker/Defender/Unknown" як текст
            float playerTroopsReceivedDamageMultiplier = TryResolvePlayerTroopsReceivedDamageMultiplierSafe();
            message.ScenarioContext = scenarioContext?.Clone();

            // 4) Extended battle snapshot (best-effort) // Пояснюємо блок
            message.Snapshot =
                useCoopTestBattle
                    ? BuildCoopTestBattleSnapshot(message.MapScene, message.PlayerSide)
                    : _syntheticRosterMode == SyntheticRosterMode.AllCampaignTroops
                    ? BuildSyntheticAllCampaignTroopsSnapshot(message.MapScene, message.PlayerSide)
                    : _syntheticRosterMode == SyntheticRosterMode.LiveHeroes
                        ? BuildSyntheticLiveHeroesSnapshot(message.MapScene, message.PlayerSide)
                        : BuildBattleSnapshotSafe(message.MapScene, message.PlayerSide);
            if (message.Snapshot != null)
            {
                if (string.IsNullOrWhiteSpace(_activeBattleInstanceId))
                    _activeBattleInstanceId = Guid.NewGuid().ToString("N");

                message.Snapshot.BattleInstanceId = _activeBattleInstanceId;
                if (BattleResultWritebackJournalBehavior.TryGetActiveCampaignId(
                        out string activeCampaignId))
                {
                    message.Snapshot.CampaignBindingVersion =
                        CoopBattleResultCampaignGuardContract.CurrentCampaignBindingVersion;
                    message.Snapshot.CampaignId = activeCampaignId;
                }
                if (string.Equals(
                        message.Snapshot.ScenarioContext?.SiegeContext?.SiegeSubtype,
                        "LordsHall",
                        StringComparison.OrdinalIgnoreCase))
                {
                    if (_hostCaptureHall == null && (_pendingLordsHallCaptainEntryIds.Count == 0 ||
                        _pendingLordsHallCaptainCombatGroups.Count == 0))
                    {
                        CoopBattleResultBridgeFile.BattleResultSnapshot previousStageResult =
                            CoopBattleResultBridgeFile.ReadResult(logRead: false);
                        if (IsModernBattleResultCampaignBindingCompatible(
                                previousStageResult) &&
                            ShouldDeferFinalBattleAftermath(previousStageResult))
                        {
                            CapturePendingLordsHallStageState(previousStageResult);
                        }
                    }

                    message.Snapshot.FrozenCaptainEntryIds =
                        _pendingLordsHallCaptainEntryIds.Distinct(StringComparer.Ordinal).ToList();
                    message.Snapshot.FrozenCaptainCombatGroups =
                        CloneFrozenCaptainCombatGroups(_pendingLordsHallCaptainCombatGroups);
                }
                message.Snapshot.CasualtyRulesVersion = 1;
                message.Snapshot.BattleDeathDifficulty = (int)CampaignOptions.BattleDeath;
                message.Snapshot.ClanMemberDeathChanceMultiplier =
                    TaleWorlds.CampaignSystem.Campaign.Current?.Models?.DifficultyModel?.GetClanMemberDeathChanceMultiplier() ?? 0f;
                message.Snapshot.IsPlayerMapEvent = TryGetCurrentMapEventSafe()?.IsPlayerMapEvent ?? false;
                message.Snapshot.StoryModeTutorialProtectionEnabled =
                    TryGetStoryModeProgress(out _, out bool tutorialCompleted) && !tutorialCompleted;
                message.Snapshot.WorldMapScene = message.WorldMapScene;
                message.Snapshot.MapPatchSceneIndex = message.MapPatchSceneIndex;
                message.Snapshot.MapPatchNormalizedX = message.MapPatchNormalizedX;
                message.Snapshot.MapPatchNormalizedY = message.MapPatchNormalizedY;
                message.Snapshot.HasPatchEncounterDirection = message.HasPatchEncounterDirection;
                message.Snapshot.PatchEncounterDirX = message.PatchEncounterDirX;
                message.Snapshot.PatchEncounterDirY = message.PatchEncounterDirY;
                message.Snapshot.PatchEncounterDirectionSource = message.PatchEncounterDirectionSource;
                message.Snapshot.MultiplayerScene = message.MultiplayerScene;
                message.Snapshot.MultiplayerGameType = message.MultiplayerGameType;
                message.Snapshot.MultiplayerSceneResolverSource = message.MultiplayerSceneResolverSource;
                message.Snapshot.PlayerTroopsReceivedDamageMultiplier = playerTroopsReceivedDamageMultiplier;
                message.Snapshot.ScenarioContext = scenarioContext?.Clone();
                if ((CoopHideoutBossPhaseContract.IsHideoutScenario(scenarioContext?.ScenarioKind) ||
                     CoopHideoutAmbushContract.IsHideoutAmbushScenario(scenarioContext?.ScenarioKind)) &&
                    !TryApplyVanillaHideoutSelectedRoster(message.Snapshot, message.PlayerSide, out string hideoutRosterDiagnostics))
                {
                    ModLogger.Info(
                        "BattleDetector: isolated hideout start blocked because the vanilla selected roster could not be projected. " +
                        "Diagnostics={" + hideoutRosterDiagnostics + "}.");
                    message.Snapshot.Sides.Clear();
                }
                if (CoopHideoutAmbushContract.IsHideoutAmbushScenario(
                        scenarioContext?.ScenarioKind))
                {
                    TryApplyNightHideoutMainHeroStealthEquipment(
                        message.Snapshot,
                        out string stealthEquipmentDiagnostics);
                    ModLogger.Info(
                        "BattleDetector: nighttime hideout main-hero equipment projection completed. " +
                        "Diagnostics={" + stealthEquipmentDiagnostics + "}.");
                }
                PopulateCampaignTimeOfDayContext(message.Snapshot);
            }

            // 5) Legacy fields for transitional clients/runtime // Пояснюємо блок
            message.Troops = BuildLegacyTroopsFromSnapshot(message.Snapshot) ?? BuildPartyTroopStacksSafe(message.Snapshot);
            message.ArmySize = BuildLegacyArmySizeFromSnapshot(message.Snapshot);
            if (message.ArmySize <= 0)
                message.ArmySize = TryGetArmySizeSafe(); // Записуємо сумарну кількість людей (для UI і тестів)

            CampaignBattleSpawnBudgetContext battleSpawnBudget = TryBuildCampaignBattleSpawnBudgetContextSafe(
                message.MapScene,
                multiplayerSceneResolution,
                message.Snapshot,
                message.ArmySize);
            message.BattleSizeBudget = battleSpawnBudget?.BattleSizeBudget ?? 0;
            message.RequestedBattleSize = battleSpawnBudget?.RequestedBattleSize ?? message.BattleSizeBudget;
            message.ResolvedBattleSize = 0;
            message.RemoveCorpsesImmediately = battleSpawnBudget?.RemoveCorpsesImmediately ?? false;
            message.CullRiderlessMounts = battleSpawnBudget?.CullRiderlessMounts ?? false;
            message.ReinforcementWaveCount = battleSpawnBudget?.ReinforcementWaveCount ?? 0;
            message.BattleSizeBudgetSource = battleSpawnBudget?.Source ?? "unknown";
            if (message.Snapshot != null)
            {
                message.Snapshot.BattleSizeBudget = message.BattleSizeBudget;
                message.Snapshot.RequestedBattleSize = message.RequestedBattleSize;
                message.Snapshot.ResolvedBattleSize = message.ResolvedBattleSize;
                message.Snapshot.RemoveCorpsesImmediately = message.RemoveCorpsesImmediately;
                message.Snapshot.CullRiderlessMounts = message.CullRiderlessMounts;
                message.Snapshot.NavalCrewMorale = battleSpawnBudget?.NavalCrewMorale ?? false;
                message.Snapshot.ReinforcementWaveCount = message.ReinforcementWaveCount;
                message.Snapshot.BattleSizeBudgetSource = message.BattleSizeBudgetSource;
            }
            if (ShouldPublishHostBattleDetectorRuntimeSnapshot(message.Snapshot))
            {
                BattleSnapshotRuntimeState.SetCurrent(message.Snapshot, "host-battle-detector");
            }
            else
            {
                ModLogger.Info(
                    "BattleDetector: skipped BattleSnapshotRuntimeState.SetCurrent for non-authoritative fallback snapshot. " +
                    "BattleId=" + (message.Snapshot?.BattleId ?? "null") +
                    " Sides=" + (message.Snapshot?.Sides?.Count ?? 0) + ".");
            }

            ModLogger.Info(
                "BattleDetector: campaign scene context resolved. " +
                "BattleScene=" + (message.MapScene ?? "unknown") +
                " WorldMapScene=" + (message.WorldMapScene ?? "unknown") +
                " MapPatchSceneIndex=" + message.MapPatchSceneIndex +
                " MapPatchNormalized=(" + message.MapPatchNormalizedX.ToString("0.###") + ", " + message.MapPatchNormalizedY.ToString("0.###") + ")" +
                " HasPatchEncounterDirection=" + message.HasPatchEncounterDirection +
                " PatchEncounterDir=(" + message.PatchEncounterDirX.ToString("0.###") + ", " + message.PatchEncounterDirY.ToString("0.###") + ")" +
                " PatchEncounterDirectionSource=" + (message.PatchEncounterDirectionSource ?? "unknown") +
                " Source=" + (sceneContext?.Source ?? "unknown") + ".");
            ModLogger.Info(
                "BattleDetector: multiplayer runtime scene candidate resolved. " +
                "CampaignBattleScene=" + (message.MapScene ?? "unknown") +
                " RuntimeScene=" + (message.MultiplayerScene ?? "unknown") +
                " RuntimeGameType=" + (message.MultiplayerGameType ?? "unknown") +
                " Terrain=" + (multiplayerSceneResolution?.Terrain ?? "Unknown") +
                " ForestDensity=" + (multiplayerSceneResolution?.ForestDensity ?? "Unknown") +
                " IsNaval=" + (multiplayerSceneResolution?.IsNaval ?? false) +
                " Source=" + (message.MultiplayerSceneResolverSource ?? "unknown") + ".");
            ModLogger.Info(
                "BattleDetector: campaign battle spawn budget resolved. " +
                "BattleSizeBudget=" + message.BattleSizeBudget +
                " RequestedBattleSize=" + message.RequestedBattleSize +
                " RemoveCorpsesImmediately=" + message.RemoveCorpsesImmediately +
                " CullRiderlessMounts=" + message.CullRiderlessMounts +
                " ReinforcementWaveCount=" + message.ReinforcementWaveCount +
                " TotalArmySize=" + message.ArmySize +
                " Source=" + (message.BattleSizeBudgetSource ?? "unknown") + ".");

            return message; // Повертаємо сформований DTO
        } // Завершуємо блок методу

        private static float TryResolvePlayerTroopsReceivedDamageMultiplierSafe()
        {
            try
            {
                float multiplier = TaleWorlds.CampaignSystem.Campaign.Current?.Models?.DifficultyModel?.GetPlayerTroopsReceivedDamageMultiplier() ?? 1f;
                return multiplier > 0f ? multiplier : 1f;
            }
            catch (Exception ex)
            {
                ModLogger.Info("BattleDetector: failed to resolve player troops received damage multiplier. " + ex.Message);
                return 1f;
            }
        }

        private static BattleScenarioContextMessage TryBuildBattleScenarioContextSafe(string missionScene)
        {
            try
            {
                MapEvent battle = TryGetCurrentMapEventSafe();
                Settlement encounterSettlement = ResolveEncounterSettlementSafe(battle);
                string siegeSubtype = ResolveSiegeSubtype(battle, encounterSettlement, missionScene);
                bool isReliefBattle = string.Equals(
                    siegeSubtype,
                    ExactReliefScenarioContract.SiegeSubtype,
                    StringComparison.OrdinalIgnoreCase);
                bool isSiegeBattle =
                    !string.IsNullOrWhiteSpace(siegeSubtype) &&
                    !isReliefBattle;

                return new BattleScenarioContextMessage
                {
                    ContentProfileId = CoopCampaignContentRuntime.GetLocalId(),
                    CampaignBattleType = battle?.EventType.ToString() ?? string.Empty,
                    ScenarioKind = ResolveScenarioKind(battle, encounterSettlement, missionScene, isSiegeBattle),
                    IsSiegeBattle = isSiegeBattle,
                    Source = isReliefBattle
                        ? "map-event+settlement:relief-field-battle"
                        : battle != null
                            ? "map-event+settlement"
                            : "scene/settlement-fallback",
                    SiegeContext = !string.IsNullOrWhiteSpace(siegeSubtype)
                        ? BuildSiegeContextSafe(encounterSettlement, siegeSubtype, missionScene)
                        : null
                };
            }
            catch (Exception ex)
            {
                ModLogger.Info(
                    "BattleDetector: failed to build battle scenario context. " +
                    "MissionScene=" + (missionScene ?? "null") +
                    " Error=" + ex.Message);
                return new BattleScenarioContextMessage
                {
                    ContentProfileId = string.Empty,
                    ScenarioKind = "Unknown",
                    IsSiegeBattle = false,
                    Source = "scenario-context-exception"
                };
            }
        }

        private static BattleScenarioContextMessage BuildCoopTestBattleScenarioContext(BattleScenarioContextMessage original)
        {
            return new BattleScenarioContextMessage
            {
                ContentProfileId = original?.ContentProfileId ?? string.Empty,
                CampaignBattleType = original?.CampaignBattleType ?? string.Empty,
                ScenarioKind = CoopTestBattleOptions.GetCurrentBattleType(),
                IsSiegeBattle = false,
                Source = CoopTestBattleOptions.BuildScenarioSource(),
                SiegeContext = null
            };
        }

        private static MapEvent TryGetCurrentMapEventSafe()
        {
            return PlayerEncounter.Battle ?? PlayerEncounter.EncounteredBattle ?? MobileParty.MainParty?.MapEvent;
        }

        private static Settlement ResolveEncounterSettlementSafe(MapEvent battle)
        {
            if (ExactReliefCampaignBattleAdapter.IsCampaignBattle(battle))
            {
                return ExactReliefCampaignBattleAdapter.TryResolveSettlement(
                    battle,
                    out Settlement reliefSettlement,
                    out _,
                    out _)
                    ? reliefSettlement
                    : null;
            }

            return PlayerEncounter.EncounterSettlement ??
                   battle?.MapEventSettlement ??
                   MobileParty.MainParty?.CurrentSettlement;
        }

        private static string ResolveScenarioKind(
            MapEvent battle,
            Settlement encounterSettlement,
            string missionScene,
            bool isSiegeBattle)
        {
            if (isSiegeBattle)
                return "Siege";

            if (battle?.IsHideoutBattle == true || encounterSettlement?.IsHideout == true || LooksLikeUnsupportedHideoutScene(missionScene))
            {
                if (_hostCaptureHideout?.IsNight == true || HideoutAmbushCampaignBattleAdapter.IsCampaignStage(
                        battle,
                        encounterSettlement,
                        Mission.Current))
                {
                    return CoopHideoutAmbushContract.ScenarioKind;
                }

                return CoopHideoutBossPhaseContract.ScenarioKind;
            }

            if (encounterSettlement?.IsVillage == true || SceneRuntimeClassifier.IsVillageBattleScene(missionScene))
                return "VillageBattle";

            if (battle != null)
                return "FieldBattle";

            return "Unknown";
        }

        private static string ResolveSiegeSubtype(
            MapEvent battle,
            Settlement encounterSettlement,
            string missionScene)
        {
            if (battle?.IsBlockade == true)
                return "Blockade";

            if (battle?.IsBlockadeSallyOut == true)
                return "BlockadeSallyOut";

            if (SiegeAmbushCampaignBattleAdapter.IsCampaignBattle(battle))
                return SiegeAmbushScenarioContract.SiegeSubtype;

            if (LordsHallCampaignBattleAdapter.IsCampaignStage(battle, encounterSettlement))
                return LordsHallScenarioContract.SiegeSubtype;

            if (ExactReliefCampaignBattleAdapter.IsCampaignBattle(battle))
                return ExactReliefScenarioContract.SiegeSubtype;

            if (SallyOutCampaignBattleAdapter.IsCampaignBattle(battle))
                return SallyOutScenarioContract.SiegeSubtype;

            if (battle?.IsSiegeAssault == true)
                return "SiegeAssault";

            return null;
        }

        private static BattleSiegeContextMessage BuildSiegeContextSafe(
            Settlement encounterSettlement,
            string siegeSubtype,
            string missionScene)
        {
            string missionShellScene = Mission.Current?.SceneName;
            if (string.IsNullOrWhiteSpace(missionShellScene))
                missionShellScene = missionScene;

            CampaignMissionShellRuntimeState.TryGetMissionShell(
                missionShellScene,
                out string missionShell,
                out _);
            if (!string.IsNullOrEmpty(_hostCaptureMissionShell))
                missionShell = _hostCaptureMissionShell;
            var siegeContext = new BattleSiegeContextMessage
            {
                SiegeSubtype = siegeSubtype ?? string.Empty,
                MissionShell = missionShell ?? string.Empty,
                SettlementId = encounterSettlement?.StringId ?? string.Empty,
                SettlementKind = ResolveSettlementKind(encounterSettlement),
                SettlementCultureId = encounterSettlement?.Culture?.StringId ?? string.Empty,
                SceneLocationId = ResolveSiegeSceneLocationId(siegeSubtype),
                CurrentSiegeState = encounterSettlement?.CurrentSiegeState.ToString() ?? string.Empty,
                WallLevel = encounterSettlement?.Town != null ? encounterSettlement.Town.GetWallLevel() : 0,
                WallHitPointRatios = encounterSettlement?.SettlementWallSectionHitPointsRatioList != null
                    ? encounterSettlement.SettlementWallSectionHitPointsRatioList.ToList()
                    : new List<float>()
            };

            PopulateMissionInitializerContext(siegeContext);
            PopulateSiegeEngineContext(encounterSettlement?.SiegeEvent, siegeContext);
            PopulateSiegeLordsHallFightModelContext(siegeContext);
            return siegeContext;
        }

        private static void PopulateSiegeLordsHallFightModelContext(BattleSiegeContextMessage siegeContext)
        {
            if (siegeContext == null)
                return;

            try
            {
                var model = TaleWorlds.CampaignSystem.Campaign.Current?.Models?.SiegeLordsHallFightModel;
                if (model == null)
                    return;

                siegeContext.DefenderTroopNumberForSuccessfulPullBack =
                    model.DefenderTroopNumberForSuccessfulPullBack;
                siegeContext.LordsHallAreaLostRatio = model.AreaLostRatio;
                siegeContext.LordsHallAttackerDefenderTroopCountRatio =
                    model.AttackerDefenderTroopCountRatio;
                siegeContext.LordsHallDefenderMaxArcherRatio = model.DefenderMaxArcherRatio;
                siegeContext.LordsHallMaxDefenderSideTroopCount = model.MaxDefenderSideTroopCount;
                siegeContext.LordsHallMaxDefenderArcherCount = model.MaxDefenderArcherCount;
                siegeContext.LordsHallMaxAttackerSideTroopCount = model.MaxAttackerSideTroopCount;
            }
            catch (Exception ex)
            {
                ModLogger.Info(
                    "BattleDetector: failed to capture SiegeLordsHallFightModel parameters; defaults retained. " +
                    "Error=" + ex.Message);
            }
        }

        private static string ResolveSettlementKind(Settlement settlement)
        {
            if (settlement == null)
                return string.Empty;

            if (settlement.IsTown)
                return "Town";

            if (settlement.IsCastle)
                return "Castle";

            if (settlement.IsFortification)
                return "Fortification";

            if (settlement.IsVillage)
                return "Village";

            if (settlement.IsHideout)
                return "Hideout";

            return string.Empty;
        }

        private static string ResolveSiegeSceneLocationId(string siegeSubtype)
        {
            if (string.Equals(siegeSubtype, LordsHallScenarioContract.SiegeSubtype, StringComparison.OrdinalIgnoreCase))
                return LordsHallScenarioContract.SceneLocationId;

            if (string.Equals(siegeSubtype, "SiegeAssault", StringComparison.OrdinalIgnoreCase))
            {
                return "center";
            }

            if (string.Equals(
                    siegeSubtype,
                    SiegeAmbushScenarioContract.SiegeSubtype,
                    StringComparison.OrdinalIgnoreCase))
            {
                return SiegeAmbushScenarioContract.SceneLocationId;
            }

            if (string.Equals(
                    siegeSubtype,
                    ExactReliefScenarioContract.SiegeSubtype,
                    StringComparison.OrdinalIgnoreCase))
            {
                return ExactReliefScenarioContract.SceneLocationId;
            }

            return string.Empty;
        }

        private static void PopulateMissionInitializerContext(BattleSiegeContextMessage siegeContext)
        {
            if (siegeContext == null)
                return;

            try
            {
                Mission mission = Mission.Current;
                object boxedRecord =
                    (object)_hostCaptureInitializer ??
                    TryGetPropertyValue(mission, "InitializerRecord") ??
                    TryGetPropertyValue(mission, "<InitializerRecord>k__BackingField");
                if (!(boxedRecord is MissionInitializerRecord record))
                    return;

                siegeContext.HasMissionInitializerRecord = true;
                siegeContext.MissionInitializerSource = "Mission.Current.InitializerRecord";
                siegeContext.MissionInitializerSceneName = !string.IsNullOrWhiteSpace(record.SceneName)
                    ? record.SceneName
                    : mission?.SceneName ?? string.Empty;
                siegeContext.MissionInitializerSceneLevels = record.SceneLevels ?? string.Empty;
                siegeContext.MissionInitializerSceneUpgradeLevel = record.SceneUpgradeLevel;
                siegeContext.MissionInitializerPlayingInCampaignMode = record.PlayingInCampaignMode;
                siegeContext.MissionInitializerSceneHasMapPatch = record.SceneHasMapPatch;
                siegeContext.MissionInitializerDecalAtlasGroup = record.DecalAtlasGroup;
                siegeContext.MissionInitializerTerrainType = record.TerrainType;

                if (ExperimentalFeatures.EnableBattleMapFullContractDiagnostics)
                {
                    ModLogger.Info(
                        "BattleDetector: captured siege mission initializer profile. " +
                        "SceneName=" + (siegeContext.MissionInitializerSceneName ?? "null") +
                        " SceneLevels=" + (siegeContext.MissionInitializerSceneLevels ?? "null") +
                        " SceneUpgradeLevel=" + siegeContext.MissionInitializerSceneUpgradeLevel +
                        " PlayingInCampaignMode=" + siegeContext.MissionInitializerPlayingInCampaignMode +
                        " SceneHasMapPatch=" + siegeContext.MissionInitializerSceneHasMapPatch +
                        " DecalAtlasGroup=" + siegeContext.MissionInitializerDecalAtlasGroup +
                        " TerrainType=" + siegeContext.MissionInitializerTerrainType + ".");
                }
            }
            catch (Exception ex)
            {
                ModLogger.Info("BattleDetector: failed to capture siege mission initializer profile. " + ex.Message);
            }
        }

        // Off by default (CoopDebugConfig.WeatherTrace, weather=1). The campaign's weather
        // rules read rain, snow and fog from the battle scene, and the engine fills those
        // from the mission record in native code. This line puts the two side by side, once
        // per mission, as soon as the mission runs. Only a battle the campaign opens itself
        // (no co-op server started) has the stock scene: a co-op battle never opens it on
        // the host, and there the line shows the network scene (Network=True).
        private static Mission _weatherTracedMission;

        private static void TraceCampaignSceneWeather(Mission mission)
        {
            if (!CoopDebugConfig.WeatherTrace || mission?.Scene == null || ReferenceEquals(_weatherTracedMission, mission))
                return;

            _weatherTracedMission = mission;
            try
            {
                var scene = mission.Scene;
                string record = "none";
                object boxedRecord =
                    TryGetPropertyValue(mission, "InitializerRecord") ??
                    TryGetPropertyValue(mission, "<InitializerRecord>k__BackingField") ??
                    (object)_hostCaptureInitializer;
                if (boxedRecord is MissionInitializerRecord initializer)
                {
                    AtmosphereInfo asked = initializer.AtmosphereOnCampaign;
                    record = "Rain=" + asked.RainInfo.Density.ToString("0.###", CultureInfo.InvariantCulture) +
                        " Snow=" + asked.SnowInfo.Density.ToString("0.###", CultureInfo.InvariantCulture) +
                        " Fog=" + asked.FogInfo.Density.ToString("0.###", CultureInfo.InvariantCulture) +
                        " Hour=" + asked.TimeInfo.TimeOfDay.ToString("0.##", CultureInfo.InvariantCulture) +
                        " Season=" + asked.TimeInfo.Season +
                        " Weather=" + (asked.InterpolatedAtmosphereName ?? "null") +
                        " Profile=" + (asked.AtmosphereName ?? "null");
                }

                string mapWeather = "unknown";
                MobileParty mainParty = MobileParty.MainParty;
                var weatherModel = TaleWorlds.CampaignSystem.Campaign.Current?.Models?.MapWeatherModel;
                if (weatherModel != null && mainParty != null)
                {
                    Vec2 position = (mainParty.MapEvent != null ? mainParty.MapEvent.Position : mainParty.Position).ToVec2();
                    mapWeather = weatherModel.GetWeatherEventInPosition(position) + "/" +
                        weatherModel.GetWeatherEffectOnTerrainForPosition(position);
                }

                ModLogger.Info(
                    "BattleDetector: weather trace, battle scene. Network=" + GameNetwork.IsClient +
                    " Scene=" + (mission.SceneName ?? "null") +
                    " SceneRain=" + scene.GetRainDensity().ToString("0.###", CultureInfo.InvariantCulture) +
                    " SceneSnow=" + scene.GetSnowDensity().ToString("0.###", CultureInfo.InvariantCulture) +
                    " SceneFog=" + scene.GetFog().ToString("0.###", CultureInfo.InvariantCulture) +
                    " SceneIndoor=" + scene.IsAtmosphereIndoor +
                    " SceneHour=" + scene.TimeOfDay.ToString("0.##", CultureInfo.InvariantCulture) +
                    " CampaignHour=" + CampaignTime.Now.CurrentHourInDay.ToString("0.##", CultureInfo.InvariantCulture) +
                    " CampaignNight=" + CampaignTime.Now.IsNightTime +
                    " MapWeather=" + mapWeather +
                    " Record={" + record + "}.");
            }
            catch (Exception ex)
            {
                ModLogger.Info("BattleDetector: weather trace failed. " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        private static void PopulateCampaignTimeOfDayContext(BattleSnapshotMessage snapshot)
        {
            if (snapshot == null)
                return;

            bool hasAtmosphere = false;
            AtmosphereInfo atmosphere = default(AtmosphereInfo);
            string atmosphereSource = string.Empty;
            bool hasTimeOfDay = false;
            float timeOfDay = -1f;
            string timeOfDaySource = string.Empty;

            try
            {
                Mission mission = Mission.Current;
                object boxedRecord =
                    (object)_hostCaptureInitializer ??
                    TryGetPropertyValue(mission, "InitializerRecord") ??
                    TryGetPropertyValue(mission, "<InitializerRecord>k__BackingField");
                if (boxedRecord is MissionInitializerRecord record &&
                    IsCampaignAtmosphereUsable(record.AtmosphereOnCampaign))
                {
                    atmosphere = record.AtmosphereOnCampaign;
                    hasAtmosphere = true;
                    atmosphereSource = "Mission.Current.InitializerRecord.AtmosphereOnCampaign";
                }
            }
            catch
            {
            }

            if (!hasAtmosphere)
            {
                try
                {
                    MobileParty mainParty = MobileParty.MainParty;
                    if (TaleWorlds.CampaignSystem.Campaign.Current?.Models?.MapWeatherModel != null && mainParty != null)
                    {
                        CampaignVec2 position = mainParty.MapEvent != null
                            ? mainParty.MapEvent.Position
                            : mainParty.Position;
                        AtmosphereInfo mapAtmosphere =
                            TaleWorlds.CampaignSystem.Campaign.Current.Models.MapWeatherModel.GetAtmosphereModel(position);
                        if (IsCampaignAtmosphereUsable(mapAtmosphere))
                        {
                            atmosphere = mapAtmosphere;
                            hasAtmosphere = true;
                            atmosphereSource = "Campaign.Current.Models.MapWeatherModel.GetAtmosphereModel";
                        }
                    }
                }
                catch
                {
                }
            }

            snapshot.CampaignAtmosphere = hasAtmosphere
                ? CreateCampaignAtmosphereSnapshot(atmosphere, atmosphereSource)
                : null;

            if (hasAtmosphere &&
                TryNormalizeCampaignTimeOfDay(atmosphere.TimeInfo.TimeOfDay, out float atmosphereTimeOfDay))
            {
                hasTimeOfDay = true;
                timeOfDay = atmosphereTimeOfDay;
                timeOfDaySource = atmosphereSource + ".TimeInfo.TimeOfDay";
            }

            if (!hasTimeOfDay)
            {
                try
                {
                    if (TaleWorlds.CampaignSystem.Campaign.Current != null &&
                        TryNormalizeCampaignTimeOfDay(CampaignTime.Now.CurrentHourInDay, out float campaignTimeOfDay))
                    {
                        hasTimeOfDay = true;
                        timeOfDay = campaignTimeOfDay;
                        timeOfDaySource = "CampaignTime.Now.CurrentHourInDay";
                    }
                }
                catch
                {
                }
            }

            snapshot.HasCampaignTimeOfDay = hasTimeOfDay;
            snapshot.CampaignTimeOfDay = hasTimeOfDay ? timeOfDay : -1f;
            snapshot.CampaignTimeOfDaySource = hasTimeOfDay ? timeOfDaySource : string.Empty;

            if (ExperimentalFeatures.EnableBattleMapFullContractDiagnostics)
            {
                ModLogger.Info(
                    "BattleDetector: captured campaign time of day. " +
                    "Available=" + hasTimeOfDay +
                    " TimeOfDay=" + (hasTimeOfDay ? timeOfDay.ToString("0.###") : "n/a") +
                    " Source=" + (string.IsNullOrWhiteSpace(timeOfDaySource) ? "none" : timeOfDaySource) +
                    " AtmosphereAvailable=" + hasAtmosphere +
                    " AtmosphereName=" + (hasAtmosphere ? atmosphere.AtmosphereName ?? "null" : "n/a") +
                    " InterpolatedAtmosphereName=" + (hasAtmosphere ? atmosphere.InterpolatedAtmosphereName ?? "null" : "n/a") +
                    " AtmosphereSource=" + (string.IsNullOrWhiteSpace(atmosphereSource) ? "none" : atmosphereSource) + ".");
            }
        }

        private static float ApplyFrozenCaptainXpEffects(
            float baseXp,
            IEnumerable<CaptainPerkEffectSnapshotMessage> effects)
        {
            var accumulator = new CaptainPerkBonusAccumulator(baseXp);
            foreach (CaptainPerkEffectSnapshotMessage effect in effects ?? Enumerable.Empty<CaptainPerkEffectSnapshotMessage>())
            {
                if (effect != null &&
                    string.Equals(effect.PerkId, "LeadershipInspiringLeader", StringComparison.OrdinalIgnoreCase))
                {
                    accumulator.Add(effect);
                }
            }

            return accumulator.HasEffects ? Math.Max(0f, accumulator.Result) : Math.Max(0f, baseXp);
        }

        private static bool IsCampaignAtmosphereUsable(AtmosphereInfo atmosphere)
        {
            return !string.IsNullOrWhiteSpace(atmosphere.AtmosphereName) ||
                   !string.IsNullOrWhiteSpace(atmosphere.InterpolatedAtmosphereName) ||
                   atmosphere.SunInfo.MaxBrightness > 0f ||
                   atmosphere.SunInfo.Brightness > 0f ||
                   atmosphere.SkyInfo.Brightness > 0f ||
                   atmosphere.AmbientInfo.EnvironmentMultiplier > 0f;
        }

        internal static CampaignAtmosphereSnapshotMessage CreateCampaignAtmosphereSnapshot(
            AtmosphereInfo atmosphere,
            string source)
        {
            return new CampaignAtmosphereSnapshotMessage
            {
                Source = source,
                Seed = atmosphere.Seed,
                AtmosphereName = atmosphere.AtmosphereName,
                InterpolatedAtmosphereName = atmosphere.InterpolatedAtmosphereName,
                SunAltitude = atmosphere.SunInfo.Altitude,
                SunAngle = atmosphere.SunInfo.Angle,
                SunColorX = atmosphere.SunInfo.Color.x,
                SunColorY = atmosphere.SunInfo.Color.y,
                SunColorZ = atmosphere.SunInfo.Color.z,
                SunBrightness = atmosphere.SunInfo.Brightness,
                SunMaxBrightness = atmosphere.SunInfo.MaxBrightness,
                SunSize = atmosphere.SunInfo.Size,
                SunRayStrength = atmosphere.SunInfo.RayStrength,
                RainDensity = atmosphere.RainInfo.Density,
                SnowDensity = atmosphere.SnowInfo.Density,
                AmbientEnvironmentMultiplier = atmosphere.AmbientInfo.EnvironmentMultiplier,
                AmbientColorX = atmosphere.AmbientInfo.AmbientColor.x,
                AmbientColorY = atmosphere.AmbientInfo.AmbientColor.y,
                AmbientColorZ = atmosphere.AmbientInfo.AmbientColor.z,
                AmbientMieScatterStrength = atmosphere.AmbientInfo.MieScatterStrength,
                AmbientRayleighConstant = atmosphere.AmbientInfo.RayleighConstant,
                FogDensity = atmosphere.FogInfo.Density,
                FogColorX = atmosphere.FogInfo.Color.x,
                FogColorY = atmosphere.FogInfo.Color.y,
                FogColorZ = atmosphere.FogInfo.Color.z,
                FogFalloff = atmosphere.FogInfo.Falloff,
                SkyBrightness = atmosphere.SkyInfo.Brightness,
                NauticalWaveStrength = atmosphere.NauticalInfo.WaveStrength,
                NauticalWindX = atmosphere.NauticalInfo.WindVector.x,
                NauticalWindY = atmosphere.NauticalInfo.WindVector.y,
                NauticalCanUseLowAltitudeAtmosphere = atmosphere.NauticalInfo.CanUseLowAltitudeAtmosphere,
                NauticalUseSceneWindDirection = atmosphere.NauticalInfo.UseSceneWindDirection,
                NauticalIsRiverBattle = atmosphere.NauticalInfo.IsRiverBattle,
                NauticalIsInsideStorm = atmosphere.NauticalInfo.IsInsideStorm,
                NauticalUsesNavalSimulatedWater = atmosphere.NauticalInfo.UsesNavalSimulatedWater,
                TimeOfDay = atmosphere.TimeInfo.TimeOfDay,
                NightTimeFactor = atmosphere.TimeInfo.NightTimeFactor,
                DrynessFactor = atmosphere.TimeInfo.DrynessFactor,
                WinterTimeFactor = atmosphere.TimeInfo.WinterTimeFactor,
                Season = atmosphere.TimeInfo.Season,
                AreaTemperature = atmosphere.AreaInfo.Temperature,
                AreaHumidity = atmosphere.AreaInfo.Humidity,
                PostProcessMinExposure = atmosphere.PostProInfo.MinExposure,
                PostProcessMaxExposure = atmosphere.PostProInfo.MaxExposure,
                PostProcessBrightpassThreshold = atmosphere.PostProInfo.BrightpassThreshold,
                PostProcessMiddleGray = atmosphere.PostProInfo.MiddleGray
            };
        }

        private static bool TryNormalizeCampaignTimeOfDay(float value, out float normalized)
        {
            normalized = -1f;
            if (float.IsNaN(value) || float.IsInfinity(value))
                return false;

            normalized = value % 24f;
            if (normalized < 0f)
                normalized += 24f;
            return true;
        }

        private static void PopulateSiegeEngineContext(SiegeEvent siegeEvent, BattleSiegeContextMessage siegeContext)
        {
            if (siegeEvent == null || siegeContext == null)
                return;

            try
            {
                var attackerSide = siegeEvent.GetSiegeEventSide(BattleSideEnum.Attacker);
                var defenderSide = siegeEvent.GetSiegeEventSide(BattleSideEnum.Defender);
                IEnumerable<MissionSiegeWeapon> attackerSiegeWeapons =
                    attackerSide != null ? siegeEvent.GetPreparedAndActiveSiegeEngines(attackerSide) : null;
                IEnumerable<MissionSiegeWeapon> defenderSiegeWeapons =
                    defenderSide != null ? siegeEvent.GetPreparedAndActiveSiegeEngines(defenderSide) : null;
                siegeContext.AttackerSiegeEngines = BuildSiegeEngineSnapshotList(attackerSiegeWeapons);
                siegeContext.DefenderSiegeEngines = BuildSiegeEngineSnapshotList(defenderSiegeWeapons);
                siegeContext.AttackerSiegeEngineTypeIds = BuildSiegeEngineTypeIdList(siegeContext.AttackerSiegeEngines);
                siegeContext.DefenderSiegeEngineTypeIds = BuildSiegeEngineTypeIdList(siegeContext.DefenderSiegeEngines);

                string siegeTowerId = DefaultSiegeEngineTypes.SiegeTower?.StringId ?? string.Empty;
                siegeContext.HasAnySiegeTower = siegeContext.AttackerSiegeEngines.Any(
                    engine => engine != null &&
                              !string.IsNullOrWhiteSpace(engine.EngineTypeId) &&
                              (string.Equals(engine.EngineTypeId, siegeTowerId, StringComparison.OrdinalIgnoreCase) ||
                               string.Equals(engine.EngineTypeId, DefaultSiegeEngineTypes.SiegeTower?.ToString(), StringComparison.OrdinalIgnoreCase)));
            }
            catch (Exception ex)
            {
                ModLogger.Info("BattleDetector: failed to populate siege engine context. " + ex.Message);
            }
        }

        private static List<BattleSiegeEngineSnapshotMessage> BuildSiegeEngineSnapshotList(IEnumerable<MissionSiegeWeapon> siegeWeapons)
        {
            if (siegeWeapons == null)
                return new List<BattleSiegeEngineSnapshotMessage>();

            return siegeWeapons
                .Where(weapon => weapon != null)
                .OrderBy(weapon => weapon.Index)
                .Select(weapon => new BattleSiegeEngineSnapshotMessage
                {
                    EngineTypeId = !string.IsNullOrWhiteSpace(weapon.Type?.StringId) ? weapon.Type.StringId : weapon.Type?.ToString(),
                    Index = weapon.Index,
                    Health = weapon.Health,
                    InitialHealth = weapon.InitialHealth,
                    MaxHealth = weapon.MaxHealth
                })
                .Where(snapshot => !string.IsNullOrWhiteSpace(snapshot.EngineTypeId))
                .ToList();
        }

        private static List<string> BuildSiegeEngineTypeIdList(IEnumerable<BattleSiegeEngineSnapshotMessage> siegeEngines)
        {
            if (siegeEngines == null)
                return new List<string>();

            return siegeEngines
                .Where(engine => engine != null)
                .Select(engine => engine.EngineTypeId)
                .Where(typeId => !string.IsNullOrWhiteSpace(typeId))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static CampaignBattleSpawnBudgetContext TryBuildCampaignBattleSpawnBudgetContextSafe(
            string battleScene,
            MultiplayerSceneResolution multiplayerSceneResolution,
            BattleSnapshotMessage snapshot,
            int legacyArmySize)
        {
            int fallbackArmySize = Math.Max(0, legacyArmySize);
            int snapshotArmySize = TryGetSnapshotTotalManCount(snapshot);
            if (snapshotArmySize > 0)
                fallbackArmySize = Math.Max(fallbackArmySize, snapshotArmySize);

            int battleSizeBudget = 0;
            string battleSizeSource = string.Empty;
            try
            {
                if (multiplayerSceneResolution?.IsNaval == true)
                {
                    battleSizeBudget = BannerlordConfig.GetRealBattleSizeForNaval();
                    battleSizeSource = "bannerlord-config-naval";
                }
                else if (snapshot?.ScenarioContext?.IsSiegeBattle == true || IsLikelySiegeBattleScene(battleScene))
                {
                    battleSizeBudget = BannerlordConfig.GetRealBattleSizeForSiege();
                    battleSizeSource = "bannerlord-config-siege";
                }
                else
                {
                    battleSizeBudget = BannerlordConfig.GetRealBattleSize();
                    battleSizeSource = "bannerlord-config-field";
                }
            }
            catch (Exception ex)
            {
                battleSizeSource = "battle-size-exception:" + ex.GetType().Name;
                ModLogger.Info("BattleDetector: failed to read BannerlordConfig battle size: " + ex.Message);
            }

            int reinforcementWaveCount = 0;
            string reinforcementSource = string.Empty;
            try
            {
                reinforcementWaveCount = BannerlordConfig.GetReinforcementWaveCount();
                reinforcementSource = "bannerlord-config";
            }
            catch (Exception ex)
            {
                reinforcementSource = "reinforcement-wave-exception:" + ex.GetType().Name;
                ModLogger.Info("BattleDetector: failed to read BannerlordConfig reinforcement wave count: " + ex.Message);
            }

            bool removeCorpsesImmediately = false;
            bool cullRiderlessMounts = false;
            bool navalCrewMorale = false;
            try
            {
                DedicatedServerLaunchSettings coopSettings = DedicatedHelperLauncher.GetCurrentLaunchSettings();
                if (coopSettings != null)
                {
                    removeCorpsesImmediately = coopSettings.RemoveCorpsesImmediately;
                    cullRiderlessMounts = coopSettings.CullRiderlessMounts;
                    navalCrewMorale = coopSettings.NavalCrewMorale;
                    if (coopSettings.RequestedBattleSize > 0)
                    {
                        battleSizeBudget = DedicatedServerLaunchSettings.ClampToAllowedBattleSize(
                            coopSettings.RequestedBattleSize);
                        battleSizeSource = "coop-server-settings";
                    }
                }
            }
            catch (Exception ex)
            {
                ModLogger.Info("BattleDetector: failed to read coop battle capacity settings: " + ex.Message);
            }

            if (battleSizeBudget <= 0)
            {
                battleSizeBudget = fallbackArmySize;
                battleSizeSource = string.IsNullOrWhiteSpace(battleSizeSource)
                    ? "snapshot-fallback"
                    : battleSizeSource + "->snapshot-fallback";
            }

            if (battleSizeBudget <= 0)
            {
                battleSizeBudget = 48;
                battleSizeSource = string.IsNullOrWhiteSpace(battleSizeSource)
                    ? "legacy-default-48"
                    : battleSizeSource + "->legacy-default-48";
            }

            return new CampaignBattleSpawnBudgetContext
            {
                BattleSizeBudget = Math.Max(1, battleSizeBudget),
                RequestedBattleSize = Math.Max(1, battleSizeBudget),
                RemoveCorpsesImmediately = removeCorpsesImmediately,
                CullRiderlessMounts = cullRiderlessMounts,
                NavalCrewMorale = navalCrewMorale,
                ReinforcementWaveCount = Math.Max(0, reinforcementWaveCount),
                Source = (battleSizeSource ?? "unknown") + ";reinforcement=" + (reinforcementSource ?? "unknown")
            };
        }

        private static bool IsLikelySiegeBattleScene(string battleScene)
        {
            return !string.IsNullOrWhiteSpace(battleScene) &&
                   battleScene.IndexOf("siege", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool ShouldPublishHostBattleDetectorRuntimeSnapshot(BattleSnapshotMessage snapshot)
        {
            if (snapshot?.Sides == null || snapshot.Sides.Count == 0)
                return false;

            return !string.Equals(snapshot.BattleId, "fallback", StringComparison.OrdinalIgnoreCase);
        }

        private static int TryGetSnapshotTotalManCount(BattleSnapshotMessage snapshot)
        {
            if (snapshot?.Sides == null || snapshot.Sides.Count == 0)
                return 0;

            int totalManCount = snapshot.Sides
                .Where(side => side != null)
                .Sum(side => Math.Max(0, side.TotalManCount));
            if (totalManCount > 0)
                return totalManCount;

            return snapshot.Sides
                .Where(side => side?.Troops != null)
                .SelectMany(side => side.Troops)
                .Where(troop => troop != null)
                .Sum(troop => Math.Max(0, troop.Count - troop.WoundedCount));
        }

        private static BattleSnapshotMessage BuildSyntheticAllCampaignTroopsSnapshot(string mapScene, string playerSideText)
        {
            List<BasicCharacterObject> characters = CollectSyntheticAllCampaignTroops();
            if (characters.Count == 0)
            {
                ModLogger.Info("BattleDetector: synthetic all-campaign-troops snapshot had no eligible characters, falling back to live snapshot.");
                return BuildBattleSnapshotSafe(mapScene, playerSideText);
            }

            var snapshot = new BattleSnapshotMessage
            {
                BattleId = SyntheticAllCampaignTroopsBattleId,
                BattleType = "SyntheticAllCampaignTroops",
                MapScene = mapScene,
                PlayerSide = playerSideText
            };

            var attackerSide = new BattleSideSnapshotMessage
            {
                SideId = "attacker",
                SideText = nameof(BattleSideEnum.Attacker),
                IsPlayerSide = string.Equals(playerSideText, nameof(BattleSideEnum.Attacker), StringComparison.OrdinalIgnoreCase)
            };
            var defenderSide = new BattleSideSnapshotMessage
            {
                SideId = "defender",
                SideText = nameof(BattleSideEnum.Defender),
                IsPlayerSide = string.Equals(playerSideText, nameof(BattleSideEnum.Defender), StringComparison.OrdinalIgnoreCase)
            };

            Dictionary<string, List<BasicCharacterObject>> groupsByCulture = characters
                .GroupBy(character => TryGetCultureId(character) ?? "neutral_culture", StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.OrderBy(character => character.StringId, StringComparer.OrdinalIgnoreCase).ToList(), StringComparer.OrdinalIgnoreCase);

            var orderedGroups = groupsByCulture
                .OrderByDescending(group => group.Value.Count)
                .ThenBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
                .ToList();

            int attackerAssigned = 0;
            int defenderAssigned = 0;
            var rosterCharacters = characters.Cast<object>().ToList();
            foreach (KeyValuePair<string, List<BasicCharacterObject>> group in orderedGroups)
            {
                BattleSideSnapshotMessage targetSide = attackerAssigned <= defenderAssigned ? attackerSide : defenderSide;
                string canonicalCultureId = group.Key;
                string partyId = "synthetic_" + targetSide.SideId + "_" + canonicalCultureId;
                string partyName = "Synthetic " + canonicalCultureId + " roster";

                var partySnapshot = new BattlePartySnapshotMessage
                {
                    PartyId = partyId,
                    PartyName = partyName,
                    IsMainParty = false
                };

                foreach (BasicCharacterObject character in group.Value)
                {
                    if (character == null || string.IsNullOrWhiteSpace(character.StringId))
                        continue;

                    string originalCharacterId = character.StringId;
                    string spawnTemplateId = GetMissionSafeCharacterId(character, rosterCharacters);
                    var troop = new TroopStackInfo
                    {
                        EntryId = targetSide.SideId + "|" + partyId + "|" + originalCharacterId,
                        SideId = targetSide.SideId,
                        PartyId = partyId,
                        CharacterId = spawnTemplateId,
                        OriginalCharacterId = originalCharacterId,
                        CampaignFormationClass = TryGetCampaignFormationClassName(character),
                        SpawnTemplateId = spawnTemplateId,
                        TroopName = character.Name?.ToString() ?? originalCharacterId,
                        CultureId = CanonicalizeSnapshotCultureId(TryGetCultureId(character)),
                        Tier = TryGetIntProperty(character, "Tier"),
                        IsMounted = TryGetBoolProperty(character, "IsMounted"),
                        IsRanged = TryGetCharacterIsRanged(character),
                        HasShield = TryGetCharacterHasShield(character),
                        HasThrown = TryGetCharacterHasThrown(character),
                        IsHero = false,
                        Count = 1,
                        WoundedCount = 0
                    };
                    ApplyCombatEquipmentSnapshot(troop, character);
                    NormalizeMountedFlagFromCombatHorse(troop);
                    ApplyCombatProfileSnapshot(troop, character);
                    partySnapshot.Troops.Add(troop);
                    targetSide.Troops.Add(troop);
                }

                if (partySnapshot.Troops.Count <= 0)
                    continue;

                partySnapshot.TotalManCount = partySnapshot.Troops.Count;
                targetSide.Parties.Add(partySnapshot);
                if (ReferenceEquals(targetSide, attackerSide))
                    attackerAssigned += partySnapshot.TotalManCount;
                else
                    defenderAssigned += partySnapshot.TotalManCount;
            }

            attackerSide.TotalManCount = attackerSide.Troops.Count;
            defenderSide.TotalManCount = defenderSide.Troops.Count;
            ApplyResolvedSideAppearance(attackerSide, null, "synthetic-all-campaign-troops");
            ApplyResolvedSideAppearance(defenderSide, null, "synthetic-all-campaign-troops");
            CanonicalizeSnapshotSideCulture(attackerSide);
            CanonicalizeSnapshotSideCulture(defenderSide);

            if (attackerSide.Parties.Count > 0)
                snapshot.Sides.Add(attackerSide);
            if (defenderSide.Parties.Count > 0)
                snapshot.Sides.Add(defenderSide);

            ModLogger.Info(
                "BattleDetector: using synthetic all-campaign-troops snapshot. " +
                "Characters=" + characters.Count +
                " AttackerEntries=" + attackerSide.Troops.Count +
                " DefenderEntries=" + defenderSide.Troops.Count + ".");
            LogSnapshotMappings("synthetic-all-campaign-troops", snapshot);
            return snapshot;
        }

        private static BattleSnapshotMessage BuildCoopTestBattleSnapshot(string mapScene, string playerSideText)
        {
            CoopTestBattleOptions.RosterMode rosterMode = CoopTestBattleOptions.CurrentRosterMode;
            BattleSnapshotMessage snapshot =
                rosterMode == CoopTestBattleOptions.RosterMode.MatrixOnly ||
                rosterMode == CoopTestBattleOptions.RosterMode.FiveModeMatrix ||
                rosterMode == CoopTestBattleOptions.RosterMode.RoleMatrixStream ||
                rosterMode == CoopTestBattleOptions.RosterMode.RoleMatrixStreamMounted
                    ? CreateEmptyCoopTestBattleSnapshot(mapScene, playerSideText)
                    : rosterMode == CoopTestBattleOptions.RosterMode.ShieldBanners
                        ? BuildCoopTestBattleShieldBannersSnapshot(mapScene, playerSideText)
                    : rosterMode == CoopTestBattleOptions.RosterMode.CampaignMirrorHeroes ||
                      rosterMode == CoopTestBattleOptions.RosterMode.CampaignMirrorHeroesCombat
                        ? BuildCoopTestBattleCampaignMirrorHeroesSnapshot(
                            mapScene,
                            playerSideText,
                            includeOpposingLords: rosterMode == CoopTestBattleOptions.RosterMode.CampaignMirrorHeroesCombat)
                    : BuildSyntheticAllCampaignTroopsSnapshot(mapScene, playerSideText);
            if (snapshot == null)
                return null;

            snapshot.BattleId = CoopTestBattleOptions.BattleId;
            snapshot.BattleType = CoopTestBattleOptions.GetCurrentBattleType();
            snapshot.MapScene = mapScene;
            snapshot.PlayerSide = playerSideText;

            int baseRosterEntries = TryGetSnapshotTotalManCount(snapshot);
            int weaponSlotMatrixEntries =
                rosterMode == CoopTestBattleOptions.RosterMode.AllCampaignTroops
                    ? 0
                    : rosterMode == CoopTestBattleOptions.RosterMode.CampaignMirrorAll
                        ? 0
                    : rosterMode == CoopTestBattleOptions.RosterMode.CampaignMirrorHeroes ||
                      rosterMode == CoopTestBattleOptions.RosterMode.CampaignMirrorHeroesCombat
                        ? 0
                    : rosterMode == CoopTestBattleOptions.RosterMode.ShieldBanners
                        ? 0
                    : rosterMode == CoopTestBattleOptions.RosterMode.RoleMatrixStream ||
                      rosterMode == CoopTestBattleOptions.RosterMode.RoleMatrixStreamMounted
                        ? AppendCoopTestBattleRoleMatrixStreamControlEntries(snapshot)
                        : AppendCoopTestBattleWeaponSlotMatrix(snapshot);
            ModLogger.Info(
                "BattleDetector: using coop test battle snapshot. " +
                "RosterMode=" + CoopTestBattleOptions.FormatRosterMode(rosterMode) +
                " " +
                "RuntimeScene=" + CoopTestBattleOptions.RuntimeScene +
                " RuntimeGameType=" + CoopTestBattleOptions.RuntimeGameType +
                " BaseRosterEntries=" + baseRosterEntries +
                " WeaponSlotMatrixEntries=" + weaponSlotMatrixEntries +
                " Sides=" + (snapshot.Sides?.Count ?? 0) + ".");
            LogSnapshotMappings("coop-test-battle", snapshot);
            return snapshot;
        }

        private static BattleSnapshotMessage BuildCoopTestBattleShieldBannersSnapshot(
            string mapScene,
            string playerSideText)
        {
            BattleSnapshotMessage snapshot = CreateEmptyCoopTestBattleSnapshot(mapScene, playerSideText);
            if (snapshot == null)
                return null;

            BasicCharacterObject baseCharacter = ResolveCoopTestBattleShieldBannerBaseCharacter();
            BattleSideSnapshotMessage attackerSide = EnsureCoopTestBattleSide(
                snapshot,
                BattleSideEnum.Attacker,
                "attacker",
                string.Equals(playerSideText, nameof(BattleSideEnum.Attacker), StringComparison.OrdinalIgnoreCase));
            BattleSideSnapshotMessage defenderSide = EnsureCoopTestBattleSide(
                snapshot,
                BattleSideEnum.Defender,
                "defender",
                string.Equals(playerSideText, nameof(BattleSideEnum.Defender), StringComparison.OrdinalIgnoreCase));

            ApplyCoopTestBattleShieldBannerAppearance(
                attackerSide,
                BattleSideEnum.Attacker,
                TryResolveCoopTestBattleLiveSideAppearance(BattleSideEnum.Attacker, attackerSide));
            ApplyCoopTestBattleShieldBannerAppearance(
                defenderSide,
                BattleSideEnum.Defender,
                TryResolveCoopTestBattleLiveSideAppearance(BattleSideEnum.Defender, defenderSide));

            int attackerEntries = AppendCoopTestBattleShieldBannerParty(
                attackerSide,
                "coop_test_attacker_shield_banners",
                "Coop Shield Banner Attackers",
                CoopShieldBannerAttackerCases,
                baseCharacter);
            int defenderEntries = AppendCoopTestBattleShieldBannerParty(
                defenderSide,
                "coop_test_defender_shield_banners",
                "Coop Shield Banner Defenders",
                CoopShieldBannerDefenderCases,
                baseCharacter);

            foreach (BattleSideSnapshotMessage side in snapshot.Sides.Where(side => side != null))
            {
                side.TotalManCount = side.Troops?.Count ?? 0;
                CanonicalizeSnapshotSideCulture(side);
            }

            ModLogger.Info(
                "BattleDetector: using coop test battle shield banners snapshot. " +
                "BaseCharacter=" + (baseCharacter?.StringId ?? "fallback") +
                " AttackerEntries=" + attackerEntries +
                " DefenderEntries=" + defenderEntries +
                " TableauShields=" + (CoopShieldBannerAttackerCases.Count(shieldCase => shieldCase.UsesTableau) + CoopShieldBannerDefenderCases.Count(shieldCase => shieldCase.UsesTableau)) +
                " NoTableauControls=" + (CoopShieldBannerAttackerCases.Count(shieldCase => !shieldCase.UsesTableau) + CoopShieldBannerDefenderCases.Count(shieldCase => !shieldCase.UsesTableau)) +
                " AttackerBannerCodeLength=" + (attackerSide?.BannerCode?.Length ?? 0) +
                " DefenderBannerCodeLength=" + (defenderSide?.BannerCode?.Length ?? 0) +
                " AttackerAppearanceSource=" + (attackerSide?.AppearanceSource ?? "unknown") +
                " DefenderAppearanceSource=" + (defenderSide?.AppearanceSource ?? "unknown") + ".");
            return snapshot;
        }

        private static BattleSnapshotMessage BuildCoopTestBattleCampaignMirrorHeroesSnapshot(
            string mapScene,
            string playerSideText,
            bool includeOpposingLords = false)
        {
            BattleSnapshotMessage snapshot = CreateEmptyCoopTestBattleSnapshot(mapScene, playerSideText);
            if (snapshot == null || snapshot.Sides == null || snapshot.Sides.Count == 0)
                return snapshot;

            List<Hero> playerHeroes = CollectSyntheticPlayerHeroes();
            List<Hero> opposingLords = includeOpposingLords
                ? CollectSyntheticLordHeroes()
                : new List<Hero>();
            if (playerHeroes.Count == 0)
            {
                ModLogger.Info("BattleDetector: coop test battle campaign mirror heroes snapshot has no eligible player heroes.");
                return snapshot;
            }

            BattleSideSnapshotMessage heroSide = ResolveCoopTestBattlePlayerSideSnapshot(snapshot, playerSideText) ??
                                                snapshot.Sides.FirstOrDefault();
            if (heroSide == null)
                return snapshot;

            BattleSideSnapshotMessage opposingSide = includeOpposingLords
                ? ResolveOpposingCoopTestBattleSideSnapshot(snapshot, heroSide)
                : null;

            var rosterCharacters = playerHeroes
                .Concat(opposingLords)
                .Select(hero => (object)hero.CharacterObject)
                .Where(character => character != null)
                .ToList();

            AddSyntheticHeroParty(
                heroSide,
                "campaign_mirror_player_heroes",
                "Campaign mirror player heroes",
                playerHeroes,
                rosterCharacters,
                snapshot);

            if (includeOpposingLords)
            {
                if (opposingSide == null || opposingLords.Count == 0)
                {
                    ModLogger.Info(
                        "BattleDetector: coop test battle campaign mirror heroes combat snapshot has no eligible opposing lords. " +
                        "OpposingSide=" + (opposingSide?.SideText ?? opposingSide?.SideId ?? "null") +
                        " Lords=" + opposingLords.Count + ".");
                }
                else
                {
                    AddSyntheticHeroParty(
                        opposingSide,
                        "campaign_mirror_opposing_lords",
                        "Campaign mirror opposing lords",
                        opposingLords,
                        rosterCharacters,
                        snapshot);
                }
            }

            foreach (BattleSideSnapshotMessage side in snapshot.Sides.Where(side => side != null))
            {
                side.TotalManCount = side.Troops?.Count ?? 0;
                ApplyResolvedSideAppearance(side, null, "coop-test-campaign-mirror-heroes");
                CanonicalizeSnapshotSideCulture(side);
            }

            ModLogger.Info(
                "BattleDetector: using coop test battle campaign mirror heroes snapshot. " +
                "HeroSide=" + (heroSide.SideText ?? heroSide.SideId ?? "unknown") +
                " Heroes=" + playerHeroes.Count +
                " Combat=" + includeOpposingLords +
                " OpposingSide=" + (opposingSide?.SideText ?? opposingSide?.SideId ?? "none") +
                " OpposingLords=" + opposingLords.Count +
                " CraftedWeapons=" + (snapshot.CraftedWeapons?.Count ?? 0) + ".");
            return snapshot;
        }

        private static BattleSideSnapshotMessage ResolveOpposingCoopTestBattleSideSnapshot(
            BattleSnapshotMessage snapshot,
            BattleSideSnapshotMessage heroSide)
        {
            if (snapshot?.Sides == null || snapshot.Sides.Count == 0 || heroSide == null)
                return null;

            if (TryParseCoopTestBattleSide(heroSide.SideText, out BattleSideEnum parsedHeroSide) ||
                TryParseCoopTestBattleSide(heroSide.SideId, out parsedHeroSide))
            {
                BattleSideEnum opposing = parsedHeroSide == BattleSideEnum.Attacker
                    ? BattleSideEnum.Defender
                    : parsedHeroSide == BattleSideEnum.Defender
                        ? BattleSideEnum.Attacker
                        : BattleSideEnum.None;
                if (opposing != BattleSideEnum.None)
                {
                    string opposingText = opposing.ToString();
                    BattleSideSnapshotMessage bySide = snapshot.Sides.FirstOrDefault(side =>
                        side != null &&
                        (string.Equals(side.SideText, opposingText, StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(side.SideId, opposingText, StringComparison.OrdinalIgnoreCase)));
                    if (bySide != null)
                        return bySide;
                }
            }

            return snapshot.Sides.FirstOrDefault(side => side != null && !ReferenceEquals(side, heroSide));
        }

        private static bool TryParseCoopTestBattleSide(string value, out BattleSideEnum side)
        {
            string normalized = (value ?? string.Empty).Trim().ToLowerInvariant();
            if (normalized == "attacker" || normalized == "attackers")
            {
                side = BattleSideEnum.Attacker;
                return true;
            }

            if (normalized == "defender" || normalized == "defenders")
            {
                side = BattleSideEnum.Defender;
                return true;
            }

            side = BattleSideEnum.None;
            return false;
        }

        private static BattleSideSnapshotMessage ResolveCoopTestBattlePlayerSideSnapshot(
            BattleSnapshotMessage snapshot,
            string playerSideText)
        {
            if (snapshot?.Sides == null || snapshot.Sides.Count == 0)
                return null;

            string normalized = (playerSideText ?? string.Empty).Trim();
            if (!string.IsNullOrWhiteSpace(normalized))
            {
                BattleSideSnapshotMessage bySideText = snapshot.Sides.FirstOrDefault(side =>
                    side != null &&
                    (string.Equals(side.SideText, normalized, StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(side.SideId, normalized, StringComparison.OrdinalIgnoreCase)));
                if (bySideText != null)
                    return bySideText;
            }

            return snapshot.Sides.FirstOrDefault(side => side?.IsPlayerSide == true) ??
                   snapshot.Sides.FirstOrDefault(side => side != null);
        }

        private static BattleSnapshotMessage CreateEmptyCoopTestBattleSnapshot(string mapScene, string playerSideText)
        {
            var snapshot = new BattleSnapshotMessage
            {
                BattleId = CoopTestBattleOptions.BattleId,
                BattleType = CoopTestBattleOptions.GetCurrentBattleType(),
                MapScene = mapScene,
                PlayerSide = playerSideText
            };

            bool attackerIsPlayerSide = string.Equals(playerSideText, nameof(BattleSideEnum.Attacker), StringComparison.OrdinalIgnoreCase);
            bool defenderIsPlayerSide = string.Equals(playerSideText, nameof(BattleSideEnum.Defender), StringComparison.OrdinalIgnoreCase);
            EnsureCoopTestBattleSide(snapshot, BattleSideEnum.Attacker, "attacker", attackerIsPlayerSide);
            EnsureCoopTestBattleSide(snapshot, BattleSideEnum.Defender, "defender", defenderIsPlayerSide);
            return snapshot;
        }

        private static BattleSnapshotMessage BuildSyntheticLiveHeroesSnapshot(string mapScene, string playerSideText)
        {
            List<Hero> attackerHeroes = CollectSyntheticPlayerHeroes();
            List<Hero> defenderLords = CollectSyntheticLordHeroes();
            if (attackerHeroes.Count == 0 || defenderLords.Count == 0)
            {
                ModLogger.Info("BattleDetector: synthetic live-heroes snapshot had no eligible heroes, falling back to live snapshot.");
                return BuildBattleSnapshotSafe(mapScene, playerSideText);
            }

            var snapshot = new BattleSnapshotMessage
            {
                BattleId = SyntheticLiveHeroesBattleId,
                BattleType = "SyntheticLiveHeroes",
                MapScene = mapScene,
                PlayerSide = playerSideText
            };

            var attackerSide = new BattleSideSnapshotMessage
            {
                SideId = "attacker",
                SideText = nameof(BattleSideEnum.Attacker),
                IsPlayerSide = string.Equals(playerSideText, nameof(BattleSideEnum.Attacker), StringComparison.OrdinalIgnoreCase)
            };
            var defenderSide = new BattleSideSnapshotMessage
            {
                SideId = "defender",
                SideText = nameof(BattleSideEnum.Defender),
                IsPlayerSide = string.Equals(playerSideText, nameof(BattleSideEnum.Defender), StringComparison.OrdinalIgnoreCase)
            };

            List<object> rosterCharacters = attackerHeroes.Select(hero => (object)hero.CharacterObject)
                .Concat(defenderLords.Select(hero => (object)hero.CharacterObject))
                .Where(character => character != null)
                .ToList();

            AddSyntheticHeroParty(attackerSide, "synthetic_attacker_player_heroes", "Synthetic player heroes", attackerHeroes, rosterCharacters);
            AddSyntheticHeroParty(defenderSide, "synthetic_defender_lords", "Synthetic lords", defenderLords, rosterCharacters);

            attackerSide.TotalManCount = attackerSide.Troops.Count;
            defenderSide.TotalManCount = defenderSide.Troops.Count;
            ApplyResolvedSideAppearance(attackerSide, null, "synthetic-live-heroes");
            ApplyResolvedSideAppearance(defenderSide, null, "synthetic-live-heroes");
            CanonicalizeSnapshotSideCulture(attackerSide);
            CanonicalizeSnapshotSideCulture(defenderSide);

            if (attackerSide.Parties.Count > 0)
                snapshot.Sides.Add(attackerSide);
            if (defenderSide.Parties.Count > 0)
                snapshot.Sides.Add(defenderSide);

            ModLogger.Info(
                "BattleDetector: using synthetic live-heroes snapshot. " +
                "AttackerEntries=" + attackerSide.Troops.Count +
                " DefenderEntries=" + defenderSide.Troops.Count + ".");
            LogSnapshotMappings("synthetic-live-heroes", snapshot);
            return snapshot;
        }

        private static void AddSyntheticHeroParty(
            BattleSideSnapshotMessage targetSide,
            string partyId,
            string partyName,
            List<Hero> heroes,
            List<object> rosterCharacters,
            BattleSnapshotMessage snapshot = null)
        {
            if (targetSide == null || heroes == null || heroes.Count == 0)
                return;

            var partySnapshot = new BattlePartySnapshotMessage
            {
                PartyId = partyId,
                PartyName = partyName,
                IsMainParty = false
            };

            foreach (Hero hero in heroes)
            {
                TaleWorlds.CampaignSystem.CharacterObject character = hero?.CharacterObject;
                if (character == null || string.IsNullOrWhiteSpace(character.StringId))
                    continue;

                string originalCharacterId = character.StringId;
                string spawnTemplateId = GetMissionSafeCharacterId(character, rosterCharacters);
                var troop = new TroopStackInfo
                {
                    EntryId = targetSide.SideId + "|" + partyId + "|" + originalCharacterId,
                    SideId = targetSide.SideId,
                    PartyId = partyId,
                    CharacterId = spawnTemplateId,
                    OriginalCharacterId = originalCharacterId,
                    CampaignFormationClass = TryGetCampaignFormationClassName(character),
                    SpawnTemplateId = spawnTemplateId,
                    TroopName = character.Name?.ToString() ?? originalCharacterId,
                    CultureId = CanonicalizeSnapshotCultureId(TryGetCultureId(character)),
                    Tier = TryGetIntProperty(character, "Tier"),
                    IsMounted = TryGetBoolProperty(character, "IsMounted"),
                    IsRanged = TryGetCharacterIsRanged(character),
                    HasShield = TryGetCharacterHasShield(character),
                    HasThrown = TryGetCharacterHasThrown(character),
                    IsHero = true,
                    Count = 1,
                    WoundedCount = 0
                };
                ApplyCombatEquipmentSnapshot(troop, character, snapshot);
                ApplyCombatProfileSnapshot(troop, character);
                ApplyHeroIdentitySnapshot(troop, character);
                partySnapshot.Troops.Add(troop);
                targetSide.Troops.Add(troop);
            }

            if (partySnapshot.Troops.Count <= 0)
                return;

            partySnapshot.TotalManCount = partySnapshot.Troops.Count;
            targetSide.Parties.Add(partySnapshot);
        }

        private static string BuildSyntheticLiveHeroesPreviewSummary()
        {
            List<Hero> playerHeroes = CollectSyntheticPlayerHeroes();
            List<Hero> lords = CollectSyntheticLordHeroes();
            int companionCount = Math.Max(0, playerHeroes.Count - (Hero.MainHero != null ? 1 : 0));
            return "main_hero=" + (Hero.MainHero != null ? 1 : 0) +
                   " companions=" + companionCount +
                   " lords=" + lords.Count;
        }

        private static List<Hero> CollectSyntheticPlayerHeroes()
        {
            var results = new List<Hero>();
            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void TryAdd(Hero hero)
            {
                if (hero == null || !hero.IsAlive || hero.CharacterObject == null || string.IsNullOrWhiteSpace(hero.StringId))
                    return;
                if (!seenIds.Add(hero.StringId))
                    return;
                results.Add(hero);
            }

            TryAdd(Hero.MainHero);

            Clan playerClan = Hero.MainHero?.Clan ?? Clan.PlayerClan;
            IEnumerable<Hero> companions = playerClan?.Companions ?? Enumerable.Empty<Hero>();
            foreach (Hero companion in companions
                         .Where(hero => hero != null && hero.IsAlive)
                         .OrderBy(hero => hero.StringId, StringComparer.OrdinalIgnoreCase)
                         .Take(SyntheticHeroCompanionLimit))
            {
                TryAdd(companion);
            }

            return results;
        }

        private static List<Hero> CollectSyntheticLordHeroes()
        {
            IEnumerable<Hero> source = Hero.AllAliveHeroes ?? Enumerable.Empty<Hero>();
            string mainHeroId = Hero.MainHero?.StringId;
            string playerClanId = Hero.MainHero?.Clan?.StringId;

            return source
                .Where(hero =>
                    hero != null &&
                    hero.IsAlive &&
                    hero.CharacterObject != null &&
                    hero.IsLord &&
                    !string.Equals(hero.StringId, mainHeroId, StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(hero.Clan?.StringId, playerClanId, StringComparison.OrdinalIgnoreCase))
                .OrderBy(hero => hero.Clan?.StringId ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                .ThenBy(hero => hero.StringId, StringComparer.OrdinalIgnoreCase)
                .Take(SyntheticHeroLordLimit)
                .ToList();
        }

        private static List<BasicCharacterObject> CollectSyntheticAllCampaignTroops()
        {
            var results = new List<BasicCharacterObject>();
            try
            {
                MethodInfo getObjectTypeList = typeof(MBObjectManager).GetMethods(BindingFlags.Public | BindingFlags.Instance)
                    .FirstOrDefault(method =>
                        string.Equals(method.Name, "GetObjectTypeList", StringComparison.Ordinal) &&
                        method.IsGenericMethodDefinition &&
                        method.GetParameters().Length == 0);
                if (getObjectTypeList == null || MBObjectManager.Instance == null)
                    return results;

                object objectList = getObjectTypeList.MakeGenericMethod(typeof(BasicCharacterObject)).Invoke(MBObjectManager.Instance, null);
                if (!(objectList is System.Collections.IEnumerable enumerable))
                    return results;

                var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (object item in enumerable)
                {
                    if (!(item is BasicCharacterObject character))
                        continue;

                    if (!IsSyntheticAllCampaignTroopCandidate(character))
                        continue;

                    if (!seenIds.Add(character.StringId))
                        continue;

                    results.Add(character);
                }
            }
            catch (Exception ex)
            {
                ModLogger.Info("BattleDetector: failed to collect synthetic campaign troop roster: " + ex.Message);
            }

            return results
                .OrderBy(character => TryGetCultureId(character) ?? "neutral_culture", StringComparer.OrdinalIgnoreCase)
                .ThenBy(character => TryGetIntProperty(character, "Tier"))
                .ThenBy(character => character.StringId, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static bool IsSyntheticAllCampaignTroopCandidate(BasicCharacterObject character)
        {
            if (character == null || string.IsNullOrWhiteSpace(character.StringId))
                return false;

            if (character.IsHero ||
                TryGetBoolProperty(character, "IsHero") ||
                TryGetBoolProperty(character, "IsTemplate") ||
                TryGetBoolProperty(character, "IsObsolete"))
                return false;

            string id = character.StringId;
            if (id.StartsWith("mp_", StringComparison.OrdinalIgnoreCase) ||
                id.StartsWith("multiplayer_", StringComparison.OrdinalIgnoreCase) ||
                id.StartsWith("dummy_", StringComparison.OrdinalIgnoreCase) ||
                id.IndexOf("template", StringComparison.OrdinalIgnoreCase) >= 0)
                return false;

            object primaryEquipment = TryResolvePrimaryCombatEquipment(character);
            if (primaryEquipment == null)
                return false;

            int tier = TryGetIntProperty(character, "Tier");
            bool isMounted = TryGetBoolProperty(character, "IsMounted");
            if (isMounted && string.IsNullOrWhiteSpace(TryGetEquipmentSlotItemId(primaryEquipment, EquipmentIndex.Horse)))
                return false;

            bool isRanged = TryGetCharacterIsRanged(character);
            bool hasShield = TryGetCharacterHasShield(character);
            bool hasThrown = TryGetCharacterHasThrown(character);

            return tier > 0 || isMounted || isRanged || hasShield || hasThrown;
        }

        private static List<BasicCharacterObject> CollectCoopTestBattleMultiplayerCharacters()
        {
            var results = new List<BasicCharacterObject>();
            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                IEnumerable<MultiplayerClassDivisions.MPHeroClass> heroClasses = MultiplayerClassDivisions.GetMPHeroClasses();
                if (heroClasses != null)
                {
                    foreach (MultiplayerClassDivisions.MPHeroClass heroClass in heroClasses)
                    {
                        if (heroClass == null)
                            continue;

                        TryAddCoopTestBattleMultiplayerCharacter(results, seenIds, heroClass.HeroCharacter, allowClassResolvedCharacter: true);
                        TryAddCoopTestBattleMultiplayerCharacter(results, seenIds, heroClass.TroopCharacter, allowClassResolvedCharacter: true);
                    }
                }
            }
            catch (Exception ex)
            {
                ModLogger.Info("BattleDetector: failed to collect coop test battle MP class roster: " + ex.Message);
            }

            if (results.Count == 0)
            {
                try
                {
                    MethodInfo getObjectTypeList = typeof(MBObjectManager).GetMethods(BindingFlags.Public | BindingFlags.Instance)
                        .FirstOrDefault(method =>
                            string.Equals(method.Name, "GetObjectTypeList", StringComparison.Ordinal) &&
                            method.IsGenericMethodDefinition &&
                            method.GetParameters().Length == 0);
                    if (getObjectTypeList != null && MBObjectManager.Instance != null)
                    {
                        object objectList = getObjectTypeList.MakeGenericMethod(typeof(BasicCharacterObject)).Invoke(MBObjectManager.Instance, null);
                        if (objectList is System.Collections.IEnumerable enumerable)
                        {
                            foreach (object item in enumerable)
                                TryAddCoopTestBattleMultiplayerCharacter(results, seenIds, item as BasicCharacterObject, allowClassResolvedCharacter: false);
                        }
                    }
                }
                catch (Exception ex)
                {
                    ModLogger.Info("BattleDetector: failed to collect coop test battle MP object roster: " + ex.Message);
                }
            }

            return results
                .OrderBy(character => TryGetCultureId(character) ?? "neutral_culture", StringComparer.OrdinalIgnoreCase)
                .ThenBy(character => TryGetBoolProperty(character, "IsMounted"))
                .ThenBy(character => TryGetIntProperty(character, "Tier"))
                .ThenBy(character => character.StringId, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static void TryAddCoopTestBattleMultiplayerCharacter(
            List<BasicCharacterObject> results,
            HashSet<string> seenIds,
            BasicCharacterObject character,
            bool allowClassResolvedCharacter)
        {
            if (results == null || seenIds == null)
                return;

            if (!IsCoopTestBattleMultiplayerCharacterCandidate(character, allowClassResolvedCharacter))
                return;

            if (!seenIds.Add(character.StringId))
                return;

            results.Add(character);
        }

        private static bool IsCoopTestBattleMultiplayerCharacterCandidate(
            BasicCharacterObject character,
            bool allowClassResolvedCharacter)
        {
            if (character == null || string.IsNullOrWhiteSpace(character.StringId))
                return false;

            string id = character.StringId;
            if (id.StartsWith("dummy_", StringComparison.OrdinalIgnoreCase) ||
                id.IndexOf("template", StringComparison.OrdinalIgnoreCase) >= 0)
                return false;

            if (!allowClassResolvedCharacter && !IsCoopTestBattleMultiplayerId(id))
                return false;

            return TryResolvePrimaryCombatEquipment(character) != null;
        }

        private static bool IsCoopTestBattleMultiplayerId(string id)
        {
            return !string.IsNullOrWhiteSpace(id) &&
                   (id.StartsWith("mp_", StringComparison.OrdinalIgnoreCase) ||
                    id.StartsWith("multiplayer_", StringComparison.OrdinalIgnoreCase));
        }

        private static List<CoopTestBattleMultiplayerSeed> CollectCoopTestBattleXmlMultiplayerSeeds()
        {
            lock (CoopTestBattleXmlSeedCacheLock)
            {
                if (_cachedCoopTestBattleXmlSeedsLoaded)
                    return new List<CoopTestBattleMultiplayerSeed>(_cachedCoopTestBattleXmlSeeds ?? new List<CoopTestBattleMultiplayerSeed>());

                var seedsById = new Dictionary<string, CoopTestBattleMultiplayerSeed>(StringComparer.OrdinalIgnoreCase);
                foreach (string xmlPath in ResolveCoopTestBattleMultiplayerCharacterXmlPaths())
                    LoadCoopTestBattleMultiplayerCharacterXml(xmlPath, seedsById);

                _cachedCoopTestBattleXmlSeeds = seedsById.Values
                    .OrderBy(seed => seed.CultureId ?? "empire", StringComparer.OrdinalIgnoreCase)
                    .ThenBy(seed => seed.IsMounted)
                    .ThenBy(seed => seed.Tier)
                    .ThenBy(seed => seed.CharacterId, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                _cachedCoopTestBattleXmlSeedsLoaded = true;

                ModLogger.Info(
                    "BattleDetector: coop test battle XML seed cache loaded. " +
                    "Seeds=" + _cachedCoopTestBattleXmlSeeds.Count + ".");
                return new List<CoopTestBattleMultiplayerSeed>(_cachedCoopTestBattleXmlSeeds);
            }
        }

        private static IEnumerable<string> ResolveCoopTestBattleMultiplayerCharacterXmlPaths()
        {
            string coopCharacters = ModulePathHelper.GetModuleDataFilePath("coopspectator_mpcharacters.xml");
            if (!string.IsNullOrWhiteSpace(coopCharacters))
                yield return coopCharacters;

            string nativeCharacters = ModulePathHelper.GetSiblingModuleDataFilePath("Native", "mpcharacters.xml");
            if (!string.IsNullOrWhiteSpace(nativeCharacters))
                yield return nativeCharacters;
        }

        private static IEnumerable<string> ResolveCoopTestBattleMultiplayerClassDivisionXmlPaths()
        {
            string coopClasses = ModulePathHelper.GetModuleDataFilePath("coopspectator_mpclassdivisions.xml");
            if (!string.IsNullOrWhiteSpace(coopClasses))
                yield return coopClasses;

            string nativeClasses = ModulePathHelper.GetSiblingModuleDataFilePath("Native", "mpclassdivisions.xml");
            if (!string.IsNullOrWhiteSpace(nativeClasses))
                yield return nativeClasses;
        }

        private static IEnumerable<string> ResolveCoopTestBattleMultiplayerItemXmlPaths()
        {
            string coopExactItems = ModulePathHelper.GetModuleDataFilePath("coopspectator_items.xml");
            if (!string.IsNullOrWhiteSpace(coopExactItems))
                yield return coopExactItems;

            string coopMpItems = ModulePathHelper.GetModuleDataFilePath("coopspectator_mpitems.xml");
            if (!string.IsNullOrWhiteSpace(coopMpItems))
                yield return coopMpItems;

            string nativeItems = ModulePathHelper.GetSiblingModuleDataFilePath("Native", "mpitems.xml");
            if (!string.IsNullOrWhiteSpace(nativeItems))
                yield return nativeItems;
        }

        private static void LoadCoopTestBattleMultiplayerCharacterXml(
            string xmlPath,
            Dictionary<string, CoopTestBattleMultiplayerSeed> seedsById)
        {
            if (string.IsNullOrWhiteSpace(xmlPath) || seedsById == null || !System.IO.File.Exists(xmlPath))
                return;

            try
            {
                var document = new System.Xml.XmlDocument();
                document.Load(xmlPath);
                System.Xml.XmlNodeList characterNodes = document.SelectNodes("//NPCCharacter");
                if (characterNodes == null)
                    return;

                int loaded = 0;
                foreach (System.Xml.XmlNode characterNode in characterNodes)
                {
                    CoopTestBattleMultiplayerSeed seed = BuildCoopTestBattleXmlSeed(characterNode, xmlPath);
                    if (seed == null || string.IsNullOrWhiteSpace(seed.CharacterId))
                        continue;

                    if (!seedsById.ContainsKey(seed.CharacterId))
                    {
                        seedsById.Add(seed.CharacterId, seed);
                        loaded++;
                    }
                }

                ModLogger.Info(
                    "BattleDetector: loaded coop test battle XML character seeds. " +
                    "Path=" + xmlPath +
                    " Loaded=" + loaded + ".");
            }
            catch (Exception ex)
            {
                ModLogger.Info("BattleDetector: failed to load coop test battle XML characters from " + xmlPath + ": " + ex.Message);
            }
        }

        private static CoopTestBattleMultiplayerSeed BuildCoopTestBattleXmlSeed(
            System.Xml.XmlNode characterNode,
            string source)
        {
            if (characterNode == null)
                return null;

            string characterId = TryGetXmlAttribute(characterNode, "id");
            if (!IsCoopTestBattleMultiplayerId(characterId))
                return null;

            var seed = new CoopTestBattleMultiplayerSeed
            {
                CharacterId = characterId,
                TroopName = StripLocalizedTextId(TryGetXmlAttribute(characterNode, "name")) ?? characterId,
                CultureId = CanonicalizeSnapshotCultureId(NormalizeXmlObjectId(TryGetXmlAttribute(characterNode, "culture"))),
                Tier = Math.Max(1, TryParseXmlInt(TryGetXmlAttribute(characterNode, "level"))),
                Source = source
            };

            string defaultGroup = TryGetXmlAttribute(characterNode, "default_group") ?? string.Empty;
            if (defaultGroup.IndexOf("Cavalry", StringComparison.OrdinalIgnoreCase) >= 0 ||
                defaultGroup.IndexOf("HorseArcher", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                seed.IsMounted = true;
            }

            if (defaultGroup.IndexOf("Ranged", StringComparison.OrdinalIgnoreCase) >= 0 ||
                defaultGroup.IndexOf("HorseArcher", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                seed.IsRanged = true;
            }

            ApplyCoopTestBattleXmlSkills(seed, characterNode);
            System.Xml.XmlNodeList equipmentRosters = characterNode.SelectNodes(".//EquipmentRoster");
            if (equipmentRosters != null)
            {
                foreach (System.Xml.XmlNode equipmentRoster in equipmentRosters)
                {
                    CombatEquipmentVariantSnapshot variant = BuildCoopTestBattleXmlEquipmentVariant(equipmentRoster);
                    if (variant == null)
                        continue;

                    seed.EquipmentVariants.Add(variant);
                    if (seed.ArmorSeed == null)
                        seed.ArmorSeed = variant;

                    ApplyCoopTestBattleXmlEquipmentFlags(seed, variant);
                }
            }

            if (seed.EquipmentVariants.Count == 0)
                return null;

            if (seed.SkillAthletics <= 0)
                seed.SkillAthletics = seed.IsMounted ? 50 : 80;

            return seed;
        }

        private static void ApplyCoopTestBattleXmlSkills(
            CoopTestBattleMultiplayerSeed seed,
            System.Xml.XmlNode characterNode)
        {
            if (seed == null || characterNode == null)
                return;

            System.Xml.XmlNodeList skillNodes = characterNode.SelectNodes(".//skills/skill");
            if (skillNodes == null)
                return;

            foreach (System.Xml.XmlNode skillNode in skillNodes)
            {
                string skillId = TryGetXmlAttribute(skillNode, "id");
                int value = TryParseXmlInt(TryGetXmlAttribute(skillNode, "value"));
                if (value <= 0 || string.IsNullOrWhiteSpace(skillId))
                    continue;

                switch (skillId.Trim().ToLowerInvariant())
                {
                    case "onehanded":
                        seed.SkillOneHanded = value;
                        break;
                    case "twohanded":
                        seed.SkillTwoHanded = value;
                        break;
                    case "polearm":
                        seed.SkillPolearm = value;
                        break;
                    case "bow":
                        seed.SkillBow = value;
                        break;
                    case "crossbow":
                        seed.SkillCrossbow = value;
                        break;
                    case "throwing":
                        seed.SkillThrowing = value;
                        break;
                    case "riding":
                        seed.SkillRiding = value;
                        break;
                    case "athletics":
                        seed.SkillAthletics = value;
                        break;
                    case "roguery":
                        seed.SkillRoguery = value;
                        break;
                }
            }
        }

        private static CombatEquipmentVariantSnapshot BuildCoopTestBattleXmlEquipmentVariant(System.Xml.XmlNode equipmentRoster)
        {
            if (equipmentRoster == null)
                return null;

            var variant = new CombatEquipmentVariantSnapshot();
            bool hasAnyItem = false;
            System.Xml.XmlNodeList equipmentNodes = equipmentRoster.SelectNodes(".//equipment");
            if (equipmentNodes == null)
                return null;

            foreach (System.Xml.XmlNode equipmentNode in equipmentNodes)
            {
                string slot = TryGetXmlAttribute(equipmentNode, "slot");
                string itemId = NormalizeXmlObjectId(TryGetXmlAttribute(equipmentNode, "id"));
                if (string.IsNullOrWhiteSpace(itemId))
                    itemId = NormalizeXmlObjectId(TryGetXmlAttribute(equipmentNode, "item"));
                if (string.IsNullOrWhiteSpace(slot) || string.IsNullOrWhiteSpace(itemId))
                    continue;

                hasAnyItem = true;
                switch (slot.Trim().ToLowerInvariant())
                {
                    case "item0":
                    case "weapon0":
                        variant.CombatItem0Id = itemId;
                        break;
                    case "item1":
                    case "weapon1":
                        variant.CombatItem1Id = itemId;
                        break;
                    case "item2":
                    case "weapon2":
                        variant.CombatItem2Id = itemId;
                        break;
                    case "item3":
                    case "weapon3":
                        variant.CombatItem3Id = itemId;
                        break;
                    case "head":
                        variant.CombatHeadId = itemId;
                        break;
                    case "body":
                        variant.CombatBodyId = itemId;
                        break;
                    case "leg":
                        variant.CombatLegId = itemId;
                        break;
                    case "gloves":
                        variant.CombatGlovesId = itemId;
                        break;
                    case "cape":
                        variant.CombatCapeId = itemId;
                        break;
                    case "horse":
                        variant.CombatHorseId = itemId;
                        break;
                    case "horseharness":
                        variant.CombatHorseHarnessId = itemId;
                        break;
                }
            }

            return hasAnyItem ? variant : null;
        }

        private static void ApplyCoopTestBattleXmlEquipmentFlags(
            CoopTestBattleMultiplayerSeed seed,
            CombatEquipmentVariantSnapshot variant)
        {
            if (seed == null || variant == null)
                return;

            if (!string.IsNullOrWhiteSpace(variant.CombatHorseId))
                seed.IsMounted = true;

            foreach (string itemId in EnumerateWeaponSlotItemIds(variant))
            {
                if (IsRangedWeaponSlotItem(itemId))
                    seed.IsRanged = true;
                if (IsShieldWeaponSlotItem(itemId))
                    seed.HasShield = true;
                if (IsThrownWeaponSlotItem(itemId))
                    seed.HasThrown = true;
            }
        }

        private static IEnumerable<string> EnumerateWeaponSlotItemIds(CombatEquipmentVariantSnapshot variant)
        {
            if (variant == null)
                yield break;

            if (!string.IsNullOrWhiteSpace(variant.CombatItem0Id))
                yield return variant.CombatItem0Id;
            if (!string.IsNullOrWhiteSpace(variant.CombatItem1Id))
                yield return variant.CombatItem1Id;
            if (!string.IsNullOrWhiteSpace(variant.CombatItem2Id))
                yield return variant.CombatItem2Id;
            if (!string.IsNullOrWhiteSpace(variant.CombatItem3Id))
                yield return variant.CombatItem3Id;
        }

        private static string TryGetXmlAttribute(System.Xml.XmlNode node, string attributeName)
        {
            return string.IsNullOrWhiteSpace(attributeName)
                ? null
                : node?.Attributes?[attributeName]?.Value;
        }

        private static int TryParseXmlInt(string value)
        {
            return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
                ? parsed
                : 0;
        }

        private static string NormalizeXmlObjectId(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            string normalized = value.Trim();
            int dotIndex = normalized.IndexOf('.');
            if (dotIndex >= 0 && dotIndex + 1 < normalized.Length)
                normalized = normalized.Substring(dotIndex + 1);

            return normalized;
        }

        private static string StripLocalizedTextId(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return value;

            string trimmed = value.Trim();
            if (trimmed.StartsWith("{=", StringComparison.Ordinal))
            {
                int endIndex = trimmed.IndexOf('}');
                if (endIndex >= 0 && endIndex + 1 < trimmed.Length)
                    return trimmed.Substring(endIndex + 1);
            }

            return trimmed;
        }

        private static string BuildSyntheticAllCampaignTroopsPreviewSummary()
        {
            List<BasicCharacterObject> characters = CollectSyntheticAllCampaignTroops();
            if (characters.Count == 0)
                return "eligible=0";

            Dictionary<string, int> byCulture = characters
                .GroupBy(character => TryGetCultureId(character) ?? "neutral_culture", StringComparer.OrdinalIgnoreCase)
                .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.Count(), StringComparer.OrdinalIgnoreCase);

            return "eligible=" + characters.Count + " cultures=[" +
                   string.Join(", ", byCulture.Select(pair => pair.Key + "=" + pair.Value)) + "]";
        }

        private static string BuildCoopTestBattlePreviewSummary()
        {
            List<BasicCharacterObject> characters = CollectCoopTestBattleMultiplayerCharacters();
            List<CoopTestBattleMultiplayerSeed> xmlSeeds = characters.Count == 0
                ? CollectCoopTestBattleXmlMultiplayerSeeds()
                : new List<CoopTestBattleMultiplayerSeed>();
            WeaponSlotMatrixPalette palette = characters.Count > 0
                ? BuildCoopTestBattleMultiplayerWeaponSlotMatrixPalette(characters)
                : BuildCoopTestBattleXmlWeaponSlotMatrixPalette(xmlSeeds);
            int shieldBannerCases = CoopTestBattleOptions.CurrentRosterMode == CoopTestBattleOptions.RosterMode.ShieldBanners
                ? GetCoopTestBattleShieldBannerCaseCount()
                : 0;
            int matrixLayouts = CoopTestBattleOptions.IncludeWeaponSlotMatrix
                ? (CoopTestBattleOptions.CurrentRosterMode == CoopTestBattleOptions.RosterMode.CampaignMirrorAll
                    ? CollectSyntheticAllCampaignTroops().Count
                    : CoopTestBattleOptions.CurrentRosterMode == CoopTestBattleOptions.RosterMode.ShieldBanners
                    ? 0
                    : CoopTestBattleOptions.CurrentRosterMode == CoopTestBattleOptions.RosterMode.RoleMatrixStream ||
                      CoopTestBattleOptions.CurrentRosterMode == CoopTestBattleOptions.RosterMode.RoleMatrixStreamMounted
                    ? BuildRoleMatrixStreamLayouts(palette, limit: 0).Count
                    : CoopTestBattleOptions.CurrentRosterMode == CoopTestBattleOptions.RosterMode.FiveModeMatrix
                        ? BuildFiveModeWeaponSlotMatrixLayouts(palette, CoopTestBattleOptions.WeaponSlotMatrixLimit).Count
                        : BuildWeaponSlotMatrixLayouts(palette, CoopTestBattleOptions.WeaponSlotMatrixLimit).Count)
                : 0;
            int unsafeMatrices = CoopTestBattleOptions.CurrentRosterMode == CoopTestBattleOptions.RosterMode.RoleMatrixStream
                ? CoopRoleMatrixStreamBridgeFile.ReadUnsafeMatrixIds().Count
                : 0;
            return "enabled=" + CoopTestBattleOptions.Enabled +
                   " rosterMode=" + CoopTestBattleOptions.FormatRosterMode(CoopTestBattleOptions.CurrentRosterMode) +
                   " mpCharacters=" + characters.Count +
                   " xmlSeeds=" + xmlSeeds.Count +
                   " weaponSlotMatrix=" + matrixLayouts +
                   " shieldBannerCases=" + shieldBannerCases +
                   " roleMatrixUnsafe=" + unsafeMatrices +
                   " " + CoopTestBattleOptions.GetStatusSummary();
        }

        private static int AppendCoopTestBattleWeaponSlotMatrix(BattleSnapshotMessage snapshot)
        {
            if (snapshot == null || !CoopTestBattleOptions.IncludeWeaponSlotMatrix)
                return 0;

            List<BasicCharacterObject> characters = CollectCoopTestBattleMultiplayerCharacters();
            if (characters.Count == 0)
            {
                List<CoopTestBattleMultiplayerSeed> xmlSeeds = CollectCoopTestBattleXmlMultiplayerSeeds();
                if (xmlSeeds.Count == 0)
                {
                    ModLogger.Info("BattleDetector: coop test battle weapon-slot matrix skipped because no MP characters or XML seeds were found.");
                    return 0;
                }

                return AppendCoopTestBattleWeaponSlotMatrixFromXmlSeeds(snapshot, xmlSeeds);
            }

            WeaponSlotMatrixPalette palette = BuildCoopTestBattleMultiplayerWeaponSlotMatrixPalette(characters);
            List<WeaponSlotMatrixLayout> layouts =
                CoopTestBattleOptions.CurrentRosterMode == CoopTestBattleOptions.RosterMode.FiveModeMatrix
                    ? BuildFiveModeWeaponSlotMatrixLayouts(palette, CoopTestBattleOptions.WeaponSlotMatrixLimit)
                    : BuildWeaponSlotMatrixLayouts(palette, CoopTestBattleOptions.WeaponSlotMatrixLimit);
            if (layouts.Count == 0)
            {
                ModLogger.Info("BattleDetector: coop test battle weapon-slot matrix skipped because palette was incomplete.");
                return 0;
            }

            BasicCharacterObject baseCharacter =
                characters.FirstOrDefault(character => character != null && !TryGetBoolProperty(character, "IsMounted")) ??
                characters.FirstOrDefault();
            if (baseCharacter == null)
                return 0;

            string baseOriginalCharacterId = baseCharacter.StringId;
            string baseSpawnTemplateId = baseCharacter.StringId;
            BattleSideSnapshotMessage attackerSide = EnsureCoopTestBattleSide(snapshot, BattleSideEnum.Attacker, "attacker", playerSide: false);
            BattleSideSnapshotMessage defenderSide = EnsureCoopTestBattleSide(snapshot, BattleSideEnum.Defender, "defender", playerSide: false);
            int added = 0;
            for (int i = 0; i < layouts.Count; i++)
            {
                WeaponSlotMatrixLayout layout = layouts[i];
                BattleSideSnapshotMessage targetSide = i % 2 == 0 ? attackerSide : defenderSide;
                if (targetSide == null)
                    continue;

                string partyId = "coop_test_" + targetSide.SideId + "_weapon_slot_matrix";
                BattlePartySnapshotMessage party = EnsureCoopTestBattleParty(
                    targetSide,
                    partyId,
                    "Coop Test Weapon Slot Matrix");
                if (party == null)
                    continue;

                TroopStackInfo troop = BuildCoopTestBattleWeaponSlotMatrixTroop(
                    layout,
                    targetSide,
                    partyId,
                    baseCharacter,
                    baseOriginalCharacterId,
                    baseSpawnTemplateId,
                    palette,
                    i);
                party.Troops.Add(troop);
                targetSide.Troops.Add(troop);
                targetSide.MissionReadyEntryOrder.Add(troop.EntryId);
                party.TotalManCount++;
                targetSide.TotalManCount++;
                added++;
            }

            return added;
        }

        private static int AppendCoopTestBattleWeaponSlotMatrixFromXmlSeeds(
            BattleSnapshotMessage snapshot,
            List<CoopTestBattleMultiplayerSeed> seeds)
        {
            if (snapshot == null || seeds == null || seeds.Count == 0)
                return 0;

            WeaponSlotMatrixPalette palette = BuildCoopTestBattleXmlWeaponSlotMatrixPalette(seeds);
            List<WeaponSlotMatrixLayout> layouts =
                CoopTestBattleOptions.CurrentRosterMode == CoopTestBattleOptions.RosterMode.FiveModeMatrix
                    ? BuildFiveModeWeaponSlotMatrixLayouts(palette, CoopTestBattleOptions.WeaponSlotMatrixLimit)
                    : BuildWeaponSlotMatrixLayouts(palette, CoopTestBattleOptions.WeaponSlotMatrixLimit);
            if (layouts.Count == 0)
            {
                ModLogger.Info("BattleDetector: coop test battle XML weapon-slot matrix skipped because palette was incomplete. XmlSeeds=" + seeds.Count + ".");
                return 0;
            }

            CoopTestBattleMultiplayerSeed baseSeed =
                seeds.FirstOrDefault(seed => seed != null && !seed.IsMounted) ??
                seeds.FirstOrDefault(seed => seed != null);
            if (baseSeed == null || string.IsNullOrWhiteSpace(baseSeed.CharacterId))
                return 0;

            BattleSideSnapshotMessage attackerSide = EnsureCoopTestBattleSide(snapshot, BattleSideEnum.Attacker, "attacker", playerSide: false);
            BattleSideSnapshotMessage defenderSide = EnsureCoopTestBattleSide(snapshot, BattleSideEnum.Defender, "defender", playerSide: false);
            int added = 0;
            for (int i = 0; i < layouts.Count; i++)
            {
                WeaponSlotMatrixLayout layout = layouts[i];
                BattleSideSnapshotMessage targetSide = i % 2 == 0 ? attackerSide : defenderSide;
                if (targetSide == null)
                    continue;

                string partyId = "coop_test_" + targetSide.SideId + "_weapon_slot_matrix";
                BattlePartySnapshotMessage party = EnsureCoopTestBattleParty(
                    targetSide,
                    partyId,
                    "Coop Test Weapon Slot Matrix");
                if (party == null)
                    continue;

                TroopStackInfo troop = BuildCoopTestBattleWeaponSlotMatrixTroop(
                    layout,
                    targetSide,
                    partyId,
                    baseSeed,
                    palette,
                    i);
                party.Troops.Add(troop);
                targetSide.Troops.Add(troop);
                targetSide.MissionReadyEntryOrder.Add(troop.EntryId);
                party.TotalManCount++;
                targetSide.TotalManCount++;
                added++;
            }

            ModLogger.Info(
                "BattleDetector: coop test battle weapon-slot matrix built from XML seeds. " +
                "XmlSeeds=" + seeds.Count +
                " MatrixEntries=" + added +
                " BaseSeed=" + baseSeed.CharacterId + ".");
            return added;
        }

        private static int AppendCoopTestBattleRoleMatrixStreamControlEntries(BattleSnapshotMessage snapshot)
        {
            if (snapshot == null)
                return 0;

            List<BasicCharacterObject> characters = CollectCoopTestBattleMultiplayerCharacters();
            List<CoopTestBattleMultiplayerSeed> xmlSeeds = characters.Count == 0
                ? CollectCoopTestBattleXmlMultiplayerSeeds()
                : new List<CoopTestBattleMultiplayerSeed>();
            bool mountedStream = CoopTestBattleOptions.CurrentRosterMode == CoopTestBattleOptions.RosterMode.RoleMatrixStreamMounted;
            BasicCharacterObject baseCharacter = mountedStream
                ? characters.FirstOrDefault(character => character != null && IsMountedCharacter(character)) ??
                  characters.FirstOrDefault(character => character != null)
                : characters.FirstOrDefault(character => character != null && !IsMountedCharacter(character)) ??
                  characters.FirstOrDefault(character => character != null);
            CoopTestBattleMultiplayerSeed baseSeed = mountedStream
                ? xmlSeeds.FirstOrDefault(seed => seed != null && seed.IsMounted) ??
                  xmlSeeds.FirstOrDefault(seed => seed != null)
                : xmlSeeds.FirstOrDefault(seed => seed != null && !seed.IsMounted) ??
                  xmlSeeds.FirstOrDefault(seed => seed != null);
            if (baseCharacter == null && baseSeed == null)
            {
                ModLogger.Info("BattleDetector: role-matrix stream control roster skipped because no MP character or XML seed was found.");
                return 0;
            }

            BattleSideSnapshotMessage attackerSide = EnsureCoopTestBattleSide(snapshot, BattleSideEnum.Attacker, "attacker", playerSide: false);
            BattleSideSnapshotMessage defenderSide = EnsureCoopTestBattleSide(snapshot, BattleSideEnum.Defender, "defender", playerSide: false);
            int added = 0;
            added += AppendCoopTestBattleRoleMatrixStreamControlEntry(attackerSide, baseCharacter, baseSeed);
            added += AppendCoopTestBattleRoleMatrixStreamControlEntry(defenderSide, baseCharacter, baseSeed);
            ModLogger.Info(
                "BattleDetector: role-matrix stream control roster built. " +
                "ControlEntries=" + added +
                " LogicalMatrices=" + CoopRoleMatrixStreamLogicalMatrixCount +
                " Mounted=" + mountedStream +
                " ActiveLimit=" + CoopTestBattleOptions.RoleMatrixStreamActiveLimit +
                " WaveLifetime=" + CoopTestBattleOptions.RoleMatrixStreamWaveLifetimeSeconds.ToString("0.###", CultureInfo.InvariantCulture) + ".");
            return added;
        }

        private static int AppendCoopTestBattleRoleMatrixStreamControlEntry(
            BattleSideSnapshotMessage side,
            BasicCharacterObject baseCharacter,
            CoopTestBattleMultiplayerSeed baseSeed)
        {
            if (side == null || (baseCharacter == null && baseSeed == null))
                return 0;

            string partyId = "coop_test_" + side.SideId + "_role_matrix_stream_control";
            BattlePartySnapshotMessage party = EnsureCoopTestBattleParty(
                side,
                partyId,
                "Coop Test Role Matrix Stream Control");
            if (party == null)
                return 0;

            TroopStackInfo troop;
            if (baseCharacter != null)
            {
                string baseCharacterId = baseCharacter.StringId;
                troop = new TroopStackInfo
                {
                    EntryId = (side.SideId ?? "side") + "|" + partyId + "|role_matrix_stream_control",
                    SideId = side.SideId,
                    PartyId = partyId,
                    CharacterId = baseCharacterId,
                    OriginalCharacterId = baseCharacterId,
                    SpawnTemplateId = baseCharacterId,
                    TroopName = "Coop Role Matrix Control",
                    CultureId = !string.IsNullOrWhiteSpace(side.CultureId)
                        ? side.CultureId
                        : CanonicalizeSnapshotCultureId(TryGetCultureId(baseCharacter)),
                    Tier = Math.Max(1, TryGetIntProperty(baseCharacter, "Tier")),
                    IsMounted = IsMountedCharacter(baseCharacter),
                    IsRanged = TryGetCharacterIsRanged(baseCharacter),
                    HasShield = TryGetCharacterHasShield(baseCharacter),
                    HasThrown = TryGetCharacterHasThrown(baseCharacter),
                    IsHero = false,
                    Count = 1,
                    WoundedCount = 0
                };
                ApplyCombatEquipmentSnapshot(troop, baseCharacter);
                ApplyCombatProfileSnapshot(troop, baseCharacter);
            }
            else
            {
                string seedCharacterId = baseSeed.CharacterId ?? "mp_coop_light_infantry_empire_troop";
                troop = new TroopStackInfo
                {
                    EntryId = (side.SideId ?? "side") + "|" + partyId + "|role_matrix_stream_control",
                    SideId = side.SideId,
                    PartyId = partyId,
                    CharacterId = seedCharacterId,
                    OriginalCharacterId = seedCharacterId,
                    SpawnTemplateId = seedCharacterId,
                    TroopName = "Coop Role Matrix Control",
                    CultureId = !string.IsNullOrWhiteSpace(side.CultureId)
                        ? side.CultureId
                        : CanonicalizeSnapshotCultureId(baseSeed.CultureId),
                    Tier = Math.Max(1, baseSeed.Tier),
                    IsMounted = baseSeed.IsMounted,
                    IsRanged = baseSeed.IsRanged,
                    HasShield = baseSeed.HasShield,
                    HasThrown = baseSeed.HasThrown,
                    IsHero = false,
                    Count = 1,
                    WoundedCount = 0
                };
                if (baseSeed.ArmorSeed != null)
                    ApplyCombatEquipmentSnapshot(troop, baseSeed.ArmorSeed);
                ApplyCoopTestBattleXmlSeedCombatProfile(troop, baseSeed);
            }

            party.Troops.Add(troop);
            side.Troops.Add(troop);
            side.MissionReadyEntryOrder.Add(troop.EntryId);
            party.TotalManCount++;
            side.TotalManCount++;
            return 1;
        }

        private static BattleSideSnapshotMessage EnsureCoopTestBattleSide(
            BattleSnapshotMessage snapshot,
            BattleSideEnum side,
            string sideId,
            bool playerSide)
        {
            if (snapshot?.Sides == null)
                return null;

            BattleSideSnapshotMessage existing = snapshot.Sides.FirstOrDefault(candidate =>
                candidate != null &&
                (string.Equals(candidate.SideText, side.ToString(), StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(candidate.SideId, sideId, StringComparison.OrdinalIgnoreCase)));
            if (existing != null)
                return existing;

            var created = new BattleSideSnapshotMessage
            {
                SideId = sideId,
                SideText = side.ToString(),
                IsPlayerSide = playerSide
            };
            ApplyResolvedSideAppearance(created, null, "coop-test-battle");
            CanonicalizeSnapshotSideCulture(created);
            snapshot.Sides.Add(created);
            return created;
        }

        private static BattlePartySnapshotMessage EnsureCoopTestBattleParty(
            BattleSideSnapshotMessage side,
            string partyId,
            string partyName)
        {
            if (side == null || string.IsNullOrWhiteSpace(partyId))
                return null;

            BattlePartySnapshotMessage existing = side.Parties.FirstOrDefault(candidate =>
                candidate != null &&
                string.Equals(candidate.PartyId, partyId, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
                return existing;

            var created = new BattlePartySnapshotMessage
            {
                PartyId = partyId,
                PartyName = partyName,
                IsMainParty = false
            };
            side.Parties.Add(created);
            return created;
        }

        private static BasicCharacterObject ResolveCoopTestBattleShieldBannerBaseCharacter()
        {
            try
            {
                BasicCharacterObject direct = MBObjectManager.Instance?.GetObject<BasicCharacterObject>(CoopShieldBannersBaseCharacterId);
                if (direct != null)
                    return direct;
            }
            catch
            {
            }

            List<BasicCharacterObject> characters = CollectCoopTestBattleMultiplayerCharacters();
            return characters.FirstOrDefault(character =>
                       character != null &&
                       string.Equals(character.StringId, CoopShieldBannersBaseCharacterId, StringComparison.OrdinalIgnoreCase)) ??
                   characters.FirstOrDefault(character => character != null && !IsMountedCharacter(character)) ??
                   characters.FirstOrDefault(character => character != null);
        }

        private static void ApplyCoopTestBattleShieldBannerAppearance(
            BattleSideSnapshotMessage side,
            BattleSideEnum sideEnum,
            BattleSideAppearanceSnapshot liveAppearance)
        {
            if (side == null)
                return;

            if (liveAppearance?.HasAnyData == true)
            {
                side.CultureId = liveAppearance.CultureId ?? side.CultureId;
                side.Color = liveAppearance.Color;
                side.Color2 = liveAppearance.Color2;
                side.BannerCode = liveAppearance.BannerCode ?? side.BannerCode;
                side.AppearanceSource = liveAppearance.Source ?? "coop-test-shield-banners-live-side";
                ApplyCoopTestBattleShieldBannerFallbackAppearance(side, sideEnum, true);
                CanonicalizeSnapshotSideCulture(side);
                return;
            }

            ApplyCoopTestBattleShieldBannerFallbackAppearance(side, sideEnum, false);
            CanonicalizeSnapshotSideCulture(side);
        }

        private static void ApplyCoopTestBattleShieldBannerFallbackAppearance(
            BattleSideSnapshotMessage side,
            BattleSideEnum sideEnum,
            bool fillMissingOnly)
        {
            if (side == null)
                return;

            if (sideEnum == BattleSideEnum.Attacker)
            {
                if (!fillMissingOnly || string.IsNullOrWhiteSpace(side.CultureId))
                    side.CultureId = "empire";
                if (!fillMissingOnly || side.Color == 0u)
                    side.Color = CoopShieldBannersAttackerColor;
                if (!fillMissingOnly || side.Color2 == 0u)
                    side.Color2 = CoopShieldBannersAttackerColor2;
                if (!fillMissingOnly || string.IsNullOrWhiteSpace(side.BannerCode))
                    side.BannerCode = CoopShieldBannersAttackerBannerCode;
            }
            else
            {
                if (!fillMissingOnly || string.IsNullOrWhiteSpace(side.CultureId))
                    side.CultureId = "aserai";
                if (!fillMissingOnly || side.Color == 0u)
                    side.Color = CoopShieldBannersDefenderColor;
                if (!fillMissingOnly || side.Color2 == 0u)
                    side.Color2 = CoopShieldBannersDefenderColor2;
                if (!fillMissingOnly || string.IsNullOrWhiteSpace(side.BannerCode))
                    side.BannerCode = CoopShieldBannersDefenderBannerCode;
            }

            if (!fillMissingOnly || string.IsNullOrWhiteSpace(side.AppearanceSource))
                side.AppearanceSource = fillMissingOnly
                    ? "coop-test-shield-banners-live-side-with-fallback"
                    : "coop-test-shield-banners-fixed";
        }

        private static BattleSideAppearanceSnapshot TryResolveCoopTestBattleLiveSideAppearance(
            BattleSideEnum sideEnum,
            BattleSideSnapshotMessage sideSnapshot)
        {
            try
            {
                object battle = TryGetCurrentBattleObject();
                if (battle == null)
                    return null;

                string propertyName = sideEnum == BattleSideEnum.Attacker
                    ? "AttackerSide"
                    : "DefenderSide";
                object sideCarrier = TryGetPropertyValue(battle, propertyName);
                BattleSideAppearanceSnapshot appearance = ResolveSideAppearanceSnapshot(
                    sideCarrier,
                    sideSnapshot,
                    "coop-test-shield-banners-live-side");
                return appearance?.HasAnyData == true ? appearance : null;
            }
            catch (Exception ex)
            {
                ModLogger.Info(
                    "BattleDetector: failed to resolve coop test shield banner live side appearance for " +
                    sideEnum + ": " + ex.Message);
                return null;
            }
        }

        private static int AppendCoopTestBattleShieldBannerParty(
            BattleSideSnapshotMessage side,
            string partyId,
            string partyName,
            CoopTestBattleShieldBannerCase[] shieldCases,
            BasicCharacterObject baseCharacter)
        {
            if (side == null || shieldCases == null || shieldCases.Length == 0)
                return 0;

            BattlePartySnapshotMessage party = EnsureCoopTestBattleParty(side, partyId, partyName);
            if (party == null)
                return 0;

            int added = 0;
            for (int i = 0; i < shieldCases.Length; i++)
            {
                CoopTestBattleShieldBannerCase shieldCase = shieldCases[i];
                if (shieldCase == null || string.IsNullOrWhiteSpace(shieldCase.ShieldId))
                    continue;

                TroopStackInfo troop = BuildCoopTestBattleShieldBannerTroop(
                    side,
                    partyId,
                    baseCharacter,
                    shieldCase,
                    i);
                party.Troops.Add(troop);
                side.Troops.Add(troop);
                side.MissionReadyEntryOrder.Add(troop.EntryId);
                party.TotalManCount++;
                side.TotalManCount++;
                added++;
            }

            return added;
        }

        private static TroopStackInfo BuildCoopTestBattleShieldBannerTroop(
            BattleSideSnapshotMessage side,
            string partyId,
            BasicCharacterObject baseCharacter,
            CoopTestBattleShieldBannerCase shieldCase,
            int caseIndex)
        {
            string characterId = baseCharacter?.StringId ?? CoopShieldBannersBaseCharacterId;
            string caseToken = NormalizeHeroIdentityToken(shieldCase?.CaseId) ?? "shield_banner";
            var troop = new TroopStackInfo
            {
                EntryId = (side?.SideId ?? "side") + "|" + partyId + "|shield_banner|" + (caseIndex + 1) + "|" + caseToken,
                SideId = side?.SideId,
                PartyId = partyId,
                CharacterId = characterId,
                OriginalCharacterId = characterId,
                CampaignFormationClass = "Infantry",
                SpawnTemplateId = characterId,
                TroopName = "Coop Banner " + (shieldCase?.Label ?? "Shield"),
                CultureId = CanonicalizeSnapshotCultureId(shieldCase?.CultureId ?? side?.CultureId),
                Tier = Math.Max(1, baseCharacter != null ? TryGetIntProperty(baseCharacter, "Tier") : 25),
                IsMounted = false,
                IsRanged = false,
                HasShield = true,
                HasThrown = false,
                IsHero = false,
                Count = 1,
                WoundedCount = 0
            };

            if (baseCharacter != null)
            {
                ApplyCombatEquipmentSnapshot(troop, baseCharacter);
                ApplyCombatProfileSnapshot(troop, baseCharacter);
            }
            else
            {
                ApplyCoopTestBattleXmlSeedCombatProfile(troop, null);
            }

            troop.CombatItem0Id = CoopShieldBannersWeaponId;
            troop.CombatItem0Amount = null;
            troop.CombatItem0CraftedWeaponKey = null;
            troop.CombatItem0ModifierId = null;
            troop.CombatItem1Id = shieldCase?.ShieldId;
            troop.CombatItem1Amount = null;
            troop.CombatItem1CraftedWeaponKey = null;
            troop.CombatItem1ModifierId = null;
            troop.CombatItem2Id = null;
            troop.CombatItem2Amount = null;
            troop.CombatItem2CraftedWeaponKey = null;
            troop.CombatItem2ModifierId = null;
            troop.CombatItem3Id = null;
            troop.CombatItem3Amount = null;
            troop.CombatItem3CraftedWeaponKey = null;
            troop.CombatItem3ModifierId = null;
            troop.CombatHorseId = null;
            troop.CombatHorseHarnessId = null;
            return troop;
        }

        private static int GetCoopTestBattleShieldBannerCaseCount()
        {
            return (CoopShieldBannerAttackerCases?.Length ?? 0) + (CoopShieldBannerDefenderCases?.Length ?? 0);
        }

        private static TroopStackInfo BuildCoopTestBattleWeaponSlotMatrixTroop(
            WeaponSlotMatrixLayout layout,
            BattleSideSnapshotMessage side,
            string partyId,
            BasicCharacterObject baseCharacter,
            string baseOriginalCharacterId,
            string baseSpawnTemplateId,
            WeaponSlotMatrixPalette palette,
            int layoutIndex)
        {
            var troop = new TroopStackInfo
            {
                EntryId = (side?.SideId ?? "side") + "|" + partyId + "|weapon_slot_matrix|" + (layoutIndex + 1) + "|" + NormalizeHeroIdentityToken(layout?.Name ?? "layout"),
                SideId = side?.SideId,
                PartyId = partyId,
                CharacterId = baseSpawnTemplateId,
                OriginalCharacterId = baseOriginalCharacterId,
                SpawnTemplateId = baseSpawnTemplateId,
                TroopName = "Coop Test " + (layout?.Name ?? "weapon_slot_matrix"),
                CultureId = side != null && !string.IsNullOrWhiteSpace(side.CultureId)
                    ? side.CultureId
                    : CanonicalizeSnapshotCultureId(TryGetCultureId(baseCharacter)),
                Tier = TryGetIntProperty(baseCharacter, "Tier"),
                IsMounted = layout?.IsMounted == true,
                IsRanged = layout?.IsRanged == true,
                HasShield = layout?.HasShield == true,
                HasThrown = layout?.HasThrown == true,
                IsHero = false,
                Count = 1,
                WoundedCount = 0
            };

            if (palette?.ArmorSeed != null)
                ApplyCombatEquipmentSnapshot(troop, palette.ArmorSeed);
            else
                ApplyCombatEquipmentSnapshot(troop, baseCharacter);

            string[] itemIds = layout?.ItemIds ?? new string[4];
            troop.CombatItem0Id = itemIds.Length > 0 ? itemIds[0] : null;
            troop.CombatItem1Id = itemIds.Length > 1 ? itemIds[1] : null;
            troop.CombatItem2Id = itemIds.Length > 2 ? itemIds[2] : null;
            troop.CombatItem3Id = itemIds.Length > 3 ? itemIds[3] : null;
            if (layout?.IsMounted == true)
            {
                troop.CombatHorseId = palette?.HorseId;
                troop.CombatHorseHarnessId = palette?.HorseHarnessId;
            }
            else
            {
                troop.CombatHorseId = null;
                troop.CombatHorseHarnessId = null;
            }

            ApplyCombatProfileSnapshot(troop, baseCharacter);
            return troop;
        }

        private static TroopStackInfo BuildCoopTestBattleWeaponSlotMatrixTroop(
            WeaponSlotMatrixLayout layout,
            BattleSideSnapshotMessage side,
            string partyId,
            CoopTestBattleMultiplayerSeed seed,
            WeaponSlotMatrixPalette palette,
            int layoutIndex)
        {
            string seedCharacterId = seed?.CharacterId ?? "mp_coop_light_infantry_empire_troop";
            var troop = new TroopStackInfo
            {
                EntryId = (side?.SideId ?? "side") + "|" + partyId + "|weapon_slot_matrix|" + (layoutIndex + 1) + "|" + NormalizeHeroIdentityToken(layout?.Name ?? "layout"),
                SideId = side?.SideId,
                PartyId = partyId,
                CharacterId = seedCharacterId,
                OriginalCharacterId = seedCharacterId,
                SpawnTemplateId = seedCharacterId,
                TroopName = "Coop Test " + (layout?.Name ?? "weapon_slot_matrix"),
                CultureId = side != null && !string.IsNullOrWhiteSpace(side.CultureId)
                    ? side.CultureId
                    : CanonicalizeSnapshotCultureId(seed?.CultureId),
                Tier = Math.Max(1, seed?.Tier ?? 1),
                IsMounted = layout?.IsMounted == true,
                IsRanged = layout?.IsRanged == true,
                HasShield = layout?.HasShield == true,
                HasThrown = layout?.HasThrown == true,
                IsHero = false,
                Count = 1,
                WoundedCount = 0
            };

            if (palette?.ArmorSeed != null)
                ApplyCombatEquipmentSnapshot(troop, palette.ArmorSeed);
            else if (seed?.ArmorSeed != null)
                ApplyCombatEquipmentSnapshot(troop, seed.ArmorSeed);

            string[] itemIds = layout?.ItemIds ?? new string[4];
            troop.CombatItem0Id = itemIds.Length > 0 ? itemIds[0] : null;
            troop.CombatItem1Id = itemIds.Length > 1 ? itemIds[1] : null;
            troop.CombatItem2Id = itemIds.Length > 2 ? itemIds[2] : null;
            troop.CombatItem3Id = itemIds.Length > 3 ? itemIds[3] : null;
            if (layout?.IsMounted == true)
            {
                troop.CombatHorseId = palette?.HorseId;
                troop.CombatHorseHarnessId = palette?.HorseHarnessId;
            }
            else
            {
                troop.CombatHorseId = null;
                troop.CombatHorseHarnessId = null;
            }

            ApplyCoopTestBattleXmlSeedCombatProfile(troop, seed);
            return troop;
        }

        private static void ApplyCoopTestBattleXmlSeedCombatProfile(
            TroopStackInfo troop,
            CoopTestBattleMultiplayerSeed seed)
        {
            if (troop == null)
                return;

            troop.SkillOneHanded = Math.Max(0, seed?.SkillOneHanded ?? 80);
            troop.SkillTwoHanded = Math.Max(0, seed?.SkillTwoHanded ?? 60);
            troop.SkillPolearm = Math.Max(0, seed?.SkillPolearm ?? 80);
            troop.SkillBow = Math.Max(0, seed?.SkillBow ?? 40);
            troop.SkillCrossbow = Math.Max(0, seed?.SkillCrossbow ?? 40);
            troop.SkillThrowing = Math.Max(0, seed?.SkillThrowing ?? 50);
            troop.SkillRiding = Math.Max(0, seed?.SkillRiding ?? (troop.IsMounted ? 120 : 40));
            troop.SkillAthletics = Math.Max(0, seed?.SkillAthletics ?? 80);
            troop.SkillRoguery = Math.Max(0, seed?.SkillRoguery ?? 0);
            BackfillDerivedCombatAttributes(troop);
            troop.BaseHitPoints = 100;
            troop.PerkIds = new List<string>();
        }

        private static WeaponSlotMatrixPalette BuildWeaponSlotMatrixPalette(List<BasicCharacterObject> characters)
        {
            var palette = new WeaponSlotMatrixPalette();
            if (characters == null)
                return palette;

            foreach (BasicCharacterObject character in characters)
            {
                if (character == null)
                    continue;

                foreach (object equipment in EnumerateCharacterEquipments(character))
                {
                    if (equipment == null)
                        continue;

                    if (palette.ArmorSeed == null && !TryGetBoolProperty(equipment, "IsCivilian"))
                        palette.ArmorSeed = BuildCombatEquipmentVariantSnapshot(equipment);

                    TrySetPaletteHorseItems(palette, equipment);
                    for (EquipmentIndex slot = EquipmentIndex.Weapon0; slot <= EquipmentIndex.Weapon3; slot++)
                    {
                        string itemId = TryGetEquipmentSlotItemId(equipment, slot);
                        TrySetPaletteWeaponItem(palette, itemId);
                    }
                }
            }

            return palette;
        }

        private static WeaponSlotMatrixPalette BuildCoopTestBattleMultiplayerWeaponSlotMatrixPalette(List<BasicCharacterObject> characters)
        {
            WeaponSlotMatrixPalette palette = BuildWeaponSlotMatrixPalette(characters);
            TryFillWeaponSlotMatrixPaletteFromMultiplayerItems(palette);
            EnsureCoopTestBattleFallbackPaletteItems(palette);
            return palette;
        }

        private static WeaponSlotMatrixPalette BuildCoopTestBattleXmlWeaponSlotMatrixPalette(List<CoopTestBattleMultiplayerSeed> seeds)
        {
            var palette = new WeaponSlotMatrixPalette();
            if (seeds != null)
            {
                foreach (CoopTestBattleMultiplayerSeed seed in seeds)
                {
                    if (seed == null)
                        continue;

                    foreach (CombatEquipmentVariantSnapshot variant in seed.EquipmentVariants ?? new List<CombatEquipmentVariantSnapshot>())
                        TryAddCoopTestBattleXmlEquipmentVariantToPalette(palette, variant);
                }
            }

            TryFillWeaponSlotMatrixPaletteFromXmlClassDivisions(palette);
            TryFillWeaponSlotMatrixPaletteFromMultiplayerItems(palette);
            EnsureCoopTestBattleFallbackPaletteItems(palette);
            return palette;
        }

        private static void TryAddCoopTestBattleXmlEquipmentVariantToPalette(
            WeaponSlotMatrixPalette palette,
            CombatEquipmentVariantSnapshot variant)
        {
            if (palette == null || variant == null)
                return;

            if (palette.ArmorSeed == null)
                palette.ArmorSeed = variant;

            if (string.IsNullOrWhiteSpace(palette.HorseId))
                palette.HorseId = variant.CombatHorseId;

            if (string.IsNullOrWhiteSpace(palette.HorseHarnessId))
                palette.HorseHarnessId = variant.CombatHorseHarnessId;

            foreach (string itemId in EnumerateWeaponSlotItemIds(variant))
                TrySetPaletteWeaponItem(palette, itemId);
        }

        private static void TryFillWeaponSlotMatrixPaletteFromXmlClassDivisions(WeaponSlotMatrixPalette palette)
        {
            if (palette == null)
                return;

            foreach (string xmlPath in ResolveCoopTestBattleMultiplayerClassDivisionXmlPaths())
            {
                if (string.IsNullOrWhiteSpace(xmlPath) || !System.IO.File.Exists(xmlPath))
                    continue;

                try
                {
                    var document = new System.Xml.XmlDocument();
                    document.Load(xmlPath);
                    System.Xml.XmlNodeList itemNodes = document.SelectNodes("//*[@item]");
                    if (itemNodes == null)
                        continue;

                    int scanned = 0;
                    foreach (System.Xml.XmlNode itemNode in itemNodes)
                    {
                        string itemId = NormalizeXmlObjectId(TryGetXmlAttribute(itemNode, "item"));
                        if (string.IsNullOrWhiteSpace(itemId) || !IsCoopTestBattleMultiplayerId(itemId))
                            continue;

                        string slot = TryGetXmlAttribute(itemNode, "slot") ?? string.Empty;
                        if (slot.Equals("Horse", StringComparison.OrdinalIgnoreCase))
                        {
                            palette.HorseId = SetIfEmpty(palette.HorseId, itemId);
                        }
                        else if (slot.Equals("HorseHarness", StringComparison.OrdinalIgnoreCase))
                        {
                            palette.HorseHarnessId = SetIfEmpty(palette.HorseHarnessId, itemId);
                        }
                        else
                        {
                            TrySetPaletteWeaponItem(palette, itemId);
                        }

                        scanned++;
                    }

                    ModLogger.Info(
                        "BattleDetector: scanned coop test battle MP class XML items. " +
                        "Path=" + xmlPath +
                        " Items=" + scanned + ".");
                }
                catch (Exception ex)
                {
                    ModLogger.Info("BattleDetector: failed to scan MP class XML items from " + xmlPath + ": " + ex.Message);
                }
            }
        }

        private static void TryFillWeaponSlotMatrixPaletteFromMultiplayerItems(WeaponSlotMatrixPalette palette)
        {
            if (palette == null || MBObjectManager.Instance == null)
                return;

            try
            {
                MethodInfo getObjectTypeList = typeof(MBObjectManager).GetMethods(BindingFlags.Public | BindingFlags.Instance)
                    .FirstOrDefault(method =>
                        string.Equals(method.Name, "GetObjectTypeList", StringComparison.Ordinal) &&
                        method.IsGenericMethodDefinition &&
                        method.GetParameters().Length == 0);
                if (getObjectTypeList == null)
                    return;

                object objectList = getObjectTypeList.MakeGenericMethod(typeof(ItemObject)).Invoke(MBObjectManager.Instance, null);
                if (!(objectList is System.Collections.IEnumerable enumerable))
                    return;

                foreach (object itemObject in enumerable)
                {
                    if (!(itemObject is ItemObject item) || !IsCoopTestBattleMultiplayerId(item.StringId))
                        continue;

                    TrySetPaletteWeaponItem(palette, item.StringId);
                }
            }
            catch (Exception ex)
            {
                ModLogger.Info("BattleDetector: failed to scan MP items for coop test battle weapon-slot matrix: " + ex.Message);
            }
        }

        private static void EnsureCoopTestBattleFallbackPaletteItems(WeaponSlotMatrixPalette palette)
        {
            if (palette == null)
                return;

            if (string.IsNullOrWhiteSpace(palette.BastardId) &&
                IsCoopTestBattleXmlItemIdAvailable(CoopRoleMatrixStreamTestBastardSwordId))
            {
                palette.BastardId = CoopRoleMatrixStreamTestBastardSwordId;
            }
        }

        private static bool IsCoopTestBattleXmlItemIdAvailable(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId))
                return false;

            if (TryResolveItemObject(itemId) != null)
                return true;

            string normalizedItemId = NormalizeXmlObjectId(itemId) ?? itemId.Trim();
            foreach (string xmlPath in ResolveCoopTestBattleMultiplayerItemXmlPaths())
            {
                if (string.IsNullOrWhiteSpace(xmlPath) || !System.IO.File.Exists(xmlPath))
                    continue;

                try
                {
                    var document = new System.Xml.XmlDocument();
                    document.Load(xmlPath);
                    System.Xml.XmlNode node = document.SelectSingleNode("//*[@id='" + normalizedItemId + "']");
                    if (node != null)
                        return true;
                }
                catch
                {
                }
            }

            return false;
        }

        private static void TrySetPaletteHorseItems(WeaponSlotMatrixPalette palette, object equipment)
        {
            if (palette == null || equipment == null)
                return;

            if (string.IsNullOrWhiteSpace(palette.HorseId))
                palette.HorseId = TryGetEquipmentSlotItemId(equipment, EquipmentIndex.Horse);

            if (string.IsNullOrWhiteSpace(palette.HorseHarnessId))
                palette.HorseHarnessId = TryGetEquipmentSlotItemId(equipment, EquipmentIndex.HorseHarness);
        }

        private static bool IsMountedCharacter(BasicCharacterObject character)
        {
            if (character == null)
                return false;

            foreach (object equipment in EnumerateCharacterEquipments(character))
            {
                if (!string.IsNullOrWhiteSpace(TryGetEquipmentSlotItemId(equipment, EquipmentIndex.Horse)))
                    return true;
            }

            return false;
        }

        private static void TrySetPaletteWeaponItem(WeaponSlotMatrixPalette palette, string itemId)
        {
            if (palette == null || string.IsNullOrWhiteSpace(itemId))
                return;

            ItemObject item = TryResolveItemObject(itemId);
            if (TryAddPaletteFiveModeWeaponItem(palette, item, itemId))
                return;

            WeaponComponentData primaryWeapon = item?.PrimaryWeapon;
            string weaponClass = primaryWeapon?.WeaponClass.ToString() ?? string.Empty;
            if (primaryWeapon != null && primaryWeapon.IsShield)
            {
                palette.ShieldId = SetIfEmpty(palette.ShieldId, itemId);
                return;
            }

            if (weaponClass.IndexOf("Arrow", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                palette.ArrowId = SetIfEmpty(palette.ArrowId, itemId);
                return;
            }

            if (weaponClass.IndexOf("Bolt", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                palette.BoltId = SetIfEmpty(palette.BoltId, itemId);
                return;
            }

            if (weaponClass.IndexOf("Crossbow", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                palette.CrossbowId = SetIfEmpty(palette.CrossbowId, itemId);
                return;
            }

            if (weaponClass.IndexOf("Bow", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                palette.BowId = SetIfEmpty(palette.BowId, itemId);
                return;
            }

            if (weaponClass.IndexOf("Javelin", StringComparison.OrdinalIgnoreCase) >= 0 ||
                weaponClass.IndexOf("Throwing", StringComparison.OrdinalIgnoreCase) >= 0 ||
                weaponClass.IndexOf("Stone", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                palette.ThrowingId = SetIfEmpty(palette.ThrowingId, itemId);
                return;
            }

            if (IsBastardSwordItem(item, itemId))
            {
                palette.BastardId = SetIfEmpty(palette.BastardId, itemId);
                return;
            }

            if (weaponClass.IndexOf("Polearm", StringComparison.OrdinalIgnoreCase) >= 0 ||
                weaponClass.IndexOf("Spear", StringComparison.OrdinalIgnoreCase) >= 0 ||
                weaponClass.IndexOf("Pike", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                palette.PolearmId = SetIfEmpty(palette.PolearmId, itemId);
                return;
            }

            if (weaponClass.IndexOf("TwoHanded", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                palette.TwoHandedId = SetIfEmpty(palette.TwoHandedId, itemId);
                return;
            }

            if (primaryWeapon != null)
            {
                palette.OneHandedId = SetIfEmpty(palette.OneHandedId, itemId);
                return;
            }

            TrySetPaletteWeaponItemFromIdHeuristics(palette, itemId);
        }

        private static bool TryAddPaletteFiveModeWeaponItem(
            WeaponSlotMatrixPalette palette,
            ItemObject item,
            string itemId)
        {
            if (palette == null || string.IsNullOrWhiteSpace(itemId))
                return false;

            int usageCount = TryGetWeaponUsageCount(item);
            string craftingTemplate = TryGetCoopTestBattleXmlItemCraftingTemplate(itemId);
            if (usageCount <= 4 && !IsFiveModeWeaponCraftingTemplate(craftingTemplate))
                return false;

            if (!palette.FiveModeWeaponIds.Any(existing => string.Equals(existing, itemId, StringComparison.OrdinalIgnoreCase)))
                palette.FiveModeWeaponIds.Add(itemId);

            return true;
        }

        private static bool IsFiveModeWeaponCraftingTemplate(string craftingTemplate)
        {
            return string.Equals(craftingTemplate, "TwoHandedPolearm", StringComparison.OrdinalIgnoreCase);
        }

        private static string TryGetCoopTestBattleXmlItemCraftingTemplate(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId))
                return null;

            Dictionary<string, string> templates = GetCoopTestBattleXmlItemCraftingTemplates();
            if (templates == null || templates.Count == 0)
                return null;

            string normalizedItemId = NormalizeXmlObjectId(itemId);
            if (string.IsNullOrWhiteSpace(normalizedItemId))
                normalizedItemId = itemId.Trim();

            return templates.TryGetValue(normalizedItemId, out string craftingTemplate)
                ? craftingTemplate
                : null;
        }

        private static Dictionary<string, string> GetCoopTestBattleXmlItemCraftingTemplates()
        {
            lock (CoopTestBattleXmlItemTemplateCacheLock)
            {
                if (_cachedCoopTestBattleXmlItemCraftingTemplatesLoaded)
                    return _cachedCoopTestBattleXmlItemCraftingTemplates;

                var templates = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (string xmlPath in ResolveCoopTestBattleMultiplayerItemXmlPaths())
                    LoadCoopTestBattleMultiplayerItemCraftingTemplatesXml(xmlPath, templates);

                _cachedCoopTestBattleXmlItemCraftingTemplates = templates;
                _cachedCoopTestBattleXmlItemCraftingTemplatesLoaded = true;

                List<string> fiveModeSamples = templates
                    .Where(pair => IsFiveModeWeaponCraftingTemplate(pair.Value))
                    .Select(pair => pair.Key)
                    .OrderBy(itemId => itemId, StringComparer.OrdinalIgnoreCase)
                    .Take(12)
                    .ToList();
                ModLogger.Info(
                    "BattleDetector: coop test battle XML item crafting-template cache loaded. " +
                    "Items=" + templates.Count +
                    " FiveModeTemplateItems=" + templates.Count(pair => IsFiveModeWeaponCraftingTemplate(pair.Value)) +
                    " Sample=[" + string.Join(", ", fiveModeSamples) + "].");

                return _cachedCoopTestBattleXmlItemCraftingTemplates;
            }
        }

        private static void LoadCoopTestBattleMultiplayerItemCraftingTemplatesXml(
            string xmlPath,
            Dictionary<string, string> templates)
        {
            if (string.IsNullOrWhiteSpace(xmlPath) || templates == null || !System.IO.File.Exists(xmlPath))
                return;

            try
            {
                var document = new System.Xml.XmlDocument();
                document.Load(xmlPath);
                System.Xml.XmlNodeList itemNodes = document.SelectNodes("//*[@crafting_template]");
                if (itemNodes == null)
                    return;

                int scanned = 0;
                int accepted = 0;
                foreach (System.Xml.XmlNode itemNode in itemNodes)
                {
                    string itemId = NormalizeXmlObjectId(TryGetXmlAttribute(itemNode, "id"));
                    string craftingTemplate = NormalizeXmlObjectId(TryGetXmlAttribute(itemNode, "crafting_template"));
                    if (string.IsNullOrWhiteSpace(itemId) ||
                        string.IsNullOrWhiteSpace(craftingTemplate) ||
                        !IsCoopTestBattleMultiplayerId(itemId))
                    {
                        scanned++;
                        continue;
                    }

                    templates[itemId] = craftingTemplate;
                    scanned++;
                    accepted++;
                }

                ModLogger.Info(
                    "BattleDetector: scanned coop test battle MP item crafting templates. " +
                    "Path=" + xmlPath +
                    " Items=" + scanned +
                    " Accepted=" + accepted + ".");
            }
            catch (Exception ex)
            {
                ModLogger.Info("BattleDetector: failed to scan MP item crafting templates from " + xmlPath + ": " + ex.Message);
            }
        }

        private static int TryGetWeaponUsageCount(ItemObject item)
        {
            try
            {
                return item?.Weapons?.Count ?? 0;
            }
            catch
            {
                return 0;
            }
        }

        private static bool IsBastardSwordItem(ItemObject item, string itemId)
        {
            if (ContainsAnyOrdinal(itemId, "bastard", "long_sword", "longsword"))
                return true;

            bool hasOneHandedSword = false;
            bool hasTwoHandedSword = false;
            try
            {
                if (item?.Weapons != null)
                {
                    foreach (WeaponComponentData weapon in item.Weapons)
                    {
                        string weaponClass = weapon?.WeaponClass.ToString() ?? string.Empty;
                        if (weaponClass.IndexOf("OneHanded", StringComparison.OrdinalIgnoreCase) >= 0 &&
                            weaponClass.IndexOf("Sword", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            hasOneHandedSword = true;
                        }

                        if (weaponClass.IndexOf("TwoHanded", StringComparison.OrdinalIgnoreCase) >= 0 &&
                            weaponClass.IndexOf("Sword", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            hasTwoHandedSword = true;
                        }
                    }
                }
            }
            catch
            {
                return false;
            }

            return hasOneHandedSword && hasTwoHandedSword;
        }

        private static bool TrySetPaletteWeaponItemFromIdHeuristics(WeaponSlotMatrixPalette palette, string itemId)
        {
            if (palette == null || string.IsNullOrWhiteSpace(itemId))
                return false;

            string normalized = itemId.Trim().ToLowerInvariant();
            if (ContainsAnyOrdinal(normalized, "bastard", "long_sword", "longsword"))
            {
                palette.BastardId = SetIfEmpty(palette.BastardId, itemId);
                return true;
            }

            if (ContainsAnyOrdinal(normalized, "shield", "buckler", "targe"))
            {
                palette.ShieldId = SetIfEmpty(palette.ShieldId, itemId);
                return true;
            }

            if (ContainsAnyOrdinal(normalized, "arrow", "arrows"))
            {
                palette.ArrowId = SetIfEmpty(palette.ArrowId, itemId);
                return true;
            }

            if (ContainsAnyOrdinal(normalized, "bolt", "bolts"))
            {
                palette.BoltId = SetIfEmpty(palette.BoltId, itemId);
                return true;
            }

            if (ContainsAnyOrdinal(normalized, "crossbow"))
            {
                palette.CrossbowId = SetIfEmpty(palette.CrossbowId, itemId);
                return true;
            }

            if (ContainsAnyOrdinal(normalized, "bow"))
            {
                palette.BowId = SetIfEmpty(palette.BowId, itemId);
                return true;
            }

            if (LooksLikeThrownWeaponItemId(normalized))
            {
                palette.ThrowingId = SetIfEmpty(palette.ThrowingId, itemId);
                return true;
            }

            if (LooksLikePolearmWeaponItemId(normalized))
            {
                palette.PolearmId = SetIfEmpty(palette.PolearmId, itemId);
                return true;
            }

            if (LooksLikeTwoHandedWeaponItemId(normalized))
            {
                palette.TwoHandedId = SetIfEmpty(palette.TwoHandedId, itemId);
                return true;
            }

            if (LooksLikeOneHandedWeaponItemId(normalized))
            {
                palette.OneHandedId = SetIfEmpty(palette.OneHandedId, itemId);
                return true;
            }

            return false;
        }

        private static bool ContainsAnyOrdinal(string value, params string[] tokens)
        {
            if (string.IsNullOrWhiteSpace(value) || tokens == null)
                return false;

            foreach (string token in tokens)
            {
                if (!string.IsNullOrWhiteSpace(token) &&
                    value.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool LooksLikeThrownWeaponItemId(string normalizedItemId)
        {
            return ContainsAnyOrdinal(
                normalizedItemId,
                "javelin",
                "jarid",
                "throwing",
                "pilum",
                "dart",
                "stone");
        }

        private static bool LooksLikePolearmWeaponItemId(string normalizedItemId)
        {
            return ContainsAnyOrdinal(
                normalizedItemId,
                "spear",
                "polearm",
                "pike",
                "lance",
                "kontos",
                "menavlion",
                "voulge",
                "glaive",
                "pitchfork",
                "scythe");
        }

        private static bool LooksLikeTwoHandedWeaponItemId(string normalizedItemId)
        {
            return ContainsAnyOrdinal(
                normalizedItemId,
                "two_handed",
                "twohanded",
                "_2h",
                "2h_",
                "great_sword",
                "greatsword",
                "falx",
                "rhomphaia",
                "bardiche",
                "maul");
        }

        private static bool LooksLikeOneHandedWeaponItemId(string normalizedItemId)
        {
            return ContainsAnyOrdinal(
                normalizedItemId,
                "sword",
                "spatha",
                "sabre",
                "axe",
                "mace",
                "hammer",
                "pick",
                "knife",
                "dagger",
                "sickle");
        }

        private static string SetIfEmpty(string target, string value)
        {
            return string.IsNullOrWhiteSpace(target) && !string.IsNullOrWhiteSpace(value)
                ? value
                : target;
        }

        private static ItemObject TryResolveItemObject(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId) || MBObjectManager.Instance == null)
                return null;

            try
            {
                return MBObjectManager.Instance.GetObject<ItemObject>(itemId);
            }
            catch
            {
                return null;
            }
        }

        private static List<WeaponSlotMatrixLayout> BuildFiveModeWeaponSlotMatrixLayouts(
            WeaponSlotMatrixPalette palette,
            int limit)
        {
            var layouts = new List<WeaponSlotMatrixLayout>();
            if (palette == null || limit <= 0)
                return layouts;

            List<string> fiveModeWeaponIds = palette.FiveModeWeaponIds
                .Where(itemId => !string.IsNullOrWhiteSpace(itemId))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(itemId => itemId, StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (fiveModeWeaponIds.Count == 0)
            {
                ModLogger.Info("BattleDetector: coop test battle five-mode weapon-slot matrix skipped because no MP weapon with more than four usages was found.");
                return layouts;
            }

            var signatures = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string fiveModeWeaponId in fiveModeWeaponIds)
                AddWeaponSlotPermutations(
                    layouts,
                    signatures,
                    limit,
                    "five_mode_" + NormalizeHeroIdentityToken(fiveModeWeaponId),
                    false,
                    fiveModeWeaponId);

            foreach (string fiveModeWeaponId in fiveModeWeaponIds)
                AddWeaponSlotPermutations(
                    layouts,
                    signatures,
                    limit,
                    "five_mode_pair_" + NormalizeHeroIdentityToken(fiveModeWeaponId),
                    false,
                    fiveModeWeaponId,
                    fiveModeWeaponId);

            foreach (string fiveModeWeaponId in fiveModeWeaponIds)
                AddWeaponSlotPermutations(
                    layouts,
                    signatures,
                    limit,
                    "five_mode_quad_" + NormalizeHeroIdentityToken(fiveModeWeaponId),
                    false,
                    fiveModeWeaponId,
                    fiveModeWeaponId,
                    fiveModeWeaponId,
                    fiveModeWeaponId);

            foreach (string fiveModeWeaponId in fiveModeWeaponIds)
            {
                string token = NormalizeHeroIdentityToken(fiveModeWeaponId);
                AddWeaponSlotPermutations(layouts, signatures, limit, "five_mode_shield_" + token, false, fiveModeWeaponId, palette.ShieldId);
                AddWeaponSlotPermutations(layouts, signatures, limit, "five_mode_one_handed_" + token, false, fiveModeWeaponId, palette.OneHandedId);
                AddWeaponSlotPermutations(layouts, signatures, limit, "five_mode_one_handed_shield_" + token, false, fiveModeWeaponId, palette.OneHandedId, palette.ShieldId);
                AddWeaponSlotPermutations(layouts, signatures, limit, "five_mode_throwing_" + token, false, fiveModeWeaponId, palette.ThrowingId);
                AddWeaponSlotPermutations(layouts, signatures, limit, "five_mode_bow_arrow_" + token, false, fiveModeWeaponId, palette.BowId, palette.ArrowId);
                AddWeaponSlotPermutations(layouts, signatures, limit, "five_mode_crossbow_bolt_" + token, false, fiveModeWeaponId, palette.CrossbowId, palette.BoltId);
            }

            string sample = string.Join(
                ", ",
                fiveModeWeaponIds
                    .Take(12)
                    .Select(itemId => itemId + ":" + TryGetWeaponUsageCount(TryResolveItemObject(itemId))));
            ModLogger.Info(
                "BattleDetector: built coop test battle five-mode weapon-slot matrix. " +
                "FiveModeWeapons=" + fiveModeWeaponIds.Count +
                " Layouts=" + layouts.Count +
                " Limit=" + limit +
                " FiveModeWeaponUsageProtocol=" + (CoopTestBattleOptions.FiveModeWeaponUsageProtocolEnabled ? "ON" : "OFF") +
                " Sample=[" + sample + "].");

            return layouts;
        }

        public static IReadOnlyList<CoopRoleMatrixStreamEntryDefinition> BuildCoopRoleMatrixStreamDefinitions()
        {
            List<BasicCharacterObject> characters = CollectCoopTestBattleMultiplayerCharacters();
            List<CoopTestBattleMultiplayerSeed> xmlSeeds = characters.Count == 0
                ? CollectCoopTestBattleXmlMultiplayerSeeds()
                : new List<CoopTestBattleMultiplayerSeed>();
            WeaponSlotMatrixPalette palette = characters.Count > 0
                ? BuildCoopTestBattleMultiplayerWeaponSlotMatrixPalette(characters)
                : BuildCoopTestBattleXmlWeaponSlotMatrixPalette(xmlSeeds);

            List<WeaponSlotMatrixLayout> layouts = BuildRoleMatrixStreamLayouts(palette, limit: 0);
            if (layouts.Count == 0)
            {
                ModLogger.Info(
                    "BattleDetector: role-matrix stream definitions empty. " +
                    "MpCharacters=" + characters.Count +
                    " XmlSeeds=" + xmlSeeds.Count + ".");
                return Array.Empty<CoopRoleMatrixStreamEntryDefinition>();
            }

            BasicCharacterObject baseCharacter = characters.FirstOrDefault(character => character != null && !IsMountedCharacter(character)) ??
                                                 characters.FirstOrDefault(character => character != null);
            CoopTestBattleMultiplayerSeed baseSeed =
                xmlSeeds.FirstOrDefault(seed => seed != null && !seed.IsMounted) ??
                xmlSeeds.FirstOrDefault(seed => seed != null);

            var definitions = new List<CoopRoleMatrixStreamEntryDefinition>(layouts.Count);
            BattleSideSnapshotMessage templateSide = new BattleSideSnapshotMessage
            {
                SideId = "attacker",
                SideText = nameof(BattleSideEnum.Attacker)
            };
            CanonicalizeSnapshotSideCulture(templateSide);

            const string templatePartyId = "coop_test_attacker_role_matrix_stream_template";
            for (int i = 0; i < layouts.Count; i++)
            {
                WeaponSlotMatrixLayout layout = layouts[i];
                TroopStackInfo templateTroop = null;
                if (baseCharacter != null)
                {
                    string baseCharacterId = baseCharacter.StringId;
                    templateTroop = BuildCoopTestBattleWeaponSlotMatrixTroop(
                        layout,
                        templateSide,
                        templatePartyId,
                        baseCharacter,
                        baseCharacterId,
                        baseCharacterId,
                        palette,
                        i);
                }
                else if (baseSeed != null)
                {
                    templateTroop = BuildCoopTestBattleWeaponSlotMatrixTroop(
                        layout,
                        templateSide,
                        templatePartyId,
                        baseSeed,
                        palette,
                        i);
                }

                if (templateTroop == null)
                    continue;

                definitions.Add(new CoopRoleMatrixStreamEntryDefinition
                {
                    MatrixId = layout.MatrixId,
                    MatrixIndex = layout.MatrixIndex,
                    Name = layout.Name,
                    RoleIds = layout.RoleIds != null ? (string[])layout.RoleIds.Clone() : new string[4],
                    ItemIds = layout.ItemIds != null ? (string[])layout.ItemIds.Clone() : new string[4],
                    IsMounted = layout.IsMounted,
                    IsRanged = layout.IsRanged,
                    HasShield = layout.HasShield,
                    HasThrown = layout.HasThrown,
                    TemplateTroop = templateTroop
                });
            }

            ModLogger.Info(
                "BattleDetector: built role-matrix stream definitions. " +
                "Definitions=" + definitions.Count +
                " LogicalMatrices=" + CoopRoleMatrixStreamLogicalMatrixCount +
                " MpCharacters=" + characters.Count +
                " XmlSeeds=" + xmlSeeds.Count +
                " BastardId=" + (palette?.BastardId ?? "missing") + ".");
            return definitions;
        }

        public static RosterEntryState BuildCoopRoleMatrixStreamEntryState(
            CoopRoleMatrixStreamEntryDefinition definition,
            BattleSideEnum side)
        {
            if (definition?.TemplateTroop == null)
                return null;

            TroopStackInfo troop = definition.TemplateTroop;
            string sideId = side == BattleSideEnum.Defender ? "defender" : "attacker";
            string partyId = "coop_test_" + sideId + "_role_matrix_stream";
            string entryId = sideId + "|" + partyId + "|role_matrix_stream|" + (definition.MatrixId ?? "M00000");
            return new RosterEntryState
            {
                EntryId = entryId,
                SideId = sideId,
                PartyId = partyId,
                CharacterId = troop.CharacterId,
                OriginalCharacterId = troop.OriginalCharacterId,
                SpawnTemplateId = troop.SpawnTemplateId,
                TroopName = "Coop Matrix " + (definition.MatrixId ?? "M00000") + " " + (definition.SlotSummary ?? string.Empty),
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
                Count = 1,
                WoundedCount = 0,
                IsHero = false,
                IsMounted = definition.IsMounted,
                IsRanged = definition.IsRanged,
                HasShield = definition.HasShield,
                HasThrown = definition.HasThrown,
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
                PerkIds = troop.PerkIds != null ? new List<string>(troop.PerkIds) : new List<string>(),
                CaptainPerkEffects = troop.CaptainPerkEffects != null
                    ? troop.CaptainPerkEffects
                        .Where(effect => effect != null)
                        .Select(effect => new CaptainPerkEffectSnapshotMessage
                        {
                            PerkId = effect.PerkId,
                            Bonus = effect.Bonus,
                            IncrementType = effect.IncrementType
                        })
                        .ToList()
                    : new List<CaptainPerkEffectSnapshotMessage>(),
                CombatItem0Id = definition.ItemIds != null && definition.ItemIds.Length > 0 ? definition.ItemIds[0] : null,
                CombatItem0Amount = troop.CombatItem0Amount,
                CombatItem1Id = definition.ItemIds != null && definition.ItemIds.Length > 1 ? definition.ItemIds[1] : null,
                CombatItem1Amount = troop.CombatItem1Amount,
                CombatItem2Id = definition.ItemIds != null && definition.ItemIds.Length > 2 ? definition.ItemIds[2] : null,
                CombatItem2Amount = troop.CombatItem2Amount,
                CombatItem3Id = definition.ItemIds != null && definition.ItemIds.Length > 3 ? definition.ItemIds[3] : null,
                CombatItem3Amount = troop.CombatItem3Amount,
                CombatHeadId = troop.CombatHeadId,
                CombatBodyId = troop.CombatBodyId,
                CombatLegId = troop.CombatLegId,
                CombatGlovesId = troop.CombatGlovesId,
                CombatCapeId = troop.CombatCapeId,
                CombatHorseId = definition.IsMounted ? troop.CombatHorseId : null,
                CombatHorseHarnessId = definition.IsMounted ? troop.CombatHorseHarnessId : null,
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

        public static int GetCoopRoleMatrixStreamLogicalMatrixCount()
        {
            return CoopRoleMatrixStreamLogicalMatrixCount;
        }

        private static List<WeaponSlotMatrixLayout> BuildRoleMatrixStreamLayouts(
            WeaponSlotMatrixPalette palette,
            int limit)
        {
            var layouts = new List<WeaponSlotMatrixLayout>();
            if (palette == null)
                return layouts;

            int effectiveLimit = limit > 0 ? limit : int.MaxValue;
            var missingRoles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            RoleMatrixSlotRole[] roles =
            {
                RoleMatrixSlotRole.Empty,
                RoleMatrixSlotRole.Bow,
                RoleMatrixSlotRole.Crossbow,
                RoleMatrixSlotRole.Bolt,
                RoleMatrixSlotRole.Arrow,
                RoleMatrixSlotRole.Throwing,
                RoleMatrixSlotRole.Shield,
                RoleMatrixSlotRole.OneHanded,
                RoleMatrixSlotRole.Bastard,
                RoleMatrixSlotRole.TwoHanded,
                RoleMatrixSlotRole.Polearm
            };

            int logicalIndex = 0;
            for (int slot0 = 0; slot0 < roles.Length && layouts.Count < effectiveLimit; slot0++)
            {
                for (int slot1 = 0; slot1 < roles.Length && layouts.Count < effectiveLimit; slot1++)
                {
                    for (int slot2 = 0; slot2 < roles.Length && layouts.Count < effectiveLimit; slot2++)
                    {
                        for (int slot3 = 0; slot3 < roles.Length && layouts.Count < effectiveLimit; slot3++)
                        {
                            RoleMatrixSlotRole[] roleSlots =
                            {
                                roles[slot0],
                                roles[slot1],
                                roles[slot2],
                                roles[slot3]
                            };
                            if (roleSlots.All(role => role == RoleMatrixSlotRole.Empty))
                                continue;

                            logicalIndex++;
                            if (!TryBuildRoleMatrixStreamLayout(palette, roleSlots, logicalIndex, out WeaponSlotMatrixLayout layout, missingRoles))
                                continue;

                            layouts.Add(layout);
                        }
                    }
                }
            }

            if (missingRoles.Count > 0)
            {
                string missingKey = string.Join(",", missingRoles.OrderBy(role => role, StringComparer.OrdinalIgnoreCase));
                if (!string.Equals(_lastRoleMatrixStreamMissingRoleLogKey, missingKey, StringComparison.Ordinal))
                {
                    _lastRoleMatrixStreamMissingRoleLogKey = missingKey;
                    ModLogger.Info(
                        "BattleDetector: role-matrix stream skipped layouts because palette roles are missing. " +
                        "MissingRoles=[" + missingKey + "]" +
                        " Built=" + layouts.Count +
                        " LogicalMatrices=" + CoopRoleMatrixStreamLogicalMatrixCount + ".");
                }
            }

            return layouts;
        }

        private static bool TryBuildRoleMatrixStreamLayout(
            WeaponSlotMatrixPalette palette,
            RoleMatrixSlotRole[] roleSlots,
            int logicalIndex,
            out WeaponSlotMatrixLayout layout,
            HashSet<string> missingRoles)
        {
            layout = null;
            if (palette == null || roleSlots == null || roleSlots.Length != 4)
                return false;

            var itemIds = new string[4];
            var roleIds = new string[4];
            for (int i = 0; i < roleSlots.Length; i++)
            {
                RoleMatrixSlotRole role = roleSlots[i];
                roleIds[i] = FormatRoleMatrixSlotRole(role);
                string itemId = ResolveRoleMatrixSlotItemId(palette, role);
                if (role != RoleMatrixSlotRole.Empty && string.IsNullOrWhiteSpace(itemId))
                {
                    missingRoles?.Add(roleIds[i]);
                    return false;
                }

                itemIds[i] = itemId;
            }

            layout = new WeaponSlotMatrixLayout
            {
                MatrixId = "M" + logicalIndex.ToString("00000", CultureInfo.InvariantCulture),
                MatrixIndex = logicalIndex,
                Name = "role_matrix_" + string.Join("_", roleIds),
                RoleIds = roleIds,
                ItemIds = itemIds,
                IsMounted = false,
                IsRanged = roleSlots.Any(role =>
                    role == RoleMatrixSlotRole.Bow ||
                    role == RoleMatrixSlotRole.Crossbow ||
                    role == RoleMatrixSlotRole.Throwing),
                HasShield = roleSlots.Any(role => role == RoleMatrixSlotRole.Shield),
                HasThrown = roleSlots.Any(role => role == RoleMatrixSlotRole.Throwing)
            };
            return true;
        }

        private static string ResolveRoleMatrixSlotItemId(WeaponSlotMatrixPalette palette, RoleMatrixSlotRole role)
        {
            if (palette == null)
                return null;

            switch (role)
            {
                case RoleMatrixSlotRole.Bow:
                    return palette.BowId;
                case RoleMatrixSlotRole.Crossbow:
                    return palette.CrossbowId;
                case RoleMatrixSlotRole.Bolt:
                    return palette.BoltId;
                case RoleMatrixSlotRole.Arrow:
                    return palette.ArrowId;
                case RoleMatrixSlotRole.Throwing:
                    return palette.ThrowingId;
                case RoleMatrixSlotRole.Shield:
                    return palette.ShieldId;
                case RoleMatrixSlotRole.OneHanded:
                    return palette.OneHandedId;
                case RoleMatrixSlotRole.Bastard:
                    return palette.BastardId;
                case RoleMatrixSlotRole.TwoHanded:
                    return palette.TwoHandedId;
                case RoleMatrixSlotRole.Polearm:
                    return palette.PolearmId;
                default:
                    return null;
            }
        }

        private static string FormatRoleMatrixSlotRole(RoleMatrixSlotRole role)
        {
            switch (role)
            {
                case RoleMatrixSlotRole.Bow:
                    return "bow";
                case RoleMatrixSlotRole.Crossbow:
                    return "crossbow";
                case RoleMatrixSlotRole.Bolt:
                    return "bolt";
                case RoleMatrixSlotRole.Arrow:
                    return "arrow";
                case RoleMatrixSlotRole.Throwing:
                    return "throwing";
                case RoleMatrixSlotRole.Shield:
                    return "shield";
                case RoleMatrixSlotRole.OneHanded:
                    return "one_handed";
                case RoleMatrixSlotRole.Bastard:
                    return "bastard";
                case RoleMatrixSlotRole.TwoHanded:
                    return "two_handed";
                case RoleMatrixSlotRole.Polearm:
                    return "polearm";
                default:
                    return "empty";
            }
        }

        private static List<WeaponSlotMatrixLayout> BuildWeaponSlotMatrixLayouts(
            WeaponSlotMatrixPalette palette,
            int limit)
        {
            var layouts = new List<WeaponSlotMatrixLayout>();
            if (palette == null || limit <= 0)
                return layouts;

            var signatures = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            AddWeaponSlotPermutations(layouts, signatures, limit, "one_handed", false, palette.OneHandedId);
            AddWeaponSlotPermutations(layouts, signatures, limit, "two_handed", false, palette.TwoHandedId);
            AddWeaponSlotPermutations(layouts, signatures, limit, "polearm", false, palette.PolearmId);
            AddWeaponSlotPermutations(layouts, signatures, limit, "throwing", false, palette.ThrowingId);
            AddWeaponSlotPermutations(layouts, signatures, limit, "one_handed_shield", false, palette.OneHandedId, palette.ShieldId);
            AddWeaponSlotPermutations(layouts, signatures, limit, "polearm_shield", false, palette.PolearmId, palette.ShieldId);
            AddWeaponSlotPermutations(layouts, signatures, limit, "bow_arrow", false, palette.BowId, palette.ArrowId);
            AddWeaponSlotPermutations(layouts, signatures, limit, "crossbow_bolt", false, palette.CrossbowId, palette.BoltId);
            AddWeaponSlotPermutations(layouts, signatures, limit, "throwing_shield", false, palette.ThrowingId, palette.ShieldId);
            AddWeaponSlotPermutations(layouts, signatures, limit, "one_handed_shield_bow_arrow", false, palette.OneHandedId, palette.ShieldId, palette.BowId, palette.ArrowId);
            AddWeaponSlotPermutations(layouts, signatures, limit, "polearm_shield_bow_arrow", false, palette.PolearmId, palette.ShieldId, palette.BowId, palette.ArrowId);
            AddWeaponSlotPermutations(layouts, signatures, limit, "one_handed_shield_crossbow_bolt", false, palette.OneHandedId, palette.ShieldId, palette.CrossbowId, palette.BoltId);
            AddWeaponSlotPermutations(layouts, signatures, limit, "polearm_shield_crossbow_bolt", false, palette.PolearmId, palette.ShieldId, palette.CrossbowId, palette.BoltId);
            AddWeaponSlotPermutations(layouts, signatures, limit, "one_handed_shield_throwing", false, palette.OneHandedId, palette.ShieldId, palette.ThrowingId);

            if (!string.IsNullOrWhiteSpace(palette.HorseId))
            {
                int currentCount = layouts.Count;
                for (int i = 0; i < currentCount && layouts.Count < limit; i++)
                {
                    WeaponSlotMatrixLayout source = layouts[i];
                    AddWeaponSlotLayout(
                        layouts,
                        signatures,
                        limit,
                        source.Name + "_mounted",
                        source.ItemIds,
                        mounted: true);
                }
            }

            return layouts;
        }

        private static void AddWeaponSlotPermutations(
            List<WeaponSlotMatrixLayout> layouts,
            HashSet<string> signatures,
            int limit,
            string name,
            bool mounted,
            params string[] itemIds)
        {
            if (layouts == null || signatures == null || layouts.Count >= limit || itemIds == null)
                return;

            string[] compactItems = itemIds.Where(itemId => !string.IsNullOrWhiteSpace(itemId)).ToArray();
            if (compactItems.Length == 0 || compactItems.Length > 4)
                return;

            var slots = new string[4];
            var usedSlots = new bool[4];
            AddWeaponSlotPermutationsRecursive(layouts, signatures, limit, name, mounted, compactItems, 0, slots, usedSlots);
        }

        private static void AddWeaponSlotPermutationsRecursive(
            List<WeaponSlotMatrixLayout> layouts,
            HashSet<string> signatures,
            int limit,
            string name,
            bool mounted,
            string[] itemIds,
            int itemIndex,
            string[] slots,
            bool[] usedSlots)
        {
            if (layouts.Count >= limit)
                return;

            if (itemIndex >= itemIds.Length)
            {
                AddWeaponSlotLayout(layouts, signatures, limit, name, slots, mounted);
                return;
            }

            for (int slotIndex = 0; slotIndex < 4; slotIndex++)
            {
                if (usedSlots[slotIndex])
                    continue;

                usedSlots[slotIndex] = true;
                slots[slotIndex] = itemIds[itemIndex];
                AddWeaponSlotPermutationsRecursive(layouts, signatures, limit, name, mounted, itemIds, itemIndex + 1, slots, usedSlots);
                slots[slotIndex] = null;
                usedSlots[slotIndex] = false;
            }
        }

        private static void AddWeaponSlotLayout(
            List<WeaponSlotMatrixLayout> layouts,
            HashSet<string> signatures,
            int limit,
            string name,
            string[] itemIds,
            bool mounted)
        {
            if (layouts == null || signatures == null || layouts.Count >= limit)
                return;

            string[] clone = new string[4];
            for (int i = 0; i < clone.Length && itemIds != null && i < itemIds.Length; i++)
                clone[i] = itemIds[i];

            string signature = (mounted ? "mounted|" : "foot|") + string.Join("|", clone.Select(itemId => itemId ?? string.Empty));
            if (!signatures.Add(signature))
                return;

            layouts.Add(new WeaponSlotMatrixLayout
            {
                Name = name + "_" + (layouts.Count + 1),
                ItemIds = clone,
                IsMounted = mounted,
                IsRanged = clone.Any(IsRangedWeaponSlotItem),
                HasShield = clone.Any(IsShieldWeaponSlotItem),
                HasThrown = clone.Any(IsThrownWeaponSlotItem)
            });
        }

        private static bool IsRangedWeaponSlotItem(string itemId)
        {
            ItemObject item = TryResolveItemObject(itemId);
            string weaponClass = item?.PrimaryWeapon?.WeaponClass.ToString() ?? string.Empty;
            return weaponClass.IndexOf("Bow", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   weaponClass.IndexOf("Crossbow", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   weaponClass.IndexOf("Javelin", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   weaponClass.IndexOf("Throwing", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   weaponClass.IndexOf("Stone", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   LooksLikeRangedWeaponItemId(itemId);
        }

        private static bool IsShieldWeaponSlotItem(string itemId)
        {
            return TryResolveItemObject(itemId)?.PrimaryWeapon?.IsShield == true ||
                   ContainsAnyOrdinal(itemId, "shield", "buckler", "targe");
        }

        private static bool IsThrownWeaponSlotItem(string itemId)
        {
            ItemObject item = TryResolveItemObject(itemId);
            string weaponClass = item?.PrimaryWeapon?.WeaponClass.ToString() ?? string.Empty;
            return weaponClass.IndexOf("Javelin", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   weaponClass.IndexOf("Throwing", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   weaponClass.IndexOf("Stone", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   LooksLikeThrownWeaponItemId(itemId);
        }

        private static bool LooksLikeRangedWeaponItemId(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId))
                return false;

            string normalized = itemId.Trim().ToLowerInvariant();
            return ContainsAnyOrdinal(normalized, "bow", "crossbow", "arrow", "bolt") ||
                   LooksLikeThrownWeaponItemId(normalized);
        }

        private static string TryGetMapSceneNameSafe() // Best-effort: намагаємось отримати назву сцени карти кампанії
        { // Починаємо блок методу
            try // Обгортаємо в try/catch, бо MapSceneWrapper може бути недоступний у деяких контекстах
            { // Починаємо блок try
                if (TaleWorlds.CampaignSystem.Campaign.Current == null) // Якщо кампанія не створена (наприклад, ми в меню) — повертаємо "unknown"
                { // Починаємо блок if
                    return "unknown"; // Повертаємо fallback
                } // Завершуємо блок if

                object mapScene = TaleWorlds.CampaignSystem.Campaign.Current.MapSceneWrapper; // Беремо map-scene wrapper як object (щоб не залежати від конкретного інтерфейсу)

                if (mapScene == null) // Якщо wrapper відсутній — повертаємо fallback
                { // Починаємо блок if
                    return "unknown"; // Fallback
                } // Завершуємо блок if

                Type mapSceneType = mapScene.GetType(); // Отримуємо runtime-тип wrapper'а

                // 1) Пробуємо метод GetMapSceneName() (як у старих прикладах) // Пояснюємо першу спробу
                var getNameMethod = mapSceneType.GetMethod("GetMapSceneName", Type.EmptyTypes); // Шукаємо метод без параметрів

                if (getNameMethod != null) // Якщо метод знайдено — пробуємо викликати
                { // Починаємо блок if
                    object value = getNameMethod.Invoke(mapScene, null); // Викликаємо метод reflection'ом
                    string text = value != null ? value.ToString() : null; // Перетворюємо результат в string

                    if (!string.IsNullOrEmpty(text)) // Якщо рядок валідний — повертаємо його
                    { // Починаємо блок if
                        return text; // Повертаємо назву сцени
                    } // Завершуємо блок if
                } // Завершуємо блок if

                // 2) Пробуємо властивості з типових назв: SceneName / Name / MapSceneName // Пояснюємо другу спробу
                var nameProperty = // Оголошуємо змінну з першим знайденим property
                    mapSceneType.GetProperty("SceneName") ?? // Варіант 1
                    mapSceneType.GetProperty("Name") ?? // Варіант 2
                    mapSceneType.GetProperty("MapSceneName"); // Варіант 3

                if (nameProperty != null) // Якщо property знайдено — читаємо значення
                { // Починаємо блок if
                    object value = nameProperty.GetValue(mapScene, null); // Читаємо значення property
                    string text = value != null ? value.ToString() : null; // Перетворюємо в string

                    if (!string.IsNullOrEmpty(text)) // Якщо рядок валідний — повертаємо його
                    { // Починаємо блок if
                        return text; // Повертаємо назву сцени
                    } // Завершуємо блок if
                } // Завершуємо блок if

                return mapScene.ToString(); // Останній fallback — ToString() типу wrapper'а
            } // Завершуємо блок try
            catch (Exception) // Якщо API/контекст не підходить — повертаємо "unknown"
            { // Починаємо блок catch
                return "unknown"; // Повертаємо fallback
            } // Завершуємо блок catch
        } // Завершуємо блок методу

        private static int TryGetArmySizeSafe() // Best-effort: намагаємось отримати загальний розмір партії
        { // Починаємо блок методу
            try // Захищаємо доступ до MobileParty на випадок, якщо ми не в кампанії
            { // Починаємо блок try
                return MobileParty.MainParty.MemberRoster.TotalManCount; // Повертаємо загальну кількість людей у ростері
            } // Завершуємо блок try
            catch (Exception) // Якщо щось не доступно — повертаємо 0
            { // Починаємо блок catch
                return 0; // Fallback
            } // Завершуємо блок catch
        } // Завершуємо блок методу

        private static List<TroopStackInfo> BuildPartyTroopStacksSafe(BattleSnapshotMessage snapshot = null) // Будуємо список стеків військ з партії (best-effort)
        { // Починаємо блок методу
            List<TroopStackInfo> troops = new List<TroopStackInfo>(); // Створюємо список результатів

            try // Захищаємо доступ до ростеру, щоб не крашнути гру
            { // Починаємо блок try
                var rosterElements = new List<TaleWorlds.CampaignSystem.Roster.TroopRosterElement>();
                var rosterCharacters = new List<object>();
                string partyId = MobileParty.MainParty?.StringId ?? "main_party";
                foreach (var rosterElement in MobileParty.MainParty.MemberRoster.GetTroopRoster())
                {
                    rosterElements.Add(rosterElement);
                    if (rosterElement.Character != null)
                        rosterCharacters.Add(rosterElement.Character);
                }

                foreach (var element in rosterElements) // Проходимо по елементах ростеру партії
                { // Починаємо блок foreach
                    if (element.Character == null) // Перевіряємо що є Character (тип юнита)
                    { // Починаємо блок if
                        continue; // Пропускаємо некоректні елементи
                    } // Завершуємо блок if

                    int expandedWounded = 0;
                    try
                    {
                        expandedWounded = element.WoundedNumber;
                    }
                    catch (Exception)
                    {
                    }

                    troops.AddRange(BuildTroopStacksForCharacterVariants(
                        element.Character,
                        null,
                        partyId,
                        element.Number,
                        expandedWounded,
                        rosterCharacters,
                        assignExplicitEntryIds: false,
                        snapshot: snapshot));
                } // Завершуємо блок foreach
            } // Завершуємо блок try
            catch (Exception ex) // Якщо ростер недоступний — лог і повертаємо те, що є
            { // Починаємо блок catch
                ModLogger.Error("Failed to build troop roster for BATTLE_START.", ex); // Логуємо помилку
            } // Завершуємо блок catch

            LogTroopStackMappings("main-party-roster", troops);
            return troops; // Повертаємо список (може бути порожнім — це ок для MVP)
        } // Завершуємо блок методу

        private static BattleSnapshotMessage BuildBattleSnapshotSafe(string mapScene, string playerSideText)
        {
            try
            {
                object battle = TryGetCurrentBattleObject();
                if (battle == null)
                    return BuildFallbackBattleSnapshot(mapScene, playerSideText);

                ModLogger.Info("BattleDetector: building live battle snapshot from battle type = " + battle.GetType().FullName + ".");

                var snapshot = new BattleSnapshotMessage
                {
                    BattleId = battle.GetType().FullName,
                    BattleType = battle.GetType().Name,
                    MapScene = mapScene,
                    PlayerSide = playerSideText
                };

                BattleSideSnapshotMessage attackerSide = BuildBattleSideSnapshot(
                    TryGetPropertyValue(battle, "AttackerSide"),
                    "attacker",
                    nameof(BattleSideEnum.Attacker),
                    playerSideText,
                    snapshot);
                BattleSideSnapshotMessage defenderSide = BuildBattleSideSnapshot(
                    TryGetPropertyValue(battle, "DefenderSide"),
                    "defender",
                    nameof(BattleSideEnum.Defender),
                    playerSideText,
                    snapshot);

                ModLogger.Info(
                    "BattleDetector: live battle side build result. " +
                    "AttackerBuilt=" + (attackerSide != null) +
                    " DefenderBuilt=" + (defenderSide != null) + ".");

                if (attackerSide != null)
                    snapshot.Sides.Add(attackerSide);
                if (defenderSide != null)
                    snapshot.Sides.Add(defenderSide);

                if (snapshot.Sides.Count == 0)
                    return BuildFallbackBattleSnapshot(mapScene, playerSideText);

                LogSnapshotMappings("live-battle", snapshot);
                return snapshot;
            }
            catch (Exception ex)
            {
                ModLogger.Info("BattleDetector: extended battle snapshot build failed: " + ex.Message);
                return BuildFallbackBattleSnapshot(mapScene, playerSideText);
            }
        }

        private static BattleSnapshotMessage BuildFallbackBattleSnapshot(string mapScene, string playerSideText)
        {
            var snapshot = new BattleSnapshotMessage
            {
                BattleId = "fallback",
                BattleType = "Unknown",
                MapScene = mapScene,
                PlayerSide = playerSideText
            };

            var mainPartySide = new BattleSideSnapshotMessage
            {
                SideId = string.Equals(playerSideText, nameof(BattleSideEnum.Defender), StringComparison.OrdinalIgnoreCase) ? "defender" : "attacker",
                SideText = string.Equals(playerSideText, nameof(BattleSideEnum.Defender), StringComparison.OrdinalIgnoreCase)
                    ? nameof(BattleSideEnum.Defender)
                    : nameof(BattleSideEnum.Attacker),
                LeaderPartyId = MobileParty.MainParty?.StringId ?? "main_party",
                SideMorale = TryGetFloatProperty(MobileParty.MainParty, "Morale"),
                IsPlayerSide = true
            };

            var mainParty = new BattlePartySnapshotMessage
            {
                PartyId = MobileParty.MainParty?.StringId ?? "main_party",
                PartyName = MobileParty.MainParty?.Name?.ToString() ?? "Main Party",
                CombatGroupId = TryResolveCombatGroupId(
                    MobileParty.MainParty,
                    MobileParty.MainParty?.Party,
                    mainPartySide.SideId,
                    MobileParty.MainParty?.StringId ?? "main_party"),
                IsMainParty = true,
                HasMobileParty = MobileParty.MainParty != null,
                Modifiers = TryBuildPartyModifierSnapshot(MobileParty.MainParty, MobileParty.MainParty?.Party),
                Troops = BuildPartyTroopStacksSafe(snapshot)
            };
            mainParty.TotalManCount = mainParty.Troops?.Sum(t => t?.Count ?? 0) ?? 0;
            mainPartySide.Parties.Add(mainParty);
            mainPartySide.Troops.AddRange(mainParty.Troops ?? new List<TroopStackInfo>());
            mainPartySide.TotalManCount = mainParty.TotalManCount;
            ApplyResolvedSideAppearance(mainPartySide, MobileParty.MainParty, "fallback-main-party");
            CanonicalizeSnapshotSideCulture(mainPartySide);
            snapshot.Sides.Add(mainPartySide);

            LogSnapshotMappings("fallback", snapshot);
            return snapshot;
        }

        private static BattleSideSnapshotMessage BuildBattleSideSnapshot(
            object sideObject,
            string sideId,
            string sideText,
            string playerSideText,
            BattleSnapshotMessage snapshot)
        {
            if (sideObject == null)
            {
                ModLogger.Info("BattleDetector: live side snapshot skipped because side object is null. SideId=" + (sideId ?? "unknown") + ".");
                return null;
            }

            ModLogger.Info(
                "BattleDetector: building side snapshot. " +
                "SideId=" + (sideId ?? "unknown") +
                " SideType=" + sideObject.GetType().FullName + ".");

            var sideSnapshot = new BattleSideSnapshotMessage
            {
                SideId = sideId,
                SideText = sideText,
                LeaderPartyId = TryResolveSideLeaderPartyId(sideObject),
                SideMorale = TryGetSideMorale(sideObject),
                IsPlayerSide = string.Equals(playerSideText, sideText, StringComparison.OrdinalIgnoreCase)
            };

            HashSet<string> seenPartyIds = new HashSet<string>(StringComparer.Ordinal);
            int enumeratedPartyCount = 0;
            foreach (object partyObject in EnumerateBattleParties(sideObject))
            {
                enumeratedPartyCount++;
                BattlePartySnapshotMessage partySnapshot = BuildBattlePartySnapshot(partyObject, sideId, snapshot);
                if (partySnapshot == null)
                    continue;

                string partyId = string.IsNullOrWhiteSpace(partySnapshot.PartyId)
                    ? "party_" + seenPartyIds.Count
                    : partySnapshot.PartyId;
                if (!seenPartyIds.Add(partyId))
                    continue;

                partySnapshot.PartyId = partyId;
                sideSnapshot.Parties.Add(partySnapshot);
                if (partySnapshot.Troops != null && partySnapshot.Troops.Count > 0)
                    sideSnapshot.Troops.AddRange(partySnapshot.Troops);
            }

            ApplyResolvedSideAppearance(sideSnapshot, sideObject, "live-side");
            CanonicalizeSnapshotSideCulture(sideSnapshot);
            sideSnapshot.TotalManCount = sideSnapshot.Parties.Sum(p => p?.TotalManCount ?? 0);
            sideSnapshot.MissionReadyEntryOrder = BuildMissionReadyEntryOrder(sideObject, sideSnapshot, sideId);
            ModLogger.Info(
                "BattleDetector: side snapshot built. " +
                "SideId=" + (sideId ?? "unknown") +
                " EnumeratedPartyObjects=" + enumeratedPartyCount +
                " SnapshotParties=" + sideSnapshot.Parties.Count +
                " TotalTroopStacks=" + sideSnapshot.Troops.Count +
                " CultureId=" + (sideSnapshot.CultureId ?? "null") +
                " BannerCodeLength=" + (sideSnapshot.BannerCode?.Length ?? 0) +
                " AppearanceSource=" + (sideSnapshot.AppearanceSource ?? "unknown") +
                " MissionReadyOrder=" + (sideSnapshot.MissionReadyEntryOrder?.Count ?? 0) + ".");
            return sideSnapshot.Parties.Count > 0 ? sideSnapshot : null;
        }

        private static void ApplyResolvedSideAppearance(BattleSideSnapshotMessage sideSnapshot, object sideCarrier, string source)
        {
            if (sideSnapshot == null)
                return;

            BattleSideAppearanceSnapshot appearance = ResolveSideAppearanceSnapshot(sideCarrier, sideSnapshot, source);
            if (appearance == null || !appearance.HasAnyData)
                return;

            sideSnapshot.CultureId = appearance.CultureId ?? sideSnapshot.CultureId;
            sideSnapshot.Color = appearance.Color;
            sideSnapshot.Color2 = appearance.Color2;
            sideSnapshot.BannerCode = appearance.BannerCode ?? sideSnapshot.BannerCode;
            sideSnapshot.AppearanceSource = appearance.Source ?? sideSnapshot.AppearanceSource;
        }

        private static BattleSideAppearanceSnapshot ResolveSideAppearanceSnapshot(
            object sideCarrier,
            BattleSideSnapshotMessage sideSnapshot,
            string source)
        {
            BattleSideAppearanceSnapshot appearance = TryResolveSideAppearanceFromCarrier(
                TryGetPropertyValue(sideCarrier, "LeaderParty"),
                source + ":leader-party");
            if (appearance?.HasAnyData == true)
                return ApplyCultureAppearanceFallback(appearance);

            appearance = TryResolveSideAppearanceFromCarrier(sideCarrier, source + ":side-carrier");
            if (appearance?.HasAnyData == true)
                return ApplyCultureAppearanceFallback(appearance);

            foreach (object partyObject in EnumerateBattleParties(sideCarrier))
            {
                appearance = TryResolveSideAppearanceFromCarrier(partyObject, source + ":party");
                if (appearance?.HasAnyData == true)
                    return ApplyCultureAppearanceFallback(appearance);
            }

            string dominantCultureId = ResolveDominantSideCultureId(sideSnapshot);
            if (string.IsNullOrWhiteSpace(dominantCultureId))
                return null;

            return ApplyCultureAppearanceFallback(
                new BattleSideAppearanceSnapshot
                {
                    CultureId = dominantCultureId,
                    Source = source + ":dominant-troop-culture"
                });
        }

        private static BattleSideAppearanceSnapshot TryResolveSideAppearanceFromCarrier(object carrier, string source)
        {
            if (carrier == null)
                return null;

            object partyBase = UnwrapPartyBase(carrier);
            object mobileParty = TryResolveMobileParty(carrier, partyBase);
            object leaderHero = TryGetPropertyValue(mobileParty, "LeaderHero");

            foreach (object candidate in new[]
            {
                TryGetPropertyValue(carrier, "MapFaction"),
                TryGetPropertyValue(partyBase, "MapFaction"),
                TryGetPropertyValue(mobileParty, "MapFaction"),
                TryGetPropertyValue(carrier, "Faction"),
                TryGetPropertyValue(mobileParty, "ActualClan"),
                TryGetPropertyValue(mobileParty, "Clan"),
                TryGetPropertyValue(leaderHero, "MapFaction"),
                TryGetPropertyValue(leaderHero, "Clan"),
                leaderHero,
                TryGetPropertyValue(carrier, "Culture"),
                TryGetPropertyValue(partyBase, "Culture"),
                TryGetPropertyValue(mobileParty, "Culture")
            })
            {
                BattleSideAppearanceSnapshot appearance = TryResolveSideAppearanceFromObject(candidate, source);
                if (appearance?.HasAnyData == true)
                    return ApplyCultureAppearanceFallback(appearance);
            }

            return ApplyCultureAppearanceFallback(TryResolveSideAppearanceFromObject(carrier, source));
        }

        private static BattleSideAppearanceSnapshot TryResolveSideAppearanceFromObject(object candidate, string source)
        {
            if (candidate == null)
                return null;

            var appearance = new BattleSideAppearanceSnapshot
            {
                CultureId = TryResolveAppearanceCultureId(candidate),
                Color = TryResolveUInt32Member(candidate, "Color"),
                Color2 = TryResolveUInt32Member(candidate, "Color2"),
                BannerCode = TryResolveBannerCode(candidate),
                Source = source
            };

            return appearance.HasAnyData ? appearance : null;
        }

        private static BattleSideAppearanceSnapshot ApplyCultureAppearanceFallback(BattleSideAppearanceSnapshot appearance)
        {
            if (appearance == null || string.IsNullOrWhiteSpace(appearance.CultureId))
                return appearance;

            BasicCultureObject culture = MBObjectManager.Instance?.GetObject<BasicCultureObject>(appearance.CultureId);
            if (culture == null)
                return appearance;

            if (appearance.Color == 0u)
                appearance.Color = TryResolveUInt32Member(culture, "Color");
            if (appearance.Color2 == 0u)
                appearance.Color2 = TryResolveUInt32Member(culture, "Color2");
            if (string.IsNullOrWhiteSpace(appearance.BannerCode))
                appearance.BannerCode = TryResolveBannerCode(culture);

            return appearance;
        }

        private static string ResolveDominantSideCultureId(BattleSideSnapshotMessage sideSnapshot)
        {
            if (sideSnapshot?.Troops == null || sideSnapshot.Troops.Count == 0)
                return null;

            return sideSnapshot.Troops
                .Where(troop => troop != null && !string.IsNullOrWhiteSpace(troop.CultureId))
                .GroupBy(troop => troop.CultureId, StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(group => group.Sum(troop => Math.Max(1, troop.Count - troop.WoundedCount)))
                .ThenBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.Key)
                .FirstOrDefault();
        }

        private static string TryResolveAppearanceCultureId(object candidate)
        {
            if (candidate == null)
                return null;

            string directCultureId = TryGetCultureId(candidate);
            if (!string.IsNullOrWhiteSpace(directCultureId))
                return directCultureId;

            object culture = TryGetPropertyValue(candidate, "Culture");
            directCultureId = TryGetStringId(culture);
            if (!string.IsNullOrWhiteSpace(directCultureId))
                return directCultureId;

            object mapFaction = TryGetPropertyValue(candidate, "MapFaction");
            culture = TryGetPropertyValue(mapFaction, "Culture");
            directCultureId = TryGetStringId(culture);
            if (!string.IsNullOrWhiteSpace(directCultureId))
                return directCultureId;

            object clan = TryGetPropertyValue(candidate, "Clan");
            culture = TryGetPropertyValue(clan, "Culture");
            directCultureId = TryGetStringId(culture);
            if (!string.IsNullOrWhiteSpace(directCultureId))
                return directCultureId;

            object leaderHero = TryGetPropertyValue(candidate, "LeaderHero");
            return TryGetCultureId(leaderHero);
        }

        private static string TryResolveBannerCode(object candidate)
        {
            if (candidate == null)
                return null;

            string directBannerCode = TryResolveBannerCodeValue(TryGetPropertyValue(candidate, "BannerCode"));
            if (!string.IsNullOrWhiteSpace(directBannerCode))
                return directBannerCode;

            directBannerCode = TryResolveBannerCodeValue(TryGetPropertyValue(candidate, "Banner"));
            if (!string.IsNullOrWhiteSpace(directBannerCode))
                return directBannerCode;

            object clan = TryGetPropertyValue(candidate, "Clan");
            directBannerCode = TryResolveBannerCodeValue(TryGetPropertyValue(clan, "Banner"));
            if (!string.IsNullOrWhiteSpace(directBannerCode))
                return directBannerCode;

            object mapFaction = TryGetPropertyValue(candidate, "MapFaction");
            return TryResolveBannerCodeValue(TryGetPropertyValue(mapFaction, "Banner"));
        }

        private static string TryResolveBannerCodeValue(object value)
        {
            if (value == null)
                return null;

            if (value is Banner banner)
                return banner.BannerCode;

            if (value is string bannerCodeString)
                return string.IsNullOrWhiteSpace(bannerCodeString)
                    ? null
                    : bannerCodeString;

            return TryGetPropertyValue(value, "BannerCode") as string;
        }

        private static uint TryResolveUInt32Member(object instance, string memberName)
        {
            object value = TryGetPropertyValue(instance, memberName);
            if (value == null)
                return 0u;

            switch (value)
            {
                case uint uintValue:
                    return uintValue;
                case int intValue:
                    return intValue > 0 ? (uint)intValue : 0u;
                case long longValue:
                    return longValue > 0 ? (uint)longValue : 0u;
                case ulong ulongValue:
                    return ulongValue > 0UL ? (uint)ulongValue : 0u;
                case short shortValue:
                    return shortValue > 0 ? (uint)shortValue : 0u;
                case ushort ushortValue:
                    return ushortValue;
                case byte byteValue:
                    return byteValue;
                case sbyte sbyteValue:
                    return sbyteValue > 0 ? (uint)sbyteValue : 0u;
                case string stringValue:
                    return uint.TryParse(stringValue, out uint parsedValue) ? parsedValue : 0u;
                default:
                    try
                    {
                        return Convert.ToUInt32(value, CultureInfo.InvariantCulture);
                    }
                    catch
                    {
                        return 0u;
                    }
            }
        }

        private sealed class MissionReadyEntryBucket
        {
            public TroopStackInfo Troop { get; set; }

            public int RemainingHealthyCount { get; set; }
        }

        private static List<string> BuildMissionReadyEntryOrder(
            object sideObject,
            BattleSideSnapshotMessage sideSnapshot,
            string sideId)
        {
            if (_hostCaptureHideout != null)
                return _hostCaptureHideout.BuildEntryOrder(sideId, sideSnapshot);
            if (_hostCaptureHall != null)
                return _hostCaptureHall.BuildEntryOrder(sideId, sideSnapshot);
            if (_hostCaptureNaval?.IsRaid == true)
            {
                // The native raid selection already fixed the order. General
                // mission preparation would mutate the campaign's live roster.
                if (sideId != "attacker" && sideId != "defender")
                    throw new InvalidOperationException("The raid troop order has no exact campaign side.");
                return _hostCaptureNaval.BindRaidEntryOrder(sideId == "attacker", sideSnapshot.Troops).ToList();
            }

            var orderedEntryIds = new List<string>();
            if (sideObject == null || sideSnapshot?.Troops == null || sideSnapshot.Troops.Count == 0)
                return orderedEntryIds;

            int healthyTroopTotal = sideSnapshot.Troops.Sum(troop => Math.Max(0, (troop?.Count ?? 0) - (troop?.WoundedCount ?? 0)));
            if (healthyTroopTotal <= 0)
                return orderedEntryIds;

            try
            {
                MapEvent battle = TryGetCurrentMapEventSafe();
                Settlement encounterSettlement =
                    PlayerEncounter.EncounterSettlement ??
                    battle?.MapEventSettlement ??
                    MobileParty.MainParty?.CurrentSettlement;
                if (HideoutCampaignBattleAdapter.IsCampaignStage(
                        battle,
                        encounterSettlement,
                        Mission.Current))
                {
                    BattleSideEnum side = string.Equals(sideId, "attacker", StringComparison.OrdinalIgnoreCase)
                        ? BattleSideEnum.Attacker
                        : string.Equals(sideId, "defender", StringComparison.OrdinalIgnoreCase)
                            ? BattleSideEnum.Defender
                            : BattleSideEnum.None;
                    if (side == BattleSideEnum.None)
                    {
                        ModLogger.Info(
                            "BattleDetector: rejected hideout participant order because side id is unknown. " +
                            "SideId=" + (sideId ?? "null") + ".");
                        return orderedEntryIds;
                    }

                    bool exactOrderBuilt = HideoutCampaignBattleAdapter.TryBuildInitialParticipantEntryOrder(
                        Mission.Current,
                        side,
                        sideSnapshot,
                        out List<string> exactOrder,
                        out string exactOrderDiagnostics);
                    ModLogger.Info(
                        "BattleDetector: hideout exact native initial participant order resolved. " +
                        "SideId=" + sideId +
                        " Success=" + exactOrderBuilt +
                        " Diagnostics={" + exactOrderDiagnostics + "}.");
                    return exactOrderBuilt ? exactOrder : orderedEntryIds;
                }

                if (HideoutAmbushCampaignBattleAdapter.IsCampaignStage(
                        battle,
                        encounterSettlement,
                        Mission.Current))
                {
                    BattleSideEnum side = string.Equals(sideId, "attacker", StringComparison.OrdinalIgnoreCase)
                        ? BattleSideEnum.Attacker
                        : string.Equals(sideId, "defender", StringComparison.OrdinalIgnoreCase)
                            ? BattleSideEnum.Defender
                            : BattleSideEnum.None;
                    if (side == BattleSideEnum.None)
                    {
                        ModLogger.Info(
                            "BattleDetector: rejected nighttime hideout participant order because side id is unknown. " +
                            "SideId=" + (sideId ?? "null") + ".");
                        return orderedEntryIds;
                    }

                    bool exactOrderBuilt =
                        HideoutAmbushCampaignBattleAdapter.TryBuildInitialParticipantEntryOrder(
                            Mission.Current,
                            side,
                            sideSnapshot,
                            out List<string> exactOrder,
                            out string exactOrderDiagnostics);
                    ModLogger.Info(
                        "BattleDetector: nighttime hideout native initial participant order resolved. " +
                        "SideId=" + sideId +
                        " Success=" + exactOrderBuilt +
                        " Diagnostics={" + exactOrderDiagnostics + "}.");
                    return exactOrderBuilt ? exactOrder : orderedEntryIds;
                }

                if (LordsHallCampaignBattleAdapter.IsCampaignStage(battle, encounterSettlement))
                {
                    BattleSideEnum side = string.Equals(sideId, "attacker", StringComparison.OrdinalIgnoreCase)
                        ? BattleSideEnum.Attacker
                        : string.Equals(sideId, "defender", StringComparison.OrdinalIgnoreCase)
                            ? BattleSideEnum.Defender
                            : BattleSideEnum.None;
                    if (side == BattleSideEnum.None)
                    {
                        ModLogger.Info(
                            "BattleDetector: rejected lords-hall participant order because side id is unknown. " +
                            "SideId=" + (sideId ?? "null") + ".");
                        return orderedEntryIds;
                    }

                    bool exactOrderBuilt = LordsHallCampaignBattleAdapter.TryBuildParticipantEntryOrder(
                        Mission.Current,
                        side,
                        sideSnapshot,
                        out List<string> exactOrder,
                        out string exactOrderDiagnostics);
                    ModLogger.Info(
                        "BattleDetector: lords-hall exact native participant order resolved. " +
                        "SideId=" + sideId +
                        " Success=" + exactOrderBuilt +
                        " Diagnostics={" + exactOrderDiagnostics + "}.");
                    return exactOrderBuilt ? exactOrder : orderedEntryIds;
                }

                TryInvokeMethod(sideObject, "MakeReadyForMission", null);
                List<object> missionReadyDescriptors = TryGetMissionReadyTroopDescriptors(sideObject);
                if (missionReadyDescriptors.Count == 0)
                {
                    ModLogger.Info(
                        "BattleDetector: mission-ready side order unavailable because native descriptor enumeration returned 0 entries. " +
                        "SideId=" + (sideId ?? "unknown") +
                        " SideType=" + sideObject.GetType().FullName + ".");
                    return orderedEntryIds;
                }

                var byPartyAndOriginal = new Dictionary<string, Queue<MissionReadyEntryBucket>>(StringComparer.OrdinalIgnoreCase);
                var byOriginal = new Dictionary<string, Queue<MissionReadyEntryBucket>>(StringComparer.OrdinalIgnoreCase);
                var byPartyAndSpawnTemplate = new Dictionary<string, Queue<MissionReadyEntryBucket>>(StringComparer.OrdinalIgnoreCase);
                var bySpawnTemplate = new Dictionary<string, Queue<MissionReadyEntryBucket>>(StringComparer.OrdinalIgnoreCase);
                int bucketCount = 0;

                foreach (TroopStackInfo troop in sideSnapshot.Troops.Where(entry => entry != null))
                {
                    int healthyCount = Math.Max(0, troop.Count - troop.WoundedCount);
                    if (healthyCount <= 0 || string.IsNullOrWhiteSpace(troop.EntryId))
                        continue;

                    var bucket = new MissionReadyEntryBucket
                    {
                        Troop = troop,
                        RemainingHealthyCount = healthyCount
                    };
                    bucketCount++;

                    AddMissionReadyEntryBucket(
                        byPartyAndOriginal,
                        BuildMissionReadyBucketKey(troop.PartyId, ResolveMissionReadyOriginalCharacterId(troop)),
                        bucket);
                    AddMissionReadyEntryBucket(
                        byOriginal,
                        BuildMissionReadyBucketKey(null, ResolveMissionReadyOriginalCharacterId(troop)),
                        bucket);
                    AddMissionReadyEntryBucket(
                        byPartyAndSpawnTemplate,
                        BuildMissionReadyBucketKey(troop.PartyId, ResolveMissionReadySpawnTemplateId(troop)),
                        bucket);
                    AddMissionReadyEntryBucket(
                        bySpawnTemplate,
                        BuildMissionReadyBucketKey(null, ResolveMissionReadySpawnTemplateId(troop)),
                        bucket);
                }

                int matchedCount = 0;
                int unmatchedCount = 0;
                var unmatchedSamples = new List<string>();
                foreach (object descriptor in missionReadyDescriptors)
                {
                    object readyTroop =
                        TryInvokeMethod(sideObject, "GetReadyTroop", descriptor) ??
                        TryInvokeMethod(sideObject, "GetAllocatedTroop", descriptor);
                    object readyParty =
                        TryInvokeMethod(sideObject, "GetReadyTroopParty", descriptor) ??
                        TryInvokeMethod(sideObject, "GetAllocatedTroopParty", descriptor);
                    string readyPartyId = TryResolveMissionReadyPartyId(readyParty);
                    string readyTroopId = TryGetStringId(readyTroop);

                    MissionReadyEntryBucket matchedBucket =
                        TryTakeMissionReadyEntryBucket(byPartyAndOriginal, BuildMissionReadyBucketKey(readyPartyId, readyTroopId)) ??
                        TryTakeMissionReadyEntryBucket(byOriginal, BuildMissionReadyBucketKey(null, readyTroopId)) ??
                        TryTakeMissionReadyEntryBucket(byPartyAndSpawnTemplate, BuildMissionReadyBucketKey(readyPartyId, readyTroopId)) ??
                        TryTakeMissionReadyEntryBucket(bySpawnTemplate, BuildMissionReadyBucketKey(null, readyTroopId));

                    if (matchedBucket?.Troop != null && !string.IsNullOrWhiteSpace(matchedBucket.Troop.EntryId))
                    {
                        orderedEntryIds.Add(matchedBucket.Troop.EntryId);
                        matchedCount++;
                        continue;
                    }

                    unmatchedCount++;
                    if (unmatchedSamples.Count < 8)
                    {
                        unmatchedSamples.Add(
                            (readyPartyId ?? "party") + "/" +
                            (readyTroopId ?? "troop"));
                    }
                }

                int remainingHealthyCount = sideSnapshot.Troops
                    .Where(troop => troop != null)
                    .Sum(troop =>
                    {
                        string entryId = troop.EntryId;
                        if (string.IsNullOrWhiteSpace(entryId))
                            return 0;

                        int matchedForEntry = orderedEntryIds.Count(candidate =>
                            string.Equals(candidate, entryId, StringComparison.OrdinalIgnoreCase));
                        int healthyForEntry = Math.Max(0, troop.Count - troop.WoundedCount);
                        return Math.Max(0, healthyForEntry - matchedForEntry);
                    });

                ModLogger.Info(
                    "BattleDetector: mission-ready side order built. " +
                    "SideId=" + (sideId ?? "unknown") +
                    " NativeDescriptors=" + missionReadyDescriptors.Count +
                    " Buckets=" + bucketCount +
                    " HealthyTroops=" + healthyTroopTotal +
                    " Matched=" + matchedCount +
                    " Unmatched=" + unmatchedCount +
                    " RemainingHealthyAfterMatch=" + remainingHealthyCount +
                    (unmatchedSamples.Count > 0
                        ? " UnmatchedSamples=[" + string.Join("; ", unmatchedSamples) + "]"
                        : string.Empty) +
                    ".");

                if (string.Equals(
                        sideId,
                        "defender",
                        StringComparison.OrdinalIgnoreCase) &&
                    SiegeAmbushCampaignBattleAdapter.IsCampaignStage(
                        battle,
                        encounterSettlement))
                {
                    bool priorityOrderBuilt =
                        SiegeAmbushCampaignBattleAdapter.TryBuildPriorityDefenderEntryOrder(
                            battle,
                            encounterSettlement,
                            sideSnapshot,
                            out List<string> priorityEntryOrder,
                            out string priorityOrderDiagnostics);
                    if (priorityOrderBuilt)
                    {
                        orderedEntryIds = MergePriorityEntryOrder(
                            priorityEntryOrder,
                            orderedEntryIds);
                    }

                    ModLogger.Info(
                        "BattleDetector: siege-ambush defender priority order resolved. " +
                        "Success=" + priorityOrderBuilt +
                        " FinalOrder=" + orderedEntryIds.Count +
                        " Diagnostics={" + priorityOrderDiagnostics + "}.");
                }
            }
            catch (Exception ex)
            {
                ModLogger.Info(
                    "BattleDetector: failed to build mission-ready side order. " +
                    "SideId=" + (sideId ?? "unknown") +
                    " SideType=" + (sideObject?.GetType().FullName ?? "null") +
                    " Error=" + ex.GetType().Name + ": " + ex.Message + ".");
            }

            return orderedEntryIds;
        }

        private static List<string> MergePriorityEntryOrder(
            IEnumerable<string> priorityEntryOrder,
            IEnumerable<string> missionReadyEntryOrder)
        {
            var mergedOrder = new List<string>();
            var remainingMissionReadyOrder = missionReadyEntryOrder?
                .Where(entryId => !string.IsNullOrWhiteSpace(entryId))
                .ToList() ?? new List<string>();

            foreach (string priorityEntryId in priorityEntryOrder ??
                                                     Enumerable.Empty<string>())
            {
                if (string.IsNullOrWhiteSpace(priorityEntryId))
                    continue;

                mergedOrder.Add(priorityEntryId);
                int matchingIndex = remainingMissionReadyOrder.FindIndex(
                    entryId => string.Equals(
                        entryId,
                        priorityEntryId,
                        StringComparison.OrdinalIgnoreCase));
                if (matchingIndex >= 0)
                    remainingMissionReadyOrder.RemoveAt(matchingIndex);
            }

            mergedOrder.AddRange(remainingMissionReadyOrder);
            return mergedOrder;
        }

        private static List<object> TryGetMissionReadyTroopDescriptors(object sideObject)
        {
            var descriptors = new List<object>();
            if (sideObject == null)
                return descriptors;

            try
            {
                MethodInfo getAllTroopsMethod = sideObject
                    .GetType()
                    .GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                    .FirstOrDefault(method =>
                    {
                        if (!string.Equals(method.Name, "GetAllTroops", StringComparison.Ordinal))
                            return false;

                        ParameterInfo[] parameters = method.GetParameters();
                        return parameters.Length == 1;
                    });
                if (getAllTroopsMethod == null)
                    return descriptors;

                object[] arguments = { null };
                getAllTroopsMethod.Invoke(sideObject, arguments);
                if (!(arguments[0] is System.Collections.IEnumerable enumerable) || arguments[0] is string)
                    return descriptors;

                foreach (object descriptor in enumerable)
                {
                    if (descriptor != null)
                        descriptors.Add(descriptor);
                }
            }
            catch
            {
            }

            return descriptors;
        }

        private static string BuildMissionReadyBucketKey(string partyId, string troopId)
        {
            if (string.IsNullOrWhiteSpace(troopId))
                return null;

            return (partyId ?? string.Empty).Trim() + "|" + troopId.Trim();
        }

        private static string ResolveMissionReadyOriginalCharacterId(TroopStackInfo troop)
        {
            if (troop == null)
                return null;

            return !string.IsNullOrWhiteSpace(troop.OriginalCharacterId)
                ? troop.OriginalCharacterId
                : (!string.IsNullOrWhiteSpace(troop.CharacterId) ? troop.CharacterId : troop.SpawnTemplateId);
        }

        private static string ResolveMissionReadySpawnTemplateId(TroopStackInfo troop)
        {
            if (troop == null)
                return null;

            return !string.IsNullOrWhiteSpace(troop.SpawnTemplateId)
                ? troop.SpawnTemplateId
                : (!string.IsNullOrWhiteSpace(troop.CharacterId) ? troop.CharacterId : troop.OriginalCharacterId);
        }

        private static void AddMissionReadyEntryBucket(
            Dictionary<string, Queue<MissionReadyEntryBucket>> index,
            string key,
            MissionReadyEntryBucket bucket)
        {
            if (index == null || bucket == null || string.IsNullOrWhiteSpace(key))
                return;

            if (!index.TryGetValue(key, out Queue<MissionReadyEntryBucket> queue))
            {
                queue = new Queue<MissionReadyEntryBucket>();
                index[key] = queue;
            }

            queue.Enqueue(bucket);
        }

        private static MissionReadyEntryBucket TryTakeMissionReadyEntryBucket(
            Dictionary<string, Queue<MissionReadyEntryBucket>> index,
            string key)
        {
            if (index == null || string.IsNullOrWhiteSpace(key) || !index.TryGetValue(key, out Queue<MissionReadyEntryBucket> queue))
                return null;

            while (queue.Count > 0)
            {
                MissionReadyEntryBucket bucket = queue.Peek();
                if (bucket?.Troop == null || bucket.RemainingHealthyCount <= 0)
                {
                    queue.Dequeue();
                    continue;
                }

                bucket.RemainingHealthyCount--;
                if (bucket.RemainingHealthyCount <= 0)
                    queue.Dequeue();

                return bucket;
            }

            return null;
        }

        private static string TryResolveMissionReadyPartyId(object partyObject)
        {
            return TryGetStringId(partyObject) ??
                   TryGetStringId(TryGetPropertyValue(partyObject, "MobileParty")) ??
                   TryGetStringId(TryGetPropertyValue(TryGetPropertyValue(partyObject, "MobileParty"), "Party")) ??
                   TryGetStringId(TryGetPropertyValue(partyObject, "Party"));
        }

        private static BattlePartySnapshotMessage BuildBattlePartySnapshot(
            object partyObject,
            string sideId,
            BattleSnapshotMessage snapshot)
        {
            object partyBase = UnwrapPartyBase(partyObject);
            if (partyBase == null)
            {
                ModLogger.Info(
                    "BattleDetector: party snapshot skipped because party base unwrap failed. " +
                    "SideId=" + (sideId ?? "unknown") +
                    " PartyObjectType=" + (partyObject?.GetType().FullName ?? "null") + ".");
                return null;
            }

            List<TroopStackInfo> troops = BuildTroopStacksFromPartySafe(partyBase, sideId, snapshot);
            if (troops.Count == 0)
            {
                ModLogger.Info(
                    "BattleDetector: party snapshot skipped because troop stack build returned 0 entries. " +
                    "SideId=" + (sideId ?? "unknown") +
                    " PartyBaseType=" + partyBase.GetType().FullName +
                    " PartyId=" + (TryGetStringId(partyBase) ?? TryGetStringId(TryGetPropertyValue(partyBase, "MobileParty")) ?? "null") + ".");
                return null;
            }

            string partyId = TryResolveSnapshotPartyId(partyBase);
            string partyName = TryGetPartyName(partyBase);
            bool isMainParty = ReferenceEquals(partyBase, MobileParty.MainParty?.Party);

            return new BattlePartySnapshotMessage
            {
                PartyId = partyId,
                PartyName = partyName,
                CombatGroupId = TryResolveCombatGroupId(partyObject, partyBase, sideId, partyId),
                IsMainParty = isMainParty,
                HasMobileParty = TryResolveMobileParty(partyObject, partyBase) != null,
                TotalManCount = troops.Sum(t => t?.Count ?? 0),
                Modifiers = TryBuildPartyModifierSnapshot(partyObject, partyBase),
                Troops = troops
            };
        }

        private static string TryResolveCombatGroupId(
            object partyObject,
            object partyBase,
            string sideId,
            string partyId)
        {
            string sideKey = string.IsNullOrWhiteSpace(sideId) ? "side" : sideId.Trim();
            string resolvedPartyId = string.IsNullOrWhiteSpace(partyId) ? "unknown-party" : partyId.Trim();
            object mobileParty = TryResolveMobileParty(partyObject, partyBase);
            object army = TryGetPropertyValue(mobileParty, "Army");
            object armyLeaderParty = TryGetPropertyValue(army, "LeaderParty");
            string armyLeaderPartyId = TryGetStringId(armyLeaderParty) ??
                TryGetStringId(TryGetPropertyValue(armyLeaderParty, "Party"));
            if (!string.IsNullOrWhiteSpace(armyLeaderPartyId))
                return sideKey + "|army|" + armyLeaderPartyId.Trim();

            bool isDefender = sideKey.IndexOf("defend", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isSettlementDefenseParty =
                TryGetBoolProperty(mobileParty, "IsGarrison") ||
                TryGetBoolProperty(mobileParty, "IsMilitia") ||
                resolvedPartyId.IndexOf("garrison", StringComparison.OrdinalIgnoreCase) >= 0 ||
                resolvedPartyId.IndexOf("militia", StringComparison.OrdinalIgnoreCase) >= 0;
            if (isDefender && isSettlementDefenseParty)
            {
                object settlement =
                    TryGetPropertyValue(partyBase, "Settlement") ??
                    TryGetPropertyValue(mobileParty, "CurrentSettlement") ??
                    TryGetPropertyValue(mobileParty, "HomeSettlement");
                string settlementId = TryGetStringId(settlement);
                if (!string.IsNullOrWhiteSpace(settlementId))
                    return sideKey + "|settlement-defense|" + settlementId.Trim();
            }

            return sideKey + "|party|" + resolvedPartyId;
        }

        private static string TryResolveSideLeaderPartyId(object sideObject)
        {
            object leaderParty = TryGetPropertyValue(sideObject, "LeaderParty");
            return TryGetStringId(leaderParty) ?? TryGetStringId(TryGetPropertyValue(leaderParty, "MobileParty"));
        }

        private static float TryGetSideMorale(object sideObject)
        {
            float directValue = TryGetFloatProperty(sideObject, "SideMorale");
            if (directValue > 0.01f)
                return directValue;

            return TryConvertToFloat(TryInvokeMethod(sideObject, "GetSideMorale"));
        }

        private static BattlePartyModifierSnapshotMessage TryBuildPartyModifierSnapshot(object partyObject, object partyBase)
        {
            object mobileParty = TryResolveMobileParty(partyObject, partyBase);
            object leaderHeroObject = TryGetPropertyValue(mobileParty, "LeaderHero");
            object ownerHeroObject = TryGetPropertyValue(mobileParty, "Owner");
            object scoutHeroObject = TryGetPropertyValue(mobileParty, "EffectiveScout");
            object quartermasterHeroObject = TryGetPropertyValue(mobileParty, "EffectiveQuartermaster");
            object engineerHeroObject = TryGetPropertyValue(mobileParty, "EffectiveEngineer");
            object surgeonHeroObject = TryGetPropertyValue(mobileParty, "EffectiveSurgeon");

            Hero leaderHero = TryResolveHeroObject(leaderHeroObject);
            Hero ownerHero = TryResolveHeroObject(ownerHeroObject);
            Hero scoutHero = TryResolveHeroObject(scoutHeroObject);
            Hero quartermasterHero = TryResolveHeroObject(quartermasterHeroObject);
            Hero engineerHero = TryResolveHeroObject(engineerHeroObject);
            Hero surgeonHero = TryResolveHeroObject(surgeonHeroObject);
            Hero survivalMedicineHero = surgeonHero ?? leaderHero;
            CharacterObject survivalMedicineCharacter = survivalMedicineHero?.CharacterObject;

            var modifiers = new BattlePartyModifierSnapshotMessage
            {
                LeaderHeroId = TryGetHeroId(leaderHeroObject),
                OwnerHeroId = TryGetHeroId(ownerHeroObject),
                ScoutHeroId = TryGetHeroId(scoutHeroObject),
                QuartermasterHeroId = TryGetHeroId(quartermasterHeroObject),
                EngineerHeroId = TryGetHeroId(engineerHeroObject),
                SurgeonHeroId = TryGetHeroId(surgeonHeroObject),
                LeaderKingdomHasFraternalFleetDoctrine = leaderHero?.Clan?.Kingdom?.ActivePolicies?.Any(policy =>
                    policy != null && string.Equals(policy.StringId, "policy_fraternal_fleet_doctrine", StringComparison.Ordinal)) == true,
                Morale = TryGetFloatProperty(mobileParty, "Morale"),
                RecentEventsMorale = TryGetFloatProperty(mobileParty, "RecentEventsMorale"),
                MoraleChange = TryGetFloatProperty(partyObject, "GainedMorale", "MoraleChange"),
                ContributionToBattle = TryGetIntProperty(partyObject, "ContributionToBattle"),
                LeaderLeadershipSkill = TryGetCharacterSkillValue(leaderHero, "Leadership"),
                LeaderTacticsSkill = TryGetCharacterSkillValue(leaderHero, "Tactics"),
                ScoutScoutingSkill = TryGetCharacterSkillValue(scoutHero, "Scouting"),
                QuartermasterStewardSkill = TryGetCharacterSkillValue(quartermasterHero, "Steward"),
                EngineerEngineeringSkill = TryGetCharacterSkillValue(engineerHero, "Engineering"),
                LeaderMedicineSkill = TryGetCharacterSkillValue(leaderHero, "Medicine"),
                SurgeonMedicineSkill = TryGetCharacterSkillValue(surgeonHero, "Medicine"),
                SurvivalMedicineSkill = TryGetCharacterSkillValue(survivalMedicineCharacter, "Medicine"),
                PartyLeaderPerkIds = TryGetHeroPerkIdsByPartyRoles(leaderHero, "PartyLeader"),
                ArmyCommanderPerkIds = TryGetHeroPerkIdsByPartyRoles(leaderHero, "ArmyCommander"),
                CaptainPerkIds = TryGetHeroPerkIdsByPartyRoles(leaderHero, "Captain"),
                ScoutPerkIds = TryGetHeroPerkIdsByPartyRoles(scoutHero, "Scout"),
                QuartermasterPerkIds = TryGetHeroPerkIdsByPartyRoles(quartermasterHero, "Quartermaster"),
                EngineerPerkIds = TryGetHeroPerkIdsByPartyRoles(engineerHero, "Engineer"),
                SurgeonPerkIds = TryGetHeroPerkIdsByPartyRoles(survivalMedicineHero, "Surgeon")
            };

            return HasPartyModifierData(modifiers) ? modifiers : null;
        }

        private static object TryResolveMobileParty(object partyObject, object partyBase)
        {
            if (partyBase is MobileParty directMobileParty)
                return directMobileParty;

            return TryGetPropertyValue(partyBase, "MobileParty")
                ?? TryGetPropertyValue(partyObject, "MobileParty")
                ?? TryGetPropertyValue(TryGetPropertyValue(partyObject, "Party"), "MobileParty")
                ?? TryGetPropertyValue(TryGetPropertyValue(partyObject, "PartyBase"), "MobileParty");
        }

        private static IEnumerable<object> EnumerateBattleParties(object sideObject)
        {
            if (sideObject == null)
                yield break;

            foreach (string propertyName in new[] { "Parties", "BattleParties", "PartiesOnSide", "MemberParties", "MapEventPartySides", "PartyBases", "MobileParties" })
            {
                object collection = TryGetPropertyValue(sideObject, propertyName);
                if (!(collection is System.Collections.IEnumerable enumerable) || collection is string)
                    continue;

                foreach (object item in enumerable)
                {
                    if (item != null)
                        yield return item;
                }

                ModLogger.Info(
                    "BattleDetector: enumerated battle parties via property '" + propertyName + "'. " +
                    "SideType=" + sideObject.GetType().FullName + ".");

                yield break;
            }

            if (sideObject is System.Collections.IEnumerable selfEnumerable && !(sideObject is string))
            {
                foreach (object item in selfEnumerable)
                {
                    if (item != null)
                        yield return item;
                }

                ModLogger.Info(
                    "BattleDetector: enumerated battle parties via self-enumerable side object. " +
                    "SideType=" + sideObject.GetType().FullName + ".");
            }
        }

        private static object UnwrapPartyBase(object partyObject)
        {
            if (partyObject == null)
                return null;

            foreach (string propertyName in new[] { "Party", "PartyBase", "MobileParty", "MapEventParty", "PartyComponent" })
            {
                object nested = TryGetPropertyValue(partyObject, propertyName);
                if (nested == null)
                    continue;

                object nestedPartyBase = TryGetPropertyValue(nested, "Party") ?? TryGetPropertyValue(nested, "PartyBase");
                if (nestedPartyBase != null)
                    return nestedPartyBase;

                if (TryGetPropertyValue(nested, "MemberRoster") != null || TryGetPropertyValue(nested, "Roster") != null)
                    return nested;
            }

            return TryGetPropertyValue(partyObject, "MemberRoster") != null || TryGetPropertyValue(partyObject, "Roster") != null
                ? partyObject
                : null;
        }

        private static List<TroopStackInfo> BuildTroopStacksFromPartySafe(
            object partyBase,
            string sideId,
            BattleSnapshotMessage snapshot)
        {
            var troops = new List<TroopStackInfo>();
            if (partyBase == null)
                return troops;

            try
            {
                object memberRoster = TryGetPropertyValue(partyBase, "MemberRoster");
                if (memberRoster == null)
                {
                    ModLogger.Info(
                        "BattleDetector: party troop build missing MemberRoster. " +
                        "SideId=" + (sideId ?? "unknown") +
                        " PartyBaseType=" + partyBase.GetType().FullName + ".");
                    return troops;
                }

                object troopRoster = TryInvokeMethod(memberRoster, "GetTroopRoster");
                if (troopRoster == null)
                {
                    troopRoster = TryGetPropertyValue(memberRoster, "TroopRoster") ?? TryGetPropertyValue(memberRoster, "_roster");
                }
                if (!(troopRoster is System.Collections.IEnumerable enumerable))
                {
                    ModLogger.Info(
                        "BattleDetector: party troop build missing enumerable troop roster. " +
                        "SideId=" + (sideId ?? "unknown") +
                        " PartyBaseType=" + partyBase.GetType().FullName +
                        " MemberRosterType=" + memberRoster.GetType().FullName +
                        " TroopRosterType=" + (troopRoster?.GetType().FullName ?? "null") + ".");
                    return troops;
                }

                var rosterCharacters = new List<object>();
                var rosterElements = new List<object>();
                foreach (object element in enumerable)
                {
                    if (element == null)
                        continue;

                    rosterElements.Add(element);
                    object character = TryGetPropertyValue(element, "Character");
                    if (character != null)
                        rosterCharacters.Add(character);
                }

                string partyId = TryResolveSnapshotPartyId(partyBase);
                foreach (object element in rosterElements)
                {
                    object character = TryGetPropertyValue(element, "Character");
                    if (character == null)
                        continue;

                    troops.AddRange(BuildTroopStacksForCharacterVariants(
                        character,
                        sideId,
                        partyId,
                        TryGetIntProperty(element, "Number"),
                        TryGetIntProperty(element, "WoundedNumber"),
                        rosterCharacters,
                        assignExplicitEntryIds: true,
                        snapshot: snapshot));
                }
            }
            catch (Exception ex)
            {
                ModLogger.Info("BattleDetector: failed to build side party troop stacks: " + ex.Message);
            }

            string partyIdForLog = TryGetStringId(partyBase) ?? TryGetStringId(TryGetPropertyValue(partyBase, "MobileParty")) ?? "party";
            LogTroopStackMappings("side-party " + (sideId ?? "unknown") + "/" + partyIdForLog, troops);
            return troops;
        }

        private sealed class CombatEquipmentVariantSnapshot
        {
            public string Signature { get; set; }
            public int SampledCount { get; set; }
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
        }

        public sealed class CoopRoleMatrixStreamEntryDefinition
        {
            public string MatrixId { get; set; }
            public int MatrixIndex { get; set; }
            public string Name { get; set; }
            public string[] RoleIds { get; set; } = new string[4];
            public string[] ItemIds { get; set; } = new string[4];
            public bool IsMounted { get; set; }
            public bool IsRanged { get; set; }
            public bool HasShield { get; set; }
            public bool HasThrown { get; set; }
            public TroopStackInfo TemplateTroop { get; set; }

            public string SlotSummary
            {
                get
                {
                    return string.Join("/", RoleIds ?? Array.Empty<string>());
                }
            }
        }

        private enum RoleMatrixSlotRole
        {
            Empty = 0,
            Bow = 1,
            Crossbow = 2,
            Bolt = 3,
            Arrow = 4,
            Throwing = 5,
            Shield = 6,
            OneHanded = 7,
            Bastard = 8,
            TwoHanded = 9,
            Polearm = 10
        }

        private sealed class WeaponSlotMatrixPalette
        {
            public string OneHandedId { get; set; }
            public string BastardId { get; set; }
            public string TwoHandedId { get; set; }
            public string PolearmId { get; set; }
            public string ShieldId { get; set; }
            public string BowId { get; set; }
            public string ArrowId { get; set; }
            public string CrossbowId { get; set; }
            public string BoltId { get; set; }
            public string ThrowingId { get; set; }
            public string HorseId { get; set; }
            public string HorseHarnessId { get; set; }
            public List<string> FiveModeWeaponIds { get; } = new List<string>();
            public CombatEquipmentVariantSnapshot ArmorSeed { get; set; }
        }

        private sealed class WeaponSlotMatrixLayout
        {
            public string MatrixId { get; set; }
            public int MatrixIndex { get; set; }
            public string Name { get; set; }
            public string[] RoleIds { get; set; } = new string[4];
            public string[] ItemIds { get; set; } = new string[4];
            public bool IsMounted { get; set; }
            public bool IsRanged { get; set; }
            public bool HasShield { get; set; }
            public bool HasThrown { get; set; }
        }

        private sealed class CoopTestBattleMultiplayerSeed
        {
            public string CharacterId { get; set; }
            public string TroopName { get; set; }
            public string CultureId { get; set; }
            public int Tier { get; set; }
            public bool IsMounted { get; set; }
            public bool IsRanged { get; set; }
            public bool HasShield { get; set; }
            public bool HasThrown { get; set; }
            public int SkillOneHanded { get; set; }
            public int SkillTwoHanded { get; set; }
            public int SkillPolearm { get; set; }
            public int SkillBow { get; set; }
            public int SkillCrossbow { get; set; }
            public int SkillThrowing { get; set; }
            public int SkillRiding { get; set; }
            public int SkillAthletics { get; set; }
            public int SkillRoguery { get; set; }
            public CombatEquipmentVariantSnapshot ArmorSeed { get; set; }
            public List<CombatEquipmentVariantSnapshot> EquipmentVariants { get; set; } = new List<CombatEquipmentVariantSnapshot>();
            public string Source { get; set; }
        }

        private static List<TroopStackInfo> BuildTroopStacksForCharacterVariants(
            object characterObject,
            string sideId,
            string partyId,
            int totalCount,
            int woundedCount,
            List<object> rosterCharacters,
            bool assignExplicitEntryIds,
            BattleSnapshotMessage snapshot = null)
        {
            var troops = new List<TroopStackInfo>();
            if (characterObject == null || totalCount <= 0)
                return troops;

            string originalCharacterId = TryGetStringId(characterObject);
            string spawnTemplateId = GetMissionSafeCharacterId(characterObject, rosterCharacters);
            List<CombatEquipmentVariantSnapshot> equipmentVariants = BuildCombatEquipmentVariants(
                characterObject,
                totalCount,
                snapshot);
            bool hasSampledVariantCounts = equipmentVariants.Any(variant => variant != null && variant.SampledCount > 0);
            int activeVariantCount = Math.Max(1, Math.Min(totalCount, equipmentVariants.Count > 0 ? equipmentVariants.Count : 1));
            int clampedWoundedCount = Math.Max(0, Math.Min(totalCount, woundedCount));
            int assignedTroops = 0;
            int assignedWounded = 0;

            for (int variantIndex = 0; variantIndex < activeVariantCount; variantIndex++)
            {
                CombatEquipmentVariantSnapshot variant =
                    equipmentVariants.Count > variantIndex ? equipmentVariants[variantIndex] : null;
                int variantTroopCount = hasSampledVariantCounts && variant != null && variant.SampledCount > 0
                    ? variant.SampledCount
                    : GetDistributedVariantCount(totalCount, activeVariantCount, variantIndex);
                if (variantTroopCount <= 0)
                    continue;

                int variantWoundedCount = hasSampledVariantCounts
                    ? GetDistributedVariantWoundedCount(
                        clampedWoundedCount,
                        totalCount,
                        variantTroopCount,
                        assignedTroops,
                        assignedWounded)
                    : Math.Min(
                        variantTroopCount,
                        GetDistributedVariantCount(clampedWoundedCount, activeVariantCount, variantIndex));

                var stack = new TroopStackInfo
                {
                    SideId = sideId,
                    PartyId = partyId,
                    CharacterId = spawnTemplateId,
                    OriginalCharacterId = originalCharacterId,
                    CampaignFormationClass = TryGetCampaignFormationClassName(characterObject),
                    SpawnTemplateId = spawnTemplateId,
                    CultureId = CanonicalizeSnapshotCultureId(TryGetCultureId(characterObject)),
                    HasShield = TryGetCharacterHasShield(characterObject),
                    HasThrown = TryGetCharacterHasThrown(characterObject),
                    IsRanged = TryGetCharacterIsRanged(characterObject),
                    TroopName = TryGetPropertyValue(characterObject, "Name")?.ToString() ?? TryGetStringId(characterObject),
                    Tier = TryGetIntProperty(characterObject, "Tier"),
                    IsMounted = TryGetBoolProperty(characterObject, "IsMounted"),
                    IsHero = TryGetBoolProperty(characterObject, "IsHero"),
                    Count = variantTroopCount,
                    WoundedCount = variantWoundedCount
                };

                if (assignExplicitEntryIds)
                    stack.EntryId = BuildVariantAwareEntryId(sideId, partyId, originalCharacterId, spawnTemplateId, variantIndex, activeVariantCount);

                if (variant != null)
                    ApplyCombatEquipmentSnapshot(stack, variant);
                else
                    ApplyCombatEquipmentSnapshot(stack, characterObject, snapshot);

                ApplyCombatProfileSnapshot(stack, characterObject);
                ApplyHeroIdentitySnapshot(stack, characterObject);
                troops.Add(stack);
                assignedTroops += variantTroopCount;
                assignedWounded += variantWoundedCount;
            }

            return troops;
        }

        private static int GetDistributedVariantCount(int total, int bucketCount, int bucketIndex)
        {
            if (total <= 0 || bucketCount <= 0 || bucketIndex < 0 || bucketIndex >= bucketCount)
                return 0;

            int baseCount = total / bucketCount;
            int remainder = total % bucketCount;
            return baseCount + (bucketIndex < remainder ? 1 : 0);
        }

        private static int GetDistributedVariantWoundedCount(
            int totalWounded,
            int totalCount,
            int variantTroopCount,
            int assignedTroops,
            int assignedWounded)
        {
            if (totalWounded <= 0 || totalCount <= 0 || variantTroopCount <= 0)
                return 0;

            int remainingWounded = Math.Max(0, totalWounded - assignedWounded);
            int remainingTroops = Math.Max(0, totalCount - assignedTroops);
            if (remainingWounded == 0 || remainingTroops == 0)
                return 0;

            if (assignedTroops + variantTroopCount >= totalCount)
                return Math.Min(variantTroopCount, remainingWounded);

            int distributed = (int)Math.Round(
                (double)remainingWounded * variantTroopCount / remainingTroops,
                MidpointRounding.AwayFromZero);
            return Math.Max(0, Math.Min(variantTroopCount, Math.Min(remainingWounded, distributed)));
        }

        private static string BuildVariantAwareEntryId(
            string sideId,
            string partyId,
            string originalCharacterId,
            string spawnTemplateId,
            int variantIndex,
            int variantCount)
        {
            string canonicalSideId = string.IsNullOrWhiteSpace(sideId) ? "unknown" : sideId;
            string canonicalPartyId = string.IsNullOrWhiteSpace(partyId) ? "party" : partyId;
            string canonicalOriginalCharacterId = string.IsNullOrWhiteSpace(originalCharacterId) ? "unknown" : originalCharacterId;
            string canonicalCharacterId = string.IsNullOrWhiteSpace(spawnTemplateId) ? "unknown" : spawnTemplateId;
            if (variantCount <= 1)
                return canonicalSideId + "|" + canonicalPartyId + "|" + canonicalOriginalCharacterId + "|" + canonicalCharacterId;

            return canonicalSideId + "|" + canonicalPartyId + "|" + canonicalOriginalCharacterId + "|" + canonicalCharacterId + "|variant-" + (variantIndex + 1);
        }

        private static List<CombatEquipmentVariantSnapshot> BuildCombatEquipmentVariants(
            object characterObject,
            int totalCount,
            BattleSnapshotMessage snapshot = null)
        {
            List<CombatEquipmentVariantSnapshot> sampledVariants = BuildRandomBattleEquipmentVariants(
                characterObject,
                totalCount,
                snapshot);
            if (sampledVariants.Count > 0)
                return sampledVariants;

            var allEquipments = EnumerateCharacterEquipments(characterObject)
                .Where(equipment => equipment != null)
                .ToList();
            if (allEquipments.Count == 0)
                return new List<CombatEquipmentVariantSnapshot>();

            List<object> preferredEquipments = allEquipments
                .Where(equipment => !TryGetBoolProperty(equipment, "IsCivilian"))
                .ToList();
            if (preferredEquipments.Count == 0)
                preferredEquipments = allEquipments;

            var variants = new List<CombatEquipmentVariantSnapshot>();
            var seenSignatures = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (object equipment in preferredEquipments)
            {
                CombatEquipmentVariantSnapshot variant = BuildCombatEquipmentVariantSnapshot(equipment, snapshot);
                string signature = variant?.Signature ?? string.Empty;
                if (!seenSignatures.Add(signature))
                    continue;

                variants.Add(variant);
            }

            return variants;
        }

        private static List<CombatEquipmentVariantSnapshot> BuildRandomBattleEquipmentVariants(
            object characterObject,
            int totalCount,
            BattleSnapshotMessage snapshot = null)
        {
            var variants = new List<CombatEquipmentVariantSnapshot>();
            if (characterObject == null || totalCount <= 0)
                return variants;

            var bySignature = new Dictionary<string, CombatEquipmentVariantSnapshot>(StringComparer.OrdinalIgnoreCase);
            for (int sampleIndex = 0; sampleIndex < totalCount; sampleIndex++)
            {
                object equipment = TryResolveRandomBattleEquipment(characterObject);
                if (equipment == null)
                    break;

                CombatEquipmentVariantSnapshot variant = BuildCombatEquipmentVariantSnapshot(equipment, snapshot);
                if (variant == null)
                    continue;

                string signature = variant.Signature ?? string.Empty;
                if (bySignature.TryGetValue(signature, out CombatEquipmentVariantSnapshot existing))
                {
                    existing.SampledCount++;
                    continue;
                }

                variant.SampledCount = 1;
                bySignature[signature] = variant;
                variants.Add(variant);
            }

            if (variants.Sum(variant => variant?.SampledCount ?? 0) != totalCount)
                return new List<CombatEquipmentVariantSnapshot>();

            return variants;
        }

        private static CombatEquipmentVariantSnapshot BuildCombatEquipmentVariantSnapshot(object equipment, BattleSnapshotMessage snapshot = null)
        {
            if (equipment == null)
                return null;

            var variant = new CombatEquipmentVariantSnapshot
            {
                CombatItem0Id = TryGetEquipmentSlotItemId(equipment, EquipmentIndex.Weapon0),
                CombatItem0Amount = TryGetEquipmentSlotItemAmount(equipment, EquipmentIndex.Weapon0),
                CombatItem1Id = TryGetEquipmentSlotItemId(equipment, EquipmentIndex.Weapon1),
                CombatItem1Amount = TryGetEquipmentSlotItemAmount(equipment, EquipmentIndex.Weapon1),
                CombatItem2Id = TryGetEquipmentSlotItemId(equipment, EquipmentIndex.Weapon2),
                CombatItem2Amount = TryGetEquipmentSlotItemAmount(equipment, EquipmentIndex.Weapon2),
                CombatItem3Id = TryGetEquipmentSlotItemId(equipment, EquipmentIndex.Weapon3),
                CombatItem3Amount = TryGetEquipmentSlotItemAmount(equipment, EquipmentIndex.Weapon3),
                CombatHeadId = TryGetEquipmentSlotItemId(equipment, EquipmentIndex.Head),
                CombatBodyId = TryGetEquipmentSlotItemId(equipment, EquipmentIndex.Body),
                CombatLegId = TryGetEquipmentSlotItemId(equipment, EquipmentIndex.Leg),
                CombatGlovesId = TryGetEquipmentSlotItemId(equipment, EquipmentIndex.Gloves),
                CombatCapeId = TryGetEquipmentSlotItemId(equipment, EquipmentIndex.Cape),
                CombatHorseId = TryGetEquipmentSlotItemId(equipment, EquipmentIndex.Horse),
                CombatHorseHarnessId = TryGetEquipmentSlotItemId(equipment, EquipmentIndex.HorseHarness)
            };

            ApplyCraftedWeaponSlotSnapshot(
                snapshot,
                equipment,
                EquipmentIndex.Weapon0,
                variant.CombatItem0Id,
                out string combatItem0CraftedWeaponKey,
                out string combatItem0ModifierId);
            variant.CombatItem0CraftedWeaponKey = combatItem0CraftedWeaponKey;
            variant.CombatItem0ModifierId = combatItem0ModifierId;

            ApplyCraftedWeaponSlotSnapshot(
                snapshot,
                equipment,
                EquipmentIndex.Weapon1,
                variant.CombatItem1Id,
                out string combatItem1CraftedWeaponKey,
                out string combatItem1ModifierId);
            variant.CombatItem1CraftedWeaponKey = combatItem1CraftedWeaponKey;
            variant.CombatItem1ModifierId = combatItem1ModifierId;

            ApplyCraftedWeaponSlotSnapshot(
                snapshot,
                equipment,
                EquipmentIndex.Weapon2,
                variant.CombatItem2Id,
                out string combatItem2CraftedWeaponKey,
                out string combatItem2ModifierId);
            variant.CombatItem2CraftedWeaponKey = combatItem2CraftedWeaponKey;
            variant.CombatItem2ModifierId = combatItem2ModifierId;

            ApplyCraftedWeaponSlotSnapshot(
                snapshot,
                equipment,
                EquipmentIndex.Weapon3,
                variant.CombatItem3Id,
                out string combatItem3CraftedWeaponKey,
                out string combatItem3ModifierId);
            variant.CombatItem3CraftedWeaponKey = combatItem3CraftedWeaponKey;
            variant.CombatItem3ModifierId = combatItem3ModifierId;

            variant.Signature = string.Join("|", new[]
            {
                variant.CombatItem0Id ?? string.Empty,
                variant.CombatItem0Amount?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty,
                variant.CombatItem0CraftedWeaponKey ?? string.Empty,
                variant.CombatItem0ModifierId ?? string.Empty,
                variant.CombatItem1Id ?? string.Empty,
                variant.CombatItem1Amount?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty,
                variant.CombatItem1CraftedWeaponKey ?? string.Empty,
                variant.CombatItem1ModifierId ?? string.Empty,
                variant.CombatItem2Id ?? string.Empty,
                variant.CombatItem2Amount?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty,
                variant.CombatItem2CraftedWeaponKey ?? string.Empty,
                variant.CombatItem2ModifierId ?? string.Empty,
                variant.CombatItem3Id ?? string.Empty,
                variant.CombatItem3Amount?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty,
                variant.CombatItem3CraftedWeaponKey ?? string.Empty,
                variant.CombatItem3ModifierId ?? string.Empty,
                variant.CombatHeadId ?? string.Empty,
                variant.CombatBodyId ?? string.Empty,
                variant.CombatLegId ?? string.Empty,
                variant.CombatGlovesId ?? string.Empty,
                variant.CombatCapeId ?? string.Empty,
                variant.CombatHorseId ?? string.Empty,
                variant.CombatHorseHarnessId ?? string.Empty
            });
            return variant;
        }

        private static void LogTroopStackMappings(string source, List<TroopStackInfo> troops)
        {
            if (troops == null || troops.Count == 0)
                return;

            IEnumerable<string> mappings = troops
                .Where(troop => troop != null)
                .Take(24)
                .Select(troop =>
                    (troop.OriginalCharacterId ?? "null") +
                    " -> " +
                    ((!string.IsNullOrWhiteSpace(troop.SpawnTemplateId) ? troop.SpawnTemplateId : troop.CharacterId) ?? "null") +
                    " x" + troop.Count +
                    " culture=" + (troop.CultureId ?? "null") +
                    " ranged=" + troop.IsRanged +
                    " shield=" + troop.HasShield +
                    " thrown=" + troop.HasThrown +
                    FormatHeroIdentitySummary(troop) +
                    FormatCombatProfileSummary(troop) +
                    FormatCombatEquipmentSummary(troop));

            ModLogger.Info(
                "BattleDetector: troop stack mapping summary (" + (source ?? "unknown") + ") = [" +
                string.Join("; ", mappings) +
                "].");
        }

        private static void LogSnapshotMappings(string source, BattleSnapshotMessage snapshot)
        {
            if (snapshot?.Sides == null || snapshot.Sides.Count == 0)
                return;

            IEnumerable<string> mappings = snapshot.Sides
                .Where(side => side?.Troops != null)
                .SelectMany(side => side.Troops)
                .Where(troop => troop != null)
                .Take(32)
                .Select(troop =>
                    (troop.SideId ?? "side") + "/" +
                    (troop.PartyId ?? "party") + "/" +
                    (troop.EntryId ?? "entry") + ": " +
                    (troop.OriginalCharacterId ?? "null") +
                    " -> " +
                    ((!string.IsNullOrWhiteSpace(troop.SpawnTemplateId) ? troop.SpawnTemplateId : troop.CharacterId) ?? "null") +
                    " culture=" + (troop.CultureId ?? "null") +
                    " ranged=" + troop.IsRanged +
                    " shield=" + troop.HasShield +
                    " thrown=" + troop.HasThrown +
                    FormatHeroIdentitySummary(troop) +
                    FormatCombatProfileSummary(troop) +
                    FormatCombatEquipmentSummary(troop));

            ModLogger.Info(
                "BattleDetector: snapshot mapping summary (" + (source ?? "unknown") + ") = [" +
                string.Join("; ", mappings) +
                "].");

            IEnumerable<string> partyModifierMappings = snapshot.Sides
                .Where(side => side?.Parties != null)
                .SelectMany(side => side.Parties.Select(party => FormatPartyModifierSummary(side, party)))
                .Where(summary => !string.IsNullOrWhiteSpace(summary))
                .Take(24);
            if (partyModifierMappings.Any())
            {
                ModLogger.Info(
                    "BattleDetector: party modifier summary (" + (source ?? "unknown") + ") = [" +
                    string.Join("; ", partyModifierMappings) +
                    "].");
            }
        }

        private static string FormatPartyModifierSummary(BattleSideSnapshotMessage side, BattlePartySnapshotMessage party)
        {
            if (side == null || party == null)
                return null;

            BattlePartyModifierSnapshotMessage modifiers = party.Modifiers;
            bool hasAnyData =
                !string.IsNullOrWhiteSpace(side.LeaderPartyId) ||
                Math.Abs(side.SideMorale) > 0.01f ||
                HasPartyModifierData(modifiers);
            if (!hasAnyData)
                return null;

            var parts = new List<string>
            {
                (side.SideId ?? "side") + "/" + (party.PartyId ?? "party")
            };

            if (!string.IsNullOrWhiteSpace(side.LeaderPartyId) &&
                string.Equals(side.LeaderPartyId, party.PartyId, StringComparison.OrdinalIgnoreCase))
            {
                parts.Add("LeaderParty=True");
            }

            if (Math.Abs(side.SideMorale) > 0.01f)
                parts.Add("SideMorale=" + side.SideMorale.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));

            if (modifiers != null)
            {
                AddPartyModifierSummaryPart(parts, "Leader", modifiers.LeaderHeroId);
                AddPartyModifierSummaryPart(parts, "Owner", modifiers.OwnerHeroId);
                AddPartyModifierSummaryPart(parts, "Scout", modifiers.ScoutHeroId);
                AddPartyModifierSummaryPart(parts, "QM", modifiers.QuartermasterHeroId);
                AddPartyModifierSummaryPart(parts, "Eng", modifiers.EngineerHeroId);
                AddPartyModifierSummaryPart(parts, "Surg", modifiers.SurgeonHeroId);

                if (Math.Abs(modifiers.Morale) > 0.01f)
                    parts.Add("Morale=" + modifiers.Morale.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
                if (Math.Abs(modifiers.RecentEventsMorale) > 0.01f)
                    parts.Add("Recent=" + modifiers.RecentEventsMorale.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
                if (Math.Abs(modifiers.MoraleChange) > 0.01f)
                    parts.Add("MoraleChange=" + modifiers.MoraleChange.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
                if (modifiers.ContributionToBattle > 0)
                    parts.Add("Contribution=" + modifiers.ContributionToBattle);

                if (modifiers.LeaderLeadershipSkill > 0 || modifiers.LeaderTacticsSkill > 0)
                    parts.Add("LeaderSkills=" + modifiers.LeaderLeadershipSkill + "/" + modifiers.LeaderTacticsSkill);
                if (modifiers.ScoutScoutingSkill > 0)
                    parts.Add("ScoutSkill=" + modifiers.ScoutScoutingSkill);
                if (modifiers.QuartermasterStewardSkill > 0)
                    parts.Add("QMSkill=" + modifiers.QuartermasterStewardSkill);
                if (modifiers.EngineerEngineeringSkill > 0)
                    parts.Add("EngSkill=" + modifiers.EngineerEngineeringSkill);
                if (modifiers.LeaderMedicineSkill > 0)
                    parts.Add("LeaderMedSkill=" + modifiers.LeaderMedicineSkill);
                if (modifiers.SurgeonMedicineSkill > 0)
                    parts.Add("SurgSkill=" + modifiers.SurgeonMedicineSkill);

                string rolePerks = FormatRolePerkCountSummary(modifiers);
                if (!string.IsNullOrWhiteSpace(rolePerks))
                    parts.Add("RolePerks[" + rolePerks + "]");
            }

            return string.Join(" ", parts);
        }

        private static void AddPartyModifierSummaryPart(List<string> parts, string label, string value)
        {
            if (parts == null || string.IsNullOrWhiteSpace(label) || string.IsNullOrWhiteSpace(value))
                return;

            parts.Add(label + "=" + value);
        }

        private static string FormatRolePerkCountSummary(BattlePartyModifierSnapshotMessage modifiers)
        {
            if (modifiers == null)
                return string.Empty;

            var parts = new List<string>();
            AddRolePerkCountSummaryPart(parts, "PL", modifiers.PartyLeaderPerkIds);
            AddRolePerkCountSummaryPart(parts, "AC", modifiers.ArmyCommanderPerkIds);
            AddRolePerkCountSummaryPart(parts, "Cap", modifiers.CaptainPerkIds);
            AddRolePerkCountSummaryPart(parts, "Sc", modifiers.ScoutPerkIds);
            AddRolePerkCountSummaryPart(parts, "QM", modifiers.QuartermasterPerkIds);
            AddRolePerkCountSummaryPart(parts, "Eng", modifiers.EngineerPerkIds);
            AddRolePerkCountSummaryPart(parts, "Surg", modifiers.SurgeonPerkIds);
            return string.Join(",", parts);
        }

        private static void AddRolePerkCountSummaryPart(List<string> parts, string label, List<string> perkIds)
        {
            if (parts == null || string.IsNullOrWhiteSpace(label) || perkIds == null || perkIds.Count <= 0)
                return;

            parts.Add(label + "=" + perkIds.Count);
        }

        private static bool HasPartyModifierData(BattlePartyModifierSnapshotMessage modifiers)
        {
            if (modifiers == null)
                return false;

            return
                !string.IsNullOrWhiteSpace(modifiers.LeaderHeroId) ||
                !string.IsNullOrWhiteSpace(modifiers.OwnerHeroId) ||
                !string.IsNullOrWhiteSpace(modifiers.ScoutHeroId) ||
                !string.IsNullOrWhiteSpace(modifiers.QuartermasterHeroId) ||
                !string.IsNullOrWhiteSpace(modifiers.EngineerHeroId) ||
                !string.IsNullOrWhiteSpace(modifiers.SurgeonHeroId) ||
                Math.Abs(modifiers.Morale) > 0.01f ||
                Math.Abs(modifiers.RecentEventsMorale) > 0.01f ||
                Math.Abs(modifiers.MoraleChange) > 0.01f ||
                modifiers.ContributionToBattle > 0 ||
                modifiers.LeaderLeadershipSkill > 0 ||
                modifiers.LeaderTacticsSkill > 0 ||
                modifiers.ScoutScoutingSkill > 0 ||
                modifiers.QuartermasterStewardSkill > 0 ||
                modifiers.EngineerEngineeringSkill > 0 ||
                modifiers.LeaderMedicineSkill > 0 ||
                modifiers.SurgeonMedicineSkill > 0 ||
                (modifiers.PartyLeaderPerkIds?.Count ?? 0) > 0 ||
                (modifiers.ArmyCommanderPerkIds?.Count ?? 0) > 0 ||
                (modifiers.CaptainPerkIds?.Count ?? 0) > 0 ||
                (modifiers.ScoutPerkIds?.Count ?? 0) > 0 ||
                (modifiers.QuartermasterPerkIds?.Count ?? 0) > 0 ||
                (modifiers.EngineerPerkIds?.Count ?? 0) > 0 ||
                (modifiers.SurgeonPerkIds?.Count ?? 0) > 0;
        }

        private static List<TroopStackInfo> BuildLegacyTroopsFromSnapshot(BattleSnapshotMessage snapshot)
        {
            if (snapshot?.Sides == null || snapshot.Sides.Count == 0)
                return null;

            BattleSideSnapshotMessage playerSide = snapshot.Sides.FirstOrDefault(side => side != null && side.IsPlayerSide);
            BattleSideSnapshotMessage fallbackSide = playerSide ?? snapshot.Sides.FirstOrDefault(side => side != null);
            return fallbackSide?.Troops;
        }

        private static int BuildLegacyArmySizeFromSnapshot(BattleSnapshotMessage snapshot)
        {
            if (snapshot?.Sides == null || snapshot.Sides.Count == 0)
                return 0;

            BattleSideSnapshotMessage playerSide = snapshot.Sides.FirstOrDefault(side => side != null && side.IsPlayerSide);
            BattleSideSnapshotMessage fallbackSide = playerSide ?? snapshot.Sides.FirstOrDefault(side => side != null);
            return fallbackSide?.TotalManCount ?? 0;
        }

        private static object TryGetCurrentBattleObject()
        {
            try
            {
                var campaignAssembly = typeof(TaleWorlds.CampaignSystem.Campaign).Assembly;
                Type typeA = campaignAssembly.GetType("TaleWorlds.CampaignSystem.Encounters.PlayerEncounter");
                Type typeB = campaignAssembly.GetType("TaleWorlds.CampaignSystem.PlayerEncounter");
                Type playerEncounterType = typeA ?? typeB;
                if (playerEncounterType == null)
                {
                    ModLogger.Info("BattleDetector: TryGetCurrentBattleObject failed because PlayerEncounter type was not found.");
                    return null;
                }

                object currentEncounter = TryGetStaticPropertyValue(playerEncounterType, "Current");
                object directBattle = TryGetStaticPropertyValue(playerEncounterType, "Battle");
                if (directBattle != null)
                {
                    ModLogger.Info("BattleDetector: TryGetCurrentBattleObject resolved via PlayerEncounter.Battle.");
                    return directBattle;
                }

                object encounteredBattle = TryGetStaticPropertyValue(playerEncounterType, "EncounteredBattle");
                if (encounteredBattle != null)
                {
                    ModLogger.Info("BattleDetector: TryGetCurrentBattleObject resolved via PlayerEncounter.EncounteredBattle.");
                    return encounteredBattle;
                }

                object currentEncounterBattle = TryGetPropertyValue(currentEncounter, "Battle") ?? TryGetPropertyValue(currentEncounter, "_mapEvent");
                if (currentEncounterBattle != null)
                {
                    ModLogger.Info("BattleDetector: TryGetCurrentBattleObject resolved via PlayerEncounter.Current.Battle/_mapEvent.");
                    return currentEncounterBattle;
                }

                object currentEncounteredParty = TryGetPropertyValue(currentEncounter, "EncounteredParty") ?? TryGetPropertyValue(currentEncounter, "_encounteredParty");
                object currentEncounterPartyBattle =
                    TryGetPropertyValue(currentEncounteredParty, "MapEvent") ??
                    TryGetPropertyValue(TryGetPropertyValue(currentEncounteredParty, "MobileParty"), "MapEvent");
                if (currentEncounterPartyBattle != null)
                {
                    ModLogger.Info("BattleDetector: TryGetCurrentBattleObject resolved via encountered party MapEvent.");
                    return currentEncounterPartyBattle;
                }

                object mainPartyBattle = TryGetPropertyValue(MobileParty.MainParty, "MapEvent");
                if (mainPartyBattle != null)
                {
                    ModLogger.Info("BattleDetector: TryGetCurrentBattleObject resolved via MobileParty.MainParty.MapEvent.");
                    return mainPartyBattle;
                }

                ModLogger.Info(
                    "BattleDetector: TryGetCurrentBattleObject returned null. " +
                    "HasCurrentEncounter=" + (currentEncounter != null) +
                    " HasEncounteredParty=" + (currentEncounteredParty != null) +
                    " HasMainPartyMapEvent=" + (mainPartyBattle != null));
                return null;
            }
            catch (Exception ex)
            {
                ModLogger.Info("BattleDetector: TryGetCurrentBattleObject failed: " + ex.Message);
                return null;
            }
        }

        private static object TryGetStaticPropertyValue(Type type, string propertyName)
        {
            if (type == null || string.IsNullOrWhiteSpace(propertyName))
                return null;

            try
            {
                PropertyInfo property = type.GetProperty(propertyName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                return property?.GetValue(null, null);
            }
            catch
            {
                return null;
            }
        }

        private static Type TryGetKnownGameType(params string[] fullNames)
        {
            if (fullNames == null || fullNames.Length == 0)
                return null;

            foreach (string fullName in fullNames)
            {
                if (string.IsNullOrWhiteSpace(fullName))
                    continue;

                foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
                {
                    try
                    {
                        Type resolvedType = assembly.GetType(fullName, false);
                        if (resolvedType != null)
                            return resolvedType;
                    }
                    catch
                    {
                    }
                }
            }

            return null;
        }

        private static object TryInvokeMethod(object instance, string methodName)
        {
            if (instance == null || string.IsNullOrWhiteSpace(methodName))
                return null;

            try
            {
                MethodInfo method = instance.GetType().GetMethod(methodName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null);
                return method?.Invoke(instance, null);
            }
            catch
            {
                return null;
            }
        }

        private static object TryInvokeMethod(object instance, string methodName, object argument)
        {
            if (instance == null || string.IsNullOrWhiteSpace(methodName))
                return null;

            try
            {
                Type argumentType = argument?.GetType();
                MethodInfo method = instance.GetType()
                    .GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                    .FirstOrDefault(candidate =>
                    {
                        if (!string.Equals(candidate.Name, methodName, StringComparison.Ordinal))
                            return false;

                        ParameterInfo[] parameters = candidate.GetParameters();
                        if (parameters.Length != 1)
                            return false;

                        if (argument == null)
                            return !parameters[0].ParameterType.IsValueType ||
                                   Nullable.GetUnderlyingType(parameters[0].ParameterType) != null;

                        return parameters[0].ParameterType.IsInstanceOfType(argument) ||
                               parameters[0].ParameterType.IsAssignableFrom(argumentType);
                    });

                return method?.Invoke(instance, new[] { argument });
            }
            catch
            {
                return null;
            }
        }

        private static int TryConvertToInt(object value)
        {
            if (value == null)
                return 0;

            try
            {
                switch (value)
                {
                    case int intValue:
                        return intValue;
                    case short shortValue:
                        return shortValue;
                    case long longValue:
                        return longValue > int.MaxValue ? int.MaxValue : (int)longValue;
                    case float floatValue:
                        return (int)Math.Round(floatValue);
                    case double doubleValue:
                        return (int)Math.Round(doubleValue);
                    case decimal decimalValue:
                        return (int)Math.Round(decimalValue);
                    case byte byteValue:
                        return byteValue;
                    case sbyte sbyteValue:
                        return sbyteValue;
                    case uint uintValue:
                        return uintValue > int.MaxValue ? int.MaxValue : (int)uintValue;
                    case ushort ushortValue:
                        return ushortValue;
                    case ulong ulongValue:
                        return ulongValue > int.MaxValue ? int.MaxValue : (int)ulongValue;
                    default:
                        return Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture);
                }
            }
            catch
            {
                return 0;
            }
        }

        private static float TryConvertToFloat(object value)
        {
            if (value == null)
                return 0f;

            try
            {
                switch (value)
                {
                    case float floatValue:
                        return floatValue;
                    case double doubleValue:
                        return (float)doubleValue;
                    case decimal decimalValue:
                        return (float)decimalValue;
                    case int intValue:
                        return intValue;
                    case long longValue:
                        return longValue;
                    default:
                        return Convert.ToSingle(value, System.Globalization.CultureInfo.InvariantCulture);
                }
            }
            catch
            {
                return 0f;
            }
        }

        private static string TryGetPartyName(object partyBase)
        {
            object directName = TryGetPropertyValue(partyBase, "Name");
            if (directName != null)
                return directName.ToString();

            object mobileParty = TryGetPropertyValue(partyBase, "MobileParty");
            object mobilePartyName = TryGetPropertyValue(mobileParty, "Name");
            if (mobilePartyName != null)
                return mobilePartyName.ToString();

            return TryGetStringId(partyBase) ?? "Unknown Party";
        }

        private static string TryGetPlayerSideTextSafe() // Best-effort: намагаємось визначити сторону гравця в поточному encounter
        { // Починаємо блок методу
            // Ми не хардкодимо PlayerEncounter тип напряму, // Пояснюємо чому reflection
            // щоб зменшити ризик несумісності API між версіями гри. // Пояснюємо мету
            try // Обгортаємо в try/catch, бо reflection може впасти
            { // Починаємо блок try
                var campaignAssembly = typeof(TaleWorlds.CampaignSystem.Campaign).Assembly; // Беремо збірку TaleWorlds.CampaignSystem, де зазвичай лежать encounter типи

                // Найчастіші повні імена для PlayerEncounter в Bannerlord. // Пояснюємо список кандидатів
                Type typeA = campaignAssembly.GetType("TaleWorlds.CampaignSystem.Encounters.PlayerEncounter"); // Варіант 1: через namespace Encounters
                Type typeB = campaignAssembly.GetType("TaleWorlds.CampaignSystem.PlayerEncounter"); // Варіант 2: прямо в CampaignSystem
                Type playerEncounterType = typeA ?? typeB; // Беремо перший знайдений варіант

                if (playerEncounterType == null) // Якщо тип не знайдений — повертаємо Unknown
                { // Починаємо блок if
                    return "Unknown"; // Fallback
                } // Завершуємо блок if

                // Очікуємо static property Battle. // Пояснюємо очікувану структуру
                var battleProperty = playerEncounterType.GetProperty("Battle"); // Беремо property "Battle"

                if (battleProperty == null) // Якщо property немає — повертаємо Unknown
                { // Починаємо блок if
                    return "Unknown"; // Fallback
                } // Завершуємо блок if

                object battle = battleProperty.GetValue(null, null); // Читаємо static property (екземпляр не потрібен)

                if (battle == null) // Якщо battle null — значить encounter не в стані battle або ще не створений
                { // Починаємо блок if
                    return "Unknown"; // Fallback
                } // Завершуємо блок if

                // Очікуємо property PlayerSide на battle-об'єкті. // Пояснюємо очікування
                var playerSideProperty = battle.GetType().GetProperty("PlayerSide"); // Беремо property "PlayerSide"

                if (playerSideProperty == null) // Якщо немає — повертаємо Unknown
                { // Починаємо блок if
                    return "Unknown"; // Fallback
                } // Завершуємо блок if

                object sideValue = playerSideProperty.GetValue(battle, null); // Читаємо значення PlayerSide (зазвичай enum)

                return sideValue != null ? sideValue.ToString() : "Unknown"; // Повертаємо enum.ToString() або Unknown
            } // Завершуємо блок try
            catch (Exception) // Якщо reflection не вдався — не ламаємо мод, а просто повертаємо Unknown
            { // Починаємо блок catch
                return "Unknown"; // Fallback
            } // Завершуємо блок catch
        } // Завершуємо блок методу

        private static CampaignSceneSelectionContext TryBuildCampaignSceneSelectionContextSafe()
        {
            var context = new CampaignSceneSelectionContext
            {
                BattleSceneName = "unknown",
                WorldMapSceneName = TryGetMapSceneNameSafe(),
                Source = "world-map-wrapper-fallback"
            };

            try
            {
                Mission mission = Mission.Current;
                string missionSceneName = _hostCaptureInitializer?.SceneName ?? mission?.SceneName ?? string.Empty;
                MapEvent battle = PlayerEncounter.Battle ?? PlayerEncounter.EncounteredBattle ?? MobileParty.MainParty?.MapEvent;
                Settlement encounterSettlement = ResolveEncounterSettlementSafe(battle);

                if (_hostCaptureHall != null || (_hostCaptureMissionShell != null &&
                    SiegeAmbushCampaignBattleAdapter.IsCampaignStage(battle, encounterSettlement)))
                {
                    context.BattleSceneName = missionSceneName;
                    context.IsFixedSiegeScene = true;
                    context.Source = "native-fixed-siege-pre-open-scene";
                    return context;
                }

                if (LordsHallCampaignBattleAdapter.IsCampaignStage(battle, encounterSettlement))
                {
                    bool contractValid = LordsHallCampaignBattleAdapter.TryValidateActiveMission(
                        battle,
                        encounterSettlement,
                        mission,
                        out string expectedScene,
                        out string lordsHallDiagnostics);
                    context.BattleSceneName = !string.IsNullOrWhiteSpace(expectedScene)
                        ? expectedScene
                        : missionSceneName;
                    context.Source = contractValid
                        ? "native-lords-hall-mission-scene"
                        : "lords-hall-contract-invalid:" + lordsHallDiagnostics;
                    return context;
                }

                if (SiegeAmbushCampaignBattleAdapter.IsCampaignStage(
                        battle,
                        encounterSettlement))
                {
                    bool contractValid =
                        SiegeAmbushCampaignBattleAdapter.TryValidateActiveMission(
                            battle,
                            encounterSettlement,
                            mission,
                            out string expectedScene,
                            out string siegeAmbushDiagnostics);
                    context.BattleSceneName =
                        !string.IsNullOrWhiteSpace(expectedScene)
                            ? expectedScene
                            : missionSceneName;
                    context.Source = contractValid
                        ? "native-siege-ambush-mission-scene"
                        : "siege-ambush-contract-invalid:" +
                          siegeAmbushDiagnostics;
                    return context;
                }

                bool isHideoutEncounter =
                    battle?.IsHideoutBattle == true ||
                    encounterSettlement?.IsHideout == true;
                if (isHideoutEncounter)
                {
                    if (_hostCaptureHideout != null)
                    {
                        context.BattleSceneName = _hostCaptureHideout.Scene;
                        context.Source = _hostCaptureHideout.IsNight
                            ? "native-night-hideout-pre-open-scene" : "native-day-hideout-pre-open-scene";
                        return context;
                    }

                    bool dayContractValid = TryValidateSupportedDayHideoutAssaultMission(
                        mission,
                        out string dayHideoutDiagnostics);
                    bool nightContractValid =
                        HideoutAmbushCampaignBattleAdapter.TryValidateActiveMission(
                            battle,
                            encounterSettlement,
                            mission,
                            out string nightHideoutDiagnostics);
                    bool sceneValid =
                        CoopHideoutBossPhaseContract.TryNormalizeDayHideoutSceneName(
                            missionSceneName,
                            out string normalizedHideoutScene);
                    context.BattleSceneName = sceneValid
                        ? normalizedHideoutScene
                        : missionSceneName;
                    context.Source = nightContractValid && sceneValid
                        ? "native-night-hideout-mission-scene"
                        : dayContractValid && sceneValid
                            ? "native-day-hideout-mission-scene"
                            : "hideout-mission-scene-invalid:" +
                              " Day={" + dayHideoutDiagnostics + "}" +
                              " Night={" + nightHideoutDiagnostics + "}" +
                              " SceneValid=" + sceneValid;
                    return context;
                }

                if (ShouldUseMissionSceneForSiegeAssault(battle, encounterSettlement, missionSceneName))
                {
                    // A fixed settlement scene must never acquire field patch
                    // coordinates or a field encounter direction downstream.
                    context.BattleSceneName = missionSceneName;
                    context.IsFixedSiegeScene = true;
                    context.Source = "mission-scene-siege-assault";
                    return context;
                }

                if (battle != null &&
                    encounterSettlement?.IsVillage == true &&
                    SceneRuntimeClassifier.IsVillageBattleScene(missionSceneName))
                {
                    context.BattleSceneName = missionSceneName;
                    context.Source = "mission-scene-village";
                    return context;
                }

                TaleWorlds.CampaignSystem.Campaign campaign = TaleWorlds.CampaignSystem.Campaign.Current;
                MobileParty mainParty = MobileParty.MainParty;
                object mapSceneWrapper = campaign?.MapSceneWrapper;
                SceneModel sceneModel = campaign?.Models?.SceneModel;

                if (campaign == null || mainParty == null)
                {
                    context.BattleSceneName = string.IsNullOrWhiteSpace(context.WorldMapSceneName) ? "unknown" : context.WorldMapSceneName;
                    context.Source = "campaign-or-main-party-missing";
                    return context;
                }

                if (mapSceneWrapper == null)
                {
                    context.BattleSceneName = string.IsNullOrWhiteSpace(context.WorldMapSceneName) ? "unknown" : context.WorldMapSceneName;
                    context.Source = "map-scene-wrapper-missing";
                    return context;
                }

                MethodInfo getMapPatchAtPosition = mapSceneWrapper.GetType().GetMethod("GetMapPatchAtPosition", BindingFlags.Public | BindingFlags.Instance);
                if (getMapPatchAtPosition == null)
                {
                    context.BattleSceneName = string.IsNullOrWhiteSpace(context.WorldMapSceneName) ? "unknown" : context.WorldMapSceneName;
                    context.Source = "map-patch-method-missing";
                    return context;
                }

                var campaignPosition = new CampaignVec2(mainParty.GetPosition2D, true);
                object[] mapPatchArgs = { campaignPosition };
                object mapPatch = getMapPatchAtPosition.Invoke(mapSceneWrapper, mapPatchArgs);
                if (mapPatch == null)
                {
                    context.BattleSceneName = string.IsNullOrWhiteSpace(context.WorldMapSceneName) ? "unknown" : context.WorldMapSceneName;
                    context.Source = "map-patch-null";
                    return context;
                }

                FieldInfo sceneIndexField = mapPatch.GetType().GetField("sceneIndex", BindingFlags.Public | BindingFlags.Instance);
                if (sceneIndexField != null && sceneIndexField.GetValue(mapPatch) is int mapPatchSceneIndex)
                    context.MapPatchSceneIndex = mapPatchSceneIndex;

                FieldInfo normalizedCoordinatesField = mapPatch.GetType().GetField("normalizedCoordinates", BindingFlags.Public | BindingFlags.Instance);
                object normalizedCoordinates = normalizedCoordinatesField != null ? normalizedCoordinatesField.GetValue(mapPatch) : null;
                float mapPatchNormalizedX;
                float mapPatchNormalizedY;
                if (TryReadVec2Components(normalizedCoordinates, out mapPatchNormalizedX, out mapPatchNormalizedY))
                {
                    context.MapPatchNormalizedX = mapPatchNormalizedX;
                    context.MapPatchNormalizedY = mapPatchNormalizedY;
                }

                if (sceneModel == null)
                {
                    context.BattleSceneName = string.IsNullOrWhiteSpace(context.WorldMapSceneName) ? "unknown" : context.WorldMapSceneName;
                    context.Source = "scene-model-missing";
                    return context;
                }

                MethodInfo getBattleSceneForMapPatch = sceneModel.GetType().GetMethod("GetBattleSceneForMapPatch", BindingFlags.Public | BindingFlags.Instance);
                if (getBattleSceneForMapPatch == null)
                {
                    context.BattleSceneName = string.IsNullOrWhiteSpace(context.WorldMapSceneName) ? "unknown" : context.WorldMapSceneName;
                    context.Source = "scene-model-method-missing";
                    return context;
                }

                string battleSceneName = getBattleSceneForMapPatch.Invoke(sceneModel, new[] { mapPatch, (object)false }) as string;
                if (!string.IsNullOrWhiteSpace(battleSceneName))
                {
                    context.BattleSceneName = battleSceneName;
                    context.Source = "scene-model-map-patch";
                    return context;
                }

                context.BattleSceneName = string.IsNullOrWhiteSpace(context.WorldMapSceneName) ? "unknown" : context.WorldMapSceneName;
                context.Source = "scene-model-empty-fallback";
                return context;
            }
            catch (Exception ex)
            {
                context.BattleSceneName = string.IsNullOrWhiteSpace(context.WorldMapSceneName) ? "unknown" : context.WorldMapSceneName;
                context.Source = "scene-selection-exception";
                ModLogger.Info("BattleDetector: failed to resolve campaign battle scene via map patch, falling back. " + ex.Message);
                return context;
            }
        }

        private static bool ShouldUseMissionSceneForSiegeAssault(
            MapEvent battle,
            Settlement encounterSettlement,
            string missionSceneName)
        {
            if (battle?.IsSiegeAssault != true)
                return false;

            if (encounterSettlement?.IsFortification != true)
                return false;

            if (encounterSettlement.CurrentSiegeState == Settlement.SiegeState.InTheLordsHall)
                return false;

            if (string.IsNullOrWhiteSpace(missionSceneName))
                return false;

            if (SceneRuntimeClassifier.IsOfficialMultiplayerBattleScene(missionSceneName) ||
                SceneRuntimeClassifier.IsCampaignBattleScene(missionSceneName) ||
                SceneRuntimeClassifier.IsVillageBattleScene(missionSceneName))
            {
                return false;
            }

            if (LooksLikeUnsupportedKeepScene(missionSceneName) ||
                LooksLikeUnsupportedHideoutScene(missionSceneName))
            {
                return false;
            }

            return true;
        }

        private static bool TryReadVec2Components(object vec2Like, out float x, out float y)
        {
            x = 0f;
            y = 0f;
            if (vec2Like == null)
                return false;

            try
            {
                Type vec2Type = vec2Like.GetType();
                object rawX = (object)(vec2Type.GetField("x", BindingFlags.Public | BindingFlags.Instance)?.GetValue(vec2Like)
                    ?? vec2Type.GetProperty("x", BindingFlags.Public | BindingFlags.Instance)?.GetValue(vec2Like, null)
                    ?? vec2Type.GetProperty("X", BindingFlags.Public | BindingFlags.Instance)?.GetValue(vec2Like, null));
                object rawY = (object)(vec2Type.GetField("y", BindingFlags.Public | BindingFlags.Instance)?.GetValue(vec2Like)
                    ?? vec2Type.GetProperty("y", BindingFlags.Public | BindingFlags.Instance)?.GetValue(vec2Like, null)
                    ?? vec2Type.GetProperty("Y", BindingFlags.Public | BindingFlags.Instance)?.GetValue(vec2Like, null));

                if (rawX == null || rawY == null)
                    return false;

                x = Convert.ToSingle(rawX);
                y = Convert.ToSingle(rawY);
                return true;
            }
            catch
            {
                x = 0f;
                y = 0f;
                return false;
            }
        }

        private static bool TryResolveCampaignPatchEncounterDirectionSafe(out float x, out float y, out string source)
        {
            x = 0f;
            y = 0f;
            source = "unresolved";

            try
            {
                PlayerEncounter encounter = PlayerEncounter.Current;
                MapEvent battle = PlayerEncounter.Battle ?? PlayerEncounter.EncounteredBattle ?? MobileParty.MainParty?.MapEvent;
                if (TryResolveMapEventEncounterDirection(battle, out x, out y, out source))
                {
                    if (SallyOutCampaignBattleAdapter.RequiresNativeEncounterDirectionReversal(battle))
                    {
                        x = -x;
                        y = -y;
                        source += ":native-sally-out-defender-to-attacker";
                    }

                    return true;
                }

                if (encounter != null && TryResolveEncounterPartyDirection(out x, out y, out source))
                    return true;

                source = battle != null ? "map-event-direction-unavailable" : "battle-missing";
                return false;
            }
            catch (Exception ex)
            {
                x = 0f;
                y = 0f;
                source = "exception";
                ModLogger.Info("BattleDetector: failed to resolve campaign patch encounter direction. " + ex.Message);
                return false;
            }
        }

        private static bool TryResolveMapEventEncounterDirection(MapEvent battle, out float x, out float y, out string source)
        {
            x = 0f;
            y = 0f;
            source = "map-event-missing";
            if (battle == null)
                return false;

            PartyBase attackerParty = ResolveRepresentativePartyForDirection(battle.AttackerSide, out string attackerSource);
            PartyBase defenderParty = ResolveRepresentativePartyForDirection(battle.DefenderSide, out string defenderSource);
            if (!TryResolveDirectionBetweenParties(attackerParty, defenderParty, out x, out y, out string directionSource))
            {
                source = "map-event-party-direction-unavailable";
                return false;
            }

            source = "map-event:" + attackerSource + "->" + defenderSource + ":" + directionSource;
            return true;
        }

        private static PartyBase ResolveRepresentativePartyForDirection(MapEventSide side, out string source)
        {
            source = "missing";
            if (side?.LeaderParty != null)
            {
                source = "leader-party";
                return side.LeaderParty;
            }

            MapEventParty firstParty = side?.Parties?.FirstOrDefault(item => item?.Party != null);
            if (firstParty?.Party != null)
            {
                source = "first-side-party";
                return firstParty.Party;
            }

            return null;
        }

        private static bool TryResolveEncounterPartyDirection(out float x, out float y, out string source)
        {
            x = 0f;
            y = 0f;
            source = "player-encounter-missing";
            if (PlayerEncounter.Current == null)
                return false;

            PartyBase mainParty = MobileParty.MainParty?.Party;
            PartyBase encounteredParty = PlayerEncounter.EncounteredParty;
            if (mainParty == null || encounteredParty == null)
            {
                source = "player-or-encountered-party-missing";
                return false;
            }

            BattleSideEnum playerSide = PlayerEncounter.Current.PlayerSide;
            PartyBase attackerParty = playerSide == BattleSideEnum.Attacker ? mainParty : encounteredParty;
            PartyBase defenderParty = playerSide == BattleSideEnum.Attacker ? encounteredParty : mainParty;
            if (!TryResolveDirectionBetweenParties(attackerParty, defenderParty, out x, out y, out string directionSource))
            {
                source = "player-encounter-direction-unavailable";
                return false;
            }

            source = "player-encounter:" + directionSource;
            return true;
        }

        private static bool TryResolveDirectionBetweenParties(PartyBase fromParty, PartyBase toParty, out float x, out float y, out string source)
        {
            x = 0f;
            y = 0f;
            source = "party-position-missing";
            if (!TryResolvePartyEncounterPosition(fromParty, out float fromX, out float fromY, out string fromSource) ||
                !TryResolvePartyEncounterPosition(toParty, out float toX, out float toY, out string toSource))
            {
                return false;
            }

            if (!TryNormalizeDirection(fromX, fromY, toX, toY, out x, out y))
            {
                source = "party-position-overlap";
                return false;
            }

            source = fromSource + "->" + toSource;
            return true;
        }

        private static bool TryResolvePartyEncounterPosition(PartyBase party, out float x, out float y, out string source)
        {
            x = 0f;
            y = 0f;
            source = "party-missing";
            if (party == null)
                return false;

            MobileParty mobileParty = party.MobileParty;
            if (mobileParty != null)
            {
                if (TryReadVec2Components(mobileParty.GetPosition2D, out x, out y))
                {
                    if (TryReadVec2Components(mobileParty.EventPositionAdder, out float addX, out float addY))
                    {
                        x += addX;
                        y += addY;
                        source = "mobile-position+event-adder";
                        return true;
                    }

                    source = "mobile-position";
                    return true;
                }

                if (TryReadVec2Components(mobileParty.VisualPosition2DWithoutError, out x, out y))
                {
                    source = "visual-position";
                    return true;
                }

                if (TryReadVec2Components(mobileParty.Position, out x, out y))
                {
                    source = "mobile-campaign-position";
                    return true;
                }
            }

            if (TryReadVec2Components(party.Position, out x, out y))
            {
                source = "party-position";
                return true;
            }

            source = "position-unavailable";
            return false;
        }

        private static bool TryNormalizeDirection(float fromX, float fromY, float toX, float toY, out float x, out float y)
        {
            x = 0f;
            y = 0f;
            float dx = toX - fromX;
            float dy = toY - fromY;
            double length = Math.Sqrt(dx * dx + dy * dy);
            if (length <= 0.001d)
                return false;

            x = (float)(dx / length);
            y = (float)(dy / length);
            return true;
        }

        private static string GetMissionSafeCharacterId(object characterObject, List<object> rosterCharacters)
        {
            if (characterObject == null)
                return null;

            string originalId = TryGetStringId(characterObject);
            bool isHero = TryGetBoolProperty(characterObject, "IsHero");
            if (isHero)
            {
                string multiplayerSafeHeroId = TryResolveMultiplayerSafeHeroCharacterId(characterObject as TaleWorlds.CampaignSystem.CharacterObject);
                if (!string.IsNullOrWhiteSpace(multiplayerSafeHeroId) && !string.Equals(multiplayerSafeHeroId, originalId, StringComparison.Ordinal))
                {
                    ModLogger.Info("BattleDetector: mapped hero troop id '" + originalId + "' to multiplayer-safe hero template '" + multiplayerSafeHeroId + "'.");
                    return multiplayerSafeHeroId;
                }

                string heroRoleSafeId = TryResolveHeroRoleMissionSafeCharacterId(characterObject as TaleWorlds.CampaignSystem.CharacterObject);
                if (!string.IsNullOrWhiteSpace(heroRoleSafeId) && !string.Equals(heroRoleSafeId, originalId, StringComparison.Ordinal))
                {
                    ModLogger.Info("BattleDetector: mapped hero troop id '" + originalId + "' to hero-role runtime template '" + heroRoleSafeId + "'.");
                    return heroRoleSafeId;
                }
            }

            if (!isHero)
            {
                string banditFallbackId = TryResolveBanditMissionSafeCharacterId(characterObject);
                if (!string.IsNullOrWhiteSpace(banditFallbackId) && !string.Equals(banditFallbackId, originalId, StringComparison.Ordinal))
                {
                    ModLogger.Info("BattleDetector: mapped bandit campaign troop id '" + originalId + "' to mission-safe bandit fallback '" + banditFallbackId + "'.");
                    return banditFallbackId;
                }
            }

            string multiplayerSafeId = TryResolveMultiplayerSafeCharacterId(characterObject as TaleWorlds.CampaignSystem.CharacterObject);
            if (!string.IsNullOrWhiteSpace(multiplayerSafeId) && !string.Equals(multiplayerSafeId, originalId, StringComparison.Ordinal))
            {
                ModLogger.Info("BattleDetector: mapped campaign troop id '" + originalId + "' to multiplayer-safe id '" + multiplayerSafeId + "'.");
                return multiplayerSafeId;
            }

            if (!isHero)
            {
                string genericFallbackId = TryResolveGenericMissionSafeCharacterId(characterObject);
                if (!string.IsNullOrWhiteSpace(genericFallbackId) && !string.Equals(genericFallbackId, originalId, StringComparison.Ordinal))
                {
                    ModLogger.Info("BattleDetector: mapped unsupported campaign troop id '" + originalId + "' to generic mission-safe fallback '" + genericFallbackId + "'.");
                    return genericFallbackId;
                }

                return originalId;
            }

            LogHeroRosterContext(originalId, rosterCharacters);

            string rosterSurrogateId = TryFindRosterSurrogateId(characterObject, rosterCharacters);
            if (!string.IsNullOrWhiteSpace(rosterSurrogateId) && !string.Equals(rosterSurrogateId, originalId, StringComparison.Ordinal))
            {
                ModLogger.Info("BattleDetector: mapped hero troop id '" + originalId + "' to roster surrogate '" + rosterSurrogateId + "'.");
                return rosterSurrogateId;
            }

            string typedHeroFallbackId = TryResolveTypedHeroFallbackId(characterObject as TaleWorlds.CampaignSystem.CharacterObject);
            if (!string.IsNullOrWhiteSpace(typedHeroFallbackId) && !string.Equals(typedHeroFallbackId, originalId, StringComparison.Ordinal))
            {
                ModLogger.Info("BattleDetector: mapped hero troop id '" + originalId + "' to typed fallback '" + typedHeroFallbackId + "'.");
                return typedHeroFallbackId;
            }

            object originalCharacter = TryGetPropertyValue(characterObject, "OriginalCharacter");
            string originalCharacterId = TryGetStringId(originalCharacter);
            if (!string.IsNullOrWhiteSpace(originalCharacterId) && !string.Equals(originalCharacterId, originalId, StringComparison.Ordinal))
            {
                ModLogger.Info("BattleDetector: mapped hero troop id '" + originalId + "' to OriginalCharacter '" + originalCharacterId + "'.");
                return originalCharacterId;
            }

            object templateCharacter = TryGetPropertyValue(characterObject, "Template");
            string templateCharacterId = TryGetStringId(templateCharacter);
            if (!string.IsNullOrWhiteSpace(templateCharacterId) && !string.Equals(templateCharacterId, originalId, StringComparison.Ordinal))
            {
                ModLogger.Info("BattleDetector: mapped hero troop id '" + originalId + "' to Template '" + templateCharacterId + "'.");
                return templateCharacterId;
            }

            object culture = TryGetPropertyValue(characterObject, "Culture");
            string cultureFallbackId = TryResolveCultureTroopId(culture);
            if (!string.IsNullOrWhiteSpace(cultureFallbackId) && !string.Equals(cultureFallbackId, originalId, StringComparison.Ordinal))
            {
                ModLogger.Info("BattleDetector: mapped hero troop id '" + originalId + "' to culture fallback '" + cultureFallbackId + "'.");
                return cultureFallbackId;
            }

            const string guaranteedVanillaFallbackId = "imperial_infantryman";
            ModLogger.Info("BattleDetector: no mission-safe fallback found for hero troop id '" + originalId + "'. Using guaranteed vanilla fallback '" + guaranteedVanillaFallbackId + "'.");
            return guaranteedVanillaFallbackId;
        }

        private static string TryResolveMultiplayerSafeHeroCharacterId(TaleWorlds.CampaignSystem.CharacterObject heroCharacter)
        {
            if (heroCharacter == null || !heroCharacter.IsHero)
                return null;

            string multiplayerSafeTroopId = TryResolveMultiplayerSafeCharacterId(heroCharacter);
            if (string.IsNullOrWhiteSpace(multiplayerSafeTroopId))
                return null;

            return TryConvertTroopTemplateToHeroTemplate(multiplayerSafeTroopId);
        }

        private static string TryResolveBanditMissionSafeCharacterId(object characterObject)
        {
            string originalId = TryGetStringId(characterObject);
            if (string.IsNullOrWhiteSpace(originalId))
                return null;

            string normalized = originalId.Trim().ToLowerInvariant();
            if (normalized.Contains("looter"))
                return "mp_coop_looter_troop";
            if (normalized.Contains("sea_raider"))
                return "mp_heavy_infantry_sturgia_troop";
            if (normalized.Contains("forest_bandit"))
                return "mp_light_ranged_battania_troop";
            if (normalized.Contains("mountain_bandit"))
                return "mp_light_infantry_vlandia_troop";
            if (normalized.Contains("desert_bandit"))
                return "mp_skirmisher_aserai_troop";
            if (normalized.Contains("steppe_bandit"))
                return "mp_horse_archer_khuzait_troop";
            if (normalized.Contains("bandit"))
                return "mp_skirmisher_empire_troop";

            return null;
        }

        private static string TryResolveGenericMissionSafeCharacterId(object characterObject)
        {
            if (characterObject == null)
                return null;

            bool isMounted = TryGetBoolProperty(characterObject, "IsMounted");
            bool isRanged = TryGetCharacterIsRanged(characterObject);
            bool hasShield = TryGetCharacterHasShield(characterObject);
            bool hasThrown = TryGetCharacterHasThrown(characterObject);
            int tier = TryGetIntProperty(characterObject, "Tier");
            string cultureToken = TryMapCultureToMultiplayerToken(TryGetCultureId(characterObject));

            if (isMounted)
                return BuildCoopMountedTemplateId(cultureToken, isRanged);

            if (isRanged)
            {
                if (!string.IsNullOrWhiteSpace(cultureToken))
                    return tier >= 4
                        ? "mp_heavy_ranged_" + cultureToken + "_troop"
                        : "mp_light_ranged_" + cultureToken + "_troop";

                return tier >= 4
                    ? "mp_heavy_ranged_vlandia_troop"
                    : "mp_light_ranged_empire_troop";
            }

            if (!string.IsNullOrWhiteSpace(cultureToken))
            {
                if (string.Equals(cultureToken, "empire", StringComparison.Ordinal) && tier < 4 && hasThrown)
                    return "mp_skirmisher_empire_troop";

                if (string.Equals(cultureToken, "empire", StringComparison.Ordinal) && tier >= 4)
                    return "mp_coop_heavy_infantry_empire_troop";

                return NormalizeKnownMissionSafeTemplateId(
                    tier >= 4
                        ? "mp_heavy_infantry_" + cultureToken + "_troop"
                        : "mp_light_infantry_" + cultureToken + "_troop");
            }

            return tier >= 4
                ? "mp_coop_heavy_infantry_empire_troop"
                : "mp_heavy_infantry_empire_troop";
        }

        private static string TryFindRosterSurrogateId(object heroCharacter, List<object> rosterCharacters)
        {
            if (heroCharacter == null || rosterCharacters == null || rosterCharacters.Count == 0)
                return null;

            bool heroMounted = TryGetBoolProperty(heroCharacter, "IsMounted");
            int heroTier = TryGetIntProperty(heroCharacter, "Tier");
            string heroCultureId = TryGetStringId(TryGetPropertyValue(heroCharacter, "Culture"));

            object bestCandidate = null;
            int bestScore = int.MinValue;

            foreach (object candidate in rosterCharacters)
            {
                if (candidate == null || TryGetBoolProperty(candidate, "IsHero"))
                    continue;

                string candidateId = TryGetStringId(candidate);
                if (string.IsNullOrWhiteSpace(candidateId))
                    continue;

                int score = 0;
                bool candidateMounted = TryGetBoolProperty(candidate, "IsMounted");
                int candidateTier = TryGetIntProperty(candidate, "Tier");
                string candidateCultureId = TryGetStringId(TryGetPropertyValue(candidate, "Culture"));

                if (candidateMounted == heroMounted)
                    score += 50;
                if (!string.IsNullOrWhiteSpace(heroCultureId) && string.Equals(heroCultureId, candidateCultureId, StringComparison.Ordinal))
                    score += 100;

                score -= Math.Abs(candidateTier - heroTier) * 5;

                if (bestCandidate == null || score > bestScore)
                {
                    bestCandidate = candidate;
                    bestScore = score;
                }
            }

            return TryGetStringId(bestCandidate);
        }

        private static string TryResolveTypedHeroFallbackId(TaleWorlds.CampaignSystem.CharacterObject heroCharacter)
        {
            if (heroCharacter == null)
                return null;

            TaleWorlds.Core.BasicCharacterObject[] candidates =
            {
                heroCharacter.OriginalCharacter,
                heroCharacter.Culture?.BasicTroop,
                heroCharacter.Culture?.EliteBasicTroop
            };

            foreach (TaleWorlds.Core.BasicCharacterObject candidate in candidates)
            {
                if (candidate == null)
                    continue;

                string candidateId = candidate.StringId;
                if (!string.IsNullOrWhiteSpace(candidateId))
                    return candidateId;
            }

            return null;
        }

        private static string TryResolveHeroRoleMissionSafeCharacterId(TaleWorlds.CampaignSystem.CharacterObject heroCharacter)
        {
            if (heroCharacter == null || !heroCharacter.IsHero)
                return null;

            string heroRole = TryGetHeroRole(heroCharacter);
            if (string.IsNullOrWhiteSpace(heroRole))
                return null;

            string cultureId = TryGetCultureId(heroCharacter) ?? heroCharacter.Culture?.StringId;
            string cultureToken = TryMapCultureToMultiplayerToken(cultureId);
            if (string.IsNullOrWhiteSpace(cultureToken))
                return null;

            bool isMounted = heroCharacter.IsMounted;
            bool isRanged = heroCharacter.IsRanged;
            bool hasShield = TryGetCharacterHasShield(heroCharacter);
            bool hasThrown = TryGetCharacterHasThrown(heroCharacter);
            int effectiveTier = ComputeHeroRuntimeTier(heroCharacter, heroRole);

            string troopTemplateId = TryResolveRoleAwareTroopTemplateId(
                cultureToken,
                heroRole,
                isMounted,
                isRanged,
                hasShield,
                hasThrown,
                effectiveTier);

            return TryConvertTroopTemplateToHeroTemplate(troopTemplateId);
        }

        private static int ComputeHeroRuntimeTier(TaleWorlds.CampaignSystem.CharacterObject heroCharacter, string heroRole)
        {
            int tier = heroCharacter?.Tier ?? 0;
            int heroLevel = TryGetHeroLevel(heroCharacter);

            if (heroLevel >= 24)
                tier = Math.Max(tier, 5);
            else if (heroLevel >= 16)
                tier = Math.Max(tier, 4);
            else if (heroLevel >= 8)
                tier = Math.Max(tier, 3);

            if (string.Equals(heroRole, "lord", StringComparison.OrdinalIgnoreCase))
                return Math.Max(tier, 5);

            if (string.Equals(heroRole, "companion", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(heroRole, "wanderer", StringComparison.OrdinalIgnoreCase))
            {
                return Math.Max(tier, 4);
            }

            if (string.Equals(heroRole, "player", StringComparison.OrdinalIgnoreCase))
                return Math.Max(tier, 3);

            return Math.Max(tier, 1);
        }

        private static string TryResolveRoleAwareTroopTemplateId(
            string cultureToken,
            string heroRole,
            bool isMounted,
            bool isRanged,
            bool hasShield,
            bool hasThrown,
            int tier)
        {
            if (string.IsNullOrWhiteSpace(cultureToken))
                return null;

            bool isLord = string.Equals(heroRole, "lord", StringComparison.OrdinalIgnoreCase);

            if (isMounted)
                return BuildCoopMountedTemplateId(cultureToken, isRanged);

            if (isRanged)
            {
                string rangedTemplateId = ((isLord || tier >= 4) ? "mp_heavy_ranged_" : "mp_light_ranged_") + cultureToken + "_troop";
                return NormalizeKnownMissionSafeTemplateId(rangedTemplateId);
            }

            if (hasThrown)
                return NormalizeKnownMissionSafeTemplateId("mp_skirmisher_" + cultureToken + "_troop");

            if (string.Equals(cultureToken, "empire", StringComparison.OrdinalIgnoreCase))
            {
                if (isLord || tier >= 4)
                    return "mp_coop_heavy_infantry_empire_troop";

                if (hasShield)
                    return "mp_coop_light_infantry_empire_troop";
            }

            if (isLord || tier >= 5)
                return NormalizeKnownMissionSafeTemplateId("mp_shock_infantry_" + cultureToken + "_troop");

            return NormalizeKnownMissionSafeTemplateId(
                (tier >= 4 ? "mp_heavy_infantry_" : "mp_light_infantry_") + cultureToken + "_troop");
        }

        private static string TryConvertTroopTemplateToHeroTemplate(string troopTemplateId)
        {
            if (string.IsNullOrWhiteSpace(troopTemplateId))
                return null;

            string normalizedTroopTemplateId = NormalizeKnownMissionSafeTemplateId(troopTemplateId);
            if (string.IsNullOrWhiteSpace(normalizedTroopTemplateId))
                return null;

            if (normalizedTroopTemplateId.EndsWith("_hero", StringComparison.Ordinal))
                return normalizedTroopTemplateId;

            if (!normalizedTroopTemplateId.EndsWith("_troop", StringComparison.Ordinal))
                return normalizedTroopTemplateId;

            string heroTemplateId = normalizedTroopTemplateId.Substring(0, normalizedTroopTemplateId.Length - "_troop".Length) + "_hero";
            if (heroTemplateId.StartsWith("mp_", StringComparison.Ordinal))
                return heroTemplateId;

            try
            {
                BasicCharacterObject heroTemplate = MBObjectManager.Instance.GetObject<BasicCharacterObject>(heroTemplateId);
                if (heroTemplate != null)
                    return heroTemplate.StringId;
            }
            catch
            {
            }

            return normalizedTroopTemplateId;
        }

        private static string TryResolveMultiplayerSafeCharacterId(TaleWorlds.CampaignSystem.CharacterObject character)
        {
            if (character == null)
                return null;

            string cultureId = character.Culture?.StringId;
            string cultureToken = TryMapCultureToMultiplayerToken(cultureId);
            if (string.IsNullOrWhiteSpace(cultureToken))
                return null;

            bool isMounted = character.IsMounted;
            bool isRanged = character.IsRanged;
            bool hasShield = TryGetCharacterHasShield(character);
            bool hasThrown = TryGetCharacterHasThrown(character);
            int tier = character.Tier;

            string coopControlTroopId = TryResolveCoopControlTroopId(cultureToken, isMounted, isRanged, tier);
            if (!string.IsNullOrWhiteSpace(coopControlTroopId))
                return coopControlTroopId;

            if (!isMounted && !isRanged && string.Equals(cultureToken, "empire", StringComparison.Ordinal) && tier < 4)
            {
                if (hasThrown)
                    return "mp_skirmisher_empire_troop";
            }

            var candidates = new List<string>();
            if (isMounted)
            {
                if (isRanged && string.Equals(cultureToken, "khuzait", StringComparison.Ordinal))
                    candidates.Add("mp_horse_archer_khuzait_troop");

                candidates.Add((tier >= 4 ? "mp_heavy_cavalry_" : "mp_light_cavalry_") + cultureToken + "_troop");
                candidates.Add("mp_light_cavalry_" + cultureToken + "_troop");
                candidates.Add("mp_heavy_cavalry_" + cultureToken + "_troop");
            }
            else if (isRanged)
            {
                candidates.Add((tier >= 4 ? "mp_heavy_ranged_" : "mp_light_ranged_") + cultureToken + "_troop");
                candidates.Add("mp_light_ranged_" + cultureToken + "_troop");
                candidates.Add("mp_heavy_ranged_" + cultureToken + "_troop");
                candidates.Add("mp_skirmisher_" + cultureToken + "_troop");
            }
            else
            {
                if (tier >= 5)
                    candidates.Add("mp_shock_infantry_" + cultureToken + "_troop");

                if (tier >= 4)
                    candidates.Add("mp_heavy_infantry_" + cultureToken + "_troop");

                candidates.Add("mp_light_infantry_" + cultureToken + "_troop");
                if (tier < 4)
                    candidates.Add("mp_heavy_infantry_" + cultureToken + "_troop");
                candidates.Add("mp_shock_infantry_" + cultureToken + "_troop");
                candidates.Add("mp_skirmisher_" + cultureToken + "_troop");
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string candidate in candidates)
            {
                if (string.IsNullOrWhiteSpace(candidate))
                    continue;
                if (!seen.Add(candidate))
                    continue;
                return NormalizeKnownMissionSafeTemplateId(candidate);
            }

            return null;
        }

        private static string NormalizeKnownMissionSafeTemplateId(string candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate))
                return candidate;

            switch (candidate)
            {
                case "mp_light_infantry_empire_troop":
                    return "mp_coop_light_infantry_empire_troop";
                case "mp_heavy_infantry_aserai_troop":
                    return "mp_shock_infantry_aserai_troop";
                default:
                    return candidate;
            }
        }

        private static string BuildCoopMountedTemplateId(string cultureToken, bool isRanged)
        {
            if (string.IsNullOrWhiteSpace(cultureToken))
            {
                return isRanged
                    ? "mp_coop_light_horse_archer_khuzait_troop"
                    : "mp_coop_light_cavalry_sturgia_troop";
            }

            return isRanged
                ? "mp_coop_light_horse_archer_" + cultureToken + "_troop"
                : "mp_coop_light_cavalry_" + cultureToken + "_troop";
        }

        private static string TryResolveCoopControlTroopId(string cultureToken, bool isMounted, bool isRanged, int tier)
        {
            if (string.IsNullOrWhiteSpace(cultureToken))
                return null;

            if (isMounted)
                return BuildCoopMountedTemplateId(cultureToken, isRanged);

            if (string.Equals(cultureToken, "empire", StringComparison.Ordinal) && !isMounted && !isRanged && tier >= 4)
                return "mp_coop_heavy_infantry_empire_troop";

            return null;
        }

        private static string TryMapCultureToMultiplayerToken(string cultureId)
        {
            if (string.IsNullOrWhiteSpace(cultureId))
                return null;

            string normalized = cultureId.Trim().ToLowerInvariant();
            if (normalized.Contains("looter") || normalized.Contains("looters"))
                return "empire";
            if (normalized.Contains("sea_raider"))
                return "sturgia";
            if (normalized.Contains("forest_bandit"))
                return "battania";
            if (normalized.Contains("mountain_bandit"))
                return "vlandia";
            if (normalized.Contains("desert_bandit"))
                return "aserai";
            if (normalized.Contains("steppe_bandit"))
                return "khuzait";
            if (normalized.Contains("bandit"))
                return "empire";
            if (normalized.Contains("empire") || normalized.StartsWith("imperial"))
                return "empire";
            if (normalized.Contains("aserai"))
                return "aserai";
            if (normalized.Contains("battania") || normalized.Contains("battania") || normalized.StartsWith("battanian"))
                return "battania";
            if (normalized.Contains("khuzait"))
                return "khuzait";
            if (normalized.Contains("sturgia") || normalized.StartsWith("sturgian"))
                return "sturgia";
            if (normalized.Contains("vlandia") || normalized.StartsWith("vlandian"))
                return "vlandia";

            return null;
        }

        private static void LogHeroRosterContext(string heroId, List<object> rosterCharacters)
        {
            if (string.IsNullOrWhiteSpace(heroId) || rosterCharacters == null || rosterCharacters.Count == 0)
                return;

            try
            {
                List<string> candidates = new List<string>();
                foreach (object candidate in rosterCharacters)
                {
                    if (candidate == null)
                        continue;

                    string candidateId = TryGetStringId(candidate);
                    bool isHero = TryGetBoolProperty(candidate, "IsHero");
                    int tier = TryGetIntProperty(candidate, "Tier");
                    bool mounted = TryGetBoolProperty(candidate, "IsMounted");
                    candidates.Add((isHero ? "hero:" : "troop:") + candidateId + "/tier=" + tier + "/mounted=" + mounted);
                }

                ModLogger.Info("BattleDetector: hero '" + heroId + "' roster candidates = [" + string.Join(", ", candidates) + "].");
            }
            catch
            {
            }
        }

        private static string TryResolveCultureTroopId(object culture)
        {
            if (culture == null)
                return null;

            string[] candidateProperties =
            {
                "BasicTroop",
                "EliteBasicTroop",
                "MeleeMilitiaTroop",
                "RangedMilitiaTroop",
                "MeleeEliteMilitiaTroop",
                "RangedEliteMilitiaTroop"
            };

            foreach (string propertyName in candidateProperties)
            {
                object troop = TryGetPropertyValue(culture, propertyName);
                string troopId = TryGetStringId(troop);
                if (!string.IsNullOrWhiteSpace(troopId))
                    return troopId;
            }

            return null;
        }

        private static object TryGetPropertyValue(object instance, string propertyName)
        {
            if (instance == null || string.IsNullOrWhiteSpace(propertyName))
                return null;

            try
            {
                PropertyInfo property = instance.GetType().GetProperty(propertyName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (property != null)
                    return property.GetValue(instance, null);

                FieldInfo field = instance.GetType().GetField(propertyName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                return field?.GetValue(instance);
            }
            catch
            {
                return null;
            }
        }

        private static bool TrySetMemberValue(object instance, string memberName, object value)
        {
            if (instance == null || string.IsNullOrWhiteSpace(memberName))
                return false;

            try
            {
                PropertyInfo property = instance.GetType().GetProperty(memberName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (property != null && property.CanWrite)
                {
                    property.SetValue(instance, value, null);
                    return true;
                }

                FieldInfo field = instance.GetType().GetField(memberName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (field != null)
                {
                    field.SetValue(instance, value);
                    return true;
                }
            }
            catch
            {
            }

            return false;
        }

        private static string TryGetStringId(object instance)
        {
            if (instance is TaleWorlds.ObjectSystem.MBObjectBase mbObject)
                return mbObject.StringId;

            object value = TryGetPropertyValue(instance, "StringId");
            return value?.ToString();
        }

        private static string TryResolveSnapshotPartyId(object partyBase)
        {
            string partyId =
                TryGetStringId(partyBase) ??
                TryGetStringId(TryGetPropertyValue(partyBase, "MobileParty"));
            if (!string.IsNullOrWhiteSpace(partyId))
                return partyId;

            if (_hostCaptureNaval?.IsRaid == true && partyBase is PartyBase raidParty &&
                raidParty.Settlement?.StringId == _hostCaptureNaval.RaidSettlementId)
                return raidParty.Id;

            MapEvent battle = TryGetCurrentMapEventSafe();
            Settlement settlement =
                PlayerEncounter.EncounterSettlement ??
                battle?.MapEventSettlement ??
                MobileParty.MainParty?.CurrentSettlement;
            if (LordsHallCampaignBattleAdapter.IsCampaignStage(battle, settlement) &&
                partyBase is PartyBase nativePartyBase)
            {
                return nativePartyBase.Id;
            }

            return null;
        }

        private static bool TryGetBoolProperty(object instance, string propertyName)
        {
            object value = TryGetPropertyValue(instance, propertyName);
            return value is bool b && b;
        }

        private static string TryGetCultureId(object instance)
        {
            if (instance is BasicCharacterObject basicCharacter)
                return basicCharacter.Culture?.StringId;

            object culture = TryGetPropertyValue(instance, "Culture");
            return TryGetStringId(culture);
        }

        private static void ApplyCombatProfileSnapshot(TroopStackInfo troop, object characterObject)
        {
            if (troop == null || characterObject == null)
                return;

            troop.AttributeVigor = TryGetCharacterAttributeValue(characterObject, "Vigor");
            troop.AttributeControl = TryGetCharacterAttributeValue(characterObject, "Control");
            troop.AttributeEndurance = TryGetCharacterAttributeValue(characterObject, "Endurance");
            troop.SkillOneHanded = TryGetCharacterSkillValue(characterObject, "OneHanded");
            troop.SkillTwoHanded = TryGetCharacterSkillValue(characterObject, "TwoHanded");
            troop.SkillPolearm = TryGetCharacterSkillValue(characterObject, "Polearm");
            troop.SkillBow = TryGetCharacterSkillValue(characterObject, "Bow");
            troop.SkillCrossbow = TryGetCharacterSkillValue(characterObject, "Crossbow");
            troop.SkillThrowing = TryGetCharacterSkillValue(characterObject, "Throwing");
            troop.SkillRiding = TryGetCharacterSkillValue(characterObject, "Riding");
            troop.SkillAthletics = TryGetCharacterSkillValue(characterObject, "Athletics");
            troop.SkillRoguery = TryGetCharacterSkillValue(characterObject, "Roguery");
            troop.SkillMariner = TryGetCharacterMarinerSkillValue(characterObject);
            troop.SkillShipmaster = TryGetCharacterNavalSkillValue(characterObject, "Shipmaster");
            troop.IsMariner = TryGetCharacterIsMariner(characterObject);
            BackfillDerivedCombatAttributes(troop);
            troop.BaseHitPoints = TryGetCharacterBaseHitPoints(characterObject);
            troop.CharacterLevel = TryGetIntProperty(characterObject, "Level");
            troop.PerkIds = TryGetCharacterPerkIds(characterObject);
            troop.CaptainPerkEffects = TryGetCharacterCaptainPerkEffects(characterObject);
        }

        private static void BackfillDerivedCombatAttributes(TroopStackInfo troop)
        {
            if (troop == null)
                return;

            if (troop.AttributeVigor <= 0)
            {
                troop.AttributeVigor = DeriveCombatAttributeFromSkills(
                    troop.SkillOneHanded,
                    troop.SkillTwoHanded,
                    troop.SkillPolearm);
            }

            if (troop.AttributeControl <= 0)
            {
                troop.AttributeControl = DeriveCombatAttributeFromSkills(
                    troop.SkillBow,
                    troop.SkillCrossbow,
                    troop.SkillThrowing);
            }

            if (troop.AttributeEndurance <= 0)
            {
                troop.AttributeEndurance = DeriveCombatAttributeFromSkills(
                    troop.SkillRiding,
                    troop.SkillAthletics);
            }
        }

        private static int DeriveCombatAttributeFromSkills(params int[] skillValues)
        {
            if (skillValues == null || skillValues.Length == 0)
                return 0;

            int maxSkill = skillValues.Max();
            if (maxSkill <= 0)
                return 0;

            int derivedValue = 1 + (int)Math.Round(maxSkill / 40f, MidpointRounding.AwayFromZero);
            return Math.Max(1, Math.Min(10, derivedValue));
        }

        private static void ApplyHeroIdentitySnapshot(TroopStackInfo troop, object characterObject)
        {
            if (troop == null || characterObject == null)
                return;

            troop.HeroId = TryGetHeroId(characterObject);
            troop.HeroRole = TryGetHeroRole(characterObject);
            troop.HeroOccupationId = TryGetHeroOccupationId(characterObject);
            troop.HeroClanId = TryGetHeroClanId(characterObject);
            troop.HeroTemplateId = TryGetHeroTemplateId(characterObject);
            troop.HeroBodyProperties = TryGetHeroBodyProperties(characterObject);
            troop.HeroLevel = TryGetHeroLevel(characterObject);
            troop.HeroAge = TryGetHeroAge(characterObject);
            troop.HeroIsFemale = TryGetHeroIsFemale(characterObject);

            CharacterObject campaignCharacter = characterObject as CharacterObject;
            Hero hero = TryResolveHeroObject(characterObject);
            troop.CurrentHitPoints = hero != null ? Math.Max(0, hero.HitPoints) : 0;
            troop.IsPlayerCharacter = campaignCharacter?.IsPlayerCharacter ?? false;
            troop.IsPlayerClanHero = hero != null && Clan.PlayerClan != null && hero.Clan == Clan.PlayerClan;
            troop.HeroTotalArmorSum = campaignCharacter?.GetTotalArmorSum() ?? 0f;
            troop.HeroCanDieInBattle = hero == null || hero.CanDie(KillCharacterAction.KillCharacterActionDetail.DiedInBattle);
            troop.ForceUnconscious = ShouldForceStoryModeHeroUnconscious(characterObject);
        }

        private static bool ShouldForceStoryModeHeroUnconscious(object characterObject)
        {
            string characterId = TryGetStringId(characterObject);
            bool protectedStoryHero =
                string.Equals(characterId, "tutorial_npc_brother", StringComparison.Ordinal) ||
                string.Equals(characterId, "tutorial_npc_radagos", StringComparison.Ordinal) ||
                string.Equals(characterId, "radagos_henchman", StringComparison.Ordinal);
            return protectedStoryHero &&
                   TryGetStoryModeProgress(out bool mainStoryLineCompleted, out _) &&
                   !mainStoryLineCompleted;
        }

        private static bool TryGetStoryModeProgress(out bool mainStoryLineCompleted, out bool tutorialCompleted)
        {
            mainStoryLineCompleted = true;
            tutorialCompleted = true;

            try
            {
                Type storyModeManagerType = Type.GetType("StoryMode.StoryModeManager, StoryMode", false);
                object storyModeManager = TryGetStaticPropertyValue(storyModeManagerType, "Current");
                object mainStoryLine = TryGetPropertyValue(storyModeManager, "MainStoryLine");
                if (mainStoryLine == null)
                    return false;

                mainStoryLineCompleted = TryGetBoolProperty(mainStoryLine, "IsCompleted");
                object tutorialPhase = TryGetPropertyValue(mainStoryLine, "TutorialPhase");
                tutorialCompleted = tutorialPhase == null || TryGetBoolProperty(tutorialPhase, "IsCompleted");
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void CanonicalizeSnapshotSideCulture(BattleSideSnapshotMessage sideSnapshot)
        {
            if (sideSnapshot == null)
                return;

            string resolvedCultureId = IsSupportedSnapshotCultureId(sideSnapshot.CultureId)
                ? sideSnapshot.CultureId
                : ResolveDominantSideCultureId(sideSnapshot);
            sideSnapshot.CultureId = CanonicalizeSnapshotCultureId(resolvedCultureId);
        }

        private static string CanonicalizeSnapshotCultureId(string cultureId)
        {
            if (string.IsNullOrWhiteSpace(cultureId))
                return "empire";

            switch (cultureId.Trim().ToLowerInvariant())
            {
                case "empire":
                    return "empire";
                case "aserai":
                    return "aserai";
                case "battania":
                    return "battania";
                case "khuzait":
                    return "khuzait";
                case "sturgia":
                    return "sturgia";
                case "vlandia":
                    return "vlandia";
                default:
                    return "empire";
            }
        }

        private static bool IsSupportedSnapshotCultureId(string cultureId)
        {
            if (string.IsNullOrWhiteSpace(cultureId))
                return false;

            switch (cultureId.Trim().ToLowerInvariant())
            {
                case "empire":
                case "aserai":
                case "battania":
                case "khuzait":
                case "sturgia":
                case "vlandia":
                    return true;
                default:
                    return false;
            }
        }

        private static int TryGetCharacterAttributeValue(object instance, string attributeName)
        {
            object attributeObject = TryGetDefaultCharacterAttributeObject(attributeName);
            if (attributeObject == null)
                return 0;

            foreach (object source in EnumerateCombatProfileSources(instance))
            {
                int value = TryConvertToInt(TryInvokeMethod(source, "GetAttributeValue", attributeObject));
                if (value > 0)
                    return value;
            }

            return 0;
        }

        private static int TryGetCharacterSkillValue(object instance, string skillName)
        {
            object skillObject = TryGetDefaultSkillObject(skillName);
            if (skillObject == null)
                return 0;

            foreach (object source in EnumerateCombatProfileSources(instance))
            {
                int value = TryConvertToInt(TryInvokeMethod(source, "GetSkillValue", skillObject));
                if (value > 0)
                    return value;
            }

            return 0;
        }

        // Mariner is a War Sails skill, so it is not among DefaultSkills; without the
        // DLC the object does not exist and the value stays 0.
        private static int TryGetCharacterMarinerSkillValue(object instance) =>
            TryGetCharacterNavalSkillValue(instance, "Mariner");

        // War Sails skills (Mariner, Boatswain, Shipmaster) exist only with the DLC.
        private static int TryGetCharacterNavalSkillValue(object instance, string skillId)
        {
            SkillObject mariner = TryResolveSkillObject(skillId);
            if (mariner == null)
                return 0;

            foreach (object source in EnumerateCombatProfileSources(instance))
            {
                int value = TryConvertToInt(TryInvokeMethod(source, "GetSkillValue", mariner));
                if (value > 0)
                    return value;
            }

            return 0;
        }

        private static bool TryGetCharacterIsMariner(object instance)
        {
            foreach (object source in EnumerateCombatProfileSources(instance))
            {
                if (TryGetBoolProperty(source, "IsMariner"))
                    return true;
            }

            return false;
        }

        private static int TryGetCharacterBaseHitPoints(object instance)
        {
            foreach (object source in EnumerateCombatProfileSources(instance))
            {
                int maxHitPoints = TryGetIntProperty(source, "MaxHitPoints");
                if (maxHitPoints > 0)
                    return maxHitPoints;

                maxHitPoints = TryConvertToInt(TryInvokeMethod(source, "MaxHitPoints"));
                if (maxHitPoints > 0)
                    return maxHitPoints;

                int hitPoints = TryGetIntProperty(source, "HitPoints");
                if (hitPoints > 0)
                    return hitPoints;
            }

            return 0;
        }

        private static List<string> TryGetCharacterPerkIds(object instance)
        {
            Hero hero = TryResolveHeroObject(instance);
            if (hero == null)
                return new List<string>();

            List<object> perkObjects = GetCachedPerkObjects();
            if (perkObjects.Count == 0)
                return new List<string>();

            var perkIds = new List<string>();
            foreach (object perkObject in perkObjects)
            {
                if (!TryHeroHasPerk(hero, perkObject))
                    continue;

                string perkId = TryGetStringId(perkObject);
                if (!string.IsNullOrWhiteSpace(perkId))
                    perkIds.Add(perkId);
            }

            return perkIds;
        }

        private static List<CaptainPerkEffectSnapshotMessage> TryGetCharacterCaptainPerkEffects(object instance)
        {
            Hero hero = TryResolveHeroObject(instance);
            if (hero == null)
                return new List<CaptainPerkEffectSnapshotMessage>();

            var effects = new List<CaptainPerkEffectSnapshotMessage>();
            var seenPerkIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (object perkObject in GetCachedPerkObjects())
            {
                if (perkObject == null || !TryHeroHasPerk(hero, perkObject))
                    continue;

                string primaryRole = TryGetPropertyValue(perkObject, "PrimaryRole")?.ToString();
                string secondaryRole = TryGetPropertyValue(perkObject, "SecondaryRole")?.ToString();
                bool captainIsPrimary = string.Equals(primaryRole, "Captain", StringComparison.OrdinalIgnoreCase);
                bool captainIsSecondary = string.Equals(secondaryRole, "Captain", StringComparison.OrdinalIgnoreCase);
                if (!captainIsPrimary && !captainIsSecondary)
                    continue;

                string perkId = TryGetStringId(perkObject);
                if (string.IsNullOrWhiteSpace(perkId) || !seenPerkIds.Add(perkId))
                    continue;

                string bonusProperty = captainIsPrimary ? "PrimaryBonus" : "SecondaryBonus";
                string incrementProperty = captainIsPrimary ? "PrimaryIncrementType" : "SecondaryIncrementType";
                effects.Add(new CaptainPerkEffectSnapshotMessage
                {
                    PerkId = perkId,
                    Bonus = TryConvertToFloat(TryGetPropertyValue(perkObject, bonusProperty)),
                    IncrementType = TryGetPropertyValue(perkObject, incrementProperty)?.ToString()
                });
            }

            return effects
                .OrderBy(effect => effect.PerkId, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static List<string> TryGetHeroPerkIdsByPartyRoles(Hero hero, params string[] roleNames)
        {
            if (hero == null || roleNames == null || roleNames.Length == 0)
                return new List<string>();

            List<object> perkObjects = GetCachedPerkObjects();
            if (perkObjects.Count == 0)
                return new List<string>();

            var perkIds = new List<string>();
            foreach (object perkObject in perkObjects)
            {
                if (!PerkMatchesAnyPartyRole(perkObject, roleNames) || !TryHeroHasPerk(hero, perkObject))
                    continue;

                string perkId = TryGetStringId(perkObject);
                if (!string.IsNullOrWhiteSpace(perkId))
                    perkIds.Add(perkId);
            }

            return perkIds;
        }

        private static bool PerkMatchesAnyPartyRole(object perkObject, params string[] roleNames)
        {
            if (perkObject == null || roleNames == null || roleNames.Length == 0)
                return false;

            string primaryRole = TryGetPropertyValue(perkObject, "PrimaryRole")?.ToString();
            string secondaryRole = TryGetPropertyValue(perkObject, "SecondaryRole")?.ToString();
            for (int i = 0; i < roleNames.Length; i++)
            {
                string roleName = roleNames[i];
                if (string.IsNullOrWhiteSpace(roleName))
                    continue;

                if (string.Equals(primaryRole, roleName, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(secondaryRole, roleName, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static List<object> GetCachedPerkObjects()
        {
            if (_cachedPerkObjects != null)
                return _cachedPerkObjects;

            var perkObjects = new List<object>();
            try
            {
                Type perkObjectType = TryGetKnownGameType("TaleWorlds.CampaignSystem.CharacterDevelopment.PerkObject");
                if (perkObjectType != null && MBObjectManager.Instance != null)
                {
                    object allPerks = TryGetStaticPropertyValue(perkObjectType, "All");
                    if (allPerks is System.Collections.IEnumerable allPerksEnumerable)
                    {
                        foreach (object perkObject in allPerksEnumerable)
                        {
                            if (perkObject != null)
                                perkObjects.Add(perkObject);
                        }
                    }

                    MethodInfo getObjectTypeListMethod = MBObjectManager.Instance.GetType()
                        .GetMethods(BindingFlags.Public | BindingFlags.Instance)
                        .FirstOrDefault(method =>
                            string.Equals(method.Name, "GetObjectTypeList", StringComparison.Ordinal) &&
                            method.IsGenericMethodDefinition &&
                            method.GetParameters().Length == 0);
                    if (perkObjects.Count == 0 && getObjectTypeListMethod != null)
                    {
                        object result = getObjectTypeListMethod.MakeGenericMethod(perkObjectType).Invoke(MBObjectManager.Instance, null);
                        if (result is System.Collections.IEnumerable enumerable)
                        {
                            foreach (object perkObject in enumerable)
                            {
                                if (perkObject != null)
                                    perkObjects.Add(perkObject);
                            }
                        }
                    }
                }
            }
            catch
            {
            }

            _cachedPerkObjects = perkObjects;
            return _cachedPerkObjects;
        }

        private static bool TryHeroHasPerk(Hero hero, object perkObject)
        {
            if (hero == null || perkObject == null)
                return false;

            foreach (object source in new object[]
                     {
                         hero,
                         TryGetPropertyValue(hero, "HeroDeveloper") ?? TryGetPropertyValue(hero, "Developer"),
                         hero.CharacterObject
                     })
            {
                if (source == null)
                    continue;

                object result = TryInvokeMethod(source, "GetPerkValue", perkObject);
                if (result is bool hasPerk)
                    return hasPerk;
            }

            return false;
        }

        private static IEnumerable<object> EnumerateCombatProfileSources(object instance)
        {
            if (instance == null)
                yield break;

            var yielded = new HashSet<object>();
            foreach (object source in new object[]
                     {
                         instance,
                         TryGetPropertyValue(instance, "CharacterObject"),
                         TryGetPropertyValue(instance, "OriginalCharacter")
                     })
            {
                if (source != null && yielded.Add(source))
                    yield return source;
            }

            Hero hero = TryResolveHeroObject(instance);
            if (hero != null)
            {
                if (yielded.Add(hero))
                    yield return hero;

                if (hero.CharacterObject != null && yielded.Add(hero.CharacterObject))
                    yield return hero.CharacterObject;

                if (hero.CharacterObject?.OriginalCharacter != null && yielded.Add(hero.CharacterObject.OriginalCharacter))
                    yield return hero.CharacterObject.OriginalCharacter;
            }
        }

        private static object TryGetDefaultSkillObject(string skillName)
        {
            if (string.IsNullOrWhiteSpace(skillName))
                return null;

            if (CachedDefaultSkillObjects.TryGetValue(skillName, out object cached))
                return cached;

            Type defaultSkillsType = TryGetKnownGameType(
                "TaleWorlds.Core.DefaultSkills",
                "TaleWorlds.CampaignSystem.CharacterDevelopment.DefaultSkills");
            object skillObject = TryGetStaticPropertyValue(defaultSkillsType, skillName);
            CachedDefaultSkillObjects[skillName] = skillObject;
            return skillObject;
        }

        private static object TryGetDefaultCharacterAttributeObject(string attributeName)
        {
            if (string.IsNullOrWhiteSpace(attributeName))
                return null;

            if (CachedDefaultCharacterAttributeObjects.TryGetValue(attributeName, out object cached))
                return cached;

            Type defaultCharacterAttributesType = TryGetKnownGameType(
                "TaleWorlds.CampaignSystem.CharacterDevelopment.DefaultCharacterAttributes",
                "TaleWorlds.Core.DefaultCharacterAttributes");
            object attributeObject = TryGetStaticPropertyValue(defaultCharacterAttributesType, attributeName);
            CachedDefaultCharacterAttributeObjects[attributeName] = attributeObject;
            return attributeObject;
        }

        private static Hero TryResolveHeroObject(object instance)
        {
            if (instance is Hero hero)
                return hero;

            if (instance is CharacterObject characterObject)
                return characterObject.HeroObject;

            object heroObject = TryGetPropertyValue(instance, "HeroObject") ?? TryGetPropertyValue(instance, "Hero");
            return heroObject as Hero;
        }

        private static string TryGetHeroId(object instance)
        {
            Hero hero = TryResolveHeroObject(instance);
            if (hero != null)
                return hero.StringId;

            object heroObject = TryGetPropertyValue(instance, "HeroObject") ?? TryGetPropertyValue(instance, "Hero");
            return TryGetStringId(heroObject);
        }

        private static string TryGetHeroRole(object instance)
        {
            Hero hero = TryResolveHeroObject(instance);
            if (hero == null)
                return null;

            bool isMainHero = false;
            try
            {
                isMainHero = Hero.MainHero != null && ReferenceEquals(hero, Hero.MainHero);
            }
            catch
            {
                isMainHero = TryGetBoolProperty(hero, "IsMainHero");
            }

            if (isMainHero || hero.IsHumanPlayerCharacter)
                return "player";

            if (hero.IsPlayerCompanion || hero.CompanionOf != null)
                return "companion";

            if (hero.IsLord)
                return "lord";

            if (hero.IsWanderer)
                return "wanderer";

            string occupationId = NormalizeHeroIdentityToken(hero.Occupation.ToString());
            return string.IsNullOrWhiteSpace(occupationId)
                ? "hero"
                : occupationId;
        }

        private static string TryGetHeroOccupationId(object instance)
        {
            Hero hero = TryResolveHeroObject(instance);
            if (hero != null)
                return NormalizeHeroIdentityToken(hero.Occupation.ToString());

            object heroObject = TryGetPropertyValue(instance, "HeroObject") ?? TryGetPropertyValue(instance, "Hero");
            object occupation = TryGetPropertyValue(heroObject, "Occupation");
            return NormalizeHeroIdentityToken(occupation?.ToString());
        }

        private static string TryGetHeroClanId(object instance)
        {
            Hero hero = TryResolveHeroObject(instance);
            if (hero != null)
                return hero.Clan?.StringId;

            object heroObject = TryGetPropertyValue(instance, "HeroObject") ?? TryGetPropertyValue(instance, "Hero");
            object clan = TryGetPropertyValue(heroObject, "Clan");
            return TryGetStringId(clan);
        }

        private static string TryGetHeroTemplateId(object instance)
        {
            if (instance is CharacterObject characterObject)
            {
                string templateId = TryGetStringId(TryGetPropertyValue(characterObject, "Template"));
                if (!string.IsNullOrWhiteSpace(templateId))
                    return templateId;

                string originalCharacterId = characterObject.OriginalCharacter?.StringId;
                if (!string.IsNullOrWhiteSpace(originalCharacterId))
                    return originalCharacterId;

                if (!string.IsNullOrWhiteSpace(characterObject.StringId))
                    return characterObject.StringId;
            }

            Hero hero = TryResolveHeroObject(instance);
            if (hero?.CharacterObject != null)
            {
                string heroTemplateId = TryGetStringId(TryGetPropertyValue(hero.CharacterObject, "Template"));
                if (!string.IsNullOrWhiteSpace(heroTemplateId))
                    return heroTemplateId;

                if (hero.CharacterObject.OriginalCharacter != null)
                    return hero.CharacterObject.OriginalCharacter.StringId;

                if (!string.IsNullOrWhiteSpace(hero.CharacterObject.StringId))
                    return hero.CharacterObject.StringId;
            }

            object originalCharacter = TryGetPropertyValue(instance, "OriginalCharacter");
            string originalCharacterIdFallback = TryGetStringId(originalCharacter);
            if (!string.IsNullOrWhiteSpace(originalCharacterIdFallback))
                return originalCharacterIdFallback;

            string templateIdFallback = TryGetStringId(TryGetPropertyValue(instance, "Template"));
            if (!string.IsNullOrWhiteSpace(templateIdFallback))
                return templateIdFallback;

            object heroObject = TryGetPropertyValue(instance, "HeroObject") ?? TryGetPropertyValue(instance, "Hero");
            object heroCharacter = TryGetPropertyValue(heroObject, "CharacterObject");
            string heroCharacterTemplateId = TryGetStringId(TryGetPropertyValue(heroCharacter, "Template"));
            if (!string.IsNullOrWhiteSpace(heroCharacterTemplateId))
                return heroCharacterTemplateId;

            object heroOriginalCharacter = TryGetPropertyValue(heroCharacter, "OriginalCharacter");
            string heroOriginalCharacterId = TryGetStringId(heroOriginalCharacter);
            if (!string.IsNullOrWhiteSpace(heroOriginalCharacterId))
                return heroOriginalCharacterId;

            string heroCharacterId = TryGetStringId(heroCharacter);
            if (!string.IsNullOrWhiteSpace(heroCharacterId))
                return heroCharacterId;

            return TryGetHeroId(instance);
        }

        private static int TryGetHeroLevel(object instance)
        {
            Hero hero = TryResolveHeroObject(instance);
            if (hero != null)
                return TryGetIntProperty(hero, "Level");

            object heroObject = TryGetPropertyValue(instance, "HeroObject") ?? TryGetPropertyValue(instance, "Hero");
            return TryGetIntProperty(heroObject, "Level");
        }

        private static string TryGetHeroBodyProperties(object instance)
        {
            Hero hero = TryResolveHeroObject(instance);
            if (hero != null)
            {
                object heroBodyProperties = TryGetPropertyValue(hero, "BodyProperties");
                if (heroBodyProperties is BodyProperties bodyProperties)
                    return bodyProperties.ToString();
            }

            object heroObject = TryGetPropertyValue(instance, "HeroObject") ?? TryGetPropertyValue(instance, "Hero");
            object reflectedBodyProperties = TryGetPropertyValue(heroObject, "BodyProperties");
            return reflectedBodyProperties?.ToString();
        }

        private static float TryGetHeroAge(object instance)
        {
            Hero hero = TryResolveHeroObject(instance);
            if (hero != null)
                return TryGetFloatProperty(hero, "Age");

            object heroObject = TryGetPropertyValue(instance, "HeroObject") ?? TryGetPropertyValue(instance, "Hero");
            return TryGetFloatProperty(heroObject, "Age");
        }

        private static bool TryGetHeroIsFemale(object instance)
        {
            Hero hero = TryResolveHeroObject(instance);
            if (hero != null)
                return TryGetBoolProperty(hero, "IsFemale") || TryGetBoolProperty(hero.CharacterObject, "IsFemale");

            if (instance is CharacterObject characterObject)
                return characterObject.IsFemale;

            object heroObject = TryGetPropertyValue(instance, "HeroObject") ?? TryGetPropertyValue(instance, "Hero");
            if (TryGetBoolProperty(heroObject, "IsFemale"))
                return true;

            object heroCharacter = TryGetPropertyValue(heroObject, "CharacterObject");
            return TryGetBoolProperty(heroCharacter, "IsFemale");
        }

        private static string NormalizeHeroIdentityToken(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            var normalized = new List<char>(value.Length + 4);
            for (int i = 0; i < value.Length; i++)
            {
                char current = value[i];
                if (char.IsWhiteSpace(current) || current == '-')
                {
                    if (normalized.Count > 0 && normalized[normalized.Count - 1] != '_')
                        normalized.Add('_');
                    continue;
                }

                if (char.IsUpper(current) && i > 0)
                {
                    char previous = value[i - 1];
                    char next = i + 1 < value.Length ? value[i + 1] : '\0';
                    if (char.IsLower(previous) || (next != '\0' && char.IsLower(next)))
                        normalized.Add('_');
                }

                normalized.Add(char.ToLowerInvariant(current));
            }

            return new string(normalized.ToArray()).Trim('_');
        }

        private static void ApplyCombatEquipmentSnapshot(TroopStackInfo troop, object characterObject, BattleSnapshotMessage snapshot = null)
        {
            if (troop == null || characterObject == null)
                return;

            object equipment = TryResolvePrimaryCombatEquipment(characterObject);
            if (equipment == null)
                return;

            ApplyCombatEquipmentSnapshot(troop, BuildCombatEquipmentVariantSnapshot(equipment, snapshot));
        }

        private static bool TryApplyNightHideoutMainHeroStealthEquipment(
            BattleSnapshotMessage snapshot,
            out string diagnostics)
        {
            diagnostics = "not-started";
            Hero mainHero = Hero.MainHero;
            object stealthEquipment = mainHero?.StealthEquipment;
            if (snapshot?.Sides == null ||
                mainHero == null ||
                stealthEquipment == null ||
                string.IsNullOrWhiteSpace(mainHero.StringId))
            {
                diagnostics =
                    "contract-missing Snapshot=" + (snapshot?.Sides != null) +
                    " MainHero=" + (mainHero != null) +
                    " StealthEquipment=" + (stealthEquipment != null);
                return false;
            }

            List<TroopStackInfo> matches = snapshot.Sides
                .Where(side => side != null)
                .SelectMany(side =>
                    (side.Parties ?? new List<BattlePartySnapshotMessage>())
                    .Where(party => party?.Troops != null)
                    .SelectMany(party => party.Troops)
                    .Concat(side.Troops ?? new List<TroopStackInfo>()))
                .Where(troop =>
                    troop != null &&
                    troop.IsHero &&
                    (troop.IsPlayerCharacter ||
                     string.Equals(
                         troop.HeroId,
                         mainHero.StringId,
                         StringComparison.OrdinalIgnoreCase)))
                .ToList();
            if (matches.Count == 0)
            {
                diagnostics = "main-hero-entry-missing HeroId=" + mainHero.StringId;
                return false;
            }

            var appliedEntries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (TroopStackInfo troop in matches)
            {
                ApplyCombatEquipmentSnapshot(
                    troop,
                    BuildCombatEquipmentVariantSnapshot(stealthEquipment, snapshot));
                NormalizeMountedFlagFromCombatHorse(troop);
                appliedEntries.Add(troop.EntryId ?? troop.HeroId ?? mainHero.StringId);
            }

            diagnostics =
                "applied=" + appliedEntries.Count +
                " HeroId=" + mainHero.StringId +
                " Weapon0=" + (matches[0].CombatItem0Id ?? "empty") +
                " Body=" + (matches[0].CombatBodyId ?? "empty") +
                " Mounted=" + matches[0].IsMounted;
            return appliedEntries.Count > 0;
        }

        private static void ApplyCombatEquipmentSnapshot(TroopStackInfo troop, CombatEquipmentVariantSnapshot equipment)
        {
            if (troop == null || equipment == null)
                return;

            troop.CombatItem0Id = equipment.CombatItem0Id;
            troop.CombatItem0Amount = equipment.CombatItem0Amount;
            troop.CombatItem0CraftedWeaponKey = equipment.CombatItem0CraftedWeaponKey;
            troop.CombatItem0ModifierId = equipment.CombatItem0ModifierId;
            troop.CombatItem1Id = equipment.CombatItem1Id;
            troop.CombatItem1Amount = equipment.CombatItem1Amount;
            troop.CombatItem1CraftedWeaponKey = equipment.CombatItem1CraftedWeaponKey;
            troop.CombatItem1ModifierId = equipment.CombatItem1ModifierId;
            troop.CombatItem2Id = equipment.CombatItem2Id;
            troop.CombatItem2Amount = equipment.CombatItem2Amount;
            troop.CombatItem2CraftedWeaponKey = equipment.CombatItem2CraftedWeaponKey;
            troop.CombatItem2ModifierId = equipment.CombatItem2ModifierId;
            troop.CombatItem3Id = equipment.CombatItem3Id;
            troop.CombatItem3Amount = equipment.CombatItem3Amount;
            troop.CombatItem3CraftedWeaponKey = equipment.CombatItem3CraftedWeaponKey;
            troop.CombatItem3ModifierId = equipment.CombatItem3ModifierId;
            troop.CombatHeadId = equipment.CombatHeadId;
            troop.CombatBodyId = equipment.CombatBodyId;
            troop.CombatLegId = equipment.CombatLegId;
            troop.CombatGlovesId = equipment.CombatGlovesId;
            troop.CombatCapeId = equipment.CombatCapeId;
            troop.CombatHorseId = equipment.CombatHorseId;
            troop.CombatHorseHarnessId = equipment.CombatHorseHarnessId;
        }

        private static void NormalizeMountedFlagFromCombatHorse(TroopStackInfo troop)
        {
            if (troop == null)
                return;

            troop.IsMounted = !string.IsNullOrWhiteSpace(troop.CombatHorseId);
        }

        private static object TryResolvePrimaryCombatEquipment(object instance)
        {
            if (instance == null)
                return null;

            foreach (string propertyName in new[] { "FirstBattleEquipment", "BattleEquipment", "SecondBattleEquipment", "Equipment" })
            {
                object equipment = TryGetPropertyValue(instance, propertyName);
                if (equipment != null && !TryGetBoolProperty(equipment, "IsCivilian"))
                    return equipment;
            }

            foreach (object equipment in EnumerateCharacterEquipments(instance))
            {
                if (equipment != null && !TryGetBoolProperty(equipment, "IsCivilian"))
                    return equipment;
            }

            foreach (object equipment in EnumerateCharacterEquipments(instance))
            {
                if (equipment != null)
                    return equipment;
            }

            return null;
        }

        private static object TryResolveRandomBattleEquipment(object instance)
        {
            if (instance == null)
                return null;

            foreach (string propertyName in new[] { "RandomBattleEquipment", "GetRandomEquipment" })
            {
                object equipment = TryGetPropertyValue(instance, propertyName);
                if (equipment != null && !TryGetBoolProperty(equipment, "IsCivilian"))
                    return equipment;
            }

            object invokedEquipment = TryInvokeMethod(instance, "GetRandomEquipment");
            if (invokedEquipment != null && !TryGetBoolProperty(invokedEquipment, "IsCivilian"))
                return invokedEquipment;

            return null;
        }

        private static string TryGetEquipmentSlotItemId(object equipment, EquipmentIndex slot)
        {
            if (equipment == null)
                return null;

            try
            {
                MethodInfo getEquipmentFromSlot = equipment.GetType().GetMethod(
                    "GetEquipmentFromSlot",
                    BindingFlags.Public | BindingFlags.Instance,
                    null,
                    new[] { typeof(EquipmentIndex) },
                    null);

                if (getEquipmentFromSlot != null)
                {
                    object equipmentElement = getEquipmentFromSlot.Invoke(equipment, new object[] { slot });
                    string itemId = TryGetEquipmentElementItemId(equipmentElement);
                    if (!string.IsNullOrWhiteSpace(itemId))
                        return itemId;
                }
            }
            catch
            {
            }

            try
            {
                MethodInfo getEquipmentElement = equipment.GetType().GetMethod(
                    "GetEquipmentElement",
                    BindingFlags.Public | BindingFlags.Instance,
                    null,
                    new[] { typeof(EquipmentIndex) },
                    null);

                if (getEquipmentElement != null)
                {
                    object equipmentElement = getEquipmentElement.Invoke(equipment, new object[] { slot });
                    string itemId = TryGetEquipmentElementItemId(equipmentElement);
                    if (!string.IsNullOrWhiteSpace(itemId))
                        return itemId;
                }
            }
            catch
            {
            }

            try
            {
                PropertyInfo indexer = equipment.GetType()
                    .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                    .FirstOrDefault(property =>
                    {
                        ParameterInfo[] parameters = property.GetIndexParameters();
                        return parameters.Length == 1 && parameters[0].ParameterType == typeof(EquipmentIndex);
                    });

                if (indexer != null)
                {
                    object equipmentElement = indexer.GetValue(equipment, new object[] { slot });
                    string itemId = TryGetEquipmentElementItemId(equipmentElement);
                    if (!string.IsNullOrWhiteSpace(itemId))
                        return itemId;
                }
            }
            catch
            {
            }

            return null;
        }

        private static int? TryGetEquipmentSlotItemAmount(object equipment, EquipmentIndex slot)
        {
            if (equipment == null)
                return null;

            try
            {
                MethodInfo getEquipmentFromSlot = equipment.GetType().GetMethod(
                    "GetEquipmentFromSlot",
                    BindingFlags.Public | BindingFlags.Instance,
                    null,
                    new[] { typeof(EquipmentIndex) },
                    null);

                if (getEquipmentFromSlot != null)
                {
                    object equipmentElement = getEquipmentFromSlot.Invoke(equipment, new object[] { slot });
                    int? itemAmount = TryGetEquipmentElementAmount(equipmentElement);
                    if (itemAmount.HasValue)
                        return itemAmount;
                }
            }
            catch
            {
            }

            try
            {
                MethodInfo getEquipmentElement = equipment.GetType().GetMethod(
                    "GetEquipmentElement",
                    BindingFlags.Public | BindingFlags.Instance,
                    null,
                    new[] { typeof(EquipmentIndex) },
                    null);

                if (getEquipmentElement != null)
                {
                    object equipmentElement = getEquipmentElement.Invoke(equipment, new object[] { slot });
                    int? itemAmount = TryGetEquipmentElementAmount(equipmentElement);
                    if (itemAmount.HasValue)
                        return itemAmount;
                }
            }
            catch
            {
            }

            try
            {
                PropertyInfo indexer = equipment.GetType()
                    .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                    .FirstOrDefault(property =>
                    {
                        ParameterInfo[] parameters = property.GetIndexParameters();
                        return parameters.Length == 1 && parameters[0].ParameterType == typeof(EquipmentIndex);
                    });

                if (indexer != null)
                {
                    object equipmentElement = indexer.GetValue(equipment, new object[] { slot });
                    int? itemAmount = TryGetEquipmentElementAmount(equipmentElement);
                    if (itemAmount.HasValue)
                        return itemAmount;
                }
            }
            catch
            {
            }

            return null;
        }

        private static string TryGetEquipmentElementItemId(object equipmentElement)
        {
            if (equipmentElement == null)
                return null;

            object item = TryGetPropertyValue(equipmentElement, "Item") ?? TryGetPropertyValue(equipmentElement, "ItemObject");
            return TryGetStringId(item);
        }

        private static int? TryGetEquipmentElementAmount(object equipmentElement)
        {
            if (equipmentElement == null)
                return null;

            try
            {
                MethodInfo getModifiedStackCountForUsage = equipmentElement.GetType().GetMethod(
                    "GetModifiedStackCountForUsage",
                    BindingFlags.Public | BindingFlags.Instance,
                    null,
                    new[] { typeof(int) },
                    null);

                if (getModifiedStackCountForUsage != null)
                {
                    int amount = Math.Max(0, TryConvertToInt(getModifiedStackCountForUsage.Invoke(equipmentElement, new object[] { 0 })));
                    if (amount > 0)
                        return amount;
                }
            }
            catch
            {
            }

            int directAmount = Math.Max(0, TryGetIntProperty(equipmentElement, "Amount"));
            if (directAmount > 0)
                return directAmount;

            return null;
        }

        private static void ApplyCraftedWeaponSlotSnapshot(
            BattleSnapshotMessage snapshot,
            object equipment,
            EquipmentIndex slot,
            string itemId,
            out string craftedWeaponKey,
            out string modifierId)
        {
            craftedWeaponKey = null;
            modifierId = null;

            object equipmentElement = TryGetEquipmentSlotElement(equipment, slot);
            modifierId = TryGetEquipmentElementItemModifierId(equipmentElement);
            if (snapshot == null || string.IsNullOrWhiteSpace(itemId))
                return;

            ItemObject itemObject = TryGetEquipmentElementItemObject(equipmentElement);
            if (itemObject == null || !TryGetBoolProperty(itemObject, "IsCraftedByPlayer"))
                return;

            object weaponDesign = TryGetPropertyValue(itemObject, "WeaponDesign");
            if (weaponDesign == null)
                return;

            CraftedWeaponSnapshotMessage craftedWeapon = TryBuildCraftedWeaponSnapshot(itemObject, itemId, weaponDesign);
            if (craftedWeapon == null || string.IsNullOrWhiteSpace(craftedWeapon.Key))
                return;

            if (snapshot.CraftedWeapons == null)
                snapshot.CraftedWeapons = new List<CraftedWeaponSnapshotMessage>();

            bool alreadyCaptured = snapshot.CraftedWeapons.Any(existing =>
                existing != null &&
                string.Equals(existing.Key, craftedWeapon.Key, StringComparison.OrdinalIgnoreCase));
            if (!alreadyCaptured)
                snapshot.CraftedWeapons.Add(craftedWeapon);

            craftedWeaponKey = craftedWeapon.Key;
        }

        private static object TryGetEquipmentSlotElement(object equipment, EquipmentIndex slot)
        {
            if (equipment == null)
                return null;

            try
            {
                MethodInfo getEquipmentFromSlot = equipment.GetType().GetMethod(
                    "GetEquipmentFromSlot",
                    BindingFlags.Public | BindingFlags.Instance,
                    null,
                    new[] { typeof(EquipmentIndex) },
                    null);

                if (getEquipmentFromSlot != null)
                    return getEquipmentFromSlot.Invoke(equipment, new object[] { slot });
            }
            catch
            {
            }

            try
            {
                MethodInfo getEquipmentElement = equipment.GetType().GetMethod(
                    "GetEquipmentElement",
                    BindingFlags.Public | BindingFlags.Instance,
                    null,
                    new[] { typeof(EquipmentIndex) },
                    null);

                if (getEquipmentElement != null)
                    return getEquipmentElement.Invoke(equipment, new object[] { slot });
            }
            catch
            {
            }

            try
            {
                PropertyInfo indexer = equipment.GetType()
                    .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                    .FirstOrDefault(property =>
                    {
                        ParameterInfo[] parameters = property.GetIndexParameters();
                        return parameters.Length == 1 && parameters[0].ParameterType == typeof(EquipmentIndex);
                    });

                if (indexer != null)
                    return indexer.GetValue(equipment, new object[] { slot });
            }
            catch
            {
            }

            return null;
        }

        private static ItemObject TryGetEquipmentElementItemObject(object equipmentElement)
        {
            if (equipmentElement == null)
                return null;

            return TryGetPropertyValue(equipmentElement, "Item") as ItemObject ??
                   TryGetPropertyValue(equipmentElement, "ItemObject") as ItemObject;
        }

        private static string TryGetEquipmentElementItemModifierId(object equipmentElement)
        {
            if (equipmentElement == null)
                return null;

            object itemModifier =
                TryGetPropertyValue(equipmentElement, "ItemModifier") ??
                TryGetPropertyValue(equipmentElement, "Modifier");
            return TryGetStringId(itemModifier);
        }

        // Reuse the exact battle fingerprint for detached aftermath visuals.
        // Reads the current item's prepared design; does not register/replace an
        // ItemObject, mutate equipment, or adopt an alias by reused save-local ID.
        internal static bool TryGetCraftedVisualMirrorId(ItemObject item, out string mirrorId)
        {
            var snapshot = CaptureCraftedVisualDefinition(item);
            mirrorId = snapshot?.MirrorItemId;
            return !string.IsNullOrEmpty(mirrorId);
        }

        internal static CraftedWeaponSnapshotMessage CaptureCraftedVisualDefinition(ItemObject item) =>
            item == null || !TryGetBoolProperty(item, "IsCraftedByPlayer") ? null :
                TryBuildCraftedWeaponSnapshot(item, item.StringId, TryGetPropertyValue(item, "WeaponDesign"));

        private static CraftedWeaponSnapshotMessage TryBuildCraftedWeaponSnapshot(
            ItemObject itemObject,
            string itemId,
            object weaponDesign)
        {
            if (itemObject == null || weaponDesign == null)
                return null;

            string craftingTemplateId =
                TryGetStringId(TryGetPropertyValue(weaponDesign, "Template")) ??
                TryGetStringId(TryGetPropertyValue(weaponDesign, "CraftingTemplate"));
            if (string.IsNullOrWhiteSpace(craftingTemplateId))
                return null;

            List<CraftedWeaponPieceSnapshotMessage> pieces = BuildCraftedWeaponPiecesSnapshot(weaponDesign);
            if (pieces.Count == 0)
                return null;

            string modifierGroupId = TryGetCraftedWeaponModifierGroupId(itemObject, weaponDesign);
            string cultureId = TryGetCultureId(itemObject);
            string name =
                TryGetPropertyValue(itemObject, "Name")?.ToString() ??
                TryGetPropertyValue(weaponDesign, "WeaponName")?.ToString() ??
                TryGetPropertyValue(weaponDesign, "CraftedWeaponName")?.ToString() ??
                itemId;
            string weaponDesignHash =
                TryGetPropertyValue(weaponDesign, "HashedCode")?.ToString() ??
                TryGetPropertyValue(weaponDesign, "Hash")?.ToString() ??
                TryGetPropertyValue(itemObject, "StringId")?.ToString();

            var stableParts = new List<string>
            {
                itemId ?? string.Empty,
                craftingTemplateId ?? string.Empty,
                modifierGroupId ?? string.Empty,
                cultureId ?? string.Empty,
                name ?? string.Empty,
                weaponDesignHash ?? string.Empty
            };
            foreach (CraftedWeaponPieceSnapshotMessage piece in pieces
                         .OrderBy(piece => piece.PieceType, StringComparer.OrdinalIgnoreCase)
                         .ThenBy(piece => piece.PieceId, StringComparer.OrdinalIgnoreCase))
            {
                stableParts.Add((piece.PieceType ?? string.Empty) + ":" +
                                (piece.PieceId ?? string.Empty) + ":" +
                                piece.ScalePercentage.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }

            string stableHash = ComputeStableCraftedWeaponHash(string.Join("|", stableParts));
            return new CraftedWeaponSnapshotMessage
            {
                Key = "cw_" + stableHash,
                OriginalItemId = itemId,
                MirrorItemId = "cs_crafted_" + stableHash,
                Name = name,
                CraftingTemplateId = craftingTemplateId,
                CultureId = cultureId,
                ModifierGroupId = modifierGroupId,
                WeaponDesignHash = weaponDesignHash,
                IsCraftedByPlayer = TryGetBoolProperty(itemObject, "IsCraftedByPlayer"),
                Pieces = pieces
            };
        }

        private static List<CraftedWeaponPieceSnapshotMessage> BuildCraftedWeaponPiecesSnapshot(object weaponDesign)
        {
            var pieces = new List<CraftedWeaponPieceSnapshotMessage>();
            object usedPiecesObject =
                TryGetPropertyValue(weaponDesign, "UsedPieces") ??
                TryGetPropertyValue(weaponDesign, "Pieces") ??
                TryGetPropertyValue(weaponDesign, "WeaponDesignElements");
            if (!(usedPiecesObject is IEnumerable usedPieces))
                return pieces;

            foreach (object designElement in usedPieces)
            {
                object craftingPiece = TryGetPropertyValue(designElement, "CraftingPiece");
                string pieceId = TryGetStringId(craftingPiece);
                if (string.IsNullOrWhiteSpace(pieceId))
                    continue;

                string pieceType =
                    TryGetPropertyValue(craftingPiece, "PieceType")?.ToString() ??
                    TryGetPropertyValue(designElement, "PieceType")?.ToString();
                if (string.IsNullOrWhiteSpace(pieceType))
                    continue;

                pieces.Add(new CraftedWeaponPieceSnapshotMessage
                {
                    PieceId = pieceId,
                    PieceType = pieceType,
                    ScalePercentage = TryGetWeaponDesignElementScalePercentage(designElement)
                });
            }

            return pieces;
        }

        private static int TryGetWeaponDesignElementScalePercentage(object designElement)
        {
            if (designElement == null)
                return 100;

            foreach (string propertyName in new[] { "ScalePercentage", "ScaleFactor", "Scale" })
            {
                int value = TryConvertToInt(TryGetPropertyValue(designElement, propertyName));
                if (value > 0)
                    return value;
            }

            int methodValue = TryConvertToInt(TryInvokeMethod(designElement, "GetScalePercentage"));
            return methodValue > 0 ? methodValue : 100;
        }

        private static string TryGetCraftedWeaponModifierGroupId(ItemObject itemObject, object weaponDesign)
        {
            foreach (object carrier in new[]
                     {
                         TryGetPropertyValue(itemObject, "ItemComponent"),
                         TryGetPropertyValue(itemObject, "WeaponComponent"),
                         weaponDesign
                     })
            {
                string modifierGroupId =
                    TryGetStringId(TryGetPropertyValue(carrier, "ItemModifierGroup")) ??
                    TryGetStringId(TryGetPropertyValue(carrier, "ModifierGroup"));
                if (!string.IsNullOrWhiteSpace(modifierGroupId))
                    return modifierGroupId;
            }

            return null;
        }

        private static string ComputeStableCraftedWeaponHash(string value)
        {
            unchecked
            {
                ulong hash = 1469598103934665603UL;
                foreach (char character in value ?? string.Empty)
                {
                    hash ^= char.ToLowerInvariant(character);
                    hash *= 1099511628211UL;
                }

                return hash.ToString("x16", System.Globalization.CultureInfo.InvariantCulture);
            }
        }

        private static string FormatCombatEquipmentSummary(TroopStackInfo troop)
        {
            if (troop == null)
                return string.Empty;

            List<string> parts = new List<string>();
            AddCombatEquipmentSummaryPart(parts, "Item0", troop.CombatItem0Id, troop.CombatItem0Amount);
            AddCombatEquipmentSummaryPart(parts, "Item1", troop.CombatItem1Id, troop.CombatItem1Amount);
            AddCombatEquipmentSummaryPart(parts, "Item2", troop.CombatItem2Id, troop.CombatItem2Amount);
            AddCombatEquipmentSummaryPart(parts, "Item3", troop.CombatItem3Id, troop.CombatItem3Amount);
            AddCombatEquipmentSummaryPart(parts, "Head", troop.CombatHeadId);
            AddCombatEquipmentSummaryPart(parts, "Body", troop.CombatBodyId);
            AddCombatEquipmentSummaryPart(parts, "Leg", troop.CombatLegId);
            AddCombatEquipmentSummaryPart(parts, "Gloves", troop.CombatGlovesId);
            AddCombatEquipmentSummaryPart(parts, "Cape", troop.CombatCapeId);
            AddCombatEquipmentSummaryPart(parts, "Horse", troop.CombatHorseId);
            AddCombatEquipmentSummaryPart(parts, "HorseHarness", troop.CombatHorseHarnessId);

            return parts.Count == 0
                ? " eq=[]"
                : " eq=[" + string.Join(", ", parts) + "]";
        }

        private static string FormatHeroIdentitySummary(TroopStackInfo troop)
        {
            if (troop == null)
                return string.Empty;

            bool hasHeroIdentity =
                !string.IsNullOrWhiteSpace(troop.HeroId) ||
                !string.IsNullOrWhiteSpace(troop.HeroRole) ||
                !string.IsNullOrWhiteSpace(troop.HeroOccupationId) ||
                !string.IsNullOrWhiteSpace(troop.HeroClanId);

            if (!hasHeroIdentity)
                return troop.IsHero ? " hero_role=hero" : string.Empty;

            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(troop.HeroId))
                parts.Add("hero_id=" + troop.HeroId);
            if (!string.IsNullOrWhiteSpace(troop.HeroRole))
                parts.Add("hero_role=" + troop.HeroRole);
            if (!string.IsNullOrWhiteSpace(troop.HeroOccupationId))
                parts.Add("occupation=" + troop.HeroOccupationId);
            if (!string.IsNullOrWhiteSpace(troop.HeroClanId))
                parts.Add("clan=" + troop.HeroClanId);
            if (!string.IsNullOrWhiteSpace(troop.HeroTemplateId))
                parts.Add("template=" + troop.HeroTemplateId);
            if (!string.IsNullOrWhiteSpace(troop.HeroBodyProperties))
                parts.Add("body=present");
            if (troop.HeroLevel > 0)
                parts.Add("level=" + troop.HeroLevel);
            if (troop.HeroAge > 0.01f)
                parts.Add("age=" + troop.HeroAge.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
            parts.Add("female=" + troop.HeroIsFemale);

            return parts.Count == 0
                ? string.Empty
                : " " + string.Join(" ", parts);
        }

        private static string FormatCombatProfileSummary(TroopStackInfo troop)
        {
            if (troop == null)
                return string.Empty;

            bool hasCombatProfile =
                troop.AttributeVigor > 0 ||
                troop.AttributeControl > 0 ||
                troop.AttributeEndurance > 0 ||
                troop.SkillOneHanded > 0 ||
                troop.SkillTwoHanded > 0 ||
                troop.SkillPolearm > 0 ||
                troop.SkillBow > 0 ||
                troop.SkillCrossbow > 0 ||
                troop.SkillThrowing > 0 ||
                troop.SkillRiding > 0 ||
                troop.SkillAthletics > 0 ||
                troop.SkillRoguery > 0 ||
                troop.BaseHitPoints > 0 ||
                (troop.PerkIds != null && troop.PerkIds.Count > 0);

            if (!hasCombatProfile)
                return string.Empty;

            var parts = new List<string>
            {
                "attr=" + troop.AttributeVigor + "/" + troop.AttributeControl + "/" + troop.AttributeEndurance,
                "skills=" + string.Join("/",
                    troop.SkillOneHanded,
                    troop.SkillTwoHanded,
                    troop.SkillPolearm,
                    troop.SkillBow,
                    troop.SkillCrossbow,
                    troop.SkillThrowing,
                    troop.SkillRiding,
                    troop.SkillAthletics,
                    troop.SkillRoguery),
                "hp=" + troop.BaseHitPoints
            };

            if (troop.PerkIds != null && troop.PerkIds.Count > 0)
            {
                IEnumerable<string> samplePerks = troop.PerkIds
                    .Where(id => !string.IsNullOrWhiteSpace(id))
                    .Take(3);
                string perkSample = string.Join(",", samplePerks);
                if (troop.PerkIds.Count > 3)
                    perkSample += ",...";

                parts.Add("perks=" + troop.PerkIds.Count + (string.IsNullOrWhiteSpace(perkSample) ? string.Empty : "[" + perkSample + "]"));
            }

            return " profile=[" + string.Join(" ", parts) + "]";
        }

        private static void AddCombatEquipmentSummaryPart(List<string> parts, string label, string itemId, int? itemAmount = null)
        {
            if (parts == null || string.IsNullOrWhiteSpace(itemId))
                return;

            parts.Add(label + "=" + itemId + (itemAmount.HasValue ? "x" + itemAmount.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty));
        }

        private static bool TryGetCharacterIsRanged(object instance)
        {
            if (instance is BasicCharacterObject basicCharacter)
                return basicCharacter.IsRanged;

            return TryGetBoolProperty(instance, "IsRanged");
        }

        private static string TryGetCampaignFormationClassName(object instance)
        {
            if (instance == null)
                return null;

            try
            {
                if (instance is BasicCharacterObject basicCharacter)
                    return basicCharacter.DefaultFormationClass.ToString();

                object value =
                    TryGetPropertyValue(instance, "DefaultFormationClass") ??
                    TryGetPropertyValue(instance, "FormationClass");
                return value?.ToString();
            }
            catch
            {
                return null;
            }
        }

        private static bool TryGetCharacterHasShield(object instance)
        {
            return TryCharacterHasWeaponClass(instance, WeaponClass.SmallShield) ||
                   TryCharacterHasWeaponClass(instance, WeaponClass.LargeShield);
        }

        private static bool TryGetCharacterHasThrown(object instance)
        {
            return TryCharacterHasWeaponClass(instance, WeaponClass.Javelin) ||
                   TryCharacterHasWeaponClass(instance, WeaponClass.ThrowingAxe) ||
                   TryCharacterHasWeaponClass(instance, WeaponClass.ThrowingKnife) ||
                   TryCharacterHasWeaponClass(instance, WeaponClass.Stone) ||
                   TryCharacterHasWeaponClass(instance, WeaponClass.SlingStone);
        }

        private static bool TryCharacterHasWeaponClass(object instance, WeaponClass weaponClass)
        {
            foreach (object equipment in EnumerateCharacterEquipments(instance))
            {
                if (equipment == null)
                    continue;

                try
                {
                    MethodInfo hasWeaponOfClass = equipment.GetType().GetMethod(
                        "HasWeaponOfClass",
                        BindingFlags.Public | BindingFlags.Instance,
                        null,
                        new[] { typeof(WeaponClass) },
                        null);

                    if (hasWeaponOfClass == null)
                        continue;

                    object result = hasWeaponOfClass.Invoke(equipment, new object[] { weaponClass });
                    if (result is bool hasWeapon && hasWeapon)
                        return true;
                }
                catch
                {
                }
            }

            return false;
        }

        private static IEnumerable<object> EnumerateCharacterEquipments(object instance)
        {
            if (instance == null)
                yield break;

            var yielded = new HashSet<object>();
            foreach (string propertyName in new[] { "Equipment", "BattleEquipment", "FirstBattleEquipment", "SecondBattleEquipment", "CivilianEquipment" })
            {
                object equipment = TryGetPropertyValue(instance, propertyName);
                if (equipment != null && yielded.Add(equipment))
                    yield return equipment;
            }

            object allEquipments = TryGetPropertyValue(instance, "AllEquipments");
            if (allEquipments is System.Collections.IEnumerable enumerable && !(allEquipments is string))
            {
                foreach (object equipment in enumerable)
                {
                    if (equipment != null && yielded.Add(equipment))
                        yield return equipment;
                }
            }
        }

        private static int TryGetIntProperty(object instance, string propertyName)
        {
            object value = TryGetPropertyValue(instance, propertyName);
            return value is int i ? i : 0;
        }

        private static float TryGetFloatProperty(object instance, string propertyName)
        {
            return TryGetFloatProperty(instance, new[] { propertyName });
        }

        private static float TryGetFloatProperty(object instance, params string[] propertyNames)
        {
            if (propertyNames == null || propertyNames.Length == 0)
                return 0f;

            foreach (string propertyName in propertyNames)
            {
                object value = TryGetPropertyValue(instance, propertyName);
                if (value != null)
                    return TryConvertToSingle(value);
            }

            return 0f;
        }

        private static float TryConvertToSingle(object value)
        {
            if (value is float f)
                return f;
            if (value is double d)
                return (float)d;
            if (value is decimal m)
                return (float)m;
            if (value is int i)
                return i;
            if (value is long l)
                return l;

            try
            {
                return value != null ? Convert.ToSingle(value, System.Globalization.CultureInfo.InvariantCulture) : 0f;
            }
            catch
            {
                return 0f;
            }
        }

    } // Завершуємо блок класу
} // Завершуємо блок простору імен
