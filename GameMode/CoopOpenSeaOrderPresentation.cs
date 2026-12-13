#if !COOPSPECTATOR_DEDICATED
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using CoopSpectator.UI;
using HarmonyLib;
using TaleWorlds.Core;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View.MissionViews.Order;
using TaleWorlds.MountAndBlade.View.VisualOrders.OrderSets;
using TaleWorlds.MountAndBlade.ViewModelCollection.Order;
using TaleWorlds.MountAndBlade.ViewModelCollection.Order.Visual;
using TaleWorlds.MountAndBlade.ViewModelCollection.Order.Visual.Default.Orders.MovementOrders;

namespace CoopSpectator.GameMode
{
    internal static class CoopOpenSeaOrderPresentation
    {
        private const string OrderPresentationId = "com.coopspectator.open-sea-order-presentation";
        private static bool _orderPresentationInstalled;
        private static readonly FieldInfo PlacerController = AccessTools.DeclaredField(typeof(OrderTroopPlacer), "_orderController");

        internal static void Install()
        {
            if (_orderPresentationInstalled) return;
            if (PlacerController?.FieldType != typeof(OrderController))
                throw new MissingFieldException(typeof(OrderTroopPlacer).FullName, "_orderController");
            var item = CoopOpenSeaClientViews.ResolveLoadedType("NavalDLC.ViewModelCollection.Order.NavalOrderTroopItemVM, NavalDLC.ViewModelCollection");
            var target = CoopOpenSeaClientViews.ResolveLoadedType("NavalDLC.View.MissionViews.NavalShipTargetSelectionHandler, NavalDLC.View");
            var placer = CoopOpenSeaClientViews.ResolveLoadedType("NavalDLC.View.MissionViews.Order.NavalOrderTroopPlacer, NavalDLC.View");
            var ui = CoopOpenSeaClientViews.ResolveLoadedType("TaleWorlds.MountAndBlade.GauntletUI.Mission.Singleplayer.MissionGauntletSingleplayerOrderUIHandler, TaleWorlds.MountAndBlade.GauntletUI");
            var troopOrders = CoopOpenSeaClientViews.ResolveLoadedType("NavalDLC.View.VisualOrders.NavalTroopVisualOrderProvider, NavalDLC.View");
            var shipOrders = CoopOpenSeaClientViews.ResolveLoadedType("NavalDLC.View.VisualOrders.NavalShipVisualOrderProvider, NavalDLC.View");
            var harmony = new Harmony(OrderPresentationId);
            try
            {
                Patch(item, "UpdateVisuals", nameof(RouteFormationShip));
                Patch(target, "OnPreDisplayMissionTick", nameof(RouteEnemyShips));
                Patch(placer, "CanUpdate", nameof(RoutePlacerShips));
                Patch(ui, "SetLayerEnabled", nameof(RouteOrderSlowdown));
                harmony.Patch(AccessTools.DeclaredMethod(troopOrders, "GetOrders") ??
                    throw new MissingMethodException(troopOrders.FullName, "GetOrders"),
                    postfix: new HarmonyMethod(typeof(CoopOpenSeaOrderPresentation), nameof(GroupNavalTroopOrders)));
                harmony.Patch(AccessTools.DeclaredMethod(shipOrders, "GetOrders") ??
                    throw new MissingMethodException(shipOrders.FullName, "GetOrders"),
                    postfix: new HarmonyMethod(typeof(CoopOpenSeaOrderPresentation), nameof(AddNavalShipFacing)));
                harmony.Patch(AccessTools.DeclaredMethod(typeof(MissionOrderVM), "OnOrderShownToggle") ??
                    throw new MissingMethodException(typeof(MissionOrderVM).FullName, "OnOrderShownToggle"),
                    postfix: new HarmonyMethod(typeof(CoopOpenSeaOrderPresentation), nameof(ShowDeploymentShipList)));
                _orderPresentationInstalled = true;
            }
            catch
            {
                harmony.UnpatchAll(OrderPresentationId);
                throw;
            }
            // An optional presentation contract: a changed stock raid menu
            // keeps its land orders without the two additions below.
            try
            {
                var raidOrders = CoopOpenSeaClientViews.ResolveLoadedType("NavalDLC.View.VisualOrders.NavalRaidVisualOrderProvider, NavalDLC.View");
                harmony.Patch(AccessTools.DeclaredMethod(raidOrders, "GetOrders") ??
                    throw new MissingMethodException(raidOrders.FullName, "GetOrders"),
                    postfix: new HarmonyMethod(typeof(CoopOpenSeaOrderPresentation), nameof(ShowRaidDeploymentOrders)),
                    transpiler: new HarmonyMethod(typeof(CoopOpenSeaOrderPresentation), nameof(ShowRaidDelegateCommand)));
                harmony.Patch(AccessTools.DeclaredMethod(placer, "CanGiveMovementOrder") ??
                    throw new MissingMethodException(placer.FullName, "CanGiveMovementOrder"),
                    postfix: new HarmonyMethod(typeof(CoopOpenSeaOrderPresentation), nameof(HoldRaidDeploymentMovement)));
            }
            catch (Exception ex)
            {
                Infrastructure.ModLogger.Error("CoopOpenSea: the raid order menu additions are unavailable.", ex);
            }

            void Patch(Type type, string name, string adapter) => harmony.Patch(
                AccessTools.DeclaredMethod(type, name) ?? throw new MissingMethodException(type.FullName, name),
                transpiler: new HarmonyMethod(typeof(CoopOpenSeaOrderPresentation), adapter));
        }

        // Keep the original lookup/visual algorithm. Only its campaign-relative
        // side constant is inappropriate when a network player chooses either side.
        private static IEnumerable<CodeInstruction> RouteFormationShip(IEnumerable<CodeInstruction> instructions) =>
            RouteShipSide(instructions, "GetShip", 5, 0, nameof(FormationShipSide),
                new[] { OpCodes.Ldarg_0, OpCodes.Ldfld, OpCodes.Ldfld, OpCodes.Ldloca_S });

        private static IEnumerable<CodeInstruction> RouteEnemyShips(IEnumerable<CodeInstruction> instructions) =>
            RouteShipSide(instructions, "FillTeamShips", 3, 2, nameof(EnemyShipSide),
                new[] { OpCodes.Ldarg_0, OpCodes.Ldfld });

        private static IEnumerable<CodeInstruction> RoutePlacerShips(IEnumerable<CodeInstruction> instructions) =>
            RouteShipSide(instructions, "GetNumTeamShips", 1, 0, nameof(PlacerShipSide), Array.Empty<OpCode>());

        private static IEnumerable<CodeInstruction> RouteShipSide(IEnumerable<CodeInstruction> instructions,
            string lookup, int offset, int expected, string helper, OpCode[] argumentShape)
        {
            var code = instructions.ToList();
            var calls = Enumerable.Range(0, code.Count)
                .Where(index => (code[index].opcode == OpCodes.Call || code[index].opcode == OpCodes.Callvirt) &&
                    code[index].operand is MethodInfo method && method.Name == lookup &&
                    method.DeclaringType.FullName == "NavalDLC.Missions.MissionLogics.NavalShipsLogic" &&
                    method.GetParameters().FirstOrDefault()?.ParameterType == typeof(TeamSideEnum)).ToArray();
            if (calls.Length != 1 || calls[0] < offset)
                throw new InvalidOperationException("The audited naval presentation lookup differs: " + lookup);
            int constant = calls[0] - offset;
            if (!code[constant].LoadsConstant(expected) || argumentShape.Length != offset - 1 ||
                argumentShape.Where((op, index) => code[constant + index + 1].opcode != op).Any())
                throw new InvalidOperationException("The audited naval presentation side argument differs: " + lookup);
            var adapter = AccessTools.DeclaredMethod(typeof(CoopOpenSeaOrderPresentation), helper);
            for (int i = 0; i < code.Count; i++)
            {
                // Keep branch labels/exception boundaries on the original
                // constant: branches to it must also execute the adapter.
                yield return code[i];
                if (i == constant)
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Call, adapter);
                }
            }
        }

        private static bool IsOwnedCombatTeam(Team team, Mission mission) =>
            team != null && ReferenceEquals(team.Mission, mission) &&
            (ReferenceEquals(team, mission.AttackerTeam) || ReferenceEquals(team, mission.DefenderTeam));

        private static bool OwnsOrderPresentation(MissionBehavior view) => CoopOpenSeaClientViews.Owns(view) &&
            ReferenceEquals(view.Mission.GetMissionBehavior<MissionBehaviors.CoopOpenSeaDuelClient>().Mission, view.Mission);

        private static TeamSideEnum FormationShipSide(TeamSideEnum original, OrderTroopItemVM item)
        {
            var team = item?.Formation?.Team;
            var mission = team?.Mission;
            var owner = mission?.GetMissionBehavior<MissionBehaviors.CoopOpenSeaDuelClient>();
            return OwnsOrderPresentation(owner) && IsOwnedCombatTeam(team, mission) ? team.TeamSide : original;
        }

        private static TeamSideEnum EnemyShipSide(TeamSideEnum original, MissionBehavior view)
        {
            if (!OwnsOrderPresentation(view)) return original;
            var mission = view.Mission;
            var team = mission.PlayerEnemyTeam;
            return IsOwnedCombatTeam(mission.PlayerTeam, mission) && IsOwnedCombatTeam(team, mission)
                ? team.TeamSide : original;
        }

        private static TeamSideEnum PlacerShipSide(TeamSideEnum original, OrderTroopPlacer placer)
        {
            if (!OwnsOrderPresentation(placer)) return original;
            var controller = (OrderController)PlacerController.GetValue(placer) ?? placer.Mission.PlayerTeam?.PlayerOrderController;
            var team = controller?.Team;
            return IsOwnedCombatTeam(team, placer.Mission) ? team.TeamSide : original;
        }

        private static IEnumerable<CodeInstruction> RouteOrderSlowdown(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var getter = AccessTools.PropertyGetter(typeof(BannerlordConfig), nameof(BannerlordConfig.SlowDownOnOrder));
            if (code.Count(instruction => instruction.Calls(getter)) != 1)
                throw new InvalidOperationException("The audited order-view slowdown getter differs.");
            foreach (var instruction in code)
            {
                if (!instruction.Calls(getter)) { yield return instruction; continue; }
                var context = new CodeInstruction(OpCodes.Ldarg_0);
                context.labels.AddRange(instruction.labels); instruction.labels.Clear();
                context.blocks.AddRange(instruction.blocks); instruction.blocks.Clear();
                yield return context;
                instruction.opcode = OpCodes.Call;
                instruction.operand = AccessTools.DeclaredMethod(typeof(CoopOpenSeaOrderPresentation), nameof(ShouldSlowOrders));
                yield return instruction;
            }
        }

        private static bool ShouldSlowOrders(MissionBehavior view) => !OwnsOrderPresentation(view) && BannerlordConfig.SlowDownOnOrder;

        private static void ShowDeploymentShipList(MissionOrderVM __instance)
        {
            var mission = Mission.Current;
            var owner = mission?.GetMissionBehavior<MissionBehaviors.CoopOpenSeaDuelClient>();
            if (OwnsOrderPresentation(owner) && owner.IsFleetDeploymentPresented &&
                __instance.IsDeployment && __instance.IsToggleOrderShown &&
                ReferenceEquals(__instance.OrderController, mission.PlayerTeam?.PlayerOrderController))
                __instance.IsTroopListShown = mission.GetMissionBehavior<CoopNavalOrderView>()?.IsCrewPanelOpen != true;
        }

        // The stock raid menu hides "Delegate Command" in multiplayer. The
        // second multiplayer test hides troop transfer and stays.
        private static IEnumerable<CodeInstruction> ShowRaidDelegateCommand(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var calls = code.Where(i => i.Calls(AccessTools.PropertyGetter(typeof(GameNetwork), nameof(GameNetwork.IsMultiplayer)))).ToArray();
            if (calls.Length != 2) throw new InvalidOperationException("The stock raid order menu contract differs.");
            calls[0].operand = AccessTools.DeclaredMethod(typeof(CoopOpenSeaOrderPresentation), nameof(HidesRaidDelegateCommand));
            return code;
        }

        private static bool HidesRaidDelegateCommand() => GameNetwork.IsMultiplayer &&
            !OwnsOrderPresentation(Mission.Current?.GetMissionBehavior<MissionBehaviors.CoopOpenSeaDuelClient>());

        // Raid hulls keep their authored routes: a ground point is no
        // destination while captains and crews are assigned.
        private static void HoldRaidDeploymentMovement(MissionBehavior __instance, ref bool __result)
        {
            if (__result && OwnsOrderPresentation(__instance) && __instance.Mission.IsNavalRaidBattle &&
                __instance.Mission.GetMissionBehavior<MissionBehaviors.CoopOpenSeaDuelClient>().IsFleetDeploymentPresented)
                __result = false;
        }

        // A raid fleet is deployed by captain and crew. Land orders start
        // with the battle, when the server begins to accept them.
        private static void ShowRaidDeploymentOrders(ref MBReadOnlyList<VisualOrderSet> __result)
        {
            var owner = Mission.Current?.GetMissionBehavior<MissionBehaviors.CoopOpenSeaDuelClient>();
            if (!OwnsOrderPresentation(owner) || !owner.IsFleetDeploymentPresented) return;
            var orders = new GenericVisualOrderSet("troop_visual_orders", new TextObject("{=bEmrKaHS}Orders"), true, false);
            orders.AddOrder(CreateDeploymentCaptainAssignment());
            orders.AddOrder(CreateDeploymentCrewTransfer());
            orders.AddOrder(new ReturnVisualOrder());
            __result = new MBList<VisualOrderSet> { orders };
        }

        private static void GroupNavalTroopOrders(ref MBReadOnlyList<VisualOrderSet> __result)
        {
            var owner = Mission.Current?.GetMissionBehavior<MissionBehaviors.CoopOpenSeaDuelClient>();
            if (!OwnsOrderPresentation(owner) || __result == null || __result.Count == 0) return;
            bool canFace = owner.CanPlaceDeploymentShips(owner.Mission.PlayerTeam);
            bool canManage = owner.CanManageDeploymentShips(owner.Mission.PlayerTeam);
            if (Input.IsGamepadActive)
            {
                var group = __result.FirstOrDefault(set => set?.StringId == "troop_visual_orders");
                if (canFace) InsertBeforeReturn(group, CreateDeploymentFacing());
                if (canManage)
                {
                    foreach (var order in CreateDeploymentManagementOrders()) InsertBeforeReturn(group, order);
                }
                return;
            }
            if (__result.Count + (canFace ? 1 : 0) + (canManage ? 3 : 0) > 8 ||
                __result.Any(set => set == null || !set.IsSoloOrder || set.SoloOrder == null || set.SoloOrder is ReturnVisualOrder)) return;

            // Keep the native commands and their execution. A keyboard group lets
            // the first key reveal the choices instead of executing a hidden order.
            var orders = new GenericVisualOrderSet("troop_visual_orders", new TextObject("{=bEmrKaHS}Orders"), true, false);
            foreach (var set in __result) orders.AddOrder(set.SoloOrder);
            if (canFace) orders.AddOrder(CreateDeploymentFacing());
            if (canManage)
            {
                foreach (var order in CreateDeploymentManagementOrders()) orders.AddOrder(order);
            }
            orders.AddOrder(new ReturnVisualOrder());
            __result = new MBList<VisualOrderSet> { orders };
        }

        private static void AddNavalShipFacing(ref MBReadOnlyList<VisualOrderSet> __result)
        {
            var owner = Mission.Current?.GetMissionBehavior<MissionBehaviors.CoopOpenSeaDuelClient>();
            if (!OwnsOrderPresentation(owner) || !owner.CanPlaceDeploymentShips(owner.Mission.PlayerTeam) ||
                __result == null || __result.Count == 0) return;
            bool canManage = owner.CanManageDeploymentShips(owner.Mission.PlayerTeam);
            if (Input.IsGamepadActive)
            {
                InsertBeforeReturn(__result.FirstOrDefault(set => set?.StringId == "order_type_movement"), CreateDeploymentFacing());
                if (canManage)
                {
                    var toggle = __result.FirstOrDefault(set => set?.StringId == "order_type_toggle");
                    foreach (var order in CreateDeploymentManagementOrders()) InsertBeforeReturn(toggle, order);
                }
                return;
            }
            var orders = new MBList<VisualOrderSet>();
            orders.AddRange(__result);
            if (canManage)
            {
                var deployment = new GenericVisualOrderSet("order_type_facing", new TextObject("{=coop_naval_deployment}Deployment"), true, false);
                deployment.AddOrder(CreateDeploymentFacing());
                foreach (var order in CreateDeploymentManagementOrders()) deployment.AddOrder(order);
                deployment.AddOrder(new ReturnVisualOrder());
                orders.Insert(1, deployment);
            }
            else orders.Insert(1, new SingleVisualOrderSet(CreateDeploymentFacing()));
            __result = orders;
        }

        private static void InsertBeforeReturn(VisualOrderSet group, VisualOrder order)
        {
            var back = group?.Orders.LastOrDefault() as ReturnVisualOrder;
            if (back == null || group.IsSoloOrder) return;
            group.RemoveOrder(back);
            group.AddOrder(order);
            group.AddOrder(back);
        }

        private static VisualOrder CreateDeploymentFacing() =>
            new ActionVisualOrder("order_toggle_facing", (controller, parameters) =>
            {
                if (parameters.HasWorldPosition)
                    controller.SetOrderWithPosition(OrderType.LookAtDirection, parameters.WorldPosition);
            }, new TextObject("{=coop_naval_deployment_face}Face Direction"));

        private static VisualOrder CreateDeploymentCaptainAssignment() =>
            new ActionVisualOrder("order_toggle_ai", (controller, _) =>
            {
                var owner = Mission.Current?.GetMissionBehavior<MissionBehaviors.CoopOpenSeaDuelClient>();
                if (OwnsOrderPresentation(owner)) owner.OpenDeploymentCaptainSelection(controller);
            }, new TextObject("{=coop_naval_captain_assign}Assign Captain"));

        private static VisualOrder CreateDeploymentShipAssignment() =>
            new ActionVisualOrder("order_toggle_transfer", (controller, _) =>
            {
                var owner = Mission.Current?.GetMissionBehavior<MissionBehaviors.CoopOpenSeaDuelClient>();
                if (OwnsOrderPresentation(owner)) owner.OpenDeploymentShipAssignment(controller);
            }, new TextObject("{=coop_naval_transfer_ship}Reassign Ship"));

        private static IEnumerable<VisualOrder> CreateDeploymentManagementOrders()
        {
            yield return CreateDeploymentCaptainAssignment();
            yield return CreateDeploymentShipAssignment();
            yield return CreateDeploymentCrewTransfer();
        }

        private static VisualOrder CreateDeploymentCrewTransfer() =>
            new ActionVisualOrder("order_toggle_mount", (controller, _) =>
            {
                var owner = Mission.Current?.GetMissionBehavior<MissionBehaviors.CoopOpenSeaDuelClient>();
                if (OwnsOrderPresentation(owner)) owner.OpenDeploymentCrewTransfer(controller);
            }, new TextObject("{=coop_naval_crew_transfer}Transfer Crew"));
    }
}
#endif
