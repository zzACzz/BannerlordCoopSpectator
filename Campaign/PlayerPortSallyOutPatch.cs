using System;
using System.Reflection;
using CoopSpectator.Infrastructure;
using HarmonyLib;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.MapEvents;

namespace CoopSpectator.Campaign
{
    // Stock 1.5.7 defect: "Sally out from port" (menu_siege_strategies) sets
    // PlayerEncounter.ForceBlockadeSallyOutAttack on the current encounter and then calls
    // sally_out_consequence, which restarts the encounter: EncounterManager.RestartPlayerEncounter
    // creates a new PlayerEncounter and PlayerEncounter.Init clears the flag again. StartBattleInternal
    // then falls back to the land sally. The sibling option "Attack the blockade" sets its flag and
    // starts the battle on the same encounter, and BlockadeBattleEventComponent handles a player
    // attacker for a sally, so the sea sally is intended and only the flag is lost.
    // These patches carry the flag to the restarted encounter and change nothing else.
    internal static class PlayerPortSallyOutPatch
    {
        private static bool _pending;

        // Second stock 1.5.7 defect: BlockadeBattleEventComponent._isSallyOut has no save attribute,
        // so a saved sea sally loads as BlockadeBattle. The host checkpoint is such a save. The flag
        // also selects the stock aftermath (OnBeforeMapEventFinalize, TryHandlePlayerEncounterEnd,
        // AddInsideSettlementParties), so it is put back on the reloaded battle instead of being
        // tolerated by the result checks. capturedBattleType is the type recorded before the save.
        internal static void RestoreSallyTypeAfterCheckpointLoad(string capturedBattleType)
        {
            if (capturedBattleType != MapEvent.BattleTypes.BlockadeSallyOutBattle.ToString()) return;
            MapEvent battle = MapEvent.PlayerMapEvent;
            if (battle == null || battle.IsBlockadeSallyOut) return;
            FieldInfo flag = AccessTools.Field(typeof(BlockadeBattleEventComponent), "_isSallyOut");
            if (flag == null || flag.FieldType != typeof(bool) || !battle.IsBlockade ||
                battle.MapEventSettlement == null || !(battle.Component is BlockadeBattleEventComponent))
            {
                ModLogger.Info("PlayerPortSallyOutPatch: the reloaded battle is not the saved port sally, its type was left as " +
                    battle.EventType + ".");
                return;
            }

            flag.SetValue(battle.Component, true);
            ModLogger.Info("PlayerPortSallyOutPatch: restored the port sally type on the reloaded battle. Port=" +
                battle.MapEventSettlement.StringId + " Type=" + battle.EventType + ".");
        }

        private static MethodBase FindMenuConsequence() =>
            AccessTools.Method(typeof(EncounterGameMenuBehavior), "menu_sally_out_naval_on_consequence");

        private static MethodBase FindStartBattle() =>
            AccessTools.Method(typeof(PlayerEncounter), "StartBattleInternal");

        // Both targets are private stock methods. If a game update removes either one, skip the pair
        // instead of failing the attribute patch registration of the whole mod.
        private static bool TargetsExist(string patchName)
        {
            bool exist = FindMenuConsequence() != null && FindStartBattle() != null;
            if (!exist)
            {
                ModLogger.Info(
                    "PlayerPortSallyOutPatch: stock target not found, port sally fix is off. Patch=" + patchName);
            }

            return exist;
        }

        [HarmonyPatch]
        private static class MenuConsequencePatch
        {
            private static bool Prepare() => TargetsExist(nameof(MenuConsequencePatch));

            private static MethodBase TargetMethod() => FindMenuConsequence();

            private static void Prefix()
            {
                _pending = true;
            }

            private static void Finalizer()
            {
                if (!_pending)
                    return;

                _pending = false;
                try
                {
                    // The battle was not created inside the menu consequence; it will be created when
                    // the player attacks from the encounter menu, on the restarted encounter.
                    PlayerEncounter encounter = TaleWorlds.CampaignSystem.Campaign.Current?.PlayerEncounter;
                    if (encounter == null || PlayerEncounter.Battle != null)
                        return;

                    encounter.ForceBlockadeSallyOutAttack = true;
                    ModLogger.Info("PlayerPortSallyOutPatch: carried the port sally flag to the restarted encounter.");
                }
                catch (Exception ex)
                {
                    ModLogger.Info("PlayerPortSallyOutPatch: could not carry the port sally flag. Error=" + ex.Message);
                }
            }
        }

        [HarmonyPatch]
        private static class StartBattlePatch
        {
            private static bool Prepare() => TargetsExist(nameof(StartBattlePatch));

            private static MethodBase TargetMethod() => FindStartBattle();

            private static void Prefix(PlayerEncounter __instance)
            {
                if (!_pending)
                    return;

                _pending = false;
                __instance.ForceBlockadeSallyOutAttack = true;
                ModLogger.Info("PlayerPortSallyOutPatch: restored the port sally flag before the battle was created.");
            }
        }
    }
}
