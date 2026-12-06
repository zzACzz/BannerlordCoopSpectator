#if !COOPSPECTATOR_DEDICATED
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.MissionBehaviors
{
    internal sealed partial class CoopOpenSeaDuelClient
    {
        private FieldInfo _replicaShips, _replicaShipSpawned;
        private MethodInfo _setOriginalReplicaSide;
        private PropertyInfo _replicaMissionEnding;
        // MissionObject hashes change when authoritative nested IDs are bound.
        // Keep reference identity without storing those mutable hashes.
        private readonly List<MissionObject> _finishedReplicaMachines = new List<MissionObject>();

        private void PrepareReplicaRegistry()
        {
            _replicaShips = AccessTools.DeclaredField(_controls.ShipsLogicType, "_allShips");
            _replicaShipSpawned = AccessTools.DeclaredField(_controls.ShipsLogicType, "ShipSpawnedEvent");
            _setOriginalReplicaSide = AccessTools.DeclaredMethod(_controls.ShipType, "SetOriginalTeamSide", new[] { typeof(TeamSideEnum) });
            _replicaMissionEnding = _controls.ShipsLogicType.GetProperty("IsMissionEnding");
            if (_replicaShips == null || !typeof(IList).IsAssignableFrom(_replicaShips.FieldType) ||
                _replicaShipSpawned == null || !typeof(Delegate).IsAssignableFrom(_replicaShipSpawned.FieldType) ||
                _setOriginalReplicaSide == null || _replicaMissionEnding?.PropertyType != typeof(bool))
                throw new MissingMemberException("The original naval replica registration contract differs.");
        }

        private void InstallReplicaRegistry(Harmony harmony)
        {
            harmony.Patch(AccessTools.DeclaredMethod(_controls.ShipsLogicType, "OnMissionTick"),
                prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(BeforeReplicaShipsTick)));
            harmony.Patch(AccessTools.DeclaredMethod(_controls.ShipsLogicType, "RemoveShip", new[] { _controls.ShipType }),
                prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(BeforeReplicaShipRemoval)));
            harmony.Patch(AccessTools.DeclaredMethod(_controls.ShipType, "FinalizeDeployment", new[] { typeof(bool) }),
                transpiler: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(AdaptReplicaRootDeployment)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(Mission), "OnDeploymentFinished", Type.EmptyTypes),
                transpiler: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(AdaptReplicaMissionDeployment)));
        }

        private static CoopOpenSeaDuelClient RegistryOwner(MissionBehavior logic)
        {
            var owner = logic?.Mission?.GetMissionBehavior<CoopOpenSeaDuelClient>();
            return owner != null && ReferenceEquals(owner.Mission, logic.Mission) &&
                ReferenceEquals(owner._shipsLogic, logic) ? owner : null;
        }

        private static CoopOpenSeaDuelClient ReplicaRootOwner(MissionObject root)
        {
            var owner = Mission.Current?.GetMissionBehavior<CoopOpenSeaDuelClient>();
            return owner != null && ReferenceEquals(owner.Mission, Mission.Current) && root != null &&
                owner._ships.Any(ship => ReferenceEquals(ship.Root, root)) ? owner : null;
        }

        private static bool BeforeReplicaShipsTick(MissionBehavior __instance) => RegistryOwner(__instance) == null;

        private static bool BeforeReplicaInitialAmmo(MissionObject __instance) => ReplicaRootOwner(__instance) == null;

        private static void InitializeReplicaRootAmmo(MissionObject root)
        {
            if (BeforeReplicaInitialAmmo(root))
                AccessTools.Method(root.GetType(), "SetSiegeWeaponsInitialAmmoCount", Type.EmptyTypes).Invoke(root, null);
        }

        private static bool BeforeReplicaShipRemoval(MissionBehavior __instance, MissionObject __0)
        {
            var owner = RegistryOwner(__instance);
            if (owner == null) return true;
            var ship = owner._ships.FirstOrDefault(item => ReferenceEquals(item.Root, __0));
            if (ship == null) return true;
            // Live deletion comes from the original server message. The original
            // local end lifecycle may also release roots after network shutdown.
            return (bool)owner._replicaMissionEnding.GetValue(__instance) && owner.RemoveReplica(ship);
        }

        private void RegisterReplica(ClientShip ship)
        {
            if (!LiveReplica(ship) || !_ships.Any(item => ReferenceEquals(item, ship)) ||
                ship.Root.Id != new MissionObjectId(ship.ObjectId, true))
                throw new InvalidOperationException("Only an initialized captured replica can be registered.");
            var ships = (IList)_replicaShips.GetValue(_shipsLogic);
            if (ships.Cast<MissionObject>().Any(root => ReferenceEquals(root, ship.Root))) return;
            if (ships.Cast<MissionObject>().Any(root => root.Id == ship.Root.Id))
                throw new InvalidOperationException("The original ship registry contains a conflicting root identity.");
            var team = ship.Side == BattleSideEnum.Attacker ? Mission.AttackerTeam : Mission.DefenderTeam;
            if (team == null) throw new InvalidOperationException("The replica campaign team is unavailable.");
            _setOriginalReplicaSide.Invoke(ship.Root, new object[] { team.TeamSide });
            ships.Add(ship.Root);
            try
            {
                ((Delegate)_replicaShipSpawned.GetValue(_shipsLogic))?.DynamicInvoke(ship.Root);
                RefreshReplicaAgentFormations();
                RegisterReplicaOars(ship);
                RegisterReplicaHelm(ship);
            }
            catch
            {
                for (int i = ships.Count - 1; i >= 0; i--)
                    if (ReferenceEquals(ships[i], ship.Root)) ships.RemoveAt(i);
                throw;
            }
        }

        private void FinishReplicaMachine(MissionObject machine)
        {
            if (_finishedReplicaMachines.Any(previous => ReferenceEquals(previous, machine))) return;
            _finishedReplicaMachines.Add(machine);
            machine.OnDeploymentFinished();
        }

        private static void FinishReplicaRootMachine(MissionObject machine, MissionObject root)
        {
            var owner = ReplicaRootOwner(root);
            if (owner == null) machine.OnDeploymentFinished();
            else owner.FinishReplicaMachine(machine);
        }

        private static Agent ReplicaDeploymentUnit(Formation formation, MissionObject root) =>
            formation == null && ReplicaRootOwner(root) != null ? null : formation.GetFirstUnit();

        private static void FinishReplicaMissionObject(MissionObject missionObject)
        {
            // 1.5.7 dispatches each active object's callback from Mission itself.
            // Exact helm/oar instances already initialized for network use must
            // not acquire duplicate usage components when deployment finishes.
            var owner = Mission.Current?.GetMissionBehavior<CoopOpenSeaDuelClient>();
            if (owner != null && owner._finishedReplicaMachines.Any(previous => ReferenceEquals(previous, missionObject)))
                return;
            missionObject.OnDeploymentFinished();
        }

        private static IEnumerable<CodeInstruction> AdaptReplicaMissionDeployment(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var finish = AccessTools.DeclaredMethod(typeof(MissionObject), nameof(MissionObject.OnDeploymentFinished));
            if (code.Count(instruction => instruction.Calls(finish)) != 1)
                throw new InvalidOperationException("The original mission object deployment callsite differs.");
            foreach (var instruction in code)
            {
                if (instruction.Calls(finish))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.DeclaredMethod(typeof(CoopOpenSeaDuelClient), nameof(FinishReplicaMissionObject));
                }
                yield return instruction;
            }
        }

        private static IEnumerable<CodeInstruction> AdaptReplicaRootDeployment(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var finish = AccessTools.DeclaredMethod(typeof(MissionObject), nameof(MissionObject.OnDeploymentFinished));
            var unit = AccessTools.DeclaredMethod(typeof(Formation), nameof(Formation.GetFirstUnit));
            var ammo = code.Where(i => i.operand is MethodInfo method && method.Name == "SetSiegeWeaponsInitialAmmoCount" &&
                method.DeclaringType.FullName == "NavalDLC.Missions.Objects.MissionShip").ToArray();
            if (code.Count(i => i.Calls(finish)) != 9 || code.Count(i => i.Calls(unit)) != 1 || ammo.Length != 1)
                throw new InvalidOperationException("The original naval root deployment callsites differ.");
            foreach (var instruction in code)
            {
                if (ReferenceEquals(instruction, ammo[0]))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.DeclaredMethod(typeof(CoopOpenSeaDuelClient), nameof(InitializeReplicaRootAmmo));
                }
                bool machine = instruction.Calls(finish);
                if (machine || instruction.Calls(unit))
                {
                    if (instruction.blocks.Count != 0)
                        throw new InvalidOperationException("Unexpected exception boundary on naval deployment call.");
                    var root = new CodeInstruction(OpCodes.Ldarg_0);
                    root.labels.AddRange(instruction.labels); instruction.labels.Clear();
                    yield return root;
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.DeclaredMethod(typeof(CoopOpenSeaDuelClient),
                        machine ? nameof(FinishReplicaRootMachine) : nameof(ReplicaDeploymentUnit));
                }
                yield return instruction;
            }
        }
    }
}
#endif
