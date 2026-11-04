using System;
using System.Collections.Generic;
using System.Linq;

namespace CoopSpectator.Infrastructure
{
    // Detached campaign data only. Preparing both sides must succeed before the
    // caller invokes any stock campaign siege-state mutation.
    internal readonly struct CoopHostSiegeEngine
    {
        internal readonly string TypeId;
        internal readonly int Index;
        internal readonly float Health, MaxHealth;
        internal CoopHostSiegeEngine(string typeId, int index, float health, float maxHealth)
        { TypeId = typeId; Index = index; Health = health; MaxHealth = maxHealth; }
    }

    internal static class CoopHostSiegeContract
    {
        internal const string WithDeployment = "SiegeMissionWithDeployment";
        internal const string NoDeployment = "SiegeMissionNoDeployment";

        internal static bool IsSupportedOpening(bool siegeAssault, bool sallyOut,
            bool reliefAttack, string shell) => siegeAssault && !sallyOut && !reliefAttack &&
            (shell == WithDeployment || shell == NoDeployment);

        internal static bool SameWalls(IReadOnlyList<float> first, IReadOnlyList<float> second)
        {
            if (first == null || second == null || first.Count != second.Count || first.Count > 64)
                return false;
            for (int i = 0; i < first.Count; i++)
                if (!Finite(first[i]) || !Finite(second[i]) || first[i] < 0 || first[i] > 1 ||
                    second[i] < 0 || second[i] > 1 || Math.Abs(first[i] - second[i]) > 0.0001f)
                    return false;
            return true;
        }

        internal static bool TryPlanEngineSide(IReadOnlyList<CoopHostSiegeEngine> captured,
            IReadOnlyList<CoopHostSiegeEngine> current, IReadOnlyList<CoopHostSiegeEngine> result,
            out float[] health, out string reason)
        {
            health = null; reason = "engine-set-invalid";
            if (!Valid(captured) || !Valid(current) || !Valid(result) ||
                captured.Count != current.Count || captured.Count != result.Count)
                return false;
            var before = captured.ToDictionary(engine => engine.Index);
            var after = result.ToDictionary(engine => engine.Index);
            var planned = new float[current.Count];
            for (int i = 0; i < current.Count; i++)
            {
                CoopHostSiegeEngine live = current[i];
                if (!before.TryGetValue(live.Index, out CoopHostSiegeEngine initial) ||
                    !after.TryGetValue(live.Index, out CoopHostSiegeEngine final) ||
                    !string.Equals(initial.TypeId, live.TypeId, StringComparison.Ordinal) ||
                    !string.Equals(final.TypeId, live.TypeId, StringComparison.Ordinal))
                { reason = "engine-identity-mismatch"; return false; }
                float tolerance = Math.Max(0.01f, live.MaxHealth * 0.0001f);
                if (Math.Abs(initial.MaxHealth - live.MaxHealth) > tolerance ||
                    Math.Abs(final.MaxHealth - live.MaxHealth) > tolerance ||
                    Math.Abs(initial.Health - live.Health) > tolerance || initial.Health <= 0)
                { reason = "campaign-engine-state-changed"; return false; }
                planned[i] = Math.Max(0, Math.Min(live.MaxHealth, final.Health));
            }
            health = planned; reason = "validated"; return true;
        }

        internal static bool ShouldAdvanceSiegeState(bool playerAttacker, bool attackerWon,
            bool retreat, string capturedState, string currentState) => playerAttacker &&
            attackerWon && !retreat && capturedState == "OnTheWalls" && currentState == capturedState;

        private static bool Valid(IReadOnlyList<CoopHostSiegeEngine> source)
        {
            if (source == null || source.Count > 128) return false;
            var indices = new HashSet<int>();
            foreach (CoopHostSiegeEngine engine in source)
                if (string.IsNullOrWhiteSpace(engine.TypeId) || engine.TypeId.Length > 256 ||
                    engine.TypeId.Any(char.IsControl) || engine.Index < 0 || engine.Index > 1023 ||
                    !indices.Add(engine.Index) || !Finite(engine.MaxHealth) || engine.MaxHealth <= 0 ||
                    !Finite(engine.Health) || engine.Health < 0 ||
                    engine.Health > engine.MaxHealth + Math.Max(0.01f, engine.MaxHealth * 0.0001f))
                    return false;
            return true;
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
