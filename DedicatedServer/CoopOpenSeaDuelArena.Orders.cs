using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using CoopSpectator.Infrastructure;
using CoopSpectator.MissionBehaviors;
using CoopSpectator.Network.Messages;
using HarmonyLib;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.DedicatedServer
{
    internal sealed partial class CoopOpenSeaDuelArena
    {
        private const string NavalControllerName = "NavalDLC.Missions.AI.TeamAI.NavalOrderController";
        private static readonly FieldInfo SelectedNavalFormations = AccessTools.Field(typeof(OrderController), "_selectedFormations");
        private static readonly FieldInfo NavalFormationPlayerOwner = AccessTools.Field(typeof(Formation), "_playerOwner");
        private static bool _navalOrderPatchInstalled;
        [ThreadStatic] private static CoopOpenSeaDuelArena _executingOrderArena;
        private OrderController _executingOrderController;
        private MethodInfo _isNavalCaptain;
        private bool _orderFailureLogged;

        private static void InstallNavalOrderPacketGuards(Harmony harmony)
        {
            // The stock packets do not identify the selected hulls. In an
            // owned naval mission the validated order message carries them.
            string[] handlers = {
                "ApplyOrder", "ApplySiegeWeaponOrder", "ApplyOrderWithPosition", "ApplyOrderWithFormation",
                "ApplyOrderWithFormationAndPercentage", "ApplyOrderWithFormationAndNumber", "ApplyOrderWithTwoPositions",
                "ApplyOrderWithGameEntity", "ApplyOrderWithAgent", "SelectAllFormations", "SelectAllSiegeWeapons",
                "ClearSelectedFormations", "SelectFormation", "SelectSiegeWeapon", "UnselectFormation", "UnselectSiegeWeapon"
            };
            var prefix = new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(AllowStockNavalOrderPacket)) { priority = Priority.First };
            foreach (string handler in handlers)
            {
                string name = "HandleClientEvent" + handler;
                var target = AccessTools.DeclaredMethod(typeof(MissionNetworkComponent), name) ??
                    throw new MissingMethodException(typeof(MissionNetworkComponent).FullName, name);
                harmony.Patch(target, prefix: prefix);
            }
        }

        private static bool AllowStockNavalOrderPacket(NetworkCommunicator __0, ref bool __result)
        {
            var arena = OwnedDeployment(Mission.Current);
            if (arena == null) return true;
            // Raid troops take the stock land orders. The stock handlers run
            // for the peer whose commander role this arena currently holds.
            if (arena.IsNativeRaid && arena.HoldsRaidOrderRole(__0)) return true;
            __result = true;
            return false;
        }

        private bool HoldsRaidOrderRole(NetworkCommunicator peer)
        {
            var state = PeerState(peer);
            var actor = ResolveSelectedNavalActor(peer);
            if (actor == null || state?.OrderRole == null || !_battleStarted || Mission.MissionEnded ||
                !OrderRoleMatches(state.OrderRole, actor, ResolveNavalOrderRole(actor, state.EntryId, out var indices), indices))
                return false;
            // The stock handlers look the sender's controller up by owner and
            // would otherwise create a captain's controller as a team general.
            CoopOpenSeaOrderRole.EnsureOwnedController(actor.Team, actor);
            return true;
        }

        private void PrepareNavalOrderExecution()
        {
            if (_isNavalCaptain != null) return;
            if (SelectedNavalFormations?.FieldType != typeof(MBList<Formation>) || NavalFormationPlayerOwner?.FieldType != typeof(Agent))
                throw new MissingFieldException("The audited naval order selection/owner contract differs.");
            var helper = _naval.GetType("NavalDLC.NavalDLCHelpers", true);
            _isNavalCaptain = AccessTools.Method(helper, "IsAgentCaptainOfFormationShip", new[] { typeof(Agent), typeof(Formation) }) ??
                throw new MissingMethodException(helper.FullName, "IsAgentCaptainOfFormationShip");
            if (!_navalOrderPatchInstalled)
            {
                var harmony = new Harmony("com.coopspectator.open-sea-order-owner");
                harmony.Patch(
                    AccessTools.Method(helper, "IsShipOrdersAvailable", Type.EmptyTypes) ??
                        throw new MissingMethodException(helper.FullName, "IsShipOrdersAvailable"),
                    prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(BeforeShipOrdersAvailable)));
                harmony.Patch(AccessTools.Method(_naval.GetType(NavalControllerName, true), "SetNavalFollowMeOrder", Type.EmptyTypes) ??
                    throw new MissingMethodException(NavalControllerName, "SetNavalFollowMeOrder"),
                    transpiler: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(AdaptNavalFollowOwner)));
                _navalOrderPatchInstalled = true;
            }
        }

        private static IEnumerable<CodeInstruction> AdaptNavalFollowOwner(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var calls = code.Where(i => i.Calls(AccessTools.PropertyGetter(typeof(Agent), nameof(Agent.Main)))).ToArray();
            if (calls.Length != 1) throw new InvalidOperationException("The original naval follow-owner call differs.");
            int index = code.IndexOf(calls[0]);
            calls[0].opcode = OpCodes.Ldarg_0;
            calls[0].operand = null;
            code.Insert(index + 1, new CodeInstruction(OpCodes.Call,
                AccessTools.Method(typeof(CoopOpenSeaDuelArena), nameof(CurrentNavalOrderOwner))));
            return code;
        }

        private static Agent CurrentNavalOrderOwner(OrderController controller)
        {
            var arena = _executingOrderArena;
            return GameNetwork.IsServer && controller != null && ReferenceEquals(arena?._executingOrderController, controller) &&
                ReferenceEquals(arena.Mission, Mission.Current) &&
                ReferenceEquals(Mission.Current?.GetMissionBehavior<CoopOpenSeaDuelArena>(), arena) ?
                arena._executingOrderController.Owner : Agent.Main;
        }

        // This helper normally reads Mission.PlayerTeam and Agent.Main. Keep
        // canonical campaign team identity, and substitute only the synchronous
        // authenticated command's team/owner. The original captain test remains.
        private static bool BeforeShipOrdersAvailable(ref bool __result)
        {
            var arena = _executingOrderArena;
            var controller = arena?._executingOrderController;
            if (!GameNetwork.IsServer || controller == null || !ReferenceEquals(arena.Mission, Mission.Current) ||
                !ReferenceEquals(Mission.Current?.GetMissionBehavior<CoopOpenSeaDuelArena>(), arena)) return true;
            __result = arena.Mission.IsNavalBattle && arena._ships != null &&
                !controller.SelectedFormations.Any(f => arena.IsNavalCaptain(controller.Owner, f));
            return false;
        }

        private bool IsNavalCaptain(Agent agent, Formation formation) =>
            (bool)_isNavalCaptain.Invoke(null, new object[] { agent, formation });

        internal bool ReceiveNavalOrder(NetworkCommunicator peer, CoopOpenSeaOrderMessage command)
        {
            var state = PeerState(peer);
            if (!GameNetwork.IsServer || Mission == null || Mission.MissionEnded || !ReferenceEquals(Mission, Mission.Current) || Mission.SceneName != Scene ||
                command?.IsValid() != true || command.OpeningId != Binding.OpeningId || state?.ReplicasReady != true ||
                command.Sequence <= state.LastOrderSequence) return false;
            bool reportDeployment = command.IsDeploymentManagement || (!_battleStarted && command.IsPlacement) ||
                command.Order == OrderType.LookAtDirection;
            bool Complete(CoopOpenSeaDeploymentStatus status, int available = 0)
            {
                if (reportDeployment)
                {
                    state.LastOrderSequence = command.Sequence;
                    SendDeploymentResult(peer, new CoopOpenSeaDeploymentResult(Binding.OpeningId, command.Sequence, status, available));
                }
                return status == CoopOpenSeaDeploymentStatus.Applied;
            }
            bool CompleteOperation(bool applied) => Complete(applied ? CoopOpenSeaDeploymentStatus.Applied :
                Failure != null ? CoopOpenSeaDeploymentStatus.Failed : CoopOpenSeaDeploymentStatus.Unavailable);

            var controlled = ResolveSelectedNavalActor(peer);
            if (controlled == null || controlled.Index != command.OwnerIndex) return false;
            int role = ResolveNavalOrderRole(controlled, state.EntryId, out var authorized);
            if (!OrderRoleMatches(state.OrderRole, controlled, role, authorized)) return Complete(CoopOpenSeaDeploymentStatus.Unavailable);
            var team = controlled.Team;
            var controller = team.PlayerOrderController;
            // Raid ships sail the stock landing plan and raid troops take stock
            // land orders. This message only assigns captains and crews.
            if (IsNativeRaid ? command.Kind != CoopOpenSeaOrderKind.DeploymentCaptain && !command.IsCrewTransfer &&
                    command.Kind != CoopOpenSeaOrderKind.DeploymentSetCrewLock
                : controller?.GetType() != _naval.GetType(NavalControllerName) || !ReferenceEquals(controller.Team, team))
                return Complete(CoopOpenSeaDeploymentStatus.Unavailable);
            var ships = command.Ships.Select(id => _fleet.FirstOrDefault(s => s.Root?.Id == id)).ToArray();
            var formations = ships.Select(CurrentShipFormation).ToArray();
            if (command.Kind == CoopOpenSeaOrderKind.DeploymentCaptain)
                return CompleteOperation(role == 1 && formations[0] != null && authorized.Contains(formations[0].Index) &&
                    ReceiveDeploymentCaptain(team, ships[0], formations[0], command));
            if (command.Kind == CoopOpenSeaOrderKind.DeploymentShip)
                return CompleteOperation(role == 1 && formations[0] != null && authorized.Contains(formations[0].Index) &&
                    CoopMissionNetworkBridge.TryResolveAuthorizedFormationIndices(Mission, team, state.EntryId,
                        out var available, out _) && available.Contains(command.DestinationFormation) &&
                    ReceiveDeploymentShip(state, controlled, ships[0], formations[0], available, command));
            if (command.Kind == CoopOpenSeaOrderKind.DeploymentReserveShip ||
                command.Kind == CoopOpenSeaOrderKind.DeploymentRestoreShip)
                return CompleteOperation(role == 1 &&
                    CoopMissionNetworkBridge.TryResolveAuthorizedFormationIndices(Mission, team, state.EntryId,
                        out var fleetSlots, out _) &&
                    ChangeDeploymentShipReserve(team, ships[0], authorized, fleetSlots,
                        command.Kind == CoopOpenSeaOrderKind.DeploymentRestoreShip));
            if (command.IsCrewTransfer)
            {
                if (role != 1 || formations[0] == null || !authorized.Contains(formations[0].Index))
                    return Complete(CoopOpenSeaDeploymentStatus.Unavailable);
                var status = ReceiveDeploymentCrew(state, team, ships[0], formations[0], authorized, command, out int free, controlled);
                return Complete(status, free);
            }
            if (command.IsCrewPool)
            {
                if (role != 1 || formations[0] == null || !authorized.Contains(formations[0].Index))
                    return Complete(CoopOpenSeaDeploymentStatus.Unavailable);
                var status = ReceiveDeploymentPool(team, ships[0], formations[0], authorized, command, out int free);
                return Complete(status, free);
            }
            if (command.Kind == CoopOpenSeaOrderKind.DeploymentReserveCrew ||
                command.Kind == CoopOpenSeaOrderKind.DeploymentReleaseCrew ||
                command.Kind == CoopOpenSeaOrderKind.DeploymentSetCrewLock ||
                command.Kind == CoopOpenSeaOrderKind.DeploymentAutoPlace)
            {
                if (role != 1 || formations[0] == null || !authorized.Contains(formations[0].Index))
                    return Complete(CoopOpenSeaDeploymentStatus.Unavailable);
                if (command.Kind == CoopOpenSeaOrderKind.DeploymentAutoPlace)
                    return CompleteOperation(TryAutoPlaceFleet(team, authorized));
                if (command.Kind == CoopOpenSeaOrderKind.DeploymentSetCrewLock)
                    return CompleteOperation(SetDeploymentCrewLock(team, ships[0], formations[0], command.TargetAgent == 1));
                return CompleteOperation(SetCrewReservation(team, ships[0], formations[0],
                    command.Kind == CoopOpenSeaOrderKind.DeploymentReserveCrew));
            }
            if (formations.Any(f => f == null || !ReferenceEquals(f.Team, team) || !authorized.Contains(f.Index) || f.CountOfUnits <= 0) ||
                formations.Distinct().Count() != formations.Length) return Complete(CoopOpenSeaDeploymentStatus.Unavailable);

            var targetShip = _fleet.FirstOrDefault(s => s.Root?.Id == command.TargetShip);
            var targetAgent = command.Kind == CoopOpenSeaOrderKind.Agent ?
                _active.Keys.FirstOrDefault(a => a.Index == command.TargetAgent && a.IsActive() &&
                    !_offFleetCrew.Contains(a) && ReferenceEquals(a.Team, team)) : null;
            Formation targetFormation = null;
            if (command.Kind == CoopOpenSeaOrderKind.Formation)
            {
                targetFormation = CurrentShipFormation(targetShip);
                if (targetFormation == null || ReferenceEquals(targetFormation.Team, team) || targetFormation.CountOfUnits <= 0) return false;
            }
            if (command.Kind == CoopOpenSeaOrderKind.Agent && targetAgent == null) return false;
            if (command.Kind == CoopOpenSeaOrderKind.Simple && command.Order == OrderType.FollowMe)
            {
                // Require a current admitted formation ship before invoking
                // stock FollowMe with the authenticated owner substitution.
                targetShip = _fleet.FirstOrDefault(s => ReferenceEquals(CurrentShipFormation(s), controlled.Formation) &&
                    controlled.Formation != null);
                var componentType = _naval.GetType("NavalDLC.Missions.AgentNavalComponent", true);
                var component = controlled.Components?.FirstOrDefault(c => componentType.IsInstanceOfType(c));
                if (targetShip == null || component == null ||
                    !ReferenceEquals(componentType.GetProperty("FormationShip").GetValue(component), targetShip.Root)) return false;
            }
            bool face = command.Order == OrderType.LookAtDirection;
            if (face && _battleStarted) return Complete(CoopOpenSeaDeploymentStatus.Unavailable);
            if (command.IsPlacement &&
                (Mission.Scene == null || !Mission.IsPositionInsideHardBoundaries(command.Position.AsVec2) ||
                (command.Kind == CoopOpenSeaOrderKind.TwoPositions && !Mission.IsPositionInsideHardBoundaries(command.SecondPosition.AsVec2))))
                return Complete(CoopOpenSeaDeploymentStatus.Unavailable);

            if (!_battleStarted && command.IsPlacement)
            {
                var position = command.Position.AsVec2;
                if (command.Kind == CoopOpenSeaOrderKind.TwoPositions)
                    position = (position + command.SecondPosition.AsVec2) * 0.5f;
                bool placed;
                try { placed = TryPlaceDeploymentShips(team, ships, position, face); }
                catch (Exception ex)
                {
                    Failure = "naval-deployment-placement-failed";
                    ModLogger.Error("CoopOpenSea: original ship placement failed.", ex);
                    return Complete(CoopOpenSeaDeploymentStatus.Failed);
                }
                return CompleteOperation(placed);
            }
            // Native ship movement commands may teleport while the deployment
            // controller is active. Only the validated placement path can move
            // hulls until H hands control back to the live battle.
            if (!_battleStarted && (command.Kind == CoopOpenSeaOrderKind.Formation ||
                (command.Kind == CoopOpenSeaOrderKind.Simple &&
                    (command.Order == OrderType.FollowMe || command.Order == OrderType.Advance ||
                        command.Order == OrderType.Charge || command.Order == OrderType.Retreat)))) return false;

            // Delegation is a property of the sender's own ship only.
            bool delegation = command.Order == OrderType.AIControlOn || command.Order == OrderType.AIControlOff;
            if (delegation && (!_battleStarted || command.Kind != CoopOpenSeaOrderKind.Simple || formations.Length != 1 ||
                !ReferenceEquals(controlled.Formation, formations[0]))) return false;

            PrepareNavalOrderExecution();
            if (formations.Length > 1 && formations.Any(f => IsNavalCaptain(controlled, f))) return false;
            var selection = SelectedNavalFormations.GetValue(controller) as MBList<Formation>;
            if (selection == null) return false;
            var previousSelection = selection.ToArray();
            var previousOwners = formations.Select(f => f.PlayerOwner).ToArray();
            var previousOwner = controller.Owner;
            var previousArena = _executingOrderArena;
            var previousController = _executingOrderController;
            // Consume before invoking the original code. Partial execution must
            // never be retried as the same command, including after an exception.
            state.LastOrderSequence = command.Sequence;
            try
            {
                controller.Owner = controlled;
                // PlayerOwner's setter also toggles formation AI. This is a
                // synchronous permission input, not a permanent possession
                // change: preserve the original command's AI decision when
                // restoring the managed owner, without invoking that setter.
                for (int i = 0; i < formations.Length; i++) NavalFormationPlayerOwner.SetValue(formations[i], controlled);
                selection.Clear();
                selection.AddRange(formations);
                _executingOrderArena = this;
                _executingOrderController = controller;
                ExecuteNavalOrder(controller, command, targetFormation, targetAgent);
                if (command.Order == OrderType.AIControlOn) DelegatePlayerShip(ships[0], formations[0]);
                return true;
            }
            catch (Exception ex)
            {
                if (!_orderFailureLogged)
                {
                    _orderFailureLogged = true;
                    ModLogger.Info("CoopOpenSea: original naval order failed; no retry. " + ex.GetType().Name);
                }
                return false;
            }
            finally
            {
                _executingOrderArena = previousArena;
                _executingOrderController = previousController;
                selection.Clear();
                selection.AddRange(previousSelection);
                for (int i = 0; i < formations.Length; i++) NavalFormationPlayerOwner.SetValue(formations[i], previousOwners[i]);
                controller.Owner = previousOwner;
            }
        }

        private void SendDeploymentResult(NetworkCommunicator peer, CoopOpenSeaDeploymentResult result)
        {
            if (!IsSynchronizedNavalPeer(peer)) return;
            GameNetwork.BeginModuleEventAsServer(peer);
            try { GameNetwork.WriteMessage(result); }
            finally { GameNetwork.EndModuleEventAsServer(); }
        }

        private void ExecuteNavalOrder(OrderController controller, CoopOpenSeaOrderMessage command,
            Formation targetFormation, Agent targetAgent)
        {
            switch (command.Kind)
            {
                case CoopOpenSeaOrderKind.Simple:
                    controller.SetOrder(command.Order);
                    break;
                case CoopOpenSeaOrderKind.Position:
                    controller.SetOrderWithPosition(command.Order, new WorldPosition(Mission.Scene, UIntPtr.Zero, command.Position, false));
                    break;
                case CoopOpenSeaOrderKind.TwoPositions:
                    controller.SetOrderWithTwoPositions(command.Order, new WorldPosition(Mission.Scene, UIntPtr.Zero, command.Position, false),
                        new WorldPosition(Mission.Scene, UIntPtr.Zero, command.SecondPosition, false));
                    break;
                case CoopOpenSeaOrderKind.Formation: controller.SetOrderWithFormation(command.Order, targetFormation); break;
                case CoopOpenSeaOrderKind.Agent: controller.SetOrderWithAgent(command.Order, targetAgent); break;
            }
        }
    }
}
