using System;
using System.Collections.Generic;

namespace CoopSpectator.Infrastructure
{
    // How each land perk acts in a naval battle. Bannerlord 1.5.7 gives every perk a
    // PerkObject.EffectEnvironment for its primary and its secondary part, and
    // PerkHelper.TryGetPerkEffectBonus applies it: at sea a LandOnly part gives
    // nothing, a NavalReduced part gives half its bonus, an All part the whole bonus.
    // A naval raid counts as land (Agent.CurrentBattleEnvironment).
    // The table is generated from TaleWorlds.CampaignSystem DefaultPerks.Initialize
    // calls; War Sails perks are not in it and count as Full. Pure data and rules.
    internal enum CoopPerkSeaRule : byte { Full, Half, None }

    internal static class CoopPerkSeaRules
    {
        internal const int LandPerkCount = 374;

        private readonly struct Entry
        {
            internal Entry(CoopPerkSeaRule primary, CoopPerkSeaRule secondary, CoopPerkSeaRule personal)
            {
                Primary = primary;
                Secondary = secondary;
                Personal = personal;
            }

            internal CoopPerkSeaRule Primary { get; }
            internal CoopPerkSeaRule Secondary { get; }
            internal CoopPerkSeaRule Personal { get; }
        }

        private const CoopPerkSeaRule F = CoopPerkSeaRule.Full, H = CoopPerkSeaRule.Half, N = CoopPerkSeaRule.None;

        // The rule of the part a hero uses himself: the part whose role is Personal,
        // otherwise the primary part.
        internal static CoopPerkSeaRule Personal(string perkId) =>
            perkId != null && Table.TryGetValue(perkId, out var entry) ? entry.Personal : CoopPerkSeaRule.Full;

        internal static CoopPerkSeaRule Primary(string perkId) =>
            perkId != null && Table.TryGetValue(perkId, out var entry) ? entry.Primary : CoopPerkSeaRule.Full;

        internal static CoopPerkSeaRule Secondary(string perkId) =>
            perkId != null && Table.TryGetValue(perkId, out var entry) ? entry.Secondary : CoopPerkSeaRule.Full;

        // The rule of the part a formation captain gives to his troops. A land perk
        // without a captain part, and an id the table does not know, give nothing.
        internal static CoopPerkSeaRule Captain(string perkId) =>
            perkId == null || !Table.TryGetValue(perkId, out var entry) ? CoopPerkSeaRule.None :
            CaptainPrimary.Contains(perkId) ? entry.Primary :
            CaptainSecondary.Contains(perkId) ? entry.Secondary : CoopPerkSeaRule.None;

        // How many land perks carry this rule for the captain's part.
        internal static int CountCaptain(CoopPerkSeaRule rule)
        {
            int count = 0;
            foreach (string perkId in CaptainPrimary)
                if (Captain(perkId) == rule) count++;
            foreach (string perkId in CaptainSecondary)
                if (Captain(perkId) == rule) count++;
            return count;
        }

        internal const int CaptainPerkCount = 100;

        // The bonus of a captain's part (added share or added amount) at sea.
        internal static float CaptainBonusAtSea(string perkId, float bonus) => bonus * Scale(Captain(perkId));

        internal static bool IsKnown(string perkId) => perkId != null && Table.ContainsKey(perkId);

        // How many land perks carry this rule for the hero's own part.
        internal static int CountPersonal(CoopPerkSeaRule rule)
        {
            int count = 0;
            foreach (var entry in Table.Values)
                if (entry.Personal == rule) count++;
            return count;
        }

        internal static float Scale(CoopPerkSeaRule rule) =>
            rule == CoopPerkSeaRule.Full ? 1f : rule == CoopPerkSeaRule.Half ? 0.5f : 0f;

        // An added bonus (chance, flat amount, AddFactor share) at sea.
        internal static float AmountAtSea(string perkId, float amount) => amount * Scale(Personal(perkId));

        // A multiplier written as 1 + bonus (1.05, 0.9) at sea: the bonus part scales.
        internal static float FactorAtSea(string perkId, float factor) => 1f + (factor - 1f) * Scale(Personal(perkId));

        // Land perks whose primary part has the role Captain.
        private static readonly HashSet<string> CaptainPrimary = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "PolearmStandardBearer", "TacticsGensdarmes",
        };

        // Land perks whose secondary part has the role Captain.
        private static readonly HashSet<string> CaptainSecondary = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "OneHandedWrappedHandles", "OneHandedBasher", "OneHandedCavalry", "OneHandedShieldBearer",
            "OneHandedShieldWall", "OneHandedArrowCatcher", "OneHandedSteelCoreShields", "OneHandedFleetOfFoot",
            "OneHandedDeadlyPurpose", "TwoHandedStrongGrip", "TwoHandedWoodChopper", "TwoHandedOnTheEdge",
            "TwoHandedHeadBasher", "TwoHandedBeastSlayer", "TwoHandedShieldBreaker", "TwoHandedRecklessCharge",
            "TwoHandedBladeMaster", "TwoHandedVandal", "PolearmPikeman", "PolearmCavalry", "PolearmBraced",
            "PolearmSwiftSwing", "PolearmCleanThrust", "PolearmFootwork", "PolearmSteadKiller", "PolearmLancer",
            "PolearmPhalanx", "PolearmSureFooted", "PolearmUnstoppableForce", "PolearmCounterweight",
            "PolearmSharpenTheTip", "BowBowControl", "BowDeadAim", "BowBodkin", "BowNockingPoint", "BowRapidFire",
            "BowQuickAdjustments", "BowStrongBows", "BowSkirmishPhaseMaster", "BowHorseMaster", "CrossbowUnhorser",
            "CrossbowWindWinder", "CrossbowDonkeysSwiftness", "CrossbowSheriff", "CrossbowPuncture",
            "CrossbowLooseAndMove", "CrossbowDeftHands", "CrossbowCounterFire", "CrossbowHammerBolts",
            "CrossbowTerror", "ThrowingQuickDraw", "ThrowingShieldBreaker", "ThrowingHunter",
            "ThrowingFlexibleFighter", "ThrowingMountedSkirmisher", "ThrowingRunningThrow", "ThrowingKnockOff",
            "ThrowingSkirmisher", "ThrowingSplinters", "ThrowingPerfectTechnique", "ThrowingWeakSpot",
            "ThrowingImpale", "RidingFullSpeed", "RidingNimbleStead", "RidingNomadicTraditions", "RidingSagittarius",
            "RidingMountedWarrior", "RidingHorseArcher", "RidingThunderousCharge", "RidingAnnoyingBuzz",
            "RidingDauntlessSteed", "RidingToughSteed", "AthleticsMorningExercise", "AthleticsFury",
            "AthleticsFormFittingArmor", "AthleticsSprint", "AthleticsPowerful", "AthleticsSurgingBlow",
            "AthleticsBraced", "AthleticsStrongArms", "AthleticsIgnorePain", "TacticsTightFormations",
            "TacticsLooseFormations", "TacticsExtendedSkirmish", "TacticsDecisiveBattle", "TacticsSmallUnitTactics",
            "TacticsLawkeeper", "TacticsCoaching", "TacticsEliteReserves", "RogueryPartnersInCrime", "RogueryCarver",
            "RogueryDashAndSlash", "LeadershipHeroicLeader", "LeadershipInspiringLeader", "EngineeringWallBreaker",
            "EngineeringDreadfulSieger", "EngineeringMetallurgy", "EngineeringImprovedTools",
        };

        // perk id -> primary part, secondary part, the hero's own part.
        private static readonly Dictionary<string, Entry> Table = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase)
        {
            ["OneHandedWrappedHandles"] = new Entry(H, N, H),
            ["OneHandedBasher"] = new Entry(H, N, H),
            ["OneHandedToBeBlunt"] = new Entry(H, F, H),
            ["OneHandedSwiftStrike"] = new Entry(H, F, H),
            ["OneHandedCavalry"] = new Entry(N, N, N),
            ["OneHandedShieldBearer"] = new Entry(H, N, H),
            ["OneHandedTrainer"] = new Entry(F, H, F),
            ["OneHandedDuelist"] = new Entry(H, F, H),
            ["OneHandedShieldWall"] = new Entry(H, N, H),
            ["OneHandedArrowCatcher"] = new Entry(H, N, H),
            ["OneHandedMilitaryTradition"] = new Entry(N, F, N),
            ["OneHandedCorpsACorps"] = new Entry(H, F, H),
            ["OneHandedStandUnited"] = new Entry(H, F, H),
            ["OneHandedLeadByExample"] = new Entry(H, H, H),
            ["OneHandedSteelCoreShields"] = new Entry(H, N, H),
            ["OneHandedFleetOfFoot"] = new Entry(H, N, H),
            ["OneHandedDeadlyPurpose"] = new Entry(H, N, H),
            ["OneHandedUnwaveringDefense"] = new Entry(F, N, F),
            ["OneHandedPrestige"] = new Entry(H, F, H),
            ["OneHandedChinkInTheArmor"] = new Entry(H, F, H),
            ["OneHandedWayOfTheSword"] = new Entry(H, H, H),
            ["TwoHandedStrongGrip"] = new Entry(H, N, H),
            ["TwoHandedWoodChopper"] = new Entry(H, N, H),
            ["TwoHandedOnTheEdge"] = new Entry(H, N, H),
            ["TwoHandedHeadBasher"] = new Entry(H, N, H),
            ["TwoHandedShowOfStrength"] = new Entry(H, F, H),
            ["TwoHandedBaptisedInBlood"] = new Entry(F, H, F),
            ["TwoHandedBeastSlayer"] = new Entry(N, N, N),
            ["TwoHandedShieldBreaker"] = new Entry(H, H, H),
            ["TwoHandedBerserker"] = new Entry(H, F, H),
            ["TwoHandedConfidence"] = new Entry(H, F, H),
            ["TwoHandedProjectileDeflection"] = new Entry(F, F, F),
            ["TwoHandedTerror"] = new Entry(H, F, H),
            ["TwoHandedHope"] = new Entry(H, F, H),
            ["TwoHandedRecklessCharge"] = new Entry(H, N, H),
            ["TwoHandedThickHides"] = new Entry(F, N, F),
            ["TwoHandedBladeMaster"] = new Entry(H, N, H),
            ["TwoHandedVandal"] = new Entry(H, H, H),
            ["TwoHandedWayOfTheGreatAxe"] = new Entry(H, H, H),
            ["PolearmPikeman"] = new Entry(H, N, H),
            ["PolearmCavalry"] = new Entry(F, N, F),
            ["PolearmBraced"] = new Entry(F, N, F),
            ["PolearmKeepAtBay"] = new Entry(H, F, H),
            ["PolearmSwiftSwing"] = new Entry(H, N, H),
            ["PolearmCleanThrust"] = new Entry(H, N, H),
            ["PolearmFootwork"] = new Entry(H, N, H),
            ["PolearmHardKnock"] = new Entry(H, N, H),
            ["PolearmSteadKiller"] = new Entry(F, N, F),
            ["PolearmLancer"] = new Entry(F, N, F),
            ["PolearmSkewer"] = new Entry(N, F, N),
            ["PolearmGuards"] = new Entry(H, F, H),
            ["PolearmStandardBearer"] = new Entry(H, F, H),
            ["PolearmPhalanx"] = new Entry(N, N, N),
            ["PolearmHardyFrontline"] = new Entry(N, F, N),
            ["PolearmDrills"] = new Entry(F, F, F),
            ["PolearmSureFooted"] = new Entry(N, N, N),
            ["PolearmUnstoppableForce"] = new Entry(N, N, N),
            ["PolearmCounterweight"] = new Entry(H, N, H),
            ["PolearmSharpenTheTip"] = new Entry(H, N, H),
            ["PolearmWayOfTheSpear"] = new Entry(H, H, H),
            ["BowBowControl"] = new Entry(H, N, H),
            ["BowDeadAim"] = new Entry(H, N, H),
            ["BowBodkin"] = new Entry(H, N, H),
            ["BowNockingPoint"] = new Entry(H, N, H),
            ["BowRapidFire"] = new Entry(H, N, H),
            ["BowQuickAdjustments"] = new Entry(H, N, H),
            ["BowMerryMen"] = new Entry(F, F, F),
            ["BowMountedArchery"] = new Entry(N, F, N),
            ["BowTrainer"] = new Entry(F, N, F),
            ["BowStrongBows"] = new Entry(H, N, H),
            ["BowDiscipline"] = new Entry(H, F, H),
            ["BowHunterClan"] = new Entry(N, F, N),
            ["BowSkirmishPhaseMaster"] = new Entry(H, N, H),
            ["BowEagleEye"] = new Entry(H, N, H),
            ["BowBullsEye"] = new Entry(H, F, H),
            ["BowRenownedArcher"] = new Entry(H, F, H),
            ["BowHorseMaster"] = new Entry(N, N, N),
            ["BowDeepQuivers"] = new Entry(H, N, H),
            ["BowQuickDraw"] = new Entry(H, F, H),
            ["BowRangersSwiftness"] = new Entry(H, F, H),
            ["BowDeadshot"] = new Entry(H, H, H),
            ["CrossbowPiercer"] = new Entry(H, F, H),
            ["CrossbowMarksmen"] = new Entry(H, H, H),
            ["CrossbowUnhorser"] = new Entry(N, N, N),
            ["CrossbowWindWinder"] = new Entry(H, N, H),
            ["CrossbowDonkeysSwiftness"] = new Entry(H, N, H),
            ["CrossbowSheriff"] = new Entry(H, N, H),
            ["CrossbowPeasantLeader"] = new Entry(H, F, H),
            ["CrossbowRenownMarksmen"] = new Entry(N, F, N),
            ["CrossbowFletcher"] = new Entry(N, N, N),
            ["CrossbowPuncture"] = new Entry(H, N, H),
            ["CrossbowLooseAndMove"] = new Entry(H, N, H),
            ["CrossbowDeftHands"] = new Entry(H, N, H),
            ["CrossbowCounterFire"] = new Entry(H, N, H),
            ["CrossbowMountedCrossbowman"] = new Entry(N, H, N),
            ["CrossbowSteady"] = new Entry(N, F, N),
            ["CrossbowLongShots"] = new Entry(H, F, H),
            ["CrossbowHammerBolts"] = new Entry(N, N, N),
            ["CrossbowPavise"] = new Entry(H, F, H),
            ["CrossbowTerror"] = new Entry(N, N, N),
            ["CrossbowBoltenGuard"] = new Entry(H, N, H),
            ["CrossbowMightyPull"] = new Entry(H, H, H),
            ["ThrowingQuickDraw"] = new Entry(H, N, H),
            ["ThrowingShieldBreaker"] = new Entry(H, N, H),
            ["ThrowingHunter"] = new Entry(N, N, N),
            ["ThrowingFlexibleFighter"] = new Entry(H, N, H),
            ["ThrowingMountedSkirmisher"] = new Entry(N, N, N),
            ["ThrowingWellPrepared"] = new Entry(H, N, H),
            ["ThrowingRunningThrow"] = new Entry(H, N, H),
            ["ThrowingKnockOff"] = new Entry(N, N, N),
            ["ThrowingSkirmisher"] = new Entry(H, N, H),
            ["ThrowingSaddlebags"] = new Entry(N, N, N),
            ["ThrowingFocus"] = new Entry(H, F, H),
            ["ThrowingLastHit"] = new Entry(H, H, H),
            ["ThrowingHeadHunter"] = new Entry(H, F, H),
            ["ThrowingSlingingCompetitions"] = new Entry(F, F, F),
            ["ThrowingResourceful"] = new Entry(H, H, H),
            ["ThrowingSplinters"] = new Entry(H, N, H),
            ["ThrowingPerfectTechnique"] = new Entry(H, N, H),
            ["ThrowingLongReach"] = new Entry(F, F, F),
            ["ThrowingWeakSpot"] = new Entry(H, N, H),
            ["ThrowingImpale"] = new Entry(F, N, F),
            ["ThrowingUnstoppableForce"] = new Entry(H, H, H),
            ["RidingFullSpeed"] = new Entry(N, N, N),
            ["RidingNimbleStead"] = new Entry(N, N, N),
            ["RidingWellStraped"] = new Entry(N, F, N),
            ["RidingVeterinary"] = new Entry(N, N, N),
            ["RidingNomadicTraditions"] = new Entry(N, N, N),
            ["RidingDeeperSacks"] = new Entry(N, F, N),
            ["RidingSagittarius"] = new Entry(N, N, N),
            ["RidingSweepingWind"] = new Entry(N, N, N),
            ["RidingReliefForce"] = new Entry(H, F, H),
            ["RidingMountedWarrior"] = new Entry(N, N, N),
            ["RidingHorseArcher"] = new Entry(N, N, N),
            ["RidingShepherd"] = new Entry(N, F, N),
            ["RidingBreeder"] = new Entry(N, F, N),
            ["RidingThunderousCharge"] = new Entry(N, N, N),
            ["RidingAnnoyingBuzz"] = new Entry(N, N, N),
            ["RidingMountedPatrols"] = new Entry(N, F, N),
            ["RidingCavalryTactics"] = new Entry(F, F, F),
            ["RidingDauntlessSteed"] = new Entry(N, N, N),
            ["RidingToughSteed"] = new Entry(N, N, N),
            ["RidingTheWayOfTheSaddle"] = new Entry(N, N, N),
            ["AthleticsMorningExercise"] = new Entry(H, N, H),
            ["AthleticsWellBuilt"] = new Entry(F, N, F),
            ["AthleticsFury"] = new Entry(H, N, H),
            ["AthleticsFormFittingArmor"] = new Entry(H, N, H),
            ["AthleticsImposingStature"] = new Entry(F, F, F),
            ["AthleticsStamina"] = new Entry(F, N, F),
            ["AthleticsSprint"] = new Entry(H, N, H),
            ["AthleticsPowerful"] = new Entry(H, N, H),
            ["AthleticsSurgingBlow"] = new Entry(H, N, H),
            ["AthleticsBraced"] = new Entry(N, N, N),
            ["AthleticsWalkItOff"] = new Entry(N, N, N),
            ["AthleticsAGoodDaysRest"] = new Entry(F, N, F),
            ["AthleticsDurable"] = new Entry(F, F, F),
            ["AthleticsEnergetic"] = new Entry(N, F, N),
            ["AthleticsSteady"] = new Entry(F, F, F),
            ["AthleticsStrong"] = new Entry(F, N, F),
            ["AthleticsStrongLegs"] = new Entry(H, F, H),
            ["AthleticsStrongArms"] = new Entry(H, N, H),
            ["AthleticsSpartan"] = new Entry(H, H, H),
            ["AthleticsIgnorePain"] = new Entry(H, N, H),
            ["AthleticsMightyBlow"] = new Entry(H, F, H),
            ["IronYield"] = new Entry(F, F, F),
            ["CharcoalYield"] = new Entry(F, F, F),
            ["SteelMaker"] = new Entry(F, F, F),
            ["CuriousSmelter"] = new Entry(F, F, F),
            ["SteelMaker2"] = new Entry(F, F, F),
            ["CuriousSmith"] = new Entry(F, F, F),
            ["ExperiencedSmith"] = new Entry(F, F, F),
            ["SteelMaker3"] = new Entry(F, F, F),
            ["PracticalRefiner"] = new Entry(F, F, F),
            ["PracticalSmelter"] = new Entry(F, F, F),
            ["VigorousSmith"] = new Entry(F, F, F),
            ["StrongSmith"] = new Entry(F, F, F),
            ["PracticalSmith"] = new Entry(F, F, F),
            ["ArtisanSmith"] = new Entry(F, F, F),
            ["MasterSmith"] = new Entry(F, F, F),
            ["WeaponMasterSmith"] = new Entry(F, F, F),
            ["EnduringSmith"] = new Entry(F, F, F),
            ["CraftingSharpenedEdge"] = new Entry(H, F, H),
            ["CraftingSharpenedTip"] = new Entry(H, F, H),
            ["LegendarySmith"] = new Entry(F, F, F),
            ["ScoutingDayTraveler"] = new Entry(N, N, N),
            ["ScoutingNightRunner"] = new Entry(N, N, N),
            ["ScoutingPathfinder"] = new Entry(N, N, N),
            ["ScoutingWaterDiviner"] = new Entry(N, N, N),
            ["ScoutingForestKin"] = new Entry(N, F, N),
            ["ScoutingDesertBorn"] = new Entry(N, F, N),
            ["ScoutingForcedMarch"] = new Entry(N, F, N),
            ["ScoutingUnburdened"] = new Entry(N, N, N),
            ["ScoutingTracker"] = new Entry(N, N, N),
            ["ScoutingRanger"] = new Entry(N, N, N),
            ["ScoutingMountedScouts"] = new Entry(N, F, N),
            ["ScoutingPatrols"] = new Entry(H, N, H),
            ["ScoutingForagers"] = new Entry(N, H, N),
            ["ScoutingBeastWhisperer"] = new Entry(N, N, N),
            ["ScoutingVillageNetwork"] = new Entry(F, F, F),
            ["ScoutingRumourNetwork"] = new Entry(F, F, F),
            ["ScoutingVantagePoint"] = new Entry(N, F, N),
            ["ScoutingKeenSight"] = new Entry(N, N, N),
            ["ScoutingVanguard"] = new Entry(N, N, N),
            ["ScoutingRearguard"] = new Entry(H, N, H),
            ["ScoutingUncannyInsight"] = new Entry(N, F, N),
            ["TacticsTightFormations"] = new Entry(N, N, N),
            ["TacticsLooseFormations"] = new Entry(N, N, N),
            ["TacticsExtendedSkirmish"] = new Entry(N, N, N),
            ["TacticsDecisiveBattle"] = new Entry(N, N, N),
            ["TacticsSmallUnitTactics"] = new Entry(F, N, F),
            ["TacticsHordeLeader"] = new Entry(F, H, F),
            ["TacticsLawkeeper"] = new Entry(N, N, N),
            ["TacticsCoaching"] = new Entry(N, N, N),
            ["TacticsSwiftRegroup"] = new Entry(N, N, N),
            ["TacticsImproviser"] = new Entry(N, H, N),
            ["TacticsOnTheMarch"] = new Entry(N, F, N),
            ["TacticsCallToArms"] = new Entry(N, F, N),
            ["TacticsPickThemOfTheWalls"] = new Entry(N, F, N),
            ["TacticsMakeThemPay"] = new Entry(N, F, N),
            ["TacticsEliteReserves"] = new Entry(N, N, N),
            ["TacticsEncirclement"] = new Entry(N, F, N),
            ["TacticsPreBattleManeuvers"] = new Entry(F, N, F),
            ["TacticsBesieged"] = new Entry(N, N, N),
            ["TacticsCounteroffensive"] = new Entry(N, N, N),
            ["TacticsGensdarmes"] = new Entry(N, F, N),
            ["TacticsTacticalMastery"] = new Entry(H, F, H),
            ["RogueryNoRestForTheWicked"] = new Entry(N, F, N),
            ["RoguerySweetTalker"] = new Entry(N, F, N),
            ["RogueryTwoFaced"] = new Entry(F, F, F),
            ["RogueryDeepPockets"] = new Entry(F, F, F),
            ["RogueryInBestLight"] = new Entry(F, F, F),
            ["RogueryKnowHow"] = new Entry(F, F, F),
            ["RogueryPromises"] = new Entry(F, N, F),
            ["RogueryManhunter"] = new Entry(F, F, F),
            ["RogueryScarface"] = new Entry(N, F, N),
            ["RogueryWhiteLies"] = new Entry(F, F, F),
            ["RoguerySmugglerConnections"] = new Entry(F, F, F),
            ["RogueryPartnersInCrime"] = new Entry(F, N, F),
            ["RogueryOneOfTheFamily"] = new Entry(N, F, N),
            ["RoguerySaltTheEarth"] = new Entry(F, F, F),
            ["RogueryCarver"] = new Entry(H, N, H),
            ["RogueryRansomBroker"] = new Entry(F, H, F),
            ["RogueryArmsDealer"] = new Entry(F, F, F),
            ["RogueryDirtyFighting"] = new Entry(H, F, H),
            ["RogueryDashAndSlash"] = new Entry(H, N, H),
            ["RogueryFleetFooted"] = new Entry(H, N, H),
            ["RogueryRogueExtraordinaire"] = new Entry(F, F, F),
            ["CharmVirile"] = new Entry(F, F, F),
            ["CharmSelfPromoter"] = new Entry(F, F, F),
            ["CharmOratory"] = new Entry(F, F, F),
            ["CharmWarlord"] = new Entry(H, F, H),
            ["CharmForgivableGrievances"] = new Entry(F, F, F),
            ["CharmMeaningfulFavors"] = new Entry(F, F, F),
            ["CharmInBloom"] = new Entry(F, F, F),
            ["CharmYoungAndRespectful"] = new Entry(F, F, F),
            ["CharmFirebrand"] = new Entry(F, F, F),
            ["CharmFlexibleEthics"] = new Entry(F, F, F),
            ["CharmEffortForThePeople"] = new Entry(F, F, F),
            ["CharmSlickNegotiator"] = new Entry(F, F, F),
            ["CharmGoodNatured"] = new Entry(F, F, F),
            ["CharmTribute"] = new Entry(F, F, F),
            ["CharmMoralLeader"] = new Entry(F, F, F),
            ["CharmNaturalLeader"] = new Entry(F, F, F),
            ["CharmPublicSpeaker"] = new Entry(F, F, F),
            ["CharmParade"] = new Entry(F, F, F),
            ["CharmCamaraderie"] = new Entry(F, F, F),
            ["CharmImmortalCharm"] = new Entry(F, F, F),
            ["LeadershipCombatTips"] = new Entry(N, F, N),
            ["LeadershipRaiseTheMeek"] = new Entry(N, F, N),
            ["LeadershipFerventAttacker"] = new Entry(H, N, H),
            ["LeadershipStoutDefender"] = new Entry(H, N, H),
            ["LeadershipAuthority"] = new Entry(F, F, F),
            ["LeadershipHeroicLeader"] = new Entry(F, H, F),
            ["LeadershipLoyaltyAndHonor"] = new Entry(N, N, N),
            ["LeadershipFamousCommander"] = new Entry(H, F, H),
            ["LeadershipPresence"] = new Entry(F, F, F),
            ["LeadershipLeaderOfMasses"] = new Entry(F, H, F),
            ["LeadershipVeteransRespect"] = new Entry(F, F, F),
            ["LeadershipCitizenMilitia"] = new Entry(F, H, F),
            ["LeadershipInspiringLeader"] = new Entry(F, N, F),
            ["LeadershipUpliftingSpirit"] = new Entry(N, F, N),
            ["LeadershipTrustedCommander"] = new Entry(H, N, H),
            ["LeadershipLeadByExample"] = new Entry(H, N, H),
            ["LeadershipMakeADifference"] = new Entry(H, H, H),
            ["LeadershipGreatLeader"] = new Entry(H, H, H),
            ["LeadershipWePledgeOurSwords"] = new Entry(F, H, F),
            ["LeadershipTalentMagnet"] = new Entry(F, F, F),
            ["LeadershipUltimateLeader"] = new Entry(F, F, F),
            ["TradeAppraiser"] = new Entry(F, F, F),
            ["TradeWholeSeller"] = new Entry(F, F, F),
            ["TradeCaravanMaster"] = new Entry(F, F, F),
            ["TradeMarketDealer"] = new Entry(F, F, F),
            ["TradeDistributedGoods"] = new Entry(F, F, F),
            ["TradeLocalConnection"] = new Entry(F, F, F),
            ["TradeTravelingRumors"] = new Entry(F, F, F),
            ["TradeTollgates"] = new Entry(F, F, F),
            ["TradeArtisanCommunity"] = new Entry(F, F, F),
            ["TradeGreatInvestor"] = new Entry(F, F, F),
            ["TradeMercenaryConnections"] = new Entry(F, F, F),
            ["TradeContentTrades"] = new Entry(F, F, F),
            ["TradeInsurancePlans"] = new Entry(F, F, F),
            ["TradeRapidDevelopment"] = new Entry(F, F, F),
            ["TradeGranaryAccountant"] = new Entry(F, F, F),
            ["TradeTradeyardForeman"] = new Entry(F, F, F),
            ["TradeSwordForBarter"] = new Entry(F, F, F),
            ["TradeSelfMadeMan"] = new Entry(F, F, F),
            ["TradeSilverTongue"] = new Entry(F, F, F),
            ["TradeSpringOfGold"] = new Entry(F, F, F),
            ["TradeManOfMeans"] = new Entry(F, F, F),
            ["TradeTrickleDown"] = new Entry(F, F, F),
            ["TradeEverythingHasAPrice"] = new Entry(F, F, F),
            ["StewardWarriorsDiet"] = new Entry(N, N, N),
            ["StewardFrugal"] = new Entry(N, F, N),
            ["StewardSevenVeterans"] = new Entry(N, F, N),
            ["StewardDrillSergant"] = new Entry(N, F, N),
            ["StewardSweatshops"] = new Entry(F, F, F),
            ["StewardStiffUpperLip"] = new Entry(H, F, H),
            ["StewardPaidInPromise"] = new Entry(F, F, F),
            ["StewardEfficientCampaigner"] = new Entry(N, H, N),
            ["StewardForeseeableFuture"] = new Entry(F, F, F),
            ["StewardLogistician"] = new Entry(N, F, N),
            ["StewardRelocation"] = new Entry(F, F, F),
            ["StewardAidCorps"] = new Entry(F, F, F),
            ["StewardGourmet"] = new Entry(H, F, H),
            ["StewardSoundReserves"] = new Entry(F, F, F),
            ["StewardForcedLabor"] = new Entry(N, F, N),
            ["StewardContractors"] = new Entry(F, F, F),
            ["StewardArenicosMules"] = new Entry(N, F, N),
            ["StewardArenicosHorses"] = new Entry(N, F, N),
            ["StewardMasterOfPlanning"] = new Entry(F, F, F),
            ["StewardMasterOfWarcraft"] = new Entry(F, F, F),
            ["StewardPriceOfLoyalty"] = new Entry(F, F, F),
            ["MedicineSelfMedication"] = new Entry(H, H, H),
            ["MedicinePreventiveMedicine"] = new Entry(F, F, F),
            ["MedicineTriageTent"] = new Entry(H, F, H),
            ["MedicineWalkItOff"] = new Entry(H, F, F),
            ["MedicineSledges"] = new Entry(N, F, N),
            ["MedicineDoctorsOath"] = new Entry(F, F, F),
            ["MedicineBestMedicine"] = new Entry(H, F, F),
            ["MedicineGoodLodging"] = new Entry(N, F, F),
            ["MedicineSiegeMedic"] = new Entry(N, N, N),
            ["MedicineVeterinarian"] = new Entry(N, N, N),
            ["MedicinePristineStreets"] = new Entry(F, N, F),
            ["MedicineBushDoctor"] = new Entry(F, N, F),
            ["MedicinePerfectHealth"] = new Entry(H, F, H),
            ["MedicineHealthAdvise"] = new Entry(F, N, F),
            ["MedicinePhysicianOfPeople"] = new Entry(F, H, F),
            ["MedicineCleanInfrastructure"] = new Entry(F, F, F),
            ["MedicineCheatDeath"] = new Entry(F, F, F),
            ["MedicineFortitudeTonic"] = new Entry(F, F, F),
            ["MedicineHelpingHands"] = new Entry(H, F, H),
            ["MedicineBattleHardened"] = new Entry(H, F, H),
            ["MedicineMinisterOfHealth"] = new Entry(F, F, F),
            ["EngineeringScaffolds"] = new Entry(F, H, H),
            ["EngineeringTorsionEngines"] = new Entry(N, H, H),
            ["EngineeringSiegeWorks"] = new Entry(F, F, F),
            ["EngineeringDungeonArchitect"] = new Entry(N, F, N),
            ["EngineeringCarpenters"] = new Entry(N, F, N),
            ["EngineeringMilitaryPlanner"] = new Entry(N, F, N),
            ["EngineeringWallBreaker"] = new Entry(N, N, N),
            ["EngineeringDreadfulSieger"] = new Entry(F, N, F),
            ["EngineeringSalvager"] = new Entry(N, F, N),
            ["EngineeringForeman"] = new Entry(N, F, N),
            ["EngineeringStonecutters"] = new Entry(F, N, F),
            ["EngineeringSiegeEngineer"] = new Entry(F, N, F),
            ["EngineeringCampBuilding"] = new Entry(N, N, N),
            ["EngineeringBattlements"] = new Entry(N, F, N),
            ["EngineeringEngineeringGuilds"] = new Entry(F, F, F),
            ["EngineeringApprenticeship"] = new Entry(N, F, N),
            ["EngineeringMetallurgy"] = new Entry(F, N, F),
            ["EngineeringImprovedTools"] = new Entry(N, N, N),
            ["EngineeringClockwork"] = new Entry(N, F, N),
            ["EngineeringArchitecturalCommissions"] = new Entry(N, F, N),
            ["EngineeringMasterwork"] = new Entry(N, F, N),
        };
    }
}
