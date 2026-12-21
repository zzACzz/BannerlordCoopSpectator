namespace CoopSpectator.Infrastructure
{
    // Picks the stand-alone sky of a land battle (field, village, hideout by day, siege)
    // from the campaign hour and weather. The campaign blends a weather preset
    // ("dense_rainy", ...) that a network mission cannot load; a named profile set before
    // the mission opens is the way that works
    // (docs/EXACT_SIEGE_TIME_OF_DAY_AND_ATMOSPHERE_FIX_2026-07-11.md).
    // Under a named profile the engine takes the hour, the sun, the rain and the snow from
    // the profile's own file and ignores those fields of the mission record: a scene opened
    // with TOD_09_00_SemiCloudy reported hour 8, the value stored in that file, and a sea
    // battle sent with snow 0.85 under a clear profile had no snow. So the profile alone
    // decides the look, and rain shows only under a profile whose file carries it.
    // The campaign sun rises at 2, stands highest at 12 and sets at 22
    // (DefaultMapWeatherModel.GetSunPosition): its height is 90 - 9 * hours from noon, and
    // each step takes the profile whose stored sun height is nearest. Pure: no game types.
    internal static class CoopLandAtmosphereProfiles
    {
        internal const string Night = "TOD_01_00_SemiCloudy";
        internal const string EarlyNight = "TOD_02_00_SemiCloudy";
        internal const string RainyNight = "TOD_photo_02_30_rainy_night";

        // Hours away from noon, upper bound of each step.
        private static readonly float[] Steps = { 1.4f, 2.7f, 4.2f, 5.6f, 7.1f, 8.1f, 8.7f, 9.2f, 9.7f, 10.4f };

        // The night up to this many hours from noon is the lighter of the two night skies.
        private const float EarlyNightEnd = 11f;

        // Stored sun heights: 82, 72, 59, 46, 32, 20, 14, 9, 5 and 1.5 degrees.
        private static readonly string[] Clear =
        {
            "TOD_12_00_SemiCloudy", "TOD_11_00_SemiCloudy", "TOD_10_00_SemiCloudy", "TOD_09_00_SemiCloudy",
            "TOD_08_00_SemiCloudy", "TOD_07_00_SemiCloudy", "TOD_06_00_SemiCloudy", "TOD_05_00_SemiCloudy",
            "TOD_04_00_SemiCloudy", "TOD_03_00_SemiCloudy"
        };

        // Light rain ("wet") and snow of any strength: a grey sky. No file of the game
        // carries snowfall or light rain, so neither falls; the snow on the ground comes
        // from the season, which the engine does take from the mission record.
        // Stored sun heights: 90, 20 and 6.5 degrees.
        private static readonly string[] Overcast =
        {
            "TOD_12_00_Overcast", "TOD_12_00_Overcast", "TOD_12_00_Overcast", "TOD_08_00_Overcast",
            "TOD_08_00_Overcast", "TOD_08_00_Overcast", "TOD_08_00_Overcast", "TOD_06_00_Overcast",
            "TOD_06_00_Overcast", "TOD_03_00_SemiCloudy"
        };

        // Rain that the campaign shows as falling: every profile here stores rain. They get
        // darker towards the evening; only the first two differ in sun height (90 and 45).
        private static readonly string[] Rain =
        {
            "TOD_12_00_HeavyRain", "TOD_12_00_HeavyRain", "TOD_photo_09_00_rain", "TOD_photo_09_00_rain",
            "TOD_photo_09_00_rain", "TOD_photo_08_00_rain_storm", "TOD_photo_08_00_rain_storm",
            "TOD_photo_08_00_rain_storm", "TOD_photo_08_00_rain_storm", "TOD_photo_08_00_rain_storm"
        };

        internal static bool IsRain(string campaignWeather) =>
            campaignWeather == "dense_rainy" || campaignWeather == "semi_rainy";

        internal static bool IsSnow(string campaignWeather) =>
            campaignWeather == "semi_snowy" || campaignWeather == "dense_snowy";

        // The campaign sends rain 0.6 for wet ground under a clear sky and snow 0.85 in any
        // weather; only the weather's name says whether either falls.
        internal static float RainDensity(string campaignWeather, float campaignDensity) =>
            IsRain(campaignWeather) || campaignWeather == "wet" ? campaignDensity : 0f;

        internal static float SnowDensity(string campaignWeather, float campaignDensity) =>
            IsSnow(campaignWeather) ? campaignDensity : 0f;

        internal static string Pick(float hour, string campaignWeather)
        {
            float away = CoopNavalAtmosphereProfiles.HoursFromNoon(hour);
            bool rain = IsRain(campaignWeather);
            string[] table = rain ? Rain : campaignWeather == "wet" || IsSnow(campaignWeather) ? Overcast : Clear;
            for (int index = 0; index < Steps.Length; index++)
                if (away <= Steps[index]) return table[index];
            return rain ? RainyNight : away <= EarlyNightEnd ? EarlyNight : Night;
        }
    }
}
