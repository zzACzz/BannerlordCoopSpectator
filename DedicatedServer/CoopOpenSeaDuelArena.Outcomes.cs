using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using CoopSpectator.Infrastructure;
using HarmonyLib;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.DedicatedServer
{
    internal sealed partial class CoopOpenSeaDuelArena
    {
        private static bool _nativeOutcomePatchesInstalled;
        private static bool _nativeRaidOutcomePatchesInstalled;
        private static bool _nativeShipRemovalOutcomePatchInstalled;
        private MissionLogic _nativeEndLogic;
        private MissionLogic _nativeRetreatLogic;
        private MethodInfo _nativeEndCallback;
        private MethodInfo _removeNativeShip;
        private PropertyInfo _allNativeShips;
        private MissionResult _declaredNativeResult;
        private bool _declaredEnemyRetreated;
        private bool _finalizingNativeResult;
        private MissionObject _nativeRemovalShip;
        private readonly HashSet<MissionObject> _retreatedShips = new HashSet<MissionObject>();

        private IEnumerable<MissionBehavior> CreateOriginalOutcomeBehaviors()
        {
            if (_opening.IsRaid)
            {
                var raidEnd = new BattleEndLogic();
                raidEnd.ChangeCanCheckForEndCondition(false);
                _nativeEndLogic = raidEnd;
            }
            else
            {
                _nativeEndLogic = (MissionLogic)Activator.CreateInstance(_naval.GetType("TaleWorlds.MountAndBlade.NavalBattleEndLogic", true));
                _nativeRetreatLogic = (MissionLogic)Activator.CreateInstance(_naval.GetType("TaleWorlds.MountAndBlade.ShipRetreatLogic", true));
            }
            _nativeEndLogic.GetType().GetMethod("SetNotificationDisabled").Invoke(_nativeEndLogic, new object[] { true });
            string endCallback = _opening.IsRaid ? "OnEndMission" : "OnMissionEnd";
            _nativeEndCallback = AccessTools.DeclaredMethod(_nativeEndLogic.GetType(), endCallback) ??
                throw new MissingMethodException(_nativeEndLogic.GetType().Name, endCallback);
            _removeNativeShip = RequireMethod(_ships.GetType(), "RemoveShip", _controls.ShipType);
            _allNativeShips = _ships.GetType().GetProperty("AllShips") ?? throw new MissingMemberException("NavalShipsLogic", "AllShips");
            _nativeShipFormation = _controls.ShipType.GetProperty("Formation") ?? throw new MissingMemberException("MissionShip", "Formation");
            InstallOriginalOutcomeAdapters();
            yield return _nativeEndLogic;
            if (_nativeRetreatLogic != null) yield return _nativeRetreatLogic;
        }

        private void InstallOriginalOutcomeAdapters()
        {
            var harmony = new Harmony("com.coopspectator.open-sea-original-outcomes");
            if (!_nativeShipRemovalOutcomePatchInstalled)
            {
                var teamAgents = _naval.GetType(Logics + "NavalTeamAgents", true);
                harmony.Patch(AccessTools.DeclaredMethod(teamAgents, "OnShipRemoved"),
                    prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(BeforeOriginalCrewShipRemoval)),
                    transpiler: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(AdaptOriginalShipRemovalPlayer)),
                    finalizer: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(FinishOriginalCrewShipRemoval)));
                _nativeShipRemovalOutcomePatchInstalled = true;
            }
            var end = _nativeEndLogic.GetType();
            if (_opening.IsRaid)
            {
                if (_nativeRaidOutcomePatchesInstalled) return;
                harmony.Patch(AccessTools.DeclaredMethod(end, "MissionEnded"),
                    postfix: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(AfterOriginalEndDeclared)));
                harmony.Patch(AccessTools.DeclaredMethod(end, "CheckIsEnemySideRetreatingOrOneSideDepleted"),
                    transpiler: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(AdaptOriginalRaidEndPlayer)));
                _nativeRaidOutcomePatchesInstalled = true;
                return;
            }
            if (_nativeOutcomePatchesInstalled) return;
            harmony.Patch(AccessTools.DeclaredMethod(end, "MissionEnded"),
                postfix: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(AfterOriginalEndDeclared)));
            foreach (string name in new[] { "CheckIsEnemySideRetreatingOrOneSideDepleted", "OnEarlyAgentRemoved" })
                harmony.Patch(AccessTools.DeclaredMethod(end, name),
                    transpiler: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(AdaptOriginalEndPlayer)));
            harmony.Patch(AccessTools.DeclaredMethod(_nativeRetreatLogic.GetType(), "OnMissionTick"),
                transpiler: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(AdaptOriginalRetreatRemoval)));
            _nativeOutcomePatchesInstalled = true;
        }

        private static IEnumerable<CodeInstruction> AdaptOriginalRaidEndPlayer(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            ReplaceOriginalCalls(code, AccessTools.PropertyGetter(typeof(Mission), "MainAgent"), nameof(CanonicalEndAgent), 3);
            ReplaceOriginalCalls(code, AccessTools.PropertyGetter(typeof(Agent), nameof(Agent.IsPlayerControlled)), nameof(IsCanonicalEndPlayerControlled), 1);
            return code;
        }

        private static void AfterOriginalEndDeclared(MissionLogic __instance, MissionResult __0, bool __result)
        {
            var arena = OwnedDeployment(__instance.Mission);
            if (arena == null || !ReferenceEquals(arena._nativeEndLogic, __instance) || !__result) return;
            if (!arena._battleStarted || __0 == null || arena._resultPublished || arena.Failure != null)
                throw new InvalidOperationException("Original naval result was declared outside the owned active battle.");
            arena._declaredNativeResult = __0;
            arena._declaredEnemyRetreated = (bool)__instance.GetType().GetProperty("IsEnemySideRetreating").GetValue(__instance);
        }

        public override void OnMissionResultReady(MissionResult missionResult)
        {
            if (_resultPublished || Failure != null) return;
            try
            {
                if (!_battleStarted || OwnedDeployment(Mission) != this || !Mission.MissionEnded ||
                    missionResult == null || !ReferenceEquals(missionResult, _declaredNativeResult) ||
                    !ReferenceEquals(Mission.MissionResult, missionResult) ||
                    missionResult.PlayerVictory == missionResult.PlayerDefeated)
                    throw new InvalidOperationException("The mission outcome was not declared by the owned original naval end logic.");
                _finalizingNativeResult = true;
                // This session releases the client/apply checkpoint on result
                // publication, and permits physical server teardown only after
                // the host's aftermath acknowledgement. Waiting for teardown
                // here would deadlock that existing lifecycle. Finalize using
                // the original end callback at this authoritative result boundary;
                // its later cleanup invocation is origin-idempotent.
                _nativeEndCallback.Invoke(_nativeEndLogic, null);
                PublishResult(missionResult, _declaredEnemyRetreated);
            }
            catch (Exception ex)
            {
                Failure = "naval-original-result-publication-failed";
                ModLogger.Error("CoopOpenSea: original naval outcome could not be published.", ex);
            }
            finally { _finalizingNativeResult = false; }
        }

        private void OnOriginalOriginOutcome(CoopOpenSeaTroopOrigin origin)
        {
            if (origin == null || !_ownedOrigins.Contains(origin))
                throw new InvalidOperationException("An unowned naval origin attempted to record an outcome.");
            if (origin.Outcome != CoopOpenSeaTroopOrigin.RemovalOutcome.Routed || !_battleStarted ||
                _resultPublished || Failure != null) return;
            if (Mission.MissionEnded && !_finalizingNativeResult) return;
            _resultEvents.RecordRoutedReserve(origin, origin.EntryId);
            // Routing is terminal even if the engine keeps the player's physical
            // actor until mission cleanup. No new possession may target it.
            foreach (var actor in _active.Keys.Where(a => ReferenceEquals(a.Origin, origin)).ToArray()) _active.Remove(actor);
        }

        private static IEnumerable<CodeInstruction> AdaptOriginalEndPlayer(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            var code = instructions.ToList();
            bool checking = __originalMethod.Name == "CheckIsEnemySideRetreatingOrOneSideDepleted";
            ReplaceOriginalCalls(code, AccessTools.PropertyGetter(typeof(Agent), nameof(Agent.Main)), nameof(CanonicalEndMainAgent), 1);
            if (checking)
            {
                ReplaceOriginalCalls(code, AccessTools.PropertyGetter(typeof(Mission), "MainAgent"), nameof(CanonicalEndAgent), 3);
                ReplaceOriginalCalls(code, AccessTools.PropertyGetter(typeof(Agent), nameof(Agent.IsPlayerControlled)), nameof(IsCanonicalEndPlayerControlled), 1);
            }
            return code;
        }

        private static void ReplaceOriginalCalls(List<CodeInstruction> code, MethodInfo original, string replacement, int expected)
        {
            var calls = code.Where(i => i.Calls(original)).ToArray();
            if (original == null || calls.Length != expected)
                throw new InvalidOperationException("The original naval outcome call shape changed: " + replacement);
            foreach (var call in calls) { call.opcode = OpCodes.Call; call.operand = AccessTools.Method(typeof(CoopOpenSeaDuelArena), replacement); }
        }

        private static Agent CanonicalEndMainAgent() => CanonicalEndAgent(Mission.Current);

        private static Agent CanonicalEndAgent(Mission mission)
        {
            var arena = OwnedDeployment(mission);
            if (arena == null) return mission?.MainAgent;
            var controlled = arena._replicaReadyPeer?.ControlledAgent;
            if (controlled != null && ReferenceEquals(controlled.Team, mission.PlayerTeam) &&
                ReferenceEquals(controlled.Mission, mission) && arena._crewIdentities.ContainsKey(controlled)) return controlled;
            // End conditions remain campaign-relative even when the peer chooses
            // the opposing side. Its selected enemy is never the campaign main.
            return arena._active.Keys.FirstOrDefault(a => a.Origin is CoopOpenSeaTroopOrigin origin &&
                arena._ownedOrigins.Contains(origin) && origin.Crew.Entry.IsPlayerCharacter);
        }

        private static bool IsCanonicalEndPlayerControlled(Agent agent)
        {
            var arena = OwnedDeployment(agent?.Mission);
            return arena == null ? agent.IsPlayerControlled :
                agent.MissionPeer != null && ReferenceEquals(agent.Team, arena.Mission.PlayerTeam) &&
                ReferenceEquals(arena._replicaReadyPeer?.ControlledAgent, agent) &&
                ReferenceEquals(agent.MissionPeer.ControlledAgent, agent) && arena._crewIdentities.ContainsKey(agent);
        }

        private static IEnumerable<CodeInstruction> AdaptOriginalRetreatRemoval(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var calls = code.Where(i => i.operand is MethodInfo method && method.Name == "RemoveShip" &&
                method.DeclaringType.FullName == Logics + "NavalShipsLogic" && method.GetParameters().Length == 1 &&
                method.GetParameters()[0].ParameterType.Name == "MissionShip").ToArray();
            if (calls.Length != 1) throw new InvalidOperationException("The original retreat ship removal boundary changed.");
            calls[0].opcode = OpCodes.Call;
            calls[0].operand = AccessTools.Method(typeof(CoopOpenSeaDuelArena), nameof(RemoveOriginalRetreatedShip));
            return code;
        }

        private static void RemoveOriginalRetreatedShip(MissionBehavior ships, MissionObject ship)
        {
            var arena = OwnedDeployment(ships.Mission);
            var method = arena?._removeNativeShip ?? RequireMethod(ships.GetType(), "RemoveShip", ship.GetType());
            if (arena == null || !ReferenceEquals(arena._ships, ships)) { method.Invoke(ships, new object[] { ship }); return; }
            // The server scene survives immutable publication until the host has
            // applied aftermath. Native cleanup in that interval cannot reopen
            // the published result or fail an otherwise completed encounter.
            if (arena._resultPublished) { method.Invoke(ships, new object[] { ship }); return; }
            if (!arena._battleStarted || arena.Failure != null ||
                !arena._fleet.Any(f => ReferenceEquals(f.Root, ship)))
                throw new InvalidOperationException("Native retreat removal does not belong to the active captured fleet.");
            method.Invoke(ships, new object[] { ship });
            arena._retreatedShips.Add(ship);
        }

        private sealed class CrewRemovalScope
        {
            internal CoopOpenSeaDuelArena Arena;
            internal MissionObject Previous;
        }

        private static void BeforeOriginalCrewShipRemoval(object __instance, MissionObject __0, out CrewRemovalScope __state)
        {
            __state = null;
            var logic = AccessTools.Field(__instance.GetType(), "AgentsLogic").GetValue(__instance) as MissionBehavior;
            var arena = OwnedDeployment(logic?.Mission);
            if (arena == null || !ReferenceEquals(arena._navalAgents, logic)) return;
            var ship = arena._fleet.SingleOrDefault(f => ReferenceEquals(f.Root, __0));
            if (ship == null)
                throw new InvalidOperationException("Original crew removal references an unowned ship.");
            if (!arena._resultPublished)
                foreach (Agent actor in (IEnumerable)AccessTools.Method(__instance.GetType(), "GetActiveAgentsOfShip")
                    .Invoke(__instance, new object[] { __0 }) ?? Array.Empty<Agent>())
                    if (actor.Origin is CoopOpenSeaTroopOrigin origin && arena._ownedOrigins.Contains(origin) &&
                        origin.Outcome == CoopOpenSeaTroopOrigin.RemovalOutcome.None)
                        arena._active[actor] = (origin.Crew, ship);
            __state = new CrewRemovalScope { Arena = arena, Previous = arena._nativeRemovalShip };
            arena._nativeRemovalShip = __0;
        }

        private static Exception FinishOriginalCrewShipRemoval(CrewRemovalScope __state, Exception __exception)
        {
            if (__state != null) __state.Arena._nativeRemovalShip = __state.Previous;
            return __exception;
        }

        private static IEnumerable<CodeInstruction> AdaptOriginalShipRemovalPlayer(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            ReplaceOriginalCalls(code, AccessTools.PropertyGetter(typeof(Agent), nameof(Agent.Main)), nameof(OriginalRemovalPlayer), 1);
            return code;
        }

        private static Agent OriginalRemovalPlayer()
        {
            var arena = OwnedDeployment(Mission.Current);
            if (arena == null || arena._nativeRemovalShip == null) return Agent.Main;
            var agent = arena._replicaReadyPeer?.ControlledAgent;
            return agent != null && ReferenceEquals(agent.Mission, arena.Mission) &&
                agent.MissionPeer != null && ReferenceEquals(agent.MissionPeer.ControlledAgent, agent) &&
                arena._crewIdentities.ContainsKey(agent) ? agent : null;
        }

        private CoopOpenSeaFleetState CaptureOriginalFleetOutcome(string winner, bool enemyRetreated)
        {
            var remaining = new HashSet<MissionObject>(((IEnumerable)_allNativeShips.GetValue(_ships)).Cast<MissionObject>());
            var state = CoopOpenSeaFleetState.Initial(_opening, Binding.Digest);
            state.Revision++;
            state.Outcome = new CoopOpenSeaBattleOutcome { WinnerSide = winner, PlayerSide = PlayerSide, EnemyRetreated = enemyRetreated };
            foreach (var ship in _fleet)
            {
                var campaignSide = ToCampaignSide(ship.Side);
                var result = (campaignSide == BattleSideEnum.Attacker ? state.Attacker : state.Defender)[ship.Slot];
                ApplyDamage(result, ship.Origin);
                result.Retreated = _retreatedShips.Contains(ship.Root);
                result.Captured = !result.Sunk && campaignSide.ToString() != winner && remaining.Contains(ship.Root);
            }
            return state;
        }
    }
}
