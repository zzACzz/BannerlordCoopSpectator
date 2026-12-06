#if !COOPSPECTATOR_DEDICATED
using System;
using System.Linq;
using CoopSpectator.Infrastructure;
using CoopSpectator.Network.Messages;
using HarmonyLib;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.MissionBehaviors
{
    internal sealed partial class CoopOpenSeaDuelClient
    {
        private int _boardingSequence;

        private void InstallBoardingPresentation(Harmony harmony)
        {
            harmony.Patch(AccessTools.DeclaredMethod(_controls.ShipType, "IsConnectionBlocked"),
                prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(ReplicaConnectionBlocked)));
            harmony.Patch(AccessTools.DeclaredMethod(_controls.ShipType, "IsConnectionPermanentlyBlocked"),
                prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(ReplicaConnectionPermanentlyBlocked)));
        }

        private static ClientShip BoardingReplica(MissionObject root)
        {
            var owner = Active;
            if (owner?.Mission == null || !ReferenceEquals(owner.Mission, Mission.Current) || owner.Mission.MissionEnded) return null;
            var ship = root == null ? null : owner.Find(root.Id);
            return ship != null && ReferenceEquals(ship.Root, root) ? ship : null;
        }

        private static bool ReplicaConnectionBlocked(MissionObject __instance, ref bool __result)
        {
            var ship = BoardingReplica(__instance);
            if (ship == null) return true;
            __result = !Active.LiveReplica(ship) || ship.VisualState?.Boarding == null || ship.VisualState.Boarding.Blocked;
            return false;
        }

        private static bool ReplicaConnectionPermanentlyBlocked(MissionObject __instance, ref bool __result)
        {
            var ship = BoardingReplica(__instance);
            if (ship == null) return true;
            __result = !Active.LiveReplica(ship) || ship.VisualState?.Boarding == null || ship.VisualState.Boarding.PermanentlyBlocked;
            return false;
        }

        private void ApplyBoardingPresentation(ClientShip ship)
        {
            var state = ship.VisualState?.Boarding;
            var target = state?.Target >= 0 ? _ships.FirstOrDefault(s => s.ObjectId == state.Target && LiveReplica(s)) : null;
            _controls.MirrorBoardingState(ship.Root, state, target?.Root);
        }

        internal CoopOpenSeaCutLooseState LocalCutLooseState() =>
            ConfirmedLocalShip()?.VisualState?.Boarding?.CutLoose ?? CoopOpenSeaCutLooseState.NoBridge;

        internal void CaptureBoardingOrder(object order, MissionObject target) => CaptureBoardingAction(order, target, false);

        internal void CaptureCutLoose(object order) => CaptureBoardingAction(order, null, true);

        private void CaptureBoardingAction(object order, MissionObject target, bool cutLoose)
        {
            if (!ReferenceEquals(Active, this) || Mission.MissionEnded) return;
            var ship = ConfirmedLocalShip();
            var peer = GameNetwork.MyPeer;
            if (ship == null || !_readySent || Mission.MissionEnded || !ReferenceEquals(Mission, Mission.Current) ||
                peer?.IsSynchronized != true || !ReferenceEquals(peer.ControlledAgent, Mission.MainAgent) ||
                !ReferenceEquals(order, _controls.Order(ship.Root)) || _boardingSequence == int.MaxValue) return;
            if (cutLoose && ship.VisualState?.Boarding?.CutLoose != CoopOpenSeaCutLooseState.Ready) return;
            var targetShip = target == null ? null : Find(target.Id);
            if (target != null && (targetShip == null || !LiveReplica(targetShip) ||
                !ReferenceEquals(targetShip.Root, target) || ReferenceEquals(ship, targetShip))) return;
            var command = new CoopOpenSeaBoardingOrder(_openingId, Mission.MainAgent.Index, ++_boardingSequence,
                ship.Root.Id, cutLoose ? ship.Root.Id : (target?.Id ?? new MissionObjectId(-1)));
            GameNetwork.BeginModuleEventAsClient();
            GameNetwork.WriteMessage(command);
            GameNetwork.EndModuleEventAsClient();
        }
    }
}
#endif
