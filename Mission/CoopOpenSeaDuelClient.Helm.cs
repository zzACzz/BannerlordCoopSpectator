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
            internal Agent Pilot, Actor;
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
            return true;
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
