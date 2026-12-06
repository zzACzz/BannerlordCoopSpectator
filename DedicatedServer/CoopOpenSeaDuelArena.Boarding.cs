using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using CoopSpectator.Infrastructure;
using CoopSpectator.Network.Messages;
using HarmonyLib;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.DedicatedServer
{
    internal sealed partial class CoopOpenSeaDuelArena
    {
        private bool _boardingFailureLogged;
        private static bool _originalRaidLandingInstalled;
        private readonly Dictionary<StandingPoint, bool> _raidJumpPointAvailability = new Dictionary<StandingPoint, bool>();

        private void InstallOriginalRaidLanding()
        {
            _controls.PrepareRaidLandingCapture();
            if (_originalRaidLandingInstalled) return;

            var controllerTick = AccessTools.DeclaredMethod(_raidController.GetType(), "OnMissionTick", new[] { typeof(float) });
            var attachmentType = _naval.GetType("NavalDLC.Missions.Objects.UsableMachines.ShipAttachmentPointMachine", true);
            var attachmentTick = AccessTools.DeclaredMethod(attachmentType, "OnTick", new[] { typeof(float) });
            if (controllerTick?.ReturnType != typeof(void) || attachmentTick?.ReturnType != typeof(void))
                throw new MissingMethodException("The native raid landing tick is unavailable.");

            var harmony = new Harmony("com.coopspectator.open-sea-raid-landing");
            try
            {
                harmony.Patch(controllerTick, transpiler: new HarmonyMethod(
                    typeof(CoopOpenSeaDuelArena), nameof(AdaptOriginalRaidLanding)));
                harmony.Patch(attachmentTick, transpiler: new HarmonyMethod(
                    typeof(CoopOpenSeaDuelArena), nameof(AdaptOriginalRaidAttachmentPlayerGate)));
                _originalRaidLandingInstalled = true;
            }
            catch
            {
                harmony.UnpatchAll(harmony.Id);
                throw;
            }
        }

        private static IEnumerable<CodeInstruction> AdaptOriginalRaidLanding(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var calls = code.Where(instruction => instruction.opcode == OpCodes.Callvirt &&
                instruction.operand is MethodInfo method && method.Name == "PrepareForAbandonment" &&
                method.DeclaringType?.FullName == "NavalDLC.Missions.Objects.MissionShip" &&
                method.ReturnType == typeof(void) && method.GetParameters().Length == 0).ToArray();
            if (calls.Length != 1)
                throw new InvalidOperationException("The native raid landing call differs.");

            // Keep the exact native call and publish only after its shore-jump
            // selection event completes. Fire abandonment uses a different caller.
            var call = calls[0];
            int index = code.IndexOf(call);
            var duplicate = new CodeInstruction(OpCodes.Dup);
            duplicate.labels.AddRange(call.labels);
            duplicate.blocks.AddRange(call.blocks);
            call.labels.Clear();
            call.blocks.Clear();
            code.Insert(index, duplicate);
            code.Insert(index + 2, new CodeInstruction(OpCodes.Ldarg_0));
            code.Insert(index + 3, new CodeInstruction(OpCodes.Call,
                AccessTools.DeclaredMethod(typeof(CoopOpenSeaDuelArena), nameof(CaptureOriginalRaidLanding))));
            return code;
        }

        private static void CaptureOriginalRaidLanding(MissionObject root, MissionBehavior controller)
        {
            var arena = OwnedDeployment(controller?.Mission);
            if (arena == null || !arena.IsNativeRaid || !ReferenceEquals(arena._raidController, controller) ||
                !arena._battleStarted || arena.Failure != null || arena._resultPublished || arena.Mission.MissionEnded) return;
            var ship = arena._fleet.SingleOrDefault(item => ReferenceEquals(item.Root, root));
            if (!arena.IsLiveFleetShip(ship) || ship.RaidJumpPointIds != null) return;

            try
            {
                int[] selectedIds = arena._controls.CaptureRaidJumpPointIds(root, out var points);
                foreach (var point in points)
                {
                    bool canJump = Array.BinarySearch(selectedIds, point.Id.Id) >= 0;
                    arena._raidJumpPointAvailability.Add(point, canJump);
                    point.SetIsDisabledForPlayersSynched(!canJump);
                }
                ship.RaidJumpPointIds = selectedIds;
            }
            catch (Exception ex)
            {
                arena.Failure = "naval-raid-landing-points-failed";
                ModLogger.Error("CoopOpenSea: the authored raid jump points could not be captured.", ex);
            }
        }

        private static IEnumerable<CodeInstruction> AdaptOriginalRaidAttachmentPlayerGate(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var setter = AccessTools.PropertySetter(typeof(UsableMissionObject), nameof(UsableMissionObject.IsDisabledForPlayers));
            var calls = code.Where(instruction => instruction.Calls(setter)).ToArray();
            if (calls.Length != 1)
                throw new InvalidOperationException("The native raid attachment player gate differs.");
            calls[0].opcode = OpCodes.Call;
            calls[0].operand = AccessTools.DeclaredMethod(typeof(CoopOpenSeaDuelArena), nameof(SetRaidAttachmentPlayerGate));
            return code;
        }

        private static void SetRaidAttachmentPlayerGate(UsableMissionObject point, bool disabled)
        {
            var arena = OwnedDeployment(Mission.Current);
            if (arena?.IsNativeRaid == true && !arena.Mission.MissionEnded &&
                point is StandingPoint standing && arena._raidJumpPointAvailability.TryGetValue(standing, out bool canJump))
                disabled = !canJump;
            point.IsDisabledForPlayers = disabled;
        }

        internal bool ReceiveBoardingOrder(NetworkCommunicator peer, CoopOpenSeaBoardingOrder command)
        {
            var state = PeerState(peer);
            if (!GameNetwork.IsServer || Mission == null || !ReferenceEquals(Mission, Mission.Current) || Mission.MissionEnded ||
                !ReferenceEquals(Mission.GetMissionBehavior<CoopOpenSeaDuelArena>(), this) ||
                !_battleStarted || _resultPublished || Failure != null || command?.IsValid() != true ||
                command.OpeningId != Binding.OpeningId || state?.ReplicasReady != true ||
                command.Sequence <= state.LastBoardingSequence) return false;
            var actor = peer.ControlledAgent;
            var ship = FindPilotedShip(peer);
            if (ship == null || !IsLiveFleetShip(ship) || ship.Root.Id != command.Ship ||
                actor?.Index != command.Actor || !ReferenceEquals(actor.Mission, Mission)) return false;
            try
            {
                if (command.IsCutLoose)
                {
                    if (_controls.GetCutLooseState(ship.Root) != CoopOpenSeaCutLooseState.Ready) return false;
                    state.LastBoardingSequence = command.Sequence;
                    _controls.CutLoose(ship.Root);
                }
                else
                {
                    var target = command.Target.Id < 0 ? null : _fleet.FirstOrDefault(s => s.Root?.Id == command.Target);
                    if (command.Target.Id >= 0 && (target == null || !IsLiveFleetShip(target) ||
                        CurrentShipFormation(target)?.Team == null)) return false;
                    if (!_controls.CanRequestBoarding(ship.Root, target?.Root)) return false;
                    state.LastBoardingSequence = command.Sequence;
                    _controls.SetBoardingTarget(ship.Root, target?.Root);
                }
                return true;
            }
            catch (Exception ex)
            {
                if (!_boardingFailureLogged)
                {
                    _boardingFailureLogged = true;
                    ModLogger.Info("CoopOpenSea: original helm boarding order failed; no retry. " + ex.GetType().Name);
                }
                return false;
            }
        }
    }
}
