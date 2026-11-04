using System;
using CoopSpectator.Infrastructure;

internal static class HostSiegeContractTests
{
    private static int _assertions;
    internal static void Run()
    {
        Check(CoopHostSiegeContract.IsSupportedOpening(true, false, false, "SiegeMissionWithDeployment"));
        Check(CoopHostSiegeContract.IsSupportedOpening(true, false, false, "SiegeMissionNoDeployment"));
        Check(!CoopHostSiegeContract.IsSupportedOpening(false, false, false, "SiegeMissionWithDeployment"));
        Check(!CoopHostSiegeContract.IsSupportedOpening(true, true, false, "SiegeMissionWithDeployment"));
        Check(!CoopHostSiegeContract.IsSupportedOpening(true, false, true, "SiegeMissionWithDeployment"));
        Check(!CoopHostSiegeContract.IsSupportedOpening(true, false, false, "SiegeLordsHallFightMission"));
        Check(CoopHostSiegeContract.SameWalls(new[] { 0f, 0.5f, 1f }, new[] { 0f, 0.5f, 1f }));
        foreach (float invalid in new[] { float.NaN, float.PositiveInfinity, -0.01f, 1.01f })
            Check(!CoopHostSiegeContract.SameWalls(new[] { invalid }, new[] { invalid }));
        Check(!CoopHostSiegeContract.SameWalls(null, Array.Empty<float>()));
        Check(!CoopHostSiegeContract.SameWalls(new[] { 1f }, new[] { 0.9f }));
        Check(!CoopHostSiegeContract.SameWalls(new[] { 1f }, Array.Empty<float>()));

        var initial = new[] { E("trebuchet", 0, 150), E("tower", 3, 200) };
        var reorderedResult = new[] { E("tower", 3, 0), E("trebuchet", 0, 55) };
        Check(CoopHostSiegeContract.TryPlanEngineSide(initial, initial, reorderedResult, out float[] health, out _));
        Check(health.Length == 2 && health[0] == 55 && health[1] == 0);
        Check(initial[0].Health == 150 && initial[1].Health == 200); // Planning never mutates the campaign input.
        Check(CoopHostSiegeContract.TryPlanEngineSide(Array.Empty<CoopHostSiegeEngine>(),
            Array.Empty<CoopHostSiegeEngine>(), Array.Empty<CoopHostSiegeEngine>(), out health, out _));
        Check(health.Length == 0);
        Reject(initial, initial, new[] { E("trebuchet", 0, 55) });
        Reject(initial, initial, new[] { E("trebuchet", 0, 55), E("tower", 0, 0) });
        Reject(initial, initial, new[] { E("catapult", 0, 55), E("tower", 3, 0) });
        Reject(initial, initial, new[] { E("trebuchet", 0, 55), E("tower", 4, 0) });
        Reject(initial, new[] { E("trebuchet", 0, 149), E("tower", 3, 200) }, reorderedResult);
        Reject(initial, initial, new[] { E("trebuchet", 0, 55, 201), E("tower", 3, 0) });
        foreach (float invalid in new[] { float.NaN, float.PositiveInfinity, -1f, 201f })
            Reject(initial, initial, new[] { E("trebuchet", 0, invalid), E("tower", 3, 0) });
        Reject(initial, initial, new[] { E("trebuchet", -1, 0), E("tower", 3, 0) });
        Reject(initial, initial, new[] { E("bad\nengine", 0, 0), E("tower", 3, 0) });
        Reject(null, initial, reorderedResult);
        Reject(initial, null, reorderedResult);
        Reject(initial, initial, null);

        // Every side/outcome/retreat combination: only the stock player-attacker
        // win advances OnTheWalls once; a changed stage cannot advance again.
        for (int mask = 0; mask < 8; mask++)
        {
            bool playerAttacker = (mask & 1) != 0, attackerWon = (mask & 2) != 0, retreat = (mask & 4) != 0;
            Check(CoopHostSiegeContract.ShouldAdvanceSiegeState(playerAttacker, attackerWon, retreat,
                "OnTheWalls", "OnTheWalls") == (playerAttacker && attackerWon && !retreat));
            Check(!CoopHostSiegeContract.ShouldAdvanceSiegeState(playerAttacker, attackerWon, retreat,
                "OnTheWalls", "InTheLordsHall"));
        }
        Check(!CoopHostSiegeContract.ShouldAdvanceSiegeState(true, true, false, null, null));
        Console.WriteLine("Host siege detached-state contract: " + _assertions + " assertions passed.");
    }

    private static CoopHostSiegeEngine E(string type, int index, float hp, float max = 200) =>
        new CoopHostSiegeEngine(type, index, hp, max);
    private static void Reject(CoopHostSiegeEngine[] initial, CoopHostSiegeEngine[] live, CoopHostSiegeEngine[] result)
    {
        Check(!CoopHostSiegeContract.TryPlanEngineSide(initial, live, result, out float[] plan, out _));
        Check(plan == null); // No partial first-engine plan escapes after a later mismatch.
    }
    private static void Check(bool value) { _assertions++; if (!value) throw new InvalidOperationException("Host siege contract assertion " + _assertions); }
}
