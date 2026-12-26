using System;

namespace CoopSpectator.Infrastructure
{
    // The engine's rainy weather replaces the scene's wind speed with a function of the
    // rain density and keeps the wind's direction (rglScene::Weather_rainy, started by
    // rglScene::handle_weather_change). The engine reaches that code only while it prepares
    // a frame for drawing, so a game client and the campaign have the rain wind and a
    // dedicated server, which draws nothing, keeps the campaign's own wind. Measured in one
    // storm on 2026-12-21: 15.429 m/s on the client, 4.603 m/s on the server.
    //
    // Sails and the sea's strength follow the wind speed, so the server repeats the rule
    // for its own scene. The numbers below are the engine's.
    internal static class CoopRainWind
    {
        // Rain at or below this density is clear weather to the engine.
        internal const float RainyAbove = 0.1f;

        // TimeInfo.Season of the mission record: winter. In winter the engine starts its
        // snowy weather instead, which leaves the wind alone.
        internal const int Winter = 3;

        internal static bool Applies(float rainDensity, int season) =>
            rainDensity > RainyAbove && season < Winter;

        // Metres per second: none up to a density of 0.5, the full 15.43 from 0.8.
        internal static float Speed(float rainDensity)
        {
            float x = (rainDensity - 0.5f) * 3.3333333f;
            x = x < 0f ? 0f : x > 1f ? 1f : x;
            float square = (714.12244f - 476.08163f * x) * x * x;
            return square > 0f ? (float)Math.Sqrt(square) : 0f;
        }
    }
}
