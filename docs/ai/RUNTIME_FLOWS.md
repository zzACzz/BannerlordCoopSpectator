# Runtime Flows

Fixed standard siege context correction12/source-verified2026-11-03: the existing
guarded city-scene selection returns BEFORE GetMapPatchAtPosition, leaving index-1,
coords0/0 and IsFixedSiegeScene=true. Payload uses that same flag to avoid field
direction resolution. This corrects actual r18 rejection with patch100; no guard
relaxation. Field/relief and prior village/hideout/ambush/hall branches retained.
Build/contracts pass; exact native repeat is prepared as r19, not yet accepted.

Host siege source-verified2026-11-03/integration11: typed standard on-walls siege
opener -> detached initializer/shell/wall/engine capture -> existing protected
checkpoint/unload/owned join -> native Idle -> exact restored campaign -> both-side
engine plan -> stock SiegeEvent state setter -> existing encounter result/journal.
Only stock player-attacker victory advances the unchanged on-walls stage. No host
takeover for hall/ambush/sally/relief; siege native/multi-stage proof remains pending.
See HOST_CAMPAIGN_BATTLE_PARTICIPATION.md and verification11 RESULT for boundaries.

Approved correction10: when a projectile/captain/commander query names an inactive
agent, result lookup reads same-mission historical identity and the existing entry
without refreshing live index maps or registering a spawn. The active path remains.
This preserves a delayed arrow after its owner's terminal event without clearing
that removal or displacing a new agent that reused the index. Both builds/27
canonical projects/compiled purity gates pass; r16 native ordering acceptance pending.

r15 follow-up: ordinary reload in the same host/dedicated -> fresh field snapshot
with correct patch99/direction -> own join -> user combat/victory -> actual native
Idle -> exact current checkpoint restore ->1 additional consumption -> user-confirmed
loot/map passed.2 total completions. This admits scene/lifecycle behavior only;
separate field result-counter finding is open. See the counter note and r15 field proof.

r14 native village boundary is REJECTED: pre-open initializer overrides only the
scene AFTER TryBuildCampaignSceneSelectionContextSafe falls back to field patch95.
The resulting empire_village_004/VillageBattle context fails exact village
materialization, so mission join succeeds while interactive readiness stays Loading.
Approved correction09 now resolves the exact pre-open scene before selecting the
complete scene context; readiness/equipment validation is unchanged. Both builds/
all27 canonical projects pass. r15 native village raid passed coherent capture,
interactive combat/attacker victory, native Idle/exact restore, once-only aftermath
and continued raiding. Other64 saves unchanged; roles stay open for the pending
current-candidate field regression. See r14 FIX_PLAN/RESULT and r15 RESULT/acceptance.
Native connected pre-battle failure recovery did restore the exact
checkpoint without an outcome, completed it and durably abandoned the failed instance.

Host participation, source-verified 2026-11-02: opt-in field/village pre-open ->
fresh owned checkpoint -> campaign unload -> apply native mission options -> stock
UpdateCustomGameDataOnLobby -> native owned StartMission -> bound readiness -> native
login -> exact server selection -> one join -> authoritative result -> all issued
requests settled -> owned mission/network closed -> public Logout -> native Idle
acknowledged -> exact checkpoint restored -> native aftermath once. Failure uses
durable abandoned-instance rejection before ordinary result audit is released.
r11 proves two native Logout/Idle acknowledgements, same-PID failure returns and
fresh second login. It isolated stale advertised Map despite correct physical
scene. r12 then confirms the stock listing refresh, exact own join and two complete
base field victories in the same host/dedicated processes, including player
knockout, native Logout/Idle, checkpoint reuse and once-only aftermath/map return.
The user confirmed the second loot/map sequence. Other scenarios and broader
failure outcomes remain open; r12 is now closed with verified cleanup. Schema2
checkpoint flow now resolves the stable serialized native-world key before files/
unload, retains runtime result identity and verifies schema/key in native metadata
on exact resume. Source/contracts and native r13 ordinary reload/reuse pass with
fresh journal identities, two full field cycles and no old replay. Roles remain
open at r13 acceptance; consult exact current identities before cleanup. See the
[canonical host flow and remaining gates](HOST_CAMPAIGN_BATTLE_PARTICIPATION.md).

Current b34/r102 candidate (installed for r103 verification): canonical module admission -> current
ready scene -> validated public water shader flag -> once-only stock wake setup.
At common owned map release, after actor retirement but before layer removal:
exact initialized-scene lease consumes retirement -> ClearRuntimeGPUMemory(true)
-> DeleteWaterWakeRenderer (only if view clear succeeds, as stock) -> existing layer
finalization/scene clear -> lease reset. No battle-kind branch, tick or focus veto.
Full Scene.ClearAll already destroys the wake after entities; the new public pair
also clears/rebinds assigned flowmap material slot7 while entities still exist,
matching stock MapScreen.ClearGPUMemory. This is a lifecycle correction candidate,
not proof that r100's after-VillageBattle dark water is solved. Previously installed b32
had correct initial/reload water and failed after-battle water; older no-wake
current-flow notes below describe historical b28, not current b32/b34.

b27 late water creation flow is REJECTED/removed after r95: scene/view ready ->
five ready frames -> CheckResources -> wake allocation still led to Native31C296
null read. Current production map flow has no explicit wake creation/extra Scene.Tick.
Stock Had-only restoration is distinct; Had0 in both working SP and faulty MP
does not provide a correct first-allocation guard. Water contract remains open.

b26 rendered Naval alias startup: before first UI root -> once-only eligible role
admission -> validate all official primary material names with bounded XML reader
-> stock LoadVirtualTextureTileset(alias) -> resolve each existing template ->
read its own diffuse texture -> stock SetTexture with that unchanged texture.
Native binding selection is recalculated before any replica/portrait uses the
source templates. Success consumes the process gate; failure does not. No tick,
focus or battle-transition hook is added. r90 observed497/497 refreshes; actual
visual acceptance is separate in r91.

Shared-module launch candidate: running campaign root -> explicit/sibling/Steam
library dedicated discovery -> exact-source validation + exclusive server lock ->
prepare links, rename existing base/legacy-hideout copies outside Modules ->
verify links -> ordinary owned dedicated Start -> release preparation lock.
Missing/foreign/busy/permission failures stop before process launch; preparation
exceptions restore current transaction originals. See SHARED_SERVER_MODULES.md.

Auto-battle candidate: host Send troops -> native map simulation scoreboard owner
-> prepared display-only CAS1 inside CMN12 -> dedicated map peers -> detached
SPScoreboard. Only native host UI advances the simulation. Live progress/final
result replace values in place; host closes it -> explicit menu/aftermath update
releases replica. Settings suspend, lifetime/freshness/reload/reconnect revoke.
Native scenario acceptance pending; see CAMPAIGN_AUTO_BATTLE_WINDOW.md.

b292 settlement hover candidate: current native prepared overlay source -> opaque
settlementui token in CMN11 publication -> independent client hover -> leased
dedicated/host admission -> current owner/source revalidation -> isolated native
property/hero/string provider -> tooltip6 response to that peer -> stock detached
tooltip presentation. Source replacement/hidden/menu/save/session/modal transitions
revoke interests. No host action or hover forwarding. Native hover acceptance
pending; b290 top-panel layout/popup fix accepted by user.

2026-10-27 native-ended close candidate: an exact published result and host applied
journal acknowledgement still precede EndBattle. If native combat has already set
MissionEnded while the mission remains Continuing, the adapter dispatches the
owned lobby Ending path; the listed manager would reject that state. Native UDP
UnloadMission and observed teardown still precede StartMap. Save reload uses the
same scoped close helper under separate abandonment admission. See
CAMPAIGN_MISSION_NATIVE_ENDED_CLOSE.md for proof/remaining native gates.

Settlement panel candidate b289: active host native SettlementMenuOverlayVM ->
bounded CMN10/protocol69/bridge64 menu -> detached client stock SettlementOverlay.
Prepared portraits use the mission-owned unregistered resource pool. A null panel
or menu release revokes it; conversation/modal visibility follows existing menu
suspension. No campaign actions are forwarded; panel hover payloads remain open.

Current aftermath runtime and manual validation sequence:
[2026-10-25 handoff](HANDOFF_2026-10-25_AFTERMATH.md). Older staged/pending version
notes below are historical; installed b274 uses65/60/5/10/CAF2.

b253 client source wiring: native inventory hover command -> detached local row
token -> current Loot disclosure check -> existing peer interest -> matching full
card -> local ItemMenu. Local hero/mode overrides persist across host publications.
Hover exit/modal/close revoke interest; the ordinary map presenter hides without
clearing inventory requests. Native command argument conversion is not yet verified.

2026-10-24 source inspection flow: compact Loot window/item/hero/mode/usage/offset
interest -> current published tree admission -> existing per-peer leased relay ->
owner-thread live row/hero resolution -> isolated card generation/revalidation ->
typed CAF2 response through existing sequence/chunk admission. Client hover producer
and card consumer remain unconnected. Closing/replacing the screen or removing the
item/hero revokes target admission. This is source/test evidence, not a live run.

Aftermath candidate: final battle result applied -> host opens native Loot-mode
PartyState -> automatic intent permits the replica map -> fresh anchored map
snapshot plus prisoner presentation -> Loot InventoryState replaces it atomically
with a new owner token -> closing inventory returns to ordinary live map/menu.
Intermediate siege/hideout stages retain existing follow-up gates. Freshness,
conversation, session change and teardown revoke the fullscreen presentation.
See [source evidence and open native gates](CAMPAIGN_MAP_AFTERMATH_SCREENS.md).

Siege overlay source integration (2026-10-23): protocol52/bridge47/catalog10 and
CMN7 now carry detached siege overlay values inside the atomic campaign menu.
Publisher captures only a present siege-mode menu outside conversation; capture
failure, departure or enclosing-menu close removes the overlay. Existing bridge,
server menu clone and atomic interface transport preserve it. Rendering remains
pending. b196 both isolated builds and the complete map-contract executable passed;
installed b19451/46/10 is unchanged. See CODE_MAP's siege audit for canonical detail.

Siege-tent catalog source candidate (2026-10-23): protocol51/bridge46/catalog10
carries a required canonical SiegeTentPresentation string through full host state,
host catalog, binary catalog, cloning/delta comparison and dynamic projection.
Tent=4 excludes actor tuples and settlement entities; empty data is allowed only
for non-tent kinds. b191 now captures disclosed prepared camp tents, publishes None
on failure and renders owned tent/flag geometry; appearance-key changes replace it.
Native siege acceptance remains open. Installed b187 remains
50/45/9 and must not be mixed with this source candidate.

## Map-party animation transport candidate (2026-10-23)

Host map publication captures at most64 disclosed native party pose tuples per
cycle, bound to the current session/publication/catalog. Bridge44 carries the
atomic batch; the server admits it only with matching fresh host state and its
catalog/dynamic stores, then translates revisions into protocol49 network values.
Individual CPE1 messages go only to synchronized current-catalog peers. Client
receipt admission rejects hidden bodies, stale revisions, replay and active
dialogue, and expires receipts. Mission dialogues publish an empty map-pose batch.
No render consumer is connected yet; this is not native animation acceptance.
See CODE_MAP's map-party animation section for evidence and capacity limitations.

Later same-day source now has an owner-screen exact-actor consumer. Protocol50/
bridge45 transports CMP2 with the campaign clock scale. Each mounted tuple is
resource-validated before mutation; matching actions use rate correction, not
per-sample phase seeks. Hidden/expired sources release the override. Native visual
and pause/accelerated-time behavior still require runtime acceptance; the earlier
no-consumer statement describes the preceding b182 stage only.

2026-10-22 bottom-bar candidate: existing host MapBarVM -> bounded detached copy
with source identity recheck -> snapshot MapBar -> revision-bound CMB1 encoded
MapBarPresentation in required bridge40 -> server snapshot parse. Null means
explicit removal, including capture failure/dialogue. Protocol45 carries menu and
bar together in CMI1 on the reliable menu-chunk channel. Hash/revision-checked
completion replaces both client values; resets clear both. Ordinary value changes
finish in-flight sends before the latest payload; closure/identity change preempts.
Client source binds stock MapBar only with fresh host state, ready scene and no
dialogue/local modal; teardown releases resources. Native visual acceptance,
hints and live slow-transfer/rejoin verification remain open.
See [implementation status](CODE_MAP.md#native-bottom-bar-implementation-boundary-2026-10-22-research).

2026-10-17 world-battle markers: host prepared/current disclosure -> bounded
whole list -> required bridge field -> server content-change revision -> reliable
server chunks -> hash/revision-bound client assembly -> atomic list replacement.
A newly admitted revision revokes the preceding display until complete; an empty
list clears. Client display also requires map-state receipt within two seconds,
ready scene/camera and no active replicated dialogue. Mission teardown resets
the assembler and releases the owned movie/VM. New synchronized peers receive
the latest server list. Current source projects after the frame's final camera
update, including visibility checks on early-return paths. Native rendering,
slow multi-chunk transport under frequent updates and late-join parity remain
acceptance gates, not consequences of passing pure tests. See
[canonical details](CODE_MAP.md#world-battle-marker-native-boundary-2026-10-17-research).

Standalone companion-dialogue source candidate: successful map write -> exact
OpenNew postfix before scene loading -> campaign/session/mission lease -> live
native MissionConversationVM text/HUD -> existing server-only atomic dialogue
channel. Loading publishes nothing; capture failure/close clears dialogue, and
unsupported mission/reset revokes the anchor. No lifecycle/battle intent changes.
Bounded mission scene/actor descriptors and separate framed poses now reach the
owned renderer (protocol33/bridge28/tableau2/pose2). Native verification remains open; see
[source flow and gates](CAMPAIGN_MAP_MISSION_DIALOGUE.md).

Dialogue HUD candidate: admitted host VM -> visibility-gated detached HUD ->
required bridge schema 26 field -> protocol 31 atomic text/tableau/HUD chunks ->
existing latest-revision/modal admission -> read-only stock conversation bindings.
Close removes the whole presentation; native gates remain open. See
[format and evidence](CAMPAIGN_MAP_CONVERSATION_HUD.md).

Replica lifetime candidate: server map opening binds a scoped lobby tick guard;
native WaitingFirstPlayers proceeds, map Playing cannot expire as a battle,
and explicit Ending continues through stock UDP teardown. See
[timeout dump and validation gates](CAMPAIGN_MAP_LOBBY_LIFETIME.md).

Replica input candidate: an owned map/dialogue Escape release queues one next-frame
stock menu dispatch. Local menu/options/inquiry ownership defers dialogue
reconstruction while retaining the newest host revision. The map client explicitly
wires the stock options event subscriber; its same-screen active layer blocks
dialogue rebuilding after the escape menu closes. Local close allows that
revision (including host dialogue close) to apply. See
[input flow and verification boundaries](CAMPAIGN_MAP_ESCAPE_INPUT.md).

Movement-target source candidate (29/24/8): ready campaign map/publication ->
native target selection/live disclosure/frame/clock capture -> bounded ordered
state recipe -> server admission after catalog/dynamic updates -> existing state
message -> fresh receipt/revision readiness -> client disclosure -> owned decals
and same-target hover suppression. New empty state clears; stale/dialogue/lost
input hides; scene release removes owned entities. Native acceptance is pending.
See [implementation and test boundary](CAMPAIGN_MAP_MOVEMENT_TARGETS.md).

Tooltip source path: menu launcher Prepare -> exact child Attach -> run binding;
host application tick after map publication -> bounded fresh owned request batch
-> published target admission/native capture -> correlated rows/denial response.
MP hover -> current challenge grant -> request -> exact-peer admission -> bounded
dedicated relay batch -> host capture -> correlated per-peer chunks -> current
client interest -> stock tooltip rows. Focus/dialogue/hover loss clears display;
map/session loss revokes grant. Source integration exists, end-to-end native
acceptance does not. See [network flow](CAMPAIGN_MAP_RESUME_2026-09-26.md#tooltip-native-network-candidate-2026-09-28-source-only)
and [UI flow](CAMPAIGN_MAP_RESUME_2026-09-26.md#tooltip-stock-presenter-candidate-2026-09-28-not-native-verified).

Catalog merge notification -> queued reconciliation; dynamic updates may apply
before the next frame -> drain rebuilds from current catalog/dynamic stores ->
upsert/remove bodies and synchronize overlays from that one latest projection.
Never replay the older queued merged payload over the newer dynamic state. See
[ordering correction](CAMPAIGN_MAP_RESUME_2026-09-26.md#deferred-reconciliation-ordering-correction-2026-09-28).

Map body entry: existing host InSettlement bit -> unchanged dynamic merge ->
body admission false -> hide body/fallbacks and invalidate matching info panel.
Logical anchor/camera/badges remain. Exit clears the bit and re-admits the body.
See [source correction / native gate](CAMPAIGN_MAP_RESUME_2026-09-26.md#mobile-body-admission-correction-2026-09-28).

cmp-b10: host disclosure -> wall/preparation capture -> 25/21/6 transport -> hide
owned root -> level selection -> native-order wall override -> preparation override
-> reveal only on success. Bounded automatic map, geometry comparison, camera
detach/return and read-only dialogue/update/close passed; test cleanup verified.
See [native result and remaining gates](CAMPAIGN_MAP_RESUME_2026-09-26.md#wall-and-siege-preparation-candidate-2026-09-27).

cmp-b9 initialization: Scene.Read -> circle cleanup -> fortification helper snapshot
and topmost removal plan -> remove -> hidden geometry registration -> render layers.
Build/contracts passed, native pending. See [candidate](CAMPAIGN_MAP_RESUME_2026-09-26.md#fortification-authoring-helper-candidate-2026-09-27).

cmp-b8: admitted host visual mask -> semantic catalog flag -> existing authoritative
catalog/delta/late-join transport -> local mask -> descendant visibility before root
reveal. Unknown/failure hides; changed choice and reappearance reapply. 24/20/5.
Native automatic map/camera detach-return/read-only dialogue-close passed; Vostrum
geometry extras remain. See [bounded result](CAMPAIGN_MAP_RESUME_2026-09-26.md#host-selected-settlement-levels-2026-09-27-bounded-native-result).

cmp-b5 geometry: Scene.Read -> circle cleanup -> hidden root registration -> layer
-> admitted full/dynamic upsert -> reveal; removal -> hide; release -> clear before
native destruction. Protocol unchanged. cmp-b5 bounded map/camera/map-dialogue
passed; hide/reappearance proof remains pending. Menu companion Conversation
does not use MapConversationView and currently produces no replicated dialogue.
See [candidate and limits](CAMPAIGN_MAP_RESUME_2026-09-26.md#static-settlement-geometry-admission-2026-09-27).

Map camera (2026-09-27 candidate): first valid host frame snaps, later frames follow;
manual movement detaches until explicit return. Scene release resets. Dialogue,
foreign focus and interactive UI block underlying map input. Dynamic settlement
tracking/inspection crosses protocol 23/bridge 19. See
[candidate and native gate](CAMPAIGN_MAP_RESUME_2026-09-26.md#host-camera-following-and-settlement-presentation-2026-09-27).

Live dialogue body-pose flow (2026-09-27, bounded cmt-b27 native pass): initialized host
tableau skeleton channel 0 -> separate bridge-18 pose -> server remaps dialogue
revision and publication sequence -> one bounded protocol-22 message per fresh
sample/ready peer -> exact descriptor/revision/sequence receiver -> owning screen
tick -> already-ready client visuals. Busy text transfers take priority; motion
is skipped, never queued or used to supersede the text/scene payload. Pose-only
updates do not rebuild UI or scene. Close/reopen/replacement and mission reset
reject old motion. Facial channel semantics/native timing remain open. Historically,
cmt-b22 (21/17) was restored after cmt-b25 transport/first-close passed but
the user observed jerking motion. Direct 0.2-second phase correction is not smooth
animation acceptance. See the [canonical candidate](CAMPAIGN_MAP_RESUME_2026-09-26.md#live-body-pose-channel-candidate-2026-09-27).

Source correction after that run: the same-action sample sets a managed target;
each owning screen tick rate-steers the ready skeleton with bounded slew instead
of seeking phase on packet arrival. Native duration/cyclic flags define projection;
stale correction expires after 0.5 seconds. First pose/action change seeds phase,
scene release clears all playback. Native scene ticking is unchanged. On cmt-b27,
the user confirmed smooth first-dialogue body motion; first/repeated readiness,
retention, read-only text and both closes passed. Installed b27 retained after exact
cleanup. Full facial/HUD/map parity and battle regressions are not implied; see the
[bounded native result](CAMPAIGN_MAP_RESUME_2026-09-26.md#cmt-b27-native-rate-steering-result).

Automatic campaign mission flow (2026-09-26, source only, separate default-off
gate): campaign menu launch -> new inherited session -> exact launcher-owned
process attachment -> bounded fresh host Map intent -> native registered/playing
idle intermission -> one native map start -> exact opened Mission -> Continuing.
Opening identity is captured from the OpenNew return inside that exact dispatch;
Mission.Current is assigned later by Initialize, not by the constructor.
BattleDetector publishes a validated roster before queuing Battle intent -> end
only the owned map -> observed teardown -> pin exact roster/scene identity ->
publish required pre-mission topology -> native battle start. Existing battle
logic writes the result and ends the battle; the adapter observes that exact
publication and teardown. Campaign journal success proves matching applied
aftermath. A next stage may start after prior-stage application without a map;
only final-stage application plus host MapState admits map return. Stale/foreign
inputs and faults cannot fall back to the legacy HTTP command path.
See [implementation and runtime checklist](CAMPAIGN_MAP_AUTOMATIC_LIFECYCLE.md).

Latest scoreboard dependency flow (2026-09-09, source/L1): direct CoopBattle or full TdmClone server behavior list â†’ detect first `MissionScoreboardComponent` â†’ detect any existing `MissionMultiplayerGameModeBaseClient` â†’ pure contract requests insertion only when the server dependency is missing â†’ insert one minimal bridge immediately before the scoreboard â†’ assert invariant â†’ allow native `AfterStart`, `OnClearScene`, and `OnRemoveBehavior` without suppression. Scoreboard-free minimal TdmClone does nothing. Reusable hideout construction defers generic insertion so its day/night wrappers retain the existing `MissionMultiplayerCoopBattleClient`; siege and other safe paths are unchanged. Published `a6fe74f`, focused tests, 24/24 and both CompileOnly builds passed with installed inventories unchanged. No native process exercised the corrected flow yet. [Source/L1 closure](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#19-scoreboard-server-dependency-source-and-contract-closure-2026-09-09).

Latest resolved failure flow (2026-09-09, recovered dump): CoopBattle battle-map dedicated stack â†’ `MissionScoreboardComponent` present, no `MissionMultiplayerGameModeBaseClient` â†’ `Mission.AfterStart` â†’ scoreboard resolves `_mpGameModeBase=null` â†’ server/recorder branch dereferences `_mpGameModeBase.RoundComponent` â†’ managed `System.NullReferenceException` on OS thread `0x20f0` â†’ outer WER APPCRASH `0xc0000005` â†’ full dump written to `C:\dumps`. Field/land/village/sally-out append to the same server stack; full TdmClone server has the latent same dependency. Hideout wrappers and siege/other listed modes already provide or avoid the dependency. No unchanged rerun occurred after recovery of the existing dump. [Exact managed stack, object fields and cross-mode audit](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#18-recovered-full-dump-and-exact-managed-failure-diagnosis-2026-09-09).

Latest failure-finalization flow (2026-09-09, source/L1): primary Crash/Timeout retained â†’ start one exact same-host PowerShell collector â†’ provisionally register PID/path/parent/launch window â†’ isolated limited-property CIM query â†’ poll 50 ms under time/private-memory bounds â†’ exact forced collector stop on limit/failure â†’ validate schema/output/record count â†’ reuse lightweight records for descendant discovery and fatal-helper correlation â†’ publish crash/hang metadata without raw records â†’ `FailureEvidenceCaptureCompleted` â†’ exact runtime cleanup. A collector failure remains structured and cannot erase the primary failure artifact; disk publication failure remains a distinct runner error. Feasibility, DedicatedSpawnSmoke and Record cleanup share the bounded snapshot path; no battle adapter changed. Dual-shell focused contracts, 24/24 and both CompileOnly builds passed. No native process exercised this corrected flow yet. [Source/contract closure](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#17-bounded-failure-evidence-source-and-contract-closure-2026-09-09).

Latest corrected live flow (2026-09-09): clean pair runner â†’ child 1 â†’ exact staged dedicated process â†’ corrected repeated parent admission â†’ control readiness â†’ seven bootstrap acknowledgements â†’ confirmed `start_game` â†’ one `start_mission` â†’ `MissionOpening` â†’ native APPCRASH `0xc0000005` â†’ `FailureEvidenceCaptureStarted` â†’ failure-evidence stall/high memory â†’ stale-lease cancellation refused uncertain ownership â†’ exact identity-checked manual Runner stop â†’ parent exit 40 â†’ full outer restoration. No parent-rejection artifact was produced, so the prior liveness blocker is closed. No dump, fault module, terminal child failure artifact, second attempt, materialization, early abort or L2 pass exists. [Exact evidence and next correction order](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#16-clean-published-liveness-corrected-rerun-native-mission-opening-crash-and-failure-evidence-stall-2026-09-09).

Observed field flow (2026-09-09): exact staged role loaded -> seven bootstrap acknowledgements -> WaitingForMissionCommandReady -> request expiry. No mission, agent observation, early abort or real result attempt occurred. The opening guard's IIntermissionState namespace disagrees with the exact native assembly. Separately, child failure handling stalled before normal cleanup; manual exact cleanup and automatic installed restoration completed. The second fresh process was Not Run. [Confirmed source boundary and evidence limits](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#12-first-clean-local-only-live-attempt-2026-09-09).

Prior correction boundary (2026-09-09): the field-only opening guard now resolves `TaleWorlds.MountAndBlade.ListedServer.IIntermissionState` and preserves `IsNewTaskAssignable` plus one-shot mission ownership. Shared runner failure handling classifies exact crash reporters separately from cleanup-owned `Watchdog.exe`, uses a one-second support-process grace while retaining 15 seconds for primary roles, explicitly initializes the Windows PowerShell 5.1 hash command, and emits failure-only phase markers around evidence and cleanup. Full 24/24 contracts and both non-deploying builds passed; no native rerun occurred during that source-only stage, so mission progression and automatic live-failure cleanup remained unverified. [Correction evidence and next boundary](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#13-bounded-failure-diagnostic-and-sourcecontract-correction-2026-09-09).

Previous clean rerun boundary (2026-09-09): public pair runner â†’ child 1 â†’ exact corrected dedicated process â†’ schema-2 `WaitingForDedicatedReady` â†’ repeated parent-liveness admission â†’ `Cancelled` â†’ automatic exact dedicated cleanup/native-log capture â†’ parent cancellation â†’ full outer restoration. Initial parent admission and all immutable run/nonce/PID bindings succeeded, but the later combined check did not record whether its hard 10-second heartbeat age or a shared-read fact failed. `ModuleReady`, control readiness, bootstrap, UDP ownership, field readiness, mission and child 2 were not reached. [Exact artifacts and safety postflight](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#14-clean-m4-l2-rerun-parentliveness-cancellation-2026-09-09).

Corrected parent-liveness flow (2026-09-09): parent renews lease â†’ each child-output stream receives at most a 100 ms processing slice â†’ child reads manifest/lease/intent â†’ pure admission result records every fact and heartbeat age â†’ exact parent Runner identity is revalidated â†’ accept; a transient unreadable snapshot enters a second pure decision and may reuse only the last exact acceptance inside the same ten-second window while the cached process remains live. Any immutable mismatch, stale/invalid heartbeat, non-Active lease, expired read grace or process loss â†’ one failure-only rejection artifact containing the evaluated decision â†’ `Cancelled`. The focused dual-shell burst/fallback harness, 24/24 contracts and both builds passed at source/L1; section 16's later native process remained admitted through `MissionOpening` with no rejection artifact. [Implementation and evidence boundary](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#15-parentliveness-source-and-contract-correction-2026-09-09).

Local field-file flow (2026-09-09): explicit profile + validated configuration â†’ local state/bridge path â†’ runner CreateNew sentinel â†’ server exact-byte admission â†’ ordinary immutable roster/materialization/abort â†’ suppressed result â†’ local preservation evidence. State/selection/spawn and auxiliary bridges use the same path authority; phase keeps state/phase. Personal Documents are not resolved in this profile. Ordinary and non-smoke automation paths retain their prior behavior. Source/contracts and both builds passed; section 12 now records a failed live attempt before mission, with no L2 pass. [Full ownership and evidence boundary](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#11-local-only-file-isolation-2026-09-09).

Milestone 4A adds a zero-client field test flow: admitted run-owned fixture â†’ existing native bootstrap â†’ task-idle intermission â†’ one start_mission â†’ native Continuing â†’ normal PreBattleHold â†’ one end_mission â†’ suppressed real result attempt â†’ disposal/cleanup. DedicatedSpawnSmoke runs two fresh child/server contexts. This is source/contract implemented and not runtime verified; [full boundaries](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md) include the same-process reset gap.

Last source verification: **2026-09-09**
Last automation-control source verification: **2026-09-09**
Last automation-control live verification: **2026-09-02**

## Runtime state machines

### Battle phase

`CoopBattlePhaseRuntimeState` defines the shared coarse phase order:

```text
None (0)
  -> Loading (10)
  -> SideSelection (20)
  -> UnitSelection (30)
  -> Deployment (40)
  -> PreBattleHold (50)
  -> BattleActive (60)
  -> BattleEnded (70)
```

Transitions are intended to be monotonic unless an explicit reset/regression path is justified. The phase is mirrored to `battle_phase_status.txt` for local tools. A phase alone is not sufficient readiness: snapshot, entry-map, player selection, deployment, and scenario materialization have independent gates.

### Peer session

`CoopBattlePeerSessionState` composes several authoritative state owners into a diagnostic/UI view:

```text
NoPeer -> NoSide -> SideAssigned -> EntrySelected -> SpawnQueued
                                               \-> Waiting
SpawnQueued -> Alive -> DeadAwaitingRespawn -> SpawnQueued
any active stage -> BattleEnded
```

The composed stage must not become a second authority. It derives from peer presence, side/entry authority, selection requests, spawn requests, spawn runtime, lifecycle state, controlled agent, reconnect state, and battle phase.

### Exact entry transfer

`ExactTransferStageMachine` tracks one logical entry through native materialization:

```text
None
 -> SnapshotResolved
 -> ContractBuilt
 -> ContractValidated
 -> PreSpawnPrepared
 -> CreateAgentPayloadObserved
 -> RiderMaterialized
 -> [MountMaterialized -> MountLinkVerified]
 -> PeerBound
 -> EquipmentSynchronized
 -> ExactReady
 -> [CommanderReady]
 -> DeathObserved
 -> CleanupComplete

Any non-cleanup active stage -> Failed
```

The mount branch is conditional. External siege assault is foot-only; field, village, sally-out, and siege-ambush contracts may include mounted groups according to scenario policy.

### Milestone 2A non-runtime run

This flow deliberately stays outside all Bannerlord runtime state machines:

```text
fresh RunId
  -> exact temporary run root + exclusive runner lock
  -> nonce fingerprint + manifest + Runner/runner-01 lease/status
  -> Doctor | full Contracts | CompileOnly
  -> ordered events + assertion/report artifacts
  -> terminal outcome + stable exit code
  -> verified runner-lock release
```

`Doctor` inspects environment, versions/hashes, Git/EOL policy, selected dependencies, ports, writable roots, Steam, and the named version profile. `Contracts` requires the reviewed manifest to match every discovered test project and runs all 23 while preserving per-project output. `CompileOnly` inventories installed module trees, builds the two projects independently below the run root, then proves the installed inventories are unchanged. The historical Milestone 2A aggregate contained 20 projects; later runtime-safety, runner-control, and exact-fixture contracts extend the current inventory.

No branch in this non-runtime flow launches a product executable, enables the module automation profile, stages a DLL, joins a server, opens a campaign/mission, advances `CoopBattlePhaseRuntimeState`, or writes a battle result. The separate Milestone 2B connection flow is live-proven, and Milestone 2B.3A implements its runner-safety closure. Milestone 3B now adds a separate aggregate `Record` runtime flow; it is not part of `Doctor`, `Contracts`, or `CompileOnly`.

### Milestone 3A exact campaign-roster recording

The first fixture source slice observes one existing campaign boundary and does not automate the battle lifecycle:

```text
existing BattleDetector snapshot construction
  -> existing BattleRosterFileDto + Newtonsoft.Json Formatting.Indented
  -> existing File.WriteAllText(battle_roster.json)
  -> if automation + fixture-record profiles are both enabled:
       validate exact RunId root/token/expected loaded module hash/Suppress policy
       validate ordinary SCN-001 + two populated sides + infantry + cavalry + hero/captain
       read exact post-write file bytes
       verify byte length/SHA-256/source/module/game/battle provenance
       create-or-confirm immutable run-scoped raw payload
       atomically publish metadata and record status
  -> continue existing campaign/dedicated flow unchanged
```

When the profile is disabled, the recorder returns before inspecting the roster path. When another scenario reaches the shared roster writer, the recorder publishes `Skipped` only for an explicitly requested capture and does not modify that scenario. A recording failure is evidence failure, not permission to mutate campaign or mission state.

Milestone 3A passed synthetic exact-byte, corruption/schema/path, battle-type admission, 23-project contract, and both-project compile-only checks. Milestone 3B supplies and live-proves the aggregate-owned campaign process/environment/reproduction path. Clean run `m3b-live-capture-02` captured the real private fixture from a purpose-made campaign sample and verified exact byte/hash/provenance/qualification, protected-result isolation, and cleanup. Milestone 3C independently reviewed that payload, retained it outside Git, created the deterministic linked derivative and separate oracle, and passed hash-gated contract replay. See [BATTLE_TEST_AUTOMATION_M3_FIELD_FIXTURE.md](BATTLE_TEST_AUTOMATION_M3_FIELD_FIXTURE.md).

### Milestone 3B aggregate campaign capture

```text
Invoke-CoopTest.ps1 -Command Record
  -> require fresh RunId + clean local/upstream revision
  -> require explicit installed client SHA-256 + Steam + free ports + no product process
  -> acquire canonical bridge/game/dedicated/profile/port locks
  -> publish manifest with CaptureOnly / FieldBattleFixtureCapture / Suppress
  -> Start-CoopFieldFixtureCapture.ps1 validates active runner lock, nonce fingerprint,
     run root, installed module, source revision, Native version, and empty immutable paths
  -> start exact Bannerlord.exe child:
       /singleplayer
       _MODULES_*Native*SandBoxCore*CustomBattle*Sandbox*StoryMode*CoopSpectator*_MODULES_
  -> publish provisional CampaignHost ownership
  -> resolve exact PID/path/parent/start identity
  -> publish final credential-free campaign launch handoff
  -> aggregate registers and revalidates exact CampaignHost
  -> wait for state\fixture-record.status.json
       Skipped  -> retain validated status and continue waiting for another user selection
       Failed   -> exact AssertionFailed evidence
       Recorded -> independently verify payload length/hash/provenance/qualification
  -> snapshot and register exact descendants only
  -> exact cleanup of CampaignHost and owned descendants
  -> copy campaign PID-correlated native logs
  -> prove protected battle_result.json unchanged and no owned process remains
  -> retain private/non-sanitized/non-oracle/non-L2 report plus reproduction descriptor
```

The launcher does not modify `LauncherData.xml`, select a save, automate UI, start a multiplayer client, issue `start_game`, or require mission/full-battle completion. Bannerlord can still mutate normal user save/configuration state after manual interaction, so live capture must use a purpose-made save copy. `m3b-dirty-block-01` proves dirty-source rejection without product launch; `m3b-contracts-01` passed all 23 contracts; `m3b-compile-01` passed both builds with installed inventories unchanged. Controlled transaction `m3b-stage-01` retained the complete installed client pre-image and changed only its DLL/PDB. The first live attempt exposed stale runner literals after the recorder had already produced valid private bytes; published `baf5c69` corrects and cross-contract guards them. Corrected `m3b-fix-pub-contracts-01` passed 23/23, `m3b-fix-pub-compile-01` passed both builds without installed mutation, and `m3b-live-capture-02` returned `Pass` with one exact private field fixture, unchanged protected result, and zero remaining product processes or listeners. That private capture remains outside Git and is linked by hash to the reviewed derivative.

### Milestone 3C offline sanitization and contract replay

```text
private m3b-live-capture-02 field payload
  -> require exact reviewed SHA-256 and source metadata
  -> independently audit counts, references, composition, equipment, mounts, and privacy
  -> New-CoopSanitizedFieldFixture.ps1
       refuse source overwrite, nonempty output, and implicit repository output
       replace campaign-derived identities with deterministic fixture identities
       retain static game IDs and replay-relevant combat state
       emit only sanitized payload + linked sanitized metadata
  -> compare Windows PowerShell 5.1 and PowerShell 7 bytes
  -> add separately authored fixture.oracle.json
  -> contract replay:
       require exact three-file allowlist and both provenance hashes
       reject path/account/credential patterns
       deserialize through BattleSnapshotMessage
       validate independent counts/references/equipment/mount facts
       admit ordinary SCN-001 and reject a non-field mutation
  -> no Bannerlord process, mission, client, or result
```

The committed derivative is 259,744 bytes with SHA-256 `B47D7AF7FA057C36CA8EF759A6D597C00007158A22E3A556AC57A1299579D49D`. Final canonical `m3c-sanitized-contracts-02` passed 23/23 after the committed encoding/oracle assertions were complete, and `m3c-sanitized-compile-01` built the client and dedicated projects below the run root with installed inventories unchanged. This closes Milestone 3 only at the offline exact-fixture/contract boundary. Dedicated mission startup and `PreBattleHold` are Milestone 4.

### Milestone 2B.1 connectivity-feasibility intent

This default-off orchestration flow is independent of the battle-phase and exact-entry state machines:

```text
fresh RunId + result policy Suppress
  -> exact dedicated process
  -> dedicated module validates run/token/loaded hash
  -> dedicated bridge observes InitialListedGameServerState.OnActivated
  -> atomic dedicated-control ready acknowledgement
  -> runner publishes fixed ConnectionFeasibilityV1 bootstrap request
  -> dedicated main tick applies native TeamDeathmatch/start_game commands
  -> seven ordered native-state acknowledgements
  -> runner verifies exact UDP owner
  -> token-bound state/dedicated-host.json
  -> client launcher inherits the existing run contract
  -> Bannerlord multiplayer process
  -> launcher publishes schema-v4 complete verified process identity
  -> runner validates/registers cleanup identity before live revalidation
  -> client module validates run/token/loaded hash
  -> wait for exact native LobbyState and issue at most one gated LobbyState.TryLogin task
  -> require successful AtLobby state
  -> GetCustomGameServerList
  -> select exactly one run-unique name/port/game-type match
     (optional UniqueMapId only when sourced from an authoritative native serialized value; never from Map)
  -> revalidate run-scoped owner PID/path/start time + active UDP port
  -> RequestJoinCustomGame
  -> GameNetwork.StartMultiplayerOnClient patch applies the one-shot loopback rewrite
  -> the same lowest-level patch publishes NetworkHandoff with the final address
  -> GameNetwork client session active
  -> atomic Connected acknowledgement
  -> exact owned-process cleanup
  -> prove global battle_result.json unchanged
```

`SubModule.OnApplicationTick` pumps `CoopLobbyAutomationController` on the main thread, and the existing dedicated application tick pumps the dedicated control bridge. Under the explicit automation profile, both roles publish schema-2 health at most once per second unless state changes: UTC heartbeat/progress/state-entry fields, state revision, monotonic elapsed/progress ages, authoritative source, last structured error, and declared capabilities. The runner validates exact role identity and classifies a stale heartbeat as `NoHeartbeat` separately from stalled progress as `NoProgress`. A request may expire before native join starts; after the native task starts, only the external runner may time out and clean up its exactly owned process. A timeout report retains the last run/token-validated non-terminal status with `IsTerminal=false`; it never fabricates `Connected`.

The launcher and client module do not issue `start_game`. Only the external runner may authorize the minimum standard server bootstrap, and only after `Suppress`, dedicated loaded-hash validation, and an authoritative readiness acknowledgement from the exact dedicated role. It publishes a fixed structured request rather than an arbitrary console line. The dedicated main tick invokes the native command path and must publish exact state-backed acknowledgements before the runner begins the UDP deadline. Successful process creation first establishes provisional cleanup ownership; bounded identity enrichment then resolves and validates the exact requested executable even when an immediate `Process.Path` read is null.

Clean run `m2e-live-r1-01` runtime-confirmed the staged dedicated/client hashes, authoritative ready state, all seven bootstrap acknowledgements, native `start_game`, exact UDP ownership, schema-v4 client ownership, exact `NetworkMain` resolution, one successful native login, `AtLobby`, and 52 successful custom-server-list responses. Installed-runtime inspection found that the runner had supplied scene `Map=mp_tdm_map_001` as optional native serialized `UniqueMapId`; correction `e55f1bd` removed that invalid filter.

Clean run `m2e1-live-r1-01` selected the exact server and traversed the real native path through `RequestJoinCustomGame(...)`, `GameNetwork.StartMultiplayerOnClient(...)`, loopback rewrite, `InCustomGame`, `Join game successful`, and server `CreatePlayer`, but remained at non-terminal `JoinAccepted`. Corrections `d1af692` and `3fdcda3` moved notification to the actual GameNetwork patch and retained last-valid timeout evidence. Clean published compile `m2e1-handoff-pub-compile-20260901-01` and controlled client-only transaction `m2e1-handoff-stage-r1` installed corrected client SHA-256 `7CC2D759806D2F02D8BEBA15BCBC01EF61DDE4975004728F3D7E6C8332977E97`. Clean run `m2e1-handoff-live-r1-01` then traversed the same flow with that loaded identity, published `NetworkHandoff`, reached terminal `Connected`, returned `Pass`, and completed exact graceful cleanup. The bootstrap opens no campaign fixture, advances no cooperative battle phase, consumes no result, and creates no L2/L3 evidence claim.

Milestone 2B.3A completes that failure projection in source and contracts. Clean run `m2b3a-live-r1-01` confirmed role health, exact identity, connection, cleanup, protected-result isolation, and passing-path crash/hang absence, but its artifact audit found one concatenated lock instead of six independent resources. The corrected aggregate constructs the bridge root, game and dedicated installations, machine profile, and requested/default UDP ports through a separately tested builder, validates expected/acquired cardinality before product launch, and releases any unexpected acquisition before failing. Clean published contracts `m2b3a-lockfix-pub-c-01` passed 22/22, and clean run `m2b3a-live-r2-01` acquired six distinct lock paths for the six expected resource ids, repeated terminal `Connected`, and verified all six releases during exact cleanup. `Ctrl+C` or exact-run `Cancel` publishes a token-bound cancellation request, reaches terminal `Cancelled`, performs exact cleanup, and records release evidence. `Recover` remains preview-only unless explicitly applied, revalidates run identity, capabilities, process start time, and live locks before any action, never deletes the run root, and publishes schema-v2 recovery evidence. Owned helper processes and structured fatal/hang evidence are correlated by exact path plus owned ancestry or command-line PID rather than process name alone. The current shared policy permits only exact client/dedicated `CrashUploader.exe` and system `WerFault.exe` paths to promote a failure to `Crash`; a correlated `Watchdog.exe` is cleanup-owned support. Failure-only events bracket evidence and cleanup, and support roles use a shorter exact-cleanup grace without weakening primary-role identity checks. The runtime-safety prerequisite for fixture capture is complete; the updated failure path still needs a native failing-run confirmation.

## Flow 1: campaign encounter capture

Primary owner: `Campaign/BattleDetector.cs`.

1. The client/campaign application tick calls `BattleDetector.Tick`.
2. The detector observes `PlayerEncounter`, `MapEvent`, the current mission, settlement, and scene.
3. It resolves a scenario kind:
   - `Siege` when a siege subtype is active;
   - day/night hideout contract when appropriate;
   - `VillageBattle` for a village encounter/scene;
   - `FieldBattle` for other map events;
   - `Unknown` otherwise.
4. For siege context it resolves subtype in this priority: blockade, blockade sally out, siege ambush, lords hall, relief, sally out, siege assault.
5. `TryGetUnsupportedCoopMissionReason` validates the active mission against scenario-specific adapters. It rejects blockade variants immediately and rejects any other scenario whose live contract is invalid.
6. The detector resolves scene, map patch, mission shell, terrain direction, weather/time, settlement/siege data, parties, exact troops, heroes, equipment, mounts, perks, combat profiles, casualty policy, and frozen captains.
7. It builds a `BattleStartMessage` containing the complete `BattleSnapshotMessage`.
8. It assigns battle/instance/campaign identities used later by network validation and writeback de-duplication.

Failure behavior: do not partially start an unsupported or invalid scenario. The detector retries eligible start work on a delay, but contract failure is surfaced as a guarded unsupported path.

## Flow 2: host-to-dedicated launch

1. The campaign host writes `battle_roster.json` through `BattleRosterFile` when the payload contains usable troops.
2. Depending on hosting mode, it either:
   - sends a `BATTLE_START` notification through the TCP coordination layer; or
   - invokes `TryStartDedicatedMissionForCampaignHost` to launch/notify the local dedicated helper.
3. Dedicated launch settings select public/VPN/local behavior, tokens, executable, arguments, game type, scene, and battle index.
4. Host-self-join markers may redirect the local campaign client into the listed mission without confusing it with an unrelated peer.
5. The dedicated mode reads the roster snapshot and resolves the same scenario/scene contract.

Important boundary: `battle_roster.json` is initial same-machine handoff, not the remote-client transport. Remote peers receive authoritative state through Bannerlord networking after connection.

## Flow 3: pre-mission topology handshake

Primary owners:

- `Network/CoopPreMissionTopologyNetworkComponent.cs`
- `Infrastructure/SiegeAssault/CoopPreMissionTopologyRuntimeState.cs`
- `Patches/PreMissionTopologyContractPatch.cs`
- `Infrastructure/PendingBattleMissionStartupState.cs`

Sequence:

1. The global pre-mission component is registered ahead of the native base network component.
2. The server creates a compact topology contract containing the scene, game mode, battle/scenario identity, and contract hash/schema.
3. The server advertises it periodically and when a peer connects.
4. Native client `LoadMission` or `InitializeCustomGame` is intercepted before scene open.
5. If the request needs a cooperative topology contract and no matching active contract exists, the native open request is stored and deferred.
6. The received contract is validated for schema, hash, scene, battle index, scenario, and lifetime.
7. A valid contract activates runtime state and arms any required `PendingBattleMissionStartupState` context.
8. The deferred native request is resumed.
9. A mismatch or ten-second wait timeout clears pending state and triggers a controlled mission abort. The client is not allowed to guess and open the scene.

This ordering protects exact campaign scenes whose assets, mission shell, and scenario behaviors differ from official multiplayer maps.

## Flow 4: mission open and behavior composition

### General battle mode

1. `MissionMultiplayerCoopBattleMode.StartMultiplayerGame(scene)` classifies the scene.
2. It selects `MultiplayerBattle` for battle-map/campaign-derived scenes and a TDM shell for fallback scenes.
3. It resolves/captures siege-open context; siege assault with deployment branches to its specialized mode.
4. It applies campaign map-patch and initializer context.
5. It calls `MissionState.OpenNew` with a native-first cooperative behavior factory.
6. The factory validates server/client composition, removes client-only behaviors from the server, and requires compatible scoreboard/helper dependencies where applicable.
7. Scenario-specific commander deployment behavior is appended only for a matching contract.

#### Field automation native mode initialization (2026-09-10, source contract)

`BuildServerMissionBehaviorsForCoopBattle` inserts one native `BattleMissionStarterLogic` immediately after `MissionMultiplayerCoopBattle` only when `CoopAutomationSpawnSmokeBridge.ClaimNativeModeInitialization` admits the factory invocation. Admission requires the active immutable `FieldDedicatedSpawnSmokeV1` fixture, unchanged exact profile, the observed `MultiplayerBattle` opening, matching `battle_terrain_029`, a non-null mission, both the dedicated-process classification and `GameNetwork.IsDedicatedServer`, and no earlier initialization claim. Requested but invalid or repeated claims throw; rejected claims on an active binding retain failure. Disabled automation or an absent profile adds nothing.

The native component owns `SetMissionMode(MissionMode.Battle, atStart: true)` during its `AfterStart`. This is engine-mode initialization, not a transition to cooperative `CoopBattlePhase.BattleActive`. `ObserveInitialized` subsequently accepts only the same claimed mission instance without prior failure; `Reset` clears the claim. The minimal scoreboard dependency bridge retains its separate responsibility.

This factory-only correction does not alter simulation delta, bot options, synchronized-peer admission, native spawning, reinforcement queues, reconnect, or result suppression. Ordinary field battles and other scenario/role paths receive no new initializer. Mode callbacks and zero-client progression are not runtime verified. See [mode-only implementation and evidence boundary](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#24-field-automation-native-mode-initialization-2026-09-10); the separately approved clock/peer admission follows below.

#### Field automation zero-client pre-battle admission (2026-09-10, source contract)

`CoopAutomationSpawnSmokeBridge.CanUseZeroClientPreBattle` is the shared decision for the two participant checks. It requires the admitted exact profile/fixture, the opened and initialized same mission and native-mode claim, no failure/end observation, dedicated role, matching field scene, native `Continuing` plus `Battle`, zero connected clients, matching snapshot, and one of `Loading`, `SideSelection`, `UnitSelection`, `Deployment`, or `PreBattleHold`. Unknown and active/ended phases are denied. `CoopAutomationZeroClientRuntime.CanAdvancePreBattle` reads those facts only behind profile/mission admission; it additionally requires `Mission.Current` identity, an active session, no native mission end, exact campaign/battle/instance/scene and field-scenario identity, and two populated snapshot sides. An unreadable runtime fact records failure; an unknown peer list is not accepted as zero clients. Connected clients include unsynchronized connections.

After fixture admission, before native bootstrap commands, `CoopAutomationDedicatedControlBridge.TryAcceptRequest` installs `CoopAutomationZeroClientClockPatch` with a separate Harmony owner. Dedicated identity is required at installation; an active server session is required only when applying the runtime exception. The transpiler requires one native participant-predicate call followed by the observed conditional zero-delta assignment and rejects an absent, duplicated or changed corridor. It retains the native call and original instructions/labels, inserting the shared admission check only at that call site in `MissionState.TickMission`. A true native result remains true. The existing pause, fixed-delta, time-speed and tick logic remain intact; no bot option, participant count or global participant predicate is changed.

`CoopMissionSpawnLogic.ShouldDeferBattleMapStartupRuntime` consults the same admission only at its exact-scene/no-synchronized-peer branch, after the unchanged mode and 1.5-second gates, and still requires `IsBattleSnapshotReadyForMaterialization`. It does not bypass snapshot readiness or create agents. The existing deterministic bootstrap side and zero-eligible-peer snapshot acknowledgement already support the admitted field path. Native army bootstrap, phase promotion from actual army readiness, reinforcements, player control and result suppression retain their owners.

The dedicated observer rejects a connected client or unknown peer state. Observer/active-request failures revoke admission through the shared failure field; mission ending and reset also deny it. Shutdown removes only the clock owner's transpiler and preserves other patches. Installation/cleanup failures are reported, and failed installation rejects the request before native commands. These rules permit only the initial zero-client test corridor, not production peer readiness or `BattleActive`. No per-tick diagnostic output, agent scan or physical spawner was added. The admitted path performs bounded scalar/snapshot-header checks and one peer enumeration per evaluation; disabled/unbound paths skip native reads. See [focused evidence and runtime limits](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#25-zero-client-clock-and-initial-peer-admission-2026-09-10).

Runtime verification update (2026-09-10, `438b434`): the clean native child loaded the exact dedicated candidate, then stopped at control readiness with `Timeout/NoHeartbeat` before a bootstrap request existed. Neither the factory initializer nor the admitted clock/peer exception was exercised in a mission. Native mode callbacks, pre-battle progression, agent assertions and early-abort result suppression remain Not Run. The separate automatic timeout-finalization/cleanup path passed; see [live evidence and next boundary](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#26-clean-zero-client-live-attempt-stops-before-bootstrap-2026-09-10).

### Siege assault with deployment

1. `SiegeAssaultMissionOpenBridge` chooses the exact native siege initializer profile.
2. The specialized mode wraps `SiegeMissionWithDeployment`.
3. Native siege behaviors are created, including siege engines and deployment handlers/controllers.
4. Client behavior composition resolves `CoopSiegeSceneOcclusionSafetyContract` from the active pre-mission topology, scenario context, role, mission shell, and runtime/topology scene names.
5. Only a remote client with matching exact-siege topology and the `SiegeMissionWithDeployment` shell disables scene occlusion; `MissionMultiplayerCoopSiegeAssaultWithDeploymentClient.OnBehaviorInitialize` applies the accepted decision before base initialization/renderer activation.
6. Server/listen-server roles, non-siege scenarios, alternate shells, and missing/mismatched topology preserve native occlusion.
7. Cooperative network, power, machine-selection, materialization, and UI layers are appended according to side and feature policy.
8. Dedicated `CoopMissionSpawnLogic` attachment remains deferred to the stable mission observer.

Mission behavior ordering is a compatibility contract. A class being present somewhere in the list does not prove correct startup; native components may query one another during `EarlyStart`, `AfterStart`, or synchronized load callbacks.

Campaignless conversation safety is independent of battle subtype. The client and dedicated startup paths register `CampaignlessConversationMissionSafetyPatch`; if the native `ConversationMission.OneToOneConversationAgent` getter is reached without `Campaign.Current` or `ConversationManager`, the prefix returns null. With valid campaign conversation state, it preserves the original getter.

### Campaign-map replica mission and synchronous dialogue

Settlement badge source flow (2026-09-28): host settlement disclosure + native
IsInRange/admission rules -> ordered bounded descriptors -> catalog revision ->
binary7 reliable chunks (wire26/bridge22) -> complete catalog -> shared projection
gated by dynamic IsSettlementInRange -> native lower party grid. Empty departure
updates may use the direct catalog path; nonempty updates never do. No native
badge run yet. This changes presentation only, not battle/command authority.

Requested lifecycle extension (2026-09-26, not yet implemented): campaign-owned
server startup should open the map automatically, battle intent should replace
it with the existing exact scenario mission, and final aftermath completion
should permit map return. Preserve native teardown/readiness and multi-stage
battle gates; see [design and acceptance checklist](CAMPAIGN_MAP_AUTOMATIC_LIFECYCLE.md).

Nameplate source update (2026-09-26): admitted host-visible party â†’ native
healthy/attached-army and wounded/prisoner helpers â†’ bounded host-localized
count/extra/speed strings and six presentation flags â†’ bridge schema 17 â†’ dynamic
protocol 21 batches (two entities maximum) â†’ shared full/incremental merge â†’
native `PartyNameplate` properties. The host-resolved caption separately travels
through binary catalog schema 4. Label-only suppression does not suppress the
3D model. Hidden numeric details remain redacted; native presence-only `?`
suffixes are preserved. All roles
must be restarted with a coherent candidate; never replace DLLs under the live
older roles. The historical coherent `cmr-b10` (20/16/4) loaded in campaign, dedicated and multiplayer;
AC_COOP connection and the user-assisted literal command opened the map mission.
City selection, zoom, host movement and read-only dialogue open/update/close
passed the bounded live run. Exact-owned cleanup and 64-file config/save
preservation passed; the candidate stays installed. Dialogue 3D tableau and
full visual parity remain open. See [source/build and live boundaries](CAMPAIGN_MAP_RESUME_2026-09-26.md).

Primary owners:

- `Campaign/CoopCampaignMapPrototypePublisherBehavior.cs`
- `Campaign/CoopCampaignMapConversationCapture.cs`
- `Infrastructure/CoopCampaignMapPrototypeBridgeCodec.cs`
- `Mission/CoopCampaignMapPrototypeNetworkController.cs`
- `Network/Messages/CoopCampaignMapConversationNetworkMessages.cs`
- `UI/CoopCampaignMapConversationView.cs`

Sequence:

1. The campaign host publishes the bounded host-visible map snapshot through the existing local prototype bridge.
2. While a native map conversation is active, the publisher reads the already formatted speaker, line, gold/continue labels, and answer rows from `MapConversationVM.DialogController`; it never invokes native continuation or answer actions. It optionally detaches the initialized native tableau's camera/atmosphere/visible actors. Unavailable visuals retain text-only dialogue.
3. A content change increments the host dialogue revision. Barter, absent native view state, and invalid capture project as inactive rather than exposing partial or guessed state.
4. The dedicated process reads bridge schema 17, converts a changed host revision to its own mission-local network revision, and prepares one integrity-checked binary dialogue payload (1 MiB total cap, nested tableau 64 KiB). It queues 256-byte chunks over the native reliable server-only channel, at most two per peer per tick. A newer revision replaces unfinished sends; missing/stale host bridge state closes an active dialogue at a newer network revision.
5. A joining peer receives the current dialogue after the current map state, catalog, and dynamic projection.
6. The client assembler publishes text/options/tableau atomically only after complete protocol 21 payload reassembly, hash, bounded decompression, embedded revision and content validation. Stale or mixed revisions are rejected. A complete newer inactive state prevents delayed older scene chunks from reopening dialogue. Native reconnect/packet timing remains unverified for this source candidate.
7. `CoopCampaignMapConversationView` opens the native `SPConversation` movie and applies the optional tableau to its independent scene owner. The 2026-09-27 source candidate uses an off-screen native TableauView target, drawn by an instance-local noninteractive Gauntlet widget at order 4 below the conversation at order 5, rather than a second world SceneLayer. Equal descriptors preserve actors across text updates; changed descriptors replace them. Texture resize preserves actors but restarts bounded readiness; it cannot resurrect a failed attempt. View/actor readiness is polled with a 15-second wall-clock limit, retaining text on failure. Render callback/draw errors are deferred to the owning mission tick. Cleanup detaches the widget texture, disables/clears the native view and releases the target before destroying actors/controller/camera/scene. Close restores prior map-layer focus. This texture rendering flow is not yet runtime-verified; the preceding SceneLayer candidate reproduced shader errors.
8. Client answer and continue commands perform no action and send no message. During this milestone only the campaign host can advance or choose a response; the resulting next host revision is then projected to all clients.

This flow does not grant campaign authority to the dedicated process or multiplayer clients. Voting, inventory/market reservation, hero-edit locks, progression, and barter remain outside this milestone.

2026-09-27 verification update (supersedes the view-readiness condition above):
cmt-b16 without dialogue Scene.CheckResources showed three actors/background
without observed terrain shader errors, but View=False removed the rendered
target after 15 seconds. cmt-b18 also drew actors then timed out because its
callback-configured flag remained false. The current source condition is successful
synchronous owned-target configuration + loaded texture submitted by the widget
+ all actor resources ready. Optional callbacks are bound to a registration epoch,
invalidated before release; managed Texture wrapper reference identity is not required.
This admits bounded ticking, not pixel/parity acceptance. Resize resets both
target signals. The deadline/text fallback remains. Main-map resource preparation
and battle renderers remain unchanged. Native correction verification pending;
see the resource-request isolation section of CAMPAIGN_MAP_RESUME_2026-09-26.md.

## Flow 5: dedicated mission stabilization and bootstrap

Primary owner: dedicated `SubModule` observer plus `CoopMissionSpawnLogic`.

1. The dedicated application tick ignores unrelated modes and waits for a mission that is stable enough for cooperative observation.
2. It attaches `CoopMissionNetworkBridge` when missing.
3. It attaches `CoopMissionSpawnLogic` when the chosen mode deferred it.
4. The spawn logic resets process-wide per-mission state:
   - snapshot projections;
   - phase and bridge status;
   - selection/spawn/authority/lifecycle/control maps;
   - reconnect state;
   - exact transfer caches and materialization state;
   - scenario-specific deployment/scene-object state.
5. It loads/validates the battle snapshot, bootstraps required object/item catalogs, and ensures attacker/defender teams.
6. Exact native army bootstrap supplies snapshot-driven troop data to the native spawn logic.
7. The observer continues calling spawn-owner and phase-owner ticks.

Failure behavior should be fail-closed for missing exact contracts or topology mismatch, but native compatibility helpers often log and fall back for optional behaviors. Distinguish a required invariant from an optional diagnostic/helper when reading a failure.

## Flow 6: full in-mission snapshot transfer

Primary owner: `CoopMissionNetworkBridge`.

Current transport is V2, schema 1.

1. The server serializes and compresses the full snapshot.
2. It creates a transport manifest with battle/instance identity, sizes, chunk count, and integrity hashes.
3. A connecting client receives or requests the manifest.
4. The client validates manifest identity against the accepted pre-mission topology contract.
5. The server sends an initial window of chunks and advances within per-tick/per-peer limits.
6. The client records chunks, sends range acknowledgements periodically, and requests missing/stalled ranges.
7. Retry policy covers manifest delivery, initial chunk request, stalled progress, bootstrap request, and final acknowledgement.
8. The client rejects invalid chunk metadata, hash mismatch, decompression/deserialize failure, snapshot identity mismatch, or topology mismatch.
9. On success, the client calls `BattleSnapshotRuntimeState.SetCurrent` and sends a complete acknowledgement.
10. The server records the peer's acknowledged transmission before satisfying later readiness gates.
11. Terminal failures send/consume an abort and prevent unsafe continuation.

Key current limits/timers from source:

- two snapshot chunks per payload/tick;
- initial four-chunk window;
- maximum eight in-flight chunks per peer;
- range acknowledgement after four new chunks;
- manifest retry after two seconds;
- initial chunk request retry after 350 ms;
- stalled range acknowledgement after three seconds;
- assembly idle timeout after fifteen seconds;
- final snapshot acknowledgement retry after six seconds.

Do not change these in isolation from memory pressure, native message timing, reconnect, and large-roster tests.

## Flow 7: native spawn and exact materialization

### Server side

1. The normalized snapshot resolves an ordered entry and multiplayer-safe spawn template.
2. `ExactTransferContractBuilder` builds the exact spawn contract.
3. The validator enforces body/equipment/mount/identity/policy consistency.
4. Exact catalog bootstrap resolves original campaign items/characters where supported and stable mirror items where required.
5. `ExactCampaignPreSpawnLoadoutPatch` applies final snapshot body/equipment to `AgentBuildData` before native spawn.
6. Native `MissionAgentSpawnLogic` creates the agent and owns physical lifecycle.
7. The authoritative entry ledger binds stable entry identity to the created agent/index/generation.
8. Native networking emits `CreateAgent` and subsequent synchronized state.

### Client initial replay

1. `BattleMapSpawnHandoffPatch` observes incoming native creation payloads.
2. For a supported initial-materialization scenario, early payloads are deferred rather than processed in one large burst.
3. Rider and mount payloads are grouped where the scenario permits mounts.
4. The scenario-specific materialization runtime advances a small budget per tick.
5. Each deferred payload is passed back to the native handler; the client does not create a parallel surrogate agent.
6. The materialized-entry mapping is applied and validated.
7. The client checks expected entry count/hash, active agents, side, mounts, and queue stability according to scenario.
8. The client sends a scenario-specific ready acknowledgement.
9. The server requires readiness from all assigned peers before leaving the pre-battle hold.

### Initial/reinforcement boundary

The successful readiness acknowledgement marks initial client materialization complete. After that point, new native `CreateAgent` messages are active-battle reinforcements and must be processed immediately through the native corridor.

Do not classify a payload by agent index alone. Bannerlord can reuse an index after an old agent is removed; late removal/death traffic must not target the new generation.

## Flow 8: player selection, spawn, and control

1. UI or console input creates side/entry/spectator intent.
2. A mission network request is preferred; local file requests are fallback/tooling coordination.
3. The server validates allowed side, entry availability, current phase, peer state, duplicate selection, and scenario policy.
4. `CoopBattleAuthorityState` records the authoritative side/entry.
5. A spawn request advances through validating, validated/rejected, and spawned runtime state.
6. The server binds the peer to the authoritative materialized agent.
7. `CoopBattleAgentControlRuntimeState` and peer lifecycle state reflect control/AI handoff.
8. Control and session projections are sent back to clients and shown by the selection/AI-control UI.
9. On death, the lifecycle can become `DeadAwaitingRespawn`; a later approved spawn returns it to queued/alive.

Commander selection additionally activates formation control, deployment readiness, facing orders, and commander-death handoff contracts. Siege machine selection is server validated and synchronized independently of troop selection.

## Flow 9: phase ownership and battle start

Primary owner: `CoopMissionSpawnLogic.RunCoopBattlePhaseOwnerTick` plus scenario deployment controllers.

1. `Loading`: snapshot/topology/mission bootstrap is incomplete.
2. `SideSelection`: peers choose attacker/defender/spectator.
3. `UnitSelection`: peers choose stable snapshot entries.
4. `Deployment`: commander and scenario-specific formation/machine placement occurs.
5. `PreBattleHold`: server waits for required snapshot, entry-map, materialization, boundary, deployment, and peer readiness.
6. `BattleActive`: native AI/combat/reinforcement flow is released.
7. `BattleEnded`: result is frozen/written and further startup/spawn work must stop.

The local `battle_phase_start.request` and `coop.start_battle` command express intent. They do not override missing authoritative readiness.

Warmup/timer/team-selection native components and cooperative phase state can coexist. When diagnosing an early or stuck start, inspect both the native mission behavior and the cooperative gate that currently owns progress.

## Scenario routing matrix

| Scenario | Mission/deployment owner | Initial materialization | Mount policy | Aftermath/status |
|---|---|---|---|---|
| Field battle | General CoopBattle + field commander runtime | `ExactFieldBattleInitialMaterializationRuntime` | Rider/mount groups allowed | Source-enabled; field boundaries runtime-verified on two machines in July 2026 |
| Village battle | CoopBattle + village commander/boundary runtimes | `ExactVillageBattleInitialMaterializationRuntime` | Rider/mount groups allowed | Source-enabled; materialization/boundaries runtime-verified in July 2026 |
| Siege assault | Specialized siege-with-deployment mode | `ExactSiegeAssaultInitialMaterializationRuntime` | Foot-only projection | Source-enabled; initial army/native reinforcements/completion runtime-verified in July 2026 |
| Sally out | CoopBattle + sally-out commander runtime | shared scenario-aware initial path | Mounted entries may exist | Contract-gated; inspect latest focused report before changing |
| Siege ambush | Specialized controller/patch and ambush orders | `ExactSiegeAmbushInitialMaterializationRuntime` | Rider/mount grouping allowed | Contract-gated; source path active, materialization flag enabled |
| Relief | Relief adapter/controller and settlement policy | general exact path | Scenario contract decides | Contract-gated; specific settlement resolution contract |
| Lords hall | Indoor controller/runtime | scenario-specific controller | No general assumption | Contract-gated; separate result bridge |
| Day hideout | Day hideout mode/controller | hideout-specific lifecycle | Scene contract decides | Contract-gated; native aftermath bridge |
| Night hideout | Night mode, ambush controller/network | hideout ambush lifecycle | Scene contract decides | Contract-gated; boss/ambush phase contracts |
| Blockade | none | none | n/a | Explicitly unsupported |
| Blockade sally out | none | none | n/a | Explicitly unsupported |

Do not reuse the external-siege foot-only assumption in siege ambush or land battle. Do not reuse the field boundary algorithm in village/siege without a dedicated contract and run.

## Flow 10: siege deployment and machine state

1. Siege context from the campaign snapshot identifies available/deployed attacker and defender engines.
2. The server initializes native siege engine/deployment handlers.
3. `CoopSiegeMachineDeploymentController` applies player selection or side auto-deployment, using native deployment points and controller collections.
4. It normalizes mission-object visibility/state, synchronizes native `SiegeWeaponsController`, prepares formations, and assigns/destroys detachments as needed.
5. `CoopMissionNetworkBridge` broadcasts stable machine/deployment-point identity and selected state.
6. Clients resolve the machine through ID bridge first, with guarded type/position fallbacks, then normalize local visuals/controller state.
7. Ladder interaction and merlon visibility have separate synchronized contracts and patches.
8. Formation orders to attack siege weapons are validated server-side.

Current planning boundary: the V3 document for finalizing *unused* siege machines specifies a new two-phase operation, side barrier, postconditions, and late-join ordering. That exact operation was not found in current source during this review. Existing auto-deploy/selection/visibility logic must not be mislabeled as completed V3 finalization.

## Flow 11: reconnect and late join

Current source contains reconnect-aware state and transport:

1. A reconnecting peer is associated with prior peer/session identity where possible.
2. The server resends topology/full snapshot and waits for a valid current transmission acknowledgement.
3. Entry-status and materialized-agent mappings are retransmitted and acknowledged.
4. Active mission phase, selection/control, commander/deployment, siege objects, and scenario readiness are resent.
5. A reconnect-finalize readiness acknowledgement gates final peer activation.
6. Peer-index migration updates authority/control/session dictionaries and removes stale state.

However, the invasive native late-join patch hooks for sending agents/missiles and handling late loaded peers are disabled in both startup configurations. Do not assume every active-battle late-join case is solved merely because reconnect protocol messages exist.

Known recorded gap: reconnecting a client into an already active external siege was not runtime-verified in the July 2026 materialization report.

## Flow 12: battle completion and result writeback

### Dedicated result production

1. The phase owner determines that the scenario's native/cooperative completion condition is satisfied.
2. Authoritative entry ledger, active/dead/wounded state, team result, and scenario stage outcomes are frozen.
3. Scenario-specific rules contribute casualties and aftermath data.
4. `CoopBattleResultBridgeFile` atomically writes `battle_result.json`.
5. The battle phase becomes `BattleEnded`.
6. Dedicated lobby/mission end transition begins, and startup/spawn observers must no longer re-enter battle initialization.

### Campaign consumption

1. `BattleDetector` waits for a stable result file; read-cache logic rejects a file whose stamp changes during the read.
2. Campaign guard logic validates active campaign ID, battle/result identity, modern/legacy policy, and prior journal state.
3. The host applies per-entry casualties, hero HP/death/wound, XP/progression, prisoners/capture, loot, morale/contribution, settlement/siege consequences, and scenario-specific native aftermath.
4. A stable result ID is journaled only after successful application.
5. Retry remains possible after validation/application failure that did not journal success.
6. The campaign mission/encounter exits or advances to the next native stage.

Idempotency boundary: never journal before successful application, and never reapply a journaled stable result. Multi-stage siege casualties must be summed once, not applied separately and then again in a final aggregate.

## Flow 13: sequential missions and cleanup

Sequential battle support depends on clearing state that would otherwise survive because many owners are static.

At minimum, inspect cleanup for:

- battle snapshot/runtime projections;
- topology contract and pending startup;
- authority, selection, spawn, lifecycle, reconnect, and control state;
- exact transfer caches and agent-index generation ledger;
- deferred native create-agent queues;
- initial materialization completion/readiness per scenario;
- deployment boundaries and commander state;
- siege mission-object IDs, ladder/machine state, and controller caches;
- battle power, result, phase, and local bridge request/status files;
- mission observer attachment guards.

Cleanup must occur on normal end, controlled abort, failed startup, connection loss where appropriate, and before a new mission initializes. A successful first battle followed by a broken second battle is usually evidence of an incomplete reset, not a scene-specific spawn defect.

Primary campaign, dedicated-server, and multiplayer-client roles retain the 15-second graceful-close budget. `RuntimeSupport` and `RuntimeFailureSupport` roles use one second before exact-identity forced termination because they have no dependable graceful-shutdown contract. This distinction changes timing only; PID, path, start-time, ancestry, and hash checks remain authoritative.

## Failure-oriented trace guide

| Symptom | Trace backward in this order |
|---|---|
| Client opens wrong/crashing scene | pre-mission contract -> pending open -> initializer/map patch -> dedicated asset staging |
| Client stuck loading | topology accepted -> full snapshot manifest/chunks -> snapshot apply -> finished-loading gate -> entry map/materialization ack |
| Initial army freezes client | deferred `CreateAgent` queue -> scenario pacing -> group dependency -> per-tick budget -> verbose diagnostics state |
| Reinforcement missing/crash | initial-complete boundary -> reused index/generation -> late removal/death -> native immediate handler |
| Wrong hero/equipment | snapshot entry -> original/template IDs -> catalog/mirror resolution -> exact contract -> pre-spawn injection -> payload observation |
| Mount/rider mismatch | scenario mount policy -> paired entry IDs -> payload order -> mount link verification -> cleanup generation |
| Cannot start after deployment | phase -> commander readiness -> boundary ack -> scenario materialization ack -> assigned-peer set -> native warmup/hold |
| Siege AI waits forever | selected machine -> native controller collections -> deployment point -> detachment -> unused machine visibility/disabled state -> pathing/tactic |
| Result not applied | result file stability -> campaign ID -> result ID -> journal -> scenario aftermath -> campaign exit |
| Result applied twice | stable ID construction -> journal write timing -> retry path -> multi-stage aggregation |
| Second mission fails | mission-end reset -> static caches -> observer guards -> bridge files -> reused indices/transmission IDs |
