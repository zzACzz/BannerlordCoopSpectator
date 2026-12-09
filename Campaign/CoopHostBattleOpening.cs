using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using CoopSpectator.Campaign.Relief;
using CoopSpectator.Campaign.SallyOut;
using CoopSpectator.Campaign.SiegeAmbush;
using CoopSpectator.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Naval;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.Campaign
{
    // Outer typed openers return IMission; audited native campaign call sites
    // discard the return and finish StartAttackMission/BeginWait, with raid
    // ship selection able to call back after those steps. Suppressing
    // MissionState.OpenNew instead would leave SandBoxMissions dereferencing null.
    [HarmonyPatch]
    internal static class CoopHostBattleOpening
    {
        private static IEnumerable<MethodBase> TargetMethods() => typeof(CampaignMission)
            .GetMethods(BindingFlags.Static | BindingFlags.Public).Where(method =>
                method.Name == "OpenBattleMission" || method.Name == "OpenCaravanBattleMission" ||
                method.Name == "OpenSiegeMissionWithDeployment" || method.Name == "OpenSiegeMissionNoDeployment" ||
                method.Name == "OpenHideoutBattleMission" || method.Name == "OpenHideoutAmbushMission" ||
                method.Name == "OpenSiegeLordsHallFightMission" ||
                (CoopOpenSeaOpening.CaptureEnabled && method.Name == "OpenNavalBattleMission" &&
                    method.GetParameters().Length == 1 &&
                    method.GetParameters()[0].ParameterType == typeof(MissionInitializerRecord)) ||
                (CoopOpenSeaOpening.CaptureEnabled && method.Name == "OpenNavalRaidMission" &&
                    method.GetParameters().Select(parameter => parameter.ParameterType)
                        .SequenceEqual(new[] { typeof(TroopRoster), typeof(BattleSideEnum), typeof(List<Ship>) })));

        private static bool Prefix(MethodBase __originalMethod, object[] __args, ref IMission __result, out bool __state)
        {
            __state = false;
            if (__originalMethod.Name == "OpenSiegeLordsHallFightMission" && Hero.MainHero?.IsWounded == true &&
                !CoopHostHallOpening.CanOwnWoundedHostOpening(MapEvent.PlayerMapEvent))
            {
                // The attack is only admitted for the network battle; the stock hall
                // mission has no fighter for a wounded host. Covers a route that
                // changed between the menu check and the opening.
                CoopHostBattleParticipation.RejectOpening("the wounded host cannot enter the stock hall mission");
                __result = null;
                return false;
            }
            if (!CoopHostBattleParticipation.Enabled || !CoopCampaignMissionHost.OwnsCommands ||
                TaleWorlds.CampaignSystem.Campaign.Current == null || GameNetwork.IsClient || Mission.Current != null)
                return true;
            MapEvent battle = MapEvent.PlayerMapEvent;
            if (__originalMethod.Name == "OpenNavalBattleMission")
            {
                if (battle != null && __args[0] is MissionInitializerRecord navalRecord)
                {
                    __state = CoopHostOpenSeaOpening.CaptureOpening(navalRecord, battle, out var opening);
                    if (CoopOpenSeaOpening.DuelLaunchEnabled && opening?.CanOpenDuel() == true && opening.HostSteamId != 0)
                    {
                        if (!CoopHostBattleParticipation.TryRequireNativeLobby())
                        {
                            __state = false;
                            __result = null;
                            return false;
                        }
                        try
                        {
                            CoopHostBattleParticipation.ReserveOpening(navalRecord, battle, naval: opening);
                            __state = false;
                            __result = null;
                            return false;
                        }
                        catch (Exception ex)
                        {
                            ModLogger.Error("CoopOpenSea: could not reserve the protected duel.", ex);
                        }
                    }
                }
                if (Hero.MainHero?.IsWounded == true && CoopHostOpenSeaOpening.CanOwnWoundedHostOpening(battle))
                {
                    // The attack was only admitted for the network battle; the stock
                    // naval mission would spawn the wounded host.
                    CoopHostBattleParticipation.RejectOpening("the wounded host cannot enter the stock naval mission");
                    __state = false;
                    __result = null;
                    return false;
                }
                return true;
            }
            if (__originalMethod.Name == "OpenNavalRaidMission")
            {
                __state = CoopHostOpenSeaOpening.ObserveRaid(battle,
                    (TroopRoster)__args[0], (BattleSideEnum)__args[1], (List<Ship>)__args[2],
                    out var raidRecord, out var raidOpening);
                if (CoopOpenSeaOpening.RaidLaunchEnabled && raidOpening?.CanOpenRaid() == true &&
                    raidOpening.HostSteamId != 0 && CoopHostBattleParticipation.TryRequireNativeLobby())
                {
                    try
                    {
                        CoopHostBattleParticipation.ReserveOpening(raidRecord, battle, naval: raidOpening);
                        __state = false;
                        __result = null;
                        return false;
                    }
                    catch (Exception ex)
                    {
                        ModLogger.Error("CoopOpenSea: could not reserve the protected raid.", ex);
                    }
                }
                return true;
            }
            bool siegeOpening = __originalMethod.Name == "OpenSiegeMissionWithDeployment" ||
                __originalMethod.Name == "OpenSiegeMissionNoDeployment";
            bool nightOpening = __originalMethod.Name == "OpenHideoutAmbushMission";
            bool hideoutOpening = nightOpening || __originalMethod.Name == "OpenHideoutBattleMission";
            bool hallOpening = __originalMethod.Name == "OpenSiegeLordsHallFightMission";
            bool ambush = SiegeAmbushCampaignBattleAdapter.IsCampaignBattle(battle);
            bool fieldSiege = SallyOutCampaignBattleAdapter.IsCampaignBattle(battle) ||
                ExactReliefCampaignBattleAdapter.IsCampaignBattle(battle);
            if (battle?.IsPlayerMapEvent != true || MobileParty.MainParty?.MapEvent != battle ||
                battle.IsBlockade || battle.IsBlockadeSallyOut ||
                !CoopCampaignContentProfile.IsValid(CoopCampaignContentRuntime.GetLocalId()))
                return true;
            if (hideoutOpening)
            {
                if (!battle.IsHideoutBattle || __args.Length != 3 ||
                    (!nightOpening && (!(__args[2] is bool tutorial) || tutorial)))
                    return true;
            }
            else if (hallOpening)
            {
                if (!battle.IsSiegeAssault || __args.Length != 2) return true;
            }
            else if (siegeOpening)
            {
                if ((!battle.IsSiegeAssault && !ambush) || __args.Length < 3 ||
                    (bool)__args[__args.Length - 2] != ambush || (bool)__args[__args.Length - 1])
                    return true;
            }
            else if (battle.IsHideoutBattle || battle.IsSiegeAssault || ambush ||
                (!fieldSiege && !battle.IsFieldBattle && battle.MapEventSettlement?.IsVillage != true))
                return true;

            if (!CoopHostBattleParticipation.TryRequireNativeLobby())
            {
                __result = null;
                return false;
            }

            try
            {
                MissionInitializerRecord record;
                CoopHostSiegeOpening siege = null;
                CoopHostHideoutOpening hideout = null;
                CoopHostHallOpening hall = null;
                if (siegeOpening)
                {
                    siege = new CoopHostSiegeOpening(__originalMethod.Name, __args, battle);
                    record = siege.CreateInitializer();
                }
                else if (__args[0] is MissionInitializerRecord supplied) record = supplied;
                else
                {
                    Type missions = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a =>
                        a.GetName().Name == "SandBox")?.GetType("SandBox.SandBoxMissions", true);
                    MethodInfo factory = missions?.GetMethod("CreateSandBoxMissionInitializerRecord",
                        BindingFlags.Static | BindingFlags.Public);
                    if (factory == null) throw new InvalidOperationException("The native initializer factory is unavailable.");
                    if (hideoutOpening)
                        hideout = new CoopHostHideoutOpening((string)__args[0], __args[1] as FlattenedTroopRoster, battle, nightOpening);
                    else if (hallOpening)
                        hall = new CoopHostHallOpening((string)__args[0], __args[1] as FlattenedTroopRoster, battle);
                    string levels = hallOpening ? "siege" : nightOpening ? "level_1" : hideoutOpening ? "level_2" : (string)__args[2];
                    record = (MissionInitializerRecord)factory.Invoke(null, new object[] {
                        (string)__args[0], levels, false,
                        Enum.Parse(factory.GetParameters()[3].ParameterType, hideoutOpening || hallOpening || (bool)__args[1] ? "Town" : "Battle") });
                    if (nightOpening)
                    {
                        record.DisableCorpseFadeOut = true;
                        record.DecalAtlasGroup = 3;
                    }
                }
                if (fieldSiege && (!(__args[0] is MissionInitializerRecord) || !record.SceneHasMapPatch))
                    throw new InvalidOperationException("The native field siege opening has no campaign map patch.");
                CoopHostBattleParticipation.ReserveOpening(record, battle, siege, hideout, hall);
                __result = null;
                return false;
            }
            catch (Exception ex)
            {
                // No checkpoint/mode change was issued. Preserve the live world
                // and surface capture failure; never silently start a second army.
                CoopHostBattleParticipation.RejectOpening(ex.Message);
                __result = null;
                return false;
            }
        }

        private static void Postfix(IMission __result, bool __state)
        {
            if (__state && __result is Mission mission)
                CoopHostOpenSeaOpening.ObserveNativeMission(mission);
        }
    }
}
