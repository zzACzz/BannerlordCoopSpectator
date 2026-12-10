using System;
using System.Collections.Generic;
using System.Linq;
using CoopSpectator.Infrastructure;
using CoopSpectator.MissionBehaviors;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View;
using TaleWorlds.MountAndBlade.View.MissionViews;

namespace CoopSpectator.UI
{
    // The campaign arena stands (SandBox MissionAudienceHandler) rebuilt without agents: each client
    // seats the same crowd of mannequins, so the server replicates nothing and no bot counter changes.
    // Decoration only: any failure leaves the stands empty and never touches the tournament.
    internal sealed class CoopTournamentAudienceView : MissionView
    {
        private const int MaximumSpectators = 400;
        private const int SpectatorsPerFrame = 6;

        private readonly Queue<Seat> _pending = new Queue<Seat>();
        private readonly Dictionary<int, Equipment> _clothes = new Dictionary<int, Equipment>();
        // Keeps the managed handles alive: a collected handle would release its native mannequin.
        private readonly List<AgentVisuals> _spectators = new List<AgentVisuals>();
        private CoopTournamentAudienceState _audience;
        private Vec3 _soundPosition;
        private SoundEvent _ambient;
        private float _lastCheer;
        private bool _planned;
        private bool _failed;
        private bool _fightRunning;

        private struct Seat
        {
            public MatrixFrame Frame;
            public int Look;
        }

        public override void OnMissionScreenTick(float dt)
        {
            base.OnMissionScreenTick(dt);
            if (_failed || !GameNetwork.IsClient)
                return;
            try
            {
                CoopTournamentMenuNetwork network = Mission.GetMissionBehavior<CoopTournamentMenuNetwork>();
                if (!_planned)
                {
                    CoopTournamentAudienceState audience = network?.ClientAudience;
                    if (audience == null)
                        return;
                    _planned = true;
                    Plan(audience);
                    return;
                }

                for (int count = 0; count < SpectatorsPerFrame && _pending.Count > 0; count++)
                    SeatSpectator(_pending.Dequeue());

                bool running = network?.ClientMenu?.Running == true;
                if (_fightRunning && !running)
                    Cheer("event:/mission/ambient/detail/arena/cheer_big");
                _fightRunning = running;
            }
            catch (Exception ex)
            {
                _failed = true;
                _pending.Clear();
                ModLogger.Error("Tournament audience stopped.", ex);
            }
        }

        // Native MissionAudienceHandler.GetAudienceEntities + SpawnAudienceAgents, with a seeded
        // generator in place of MBRandom so that every client seats the same crowd.
        private void Plan(CoopTournamentAudienceState audience)
        {
            Scene scene = Mission.Scene;
            List<GameEntity> midPoints = scene.FindEntitiesWithTag("audience_mid_point").ToList();
            List<GameEntity> places = scene.FindEntitiesWithTag("audience").ToList();
            if (midPoints.Count == 0 || places.Count == 0)
                return;

            var random = new Random(audience.Seed);
            // Native tournament density: 0.4f + MBRandom.RandomFloat * 0.6f.
            float maxChance = 0.4f + (float)random.NextDouble() * 0.6f;
            float minChance = Math.Max(maxChance - 0.5f, 0f);
            float[] distances = places.Select(place =>
                midPoints.Min(mid => mid.GlobalPosition.DistanceSquared(place.GlobalPosition))).ToArray();
            float[] heights = places.Select(place => place.GetFrame().origin.z).ToArray();
            float minDistance = distances.Min(), distanceRange = Math.Max(distances.Max() - minDistance, 0.001f);
            float minHeight = heights.Min(), heightRange = Math.Max(heights.Max() - minHeight, 0.001f);
            float weightSum = audience.Looks.Sum(look => look.Weight);

            var seats = new List<Seat>();
            for (int index = places.Count - 1; index >= 0; index--)
            {
                places[index].SetVisibilityExcludeParents(false);
                float byDistance = minChance + (1f - (distances[index] - minDistance) / distanceRange) * (maxChance - minChance);
                float height = (heights[index] - minHeight) / heightRange;
                float byHeight = minChance + (1f - height * height) * (maxChance - minChance);
                bool taken = random.NextDouble() < byDistance * 0.4f + byHeight * 0.6f;
                double pick = random.NextDouble() * weightSum;
                if (!taken)
                    continue;

                int look = 0;
                for (; look < audience.Looks.Length - 1 && pick >= audience.Looks[look].Weight; look++)
                    pick -= audience.Looks[look].Weight;
                MatrixFrame placeFrame = places[index].GetGlobalFrame();
                // The campaign spawns its spectators facing against the placeholder's forward axis.
                var forward = new Vec3(-placeFrame.rotation.f.x, -placeFrame.rotation.f.y);
                if (forward.Normalize() < 0.001f)
                    forward = Vec3.Forward;
                seats.Add(new Seat { Frame = new MatrixFrame(Mat3.CreateMat3WithForward(in forward), placeFrame.origin), Look = look });
            }

            // An oversized scene keeps an evenly thinned crowd instead of one full side.
            int step = (seats.Count + MaximumSpectators - 1) / MaximumSpectators;
            for (int index = 0; index < seats.Count; index += Math.Max(step, 1))
                _pending.Enqueue(seats[index]);

            _audience = audience;
            GameEntity sound = scene.FindEntityWithTag("arena_sound");
            _soundPosition = sound != null ? sound.GlobalPosition : midPoints[0].GlobalPosition;
            _lastCheer = Mission.CurrentTime;
            _ambient = SoundManager.CreateEvent("event:/mission/ambient/detail/arena/arena", scene);
            _ambient?.Play();
            ModLogger.Info("Tournament audience planned. Places=" + places.Count + " Spectators=" + _pending.Count +
                " Looks=" + audience.Looks.Length);
        }

        // Same recipe as the native multiplayer pre-spawn visuals
        // (MultiplayerMissionAgentVisualSpawnComponent.SpawnAgentVisualsForPeer): the scene animates the skeleton.
        private void SeatSpectator(Seat seat)
        {
            CoopTournamentAudienceLookState look = _audience.Looks[seat.Look];
            if (!BodyProperties.FromString(look.Body, out BodyProperties body))
                return;
            if (!_clothes.TryGetValue(seat.Look, out Equipment clothes))
                _clothes[seat.Look] = clothes = Equipment.CreateFromEquipmentCode(look.Armor) ?? new Equipment();

            Monster monster = TaleWorlds.Core.FaceGen.GetBaseMonsterFromRace(0);
            MatrixFrame frame = seat.Frame;
            ActionIndexCache action = ActionIndexCache.act_arena_spectator;
            AgentVisuals visuals = AgentVisuals.Create(new AgentVisualsData()
                .Equipment(clothes)
                .BodyProperties(body)
                .Race(0)
                .Frame(frame)
                // The native audience uses the base human set as well; it owns act_arena_spectator.
                .ActionSet(MBActionSet.GetActionSet(monster.ActionSetCode))
                .Scene(Mission.Scene)
                .Monster(monster)
                .PrepareImmediately(false)
                .UseMorphAnims(true)
                .SkeletonType(look.Female ? SkeletonType.Female : SkeletonType.Male)
                .ClothColor1(_audience.Color1)
                .ClothColor2(_audience.Color2)
                .AddColorRandomness(true)
                .ActionCode(in action), "CoopTournamentAudience", true, true, false);
            Skeleton skeleton = visuals.GetVisuals()?.GetSkeleton();
            if (skeleton != null)
                skeleton.TickAnimationsAndForceUpdate(0.1f, frame, true);
            visuals.GetVisuals()?.SetFrame(ref frame);
            _spectators.Add(visuals);
            if (_spectators.Count == 1)
                ModLogger.Info("Tournament audience: first spectator seated.");
        }

        public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState, KillingBlow killingBlow)
        {
            if (_audience == null || _failed || affectorAgent?.IsHuman != true || affectedAgent?.IsHuman != true)
                return;
            try
            {
                // Native pacing: a medium cheer for kills in quick succession, a small one after a pause.
                float elapsed = Mission.CurrentTime - _lastCheer;
                if (elapsed > 10f)
                    Cheer("event:/mission/ambient/detail/arena/cheer_small");
                else if (elapsed > 4f)
                    Cheer("event:/mission/ambient/detail/arena/cheer_medium");
            }
            catch (Exception ex)
            {
                _failed = true;
                ModLogger.Error("Tournament audience cheer failed.", ex);
            }
        }

        private void Cheer(string sound)
        {
            if (_audience == null)
                return;
            SoundManager.StartOneShotEvent(sound, in _soundPosition);
            _lastCheer = Mission.CurrentTime;
        }

        public override void OnMissionScreenFinalize()
        {
            // The mannequins belong to the scene and go with it, as the native pre-spawn visuals do.
            _pending.Clear();
            _spectators.Clear();
            _ambient?.Release();
            _ambient = null;
            base.OnMissionScreenFinalize();
        }
    }
}
