using System;

namespace CoopSpectator.Infrastructure
{
    // War Sails perks that act on fighters in a naval battle, as NavalDLC 1.5.7 applies
    // them (NavalAgentStatCalculateModel, NavalAgentApplyDamageModel,
    // NavalStrikeMagnitudeModel, NavalBattleMoraleModel; amounts from NavalPerks).
    // Pure rules only. Personal amounts are the perk's primary bonus (role Personal);
    // captain amounts are not here: the host captures them per hero with the same
    // primary-or-secondary choice as PerkHelper.AddPerkBonusFromCaptain.
    internal static class CoopNavalPerkEffects
    {
        // Perk string ids (NavalPerks.Create).
        internal const string TheCorsairsEdge = "TheCorsairsEdge";
        internal const string AxeOfTheNorthwind = "AxeOfTheNorthwind";
        internal const string SunnyDisposition = "SunnyDisposition";
        internal const string WarriorsMight = "WarriorsMight";
        internal const string MightyBlows = "MightyBlows";
        internal const string TheSkysFury = "TheSkysFury";
        internal const string CrewOfSpears = "CrewOfSpears";
        internal const string AccuracyTraining = "Accuracytraining";
        internal const string ShieldBreaker = "Forceful";
        internal const string SeaborneFortress = "SeaborneFortress";
        internal const string BoardingMaster = "BoardingMaster";
        internal const string HomeTurfAdvantage = "HomeTurfAdvantage";
        internal const string BruteForce = "BruteForce";
        internal const string TerrorOfTheSeas = "TerrorOfTheSeas";
        internal const string RallyingCry = "RallyingCry";
        internal const string TheHelmsmansShield = "TheHelmsmansShield";
        internal const string ShatteringBlow = "ShatteringBlow";
        internal const string ShatteringVolley = "ShatteringVolley";
        internal const string WindRider = "WindRider";
        internal const string RollingThunder = "RollingThunder";
        internal const string PiratesProwess = "PiratesProwess";
        internal const string SpecialArrows = "SpecialArrows";
        internal const string WellStocked = "WellStocked";
        internal const string ShipwrightsInsight = "ShipwrightsInsight";
        internal const string OldSaltsTouch = "OldSaltsTouch";
        internal const string EnemyOfTheWood = "EnemyOfTheWood";
        internal const string ShockAndAwe = "ShockAndAwe";
        internal const string Windborne = "Windborne";
        internal const string ChainToOars = "ChainToOars";
        internal const string PopularCaptain = "PopularCaptain";
        internal const string StreamlinedOperations = "StreamlinedOperations";
        internal const string SmoothOperator = "SmoothOperator";
        internal const string Commodore = "Commodore";

        // Personal (primary) bonuses, all AddFactor.
        internal const float CorsairsEdgeDamage = 0.1f;
        internal const float AxeOfTheNorthwindDamage = 0.2f;
        internal const float SunnyDispositionDamage = 0.2f;
        internal const float WarriorsMightDamage = 0.2f;
        internal const float SkysFuryDamage = 0.15f;
        internal const float BoardingMasterDamage = 0.15f;
        internal const float HomeTurfDamage = 0.2f;
        internal const float BruteForceDamage = 0.5f;
        internal const float HelmsmansShieldDamage = -0.5f;
        internal const float ShatteringBlowPenetration = 0.5f;
        internal const float ShatteringVolleyPenetration = 0.5f;
        internal const float WindRiderMovementPenalty = -0.5f;
        internal const float RollingThunderAccuracyPenalty = -0.3f;
        internal const float PiratesProwessHandling = 0.25f;

        // Party leader bonuses at the start of a naval battle (AddPerkBonusForParty):
        // Rallying Cry primary (AddFactor), the other two secondary (Add).
        internal const float RallyingCryMoraleFactor = 0.2f;
        internal const float AxeOfTheNorthwindMarinerMorale = 20f;
        internal const float SunnyDispositionRegularMorale = 20f;

        // Well Stocked: the captain owns it whatever its role (stock checks
        // GetPerkValue); primary AddFactor on ammunition, secondary Add on throwing.
        internal const float WellStockedAmmoFactor = 0.3f;
        internal const int WellStockedThrowingExtra = 2;

        // Ships and ballistae (NavalMissionShipParametersModel,
        // NavalMissionSiegeEngineCalculationModel). NavalSkillEffects.WindBonus: sail
        // force per Shipmaster level of the captain, AddFactor. Popular Captain is the
        // party leader's secondary bonus, Shipwright's Insight the gunner's own primary.
        internal const float WindBonusPerShipmasterLevel = 0.0005f;
        internal const float PopularCaptainDeckFactor = 0.05f;
        internal const float ShipwrightsInsightBallistaDamage = 0.3f;
        internal const int MaxBallistaDamage = 2000;

        // Army leader (role ArmyCommander): Enemy of the Wood is an Add on the morale
        // change of the side whose ship sank. Kingdom policy Fraternal Fleet Doctrine
        // is an AddFactor on the initial morale.
        internal const float EnemyOfTheWoodSunkShipMorale = -10f;
        internal const float FraternalFleetDoctrineMoraleFactor = 0.2f;

        // Special Arrows protects troops up to this tier.
        internal const int SpecialArrowsMaxTier = 3;

        // Rules without a perk. A player at the helm (stock: Agent.Main) takes less
        // ranged damage; arrows and bolts of AI shooters deal less damage at sea.
        internal const float PlayerHelmRangedDamage = -0.6f;
        internal const float AiArrowAndBoltDamage = -0.15f;

        // WeaponClass numbers the stock rules compare (TaleWorlds.Core.WeaponClass).
        internal const int OneHandedSwordClass = 2;
        internal const int TwoHandedSwordClass = 3;
        internal const int OneHandedAxeClass = 4;
        internal const int TwoHandedAxeClass = 5;
        internal const int TwoHandedMaceClass = 8;
        internal const int TwoHandedPolearmClass = 10;
        internal const int ArrowClass = 12;
        internal const int BoltClass = 13;
        internal const int JavelinClass = 23;

        // The stock ExplainedNumber: Add goes to the base, AddFactor sums, and the
        // result is base + base * factors in single precision. Results that are
        // rounded afterwards must use this exact form.
        internal static float Explained(float baseNumber, float add, float factorSum)
        {
            float number = baseNumber + add;
            return number + number * factorSum;
        }

        internal static bool IsAxe(int weaponClass) => weaponClass == OneHandedAxeClass || weaponClass == TwoHandedAxeClass;

        internal static bool IsSword(int weaponClass) => weaponClass == OneHandedSwordClass || weaponClass == TwoHandedSwordClass;

        // Mighty Blows: the two-handed classes stock lists.
        internal static bool IsTwoHanded(int weaponClass) =>
            weaponClass == TwoHandedAxeClass || weaponClass == TwoHandedMaceClass ||
            weaponClass == TwoHandedPolearmClass || weaponClass == TwoHandedSwordClass;

        internal static bool IsArrowOrBolt(int weaponClass) => weaponClass == ArrowClass || weaponClass == BoltClass;

        // The share of one naval combat penalty left after the Mariner skill (share,
        // 1 - negation) and the perk factors on that penalty, as the stock
        // ExplainedNumber with LimitMin(0).
        internal static float PenaltyShare(float share, float perkFactor) => Math.Max(0f, share + perkFactor);

        // Stock CalculateAdjustedArmorForBlow: the penetration factors take a share of
        // the base armour off the armour left after the other rules.
        internal static float ArmorAfterPenetration(float baseArmor, float adjustedArmor, float penetrationFactor) =>
            adjustedArmor <= 0f || penetrationFactor == 0f
                ? adjustedArmor
                : Math.Max(0f, adjustedArmor - baseArmor * penetrationFactor);

        // Stock InitializeMissionEquipmentAfterDeploymentFinished, perk part, for one
        // consumable stack.
        internal static short AmmoAmount(int amount, bool throwing, bool rangedOrThrowing, bool wellStocked, float captainAmmoFactor)
        {
            int extra = throwing && wellStocked ? WellStockedThrowingExtra : 0;
            float factor = captainAmmoFactor + (rangedOrThrowing && wellStocked ? WellStockedAmmoFactor : 0f);
            // TaleWorlds MathF.Round rounds half to even, as Math.Round does.
            return (short)Math.Round(Explained(amount, extra, factor));
        }

        // Special Arrows: flat armour for low-tier troops, Add.
        internal static float Armor(float armor, float specialArrowsArmor) =>
            specialArrowsArmor == 0f ? armor : Math.Max(0f, armor + specialArrowsArmor);

        internal static float InitialMorale(float morale, float add, float factor) => (morale + add) * (1f + factor);

        // Stock CalculateWindBonus: one ExplainedNumber with the captain's Shipmaster
        // skill and his Windborne bonus.
        internal static float SailForceFactor(int captainShipmasterSkill, float captainFactor) =>
            1f + WindBonusPerShipmasterLevel * Math.Max(0, captainShipmasterSkill) + captainFactor;

        // Stock CalculateOarForceMultiplier: Chain to Oars of the captain, never below 0.
        internal static float OarForce(float baseForce, float captainFactor) => Math.Max(0f, baseForce * (1f + captainFactor));

        // Stock CalculateMainDeckCrewSize.
        internal static int MainDeckCrewSize(int mainDeckCapacity, int totalCapacity, bool popularCaptain) =>
            Math.Min((int)Math.Ceiling(Explained(mainDeckCapacity, 0f, popularCaptain ? PopularCaptainDeckFactor : 0f)), totalCapacity);

        // Stock CalculateReloadSpeed: Streamlined Operations of the captain and the
        // Viper figurehead of the ship the gunner stands on, both AddFactor.
        internal static float BallistaReloadSpeed(float baseSpeed, float captainFactor, float figureheadFactor) =>
            Explained(baseSpeed, 0f, captainFactor + figureheadFactor);

        // Stock CalculateShipSiegeWeaponAmmoCount: Smooth Operator of the captain.
        internal static int BallistaAmmo(int ammo, float captainAdd, float captainFactor) =>
            (int)Math.Ceiling(Explained(ammo, captainAdd, captainFactor));

        // Stock CalculateDamage: every ballista hit on a hull is capped, with or
        // without the perk.
        internal static int BallistaDamage(int damage, bool shipwrightsInsight) =>
            Math.Max(0, Math.Min(MaxBallistaDamage,
                (int)Math.Ceiling(Explained(damage, 0f, shipwrightsInsight ? ShipwrightsInsightBallistaDamage : 0f))));
    }
}
