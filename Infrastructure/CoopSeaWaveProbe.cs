using System;
using System.Globalization;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.Infrastructure
{
    // Diagnostic, off unless the debug switch naval_waves is on. The client and the
    // dedicated server write the same line about the sea of their own scene: its strength,
    // its wind and the water level at three fixed points of the map. The points are the
    // same on every machine, so two logs of one battle, matched by their clock times, show
    // whether both sides have a sea of the same height and whether the waves are in step.
    //
    // It only reads the scene. The switch is read once per mission; after that a tick costs
    // two comparisons. A mission is sampled five times a second and at most MaxSamples
    // times, which bounds the log to the first five minutes of a battle.
    internal static class CoopSeaWaveProbe
    {
        private const float Interval = 0.2f;
        private const int MaxSamples = 1500;

        private static readonly Vec2[] Points = { new Vec2(0f, 0f), new Vec2(30f, 0f), new Vec2(0f, 30f) };

        private static Mission _mission;
        private static bool _enabled;
        private static float _next;
        private static int _samples;

        // Whether the switch is on for this mission; read once per mission.
        internal static bool Enabled(Mission mission)
        {
            if (!ReferenceEquals(mission, _mission))
            {
                _mission = mission;
                _enabled = mission?.Scene != null && CoopDebugConfig.NavalWavesTrace;
                _next = 0f;
                _samples = 0;
            }

            return _enabled;
        }

        internal static bool Due(Mission mission)
        {
            if (!Enabled(mission) || _samples >= MaxSamples || mission.CurrentTime < _next) return false;
            _next = mission.CurrentTime + Interval;
            _samples++;
            return true;
        }

        // extra: what only one side can tell (the server's water renderer); may be null.
        internal static void Write(Mission mission, string side, string extra)
        {
            try
            {
                var scene = mission.Scene;
                Vec2 velocity = scene.GetGlobalWindVelocity();
                Vec2 strength = scene.GetGlobalWindStrengthVector();
                ModLogger.Info("CoopSeaWaveProbe: sample. Side=" + side + " N=" + _samples +
                    " T=" + Number(mission.CurrentTime) +
                    " WaveClock=" + Number(MBCommon.GetTotalMissionTime()) +
                    " WaterStrength=" + Number(scene.GetWaterStrength()) +
                    " WindVelocityX=" + Number(velocity.x) + " WindVelocityY=" + Number(velocity.y) +
                    " WindSpeed=" + Number(velocity.Length) +
                    " WindStrengthX=" + Number(strength.x) + " WindStrengthY=" + Number(strength.y) +
                    " BaseLevel=" + Number(scene.GetWaterLevel()) +
                    " P0=" + Number(scene.GetWaterLevelAtPosition(Points[0], true, false)) +
                    " P1=" + Number(scene.GetWaterLevelAtPosition(Points[1], true, false)) +
                    " P2=" + Number(scene.GetWaterLevelAtPosition(Points[2], true, false)) +
                    (extra == null ? "" : " " + extra) + ".");
            }
            catch (Exception exception)
            {
                _enabled = false;
                ModLogger.Info("CoopSeaWaveProbe: stopped. " + exception.GetType().Name + ": " + exception.Message);
            }
        }

        private static string Number(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
