using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using CoopSpectator.Infrastructure;
using CoopSpectator.Network.Messages;
using HarmonyLib;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.DedicatedServer
{
    internal sealed partial class CoopOpenSeaDuelArena
    {
        private static bool _nativeDeploymentPatchesInstalled;
        private static bool _nativeFleetDeploymentPatchInstalled;
        private static bool _nativeRaidDeploymentPatchInstalled;
        private CoopOpenSeaTroopSupplier[] _suppliers;
        private MissionBehavior _nativeMission;
        private IMissionAgentSpawnLogic _nativeSpawner;
        private DeploymentMissionController _nativeDeployment;
        private DeploymentHandler _nativeDeploymentHandler;
        private MethodInfo _deploySide;
        private MethodInfo _deployRaidShips;
        private bool _fleetMaterialized;
        private bool _finishingDeployment;
        private MethodInfo _isDeploymentFrameFree, _teleportDeploymentShip;
        private PropertyInfo _deploymentShipObject, _deploymentArea, _deploymentShipIndex;
        private object _deploymentBoundary;
        private bool _battleStarted;
        private readonly HashSet<CoopOpenSeaTroopOrigin> _ownedOrigins = new HashSet<CoopOpenSeaTroopOrigin>();

        // These original handlers are composed once. Their allocator and spawner
        // are the only owners of physical crew creation and reinforcement.
        private IEnumerable<MissionBehavior> CreateOriginalDeployment()
        {
            var playerSide = MissionPlayerSide;
            _suppliers = new CoopOpenSeaTroopSupplier[2];
            for (int index = 0; index < _suppliers.Length; index++)
            {
                var side = (BattleSideEnum)index;
                var campaignSide = ToCampaignSide(side);
                var appearance = _snapshot.Sides.Single(s => string.Equals(s.SideId, campaignSide.ToString(), StringComparison.OrdinalIgnoreCase));
                var members = _crew.Where(c => c.Side == side).ToArray();
                var commander = BattleCommanderResolver.ResolveCommanderEntry(BattleSnapshotRuntimeState.GetState(), campaignSide);
                var general = members.SingleOrDefault(c => c.Entry.EntryId == commander?.EntryId)?.Character;
                var entryOrder = _opening.IsRaid ? _opening.BindRaidEntryOrder(campaignSide == BattleSideEnum.Attacker,
                    members.Select(member => member.Entry)) : null;
                _suppliers[index] = new CoopOpenSeaTroopSupplier(side, side == playerSide, members,
                    appearance.Color, appearance.Color2,
                    string.IsNullOrWhiteSpace(appearance.BannerCode) ? null : new Banner(appearance.BannerCode, appearance.Color, appearance.Color2),
                    general, entryOrder);
                foreach (var origin in _suppliers[index].Troops)
                {
                    _ownedOrigins.Add(origin);
                    origin.TerminalOutcome += OnOriginalOriginOutcome;
                }
            }

            var playerShips = new MBList<IShipOrigin>();
            var enemyShips = new MBList<IShipOrigin>();
            foreach (var ship in _fleet) (ship.Side == playerSide ? playerShips : enemyShips).Add(ship.Origin);
            var limitType = _naval.GetType("NavalDLC.Missions.NavalShipDeploymentLimit", false) ??
                _naval.GetTypes().Single(t => t.Name == "NavalShipDeploymentLimit");
            bool isPlayerAttacker = playerSide == BattleSideEnum.Attacker;
            if (_opening.IsRaid)
            {
                var attackerShips = isPlayerAttacker ? playerShips : enemyShips;
                Type spawnerType = _naval.GetType(Logics + "NavalRaidMissionAgentSpawnLogic", true);
                _nativeSpawner = (IMissionAgentSpawnLogic)Activator.CreateInstance(spawnerType,
                    new IMissionTroopSupplier[] { _suppliers[0], _suppliers[1] }, playerSide, attackerShips,
                    Activator.CreateInstance(limitType, attackerShips.Count), _opening.RaidSelectedCount,
                    _suppliers[(int)BattleSideEnum.Defender].Troops.Count);
                _deployRaidShips = RequireMethod(spawnerType, "DeployAttackerSideShips");
                _nativeDeployment = (DeploymentMissionController)Activator.CreateInstance(
                    _naval.GetType("NavalDLC.Missions.Deployment.NavalRaidDeploymentMissionController", true),
                    new object[] { isPlayerAttacker });
                _nativeDeploymentHandler = (DeploymentHandler)Activator.CreateInstance(
                    _naval.GetType("NavalDLC.Missions.Handlers.NavalRaidDeploymentHandler", true),
                    new object[] { isPlayerAttacker });
                _nativeDeployment.OnAfterSetupTeams += OnOriginalCrewSetup;
                InstallOriginalDeploymentAdapters();
                yield return (MissionBehavior)_nativeSpawner;
                yield return _nativeDeployment;
                yield return _nativeDeploymentHandler;
                yield break;
            }
            _nativeMission = (MissionBehavior)Activator.CreateInstance(_naval.GetType(Logics + "DefaultNavalMissionLogic", true),
                playerShips, new MBList<IShipOrigin>(), enemyShips,
                Activator.CreateInstance(limitType, playerShips.Count), Activator.CreateInstance(limitType, 0),
                Activator.CreateInstance(limitType, enemyShips.Count));
            _deploySide = AccessTools.DeclaredMethod(_nativeMission.GetType(), "DeployBattleSide", new[] { typeof(BattleSideEnum) }) ??
                throw new MissingMethodException("DefaultNavalMissionLogic", "DeployBattleSide");
            _nativeSpawner = (IMissionAgentSpawnLogic)Activator.CreateInstance(
                _naval.GetType(Logics + "DefaultNavalMissionAgentSpawnLogic", true),
                new IMissionTroopSupplier[] { _suppliers[0], _suppliers[1] }, playerSide, playerShips.Count, null);
            _nativeDeployment = (DeploymentMissionController)Activator.CreateInstance(
                _naval.GetType("NavalDLC.Missions.Deployment.NavalDeploymentMissionController", true), new object[] { playerSide == BattleSideEnum.Attacker });
            _nativeDeploymentHandler = (DeploymentHandler)Activator.CreateInstance(
                _naval.GetType("NavalDLC.Missions.Handlers.NavalDeploymentHandler", true), new object[] { playerSide == BattleSideEnum.Attacker });
            _nativeDeployment.OnAfterSetupTeams += OnOriginalCrewSetup;
            InstallOriginalDeploymentAdapters();
            yield return _nativeMission;
            yield return (MissionBehavior)_nativeSpawner;
            yield return _nativeDeployment;
            yield return _nativeDeploymentHandler;
        }

        private sealed class NativeBootstrap : MissionLogic
        {
            private readonly CoopOpenSeaDuelArena _arena;
            internal NativeBootstrap(CoopOpenSeaDuelArena arena) { _arena = arena; }
            public override void OnBehaviorInitialize()
            {
                if (!ReferenceEquals(Mission.GetMissionBehavior<CoopOpenSeaDuelArena>(), _arena))
                    throw new InvalidOperationException("The naval bootstrap lost its exact arena.");
                _arena._releaseMissionModels = CoopOpenSeaPhysicsModels.PrepareMission(_arena._naval);
                if (MissionGameModels.Current.BattleInitializationModel == null)
                    throw new InvalidOperationException("The original battle initialization model is unavailable.");
            }
            public override void EarlyStart()
            {
                if (Mission.SpectatorTeam != null)
                    throw new InvalidOperationException("Native naval crew initialization must precede the spectator team.");
                var attacker = _arena.CreateCampaignTeam(BattleSideEnum.Attacker);
                var defender = _arena.CreateCampaignTeam(BattleSideEnum.Defender);
                attacker.SetIsEnemyOf(defender, true);
                defender.SetIsEnemyOf(attacker, true);
                Mission.PlayerTeam = _arena.MissionPlayerSide == BattleSideEnum.Attacker ? attacker : defender;
                if (_arena._opening.IsRaid)
                {
                    _arena.InitializeRaidTeamAi(attacker);
                    _arena.InitializeRaidTeamAi(defender);
                }
                else
                {
                    _arena._controls.InitializeTeamAi(Mission, attacker);
                    _arena._controls.InitializeTeamAi(Mission, defender);
                }
            }
            public override void AfterStart() { Mission.SetMissionMode(MissionMode.Battle, true); }
        }

        private void InitializeRaidTeamAi(Team team)
        {
            var component = (TeamAIComponent)Activator.CreateInstance(
                _naval.GetType(team.IsAttacker ? "NavalDLC.Missions.AI.TeamAI.TeamAINavalRaidAttackerComponent" :
                    "TaleWorlds.MountAndBlade.TeamAINavalRaidDefenderComponent", true), Mission, team, 5f, 1f);
            team.AddTeamAI(component, false);
            team.AddTacticOption(new TacticCharge(team));
            if (team.IsDefender)
                team.AddTacticOption((TacticComponent)Activator.CreateInstance(
                    _naval.GetType("TaleWorlds.MountAndBlade.TacticNavalRaidDefense", true), team));
            team.QuerySystem.Expire();
            team.ResetTactic();
        }

        // Stock gives raid defenders the campaign behaviour set only off-network,
        // while its raid defence tactic sets BehaviorNavalRaidHoldChokePoint on
        // every host and throws on the multiplayer set.
        private static bool RaidDefenderUsesNetworkBehaviors() =>
            GameNetwork.IsServer && OwnedDeployment(Mission.Current)?.IsNativeRaid != true;

        private static IEnumerable<CodeInstruction> AdaptRaidDefenderBehaviors(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var isServer = AccessTools.PropertyGetter(typeof(GameNetwork), nameof(GameNetwork.IsServer));
            if (code.Count(instruction => instruction.Calls(isServer)) != 1)
                throw new InvalidOperationException("The original raid defender behaviour selection differs.");
            foreach (var instruction in code)
            {
                if (instruction.Calls(isServer))
                    instruction.operand = AccessTools.Method(typeof(CoopOpenSeaDuelArena), nameof(RaidDefenderUsesNetworkBehaviors));
                yield return instruction;
            }
        }

        private static CoopOpenSeaDuelArena OwnedDeployment(Mission mission)
        {
            if (!GameNetwork.IsServer || mission == null || !ReferenceEquals(mission, Mission.Current)) return null;
            var arena = mission.GetMissionBehavior<CoopOpenSeaDuelArena>();
            return arena != null && ReferenceEquals(arena.Mission, mission) ? arena : null;
        }

        private void PrepareShipPlacement()
        {
            if (_teleportDeploymentShip != null) return;
            var logic = _controls.ShipsLogicType;
            var ship = _controls.ShipType;
            var boundary = logic.GetNestedType("NavalBoundaryCheckType", BindingFlags.Public) ??
                throw new MissingMemberException(logic.FullName, "NavalBoundaryCheckType");
            _deploymentBoundary = Enum.Parse(boundary, "DeploymentBoundary");
            _deploymentShipObject = ship.GetProperty("MissionShipObject");
            _deploymentArea = _deploymentShipObject?.PropertyType.GetProperty("DeploymentArea");
            _deploymentShipIndex = ship.GetProperty("Index");
            _isDeploymentFrameFree = logic.GetMethod("IsShipFrameCollisionFree", new[] {
                typeof(MatrixFrame).MakeByRefType(), typeof(Vec2).MakeByRefType(),
                typeof(bool), boundary, typeof(Team), typeof(float), typeof(int) });
            var teleport = logic.GetMethod("TeleportShip", new[] {
                ship, typeof(MatrixFrame), typeof(bool), typeof(bool), typeof(bool) });
            if (_deploymentArea?.PropertyType != typeof(Vec2) || _deploymentShipIndex?.PropertyType != typeof(int) ||
                _isDeploymentFrameFree?.ReturnType != typeof(bool) || teleport?.ReturnType != typeof(void))
                throw new MissingMemberException("The original naval deployment placement methods differ.");
            _teleportDeploymentShip = teleport;
        }

        private bool TryPlaceDeploymentShips(Team team, FleetShip[] ships, Vec2 target, bool face)
        {
            if (_battleStarted || _finishingDeployment || _nativeDeployment?.TeamSetupOver != true ||
                Mission.IsDeploymentFinished || Mission.MissionEnded || Failure != null || _resultPublished || _deployment == null ||
                ships.Length == 0 ||
                _fleet.Count(ship => ReferenceEquals(CurrentShipFormation(ship)?.Team, team) ||
                    ReferenceEquals(ship.Reserve?.Team, team)) < 2 ||
                (!face && !IsDeploymentDestination(team, target)))
                return false;

            PrepareShipPlacement();
            var frames = ships.Select(DeploymentFrame).ToArray();
            var center = Vec2.Zero;
            foreach (var frame in frames) center += frame.origin.AsVec2;
            var delta = target - center / frames.Length;
            if (delta.LengthSquared < 0.01f) return !face;
            var forward = face ? delta.Normalized() : Vec2.Zero;

            for (int i = 0; i < frames.Length; i++)
            {
                if (face)
                {
                    var previous = frames[i].rotation.f.AsVec2;
                    float turn = (float)Math.Atan2(previous.x * forward.y - previous.y * forward.x,
                        previous.x * forward.x + previous.y * forward.y);
                    frames[i].rotation.RotateAboutUp(turn);
                }
                else
                {
                    frames[i].origin.x += delta.x;
                    frames[i].origin.y += delta.y;
                }
                if (!IsDeploymentFrameFree(team, ships[i], frames[i])) return false;
            }
            // The engine's first pass checks against current hulls. Turning two
            // ships can also make their proposed frames intersect each other.
            if (face && frames.Length > 1 && !AreDeploymentHeadingsSeparated(ships, frames)) return false;

            for (int i = 0; i < frames.Length; i++)
            {
                // Native TeleportShip updates the hull, navigation and crew.
                // A second native search would move ships away from the
                // already validated formation, so use the exact frames.
                PlaceDeploymentShip(ships[i], frames[i]);
                ships[i].PlacementRevision = checked(ships[i].PlacementRevision + 1);
                PublishPlacedShip(ships[i]);
            }
            return true;
        }

        private bool ReceiveDeploymentCaptain(Team team, FleetShip target, Formation formation,
            CoopOpenSeaOrderMessage command)
        {
            if (!CanEditDeploymentCrew(team, formation) ||
                _fleet.Count(ship => ReferenceEquals(CurrentShipFormation(ship)?.Team, team)) < 2) return false;

            Agent captain = null;
            if (command.TargetAgent >= 0)
            {
                captain = Mission.MissionNetworkHelper.GetAgentFromIndex(command.TargetAgent, canBeNull: true);
                if (!IsEligibleDeploymentCommander(captain, team) ||
                    _active[captain].Ship.Root.Id != command.TargetShip) return false;
            }
            if (ReferenceEquals(captain, target.DeploymentCommander)) return false;

            target.DeploymentCommander = captain;
            SyncShipCaptains();
            _nextShipUpdate = 0f;
            return true;
        }

        // The perks of the picked captain act on his crew. The pick ends with the
        // deployment; in battle only his fall or absence changes it (CoopNavalShipCaptains).
        private void SyncShipCaptains()
        {
            if (_battleStarted || !_crewSpawned) return;
            foreach (var ship in _fleet)
                if (CurrentShipFormation(ship) is Formation formation)
                    CoopNavalShipCaptains.Choose(formation, GetDeploymentCommander(ship, formation));
        }

        // Once per battle: whose captain perks each crew gets.
        private void LogShipCaptains()
        {
            foreach (var ship in _fleet)
            {
                var formation = CurrentShipFormation(ship);
                if (formation == null) continue;
                var captain = CoopNavalShipCaptains.Of(formation);
                string entry = null;
                if (captain != null) TryResolveCrewEntry(captain, out entry);
                ModLogger.Info("CoopOpenSea: ship captain. Ship=" + ship.Captured.Name + " Side=" + formation.Team.Side +
                    " Formation=" + formation.Index + " Source=" + (captain == null ? "none" :
                        ReferenceEquals(captain, ship.DeploymentCommander) ? "picked" : "original") +
                    " Agent=" + (captain?.Index ?? -1) + " Entry=" + (entry ?? "none"));
            }
        }

        private bool IsEligibleDeploymentCommander(Agent captain, Team team) =>
            captain?.IsActive() == true && ReferenceEquals(captain.Team, team) &&
            _active.TryGetValue(captain, out var record) && record.Crew.Entry.IsHero &&
            !_offFleetCrew.Contains(captain) && captain.Formation != null &&
            ReferenceEquals(CurrentShipFormation(record.Ship), captain.Formation) &&
            captain.Origin is CoopOpenSeaTroopOrigin origin && _ownedOrigins.Contains(origin);

        private Agent GetDeploymentCommander(FleetShip ship, Formation formation) =>
            formation != null && IsEligibleDeploymentCommander(ship.DeploymentCommander, formation.Team)
                ? ship.DeploymentCommander : null;

        private static bool HumanControlledCrew(Agent agent) =>
            agent != null && (agent.MissionPeer != null || !agent.IsAIControlled);

        private bool AreDeploymentHeadingsSeparated(FleetShip[] ships, MatrixFrame[] frames)
        {
            var areas = new Oriented2DArea[frames.Length];
            for (int i = 0; i < frames.Length; i++)
            {
                var center = frames[i].origin.AsVec2;
                var forward = frames[i].rotation.f.AsVec2.Normalized();
                var dimensions = DeploymentDimensions(ships[i]);
                areas[i] = new Oriented2DArea(in center, in forward, in dimensions);
                for (int j = 0; j < i; j++)
                    if (areas[i].Overlaps(in areas[j], 1f)) return false;
            }
            return true;
        }

        private bool IsDeploymentDestination(Team team, Vec2 destination) =>
            _deployment.IsPositionInsideDeploymentBoundaries(team, in destination);

        private static MatrixFrame DeploymentFrame(FleetShip ship) => ship.Root.GameEntity.GetGlobalFrame();

        private bool IsDeploymentFrameFree(Team team, FleetShip ship, MatrixFrame frame)
        {
            var root = ship.Root;
            var dimensions = DeploymentDimensions(ship);
            return (bool)_isDeploymentFrameFree.Invoke(_ships, new[] { (object)frame, dimensions,
                true, _deploymentBoundary, team, 1f, _deploymentShipIndex.GetValue(root) });
        }

        private Vec2 DeploymentDimensions(FleetShip ship) =>
            (Vec2)_deploymentArea.GetValue(_deploymentShipObject.GetValue(ship.Root));

        private void PlaceDeploymentShip(FleetShip ship, MatrixFrame frame)
            => _teleportDeploymentShip.Invoke(_ships, new object[] { ship.Root, frame, false, true, true });

        private void PublishPlacedShip(FleetShip ship)
        {
            var peers = GameNetwork.NetworkPeers.Where(peer => IsSynchronizedNavalPeer(peer) && PeerState(peer) != null).ToArray();
            if (peers.Length == 0) return;
            PrepareDeploymentTransfer();
            var crew = ReadDeploymentCrew(ship)?.Where(agent => agent?.IsActive() == true &&
                ReferenceEquals(agent.Mission, Mission)).ToArray() ?? Array.Empty<Agent>();

            // Native placement moves crew on the server without sending the
            // resulting poses. Send the new hull frame before its crew frames.
            SendShipUpdate(peers, peers.Select(RemoteHelmActor).ToArray(), ship);
            PublishDeploymentCrewFrames(crew, crew.Select(agent => agent.GetWorldFrame().ToGroundMatrixFrame()).ToArray());
        }

        private void InstallOriginalDeploymentAdapters()
        {
            CoopNativeFootIkGuard.EnsureApplied();
            var harmony = new Harmony("com.coopspectator.open-sea-original-deployment");
            void Patch(MethodInfo method, string prefix = null, string postfix = null, string transpiler = null, string finalizer = null)
            {
                if (method == null) throw new MissingMethodException("Original naval deployment contract changed.");
                HarmonyMethod Hook(string name) => name == null ? null : new HarmonyMethod(typeof(CoopOpenSeaDuelArena), name);
                harmony.Patch(method, Hook(prefix), Hook(postfix), Hook(transpiler), Hook(finalizer));
            }
            if (_opening.IsRaid && !_nativeRaidDeploymentPatchInstalled)
            {
                Patch(_deployRaidShips, nameof(AllowOriginalRaidShipDeployment));
                Patch(AccessTools.DeclaredMethod(_naval.GetType("TaleWorlds.MountAndBlade.TeamAINavalRaidDefenderComponent", true),
                    "OnUnitAddedToFormationForTheFirstTime"), transpiler: nameof(AdaptRaidDefenderBehaviors));
                _nativeRaidDeploymentPatchInstalled = true;
            }
            if (!_opening.IsRaid && !_nativeFleetDeploymentPatchInstalled)
            {
                Patch(_deploySide, nameof(AllowOriginalSideDeployment));
                _nativeFleetDeploymentPatchInstalled = true;
            }
            if (_nativeDeploymentPatchesInstalled) return;
            Patch(AccessTools.DeclaredMethod(typeof(DeploymentMissionController), "OnMissionTick"), nameof(AllowOriginalCrewSetup));
            Patch(AccessTools.DeclaredMethod(typeof(MissionPeer), nameof(MissionPeer.TickInactivityStatus)),
                nameof(AllowOriginalInactivityCheck));
            Patch(AccessTools.DeclaredMethod(typeof(DeploymentMissionController), "FinishDeployment"), nameof(AllowOriginalDeploymentFinish),
                transpiler: nameof(AdaptOriginalDeploymentPlayer));
            Patch(AccessTools.DeclaredMethod(typeof(DeploymentMissionController), "SetupTeams"), transpiler: nameof(AdaptOriginalDeploymentPlayer));
            var spawnContext = _naval.GetType(Logics + "NavalTeamSideSpawnContext", true);
            _allocateTeamWithoutPlayer = AccessTools.DeclaredMethod(spawnContext, "AllocateAndDeployInitialTroopsOfTeam") ??
                throw new MissingMethodException(spawnContext.FullName, "AllocateAndDeployInitialTroopsOfTeam");
            Patch(AccessTools.DeclaredMethod(spawnContext, "AllocateAndDeployInitialTroopsOfPlayerTeam"), nameof(AllocateWoundedHostTeam));
            foreach (string name in new[] { "HideAgentsOfSide", "UnhideAgentsOfSide" })
                Patch(AccessTools.DeclaredMethod(typeof(DeploymentMissionController), name), nameof(AllowDeploymentVisuals));
            Patch(_spawnShip, nameof(BeforeOriginalShipSpawn), nameof(AfterOriginalShipSpawn), finalizer: nameof(FinishOriginalShipSpawn));
            Patch(AccessTools.DeclaredMethod(typeof(Mission), nameof(Mission.SpawnTroop)), postfix: nameof(AfterOriginalTroopSpawn));
            Patch(AccessTools.DeclaredMethod(_navalAgents.GetType(), "InvokeAgentAddedToShip"), postfix: nameof(AfterOriginalShipCrewAdded));
            Patch(AccessTools.DeclaredMethod(_controls.HelmMachineType, "OnTick"),
                prefix: nameof(BeforeOriginalHelmTick), transpiler: nameof(AdaptOriginalHelmPlayer), postfix: nameof(AfterOriginalHelmTick));
            Patch(AccessTools.DeclaredMethod(typeof(MissionNetworkComponent), "HandleClientEventRequestUseObject"),
                prefix: nameof(AllowOriginalNavalStationUseRequest));
            InstallNavalOrderPacketGuards(harmony);
            InstallHelmBallistaCredit(harmony);
            InstallHullFireImpactPublication(harmony);
            InstallCollisionDamageTrace(harmony);
            InstallCollisionImpactPublication(harmony);
            CoopOpenSeaNativeControls.InstallClimbingLifecycle(harmony);
            _nativeDeploymentPatchesInstalled = true;
        }

        private static bool AllowOriginalCrewSetup(DeploymentMissionController __instance)
        {
            var arena = OwnedDeployment(__instance.Mission);
            if (arena == null || !ReferenceEquals(arena._nativeDeployment, __instance)) return true;
            return arena.Failure == null && arena.ManifestBytes != null && arena._fleetMaterialized &&
                arena._replicaReadyPeer?.IsSynchronized == true && arena.IsHost(arena._replicaReadyPeer) &&
                arena._replicaReadyPeer.GetComponent<MissionPeer>() != null;
        }

        // Fleet orders, camera movement and ship controls are valid activity
        // even when the possessed fighter's movement inputs stay unchanged.
        private static bool AllowOriginalInactivityCheck() => OwnedDeployment(Mission.Current) == null;

        private static bool AllowOriginalDeploymentFinish(DeploymentMissionController __instance)
        {
            var arena = OwnedDeployment(__instance.Mission);
            return arena == null || !ReferenceEquals(arena._nativeDeployment, __instance) ||
                (arena._finishingDeployment && !arena._battleStarted && arena.Failure == null && __instance.TeamSetupOver);
        }

        private static bool AllowDeploymentVisuals(DeploymentMissionController __instance)
        {
            var arena = OwnedDeployment(__instance.Mission);
            return arena == null || !ReferenceEquals(arena._nativeDeployment, __instance);
        }

        private static IEnumerable<CodeInstruction> AdaptOriginalDeploymentPlayer(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var initial = AccessTools.PropertyGetter(typeof(Mission), "InitialPlayerAgent");
            var controller = AccessTools.PropertySetter(typeof(Agent), nameof(Agent.Controller));
            var initialCalls = code.Where(i => i.Calls(initial)).ToArray();
            var controllerCalls = code.Where(i => i.Calls(controller)).ToArray();
            if (initialCalls.Length != 1 || controllerCalls.Length != 1)
                throw new InvalidOperationException("The original deployment player/controller call shape changed.");
            initialCalls[0].opcode = OpCodes.Call;
            initialCalls[0].operand = AccessTools.Method(typeof(CoopOpenSeaDuelArena), nameof(OriginalDeploymentPlayer));
            controllerCalls[0].opcode = OpCodes.Call;
            controllerCalls[0].operand = AccessTools.Method(typeof(CoopOpenSeaDuelArena), nameof(SetOriginalDeploymentPlayerController));
            return code;
        }

        private static Agent OriginalDeploymentPlayer(Mission mission)
        {
            var arena = OwnedDeployment(mission);
            if (arena == null) return mission.InitialPlayerAgent;
            var player = arena._active.Keys.SingleOrDefault(a => a.Origin is CoopOpenSeaTroopOrigin origin &&
                arena._ownedOrigins.Contains(origin) && origin.Crew.Entry.IsPlayerCharacter && a.IsActive());
            if (player != null) return player;
            if (!arena._hostWounded)
                throw new InvalidOperationException("Original deployment did not materialize the protected campaign player.");
            // A wounded host has no fighter. The stock controller only pauses this agent
            // and toggles its detachment flag around deployment, so one crew member
            // of the host team stands in for both calls.
            if (arena._deploymentStandIn?.IsActive() != true || !arena._active.ContainsKey(arena._deploymentStandIn))
                arena._deploymentStandIn = arena._active.Keys.Where(a => a.IsActive() &&
                        ReferenceEquals(a.Team, mission.PlayerTeam) && a.Origin is CoopOpenSeaTroopOrigin origin &&
                        arena._ownedOrigins.Contains(origin)).OrderBy(a => a.Index).FirstOrDefault() ??
                    throw new InvalidOperationException("Original deployment has no crew to stand in for the wounded host.");
            return arena._deploymentStandIn;
        }

        private static MethodInfo _allocateTeamWithoutPlayer;

        // The stock player-team allocation reserves the campaign player's origin on
        // the flagship and makes that agent its captain; both dereference a missing
        // player. A wounded host has no origin, so its team takes the stock
        // allocation every other team already uses.
        private static bool AllocateWoundedHostTeam(object __instance)
        {
            if (OwnedDeployment(Mission.Current)?._hostWounded != true) return true;
            _allocateTeamWithoutPlayer.Invoke(__instance, null);
            return false;
        }

        private static void SetOriginalDeploymentPlayerController(Agent agent, AgentControllerType controller)
        {
            var arena = OwnedDeployment(agent?.Mission);
            if (arena != null && agent.Origin is CoopOpenSeaTroopOrigin origin && arena._ownedOrigins.Contains(origin))
                controller = agent.MissionPeer == null ? AgentControllerType.AI : AgentControllerType.None;
            agent.Controller = controller;
        }

        private static bool AllowOriginalSideDeployment(MissionBehavior __instance, BattleSideEnum __0)
        {
            var arena = OwnedDeployment(__instance.Mission);
            if (arena == null || !ReferenceEquals(arena._nativeMission, __instance) || !arena._fleetMaterialized) return true;
            arena.VerifyOriginalFleet(__0);
            return false;
        }

        private static bool AllowOriginalRaidShipDeployment(MissionBehavior __instance)
        {
            var arena = OwnedDeployment(__instance.Mission);
            if (arena == null || !arena.IsNativeRaid || !ReferenceEquals(arena._nativeSpawner, __instance) ||
                !arena._fleetMaterialized) return true;
            arena.VerifyOriginalFleet(BattleSideEnum.Attacker);
            return false;
        }

        private static void BeforeOriginalShipSpawn(MissionBehavior __instance, Formation __0, ref MatrixFrame __1,
            out FleetShip __state)
        {
            __state = null;
            var arena = OwnedDeployment(__instance.Mission);
            if (arena == null || !ReferenceEquals(arena._ships, __instance)) return;
            var team = __0?.Team;
            if (team == null || !ReferenceEquals(team.Mission, arena.Mission) ||
                !(ReferenceEquals(team, arena.Mission.AttackerTeam) || ReferenceEquals(team, arena.Mission.DefenderTeam)) ||
                !ReferenceEquals(team.GetFormation((FormationClass)__0.Index), __0))
                throw new InvalidOperationException("Original naval formation has no protected mission team.");
            var assignment = RequireMethod(__instance.GetType(), "GetShipAssignment", typeof(TeamSideEnum), typeof(FormationClass))
                .Invoke(__instance, new object[] { team.TeamSide, __0.FormationIndex });
            var origin = assignment?.GetType().GetProperty("ShipOrigin")?.GetValue(assignment) as IShipOrigin;
            var ship = arena._fleet.SingleOrDefault(s => ReferenceEquals(s.Origin, origin)) ??
                throw new InvalidOperationException("Original naval factory requested an uncaptured ship.");
            bool restoring = ReferenceEquals(arena._restoringReserve, ship) && ship.Reserve != null &&
                arena.NativePoolContains(ship);
            if (arena._spawningShip != null || team.Side != ship.Side ||
                (!restoring && (arena._fleetMaterialized || ship.Root != null || __0.Index != ship.Slot)))
                throw new InvalidOperationException("Original naval formation differs from the protected replica manifest.");
            if (arena.Mission.Scene.GetWaterLevelAtPosition(__1.origin.AsVec2, true, false) <=
                arena.Mission.Scene.GetTerrainHeight(__1.origin.AsVec2))
                throw new InvalidOperationException("Original naval deployment placed a captured ship outside water.");
            // The original pool already owns the root and its nested objects.
            if (!restoring)
            {
                __state = ship;
                arena._spawningShip = ship;
            }
        }

        private static void AfterOriginalShipSpawn(MissionBehavior __instance, object __result, FleetShip __state)
        {
            if (__state == null) return;
            __state.Root = __result as MissionObject ?? throw new InvalidOperationException("Original naval factory returned no ship.");
        }

        private static Exception FinishOriginalShipSpawn(MissionBehavior __instance, FleetShip __state, Exception __exception)
        {
            var arena = OwnedDeployment(__instance.Mission);
            if (__state != null && arena != null && ReferenceEquals(arena._spawningShip, __state)) arena._spawningShip = null;
            return __exception;
        }

        private void VerifyOriginalFleet(BattleSideEnum side)
        {
            foreach (var ship in _fleet.Where(s => s.Side == side))
            {
                var team = side == BattleSideEnum.Attacker ? Mission.AttackerTeam : Mission.DefenderTeam;
                if (ship.Root == null || !ship.Root.Id.CreatedAtRuntime ||
                    !ReferenceEquals(_controls.ShipType.GetProperty("ShipOrigin").GetValue(ship.Root), ship.Origin) ||
                    !ReferenceEquals(_controls.ShipType.GetProperty("Formation").GetValue(ship.Root), team.GetFormation((FormationClass)ship.Slot)))
                    throw new InvalidOperationException("The original deployed fleet no longer matches its protected manifest.");
            }
        }

        private static void AfterOriginalTroopSpawn(Mission __instance, IAgentOriginBase __0, Agent __result)
        {
            var arena = OwnedDeployment(__instance);
            if (arena == null || !(__0 is CoopOpenSeaTroopOrigin origin)) return;
            if (!arena._ownedOrigins.Contains(origin) || __result == null || !ReferenceEquals(__result.Origin, origin))
                throw new InvalidOperationException("Original spawning lost the protected naval troop origin.");
            arena._resultEvents.BindPhysicalActor(origin, __result, origin.EntryId);
            arena._crewIdentities.Add(__result, origin.EntryId);
            if (arena.IsNativeRaid && origin.Crew.Side == BattleSideEnum.Defender)
            {
                if (!ReferenceEquals(__result.Team, arena.Mission.DefenderTeam))
                    throw new InvalidOperationException("The native raid put a shore troop on the wrong campaign team.");
                arena._active.Add(__result, (origin.Crew, null));
            }
            if (origin.LastHealth.HasValue) __result.Health = Math.Min(__result.HealthLimit, origin.LastHealth.Value);
        }

        private static void AfterOriginalShipCrewAdded(MissionBehavior __instance, Agent __0, MissionObject __1)
        {
            var arena = OwnedDeployment(__instance.Mission);
            if (arena == null || !ReferenceEquals(arena._navalAgents, __instance)) return;
            if (!(__0.Origin is CoopOpenSeaTroopOrigin origin) || !arena._ownedOrigins.Contains(origin) ||
                !arena._crewIdentities.ContainsKey(__0))
                throw new InvalidOperationException("Original naval assignment contains an unbound crew member.");
            var ship = arena._fleet.Single(s => ReferenceEquals(s.Root, __1));
            arena._active[__0] = (origin.Crew, ship);
        }

        private void OnOriginalCrewSetup()
        {
            if (Failure != null || _crewSpawned) return;
            VerifyOriginalFleet(BattleSideEnum.Attacker);
            VerifyOriginalFleet(BattleSideEnum.Defender);
            if (!IsNativeRaid)
                foreach (var ship in _fleet) _controls.PrepareClimbingMachines(ship.Root);
            OriginalDeploymentPlayer(Mission);
            _crewSpawned = true;
            CoopBattlePhaseRuntimeState.SetPhase(CoopBattlePhase.SideSelection, "CoopOpenSea original deployment ready", Mission, true);
            ModLogger.Info("CoopOpenSea: original fleet crew deployment ready for " + Binding.OpeningId + ".");
        }

        internal bool ReceiveBattleStart(NetworkCommunicator peer, CoopOpenSeaStartBattle command)
        {
            if (OwnedDeployment(Mission) != this || command?.IsValid() != true || command.OpeningId != Binding.OpeningId ||
                !_crewSpawned || _resultPublished || Failure != null || Mission.MissionEnded || _battleStarted || _finishingDeployment ||
                !ReferenceEquals(peer, _replicaReadyPeer) || !IsHost(peer) || peer.IsSynchronized != true ||
                _nativeDeployment?.TeamSetupOver != true) return false;
            var agent = peer.GetComponent<MissionPeer>()?.ControlledAgent;
            if (agent?.IsActive() != true || !ReferenceEquals(agent, peer.ControlledAgent) ||
                !ReferenceEquals(agent.Mission, Mission) || !_active.ContainsKey(agent) ||
                agent.Index != command.OwnerIndex || agent.Team?.Side != command.Side || command.Side != HostSelection?.Side ||
                !TryResolveCrewEntry(agent, out string entry) || entry != command.EntryId || entry != HostSelection?.EntryId) return false;
            try
            {
                _finishingDeployment = true;
                // Nobody is seated here. Fighters the commander left without a ship sit
                // the battle out, as the original deployment leaves them.
                // Let original deployment finish establish its own team state,
                // then bind the selected remote commander again on the next tick.
                ReleaseAllOrderRoles(true);
                // Deployment end hands out the captain's ammunition perks.
                SyncShipCaptains();
                _nativeDeploymentHandler.FinishDeployment();
                if (!Mission.IsDeploymentFinished) throw new InvalidOperationException("Original deployment did not finish.");
                _battleStarted = true;
                LogShipCaptains();
                if (IsNativeRaid && _nativeEndLogic is BattleEndLogic raidEnd)
                    raidEnd.ChangeCanCheckForEndCondition(true);
                _nextOrderAuthorityCheck = 0;
                CoopBattlePhaseRuntimeState.SetPhase(CoopBattlePhase.BattleActive, "CoopOpenSea authenticated original deployment finish", Mission);
                return true;
            }
            catch (Exception ex)
            {
                Failure = "naval-original-deployment-finish-failed";
                ModLogger.Error("CoopOpenSea: original deployment could not finish.", ex);
                return false;
            }
            finally { _finishingDeployment = false; }
        }
    }
}
