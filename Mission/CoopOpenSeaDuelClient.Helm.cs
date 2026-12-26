#if !COOPSPECTATOR_DEDICATED
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using CoopSpectator.Infrastructure;
using HarmonyLib;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.MissionBehaviors
{
    internal sealed partial class CoopOpenSeaDuelClient
    {
        private sealed class ReplicaHelmState
        {
            internal readonly int Revision;
            internal readonly CoopOpenSeaHelmState Value;
            internal ReplicaHelmState(int revision, CoopOpenSeaHelmState value) { Revision = revision; Value = value; }
        }
        private sealed class ReplicaHelm
        {
            internal CoopOpenSeaDuelClient Owner;
            internal ClientShip Ship;
            internal volatile ReplicaHelmState Source;
            internal Agent Pilot, Actor, Held;
            internal int PilotRevision, ActorRevision;
            internal bool Observed;
        }
        private static readonly ConditionalWeakTable<UsableMachine, ReplicaHelm> ReplicaHelms =
            new ConditionalWeakTable<UsableMachine, ReplicaHelm>();
        private static readonly ConditionalWeakTable<StandingPoint, ReplicaHelm> ReplicaHelmPoints =
            new ConditionalWeakTable<StandingPoint, ReplicaHelm>();

        private void InstallReplicaHelms(Harmony harmony)
        {
            harmony.Patch(AccessTools.DeclaredMethod(_controls.HelmMachineType, "OnTick"),
                prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(BeforeReplicaHelmTick)),
                postfix: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(AfterReplicaHelmTick)),
                transpiler: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(AdaptReplicaHelmTick)));
            harmony.Patch(AccessTools.DeclaredMethod(_controls.HelmMachineType, "IsAttachedShipVacant"),
                prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(ReplicaHelmVacant)));
            harmony.Patch(AccessTools.DeclaredMethod(_controls.HelmMachineType, "OnShipCapturedByAgent"),
                prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(AllowReplicaHelmCapture)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(Agent), nameof(Agent.ObjectHasVacantPosition)),
                postfix: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(AllowReplicaStationHandoff)));
            foreach (string method in new[] { nameof(UsableMachine.GetValidVacantReachableStandingPointForAgent),
                nameof(UsableMachine.GetValidStandingPointForAgentWithoutDistanceCheck) })
                harmony.Patch(AccessTools.DeclaredMethod(typeof(UsableMachine), method, new[] { typeof(Agent) }),
                    transpiler: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(AdaptReplicaStationTargetSelection)));
            var focus = typeof(TaleWorlds.MountAndBlade.View.MissionViews.MissionMainAgentInteractionComponent);
            harmony.Patch(AccessTools.DeclaredMethod(focus, "SetCurrentFocusedObject",
                    new[] { typeof(IFocusable), typeof(IFocusable), typeof(sbyte), typeof(bool) }) ??
                    throw new MissingMethodException(focus.FullName, "SetCurrentFocusedObject"),
                prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(OfferReplicaHelmThroughHelmsman)));
            foreach (string method in new[] { "FocusTick", "FocusStateCheckTick" })
                harmony.Patch(AccessTools.DeclaredMethod(focus, method, Type.EmptyTypes) ??
                        throw new MissingMethodException(focus.FullName, method),
                    transpiler: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(AdaptReplicaStationVacancy)));
        }

        // The original focus ray stops on a friendly fighter when no usable object lies
        // behind him, so an AI helmsman standing at the helm hides it. When the original
        // rule would offer his pilot point to the local fighter anyway (same checks as its
        // station branch), focus the point instead of the helmsman.
        private static void OfferReplicaHelmThroughHelmsman(ref IFocusable focusedObject, ref IFocusable focusedMachine,
            ref sbyte focusedObjectBoneIndex, ref bool isInteractable)
        {
            if (!(focusedObject is Agent helmsman) || !GameNetwork.IsClient ||
                !(helmsman.CurrentlyUsedGameObject is StandingPoint point) ||
                !ReplicaHelmPoints.TryGetValue(point, out var helm)) return;
            var owner = helm.Owner;
            var mission = owner.Mission;
            var main = mission?.MainAgent;
            if (!ReferenceEquals(owner, Active) || mission == null || mission.MissionEnded || !owner.LiveReplica(helm.Ship) ||
                main?.IsActive() != true || ReferenceEquals(main, helmsman) || helmsman.MissionPeer != null) return;
            var machine = owner._controls.Helm(helm.Ship.Root);
            if (machine == null || machine.IsDisabled || machine.IsDeactivated || !point.IsFocusable ||
                !mission.IsMainAgentObjectInteractionEnabled || main.IsUsingGameObject || !main.IsAbleToUseMachine()) return;
            var offered = machine.GetValidVacantReachableStandingPointForAgent(main);
            if (!offered.IsValid || !ReferenceEquals(offered.GetFirstScriptOfType<UsableMissionObject>(), point) ||
                !main.ObjectHasVacantPosition(point) || !main.CanUseObject(point)) return;
            focusedObject = point;
            focusedMachine = machine;
            focusedObjectBoneIndex = -1;
            isInteractable = true;
        }

        private void RegisterReplicaHelm(ClientShip ship)
        {
            var machine = _controls.Helm(ship.Root);
            if (!machine.Id.CreatedAtRuntime || machine.Id.Id < 0 || machine.PilotStandingPoint == null ||
                ReplicaHelms.TryGetValue(machine, out _) || ReplicaHelmPoints.TryGetValue(machine.PilotStandingPoint, out _))
                throw new InvalidOperationException("The replica helm identity is unavailable or already registered.");
            var replica = new ReplicaHelm { Owner = this, Ship = ship };
            ReplicaHelms.Add(machine, replica);
            ReplicaHelmPoints.Add(machine.PilotStandingPoint, replica);
        }

        private static void AllowReplicaStationHandoff(Agent __instance, UsableMissionObject gameObject, ref bool __result)
        {
            // Client NPCs are not local AI, so the original HasAIUser check hides
            // an otherwise usable occupied station. Only expose the request here:
            // the original server handler and OnUse still validate and transfer it.
            if (__result || !GameNetwork.IsClient || !(gameObject is StandingPoint point)) return;
            CoopOpenSeaDuelClient owner;
            ClientShip ship;
            if (ReplicaHelmPoints.TryGetValue(point, out var helm)) { owner = helm.Owner; ship = helm.Ship; }
            else if (ReplicaStations.TryGetValue(point, out var station)) { owner = station.Owner; ship = station.Ship; }
            else return;
            var mission = owner.Mission;
            if (!ReferenceEquals(owner, Active) || mission.MissionEnded || !owner.LiveReplica(ship)) return;
            if (owner._controls.Ballista(ship.Root)?.StandingPoints.Contains(point) == true)
            {
                __result = owner.CanReplaceReplicaBallistaGunner(__instance, point);
                return;
            }
            // One rule for every other ship station: a friendly NPC yields its
            // place. The helm's per-player permission is the mirrored
            // IsDisabledForPlayers flag, set by BeforeReplicaHelmTick.
            var occupant = point.UserAgent;
            __result = CoopOpenSeaStationHandoff.Offers(
                __instance != null && ReferenceEquals(__instance, mission.MainAgent) && __instance.IsActive(),
                occupant?.IsActive() == true && ReferenceEquals(occupant.Mission, mission),
                ReferenceEquals(occupant, __instance), occupant?.MissionPeer != null,
                occupant?.Team != null && ReferenceEquals(occupant.Team, __instance?.Team), point.IsDisabledForPlayers);
        }

        private ReplicaHelm ValidateReplicaHelm(ClientShip ship, CoopOpenSeaShipVisualState state)
        {
            var machine = _controls.ValidateHelm(ship.Root, state);
            if (!ReplicaHelms.TryGetValue(machine, out var replica) || !ReferenceEquals(replica.Owner, this) ||
                !ReferenceEquals(replica.Ship, ship)) throw new InvalidOperationException("The helm belongs to another replica.");
            return replica;
        }

        // Off by default (CoopDebugConfig.NavalHelmTrace, naval_helm=1): every 2 s, each
        // condition the original focus code checks before it offers the use key on the
        // helm of the ship the local fighter belongs to. Reads state only.
        private float _nextHelmTrace;
        private void TraceHelmState()
        {
            var mission = Mission;
            if (mission == null || !GameNetwork.IsClient || mission.MissionEnded || mission.CurrentTime < _nextHelmTrace) return;
            _nextHelmTrace = mission.CurrentTime + 2f;
            _useKeyTraceOn = CoopDebugConfig.NavalHelmTrace;
            _gameVacancyTrace = _useKeyTraceOn;
            if (!_useKeyTraceOn) return;
            var agent = mission.MainAgent;
            if (agent?.IsActive() != true || agent.Formation == null) return;
            try
            {
                foreach (var ship in _ships)
                {
                    if (!LiveReplica(ship) || !ReferenceEquals(CurrentReplicaFormation(ship), agent.Formation)) continue;
                    var machine = _controls.Helm(ship.Root);
                    var point = machine?.PilotStandingPoint;
                    if (point == null) continue;
                    ReplicaHelms.TryGetValue(machine, out var replica);
                    var source = replica?.Source;
                    var user = point.UserAgent;
                    var entity = point.GameEntity.GlobalPosition;
                    var userFrame = point.GetUserFrameForAgent(agent).Origin;
                    float distanceSq = userFrame.AsVec2.DistanceSquared(agent.Position.AsVec2);
                    float height = (point.UseOwnPositionInsteadOfWorldPosition ? entity.z : userFrame.GetGroundVec3().z) - agent.Position.z;
                    var offset = user == null ? default : user.Position - entity;
                    var targetOffset = user == null ? default : user.GetTargetPosition() - entity.AsVec2;
                    var focus = mission.GetMissionBehavior<TaleWorlds.MountAndBlade.View.MissionViews.MissionMainAgentController>()?.InteractionComponent;
                    ModLogger.Info("CoopOpenSea: helm trace (client). Formation=" + agent.Formation.Index + " Prefab=" + ship.Prefab +
                        " Helm=" + point.Id.Id + " Agent=" + agent.Index + " Battle=" + (mission.Mode == TaleWorlds.Core.MissionMode.Battle) +
                        " Offered=" + machine.GetValidVacantReachableStandingPointForAgent(agent).IsValid +
                        " InteractionEnabled=" + mission.IsMainAgentObjectInteractionEnabled +
                        " MachineDisabled=" + machine.IsDisabled + " MachineDeactivated=" + machine.IsDeactivated +
                        " PointDeactivated=" + point.IsDeactivated + " DisabledForPlayers=" + point.IsDisabledForPlayers +
                        " Controller=" + typeof(StandingPoint).GetField("_validControllerType", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(point) +
                        " DisabledForAgent=" + point.IsDisabledForAgent(agent) + " UsableByAgent=" + point.IsUsableByAgent(agent) +
                        " AbleToUseMachine=" + agent.IsAbleToUseMachine() + " UsingObject=" + agent.IsUsingGameObject +
                        " User=" + (user?.Index ?? -1) + " UserActive=" + (user?.IsActive() == true) +
                        " UserIsPlayer=" + (user?.MissionPeer != null) + " UserSameTeam=" + (user != null && ReferenceEquals(user.Team, agent.Team)) +
                        " UserHoldsPoint=" + (user != null && ReferenceEquals(user.CurrentlyUsedGameObject, point)) +
                        " Replaceable=" + HasReplaceableStationUser(point, agent) + " Vacant=" + agent.ObjectHasVacantPosition(point) +
                        " DistanceSq=" + distanceSq.ToString("0.00") + " Reach=" + agent.CanReachAndUseObject(point, distanceSq) +
                        " Height=" + height.ToString("0.00") +
                        " UserOffset=" + (user == null ? "none" : offset.x.ToString("0.00") + "," + offset.y.ToString("0.00") + "," + offset.z.ToString("0.00")) +
                        " UserLocked=" + (user?.MovementLockedState.ToString() ?? "none") +
                        " UserTargetOffset=" + (user == null ? "none" : targetOffset.x.ToString("0.00") + "," + targetOffset.y.ToString("0.00")) +
                        " ServerRevision=" + (source?.Revision ?? -1) + " ServerActor=" + (source?.Value.Actor ?? -1) +
                        " ServerAllowed=" + (source?.Value.Allowed == true) + " ServerPilot=" + (source?.Value.Pilot ?? -1) +
                        " ServerVacant=" + (source?.Value.Vacant == true) + " ActorRevision=" + (replica?.ActorRevision ?? -1) +
                        " PilotRevision=" + (replica?.PilotRevision ?? -1) +
                        " Focus=" + (focus?.CurrentFocusedObject?.GetType().Name ?? "none") +
                        " FocusMachine=" + (focus?.CurrentFocusedMachine?.GetType().Name ?? "none"));
                }
            }
            catch (Exception exception)
            {
                ModLogger.Info("CoopOpenSea: helm trace (client) failed. " + exception.GetType().Name + ": " + exception.Message);
            }
        }

        // Off by default (the same switch, read every 2 s by TraceHelmState): one line per
        // press of the F key, with every condition the original use-key code
        // (MissionMainAgentInteractionComponent.FocusStateCheckTick) checks before it sends
        // the use request, and the screen's layers with their hold on the keyboard. At most
        // 40 lines a mission. Reads state only.
        private bool _useKeyTraceOn;
        private int _useKeyTraceLines;
        private void TraceUseKey()
        {
            var mission = Mission;
            if (!_useKeyTraceOn || _useKeyTraceLines >= 40 || mission == null || !GameNetwork.IsClient || mission.MissionEnded ||
                !TaleWorlds.InputSystem.Input.IsKeyPressed(TaleWorlds.InputSystem.InputKey.F)) return;
            _useKeyTraceLines++;
            try
            {
                var agent = mission.MainAgent;
                var controller = mission.GetMissionBehavior<TaleWorlds.MountAndBlade.View.MissionViews.MissionMainAgentController>();
                var screen = controller?.MissionScreen;
                var scene = screen?.SceneLayer;
                var interaction = controller?.InteractionComponent;
                object interactable = interaction?.GetType().GetField("_currentInteractableObject",
                    BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(interaction);
                object activated = controller?.GetType().GetField("_activated",
                    BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(controller);
                var focused = TaleWorlds.ScreenSystem.ScreenManager.FocusedLayer;
                string layers = screen == null ? "none" : string.Join(",", screen.Layers.Where(layer => layer != null).Select(layer =>
                    layer.Name + ":" + (layer.IsActive ? "on" : "off") + ":" + (layer.IsFocusLayer ? "focus" : "-") + ":" +
                    layer.InputRestrictions.InputUsageMask + ":" + (layer.Input?.IsKeysAllowed == true ? "keys" : "-")));
                ModLogger.Info("CoopOpenSea: use key trace (client). N=" + _useKeyTraceLines +
                    " Agent=" + (agent?.Index ?? -1) + " Side=" + (agent?.Team?.Side.ToString() ?? "none") +
                    " Mode=" + mission.Mode +
                    " SceneKeyPressed=" + (scene?.Input.IsGameKeyPressed(13).ToString() ?? "none") +
                    " SceneKeyDown=" + (scene?.Input.IsGameKeyDown(13).ToString() ?? "none") +
                    " SceneKeysAllowed=" + (scene?.Input.IsKeysAllowed.ToString() ?? "none") +
                    " SceneLayerActive=" + (scene?.IsActive.ToString() ?? "none") +
                    " FocusedLayer=" + (focused?.Name ?? "none") +
                    " OrderMenu=" + mission.IsOrderMenuOpen + " Radial=" + (screen?.IsRadialMenuActive.ToString() ?? "none") +
                    " ItemInteraction=" + mission.IsMainAgentItemInteractionEnabled +
                    " ObjectInteraction=" + mission.IsMainAgentObjectInteractionEnabled +
                    " ControllerDisabled=" + (controller?.IsDisabled.ToString() ?? "none") + " Activated=" + (activated ?? "unavailable") +
                    " AIControlled=" + (agent?.IsAIControlled.ToString() ?? "none") +
                    " Ghost=" + (screen?.IsCheatGhostMode.ToString() ?? "none") + " Photo=" + (screen?.IsPhotoModeEnabled.ToString() ?? "none") +
                    " Chat=" + (controller?.IsChatOpen.ToString() ?? "none") +
                    " Focus=" + (interaction?.CurrentFocusedObject?.GetType().Name ?? "none") +
                    " FocusMachine=" + (interaction?.CurrentFocusedMachine?.GetType().Name ?? "none") +
                    " Interactable=" + (interactable?.GetType().Name ?? "none") +
                    " UsingObject=" + (agent?.IsUsingGameObject.ToString() ?? "none") +
                    " AbleToUseMachine=" + (agent?.IsAbleToUseMachine().ToString() ?? "none") +
                    " Vacant=" + (agent != null && interactable is UsableMissionObject usable ? agent.ObjectHasVacantPosition(usable).ToString() : "none") +
                    " GameVacancyCalls=" + _gameVacancyCalls + " GameVacancyObject=" + _gameVacancyObject +
                    " GameVacancyStock=" + _gameVacancyStock + " GameVacancy=" + _gameVacancy +
                    " Layers=[" + layers + "]");
            }
            catch (Exception exception)
            {
                ModLogger.Info("CoopOpenSea: use key trace (client) failed. " + exception.GetType().Name + ": " + exception.Message);
            }
        }

        private static bool HasReplaceableStationUser(UsableMissionObject point, Agent agent)
        {
            bool replaceable = point.HasAIUser;
            AllowReplicaStationHandoff(agent, point, ref replaceable);
            return replaceable;
        }

        private static IEnumerable<CodeInstruction> AdaptReplicaStationTargetSelection(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var hasAIUser = AccessTools.PropertyGetter(typeof(UsableMissionObject), nameof(UsableMissionObject.HasAIUser));
            if (code.Count(instruction => instruction.Calls(hasAIUser)) != 1)
                throw new InvalidOperationException("The original player standing-point selection differs.");
            foreach (var instruction in code)
            {
                if (!instruction.Calls(hasAIUser)) { yield return instruction; continue; }
                // Retain the native disabled/reach/height/nearest-point algorithm.
                // Only the exact registered friendly station can supply the client
                // equivalent of a replaceable authoritative AI occupant.
                var actor = new CodeInstruction(OpCodes.Ldarg_1);
                actor.labels.AddRange(instruction.labels);
                actor.blocks.AddRange(instruction.blocks);
                yield return actor;
                yield return new CodeInstruction(OpCodes.Call,
                    AccessTools.DeclaredMethod(typeof(CoopOpenSeaDuelClient), nameof(HasReplaceableStationUser)));
            }
        }

        // The original focus step (which offers the use key) and use-key step (which
        // sends the use request) did not see the postfix on Agent.ObjectHasVacantPosition:
        // with an NPC at the helm the key was missing and no request left the client,
        // while the same call from the mod returned true (run of 2026-12-25). The method
        // is 17 bytes of IL, small enough to be compiled into its callers, where a patch
        // on it cannot reach. Give both steps the rule itself.
        private static bool ReplicaStationVacant(Agent agent, UsableMissionObject gameObject)
        {
            bool stock = agent.ObjectHasVacantPosition(gameObject);
            bool vacant = stock;
            AllowReplicaStationHandoff(agent, gameObject, ref vacant);
            if (_gameVacancyTrace)
            {
                _gameVacancyCalls++;
                _gameVacancyObject = gameObject.Id.Id;
                _gameVacancyStock = stock;
                _gameVacancy = vacant;
            }
            return vacant;
        }

        // The last answer the game's focus and use-key steps got, for the use key trace.
        private static bool _gameVacancyTrace, _gameVacancyStock, _gameVacancy;
        private static int _gameVacancyCalls, _gameVacancyObject = -1;

        private static IEnumerable<CodeInstruction> AdaptReplicaStationVacancy(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var vacant = AccessTools.DeclaredMethod(typeof(Agent), nameof(Agent.ObjectHasVacantPosition));
            if (code.Count(instruction => instruction.Calls(vacant)) != 1)
                throw new InvalidOperationException("The original station focus or use-key step differs.");
            foreach (var instruction in code)
            {
                // Same stack (agent, object) and result: only the callee changes.
                if (instruction.Calls(vacant))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.DeclaredMethod(typeof(CoopOpenSeaDuelClient), nameof(ReplicaStationVacant));
                }
                yield return instruction;
            }
        }

        private static bool BeforeReplicaHelmTick(UsableMachine __instance)
        {
            if (!ReplicaHelms.TryGetValue(__instance, out var replica)) return true;
            if (replica.Ship.Removed) return false;
            var source = replica.Source;
            var pilot = __instance.PilotAgent;
            var actor = replica.Owner.Mission.MainAgent;
            if (!replica.Observed || !ReferenceEquals(pilot, replica.Pilot))
            { replica.Pilot = pilot; replica.PilotRevision = source?.Revision ?? 0; }
            if (!replica.Observed || !ReferenceEquals(actor, replica.Actor))
            { replica.Actor = actor; replica.ActorRevision = source?.Revision ?? 0; }
            replica.Observed = true;
            if (source != null) replica.Owner._controls.MirrorHelmVisuals(replica.Ship.Root, source.Value);
            bool allowed = source != null && source.Revision > replica.ActorRevision && actor?.IsActive() == true &&
                source.Value.Actor == actor.Index && source.Value.Allowed;
            replica.Owner._controls.MirrorHelmPermission(__instance.PilotStandingPoint, allowed);
            HoldReplicaHelmsman(replica, __instance.PilotStandingPoint, pilot);
            return true;
        }

        // An AI helmsman seated when the crew spawns has no target frame on the server
        // (the original OnPilotAssignedDuringSpawn turns scripted movement off), so none is
        // synchronized. The client's own target is taken once, when the user is applied
        // during the first synchronization, and nothing refreshes it: he drifts away from
        // the helm he holds. Keep his target on the helm point and place him once per
        // occupancy, as for rowers and ballista gunners. Presentation only.
        private static void HoldReplicaHelmsman(ReplicaHelm replica, StandingPoint point, Agent pilot)
        {
            var mission = replica.Owner.Mission;
            if (pilot == null || point == null || pilot.MissionPeer != null || ReferenceEquals(pilot, mission.MainAgent) ||
                !pilot.IsActive() || !ReferenceEquals(pilot.Mission, mission) || !point.LockUserFrames ||
                !point.GameEntity.IsValid || !ReferenceEquals(pilot.CurrentlyUsedGameObject, point))
            {
                replica.Held = null;
                return;
            }
            var frame = point.GetUserFrameForAgent(pilot);
            var position = frame.Origin.GetVec3WithoutValidity();
            var direction = frame.Rotation.f;
            if (!FiniteShipVector(position) || !FiniteShipVector(direction)) return;
            var target = position.AsVec2;
            bool placed = ReferenceEquals(replica.Held, pilot);
            bool stale = pilot.MovementLockedState != AgentMovementLockedState.FrameLocked ||
                pilot.GetTargetPosition().DistanceSquared(target) > 0.0001f ||
                TaleWorlds.Library.Vec3.DotProduct(pilot.GetTargetDirection(), direction) < 0.9999f;
            if (!placed && CoopDebugConfig.NavalHelmTrace)
            {
                var targetOffset = pilot.GetTargetPosition() - target;
                var offset = pilot.Position - position;
                ModLogger.Info("CoopOpenSea: helmsman held at the helm (client). Helm=" + point.Id.Id + " Pilot=" + pilot.Index +
                    " Locked=" + pilot.MovementLockedState + " StaleTarget=" + stale +
                    " TargetOffset=" + targetOffset.x.ToString("0.00") + "," + targetOffset.y.ToString("0.00") +
                    " PositionOffset=" + offset.x.ToString("0.00") + "," + offset.y.ToString("0.00") + "," + offset.z.ToString("0.00"));
            }
            if (stale) pilot.SetTargetPositionAndDirection(in target, in direction);
            if (placed) return;
            replica.Held = pilot;
            if (pilot.Position.DistanceSquared(position) > 0.25f) pilot.TeleportToPosition(position);
        }

        private static bool ConfirmedHelmPilot(ReplicaHelm replica, Agent pilot) =>
            !replica.Ship.Removed && replica.Source != null && replica.Source.Revision > replica.PilotRevision &&
            replica.Source.Value.Pilot == (pilot?.Index ?? -1);

        private static void AfterReplicaHelmTick(UsableMachine __instance)
        {
            if (!ReplicaHelms.TryGetValue(__instance, out var replica) || replica.Ship.Removed) return;
            replica.Owner._controls.MirrorHelmTimer(__instance,
                ConfirmedHelmPilot(replica, __instance.PilotAgent) ? replica.Source.Value.Timer : -1f);
        }

        private static bool ReplicaHelmVacant(UsableMachine __instance, ref bool __result)
        {
            if (!ReplicaHelms.TryGetValue(__instance, out var replica)) return true;
            __result = !replica.Ship.Removed && replica.Source?.Value.Vacant == true;
            return false;
        }
        private static bool AllowReplicaHelmCapture(UsableMachine __instance) => !ReplicaHelms.TryGetValue(__instance, out _);
        private static Agent ReplicaHelmMain(UsableMachine machine) => ReplicaHelms.TryGetValue(machine, out _) ? null : Agent.Main;
        private static bool ReplicaHelmIsMain(Agent agent, UsableMachine machine) => !ReplicaHelms.TryGetValue(machine, out _) && agent.IsMainAgent;
        private static Agent ReplicaHelmPilot(UsableMachine machine)
        {
            var pilot = machine.PilotAgent;
            if (!ReplicaHelms.TryGetValue(machine, out var replica)) return pilot;
            // Keep base-machine and rudder presentation. During server capture,
            // native action replication owns the pilot's animation, not steering.
            return ConfirmedHelmPilot(replica, pilot) && replica.Source.Value.Timer <= 0f ? pilot : null;
        }
        private static void ReplicaHelmStop(Agent agent, bool successful, Agent.StopUsingGameObjectFlags flags, UsableMachine machine)
        {
            if (!ReplicaHelms.TryGetValue(machine, out _)) agent.StopUsingGameObject(successful, flags);
        }

        private static IEnumerable<CodeInstruction> AdaptReplicaHelmTick(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var replacements = new Dictionary<MethodInfo, (int Count, string Hook, bool Instance)> {
                [AccessTools.PropertyGetter(typeof(Agent), nameof(Agent.Main))] = (4, nameof(ReplicaHelmMain), true),
                [AccessTools.PropertyGetter(typeof(Agent), nameof(Agent.IsMainAgent))] = (1, nameof(ReplicaHelmIsMain), true),
                [AccessTools.PropertyGetter(typeof(UsableMachine), nameof(UsableMachine.PilotAgent))] = (27, nameof(ReplicaHelmPilot), false),
                [AccessTools.DeclaredMethod(typeof(Agent), nameof(Agent.StopUsingGameObject))] = (3, nameof(ReplicaHelmStop), true)
            };
            foreach (var pair in replacements)
                if (code.Count(i => i.Calls(pair.Key)) != pair.Value.Count)
                    throw new InvalidOperationException("The original helm presentation calls differ: " + pair.Key.Name);
            foreach (var instruction in code)
            {
                if (instruction.operand is MethodInfo method && replacements.TryGetValue(method, out var replacement) && instruction.Calls(method))
                {
                    if (replacement.Instance)
                    {
                        var instance = new CodeInstruction(OpCodes.Ldarg_0);
                        instance.labels.AddRange(instruction.labels); instruction.labels.Clear();
                        instance.blocks.AddRange(instruction.blocks); instruction.blocks.Clear();
                        yield return instance;
                    }
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.Method(typeof(CoopOpenSeaDuelClient), replacement.Hook);
                }
                yield return instruction;
            }
        }
    }
}
#endif
