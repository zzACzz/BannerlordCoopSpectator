using System;
using System.Collections.Generic;
using CoopSpectator.Infrastructure;
using CoopSpectator.MissionBehaviors;
using CoopSpectator.Patches;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.UI
{
    // Rain, snow and storms on the guest's copy of the campaign map, drawn the way
    // the game draws them: SandBox MapWeatherVisualManager and MapWeatherVisual for
    // the rain mask, the rain and snow columns, the camera effect, the colour grade
    // and the bed sounds; War Sails StormVisual for the storm clouds.
    public sealed partial class CoopCampaignMapPrototypeMissionView
    {
        private const string RainColumnPrefab = "campaign_rain_prefab";
        private const string SnowColumnPrefab = "campaign_snow_prefab";
        private const string CameraRainPrefab = "map_camera_rain_prefab";
        private const string CameraStormPrefab = "map_camera_storm_prefab";
        private const string RainSoundPath = "event:/map/ambient/bed/rain";
        private const string SnowSoundPath = "event:/map/ambient/bed/snow";
        private const string StormSoundPath = "event:/map/ambient/node/hurricane";
        private static readonly string[] StormPrefabs =
            { "psys_mapicon_lightclouds", "psys_mapicon_darkclouds", "psys_mapicon_typhoon" };
        // MapWeatherVisualManager: DefaultCloudHeight and OpenSeaStormCloudHeight.
        private const float CloudHeight = 26f;
        private const float StormCloudHeight = 20f;
        private const int ColumnPoolStep = 5;

        private sealed class StormReplica
        {
            public GameEntity Entity;
            public SoundEvent Sound;
            public int Kind;
            public Vec2 Shown;
            public Vec2 Target;
        }

        private readonly Dictionary<int, GameEntity> _weatherColumns = new Dictionary<int, GameEntity>();
        private readonly Dictionary<int, int> _weatherColumnKinds = new Dictionary<int, int>();
        private readonly List<GameEntity> _rainColumnPool = new List<GameEntity>();
        private readonly List<GameEntity> _snowColumnPool = new List<GameEntity>();
        private readonly Dictionary<int, StormReplica> _weatherStorms = new Dictionary<int, StormReplica>();
        private readonly byte[] _weatherMask = new byte[CoopCampaignMapWeather.CellCount * 2];
        private readonly byte[] _weatherMaskShown = new byte[CoopCampaignMapWeather.CellCount * 2];
        private CoopCampaignMapWeather _weather;
        private int _weatherRevision;
        private bool _weatherMaskSettled = true;
        private bool _weatherCameraEffectsCreated;
        private GameEntity _cameraRainEffect;
        private GameEntity _cameraStormEffect;
        private SoundEvent _rainSound;
        private SoundEvent _snowSound;
        private string _weatherLoggedSummary;
        private readonly Dictionary<string, int> _weatherSoundIds = new Dictionary<string, int>();
        private bool _weatherFailed;

        private void TickMapWeather(float dt)
        {
            if (_weatherFailed || _mapScene == null || !_mapSceneReadyToRender) return;
            CoopCampaignMapWeather weather = CoopCampaignMapPrototypeNetworkController.CurrentClientWeather;
            if (weather == null) return;
            try
            {
                if (!HasActiveReplicaView())
                {
                    // Another screen covers the map: no bed sound, no rain tint.
                    QuietCameraWeather();
                    return;
                }
                int revision = CoopCampaignMapPrototypeNetworkController.CurrentClientWeatherRevision;
                if (revision != _weatherRevision || !ReferenceEquals(weather, _weather))
                    ApplyWeather(weather, revision);
                FadeRainMask(dt);
                TickStorms(dt);
                TickCameraWeather();
            }
            catch (Exception ex)
            {
                // Weather is decoration: a failure must not take the map with it.
                _weatherFailed = true;
                QuietCameraWeather();
                ModLogger.Info("CoopCampaignMapPrototypeMissionView: map weather stopped, the map goes on without it. Error=" +
                    ex.GetType().Name + ": " + ex.Message + ".");
            }
        }

        private void ApplyWeather(CoopCampaignMapWeather weather, int revision)
        {
            _weather = weather;
            _weatherRevision = revision;
            for (int cell = 0; cell < CoopCampaignMapWeather.CellCount; cell++)
            {
                byte value = weather.Cells[cell];
                _weatherMask[cell * 2] = CoopCampaignMapWeather.MaskValue(CoopCampaignMapWeather.RainLevel(value));
                _weatherMask[cell * 2 + 1] = CoopCampaignMapWeather.MaskValue(CoopCampaignMapWeather.CloudLevel(value));
                int weatherEvent = CoopCampaignMapWeather.EventOf(value);
                int kind = weatherEvent == CoopCampaignMapWeather.EventHeavyRain ? 1 :
                    weatherEvent == CoopCampaignMapWeather.EventBlizzard ? 2 : 0;
                _weatherColumnKinds.TryGetValue(cell, out int shown);
                if (shown == kind) continue;
                if (shown != 0 && _weatherColumns.TryGetValue(cell, out GameEntity old))
                {
                    old.SetVisibilityExcludeParents(false);
                    (shown == 1 ? _rainColumnPool : _snowColumnPool).Add(old);
                    _weatherColumns.Remove(cell);
                }
                _weatherColumnKinds.Remove(cell);
                if (kind == 0) continue;
                GameEntity column = TakeColumn(kind);
                if (column == null) continue;
                weather.CellCentre(cell, out float x, out float y);
                MatrixFrame frame = MatrixFrame.Identity;
                frame.origin = new Vec3(x, y, CloudHeight);
                column.SetVisibilityExcludeParents(true);
                column.SetGlobalFrame(in frame, true);
                _weatherColumns[cell] = column;
                _weatherColumnKinds[cell] = kind;
            }
            _weatherMaskSettled = false;
            ApplyStorms(weather);
            // One line per change of what is drawn, at most one a second. "Shown"
            // counts the scene entities that exist, against what the state asks for.
            string summary = weather.Describe() + " ShownColumns=" + _weatherColumns.Count +
                " ShownStorms=" + ShownStormCount() +
                " RainMask=" + CoopCampaignMapPrototypeSceneLoadPatch.HasRainMask(_mapScene, CoopCampaignMapWeather.Dimension);
            if (summary != _weatherLoggedSummary)
            {
                _weatherLoggedSummary = summary;
                ModLogger.Info("CoopCampaignMapPrototypeMissionView: map weather applied. " + summary + ".");
            }
        }

        private int ShownStormCount()
        {
            int shown = 0;
            foreach (StormReplica replica in _weatherStorms.Values)
                if (replica.Entity != null) shown++;
            return shown;
        }

        private GameEntity TakeColumn(int kind)
        {
            List<GameEntity> pool = kind == 1 ? _rainColumnPool : _snowColumnPool;
            if (pool.Count == 0)
            {
                string prefab = kind == 1 ? RainColumnPrefab : SnowColumnPrefab;
                for (int i = 0; i < ColumnPoolStep; i++)
                {
                    GameEntity created = GameEntity.Instantiate(_mapScene, prefab, MatrixFrame.Identity, true);
                    if (created == null) break;
                    created.SetVisibilityExcludeParents(false);
                    pool.Add(created);
                }
                if (pool.Count == 0) return null;
            }
            GameEntity column = pool[pool.Count - 1];
            pool.RemoveAt(pool.Count - 1);
            return column;
        }

        // The game fades the mask toward its target every frame and hands it to the
        // scene. Byte truncation makes it settle; after that there is nothing to send.
        private void FadeRainMask(float dt)
        {
            if (_weatherMaskSettled ||
                !CoopCampaignMapPrototypeSceneLoadPatch.HasRainMask(_mapScene, CoopCampaignMapWeather.Dimension)) return;
            // The game uses real time plus campaign time, which is twice real time at normal speed.
            float amount = 1f - (float)Math.Exp(-1.8f * 2f * Math.Max(0f, dt));
            if (!(amount > 0f)) return;
            bool changed = false;
            for (int i = 0; i < _weatherMask.Length; i++)
            {
                byte shown = _weatherMaskShown[i], target = _weatherMask[i];
                if (shown == target) continue;
                byte next = (byte)MBMath.Lerp(shown, target, amount, 1E-05f);
                if (next == shown) continue;
                _weatherMaskShown[i] = next;
                changed = true;
            }
            if (changed) _mapScene.SetLandscapeRainMaskData(_weatherMaskShown);
            else _weatherMaskSettled = true;
        }

        private void ApplyStorms(CoopCampaignMapWeather weather)
        {
            var present = new HashSet<int>();
            foreach (CoopCampaignMapStorm storm in weather.Storms)
            {
                present.Add(storm.Id);
                var target = new Vec2(storm.X, storm.Y);
                if (_weatherStorms.TryGetValue(storm.Id, out StormReplica replica) && replica.Kind != storm.Kind)
                {
                    RemoveStorm(replica);
                    _weatherStorms.Remove(storm.Id);
                    replica = null;
                }
                if (replica == null)
                {
                    replica = new StormReplica { Kind = storm.Kind, Shown = target };
                    replica.Entity = GameEntity.Instantiate(_mapScene, StormPrefabs[storm.Kind], MatrixFrame.Identity, true);
                    replica.Entity?.SetLocalPosition(new Vec3(target.x, target.y, 0f));
                    replica.Sound = CreateWeatherSound(StormSoundPath);
                    if (replica.Sound != null)
                    {
                        replica.Sound.SetPosition(new Vec3(target.x, target.y, 0f));
                        replica.Sound.SetParameter("StormIntensity", storm.Kind);
                        replica.Sound.Play();
                    }
                    _weatherStorms[storm.Id] = replica;
                }
                replica.Target = target;
            }
            if (_weatherStorms.Count == present.Count) return;
            foreach (int id in new List<int>(_weatherStorms.Keys))
            {
                if (present.Contains(id)) continue;
                RemoveStorm(_weatherStorms[id]);
                _weatherStorms.Remove(id);
            }
        }

        private void RemoveStorm(StormReplica replica)
        {
            replica.Sound?.Stop();
            replica.Sound = null;
            if (replica.Entity != null && _mapScene != null) _mapScene.RemoveEntity(replica.Entity, 0);
            replica.Entity = null;
        }

        // The host sends a storm's place about once a second; glide between the steps.
        private void TickStorms(float dt)
        {
            if (_weatherStorms.Count == 0) return;
            float amount = 1f - (float)Math.Exp(-2f * Math.Max(0f, dt));
            foreach (StormReplica replica in _weatherStorms.Values)
            {
                if (replica.Entity == null || replica.Shown == replica.Target) continue;
                Vec2 step = replica.Target - replica.Shown;
                replica.Shown = step.LengthSquared < 0.0001f ? replica.Target : replica.Shown + step * amount;
                var position = new Vec3(replica.Shown.x, replica.Shown.y, 0f);
                replica.Entity.SetLocalPosition(position);
                replica.Sound?.SetPosition(position);
            }
        }

        // MapWeatherVisualManager.WeatherAudioAndVisualTick for the guest's own camera.
        private void TickCameraWeather()
        {
            MatrixFrame camera = _mapScene.LastFinalRenderCameraFrame;
            int weatherEvent = _weather.EventAt(camera.origin.x, camera.origin.y);
            bool storm = weatherEvent == CoopCampaignMapWeather.EventStorm;
            if (storm || weatherEvent == CoopCampaignMapWeather.EventHeavyRain)
            {
                EnsureCameraEffects();
                GameEntity effect = storm ? _cameraStormEffect : _cameraRainEffect;
                GameEntity other = storm ? _cameraRainEffect : _cameraStormEffect;
                float height = storm ? StormCloudHeight : CloudHeight;
                other?.SetVisibilityExcludeParents(false);
                if (effect != null)
                {
                    if (camera.origin.z < height * 2.5f)
                    {
                        effect.SetVisibilityExcludeParents(true);
                        MatrixFrame frame = camera.Elevate(-5f);
                        effect.SetFrame(ref frame, true);
                    }
                    else effect.SetVisibilityExcludeParents(false);
                }
                StopSound(ref _snowSound);
                if (_rainSound == null)
                {
                    SoundManager.SetGlobalParameter("Rainfall", 0.5f);
                    _rainSound = StartSound(RainSoundPath);
                }
                MBMapScene.ApplyRainColorGrade = true;
                return;
            }
            _cameraRainEffect?.SetVisibilityExcludeParents(false);
            _cameraStormEffect?.SetVisibilityExcludeParents(false);
            StopSound(ref _rainSound);
            MBMapScene.ApplyRainColorGrade = false;
            if (weatherEvent == CoopCampaignMapWeather.EventBlizzard)
            {
                if (_snowSound == null) _snowSound = StartSound(SnowSoundPath);
            }
            else StopSound(ref _snowSound);
        }

        private void EnsureCameraEffects()
        {
            if (_weatherCameraEffectsCreated) return;
            _weatherCameraEffectsCreated = true;
            _cameraRainEffect = GameEntity.Instantiate(_mapScene, CameraRainPrefab, MatrixFrame.Identity, true);
            _cameraStormEffect = GameEntity.Instantiate(_mapScene, CameraStormPrefab, MatrixFrame.Identity, true);
            _cameraRainEffect?.SetVisibilityExcludeParents(false);
            _cameraStormEffect?.SetVisibilityExcludeParents(false);
        }

        private SoundEvent StartSound(string path)
        {
            SoundEvent sound = CreateWeatherSound(path);
            sound?.Play();
            return sound;
        }

        // A multiplayer game does not load the campaign map's sound bank, so these
        // events may not exist here. The engine takes a missing event as id -1 and
        // nothing in TaleWorlds.Engine.SoundEvent checks it before going native,
        // so no event is created for a name this game does not know.
        private SoundEvent CreateWeatherSound(string path)
        {
            if (!_weatherSoundIds.TryGetValue(path, out int id))
            {
                id = SoundEvent.GetEventIdFromString(path);
                _weatherSoundIds[path] = id;
                if (id < 0)
                    ModLogger.Info("CoopCampaignMapPrototypeMissionView: map weather sound is not available in this game, " +
                        "weather stays silent for it. Event=" + path + ".");
            }
            return id < 0 ? null : SoundEvent.CreateEvent(id, _mapScene);
        }

        private static void StopSound(ref SoundEvent sound)
        {
            sound?.Stop();
            sound = null;
        }

        private void QuietCameraWeather()
        {
            try
            {
                StopSound(ref _rainSound);
                StopSound(ref _snowSound);
                _cameraRainEffect?.SetVisibilityExcludeParents(false);
                _cameraStormEffect?.SetVisibilityExcludeParents(false);
            }
            catch
            {
            }
            MBMapScene.ApplyRainColorGrade = false;
        }

        // The scene's entities die with the scene; only sounds and process-wide state are ours to end.
        private void ReleaseMapWeather()
        {
            QuietCameraWeather();
            foreach (StormReplica replica in _weatherStorms.Values)
            {
                try { replica.Sound?.Stop(); } catch { }
            }
            _weatherStorms.Clear();
            _weatherColumns.Clear();
            _weatherColumnKinds.Clear();
            _rainColumnPool.Clear();
            _snowColumnPool.Clear();
            _cameraRainEffect = null;
            _cameraStormEffect = null;
            _weatherCameraEffectsCreated = false;
            Array.Clear(_weatherMask, 0, _weatherMask.Length);
            Array.Clear(_weatherMaskShown, 0, _weatherMaskShown.Length);
            _weatherMaskSettled = true;
            _weather = null;
            _weatherRevision = 0;
            _weatherLoggedSummary = null;
            _weatherFailed = false;
        }
    }
}
