using System;

namespace CoopSpectator.Infrastructure
{
    // What the campaign's weather does to a battle under the open sky. The campaign keeps
    // these rules in SandboxApplyWeatherEffectsModel and SandboxAgentStatCalculateModel,
    // which a network mission does not have, and reads their inputs from the battle scene.
    // Measured in stock battles (2026-12-21): the scene's rain is the rain of the mission
    // record; the record's snow 0.85 does not reach the scene outside winter; the scene's
    // fog is above zero in every battle (every weather preset stores fog 1 or more at any
    // hour), so the stock fog penalty is the same in all of them.
    // Rain and night follow the campaign. Fog does not, by the user's decision: its penalty
    // grows with the fog the weather preset stores above the ordinary haze (1 to 2 in clear
    // weather and rain, 3 in snow, 7 in a blizzard) instead of being one for all battles.
    // Pure: no game types.
    internal readonly struct CoopWeatherRules
    {
        // Speed of arrows and bolts; thrown weapons are not touched (as in the campaign).
        internal readonly float MissileSpeed;
        internal readonly float MissileRange;
        // Movement speed of a fighter on foot.
        internal readonly float FootSpeed;
        internal readonly float MountSpeed;
        // Aim error of a fighter the AI controls.
        internal readonly float AiShooterError;

        private const float SlowedByRain = 0.9f;
        private const float MountAtNight = 0.9f;
        private const float MissileInRainOrSnow = 0.9f;
        private const float RangeInFullFog = 0.8f;
        private const float MostAimErrorFromWeather = 0.3f;
        private const float AimErrorAtNight = 0.1f;
        private const float HazeFog = 2f;
        private const float BlizzardFog = 7f;
        private const float SnowFog = 3f;

        private CoopWeatherRules(float missileSpeed, float missileRange, float footSpeed, float mountSpeed, float aiShooterError)
        {
            MissileSpeed = missileSpeed;
            MissileRange = missileRange;
            FootSpeed = footSpeed;
            MountSpeed = mountSpeed;
            AiShooterError = aiShooterError;
        }

        internal static readonly CoopWeatherRules None = new CoopWeatherRules(1f, 1f, 1f, 1f, 1f);

        internal bool ChangesFighters => FootSpeed != 1f || MountSpeed != 1f || AiShooterError != 1f;

        // The campaign's night: the hours before sunrise at 2 and from sunset at 22
        // (CampaignTime.IsNightTime compares whole hours).
        internal static bool IsNight(float hour)
        {
            if (float.IsNaN(hour) || float.IsInfinity(hour)) return false;
            hour %= 24f;
            if (hour < 0f) hour += 24f;
            int whole = (int)Math.Floor(hour);
            return whole < 2 || whole >= 22;
        }

        // 0 in the ordinary haze, 1 in the thickest fog the campaign has.
        internal static float FogStrength(string campaignWeather)
        {
            float fog = campaignWeather == "dense_snowy" ? BlizzardFog : campaignWeather == "semi_snowy" ? SnowFog : HazeFog;
            return Math.Max(0f, Math.Min(1f, (fog - HazeFog) / (BlizzardFog - HazeFog)));
        }

        // The record's rain counts as rain in any weather but snow: the campaign sends a rain
        // value with snow too, and whether its scene then reports rain was not measured.
        internal static CoopWeatherRules From(string campaignWeather, float campaignRain, float hour)
        {
            bool snow = CoopLandAtmosphereProfiles.IsSnow(campaignWeather);
            float rain = snow || float.IsNaN(campaignRain) || campaignRain < 0f ? 0f : campaignRain;
            bool night = IsNight(hour);
            float fog = FogStrength(campaignWeather);
            float slowed = rain > 0f ? SlowedByRain : 1f;
            return new CoopWeatherRules(
                rain > 0f || snow ? MissileInRainOrSnow : 1f,
                1f - (1f - RangeInFullFog) * fog,
                slowed,
                slowed * (night ? MountAtNight : 1f),
                1f + Math.Min(MostAimErrorFromWeather, rain + MostAimErrorFromWeather * fog) + (night ? AimErrorAtNight : 0f));
        }
    }
}
