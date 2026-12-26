using System;
using System.Collections.Generic;
using System.Globalization;
using CoopSpectator.Infrastructure;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.DedicatedServer
{
    // Hides the sea floor of a sea mission's scene from the ground query of fighters. On in
    // every sea mission; the line sea_floor_rays=1 in the shared override file
    // (CoopDebugConfig.SeaFloorRays) leaves the scene as the game made it.
    //
    // Why. When a fighter's formation place lies on a ship's navigation mesh, the engine asks
    // what is under that point (rglScene::get_ground_height_at with the body flags
    // CommonCollisionExcludeFlagsForAgent) and stores the place relative to the object it
    // hits. It converts with the transpose of the object's frame, which is the inverse only
    // for an unstretched object. If the query misses every ship it reaches the sea floor, a
    // flat sheet stretched thousands of times (battle_terrain_coastal_04: editor_plane, scale
    // 6000), and the place comes back 6000 squared times farther from the sheet's origin: tens
    // of millions of kilometres away. The fighter's next tick asks the terrain height there
    // and PhysX reads outside the height field, which ends the server process (crash of
    // 2026-12-26, PhysXCommon_64.dll+0xe256).
    //
    // What. The body flag DoNotCollideWithRaycast is part of that query's exclude mask, so a
    // sheet that carries it is never hit, the place has no anchor and stays in world
    // coordinates. Physical collisions do not read the flag: sinking ships and bodies still
    // come to rest on the floor. Only level sheets deep under the water are touched
    // (CoopSeaFloorRule), and the flag stays only when the same query confirms that it no
    // longer sees the sheet.
    internal static class CoopSeaFloorGuard
    {
        private const BodyFlags FighterQuery = BodyFlags.CommonCollisionExcludeFlagsForAgent;
        private const float ProbeHeight = 10f;

        internal static void Start(Mission mission)
        {
            Scene scene = mission?.Scene;
            if (scene == null) return;
            if (CoopDebugConfig.SeaFloorRays)
            {
                ModLogger.Info("CoopSeaFloorGuard: off by the switch sea_floor_rays; fighters' ground queries see the sea floor.");
                return;
            }

            try
            {
                float waterLevel = scene.GetWaterLevel();
                var entities = new List<WeakGameEntity>();
                scene.GetEntitiesAsWeak(ref entities);
                var seen = new HashSet<UIntPtr>();
                int looked = 0, stretched = 0, hidden = 0;
                for (int i = 0; i < entities.Count; i++)
                    Look(scene, entities[i], waterLevel, seen, ref looked, ref stretched, ref hidden);
                ModLogger.Info("CoopSeaFloorGuard: scene checked. Objects=" + looked + " Stretched=" + stretched +
                               " Hidden=" + hidden + " WaterLevel=" + Text(waterLevel));
            }
            catch (Exception exception)
            {
                ModLogger.Error("CoopSeaFloorGuard: the scene was not checked; fighters' ground queries see the sea floor.", exception);
            }
        }

        private static void Look(Scene scene, WeakGameEntity entity, float waterLevel, HashSet<UIntPtr> seen,
            ref int looked, ref int stretched, ref int hidden)
        {
            if (!entity.IsValid || !seen.Add(entity.Pointer)) return;
            looked++;
            int children = entity.ChildCount;
            for (int i = 0; i < children; i++)
                Look(scene, entity.GetChild(i), waterLevel, seen, ref looked, ref stretched, ref hidden);

            Vec3 scale = entity.GetGlobalScale();
            // The scale is asked first: almost no object passes it, and the body is asked only of those.
            if (!CoopSeaFloorRule.Stretched(true, scale.x, scale.y) || !entity.HasPhysicsBody()) return;
            stretched++;

            BodyFlags flags = entity.BodyFlag;
            MatrixFrame frame = entity.GetGlobalFrame();
            float upLength = frame.rotation.u.Length;
            float upZ = upLength > 0f ? frame.rotation.u.z / upLength : 0f;
            var probe = new Vec3(frame.origin.x, frame.origin.y, frame.origin.z + ProbeHeight);
            float before = scene.GetGroundHeightAtPosition(probe, FighterQuery);
            string what = "Object=" + entity.Name + " Prefab=" + entity.GetPrefabName() +
                          " Origin=" + Text(frame.origin.x) + "," + Text(frame.origin.y) + "," + Text(frame.origin.z) +
                          " Scale=" + Text(scale.x) + "," + Text(scale.y) + "," + Text(scale.z) +
                          " UpZ=" + Text(upZ) + " Flags=0x" + ((uint)flags).ToString("X8", CultureInfo.InvariantCulture) +
                          " GroundBefore=" + Text(before);

            if ((flags & (BodyFlags.DoNotCollideWithRaycast | BodyFlags.Disabled)) != 0 ||
                !CoopSeaFloorRule.DeepSheet(upZ, frame.origin.z, before, waterLevel))
            {
                ModLogger.Info("CoopSeaFloorGuard: stretched object left as it is (not a level sheet deep under the water that fighters' ground queries see). " + what);
                return;
            }

            entity.SetBodyFlags(flags | BodyFlags.DoNotCollideWithRaycast);
            float after = scene.GetGroundHeightAtPosition(probe, FighterQuery);
            if (CoopSeaFloorRule.Hidden(frame.origin.z, after))
            {
                hidden++;
                ModLogger.Info("CoopSeaFloorGuard: sea floor hidden from fighters' ground queries. " + what +
                               " GroundAfter=" + Text(after));
                return;
            }

            entity.SetBodyFlags(flags);
            ModLogger.Error("CoopSeaFloorGuard: the flag did not hide the sea floor, so it was taken off again; " +
                            "a fighter's formation place can still be anchored to this object. " + what +
                            " GroundAfter=" + Text(after), null);
        }

        private static string Text(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
