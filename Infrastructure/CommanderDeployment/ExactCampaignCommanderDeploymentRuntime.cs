using System.Collections.Generic;
using CoopSpectator.Infrastructure.SallyOut;
using CoopSpectator.Infrastructure.VillageBattle;
using CoopSpectator.Network.Messages;
using CoopSpectator.Infrastructure.SiegeAmbush;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.Infrastructure
{
    internal static class ExactCampaignCommanderDeploymentRuntime
    {
        private static readonly object SiegeDeploymentSync = new object();
        private static Mission _siegeDeploymentMission;
        private static bool _siegeDeploymentLifecycleFinished;
        private static readonly HashSet<BattleSideEnum> CompletedSiegeDeploymentSides =
            new HashSet<BattleSideEnum>();

        public static bool IsExactLandBattleScenario(
            Mission mission,
            BattleScenarioContextMessage scenarioContext)
        {
            return mission != null &&
                   ExactLandBattleScenarioContract.IsValidatedScenario(
                       scenarioContext,
                       mission.SceneName,
                        out _);
        }

        public static bool IsExactVillageBattleScenario(
            Mission mission,
            BattleScenarioContextMessage scenarioContext)
        {
            return mission != null &&
                   ExactVillageBattleScenarioContract.IsValidatedScenario(
                       scenarioContext,
                       mission.SceneName,
                        out _);
        }

        public static bool IsExactSallyOutScenario(
            Mission mission,
            BattleScenarioContextMessage scenarioContext)
        {
            return mission != null &&
                   SallyOutScenarioContract.IsValidatedScenario(
                       scenarioContext,
                       mission.SceneName,
                       out _);
        }

        public static bool IsExactFieldBattleScenario(
            Mission mission,
            BattleScenarioContextMessage scenarioContext)
        {
            return mission != null &&
                   ExactLandBattleScenarioContract.IsValidatedFieldBattleScenario(
                       scenarioContext,
                       mission.SceneName,
                       out _);
        }

        public static bool IsCommanderDeploymentScenario(
            Mission mission,
            BattleScenarioContextMessage scenarioContext)
        {
            return ExactCampaignSiegeAssaultWithDeploymentRuntime.IsExactSiegeWithDeploymentScenario(scenarioContext) ||
                   IsExactSallyOutScenario(mission, scenarioContext) ||
                   IsExactVillageBattleScenario(mission, scenarioContext) ||
                   IsExactFieldBattleScenario(mission, scenarioContext) ||
                   IsExactLandBattleScenario(mission, scenarioContext);
        }

        public static bool ShouldPreserveMountedFormationClasses(
            Mission mission,
            BattleScenarioContextMessage scenarioContext,
            BattleSideEnum side)
        {
            if (mission == null)
                return false;

            if (IsExactLandBattleScenario(mission, scenarioContext))
                return true;

            return SiegeAmbushScenarioContract.IsSiegeAmbushScenario(scenarioContext) &&
                   side != BattleSideEnum.None &&
                   ExactCampaignSiegeAssaultWithDeploymentRuntime
                       .ShouldDeploymentPlanSpawnWithHorses(
                           mission,
                           side);
        }

        public static bool IsDeploymentRuntimeActive(Mission mission)
        {
            if (ExactCampaignSiegeAssaultWithDeploymentRuntime.IsDeploymentRuntimeActive(mission))
                return true;

            if (ExactSallyOutCommanderDeploymentRuntime.IsDeploymentRuntimeActive(mission))
                return true;

            if (ExactVillageBattleCommanderDeploymentRuntime.IsDeploymentRuntimeActive(mission))
                return true;

            if (ExactFieldBattleCommanderDeploymentRuntime.IsDeploymentRuntimeActive(mission))
                return true;

            return ExactLandBattleCommanderDeploymentRuntime.IsDeploymentRuntimeActive(mission);
        }

        public static bool IsDeploymentPhaseBlockingBattleStart(Mission mission)
        {
            if (ExactCampaignSiegeAssaultWithDeploymentRuntime.IsDeploymentRuntimeActive(mission))
            {
                return ExactCampaignSiegeAssaultWithDeploymentRuntime
                    .IsDeploymentPhaseBlockingBattleStart(mission);
            }

            if (ExactSallyOutCommanderDeploymentRuntime.IsDeploymentRuntimeActive(mission))
            {
                return ExactSallyOutCommanderDeploymentRuntime
                    .IsDeploymentPhaseBlockingBattleStart(mission);
            }

            if (ExactVillageBattleCommanderDeploymentRuntime.IsDeploymentRuntimeActive(mission))
            {
                return ExactVillageBattleCommanderDeploymentRuntime
                    .IsDeploymentPhaseBlockingBattleStart(mission);
            }

            if (ExactFieldBattleCommanderDeploymentRuntime.IsDeploymentRuntimeActive(mission))
            {
                return ExactFieldBattleCommanderDeploymentRuntime
                    .IsDeploymentPhaseBlockingBattleStart(mission);
            }

            return ExactLandBattleCommanderDeploymentRuntime.IsDeploymentPhaseBlockingBattleStart(mission);
        }

        public static bool HasSideDeploymentFinished(
            Mission mission,
            BattleSideEnum side)
        {
            if (ExactCampaignSiegeAssaultWithDeploymentRuntime.IsDeploymentRuntimeActive(mission))
            {
                if (side == BattleSideEnum.None)
                    return false;

                EnsureSiegeDeploymentState(mission);
                lock (SiegeDeploymentSync)
                {
                    return ReferenceEquals(_siegeDeploymentMission, mission) &&
                           CompletedSiegeDeploymentSides.Contains(side);
                }
            }

            if (ExactSallyOutCommanderDeploymentRuntime.IsDeploymentRuntimeActive(mission))
            {
                return ExactSallyOutCommanderDeploymentRuntime.HasSideDeploymentFinished(
                    mission,
                    side);
            }

            if (ExactVillageBattleCommanderDeploymentRuntime.IsDeploymentRuntimeActive(mission))
            {
                return ExactVillageBattleCommanderDeploymentRuntime.HasSideDeploymentFinished(
                    mission,
                    side);
            }

            if (ExactFieldBattleCommanderDeploymentRuntime.IsDeploymentRuntimeActive(mission))
            {
                return ExactFieldBattleCommanderDeploymentRuntime.HasSideDeploymentFinished(
                    mission,
                    side);
            }

            return ExactLandBattleCommanderDeploymentRuntime.HasSideDeploymentFinished(
                mission,
                side);
        }

        public static bool TryAutoDeployDeploymentOnly(
            Mission mission,
            BattleSideEnum side,
            out string diagnostics)
        {
            if (ExactCampaignSiegeAssaultWithDeploymentRuntime.IsDeploymentRuntimeActive(mission))
            {
                return ExactCampaignSiegeAssaultWithDeploymentRuntime.TryAutoDeployDeploymentOnly(
                    mission,
                    side,
                    out diagnostics);
            }

            if (ExactSallyOutCommanderDeploymentRuntime.IsDeploymentRuntimeActive(mission))
            {
                return ExactSallyOutCommanderDeploymentRuntime.TryAutoDeploySide(
                    mission,
                    side,
                    out diagnostics);
            }

            if (ExactVillageBattleCommanderDeploymentRuntime.IsDeploymentRuntimeActive(mission))
            {
                return ExactVillageBattleCommanderDeploymentRuntime.TryAutoDeploySide(
                    mission,
                    side,
                    out diagnostics);
            }

            if (ExactFieldBattleCommanderDeploymentRuntime.IsDeploymentRuntimeActive(mission))
            {
                return ExactFieldBattleCommanderDeploymentRuntime.TryAutoDeploySide(
                    mission,
                    side,
                    out diagnostics);
            }

            return ExactLandBattleCommanderDeploymentRuntime.TryAutoDeploySide(
                mission,
                side,
                out diagnostics);
        }

        public static bool TryBeginManualFormationPlacement(
            Mission mission,
            BattleSideEnum side,
            out string diagnostics)
        {
            if (ExactCampaignSiegeAssaultWithDeploymentRuntime.IsDeploymentRuntimeActive(mission))
            {
                diagnostics = "native-siege-deployment-placement";
                return true;
            }

            if (ExactSallyOutCommanderDeploymentRuntime.IsDeploymentRuntimeActive(mission))
            {
                return ExactSallyOutCommanderDeploymentRuntime.TryBeginManualPlacement(
                    mission,
                    side,
                    out diagnostics);
            }

            if (ExactVillageBattleCommanderDeploymentRuntime.IsDeploymentRuntimeActive(mission))
            {
                return ExactVillageBattleCommanderDeploymentRuntime.TryBeginManualPlacement(
                    mission,
                    side,
                    out diagnostics);
            }

            if (ExactFieldBattleCommanderDeploymentRuntime.IsDeploymentRuntimeActive(mission))
            {
                return ExactFieldBattleCommanderDeploymentRuntime.TryBeginManualPlacement(
                    mission,
                    side,
                    out diagnostics);
            }

            return ExactLandBattleCommanderDeploymentRuntime.TryBeginManualPlacement(
                mission,
                side,
                out diagnostics);
        }

        public static bool TryBeginClientManualFormationPlacement(Mission mission, out string diagnostics)
        {
            if (IsCurrentExactSallyOutScenario(mission))
            {
                return ExactSallyOutCommanderDeploymentRuntime.TryBeginClientManualPlacement(
                    mission,
                    out diagnostics);
            }

            if (IsCurrentExactVillageBattleScenario(mission))
            {
                return ExactVillageBattleCommanderDeploymentRuntime.TryBeginClientManualPlacement(
                    mission,
                    out diagnostics);
            }

            if (IsCurrentExactFieldBattleScenario(mission))
            {
                return ExactFieldBattleCommanderDeploymentRuntime.TryBeginClientManualPlacement(
                    mission,
                    out diagnostics);
            }

            return ExactLandBattleCommanderDeploymentRuntime.TryBeginClientManualPlacement(
                mission,
                out diagnostics);
        }

        public static bool IsClientManualFormationPlacementActive(Mission mission)
        {
            return ExactSallyOutCommanderDeploymentRuntime.IsClientManualPlacementActive(mission) ||
                   ExactVillageBattleCommanderDeploymentRuntime.IsClientManualPlacementActive(mission) ||
                   ExactFieldBattleCommanderDeploymentRuntime.IsClientManualPlacementActive(mission) ||
                   ExactLandBattleCommanderDeploymentRuntime.IsClientManualPlacementActive(mission);
        }

        public static void EndManualFormationPlacement(Mission mission, string source)
        {
            ExactSallyOutCommanderDeploymentRuntime.EndManualPlacement(mission, source);
            ExactVillageBattleCommanderDeploymentRuntime.EndManualPlacement(mission, source);
            ExactFieldBattleCommanderDeploymentRuntime.EndManualPlacement(mission, source);
            ExactLandBattleCommanderDeploymentRuntime.EndManualPlacement(mission, source);
        }

        public static bool TryCompleteCommanderDeployment(
            Mission mission,
            BattleSideEnum side,
            out bool deploymentLifecycleFinished,
            out string diagnostics)
        {
            if (ExactCampaignSiegeAssaultWithDeploymentRuntime.IsDeploymentRuntimeActive(mission))
            {
                if (side == BattleSideEnum.None)
                {
                    deploymentLifecycleFinished = false;
                    diagnostics = "side-none";
                    return false;
                }

                EnsureSiegeDeploymentState(mission);
                List<BattleSideEnum> completedSides;
                bool bothSidesFinished;
                lock (SiegeDeploymentSync)
                {
                    if (!ReferenceEquals(_siegeDeploymentMission, mission))
                    {
                        deploymentLifecycleFinished = false;
                        diagnostics = "active-mission-mismatch";
                        return false;
                    }

                    if (_siegeDeploymentLifecycleFinished)
                    {
                        deploymentLifecycleFinished = true;
                        diagnostics = "deployment-already-finished";
                        return true;
                    }

                    CompletedSiegeDeploymentSides.Add(side);
                    completedSides = new List<BattleSideEnum>(CompletedSiegeDeploymentSides);
                    bothSidesFinished =
                        CompletedSiegeDeploymentSides.Contains(BattleSideEnum.Attacker) &&
                        CompletedSiegeDeploymentSides.Contains(BattleSideEnum.Defender);
                }

                if (!bothSidesFinished)
                {
                    deploymentLifecycleFinished = false;
                    diagnostics =
                        "side-deployment-finished" +
                        " Side=" + side +
                        " CompletedSides=[" + string.Join(",", completedSides) + "]" +
                        " LifecycleFinished=False";
                    return true;
                }

                bool completed =
                    ExactCampaignSiegeAssaultWithDeploymentRuntime
                        .TryForceAutoDeployAndFinishDeploymentPreservingSides(
                            mission,
                            completedSides,
                            out string finishDiagnostics);
                bool stillBlocking =
                    ExactCampaignSiegeAssaultWithDeploymentRuntime
                        .IsDeploymentPhaseBlockingBattleStart(mission);
                deploymentLifecycleFinished = completed && !stillBlocking;
                if (deploymentLifecycleFinished)
                    MarkSiegeDeploymentLifecycleFinished(mission);

                diagnostics =
                    "both-sides-deployment-finished" +
                    " Side=" + side +
                    " CompletedSides=[" + string.Join(",", completedSides) + "]" +
                    " Finished=" + completed +
                    " StillBlocking=" + stillBlocking +
                    " FinishDiagnostics={" + finishDiagnostics + "}";
                return completed;
            }

            if (ExactSallyOutCommanderDeploymentRuntime.IsDeploymentRuntimeActive(mission))
            {
                return ExactSallyOutCommanderDeploymentRuntime.TryCompleteSideDeployment(
                    mission,
                    side,
                    out deploymentLifecycleFinished,
                    out diagnostics);
            }

            if (ExactVillageBattleCommanderDeploymentRuntime.IsDeploymentRuntimeActive(mission))
            {
                return ExactVillageBattleCommanderDeploymentRuntime.TryCompleteSideDeployment(
                    mission,
                    side,
                    out deploymentLifecycleFinished,
                    out diagnostics);
            }

            if (ExactFieldBattleCommanderDeploymentRuntime.IsDeploymentRuntimeActive(mission))
            {
                return ExactFieldBattleCommanderDeploymentRuntime.TryCompleteSideDeployment(
                    mission,
                    side,
                    out deploymentLifecycleFinished,
                    out diagnostics);
            }

            return ExactLandBattleCommanderDeploymentRuntime.TryCompleteSideDeployment(
                mission,
                side,
                out deploymentLifecycleFinished,
                out diagnostics);
        }

        public static bool TryForceFinishForBattleStartRequest(
            Mission mission,
            IEnumerable<BattleSideEnum> activeCommanderSides,
            out string diagnostics)
        {
            if (ExactCampaignSiegeAssaultWithDeploymentRuntime.IsDeploymentRuntimeActive(mission))
            {
                EnsureSiegeDeploymentState(mission);
                List<BattleSideEnum> completedSides;
                lock (SiegeDeploymentSync)
                    completedSides = new List<BattleSideEnum>(CompletedSiegeDeploymentSides);

                var preservedSides = new HashSet<BattleSideEnum>(completedSides);
                var validatedActiveCommanderSides = new List<BattleSideEnum>();
                BattleScenarioContextMessage scenarioContext =
                    BattleSnapshotRuntimeState.GetScenarioContext() ??
                    BattleSnapshotRuntimeState.GetCurrent()?.ScenarioContext ??
                    BattleSnapshotRuntimeState.GetState()?.ScenarioContext;
                bool isDedicatedWallDeployment =
                    ExactCampaignSiegeAssaultWithDeploymentRuntime.ShouldUseDedicatedWallDeployment(mission);
                if (isDedicatedWallDeployment && activeCommanderSides != null)
                {
                    foreach (BattleSideEnum side in activeCommanderSides)
                    {
                        if (side != BattleSideEnum.None && !preservedSides.Contains(side))
                        {
                            diagnostics = "wall-deployment-awaiting-commander-ready Side=" + side;
                            return false;
                        }
                    }
                }
                if (SiegeAmbushScenarioContract.IsSiegeAmbushScenario(scenarioContext) &&
                    activeCommanderSides != null)
                {
                    foreach (BattleSideEnum activeCommanderSide in activeCommanderSides)
                    {
                        if (activeCommanderSide == BattleSideEnum.None ||
                            !preservedSides.Add(activeCommanderSide))
                        {
                            continue;
                        }

                        validatedActiveCommanderSides.Add(activeCommanderSide);
                    }
                }

                bool completed =
                    ExactCampaignSiegeAssaultWithDeploymentRuntime
                        .TryForceAutoDeployAndFinishDeploymentPreservingSides(
                            mission,
                            preservedSides,
                            out string finishDiagnostics);
                bool stillBlocking =
                    ExactCampaignSiegeAssaultWithDeploymentRuntime
                        .IsDeploymentPhaseBlockingBattleStart(mission);
                if (completed && !stillBlocking)
                    MarkSiegeDeploymentLifecycleFinished(mission);

                diagnostics =
                    "battle-start-authority-forced-finish" +
                    " ReadySides=[" + string.Join(",", completedSides) + "]" +
                    " ActiveCommanderSides=[" +
                    string.Join(",", validatedActiveCommanderSides) + "]" +
                    " PreservedSides=[" + string.Join(",", preservedSides) + "]" +
                    " Finished=" + completed +
                    " StillBlocking=" + stillBlocking +
                    " FinishDiagnostics={" + finishDiagnostics + "}";
                return completed && !stillBlocking;
            }

            if (ExactSallyOutCommanderDeploymentRuntime.IsDeploymentRuntimeActive(mission))
            {
                return ExactSallyOutCommanderDeploymentRuntime.TryForceAutoDeployBothSidesAndFinish(
                    mission,
                    out diagnostics);
            }

            if (ExactVillageBattleCommanderDeploymentRuntime.IsDeploymentRuntimeActive(mission))
            {
                return ExactVillageBattleCommanderDeploymentRuntime.TryForceAutoDeployBothSidesAndFinish(
                    mission,
                    out diagnostics);
            }

            if (ExactFieldBattleCommanderDeploymentRuntime.IsDeploymentRuntimeActive(mission))
            {
                return ExactFieldBattleCommanderDeploymentRuntime.TryForceAutoDeployBothSidesAndFinish(
                    mission,
                    out diagnostics);
            }

            if (ExactLandBattleCommanderDeploymentRuntime.IsDeploymentRuntimeActive(mission))
            {
                return ExactLandBattleCommanderDeploymentRuntime.TryForceAutoDeployBothSidesAndFinish(
                    mission,
                    out diagnostics);
            }

            diagnostics = "deployment-runtime-inactive";
            return false;
        }

        public static bool TryEnsureScenarioReadyBeforeBattleStart(
            Mission mission,
            out string diagnostics)
        {
            if (ExactCampaignSiegeAssaultWithDeploymentRuntime.IsDeploymentRuntimeActive(mission))
            {
                return ExactCampaignSiegeAssaultWithDeploymentRuntime
                    .TryEnsureAutoDeployedSiegeMachinesBeforeBattleStart(mission, out diagnostics);
            }

            diagnostics = "not-required-exact-land-battle";
            return true;
        }

        public static bool ShouldTreatAllowedPrebattleSelectableSourceAsReady(
            Mission mission,
            BattleSideEnum side,
            CoopBattlePhase currentPhase,
            string selectableSource)
        {
            if (ExactCampaignSiegeAssaultWithDeploymentRuntime.IsDeploymentRuntimeActive(mission))
            {
                return ExactCampaignSiegeAssaultWithDeploymentRuntime
                    .ShouldTreatAllowedPrebattleSelectableSourceAsReady(
                        mission,
                        side,
                        currentPhase,
                        selectableSource);
            }

            if (ExactSallyOutCommanderDeploymentRuntime.IsDeploymentRuntimeActive(mission))
            {
                return side != BattleSideEnum.None &&
                       currentPhase >= CoopBattlePhase.SideSelection &&
                       currentPhase < CoopBattlePhase.BattleActive &&
                       !string.IsNullOrWhiteSpace(selectableSource) &&
                       selectableSource.StartsWith("allowed-prebattle", System.StringComparison.OrdinalIgnoreCase);
            }

            if (ExactVillageBattleCommanderDeploymentRuntime.IsDeploymentRuntimeActive(mission))
            {
                return side != BattleSideEnum.None &&
                       currentPhase >= CoopBattlePhase.SideSelection &&
                       currentPhase < CoopBattlePhase.BattleActive &&
                       !string.IsNullOrWhiteSpace(selectableSource) &&
                       selectableSource.StartsWith("allowed-prebattle", System.StringComparison.OrdinalIgnoreCase);
            }

            if (ExactFieldBattleCommanderDeploymentRuntime.IsDeploymentRuntimeActive(mission))
            {
                return side != BattleSideEnum.None &&
                       currentPhase >= CoopBattlePhase.SideSelection &&
                       currentPhase < CoopBattlePhase.BattleActive &&
                       !string.IsNullOrWhiteSpace(selectableSource) &&
                       selectableSource.StartsWith("allowed-prebattle", System.StringComparison.OrdinalIgnoreCase);
            }

            return ExactLandBattleCommanderDeploymentRuntime.IsDeploymentRuntimeActive(mission) &&
                   side != BattleSideEnum.None &&
                   currentPhase >= CoopBattlePhase.SideSelection &&
                   currentPhase < CoopBattlePhase.BattleActive &&
                   !string.IsNullOrWhiteSpace(selectableSource) &&
                   selectableSource.StartsWith("allowed-prebattle", System.StringComparison.OrdinalIgnoreCase);
        }

        public static void ResetRuntimeState(Mission mission, string source)
        {
            lock (SiegeDeploymentSync)
            {
                if (mission == null ||
                    _siegeDeploymentMission == null ||
                    ReferenceEquals(_siegeDeploymentMission, mission))
                {
                    _siegeDeploymentMission = null;
                    _siegeDeploymentLifecycleFinished = false;
                    CompletedSiegeDeploymentSides.Clear();
                }
            }

            ExactSallyOutCommanderDeploymentRuntime.ResetRuntimeState(mission, source);
            ExactVillageBattleCommanderDeploymentRuntime.ResetRuntimeState(mission, source);
            ExactFieldBattleCommanderDeploymentRuntime.ResetRuntimeState(mission, source);
            ExactLandBattleCommanderDeploymentRuntime.ResetRuntimeState(mission, source);
        }

        private static bool IsCurrentExactVillageBattleScenario(Mission mission)
        {
            BattleScenarioContextMessage scenarioContext =
                BattleSnapshotRuntimeState.GetScenarioContext() ??
                BattleSnapshotRuntimeState.GetCurrent()?.ScenarioContext ??
                BattleSnapshotRuntimeState.GetState()?.ScenarioContext;
            return IsExactVillageBattleScenario(mission, scenarioContext);
        }

        private static bool IsCurrentExactSallyOutScenario(Mission mission)
        {
            BattleScenarioContextMessage scenarioContext =
                BattleSnapshotRuntimeState.GetScenarioContext() ??
                BattleSnapshotRuntimeState.GetCurrent()?.ScenarioContext ??
                BattleSnapshotRuntimeState.GetState()?.ScenarioContext;
            return IsExactSallyOutScenario(mission, scenarioContext);
        }

        private static bool IsCurrentExactFieldBattleScenario(Mission mission)
        {
            BattleScenarioContextMessage scenarioContext =
                BattleSnapshotRuntimeState.GetScenarioContext() ??
                BattleSnapshotRuntimeState.GetCurrent()?.ScenarioContext ??
                BattleSnapshotRuntimeState.GetState()?.ScenarioContext;
            return IsExactFieldBattleScenario(mission, scenarioContext);
        }

        private static void EnsureSiegeDeploymentState(Mission mission)
        {
            if (mission == null)
                return;

            bool nativeLifecycleFinished =
                !ExactCampaignSiegeAssaultWithDeploymentRuntime
                    .IsDeploymentPhaseBlockingBattleStart(mission);
            lock (SiegeDeploymentSync)
            {
                if (!ReferenceEquals(_siegeDeploymentMission, mission))
                {
                    _siegeDeploymentMission = mission;
                    _siegeDeploymentLifecycleFinished = false;
                    CompletedSiegeDeploymentSides.Clear();
                }

                if (!nativeLifecycleFinished)
                    return;

                _siegeDeploymentLifecycleFinished = true;
                CompletedSiegeDeploymentSides.Add(BattleSideEnum.Attacker);
                CompletedSiegeDeploymentSides.Add(BattleSideEnum.Defender);
            }
        }

        private static void MarkSiegeDeploymentLifecycleFinished(Mission mission)
        {
            lock (SiegeDeploymentSync)
            {
                if (!ReferenceEquals(_siegeDeploymentMission, mission))
                    return;

                _siegeDeploymentLifecycleFinished = true;
                CompletedSiegeDeploymentSides.Add(BattleSideEnum.Attacker);
                CompletedSiegeDeploymentSides.Add(BattleSideEnum.Defender);
            }
        }
    }
}
