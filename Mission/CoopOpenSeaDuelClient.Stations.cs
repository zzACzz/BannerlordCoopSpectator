#if !COOPSPECTATOR_DEDICATED
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using CoopSpectator.Infrastructure;
using CoopSpectator.Patches;
using HarmonyLib;
using NetworkMessages.FromServer;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace CoopSpectator.MissionBehaviors
{
    internal sealed partial class CoopOpenSeaDuelClient
    {
        // A null point records an early release until its matching clear arrives.
        private readonly Dictionary<int, StandingPoint> _pendingReplicaStationUsers = new Dictionary<int, StandingPoint>();
        private static bool _raidAttachmentAvailabilityInstalled;

        private void InstallRaidAttachmentAvailability()
        {
            if (!_isRaid || _raidAttachmentAvailabilityInstalled) return;
            Type point = _naval.GetType("NavalDLC.Missions.Objects.UsableMachines.ShipAttachmentPointMachine", true);
            var tick = AccessTools.DeclaredMethod(point, "OnTick", new[] { typeof(float) });
            if (tick?.ReturnType != typeof(void)) throw new MissingMethodException(point.FullName, "OnTick");
            const string id = "com.coopspectator.open-sea-raid-attachment-availability";
            var harmony = new Harmony(id);
            try
            {
                harmony.Patch(tick, transpiler: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(AdaptRaidAttachmentAvailability)));
                _raidAttachmentAvailabilityInstalled = true;
            }
            catch
            {
                harmony.UnpatchAll(id);
                throw;
            }
        }

        private static IEnumerable<CodeInstruction> AdaptRaidAttachmentAvailability(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var abandonmentChecks = code.Where(instruction => instruction.opcode == OpCodes.Callvirt &&
                instruction.operand is MethodInfo method && method.Name == "get_BeingAbandoned" &&
                method.DeclaringType?.FullName == "NavalDLC.Missions.Objects.MissionShip" && method.ReturnType == typeof(bool)).ToArray();
            var setDeactivated = AccessTools.DeclaredMethod(typeof(UsableMissionObject),
                nameof(UsableMissionObject.SetIsDeactivatedSynched), new[] { typeof(bool) }) ??
                throw new MissingMethodException(typeof(UsableMissionObject).FullName, nameof(UsableMissionObject.SetIsDeactivatedSynched));
            var deactivationCalls = code.Where(instruction => instruction.Calls(setDeactivated)).ToArray();
            var setDisabled = AccessTools.PropertySetter(typeof(UsableMissionObject), nameof(UsableMissionObject.IsDisabledForPlayers)) ??
                throw new MissingMemberException(typeof(UsableMissionObject).FullName, nameof(UsableMissionObject.IsDisabledForPlayers));
            var disableCalls = code.Where(instruction => instruction.Calls(setDisabled)).ToArray();
            if (abandonmentChecks.Length != 2 || deactivationCalls.Length != 1 || disableCalls.Length != 1)
                throw new InvalidOperationException("The native raid attachment availability calls differ.");
            int first = code.IndexOf(abandonmentChecks[0]);
            int deactivation = code.IndexOf(deactivationCalls[0]);
            if (first >= deactivation || deactivation >= code.IndexOf(abandonmentChecks[1]))
                throw new InvalidOperationException("The native raid attachment availability call order differs.");

            // Retain the native getter and pass its result plus its ship to the
            // presentation check. The later getter owns agent detachment and jump actions.
            var duplicateShip = new CodeInstruction(OpCodes.Dup);
            duplicateShip.labels.AddRange(abandonmentChecks[0].labels);
            duplicateShip.blocks.AddRange(abandonmentChecks[0].blocks);
            abandonmentChecks[0].labels.Clear();
            abandonmentChecks[0].blocks.Clear();
            code.Insert(first, duplicateShip);
            code.Insert(first + 2, new CodeInstruction(OpCodes.Call,
                AccessTools.DeclaredMethod(typeof(CoopOpenSeaDuelClient), nameof(RaidAttachmentAbandonedForAvailability))));
            int disable = code.IndexOf(disableCalls[0]);
            var loadMachine = new CodeInstruction(OpCodes.Ldarg_0);
            loadMachine.labels.AddRange(disableCalls[0].labels);
            loadMachine.blocks.AddRange(disableCalls[0].blocks);
            disableCalls[0].labels.Clear();
            disableCalls[0].blocks.Clear();
            code.Insert(disable, loadMachine);
            disableCalls[0].opcode = OpCodes.Call;
            disableCalls[0].operand = AccessTools.DeclaredMethod(typeof(CoopOpenSeaDuelClient),
                nameof(SetRaidReplicaAttachmentPlayerDisabled));
            return code;
        }

        private static bool RaidAttachmentAbandonedForAvailability(MissionObject root, bool abandoned)
        {
            if (abandoned) return true;
            var owner = Active;
            if (owner?._isRaid != true) return false;
            var ship = BoardingReplica(root);
            return ship?.VisualState?.RaidLanded == true && owner.LiveReplica(ship);
        }

        private static void SetRaidReplicaAttachmentPlayerDisabled(UsableMissionObject point, bool disabled, MissionObject machine)
        {
            var owner = Active;
            if (owner?._isRaid == true &&
                owner._controls.TryGetRaidAttachmentPoint(machine, out var root, out var pilot) &&
                ReferenceEquals(point, pilot))
            {
                var ship = BoardingReplica(root);
                if (owner.LiveReplica(ship) && ship.VisualState?.RaidJumpPointIds is int[] ids)
                    disabled = Array.BinarySearch(ids, point.Id.Id) < 0;
            }
            point.IsDisabledForPlayers = disabled;
        }

        private static void InstallReplicaClimbing(Harmony harmony)
        {
            CoopOpenSeaNativeControls.InstallClimbingLifecycle(harmony);
            harmony.Patch(AccessTools.DeclaredMethod(typeof(UsableMissionObject), nameof(UsableMissionObject.SetUserForClient)),
                prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(BeforeReplicaStationUse)),
                postfix: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(AfterReplicaStationUse)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(MissionNetworkComponent), "HandleServerEventUseObject"),
                prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(BeforeReplicaUseObject)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(MissionNetworkComponent), "HandleServerEventStopUsingObject"),
                prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(BeforeReplicaStopUsingObject)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(MissionNetworkComponent), "HandleServerEventClearAgentTargetFrame"),
                prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(BeforeReplicaClearStationTarget)));
        }

        private static bool BeforeReplicaUseObject(GameNetworkMessage __0)
        {
            var owner = Active;
            if (owner == null || owner.Mission.MissionEnded || !(__0 is UseObject use)) return true;
            owner._pendingReplicaStationUsers.Remove(use.AgentIndex);
            if (owner._pendingReplicaStationUsers.Count != 0)
            {
                foreach (var pending in owner._pendingReplicaStationUsers.Where(pair => pair.Value != null &&
                    pair.Value.Id == use.UsableGameObjectId).ToArray())
                    owner._pendingReplicaStationUsers.Remove(pending.Key);
            }
            if (!use.UsableGameObjectId.CreatedAtRuntime || !BattleMapSpawnHandoffPatch.HasDeferredClientCreateAgentPayload(use.AgentIndex) ||
                owner.Mission.FindAgentWithIndex(use.AgentIndex) != null ||
                !(Mission.MissionNetworkHelper.GetMissionObjectFromMissionObjectId(use.UsableGameObjectId) is StandingPoint point) ||
                !owner.OwnsReplicaStation(point)) return true;

            owner._pendingReplicaStationUsers.Add(use.AgentIndex, point);
            return false;
        }

        private static bool BeforeReplicaStopUsingObject(GameNetworkMessage __0)
        {
            var owner = Active;
            if (owner == null || owner.Mission.MissionEnded || !(__0 is StopUsingObject stop) ||
                !owner._pendingReplicaStationUsers.TryGetValue(stop.AgentIndex, out var point)) return true;
            if (owner.Mission.FindAgentWithIndex(stop.AgentIndex) != null ||
                !BattleMapSpawnHandoffPatch.HasDeferredClientCreateAgentPayload(stop.AgentIndex))
            {
                owner._pendingReplicaStationUsers.Remove(stop.AgentIndex);
                return true;
            }

            if (point == null || point.LockUserFrames || point.LockUserPositions)
                owner._pendingReplicaStationUsers[stop.AgentIndex] = null;
            else owner._pendingReplicaStationUsers.Remove(stop.AgentIndex);
            return false;
        }

        private static bool BeforeReplicaClearStationTarget(GameNetworkMessage __0)
        {
            var owner = Active;
            if (owner == null || owner.Mission.MissionEnded || !(__0 is ClearAgentTargetFrame clear) ||
                !owner._pendingReplicaStationUsers.TryGetValue(clear.AgentIndex, out var point) || point != null) return true;

            // Stop and clear are sent in that order by the native release. A
            // deferred seat never took effect locally, so it has no frame to clear.
            owner._pendingReplicaStationUsers.Remove(clear.AgentIndex);
            return owner.Mission.FindAgentWithIndex(clear.AgentIndex) != null ||
                !BattleMapSpawnHandoffPatch.HasDeferredClientCreateAgentPayload(clear.AgentIndex);
        }

        private bool OwnsReplicaStation(StandingPoint point) => ReplicaStations.TryGetValue(point, out var station) &&
            ReferenceEquals(station.Owner, this) && LiveReplica(station.Ship);

        private void ApplyPendingReplicaStationUsers()
        {
            if (_pendingReplicaStationUsers.Count == 0) return;
            if (!ReferenceEquals(Active, this) || Mission.MissionEnded)
            {
                _pendingReplicaStationUsers.Clear();
                return;
            }
            foreach (var pending in _pendingReplicaStationUsers.ToArray())
            {
                var point = pending.Value;
                var agent = Mission.FindAgentWithIndex(pending.Key);
                if (agent == null && (point == null || OwnsReplicaStation(point)) &&
                    BattleMapSpawnHandoffPatch.HasDeferredClientCreateAgentPayload(pending.Key))
                    continue;
                _pendingReplicaStationUsers.Remove(pending.Key);
                if (point != null && agent?.IsActive() == true && ReferenceEquals(agent.Mission, Mission) &&
                    agent.CurrentlyUsedGameObject == null && point.UserAgent == null && OwnsReplicaStation(point))
                    point.SetUserForClient(agent);
            }
        }

        private static void BeforeReplicaStationUse(UsableMissionObject __instance, out Agent __state) =>
            __state = __instance.UserAgent;

        private static void AfterReplicaStationUse(UsableMissionObject __instance, Agent userAgent, Agent __state)
        {
            var owner = Active;
            if (owner == null || userAgent?.IsActive() != true || !ReferenceEquals(userAgent.Mission, owner.Mission) ||
                !(__instance is StandingPoint point) || !ReplicaStations.TryGetValue(point, out var station) ||
                !ReferenceEquals(station.Owner, owner) || !owner.LiveReplica(station.Ship) ||
                !ReferenceEquals(userAgent.CurrentlyUsedGameObject, point)) return;

            // Native UseObject replication sets occupancy without running the
            // component's OnUse, which normally attaches a climber to the net.
            var machine = CoopOpenSeaNativeControls.PreparedClimbingMachine(point);
            if (machine != null) userAgent.SetForceAttachedEntity(machine.GameEntity);
            else if (!ReferenceEquals(userAgent, __state)) owner.PlaceReplicaBallistaGunner(station.Ship, point, userAgent);
        }

        private static void AfterReplicaStationPositionCheck(UsableMissionObject __instance, Agent agent, ref bool __result)
        {
            if (__result || !(__instance is StandingPoint point)) return;
            CoopOpenSeaDuelClient owner;
            ClientShip ship;
            if (ReplicaOarPoints.TryGetValue(point, out var oar))
            { owner = oar.Owner; ship = oar.Ship; }
            else if (ReplicaHelmPoints.TryGetValue(point, out var helm))
            { owner = helm.Owner; ship = helm.Ship; }
            else if (ReplicaStations.TryGetValue(point, out var station))
            { owner = station.Owner; ship = station.Ship; }
            else return;

            var mission = owner.Mission;
            if (mission == null || !ReferenceEquals(mission, Mission.Current) || mission.MissionEnded ||
                !ReferenceEquals(mission.GetMissionBehavior<CoopOpenSeaDuelClient>(), owner) ||
                !owner.LiveReplica(ship) || agent == null || !ReferenceEquals(agent.Mission, mission) ||
                !ReferenceEquals(point.UserAgent, agent) || !ReferenceEquals(agent.CurrentlyUsedGameObject, point)) return;

            // A replica's parent pose changes without an active simulated body.
            // The original entity dirty/body predicate can remain false for its
            // stationary child. Let the original station tick update its user
            // from the current world/custom seat frame, including rotation.
            // Occupancy, animation, release and the actual target setter remain
            // original; foreign points and free agents never enter this path.
            __result = true;
        }

        private sealed class ReplicaStation
        {
            internal CoopOpenSeaDuelClient Owner;
            internal ClientShip Ship;
        }

        private static readonly ConditionalWeakTable<StandingPoint, ReplicaStation> ReplicaStations =
            new ConditionalWeakTable<StandingPoint, ReplicaStation>();

        private void RegisterReplicaStations(ClientShip ship, List<MissionObject> boundObjects)
        {
            // Reuse the exact tree already validated and bound to the server's
            // complete object map. No extra native traversal or numeric-ID lookup
            // is needed during a station tick. Hooks and cut-loose points have
            // the same parent-motion dirty-flag limitation as oars and the helm.
            if (!LiveReplica(ship) || Array.IndexOf(_ships, ship) < 0 || ship.ObjectMap?.IsValid() != true ||
                ship.Root.Id != new MissionObjectId(ship.ObjectMap.RootId, true) ||
                boundObjects == null || boundObjects.Count != ship.ObjectMap.ObjectIds.Length ||
                !ReferenceEquals(boundObjects[0], ship.Root))
                throw new InvalidOperationException("Only a captured ship object tree can register replica stations.");

            // Complete every validation before publishing any station reference.
            for (int index = 0; index < boundObjects.Count; index++)
            {
                var item = boundObjects[index];
                if (item == null || item.Id != new MissionObjectId(ship.ObjectMap.ObjectIds[index], true))
                    throw new InvalidOperationException("A replica station tree differs from its bound object map.");
                if (item is StandingPoint point && ReplicaStations.TryGetValue(point, out var prior) &&
                    (!ReferenceEquals(prior.Owner, this) || !ReferenceEquals(prior.Ship, ship)))
                    throw new InvalidOperationException("A replica station is already registered to another ship.");
            }
            foreach (var item in boundObjects)
                if (item is StandingPoint point && !ReplicaStations.TryGetValue(point, out _))
                    ReplicaStations.Add(point, new ReplicaStation { Owner = this, Ship = ship });
        }
    }
}
#endif
