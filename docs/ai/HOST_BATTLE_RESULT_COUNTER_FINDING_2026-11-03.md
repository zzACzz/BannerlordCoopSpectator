# Native field result counter discrepancy after village correction09

Status: CAUSE IDENTIFIED; separately user-approved correction10 implemented and
native field/village ordinary-regression checked. Defect-specific native delayed-hit
acceptance remains INCONCLUSIVE. Both isolated10 builds PASS77/49 warnings,0 errors;
full canonical10 PASS27/27. Compiled inactive read-only path checks pass both roles;
old4328 and actual r15 delayed-hit fixture remain rejected. r16 is CLOSED, candidate10
retained. No runtime diagnostics/counter caps/reconciliation or casualty-policy changes.

r17 follow-up CLOSED after two targeted field victories5v7/9v7. Both normal cycles
pass with consistent per-entry counts,OtherRemoved0,Idle/exact restore/one result
consumption and user loot/map. Both delayed-hit checks remain INCONCLUSIVE: zero
single-member post-terminal projectile events on either side. Pooled entry timing
pairs2/1 cannot distinguish individuals. All64 ordinary files unchanged,total65,
latest completed service06B772...AE3A/candidate10 retained,zero roles/no forced stop.
See r17 RESULT/per-cycle counter-summary/closure. User proposes carrying this search
into other battle types/large sieges. Host siege integration is not yet implemented;
the existing16384 detailed-event cap and pooled identity limit large-battle proof.
No further targeted field repeat or new diagnostic/source change is authorized by
the now-completed two-attempt plan. New siege plan requires explicit approval.

## Separate targeted r17 preparation

Subsequent field-01: native5v7 Attacker victory,counts5/7/OtherRemoved0,Idle/exact
restore/one consumption,user-confirmed prisoners/loot/map and64 ordinary files
unchanged. Strict delayed-hit result INCONCLUSIVE. Same host111088/dedicated73228
remain open for second/final attempt. Current completed service9CBC1C...5CCD.
The initial artifact roster gate incorrectly required nominal4 friendlies/all7
individual opponents. Actual roster has3 single archers plus2 pooled entries of2.
Admission corrected to use the individual subset; strict single-NPC event/native
spawn/count/credit checker byte-identical. Friendly variation not causally explained.
Opening identity/digest was observed before combat completion; copies were made
postbattle and explicitly labelled. See r17 field-01 RESULT/artifact-admission-checks;
initial gate retained. No runtime source/build/diagnostic or event changes.

User approved2026-11-03. Fresh preparation on unchanged correction10 passed with45
controlled preimages/all65 saves unchanged, completedBBA4E3...F36E7 predecessor copied,
zero real roles and released shared locks. No new build/runtime diagnostic. Native
manual startup and qualifying delayed hit remain PENDING. See r17 PLAN/PREPARATION.

Original test smal fight has seven distinct one-member opposing archer entries.
The existing strict checker can therefore prove an individual owner using current
native results/logs without adding attacker identity instrumentation. At most2
targeted field attempts are prepared. Leave another opponent alive: existing
TryTrackMaterializedBattleResultScoreHit rejects phases at/after BattleEnded, so
removing the final opponent may prevent the delayed hit from being recorded.
Timing/misses may still prevent reproduction; no-event attempts remain inconclusive.
Strict checker is byte-identical to r16; actual old duplicate stays red and3 actual
r16 results stay inconclusive. No synthetic native green, changed damage or counters.

## Corrected native regression scope, 2026-11-03

The same host102808/dedicated95596, session98d921ae99d04bb39b019d15252ed552,
completed three cycles on clientCE60D7/server38A711:

| Cycle | Native result | Accounting | Lifecycle and aftermath |
|---|---|---|---|
| r16 field-01 | Defender victory,4v7 | Counts4/7,OtherRemoved0; all7 enemies survived | Idle,exact restore,one consumption; user defeat/captivity |
| r16 field-02 | Attacker victory,7v7 | Counts7/7,OtherRemoved0 | Idle,exact restore,one consumption; user prisoners/loot/map |
| r16 village-01 | Attacker victory,Raid28v41 | All17 entries consistent,69 materialized,OtherRemoved0 | Idle,exact restore,one consumption; user prisoners/loot/continued raid |

Neither field result contains positive post-terminal damage. The village result
contains combat/casualty events for pooled entries, but no qualifying one-member
opposing NPC projectile case. CombatEvent has no attacker SpawnInstanceId; casualty
events do. Temporal pairs by pooled EntryId may describe different agents, and must
not be promoted to proof of a delayed projectile from the same removed individual.
The strict checker remains unchanged and reports INCONCLUSIVE for all three runs.
Clean totals demonstrate bounded ordinary regression, not full bug acceptance.

The village fixture was one separate temporary ordinary native byte copy of the
verified retained r15 prebattle service, never a replacement of the user's saved
village slot or an adopted old transition manifest. Native ordinary load and a NEW
current instance/roster/checkpoint were verified. It was removed only after both
roles closed and its original hash was confirmed. All64 original ordinary files
remain unchanged,total65/one current v2 service. Completed serviceBBA4E3...F36E7 and
candidate10 retained. Evidence: r16 RESULT, per-cycle acceptance/results/logs and
closure.json. No performance measurements, release or full all-scenario acceptance.

## Confirmed delayed-projectile sequence and correction

The same one-member NPC archer has exactly one Wounded casualty at mission
112.73125 (original spawn ordinal1), followed by its Arrow/Bow damage16 event at
112.94993 against imperial_recruit variant2, delay0.21868. That recruit's wound has
the same112.94993 time. Its owner is already inactive when the projectile lands.

OnAgentRemoved clears the owner's live instance/index/entry/spawn mapping while
preserving its aggregate result and terminal record. The old
TryGetMaterializedBattleResultEntryByAgent calls the mutating identity refresh;
!hadCachedEntry then requests registration even for an inactive exact-origin agent.
RegisterMaterializedBattleResultEntry increments materialized/active counts and
clears its removed guard. The later arrow therefore re-enrolls its owner. Final
reconciliation fills the resulting missing count into OtherRemoved1. Source and
actual4328 compiled IL confirm this control flow; native full call stacks were
not captured. Existing event chronology identifies the delayed-hit trigger.

Approved production change is48 added lines in Mission/CoopMissionBehaviors.cs:
inactive lookup branches to TryGetHistoricalMaterializedBattleResultEntryByAgent.
It requires the same result mission, resolves exact/synthetic-hideout origin or
an entry cache owned by the identical Agent object, then reads the existing result
entry. It cannot register, clear live mappings, reset terminal state or increment
counts. Thus a reused numeric index cannot be disturbed by an old projectile owner.
The live path and actual spawn/removal enrollment remain unchanged. Captain and
commander queries share the same protection. No second result/lifecycle owner added.

Validation scripts live under verification/host-counter-20261103-10 and r16.
The unchanged actual r15 event/result is rejected for Spawned2/OtherRemoved1.
A fresh native run must retain a positive delayed NPC hit after its terminal event,
one native spawn, counter1/removed1/active0/OtherRemoved0, and normal native aftermath.
A run with no qualifying delayed hit is INCONCLUSIVE for this defect. Ordinary
managed checks/scene acceptance alone do not prove the native ordering corrected.

The original observation/investigation record below is historical. Its unresolved
root-cause/no-authorization statements are superseded by this approved correction.

## Exact evidence

r15 field regression, host110636/dedicated77424, session
6187ce2552ab4acdbcd3053d37f8e4ce, campaignf07ea80cf11f42cb8f6a0854ef8c1498,
instanceed7de9066e684105827ed19ac13aeb0e. Native battle_terrain_n/FieldBattle,
snapshot4v7, patch99,coordinates0.8666667/0.4/direction present. Corrected client09
DA19FB/server4328. Full canonical09 and both isolated builds passed. Village raid
28v41 on the same roles had consistent snapshot/materialization totals69/69.

Field result is a bound non-synthetic Attacker victory. Result hash
EE44C833B2DC851A9D455E1A1A3E52F60E0A74FD38059B2965E8F250CA33F81B.
One defender entry, forest_bandits_raider/Freebooter, has SnapshotCount1,
MaterializedSpawnCount2,RemovedCount2,UnconsciousCount1,OtherRemovedCount1,
KilledCount0,ActiveCount0. Defender totals: snapshot7, materialized counter8,
killed6/unconscious1/active0. Attacker4:0 killed/2 unconscious/2 active.

The captured dedicated log contains exactly ONE exact pre-spawn Mission.SpawnAgent
loadout call for that entry and one exact overlay for AgentIndex0. Bootstrap input
is7 defenders/4 attackers with budget11/no reinforcement waves. There are9 native
removal callbacks, matching6 killed+3 unconscious across both sides. Completion
audit records mission-team DefenderActive0 while materialized-runtime still says1.
Final reconciliation then synthesizes OtherRemoved1 from the missing counter.
These facts do NOT establish an extra physical fighter or a replacement; the
duplicate accounting source is not yet proven. Existing passive logs do not expose
all registration call stacks, so do not claim a complete root cause.

Native scene selection, ready UI, combat, native Idle before exact restore, one
additional result consumption/completion, user-confirmed prisoners/loot/map and
64 protected field-baseline files all passed independently of this finding.
This is bounded scene/lifecycle regression evidence, not exact ledger acceptance.

Evidence: artifacts/runtime/host-village-cycle-r15-20261102/field-regression/
host-roster.json,battle-result.json,acceptance.json,counter-finding.json,
consumed-result-audit.log and private evidence/rgl_log_77424-after-field.txt.
Relevant dedicated lines:37003/37015 bootstrap;37019 single pre-spawn call;
37075 overlay;37954 active-count mismatch;37960 reconciliation;37964 result.

## Source chain and next investigation boundary

Mission/CoopMissionBehaviors.cs:

- RegisterMaterializedBattleResultEntry increments MaterializedSpawnCount/ActiveCount
  after setting the instance/index/entry mapping; it does not itself admit/reject a
  duplicate registration. Callers must establish whether registration is required.
- TryRefreshMaterializedAgentIdentityCache consumers and registration paths around
  lines13551/13949/25847 can update those counters. Inspect exact Agent instance,
  entry identity and callback ordering before changing any path.
- ReconcileMaterializedBattleResultStateWithMission uses
  max(MaterializedSpawnCount,accountedCount), then fills missingCount into
  OtherRemovedCount around27127. It explains the extra final removal, not the
  original excess materialization count.

These tracking/reconciliation methods are shared across land scenarios and may
affect reserve/continuation logic; do not assume harmlessness or field-only scope.
Before a future fix, assess all scenarios and legitimate player replacement/
respawn/index-reuse cases. Do not clamp cumulative counters to SnapshotCount or
weaken readiness merely to make this fixture green. A concrete fix or new native
hot-path diagnostic needs a separately approved plan under AGENTS.md; diagnostics
must remain explicit-only/default-off. Exact physical identity and actual native
calls, not labels or aggregate totals alone, are the investigation authority.
