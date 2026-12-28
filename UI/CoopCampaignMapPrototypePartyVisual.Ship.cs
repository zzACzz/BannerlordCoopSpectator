using System;
using System.Collections.Generic;
using System.Linq;
using CoopSpectator.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Objects;
using TaleWorlds.MountAndBlade.View;
using TaleWorlds.MountAndBlade.View.Tableaus.Thumbnails;

namespace CoopSpectator.UI
{
    // The ship (or raft) of a party at sea on the guest's map. Built the way the
    // campaign map builds it (VisualShipFactory.CreateShipEntityForCache and
    // CreateVisualShipForCampaign). The game's own method is not called: it keeps
    // a static cache of entities bound to one scene, and it starts the scripts
    // without the mission object check a guest's network mission needs.
    internal sealed partial class CoopCampaignMapPrototypePartyVisual
    {
        // NavalMobilePartyVisual.DefaultWaterLevelZ.
        private const float SeaLevel = 2.58f;
        // NavalMobilePartyVisual.TickIdleShipAnimation: roll within PI / 40.
        private const float ShipRollLimit = (float)(Math.PI / 40.0);
        private const float ShipRollSpeed = 0.9f;

        private static readonly HashSet<string> ReportedShipPrefabs = new HashSet<string>();
        private static DateTime _nextShipFailureLogUtc = DateTime.MinValue;

        private GameEntity _shipRoot;
        private float _shipRollPhase;

        private static bool TryCreateShip(Scene scene, CoopCampaignMapPrototypeEntityState state,
            MatrixFrame initialFrame, out CoopCampaignMapPrototypePartyVisual visual)
        {
            visual = null;
            if (!CoopCampaignMapPartyPresentation.IsValidForEntity(state.PartyPresentation, state.Kind,
                    state.PartyVisualKind, state.HumanVisual != null || state.MountVisual != null ||
                    state.CaravanMountVisual != null) ||
                !CoopCampaignMapShipCodec.TryDecodeText(state.PartyPresentation, out CoopCampaignMapShip ship))
                return false;
            var candidate = new CoopCampaignMapPrototypePartyVisual();
            try
            {
                candidate._shipRoot = GameEntity.CreateEmpty(scene, true, true, true);
                candidate._shipRoot.SetVisibilityExcludeParents(false);
                string scripts = "none";
                GameEntity body = ship.IsRaft
                    ? GameEntity.Instantiate(scene, CoopCampaignMapShip.RaftPrefab, false, false)
                    : BuildShipBody(scene, ship, out scripts);
                if (body == null)
                {
                    LogShipFailure(ship.Prefab, "the prefab is not available in this game profile");
                    return FailCandidate(candidate, out visual);
                }
                // Attach immediately so any failure is cleaned up with the owned root.
                candidate._shipRoot.AddChild(body, false);
                MatrixFrame local = MatrixFrame.Identity;
                local.rotation.ApplyScaleLocal(ship.Scale);
                body.SetFrame(ref local, true);
                if (!ship.IsRaft && ship.BannerCode.Length != 0) candidate.ApplyShipBanner(body, ship.BannerCode);
                body.SetVisibilityExcludeParents(true);
                // Seed the roll from the ship so a fleet does not roll in step.
                candidate._shipRollPhase = (ship.Seed & 0xFFFF) / 65535f * MBMath.TwoPI;
                if (ReportedShipPrefabs.Add(ship.Prefab))
                    ModLogger.Info("CoopCampaignMapPrototypePartyVisual: ship figure built. Prefab=" + ship.Prefab +
                        " Scale=" + ship.Scale.ToString("0.###") + " Pieces=" + ship.Pieces.Count + " Scripts=" + scripts);
                return CompleteCandidate(candidate, initialFrame, out visual);
            }
            catch (Exception ex)
            {
                LogShipFailure(ship.Prefab, ex.GetType().Name + ": " + ex.Message);
                return FailCandidate(candidate, out visual);
            }
        }

        private static GameEntity BuildShipBody(Scene scene, CoopCampaignMapShip ship, out string scripts)
        {
            scripts = "none";
            GameEntity entity = GameEntity.Instantiate(scene, ship.Prefab, false, false, "ship_visual_only");
            if (entity == null) return null;
            try
            {
                // Battle-only parts: machines, spawn points, barriers, damage states.
                var remove = new List<GameEntity>();
                foreach (GameEntity child in entity.GetChildren())
                {
                    string name = child.Name ?? string.Empty;
                    if (name == "attachment_machine_holder" || name == "spawn_point_holder" ||
                        name == "barrier_holder" || name == "control_point_holder" || name == "knobs_holder" ||
                        name == "floater_volume_holder" || name == "torch_holder" ||
                        child.HasTag("wetness_decals") || name == "deck_upgrade_holder")
                        remove.Add(child);
                    else if (name == "oars_holder")
                    {
                        var oarParts = new List<GameEntity>();
                        child.GetChildrenRecursive(ref oarParts);
                        foreach (GameEntity part in oarParts)
                            if (part.HasTag("Pilot")) remove.Add(part);
                    }
                }
                Detach(remove);
                var all = new List<GameEntity>();
                entity.GetChildrenRecursive(ref all);
                foreach (GameEntity child in all)
                {
                    string name = child.Name ?? string.Empty;
                    if (name == "state1" || name == "state2" || name == "state3" || name == "destroyed" ||
                        name.Contains("knot_point") || child.HasTag("sail_mesh_free_entity"))
                        remove.Add(child);
                }
                Detach(remove);
                all.Clear();
                entity.GetChildrenRecursive(ref all);
                foreach (GameEntity child in all) child.RemoveAllParticleSystems();

                entity.CreateAndAddScriptComponent(typeof(ShipVisual).Name, false);
                foreach (ScriptComponentBehavior script in entity.GetScriptComponents().ToList())
                    if (script.ScriptComponent.GetName() == "NavalPhysics")
                        entity.RemoveScriptComponent(script.ScriptComponent.Pointer, 32);

                var pieces = new List<ShipVisualSlotInfo>(ship.Pieces.Count);
                foreach (string[] piece in ship.Pieces) pieces.Add(new ShipVisualSlotInfo(piece[0], piece[1]));
                VisualShipFactory.RefreshUpgrades(entity.WeakEntity, pieces);
                ShipVisual shipVisual = entity.GetFirstScriptOfType<ShipVisual>();
                if (shipVisual != null)
                {
                    shipVisual.Initialize(ship.Seed, ship.SailPattern, null, (ship.SailColor1, ship.SailColor2));
                }
                foreach (Mesh mesh in entity.GetAllMeshesWithTag("faction_color"))
                {
                    mesh.Color = ship.SailColor1;
                    mesh.Color2 = ship.SailColor2;
                }

                // The guest map runs inside a network mission. A mission object
                // started here would register itself with that mission, so the
                // scripts (sail colours and pattern) start only when none is left.
                all.Clear();
                entity.GetChildrenRecursive(ref all);
                all.Add(entity);
                string blocker = null;
                foreach (GameEntity child in all)
                {
                    foreach (ScriptComponentBehavior script in child.GetScriptComponents())
                        if (script is MissionObject) { blocker = script.GetType().Name; break; }
                    if (blocker != null) break;
                }
                if (blocker == null && shipVisual != null)
                {
                    entity.CallScriptCallbacks(true);
                    TurnLateenSails(shipVisual);
                    scripts = "started";
                }
                else scripts = "static, blocked by " + (blocker ?? "missing ShipVisual");
                return entity;
            }
            catch
            {
                try { entity.Remove(103); } catch { }
                throw;
            }
        }

        private static void Detach(List<GameEntity> parts)
        {
            foreach (GameEntity part in parts)
                part.Parent?.RemoveChild(part, false, false, false, 32);
            parts.Clear();
        }

        // NavalMobilePartyVisual.AddShipVisual turns every lateen yard by 50 degrees.
        // SailVisual is a War Sails type, so it is reached by name.
        private static void TurnLateenSails(ShipVisual shipVisual)
        {
            try
            {
                foreach (ScriptComponentBehavior sail in shipVisual.SailVisuals)
                {
                    Type type = sail?.GetType();
                    if (type == null || type.Name != "SailVisual" ||
                        type.GetProperty("Type")?.GetValue(sail)?.ToString() != "LateenSail") continue;
                    if (!(type.GetProperty("SailYawRotationEntity")?.GetValue(sail) is GameEntity yard)) continue;
                    MatrixFrame frame = yard.GetLocalFrame();
                    frame.rotation = Mat3.Identity;
                    frame.rotation.RotateAboutUp(50f * MBMath.DegreesToRadians);
                    yard.SetFrame(ref frame, false);
                }
            }
            catch { }
        }

        // NavalDLCViewHelpers.ShipVisualHelper.SetBanner on our owned ship only.
        private void ApplyShipBanner(GameEntity body, string bannerCode)
        {
            var all = new List<GameEntity>();
            body.GetChildrenRecursive(ref all);
            var targets = all.Where(child => child.HasTag("banner_with_faction_color")).ToList();
            if (targets.Count == 0) return;
            var banner = new Banner(bannerCode);
            var debug = BannerDebugInfo.CreateManual("CoopMapShip");
            BannerVisualExtensions.GetTableauTextureLarge(banner, debug, texture => {
                // A late texture callback must not mutate released native resources.
                if (_shipRoot == null || texture == null) return;
                try
                {
                    foreach (GameEntity target in targets)
                    {
                        List<Mesh> meshes = target.GetAllMeshesWithTag("banner_with_faction_color").ToList();
                        if (meshes.Count == 0 && target.GetFirstMesh() != null) meshes.Add(target.GetFirstMesh());
                        foreach (Mesh mesh in meshes)
                        {
                            Material material = mesh.GetMaterial().CreateCopy();
                            material.SetTexture(TaleWorlds.Engine.Material.MBTextureType.DiffuseMap, texture);
                            ulong mask = (uint)material.GetShader().GetMaterialShaderFlagMask("use_tableau_blending", true);
                            material.SetShaderFlags(material.GetShaderFlags() | mask);
                            mesh.SetMaterial(material);
                        }
                    }
                }
                catch { }
            });
        }

        private void ApplyShipFrame(MatrixFrame worldFrame, float dt)
        {
            if (_shipRoot == null) return;
            // The replica places parties on the terrain; at sea that is the sea bed.
            if (worldFrame.origin.z < SeaLevel) worldFrame.origin.z = SeaLevel;
            _shipRollPhase = MBMath.WrapAngle(_shipRollPhase + ShipRollSpeed * Math.Max(0f, Math.Min(0.1f, dt)));
            worldFrame.rotation.RotateAboutForward(ShipRollLimit * (float)Math.Cos(_shipRollPhase));
            _shipRoot.SetFrame(ref worldFrame, true);
        }

        private void ResetShip()
        {
            GameEntity root = _shipRoot;
            _shipRoot = null;
            try { root?.Remove(103); } catch { }
        }

        private static void LogShipFailure(string prefab, string reason)
        {
            DateTime now = DateTime.UtcNow;
            if (now < _nextShipFailureLogUtc) return;
            _nextShipFailureLogUtc = now.AddSeconds(30);
            ModLogger.Info("CoopCampaignMapPrototypePartyVisual: ship figure not built, the land figure is used. Prefab=" +
                prefab + " Reason=" + reason);
        }
    }
}
