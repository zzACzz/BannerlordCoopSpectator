using System;
using System.Collections.Generic;
using System.Linq;
using CoopSpectator.Campaign.LordsHall;
using CoopSpectator.Infrastructure.LordsHall;
using CoopSpectator.Network.Messages;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.TroopSuppliers;
using TaleWorlds.Core;

namespace CoopSpectator.Campaign
{
    internal sealed class CoopHostHallOpening
    {
        private readonly (string Party, string Troop)[] _attackers;
        private readonly (string Party, string Troop)[] _defenders;
        private readonly string _settlementId;
        internal string Scene { get; }

        internal CoopHostHallOpening(string scene, FlattenedTroopRoster selected, MapEvent battle)
        {
            var settlement = battle.MapEventSettlement;
            if (!LordsHallCampaignBattleAdapter.IsCampaignStage(battle, settlement) ||
                battle.PlayerSide != BattleSideEnum.Attacker ||
                !LordsHallCampaignBattleAdapter.TryResolveExpectedScene(settlement, out string expectedScene, out _) ||
                scene != expectedScene || selected == null || selected.Count() == 0)
                throw new InvalidOperationException("The native hall scene, stage or selected attackers differ.");

            Scene = scene;
            _settlementId = settlement.StringId;
            var model = TaleWorlds.CampaignSystem.Campaign.Current.Models.SiegeLordsHallFightModel;
            var priority = model.GetPriorityListForLordsHallFightMission(
                battle, BattleSideEnum.Defender, model.MaxDefenderSideTroopCount);
            int archerSlots = model.MaxDefenderArcherCount;
            var defenders = new PartyGroupTroopSupplier(battle, BattleSideEnum.Defender, priority).GetAllTroops();
            _defenders = CoopHostHideoutOpening.ReadOrigins(defenders
                .Where(origin => !origin.Troop.IsRanged || archerSlots-- > 0)
                .Take(model.MaxDefenderSideTroopCount));
            // The ready roster lists the whole side, selected troops first.
            int selectedCount = selected.Count();
            _attackers = Infrastructure.Hideout.CoopHideoutBossPhaseContract.TakeSelectedParticipants(
                    CoopHostHideoutOpening.ReadOrigins(battle, BattleSideEnum.Attacker, selected), selectedCount)
                .Take(model.MaxAttackerSideTroopCount).ToArray();
            if (_defenders.Length == 0 || _attackers.Length == 0)
                throw new InvalidOperationException("The native hall roster has an empty side.");
        }

        // Same route conditions as the stock opener prefix: a wounded host may only
        // attack when the protected network battle will replace the stock hall
        // mission, whose priority roster requires the player's own fighter.
        internal static bool CanOwnWoundedHostOpening(MapEvent battle) =>
            DescribeWoundedHostRefusal(battle) == null;

        // Null when the network battle will own the opening; otherwise the first
        // route condition that does not hold.
        internal static string DescribeWoundedHostRefusal(MapEvent battle)
        {
            if (!CoopHostBattleParticipation.Enabled) return "participation-disabled";
            if (!CoopCampaignMissionHost.OwnsCommands) return "no-owned-server";
            if (!CoopCampaignMissionHost.CanAttemptBattleStart) return "server-not-ready";
            if (TaleWorlds.CampaignSystem.Campaign.Current == null || TaleWorlds.MountAndBlade.GameNetwork.IsClient ||
                TaleWorlds.MountAndBlade.Mission.Current != null) return "not-on-campaign-map";
            if (battle?.IsPlayerMapEvent != true ||
                !ReferenceEquals(TaleWorlds.CampaignSystem.Party.MobileParty.MainParty?.MapEvent, battle))
                return "not-main-party-battle";
            if (battle.PlayerSide != BattleSideEnum.Attacker) return "not-attacker";
            if (!LordsHallCampaignBattleAdapter.IsCampaignStage(battle, battle.MapEventSettlement)) return "not-hall-stage";
            if (!Infrastructure.CoopCampaignContentProfile.IsValid(Infrastructure.CoopCampaignContentRuntime.GetLocalId()))
                return "content-profile-invalid";
            return null;
        }

        internal List<string> BuildEntryOrder(string sideId, BattleSideSnapshotMessage side)
        {
            if (sideId == "attacker") return CoopHostHideoutOpening.MatchEntryOrder(_attackers, side);
            if (sideId == "defender") return CoopHostHideoutOpening.MatchEntryOrder(_defenders, side);
            throw new InvalidOperationException("The hall snapshot side is unknown.");
        }

        internal void ValidateSnapshot(BattleSnapshotMessage snapshot)
        {
            if (!LordsHallScenarioContract.IsValidatedScenario(snapshot.ScenarioContext, Scene, out _) ||
                snapshot.ScenarioContext.SiegeContext.SettlementId != _settlementId ||
                snapshot.MapScene != Scene || snapshot.MultiplayerScene != Scene ||
                snapshot.MapPatchSceneIndex != -1 || snapshot.HasPatchEncounterDirection ||
                snapshot.Sides.Count != 2 || snapshot.Sides.Any(side =>
                    !side.MissionReadyEntryOrder.SequenceEqual(BuildEntryOrder(side.SideId, side))))
                throw new InvalidOperationException("The captured hall participants or scene differ from the native opening.");
        }
    }
}
