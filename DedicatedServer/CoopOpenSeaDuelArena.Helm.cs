using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using CoopSpectator.Infrastructure;
using HarmonyLib;
using NetworkMessages.FromClient;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace CoopSpectator.DedicatedServer
{
    internal sealed partial class CoopOpenSeaDuelArena
    {
        private static CoopOpenSeaDuelArena OriginalHelmOwner(UsableMachine machine)
        {
            var arena = OwnedDeployment(Mission.Current);
            return arena?._controls != null && arena._fleet.Any(ship => ship.Root != null &&
                ReferenceEquals(arena._controls.Helm(ship.Root), machine)) ? arena : null;
        }

        private Agent RemoteHelmActor(NetworkCommunicator peer) => ResolveSelectedNavalActor(peer);

        private Agent ResolveSelectedNavalActor(NetworkCommunicator peer)
        {
            var selection = PeerState(peer);
            var actor = peer?.ControlledAgent;
            if (selection?.ReplicasReady != true || !IsSynchronizedNavalPeer(peer) ||
                Failure != null || _resultPublished || !_crewSpawned || Mission.MissionEnded ||
                actor?.IsActive() != true || !ReferenceEquals(actor.Mission, Mission))
                return null;
            var missionPeer = peer.GetComponent<MissionPeer>();
            return ReferenceEquals(actor.MissionPeer, missionPeer) && ReferenceEquals(missionPeer.ControlledAgent, actor) &&
                actor.Team != null && ReferenceEquals(actor.Team, missionPeer.Team) && actor.Team.Side == selection.Side &&
                _active.ContainsKey(actor) && _crewIdentities.TryGetValue(actor, out string entry) && entry == selection.EntryId ? actor : null;
        }

        private static bool AllowOriginalNavalStationUseRequest(NetworkCommunicator __0, GameNetworkMessage __1, ref bool __result)
        {
            var arena = OwnedDeployment(Mission.Current);
            var request = __1 as RequestUseObject;
            if (arena?._controls == null || request == null)
                return true;

            foreach (var ship in arena._fleet)
            {
                if (ship.Root == null) continue;
                var helm = arena._controls.Helm(ship.Root);
                if (request.UsableMissionObjectId == helm.Id || request.UsableMissionObjectId == helm.PilotStandingPoint.Id)
                {
                    var actor = arena.RemoteHelmActor(__0);
                    if (arena.CanUseHelm(ship, actor)) return true;
                    __result = true;
                    return false;
                }
                var ballista = arena._controls.Ballista(ship.Root);
                if (ballista?.PilotStandingPoint != null &&
                    (request.UsableMissionObjectId == ballista.Id || request.UsableMissionObjectId == ballista.PilotStandingPoint.Id))
                {
                    if (arena.CanManBallista(ship, ballista, arena.ResolveSelectedNavalActor(__0))) return true;
                    __result = true;
                    return false;
                }
            }
            return true;
        }

        private bool CanUseHelm(FleetShip ship, Agent actor)
        {
            if (IsNativeRaid || actor?.Formation == null || !ReferenceEquals(actor.Formation.Team, actor.Team) ||
                !IsLiveFleetShip(ship) || ship.Origin.HitPoints <= 0f) return false;
            var pilot = _controls.Helm(ship.Root).PilotAgent;
            if (pilot?.MissionPeer != null && !ReferenceEquals(pilot, actor)) return false;
            var formation = CurrentShipFormation(ship);
            if (ReferenceEquals(formation?.Team, actor.Team)) return CanPilotAssignedShip(ship, formation, actor);
            if (!_battleStarted) return false;
            var source = _fleet.SingleOrDefault(item => ReferenceEquals(CurrentShipFormation(item), actor.Formation));
            return source != null && _controls.CanTakeOver(source.Root, ship.Root);
        }

        private bool CanPilotAssignedShip(FleetShip ship, Formation formation, Agent actor)
        {
            var captain = GetDeploymentCommander(ship, formation);
            return captain == null || ReferenceEquals(captain, actor);
        }

        // Off by default (CoopDebugConfig.NavalHelmTrace, naval_helm=1): a line per ship
        // when the battle starts, then every 2 s the helm of the ship each player's fighter
        // belongs to, with the reason a request would be refused. Reads state only.
        private float _nextHelmTrace;
        private bool _helmTraceStarted;
        private void TraceHelmState(NetworkCommunicator[] peers)
        {
            if (Mission.CurrentTime < _nextHelmTrace) return;
            _nextHelmTrace = Mission.CurrentTime + 2f;
            if (!CoopDebugConfig.NavalHelmTrace) return;
            try
            {
                if (_battleStarted && !_helmTraceStarted)
                {
                    _helmTraceStarted = true;
                    foreach (var ship in _fleet)
                        if (IsLiveFleetShip(ship)) ModLogger.Info("CoopOpenSea: helm trace (server), battle start. " + DescribeHelm(ship));
                }
                foreach (var peer in peers)
                {
                    var actor = RemoteHelmActor(peer);
                    if (actor?.IsActive() != true || actor.Formation == null) continue;
                    var ship = _fleet.FirstOrDefault(item => IsLiveFleetShip(item) && ReferenceEquals(CurrentShipFormation(item), actor.Formation));
                    if (ship == null) continue;
                    ModLogger.Info("CoopOpenSea: helm trace (server). Actor=" + actor.Index + " Allowed=" + CanUseHelm(ship, actor) +
                        " Refusal=" + HelmRefusal(ship, actor) + " Delegated=" + ship.PlayerDelegated + " " + DescribeHelm(ship));
                }
            }
            catch (System.Exception exception)
            {
                ModLogger.Info("CoopOpenSea: helm trace (server) failed. " + exception.GetType().Name + ": " + exception.Message);
            }
        }

        private string DescribeHelm(FleetShip ship)
        {
            var formation = CurrentShipFormation(ship);
            var machine = _controls.Helm(ship.Root);
            var point = machine.PilotStandingPoint;
            var pilot = machine.PilotAgent;
            var offset = pilot == null ? default : pilot.Position - point.GameEntity.GlobalPosition;
            return "Ship=" + ship.Captured.Name + " Side=" + (formation?.Team?.Side.ToString() ?? "none") +
                " Formation=" + (formation?.Index ?? -1) + " Helm=" + point.Id.Id +
                " Pilot=" + (pilot?.Index ?? -1) + " PilotIsPlayer=" + HumanControlledCrew(pilot) +
                " PilotOffset=" + (pilot == null ? "none" : offset.x.ToString("0.00") + "," + offset.y.ToString("0.00") + "," + offset.z.ToString("0.00")) +
                " MovingTo=" + (point.MovingAgent?.Index ?? -1) +
                " FormationCaptain=" + (formation?.Captain?.Index ?? -1) +
                " PickedCaptain=" + (ship.DeploymentCommander?.Index ?? -1) +
                " PickedCaptainCounts=" + (GetDeploymentCommander(ship, formation) != null) +
                " PointDeactivated=" + point.IsDeactivated + " DisabledForPlayers=" + point.IsDisabledForPlayers +
                " MachineDisabled=" + machine.IsDisabled + " DisabledForAI=" + machine.IsDisabledForAI;
        }

        // The same order of checks as CanUseHelm, named.
        private string HelmRefusal(FleetShip ship, Agent actor)
        {
            if (IsNativeRaid) return "raid";
            if (actor?.Formation == null) return "no-formation";
            if (!ReferenceEquals(actor.Formation.Team, actor.Team)) return "formation-of-another-team";
            if (!IsLiveFleetShip(ship)) return "ship-not-live";
            if (ship.Origin.HitPoints <= 0f) return "ship-destroyed";
            var pilot = _controls.Helm(ship.Root).PilotAgent;
            if (pilot?.MissionPeer != null && !ReferenceEquals(pilot, actor)) return "another-player-at-the-helm";
            var formation = CurrentShipFormation(ship);
            if (ReferenceEquals(formation?.Team, actor.Team))
                return CanPilotAssignedShip(ship, formation, actor) ? "none" : "picked-captain-is-another-fighter";
            if (!_battleStarted) return "enemy-ship-before-battle";
            var source = _fleet.SingleOrDefault(item => ReferenceEquals(CurrentShipFormation(item), actor.Formation));
            return source != null && _controls.CanTakeOver(source.Root, ship.Root) ? "none" : "enemy-ship-not-capturable";
        }

        private void RefreshHelm(FleetShip ship)
        {
            if (!IsLiveFleetShip(ship)) return;
            var point = _controls.Helm(ship.Root).PilotStandingPoint;
            bool allowed = _navalPeers.Keys.Any(peer => CanUseHelm(ship, RemoteHelmActor(peer)));
            if (allowed) point.SetUsableByPlayerOrAI(); else point.SetUsableByAIOnly();
            point.IsDisabledForPlayers = !allowed;
        }

        private static Agent OriginalHelmMain(UsableMachine machine)
        {
            // The native Main queries in this tick update a global standing
            // point flag. The dedicated mission projects per-peer permission
            // after the tick and checks the requesting peer on interaction.
            return OriginalHelmOwner(machine) == null ? Agent.Main : null;
        }

        private static bool BeforeOriginalHelmTick(UsableMachine __instance)
        {
            var arena = OriginalHelmOwner(__instance);
            return arena == null || arena.IsLiveFleetShip(arena._fleet.Single(ship =>
                ship.Root != null && ReferenceEquals(arena._controls.Helm(ship.Root), __instance)));
        }

        private static bool OriginalHelmIsMain(Agent actor, UsableMachine machine)
        {
            var arena = OriginalHelmOwner(machine);
            if (arena == null) return actor.IsMainAgent;
            var ship = arena._fleet.Single(item => item.Root != null && ReferenceEquals(arena._controls.Helm(item.Root), machine));
            return arena._battleStarted && actor != null &&
                ReferenceEquals(actor, arena.RemoteHelmActor(actor.MissionPeer?.GetNetworkPeer())) && arena.CanUseHelm(ship, actor);
        }

        private static IEnumerable<CodeInstruction> AdaptOriginalHelmPlayer(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var main = AccessTools.PropertyGetter(typeof(Agent), nameof(Agent.Main));
            var isMain = AccessTools.PropertyGetter(typeof(Agent), nameof(Agent.IsMainAgent));
            if (code.Count(i => i.Calls(main)) != 4 || code.Count(i => i.Calls(isMain)) != 1)
                throw new System.InvalidOperationException("The original helm player queries differ.");
            foreach (var instruction in code)
            {
                if (instruction.Calls(main) || instruction.Calls(isMain))
                {
                    var instance = new CodeInstruction(OpCodes.Ldarg_0);
                    instance.labels.AddRange(instruction.labels); instruction.labels.Clear();
                    instance.blocks.AddRange(instruction.blocks); instruction.blocks.Clear();
                    yield return instance;
                    instruction.operand = AccessTools.Method(typeof(CoopOpenSeaDuelArena), instruction.Calls(main) ? nameof(OriginalHelmMain) : nameof(OriginalHelmIsMain));
                    instruction.opcode = OpCodes.Call;
                }
                yield return instruction;
            }
        }

        private static void AfterOriginalHelmTick(UsableMachine __instance)
        {
            var arena = OriginalHelmOwner(__instance);
            if (arena == null) return;
            var ship = arena._fleet.Single(item => item.Root != null && ReferenceEquals(arena._controls.Helm(item.Root), __instance));
            arena.RefreshHelm(ship);
        }
    }
}
