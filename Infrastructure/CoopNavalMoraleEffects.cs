using System;

namespace CoopSpectator.Infrastructure
{
    // Fighting spirit of a ship's crew in a fleet battle. This is the mod's own rule,
    // not a campaign one: stock naval battles have no casualty morale and nothing
    // reacts to a fighter whose morale is gone, so morale perks and figureheads do
    // nothing there. With the host option on, casualties lower the morale of nearby AI
    // fighters by the campaign formula, nobody flees (there is nowhere to go at sea)
    // and a fighter who lost heart fights worse. Pure rules and amounts.
    internal enum CoopNavalCrewSpirit : byte { Steady = 0, Wavering = 1, Broken = 2 }

    internal static class CoopNavalMoraleEffects
    {
        // Morale runs 0..100; a fighter starts at 35..65 plus perks and recovers by
        // himself only up to half of that, so 15 is reached under repeated losses only.
        internal const float WaveringMorale = 15f;
        internal const float WaveringPenalty = 0.25f;
        internal const float BrokenPenalty = 0.5f;

        // The campaign formula takes 2..5 morale from each of up to ten crewmates per
        // death, tuned for land, where a broken fighter flees long before zero. At sea
        // nobody flees, so with that alone a crew never wavered. At sea the formula is
        // also weaker than on land: the side casualty ratio is always 0 in a fleet
        // battle and most kills are ranged (half weight). Set from three death timelines
        // measured on 2026-12-20, replayed with ten crewmates taking each loss: 2 gave
        // wavering at 75-86 percent losses or never, 7 gives wavering at 44-47 percent
        // and broken at 59-64. Tune with the end-of-battle summary line.
        internal const float SeaMoraleLossFactor = 7f;

        // Terror of the Seas, the party leader part as its description says: more
        // morale loss for the enemy. Stock reads the captain part there (-10 percent).
        internal const float TerrorOfTheSeasMoraleLoss = 0.2f;

        // Boarding and ramming with the host option on. Stock adds the fighter's CURRENT
        // morale to his morale on both events (ChangeMorale with a model result that
        // starts from GetMorale), which doubles it: harmless in campaign, where morale
        // does nothing at sea, but here it cancelled every loss (run 2026-12-20: whole
        // crews died without wavering). A boarded crew now changes by the Dragon amount
        // only; a ram gives the ramming side a flat boost that Shock and Awe and the Ram
        // figurehead scale, as their descriptions say.
        internal const float RamMoraleBoost = 10f;
        // The game reports a ram on every collision that deals damage, several times
        // while two hulls grind. One boost per crew in this many seconds.
        internal const float RamBoostCooldownSeconds = 10f;

        internal static float BoardedMoraleChange(bool boarderHasDragon) =>
            boarderHasDragon ? CoopNavalCrewEffects.DragonMorale : 0f;

        internal static float RamMoraleChange(float captainAndFigureheadFactor) =>
            Math.Max(0f, RamMoraleBoost * (1f + captainAndFigureheadFactor));

        // Broken: morale reached zero and the engine marked the fighter panicked; with
        // no panic handler at sea that never ends. Wavering passes when morale recovers.
        internal static CoopNavalCrewSpirit Spirit(float morale, bool panicked) =>
            panicked ? CoopNavalCrewSpirit.Broken :
            morale < WaveringMorale ? CoopNavalCrewSpirit.Wavering : CoopNavalCrewSpirit.Steady;

        internal static float Penalty(CoopNavalCrewSpirit spirit) =>
            spirit == CoopNavalCrewSpirit.Broken ? BrokenPenalty :
            spirit == CoopNavalCrewSpirit.Wavering ? WaveringPenalty : 0f;

        // DamageMultiplierBonus is used as damage * (1 + bonus): the whole damage scales.
        internal static float DamageBonus(float damageBonus, CoopNavalCrewSpirit spirit) =>
            (1f + damageBonus) * (1f - Penalty(spirit)) - 1f;

        // Accuracy scales, so the inaccuracy grows by the inverse.
        internal static float WeaponInaccuracy(float inaccuracy, CoopNavalCrewSpirit spirit) =>
            inaccuracy / (1f - Penalty(spirit));

        // A ship's crew is named by what more than half of its AI fighters are.
        internal static CoopNavalCrewSpirit ShipSpirit(int crew, int wavering, int broken) =>
            crew <= 0 ? CoopNavalCrewSpirit.Steady :
            broken * 2 > crew ? CoopNavalCrewSpirit.Broken :
            (wavering + broken) * 2 > crew ? CoopNavalCrewSpirit.Wavering : CoopNavalCrewSpirit.Steady;

        internal static float MoraleLoss(float loss, bool strikerLeaderHasTerrorOfTheSeas) =>
            Math.Max(0f, loss * SeaMoraleLossFactor * (strikerLeaderHasTerrorOfTheSeas ? 1f + TerrorOfTheSeasMoraleLoss : 1f));
    }
}
