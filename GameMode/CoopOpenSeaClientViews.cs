#if !COOPSPECTATOR_DEDICATED
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using CoopSpectator.Infrastructure;
using CoopSpectator.MissionBehaviors;
using HarmonyLib;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View;
using TaleWorlds.MountAndBlade.View.MissionViews;
using TaleWorlds.MountAndBlade.View.Screens;

namespace CoopSpectator.GameMode
{
    // Own only the named network mission's non-default views. The engine still
    // creates shared default views and resolves every active public override.
    internal static class CoopOpenSeaClientViews
    {
        private const string GuardId = "com.coopspectator.open-sea-view-input";
        private const string MultiplayerCreator =
            "TaleWorlds.MountAndBlade.Multiplayer.View.MissionViews.MultiplayerViewCreator, TaleWorlds.MountAndBlade.Multiplayer.View";
        private const string NavalCreator = "TaleWorlds.MountAndBlade.View.NavalViewCreator, NavalDLC.View";
        private static bool _inputGuardInstalled;

        internal static IReadOnlyList<MissionBehavior> Create(Mission mission)
        {
            if (mission == null) throw new ArgumentNullException(nameof(mission));
            var control = NavalView("CreateMissionShipControlView", mission) ??
                throw new InvalidOperationException("The audited native ship-control override is unavailable.");
            EnsureInputGuard(control.GetType());
            var views = new List<MissionBehavior>
            {
                Invoke(MultiplayerCreator, "CreateMissionMultiplayerPreloadView", new[] { typeof(Mission) }, mission),
                Invoke(MultiplayerCreator, "CreateMissionScoreBoardUIHandler", new[] { typeof(Mission), typeof(bool) }, mission, false),
                Invoke(MultiplayerCreator, "CreateMissionKillNotificationUIHandler", Type.EmptyTypes),
                ViewCreator.CreateMissionAgentLabelUIHandler(mission),
                AgentStatusView(mission),
                ViewCreator.CreateMissionMainAgentEquipmentController(mission),
                ViewCreator.CreateMissionMainAgentCheerBarkControllerView(mission),
                ViewCreator.CreateMissionMainAgentEquipDropView(mission),
                ViewCreator.CreateMissionBoundaryCrossingView(),
                new MissionBoundaryWallView(),
                new MissionItemContourControllerView(),
                new MissionAgentContourControllerView(),
                new SpectatorCameraView(),
                new UI.CoopBattlePowerScoreView(),
                // Names of friendly players on Alt, as the stock land battle list has them.
                new UI.CoopNavalPeerMarkerView(),
                control,
                Construct("NavalDLC.View.MissionViews.NavalMissionPrepareView, NavalDLC.View"),
                NavalView("CreateNavalShipMarkerUIHandler", mission),
                Construct("NavalDLC.View.MissionViews.NavalMissionShipHighlightView, NavalDLC.View")
            };
            CoopOpenSeaOrderPresentation.Install();
            views.Add((MissionBehavior)Activator.CreateInstance(
                ResolveLoadedType("NavalDLC.View.MissionViews.Order.NavalOrderTroopPlacer, NavalDLC.View"), new object[] { null }));
            views.Add(new MissionFormationTargetSelectionHandler());
            // A raid is commanded on land: the stock raid view set has no ship targets.
            if (!mission.IsNavalRaidBattle)
                views.Add(NavalView("CreateNavalShipTargetSelectionHandler", mission));
            views.Add(new UI.CoopNavalOrderView());
            if (views.Any(view => view == null) || views.Select(view => view.GetType()).Distinct().Count() != views.Count)
                throw new InvalidOperationException("The native naval client view composition is missing or duplicated.");
            return views;
        }

        // The host's process holds the War Sails submodules, so the stock creator
        // returns the interface class that replaces a base naval view. A player
        // who is not the host has the same classes loaded without submodules
        // (CoopNavalClientRuntime), and the stock creator refuses a replacement
        // from such an assembly: take the declared replacement directly there.
        // Before this such a player was refused at every sea battle and stayed
        // in the lobby (two-PC run of 2026-12-29).
        internal static MissionBehavior NavalView(string creatorMethod, Mission mission)
        {
            if (!CoopNavalClientModuleAdmission.IsPrepared)
                return Invoke(NavalCreator, creatorMethod, new[] { typeof(Mission) }, mission);
            var creator = ResolveLoadedType(NavalCreator).GetMethod(creatorMethod,
                BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(Mission) }, null);
            Type baseView = creator?.GetMethodBody() == null ? null : BaseViewOf(creator);
            if (baseView == null) throw new MissingMethodException(NavalCreator, creatorMethod);
            return CoopNavalClientRuntime.CreateOverride(baseView) ?? (MissionBehavior)Activator.CreateInstance(baseView);
        }

        // Every stock naval creator is one call of
        // ViewCreatorManager.CreateMissionView<TBase>(...): TBase is its base view.
        private static Type BaseViewOf(MethodInfo creator)
        {
            Type result = null;
            foreach (var instruction in PatchProcessor.GetOriginalInstructions(creator))
                if (instruction.operand is MethodInfo call && call.IsGenericMethod &&
                    call.DeclaringType == typeof(ViewCreatorManager) && call.Name == "CreateMissionView")
                {
                    if (result != null) return null;
                    result = call.GetGenericArguments()[0];
                }
            return result != null && typeof(MissionView).IsAssignableFrom(result) ? result : null;
        }

        // War Sails replaces the stock status view with one that also offers
        // ship selection and boarding; the host's process gets it from the stock
        // creator in every mission.
        private static MissionBehavior AgentStatusView(Mission mission) =>
            (CoopNavalClientModuleAdmission.IsPrepared
                ? CoopNavalClientRuntime.CreateOverride(typeof(MissionAgentStatusUIHandler)) : null) ??
            ViewCreator.CreateMissionAgentStatusUIHandler(mission);

        private static MissionBehavior Invoke(string creator, string name, Type[] signature, params object[] arguments)
        {
            var type = ResolveLoadedType(creator);
            var method = type.GetMethod(name, BindingFlags.Public | BindingFlags.Static, null, signature, null);
            if (method == null || !typeof(MissionBehavior).IsAssignableFrom(method.ReturnType))
                throw new MissingMethodException(type.FullName, name);
            return method.Invoke(null, arguments) as MissionBehavior ??
                throw new InvalidOperationException("The native view creator returned no behavior: " + name);
        }

        private static MissionBehavior Construct(string name)
        {
            var type = ResolveLoadedType(name);
            if (!typeof(MissionView).IsAssignableFrom(type) || type.GetConstructor(Type.EmptyTypes) == null)
                throw new InvalidOperationException("The native naval view constructor is unavailable: " + name);
            return (MissionBehavior)Activator.CreateInstance(type);
        }

        private static void EnsureInputGuard(Type controlType)
        {
            var baseType = ResolveLoadedType("NavalDLC.View.MissionViews.MissionShipControlView, NavalDLC.View");
            if (controlType.FullName != "NavalDLC.GauntletUI.MissionViews.MissionGauntletShipControlView" ||
                controlType.Assembly.GetName().Name != "NavalDLC.GauntletUI" || !baseType.IsAssignableFrom(controlType))
                throw new InvalidOperationException("The audited native ship-control override is unavailable.");
            if (_inputGuardInstalled) return;
            var movement = RequireMethod(baseType, "HandleShipControls", typeof(void), typeof(float));
            var selectShip = RequireMethod(controlType, "GetCanSelectShip", typeof(bool));
            var canCutLoose = RequireMethod(controlType, "GetCanCutLoose", typeof(bool));
            var cutLooseBlocked = RequireMethod(controlType, "GetIsCutLooseTemporarilyBlocked", typeof(bool));
            var cutLooseEnemies = RequireMethod(controlType, "GetIsCutLooseBlockedFromNearbyEnemies", typeof(bool), typeof(BattleSideEnum));
            var inputType = ResolveLoadedType("NavalDLC.Missions.ShipInput.ShipInputRecord, NavalDLC");
            var controller = ResolveLoadedType("NavalDLC.Missions.ShipControl.PlayerShipController, NavalDLC");
            var order = ResolveLoadedType("NavalDLC.Missions.ShipOrder, NavalDLC");
            _nativeInput = controller.GetMethod("SetInput", new[] { inputType.MakeByRefType() });
            _nativeOars = order.GetMethod("SetOrderOarsmenLevel", new[] { typeof(int) });
            var shipType = ResolveLoadedType("NavalDLC.Missions.Objects.MissionShip, NavalDLC");
            _nativeBoarding = order.GetMethod("SetBoardingTargetShip", new[] { shipType });
            _nativeCutLoose = order.GetMethod("SetCutLoose", new[] { typeof(bool) });
            _nativeBallistaShot = shipType.GetMethod("ShootBallista", Type.EmptyTypes);
            _nativeBallistaAiming = baseType.GetProperty("IsAimingWithRangedWeaponAndAllowed",
                BindingFlags.NonPublic | BindingFlags.Instance);
            var directBallista = baseType.GetProperty("DirectlyControlledRangedSiegeWeapon",
                BindingFlags.NonPublic | BindingFlags.Instance);
            _nativeSail = baseType.GetMethod("SetSailInput");
            _nativeHudShip = controlType.GetField("_playerControlledShip",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (_nativeHudShip?.FieldType != shipType)
                throw new MissingFieldException(controlType.FullName, "_playerControlledShip");
            _nativeSailControl = baseType.GetField("SailControl", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            _nativePlayerShip = ResolveLoadedType("NavalDLC.Missions.MissionLogics.NavalShipsLogic, NavalDLC")
                .GetProperty("PlayerControlledShip", BindingFlags.Instance | BindingFlags.Public);
            if (_nativeInput?.ReturnType != typeof(void) || _nativeOars?.ReturnType != typeof(void) ||
                _nativeBoarding?.ReturnType != typeof(void) || _nativeCutLoose?.ReturnType != typeof(void) ||
                _nativeBallistaShot?.ReturnType != typeof(void) ||
                _nativeBallistaAiming?.PropertyType != typeof(bool) || directBallista?.PropertyType != typeof(RangedSiegeWeapon) ||
                directBallista.GetGetMethod(nonPublic: true) == null ||
                _nativeSail?.ReturnType != typeof(void) || _nativeSail.GetParameters().Length != 1 ||
                _nativeSailControl?.FieldType != _nativeSail.GetParameters()[0].ParameterType ||
                _nativePlayerShip?.GetMethod == null || _nativePlayerShip.PropertyType != _nativeBoarding.GetParameters()[0].ParameterType)
                throw new MissingMethodException("The audited native input/order contract is unavailable.");
            var harmony = new Harmony(GuardId);
            try
            {
                harmony.Patch(RequireMethod(typeof(MissionScreen), "CanToggleCamera", typeof(bool)),
                    postfix: new HarmonyMethod(typeof(CoopOpenSeaClientViews), nameof(AfterCanToggleCamera)));
                harmony.Patch(movement, transpiler: new HarmonyMethod(typeof(CoopOpenSeaClientViews), nameof(RouteMovement)));
                harmony.Patch(RequireMethod(controlType, "TickInput", typeof(void)),
                    transpiler: new HarmonyMethod(typeof(CoopOpenSeaClientViews), nameof(RouteNavalActions)),
                    postfix: new HarmonyMethod(typeof(CoopOpenSeaClientViews), nameof(AfterNativeActions)));
                harmony.Patch(selectShip, prefix: new HarmonyMethod(typeof(CoopOpenSeaClientViews), nameof(BeforeNativeAction)));
                harmony.Patch(canCutLoose, postfix: new HarmonyMethod(typeof(CoopOpenSeaClientViews), nameof(AfterCanCutLoose)));
                harmony.Patch(cutLooseBlocked, prefix: new HarmonyMethod(typeof(CoopOpenSeaClientViews), nameof(BeforeCutLooseBlocked)));
                harmony.Patch(cutLooseEnemies, prefix: new HarmonyMethod(typeof(CoopOpenSeaClientViews), nameof(BeforeCutLooseEnemies)));
                // Availability also drives the stock reset of an already active aim.
                foreach (string name in new[] { "GetIsRangedWeaponAvailable", "GetCanShootBallista" })
                    harmony.Patch(RequireMethod(controlType, name, typeof(bool)),
                        prefix: new HarmonyMethod(typeof(CoopOpenSeaClientViews), nameof(BeforeNativeBallistaAction)));
                harmony.Patch(RequireMethod(controlType, "UpdateHitPoints", typeof(void)),
                    transpiler: new HarmonyMethod(typeof(CoopOpenSeaClientViews), nameof(RouteFireHitPointsDisplay)));
                harmony.Patch(RequireMethod(controlType, "UpdateShipValues", typeof(void)),
                    transpiler: new HarmonyMethod(typeof(CoopOpenSeaClientViews), nameof(RouteDirectBallistaDisplay)));
                _inputGuardInstalled = true;
            }
            catch
            {
                harmony.UnpatchAll(GuardId);
                throw;
            }
        }

        private static MethodInfo RequireMethod(Type type, string name, Type returns, params Type[] arguments)
        {
            var method = type.GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly,
                null, arguments, null);
            if (method == null || method.ReturnType != returns)
                throw new MissingMethodException(type.FullName, name);
            return method;
        }

        // The game loads module assemblies outside ordinary CLR name probing.
        // Reuse the actual loaded identity; never load a second copy by path/name.
        internal static Type ResolveLoadedType(string qualifiedName)
        {
            var parts = qualifiedName?.Split(',');
            if (parts == null || parts.Length != 2 || string.IsNullOrWhiteSpace(parts[0]) ||
                string.IsNullOrWhiteSpace(parts[1]))
                throw new ArgumentException("An exact type and loaded assembly name are required.", nameof(qualifiedName));
            string assemblyName = parts[1].Trim();
            var assemblies = AppDomain.CurrentDomain.GetAssemblies()
                .Where(assembly => !assembly.IsDynamic && assembly.GetName().Name == assemblyName).ToArray();
            if (assemblies.Length != 1)
                throw new InvalidOperationException("The native view assembly is absent or ambiguous: " + assemblyName);
            return assemblies[0].GetType(parts[0].Trim(), throwOnError: true, ignoreCase: false);
        }

        internal static bool Owns(MissionBehavior view)
        {
            var mission = view?.Mission;
            return GameNetwork.IsClient && mission != null && ReferenceEquals(mission, Mission.Current) &&
                mission.GetMissionBehavior<CoopOpenSeaDuelClient>() != null;
        }

        private static bool BeforeNativeAction(MissionBehavior __instance, ref bool __result)
        {
            if (!Owns(__instance)) return true;
            __result = false;
            return false;
        }

        private static CoopOpenSeaCutLooseState CutLooseState(MissionBehavior view) =>
            view.Mission.GetMissionBehavior<CoopOpenSeaDuelClient>().LocalCutLooseState();

        private static void AfterCanCutLoose(MissionBehavior __instance, ref bool __result)
        {
            if (__result && Owns(__instance)) __result = CutLooseState(__instance) != CoopOpenSeaCutLooseState.NoBridge;
        }

        private static bool BeforeCutLooseBlocked(MissionBehavior __instance, ref bool __result)
        {
            if (!Owns(__instance)) return true;
            __result = CutLooseState(__instance) != CoopOpenSeaCutLooseState.Ready;
            return false;
        }

        private static bool BeforeCutLooseEnemies(MissionBehavior __instance, ref bool __result)
        {
            if (!Owns(__instance)) return true;
            __result = CutLooseState(__instance) == CoopOpenSeaCutLooseState.EnemiesNearby;
            return false;
        }

        private static bool BeforeNativeBallistaAction(MissionBehavior __instance, ref bool __result)
        {
            if (!Owns(__instance) || __instance.Mission.GetMissionBehavior<CoopOpenSeaDuelClient>().CanControlBallista())
                return true;
            __result = false;
            return false;
        }

        private static IEnumerable<CodeInstruction> RouteDirectBallistaDisplay(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var reads = code.Where(instruction => (instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt) &&
                instruction.operand is MethodInfo method && method.Name == "get_DirectlyControlledRangedSiegeWeapon" &&
                method.DeclaringType.FullName == "NavalDLC.View.MissionViews.MissionShipControlView" &&
                method.ReturnType == typeof(RangedSiegeWeapon)).ToArray();
            if (reads.Length != 3)
                throw new InvalidOperationException("The audited naval ballista display reads differ.");
            var validate = AccessTools.DeclaredMethod(typeof(CoopOpenSeaClientViews), nameof(DirectBallistaForDisplay));
            foreach (var instruction in code)
            {
                yield return instruction;
                if (!reads.Contains(instruction)) continue;
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Call, validate);
            }
        }

        private static RangedSiegeWeapon DirectBallistaForDisplay(RangedSiegeWeapon weapon, MissionBehavior view)
        {
            if (weapon == null || !Owns(view)) return weapon;
            var owner = view.Mission.GetMissionBehavior<CoopOpenSeaDuelClient>();
            return owner.IsDirectBallistaDisplayStale(weapon) ? null : weapon;
        }

        private static MethodInfo _nativeInput, _nativeOars, _nativeSail, _nativeBoarding, _nativeCutLoose, _nativeBallistaShot;
        private static FieldInfo _nativeSailControl, _nativeHudShip;

        // The original shows the fire hit points of the steered ship, which only
        // the simulating side changes; a replica keeps its initial value.
        private static IEnumerable<CodeInstruction> RouteFireHitPointsDisplay(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var reads = code.Where(instruction => (instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt) &&
                instruction.operand is MethodInfo method && method.Name == "get_FireHitPoints" &&
                method.DeclaringType.FullName == "NavalDLC.Missions.Objects.MissionShip" &&
                method.ReturnType == typeof(float)).ToArray();
            if (reads.Length != 1)
                throw new InvalidOperationException("The audited naval fire display read differs.");
            var route = AccessTools.DeclaredMethod(typeof(CoopOpenSeaClientViews), nameof(FireHitPointsForDisplay));
            foreach (var instruction in code)
            {
                yield return instruction;
                if (!reads.Contains(instruction)) continue;
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Call, route);
            }
        }

        private static float FireHitPointsForDisplay(float native, MissionBehavior view)
        {
            if (!Owns(view)) return native;
            float replicated = view.Mission.GetMissionBehavior<CoopOpenSeaDuelClient>()
                .ReplicaFireHitPoints(_nativeHudShip.GetValue(view) as MissionObject);
            return float.IsNaN(replicated) ? native : replicated;
        }
        private static PropertyInfo _nativePlayerShip, _nativeBallistaAiming;

        private static void AfterCanToggleCamera(MissionScreen __instance, ref bool __result)
        {
            if (!__result || !GameNetwork.IsClient) return;
            var mission = __instance.Mission;
            if (mission == null || !ReferenceEquals(mission, Mission.Current) || mission.MissionEnded) return;
            var owner = mission.GetMissionBehavior<CoopOpenSeaDuelClient>();
            var logic = owner?.ShipsLogic;
            if (logic == null || !ReferenceEquals(logic.Mission, mission) ||
                !mission.MissionBehaviors.Contains(logic)) return;
            // NavalMissionScreen applies this policy in single-player. Our
            // network mission uses the base screen, but the same native ship
            // ownership and hook keys. Retain its policy without remapping input.
            if (_nativePlayerShip.GetValue(logic) != null) __result = false;
        }

        internal static void SetSailPresentation(MissionBehavior view, int sail)
        {
            if (sail < 0 || sail > 2) throw new ArgumentOutOfRangeException(nameof(sail));
            _nativeSail.Invoke(view, new[] { Enum.ToObject(_nativeSail.GetParameters()[0].ParameterType, sail) });
        }

        private static IEnumerable<CodeInstruction> RouteMovement(IEnumerable<CodeInstruction> instructions) =>
            ReplaceNativeCall(instructions, _nativeInput, typeof(CoopOpenSeaClientViews)
                .GetMethod(nameof(DispatchInput), BindingFlags.Static | BindingFlags.NonPublic)
                .MakeGenericMethod(_nativeInput.GetParameters()[0].ParameterType.GetElementType()));

        private static IEnumerable<CodeInstruction> RouteNavalActions(IEnumerable<CodeInstruction> instructions)
        {
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
            var type = typeof(CoopOpenSeaClientViews);
            var oars = ReplaceNativeCall(instructions, _nativeOars, type.GetMethod(nameof(DispatchOars), flags));
            var boarding = ReplaceNativeCall(oars, _nativeBoarding, type.GetMethod(nameof(DispatchBoarding), flags), 2);
            var cutLoose = ReplaceNativeCall(boarding, _nativeCutLoose, type.GetMethod(nameof(DispatchCutLoose), flags));
            return ReplaceNativeCall(cutLoose, _nativeBallistaShot, type.GetMethod(nameof(DispatchBallistaShot), flags));
        }

        private static IEnumerable<CodeInstruction> ReplaceNativeCall(IEnumerable<CodeInstruction> instructions,
            MethodInfo target, MethodInfo replacement, int expectedCalls = 1)
        {
            var code = instructions.ToList();
            if (code.Count(instruction => instruction.Calls(target)) != expectedCalls)
                throw new InvalidOperationException("The audited naval input call shape differs: " + target.Name);
            foreach (var instruction in code)
            {
                if (instruction.Calls(target))
                {
                    var view = new CodeInstruction(OpCodes.Ldarg_0);
                    view.labels.AddRange(instruction.labels); instruction.labels.Clear();
                    view.blocks.AddRange(instruction.blocks); instruction.blocks.Clear();
                    yield return view;
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = replacement;
                }
                yield return instruction;
            }
        }

        private static void DispatchInput<T>(object controller, in T input, MissionBehavior view) where T : struct
        {
            if (!Owns(view)) { _nativeInput.Invoke(controller, new object[] { input }); return; }
            view.Mission.GetMissionBehavior<CoopOpenSeaDuelClient>().CaptureNativeInput(view, controller, input);
        }

        private static void DispatchOars(object order, int level, MissionBehavior view)
        {
            if (!Owns(view)) { _nativeOars.Invoke(order, new object[] { level }); return; }
            view.Mission.GetMissionBehavior<CoopOpenSeaDuelClient>().CaptureOarsmenOrder(order, level);
        }

        private static void AfterNativeActions(MissionBehavior __instance)
        {
            if (!Owns(__instance)) return;
            var owner = __instance.Mission.GetMissionBehavior<CoopOpenSeaDuelClient>();
            owner.CaptureSailOrder(__instance, Convert.ToInt32(_nativeSailControl.GetValue(__instance)));
            owner.CaptureBallistaAim((bool)_nativeBallistaAiming.GetValue(__instance));
        }

        private static void DispatchBoarding(object order, MissionObject target, MissionBehavior view)
        {
            if (!Owns(view)) { _nativeBoarding.Invoke(order, new object[] { target }); return; }
            view.Mission.GetMissionBehavior<CoopOpenSeaDuelClient>().CaptureBoardingOrder(order, target);
        }

        private static void DispatchCutLoose(object order, bool enable, MissionBehavior view)
        {
            if (!Owns(view)) { _nativeCutLoose.Invoke(order, new object[] { enable }); return; }
            if (enable) view.Mission.GetMissionBehavior<CoopOpenSeaDuelClient>().CaptureCutLoose(order);
        }

        private static void DispatchBallistaShot(MissionObject ship, MissionBehavior view)
        {
            if (!Owns(view)) { _nativeBallistaShot.Invoke(ship, null); return; }
            view.Mission.GetMissionBehavior<CoopOpenSeaDuelClient>().CaptureBallistaShot(ship);
        }
    }
}
#endif
