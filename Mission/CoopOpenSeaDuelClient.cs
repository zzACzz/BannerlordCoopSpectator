#if !COOPSPECTATOR_DEDICATED
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CoopSpectator.Infrastructure;
using CoopSpectator.Network.Messages;
using HarmonyLib;
using NetworkMessages.FromServer;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;
using TaleWorlds.MountAndBlade.Objects;
using TaleWorlds.ObjectSystem;

namespace CoopSpectator.MissionBehaviors
{
    // A client instantiates the exact server prefab tree but receives its
    // position and damage. The server is the only ship simulation owner.
    internal sealed partial class CoopOpenSeaDuelClient : MissionNetwork
    {
        private static bool _patchesInstalled;
        private readonly Assembly _naval;
        private readonly CoopOpenSeaNativeControls _controls;
        private readonly ClientShip[] _ships;
        private readonly MethodInfo _prune;
        private readonly string _openingId;
        private readonly bool _isRaid;
        private readonly bool _reversesMissionSides;
        private readonly ClientShip _hostShip;
        private readonly BattleSideEnum? _shoreHostSide;
        private readonly MethodInfo _initializeShip;
        private readonly MethodInfo _assignShip;
        private readonly MethodInfo _bindShip;
        private readonly MethodInfo _computeBounds;
        private readonly FieldInfo _boundsInvalid;
        private readonly PropertyInfo _oarMachines;
        private readonly MissionBehavior _shipsLogic;
        private Game _game;
        private Action _releaseMissionModels;
        private bool _readySent;
        private float _nextHelmSend;
        private static readonly bool ControlTraceEnabled =
            Environment.GetEnvironmentVariable("COOPSPECTATOR_NAVAL_CLIENT_CONTROL_TRACE") == "1";
        private readonly CoopOpenSeaTraceWindow _controlTraceWindow = new CoopOpenSeaTraceWindow();
        private int _controlTraceSamples;
        private BattleSideEnum _lastCrewSide = BattleSideEnum.None;

        // The host's process already holds the ship catalogs. Any other player's
        // game does not, so they are imported before the fleets are rebuilt.
        private static void EnsureShipCatalog(MBObjectManager registry)
        {
            try
            {
                string root = System.IO.Path.Combine(CoopCampaignContentRuntime.GameRoot, "Modules", "NavalDLC");
                if (CoopNavalShipCatalog.EnsureLoaded(registry, root))
                    ModLogger.Info("CoopOpenSeaDuelClient: imported the War Sails ship catalogs for this multiplayer game.");
            }
            catch (Exception ex)
            {
                ModLogger.Info("CoopOpenSeaDuelClient: ship catalog import failed. " + ex);
                throw new InvalidOperationException(
                    "This game could not load the War Sails ship catalogs, so the sea battle was not opened. " +
                    "Verify the game files of Bannerlord and War Sails in Steam, then start again through Warhost.cmd. Detail: " +
                    ex.Message, ex);
            }
        }

        internal CoopOpenSeaDuelClient(CoopOpenSeaDuelManifest manifest, CoopOpenSeaOpening opening)
        {
            _naval = AppDomain.CurrentDomain.GetAssemblies().Single(assembly => assembly.GetName().Name == "NavalDLC");
            _controls = new CoopOpenSeaNativeControls(_naval);
            var factory = _naval.GetType("NavalDLC.MissionShipFactory", true);
            _prune = factory.GetMethod("CleanNonExistingUpgrades") ??
                throw new MissingMethodException(factory.FullName, "CleanNonExistingUpgrades");

            var registry = Game.Current.ObjectManager;
            EnsureShipCatalog(registry);
            _openingId = manifest.OpeningId;
            _isRaid = opening.IsRaid;
            _reversesMissionSides = opening.ReversesMissionSides;
            if (_isRaid) _controls.PrepareRaidLandingPresentation();
            var attackerMissionSide = (BattleSideEnum)Enum.Parse(typeof(BattleSideEnum), opening.ToMissionSide("Attacker"));
            var defenderMissionSide = (BattleSideEnum)Enum.Parse(typeof(BattleSideEnum), opening.ToMissionSide("Defender"));
            _ships = opening.Attacker.Select((ship, slot) => new ClientShip(registry, ship, manifest.AttackerObjectIds[slot],
                    attackerMissionSide, slot, slot, manifest.GetShipObjects(manifest.AttackerObjectIds[slot])))
                .Concat(opening.Defender.Select((ship, slot) => new ClientShip(registry, ship, manifest.DefenderObjectIds[slot],
                    defenderMissionSide, slot, opening.Attacker.Length + slot,
                    manifest.GetShipObjects(manifest.DefenderObjectIds[slot])))).ToArray();
            if (opening.HasShoreHost)
                _shoreHostSide = (BattleSideEnum)Enum.Parse(typeof(BattleSideEnum), opening.ToMissionSide(opening.PlayerSide));
            else
                _hostShip = _ships.Single(ship => ship.ObjectId == manifest.HostObjectId);
            _shipsLogic = (MissionBehavior)Activator.CreateInstance(_controls.ShipsLogicType);
            _initializeShip = AccessTools.DeclaredMethod(_controls.ShipType, "InitForMission");
            _assignShip = _controls.ShipsLogicType.GetMethod("SetShipAssignment");
            _bindShip = AccessTools.DeclaredMethod(_naval.GetType("NavalDLC.ShipAssignment", true), "SetMissionShip");
            _computeBounds = AccessTools.DeclaredMethod(_controls.ShipType, "ComputeStaticLocalBoundingBox", Type.EmptyTypes);
            _boundsInvalid = AccessTools.DeclaredField(_controls.ShipType, "_localBoundingBoxCacheInvalid");
            _oarMachines = _controls.ShipType.GetProperty("ShipOarMachines");
            if (_initializeShip == null || _assignShip == null || _bindShip == null)
                throw new MissingMethodException("The native naval replica initialization is unavailable.");
            if (_computeBounds == null || !_computeBounds.IsPrivate || _computeBounds.ReturnType != typeof(void) ||
                _boundsInvalid == null || _boundsInvalid.FieldType != typeof(bool))
                throw new MissingMemberException("The native naval replica bounds contract is unavailable.");
            if (_oarMachines == null || !typeof(IEnumerable).IsAssignableFrom(_oarMachines.PropertyType))
                throw new MissingMemberException("The native naval replica oar contract is unavailable.");
            PrepareFleetAssignments();
            PrepareReplicaRegistry();
            PrepareReplicaAgents();
            if (!_patchesInstalled)
            {
                var harmony = new Harmony("com.coopspectator.open-sea-replica");
                InstallNavalOrderTransport(harmony, _naval);
                InstallNavalStartTransport(harmony);
                InstallFleetAssignments(harmony);
                InstallReplicaRegistry(harmony);
                InstallReplicaAgents(harmony);
                InstallReplicaOars(harmony);
                InstallReplicaHelms(harmony);
                InstallReplicaBallista(harmony);
                InstallReplicaClimbing(harmony);
                InstallBoardingPresentation(harmony);
                harmony.Patch(AccessTools.DeclaredMethod(typeof(MissionNetworkComponent), "HandleServerEventCreateMissionObject") ??
                    throw new MissingMethodException("MissionNetworkComponent", "HandleServerEventCreateMissionObject"),
                    prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(BeforeCreate)));
                foreach (Type type in new[] { _controls.ShipType, _controls.PhysicsType })
                    harmony.Patch(AccessTools.DeclaredMethod(type, "GetTickRequirement") ??
                        throw new MissingMethodException(type.FullName, "GetTickRequirement"),
                        prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(BeforeShipTickRequirement)));
                harmony.Patch(AccessTools.PropertyGetter(typeof(Team), nameof(Team.TeamSide)),
                    prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(BeforeTeamSide)));
                _patchesInstalled = true;
            }
            InstallRaidAttachmentAvailability();
        }

        internal MissionBehavior ShipsLogic => _shipsLogic;

        public override void OnBehaviorInitialize()
        {
            base.OnBehaviorInitialize();
            _game = Game.Current;
            CoopOpenSeaPhysicsModels.Prepare(_game, _naval);
            _releaseMissionModels = CoopOpenSeaPhysicsModels.PrepareMission(_naval);
        }

        public override void OnRemoveBehavior()
        {
            CoopClientSeaClock.Stop("the sea mission's logic is removed");
            base.OnRemoveBehavior();
        }

        public override void OnMissionStateFinalized()
        {
            CoopClientSeaClock.Stop("the sea mission is finalized");
            try
            {
                _releaseMissionModels?.Invoke();
                _releaseMissionModels = null;
            }
            finally
            {
                CoopOpenSeaPhysicsModels.Release(_game);
            }
            base.OnMissionStateFinalized();
        }

        public override void AfterStart()
        {
            base.AfterStart();
            // Network teams and the local side arrive after AfterStart. The
            // original deployment camera requires an existing PlayerTeam.
            // Battle is only the initial spectator presentation; server phase
            // and authenticated start authority still govern the actual battle.
            Mission.SetMissionMode(MissionMode.Battle, true);
            _controls.InitializeSceneEnvironment(Mission);
            // Touches nothing until the server tells its sea clock (HandleSeaClock).
            CoopClientSeaClock.Start(Mission);
        }

        protected override void AddRemoveMessageHandlers(GameNetwork.NetworkMessageHandlerRegistererContainer registerer)
        {
            if (GameNetwork.IsClient)
            {
                registerer.RegisterBaseHandler<CoopOpenSeaShipUpdate>(HandleShipUpdate);
                registerer.RegisterBaseHandler<CoopOpenSeaVisualChunk>(HandleVisualChunk);
                registerer.RegisterBaseHandler<CoopOpenSeaOrderAuthority>(HandleOrderAuthority);
                registerer.RegisterBaseHandler<CoopOpenSeaFleetAssignments>(HandleFleetAssignments);
                registerer.RegisterBaseHandler<CoopOpenSeaDeploymentResult>(HandleDeploymentResult);
                registerer.RegisterBaseHandler<CoopOpenSeaCrewAssignment>(HandleCrewAssignment);
                registerer.RegisterBaseHandler<CoopOpenSeaSeaClock>(HandleSeaClock);
            }
        }

        // Tells the server the clock this machine's sea moves by, every two seconds, so the
        // server can compute its waves on the same clock (CoopServerSeaWaves). The server
        // follows the host's report and tells its clock to everybody else (HandleSeaClock).
        private void ReportWaveClock()
        {
            if (!GameNetwork.IsClient || GameNetwork.MyPeer?.IsSynchronized != true) return;
            float now = MBCommon.GetApplicationTime();
            if (now < _nextWaveClockReport) return;
            _nextWaveClockReport = now + 2f;
            GameNetwork.BeginModuleEventAsClient();
            GameNetwork.WriteMessage(new CoopOpenSeaWaveClock(CoopClientSeaClock.Seconds));
            GameNetwork.EndModuleEventAsClient();
        }

        private float _nextWaveClockReport;

        // The server's sea clock, sent to every player whose clock the server does not follow.
        private void HandleSeaClock(GameNetworkMessage raw) =>
            CoopClientSeaClock.Receive(Mission, ((CoopOpenSeaSeaClock)raw).Seconds);

        public override void OnMissionTick(float dt)
        {
            CoopClientSeaClock.FrameTick();
            if (CoopSeaWaveProbe.Due(Mission)) CoopSeaWaveProbe.Write(Mission, "Client", CoopClientSeaClock.ProbeText);
            ReportWaveClock();
            ApplyPendingReplicaStationUsers();
            ExpireDeploymentResult();
            ApplyFleetAssignments();
            ApplyReplicaCaptains();
            CoopNavalShipCaptains.Follow(Mission);
            if (_offFleetReplicaCrew.Count > 0) HideOffFleetReplicaCrew();
            if (ControlTraceEnabled)
                TraceControlState();
            TraceHelmState();
            TraceUseKey();
            TickCollisionShake(dt);
            ReleaseStaleShipCamera();
            if (!GameNetwork.IsClient || GameNetwork.MyPeer?.IsSynchronized != true ||
                _fleetAssignmentFailed || _fleetAssignmentRevision <= 0 ||
                _ships.Any(ship => !ship.Removed && !ship.InReserve && (ship.Root == null || ship.Revision <= 0)))
                return;
            if (!_readySent)
            {
                GameNetwork.BeginModuleEventAsClient();
                GameNetwork.WriteMessage(new CoopOpenSeaReplicasReady(_openingId));
                GameNetwork.EndModuleEventAsClient();
                _readySent = true;
            }

            ApplyServerDeploymentState();

            foreach (var ship in _ships)
                if (LiveReplica(ship) && ship.VisualState != null && ship.VisualState.Revision <= ship.Revision)
                {
                    ship.Playback.Advance(dt);
                    ApplyReplicaHullFrame(ship);
                    _controls.ApplyReplicaSailVisuals(ship.VisualState, ship.VisualSails, ship.DisplayedFrame, dt);
                    _controls.ApplyReplicaRowingVisuals(ship.VisualRowing, ship.Playback.Current);
                    ApplyReplicaSeatPlacements(ship);
                    ApplyBoardingPresentation(ship);
                }

            UpdateBridges();
            if (Mission.PlayerTeam != null)
            {
                _lastCrewSide = Mission.PlayerTeam.Side;
            }

            bool piloted = Mission.MainAgent?.IsActive() == true && _ships.Any(ship =>
                LiveReplica(ship) && ship.Piloted && ReferenceEquals(CurrentReplicaFormation(ship)?.Team, Mission.MainAgent.Team) &&
                ReferenceEquals(_controls.Helm(ship.Root).PilotAgent, Mission.MainAgent));
            // Native ship ticks are disabled on replicas. Mirror only the
            // server-confirmed local pilot transition so stock ship UI receives
            // OnShipControllerChanged; never run its simulation/input update.
            foreach (var ship in _ships.Where(LiveReplica))
                _controls.SetReplicaPlayerControl(ship.Root, piloted && ship.Piloted &&
                    ReferenceEquals(_controls.Helm(ship.Root).PilotAgent, Mission.MainAgent));
            if (!piloted)
            {
                _nativeRecord = null;
                _nativeInputShip = null;
                _pendingDoubleTap = 0;
                return;
            }
            var input = Mission.InputManager;
            if (input == null)
                return;
            if (Mission.CurrentTime < _nextHelmSend || _nativeRecord == null || _nativeInputShip == null ||
                !_nativeInputShip.Piloted || Mission.CurrentTime - _nativeInputAt > 0.4f)
                return;
            _nextHelmSend = Mission.CurrentTime + 0.1f;
            var command = _controls.CaptureInput(_openingId, _nativeInputShip.Root, _nativeRecord,
                _nativeInputShip.RequestedControlRevision, _nativeInputShip.DesiredOarsmen, false, _pendingDoubleTap);
            GameNetwork.BeginModuleEventAsClient();
            GameNetwork.WriteMessage(command);
            GameNetwork.EndModuleEventAsClient();
            _pendingDoubleTap = 0;
        }

        private static CoopOpenSeaDuelClient Active =>
            GameNetwork.IsClient ? TaleWorlds.MountAndBlade.Mission.Current?.GetMissionBehavior<CoopOpenSeaDuelClient>() : null;

        private void ApplyReplicaHullFrame(ClientShip ship)
        {
            var frame = ship.Playback.Frame;
            var entity = ship.Entity.WeakEntity;
            if (frame != ship.DisplayedFrame)
            {
                entity.SetGlobalFrame(in frame, ship.Playback.Resets != ship.PlaybackResets);
                entity.UpdateAttachedNavigationMeshFaces();
                ship.DisplayedFrame = frame;
            }
            ship.PlaybackResets = ship.Playback.Resets;
            RefreshReplicaBounds(ship.Root, entity);
        }

        private static bool BeforeCreate(GameNetworkMessage baseMessage)
        {
            var replica = Active;
            if (replica == null || !(baseMessage is CreateMissionObject message) || !message.ObjectId.CreatedAtRuntime)
                return true;

            var ship = replica.Find(message.ObjectId);
            if (ship == null)
                return true;
            replica.CreateShip(message, ship);
            return false;
        }

        private static bool BeforeShipTickRequirement(ref ScriptComponentBehavior.TickRequirement __result)
        {
            if (Active == null)
                return true;
            __result = default;
            return false;
        }

        private ClientShip Find(MissionObjectId objectId) =>
            objectId.CreatedAtRuntime ? _ships.FirstOrDefault(ship => ship.ObjectId == objectId.Id) : null;

        private void CreateShip(CreateMissionObject message, ClientShip ship)
        {
            if (ship.Entity != null || ship.Removed)
                return;
            if (message.Prefab != ship.Prefab)
            {
                ModLogger.Info("CoopOpenSea: client rejected a ship prefab that differs from the manifest.");
                return;
            }

            GameEntity entity = null;
            try
            {
                bool inReserve = ship.InReserve;
                ship.InReserve = false;
                var creationFrame = RestoreRigidShipFrame(message.Frame);
                entity = GameEntity.InstantiateWithRestOffset(Mission.Scene, message.Prefab, createPhysics: true,
                    creationFrame, -0.1f, callScriptCallbacks: false);
                if (entity == null)
                    throw new InvalidOperationException("The client ship prefab could not be instantiated.");
                _prune.Invoke(null, new object[] { entity.WeakEntity, ship.Origin.GetShipVisualSlotInfos() });
                var root = entity.GetFirstScriptOfType<MissionObject>();
                var children = entity.GetChildren().Select(child => child.GetFirstScriptOfType<MissionObject>())
                    .Where(child => child != null).ToArray();
                if (root == null || children.Length != message.ChildObjectIds.Count)
                    throw new InvalidOperationException("The client ship object tree differs from the authoritative prefab.");

                entity.CreateAndAddScriptComponent(nameof(ShipVisual), false);
                var visual = entity.GetFirstScriptOfType<ShipVisual>() ??
                    throw new InvalidOperationException("The client ship visual script is unavailable.");
                var team = ship.Side == BattleSideEnum.Attacker ? Mission.AttackerTeam : Mission.DefenderTeam;
                if (team == null)
                    throw new InvalidOperationException("The naval team did not arrive before its ship visual.");
                if (!Helpers.ShipHelper.TryGetSailColors(ship.Origin, out var sailColors))
                    sailColors = (team.Color, team.Color2);
                visual.Initialize(ship.Origin.RandomValue, ship.Origin.CustomSailPatternId,
                    health: ship.Origin.HitPoints / ship.Origin.MaxHitPoints, sailColors: sailColors);
                entity.CallScriptCallbacks(registerScriptComponents: true);
                root.Id = message.ObjectId;
                for (int index = 0; index < children.Length; index++)
                    children[index].Id = message.ChildObjectIds[index];
                InitializeNativeReplica(ship, root, entity);
                // Match the server's post-initialization capture phase. Stock
                // ship callbacks also need their owners before rejection cleanup.
                var boundObjects = CoopOpenSeaNativeControls.BindObjectIds(root, ship.ObjectMap);
                ReindexReplicaDetachments(ship.Side == BattleSideEnum.Attacker ? Mission.AttackerTeam : Mission.DefenderTeam);
                RefreshReplicaBounds(root, entity.WeakEntity);
                ship.Entity = entity;
                ship.Root = root;
                ship.Visual = visual;
                RegisterReplicaStations(ship, boundObjects);
                RegisterReplica(ship);
                if (inReserve)
                {
                    var assignment = _getReplicaAssignment.Invoke(_shipsLogic, new object[] { team.TeamSide, (FormationClass)ship.Slot });
                    _setReplicaFormation.Invoke(root, new object[] { null });
                    _clearReplicaAssignment.Invoke(assignment, null);
                    SetReplicaReserve(ship, true);
                }
            }
            catch (Exception ex)
            {
                FailFleetAssignments(ex);
                // Root is published only after ID binding and detachment reindex.
                // A later registry/event failure must also release its assignment.
                if (ship.Root != null) RemoveReplica(ship);
                if (entity != null && entity.WeakEntity.IsValid) entity.Remove(82);
            }
        }

        private void InitializeNativeReplica(ClientShip ship, MissionObject root, GameEntity entity)
        {
            var hostTeam = HostSide == BattleSideEnum.Attacker ? Mission.AttackerTeam : Mission.DefenderTeam;
            var team = ship.Side == BattleSideEnum.Attacker ? Mission.AttackerTeam : Mission.DefenderTeam;
            if (hostTeam == null || team == null || !_controls.ShipType.IsInstanceOfType(root))
                throw new InvalidOperationException("The native teams or naval ship script did not arrive before the ship.");
            // InitForMission resolves the assignment key through Mission.GetTeam.
            // A late raid replica must still use the host mapping, then restore
            // the local side for the peer's selection and camera.
            var previousTeam = Mission.PlayerTeam;
            Mission.PlayerTeam = hostTeam;
            try
            {
                object assignment = _assignShip.Invoke(_shipsLogic, new object[] { team.TeamSide, (FormationClass)ship.Slot, ship.Origin });
                _initializeShip.Invoke(root, new[] { (object)ship.Index, 1UL << ship.Index, assignment, _shipsLogic });
                _bindShip.Invoke(assignment, new object[] { root });
            }
            finally
            {
                if (_isRaid && previousTeam != null && !ReferenceEquals(previousTeam, hostTeam))
                    Mission.PlayerTeam = previousTeam;
            }
            entity.DisableDynamicBodySimulation();
            FinishReplicaMachine(_controls.Helm(root));
            var ballista = _controls.Ballista(root);
            if (ballista != null) FinishReplicaMachine(ballista);
            // Native oar deployment installs animation/hand-IK cleanup used by
            // the replicated StopUsingObject when an AI rower becomes a player.
            foreach (UsableMachine oar in (IEnumerable)_oarMachines.GetValue(root))
                FinishReplicaMachine(oar);
            _controls.PrepareClimbingMachines(root);
        }

        private void HandleShipUpdate(GameNetworkMessage raw)
        {
            var update = (CoopOpenSeaShipUpdate)raw;
            var ship = Find(update.ObjectId);
            if (!LiveReplica(ship) || update.Revision <= ship.Revision)
                return;
            MatrixFrame frame;
            try { frame = RestoreRigidShipFrame(update.Frame); }
            catch (InvalidOperationException) { return; }
            bool initial = ship.Revision == 0;
            ship.Revision = update.Revision;
            ship.PendingFrames[update.Revision] = frame;
            while (ship.PendingFrames.Count > CoopOpenSeaReplicaPlayback.MaxSamples)
                ship.PendingFrames.Remove(ship.PendingFrames.Keys.Min());
            if (initial)
            {
                var entity = ship.Entity.WeakEntity;
                entity.SetGlobalFrame(in frame, true);
                entity.UpdateAttachedNavigationMeshFaces();
                ship.DisplayedFrame = frame;
                RefreshReplicaBounds(ship.Root, entity);
            }
            ship.Origin.ApplyReplicaHealth(update.Hull, update.Sail);
            ship.Visual.UpdateParameters(health: update.Hull);
            ship.Piloted = update.Piloted;
            ship.DesiredBridges = update.Bridges;
            ApplyControlUpdate(ship, update);
        }

        internal static MatrixFrame RestoreRigidShipFrame(MatrixFrame frame)
        {
            // The original packet codec quantizes scale1 to0.999 and rotation
            // components to0.002. Ship/oar local transforms assume unit axes;
            // restore the rigid-body invariant before callbacks cache geometry.
            // Admit only codec-sized error; never normalize arbitrary scaling,
            // reflection, shear or non-finite input into a usable ship frame.
            var axes = new[] { frame.rotation.s, frame.rotation.f, frame.rotation.u };
            if (!FiniteShipVector(frame.origin) || axes.Any(axis => !FiniteShipVector(axis) ||
                    Math.Abs(Vec3.DotProduct(axis, axis) - 1f) > 0.02f) ||
                Math.Abs(Vec3.DotProduct(axes[0], axes[1])) > 0.01f ||
                Math.Abs(Vec3.DotProduct(axes[0], axes[2])) > 0.01f ||
                Math.Abs(Vec3.DotProduct(axes[1], axes[2])) > 0.01f ||
                Vec3.DotProduct(Vec3.CrossProduct(axes[0], axes[1]), axes[2]) < 0.97f)
                throw new InvalidOperationException("The naval replica frame is not a compressed rigid transform.");
            frame.rotation.Orthonormalize();
            return frame;
        }

        private static bool FiniteShipVector(Vec3 value) =>
            !float.IsNaN(value.x) && !float.IsInfinity(value.x) &&
            !float.IsNaN(value.y) && !float.IsInfinity(value.y) &&
            !float.IsNaN(value.z) && !float.IsInfinity(value.z);

        private void RefreshReplicaBounds(MissionObject root, WeakGameEntity entity)
        {
            // MissionShip owns custom culling bounds. Its suppressed simulation
            // tick normally performs this exact cache/recompute sequence.
            if (!(bool)_boundsInvalid.GetValue(root))
                return;
            _computeBounds.Invoke(root, null);
            entity.RecomputeBoundingBox();
        }

        private void TraceControlState()
        {
            if (!ControlTraceEnabled || Mission == null || !ReferenceEquals(Mission, TaleWorlds.MountAndBlade.Mission.Current) ||
                Mission.MissionEnded || !Mission.MissionBehaviors.Contains(this)) return;
            try
            {
                var agent = Mission.MainAgent;
                if (!GameNetwork.IsClient || agent == null || !agent.IsActive() ||
                    !_controlTraceWindow.TryTake(ControlTraceEnabled, Mission.CurrentTime, Mission.Mode == MissionMode.Battle,
                        _ships.Any(ship => ship.Piloted || CoopOpenSeaMotionTrace.Moving(ship.VisualState)),
                        _ships.Any(ship => !ship.Removed && ship.DesiredBridges.Length > 0), out string tracePhase))
                    return;
                _controlTraceSamples++;
                string motion = CoopOpenSeaMotionTrace.Capture(ControlTraceEnabled, Mission, this, _openingId,
                    "client", tracePhase, agent, _ships.Where(LiveReplica).Select(ship => new CoopOpenSeaMotionTrace.Ship
                    { Root = ship.Root, State = ship.VisualState, DisplayTime = ship.Playback.Time, Bridges = ship.DesiredBridges.Length }));
                CoopOpenSeaMotionTrace.Write(motion);
                var controller = Mission.GetMissionBehavior<TaleWorlds.MountAndBlade.View.MissionViews.MissionMainAgentController>();
                var input = Mission.InputManager;
                var screen = controller?.MissionScreen;
                var controllerType = typeof(TaleWorlds.MountAndBlade.View.MissionViews.MissionMainAgentController);
                object activated = controller == null ? null : controllerType.GetField("_activated", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(controller);
                object agentAdded = controller == null ? null : controllerType.GetField("_isPlayerAgentAdded", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(controller);
                var used = agent.CurrentlyUsedGameObject;
                var interaction = controller?.InteractionComponent;
                object interactable = interaction == null ? null : interaction.GetType().GetField("_currentInteractableObject", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(interaction);
                var helmPoint = !LiveReplica(_hostShip) ? null : _controls.Helm(_hostShip.Root).PilotStandingPoint;
                string helmState = helmPoint == null ? "none" :
                    "id=" + helmPoint.Id + " disabled=" + helmPoint.IsDisabledForPlayers +
                    " deactivated=" + helmPoint.IsDeactivated + " user=" + (helmPoint.UserAgent?.Index ?? -1) +
                    " aiUser=" + helmPoint.HasAIUser + " vacant=" + agent.ObjectHasVacantPosition(helmPoint) +
                    " allowed=" + agent.CanUseObject(helmPoint) +
                    " controller=" + typeof(StandingPoint).GetField("_validControllerType", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(helmPoint) +
                    " ownPosition=" + helmPoint.UseOwnPositionInsteadOfWorldPosition +
                    " entity=" + helmPoint.GameEntity.GlobalPosition +
                    " userFrame=" + helmPoint.GetUserFrameForAgent(agent).Origin.GetVec3WithoutValidity();
                ModLogger.Info("CoopOpenSea control trace: sample=" + _controlTraceSamples +
                    " mode=" + Mission.Mode + " agent=" + agent.Index + " controller=" + agent.Controller +
                    " flags=" + agent.GetAgentFlags() + " combat=" + agent.CombatActionsEnabled +
                    " viewDisabled=" + controller?.IsDisabled + " orderMenu=" + Mission.IsOrderMenuOpen +
                    " clearScene=" + Mission.ClearSceneTimerElapsedTime +
                    " used=" + (used?.GetType().FullName ?? "none") +
                    " main=" + agent.GetPrimaryWieldedItemIndex() + " off=" + agent.GetOffhandWieldedItemIndex() +
                    " weapons=" + string.Join(",", Enumerable.Range(0, 4).Select(index =>
                        agent.Equipment[(EquipmentIndex)index].Item?.StringId ?? "empty")) +
                    " attack=" + (input?.IsGameKeyDown(9) ?? false) +
                    " weaponKey=" + (input?.IsGameKeyDown(11) ?? false) +
                    " rawAttack=" + Input.IsKeyDown(InputKey.LeftMouseButton) +
                    " rawF=" + Input.IsKeyDown(InputKey.F) + " rawW=" + Input.IsKeyDown(InputKey.W) +
                    " axisX=" + (input?.GetGameKeyAxis("MovementAxisX") ?? 0f) +
                    " axisY=" + (input?.GetGameKeyAxis("MovementAxisY") ?? 0f) +
                    " activated=" + (activated ?? "unavailable") + " agentAdded=" + (agentAdded ?? "unavailable") +
                    " chat=" + controller?.IsChatOpen + " ghost=" + screen?.IsCheatGhostMode +
                    " photo=" + screen?.IsPhotoModeEnabled + " mouse=" + screen?.MouseVisible +
                    " radial=" + screen?.IsRadialMenuActive +
                    " movement=" + agent.MovementFlags + " vector=" + agent.MovementInputVector +
                    " events=" + agent.EventControlFlags + " look=" + agent.LookDirection +
                    " lookLocked=" + agent.IsLookDirectionLocked + " movementLock=" + agent.MovementLockedState +
                    " peerAgent=" + (GameNetwork.MyPeer?.ControlledAgent?.Index ?? -1) +
                    " interaction=" + Mission.IsMainAgentObjectInteractionEnabled +
                    " itemInteraction=" + Mission.IsMainAgentItemInteractionEnabled +
                    " useKey=" + (input?.IsGameKeyDown(13) ?? false) +
                    " sceneUseKey=" + (screen?.SceneLayer?.Input.IsGameKeyDown(13) ?? false) +
                    " focus=" + (interaction?.CurrentFocusedObject?.GetType().FullName ?? "none") +
                    " focusMachine=" + (interaction?.CurrentFocusedMachine?.GetType().FullName ?? "none") +
                    " interactable=" + (interactable?.GetType().FullName ?? "none") +
                    " machineAbility=" + agent.IsAbleToUseMachine() + " movementMode=" + agent.MovementMode +
                    " position=" + agent.Position + " playerSide=" + Mission.PlayerTeam?.Side +
                    " agentSide=" + agent.Team?.Side + " helm=" + helmState +
                    // Managed presentation evidence only; the existing explicit
                    // trace gate and bounded phase windows remain the sole owner.
                    " rowingTime=" + _hostShip?.VisualState?.SampleTime.ToString("R", System.Globalization.CultureInfo.InvariantCulture) +
                    " playbackTime=" + _hostShip?.Playback.Time.ToString("R", System.Globalization.CultureInfo.InvariantCulture) +
                    " playbackSamples=" + _hostShip?.Playback.Count + " playbackResets=" + _hostShip?.Playback.Resets +
                    " sourceRowing=" + (_hostShip?.VisualState == null ? "pending" : string.Join(";", _hostShip.VisualState.Rowing.Select(side =>
                        string.Join(",", side.Cycle.Select(value => value.ToString("R", System.Globalization.CultureInfo.InvariantCulture)))))) +
                    " displayedRowing=" + (_hostShip?.Playback.Current == null ? "pending" : string.Join(";", _hostShip.Playback.Current.Select(side =>
                        string.Join(",", side.Cycle.Select(value => value.ToString("R", System.Globalization.CultureInfo.InvariantCulture)))))));
            }
            catch (Exception ex)
            {
                ModLogger.Info("CoopOpenSea control trace unavailable: " + ex.GetType().Name);
            }
        }

        private void UpdateBridges()
        {
            foreach (var ship in _ships)
            {
                foreach (var previous in ship.Bridges.ToArray())
                {
                    if (LiveReplica(ship) && LiveReplica(Find(previous.Key.Ship)) && ship.DesiredBridges.Any(link => link.Equals(previous.Key)))
                        continue;
                    if (previous.Value != null && LiveReplica(ship))
                        _controls.RemoveBridgeReplica(previous.Value);
                    ship.Bridges.Remove(previous.Key);
                }
            }
            foreach (var ship in _ships)
            {
                if (!LiveReplica(ship))
                    continue;
                foreach (var link in ship.DesiredBridges)
                {
                    var target = Find(link.Ship);
                    if (ship.Bridges.ContainsKey(link) || !LiveReplica(target))
                        continue;
                    try
                    {
                        ship.Bridges.Add(link, _controls.CreateBridgeReplica(ship.Root, target.Root, link.Source, link.Target));
                    }
                    catch (Exception ex)
                    {
                        ship.Bridges.Add(link, null);
                        ModLogger.Error("CoopOpenSea: client could not reproduce the native boarding bridge.", ex);
                    }
                }
            }
        }

        private static void ReindexReplicaDetachments(Team team)
        {
            var manager = team?.DetachmentManager ??
                throw new InvalidOperationException("The naval replica detachment manager is unavailable.");
            var field = AccessTools.DeclaredField(typeof(DetachmentManager), "_detachmentDataDictionary");
            if (field?.FieldType != typeof(Dictionary<IDetachment, DetachmentData>))
                throw new MissingFieldException("The native detachment index contract is unavailable.");
            var index = (Dictionary<IDetachment, DetachmentData>)field.GetValue(manager);
            // InitForMission registers machines while nested IDs are still -1.
            // MissionObject.GetHashCode uses Id, so binding the authoritative map
            // invalidates those buckets. Rehash the existing records exactly once
            // at creation, before any crew arrives; preserve dictionary/data identity.
            var rebuilt = new Dictionary<IDetachment, DetachmentData>(index.Count, index.Comparer);
            foreach (var item in index)
                rebuilt.Add(item.Key, item.Value);
            if (rebuilt.Count != manager.Detachments.Count)
                throw new InvalidOperationException("The naval replica detachment records disagree.");
            foreach (var item in manager.Detachments)
                if (!rebuilt.TryGetValue(item.Item1, out var data) || !ReferenceEquals(data, item.Item2))
                    throw new InvalidOperationException("The naval replica detachment record is not preserved.");
            foreach (var formation in team.FormationsIncludingSpecialAndEmpty)
                foreach (var detachment in formation.Detachments)
                    if (!rebuilt.ContainsKey(detachment))
                        throw new InvalidOperationException("The naval replica formation has an unregistered detachment.");
            index.Clear();
            foreach (var item in rebuilt)
                index.Add(item.Key, item.Value);
        }

        private sealed class ClientShip
        {
            internal int DeploymentCommanderIndex = -1;
            internal int ShownCrewSpirit;
            internal bool DeploymentCrewLocked;
            internal int DeploymentBelowDeck;
            internal readonly int ObjectId;
            internal readonly CoopOpenSeaShipObjectMap ObjectMap;
            internal readonly CoopNavalShipOrigin Origin;
            internal readonly string Prefab;
            internal readonly BattleSideEnum Side;
            internal readonly int Slot;
            internal readonly int Index;
            internal readonly Dictionary<CoopOpenSeaBridgeLink, object> Bridges = new Dictionary<CoopOpenSeaBridgeLink, object>();
            internal CoopOpenSeaBridgeLink[] DesiredBridges = Array.Empty<CoopOpenSeaBridgeLink>();
            internal GameEntity Entity;
            internal MissionObject Root;
            internal ShipVisual Visual;
            internal int Revision;
            internal bool Piloted;
            internal bool Removed;
            internal bool InReserve;
            internal int ControlRevision, RequestedControlRevision, DesiredSail, DesiredOarsmen;
            internal bool OarsLocked;
            internal MatrixFrame DisplayedFrame;
            internal int PlaybackResets;
            internal int LastHullFireImpact;
            internal int LastCollisionImpact;
            internal CoopOpenSeaVisualStateAssembler VisualAssembler;
            internal CoopOpenSeaShipVisualState VisualState;
            internal MissionObject[] VisualSails;
            internal CoopOpenSeaNativeControls.RowingMap VisualRowing;
            internal readonly List<ReplicaOar> Oars = new List<ReplicaOar>();
            internal readonly Dictionary<int, MatrixFrame> PendingFrames = new Dictionary<int, MatrixFrame>();
            internal readonly CoopOpenSeaReplicaPlayback Playback = new CoopOpenSeaReplicaPlayback();
            internal bool VisualFailureLogged;

            internal ClientShip(MBObjectManager registry, CoopOpenSeaShip ship, int objectId, BattleSideEnum side, int slot, int index,
                CoopOpenSeaShipObjectMap objectMap)
            {
                ObjectId = objectId;
                ObjectMap = objectMap;
                Side = side;
                Slot = slot;
                Index = index;
                Origin = CoopNavalShipCatalog.CreateShipOrigin(registry, ship);
                Prefab = registry.GetObject<MissionShipObject>(Origin.OriginShipId).Prefab;
            }
        }

        private object _nativeRecord;
        private MissionBehavior _nativeControlView;
        private ClientShip _nativeInputShip;
        private float _nativeInputAt;
        private int _pendingDoubleTap;

        private ClientShip ConfirmedLocalShip()
        {
            if (!GameNetwork.IsClient || Mission.MainAgent?.IsActive() != true) return null;
            foreach (var ship in _ships)
                if (LiveReplica(ship) && ship.Piloted && !_fleetAssignmentFailed &&
                    ReferenceEquals(CurrentReplicaFormation(ship)?.Team, Mission.MainAgent.Team) &&
                    ReferenceEquals(_controls.Helm(ship.Root).PilotAgent, Mission.MainAgent)) return ship;
            return null;
        }

        internal void CaptureNativeInput(MissionBehavior view, object controller, object record)
        {
            var ship = ConfirmedLocalShip();
            if (ship == null || !ReferenceEquals(view?.Mission, Mission) ||
                !ReferenceEquals(_controls.PlayerController(ship.Root), controller)) return;
            if (!ReferenceEquals(_nativeInputShip, ship))
            {
                _nativeInputShip = ship;
                _nativeControlView = view;
                _nativeRecord = null;
                _pendingDoubleTap = 0;
                GameMode.CoopOpenSeaClientViews.SetSailPresentation(view, ship.DesiredSail);
                return; // Discard the record made before synchronizing this helm's sail state.
            }
            int sail = _controls.InputSail(record);
            QueueSail(ship, sail);
            _nativeRecord = record;
            int doubleTap = _controls.InputDoubleTap(record);
            if (doubleTap != 0) _pendingDoubleTap = doubleTap;
            _nativeInputAt = Mission.CurrentTime;
        }

        internal void CaptureOarsmenOrder(object order, int level)
        {
            var ship = ConfirmedLocalShip();
            if (ship == null || level < 0 || level > 2 || ship.OarsLocked ||
                !ReferenceEquals(_controls.Order(ship.Root), order)) return;
            ship.RequestedControlRevision = checked(Math.Max(ship.RequestedControlRevision, ship.ControlRevision) + 1);
            ship.DesiredOarsmen = level;
            _controls.MirrorReplicaOars(ship.Root, level, ship.OarsLocked);
        }

        internal void CaptureSailOrder(MissionBehavior view, int sail)
        {
            var ship = ConfirmedLocalShip();
            if (ship == null || !ReferenceEquals(view?.Mission, Mission)) return;
            if (QueueSail(ship, sail)) _nativeRecord = null;
        }

        private static bool QueueSail(ClientShip ship, int sail)
        {
            if (sail < 0 || sail > 2) throw new ArgumentOutOfRangeException(nameof(sail));
            if (sail == ship.DesiredSail) return false;
            ship.RequestedControlRevision = checked(Math.Max(ship.RequestedControlRevision, ship.ControlRevision) + 1);
            ship.DesiredSail = sail;
            return true;
        }
        private void ApplyControlUpdate(ClientShip ship, CoopOpenSeaShipUpdate update)
        {
            ship.ControlRevision = update.ControlRevision;
            ship.OarsLocked = update.OarsLocked;
            if (!update.Piloted || update.ControlRevision >= ship.RequestedControlRevision)
            {
                if (ship.DesiredSail != update.SailInput && ReferenceEquals(ship, _nativeInputShip))
                    _nativeRecord = null;
                ship.RequestedControlRevision = update.ControlRevision;
                ship.DesiredSail = update.SailInput;
                ship.DesiredOarsmen = update.Oarsmen;
            }
            _controls.MirrorReplicaOars(ship.Root, ship.DesiredOarsmen, ship.OarsLocked);
            if (ReferenceEquals(ship, _nativeInputShip) && _nativeControlView != null)
                GameMode.CoopOpenSeaClientViews.SetSailPresentation(_nativeControlView, ship.DesiredSail);
        }

        private void HandleVisualChunk(GameNetworkMessage raw)
        {
            var chunk = (CoopOpenSeaVisualChunk)raw;
            if (chunk.OpeningId != _openingId) return;
            var ship = Find(chunk.ObjectId);
            if (!LiveReplica(ship)) return;
            if (ship.VisualAssembler == null) ship.VisualAssembler = new CoopOpenSeaVisualStateAssembler(_openingId, ship.ObjectId);
            var state = ship.VisualAssembler.Add(chunk);
            if (state == null) return;
            bool previouslyLanded = ship.VisualState?.RaidLanded == true;
            if ((state.RaidLanded && !_isRaid) || (previouslyLanded &&
                (!state.RaidLanded || !ship.VisualState.RaidJumpPointIds.SequenceEqual(state.RaidJumpPointIds)))) return;
            if (!ship.PendingFrames.TryGetValue(state.Revision, out var frame)) return;
            try
            {
                var sails = _controls.ValidateVisualMap(ship.Root, state);
                var rowing = _controls.ValidateRowingMap(ship.Root, state);
                var seats = ValidateReplicaOarState(ship, state);
                var helm = ValidateReplicaHelm(ship, state);
                var landingPoints = state.RaidLanded && !previouslyLanded
                    ? _controls.ValidateRaidLandingPointIds(ship.Root, state.RaidJumpPointIds) : null;
                if (!ship.Playback.Accept(state, frame)) return;
                bool placed = state.PlacementRevision > (ship.VisualState?.PlacementRevision ?? 0);
                bool igniteHull = state.HullBurning && ship.VisualState?.HullBurning != true;
                bool igniteSails = state.SailsIgnited && ship.VisualState?.SailsIgnited != true;
                if (landingPoints != null)
                {
                    CoopOpenSeaNativeControls.LockRaidLandingPointFrames(landingPoints);
                    foreach (var point in landingPoints)
                        point.IsDisabledForPlayers = Array.BinarySearch(state.RaidJumpPointIds, point.Id.Id) < 0;
                    PresentRaidLanding(ship);
                }
                ship.VisualSails = sails;
                ship.VisualRowing = rowing;
                ship.VisualState = state;
                ApplyReplicaFire(ship, sails, state, igniteHull, igniteSails);
                PresentReplicaCollisionImpacts(ship, state);
                helm.Source = new ReplicaHelmState(state.Revision, state.Helm);
                for (int index = 0; index < seats.Length; index++)
                    seats[index].Source = new ReplicaOarState(state.Revision, state.Seats[index]);
                // A deployment move's authoritative crew teleports follow this
                // snapshot. Apply its hull before the native agent handlers run.
                if (placed) ApplyReplicaHullFrame(ship);
                foreach (int revision in ship.PendingFrames.Keys.Where(value => value <= state.Revision).ToArray())
                    ship.PendingFrames.Remove(revision);
            }
            catch (InvalidOperationException ex)
            {
                if (ControlTraceEnabled && !ship.VisualFailureLogged)
                {
                    ship.VisualFailureLogged = true;
                    ModLogger.Info("CoopOpenSea: authoritative visual inventory rejected: " + ex.Message);
                }
            }
        }

        private void PresentRaidLanding(ClientShip ship)
        {
            try { _controls.PresentRaidLanding(ship.Root); }
            catch (TargetInvocationException ex)
            {
                ModLogger.Error("CoopOpenSea: native raid landing presentation failed.", ex);
            }
        }

        // The replica's own fire hit points never change: only the server
        // simulates fire. NaN means the ship is not a known live replica.
        internal float ReplicaFireHitPoints(MissionObject root)
        {
            var ship = root == null ? null : Find(root.Id);
            return ship?.VisualState != null && ReferenceEquals(ship.Root, root)
                ? ship.VisualState.FireHealth * ship.Origin.MaxFireHitPoints : float.NaN;
        }

        private void ApplyReplicaFire(ClientShip ship, MissionObject[] sails, CoopOpenSeaShipVisualState state,
            bool igniteHull, bool igniteSails)
        {
            var impacts = state.HullFireImpacts;
            if (!igniteHull && !igniteSails && impacts.Length == 0) return;
            try
            {
                foreach (var impact in impacts)
                {
                    if (impact.Sequence <= ship.LastHullFireImpact) continue;
                    ship.LastHullFireImpact = impact.Sequence;
                    _controls.ApplyReplicaHullFireImpact(ship.Root, impact);
                }
                if (igniteHull) _controls.ApplyReplicaHullFire(ship.Root);
                if (igniteSails) _controls.ApplyReplicaSailFire(sails, state.Sails);
            }
            catch (System.Reflection.TargetInvocationException ex)
            {
                ModLogger.Error("CoopOpenSea: native ship fire presentation failed.", ex);
            }
        }

        private BattleSideEnum HostSide => _hostShip?.Side ?? _shoreHostSide ?? BattleSideEnum.None;

        internal static bool ReversesSides(Mission mission)
        {
            var owner = Active;
            return owner?._reversesMissionSides == true && ReferenceEquals(owner.Mission, mission);
        }

        // The same swap projects in either direction, preserving non-combat sides.
        internal static BattleSideEnum MapSelectionSide(Mission mission, BattleSideEnum side)
        {
            if (!ReversesSides(mission)) return side;
            switch (side)
            {
                case BattleSideEnum.Attacker: return BattleSideEnum.Defender;
                case BattleSideEnum.Defender: return BattleSideEnum.Attacker;
                default: return side;
            }
        }

        private static bool BeforeTeamSide(Team __instance, ref TeamSideEnum __result)
        {
            if (!GameNetwork.IsClient) return true;
            var mission = Mission.Current;
            if (mission == null || __instance == null || !ReferenceEquals(__instance.Mission, mission) ||
                (!ReferenceEquals(__instance, mission.AttackerTeam) && !ReferenceEquals(__instance, mission.DefenderTeam)))
                return true;
            var owner = mission.GetMissionBehavior<CoopOpenSeaDuelClient>();
            if (owner == null || owner.HostSide == BattleSideEnum.None || !ReferenceEquals(owner.Mission, mission)) return true;
            // Local PlayerTeam follows the selected peer for camera/UI. The
            // native assignment matrix retains its original campaign-side keys.
            __result = __instance.Side == owner.HostSide ? TeamSideEnum.PlayerTeam : TeamSideEnum.EnemyTeam;
            return false;
        }

    }
}
#endif
