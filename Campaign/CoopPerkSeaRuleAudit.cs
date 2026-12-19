using System;
using System.Collections.Generic;
using CoopSpectator.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;

namespace CoopSpectator.Campaign
{
    // CoopPerkSeaRules is a table copied from the game for one game version. On the
    // host, where the campaign is loaded, compare it with the live perks once per
    // session, so a game update that changes a perk's sea rule shows up in the log
    // instead of silently making land perks at sea too strong or too weak.
    internal static class CoopPerkSeaRuleAudit
    {
        private static bool _done;

        internal static void RunOnce()
        {
            if (_done) return;
            _done = true;
            try
            {
                var differing = new List<string>();
                int compared = 0;
                foreach (PerkObject perk in PerkObject.All)
                {
                    string id = perk?.StringId;
                    if (!CoopPerkSeaRules.IsKnown(id)) continue;
                    compared++;
                    var primary = Rule(perk.PrimaryEffectEnvironment);
                    var secondary = Rule(perk.SecondaryEffectEnvironment);
                    var personal = perk.PrimaryRole == PartyRole.Personal ? primary :
                        perk.SecondaryRole == PartyRole.Personal ? secondary : primary;
                    if (primary != CoopPerkSeaRules.Primary(id) || secondary != CoopPerkSeaRules.Secondary(id) ||
                        personal != CoopPerkSeaRules.Personal(id))
                        differing.Add(id);
                }

                if (differing.Count == 0 && compared == CoopPerkSeaRules.LandPerkCount)
                {
                    ModLogger.Info("CoopPerkSeaRules: the sea rules of " + compared + " land perks match this game version.");
                    return;
                }
                ModLogger.Error(
                    "CoopPerkSeaRules: the table of land perk sea rules differs from this game version. Compared=" + compared +
                    " Expected=" + CoopPerkSeaRules.LandPerkCount + " Differing=" + differing.Count +
                    (differing.Count > 0 ? " First=" + string.Join(",", differing.GetRange(0, Math.Min(8, differing.Count))) : string.Empty) +
                    ". Land perks of heroes in naval battles may be stronger or weaker than in the campaign until the mod is updated" +
                    " for this game version (regenerate Infrastructure/CoopPerkSeaRules.cs from DefaultPerks).", null);
            }
            catch (Exception ex)
            {
                ModLogger.Error("CoopPerkSeaRules: the table could not be compared with the game; naval battles are not affected.", ex);
            }
        }

        private static CoopPerkSeaRule Rule(PerkObject.EffectEnvironment environment) =>
            environment == PerkObject.EffectEnvironment.LandOnly ? CoopPerkSeaRule.None :
            environment == PerkObject.EffectEnvironment.NavalReduced ? CoopPerkSeaRule.Half : CoopPerkSeaRule.Full;
    }
}
