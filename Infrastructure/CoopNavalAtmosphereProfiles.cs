using System;

namespace CoopSpectator.Infrastructure
{
    // Picks the stand-alone War Sails sky for a sea battle from the campaign hour and
    // weather. The campaign itself blends a weather preset ("dense_rainy", ...) that a
    // network mission cannot load; a named profile set before the mission opens is the
    // way that works (docs/EXACT_SIEGE_TIME_OF_DAY_AND_ATMOSPHERE_FIX_2026-07-11.md).
    // The game has no table from hour to naval profile, so this one is the mod's own:
    // the campaign sun rises at 2, stands highest at 12 and sets at 22
    // (DefaultMapWeatherModel.GetSunPosition), and each step takes the profile whose
    // stored sun height is nearest. Pure: no game types.
    internal static class CoopNavalAtmosphereProfiles
    {
        internal const string Night = "TOD_naval_02_30_night";

        private const string Prefix = "TOD_naval_";

        // Hours away from noon, upper bound of each step.
        private static readonly float[] Steps = { 1.5f, 3f, 4.5f, 6f, 7f, 8f, 9f, 10f, 10.5f };

        private static readonly string[] Clear =
        {
            "12_00_SemiCloudy", "11_00_SemiCloudy", "10_00_SemiCloudy", "09_00_Cloudy", "08_00_Cloudy",
            "07_00_Cloudy", "06_30_sunset", "05_00_sunset", "03_00_sunset"
        };

        // Rain or snow that the campaign calls "semi" or snow of any strength.
        private static readonly string[] Overcast =
        {
            "11_00_Overcast", "11_00_Overcast", "09_00_Overcast", "09_00_Overcast", "08_00_Overcast",
            "08_00_Overcast", "08_00_Overcast", "08_00_Overcast", "03_00_sunset"
        };

        // A storm, or rain that the campaign calls "dense".
        private static readonly string[] Storm =
        {
            "10_00_rain_storm", "10_00_rain_storm", "10_00_rain_storm", "10_00_rain_storm", "08_00_rain_storm",
            "08_00_rain_storm", "08_00_rain_storm", "08_00_rain_storm", "03_00_sunset"
        };

        // False for an opening that carries wind and waves only.
        internal static bool HasCampaignWeather(float hour, float sunMaxBrightness, float skyBrightness, float environment) =>
            !float.IsNaN(hour) && !float.IsInfinity(hour) &&
            (sunMaxBrightness > 0f || skyBrightness > 0f || environment > 0f);

        internal static float HoursFromNoon(float hour)
        {
            if (float.IsNaN(hour) || float.IsInfinity(hour)) return 0f;
            hour %= 24f;
            if (hour < 0f) hour += 24f;
            return Math.Abs(hour - 12f);
        }

        internal static string Pick(float hour, string campaignWeather, bool storm)
        {
            float away = HoursFromNoon(hour);
            string[] table = storm || campaignWeather == "dense_rainy" ? Storm :
                campaignWeather == "semi_rainy" || campaignWeather == "semi_snowy" || campaignWeather == "dense_snowy" ? Overcast :
                Clear;
            for (int index = 0; index < Steps.Length; index++)
                if (away <= Steps[index]) return Prefix + table[index];
            return Night;
        }
    }
}
