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
        private sealed class ReplicaOarState
        {
            internal readonly int Revision;
            internal readonly CoopOpenSeaOarSeatState Seat;
            internal ReplicaOarState(int revision, CoopOpenSeaOarSeatState seat) { Revision = revision; Seat = seat; }
        }
        private sealed class ReplicaOar
        {
            internal CoopOpenSeaDuelClient Owner;
            internal ClientShip Ship;
            internal UsableMachine Machine;
            internal volatile ReplicaOarState Source;
            internal Agent ObservedPilot;
            internal int ObservedRevision;
            internal bool HasObservedPilot;
            internal int ObservedOccupancy, PlacedOccupancy;
            internal bool HasSeatedPose;
        }
        private static readonly ConditionalWeakTable<UsableMachine, ReplicaOar> ReplicaOars =
            new ConditionalWeakTable<UsableMachine, ReplicaOar>();
        private static readonly ConditionalWeakTable<StandingPoint, ReplicaOar> ReplicaOarPoints =
            new ConditionalWeakTable<StandingPoint, ReplicaOar>();

        private void InstallReplicaOars(Harmony harmony)
        {
            harmony.Patch(AccessTools.DeclaredMethod(typeof(UsableMissionObject), nameof(UsableMissionObject.HasUserPositionsChanged)),
                postfix: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(AfterReplicaStationPositionCheck)));
            harmony.Patch(AccessTools.DeclaredMethod(_controls.OarMachineType, "OnTickParallel2"),
                prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(BeforeReplicaOarTick)),
                transpiler: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(AdaptReplicaOarActions)));
            harmony.Patch(AccessTools.DeclaredMethod(_controls.OarMachineType, "RegisterRampEntityDisablingOar"),
                transpiler: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(AdaptReplicaOarActions)));
        }

        private void RegisterReplicaOars(ClientShip ship)
        {
            foreach (var machine in _controls.MannedOars(ship.Root))
            {
                if (!machine.Id.CreatedAtRuntime || machine.Id.Id < 0 || machine.PilotStandingPoint == null)
                    throw new InvalidOperationException("A replica oar has not received its authoritative identity.");
                if (ReplicaOars.TryGetValue(machine, out var previous))
                {
                    if (!ReferenceEquals(previous.Owner, this) || !ReferenceEquals(previous.Ship, ship))
                        throw new InvalidOperationException("The replica oar is already owned by another ship.");
                }
                else
                {
                    var replica = new ReplicaOar { Owner = this, Ship = ship, Machine = machine };
                    if (ReplicaOarPoints.TryGetValue(machine.PilotStandingPoint, out _))
                        throw new InvalidOperationException("The replica oar station is already registered.");
                    ReplicaOars.Add(machine, replica);
                    ReplicaOarPoints.Add(machine.PilotStandingPoint, replica);
                    ship.Oars.Add(replica);
                }
            }
        }

        private ReplicaOar[] ValidateReplicaOarState(ClientShip ship, CoopOpenSeaShipVisualState state) =>
            _controls.ValidateOarSeats(ship.Root, state).Select(machine =>
                ReplicaOars.TryGetValue(machine, out var replica) && ReferenceEquals(replica.Owner, this) &&
                ReferenceEquals(replica.Ship, ship) ? replica :
                throw new InvalidOperationException("The captured oar is not registered to its replica.")).ToArray();

        private static bool OwnsReplicaOar(UsableMachine machine) =>
            machine != null && ReplicaOars.TryGetValue(machine, out _);

        private static bool BeforeReplicaOarTick(UsableMachine __instance)
        {
            if (!ReplicaOars.TryGetValue(__instance, out var replica)) return true;
            if (replica.Ship.Removed) return false;
            var pilot = __instance.PilotAgent;
            var source = replica.Source;
            if (!replica.HasObservedPilot || !ReferenceEquals(replica.ObservedPilot, pilot))
            {
                replica.HasObservedPilot = true;
                replica.ObservedPilot = pilot;
                replica.ObservedRevision = source?.Revision ?? 0;
                replica.ObservedOccupancy++;
                return false;
            }
            // Native UseObject owns occupancy. Require a newer observation after
            // each local pilot-object change, even if an agent index was reused.
            if (source == null || source.Revision <= replica.ObservedRevision ||
                source.Seat.Pilot != (pilot?.Index ?? -1)) return false;
            replica.Owner._controls.MirrorOarSeat(__instance, pilot, source.Seat.Sitting);
            return true;
        }

        private void ApplyReplicaSeatPlacements(ClientShip ship)
        {
            // This runs on the mission thread after the hull frame is applied.
            // The original parallel station tick still owns ongoing XY targets.
            var mission = Mission;
            if (!GameNetwork.IsClient || mission == null || !ReferenceEquals(mission, Mission.Current) ||
                mission.MissionEnded || !ReferenceEquals(mission.GetMissionBehavior<CoopOpenSeaDuelClient>(), this) ||
                !LiveReplica(ship)) return;
            foreach (var replica in ship.Oars)
            {
                if (!ReferenceEquals(replica.Owner, this) || !ReferenceEquals(replica.Ship, ship)) continue;
                var source = replica.Source;
                var machine = replica.Machine;
                var point = machine?.PilotStandingPoint;
                var pilot = machine?.PilotAgent;
                if (source == null || !replica.HasObservedPilot || source.Revision <= replica.ObservedRevision ||
                    pilot == null || !ReferenceEquals(replica.ObservedPilot, pilot) || source.Seat.Pilot != pilot.Index ||
                    point == null || !point.GameEntity.IsValid || !ReferenceEquals(point.UserAgent, pilot) ||
                    !ReferenceEquals(pilot.CurrentlyUsedGameObject, point) || !ReferenceEquals(pilot.Mission, mission) ||
                    !pilot.IsActive() || !ReplicaOarPoints.TryGetValue(point, out var registered) ||
                    !ReferenceEquals(registered, replica)) continue;
                if (!source.Seat.Sitting)
                { replica.HasSeatedPose = false; continue; }
                if (replica.HasSeatedPose && replica.PlacedOccupancy == replica.ObservedOccupancy) continue;

                // Original initial assignment includes full XYZ animation displacement;
                // merely mirroring its seated flag skips that one-time placement.
                _controls.PlaceReplicaOarPilot(machine, pilot);
                replica.PlacedOccupancy = replica.ObservedOccupancy;
                replica.HasSeatedPose = true;
            }
        }

        private static IEnumerable<CodeInstruction> AdaptReplicaOarActions(
            IEnumerable<CodeInstruction> instructions, ILGenerator generator, MethodBase original)
        {
            var code = instructions.ToList();
            var calls = new Dictionary<MethodInfo, int>();
            void Admit(string name, int count) => calls.Add(AccessTools.DeclaredMethod(typeof(Agent), name), count);
            bool tick = original.Name == "OnTickParallel2";
            if (tick)
            {
                Admit("SetTargetPositionAndDirection", 3);
                Admit("SetScriptedFlags", 1);
                Admit("ClearTargetFrame", 2);
                Admit("StopUsingGameObjectMT", 3);
                Admit("SetActionChannel", 6);
            }
            else if (original.Name == "RegisterRampEntityDisablingOar") Admit("StopUsingGameObject", 2);
            else throw new InvalidOperationException("Unexpected original oar callback.");
            foreach (var pair in calls)
                if (code.Count(instruction => instruction.Calls(pair.Key)) != pair.Value)
                    throw new InvalidOperationException("Original oar action callsites differ: " + pair.Key.Name);

            int action = 0;
            foreach (var instruction in code)
            {
                if (!(instruction.operand is MethodInfo method) || !calls.ContainsKey(method) || !instruction.Calls(method) ||
                    (method.Name == "SetActionChannel" && ++action > 2))
                { yield return instruction; continue; }
                // The first two original action calls initiate/finish seating.
                // The remaining four row/idle animation calls stay original.
                if (instruction.blocks.Count != 0)
                    throw new InvalidOperationException("Unexpected exception boundary on an oar action.");
                var originalCall = generator.DefineLabel();
                var afterCall = generator.DefineLabel();
                var machine = new CodeInstruction(OpCodes.Ldarg_0);
                machine.labels.AddRange(instruction.labels); instruction.labels.Clear(); instruction.labels.Add(originalCall);
                yield return machine;
                yield return new CodeInstruction(OpCodes.Call, AccessTools.DeclaredMethod(typeof(CoopOpenSeaDuelClient), nameof(OwnsReplicaOar)));
                yield return new CodeInstruction(OpCodes.Brfalse, originalCall);
                for (int i = 0; i <= method.GetParameters().Length; i++) yield return new CodeInstruction(OpCodes.Pop);
                if (method.ReturnType == typeof(bool)) yield return new CodeInstruction(OpCodes.Ldc_I4_0);
                yield return new CodeInstruction(OpCodes.Br, afterCall);
                yield return instruction;
                var next = new CodeInstruction(OpCodes.Nop); next.labels.Add(afterCall); yield return next;
            }
        }
    }
}
#endif
