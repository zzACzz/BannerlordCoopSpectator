#if !COOPSPECTATOR_DEDICATED
using System;
using System.Linq;
using CoopSpectator.Infrastructure;
using CoopSpectator.Infrastructure.Automation;
using CoopSpectator.Network.Messages;
using HarmonyLib;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.MissionBehaviors
{
    internal sealed partial class CoopOpenSeaDuelClient
    {
        private bool _deploymentPresentationFinished;
        private bool _deploymentPresentationFailed;
        private Agent _fleetDeploymentConfirmedFor;

        internal bool IsFleetDeploymentPresented => !_isRaid && !_deploymentPresentationFailed && Mission.Mode == MissionMode.Deployment &&
            _orderAuthority?.Role == 1 && !ReferenceEquals(_fleetDeploymentConfirmedFor, Mission.MainAgent) &&
            CanManageDeploymentShips(Mission.PlayerTeam);

        internal bool TryFinishLocalFleetDeployment()
        {
            if (!IsFleetDeploymentPresented || !TryGetOrderAuthority(out var agent, out _)) return false;
            _fleetDeploymentConfirmedFor = agent;
            Mission.SetMissionMode(MissionMode.Battle, false);
            return true;
        }

        internal bool TryGetFleetDeploymentView(out Vec3 target, out Vec3 eye)
        {
            target = eye = Vec3.Zero;
            if (!IsFleetDeploymentPresented) return false;
            var fleet = _ships.Where(ship => ReferenceEquals(CurrentReplicaFormation(ship)?.Team, Mission.PlayerTeam)).ToArray();
            if (fleet.Length == 0) return false;

            foreach (var ship in fleet) target += ship.DisplayedFrame.origin;
            target /= fleet.Length;
            var heading = fleet[0].DisplayedFrame.rotation.f;
            heading.z = 0f;
            if (heading.Normalize() < 0.001f) heading = Vec3.Forward;
            var center = target;
            var radius = fleet.Max(ship => ship.DisplayedFrame.origin.Distance(center));
            eye = target - heading * MBMath.ClampFloat(radius + 12f, 22f, 54f) +
                Vec3.Up * MBMath.ClampFloat(radius * 1.7f + 22f, 38f, 69f);
            return true;
        }

        private void ApplyServerDeploymentState()
        {
            if (_deploymentPresentationFinished || _deploymentPresentationFailed || _fleetAssignmentFailed || !_readySent ||
                _orderAuthority == null || Mission.MissionEnded) return;
            try
            {
                if (_orderAuthority.Phase == CoopBattlePhase.Deployment)
                {
                    var team = Mission.PlayerTeam;
                    var peer = GameNetwork.MyPeer?.GetComponent<MissionPeer>();
                    var peerTeam = peer?.Team;
                    if (team != null && ReferenceEquals(team, peerTeam) &&
                        ((team.Side == BattleSideEnum.Attacker && ReferenceEquals(team, Mission.AttackerTeam)) ||
                         (team.Side == BattleSideEnum.Defender && ReferenceEquals(team, Mission.DefenderTeam))))
                    {
                        var actor = peer.ControlledAgent;
                        bool possessed = actor?.IsActive() == true && ReferenceEquals(actor, Mission.MainAgent) &&
                            ReferenceEquals(actor.Mission, Mission) && ReferenceEquals(actor.Team, team);
                        bool placeFleet = possessed && TryGetOrderAuthority(out _, out var authority) &&
                            authority.Role == 1 && CanManageDeploymentShips(team) &&
                            !ReferenceEquals(_fleetDeploymentConfirmedFor, actor);
                        // Keep possession throughout placement. Only the naval
                        // commander of a multi-ship side enters its free-camera UI.
                        Mission.SetMissionMode(!possessed || placeFleet ? MissionMode.Deployment : MissionMode.Battle, true);
                    }
                    return;
                }
                if (_orderAuthority.Phase != CoopBattlePhase.BattleActive) return;
                _deploymentPresentationFinished = true;
                // Invoke original presentation lifecycle once. The server owns
                // the deployment controller, AI and agent-stat/equipment rebuild.
                // Mission.OnAfterDeploymentFinished also reruns those stat models,
                // so the client dispatches only its behavior notifications.
                if (!Mission.IsDeploymentFinished)
                {
                    var finishDeployment = AccessTools.DeclaredMethod(typeof(Mission), "OnDeploymentFinished", Type.EmptyTypes)
                        ?? throw new MissingMethodException(typeof(Mission).FullName, "OnDeploymentFinished");
                    finishDeployment.Invoke(Mission, null);
                }
                foreach (var behavior in Mission.MissionBehaviors.AsEnumerable().Reverse().ToArray())
                    behavior.OnAfterDeploymentFinished();
                _controls.ShipsLogicType.GetMethod("SetDeploymentMode").Invoke(_shipsLogic, new object[] { false });
                Mission.SetMissionMode(MissionMode.Battle, false);
            }
            catch (Exception ex)
            {
                _deploymentPresentationFailed = true;
                ModLogger.Error("CoopOpenSea: authoritative deployment completion could not be presented.", ex);
            }
        }

        private static void InstallNavalStartTransport(Harmony harmony)
        {
            harmony.Patch(AccessTools.DeclaredMethod(typeof(CoopBattlePhaseBridgeFile), nameof(CoopBattlePhaseBridgeFile.WriteStartBattleRequest)),
                prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(BeforeNavalStartBattleRequest)));
        }

        // The land path keeps its local request file. An admitted naval client
        // sends the exact opening/actor/entry over its authenticated connection.
        private static bool BeforeNavalStartBattleRequest(ref bool __result)
        {
            var mission = Mission.Current;
            var owner = GameNetwork.IsClient ? mission?.GetMissionBehavior<CoopOpenSeaDuelClient>() : null;
            if (owner == null || !ReferenceEquals(owner.Mission, mission)) return true;
            __result = false;
            var peer = GameNetwork.MyPeer;
            var agent = peer?.GetComponent<MissionPeer>()?.ControlledAgent;
            if (!owner._readySent || owner._deploymentPresentationFailed || owner._fleetAssignmentFailed ||
                owner._orderAuthority?.Phase != CoopBattlePhase.Deployment ||
                peer?.IsSynchronized != true || agent?.IsActive() != true ||
                !ReferenceEquals(agent, mission.MainAgent) || !ReferenceEquals(agent.Mission, mission) ||
                CoopAutomationSpawnSmokeBridge.IsRequested) return false;
            var status = CoopBattleEntryStatusBridgeFile.ReadStatus();
            var campaignSide = MapSelectionSide(mission, agent.Team?.Side ?? BattleSideEnum.None);
            if (status?.CanStartBattle != true || !status.HasAgent || string.IsNullOrWhiteSpace(status.SelectedEntryId) ||
                campaignSide == BattleSideEnum.None ||
                !string.Equals(status.AssignedSide, campaignSide.ToString(), StringComparison.OrdinalIgnoreCase)) return false;
            GameNetwork.BeginModuleEventAsClient();
            GameNetwork.WriteMessage(new CoopOpenSeaStartBattle(owner._openingId, agent.Index, status.SelectedEntryId, agent.Team.Side));
            GameNetwork.EndModuleEventAsClient();
            __result = true;
            return false;
        }
    }
}
#endif
