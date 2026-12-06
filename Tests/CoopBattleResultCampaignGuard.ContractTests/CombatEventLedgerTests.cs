using System;
using System.Linq;
using CoopSpectator.Infrastructure;
using Newtonsoft.Json;
using static CoopSpectator.Infrastructure.CoopBattleResultBridgeFile;

internal static class CombatEventLedgerTests
{
    private static int _assertions;
    internal static void Run()
    {
        DuplicateRemovalAndLateAttacker();
        DistinctSpawnOfTheSameRosterEntry();
        EnvironmentalCasualtyAndLegacyFormat();
        ReserveConservationAndTerminalBound();
        ServiceRemovalAndForeignBattle();
        RecycledEqualActorKeysAndMissionIsolation();
        PhysicalGenerationsRetainOneIndividual();
        ReserveRoutingWithoutMaterialization();
        PreviouslyMaterializedReserveAndLateProjectile();
        LogicalBindingRejectionAndIsolation();
        NewResultConservationAndLegacyTransport();
        CombatHitsRetainIndividualAttackerAcrossTransport();
        Console.WriteLine("Combat event ledger: 12 lifecycle scenarios, " + _assertions + " assertions passed.");
    }

    private static BattleResultEntrySnapshot Entry(string id, int count = 1) => new BattleResultEntrySnapshot
    {
        EntryId = id, SideId = id == "a" ? "Attacker" : "Defender", PartyId = "party-" + id,
        CharacterId = "character-" + id, OriginalCharacterId = "original-" + id,
        SnapshotCount = count
    };

    private static BattleResultCombatEventSnapshot Hit(string attacker = "a", string victim = "v") =>
        new BattleResultCombatEventSnapshot { AttackerEntryId = attacker, VictimEntryId = victim, Damage = 20f };

    private static BattleResultSnapshot Snapshot(string battle = "battle") => new BattleResultSnapshot { BattleInstanceId = battle };

    private static void CombatHitsRetainIndividualAttackerAcrossTransport()
    {
        var ledger = new CoopBattleResultEventLedger("battle", new[] { Entry("a", 2), Entry("v") });
        var killedAttacker = new object();
        var survivor = new object();
        var survivorBefore = new object();
        var survivorAfter = new object();
        var victim = new object();

        ledger.RegisterSpawn(killedAttacker, "a");
        ledger.BindPhysicalActor(survivor, survivorBefore, "a");
        ledger.RegisterSpawn(victim, "v");
        ledger.RecordHit(survivorBefore, victim, 20, Hit(), "Cut", "None");
        ledger.SuspendPhysicalActor(survivorBefore);
        ledger.BindPhysicalActor(survivor, survivorAfter, "a");
        ledger.RecordRemoval(killedAttacker, null, "Killed", 1);
        ledger.RecordHit(killedAttacker, victim, 20, Hit(), "Pierce", "None");
        ledger.RecordHit(survivorAfter, victim, 20, Hit(), "Cut", "None");

        var result = Snapshot();
        ledger.WriteTo(result);
        var received = JsonConvert.DeserializeObject<BattleResultSnapshot>(JsonConvert.SerializeObject(result));
        var hits = received.CombatEvents;
        Assert(hits.Count == 3 && hits.All(hit => hit.AttackerEntryId == "a"),
            "All hits retain the shared roster entry.");
        var casualty = received.CasualtyEvents.Single();
        Assert(hits[1].AttackerSpawnInstanceId == casualty.SpawnInstanceId,
            "A late projectile remains associated with its killed attacker after transport.");
        Assert(!string.IsNullOrEmpty(hits[0].AttackerSpawnInstanceId) &&
            hits[0].AttackerSpawnInstanceId == hits[2].AttackerSpawnInstanceId &&
            hits[0].AttackerSpawnInstanceId != hits[1].AttackerSpawnInstanceId,
            "A surviving fighter keeps one identity across physical replacements, distinct from the killed fighter.");
        var legacy = JsonConvert.DeserializeObject<BattleResultCombatEventSnapshot>("{\"AttackerEntryId\":\"a\"}");
        Assert(legacy.AttackerSpawnInstanceId == null &&
            !JsonConvert.SerializeObject(legacy).Contains("AttackerSpawnInstanceId"),
            "Older hit records retain the absent identity through serialization.");
    }

    private static void DuplicateRemovalAndLateAttacker()
    {
        var a = Entry("a"); var v = Entry("v");
        var ledger = new CoopBattleResultEventLedger("battle", new[] { a, v });
        object attacker = new object(), victim = new object();
        ledger.RegisterSpawn(attacker, "a"); ledger.RegisterSpawn(victim, "v");
        Assert(ledger.RecordRemoval(attacker, null, "Killed", 1), "Attacker removal must be recorded.");
        var hit = Hit();
        ledger.RecordHit(attacker, victim, 20, hit, "Pierce", "None");
        Assert(ledger.RecordRemoval(victim, attacker, "Killed", 2), "A late projectile retains its removed attacker's identity.");
        Assert(!ledger.RecordRemoval(victim, attacker, "Killed", 2), "Duplicate removal must have no effect.");
        var result = Snapshot(); ledger.WriteTo(result);
        Assert(a.KillsInflictedCount == 1 && a.ScoreHitCount == 1 && v.KilledCount == 1 && v.ActiveCount == 0,
            "Each actor and casualty must be counted once.");
        Assert(hit.IsFatal && result.CombatEvents.Count == 1 && result.CasualtyEvents.Count == 2,
            "The actual attributed hit must become fatal once.");
        Assert(result.CasualtyEvents.Select(e => e.CasualtyEventId).Distinct().Count() == 2, "Casualty IDs must be unique.");
        Assert(ReferenceEquals(ledger.Resolve(attacker), a), "Historical identity must survive removal.");
        Assert(!ledger.RecordRemoval(victim, attacker, "Killed", 3), "A sealed result cannot mutate.");
    }

    private static void DistinctSpawnOfTheSameRosterEntry()
    {
        var a = Entry("a"); var v = Entry("v", 2);
        var ledger = new CoopBattleResultEventLedger("battle", new[] { a, v });
        object attacker = new object(), first = new object(), second = new object();
        ledger.RegisterSpawn(attacker, "a"); ledger.RegisterSpawn(first, "v");
        var firstHit = Hit(); ledger.RecordHit(attacker, first, 20, firstHit, "Cut", "None");
        ledger.RecordRemoval(first, null, "Unconscious", 1);
        ledger.RegisterSpawn(second, "v");
        ledger.RecordRemoval(second, attacker, "Killed", 2);
        var result = Snapshot(); ledger.WriteTo(result);
        Assert(!firstHit.IsFatal, "A later spawn's death cannot relabel a previous fighter's hit.");
        Assert(v.MaterializedSpawnCount == 2 && v.RemovedCount == 2 && v.UnconsciousCount == 1 && v.KilledCount == 1,
            "Same-entry reinforcements must conserve distinct fighters.");
        Assert(result.CasualtyEvents.Select(e => e.SpawnInstanceId).Distinct().Count() == 2, "Spawn instances must differ.");
    }

    private static void EnvironmentalCasualtyAndLegacyFormat()
    {
        var v = Entry("v"); var ledger = new CoopBattleResultEventLedger("battle", new[] { v });
        object victim = new object(); ledger.RegisterSpawn(victim, "v");
        ledger.RecordHit(null, victim, 30, null, "Blunt", "None");
        ledger.RecordRemoval(victim, null, "Killed", 2);
        var result = Snapshot(); ledger.WriteTo(result);
        Assert(result.CombatEventCaptureComplete && result.CombatEvents.Count == 0 &&
            result.CasualtyEvents.Single().AttackerEntryId == null && v.DamageTaken == 30,
            "Environmental damage has no invented attacker or XP event.");
        var copy = JsonConvert.DeserializeObject<BattleResultSnapshot>(JsonConvert.SerializeObject(result));
        Assert(copy.CombatEventCaptureComplete && copy.CasualtyEvents.Count == 1, "Capture completeness must survive transport.");
        Assert(!JsonConvert.DeserializeObject<BattleResultSnapshot>("{}").CombatEventCaptureComplete,
            "Legacy land results must keep their existing fallback behavior.");
    }

    private static void ReserveConservationAndTerminalBound()
    {
        var a = Entry("a"); var v = Entry("v", 3);
        var ledger = new CoopBattleResultEventLedger("battle", new[] { a, v }, 1);
        object attacker = new object(), victim = new object();
        ledger.RegisterSpawn(attacker, "a"); ledger.RegisterSpawn(victim, "v");
        Throws(() => ledger.RegisterSpawn(attacker, "a"), "Registering the same actor twice must fail.");
        Throws(() => ledger.RegisterSpawn(new object(), "a"), "An extra protected fighter must not be invented.");
        ledger.RecordHit(attacker, victim, float.NaN, Hit(), "Cut", "None");
        Assert(v.HitsTakenCount == 0, "Nonfinite damage must not contaminate results.");
        ledger.RecordHit(attacker, victim, 20, Hit(), "Cut", "None");
        ledger.RecordHit(attacker, victim, 20, Hit(), "Cut", "None");
        Assert(ledger.DroppedCombatEventCount == 1 && v.MaterializedSpawnCount == 1,
            "The event bound must be explicit and reserves must stay unspawned.");
        Throws(() => ledger.WriteTo(Snapshot()), "A truncated event capture cannot claim an exact result.");
    }

    private static void ServiceRemovalAndForeignBattle()
    {
        var v = Entry("v"); var ledger = new CoopBattleResultEventLedger("battle", new[] { v });
        object victim = new object(); ledger.RegisterSpawn(victim, "v");
        Throws(() => ledger.RecordRemoval(victim, null, "Deleted", 1), "Service removal cannot become a casualty.");
        Assert(v.ActiveCount == 1 && v.RemovedCount == 0, "Rejected removal must leave the ledger untouched.");
        Throws(() => ledger.WriteTo(Snapshot("foreign")), "Foreign battle publication must fail.");
        Assert(!ledger.RecordRemoval(new object(), null, "Killed", 2), "Foreign actors are not enrolled implicitly.");
    }

    private sealed class RecycledIndex
    {
        public override bool Equals(object other) => other is RecycledIndex;
        public override int GetHashCode() => 7;
    }

    private static void RecycledEqualActorKeysAndMissionIsolation()
    {
        var v = Entry("v", 2); var ledger = new CoopBattleResultEventLedger("battle", new[] { v });
        var first = new RecycledIndex(); var second = new RecycledIndex();
        ledger.RegisterSpawn(first, "v"); ledger.RecordRemoval(first, null, "Killed", 1);
        ledger.RegisterSpawn(second, "v"); ledger.RecordRemoval(second, null, "Unconscious", 2);
        var result = Snapshot(); ledger.WriteTo(result);
        Assert(result.CasualtyEvents.Count == 2 && v.RemovedCount == 2, "Equal/recycled index keys must retain distinct object identity.");
        var next = new CoopBattleResultEventLedger("next", new[] { Entry("v") });
        Assert(next.Resolve(first) == null, "Another mission cannot inherit previous actors.");
        Throws(() => next.RegisterSpawn(new object(), "foreign"), "Unknown roster entries must be rejected.");
    }

    private static void PhysicalGenerationsRetainOneIndividual()
    {
        var a = Entry("a"); var v = Entry("v");
        var ledger = new CoopBattleResultEventLedger("battle", new[] { a, v });
        object identity = new object(), first = new object(), second = new object(), third = new object(), attacker = new object();
        ledger.RegisterSpawn(attacker, "a");
        ledger.BindPhysicalActor(identity, first, "v");
        Throws(() => ledger.BindPhysicalActor(identity, second, "v"), "Two physical actors cannot concurrently represent one individual.");
        Assert(ledger.SuspendPhysicalActor(first) && !ledger.SuspendPhysicalActor(first), "Service suspension is idempotent.");
        ledger.RecordHit(attacker, first, 20, Hit(), "Cut", "None");
        Assert(!ledger.RecordRemoval(first, attacker, "Killed", 1) && v.DamageTaken == 0 && v.ActiveCount == 1,
            "Suspended physical victims cannot create damage or casualties, but remain protected survivors.");
        ledger.BindPhysicalActor(identity, second, "v");
        Assert(!ledger.SuspendPhysicalActor(first), "Old generation cannot suspend its replacement.");
        Assert(ReferenceEquals(ledger.Resolve(first), v) && ReferenceEquals(ledger.Resolve(second), v), "Both physical generations retain exact logical identity.");
        ledger.SuspendPhysicalActor(second); ledger.BindPhysicalActor(identity, third, "v");
        Assert(v.MaterializedSpawnCount == 1 && v.ActiveCount == 1 && v.RemovedCount == 0, "Three physical generations count as one individual.");
        ledger.RecordHit(attacker, second, 20, Hit(), "Pierce", "None");
        var hit = Hit(); ledger.RecordHit(attacker, third, 20, hit, "Cut", "None");
        Assert(v.HitsTakenCount == 1 && v.DamageTaken == 20, "Only the current physical victim accepts hits.");
        Assert(ledger.RecordRemoval(third, attacker, "Killed", 2) && !ledger.RecordRemoval(first, attacker, "Killed", 2), "Only one terminal outcome is recorded across generations.");
        Throws(() => ledger.BindPhysicalActor(identity, new object(), "v"), "Terminal individuals cannot respawn.");
        var result = Snapshot(); ledger.WriteTo(result);
        Assert(result.CasualtyEvents.Count == 1 && result.CombatEvents.Single().IsFatal && v.KilledCount == 1, "Replacement produces one casualty and one attributed fatal hit.");
    }

    private static void ReserveRoutingWithoutMaterialization()
    {
        var v = Entry("v", 3); v.SnapshotWoundedCount = 1;
        var ledger = new CoopBattleResultEventLedger("battle", new[] { v });
        object first = new object(), second = new object();
        Assert(ledger.RecordRoutedReserve(first, "v") && !ledger.RecordRoutedReserve(first, "v"), "A never-spawned reserve routes exactly once.");
        Assert(v.MaterializedSpawnCount == 0 && v.ActiveCount == 0 && v.RemovedCount == 1 && v.RoutedCount == 1 && v.UnmaterializedRoutedCount == 1,
            "Reserve routing does not invent physical materialization or an active agent.");
        Throws(() => ledger.BindPhysicalActor(first, new object(), "v"), "A routed reserve cannot later materialize.");
        Assert(ledger.Resolve(first) == null && !ledger.RecordRemoval(first, null, "Killed", 1), "A logical reserve is not a physical attacker or casualty actor.");
        ledger.RecordRoutedReserve(second, "v");
        Throws(() => ledger.RecordRoutedReserve(new object(), "v"), "Reserve outcomes cannot exceed healthy protected count.");
        Throws(() => ledger.RegisterSpawn(new object(), "v"), "Reserve routing consumes its protected individual, not a new spawn allowance.");
        var result = Snapshot(); ledger.WriteTo(result);
        Assert(result.CombatEvents.Count == 0 && result.CasualtyEvents.Count == 0 && result.CombatEventCaptureComplete, "Reserve routes create no combat, casualty or fallback XP events.");
        Assert(!ledger.RecordRoutedReserve(new object(), "v"), "Sealed results reject additional reserve routing.");
    }

    private static void PreviouslyMaterializedReserveAndLateProjectile()
    {
        var a = Entry("a"); var v = Entry("v", 2);
        var ledger = new CoopBattleResultEventLedger("battle", new[] { a, v });
        object origin = new object(), oldAttacker = new object(), newAttacker = new object(), victim = new object(), reserve = new object();
        ledger.BindPhysicalActor(origin, oldAttacker, "a");
        ledger.SuspendPhysicalActor(oldAttacker); ledger.BindPhysicalActor(origin, newAttacker, "a");
        ledger.SuspendPhysicalActor(newAttacker);
        Assert(ledger.RecordRoutedReserve(origin, "a"), "A previously materialized individual can retreat while in reserve.");
        Assert(a.MaterializedSpawnCount == 1 && a.RoutedCount == 1 && a.UnmaterializedRoutedCount == 0 && a.ActiveCount == 0, "A materialized reserve never becomes an unmaterialized route.");
        ledger.RegisterSpawn(victim, "v"); ledger.RecordRoutedReserve(reserve, "v");
        var hit = Hit(); ledger.RecordHit(oldAttacker, victim, 20, hit, "Pierce", "None");
        ledger.RecordRemoval(victim, oldAttacker, "Killed", 2);
        Assert(a.ScoreHitCount == 1 && a.KillsInflictedCount == 1 && hit.IsFatal, "Late projectile from an obsolete routed attacker retains attribution.");
        var result = Snapshot(); ledger.WriteTo(result);
        Assert(v.MaterializedSpawnCount == 1 && v.UnmaterializedRoutedCount == 1 && v.RemovedCount == 2 && result.CasualtyEvents.Count == 1,
            "Mixed physical casualty and never-materialized route conserve distinct individuals.");
    }

    private static void LogicalBindingRejectionAndIsolation()
    {
        var a = Entry("a", 2); var v = Entry("v", 2);
        var ledger = new CoopBattleResultEventLedger("battle", new[] { a, v });
        object identity = new RecycledIndex(), otherIdentity = new RecycledIndex(), physical = new RecycledIndex(), replacement = new RecycledIndex();
        ledger.BindPhysicalActor(identity, physical, "v"); ledger.SuspendPhysicalActor(physical);
        Throws(() => ledger.BindPhysicalActor(identity, replacement, "a"), "Logical identity cannot change roster entry on re-materialization.");
        Throws(() => ledger.BindPhysicalActor(identity, physical, "v"), "The same physical object cannot be reused as a new generation.");
        Throws(() => ledger.RecordRoutedReserve(identity, "a"), "Logical reserve cannot change its entry.");
        Throws(() => ledger.RecordRoutedReserve(physical, "a"), "Physical aliases cannot impersonate distinct logical reserves.");
        Throws(() => ledger.BindPhysicalActor(physical, replacement, "v"), "Physical aliases cannot become distinct logical identities.");
        Throws(() => ledger.BindPhysicalActor(otherIdentity, identity, "v"), "Another logical identity cannot be stolen as a physical actor.");
        Throws(() => ledger.BindPhysicalActor(null, replacement, "v"), "Missing logical identity rejected.");
        Throws(() => ledger.BindPhysicalActor(identity, null, "v"), "Missing physical actor rejected.");
        Throws(() => ledger.RecordRoutedReserve(null, "v"), "Missing reserve identity rejected.");
        Throws(() => ledger.RecordRoutedReserve(otherIdentity, "foreign"), "Foreign reserve entry rejected.");
        Assert(v.MaterializedSpawnCount == 1 && v.ActiveCount == 1 && a.MaterializedSpawnCount == 0 && a.RoutedCount == 0,
            "Rejected identity transitions do not mutate accounting.");
        ledger.BindPhysicalActor(identity, replacement, "v");
        ledger.RecordRoutedReserve(otherIdentity, "v");
        Assert(v.MaterializedSpawnCount == 1 && v.UnmaterializedRoutedCount == 1 && v.ActiveCount == 1, "Equal logical keys remain distinct by reference.");
        var next = new CoopBattleResultEventLedger("next", new[] { Entry("v") });
        Assert(next.Resolve(replacement) == null && !next.SuspendPhysicalActor(replacement), "Physical generations do not leak into a later mission.");
        var result = Snapshot(); ledger.WriteTo(result);
        Assert(!ledger.SuspendPhysicalActor(replacement), "Sealed survivor cannot be suspended.");
        Throws(() => ledger.BindPhysicalActor(identity, new object(), "v"), "Sealed result cannot acquire a new physical actor.");
    }

    private static void NewResultConservationAndLegacyTransport()
    {
        var v = Entry("v", 4); var ledger = new CoopBattleResultEventLedger("battle", new[] { v });
        object survivor = new object(), wounded = new object();
        ledger.RegisterSpawn(survivor, "v"); ledger.RegisterSpawn(wounded, "v");
        ledger.RecordRemoval(wounded, null, "Unconscious", 1);
        ledger.RecordRoutedReserve(new object(), "v");
        var result = Snapshot(); ledger.WriteTo(result);
        var copy = JsonConvert.DeserializeObject<BattleResultSnapshot>(JsonConvert.SerializeObject(result));
        var entry = copy.Entries.Single();
        Assert(entry.UnmaterializedRoutedCount == 1 && entry.RoutedCount == 1 && entry.MaterializedSpawnCount == 2 && entry.ActiveCount == 1,
            "The additive reserve subset survives result serialization.");
        Assert(ExactCasualtyLedgerMath.ResolveEffectiveParticipantCount(entry.ActiveCount, entry.KilledCount, entry.UnconsciousCount, entry.RoutedCount, entry.OtherRemovedCount) == 3 &&
            ExactCasualtyLedgerMath.ResolveEffectiveSurvivorCount(entry.ActiveCount, entry.UnconsciousCount, entry.RoutedCount) == 3,
            "Unchanged actual host aftermath math includes routed reserves as participants and survivors exactly once.");
        Assert(JsonConvert.DeserializeObject<BattleResultEntrySnapshot>("{\"RoutedCount\":2,\"MaterializedSpawnCount\":2,\"RemovedCount\":2}").UnmaterializedRoutedCount == 0,
            "Historical physical-only results default the new subset to zero.");
        foreach (string corruption in new[] { "over-capacity", "negative-reserve", "reserve-exceeds-routes", "broken-conservation", "negative-outcome", "unclassified-outcome" })
        {
            var protectedEntry = Entry("v"); var invalid = new CoopBattleResultEventLedger("battle", new[] { protectedEntry });
            invalid.RecordRoutedReserve(new object(), "v");
            if (corruption == "over-capacity") { protectedEntry.UnmaterializedRoutedCount = 2; protectedEntry.RoutedCount = 2; protectedEntry.RemovedCount = 2; }
            if (corruption == "negative-reserve") protectedEntry.UnmaterializedRoutedCount = -1;
            if (corruption == "reserve-exceeds-routes") { protectedEntry.UnmaterializedRoutedCount = 1; protectedEntry.RoutedCount = 0; }
            if (corruption == "broken-conservation") protectedEntry.ActiveCount = 1;
            if (corruption == "negative-outcome") { protectedEntry.KilledCount = -1; protectedEntry.UnconsciousCount = 1; }
            if (corruption == "unclassified-outcome") protectedEntry.OtherRemovedCount = 1;
            Throws(() => invalid.WriteTo(Snapshot()), "Publication rejects " + corruption + ".");
        }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        _assertions++;
    }

    private static void Throws(Action action, string message)
    {
        try { action(); } catch (InvalidOperationException) { _assertions++; return; }
        throw new InvalidOperationException(message);
    }
}
