using System;
using System.IO;
using System.Linq;
using CoopSpectator.Campaign.Relief;
using CoopSpectator.Campaign.SallyOut;
using CoopSpectator.Infrastructure;
using CoopSpectator.Infrastructure.LordsHall;
using CoopSpectator.Infrastructure.Relief;
using CoopSpectator.Infrastructure.SallyOut;
using CoopSpectator.Network.Messages;
using CoopSpectator.Campaign.LandBattle;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.Campaign
{
    public sealed partial class BattleDetector
    {
        // Only present during synchronous pre-open capture. It is never a second
        // Mission or an owner of physical agents, screens or map resources.
        private static MissionInitializerRecord? _hostCaptureInitializer;
        private static string _hostCaptureMissionShell;
        private static CoopHostHideoutOpening _hostCaptureHideout;
        private static CoopHostHallOpening _hostCaptureHall;
        private static CoopOpenSeaOpening _hostCaptureNaval;
        private static bool _hostCaptureFieldSiege;
        private CoopBattleResultBridgeFile.BattleResultSnapshot _hostRestoredResult;
        private BattleSnapshotMessage _hostRestoredSnapshot;

        internal BattleStartMessage CaptureHostOpening(MissionInitializerRecord initializer, MapEvent battle,
            CoopHostSiegeOpening siege, CoopHostHideoutOpening hideout, CoopHostHallOpening hall,
            CoopBattleResultBridgeFile.BattleResultSnapshot previousWallResult, CoopOpenSeaOpening naval = null)
        {
            RefreshBattleResultCampaignContext();
            if (Mission.Current != null || _hostCaptureInitializer.HasValue)
                throw new InvalidOperationException("A native mission already owns battle capture.");
            _activeBattleInstanceId = naval?.OpeningId ?? Guid.NewGuid().ToString("N");
            _hostCaptureInitializer = initializer;
            bool sally = SallyOutCampaignBattleAdapter.IsCampaignBattle(battle);
            bool relief = ExactReliefCampaignBattleAdapter.IsCampaignBattle(battle);
            _hostCaptureFieldSiege = sally || relief;
            _hostCaptureMissionShell = hall != null ? LordsHallScenarioContract.MissionShell : siege?.Shell;
            _hostCaptureHideout = hideout;
            _hostCaptureHall = hall;
            _hostCaptureNaval = naval;
            try
            {
                if (hall != null)
                {
                    ClearPendingLordsHallStageState();
                    if (previousWallResult != null)
                        CapturePendingLordsHallStageState(previousWallResult);
                }
                var payload = BuildBattleStartPayload();
                if (naval != null)
                    BindNavalOpening(payload, naval);
                if (!IsBattleStartPayloadReady(payload, "host-checkpoint-pre-open", out string reason) ||
                    payload.Snapshot == null || payload.MapScene != initializer.SceneName ||
                    string.IsNullOrEmpty(payload.MultiplayerScene) || string.IsNullOrEmpty(payload.MultiplayerGameType))
                    throw new InvalidOperationException("Exact pre-open capture failed: " + reason);
                siege?.ValidateSnapshot(payload.Snapshot);
                hideout?.ValidateSnapshot(payload.Snapshot);
                hall?.ValidateSnapshot(payload.Snapshot);
                var scenario = payload.Snapshot.ScenarioContext;
                if (_hostCaptureFieldSiege)
                {
                    var settlement = ResolveEncounterSettlementSafe(battle);
                    bool exactStage = sally
                        ? SallyOutCampaignBattleAdapter.IsCampaignStage(battle, settlement) &&
                          SallyOutScenarioContract.IsValidatedScenario(scenario, payload.MapScene, out _)
                        : ExactReliefCampaignBattleAdapter.IsCampaignStage(battle, settlement) &&
                          ExactReliefScenarioContract.IsReliefScenario(scenario);
                    if (!exactStage || settlement == null ||
                        scenario?.SiegeContext?.SettlementId != settlement.StringId ||
                        !initializer.SceneHasMapPatch || payload.Snapshot.MapPatchSceneIndex < 0 ||
                        !payload.Snapshot.HasPatchEncounterDirection)
                        throw new InvalidOperationException("The captured field siege differs from the native opening.");
                }
                else if (naval == null && siege == null && hideout == null && hall == null &&
                         scenario?.ScenarioKind != "FieldBattle" && scenario?.ScenarioKind != "VillageBattle")
                    throw new InvalidOperationException("The opening requires a scenario-specific pre-open adapter.");
                if (!TryWriteBattleRosterFile(payload)) throw new InvalidOperationException("Battle roster publication failed.");
                return payload;
            }
            finally
            {
                _hostCaptureInitializer = null;
                _hostCaptureMissionShell = null;
                _hostCaptureHideout = null;
                _hostCaptureHall = null;
                _hostCaptureNaval = null;
                _hostCaptureFieldSiege = false;
            }
        }

        private static void BindNavalOpening(BattleStartMessage payload, CoopOpenSeaOpening opening)
        {
            var snapshot = payload.Snapshot;
            if (!opening.CanOpenNetworkBattle() || snapshot == null || snapshot.CampaignId != opening.CampaignId ||
                snapshot.BattleInstanceId != opening.OpeningId || snapshot.MapScene != opening.Scene ||
                snapshot.PlayerSide != opening.PlayerSide ||
                snapshot.ScenarioContext?.ContentProfileId != opening.ContentProfileId ||
                !opening.MatchesCampaignBattleType(snapshot.ScenarioContext.CampaignBattleType))
                throw new InvalidDataException("The campaign battle snapshot differs from the naval opening.");
            if (opening.IsRaid && (snapshot.Sides?.Count != 2 ||
                !snapshot.Sides.Any(side => side?.SideId == "attacker" && side.MissionReadyEntryOrder?.Count > 0) ||
                !snapshot.Sides.Any(side => side?.SideId == "defender" && side.MissionReadyEntryOrder?.Count > 0)))
                throw new InvalidDataException("The captured raid lacks the native troop order for both campaign sides.");

            string path = Path.Combine(CoopCampaignMissionChannel.DirectoryFor(opening.Session), CoopOpenSeaOpening.FileName);
            byte[] bytes = CoopCampaignMissionChannel.ReadBounded(path, CoopOpenSeaOpening.MaxBytes);
            string digest = CoopCampaignMissionChannel.Digest(bytes);
            string binding = CoopOpenSeaSceneBinding.Encode(opening, digest);
            snapshot.ScenarioContext = new BattleScenarioContextMessage
            {
                ContentProfileId = opening.ContentProfileId,
                CampaignBattleType = snapshot.ScenarioContext.CampaignBattleType,
                ScenarioKind = opening.ScenarioKind,
                Source = "owned-campaign-naval-opening",
                NavalSceneBinding = binding
            };
            snapshot.CampaignAtmosphere = opening.Atmosphere;
            snapshot.MapPatchSceneIndex = -1;
            snapshot.MapPatchNormalizedX = snapshot.MapPatchNormalizedY = 0f;
            snapshot.HasPatchEncounterDirection = false;
            snapshot.PatchEncounterDirX = snapshot.PatchEncounterDirY = 0f;
            snapshot.PatchEncounterDirectionSource = string.Empty;
            payload.MultiplayerScene = snapshot.MultiplayerScene = opening.Scene;
            payload.MultiplayerGameType = snapshot.MultiplayerGameType = CoopOpenSeaOpening.DuelGameModeId;
            payload.MultiplayerSceneResolverSource = snapshot.MultiplayerSceneResolverSource = snapshot.ScenarioContext.Source;
            payload.ScenarioContext = snapshot.ScenarioContext.Clone();
        }

        internal void ReleaseHostCampaignContext()
        {
            if (TaleWorlds.CampaignSystem.Campaign.Current != null)
                throw new InvalidOperationException("The old campaign is still alive.");
            RefreshBattleResultCampaignContext();
            ResetCombatProfileLookupCaches();
            BattleSnapshotRuntimeState.Clear("host-checkpoint-game-retired");
        }

        internal bool ApplyRestoredHostResult(BattleSnapshotMessage snapshot,
            CoopBattleResultBridgeFile.BattleResultSnapshot result,
            CoopBattleResultBridgeFile.BattleResultSnapshot previousWallResult = null)
        {
            RefreshBattleResultCampaignContext();
            if (Mission.Current != null || GameNetwork.IsSessionActive || result == null || snapshot == null ||
                snapshot.CampaignId != result.CampaignId || snapshot.BattleId != result.BattleId ||
                snapshot.BattleInstanceId != result.BattleInstanceId ||
                PlayerEncounter.Battle == null)
                throw new InvalidOperationException("Restored result context does not own this encounter.");
            _hostRestoredResult = result;
            _hostRestoredSnapshot = snapshot;
            _activeBattleInstanceId = snapshot.BattleInstanceId;
            BattleSnapshotRuntimeState.SetCurrent(snapshot, "host-checkpoint-restored");
            try
            {
                if (LordsHallScenarioContract.IsLordsHallScenario(snapshot.ScenarioContext) && previousWallResult != null)
                    CapturePendingLordsHallStageState(previousWallResult);
                var evaluation = EvaluateBattleResultForActiveCampaign(result, true, false);
                if (evaluation.Decision == CoopBattleResultCampaignDecision.AlreadyApplied) return true;
                if (!evaluation.IsAllowed) throw new InvalidOperationException("Restored battle result failed campaign admission.");
                Action applyFleet = CoopOpenSeaCampaignOutcome.Prepare(PlayerEncounter.Battle, snapshot, result);
                TryHandleBattleResultMissionExit();
                if (_lastMissionExitRequestedBattleResultKey != evaluation.JournalKey) return false;
                applyFleet?.Invoke();
                SiegeAssault.ExactSiegeAssaultCampaignBattleAdapter.AdvanceRestoredSiegeStage(snapshot, result);
                // The checkpoint captured native StartAttackMission/BeginWait.
                // Re-enter the same encounter continuation the mission pop used.
                PlayerEncounter.Update();
                if (result.OpenSeaFleet != null &&
                    !ExactLandBattleCampaignBattleAdapter.WasFinalEncounterCompletionConsumed(evaluation.JournalKey))
                    throw new InvalidOperationException("The original naval encounter did not complete its prepared aftermath.");
                TryConsumeBattleResultWritebackAudit();
                return BattleResultWritebackJournalBehavior.IsConsumed(evaluation.JournalKey);
            }
            finally { _hostRestoredResult = null; _hostRestoredSnapshot = null; }
        }
    }
}
