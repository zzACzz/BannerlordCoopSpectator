using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.Infrastructure
{
    // Explicitly enabled, bounded, main-mission-thread diagnostics only. Never
    // use these native reads as a per-frame movement/authority repair.
    internal static class CoopOpenSeaMotionTrace
    {
        internal sealed class Ship
        {
            internal MissionObject Root;
            internal CoopOpenSeaShipVisualState State;
            internal double DisplayTime;
            internal int Bridges;
        }

        internal static bool Moving(CoopOpenSeaShipVisualState state) =>
            state?.Kinematics?.Length == 11 &&
            state.Kinematics[0] * state.Kinematics[0] + state.Kinematics[1] * state.Kinematics[1] > 0.04f;

        internal static string Capture(bool enabled, Mission mission, MissionBehavior owner, string opening,
            string role, string phase, Agent main, IEnumerable<Ship> candidates)
        {
            if (!enabled || mission == null || !ReferenceEquals(mission, Mission.Current) || mission.MissionEnded ||
                owner == null || !ReferenceEquals(owner.Mission, mission) || !mission.MissionBehaviors.Contains(owner))
                return null;

            var ships = (candidates ?? Enumerable.Empty<Ship>()).Take(16).Where(ship => ship?.Root != null && ship.State?.Kinematics?.Length == 11 &&
                ship.State.OpeningId == opening && ship.Root.Id.CreatedAtRuntime && ship.Root.Id.Id == ship.State.RootId &&
                ship.Root.GameEntity.IsValid && ship.Root.Scene != null && ship.Root.Scene == mission.Scene).ToArray();
            if (ships.Length == 0) return null;
            var text = new StringBuilder("CoopOpenSea motion trace: role=").Append(role).Append(" phase=").Append(phase)
                .Append(" opening=").Append(opening).Append(" missionTime=").Append(Number(mission.CurrentTime));
            foreach (var ship in ships)
            {
                var entity = ship.Root.GameEntity;
                text.Append(" ship[").Append(ship.Root.Id.Id).Append(" revision=").Append(ship.State.Revision)
                    .Append(" sourceTime=").Append(Number(ship.State.SampleTime)).Append(" displayTime=").Append(Number(ship.DisplayTime))
                    .Append(" bridges=").Append(ship.Bridges).Append(" entity=").Append(Frame(entity.GetGlobalFrame()));
                if (entity.HasPhysicsBody())
                    text.Append(" body=").Append(Frame(entity.GetBodyWorldTransform()))
                        .Append(" bodyVisual=").Append(Frame(entity.GetBodyVisualWorldTransform()));
                text.Append(" velocity=").Append(string.Join(",", ship.State.Kinematics.Take(6).Select(value => Number(value))))
                    .Append(" helm=").Append(ship.State.Helm?.Pilot ?? -1).Append(']');
            }

            var live = mission.Agents.Where(agent => agent != null && ReferenceEquals(agent.Mission, mission) && agent.IsActive())
                .OrderBy(agent => agent.Index).ToArray();
            bool crewDetail = Environment.GetEnvironmentVariable("COOPSPECTATOR_NAVAL_CREW_TRACE") == "1";
            var selected = SelectAgents(live, main, ships, crewDetail ? 128 : 8);
            if (crewDetail)
                text.Append(" crewSelected=").Append(selected.Length).Append(" crewLive=").Append(live.Length);
            foreach (var agent in selected)
            {
                text.Append(" agent[").Append(agent.Index).Append(" side=").Append(agent.Team?.Side)
                    .Append(" position=").Append(Vector(agent.Position)).Append(" mode=").Append(agent.MovementMode)
                    .Append(" used=").Append(agent.CurrentlyUsedGameObject?.Id.ToString() ?? "none")
                    .Append(" stepped=").Append(SteppedPath(agent.GetSteppedEntity()));
                // A server has no renderer. On the client compare the rendered
                // origin with the same agent's native position, not just the hull.
                if (GameNetwork.IsClient)
                {
                    var visuals = agent.AgentVisuals;
                    if (visuals != null && visuals.IsValid())
                        text.Append(" visual=").Append(Frame(visuals.GetGlobalFrame()));
                }
                if (crewDetail) AppendCrewSupport(text, agent, mission, ships);
                text.Append(']');
            }
            return text.ToString();
        }

        private static Agent[] SelectAgents(Agent[] live, Agent main, Ship[] ships, int limit)
        {
            var selected = new List<Agent>();
            if (main != null && live.Contains(main)) selected.Add(main);
            foreach (var side in new[] { BattleSideEnum.Attacker, BattleSideEnum.Defender })
                foreach (var agent in live.Where(agent => agent.Team?.Side == side).Take(2))
                    if (!selected.Contains(agent)) selected.Add(agent);
            foreach (var ship in ships)
            {
                var pilot = live.FirstOrDefault(agent => agent.Index == ship.State.Helm?.Pilot);
                if (pilot != null && !selected.Contains(pilot) && selected.Count < 8) selected.Add(pilot);
            }
            if (limit > 8)
            {
                var sides = new[] { BattleSideEnum.Attacker, BattleSideEnum.Defender }
                    .Select(side => live.Where(agent => agent.Team?.Side == side).ToArray()).ToArray();
                for (int index = 0; index < Math.Max(sides[0].Length, sides[1].Length) && selected.Count < limit; index++)
                    foreach (var side in sides)
                        if (index < side.Length && selected.Count < limit && !selected.Contains(side[index]))
                            selected.Add(side[index]);
            }
            return selected.Take(limit).ToArray();
        }

        private static void AppendCrewSupport(StringBuilder text, Agent agent, Mission mission, Ship[] ships)
        {
            // Native-sensitive reads, only with both explicit trace switches and
            // the bounded capture budget. Do not evaluate GetUserFrameForAgent:
            // its WorldPosition cache can trigger terrain/navmesh queries.
            var target = agent.GetTargetPosition();
            text.Append(" target=").Append(Number(target.x)).Append(',').Append(Number(target.y))
                .Append(" moveLock=").Append(agent.MovementLockedState)
                .Append(" action=").Append(agent.GetCurrentActionType(0))
                .Append(" actionProgress=").Append(Number(agent.GetCurrentActionProgress(0)));
            var stepped = agent.GetSteppedEntity();
            if (stepped.IsValid)
                text.Append(" supportFrame=").Append(Frame(stepped.GetGlobalFrame()));

            var point = agent.CurrentlyUsedGameObject;
            if (point != null && ReferenceEquals(point.UserAgent, agent) && point.GameEntity.IsValid &&
                point.Scene != null && point.Scene == mission.Scene)
            {
                text.Append(" pointType=").Append(point.GetType().FullName)
                    .Append(" lockFrame=").Append(point.LockUserFrames)
                    .Append(" lockPosition=").Append(point.LockUserPositions)
                    .Append(" pointFrame=").Append(Frame(point.GameEntity.GetGlobalFrame()));
            }
            foreach (var ship in ships)
                foreach (var seat in ship.State.Seats ?? Array.Empty<CoopOpenSeaOarSeatState>())
                {
                    if (seat != null && seat.Pilot == agent.Index)
                        text.Append(" seat=").Append(ship.Root.Id.Id).Append(':').Append(seat.Id)
                            .Append(':').Append(seat.Sitting);
                }
        }

        private static string SteppedPath(WeakGameEntity entity)
        {
            var ids = new List<string>();
            for (int depth = 0; depth < 8 && entity.IsValid; depth++, entity = entity.Parent)
            {
                var script = entity.GetFirstScriptOfType<MissionObject>();
                if (script != null) ids.Add(depth + ":" + script.Id);
            }
            return ids.Count == 0 ? "none" : string.Join("/", ids);
        }

        private static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);
        private static string Vector(Vec3 value) => Number(value.x) + "," + Number(value.y) + "," + Number(value.z);
        private static string Frame(MatrixFrame frame) => Vector(frame.origin) + ";" + Vector(frame.rotation.s) + ";" +
            Vector(frame.rotation.f) + ";" + Vector(frame.rotation.u);
        internal static void Write(string capture)
        {
            if (capture == null) return;
            var bytes = Encoding.UTF8.GetBytes(capture);
            if (bytes.Length <= 8192)
            {
                ModLogger.Info(capture);
                return;
            }

            // A full crew snapshot can exceed the engine logger's practical
            // message capacity. Split the already captured immutable text;
            // never repeat native reads or consume another observation budget.
            int headerEnd = capture.IndexOf(" ship[", StringComparison.Ordinal);
            string header = capture.Substring(0, headerEnd)
                .Replace("CoopOpenSea motion trace:", "CoopOpenSea motion part:");
            const int partBytes = 4096;
            int parts = (bytes.Length + partBytes - 1) / partBytes;
            for (int part = 0; part < parts; part++)
            {
                int offset = part * partBytes;
                ModLogger.Info(header + " part=" + (part + 1) + "/" + parts + " data=" +
                    Convert.ToBase64String(bytes, offset, Math.Min(partBytes, bytes.Length - offset)));
            }
        }

    }
}
