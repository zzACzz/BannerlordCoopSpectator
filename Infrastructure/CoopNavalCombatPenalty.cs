using System;

namespace CoopSpectator.Infrastructure
{
    // Stock NavalDLC NavalAgentStatCalculateModel.UpdateNavalHumanStats: in a naval
    // battle every human fights worse than on land. A mariner troop negates all of it;
    // a hero negates it in proportion to the Mariner skill.
    internal static class CoopNavalCombatPenalty
    {
        internal const float RotationalAccuracy = 0.3f;
        internal const float MovementAndUnsteadyAccuracy = 0.3f;
        internal const float AiShooterError = 0.2f;
        internal const float WeaponInaccuracy = 0.3f;
        internal const float ExternalAccelerationAccuracy = 0.03f;
        internal const float MoveSpeed = 0.2f;
        internal const float Damage = 0.2f;

        // NavalSkillEffects.NavalBattleCombatPenaltyNegation: -0.005 per level, never below -1.
        internal const float NegationPerMarinerLevel = 0.005f;

        // Share of every base penalty that still applies: 1 is the full penalty, 0 is none.
        internal static float RemainingShare(bool isHero, bool isMariner, int marinerSkill)
        {
            if (!isHero)
                return isMariner ? 0f : 1f;

            float negation = NegationPerMarinerLevel * Math.Max(0, marinerSkill);
            return negation >= 1f ? 0f : 1f - negation;
        }
    }
}
