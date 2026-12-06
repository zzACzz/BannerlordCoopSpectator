using System;
using CoopSpectator.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.MissionBehaviors
{
    public sealed partial class CoopMissionSpawnLogic
    {
        // Shared formatting and campaign weapon/captain resolution. The caller
        // owns entry lookup, counters, lifecycle and publication. Naval actors
        // deliberately never enroll in the land mission's static spawn ledger.
        internal static CoopBattleResultBridgeFile.BattleResultCombatEventSnapshot CaptureBattleResultCombatEvent(
            Agent affectedAgent, Agent affectorAgent, WeaponComponentData attackerWeapon,
            bool isBlocked, bool isSiegeEngineHit, in Blow blow, in AttackCollisionData collisionData,
            float damagedHp, float hitDistance, float shotDifficulty,
            ICoopBattleResultEntryIdentity attackerEntry, string attackerEntryId,
            ICoopBattleResultEntryIdentity victimEntry, string victimEntryId,
            Func<Agent, ICoopBattleResultEntryIdentity> resolveEntry = null)
        {
            Agent normalizedAffectorAgent = NormalizeBattleResultCombatAffectorAgent(affectorAgent);
            if (normalizedAffectorAgent?.Mission == null || affectedAgent == null ||
                !ReferenceEquals(affectedAgent.Mission, normalizedAffectorAgent.Mission))
                return null;
            string weaponItemId = ResolveScoredWeaponItemId(affectorAgent, normalizedAffectorAgent, attackerWeapon,
                in blow);
            string campaignWeaponItemId = ResolveCombatEventCampaignWeaponItemId(weaponItemId);
            ResolveCombatEventCaptainIdentity(
                normalizedAffectorAgent,
                attackerEntry,
                out string captainHeroId,
                out string captainCharacterId,
                out string captainOriginalCharacterId, resolveEntry);
            string commanderHeroId = ResolveCombatEventCommanderHeroId(normalizedAffectorAgent, attackerEntry, resolveEntry);
            string attackerCharacterId;
            string attackerOriginalCharacterId;
            ResolveBattleResultCharacterIds(normalizedAffectorAgent, attackerEntry, out attackerCharacterId, out attackerOriginalCharacterId);
            string victimCharacterId;
            string victimOriginalCharacterId;
            ResolveBattleResultCharacterIds(affectedAgent, victimEntry, out victimCharacterId, out victimOriginalCharacterId);
            float hitPointRatio = affectedAgent.HealthLimit > 0f
                ? Math.Max(0f, Math.Min(Math.Max(0f, damagedHp), affectedAgent.HealthLimit) / Math.Max(1f, affectedAgent.HealthLimit))
                : 0f;

            return new CoopBattleResultBridgeFile.BattleResultCombatEventSnapshot
            {
                AttackerEntryId = attackerEntryId,
                AttackerSideId = attackerEntry?.SideId,
                AttackerPartyId = attackerEntry?.PartyId,
                AttackerCharacterId = attackerCharacterId,
                AttackerOriginalCharacterId = attackerOriginalCharacterId,
                WeaponItemId = weaponItemId,
                CampaignWeaponItemId = campaignWeaponItemId,
                CaptainHeroId = captainHeroId,
                CaptainCharacterId = captainCharacterId,
                CaptainOriginalCharacterId = captainOriginalCharacterId,
                CommanderHeroId = commanderHeroId,
                VictimEntryId = victimEntryId,
                VictimSideId = victimEntry?.SideId,
                VictimPartyId = victimEntry?.PartyId,
                VictimCharacterId = victimCharacterId,
                VictimOriginalCharacterId = victimOriginalCharacterId,
                WeaponSkillHint = ResolveCombatEventSkillHint(attackerWeapon, affectorAgent, isSiegeEngineHit),
                WeaponClassHint = ResolveCombatEventWeaponClassHint(attackerWeapon),
                IsBlocked = isBlocked,
                IsSiegeEngineHit = isSiegeEngineHit,
                IsTeamKill = normalizedAffectorAgent.Team != null && normalizedAffectorAgent.Team == affectedAgent.Team,
                IsFatal = false,
                IsAttackerMounted = normalizedAffectorAgent.MountAgent != null,
                IsAttackerUnderCommand = ResolveCombatEventIsAttackerUnderCommand(normalizedAffectorAgent, attackerEntry, commanderHeroId),
                IsHorseCharge = collisionData.IsHorseCharge,
                IsSneakAttack = collisionData.IsSneakAttack,
                Damage = Math.Max(0f, damagedHp),
                HitDistance = Math.Max(0f, hitDistance),
                MovementSpeedBonus = Math.Max(0f, collisionData.MovementSpeedDamageModifier),
                HitPointRatio = hitPointRatio,
                ShotDifficulty = Math.Max(0f, shotDifficulty),
                MissionTime = normalizedAffectorAgent.Mission.CurrentTime
            };
        }

        private static string ResolveScoredWeaponItemId(Agent affector, Agent normalizedAffector,
            WeaponComponentData weapon, in Blow blow)
        {
            if (weapon == null)
                return string.Empty;
            int index = blow.WeaponRecord.AffectorWeaponSlotOrMissileIndex;
            if (blow.IsMissile)
            {
                // The shooter may already have swapped weapons by impact.
                // This is the same missile index used by the engine's score hit.
                var missiles = normalizedAffector.Mission.MissilesList;
                if (missiles != null && index >= 0)
                    foreach (var missile in missiles)
                        if (missile.Index == index && ReferenceEquals(missile.ShooterAgent, affector) &&
                            ReferenceEquals(missile.Weapon.CurrentUsageItem, weapon))
                            return missile.Weapon.Item?.StringId ?? string.Empty;
                return string.Empty;
            }
            if (index >= (int)EquipmentIndex.WeaponItemBeginSlot && index < (int)EquipmentIndex.NumAllWeaponSlots &&
                affector?.Equipment != null)
            {
                MissionWeapon slot = affector.Equipment[index];
                if (ReferenceEquals(slot.CurrentUsageItem, weapon))
                    return slot.Item?.StringId ?? string.Empty;
            }
            return ResolveCombatEventWeaponItemId(normalizedAffector, weapon);
        }
    }
}

