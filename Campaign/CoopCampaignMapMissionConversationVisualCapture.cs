using System;
using System.Collections.Generic;
using System.Reflection;
using CoopSpectator.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View.MissionViews;

namespace CoopSpectator.Campaign
{
    // Reads only an admitted live host presentation. Never updates host camera,
    // bones, equipment, visibility or scene; no mission/campaign constructors.
    internal static class CoopCampaignMapMissionConversationVisualCapture
    {
        private static readonly PropertyInfo Initializer = typeof(Mission).GetProperty(
            "InitializerRecord", BindingFlags.Instance | BindingFlags.NonPublic);
        private static Mission _mission;
        private static List<Agent> _actors;
        private static CoopCampaignMapConversationTableauState _descriptor;
        private static string _stage = string.Empty;
        private static bool _sea;
        private static string _seaRejectStep;

        private static bool Reject()
        {
            Reset();
            // Sea parley only: remember which admission step refused it. This
            // sampler writes no log; the publisher reports it, rate limited.
            if (_sea) _seaRejectStep = _stage;
            return false;
        }

        internal static string TakeSeaRejectStep()
        {
            string step = _seaRejectStep;
            _seaRejectStep = null;
            return step;
        }

        internal static void Reset() { _mission = null; _actors = null; _descriptor = null; }

        internal static bool TryCapture(MissionView view, out CoopCampaignMapConversationTableauState state,
            out CoopCampaignMapConversationPose pose)
        {
            state = null; pose = null;
            _sea = false; _stage = "view";
            try
            {
                Mission mission = Mission.Current;
                _sea = CoopCampaignMapConversationMissionScene.IsSeaScene(mission?.SceneName);
                if (view == null || !CoopCampaignMapMissionConversationContext.TryGetActiveView(mission,
                        TaleWorlds.CampaignSystem.Campaign.Current?.ConversationManager?.Handler, out var currentView) ||
                    !ReferenceEquals(view, currentView) || mission.Scene == null)
                    return Reject();
                _stage = "scene-levels";
                if (!string.IsNullOrEmpty(mission.SceneLevels)) return Reject();
                _stage = "record";
                if (Initializer == null || !(Initializer.GetValue(mission) is MissionInitializerRecord record))
                    return Reject();
                if (record.NeedsRandomTerrain || record.SceneHasMapPatch) return Reject();
                if (!CoopCampaignMapConversationMissionScene.TryResolveAtmosphereName(
                    record.AtmosphereOnCampaign.AtmosphereName,
                    record.AtmosphereOnCampaign.InterpolatedAtmosphereName, out string atmosphereName))
                    return Reject();
                _stage = "camera";
                Camera camera = view.MissionScreen.CombatCamera;
                if (camera == null || mission.Agents.Count > 32) return Reject();
                var atmosphere = record.AtmosphereOnCampaign;
                _stage = "sky";
                // Native mission setup selects a photo preset for the land branch.
                // The sea parley takes the low-altitude (naval) sky; its native
                // choice is not readable here, so the guest picks from the mod's
                // own table of naval profiles (CoopNavalAtmosphereProfiles).
                bool lowAltitudeSky = atmosphere.NauticalInfo.CanUseLowAltitudeAtmosphere != 0;
                if ((lowAltitudeSky && !_sea) ||
                    (atmosphere.NauticalInfo.IsInsideStorm != 0 && atmosphere.NauticalInfo.IsInsideStorm != 1))
                    return Reject();
                // Sea scene: frames travel local to the rocking deck.
                MatrixFrame deck = MatrixFrame.Identity;
                if (_sea)
                {
                    _stage = "deck";
                    GameEntity deckEntity = mission.Scene.GetFirstEntityWithName(
                        CoopCampaignMapConversationMissionScene.DeckEntityName);
                    if (deckEntity == null) return Reject();
                    deck = deckEntity.GetGlobalFrame();
                    deck.rotation.MakeUnit();
                }
                _stage = "scene";
                Vec2 wind = mission.Scene.GetGlobalWindStrengthVector();
                Vec3 sunDirection = mission.Scene.GetSunDirection();
                var captured = new CoopCampaignMapConversationTableauState
                {
                    AtmosphereName = atmosphereName,
                    IsRaining = mission.Scene.GetRainDensity() > 0f,
                    IsSnowing = mission.Scene.GetSnowDensity() > 0f,
                    CameraFrame = Frame(_sea ? deck.TransformToLocal(camera.Frame) : camera.Frame),
                    BaseCameraHorizontalFov = camera.GetFovHorizontal(),
                    MissionScene = new CoopCampaignMapConversationMissionScene
                    {
                        SceneName = mission.SceneName, CameraVerticalFov = camera.GetFovVertical(),
                        CameraNear = camera.Near, CameraFar = camera.Far, TimeOfDay = mission.Scene.TimeOfDay,
                        AtmosphereTimeOfDay = atmosphere.TimeInfo.TimeOfDay,
                        IsInsideStorm = atmosphere.NauticalInfo.IsInsideStorm == 1,
                        SunDirectionX = sunDirection.x, SunDirectionY = sunDirection.y, SunDirectionZ = sunDirection.z,
                        Winter = mission.Scene.GetWinterTimeFactor(), Dryness = atmosphere.TimeInfo.DrynessFactor,
                        Rain = mission.Scene.GetRainDensity(), Snow = mission.Scene.GetSnowDensity(),
                        Temperature = atmosphere.AreaInfo.Temperature, Humidity = atmosphere.AreaInfo.Humidity,
                        WindX = wind.x, WindY = wind.y,
                        LowAltitudeSky = lowAltitudeSky,
                        WaterStrength = _sea ? mission.Scene.GetWaterStrength() : 0f
                    }
                };
                _stage = "actors";
                var visible = new List<Agent>();
                foreach (Agent actor in mission.Agents)
                {
                    if (actor == null || !actor.IsActive()) continue;
                    var visuals = actor.AgentVisuals;
                    if (visuals == null || !visuals.IsValid() || !visuals.GetVisible()) continue;
                    // Do not silently omit visible mounts/extra actors and call
                    // that a complete scene. Their descriptors need separate work.
                    if (!actor.IsHuman || actor.MountAgent != null || actor.Character == null ||
                        actor.SpawnEquipment == null || actor.BodyPropertiesValue.Age < 18f ||
                        visible.Count >= CoopCampaignMapConversationTableauCodec.MaxActors)
                    { return Reject(); }
                    visible.Add(actor);
                }
                visible.Sort((left, right) => left.Index.CompareTo(right.Index));
                var motion = new CoopCampaignMapConversationPose { CameraFrame = (float[])captured.CameraFrame.Clone() };
                // Faces: stock gives the main agent and each conversation agent a
                // default idle face, then the line's own face to its speaker.
                var manager = TaleWorlds.CampaignSystem.Campaign.Current?.ConversationManager;
                var line = CoopCampaignMapConversationFaceCapture.CurrentLine(manager);
                var speakers = manager?.ConversationAgents;
                foreach (Agent actor in visible)
                {
                    var visuals = actor.AgentVisuals;
                    Skeleton skeleton = visuals.GetSkeleton();
                    if (skeleton == null || !actor.ActionSet.IsValid) return Reject();
                    MatrixFrame worldFrame = visuals.GetGlobalFrame();
                    worldFrame.rotation.MakeUnit(); // Detached value; native scale is separate.
                    if (_sea) worldFrame = deck.TransformToLocal(worldFrame);
                    var appearance = new CoopCampaignMapPrototypeAgentVisualState
                    {
                        BodyProperties = actor.BodyPropertiesValue.ToString(), IsFemale = actor.IsFemale,
                        Race = actor.Character.Race, SkeletonType = actor.IsFemale ? 1 : 0,
                        RightWieldedItemIndex = (int)actor.GetPrimaryWieldedItemIndex(),
                        LeftWieldedItemIndex = (int)actor.GetOffhandWieldedItemIndex(),
                        MountCreationKey = string.Empty,
                        HasBanner = actor.Origin?.Banner != null, AddColorRandomness = false
                    };
                    for (int slot = 0; slot < appearance.EquipmentItemIds.Length; slot++)
                    {
                        EquipmentElement item = actor.SpawnEquipment[(EquipmentIndex)slot];
                        appearance.EquipmentItemIds[slot] = (item.CosmeticItem ?? item.Item)?.StringId ?? string.Empty;
                    }
                    string action = skeleton.GetActionAtChannel(0).GetName();
                    Vec3 lookDirection = actor.LookDirection;
                    captured.Actors.Add(new CoopCampaignMapConversationActorState
                    {
                        Visual = appearance, Frame = Frame(worldFrame), Scale = actor.AgentScale,
                        ClothColor1 = actor.ClothingColor1, ClothColor2 = actor.ClothingColor2,
                        BannerCode = actor.Origin?.Banner?.Serialize() ?? string.Empty,
                        ActionSetName = actor.ActionSet.GetName(), InitialActionName = action
                    });
                    var actorPose = new CoopCampaignMapConversationActorPose
                    {
                        ActionName = action, Progress = skeleton.GetAnimationParameterAtChannel(0),
                        Speed = skeleton.GetAnimationSpeedAtChannel(0), Frame = Frame(worldFrame),
                        LookDirection = new[] { lookDirection.x, lookDirection.y, lookDirection.z }
                    };
                    bool converses = actor.IsMainAgent;
                    for (int i = 0; !converses && speakers != null && i < speakers.Count; i++)
                        converses = ReferenceEquals(speakers[i], actor);
                    CoopCampaignMapConversationFaceCapture.Fill(actorPose, actor, actor.Character, converses,
                        ReferenceEquals(manager?.SpeakerAgent, actor), line);
                    motion.Actors.Add(actorPose);
                }
                _stage = "mission-ended";
                if (!ReferenceEquals(Mission.Current, mission) || mission.MissionEnded) return Reject();
                _stage = "descriptor-bounds";
                if (!CoopCampaignMapConversationTableauCodec.IsValid(captured)) return Reject();
                _stage = "pose-bounds";

                // Resource identity is stable across camera/body movement and
                // action changes. Those samples use the separate pose stream.
                bool sameActors = ReferenceEquals(_mission, mission) && _actors?.Count == visible.Count;
                for (int i = 0; sameActors && i < visible.Count; i++)
                    sameActors = ReferenceEquals(_actors[i], visible[i]);
                if (sameActors && _descriptor != null)
                {
                    var resources = captured.Clone();
                    resources.CameraFrame = (float[])_descriptor.CameraFrame.Clone();
                    for (int i = 0; i < resources.Actors.Count; i++)
                    {
                        resources.Actors[i].Frame = (float[])_descriptor.Actors[i].Frame.Clone();
                        resources.Actors[i].InitialActionName = _descriptor.Actors[i].InitialActionName;
                    }
                    if (CoopCampaignMapConversationTableauCodec.Equivalent(resources, _descriptor)) captured = _descriptor.Clone();
                }
                motion.TableauHash = CoopCampaignMapConversationPoseCodec.Hash(captured);
                if (!CoopCampaignMapConversationPoseCodec.IsValid(motion)) return Reject();
                _mission = mission; _actors = visible; _descriptor = captured.Clone();
                state = captured; pose = motion;
                return true;
            }
            catch (Exception ex) { _stage += " (" + ex.GetType().Name + ")"; return Reject(); }
        }

        private static float[] Frame(MatrixFrame frame) => new[]
        {
            frame.rotation.s.x, frame.rotation.s.y, frame.rotation.s.z,
            frame.rotation.f.x, frame.rotation.f.y, frame.rotation.f.z,
            frame.rotation.u.x, frame.rotation.u.y, frame.rotation.u.z,
            frame.origin.x, frame.origin.y, frame.origin.z
        };
    }
}
