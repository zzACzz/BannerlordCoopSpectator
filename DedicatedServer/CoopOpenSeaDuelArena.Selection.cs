using System;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using HarmonyLib;
using CoopSpectator.Infrastructure;
using CoopSpectator.MissionBehaviors;
using CoopSpectator.Network.Messages;
using NetworkMessages.FromServer;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.DedicatedServer
{
    internal sealed partial class CoopOpenSeaDuelArena
    {
        private sealed class NavalPeerState
        {
            internal bool ReplicasReady;
            // Selection messages use campaign sides. The peer's team and
            // possession checks use the mission side stored here.
            internal BattleSideEnum Side = BattleSideEnum.None;
            internal string EntryId;
            internal int FleetRevision;
            internal int LastBoardingSequence;
            internal int LastBallistaSequence;
            internal int LastOrderSequence;
            internal CoopOpenSeaOrderRole OrderRole;
            internal CoopOpenSeaOrderAuthority PublishedOrderAuthority;
        }

        private readonly Dictionary<NetworkCommunicator, NavalPeerState> _navalPeers =
            new Dictionary<NetworkCommunicator, NavalPeerState>();

        private NavalPeerState PeerState(NetworkCommunicator peer) =>
            peer != null && _navalPeers.TryGetValue(peer, out var state) ? state : null;

        private NavalPeerState HostSelection => PeerState(_replicaReadyPeer);

        internal void RecordManifestDelivery(NetworkCommunicator peer)
        {
            if (!_navalPeers.ContainsKey(peer))
                _navalPeers.Add(peer, new NavalPeerState());
        }

        internal void ReleaseNavalPeer(NetworkCommunicator peer)
        {
            var state = PeerState(peer);
            if (state == null) return;
            try { ReleaseOrderRole(state, Mission != null && !Mission.MissionEnded); }
            catch (Exception ex)
            {
                _orderAuthorityFailed = true;
                ModLogger.Error("CoopOpenSea: disconnected commander role could not be released.", ex);
            }
            _navalPeers.Remove(peer);
            if (ReferenceEquals(peer, _replicaReadyPeer) || Mission == null || Mission.MissionEnded || _resultPublished) return;
            var agent = peer.ControlledAgent;
            if (agent?.IsActive() != true || !_active.ContainsKey(agent)) return;
            var missionPeer = peer.GetComponent<MissionPeer>();
            if (missionPeer == null || !ReferenceEquals(agent.MissionPeer, missionPeer)) return;

            // Release the guest before native disconnect handling kills its
            // controlled agent. The original campaign roster keeps this unit.
            agent.StopUsingGameObject(true, Agent.StopUsingGameObjectFlags.AutoAttachAfterStoppingUsingGameObject);
            agent.ClearTargetFrame();
            agent.MissionPeer = null;
            agent.SetOwningAgentMissionPeer(null);
            agent.Controller = AgentControllerType.AI;
            agent.SetAutomaticTargetSelection(true);
            agent.SetIsAIPaused(!_battleStarted);
        }

        // Any player may take any free fighter, the host's hero included, as in a
        // land battle. Nothing else here assumes that the host plays the hero:
        // the end conditions follow the host's own fighter (CanonicalEndAgent),
        // deployment sets a controller by the fighter's peer, the right to give
        // orders comes from the fighter's entry, and only the host starts the battle.
        private bool CanSelectCrew(NetworkCommunicator peer, Agent agent, CoopOpenSeaDuelCrew crew) =>
            agent.IsActive() && agent.IsAIControlled && agent.MissionPeer == null && !_offFleetCrew.Contains(agent);

        private bool SelectionReady(NetworkCommunicator peer, NavalPeerState state, bool transportReady) =>
            transportReady && _crewSpawned && Failure == null && !_resultPublished &&
            !Mission.MissionEnded && IsSynchronizedNavalPeer(peer) && state?.ReplicasReady == true;
        private static readonly bool ControlTraceEnabled =
            Environment.GetEnvironmentVariable("COOPSPECTATOR_NAVAL_CLIENT_CONTROL_TRACE") == "1";
        private readonly CoopOpenSeaTraceWindow _controlTraceWindow = new CoopOpenSeaTraceWindow();
        private int _controlTraceSamples;
        private bool _traceSawBoarding;
        private float _nextBoardingFollowUp;
        private int _boardingFollowUps;

        private void TraceServerControl(NetworkCommunicator peer, FleetShip ship)
        {
            if (!ControlTraceEnabled || Mission == null || !ReferenceEquals(Mission, TaleWorlds.MountAndBlade.Mission.Current) ||
                Mission.MissionEnded || !Mission.MissionBehaviors.Contains(this)) return;
            try
            {
                var agent = peer?.ControlledAgent;
                if (agent == null || !agent.IsActive() || !IsLiveFleetShip(ship)) return;
                TraceBoardingFollowUp();
                if (!_controlTraceWindow.TryTake(ControlTraceEnabled, Mission.CurrentTime, Mission.Mode == MissionMode.Battle,
                        _fleet.Any(item => CoopOpenSeaMotionTrace.Moving(item.LastVisualState)) || FindPilotedShip(peer) != null,
                        _fleet.Any(item => item.TraceBridgeCount > 0), out string tracePhase))
                    return;
                _controlTraceSamples++;
                string motion = CoopOpenSeaMotionTrace.Capture(ControlTraceEnabled, Mission, this, Binding.OpeningId,
                    "server", tracePhase, agent, _fleet.Where(IsLiveFleetShip).Select(item => new CoopOpenSeaMotionTrace.Ship
                    { Root = item.Root, State = item.LastVisualState, DisplayTime = item.LastVisualTime, Bridges = item.TraceBridgeCount }));
                CoopOpenSeaMotionTrace.Write(motion);
                ModLogger.Info("CoopOpenSea server control trace: sample=" + _controlTraceSamples +
                    " agent=" + agent.Index + " controller=" + agent.Controller + " flags=" + agent.GetAgentFlags() +
                    " movement=" + agent.MovementFlags + " vector=" + agent.MovementInputVector +
                    " look=" + agent.LookDirection + " combat=" + agent.CombatActionsEnabled +
                    " used=" + (agent.CurrentlyUsedGameObject?.GetType().FullName ?? "none"));
                TraceManagedShip(ship);
            }
            catch (Exception ex)
            {
                ModLogger.Info("CoopOpenSea server control trace unavailable: " + ex.GetType().Name);
            }
        }

        private void TraceBoardingFollowUp()
        {
            if (!_battleStarted || _boardingFollowUps >= 12) return;
            float now = Mission.CurrentTime;
            if (!_traceSawBoarding)
            {
                if (!_fleet.Any(ship => ship.TraceBridgeCount > 0)) return;
                _traceSawBoarding = true;
                _nextBoardingFollowUp = now + 35f;
                return;
            }
            if (now < _nextBoardingFollowUp) return;
            _boardingFollowUps++;
            _nextBoardingFollowUp = now + 15f;
            foreach (var ship in _fleet.Where(IsLiveFleetShip))
            {
                var formation = CurrentShipFormation(ship);
                var order = ManagedField(ship.Root, "<ShipOrder>k__BackingField");
                var boardingTarget = ManagedField(order, "_boardingTargetShip") as MissionObject;
                var target = ManagedField(order, "_targetShip") as MissionObject;
                ModLogger.Info("CoopOpenSea boarding follow-up: ship=" + ship.Root.Id.Id +
                    " side=" + formation?.Team.Side + " crew=" + (formation?.CountOfUnits ?? 0) +
                    " hull=" + ship.Origin.HitPoints + " bridges=" + ship.TraceBridgeCount +
                    " moving=" + CoopOpenSeaMotionTrace.Moving(ship.LastVisualState) +
                    " helm=" + (ship.LastVisualState?.Helm?.Pilot ?? -1) +
                    " order=" + ManagedValue(ManagedField(order, "<MovementOrderEnum>k__BackingField")) +
                    " target=" + (target?.Id.Id ?? -1) + " boardingTarget=" + (boardingTarget?.Id.Id ?? -1) +
                    " cuttingLoose=" + ManagedValue(ManagedField(order, "_cutLooseOrderActive")));
            }
        }

        private string[] SelectableCrew(NetworkCommunicator peer, BattleSideEnum missionSide) => _active
            .Where(pair => pair.Value.Crew.Side == missionSide && CanSelectCrew(peer, pair.Key, pair.Value.Crew))
            .Select(pair => pair.Value.Crew.Entry.EntryId).Distinct(StringComparer.Ordinal).ToArray();

        internal void CustomizeSelectionStatus(NetworkCommunicator peer,
            CoopBattleEntryStatusBridgeFile.EntryStatusSnapshot status, bool transportReady)
        {
            if (status == null)
                return;
            var selection = PeerState(peer);
            var selectedSide = ToCampaignSide(selection?.Side ?? BattleSideEnum.None);
            bool ready = SelectionReady(peer, selection, transportReady);
            bool active = peer?.ControlledAgent?.IsActive() == true;
            string[] attacker = ready ? SelectableCrew(peer, ToMissionSide(BattleSideEnum.Attacker)) : Array.Empty<string>();
            string[] defender = ready ? SelectableCrew(peer, ToMissionSide(BattleSideEnum.Defender)) : Array.Empty<string>();
            string[] selected = selectedSide == BattleSideEnum.Attacker ? attacker :
                selectedSide == BattleSideEnum.Defender ? defender : Array.Empty<string>();
            string selectedEntryId = selection?.EntryId;
            if (ready && !active && !selected.Contains(selectedEntryId, StringComparer.Ordinal))
                selectedEntryId = null;
            string side = selectedSide == BattleSideEnum.None ? string.Empty : selectedSide.ToString();
            status.BattleDataReady = ready;
            status.BattleDataReadinessStage = !ready ? "NavalMaterialization" : active ? "ActiveControl" : "RespawnSelection";
            status.BattleDataReadinessReason = ready ? string.Empty : "Waiting for the exact naval crew and snapshot.";
            status.HasAgent = active;
            status.CanRespawn = ready && !active && selected.Length > 0;
            status.CanStartBattle = ready && active && IsHost(peer) && !_battleStarted && !_finishingDeployment &&
                _nativeDeployment?.TeamSetupOver == true;
            status.LifecycleState = active ? "Alive" : ready ? "Respawnable" : "Loading";
            status.LifecycleSource = "OwnedOpenSeaSelection";
            status.RequestedSide = status.AssignedSide = status.IntentSide = status.SelectionRequestSide = side;
            status.SelectedEntryId = status.IntentTroopOrEntryId = status.SelectionRequestEntryId = selectedEntryId ?? string.Empty;
            status.SelectedTroopId = status.SelectionRequestTroopId = string.Empty;
            status.SpawnStatus = active ? "Spawned" : "SelectionReady";
            status.SpawnRequestEntryId = active ? selectedEntryId : string.Empty;
            status.SpawnRequestSide = active ? side : string.Empty;
            status.SpawnReason = string.Empty;
            status.AttackerAllowedEntryIds = status.AttackerSelectableEntryIds =
                CoopBattleEntryStatusBridgeFile.SerializeIdList(attacker);
            status.DefenderAllowedEntryIds = status.DefenderSelectableEntryIds =
                CoopBattleEntryStatusBridgeFile.SerializeIdList(defender);
            status.AttackerSelectableEntryCount = attacker.Length;
            status.DefenderSelectableEntryCount = defender.Length;
            status.AttackerSelectableEntrySource = status.DefenderSelectableEntrySource = "OwnedOpenSeaLivingCrew";
            status.AllowedEntryIds = status.SelectableEntryIds = CoopBattleEntryStatusBridgeFile.SerializeIdList(selected);
            status.SelectableEntrySource = "OwnedOpenSeaLivingCrew";
            status.AllowedTroopIds = status.AttackerAllowedTroopIds = status.DefenderAllowedTroopIds = string.Empty;

            // The generic status estimates a winner from mission teams. A
            // reversed raid can publish one only from its completed result.
            if (_opening?.ReversesMissionSides == true)
            {
                status.WinnerSide = _resultPublished && _declaredNativeResult != null
                    ? CampaignWinnerSide(_declaredNativeResult) : string.Empty;
            }
        }

        internal bool TryHandleSelectionRequest(NetworkCommunicator peer, CoopBattleSelectionRequestKind kind,
            BattleSideEnum campaignSide, string entryId, bool transportReady)
        {
            var selection = PeerState(peer);
            if (!SelectionReady(peer, selection, transportReady))
                return false;
            var missionPeer = peer.GetComponent<MissionPeer>();
            if (missionPeer == null)
                return false;

            // Naval clients can identify the fighter on the spawn request itself.
            // Keep targetless requests for older callers that established a selection.
            bool explicitSpawn = kind == CoopBattleSelectionRequestKind.SpawnNow &&
                (campaignSide != BattleSideEnum.None || !string.IsNullOrEmpty(entryId));
            if (explicitSpawn && (string.IsNullOrEmpty(entryId) || selection.Side == BattleSideEnum.None ||
                ToMissionSide(campaignSide) != selection.Side))
                return false;
            string spawnEntry = explicitSpawn ? entryId : selection.EntryId;
            var controlledAgent = peer.ControlledAgent;
            if (controlledAgent?.IsActive() == true)
                return kind == CoopBattleSelectionRequestKind.SpawnNow &&
                    TryResolveCrewEntry(controlledAgent, out string current) && current == spawnEntry;

            if (kind == CoopBattleSelectionRequestKind.Spectate)
            {
                selection.Side = BattleSideEnum.None;
                selection.EntryId = null;
                SetSelectionTeam(peer, missionPeer, Mission.SpectatorTeam);
                return true;
            }
            if (kind == CoopBattleSelectionRequestKind.SelectSide)
            {
                if (campaignSide != BattleSideEnum.Attacker && campaignSide != BattleSideEnum.Defender)
                    return false;
                BattleSideEnum missionSide = ToMissionSide(campaignSide);
                if (SelectableCrew(peer, missionSide).Length == 0)
                    return false;
                selection.Side = missionSide;
                selection.EntryId = null;
                SetSelectionTeam(peer, missionPeer, missionSide == BattleSideEnum.Attacker ? Mission.AttackerTeam : Mission.DefenderTeam);
                return true;
            }
            if (kind == CoopBattleSelectionRequestKind.SelectEntry)
            {
                if (selection.Side == BattleSideEnum.None || ToMissionSide(campaignSide) != selection.Side)
                    return false;
                if (!SelectableCrew(peer, selection.Side).Contains(entryId, StringComparer.Ordinal))
                {
                    // A legacy targetless request following a failed new choice
                    // must not board the previously selected fighter instead.
                    if (selection.EntryId != entryId) selection.EntryId = null;
                    return false;
                }
                selection.EntryId = entryId;
                return true;
            }
            if (kind != CoopBattleSelectionRequestKind.SpawnNow || string.IsNullOrEmpty(spawnEntry))
                return false;
            var target = _active.FirstOrDefault(pair => pair.Value.Crew.Side == selection.Side &&
                pair.Value.Crew.Entry.EntryId == spawnEntry && CanSelectCrew(peer, pair.Key, pair.Value.Crew));
            if (target.Key == null)
                return false;

            // Native ownership messages retain this agent, its current health,
            // equipment and casualty identity. No SpawnAgent or reset occurs.
            // Client Player ownership leaves machine detachments automatically;
            // remote None ownership on the server does not. Release every AI
            // station, including the helm, before ownership changes on either side.
            target.Key.StopUsingGameObject(true, Agent.StopUsingGameObjectFlags.AutoAttachAfterStoppingUsingGameObject);
            // Deck standing places are a detachment without a machine. The original
            // leaves it only for a local player; an agent left there is later handed
            // to a station as if it still had its AI component.
            bool leftDetachment = target.Key.TryAttachToFormation();
            target.Key.ClearTargetFrame();
            target.Key.SetIsAIPaused(false);
            // Automatic target selection stays on, as in the land possession. Turned off
            // here, it did not come back when the fighter was later handed to AI: the
            // fighter defended itself but never picked a target.
            target.Key.MovementInputVector = Vec2.Zero;
            target.Key.MovementFlags = Agent.MovementControlFlag.None;
            target.Key.SetOwningAgentMissionPeer(null);
            // Native MissionPeer selects None on the server for a remote player,
            // and Player on that player's client. TakeControlOfAgent is local SP
            // control and would overwrite the server's remote controller.
            target.Key.MissionPeer = missionPeer;
            missionPeer.ControlledAgent = target.Key;
            missionPeer.FollowedAgent = target.Key;
            // MissionPeer already sets this. Repeating the native peer assignment
            // clears its reciprocal agent link, even when the agent is unchanged.
            if (!ReferenceEquals(peer.ControlledAgent, target.Key))
                peer.ControlledAgent = target.Key;
            selection.EntryId = spawnEntry;
            GameNetwork.BeginModuleEventAsServer(peer);
            GameNetwork.WriteMessage(new SetAgentOwningMissionPeer(target.Key.Index, peer.VirtualPlayer));
            GameNetwork.EndModuleEventAsServer();
            // Possession is independent of battle start. Original deployment
            // releases every anchor and resumes AI only after the start request.
            if (IsHost(peer)) _nativeEndLogic?.OnAgentControllerSetToPlayer(target.Key);
            ModLogger.Info("CoopOpenSea: possessed selected crew. Agent=" + target.Key.Index +
                " Entry=" + selection.EntryId + " Side=" + ToCampaignSide(selection.Side) +
                " LeftDetachment=" + leftDetachment + " Opening=" + Binding.OpeningId);
            return true;
        }

        private void SetSelectionTeam(NetworkCommunicator peer, MissionPeer missionPeer, Team team)
        {
            if (team == null)
                throw new InvalidOperationException("The selected naval team is unavailable.");
            PeerTeamSetter.Invoke(missionPeer, new object[] { team });
            // Naval crew and ship assignments use the mission teams and their
            // TeamSide keys. Peer selection leaves those global keys in place.
            GameNetwork.BeginBroadcastModuleEvent();
            GameNetwork.WriteMessage(new SetPeerTeam(peer, team.TeamIndex));
            GameNetwork.EndBroadcastModuleEvent(GameNetwork.EventBroadcastFlags.None);
        }

        private static IEnumerable<CodeInstruction> AdaptRemoteCrewCount(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var getter = AccessTools.PropertyGetter(typeof(Formation), nameof(Formation.CountOfDetachableNonPlayerUnits));
            var calls = code.Where(instruction => instruction.Calls(getter)).ToArray();
            if (calls.Length != 1)
                throw new InvalidOperationException("The native naval free-crew count call differs.");
            // Replace only this caller. Keep the shared formation getter and the
            // entire original allocation/priority/eligibility algorithm intact.
            calls[0].opcode = OpCodes.Call;
            calls[0].operand = AccessTools.Method(typeof(CoopOpenSeaDuelArena), nameof(CountAvailableNavalCrew));
            return code;
        }

        private static int CountAvailableNavalCrew(Formation formation)
        {
            int count = formation.CountOfDetachableNonPlayerUnits;
            if (count <= 0 || formation.HasPlayerControlledTroop || formation.IsPlayerTroopInFormation)
                return count;
            var mission = formation.Team?.Mission;
            var arena = mission?.GetMissionBehavior<CoopOpenSeaDuelArena>();
            if (arena == null || !ReferenceEquals(arena.Mission, mission) || !ReferenceEquals(mission, Mission.Current))
                return count;
            // Remote ownership uses Controller.None. Formation's controller
            // callback only caches Controller.Player, although GetNextAgent
            // correctly excludes agents with a MissionPeer. Exclude the same
            // remote players so the stock placement-transfer branch
            // remains reachable when every AI crew member is already detached.
            int occupied = arena._navalPeers.Keys.Select(peer => peer.ControlledAgent).Count(controlled =>
                controlled?.MissionPeer != null && ReferenceEquals(controlled.MissionPeer.ControlledAgent, controlled) &&
                arena._active.ContainsKey(controlled) && ReferenceEquals(controlled.Formation, formation) &&
                controlled.IsDetachableFromFormation && formation.UnitsWithoutLooseDetachedOnes.Contains(controlled));
            return Math.Max(0, count - occupied);
        }

        private int _helmAccepted, _helmRejected;
        private string _lastHelmReject;
        private int _rowingTraceSamples;
        private float _nextRowingTrace;
        private static CoopOpenSeaDuelArena _traceOwner;
        private static bool _tracePatched;

        private void InitializeControlTrace()
        {
            foreach (var ship in _fleet)
            {
                ship.TracePhysics = _controls.ShipType.GetProperty("Physics").GetValue(ship.Root);
                ship.TraceOrder = _controls.Order(ship.Root);
                ship.TraceOars = new[] { "LeftSideShipOarMachines", "RightSideShipOarMachines" }
                    .SelectMany(name => ((System.Collections.IEnumerable)_controls.ShipType.GetProperty(name)
                        .GetValue(ship.Root)).Cast<UsableMachine>()).ToArray();
            }
            _traceOwner = this;
            if (_tracePatched) return;
            var harmony = new Harmony("com.coopspectator.naval-managed-control-trace");
            try
            {
                var flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
                var shipTick = _controls.ShipType.GetMethod("OnParallelFixedTick", flags, null, new[] { typeof(float) }, null);
                var physicsTick = _controls.PhysicsType.GetMethod("OnFixedTick", flags, null, new[] { typeof(float) }, null);
                var orderType = _naval.GetType("NavalDLC.Missions.ShipOrder", true);
                var orderTick = orderType.GetMethod("Tick", Type.EmptyTypes);
                var detachmentTick = orderType.GetMethod("ManageShipDetachments", Type.EmptyTypes);
                var nextAgent = orderType.GetMethod("GetNextAgent", flags, null,
                    new[] { typeof(int).MakeByRefType() }, null);
                if (shipTick?.ReturnType != typeof(void) || physicsTick?.ReturnType != typeof(void) ||
                    orderTick?.ReturnType != typeof(void) || detachmentTick?.ReturnType != typeof(void) ||
                    nextAgent?.ReturnType != typeof(Agent))
                    throw new MissingMethodException("The audited fixed-step observation contract is unavailable.");
                harmony.Patch(shipTick, postfix: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(CountShipFixedTick)));
                harmony.Patch(physicsTick, postfix: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(CountPhysicsFixedTick)));
                harmony.Patch(orderTick, postfix: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(CountOrderTick)));
                harmony.Patch(detachmentTick,
                    transpiler: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(ObserveRowingAllocation)),
                    postfix: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(CountDetachmentTick)));
                harmony.Patch(nextAgent,
                    transpiler: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(ObserveRowingEligibility)),
                    postfix: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(CountRowingCandidate)));
                _tracePatched = true;
            }
            catch { harmony.UnpatchAll("com.coopspectator.naval-managed-control-trace"); _traceOwner = null; throw; }
        }

        // Installed only in explicit verbose mode; no native reads or writes.
        private static void CountShipFixedTick(object __instance)
        {
            var owner = _traceOwner;
            if (owner == null) return;
            foreach (var ship in owner._fleet)
                if (ReferenceEquals(ship.Root, __instance)) { Interlocked.Increment(ref ship.ShipFixedTicks); return; }
        }

        private static void CountPhysicsFixedTick(object __instance)
        {
            var owner = _traceOwner;
            if (owner == null) return;
            foreach (var ship in owner._fleet)
                if (ReferenceEquals(ship.TracePhysics, __instance)) { Interlocked.Increment(ref ship.PhysicsFixedTicks); return; }
        }

        private static object ManagedField(object owner, string name) => owner?.GetType().GetField(name,
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(owner);

        private static void CountOrderTick(object __instance)
        {
            var owner = _traceOwner;
            if (owner == null || owner._rowingTraceSamples >= 60) return;
            foreach (var ship in owner._fleet)
                if (ReferenceEquals(ship.TraceOrder, __instance)) { Interlocked.Increment(ref ship.OrderTicks); return; }
        }

        private static void CountDetachmentTick(object __instance)
        {
            var owner = _traceOwner;
            if (owner == null || owner._rowingTraceSamples >= 60) return;
            foreach (var ship in owner._fleet)
                if (ReferenceEquals(ship.TraceOrder, __instance)) { Interlocked.Increment(ref ship.DetachmentTicks); return; }
        }

        // Observe results already computed by the original methods. No duplicate
        // native calls and no changes to the returned predicate or control flow.
        private static IEnumerable<CodeInstruction> ObserveRowingEligibility(IEnumerable<CodeInstruction> source) =>
            ObserveRowingCalls(source, new Dictionary<string, int> {
                { "get_IsAIControlled", 1 }, { "get_IsDetachableFromFormation", 2 },
                { "CanBeAssignedForScriptedMovement", 3 } });

        [HarmonyAfter("com.coopspectator.open-sea-remote-crew-count")]
        private static IEnumerable<CodeInstruction> ObserveRowingAllocation(IEnumerable<CodeInstruction> source)
        {
            var code = source.ToList();
            string countCall = code.Any(instruction => instruction.Calls(
                AccessTools.Method(typeof(CoopOpenSeaDuelArena), nameof(CountAvailableNavalCrew)))) ?
                nameof(CountAvailableNavalCrew) : "get_CountOfDetachableNonPlayerUnits";
            return ObserveRowingCalls(code, new Dictionary<string, int> {
                { "get_IsShipNavmeshDisabled", 0 }, { countCall, -1 },
                { "IsDisabledForBattleSideAI", 5 } });
        }

        private static IEnumerable<CodeInstruction> ObserveRowingCalls(IEnumerable<CodeInstruction> source,
            Dictionary<string, int> stages)
        {
            var code = source.ToList();
            foreach (string name in stages.Keys)
                if (!code.Any(instruction => (instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt) &&
                    instruction.operand is MethodInfo method && method.Name == name))
                    throw new InvalidOperationException("The original rowing observation call is missing: " + name);
            foreach (var instruction in code)
            {
                yield return instruction;
                if ((instruction.opcode != OpCodes.Call && instruction.opcode != OpCodes.Callvirt) ||
                    !(instruction.operand is MethodInfo method) || !stages.TryGetValue(method.Name, out int stage)) continue;
                if (method.ReturnType != (stage < 0 ? typeof(int) : typeof(bool)))
                    throw new InvalidOperationException("The original rowing predicate return type differs.");
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                if (stage >= 0) yield return new CodeInstruction(OpCodes.Ldc_I4, stage);
                yield return new CodeInstruction(OpCodes.Call, AccessTools.DeclaredMethod(typeof(CoopOpenSeaDuelArena),
                    stage < 0 ? nameof(RecordRowingDetachableCount) : nameof(RecordRowingPredicate)));
            }
        }

        private static FleetShip FindRowingTraceShip(object order)
        {
            var owner = _traceOwner;
            if (owner == null || owner._rowingTraceSamples >= 60) return null;
            foreach (var ship in owner._fleet)
                if (ReferenceEquals(ship.TraceOrder, order)) return ship;
            return null;
        }

        private static int RecordRowingDetachableCount(int value, object order)
        {
            var ship = FindRowingTraceShip(order);
            if (ship != null) Volatile.Write(ref ship.TraceDetachableCount, value);
            return value;
        }

        private static bool RecordRowingPredicate(bool value, object order, int stage)
        {
            var ship = FindRowingTraceShip(order);
            if (ship != null) Interlocked.Increment(ref ship.RowingPredicates[stage * 2 + (value ? 1 : 0)]);
            return value;
        }

        private static void CountRowingCandidate(object __instance, Agent __result) =>
            RecordRowingPredicate(__result != null, __instance, 4);

        // Called only under the existing explicit verbose gate. These additions
        // read managed fields/collections, not native agent or entity getters.
        private void TraceRowingOrder(FleetShip ship, CoopOpenSeaHelmInput input)
        {
            if (_rowingTraceSamples >= 60 || Mission.CurrentTime < _nextRowingTrace) return;
            _nextRowingTrace = Mission.CurrentTime + 1f;
            _rowingTraceSamples++;
            try
            {
                var order = ship.TraceOrder;
                ModLogger.Info("CoopOpenSea rowing order trace: sample=" + _rowingTraceSamples +
                    " ship=" + ship.Root.Id.Id + " revision=" + input.ControlRevision + "/" + ship.ControlRevision +
                    " requested=" + input.Oarsmen + " current=" + ManagedValue(ManagedField(order, "<OarsmenLevel>k__BackingField")) +
                    " original=" + ManagedValue(ManagedField(order, "_originalOarsmenLevel")) +
                    " locked=" + ManagedValue(ManagedField(order, "_oarLevelOverridden")) +
                    " needed=" + ManagedValue(ManagedField(order, "<TickDetachmentsNeeded>k__BackingField")) +
                    " orderActive=" + ManagedValue(ManagedField(ship.Root, "<IsShipOrderActive>k__BackingField")) +
                    " deploymentFinished=" + ManagedValue(ManagedField(Mission, "<IsDeploymentFinished>k__BackingField")) +
                    " orderTicks=" + Volatile.Read(ref ship.OrderTicks) +
                    " detachmentTicks=" + Volatile.Read(ref ship.DetachmentTicks) +
                    " detachable=" + Volatile.Read(ref ship.TraceDetachableCount) +
                    " predicates(navmesh,ai,detachable,assignable,selected,stationDisabled;false,true)=" +
                    string.Join(",", ship.RowingPredicates) +
                    " stations=" + string.Join(";", (ship.TraceOars ?? Array.Empty<UsableMachine>()).Select(TraceRowingStation)));
            }
            catch (Exception ex)
            {
                ModLogger.Info("CoopOpenSea rowing order trace unavailable: " + ex.GetType().Name);
            }
        }

        private static string TraceRowingStation(UsableMachine machine)
        {
            // Declaring types are intentional: private base fields are not
            // returned by GetField on the derived naval machine/standing point.
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            object point = typeof(UsableMachine).GetField("<PilotStandingPoint>k__BackingField", fields).GetValue(machine);
            bool used = point != null && typeof(UsableMissionObject).GetField("_userAgent", fields).GetValue(point) != null;
            bool moving = point != null && typeof(UsableMissionObject).GetField("<MovingAgent>k__BackingField", fields).GetValue(point) != null;
            object disabled = typeof(UsableMachine).GetField("<IsDisabledForAI>k__BackingField", fields).GetValue(machine);
            object oar = ManagedField(machine, "_oar");
            return machine.Id.Id + ":disabled=" + disabled + ",used=" + used + ",moving=" + moving +
                ",sitting=" + ManagedValue(ManagedField(machine, "_isPilotSitting")) +
                ",retracting=" + ManagedValue(ManagedField(oar, "<IsRetracting>k__BackingField")) +
                ",extraction=" + ManagedValue(ManagedField(oar, "<Extraction>k__BackingField"));
        }

        private static string ManagedValue(object value, int depth = 0)
        {
            if (value == null) return "null";
            var type = value.GetType();
            if (type.IsEnum) return Convert.ToInt32(value).ToString(CultureInfo.InvariantCulture);
            if (type.IsPrimitive) return Convert.ToString(value, CultureInfo.InvariantCulture);
            if (!type.IsValueType || depth >= 3) return type.Name;
            return "{" + string.Join(",", type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .Select(field => field.Name + "=" + ManagedValue(field.GetValue(value), depth + 1))) + "}";
        }

        private void TraceManagedShip(FleetShip ship)
        {
            var physics = ship.TracePhysics;
            var processor = ManagedField(ship.Root, "_inputProcessor");
            ModLogger.Info("CoopOpenSea managed ship trace: sample=" + _controlTraceSamples + " ship=" + ship.Root.Id.Id +
                " accepted=" + _helmAccepted + " rejected=" + _helmRejected + " lastReject=" + (_lastHelmReject ?? "none") +
                " fresh=" + (ship.HelmInput != null && Mission.CurrentTime - ship.HelmInputAt <= 0.4f) +
                " requested=" + (ship.HelmInput == null ? "none" : ship.HelmInput.Lateral + "/" + ship.HelmInput.Longitudinal + "/" +
                    ship.HelmInput.DoubleTap + "/" + ship.HelmInput.Rudder.ToString(CultureInfo.InvariantCulture) + "/" + ship.HelmInput.Sail) +
                " shipFixed=" + Volatile.Read(ref ship.ShipFixedTicks) + " physicsFixed=" + Volatile.Read(ref ship.PhysicsFixedTicks) +
                " controller=" + ManagedValue(ManagedField(ship.Root, "<Controller>k__BackingField")) +
                " nativeInput=" + ManagedValue(ManagedField(ship.Root, "_inputRecord")) +
                " controllerInput=" + ManagedValue(ManagedField(ManagedField(ship.Root, "<Controller>k__BackingField"), "_inputRecord")) +
                " rowerThrust=" + ManagedValue(ManagedField(processor, "_rowerThrust")) +
                " rowerRotation=" + ManagedValue(ManagedField(processor, "_rowerRotation")) +
                " anchored=" + ManagedValue(ManagedField(physics, "<IsAnchored>k__BackingField")) +
                " floaterVolume=" + ManagedValue(ManagedField(physics, "_totalFloaterVolumeCached")) +
                " force=" + ManagedValue(ManagedField(physics, "_shipForceRecord")) +
                " buoyancy=" + ManagedValue(ManagedField(physics, "_buoyancyComputationResult")));
            object record = ManagedField(physics, "_shipForceRecord");
            var team = ship.Side == BattleSideEnum.Attacker ? Mission.AttackerTeam : Mission.DefenderTeam;
            string pose = "pending";
            if (ship.LastVisualState != null && ship.Root.GameEntity.IsValid)
            {
                // Native-sensitive reads stay within the explicit, bounded trace.
                // Compare current raw/visual body poses at the same sample; the
                // normal replication snapshot can be one update interval older.
                var global = ship.Root.GameEntity.GetGlobalFrame();
                var currentBody = ship.Root.GameEntity.GetBodyWorldTransform();
                var visualBody = ship.Root.GameEntity.GetBodyVisualWorldTransform();
                pose = "body=" + ship.LastBodyFrame.origin + " bodyForward=" + ship.LastBodyFrame.rotation.f +
                    " currentBody=" + currentBody.origin + " currentBodyForward=" + currentBody.rotation.f +
                    " visualBody=" + visualBody.origin + " visualBodyForward=" + visualBody.rotation.f +
                    " global=" + global.origin + " globalForward=" + global.rotation.f +
                    " enginePhysics=" + Mission.Scene.GetEnginePhysicsEnabled() +
                    " frameChanged=" + ship.Root.GameEntity.GetHasFrameChanged() +
                    " batchedKinematic=" + ship.Root.GameEntity.HasBatchedKinematicPhysicsFlag() +
                    " entityFlags=" + ship.Root.GameEntity.EntityFlags +
                    " bodyFlags=" + ship.Root.GameEntity.BodyFlag +
                    " physicsDescriptionFlags=" + ship.Root.GameEntity.PhysicsDescBodyFlag +
                    " physicsState=" + ship.Root.GameEntity.GetPhysicsState() +
                    " dynamicBody=" + ship.Root.GameEntity.HasDynamicRigidBody() +
                    " visible=" + ship.Root.GameEntity.IsVisibleIncludeParents() +
                    " visibleSelf=" + ship.Root.GameEntity.GetVisibilityExcludeParents() +
                    " hasParent=" + ship.Root.GameEntity.Parent.IsValid +
                    " snapshotAge=" + (Mission.CurrentTime - ship.LastVisualTime).ToString(CultureInfo.InvariantCulture) +
                    " kinematics=" + string.Join(",", ship.LastVisualState.Kinematics.Select(value => value.ToString(CultureInfo.InvariantCulture))) +
                    " sails=" + string.Join(";", ship.LastVisualState.Sails.Select(sail => sail.Id + ":" +
                        sail.Setting.ToString(CultureInfo.InvariantCulture) + "/" + sail.Target.ToString(CultureInfo.InvariantCulture))) +
                    // Already captured managed arrays only; existing verbose gate
                    // and bounded phase windows apply to this observation.
                    " rowingTime=" + ship.LastVisualState.SampleTime.ToString("R", CultureInfo.InvariantCulture) +
                    " rowing=" + string.Join(";", ship.LastVisualState.Rowing.Select(side =>
                        string.Join(",", side.Cycle.Select(value => value.ToString("R", CultureInfo.InvariantCulture)))));
            }
            ModLogger.Info("CoopOpenSea propulsion trace: sample=" + _controlTraceSamples + " ship=" + ship.Root.Id.Id +
                " teamAi=" + (team?.TeamAI?.GetType().FullName ?? "none") +
                " left=" + ManagedForceSummary(ManagedField(record, "LeftOarForces")) +
                " right=" + ManagedForceSummary(ManagedField(record, "RightOarForces")) +
                " sailForce=" + ManagedForceSummary(ManagedField(record, "SailForces")) + " " + pose);
        }

        private static string ManagedForceSummary(object value)
        {
            var list = value as System.Collections.IList;
            if (list == null) return "none";
            int count = list.Count, active = 0; Vec3 sum = Vec3.Zero;
            for (int index = 0; index < count; index++)
                if (ManagedField(list[index], "Force") is Vec3 force)
                {
                    if (force.LengthSquared > 0.000001f) active++;
                    sum += force;
                }
            return count + "/" + active + "/" + sum;
        }
    }
}
