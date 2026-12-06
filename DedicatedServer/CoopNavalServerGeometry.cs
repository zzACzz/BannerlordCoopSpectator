using System;
using CoopSpectator.DedicatedHelper;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.DedicatedServer
{
    // Called only by exact dimension expressions in our verified private naval
    // assembly. Dedicated packages omit the original render/cloth components.
    public static class CoopNavalServerGeometry
    {
        public static Vec3 GetBoundingBoxMin(GameEntity entity) => Read(entity).min;
        public static Vec3 GetBoundingBoxMax(GameEntity entity) => Read(entity).max;

        public static BoundingBox GetSailBoundingBox(GameEntity entity)
        {
            var arena = RequireArena(entity);
            if (entity.Name != "sail_mesh" || !entity.HasTag("sail_mesh_entity") || entity.Skeleton == null)
                throw new InvalidOperationException("Sail dimensions require the admitted authored skeleton entity.");
            string name = entity.Skeleton.GetName();
            var bounds = name == "square_sail_a_skeleton" ? arena.AuthoredGeometry.Square :
                name == "lateen_sail_a_skeleton" ? arena.AuthoredGeometry.Lateen : null;
            if (bounds == null) throw new InvalidOperationException("Unknown authored sail skeleton: " + name);
            return Convert(bounds);
        }

        private static CoopOpenSeaDuelArena RequireArena(GameEntity entity)
        {
            Mission mission = Mission.Current;
            var arena = mission?.GetMissionBehavior<CoopOpenSeaDuelArena>();
            if (!GameNetwork.IsServer || entity == null || arena == null || arena.Failure != null ||
                !ReferenceEquals(arena.Mission, mission) || entity.Scene != mission.Scene || arena.AuthoredGeometry == null)
                throw new InvalidOperationException("Authored geometry requires the exact owned live naval mission.");
            return arena;
        }

        private static BoundingBox Read(GameEntity entity)
        {
            var arena = RequireArena(entity);
            if (entity.Name != "ship_connection_plank_no_physics_a" || entity.ChildCount != 0)
                throw new InvalidOperationException("Bridge bounds require the admitted identity plank prefab.");
            BoundingBox bounds = Convert(arena.AuthoredGeometry.Boarding);
            if (!Finite(bounds.min) || !Finite(bounds.max) || bounds.max.x <= bounds.min.x ||
                bounds.max.y <= bounds.min.y || bounds.max.z < bounds.min.z ||
                bounds.max.x - bounds.min.x > 100f || bounds.max.y - bounds.min.y > 100f ||
                bounds.max.z - bounds.min.z > 100f)
                throw new InvalidOperationException("Authored boarding geometry is not finite and positive.");
            return bounds;
        }

        private static BoundingBox Convert(CoopNavalAuthoredGeometry.Bounds bounds) => new BoundingBox {
            min = new Vec3(bounds[0], bounds[1], bounds[2], bounds[3]),
            max = new Vec3(bounds[4], bounds[5], bounds[6], bounds[7]),
            center = new Vec3(bounds[8], bounds[9], bounds[10], bounds[11]), radius = bounds[12]
        };

        private static bool Finite(Vec3 value) =>
            !float.IsNaN(value.x) && !float.IsInfinity(value.x) &&
            !float.IsNaN(value.y) && !float.IsInfinity(value.y) &&
            !float.IsNaN(value.z) && !float.IsInfinity(value.z);
    }
}
