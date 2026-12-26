using System;

namespace CoopSpectator.Infrastructure
{
    /// <summary>
    /// Перемикачі debug-режимів через змінні оточення (щоб не засмічувати логи в нормальному режимі).
    /// COOP_DEBUG_TEXTS=1 — reflection dump GameTextManager + before/after валідація ключа.
    /// COOP_DEBUG_DEDICATED_STDIO=1 — редірект stdout/stderr дочірнього процесу дедиката у файл.
    /// </summary>
    public static class CoopDebugConfig
    {
        private const string EnvVerboseDiagnostics = "COOPSPECTATOR_VERBOSE_DIAGNOSTICS";
        private const string EnvDebugTexts = "COOP_DEBUG_TEXTS";
        private const string EnvDebugDedicatedStdio = "COOP_DEBUG_DEDICATED_STDIO";
        private const string EnvOrderOfBattleDiagnostics = "COOPSPECTATOR_OOB_DIAGNOSTICS";
        private const string EnvFieldBattleBoundaryDiagnostics = "COOPSPECTATOR_FIELD_BOUNDARY_DIAGNOSTICS";
        private const string EnvVillageBattleBoundaryDiagnostics = "COOPSPECTATOR_VILLAGE_BOUNDARY_DIAGNOSTICS";
        private const string EnvPossessionDiagnostics = "COOPSPECTATOR_POSSESSION_DIAGNOSTICS";
        private const string EnvMoraleDiagnostics = "COOPSPECTATOR_MORALE_DIAGNOSTICS";
        private const string EnvCombatModelDiagnostics = "COOPSPECTATOR_COMBAT_MODEL_DIAGNOSTICS";
        private const string EnvHideoutBossChoreographyDiagnostics =
            "COOPSPECTATOR_HIDEOUT_BOSS_CHOREOGRAPHY_DIAGNOSTICS";
        private const double SharedDebugOverrideCacheSeconds = 1.0d;
        private const string SharedPossessionDiagnosticsKey = "possession";
        private const string SharedMoraleDiagnosticsKey = "morale";
        private const string SharedNavalMoraleTraceKey = "naval_morale";
        private const string EnvNavalMoraleTrace = "COOPSPECTATOR_NAVAL_MORALE_TRACE";
        private const string SharedNavalHelmTraceKey = "naval_helm";
        private const string EnvNavalHelmTrace = "COOPSPECTATOR_NAVAL_HELM_TRACE";
        private const string SharedWeatherTraceKey = "weather";
        private const string EnvWeatherTrace = "COOPSPECTATOR_WEATHER_TRACE";
        private const string SharedNavalWavesTraceKey = "naval_waves";
        private const string EnvNavalWavesTrace = "COOPSPECTATOR_NAVAL_WAVES_TRACE";
        private const string SharedFlatSeaKey = "flat_sea";
        private const string EnvFlatSea = "COOPSPECTATOR_FLAT_SEA";
        private const string SharedWaveClockFollowKey = "wave_clock_follow";
        private const string EnvWaveClockFollow = "COOPSPECTATOR_WAVE_CLOCK_FOLLOW";
        private const string SharedWaveClockOwnKey = "wave_clock_own";
        private const string EnvWaveClockOwn = "COOPSPECTATOR_WAVE_CLOCK_OWN";
        private const string SharedSeaFloorRaysKey = "sea_floor_rays";
        private const string EnvSeaFloorRays = "COOPSPECTATOR_SEA_FLOOR_RAYS";
        private static bool? _possessionDiagnosticsRuntimeOverride;
        private static bool? _moraleDiagnosticsRuntimeOverride;
        private static bool? _sharedPossessionDiagnosticsOverride;
        private static bool? _sharedMoraleDiagnosticsOverride;
        private static bool? _sharedNavalMoraleTraceOverride;
        private static bool? _sharedNavalHelmTraceOverride;
        private static bool? _sharedWeatherTraceOverride;
        private static bool? _sharedNavalWavesTraceOverride;
        private static bool? _sharedFlatSeaOverride;
        private static bool? _sharedWaveClockFollowOverride;
        private static bool? _sharedWaveClockOwnOverride;
        private static bool? _sharedSeaFloorRaysOverride;
        private static DateTime _sharedDebugOverrideCacheExpiresUtc = DateTime.MinValue;
        private static readonly object SharedDebugOverrideLock = new object();

        /// <summary>Увімкнути reflection dump API GameTextManager та двофазну валідацію ключа (BeforeLoad/AfterLoad).</summary>
        public static bool VerboseDiagnostics => GetEnvBool(EnvVerboseDiagnostics);

        public static bool DebugTexts =>
            VerboseDiagnostics && GetEnvBool(EnvDebugTexts);

        /// <summary>Увімкнути збір stdout/stderr процесу Dedicated Helper у файл (dedicated_stdout.log).</summary>
        public static bool DebugDedicatedStdio =>
            VerboseDiagnostics && GetEnvBool(EnvDebugDedicatedStdio);

        /// <summary>Enable focused Order of Battle formation/count diagnostics.</summary>
        public static bool OrderOfBattleDiagnostics =>
            VerboseDiagnostics && GetEnvBool(EnvOrderOfBattleDiagnostics);

        /// <summary>Enable focused, deduplicated exact field-battle deployment-boundary diagnostics.</summary>
        public static bool FieldBattleBoundaryDiagnostics =>
            VerboseDiagnostics && GetEnvBool(EnvFieldBattleBoundaryDiagnostics);

        /// <summary>Enable focused, deduplicated village-battle deployment-boundary diagnostics.</summary>
        public static bool VillageBattleBoundaryDiagnostics =>
            VerboseDiagnostics && GetEnvBool(EnvVillageBattleBoundaryDiagnostics);

        /// <summary>Enable focused possession/corpse/controlled-agent diagnostics.</summary>
        public static bool PossessionDiagnostics =>
            VerboseDiagnostics &&
            (_possessionDiagnosticsRuntimeOverride ??
             GetSharedPossessionDiagnosticsOverride() ??
             GetEnvBool(EnvPossessionDiagnostics));

        /// <summary>Enable focused exact-siege morale, panic, and retreat diagnostics.</summary>
        public static bool MoraleDiagnostics =>
            VerboseDiagnostics &&
            (_moraleDiagnosticsRuntimeOverride ??
             GetSharedMoraleDiagnosticsOverride() ??
             GetEnvBool(EnvMoraleDiagnostics));

        /// <summary>
        /// Detailed trace of crew morale in fleet battles (a line per ship every 5 s and a
        /// line per casualty). Off by default. Unlike the other focused switches it needs
        /// no verbose mode: it is read on the server about once a second, and it is meant
        /// to be flipped for one tuning run with the line naval_morale=1 in the shared
        /// override file.
        /// </summary>
        public static bool NavalMoraleTrace
        {
            get
            {
                RefreshSharedDebugOverrideCacheIfNeeded();
                return _sharedNavalMoraleTraceOverride ?? GetEnvBool(EnvNavalMoraleTrace);
            }
        }

        /// <summary>
        /// Trace of the helm in fleet battles: who holds it and why a player is or is not
        /// offered it (a line per ship at battle start, then every 2 s for the ship each
        /// player stands on, on the server and on the client). Off by default; flipped for
        /// one run with the line naval_helm=1 in the shared override file.
        /// </summary>
        public static bool NavalHelmTrace
        {
            get
            {
                RefreshSharedDebugOverrideCacheIfNeeded();
                return _sharedNavalHelmTraceOverride ?? GetEnvBool(EnvNavalHelmTrace);
            }
        }

        /// <summary>
        /// Weather facts of the host's campaign battle scene: one line per battle with the
        /// rain, snow and fog the scene reports next to what the mission record asked for.
        /// Off by default; flipped for one run with the line weather=1 in the shared
        /// override file.
        /// </summary>
        public static bool WeatherTrace
        {
            get
            {
                RefreshSharedDebugOverrideCacheIfNeeded();
                return _sharedWeatherTraceOverride ?? GetEnvBool(EnvWeatherTrace);
            }
        }

        /// <summary>
        /// Diagnostics of the sea's waves (CoopSeaWaveProbe, CoopServerSeaWaves.Trace): the
        /// client and the dedicated server write the sea's strength, wind, wave clock and the
        /// water level at three fixed points five times a second, and the server writes the
        /// sea under one ship of each side every 5 s. Read only. Off by default; flipped for
        /// one run with the line naval_waves=1 in the shared override file.
        /// </summary>
        public static bool NavalWavesTrace
        {
            get
            {
                RefreshSharedDebugOverrideCacheIfNeeded();
                return _sharedNavalWavesTraceOverride ?? GetEnvBool(EnvNavalWavesTrace);
            }
        }

        /// <summary>
        /// Turns the dedicated server's waves off (CoopServerSeaWaves): the server's sea is flat
        /// again and ships do not rock. The waves are on by default and written into the
        /// engine's memory; this is the way out if they ever crash a server. Line flat_sea=1
        /// in the shared override file. Read at the start of a sea mission.
        /// </summary>
        public static bool FlatSea
        {
            get
            {
                RefreshSharedDebugOverrideCacheIfNeeded();
                return _sharedFlatSeaOverride ?? GetEnvBool(EnvFlatSea);
            }
        }

        /// <summary>
        /// TEST switch of the dedicated server, for checking the wave clock of a second player
        /// on one machine: the server's sea follows nobody's clock and the server tells its
        /// sea clock to every player, the host included, so the host's client moves its waves
        /// to the server's clock exactly as another player's client does (CoopClientSeaClock).
        /// Line wave_clock_follow=1 in the shared override file of the server's machine.
        /// </summary>
        public static bool WaveClockFollow
        {
            get
            {
                RefreshSharedDebugOverrideCacheIfNeeded();
                return _sharedWaveClockFollowOverride ?? GetEnvBool(EnvWaveClockFollow);
            }
        }

        /// <summary>
        /// Keeps the game client's own wave clock (CoopClientSeaClock): the client ignores the
        /// server's sea clock and does not rewrite the four bytes of the game's code in memory
        /// that move its waves to it. Ships then sit out of step with the waves for a player
        /// who is not the host. The way out if moving the waves ever harms a game. Line
        /// wave_clock_own=1 in the shared override file. Read at the server's first clock
        /// message of a sea mission.
        /// </summary>
        public static bool WaveClockOwn
        {
            get
            {
                RefreshSharedDebugOverrideCacheIfNeeded();
                return _sharedWaveClockOwnOverride ?? GetEnvBool(EnvWaveClockOwn);
            }
        }

        /// <summary>
        /// Dedicated server, sea missions: leaves the scene's sea floor visible to the ground
        /// query of fighters, as the game made it (CoopSeaFloorGuard does nothing). With the
        /// floor visible a fighter's formation place can be anchored to that stretched sheet and
        /// end up millions of kilometres away, which ends the server process. The way out if
        /// hiding the floor ever harms a battle. Line sea_floor_rays=1 in the shared override
        /// file. Read at the start of a sea mission.
        /// </summary>
        public static bool SeaFloorRays
        {
            get
            {
                RefreshSharedDebugOverrideCacheIfNeeded();
                return _sharedSeaFloorRaysOverride ?? GetEnvBool(EnvSeaFloorRays);
            }
        }

        /// <summary>Enable per-agent combat-model damage and projectile samples.</summary>
        public static bool CombatModelDiagnostics =>
            VerboseDiagnostics && GetEnvBool(EnvCombatModelDiagnostics);

        /// <summary>Enable focused, bounded hideout boss choreography state snapshots.</summary>
        public static bool HideoutBossChoreographyDiagnostics =>
            VerboseDiagnostics && GetEnvBool(EnvHideoutBossChoreographyDiagnostics);

        public static void SetPossessionDiagnosticsRuntimeOverride(bool? enabled)
        {
            _possessionDiagnosticsRuntimeOverride = enabled;
            SetSharedDebugOverride(SharedPossessionDiagnosticsKey, enabled);
        }

        public static string GetPossessionDiagnosticsStatus()
        {
            string runtimeState =
                _possessionDiagnosticsRuntimeOverride.HasValue
                    ? (_possessionDiagnosticsRuntimeOverride.Value ? "runtime-on" : "runtime-off")
                    : "runtime-inherit-env";
            string sharedState = FormatSharedOverrideState(GetSharedPossessionDiagnosticsOverride());
            return "PossessionDiagnostics=" + (PossessionDiagnostics ? "ON" : "OFF") + " (" + runtimeState + ", " + sharedState + ")";
        }

        public static void SetMoraleDiagnosticsRuntimeOverride(bool? enabled)
        {
            _moraleDiagnosticsRuntimeOverride = enabled;
            SetSharedDebugOverride(SharedMoraleDiagnosticsKey, enabled);
        }

        public static string GetMoraleDiagnosticsStatus()
        {
            string runtimeState =
                _moraleDiagnosticsRuntimeOverride.HasValue
                    ? (_moraleDiagnosticsRuntimeOverride.Value ? "runtime-on" : "runtime-off")
                    : "runtime-inherit-env";
            string sharedState = FormatSharedOverrideState(GetSharedMoraleDiagnosticsOverride());
            return "MoraleDiagnostics=" + (MoraleDiagnostics ? "ON" : "OFF") + " (" + runtimeState + ", " + sharedState + ")";
        }

        private static bool? GetSharedPossessionDiagnosticsOverride()
        {
            RefreshSharedDebugOverrideCacheIfNeeded();
            return _sharedPossessionDiagnosticsOverride;
        }

        private static bool? GetSharedMoraleDiagnosticsOverride()
        {
            RefreshSharedDebugOverrideCacheIfNeeded();
            return _sharedMoraleDiagnosticsOverride;
        }

        private static string FormatSharedOverrideState(bool? value)
        {
            if (!value.HasValue)
                return "shared-inherit-env";

            return value.Value ? "shared-on" : "shared-off";
        }

        private static void RefreshSharedDebugOverrideCacheIfNeeded()
        {
            DateTime nowUtc = DateTime.UtcNow;
            if (_sharedDebugOverrideCacheExpiresUtc > nowUtc)
                return;

            lock (SharedDebugOverrideLock)
            {
                if (_sharedDebugOverrideCacheExpiresUtc > nowUtc)
                    return;

                _sharedPossessionDiagnosticsOverride = null;
                _sharedMoraleDiagnosticsOverride = null;
                _sharedNavalMoraleTraceOverride = null;
                _sharedNavalHelmTraceOverride = null;
                _sharedWeatherTraceOverride = null;
                _sharedNavalWavesTraceOverride = null;
                _sharedFlatSeaOverride = null;
                _sharedWaveClockFollowOverride = null;
                _sharedWaveClockOwnOverride = null;
                _sharedSeaFloorRaysOverride = null;
                try
                {
                    string path = GetSharedDebugOverridePath();
                    if (System.IO.File.Exists(path))
                    {
                        string[] lines = System.IO.File.ReadAllLines(path);
                        for (int i = 0; i < lines.Length; i++)
                        {
                            string line = lines[i]?.Trim();
                            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#", StringComparison.Ordinal))
                                continue;

                            int separatorIndex = line.IndexOf('=');
                            if (separatorIndex <= 0)
                                continue;

                            string key = line.Substring(0, separatorIndex).Trim();
                            string value = line.Substring(separatorIndex + 1).Trim();
                            bool? parsedValue = ParseBoolOverride(value);
                            if (!parsedValue.HasValue)
                                continue;

                            if (string.Equals(key, SharedPossessionDiagnosticsKey, StringComparison.OrdinalIgnoreCase))
                                _sharedPossessionDiagnosticsOverride = parsedValue.Value;
                            else if (string.Equals(key, SharedMoraleDiagnosticsKey, StringComparison.OrdinalIgnoreCase))
                                _sharedMoraleDiagnosticsOverride = parsedValue.Value;
                            else if (string.Equals(key, SharedNavalMoraleTraceKey, StringComparison.OrdinalIgnoreCase))
                                _sharedNavalMoraleTraceOverride = parsedValue.Value;
                            else if (string.Equals(key, SharedNavalHelmTraceKey, StringComparison.OrdinalIgnoreCase))
                                _sharedNavalHelmTraceOverride = parsedValue.Value;
                            else if (string.Equals(key, SharedWeatherTraceKey, StringComparison.OrdinalIgnoreCase))
                                _sharedWeatherTraceOverride = parsedValue.Value;
                            else if (string.Equals(key, SharedNavalWavesTraceKey, StringComparison.OrdinalIgnoreCase))
                                _sharedNavalWavesTraceOverride = parsedValue.Value;
                            else if (string.Equals(key, SharedFlatSeaKey, StringComparison.OrdinalIgnoreCase))
                                _sharedFlatSeaOverride = parsedValue.Value;
                            else if (string.Equals(key, SharedWaveClockFollowKey, StringComparison.OrdinalIgnoreCase))
                                _sharedWaveClockFollowOverride = parsedValue.Value;
                            else if (string.Equals(key, SharedWaveClockOwnKey, StringComparison.OrdinalIgnoreCase))
                                _sharedWaveClockOwnOverride = parsedValue.Value;
                            else if (string.Equals(key, SharedSeaFloorRaysKey, StringComparison.OrdinalIgnoreCase))
                                _sharedSeaFloorRaysOverride = parsedValue.Value;
                        }
                    }
                }
                catch
                {
                    _sharedPossessionDiagnosticsOverride = null;
                    _sharedMoraleDiagnosticsOverride = null;
                    _sharedNavalMoraleTraceOverride = null;
                    _sharedNavalHelmTraceOverride = null;
                    _sharedWeatherTraceOverride = null;
                    _sharedNavalWavesTraceOverride = null;
                    _sharedFlatSeaOverride = null;
                    _sharedWaveClockFollowOverride = null;
                    _sharedWaveClockOwnOverride = null;
                    _sharedSeaFloorRaysOverride = null;
                }
                finally
                {
                    _sharedDebugOverrideCacheExpiresUtc = nowUtc.AddSeconds(SharedDebugOverrideCacheSeconds);
                }
            }
        }

        private static void SetSharedDebugOverride(string key, bool? enabled)
        {
            lock (SharedDebugOverrideLock)
            {
                try
                {
                    var overrides = new System.Collections.Generic.Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
                    string path = GetSharedDebugOverridePath();
                    if (System.IO.File.Exists(path))
                    {
                        string[] lines = System.IO.File.ReadAllLines(path);
                        for (int i = 0; i < lines.Length; i++)
                        {
                            string line = lines[i]?.Trim();
                            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#", StringComparison.Ordinal))
                                continue;

                            int separatorIndex = line.IndexOf('=');
                            if (separatorIndex <= 0)
                                continue;

                            bool? parsedValue = ParseBoolOverride(line.Substring(separatorIndex + 1).Trim());
                            if (parsedValue.HasValue)
                                overrides[line.Substring(0, separatorIndex).Trim()] = parsedValue.Value;
                        }
                    }

                    if (enabled.HasValue)
                        overrides[key] = enabled.Value;
                    else
                        overrides.Remove(key);

                    string directory = System.IO.Path.GetDirectoryName(path);
                    if (!string.IsNullOrWhiteSpace(directory))
                        System.IO.Directory.CreateDirectory(directory);

                    if (overrides.Count == 0)
                    {
                        if (System.IO.File.Exists(path))
                            System.IO.File.Delete(path);
                    }
                    else
                    {
                        var lines = new System.Collections.Generic.List<string>();
                        foreach (System.Collections.Generic.KeyValuePair<string, bool> pair in overrides)
                            lines.Add(pair.Key + "=" + (pair.Value ? "1" : "0"));
                        System.IO.File.WriteAllLines(path, lines.ToArray());
                    }

                    _sharedDebugOverrideCacheExpiresUtc = DateTime.MinValue;
                }
                catch
                {
                    _sharedDebugOverrideCacheExpiresUtc = DateTime.MinValue;
                }
            }
        }

        private static bool? ParseBoolOverride(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            string normalized = value.Trim();
            if ("1".Equals(normalized, StringComparison.OrdinalIgnoreCase) ||
                "true".Equals(normalized, StringComparison.OrdinalIgnoreCase) ||
                "yes".Equals(normalized, StringComparison.OrdinalIgnoreCase) ||
                "on".Equals(normalized, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if ("0".Equals(normalized, StringComparison.OrdinalIgnoreCase) ||
                "false".Equals(normalized, StringComparison.OrdinalIgnoreCase) ||
                "no".Equals(normalized, StringComparison.OrdinalIgnoreCase) ||
                "off".Equals(normalized, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return null;
        }

        private static string GetSharedDebugOverridePath()
        {
            string root = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            if (string.IsNullOrWhiteSpace(root))
                root = System.IO.Path.GetTempPath();

            return System.IO.Path.Combine(
                root,
                "Mount and Blade II Bannerlord",
                "CoopSpectator",
                "debug_overrides.txt");
        }

        private static bool GetEnvBool(string name)
        {
            try
            {
                string v = Environment.GetEnvironmentVariable(name);
                return "1".Equals(v?.Trim(), StringComparison.OrdinalIgnoreCase)
                    || "true".Equals(v?.Trim(), StringComparison.OrdinalIgnoreCase)
                    || "yes".Equals(v?.Trim(), StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }
    }
}
