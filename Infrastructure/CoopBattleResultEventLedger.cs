using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using static CoopSpectator.Infrastructure.CoopBattleResultBridgeFile;

namespace CoopSpectator.Infrastructure
{
    // One mission owns these records. A logical individual may have successive
    // physical actors during native deployment. Old actors retain attribution,
    // but only the current actor may receive damage or a physical removal.
    internal sealed class CoopBattleResultEventLedger
    {
        private sealed class ActorComparer : IEqualityComparer<object>
        {
            public new bool Equals(object x, object y) => ReferenceEquals(x, y);
            public int GetHashCode(object value) => RuntimeHelpers.GetHashCode(value);
        }

        private sealed class Spawn
        {
            internal string Id;
            internal BattleResultEntrySnapshot Entry;
            internal object CurrentActor;
            internal bool Materialized;
            internal bool Removed;
            internal string DamageType;
            internal string WeaponFlags;
        }

        private sealed class Hit
        {
            internal Spawn Attacker;
            internal Spawn Victim;
            internal BattleResultCombatEventSnapshot Event;
        }

        private readonly string _battleInstance;
        private readonly Dictionary<string, BattleResultEntrySnapshot> _entries;
        private readonly Dictionary<object, Spawn> _actors = new Dictionary<object, Spawn>(new ActorComparer());
        private readonly Dictionary<object, Spawn> _identities = new Dictionary<object, Spawn>(new ActorComparer());
        private readonly List<Hit> _hits = new List<Hit>();
        private readonly List<BattleResultCasualtyEventSnapshot> _casualties = new List<BattleResultCasualtyEventSnapshot>();
        private readonly int _maxHits;
        private long _ordinal;
        private bool _sealed;
        internal int DroppedCombatEventCount { get; private set; }

        internal CoopBattleResultEventLedger(string battleInstance,
            IEnumerable<BattleResultEntrySnapshot> entries, int maxHits = 16384)
        {
            if (string.IsNullOrWhiteSpace(battleInstance) || maxHits < 1)
                throw new ArgumentException("A result ledger requires a battle instance and a positive hit bound.");
            _battleInstance = battleInstance;
            _maxHits = maxHits;
            _entries = new Dictionary<string, BattleResultEntrySnapshot>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in entries ?? throw new ArgumentNullException(nameof(entries)))
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.EntryId) ||
                    entry.SnapshotCount < entry.SnapshotWoundedCount || entry.SnapshotWoundedCount < 0 ||
                    entry.MaterializedSpawnCount != 0 || entry.ActiveCount != 0 || entry.RemovedCount != 0 ||
                    entry.KilledCount != 0 || entry.UnconsciousCount != 0 || entry.RoutedCount != 0 ||
                    entry.UnmaterializedRoutedCount != 0 || entry.OtherRemovedCount != 0)
                    throw new ArgumentException("The ledger requires fresh protected roster entries.");
                _entries.Add(entry.EntryId, entry);
            }
        }

        internal BattleResultEntrySnapshot Resolve(object actor) =>
            actor != null && _actors.TryGetValue(actor, out var spawn) ? spawn.Entry : null;

        internal void RegisterSpawn(object actor, string entryId) => BindPhysicalActor(actor, actor, entryId);

        internal void BindPhysicalActor(object identity, object actor, string entryId)
        {
            if (_sealed || identity == null || actor == null || _actors.ContainsKey(actor) ||
                (_identities.ContainsKey(actor) && !ReferenceEquals(actor, identity)) ||
                !_entries.TryGetValue(entryId ?? string.Empty, out var entry))
                throw new InvalidOperationException("The physical actor has no unused protected binding.");
            if (_identities.TryGetValue(identity, out var spawn))
            {
                if (!ReferenceEquals(spawn.Entry, entry) || spawn.Removed || spawn.CurrentActor != null || !spawn.Materialized)
                    throw new InvalidOperationException("Only the same suspended living individual can acquire a new physical actor.");
            }
            else
            {
                spawn = CreateIndividual(identity, entry, true);
                entry.MaterializedSpawnCount++;
                entry.ActiveCount++;
            }
            spawn.CurrentActor = actor;
            _actors.Add(actor, spawn);
        }

        // Alive means a protected survivor, including an individual moved back
        // into reserve. Service fades do not change the campaign outcome counts.
        internal bool SuspendPhysicalActor(object actor)
        {
            if (_sealed || actor == null || !_actors.TryGetValue(actor, out var spawn) ||
                spawn.Removed || !ReferenceEquals(spawn.CurrentActor, actor)) return false;
            spawn.CurrentActor = null;
            return true;
        }

        internal bool RecordRoutedReserve(object identity, string entryId)
        {
            if (_sealed) return false;
            if (identity == null || !_entries.TryGetValue(entryId ?? string.Empty, out var entry))
                throw new InvalidOperationException("The routed reserve has no protected identity.");
            if (_identities.TryGetValue(identity, out var spawn))
            {
                if (!ReferenceEquals(spawn.Entry, entry))
                    throw new InvalidOperationException("A reserve cannot change its protected roster entry.");
                if (spawn.Removed) return false;
            }
            else spawn = CreateIndividual(identity, entry, false);
            if (!spawn.Materialized) entry.UnmaterializedRoutedCount++;
            RecordTerminalOutcome(spawn, null, "Routed", 0);
            return true;
        }

        private Spawn CreateIndividual(object identity, BattleResultEntrySnapshot entry, bool materialized)
        {
            if (_actors.ContainsKey(identity) ||
                (long)entry.MaterializedSpawnCount + entry.UnmaterializedRoutedCount >= entry.SnapshotCount - entry.SnapshotWoundedCount)
                throw new InvalidOperationException("The individual exceeds the protected healthy roster or reuses a physical alias.");
            var spawn = new Spawn
            {
                Id = _battleInstance + "|" + entry.EntryId + "|" + (++_ordinal).ToString(CultureInfo.InvariantCulture),
                Entry = entry, Materialized = materialized
            };
            _identities.Add(identity, spawn);
            return spawn;
        }

        internal void RecordHit(object attacker, object victim, float damage,
            BattleResultCombatEventSnapshot combatEvent, string damageType, string weaponFlags)
        {
            if (_sealed || float.IsNaN(damage) || float.IsInfinity(damage) || damage <= 0.01f ||
                victim == null || !_actors.TryGetValue(victim, out var victimSpawn) || victimSpawn.Removed ||
                !ReferenceEquals(victimSpawn.CurrentActor, victim))
                return;
            Spawn attackerSpawn = null;
            if (attacker != null) _actors.TryGetValue(attacker, out attackerSpawn);
            if (combatEvent != null && (attackerSpawn == null ||
                combatEvent.AttackerEntryId != attackerSpawn.Entry.EntryId ||
                combatEvent.VictimEntryId != victimSpawn.Entry.EntryId))
                throw new InvalidOperationException("The combat event does not match its exact actors.");

            victimSpawn.Entry.HitsTakenCount++;
            victimSpawn.Entry.DamageTaken += damage;
            victimSpawn.DamageType = damageType;
            victimSpawn.WeaponFlags = weaponFlags;
            if (attackerSpawn == null) return;
            attackerSpawn.Entry.ScoreHitCount++;
            attackerSpawn.Entry.DamageDealt += damage;
            if (combatEvent == null) return;
            if (_hits.Count >= _maxHits)
            {
                DroppedCombatEventCount++;
                return;
            }
            _hits.Add(new Hit { Attacker = attackerSpawn, Victim = victimSpawn, Event = combatEvent });
        }

        internal bool RecordRemoval(object actor, object attacker, string outcome, float missionTime)
        {
            if (_sealed || actor == null || !_actors.TryGetValue(actor, out var spawn) || spawn.Removed ||
                !ReferenceEquals(spawn.CurrentActor, actor))
                return false;
            if (outcome != "Killed" && outcome != "Unconscious" && outcome != "Routed")
                throw new InvalidOperationException("A service removal is not a protected combat outcome.");
            Spawn attackerSpawn = null;
            if (attacker != null) _actors.TryGetValue(attacker, out attackerSpawn);
            RecordTerminalOutcome(spawn, attackerSpawn, outcome, missionTime);
            return true;
        }

        private void RecordTerminalOutcome(Spawn spawn, Spawn attackerSpawn, string outcome, float missionTime)
        {
            spawn.Removed = true;
            spawn.CurrentActor = null;
            var entry = spawn.Entry;
            if (spawn.Materialized) entry.ActiveCount--;
            entry.RemovedCount++;
            if (outcome == "Killed") entry.KilledCount++;
            else if (outcome == "Unconscious") entry.UnconsciousCount++;
            else entry.RoutedCount++;

            if (attackerSpawn != null)
            {
                if (outcome == "Killed") { attackerSpawn.Entry.KillsInflictedCount++; attackerSpawn.Entry.FatalHitCount++; }
                else if (outcome == "Unconscious") attackerSpawn.Entry.UnconsciousInflictedCount++;
                else attackerSpawn.Entry.RoutedInflictedCount++;
            }
            if (outcome != "Routed")
            {
                _casualties.Add(new BattleResultCasualtyEventSnapshot
                {
                    CasualtyEventId = spawn.Id + "|terminal", SpawnInstanceId = spawn.Id,
                    Outcome = outcome == "Killed" ? "Killed" : "Wounded",
                    VictimEntryId = entry.EntryId, VictimSideId = entry.SideId, VictimPartyId = entry.PartyId,
                    VictimCharacterId = entry.CharacterId, VictimOriginalCharacterId = entry.OriginalCharacterId,
                    VictimHeroId = entry.HeroId, VictimIsHero = entry.IsHero,
                    AttackerEntryId = attackerSpawn?.Entry.EntryId, AttackerPartyId = attackerSpawn?.Entry.PartyId,
                    DamageType = spawn.DamageType, WeaponFlags = spawn.WeaponFlags, MissionTime = missionTime
                });
                for (int i = _hits.Count - 1; i >= 0; i--)
                {
                    var hit = _hits[i];
                    if (ReferenceEquals(hit.Victim, spawn) && attackerSpawn != null &&
                        ReferenceEquals(hit.Attacker, attackerSpawn) && !hit.Event.IsFatal)
                    {
                        hit.Event.IsFatal = outcome == "Killed";
                        break;
                    }
                }
            }
        }

        internal void WriteTo(BattleResultSnapshot result)
        {
            if (result == null || result.BattleInstanceId != _battleInstance)
                throw new InvalidOperationException("The result belongs to a different battle.");
            if (DroppedCombatEventCount != 0)
                throw new InvalidOperationException("An incomplete combat-event capture cannot publish an exact result.");
            foreach (var entry in _entries.Values)
                if (entry.ActiveCount < 0 || entry.RemovedCount < 0 || entry.KilledCount < 0 ||
                    entry.UnconsciousCount < 0 || entry.RoutedCount < 0 || entry.OtherRemovedCount != 0 ||
                    entry.MaterializedSpawnCount < 0 || entry.UnmaterializedRoutedCount < 0 ||
                    entry.UnmaterializedRoutedCount > entry.RoutedCount ||
                    (long)entry.ActiveCount + entry.RemovedCount != (long)entry.MaterializedSpawnCount + entry.UnmaterializedRoutedCount ||
                    (long)entry.MaterializedSpawnCount + entry.UnmaterializedRoutedCount > entry.SnapshotCount - entry.SnapshotWoundedCount ||
                    (long)entry.KilledCount + entry.UnconsciousCount + entry.RoutedCount != entry.RemovedCount)
                    throw new InvalidOperationException("Protected combat accounting is not conserved.");
            result.Entries = _entries.Values.ToList();
            foreach (Hit hit in _hits)
                hit.Event.AttackerSpawnInstanceId = hit.Attacker.Id;
            result.CombatEvents = _hits.Select(hit => hit.Event).ToList();
            result.CasualtyEvents = _casualties.ToList();
            result.DroppedCombatEventCount = DroppedCombatEventCount;
            result.CombatEventCaptureComplete = true;
            _sealed = true;
        }
    }
}
