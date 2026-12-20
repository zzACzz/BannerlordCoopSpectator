using System;

namespace CoopSpectator.Infrastructure
{
    // Crew effects of a ship and its figurehead, as War Sails applies them in a
    // campaign battle (NavalDLC 1.5.7 NavalAgentStatCalculateModel,
    // NavalBattleMoraleModel; amounts from TaleWorlds.CampaignSystem.Naval.DefaultFigureheads).
    // Pure rules only: the mission code decides who is on which ship.
    internal static class CoopNavalCrewEffects
    {
        internal const string Hawk = "hawk";
        internal const string Lion = "lion";
        internal const string Dragon = "dragon";
        internal const string Ram = "ram";
        internal const string SaberToothTiger = "saber_tooth_tiger";
        internal const string Siren = "siren";
        internal const string Boar = "boar";
        internal const string Oxen = "oxen";
        internal const string Raven = "raven";
        internal const string Viper = "viper";

        internal const float HawkInaccuracyReduction = 0.15f;
        internal const float LionMorale = 10f;
        // Stock DefaultFigureheads: "Boarded enemy crew morale -5" (EffectAmount -5, Add).
        internal const float DragonMorale = -5f;
        internal const float RamMoraleFactor = 0.2f;
        internal const float SaberToothArmorPenetration = 0.1f;
        internal const float SirenDamage = 0.1f;
        internal const float BoarArmorFactor = 0.1f;
        internal const float OxenHitPoints = 10f;
        internal const float RavenThrowingDamage = 0.1f;
        internal const float ViperBallistaReload = 0.25f;

        // Stock GetBreatheHoldMaxDuration: the Mariner skill effect is an AddFactor on
        // an ExplainedNumber that starts at 0, so it never adds anything; heavy chest
        // armour (more than 10) takes 10 seconds.
        internal const float HeavyChestArmor = 10f;
        internal const float HeavyChestBreathPenalty = 10f;

        internal static bool Is(string figureheadId, string expected) =>
            string.Equals(figureheadId ?? string.Empty, expected, StringComparison.Ordinal);

        // Kept per fighter from the end of deployment, as stock keeps Hawk and Boar.
        internal static bool HasLastingStatEffect(string figureheadId) => Is(figureheadId, Hawk) || Is(figureheadId, Boar);

        internal static float WeaponInaccuracy(string figureheadId, float inaccuracy) =>
            Is(figureheadId, Hawk) ? inaccuracy * (1f - HawkInaccuracyReduction) : inaccuracy;

        internal static float Armor(string figureheadId, float armor) =>
            Is(figureheadId, Boar) ? armor * (1f + BoarArmorFactor) : armor;

        internal static float ThrowingDamageBonus(string figureheadId) => Is(figureheadId, Raven) ? RavenThrowingDamage : 0f;

        internal static float ArcherArmorPenetration(string figureheadId) =>
            Is(figureheadId, SaberToothTiger) ? SaberToothArmorPenetration : 0f;

        internal static float HitPointBonus(string figureheadId) => Is(figureheadId, Oxen) ? OxenHitPoints : 0f;

        // Siren: the fighter stands on a ship of the other side.
        internal static float DamageBonusOnShip(string steppedShipFigureheadId, bool onEnemyShip) =>
            onEnemyShip && Is(steppedShipFigureheadId, Siren) ? SirenDamage : 0f;

        internal static float InitialMorale(string figureheadId, float morale) =>
            Is(figureheadId, Lion) ? morale + LionMorale : morale;

        internal static float RammingMorale(string rammingFigureheadId, float morale) =>
            morale * (1f + RammingMoraleFactor(rammingFigureheadId));

        internal static float RammingMoraleFactor(string rammingFigureheadId) => Is(rammingFigureheadId, Ram) ? RamMoraleFactor : 0f;

        // Viper: the gunner stands on this ship.
        internal static float BallistaReloadFactor(string steppedShipFigureheadId) =>
            Is(steppedShipFigureheadId, Viper) ? ViperBallistaReload : 0f;

        internal static float ShipsConnectedMorale(string ownerFigureheadId, float morale) =>
            Is(ownerFigureheadId, Dragon) ? morale + DragonMorale : morale;

        internal static short ShieldHitPoints(int modifiedMaxHitPoints, float crewShieldHitPointsFactor) =>
            (short)(modifiedMaxHitPoints * (1f + crewShieldHitPointsFactor));

        internal static short StackAmount(int modifiedMaxAmount, int additionalStacks) =>
            (short)(modifiedMaxAmount * (1 + additionalStacks));

        internal static bool HasShieldBonus(float crewShieldHitPointsFactor) => Math.Abs(crewShieldHitPointsFactor) > 1E-05f;

        internal static float BreathHoldDuration(float baseDuration, float chestArmor) =>
            chestArmor > HeavyChestArmor ? baseDuration - HeavyChestBreathPenalty : baseDuration;
    }
}
