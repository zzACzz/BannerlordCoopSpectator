using System;
using System.Collections.Generic;
using CoopSpectator.MissionBehaviors;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.Infrastructure
{
    // Land perks of a hero in a naval mission. On land the perk checks of the mission
    // models read the combat profile that the land spawn paths register
    // (CoopMissionSpawnLogic.HasExactHeroCombatProfilePerk). A naval mission registers
    // none, so before ws30 no land perk applied there. Here the perks come from the
    // battle roster, as the War Sails perks do (CoopNavalPerks), and a naval battle
    // applies the stock sea rule of each perk (CoopPerkSeaRules): nothing, half or
    // all of the bonus. A naval raid counts as land. Outside a naval mission every
    // call returns exactly what the land code returned before.
    internal static class CoopSeaHeroPerks
    {
        // Perk ids of a roster entry as a set: a hero's hit asks about a dozen perks.
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<RosterEntryState, HashSet<string>> PerkSets =
            new System.Runtime.CompilerServices.ConditionalWeakTable<RosterEntryState, HashSet<string>>();
        private static WeakReference<Mission> _loggedMission;
        private static readonly HashSet<string> Logged = new HashSet<string>(StringComparer.Ordinal);

        // A perk the hero owns that acts in this mission (at sea: not a LandOnly one).
        internal static bool Has(Agent agent, string perkId, out string entryId)
        {
            var mission = agent?.Mission;
            if (mission == null || !CoopNavalCrewShips.IsNavalMission(mission))
                return CoopMissionSpawnLogic.HasExactHeroCombatProfilePerk(agent, perkId, out entryId);

            entryId = string.Empty;
            if (perkId == null || !CoopNavalPerks.TryGetHeroEntry(agent, out var entry) ||
                !PerkSets.GetValue(entry, BuildPerkSet).Contains(perkId)) return false;
            if (mission.IsNavalBattle && CoopPerkSeaRules.Personal(perkId) == CoopPerkSeaRule.None) return false;
            entryId = entry.EntryId ?? string.Empty;
            LogOnce(mission, perkId, agent);
            return true;
        }

        internal static bool TryGetSkill(Agent agent, SkillObject skill, out int value, out string entryId)
        {
            var mission = agent?.Mission;
            if (mission == null || !CoopNavalCrewShips.IsNavalMission(mission))
                return CoopMissionSpawnLogic.TryGetExactHeroCombatProfileSkillValue(agent, skill, out value, out entryId);

            value = 0;
            entryId = string.Empty;
            return CoopNavalPerks.TryGetHeroEntry(agent, out var entry) && TryReadSkill(entry, skill, out value, out entryId);
        }

        // The weapon skill of any fighter, hero or troop: the campaign scales weapon
        // damage with it (SandboxAgentStatCalculateModel.GetWeaponDamageMultiplier).
        // On land the registered combat profile carries it; a naval mission has no
        // profile, so before ws30b nobody at sea got that bonus.
        internal static bool TryGetFighterSkill(Agent agent, SkillObject skill, out int value, out string entryId)
        {
            var mission = agent?.Mission;
            if (mission == null || !CoopNavalCrewShips.IsNavalMission(mission))
                return CoopMissionSpawnLogic.TryGetMaterializedCombatProfileSkillValue(agent, skill, out value, out entryId);

            value = 0;
            entryId = string.Empty;
            return CoopNavalPerks.TryGetFighterEntry(agent, out var entry) && TryReadSkill(entry, skill, out value, out entryId) &&
                value > 0 && entryId.Length != 0;
        }

        internal static void LogSkillDamageOnce(Agent agent, string skillId, int skill, float multiplier)
        {
            var mission = agent?.Mission;
            if (mission == null || !CoopNavalCrewShips.IsNavalMission(mission)) return;
            lock (Logged)
            {
                if (_loggedMission == null || !_loggedMission.TryGetTarget(out var known) || !ReferenceEquals(known, mission))
                {
                    _loggedMission = new WeakReference<Mission>(mission);
                    Logged.Clear();
                }
                // A skill id is never a perk id, so both share the set without a new string.
                if (!Logged.Add(skillId)) return;
            }
            ModLogger.Info("CoopSeaHeroPerks: campaign weapon skill damage applied in a naval mission. Skill=" + skillId +
                " Value=" + skill + " Multiplier=" + multiplier.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) +
                " Agent=" + agent.Index);
        }

        private static bool TryReadSkill(RosterEntryState entry, SkillObject skill, out int value, out string entryId)
        {
            value = 0;
            entryId = string.Empty;
            if (skill == null) return false;
            switch (skill.StringId)
            {
                case "OneHanded": value = entry.SkillOneHanded; break;
                case "TwoHanded": value = entry.SkillTwoHanded; break;
                case "Polearm": value = entry.SkillPolearm; break;
                case "Bow": value = entry.SkillBow; break;
                case "Crossbow": value = entry.SkillCrossbow; break;
                case "Throwing": value = entry.SkillThrowing; break;
                case "Riding": value = entry.SkillRiding; break;
                case "Athletics": value = entry.SkillAthletics; break;
                case "Roguery": value = entry.SkillRoguery; break;
                default: return false;
            }
            entryId = entry.EntryId ?? string.Empty;
            return true;
        }

        // An added bonus of a perk: a chance, a flat amount, a share that is summed.
        internal static float Amount(string perkId, float amount) =>
            Mission.Current?.IsNavalBattle == true ? CoopPerkSeaRules.AmountAtSea(perkId, amount) : amount;

        // A multiplier of a perk written as 1 + bonus, such as 1.05 or 0.9.
        internal static float Factor(string perkId, float factor) =>
            Mission.Current?.IsNavalBattle == true ? CoopPerkSeaRules.FactorAtSea(perkId, factor) : factor;

        private static HashSet<string> BuildPerkSet(RosterEntryState entry) =>
            new HashSet<string>(entry.PerkIds ?? new List<string>(), StringComparer.OrdinalIgnoreCase);

        // One line per perk per mission; nothing is built after the first time.
        private static void LogOnce(Mission mission, string perkId, Agent agent)
        {
            lock (Logged)
            {
                if (_loggedMission == null || !_loggedMission.TryGetTarget(out var known) || !ReferenceEquals(known, mission))
                {
                    _loggedMission = new WeakReference<Mission>(mission);
                    Logged.Clear();
                }
                if (!Logged.Add(perkId)) return;
            }
            ModLogger.Info("CoopSeaHeroPerks: land perk applied in a naval mission. Perk=" + perkId +
                " Rule=" + (mission.IsNavalBattle ? CoopPerkSeaRules.Personal(perkId).ToString() : "Full(raid)") +
                " Agent=" + agent.Index);
        }
    }
}
