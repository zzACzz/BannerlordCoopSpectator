using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using CoopSpectator.Infrastructure;
using CoopSpectator.DedicatedHelper;
using CoopSpectator.Network.Messages;
using HarmonyLib;
using NetworkMessages.FromServer;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Objects;
using TaleWorlds.PlayerServices;

namespace CoopSpectator.DedicatedServer
{
    internal sealed partial class CoopOpenSeaDuelArena : MissionLogic, IBattlePowerCalculationLogic
    {
        private const string Logics = "NavalDLC.Missions.MissionLogics.";
        private static readonly MethodInfo PeerTeamSetter = AccessTools.PropertySetter(typeof(MissionPeer), nameof(MissionPeer.Team));
        private static bool _deploymentPatchInstalled;
        private static bool _prefabGuardInstalled;
        private static bool _abortCleanupGuardInstalled;
        private static bool _shipRemovalGuardInstalled;
        private static bool _ropeVisualTickGuardInstalled;
        private static bool _remoteCrewCountPatchInstalled;
#if COOPSPECTATOR_NATIVE_DATA_PROBE
        private static bool _nativeDataProbeUsed;
#endif
        private readonly Assembly _naval;
        private readonly CoopOpenSeaNativeControls _controls;
        private readonly FleetShip[] _fleet;
        private readonly FleetShip _hostShip;
        private readonly bool _hostWounded;
        private Agent _deploymentStandIn;
        private readonly string _openingJson;
        private readonly CoopOpenSeaOpening _opening;
        private readonly BattleSnapshotMessage _snapshot;
        private readonly CoopOpenSeaDuelCrew[] _crew;
        private readonly Dictionary<Agent, (CoopOpenSeaDuelCrew Crew, FleetShip Ship)> _active =
            new Dictionary<Agent, (CoopOpenSeaDuelCrew Crew, FleetShip Ship)>();
        private readonly Dictionary<Agent, string> _crewIdentities = new Dictionary<Agent, string>();
        private readonly Dictionary<Team, float> _teamPowers = new Dictionary<Team, float>();
        private MissionBehavior _ships;
        private MissionBehavior _navalAgents;
        private MissionDeploymentPlanningLogic _deployment;
        private MethodInfo _spawnShip;
        private float _nextShipUpdate;
        private int _shipRevision;
        private bool _crewSpawned;
        private bool _resultPublished;
        private NetworkCommunicator _replicaReadyPeer;
        private Action _releaseMissionModels;
        private string _startupStep = "not-started";
        private bool _deploymentPathsReady;
        private int _authoredPathCount = -1;
        private FleetShip _spawningShip;
        private MissionBehavior _raidController;

        internal CoopOpenSeaSceneBinding Binding { get; }
        // The whole campaign weather of the opening; the binding carries wind and waves only.
        internal CoopSpectator.Network.Messages.CampaignAtmosphereSnapshotMessage Weather => _opening?.Atmosphere;
        internal string PlayerSide { get; }
        internal BattleSideEnum MissionPlayerSide => ToMissionSide(PlayerSide == "Attacker" ? BattleSideEnum.Attacker : BattleSideEnum.Defender);
        internal string Scene { get; }
        internal string Failure { get; private set; }
        internal byte[] ManifestBytes { get; private set; }
        internal CoopNavalAuthoredGeometry AuthoredGeometry { get; }
        private bool IsNativeRaid => _opening?.IsRaid == true;

        // Engine teams use the raid's tactical roles. Campaign-facing payloads
        // retain the original sides even when those roles are reversed.
        internal static BattleSideEnum MapRaidMissionSide(CoopOpenSeaOpening opening, BattleSideEnum side) =>
            opening?.ReversesMissionSides == true && (side == BattleSideEnum.Attacker || side == BattleSideEnum.Defender)
                ? side.GetOppositeSide() : side;

        private BattleSideEnum ToMissionSide(BattleSideEnum campaignSide) => MapRaidMissionSide(_opening, campaignSide);
        private BattleSideEnum ToCampaignSide(BattleSideEnum missionSide) => MapRaidMissionSide(_opening, missionSide);

        internal CoopOpenSeaDuelArena(CoopOpenSeaOpening opening, CoopOpenSeaSceneBinding binding,
            CoopNavalShipOrigin[] attacker, CoopNavalShipOrigin[] defender, string openingJson, BattleSnapshotMessage snapshot)
        {
            Binding = binding;
            PlayerSide = opening.PlayerSide;
            Scene = opening.Scene;
            _openingJson = openingJson;
            _opening = opening;
            if (opening.IsRaid && (!opening.CanOpenRaid() || !binding.IsRaid))
                throw new InvalidOperationException("The native raid opening does not own a supported raid fleet and scene.");
            _snapshot = snapshot;
            _crew = CoopOpenSeaDuelCrew.Prepare(snapshot, opening);
            _resultEvents = CreateResultEvents();
            _fleet = attacker.Select((origin, index) => new FleetShip(origin, opening.Attacker[index], ToMissionSide(BattleSideEnum.Attacker), index))
                .Concat(defender.Select((origin, index) => new FleetShip(origin, opening.Defender[index], ToMissionSide(BattleSideEnum.Defender), index)))
                .ToArray();
            var hero = CoopOpenSeaDuelCrew.HostEntry(snapshot, opening);
            _hostWounded = hero.WoundedCount > 0;
            var heroSide = ToMissionSide((BattleSideEnum)Enum.Parse(typeof(BattleSideEnum), opening.PlayerSide, true));
            var hostSide = _fleet.Where(ship => ship.Side == heroSide);
            if (!opening.HasShoreHost)
                _hostShip = hostSide.Where(ship => ship.Captured.OwnerId == hero.PartyId)
                    .OrderByDescending(ship => ship.Origin.IsPlayerShip).FirstOrDefault() ??
                    (opening.IsBlockade || opening.IsRaid ? hostSide.OrderBy(ship => ship.Slot).FirstOrDefault() : null) ??
                    throw new InvalidOperationException("The host has no eligible deployed ship.");
            _naval = AppDomain.CurrentDomain.GetAssemblies().Single(a => a.GetName().Name == "NavalDLC");
            AuthoredGeometry = CoopNavalAuthoredGeometry.Read(CoopCampaignContentRuntime.GameRoot);
            _controls = new CoopOpenSeaNativeControls(_naval);
            CoopOpenSeaPhysicsModels.Prepare(Game.Current, _naval);
        }

        internal IEnumerable<MissionBehavior> CreateNativeBehaviors(Mission mission)
        {
            InstallTroopIdentity();
            InstallOarGeometry();
            yield return new NativeBootstrap(this);
            Type shipLogic = _controls.ShipsLogicType;
            if (!_remoteCrewCountPatchInstalled)
            {
                var orderType = _naval.GetType("NavalDLC.Missions.ShipOrder", true);
                new Harmony("com.coopspectator.open-sea-remote-crew-count").Patch(
                    RequireMethod(orderType, "ManageShipDetachments"),
                    transpiler: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(AdaptRemoteCrewCount)));
                _remoteCrewCountPatchInstalled = true;
            }
            // Original side deployment calls the formation overload directly;
            // the origin overload also forwards here. Observe both routes once.
            _spawnShip = shipLogic.GetMethod("SpawnShip", new[] { typeof(Formation), typeof(MatrixFrame).MakeByRefType(),
                typeof(bool), typeof(bool) });
            if (_spawnShip == null)
                throw new MissingMethodException(shipLogic.FullName, "SpawnShip");
            Type deploymentType = _naval.GetType("NavalDLC.Missions.Deployment." +
                (_opening.IsRaid ? "NavalRaidMissionDeploymentPlanningLogic" : "NavalMissionDeploymentPlanningLogic"), true);
            if (!_prefabGuardInstalled)
            {
                new Harmony("com.coopspectator.open-sea-prefab").Patch(
                    AccessTools.DeclaredMethod(typeof(Mission), nameof(Mission.CreateMissionObjectFromPrefab), new[] {
                        typeof(string), typeof(MatrixFrame), typeof(bool), typeof(float), typeof(Action<GameEntity>) }) ??
                        throw new MissingMethodException(typeof(Mission).FullName, nameof(Mission.CreateMissionObjectFromPrefab)),
                    prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(GuardShipPrefabInitialization)));
                _prefabGuardInstalled = true;
            }
            if (!_abortCleanupGuardInstalled)
            {
                new Harmony("com.coopspectator.open-sea-abort-cleanup").Patch(
                    AccessTools.DeclaredMethod(typeof(UsableMachine), nameof(UsableMachine.OnMissionEnded)) ??
                        throw new MissingMethodException(typeof(UsableMachine).FullName, nameof(UsableMachine.OnMissionEnded)),
                    prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(AllowMachineEndCleanup)));
                _abortCleanupGuardInstalled = true;
            }
            if (!_shipRemovalGuardInstalled)
            {
                MethodInfo removed = AccessTools.DeclaredMethod(_controls.ShipType, "OnRemoved", new[] { typeof(int) });
                if (removed == null || removed.ReturnType != typeof(void) ||
                    removed.GetMethodBody().ExceptionHandlingClauses.Count != 0)
                    throw new InvalidOperationException("Unexpected private ship removal callback shape.");
                new Harmony("com.coopspectator.open-sea-partial-ship-removal").Patch(removed,
                    transpiler: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(GuardPartialShipOrderRemoval)));
                _shipRemovalGuardInstalled = true;
            }
            if (!_ropeVisualTickGuardInstalled)
            {
                MethodInfo ropeTick = AccessTools.DeclaredMethod(
                    _naval.GetType("NavalDLC.Missions.Objects.PulleySystem", true), "OnTickParallel2", new[] { typeof(float) });
                if (ropeTick == null || ropeTick.ReturnType != typeof(void))
                    throw new MissingMethodException("NavalDLC.Missions.Objects.PulleySystem", "OnTickParallel2");
                new Harmony("com.coopspectator.open-sea-rope-visual-tick").Patch(ropeTick,
                    prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(SkipRopeVisualTick)));
                _ropeVisualTickGuardInstalled = true;
            }

            _ships = (MissionBehavior)Activator.CreateInstance(shipLogic);
            yield return _ships;
            _deployment = (MissionDeploymentPlanningLogic)(_opening.IsRaid ? Activator.CreateInstance(deploymentType) :
                Activator.CreateInstance(deploymentType, mission));
            if (!_deploymentPatchInstalled)
            {
                new Harmony("com.coopspectator.open-sea-deployment").Patch(
                    AccessTools.DeclaredMethod(typeof(MissionDeploymentPlanningLogic), nameof(MissionDeploymentPlanningLogic.MakeDefaultDeploymentPlans)) ??
                        throw new MissingMethodException(typeof(MissionDeploymentPlanningLogic).FullName, "MakeDefaultDeploymentPlans"),
                    prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(AllowDefaultDeploymentPlans)));
                _deploymentPatchInstalled = true;
            }
            yield return _deployment;
            Type agentsType = _naval.GetType(Logics + "NavalAgentsLogic", true);
            _navalAgents = (MissionBehavior)Activator.CreateInstance(agentsType);
            _isResultDeployment = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), _navalAgents,
                agentsType.GetProperty("IsDeploymentMode")?.GetGetMethod() ??
                    throw new MissingMemberException(agentsType.FullName, "IsDeploymentMode"));
            _isResultEnding = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), _navalAgents,
                agentsType.GetProperty("IsMissionEnding")?.GetGetMethod() ??
                    throw new MissingMemberException(agentsType.FullName, "IsMissionEnding"));
            // The mod's own rule, host option (CoopNavalMoraleEffects): casualties lower
            // crew morale. The game creates this logic in land battles only. No panic
            // handler is added, so nobody flees; low morale weakens a fighter instead.
            // It must come BEFORE the naval crew logic: behaviours hear of a removed
            // fighter in this order, and the crew logic clears his formation, after which
            // the morale logic can no longer hand the loss to his crewmates and only
            // fighters within 4 m lose morale (measured 2026-12-20: Formation=-1 on every
            // casualty, about 7 morale lost per death in a whole crew).
            var casualtyMorale = CrewMoraleOn ? CreateCasualtyMoraleLogic() : null;
            if (casualtyMorale != null) yield return casualtyMorale;
            yield return _navalAgents;
            if (_opening.IsRaid)
            {
                _raidController = (MissionBehavior)Activator.CreateInstance(_naval.GetType(Logics + "NavalRaidMissionController", true));
                InstallOriginalRaidLanding();
                yield return _raidController;
            }
            foreach (var behavior in CreateOriginalDeployment()) yield return behavior;
            foreach (var behavior in CreateOriginalOutcomeBehaviors()) yield return behavior;
            // NavalFloatsamLogic is the only owner of floating collision debris: every ship
            // spawns planks on impact, and without this logic they are never removed and
            // pile up in each hull's contact list until the physics callback stalls the server.
            foreach (string name in new[] { "NavalTrajectoryPlanningLogic", "WaveParametersComputerLogic", "NavalFloatsamLogic" })
                yield return (MissionBehavior)Activator.CreateInstance(_naval.GetType(Logics + name, true));
            // Original sea battles and raids both create this: crews stagger and
            // oars lose their rhythm when hulls collide.
            yield return (MissionBehavior)Activator.CreateInstance(_naval.GetType(Logics + "ShipCollisionOutcomeLogic", true), mission);
            // Original sea battles and raids both create this too. It is the only caller
            // of the morale rules for boarding, ramming and a sunk ship (Dragon, Ram,
            // Shock and Awe, Enemy of the Wood); every ship looks it up when it is built.
            // The battle runs without it, so a changed original only costs those rules.
            var moraleLogic = CreateOriginalMoraleLogic();
            if (moraleLogic != null) yield return moraleLogic;
            if (_opening.IsRaid)
                yield return new MissionBoundaryCrossingHandler(30f);
        }

        private static MethodInfo RequireMethod(Type type, string name, params Type[] parameters) =>
            type.GetMethod(name, parameters) ?? throw new MissingMethodException(type.FullName, name);

        private static void GuardShipPrefabInitialization(Mission __instance, string prefab,
            ref Action<GameEntity> actionAppliedBeforeScriptInitialization)
        {
            if (!GameNetwork.IsServer)
                return;
            var arena = __instance?.GetMissionBehavior<CoopOpenSeaDuelArena>();
            var ship = arena?._spawningShip;
            if (ship == null || !ReferenceEquals(arena.Mission, __instance) ||
                !string.Equals(ship.Prefab, prefab, StringComparison.Ordinal))
                return;

            var prepare = actionAppliedBeforeScriptInitialization ??
                throw new InvalidOperationException("The native ship factory has no prefab initialization callback.");
            actionAppliedBeforeScriptInitialization = entity =>
            {
                arena._startupStep = $"instantiate-prefab:{ship.Side}:{ship.Slot}";
                if (ReferenceEquals(entity, null))
                    throw new InvalidOperationException("The engine could not instantiate the naval prefab " + prefab + ".");
                arena._startupStep = $"prepare-prefab:{ship.Side}:{ship.Slot}";
#if COOPSPECTATOR_NATIVE_DATA_PROBE
                bool observe = !_nativeDataProbeUsed && prefab == "lightlongship_ship_nested" &&
                    Environment.GetEnvironmentVariable("COOPSPECTATOR_OPEN_SEA_NATIVE_DATA_PROBE") == "1";
                if (observe) { _nativeDataProbeUsed = true; ObserveNativeShipData(entity, "before-prepare"); }
#endif
                try { prepare(entity); }
                catch (Exception ex)
                {
                    bool? visualPresent = null;
                    try { visualPresent = entity.GetFirstScriptOfType<ShipVisual>() != null; }
                    catch { } // Preserve the factory's original exception if inspection also fails.
                    throw new InvalidOperationException("Native naval prefab initialization failed: " + prefab +
                        "; ShipVisualPresent=" + (visualPresent.HasValue ? visualPresent.ToString() : "unknown") + ".", ex);
                }
#if COOPSPECTATOR_NATIVE_DATA_PROBE
                if (observe) ObserveNativeShipData(entity, "after-prepare");
#endif
                arena._startupStep = $"validate-prefab-scripts:{ship.Side}:{ship.Slot}";
                if (entity.GetFirstScriptOfType<ShipVisual>() == null)
                    throw new InvalidOperationException("The naval prefab has no initialized ShipVisual: " + prefab + ".");
                if (entity.GetFirstScriptOfType<MissionObject>() == null)
                    throw new InvalidOperationException("The naval prefab has no mission-object script: " + prefab + ".");
                arena.RegisterOarGeometry(entity, prefab);
                arena._startupStep = $"initialize-ship:{ship.Side}:{ship.Slot}";
            };
        }

        private static IEnumerable<CodeInstruction> GuardPartialShipOrderRemoval(
            IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            var code = instructions.ToList();
            var calls = code.Where(i => i.opcode == OpCodes.Callvirt && i.operand is MethodInfo m &&
                m.DeclaringType.FullName == "NavalDLC.Missions.ShipOrder" && m.Name == "OnOwnerShipRemoved" &&
                m.ReturnType == typeof(void) && m.GetParameters().Length == 0 && !m.IsStatic).ToArray();
            if (calls.Length != 1 || calls[0].blocks.Count != 0)
                throw new InvalidOperationException("Unexpected private ship-order cleanup call shape.");
            foreach (var instruction in code)
            {
                if (ReferenceEquals(instruction, calls[0]))
                {
                    Label invoke = generator.DefineLabel(), done = generator.DefineLabel();
                    var duplicate = new CodeInstruction(OpCodes.Dup);
                    duplicate.labels.AddRange(instruction.labels); instruction.labels.Clear();
                    yield return duplicate;
                    yield return new CodeInstruction(OpCodes.Brtrue, invoke);
                    yield return new CodeInstruction(OpCodes.Pop);
                    yield return new CodeInstruction(OpCodes.Br, done);
                    instruction.labels.Add(invoke);
                    yield return instruction;
                    var after = new CodeInstruction(OpCodes.Nop); after.labels.Add(done);
                    yield return after;
                }
                else yield return instruction;
            }
        }

#if COOPSPECTATOR_NATIVE_DATA_PROBE
        // Compiled only into the separately identified diagnostic candidate.
        // One exact owned prefab, read-only metadata queries, no body creation.
        private static void ObserveNativeShipData(GameEntity entity, string stage)
        {
            bool body = entity.HasPhysicsBody();
            ModLogger.Info("CoopOpenSeaNativeData: stage=" + stage + " name=" + entity.Name +
                " descFlags=" + entity.PhysicsDescBodyFlag + " hasBody=" + entity.HasBody() +
                " hasPhysicsBody=" + body + " dynamic=" + entity.HasDynamicRigidBody() +
                " activeDynamic=" + entity.HasDynamicRigidBodyAndActiveSimulation() +
                " physicsState=" + entity.GetPhysicsState() +
                (body ? " bodyFlags=" + entity.BodyFlag : string.Empty));
            var hull = PhysicsShape.GetFromResource("bo_composite_conv_lightlongship", mayReturnNull: true);
            ModLogger.Info("CoopOpenSeaNativeData: hullAvailable=" + (hull != null) +
                (hull == null ? string.Empty : " name=" + hull.GetName() + " spheres=" + hull.SphereCount() +
                    " capsules=" + hull.CapsuleCount() + " triangleMeshes=" + hull.TriangleMeshCount()));
            var sail = MetaMesh.GetCopy("square_sail_a", showErrors: false, mayReturnNull: true);
            if (sail == null) ModLogger.Info("CoopOpenSeaNativeData: authoredSailMeshAvailable=False");
            else
            {
                BoundingBox bounds = sail.GetBoundingBox();
                ModLogger.Info("CoopOpenSeaNativeData: authoredSailMeshAvailable=True min=" + bounds.min +
                    " max=" + bounds.max + " center=" + bounds.center);
            }
        }
#endif

        private static bool AllowDefaultDeploymentPlans(MissionDeploymentPlanningLogic __instance)
        {
            var mission = __instance?.Mission;
            var arena = mission?.GetMissionBehavior<CoopOpenSeaDuelArena>();
            // Lobby startup precedes this arena's AfterStart. Its fleet is planned
            // there, after the teams and ship assignments exist, using naval paths.
            return !GameNetwork.IsServer || arena == null ||
                !ReferenceEquals(arena._deployment, __instance) ||
                !ReferenceEquals(mission.DeploymentPlan, __instance);
        }

        // Sail pulley ropes are presentation only. The original tick runs them
        // only while visible, and its camera-distance LOD keeps them hidden on a
        // server. A burning sail fades its pulleys by making them visible again,
        // and the rope update then dereferences a rope mesh that does not exist
        // without graphics (NullReferenceException on an engine parallel tick
        // thread, which ends the process). Runs every tick on those threads:
        // keep it stateless and silent.
        private static bool SkipRopeVisualTick() => !GameNetwork.IsDedicatedServer;

        private static bool AllowMachineEndCleanup(UsableMachine __instance)
        {
            if (!GameNetwork.IsServer || __instance == null || __instance.StandingPoints != null)
                return true;
            var mission = Mission.Current;
            var arena = mission?.GetMissionBehavior<CoopOpenSeaDuelArena>();
            // An exception in child-script initialization can leave later machines
            // without OnInit's standing-point list. There are no users to release
            // on those machines. Keep ordinary and unrelated cleanup untouched.
            return arena == null || string.IsNullOrEmpty(arena.Failure) ||
                !ReferenceEquals(arena.Mission, mission) ||
                !mission.MissionObjects.Any(item => ReferenceEquals(item, __instance));
        }

        // The engine gives a rainy scene its own wind speed only where it draws (see
        // CoopRainWind); the server sets the same speed here. The direction stays. The sea's
        // strength follows the wind as in DefaultNavalMissionLogic.UpdateSceneWaterStrength,
        // which a raid's mission does not have and which may already have run otherwise.
        private void ApplyRainWind()
        {
            try
            {
                Scene scene = Mission.Scene;
                // The rain comes from the weather the mission was opened with (CreateNavalAtmosphere),
                // the one a client's engine gets. A server's scene does not hold it: measured
                // 2026-12-22, the scene said 0 under a record of 0.988.
                var weather = Weather ?? Binding?.Atmosphere;
                bool recorded = weather != null && CoopNavalAtmosphereProfiles.HasCampaignWeather(weather.TimeOfDay,
                    weather.SunMaxBrightness, weather.SkyBrightness, weather.AmbientEnvironmentMultiplier);
                float sceneRain = scene.GetRainDensity();
                float rain = Math.Max(sceneRain, recorded ? weather.RainDensity : 0f);
                int season = recorded ? weather.Season : 0;
                Vec2 before = scene.GetGlobalWindVelocity();
                if (!CoopRainWind.Applies(rain, season))
                {
                    ModLogger.Info("CoopOpenSea: rain wind not applied. Rain=" + Precise(rain) + " SceneRain=" +
                        Precise(sceneRain) + " Season=" + season + " WindSpeed=" + Precise(before.Length) + ".");
                    return;
                }

                Vec2 direction = before.IsNonZero() ? before.Normalized()
                    : weather != null ? new Vec2(weather.NauticalWindX, weather.NauticalWindY).Normalized() : Vec2.Zero;
                if (!direction.IsNonZero())
                {
                    ModLogger.Info("CoopOpenSea: rain wind not applied, the scene has no wind direction. Rain=" + Precise(rain) + ".");
                    return;
                }

                // The engine's setter divides by the vector's length; a still wind is kept just above nothing.
                float speed = Math.Max(CoopRainWind.Speed(rain), 0.01f);
                Vec2 wind = direction * speed;
                scene.SetGlobalWindVelocity(in wind);
                if ((int)Mission.TerrainType != 11) scene.SetWaterStrength(speed * 10f / 30f);
                ModLogger.Info("CoopOpenSea: rain wind applied. Rain=" + Precise(rain) + " SceneRain=" +
                    Precise(sceneRain) + " Season=" + season + " WindSpeedBefore=" + Precise(before.Length) +
                    " WindSpeed=" + Precise(scene.GetGlobalWindVelocity().Length) + " WaterStrength=" +
                    Precise(scene.GetWaterStrength()) + ".");
            }
            catch (Exception exception)
            {
                ModLogger.Info("CoopOpenSea: rain wind failed. " + exception.GetType().Name + ": " + exception.Message);
            }
        }

        private static string Precise(float value) => value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

        public override void AfterStart()
        {
            ApplyRainWind();
            // The server's waves; a flat sea on any doubt (see the class).
            CoopServerSeaWaves.Start(Mission);
            // No fighter's place may be anchored to the stretched sea floor (see the class).
            CoopSeaFloorGuard.Start(Mission);
            try
            {
                // The dedicated process outlives the battle and nothing else resets this shared state for a
                // naval mission. A leftover BattleActive phase turns the joining host into a late-join
                // reconnect, and leftover agent-index and peer maps describe the previous battle.
                const string resetSource = "CoopOpenSea mission start";
                CoopBattlePhaseRuntimeState.Clear(resetSource);
                CoopBattleAuthorityState.ClearAllPeerSelectionsAndSides(resetSource);
                CoopSpectator.MissionBehaviors.CoopMissionSpawnLogic.ResetServerAgentEntryCachesForExternalMission(
                    Mission, resetSource);
                var attackerTeam = CreateCampaignTeam(BattleSideEnum.Attacker);
                var defenderTeam = CreateCampaignTeam(BattleSideEnum.Defender);
                _startupStep = "prepare-battle-power";
                if (!ReferenceEquals(Mission.GetMissionBehavior<IBattlePowerCalculationLogic>(), this))
                    throw new InvalidOperationException("The owned naval battle power provider is unavailable or ambiguous.");
                GetTotalTeamPower(attackerTeam);
                GetTotalTeamPower(defenderTeam);
                DeployFleet();
                _startupStep = "finalize-fleet-frames";
                // An empty dedicated mission ticks with dt=0 and discards queued
                // frame changes without clearing their external-change flags.
                // Finish startup changes before that can block native body transport.
                Mission.Scene.HandleCurrentFrameTickEntities();
                if (ControlTraceEnabled) InitializeControlTrace();
                _startupStep = "publish-manifest";
                var objectMaps = new CoopOpenSeaShipObjectMap[_fleet.Length];
                for (int index = 0; index < objectMaps.Length; index++)
                    objectMaps[index] = CoopOpenSeaNativeControls.CaptureObjectIds(_fleet[index].Root);
                var manifest = new CoopOpenSeaDuelManifest
                {
                    OpeningId = Binding.OpeningId,
                    OpeningJson = _openingJson,
                    AttackerObjectIds = _fleet.Where(ship => ToCampaignSide(ship.Side) == BattleSideEnum.Attacker).Select(ship => ship.Root.Id.Id).ToArray(),
                    DefenderObjectIds = _fleet.Where(ship => ToCampaignSide(ship.Side) == BattleSideEnum.Defender).Select(ship => ship.Root.Id.Id).ToArray(),
                    HostObjectId = _hostShip?.Root?.Id.Id ?? -1,
                    ShipObjects = objectMaps
                };
                if (_fleet.Any(ship => !ship.Root.Id.CreatedAtRuntime) ||
                    !manifest.MatchesFleet(_opening))
                    throw new InvalidOperationException("The created ships cannot be bound to the client manifest.");
                ManifestBytes = manifest.Encode();
                _startupStep = "ready";
                ModLogger.Info($"CoopOpenSea: deployed {manifest.AttackerObjectIds.Length} vs {manifest.DefenderObjectIds.Length} ships " +
                    $"on {Mission.SceneName} for {Binding.OpeningId}.");
            }
            catch (Exception ex)
            {
                Failure = "naval-duel-ship-startup-failed";
                ModLogger.Error($"CoopOpenSea: could not initialize the native fleets at {_startupStep}; " +
                    $"scene={Scene}, selectorReady={_deploymentPathsReady}, authoredPaths={_authoredPathCount}, opening={Binding.OpeningId}.", ex);
            }
        }

        private MissionBehavior CreateOriginalMoraleLogic()
        {
            try
            {
                return (MissionBehavior)Activator.CreateInstance(_naval.GetType(Logics + "NavalAgentMoraleInteractionLogic", true));
            }
            catch (Exception ex)
            {
                ModLogger.Error("CoopOpenSea: the original naval morale logic is unavailable; boarding, ramming and sunk ships will not " +
                    "change crew morale in this battle. The battle itself is not affected; the mod needs an update for this game version.", ex);
                return null;
            }
        }

        private bool CrewMoraleOn => _snapshot?.NavalCrewMorale == true && !_opening.IsRaid;
        private bool _crewMoraleRunning;
        private float _nextCrewSpiritUpdate;

        private MissionBehavior CreateCasualtyMoraleLogic()
        {
            var logic = CoopSpectator.GameMode.MissionBehaviorHelpers.TryCreateBehaviorFromLoadedAssemblies(
                "TaleWorlds.MountAndBlade.Source.Missions.Handlers.Logic.AgentMoraleInteractionLogic");
            _crewMoraleRunning = logic != null;
            if (logic == null)
                ModLogger.Error("CoopOpenSea: the casualty morale logic of the game is unavailable; the host option for crew morale " +
                    "has no effect in this battle. The battle itself is not affected; the mod needs an update for this game version.", null);
            else
                ModLogger.Info("CoopOpenSea: crew morale is on for this fleet battle (host option).");
            return logic;
        }

        // About once a second: read each AI fighter's morale, recount his stats when his
        // spirit changed and name the ship's crew by what most of it has become.
        private void UpdateCrewSpirit()
        {
            if (!_crewMoraleRunning || !_battleStarted || Mission.CurrentTime < _nextCrewSpiritUpdate) return;
            _nextCrewSpiritUpdate = Mission.CurrentTime + 1f;
            // Off by default (CoopDebugConfig.NavalMoraleTrace): a line per ship every 5 s.
            bool trace = CoopDebugConfig.NavalMoraleTrace && Mission.CurrentTime >= _nextCrewMoraleTrace;
            if (trace) _nextCrewMoraleTrace = Mission.CurrentTime + 5f;
            foreach (var ship in _fleet)
            {
                var formation = CurrentShipFormation(ship);
                if (formation == null) continue;
                int crew = 0, wavering = 0, broken = 0;
                float morale = 0f, lowest = float.MaxValue, highest = 0f, lost = 0f, gained = 0f;
                formation.ApplyActionOnEachUnit(agent =>
                {
                    if (!agent.IsActive() || !agent.IsHuman) return;
                    var spirit = CoopNavalCrewShips.UpdateSpirit(agent, true, out float own, out float change);
                    if (!agent.IsAIControlled) return;
                    crew++;
                    morale += own;
                    lowest = Math.Min(lowest, own);
                    highest = Math.Max(highest, own);
                    if (change < 0f) lost -= change; else gained += change;
                    if (spirit == CoopNavalCrewSpirit.Broken) broken++;
                    else if (spirit == CoopNavalCrewSpirit.Wavering) wavering++;
                });
                // Measured between two looks at the same living fighter, whatever moved it.
                ship.MoraleLost += lost;
                ship.MoraleGained += gained;
                if (trace && crew > 0)
                    ModLogger.Info("CoopOpenSea: crew morale trace. T=" + Number(Mission.CurrentTime) + " Ship=" + ship.Captured.Name +
                        " Side=" + formation.Team.Side + " Crew=" + crew + " Average=" + Number(morale / crew) + " Lowest=" + Number(lowest) +
                        " Highest=" + Number(highest) + " Wavering=" + wavering + " Broken=" + broken + " Deaths=" + ship.MoraleDeaths +
                        " Lost=" + Number(ship.MoraleLost) + " Gained=" + Number(ship.MoraleGained));
                if (crew > 0)
                {
                    // For the summary at the end of the battle: what to tune the numbers by.
                    ship.MoraleFormation = formation;
                    ship.MoraleScans++;
                    ship.MoraleCrewAtFirstScan = Math.Max(ship.MoraleCrewAtFirstScan, crew);
                    float average = morale / crew;
                    if (ship.MoraleScans == 1) ship.MoraleFirstAverage = average;
                    if (average < ship.MoraleLowestAverage)
                    {
                        ship.MoraleLowestAverage = average;
                        ship.MoraleCrewAtLowest = crew;
                    }
                    ship.MoraleHighestAverage = Math.Max(ship.MoraleHighestAverage, average);
                    ship.MoraleLastAverage = average;
                    ship.MoraleCrewAtLast = crew;
                    ship.MoraleMostWavering = Math.Max(ship.MoraleMostWavering, wavering);
                    ship.MoraleMostBroken = Math.Max(ship.MoraleMostBroken, broken);
                }
                int reached = (int)CoopNavalMoraleEffects.ShipSpirit(crew, wavering, broken);
                if (reached <= ship.CrewSpirit) continue;
                ship.CrewSpirit = reached;
                _nextShipUpdate = 0f;
                ModLogger.Info("CoopOpenSea: ship crew spirit. Ship=" + ship.Captured.Name + " Side=" + formation.Team.Side +
                    " Spirit=" + (CoopNavalCrewSpirit)reached + " Crew=" + crew + " Wavering=" + wavering + " Broken=" + broken);
            }
        }

        private float _nextCrewMoraleTrace;

        private static string Number(float value) => value.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

        // Once, when the result is published: one line per ship that had an AI crew.
        private void LogCrewMoraleSummary()
        {
            if (!_crewMoraleRunning) return;
            foreach (var ship in _fleet)
            {
                if (ship.MoraleScans == 0) continue;
                ModLogger.Info("CoopOpenSea: crew morale summary. Ship=" + ship.Captured.Name + " Side=" + ship.Side +
                    " Scans=" + ship.MoraleScans + " Crew=" + ship.MoraleCrewAtFirstScan +
                    " FirstAverage=" + ship.MoraleFirstAverage.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) +
                    " LowestAverage=" + ship.MoraleLowestAverage.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) +
                    " CrewAtLowest=" + ship.MoraleCrewAtLowest +
                    " HighestAverage=" + ship.MoraleHighestAverage.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) +
                    " LastAverage=" + ship.MoraleLastAverage.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) +
                    " CrewAtLast=" + ship.MoraleCrewAtLast + " Deaths=" + ship.MoraleDeaths +
                    " Lost=" + Number(ship.MoraleLost) + " Gained=" + Number(ship.MoraleGained) + " " +
                    CoopNavalCrewShips.MoraleEventSummary(CurrentShipFormation(ship) ?? ship.MoraleFormation) +
                    " MostWavering=" + ship.MoraleMostWavering +
                    " MostBroken=" + ship.MoraleMostBroken + " Reached=" + (CoopNavalCrewSpirit)ship.CrewSpirit);
            }
        }

        public override void OnMissionStateFinalized()
        {
            if (_nativeDeployment != null) _nativeDeployment.OnAfterSetupTeams -= OnOriginalCrewSetup;
            foreach (var origin in _ownedOrigins) origin.TerminalOutcome -= OnOriginalOriginOutcome;
            if (ReferenceEquals(_traceOwner, this)) _traceOwner = null;
            _releaseMissionModels?.Invoke();
            _releaseMissionModels = null;
            base.OnMissionStateFinalized();
        }

        public override void OnMissionTick(float dt)
        {
            CoopServerSeaWaves.Tick(Mission);
            SendSeaClock();
            if (CoopServerSeaWaves.TraceDue(Mission)) TraceSeaWaves();
            UpdateNavalOrderAuthority();
            if (ManifestBytes == null || Failure != null || _resultPublished || Mission.CurrentTime < _nextShipUpdate)
                return;
            _nextShipUpdate = Mission.CurrentTime + 0.1f;
            try
            {
                var peers = GameNetwork.NetworkPeers.Where(peer => IsSynchronizedNavalPeer(peer) &&
                    PeerState(peer) != null).ToArray();
                SyncShipCaptains();
                CoopNavalShipCaptains.Follow(Mission);
                CoopNavalCrewShips.RefreshCaptainSailForce(Mission);
                UpdateCrewSpirit();
                TraceHelmState(peers);
                if (peers.Length > 0) PublishFleetAssignments(peers);
                var actors = peers.Select(RemoteHelmActor).ToArray();
                foreach (var ship in _fleet)
                {
                    if (!IsNativeRaid)
                    {
                        UpdateHelm(ship);
                        UpdateBallista(ship);
                        UpdateAutonomousNavalCommander(ship);
                        UpdateDelegatedPlayerShip(ship);
                    }
                    if (peers.Length == 0 || !IsLiveFleetShip(ship)) continue;
                    if (!IsNativeRaid) RefreshHelm(ship);
                    SendShipUpdate(peers, actors, ship);
                }
                if (ControlTraceEnabled && _crewSpawned)
                {
                    var host = peers.FirstOrDefault(IsHost);
                    if (host?.ControlledAgent != null && _active.TryGetValue(host.ControlledAgent, out var observedCrew))
                        TraceServerControl(host, FindPilotedShip(host) ?? observedCrew.Ship);
                }
            }
            catch (Exception ex)
            {
                Failure = "naval-duel-runtime-failed";
                ModLogger.Error("CoopOpenSea: the crew or battle result could not be completed.", ex);
            }
        }

        public float GetTotalTeamPower(Team team)
        {
            if (Mission == null || !ReferenceEquals(Mission, TaleWorlds.MountAndBlade.Mission.Current) ||
                team == null || !ReferenceEquals(team.Mission, Mission))
                throw new InvalidOperationException("The naval battle power query does not belong to the owned mission.");
            // Multiplayer lobby startup registers this empty team in Mission.Teams.
            // Native TotalPowerRatio queries every entry, including spectators.
            if (ReferenceEquals(team, Mission.SpectatorTeam) && team.Side == BattleSideEnum.None)
                return 0f;
            if (!ReferenceEquals(team, Mission.AttackerTeam) && !ReferenceEquals(team, Mission.DefenderTeam))
                throw new InvalidOperationException("The naval battle power query does not belong to an owned combat team.");
            if (_teamPowers.Count == 0)
            {
                var teams = new[] { Mission.DefenderTeam, Mission.AttackerTeam };
                var powers = new float[teams.Length];
                for (int side = 0; side < teams.Length; side++)
                    foreach (var member in _crew.Where(member => member.Side == teams[side].Side))
                        // Match BattlePowerCalculationLogic's per-origin sum of
                        // native character power. Keep every healthy captured
                        // fighter, including queued and unassigned reserves.
                        for (int index = 0; index < member.Entry.Count - member.Entry.WoundedCount; index++)
                            powers[side] += member.Character.GetPower();
                for (int side = 0; side < teams.Length; side++)
                    _teamPowers.Add(teams[side], powers[side]);
                foreach (var combatTeam in teams)
                    combatTeam.QuerySystem.Expire();
            }
            return _teamPowers[team];
        }

        internal static bool IsNavalParticipant(NetworkCommunicator peer)
        {
            if (peer == null || peer.IsServerPeer || !peer.IsConnectionActive)
                return false;
            PlayerId id = peer.VirtualPlayer?.Id ?? PlayerId.Empty;
            return id.IsValid && id.ProvidedType == PlayerIdProvidedTypes.Steam;
        }

        internal bool IsHost(NetworkCommunicator peer) =>
            IsNavalParticipant(peer) && peer.VirtualPlayer.Id.Id2 == _opening.HostSteamId;

        private static bool IsSynchronizedNavalPeer(NetworkCommunicator peer) =>
            IsNavalParticipant(peer) && peer.IsSynchronized && peer.GetComponent<MissionPeer>() != null;

        internal bool AcknowledgeReplicas(NetworkCommunicator peer, string openingId)
        {
            var state = PeerState(peer);
            if (state == null || ManifestBytes == null || Failure != null || _resultPublished ||
                Mission.MissionEnded || openingId != Binding.OpeningId || !IsSynchronizedNavalPeer(peer) ||
                state.FleetRevision <= 0)
                return false;
            state.ReplicasReady = true;
            if (!_battleStarted)
                foreach (var agent in _manuallyAssignedCrew.Union(_offFleetCrew).Where(agent => agent.IsActive()))
                    SendCrewAssignment(peer, agent);
            if (IsHost(peer)) _replicaReadyPeer = peer;
            return true;
        }

        private FleetShip FindPilotedShip(NetworkCommunicator peer)
        {
            var actor = RemoteHelmActor(peer);
            return actor == null ? null : _fleet.FirstOrDefault(ship => IsCurrentPilot(ship, actor));
        }

        private bool IsCurrentPilot(FleetShip ship, Agent actor)
        {
            if (actor == null) return false;
            var formation = CurrentShipFormation(ship);
            return formation != null && ReferenceEquals(formation.Team, actor.Team) &&
                CanPilotAssignedShip(ship, formation, actor) &&
                ReferenceEquals(_controls.Helm(ship.Root).PilotAgent, actor);
        }

        internal bool ReceiveHelmInput(NetworkCommunicator peer, CoopOpenSeaHelmInput input)
        {
            if (!_battleStarted || _resultPublished || Failure != null || input?.IsValid() != true || input.Board ||
                input.OpeningId != Binding.OpeningId)
            {
                if (ControlTraceEnabled) { _helmRejected++; _lastHelmReject = "owner/opening/shape"; }
                return false;
            }
            var ship = FindPilotedShip(peer);
            var actor = peer?.ControlledAgent;
            int minimumRevision = ship == null ? 0 : Math.Max(ship.ControlRevision,
                ReferenceEquals(ship.HelmInputPeer, peer) && ReferenceEquals(ship.HelmInputActor, actor) ?
                    ship.HelmInput?.ControlRevision ?? 0 : 0);
            if (ship == null || !input.MatchesShip(ship.Root.Id, minimumRevision))
            {
                if (ControlTraceEnabled) { _helmRejected++; _lastHelmReject = "helm/ship/revision"; }
                return false;
            }
            ship.HelmInputPeer = peer;
            ship.HelmInputActor = actor;
            ship.HelmInput = input;
            ship.HelmInputAt = Mission.CurrentTime;
            if (ControlTraceEnabled) _helmAccepted++;
            return true;
        }

        private void UpdateHelm(FleetShip ship)
        {
            var owner = ship.HelmInputActor;
            if (owner == null) return;
            if (ship.HelmInput != null && Mission.CurrentTime - ship.HelmInputAt <= 0.4f &&
                ReferenceEquals(owner, RemoteHelmActor(ship.HelmInputPeer)) && IsCurrentPilot(ship, owner))
            {
                var input = ship.HelmInput;
                _controls.SetHelmInput(ship.Root, input);
                ship.ControlRevision = input.ControlRevision;
                ship.ControlSail = input.Sail;
                if (ControlTraceEnabled) TraceRowingOrder(ship, input);
                ship.HelmWasDriven = true;
                return;
            }
            if (ship.HelmWasDriven && IsLiveFleetShip(ship)) _controls.StopHelmInput(ship.Root);
            ship.HelmInputPeer = null;
            ship.HelmInputActor = null;
            ship.HelmInput = null;
            ship.HelmWasDriven = false;
        }

        internal Team CreateCampaignTeam(BattleSideEnum missionSide)
        {
            string campaignSide = ToCampaignSide(missionSide).ToString();
            var appearance = _snapshot.Sides.Single(item => string.Equals(item.SideId,
                campaignSide, StringComparison.OrdinalIgnoreCase));
            var banner = string.IsNullOrWhiteSpace(appearance.BannerCode) ? null :
                new Banner(appearance.BannerCode, appearance.Color, appearance.Color2);
            var existing = missionSide == BattleSideEnum.Attacker ? Mission.AttackerTeam : Mission.DefenderTeam;
            if (existing != null)
            {
                if (existing.Color != appearance.Color || existing.Color2 != appearance.Color2 ||
                    !string.Equals(existing.Banner?.Serialize(), banner?.Serialize(), StringComparison.Ordinal))
                    throw new InvalidOperationException("An existing naval team differs from its campaign appearance.");
                return existing;
            }
            return Mission.Teams.Add(missionSide, appearance.Color, appearance.Color2, banner, false, false, true);
        }

        internal bool TryResolveCrewEntry(Agent agent, out string entryId)
        {
            entryId = null;
            return agent != null && _crewIdentities.TryGetValue(agent, out entryId);
        }

        public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState, KillingBlow blow)
        {
            // For the crew morale summary only.
            if (_crewMoraleRunning && affectedAgent != null && _active.TryGetValue(affectedAgent, out var fallen) && fallen.Ship != null &&
                (agentState == AgentState.Killed || agentState == AgentState.Unconscious))
                fallen.Ship.MoraleDeaths++;
            RecordResultRemoval(affectedAgent, affectorAgent, agentState);
            // A player who handed a fighter to AI keeps watching that fighter. On land the
            // spawn logic ends the watch when the fighter is removed; a naval mission has no
            // spawn logic, so without this the player stays bound to a dead fighter and
            // every later choice is refused.
            if (affectedAgent != null)
                CoopBattleAgentControlRuntimeState.TryMarkServerObservedAgentUnavailable(
                    affectedAgent.Index, "CoopOpenSeaDuelArena.OnAgentRemoved", out _, out _);
        }

        private string CampaignWinnerSide(MissionResult nativeResult)
        {
            var nativeWinner = nativeResult.PlayerVictory ? MissionPlayerSide : MissionPlayerSide.GetOppositeSide();
            return ToCampaignSide(nativeWinner).ToString();
        }

        private void PublishResult(MissionResult nativeResult, bool enemyRetreated)
        {
            LogCrewMoraleSummary();
            string winner = CampaignWinnerSide(nativeResult);
            if (!CoopBattleResultCampaignGuardContract.TryBuildStableResultId(_snapshot.BattleInstanceId, "Battle", out string resultId))
                throw new InvalidOperationException("The native naval outcome has no stable protected result identity.");
            var fleet = CaptureOriginalFleetOutcome(winner, enemyRetreated);
            if (!fleet.MatchesOutcome(_opening, Binding.Digest, 1, winner, PlayerSide))
                throw new InvalidOperationException("The native naval outcome does not match the protected opening.");
            var result = new CoopBattleResultBridgeFile.BattleResultSnapshot
            {
                BattleId = _snapshot.BattleId, BattleInstanceId = _snapshot.BattleInstanceId,
                CampaignId = _snapshot.CampaignId, CampaignBindingVersion = _snapshot.CampaignBindingVersion,
                ResultId = resultId, BattleType = _snapshot.BattleType, MapScene = _snapshot.MapScene,
                Source = "OwnedOpenSeaDuel", WinnerSide = winner, PlayerSide = PlayerSide,
                BattleStage = "Battle", CompletionReason = enemyRetreated ? "NativeNavalEnemyRetreated" : "NativeNavalBattleEnded", IsFinalStage = true, UpdatedUtc = DateTime.UtcNow,
                OpenSeaFleet = fleet
            };
            foreach (var member in _crew)
                member.Result.GlobalCaptainPerkEffects = GlobalCaptainPerkRuntimeState.GetEffectsForEntry(member.Entry.EntryId).ToList();
            _resultEvents.WriteTo(result);
            if (!CoopBattleResultBridgeFile.WriteResult(result, out bool suppressed) || suppressed)
                throw new InvalidOperationException("The naval result could not be published.");
            _resultPublished = true;
            CoopCampaignMissionChannel.ResultPublished?.Invoke(Mission, result.CampaignId, result.BattleId, result.BattleInstanceId);
        }

        private static void ApplyDamage(CoopOpenSeaShipState result, CoopNavalShipOrigin origin)
        {
            result.HullHealth = origin.HitPoints;
            result.SailHealth = origin.SailHitPoints;
            result.Sunk = origin.HitPoints == 0f;
        }

        private void SendShipUpdate(NetworkCommunicator[] peers, Agent[] actors, FleetShip ship)
        {
            if (!IsLiveFleetShip(ship))
                return;
            int revision = checked(++_shipRevision);
            var visualState = _controls.CaptureVisualState(ship.Root, Binding.OpeningId, revision, out var frame);
            visualState.PlacementRevision = ship.PlacementRevision;
            visualState.RaidLanded = ship.RaidJumpPointIds != null;
            visualState.RaidJumpPointIds = ship.RaidJumpPointIds;
            visualState.HullFireImpacts = ship.FireImpacts
                .Where(impact => Mission.CurrentTime - impact.Time <= 1f).Select(impact => impact.Impact).ToArray();
            visualState.CollisionImpacts = ship.CollisionImpacts
                .Where(impact => Mission.CurrentTime - impact.Time <= 1f).Select(impact => impact.Impact).ToArray();
            ship.LastVisualState = visualState;
            ship.LastBodyFrame = frame;
            ship.LastVisualTime = Mission.CurrentTime;
            var origin = ship.Origin;
            var bridges = _crewSpawned ? _controls.GetBridges(ship.Root)
                .Where(link => _fleet.Any(target => ReferenceEquals(target.Root, link.Ship) && IsLiveFleetShip(target)))
                .Select(link => new CoopOpenSeaBridgeLink(link.Ship.Id, link.Source, link.Target)).ToArray() :
                Array.Empty<CoopOpenSeaBridgeLink>();
            if (ControlTraceEnabled) ship.TraceBridgeCount = bridges.Length;
            float hull = origin.HitPoints / origin.MaxHitPoints;
            float sailHealth = origin.MaxSailHitPoints <= 0f ? 0f : origin.SailHitPoints / origin.MaxSailHitPoints;
            int sail = _controls.Sail(ship.Root);
            int oarsmen = _controls.Oarsmen(ship.Root);
            bool oarsLocked = _controls.OarsLocked(ship.Root);
            byte[] spectatorVisual = null;
            for (int index = 0; index < peers.Length; index++)
            {
                var peer = peers[index];
                var actor = actors[index];
                bool peerPiloted = IsCurrentPilot(ship, actor);
                visualState.Helm.Actor = actor?.Index ?? -1;
                visualState.Helm.Allowed = CanUseHelm(ship, actor);
                byte[] visualBytes = actor != null ? visualState.Encode() : spectatorVisual ?? (spectatorVisual = visualState.Encode());
                GameNetwork.BeginModuleEventAsServer(peer);
                GameNetwork.WriteMessage(new CoopOpenSeaShipUpdate(ship.Root.Id, revision, frame,
                    hull, sailHealth, peerPiloted, bridges, ship.ControlRevision,
                    peerPiloted ? ship.ControlSail : sail, oarsmen, oarsLocked));
                GameNetwork.EndModuleEventAsServer();
                SendVisualChunks(peer, ship.Root.Id, revision, visualBytes);
            }
            visualState.Helm.Actor = -1;
            visualState.Helm.Allowed = false;
        }

        private void SendVisualChunks(NetworkCommunicator peer, MissionObjectId shipId, int revision, byte[] visualBytes)
        {
            int chunks = (visualBytes.Length + CoopOpenSeaVisualChunk.ChunkBytes - 1) / CoopOpenSeaVisualChunk.ChunkBytes;
            for (int index = 0; index < chunks; index++)
            {
                int offset = index * CoopOpenSeaVisualChunk.ChunkBytes;
                var data = new byte[Math.Min(CoopOpenSeaVisualChunk.ChunkBytes, visualBytes.Length - offset)];
                Buffer.BlockCopy(visualBytes, offset, data, 0, data.Length);
                GameNetwork.BeginModuleEventAsServer(peer);
                GameNetwork.WriteMessage(new CoopOpenSeaVisualChunk(Binding.OpeningId, shipId, revision, index, chunks, data));
                GameNetwork.EndModuleEventAsServer();
            }
        }

        private void DeployFleet()
        {
            // Resolve every captured ship before creating any of them.
            // PrefabExists queries only ordinary prefabs; the native factory also
            // resolves nested prefabs. Validate its actual entity in the guarded
            // initialization callback rather than rejecting valid nested ships.
            foreach (var ship in _fleet)
            {
                _startupStep = $"check-prefab:{ship.Side}:{ship.Slot}";
                var nativeShip = Game.Current.ObjectManager.GetObject<MissionShipObject>(ship.Origin.OriginShipId);
                ship.Prefab = nativeShip?.Prefab;
                if (string.IsNullOrWhiteSpace(ship.Prefab))
                    throw new InvalidOperationException("The ship catalog has no naval prefab for " + ship.Origin.OriginShipId +
                        ": " + (ship.Prefab ?? "null") + ".");
            }
            if (_opening.IsRaid)
            {
                _startupStep = "deploy-authored-raid-ships";
                if (!ReferenceEquals(Mission.DeploymentPlan, _deployment) ||
                    !ReferenceEquals(_deployment.Mission, Mission) || !ReferenceEquals(_ships.Mission, Mission))
                    throw new InvalidOperationException("The native raid deployment behaviors are not bound to this mission.");
                // Stock setup deploys hulls and troops together. The network client needs the
                // hull manifest before its ready acknowledgement opens that troop phase.
                _deployRaidShips.Invoke(_nativeSpawner, null);
                VerifyOriginalFleet(BattleSideEnum.Attacker);
                VerifyAuthoredRaidLandingRoutes();
                _fleetMaterialized = true;
                return;
            }
            _startupStep = "inspect-deployment-paths";
            _deploymentPathsReady = Mission.IsBattleSpawnPathSelectorInitialized;
            // One bounded scene inspection during the opted-in naval startup only.
            // Do not synthesize positions or replace the engine's selector on failure.
            _authoredPathCount = MBSceneUtilities.GetAllSpawnPaths(Mission.Scene).Count;
            ModLogger.Info($"CoopOpenSea: deployment paths scene={Scene}, selectorReady={_deploymentPathsReady}, " +
                $"authoredPaths={_authoredPathCount}, opening={Binding.OpeningId}.");
            if (!_deploymentPathsReady)
                throw new InvalidOperationException("The engine did not initialize the naval deployment path selector.");
            _startupStep = "read-attacker-path";
            RequireDeploymentPath(Mission.GetInitialSpawnPathData(BattleSideEnum.Attacker), BattleSideEnum.Attacker);
            _startupStep = "read-defender-path";
            RequireDeploymentPath(Mission.GetInitialSpawnPathData(BattleSideEnum.Defender), BattleSideEnum.Defender);
            _startupStep = "initialize-fleet-planner";
            if (!ReferenceEquals(Mission.DeploymentPlan, _deployment) ||
                !ReferenceEquals(_deployment.Mission, Mission) || !ReferenceEquals(_ships.Mission, Mission))
                throw new InvalidOperationException("The naval deployment behaviors are not bound to this mission.");
            _deployment.Initialize();
            _deploySide.Invoke(_nativeMission, new object[] { BattleSideEnum.Attacker });
            _deploySide.Invoke(_nativeMission, new object[] { BattleSideEnum.Defender });
            VerifyOriginalFleet(BattleSideEnum.Attacker);
            VerifyOriginalFleet(BattleSideEnum.Defender);
            _fleetMaterialized = true;
        }

        private void VerifyAuthoredRaidLandingRoutes()
        {
            var controllerType = _raidController.GetType();
            var routes = AccessTools.DeclaredField(controllerType, "_landingFrames")?.GetValue(_raidController) as MatrixFrame[][];
            var jumps = AccessTools.DeclaredField(controllerType, "_jumpingFrames")?.GetValue(_raidController) as MatrixFrame[];
            var indexProperty = _controls.ShipType.GetProperty("Index");
            if (routes == null || jumps == null || indexProperty?.PropertyType != typeof(int))
                throw new InvalidOperationException("Native raid landing route data is unavailable.");

            foreach (var ship in _fleet)
            {
                int index = (int)indexProperty.GetValue(ship.Root);
                var route = index >= 0 && index < routes.Length ? routes[index] : null;
                int last = route == null ? -1 : Array.FindLastIndex(route, frame => !frame.IsZero);
                // Stock movement visits every index down to zero. Missing nodes must
                // not send the hull toward the world origin or strand its crew there.
                if (index != ship.Slot || last < 0 || route.Take(last + 1).Any(frame => frame.IsZero) ||
                    index >= jumps.Length || jumps[index].IsZero)
                    throw new InvalidOperationException("The raid scene is missing a complete authored landing route for ship " + index + ".");
            }
        }
        private static SpawnPathData RequireDeploymentPath(SpawnPathData path, BattleSideEnum side)
        {
            if (path == null || !path.IsValid)
                throw new InvalidOperationException("The naval scene is missing its authored deployment path for " + side + ".");
            return path;
        }

        private sealed class FleetShip
        {
            internal readonly CoopNavalShipOrigin Origin;
            internal readonly CoopOpenSeaShip Captured;
            internal readonly BattleSideEnum Side;
            internal readonly int Slot;
            internal MissionObject Root;
            internal string Prefab;
            internal int ControlRevision, ControlSail;
            internal int PlacementRevision;
            internal int[] RaidJumpPointIds;
            internal Formation RaidFormation;
            internal DeploymentShipReserve Reserve;
            internal Agent DeploymentCommander;
            internal Agent AutonomousCommander;
            internal bool PlayerDelegated;
            internal bool DeploymentCrewLocked;
            // CoopNavalCrewSpirit most of the crew has reached; it never goes back.
            internal int CrewSpirit;
            internal int MoraleScans, MoraleCrewAtFirstScan, MoraleCrewAtLowest, MoraleMostWavering, MoraleMostBroken;
            internal float MoraleFirstAverage, MoraleLowestAverage = float.MaxValue, MoraleHighestAverage, MoraleLastAverage;
            internal int MoraleCrewAtLast, MoraleDeaths;
            internal float MoraleLost, MoraleGained;
            internal Formation MoraleFormation;
            internal readonly Queue<(float Time, CoopOpenSeaHullFireImpact Impact)> FireImpacts =
                new Queue<(float Time, CoopOpenSeaHullFireImpact Impact)>();
            internal int FireImpactSequence;
            internal readonly Queue<(float Time, CoopOpenSeaCollisionImpact Impact)> CollisionImpacts =
                new Queue<(float Time, CoopOpenSeaCollisionImpact Impact)>();
            internal int CollisionImpactSequence;
            internal NetworkCommunicator HelmInputPeer;
            internal Agent HelmInputActor;
            internal CoopOpenSeaHelmInput HelmInput;
            internal float HelmInputAt;
            internal NetworkCommunicator BallistaPeer;
            internal float BallistaInputAt;
            internal (Agent Gunner, float Horizontal, float Vertical, float ExpiresAt)? BallistaShot;
            internal bool HelmWasDriven;
            internal int ShipFixedTicks, PhysicsFixedTicks;
            internal int TraceBridgeCount;
            internal object TracePhysics;
            internal object TraceOrder;
            internal UsableMachine[] TraceOars;
            internal int OrderTicks, DetachmentTicks;
            internal int TraceDetachableCount;
            internal readonly int[] RowingPredicates = new int[12];
            internal CoopOpenSeaShipVisualState LastVisualState;
            internal MatrixFrame LastBodyFrame;
            internal float LastVisualTime;

            internal FleetShip(CoopNavalShipOrigin origin, CoopOpenSeaShip captured, BattleSideEnum side, int slot)
            {
                Origin = origin;
                Captured = captured;
                Side = side;
                Slot = slot;
            }
        }
    }

    internal static class CoopOpenSeaTeamBootstrap
    {
        internal static bool TryPrepareCampaignTeamsBeforeLobby(Mission mission)
        {
            if (!GameNetwork.IsServer || mission == null || !ReferenceEquals(mission, Mission.Current))
                return false;
            var arena = mission.GetMissionBehavior<CoopOpenSeaDuelArena>();
            if (arena == null || !ReferenceEquals(arena.Mission, mission) ||
                !string.Equals(arena.Scene, mission.SceneName, StringComparison.Ordinal))
                return false;
            var attacker = arena.CreateCampaignTeam(BattleSideEnum.Attacker);
            var defender = arena.CreateCampaignTeam(BattleSideEnum.Defender);
            mission.PlayerTeam = arena.MissionPlayerSide == BattleSideEnum.Attacker ? attacker : defender;
            return true;
        }
    }
}
