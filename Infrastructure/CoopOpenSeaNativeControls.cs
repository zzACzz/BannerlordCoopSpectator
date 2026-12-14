using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Globalization;
using System.Text;
using TaleWorlds.Library;
using TaleWorlds.Engine;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.Infrastructure
{
    // NavalDLC is optional in both builds. Resolve the installed native types
    // only inside the opted-in naval mission.
    internal sealed partial class CoopOpenSeaNativeControls
    {
        private const string Objects = "NavalDLC.Missions.Objects.";
        private const string Machines = Objects + "UsableMachines.";
        private const string Input = "NavalDLC.Missions.ShipInput.";
        internal readonly Type ShipType;
        internal readonly Type ShipsLogicType;
        internal readonly Type PhysicsType;
        private readonly PropertyInfo _helm;
        private readonly PropertyInfo _attachmentMachines;
        private readonly PropertyInfo _attachmentPoints;
        private readonly FieldInfo _sourceOffset;
        private readonly FieldInfo _targetOffset;
        private readonly PropertyInfo _currentAttachment;
        private readonly PropertyInfo _connectedTarget;
        private readonly PropertyInfo _connectedSource;
        private readonly PropertyInfo _targetOwner;
        private readonly PropertyInfo _connectedNavmesh;
        private readonly MethodInfo _preferTarget;
        private readonly MethodInfo _findTarget;
        private readonly MethodInfo _connect;
        private readonly MethodInfo _destroy;
        private readonly MethodInfo _setJointPhysics;
        private readonly PropertyInfo _playerController;
        private readonly MethodInfo _setPlayerInput;
        private readonly MethodInfo _setShipInput;
        private readonly MethodInfo _engageClosestEnemy;
        private readonly MethodInfo _stopShip;
        private readonly ConstructorInfo _makeInput;
        private readonly object _rowerLateralNone, _rowerStop, _rowerForward, _rowerBackward, _rowerNoDoubleTap;
        private readonly object _sailsRaised, _sailsFull;

        internal CoopOpenSeaNativeControls(Assembly naval)
        {
            ShipType = naval.GetType(Objects + "MissionShip", true);
            ShipsLogicType = naval.GetType("NavalDLC.Missions.MissionLogics.NavalShipsLogic", true);
            PhysicsType = naval.GetType("NavalDLC.Missions.NavalPhysics.NavalPhysics", true);
            var sourceType = naval.GetType(Machines + "ShipAttachmentMachine", true);
            var targetType = naval.GetType(Machines + "ShipAttachmentPointMachine", true);
            var attachmentType = sourceType.GetNestedType("ShipAttachment");
            _helm = ShipType.GetProperty("ShipControllerMachine");
            _attachmentMachines = ShipType.GetProperty("AttachmentMachines");
            _attachmentPoints = ShipType.GetProperty("AttachmentPointMachines");
            _sourceOffset = sourceType.GetField("RelatedShipNavmeshOffset");
            _targetOffset = targetType.GetField("RelatedShipNavmeshOffset");
            _currentAttachment = sourceType.GetProperty("CurrentAttachment");
            _connectedTarget = attachmentType.GetProperty("AttachmentTarget");
            _connectedSource = attachmentType.GetProperty("AttachmentSource");
            _targetOwner = targetType.GetProperty("OwnerShip");
            _connectedNavmesh = attachmentType.GetProperty("IsNavmeshConnected");
            _preferTarget = sourceType.GetMethod("SetPreferredTargetShip");
            _findTarget = sourceType.GetMethod("GetBestEnemyAttachment");
            _connect = sourceType.GetMethod("ConnectWithAttachmentPointMachine");
            _destroy = attachmentType.GetMethod("Destroy");
            _setJointPhysics = sourceType.GetMethod("SetShipAttachmentJointPhysicsEnabled");
            _playerController = ShipType.GetProperty("PlayerController");
            var inputType = naval.GetType(Input + "ShipInputRecord", true);
            var lateral = naval.GetType(Input + "RowerLateralInput", true);
            var longitudinal = naval.GetType(Input + "RowerLongitudinalInput", true);
            var sail = naval.GetType(Input + "SailInput", true);
            _makeInput = inputType.GetConstructor(new[] { lateral, longitudinal, longitudinal, typeof(float), sail });
            _setPlayerInput = _playerController?.PropertyType.GetMethod("SetInput", new[] { inputType.MakeByRefType() });
            _setShipInput = ShipType.GetMethod("SetInputRecord", new[] { inputType.MakeByRefType() });
            _rowerLateralNone = Enum.Parse(lateral, "None");
            _rowerStop = Enum.Parse(longitudinal, "Stop");
            _rowerForward = Enum.Parse(longitudinal, "Forward");
            _rowerBackward = Enum.Parse(longitudinal, "Backward");
            _rowerNoDoubleTap = Enum.Parse(longitudinal, "None");
            _sailsRaised = Enum.Parse(sail, "Raised");
            _sailsFull = Enum.Parse(sail, "Full");
            var controllerType = naval.GetType("NavalDLC.Missions.ShipControl.ShipControllerType", true);
            _setReplicaController = ShipType.GetMethod("SetController", new[] { controllerType, typeof(bool) }) ??
                throw new MissingMethodException(ShipType.FullName, "SetController");
            _replicaPlayerController = Enum.Parse(controllerType, "Player");
            _replicaNoController = Enum.Parse(controllerType, "None");
            _nativeInputType = inputType;
            _nativeLateral = lateral;
            _nativeLongitudinal = longitudinal;
            _nativeSail = sail;
            _shipOrder = ShipType.GetProperty("ShipOrder") ?? throw new MissingMemberException("MissionShip.ShipOrder");
            _engageClosestEnemy = _shipOrder.PropertyType.GetMethod("SetShipEngageOrder", new[] { typeof(bool) }) ??
                throw new MissingMethodException(_shipOrder.PropertyType.FullName, "SetShipEngageOrder(bool)");
            _stopShip = _shipOrder.PropertyType.GetMethod("SetShipStopOrder", Type.EmptyTypes) ??
                throw new MissingMethodException(_shipOrder.PropertyType.FullName, "SetShipStopOrder()");
            _oarsmenLevel = _shipOrder.PropertyType.GetField("<OarsmenLevel>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
            _oarsmenLocked = _shipOrder.PropertyType.GetField("_oarLevelOverridden", BindingFlags.Instance | BindingFlags.NonPublic);
            _setOarsmen = _shipOrder.PropertyType.GetMethod("SetOrderOarsmenLevel", new[] { typeof(int) });
            _shipInputRecord = ShipType.GetField("_inputRecord", BindingFlags.Instance | BindingFlags.NonPublic);
            if (_oarsmenLevel?.FieldType != typeof(int) || _oarsmenLocked?.FieldType != typeof(bool) ||
                _setOarsmen?.ReturnType != typeof(void) || _shipInputRecord?.FieldType != inputType)
                throw new MissingMemberException("The native naval control-state contract is unavailable.");
            InitializeNativePresentationContract(naval);
            InitializeFirePresentation(naval);
            InitializeRowingPresentationContract(naval);
            InitializeHelmContract(naval);
            InitializeBoardingContract();
            InitializeBallistaContract();
            if (new MemberInfo[] { _helm, _attachmentMachines, _attachmentPoints, _sourceOffset, _targetOffset,
                _currentAttachment, _connectedTarget, _connectedSource, _targetOwner, _connectedNavmesh, _preferTarget,
                _findTarget, _connect, _destroy, _setJointPhysics, _playerController, _makeInput, _setPlayerInput, _setShipInput }
                .Any(member => member == null))
                throw new MissingMemberException("The installed War Sails ship controls are incomplete.");
        }

        internal UsableMachine Helm(MissionObject ship) => (UsableMachine)_helm.GetValue(ship);

        internal bool IsPlayerControlled(MissionObject ship) => (bool)ShipType.GetProperty("IsPlayerControlled").GetValue(ship);

        internal void EngageClosestEnemy(MissionObject ship) => _engageClosestEnemy.Invoke(Order(ship), new object[] { true });

        internal void StopShip(MissionObject ship) => _stopShip.Invoke(Order(ship), null);

        internal void SetHelmInput(MissionObject ship, Network.Messages.CoopOpenSeaHelmInput command)
        {
            if (command?.IsValid() != true || command.ObjectId != ship.Id)
                throw new InvalidOperationException("The native input does not belong to this ship.");
            object order = Order(ship);
            if (!(bool)_oarsmenLocked.GetValue(order) && (int)_oarsmenLevel.GetValue(order) != command.Oarsmen)
                _setOarsmen.Invoke(order, new object[] { command.Oarsmen });
            object input = _makeInput.Invoke(new[] { Enum.ToObject(_nativeLateral, command.Lateral),
                Enum.ToObject(_nativeLongitudinal, command.Longitudinal), Enum.ToObject(_nativeLongitudinal, command.DoubleTap),
                (object)command.Rudder, Enum.ToObject(_nativeSail, command.Sail) });
            ApplyNativeInput(ship, input);
        }

        private IEnumerable Sources(MissionObject ship) => (IEnumerable)_attachmentMachines.GetValue(ship);

        internal void TryBoard(MissionObject ship, ISet<MissionObject> enemies)
        {
            if (Sources(ship).Cast<object>().Any(source => _currentAttachment.GetValue(source) != null))
                return;
            foreach (object source in Sources(ship))
            {
                _preferTarget.Invoke(source, new object[] { null });
                object target = _findTarget.Invoke(source, new object[] { true, true });
                if (target == null || !(_targetOwner.GetValue(target) is MissionObject enemy) || !enemies.Contains(enemy))
                    continue;
                _connect.Invoke(source, new[] { target, (object)false, false, true });
                return;
            }
        }

        internal IEnumerable<(MissionObject Ship, int Source, int Target)> GetBridges(MissionObject ship)
        {
            foreach (object source in Sources(ship))
            {
                object attachment = _currentAttachment.GetValue(source);
                if (attachment == null || !(bool)_connectedNavmesh.GetValue(attachment))
                    continue;
                object target = _connectedTarget.GetValue(attachment);
                if (target != null && _targetOwner.GetValue(target) is MissionObject targetShip)
                    yield return (targetShip, (int)_sourceOffset.GetValue(source), (int)_targetOffset.GetValue(target));
            }
        }

        internal object CreateBridgeReplica(MissionObject ship, MissionObject enemy, int sourceOffset, int targetOffset)
        {
            object source = Sources(ship).Cast<object>().Single(machine => (int)_sourceOffset.GetValue(machine) == sourceOffset);
            object target = ((IEnumerable)_attachmentPoints.GetValue(enemy)).Cast<object>()
                .Single(point => (int)_targetOffset.GetValue(point) == targetOffset);
            _setJointPhysics.Invoke(source, new object[] { false });
            _connect.Invoke(source, new[] { target, (object)true, true, false });
            return _currentAttachment.GetValue(source) ?? throw new InvalidOperationException("The native boarding bridge did not open.");
        }

        internal void RemoveBridgeReplica(object attachment)
        {
            if (ReferenceEquals(_currentAttachment.GetValue(_connectedSource.GetValue(attachment)), attachment))
                _destroy.Invoke(attachment, null);
        }
        internal static CoopOpenSeaShipObjectMap CaptureObjectIds(MissionObject root)
        {
            var objects = CollectShipObjects(root, out string layout);
            var ids = new int[objects.Count];
            for (int index = 0; index < objects.Count; index++)
            {
                if (!objects[index].Id.CreatedAtRuntime)
                    throw new InvalidOperationException("A naval ship contains a non-runtime mission object.");
                ids[index] = objects[index].Id.Id;
            }
            var map = new CoopOpenSeaShipObjectMap { RootId = root.Id.Id, LayoutSha256 = layout, ObjectIds = ids };
            if (!map.IsValid())
                throw new InvalidOperationException("The server ship has incomplete mission-object identities.");
            return map;
        }

        internal static List<MissionObject> BindObjectIds(MissionObject root, CoopOpenSeaShipObjectMap map)
        {
            if (map?.IsValid() != true || !root.Id.CreatedAtRuntime || root.Id.Id != map.RootId)
                throw new InvalidOperationException("The ship object map differs from the native root identity.");
            var objects = CollectShipObjects(root, out string layout);
            if (layout != map.LayoutSha256 || objects.Count != map.ObjectIds.Length)
                throw new InvalidOperationException("The client ship mission-object layout differs from the server.");
            // Validate the entire map before writing. Root/direct-child IDs from
            // the stock creation message must agree with the complete map.
            for (int index = 0; index < objects.Count; index++)
                if (objects[index].Id.Id >= 0 && (!objects[index].Id.CreatedAtRuntime ||
                    objects[index].Id.Id != map.ObjectIds[index]))
                    throw new InvalidOperationException("A ship object ID conflicts with the native creation payload.");
            for (int index = 0; index < objects.Count; index++)
                objects[index].Id = new MissionObjectId(map.ObjectIds[index], true);
            return objects;
        }

        private static List<MissionObject> CollectShipObjects(MissionObject root, out string layout)
        {
            var objects = new List<MissionObject>();
            var description = new StringBuilder();
            int nodes = 0;
            CollectShipObjects(root.GameEntity, "root", 0, ref nodes, objects, description);
            if (objects.Count == 0 || !ReferenceEquals(objects[0], root))
                throw new InvalidOperationException("The ship is not the first mission object of its prefab.");
            layout = CoopCampaignMissionChannel.Digest(Encoding.UTF8.GetBytes(description.ToString()));
            return objects;
        }

        private static void CollectShipObjects(WeakGameEntity entity, string path, int depth, ref int nodes,
            List<MissionObject> objects, StringBuilder description)
        {
            if (!entity.IsValid || depth > 64 || ++nodes > 8192)
                throw new InvalidOperationException("The naval ship object tree is invalid or exceeds its bounds.");
            int component = 0;
            foreach (var item in entity.GetScriptComponents<MissionObject>())
            {
                if (objects.Count >= CoopOpenSeaShipObjectMap.MaxObjects)
                    throw new InvalidOperationException("The naval ship has too many mission objects.");
                objects.Add(item);
                description.Append(path).Append('#').Append((component++).ToString(CultureInfo.InvariantCulture))
                    .Append(':').Append(item.GetType().FullName).Append('\n');
            }
            int childIndex = 0;
            foreach (var child in entity.GetChildren())
                CollectShipObjects(child, path + "/" + (childIndex++).ToString(CultureInfo.InvariantCulture) + ":" + child.Name,
                    depth + 1, ref nodes, objects, description);
        }

        private readonly MethodInfo _setReplicaController;
        private readonly object _replicaPlayerController, _replicaNoController;

        internal void SetReplicaPlayerControl(MissionObject ship, bool controlling)
        {
            if (IsPlayerControlled(ship) != controlling)
                _setReplicaController.Invoke(ship, new[] {
                    controlling ? _replicaPlayerController : _replicaNoController, (object)false });
        }

        private readonly Type _nativeInputType, _nativeLateral, _nativeLongitudinal, _nativeSail;
        private readonly PropertyInfo _shipOrder;
        private readonly FieldInfo _oarsmenLevel, _oarsmenLocked, _shipInputRecord;
        private readonly MethodInfo _setOarsmen;

        internal object PlayerController(MissionObject ship) => _playerController.GetValue(ship);
        internal object Order(MissionObject ship) => _shipOrder.GetValue(ship);
        internal int Oarsmen(MissionObject ship) => (int)_oarsmenLevel.GetValue(Order(ship));
        internal bool OarsLocked(MissionObject ship) => (bool)_oarsmenLocked.GetValue(Order(ship));
        internal int Sail(MissionObject ship) => Convert.ToInt32(_nativeInputType.GetProperty("Sail").GetValue(_shipInputRecord.GetValue(ship)));

        internal void StopHelmInput(MissionObject ship) => ApplyNativeInput(ship,
            _makeInput.Invoke(new[] { _rowerLateralNone, _rowerStop, _rowerNoDoubleTap, (object)0f,
                Enum.ToObject(_nativeSail, Sail(ship)) }));

        internal Network.Messages.CoopOpenSeaHelmInput CaptureInput(string openingId, MissionObject ship,
            object record, int revision, int oarsmen, bool board, int doubleTap)
        {
            if (record?.GetType() != _nativeInputType)
                throw new InvalidOperationException("Unexpected native ship input type.");
            return new Network.Messages.CoopOpenSeaHelmInput(openingId, ship.Id, revision,
                Convert.ToInt32(_nativeInputType.GetProperty("RowerLateral").GetValue(record)),
                Convert.ToInt32(_nativeInputType.GetProperty("RowerLongitudinal").GetValue(record)),
                doubleTap != 0 ? doubleTap : InputDoubleTap(record),
                (float)_nativeInputType.GetProperty("RudderLateral").GetValue(record),
                Convert.ToInt32(_nativeInputType.GetProperty("Sail").GetValue(record)), oarsmen, board);
        }

        internal int InputSail(object record) => Convert.ToInt32(_nativeInputType.GetProperty("Sail").GetValue(record));
        internal int InputDoubleTap(object record) => Convert.ToInt32(_nativeInputType.GetProperty("RowerLongitudinalDoubleTap").GetValue(record));

        // UI state only: never call SetOrderOarsmenLevel on a replica. Its body
        // releases stations and changes native AI detachments on the server.
        internal void MirrorReplicaOars(MissionObject ship, int level, bool locked)
        {
            if (level < 0 || level > 2) throw new ArgumentOutOfRangeException(nameof(level));
            object order = Order(ship);
            _oarsmenLevel.SetValue(order, level);
            _oarsmenLocked.SetValue(order, locked);
        }

        private void ApplyNativeInput(MissionObject ship, object input)
        {
            if (IsPlayerControlled(ship))
                _setPlayerInput.Invoke(_playerController.GetValue(ship), new[] { input });
            else
                _setShipInput.Invoke(ship, new[] { input });
        }

        private ConstructorInfo _navalTeamAi, _navalOffense, _navalDefense;
        private MethodInfo _sceneWind, _sceneWater, _visualWind;
        private PropertyInfo _nativeSails, _nativePhysics, _linearVelocity, _angularVelocity, _localCenterOfMass;
        private FieldInfo _sailYaw, _sailSetting, _sailTarget, _sailForce, _sailVisual;
        private FieldInfo _forceVector, _forcePosition, _forceMultiplier, _forceSource;
        private PropertyInfo _forceApplicable, _sailCenter, _visualEnabled, _yawEntity, _bannerEntity;

        private void InitializeNativePresentationContract(Assembly naval)
        {
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            _navalTeamAi = naval.GetType("NavalDLC.Missions.AI.TeamAI.TeamAINavalComponent", true)
                .GetConstructor(new[] { typeof(Mission), typeof(Team), typeof(float), typeof(float) });
            _navalOffense = naval.GetType("NavalDLC.Missions.AI.Tactics.TacticNavalBalancedOffense", true)
                .GetConstructor(new[] { typeof(Team) });
            _navalDefense = naval.GetType("NavalDLC.Missions.AI.Tactics.TacticNavalLineDefense", true)
                .GetConstructor(new[] { typeof(Team) });
            var environment = naval.GetType("NavalDLC.Missions.MissionLogics.DefaultNavalMissionLogic", true);
            _sceneWind = environment.GetMethod("UpdateSceneWindDirection", BindingFlags.Static | BindingFlags.NonPublic);
            _sceneWater = environment.GetMethod("UpdateSceneWaterStrength", BindingFlags.Static | BindingFlags.NonPublic);
            _nativeSails = ShipType.GetProperty("Sails");
            _nativePhysics = ShipType.GetProperty("Physics");
            _linearVelocity = PhysicsType.GetProperty("LinearVelocity");
            _angularVelocity = PhysicsType.GetProperty("AngularVelocity");
            _localCenterOfMass = PhysicsType.GetProperty("LocalCenterOfMass");
            var sail = naval.GetType("NavalDLC.Missions.ShipActuators.MissionSail", true);
            _sailYaw = sail.GetField("_localSailRotation", fields);
            _sailSetting = sail.GetField("<Setting>k__BackingField", fields);
            _sailTarget = sail.GetField("<TargetSailSetting>k__BackingField", fields);
            _sailForce = sail.GetField("_force", fields);
            _sailVisual = sail.GetField("_sailVisual", fields);
            _sailCenter = sail.GetProperty("CenterOfSailForceShipLocal");
            var force = _sailForce?.FieldType;
            _forceVector = force?.GetField("Force", fields);
            _forcePosition = force?.GetField("LocalPosition", fields);
            _forceMultiplier = force?.GetField("GamifiedForceMultiplier", fields);
            _forceSource = force?.GetField("Source", fields);
            _forceApplicable = force?.GetProperty("IsApplicable");
            var visual = naval.GetType("NavalDLC.Missions.Objects.SailVisual", true);
            _visualEnabled = visual.GetProperty("SailEnabled");
            _yawEntity = visual.GetProperty("SailYawRotationEntity");
            _bannerEntity = visual.GetProperty("SailTopBannerEntity");
            _visualWind = visual.GetMethod("UpdateForcedWindOfSailsAndTopBanner", new[] { typeof(float), typeof(Vec3),
                typeof(Vec3).MakeByRefType(), typeof(Vec3).MakeByRefType() });
            if (new MemberInfo[] { _navalTeamAi, _navalOffense, _navalDefense, _sceneWind, _sceneWater,
                _nativeSails, _nativePhysics, _linearVelocity, _angularVelocity, _localCenterOfMass,
                _sailYaw, _sailSetting, _sailTarget, _sailForce, _sailVisual, _sailCenter,
                _forceVector, _forcePosition, _forceMultiplier, _forceSource, _forceApplicable,
                _visualEnabled, _yawEntity, _bannerEntity, _visualWind }.Any(member => member == null) ||
                _sailYaw.FieldType != typeof(float) || _sailSetting.FieldType != typeof(float) ||
                _sailTarget.FieldType != typeof(float) || !force.IsValueType || !_forceSource.FieldType.IsEnum ||
                _forceVector.FieldType != typeof(Vec3) || _forcePosition.FieldType != typeof(Vec3) ||
                _forceMultiplier.FieldType != typeof(float) || _yawEntity.PropertyType != typeof(GameEntity) ||
                _bannerEntity.PropertyType != typeof(GameEntity) || _visualEnabled.PropertyType != typeof(bool) ||
                !_visualEnabled.CanWrite || _visualWind.ReturnType != typeof(void))
                throw new MissingMemberException("The audited native naval AI/presentation contract is unavailable.");
        }

        internal void InitializeSceneEnvironment(Mission mission)
        {
            if (mission == null || !ReferenceEquals(mission, Mission.Current))
                throw new InvalidOperationException("The naval scene is not the current owned mission.");
            _sceneWind.Invoke(null, null);
            if ((int)mission.TerrainType != 11) _sceneWater.Invoke(null, null);
        }

        internal void InitializeTeamAi(Mission mission, Team team)
        {
            if (mission == null || !ReferenceEquals(mission, Mission.Current) || team == null ||
                !ReferenceEquals(team.Mission, mission) ||
                (team.Side != TaleWorlds.Core.BattleSideEnum.Attacker && team.Side != TaleWorlds.Core.BattleSideEnum.Defender))
                throw new InvalidOperationException("The naval AI team is not owned by this mission.");
            if (team.TeamAI != null)
            {
                if (team.TeamAI.GetType() == _navalTeamAi.DeclaringType) return;
                throw new InvalidOperationException("A foreign team AI already owns this naval team.");
            }
            // Match NavalMissionCombatantsLogic.EarlyStart, before any crew spawn.
            team.AddTeamAI((TeamAIComponent)_navalTeamAi.Invoke(new object[] { mission, team, 5f, 1f }), false);
            team.AddTacticOption((TacticComponent)_navalOffense.Invoke(new object[] { team }));
            if (team.Side == TaleWorlds.Core.BattleSideEnum.Defender)
                team.AddTacticOption((TacticComponent)_navalDefense.Invoke(new object[] { team }));
            team.QuerySystem.Expire();
            team.ResetTactic();
        }

        private MissionObject[] NativeSails(MissionObject ship) => ((IEnumerable)_nativeSails.GetValue(ship)).Cast<MissionObject>().ToArray();
        private static float[] Components(Vec3 value) => new[] { value.x, value.y, value.z };
        private static Vec3 Vector(float[] values, int offset = 0, float w = 0f) =>
            new Vec3(values[offset], values[offset + 1], values[offset + 2], w);

        internal CoopOpenSeaShipVisualState CaptureVisualState(MissionObject ship, string opening, int revision, out MatrixFrame bodyFrame)
        {
            bodyFrame = ship.GameEntity.GetBodyWorldTransform();
            object physics = _nativePhysics.GetValue(ship);
            var linear = (Vec3)_linearVelocity.GetValue(physics);
            var angular = (Vec3)_angularVelocity.GetValue(physics);
            var center = (Vec3)_localCenterOfMass.GetValue(physics);
            var wind = ship.Scene.GetGlobalWindVelocity();
            var sails = NativeSails(ship);
            var state = new CoopOpenSeaShipVisualState { OpeningId = opening, RootId = ship.Id.Id, Revision = revision,
                SampleTime = Mission.Current.CurrentTime, Rowing = CaptureRowingState(ship), Seats = CaptureOarSeats(ship), Helm = CaptureHelm(ship),
                Boarding = CaptureBoardingState(ship),
                HullBurning = IsHullBurning(ship), FireHealth = HullFireHealth(ship), SailsIgnited = AreSailsIgnited(sails),
                Kinematics = new[] { linear.x, linear.y, linear.z, angular.x, angular.y, angular.z, center.x, center.y, center.z, wind.x, wind.y },
                Sails = new CoopOpenSeaSailVisualState[sails.Length] };
            for (int index = 0; index < sails.Length; index++)
            {
                object force = _sailForce.GetValue(sails[index]);
                if (!sails[index].Id.CreatedAtRuntime) throw new InvalidOperationException("A sail lacks its authoritative identity.");
                state.Sails[index] = new CoopOpenSeaSailVisualState { Id = sails[index].Id.Id,
                    Yaw = (float)_sailYaw.GetValue(sails[index]), Setting = (float)_sailSetting.GetValue(sails[index]),
                    Target = (float)_sailTarget.GetValue(sails[index]), Force = Components((Vec3)_forceVector.GetValue(force)),
                    LocalPosition = Components((Vec3)_forcePosition.GetValue(force)),
                    ForceMultiplier = (float)_forceMultiplier.GetValue(force), ForceSource = Convert.ToInt32(_forceSource.GetValue(force)) };
            }
            if (!state.IsValid()) throw new InvalidOperationException("Native naval presentation state is invalid.");
            return state;
        }

        internal MissionObject[] ValidateVisualMap(MissionObject root, CoopOpenSeaShipVisualState state)
        {
            if (state?.IsValid() != true || root.Id.Id != state.RootId || !root.Id.CreatedAtRuntime)
                throw new InvalidOperationException("The naval visual state belongs to another root.");
            var sails = NativeSails(root);
            if (sails.Length != state.Sails.Length) throw new InvalidOperationException("The native sail inventory differs.");
            for (int index = 0; index < sails.Length; index++)
                if (!sails[index].Id.CreatedAtRuntime || sails[index].Id.Id != state.Sails[index].Id ||
                    !Enum.IsDefined(_forceSource.FieldType, Enum.ToObject(_forceSource.FieldType, state.Sails[index].ForceSource)))
                    throw new InvalidOperationException("The native sail identity or force source differs.");
            return sails;
        }

#if !COOPSPECTATOR_DEDICATED
        internal void ApplyReplicaSailVisuals(CoopOpenSeaShipVisualState state, MissionObject[] sails, MatrixFrame frame, float dt)
        {
            var linear = Vector(state.Kinematics);
            var angular = Vector(state.Kinematics, 3);
            var localCenter = Vector(state.Kinematics, 6, -1f);
            Vec3 worldCenter = frame.TransformToParent(in localCenter);
            var worldWind = new Vec3(state.Kinematics[9], state.Kinematics[10], 0f);
            for (int index = 0; index < sails.Length; index++)
            {
                var pose = state.Sails[index];
                var sail = sails[index];
                object visual = _sailVisual.GetValue(sail);
                var yaw = (GameEntity)_yawEntity.GetValue(visual);
                var banner = (GameEntity)_bannerEntity.GetValue(visual);
                if (yaw?.WeakEntity.IsValid != true || banner?.WeakEntity.IsValid != true) continue;
                // Authoritative state mirror only; never call MissionSail.FixedUpdate,
                // ShipActuators.Update/OnParallelFixedTick or apply any force.
                _sailYaw.SetValue(sail, pose.Yaw); _sailSetting.SetValue(sail, pose.Setting); _sailTarget.SetValue(sail, pose.Target);
                object force = _sailForce.GetValue(sail);
                _forceVector.SetValue(force, Vector(pose.Force)); _forcePosition.SetValue(force, Vector(pose.LocalPosition, 0, -1f));
                _forceMultiplier.SetValue(force, pose.ForceMultiplier);
                _forceSource.SetValue(force, Enum.ToObject(_forceSource.FieldType, pose.ForceSource));
                _sailForce.SetValue(sail, force);
                MatrixFrame localFrame = yaw.GetLocalFrame();
                localFrame.rotation = Mat3.Identity; localFrame.rotation.RotateAboutUp(pose.Yaw);
                yaw.SetLocalFrame(ref localFrame, false);
                _visualEnabled.SetValue(visual, pose.Target > 0.5f);
                var localSailCenter = (Vec3)_sailCenter.GetValue(sail);
                Vec3 sailCenter = frame.TransformToParent(in localSailCenter);
                Vec3 sailWind = worldWind - (linear + Vec3.CrossProduct(angular, sailCenter - worldCenter));
                Vec3 bannerWind = worldWind - (linear + Vec3.CrossProduct(angular, banner.GetGlobalFrame().origin - worldCenter));
                Vec3 unscaledForce = pose.ForceMultiplier > 0f && (bool)_forceApplicable.GetValue(force) ?
                    Vector(pose.Force) / pose.ForceMultiplier : Vec3.Zero;
                _visualWind.Invoke(visual, new object[] { dt, bannerWind, sailWind, unscaledForce });
            }
        }
#endif

    }
}
