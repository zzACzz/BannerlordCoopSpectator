using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using CoopSpectator.Infrastructure;
using HarmonyLib;
using SandBox.View.Map.Managers;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Map;
using TaleWorlds.Library;

namespace CoopSpectator.Campaign
{
    // Host only, read only. Describes the weather the host's campaign map draws:
    // the rain mask of MapWeatherVisualManager (wet ground and cloud shadows), the
    // weather event of every weather node (rain and snow columns) and the active
    // War Sails storms. Nothing is written to the campaign or to the map scene.
    internal static class CoopCampaignMapWeatherCapture
    {
        // Weather nodes change one at a time over hours of campaign time and a
        // storm drifts slowly, so one read a second is enough.
        private const double IntervalSeconds = 1d;
        private const float StormStep = 0.25f;

        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        private static readonly ConditionalWeakTable<object, object> StormIds = new ConditionalWeakTable<object, object>();
        private static object _campaign;
        private static CoopCampaignMapWeather _cached;
        private static double _nextAt;
        private static int _nextStormId;
        private static string _loggedFailure;
        private static string _loggedSummary;
        private static string _loggedStormGap;

        private static bool _maskResolved;
        private static FieldInfo _maskField;
        private static bool _stormsResolved;
        // NavalDLCManager.Instance is a public static field, not a property.
        private static FieldInfo _navalInstance;
        private static PropertyInfo _stormManager, _spawnedStorms;
        private static PropertyInfo _stormActive, _stormPosition, _stormRadius;
        private static FieldInfo _stormType;

        internal static void Reset() { _campaign = null; _cached = null; _nextAt = 0d; }

        // Null means "unknown": the server then keeps the last weather it has.
        internal static CoopCampaignMapWeather Capture()
        {
            var campaign = TaleWorlds.CampaignSystem.Campaign.Current;
            if (campaign == null) { Reset(); return null; }
            double now = Clock.Elapsed.TotalSeconds;
            if (ReferenceEquals(campaign, _campaign) && now < _nextAt) return _cached;
            _campaign = campaign;
            _nextAt = now + IntervalSeconds;
            try
            {
                _cached = Read(campaign, out string failure);
                if (_cached == null) LogOnce(failure);
                else LogSummary(_cached);
            }
            catch (Exception ex)
            {
                _cached = null;
                LogOnce(ex.GetType().Name + ": " + ex.Message);
            }
            return _cached;
        }

        private static CoopCampaignMapWeather Read(TaleWorlds.CampaignSystem.Campaign campaign, out string failure)
        {
            failure = null;
            int dimension = campaign.DefaultWeatherNodeDimension;
            if (dimension != CoopCampaignMapWeather.Dimension) { failure = "weather grid is " + dimension; return null; }
            MapWeatherModel model = campaign.Models?.MapWeatherModel;
            WeatherNode[] nodes = campaign.GetCampaignBehavior<MapWeatherCampaignBehavior>()?.AllWeatherNodes;
            if (model == null || nodes == null || campaign.MapSceneWrapper == null) { failure = "weather is not ready"; return null; }

            Vec2 size = campaign.MapSceneWrapper.GetTerrainSize();
            var weather = new CoopCampaignMapWeather { TerrainWidth = size.x, TerrainHeight = size.y };
            float cellX = size.x / dimension, cellY = size.y / dimension;
            if (!(cellX > 0f) || !(cellY > 0f)) { failure = "terrain size"; return null; }
            byte[] mask = ReadRainMask();
            foreach (WeatherNode node in nodes)
            {
                if (node == null) continue;
                Vec2 position = node.Position.ToVec2();
                int x = (int)(position.x / cellX), y = (int)(position.y / cellY);
                if (x < 0 || x >= dimension || y < 0 || y >= dimension) continue;
                int index = y * dimension + x;
                // The model answers "storm" only over an otherwise clear cell; storms travel separately.
                int weatherEvent = (int)model.GetWeatherEventInPosition(position);
                if (weatherEvent < CoopCampaignMapWeather.EventClear || weatherEvent > CoopCampaignMapWeather.EventBlizzard)
                    weatherEvent = CoopCampaignMapWeather.EventClear;
                int rain, cloud;
                if (mask != null)
                {
                    rain = CoopCampaignMapWeather.MaskLevel(mask[index * 2]);
                    cloud = CoopCampaignMapWeather.MaskLevel(mask[index * 2 + 1]);
                }
                else
                {
                    // MapWeatherVisual.Tick without its random cloud shadows.
                    bool wet = (int)model.GetWeatherEffectOnTerrainForPosition(position) == 1;
                    rain = wet ? 1 : weatherEvent == CoopCampaignMapWeather.EventHeavyRain ? 2 : 0;
                    cloud = Math.Max(rain, weatherEvent == CoopCampaignMapWeather.EventBlizzard ? 2 : 0);
                }
                weather.Cells[index] = CoopCampaignMapWeather.Pack(rain, cloud, weatherEvent);
            }
            weather.Storms = ReadStorms();
            if (!weather.IsValid()) { failure = "captured weather is not valid"; return null; }
            return weather;
        }

        // The bytes the host's map hands to its own scene, before their fade.
        private static byte[] ReadRainMask()
        {
            try
            {
                if (!_maskResolved)
                {
                    _maskResolved = true;
                    _maskField = AccessTools.Field(typeof(MapWeatherVisualManager), "_rainData");
                }
                if (_maskField == null) return null;
                MapWeatherVisualManager manager = MapWeatherVisualManager.Current;
                var data = manager == null ? null : _maskField.GetValue(manager) as byte[];
                return data != null && data.Length == CoopCampaignMapWeather.CellCount * 2 ? data : null;
            }
            catch
            {
                // The map view is not built yet; the model path gives the same cells.
                return null;
            }
        }

        private static CoopCampaignMapStorm[] ReadStorms()
        {
            if (!_stormsResolved)
            {
                _stormsResolved = true;
                Type naval = AccessTools.TypeByName("NavalDLC.NavalDLCManager");
                Type storm = AccessTools.TypeByName("NavalDLC.Map.Storm");
                Type manager = AccessTools.TypeByName("NavalDLC.Map.StormManager");
                if (naval != null && storm != null && manager != null)
                {
                    _navalInstance = AccessTools.Field(naval, "Instance");
                    _stormManager = AccessTools.Property(naval, "StormManager");
                    _spawnedStorms = AccessTools.Property(manager, "SpawnedStorms");
                    _stormActive = AccessTools.Property(storm, "IsActive");
                    _stormPosition = AccessTools.Property(storm, "CurrentPosition");
                    _stormRadius = AccessTools.Property(storm, "EffectRadius");
                    _stormType = AccessTools.Field(storm, "StormType");
                    // War Sails is loaded but does not look as expected: say so once,
                    // a silent empty list hid exactly this in the first live run.
                    string missing = (_navalInstance == null ? " NavalDLCManager.Instance" : string.Empty) +
                        (_stormManager == null ? " NavalDLCManager.StormManager" : string.Empty) +
                        (_spawnedStorms == null ? " StormManager.SpawnedStorms" : string.Empty) +
                        (_stormActive == null ? " Storm.IsActive" : string.Empty) +
                        (_stormPosition == null ? " Storm.CurrentPosition" : string.Empty) +
                        (_stormRadius == null ? " Storm.EffectRadius" : string.Empty) +
                        (_stormType == null ? " Storm.StormType" : string.Empty);
                    if (missing.Length != 0) LogStormGap("not found:" + missing);
                }
            }
            if (_navalInstance == null || _stormManager == null || _spawnedStorms == null || _stormActive == null ||
                _stormPosition == null || _stormRadius == null || _stormType == null)
                return Array.Empty<CoopCampaignMapStorm>();
            object instance = _navalInstance.GetValue(null);
            object manager2 = instance == null ? null : _stormManager.GetValue(instance, null);
            var storms = manager2 == null ? null : _spawnedStorms.GetValue(manager2, null) as IEnumerable;
            if (storms == null) return Array.Empty<CoopCampaignMapStorm>();
            var result = new List<CoopCampaignMapStorm>();
            foreach (object storm in storms)
            {
                if (storm == null || !(bool)_stormActive.GetValue(storm, null)) continue;
                Vec2 position = (Vec2)_stormPosition.GetValue(storm, null);
                float radius = (float)_stormRadius.GetValue(storm, null);
                int kind = Convert.ToInt32(_stormType.GetValue(storm));
                if (!(radius > 0f) || kind < 0 || kind > CoopCampaignMapWeather.MaximumStormKind) continue;
                if (!StormIds.TryGetValue(storm, out object id))
                {
                    id = ++_nextStormId;
                    StormIds.Add(storm, id);
                }
                result.Add(new CoopCampaignMapStorm((int)id, Step(position.x), Step(position.y),
                    Math.Max(StormStep, Step(radius)), kind));
                if (result.Count == CoopCampaignMapWeather.MaximumStorms) break;
            }
            return result.ToArray();
        }

        // Coarse steps keep an unchanged state byte-identical between reads.
        private static float Step(float value) => (float)(Math.Round(value / StormStep) * StormStep);

        // At most one line per change of what the map draws; the read runs once a second.
        private static void LogSummary(CoopCampaignMapWeather weather)
        {
            string summary = weather.Describe();
            if (summary == _loggedSummary) return;
            _loggedSummary = summary;
            ModLogger.Info("CoopCampaignMapWeatherCapture: map weather published. " + summary + ".");
        }

        private static void LogStormGap(string reason)
        {
            if (reason == _loggedStormGap) return;
            _loggedStormGap = reason;
            ModLogger.Info("CoopCampaignMapWeatherCapture: War Sails storms are not published, guests see no storms. Reason=" + reason + ".");
        }

        private static void LogOnce(string failure)
        {
            failure = failure ?? "unknown";
            if (failure == _loggedFailure) return;
            _loggedFailure = failure;
            ModLogger.Info("CoopCampaignMapWeatherCapture: map weather is not published, guests keep the last one. Reason=" + failure + ".");
        }
    }
}
