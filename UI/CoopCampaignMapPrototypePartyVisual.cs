using System;
using System.Collections.Generic;
using CoopSpectator.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View;
using TaleWorlds.ObjectSystem;

namespace CoopSpectator.UI
{
    internal sealed partial class CoopCampaignMapPrototypePartyVisual
    {
        private const float MapScale = 0.3f;
        private static readonly Vec3 CaravanMountOffset =
            new Vec3(0.3f, -0.25f, 0f);

        private AgentVisuals _humanVisual;
        private AgentVisuals _mountVisual;
        private AgentVisuals _caravanMountVisual;
        private MatrixFrame _lastAppliedWorldFrame;
        private bool _hasLastAppliedWorldFrame;

        internal bool IsUsable =>
            _tentRoot != null || _shipRoot != null || (HasValidEntity(_humanVisual) &&
            (_mountVisual == null || HasValidEntity(_mountVisual)) &&
            (_caravanMountVisual == null || HasValidEntity(_caravanMountVisual)));

        internal static bool TryCreate(
            Scene scene,
            CoopCampaignMapPrototypeEntityState state,
            MatrixFrame initialFrame,
            out CoopCampaignMapPrototypePartyVisual visual)
        {
            visual = null;
            if (scene == null ||
                state == null ||
                state.Kind == CoopCampaignMapPrototypeEntityKind.Settlement ||
                state.PartyVisualKind ==
                    CoopCampaignMapPrototypePartyVisualKind.None)
            {
                return false;
            }

            if (state.PartyVisualKind == CoopCampaignMapPrototypePartyVisualKind.SiegeTent)
                return TryCreateTent(scene, state, initialFrame, out visual);
            // A guest that cannot build the ship (no War Sails content) falls
            // through to the land figure of the party leader.
            if (CoopCampaignMapPartyPresentation.IsShipKind(state.PartyVisualKind) &&
                TryCreateShip(scene, state, initialFrame, out visual))
                return true;

            if (state.HumanVisual != null &&
                TryCreateExact(scene, state, initialFrame, out visual))
            {
                return true;
            }

            foreach (string candidateId in BuildCharacterCandidates(state))
            {
                BasicCharacterObject character = ResolveCharacter(candidateId);
                if (character == null)
                    continue;
                if (TryCreateFromCharacter(
                        scene,
                        character,
                        state,
                        initialFrame,
                        out visual))
                {
                    return true;
                }
            }

            return false;
        }

        internal void Update(
            MatrixFrame worldFrame,
            float dt,
            bool isMoving,
            float speed,
            CoopCampaignMapPartyPoseEnvelope pose = null)
        {
            float safeDt = dt > 0f && IsFinite(dt) ? dt : 0.0001f;
            float safeSpeed = IsFinite(speed)
                ? Math.Max(0f, Math.Min(20f, speed))
                : 0f;

            if (pose == null) ReleaseHostPose();
            float animationDt = _acceptsHostPose && pose?.IsValid() == true
                ? safeDt * pose.Pose.TimeScale : safeDt;
            _humanVisual?.Tick(_mountVisual, animationDt, isMoving, safeSpeed);
            _mountVisual?.Tick(null, animationDt, isMoving, safeSpeed);
            _caravanMountVisual?.Tick(null, animationDt, isMoving, safeSpeed);
            ApplyHostPose(pose, animationDt);
            ApplyFrame(worldFrame, force: false);
            ApplyShipFrame(worldFrame, safeDt);
        }

        internal void SetVisible(bool visible)
        {
            _tentRoot?.SetVisibilityExcludeParents(visible);
            _shipRoot?.SetVisibilityExcludeParents(visible);
            if (!visible) ReleaseHostPose();
            SetVisualVisible(_humanVisual, visible);
            SetVisualVisible(_mountVisual, visible);
            SetVisualVisible(_caravanMountVisual, visible);
        }

        internal void Reset()
        {
            ResetTent();
            ResetShip();
            AgentVisuals humanVisual = _humanVisual;
            AgentVisuals mountVisual = _mountVisual;
            AgentVisuals caravanMountVisual = _caravanMountVisual;
            _humanVisual = null;
            _mountVisual = null;
            _caravanMountVisual = null;
            _hasLastAppliedWorldFrame = false;
            _poseChannels = null;
            _poseSequence = -1;
            _poseSession = null;
            _poseRecreationRequired = false;

            ResetVisual(humanVisual);
            ResetVisual(mountVisual);
            ResetVisual(caravanMountVisual);
        }

        private static bool TryCreateExact(
            Scene scene,
            CoopCampaignMapPrototypeEntityState state,
            MatrixFrame initialFrame,
            out CoopCampaignMapPrototypePartyVisual visual)
        {
            visual = null;
            var candidate = new CoopCampaignMapPrototypePartyVisual();
            try
            {
                candidate._humanVisual = CreateExactHumanVisual(
                    scene,
                    state,
                    initialFrame);
                if (candidate._humanVisual == null)
                    return FailCandidate(candidate, out visual);

                if (state.MountVisual != null)
                {
                    candidate._mountVisual = CreateExactMountVisual(
                        scene,
                        state.MountVisual,
                        state.EntityId,
                        initialFrame,
                        "Mount");
                    if (candidate._mountVisual == null)
                        return FailCandidate(candidate, out visual);
                }

                if (state.CaravanMountVisual != null)
                {
                    MatrixFrame caravanFrame = initialFrame;
                    caravanFrame.origin +=
                        initialFrame.rotation.s * CaravanMountOffset.x +
                        initialFrame.rotation.f * CaravanMountOffset.y +
                        initialFrame.rotation.u * CaravanMountOffset.z;
                    candidate._caravanMountVisual = CreateExactMountVisual(
                        scene,
                        state.CaravanMountVisual,
                        state.EntityId,
                        caravanFrame,
                        "CaravanMount");
                    if (candidate._caravanMountVisual == null)
                        return FailCandidate(candidate, out visual);
                }

                if (state.PartyVisualKind ==
                        CoopCampaignMapPrototypePartyVisualKind.Mounted &&
                    candidate._mountVisual == null)
                {
                    return FailCandidate(candidate, out visual);
                }
                if (state.PartyVisualKind ==
                        CoopCampaignMapPrototypePartyVisualKind.Caravan &&
                    candidate._mountVisual == null &&
                    candidate._caravanMountVisual == null)
                {
                    return FailCandidate(candidate, out visual);
                }

                candidate._acceptsHostPose = true;
                return CompleteCandidate(
                    candidate,
                    initialFrame,
                    out visual);
            }
            catch (Exception ex) when (!(ex is CoopCampaignVisualCleanupException))
            {
                CoopCampaignMapVisualLifetimeTrace.Failure("candidate-exact-throw", ex);
                return FailCandidate(candidate, out visual);
            }
        }

        private static bool TryCreateFromCharacter(
            Scene scene,
            BasicCharacterObject character,
            CoopCampaignMapPrototypeEntityState state,
            MatrixFrame initialFrame,
            out CoopCampaignMapPrototypePartyVisual visual)
        {
            visual = null;
            bool needsMount =
                state.PartyVisualKind ==
                    CoopCampaignMapPrototypePartyVisualKind.Mounted ||
                state.PartyVisualKind ==
                    CoopCampaignMapPrototypePartyVisualKind.Caravan;
            if (needsMount && !character.HasMount())
                return false;

            var candidate = new CoopCampaignMapPrototypePartyVisual();
            try
            {
                candidate._humanVisual = CreateFallbackHumanVisual(
                    scene,
                    character,
                    state,
                    initialFrame);
                if (candidate._humanVisual == null)
                    return FailCandidate(candidate, out visual);

                if (needsMount)
                {
                    candidate._mountVisual = CreateFallbackMountVisual(
                        scene,
                        character,
                        initialFrame);
                    if (candidate._mountVisual == null)
                        return FailCandidate(candidate, out visual);
                }

                return CompleteCandidate(
                    candidate,
                    initialFrame,
                    out visual);
            }
            catch (Exception ex) when (!(ex is CoopCampaignVisualCleanupException))
            {
                CoopCampaignMapVisualLifetimeTrace.Failure("candidate-fallback-throw", ex);
                return FailCandidate(candidate, out visual);
            }
        }

        private static bool CompleteCandidate(
            CoopCampaignMapPrototypePartyVisual candidate,
            MatrixFrame initialFrame,
            out CoopCampaignMapPrototypePartyVisual visual)
        {
            candidate._mountVisual?.Tick(null, 0.0001f, false, 0f);
            ForceUpdateBoneFrames(candidate._mountVisual);

            candidate._humanVisual?.Tick(
                candidate._mountVisual,
                0.0001f,
                false,
                0f);
            ForceUpdateBoneFrames(candidate._humanVisual);

            candidate._caravanMountVisual?.Tick(null, 0.0001f, false, 0f);
            ForceUpdateBoneFrames(candidate._caravanMountVisual);
            candidate.ApplyFrame(initialFrame, force: true);
            candidate.ApplyShipFrame(initialFrame, 0f);
            candidate.SetVisible(true);
            if (!candidate.IsUsable)
                return FailCandidate(candidate, out visual);
            visual = candidate;
            return true;
        }

        private static bool FailCandidate(
            CoopCampaignMapPrototypePartyVisual candidate,
            out CoopCampaignMapPrototypePartyVisual visual)
        {
            candidate?.Reset();
            visual = null;
            return false;
        }

        private static AgentVisuals CreateExactHumanVisual(
            Scene scene,
            CoopCampaignMapPrototypeEntityState state,
            MatrixFrame initialFrame)
        {
            CoopCampaignMapPrototypeAgentVisualState exact = state.HumanVisual;
            if (exact == null ||
                !BodyProperties.FromString(
                    exact.BodyProperties,
                    out BodyProperties bodyProperties) ||
                !TryBuildEquipment(exact, out Equipment equipment))
            {
                return null;
            }

            Monster monster =
                TaleWorlds.Core.FaceGen.GetBaseMonsterFromRace(exact.Race);
            if (monster == null)
                return null;

            MBActionSet actionSet = MBGlobals.GetActionSetWithSuffix(
                monster,
                exact.IsFemale,
                exact.HasBanner ? "_map_with_banner" : "_map");
            AgentVisualsData data = new AgentVisualsData()
                .UseMorphAnims(true)
                .Equipment(equipment)
                .BodyProperties(bodyProperties)
                .SkeletonType((SkeletonType)exact.SkeletonType)
                .Scale(MapScale)
                .Frame(initialFrame)
                .ActionSet(actionSet)
                .Scene(scene)
                .Monster(monster)
                .PrepareImmediately(false)
                .RightWieldedItemIndex(exact.RightWieldedItemIndex)
                .LeftWieldedItemIndex(exact.LeftWieldedItemIndex)
                .HasClippingPlane(true)
                .UseScaledWeapons(true)
                .ClothColor1(state.PrimaryColor)
                .ClothColor2(state.SecondaryColor)
                .CharacterObjectStringId(state.VisualCharacterId ?? string.Empty)
                .AddColorRandomness(exact.AddColorRandomness)
                .Race(exact.Race);
            if (exact.HasBanner && !string.IsNullOrWhiteSpace(state.BannerCode))
                data.Banner(new Banner(state.BannerCode));

            return CoopCampaignAgentVisualFactory.Create(
                data,
                "CoopCampaignMapPartyExact " + (state.EntityId ?? string.Empty),
                false,
                false,
                false);
        }

        private static AgentVisuals CreateExactMountVisual(
            Scene scene,
            CoopCampaignMapPrototypeAgentVisualState exact,
            string entityId,
            MatrixFrame initialFrame,
            string label)
        {
            if (exact == null ||
                !TryBuildEquipment(exact, out Equipment equipment))
            {
                return null;
            }

            ItemObject horseItem = equipment[EquipmentIndex.Horse].Item;
            Monster monster = horseItem?.HorseComponent?.Monster;
            if (horseItem == null || monster == null)
                return null;

            AgentVisualsData data = new AgentVisualsData()
                .Equipment(equipment)
                .Scale(horseItem.ScaleFactor * MapScale)
                .Frame(initialFrame)
                .ActionSet(MBGlobals.GetActionSet(monster.ActionSetCode + "_map"))
                .Scene(scene)
                .Monster(monster)
                .PrepareImmediately(false)
                .UseScaledWeapons(true)
                .HasClippingPlane(true);
            if (!string.IsNullOrWhiteSpace(exact.MountCreationKey))
                data.MountCreationKey(exact.MountCreationKey);

            return CoopCampaignAgentVisualFactory.Create(
                data,
                "CoopCampaignMapPartyExact" + label + " " +
                (entityId ?? string.Empty),
                false,
                false,
                false);
        }

        private static AgentVisuals CreateFallbackHumanVisual(
            Scene scene,
            BasicCharacterObject character,
            CoopCampaignMapPrototypeEntityState state,
            MatrixFrame initialFrame)
        {
            Equipment equipment = character.Equipment?.Clone(false);
            if (equipment == null)
                return null;

            Monster monster =
                TaleWorlds.Core.FaceGen.GetBaseMonsterFromRace(character.Race);
            if (monster == null)
                return null;

            MBActionSet actionSet = MBGlobals.GetActionSetWithSuffix(
                monster,
                character.IsFemale,
                "_map");
            AgentVisualsData data = new AgentVisualsData()
                .UseMorphAnims(true)
                .Equipment(equipment)
                .BodyProperties(character.GetBodyProperties(character.Equipment, -1))
                .SkeletonType((SkeletonType)(character.IsFemale ? 1 : 0))
                .Scale(MapScale)
                .Frame(initialFrame)
                .ActionSet(actionSet)
                .Scene(scene)
                .Monster(monster)
                .PrepareImmediately(false)
                .HasClippingPlane(true)
                .UseScaledWeapons(true)
                .ClothColor1(state.PrimaryColor)
                .ClothColor2(state.SecondaryColor)
                .CharacterObjectStringId(character.StringId)
                .AddColorRandomness(!character.IsHero)
                .Race(character.Race);

            return CoopCampaignAgentVisualFactory.Create(
                data,
                "CoopCampaignMapPartyFallback " +
                (state.EntityId ?? string.Empty),
                false,
                false,
                false);
        }

        private static AgentVisuals CreateFallbackMountVisual(
            Scene scene,
            BasicCharacterObject character,
            MatrixFrame initialFrame)
        {
            Equipment equipment = character.Equipment?.Clone(false);
            ItemObject horseItem = equipment?[EquipmentIndex.Horse].Item;
            Monster monster = horseItem?.HorseComponent?.Monster;
            if (equipment == null || horseItem == null || monster == null)
                return null;

            AgentVisualsData data = new AgentVisualsData()
                .Equipment(equipment)
                .Scale(horseItem.ScaleFactor * MapScale)
                .Frame(initialFrame)
                .ActionSet(MBGlobals.GetActionSet(monster.ActionSetCode + "_map"))
                .Scene(scene)
                .Monster(monster)
                .PrepareImmediately(false)
                .UseScaledWeapons(true)
                .HasClippingPlane(true)
                .MountCreationKey(
                    MountCreationKey.GetRandomMountKeyString(
                        horseItem,
                        character.GetMountKeySeed()));

            return CoopCampaignAgentVisualFactory.Create(
                data,
                "CoopCampaignMapPartyFallbackMount " + character.StringId,
                false,
                false,
                false);
        }

        internal static bool TryBuildEquipment(
            CoopCampaignMapPrototypeAgentVisualState exact,
            out Equipment equipment)
        {
            equipment = null;
            if (!CoopCampaignMapPrototypeContract.IsValidAgentVisualState(
                    exact,
                    requireBodyProperties: false))
            {
                return false;
            }

            MBObjectManager objectManager =
                Game.Current?.ObjectManager ?? MBObjectManager.Instance;
            if (objectManager == null)
                return false;

            var resolved = new Equipment();
            for (int slot = 0;
                 slot < CoopCampaignMapPrototypeContract.EquipmentSlotCount;
                 slot++)
            {
                string itemId = exact.EquipmentItemIds[slot];
                if (string.IsNullOrWhiteSpace(itemId))
                    continue;

                if (!CoopCampaignVisualItemResolver.TryResolve(objectManager, itemId, slot, out ItemObject item))
                    return false;

                resolved[(EquipmentIndex)slot] =
                    new EquipmentElement(item, null, null, false);
            }

            equipment = resolved;
            return true;
        }

        private static IEnumerable<string> BuildCharacterCandidates(
            CoopCampaignMapPrototypeEntityState state)
        {
            var candidates = new List<string>();
            var observed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            AddCandidate(candidates, observed, state.VisualCharacterId);

            string cultureId = NormalizeCultureId(state.CultureId);
            bool needsMount =
                state.PartyVisualKind ==
                    CoopCampaignMapPrototypePartyVisualKind.Mounted ||
                state.PartyVisualKind ==
                    CoopCampaignMapPrototypePartyVisualKind.Caravan;
            if (needsMount)
            {
                AddCandidate(candidates, observed,
                    "mp_coop_light_cavalry_" + cultureId + "_hero");
                AddCandidate(candidates, observed,
                    "mp_coop_light_cavalry_" + cultureId + "_troop");
                AddCandidate(candidates, observed,
                    "mp_coop_light_cavalry_empire_hero");
                AddCandidate(candidates, observed,
                    "mp_coop_light_cavalry_empire_troop");
            }
            else
            {
                AddCandidate(candidates, observed,
                    "mp_light_infantry_" + cultureId + "_troop");
                AddCandidate(candidates, observed,
                    "mp_light_infantry_empire_troop");
                AddCandidate(candidates, observed,
                    "mp_coop_light_infantry_empire_hero");
                AddCandidate(candidates, observed,
                    "mp_coop_light_infantry_empire_troop");
            }

            return candidates;
        }

        private static BasicCharacterObject ResolveCharacter(string characterId)
        {
            if (string.IsNullOrWhiteSpace(characterId))
                return null;
            MBObjectManager objectManager = MBObjectManager.Instance;
            if (objectManager == null)
                return null;
            try
            {
                return objectManager.GetObject<BasicCharacterObject>(characterId);
            }
            catch
            {
                return null;
            }
        }

        private void ApplyFrame(MatrixFrame worldFrame, bool force)
        {
            if (!force &&
                _hasLastAppliedWorldFrame &&
                _lastAppliedWorldFrame.NearlyEquals(worldFrame))
            {
                return;
            }

            SetFrame(_mountVisual, worldFrame);
            _tentRoot?.SetFrame(ref worldFrame, true);
            // Match MobilePartyVisual.ApplyWindEffect on our owned tent only.
            _tentFlagCloth?.SetForcedWind(-worldFrame.rotation.f, false);
            SetFrame(_humanVisual, worldFrame);
            MatrixFrame caravanFrame = worldFrame;
            caravanFrame.origin +=
                worldFrame.rotation.s * CaravanMountOffset.x +
                worldFrame.rotation.f * CaravanMountOffset.y +
                worldFrame.rotation.u * CaravanMountOffset.z;
            SetFrame(_caravanMountVisual, caravanFrame);
            _lastAppliedWorldFrame = worldFrame;
            _hasLastAppliedWorldFrame = true;
        }

        private static void SetFrame(
            AgentVisuals visual,
            MatrixFrame worldFrame)
        {
            if (visual == null)
                return;

            worldFrame.rotation.ApplyScaleLocal(visual.GetScale());
            WeakGameEntity weakEntity = visual.GetWeakEntity();
            if (weakEntity != WeakGameEntity.Invalid)
            {
                weakEntity.SetFrame(ref worldFrame, true);
                return;
            }

            GameEntity entity = visual.GetEntity();
            if (entity != null)
                entity.SetFrame(ref worldFrame, true);
        }

        private static void SetVisualVisible(
            AgentVisuals visual,
            bool visible)
        {
            try
            {
                visual?.SetVisible(visible);
            }
            catch
            {
            }
        }

        private static bool HasValidEntity(AgentVisuals visual)
        {
            if (visual == null)
                return false;
            try
            {
                return visual.GetWeakEntity() != WeakGameEntity.Invalid;
            }
            catch
            {
                return false;
            }
        }

        private static void ForceUpdateBoneFrames(AgentVisuals visual)
        {
            if (visual == null)
                return;
            try
            {
                WeakGameEntity entity = visual.GetWeakEntity();
                if (entity != WeakGameEntity.Invalid)
                    entity.Skeleton.ForceUpdateBoneFrames();
            }
            catch
            {
            }
        }

        private static void ResetVisual(AgentVisuals visual)
        {
            try
            {
                CoopCampaignMapVisualLifetimeTrace.Reset(visual);
            }
            catch
            {
            }
        }

        private static void AddCandidate(
            ICollection<string> candidates,
            ISet<string> observed,
            string characterId)
        {
            if (string.IsNullOrWhiteSpace(characterId))
                return;

            string normalized = characterId.Trim();
            if (observed.Add(normalized))
                candidates.Add(normalized);
        }

        private static string NormalizeCultureId(string cultureId)
        {
            string normalized = string.IsNullOrWhiteSpace(cultureId)
                ? "empire"
                : cultureId.Trim().ToLowerInvariant();
            const string culturePrefix = "culture.";
            if (normalized.StartsWith(
                    culturePrefix,
                    StringComparison.OrdinalIgnoreCase))
            {
                normalized = normalized.Substring(culturePrefix.Length);
            }

            switch (normalized)
            {
                case "sturgia":
                case "battania":
                case "vlandia":
                case "empire":
                case "aserai":
                case "khuzait":
                    return normalized;
                default:
                    return "empire";
            }
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
