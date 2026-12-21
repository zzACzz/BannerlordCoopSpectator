using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using CoopSpectator.Infrastructure.LordsHall;
using CoopSpectator.Network.Messages;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.Infrastructure
{
    // The campaign weather rules (CoopWeatherRules) of the running mission, on the server
    // and on every client. Both sides work them out from the same campaign weather: a land
    // battle from its battle snapshot, a sea battle or raid from the opening its sky came
    // from. They are settled once per mission, the first time a fighter's stats are built
    // after the weather is known; that moment also sets the mission's missile modifiers,
    // the same three engine values the campaign sets when its battle starts.
    internal static class CoopBattleWeather
    {
        private sealed class Settled
        {
            internal CoopWeatherRules Rules;
        }

        private static readonly ConditionalWeakTable<Mission, Settled> Missions = new ConditionalWeakTable<Mission, Settled>();
        private static readonly object Sync = new object();
        private static CampaignAtmosphereSnapshotMessage _seaWeather;

        // Called when a sea mission's record is built; null for an opening without campaign weather.
        internal static void RememberSeaWeather(CampaignAtmosphereSnapshotMessage weather) => _seaWeather = weather;

        internal static CoopWeatherRules For(Mission mission)
        {
            if (mission == null) return CoopWeatherRules.None;
            if (Missions.TryGetValue(mission, out Settled settled)) return settled.Rules;
            lock (Sync)
            {
                if (Missions.TryGetValue(mission, out settled)) return settled.Rules;
                if (!TryResolve(mission, out CoopWeatherRules rules, out string basis)) return CoopWeatherRules.None;
                Missions.Add(mission, new Settled { Rules = rules });
                Apply(mission, rules, basis);
                return rules;
            }
        }

        // False while the weather is not known yet (a client before its battle snapshot).
        private static bool TryResolve(Mission mission, out CoopWeatherRules rules, out string basis)
        {
            rules = CoopWeatherRules.None;
            CampaignAtmosphereSnapshotMessage weather;
            if (CoopNavalCrewShips.IsNavalMission(mission))
            {
                weather = _seaWeather;
                if (weather == null)
                {
                    basis = "sea opening without campaign weather";
                    return true;
                }
            }
            else
            {
                BattleSnapshotMessage snapshot = BattleSnapshotRuntimeState.GetCurrent();
                weather = snapshot?.CampaignAtmosphere;
                if (weather == null)
                {
                    basis = null;
                    return false;
                }

                string scene = mission.SceneName ?? string.Empty;
                if (!string.Equals(scene, snapshot.MapScene ?? string.Empty, StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(scene, snapshot.MultiplayerScene ?? string.Empty, StringComparison.OrdinalIgnoreCase))
                {
                    basis = "the battle snapshot is for another scene";
                    return true;
                }

                if (LordsHallScenarioContract.IsLordsHallScenario(snapshot.ScenarioContext))
                {
                    basis = "indoors";
                    return true;
                }
            }

            rules = CoopWeatherRules.From(weather.InterpolatedAtmosphereName, weather.RainDensity, weather.TimeOfDay);
            basis = "Weather=" + (weather.InterpolatedAtmosphereName ?? "null") +
                " Rain=" + weather.RainDensity.ToString("0.##", CultureInfo.InvariantCulture) +
                " Hour=" + weather.TimeOfDay.ToString("0.##", CultureInfo.InvariantCulture) +
                " Night=" + CoopWeatherRules.IsNight(weather.TimeOfDay);
            return true;
        }

        private static void Apply(Mission mission, CoopWeatherRules rules, string basis)
        {
            try
            {
                mission.SetBowMissileSpeedModifier(rules.MissileSpeed);
                mission.SetCrossbowMissileSpeedModifier(rules.MissileSpeed);
                mission.SetMissileRangeModifier(rules.MissileRange);
                ModLogger.Info(
                    "CoopBattleWeather: campaign weather rules for the mission. Side=" + (GameNetwork.IsServer ? "server" : "client") +
                    " Scene=" + (mission.SceneName ?? "null") +
                    " MissileSpeed=" + rules.MissileSpeed.ToString("0.###", CultureInfo.InvariantCulture) +
                    " MissileRange=" + rules.MissileRange.ToString("0.###", CultureInfo.InvariantCulture) +
                    " FootSpeed=" + rules.FootSpeed.ToString("0.###", CultureInfo.InvariantCulture) +
                    " MountSpeed=" + rules.MountSpeed.ToString("0.###", CultureInfo.InvariantCulture) +
                    " AiShooterError=" + rules.AiShooterError.ToString("0.###", CultureInfo.InvariantCulture) +
                    " Basis={" + basis + "}.");
            }
            catch (Exception ex)
            {
                ModLogger.Info("CoopBattleWeather: missile modifiers were not set. " + ex.GetType().Name + ": " + ex.Message);
            }
        }
    }
}
