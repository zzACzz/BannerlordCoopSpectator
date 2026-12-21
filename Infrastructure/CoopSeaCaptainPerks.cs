using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using CoopSpectator.MissionBehaviors;
using CoopSpectator.Network.Messages;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.Infrastructure
{
    // Land perks of a captain in a naval mission. On land the captain's part of a
    // perk comes from GlobalCaptainPerkRuntimeState, which the land spawn logic fills
    // per combat group; a naval mission has no such logic, so before ws34 no captain
    // land perk applied there. Here the captain is the ship's captain
    // (CoopNavalShipCaptains) and his effects come from the battle roster, as the War
    // Sails captain perks do (CoopNavalPerks). A naval battle applies the stock sea
    // rule of the captain's part (CoopPerkSeaRules.Captain): 96 of the 100 give
    // nothing, 4 give half. A naval raid counts as land. Outside a naval mission every
    // call returns exactly what the land code returned before.
    internal static class CoopSeaCaptainPerks
    {
        private static readonly ConditionalWeakTable<RosterEntryState, Dictionary<string, CaptainPerkEffectSnapshotMessage>> EffectSets =
            new ConditionalWeakTable<RosterEntryState, Dictionary<string, CaptainPerkEffectSnapshotMessage>>();
        private static WeakReference<Mission> _loggedMission;
        private static readonly HashSet<(int Captain, string Perk)> Logged = new HashSet<(int Captain, string Perk)>();

        // Adds the captain's part of a perk for this fighter. The original damage code
        // leaves the captain himself out (AttackInformation gives no captain when the
        // fighter is the captain); the original morale code counts him in.
        internal static bool AddEffect(Agent fighter, string entryId, string perkId, CaptainPerkBonusAccumulator accumulator,
            bool captainIncluded = false)
        {
            var mission = fighter?.Mission;
            if (mission == null || !CoopNavalCrewShips.IsNavalMission(mission))
                return GlobalCaptainPerkRuntimeState.AddEffect(entryId, perkId, accumulator);
            if (accumulator == null || !TryGetAtSea(mission, fighter, perkId, captainIncluded, out float bonus, out string incrementType))
                return false;
            accumulator.Add(bonus, incrementType);
            return true;
        }

        // The bonus AddEffect would add, for the diagnostic summaries of the models.
        internal static bool TryGetEffect(Agent fighter, string entryId, string perkId, out float bonus, out string incrementType)
        {
            var mission = fighter?.Mission;
            if (mission != null && CoopNavalCrewShips.IsNavalMission(mission))
                return TryGetAtSea(mission, fighter, perkId, false, out bonus, out incrementType);
            bonus = 0f;
            incrementType = null;
            if (!GlobalCaptainPerkRuntimeState.TryGetEffect(entryId, perkId, out var effect)) return false;
            bonus = effect.Bonus;
            incrementType = effect.IncrementType;
            return true;
        }

        private static bool TryGetAtSea(Mission mission, Agent fighter, string perkId, bool captainIncluded,
            out float bonus, out string incrementType)
        {
            bonus = 0f;
            incrementType = null;
            if (perkId == null) return false;
            float scale = 1f;
            if (mission.IsNavalBattle)
            {
                // First and cheap: nearly every captain perk is a land-only one.
                scale = CoopPerkSeaRules.Scale(CoopPerkSeaRules.Captain(perkId));
                if (scale == 0f) return false;
            }
            var captain = CoopNavalShipCaptains.Of(fighter.Formation);
            if (captain == null || !captainIncluded && ReferenceEquals(captain, fighter) ||
                !CoopNavalPerks.TryGetFighterEntry(captain, out var entry) ||
                !EffectSets.GetValue(entry, BuildEffectSet).TryGetValue(perkId, out var effect)) return false;
            bonus = effect.Bonus * scale;
            incrementType = effect.IncrementType;
            LogOnce(mission, perkId, captain, bonus, incrementType);
            return true;
        }

        private static Dictionary<string, CaptainPerkEffectSnapshotMessage> BuildEffectSet(RosterEntryState entry)
        {
            var set = new Dictionary<string, CaptainPerkEffectSnapshotMessage>(StringComparer.OrdinalIgnoreCase);
            if (entry.CaptainPerkEffects == null) return set;
            foreach (var effect in entry.CaptainPerkEffects)
                if (effect != null && !string.IsNullOrWhiteSpace(effect.PerkId) && !set.ContainsKey(effect.PerkId))
                    set[effect.PerkId] = effect;
            return set;
        }

        // One line per perk and captain per mission; nothing is built after the first time.
        private static void LogOnce(Mission mission, string perkId, Agent captain, float bonus, string incrementType)
        {
            lock (Logged)
            {
                if (_loggedMission == null || !_loggedMission.TryGetTarget(out var known) || !ReferenceEquals(known, mission))
                {
                    _loggedMission = new WeakReference<Mission>(mission);
                    Logged.Clear();
                }
                if (!Logged.Add((captain.Index, perkId))) return;
            }
            ModLogger.Info("CoopSeaCaptainPerks: land captain perk applied in a naval mission. Perk=" + perkId +
                " Rule=" + (mission.IsNavalBattle ? CoopPerkSeaRules.Captain(perkId).ToString() : "Full(raid)") +
                " Bonus=" + bonus.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) +
                "(" + (string.IsNullOrWhiteSpace(incrementType) ? "additive" : incrementType) + ")" +
                " Captain=" + captain.Index + " Formation=" + (captain.Formation?.Index ?? -1));
        }
    }
}
