# Architecture

2026-11-12 occupied-helm correction is local eligibility only: exact weak-keyed
standing point, active current actor/friendly NPC, fresh actor/pilot identities and
server permission. Original server reach/occupancy/OnUse own actual displacement.
Keyboard menu adaptation reuses native visual orders and execution, without AI or
rendering replacement. [Authority boundary and limits](../../artifacts/verification/coastal-order-helm-live-20261112/RESULT.md).

## Original helm capture with remote possession — 2026-11-11

Only owned ShipControllerMachine.OnTick resolves original Main/IsMainAgent queries
to the authenticated selected peer actor. Canonical campaign PlayerTeam and global
getters remain unchanged. Original vacancy/reserves/connection/timer/transfer own
capture. Access may admit a connected vacant enemy hull; steering still requires
current allied ownership. Format4 transfers original helm/rudder presentation and
permission. Exact registered client machines cannot capture or auto-release; native
occupancy/action transport remains authoritative. [Verified boundary and limits](../../artifacts/verification/coastal-helm-authority-20261111/RESULT.md).

## Original oar presentation and occupancy — 2026-11-11

Native UseObject remains the sole client occupancy owner. Visual format3 transmits
original server machine sitting state without assigning agents. Exact registered
oars wait for a fresh revision after a pilot-object change before mirroring original
last-pilot/sitting fields. Original geometry/rowing actions remain; only audited
local seating/automatic-release decisions are guarded. Server simulation and generic
moving-standing-point updates remain unchanged. Both role updates are required;
old format2 is rejected. [Contract and limits](../../artifacts/verification/coastal-oar-presentation-20261111/RESULT.md).

## Original client naval agent presentation — 2026-11-11

The owned naval client composes original AgentNavalComponent without authoritative
NavalAgentsLogic/AgentNavalAIComponent. Exact component identity gates audited native
calls for equipment, statistics, damage/transfer checks and physics weight. Original
step/formation/jump/event behavior executes; foreign components retain original
instructions. This is an explicit dependency boundary, not an empty agents-logic
simulation or copied movement algorithm. Normal initialization remains engine-owned;
assignment changes refresh original formation-ship identity. [Implementation and verification limits](../../artifacts/verification/coastal-agent-presentation-20261111/RESULT.md).


## Naval logical characters and network identity — 2026-11-11

Owned naval server crew now uses per-entry BasicCharacterObject projections to feed
original hero/player predicates and captured statistics into the naval algorithms.
These objects are never registered. Two exact native writer call sites replace only
their character reference with the admitted registered template; all other native
payload fields remain original. MP class queries map the same exact owned logical
character to its template. This is an isolated naval exception to using the MP
template directly as server Agent.Character; it does not enable the global runtime
registry, change Game.PlayerTroop or alter other battle paths. Client identity and
payload formats remain unchanged. Native server/client spawn and original sole-
spawner/deployment acceptance remain required; current candidate is not installed.
See [original contracts and verified limits](../../artifacts/verification/coastal-troop-identity-20261111/RESULT.md).

## Naval selected-agent command authority — 2026-11-11

The server derives command ownership from exact current peer possession, the naval
crew ledger and the shared campaign commander/delegation resolver. A revisioned
grant admits only living ships' authorized formations. Commands are independently
revalidated. Death, disconnect, invalid phase, side/entry changes and mission result
revoke ownership. Local role failure disables the receiver and sends revocation
when no native packet write is in progress.

During fleet deployment, the campaign commander can assign an already materialized
hero to multiple hulls. The assignment belongs to the hull and is independent of
the native on-deck captain and helm. In active combat a synchronized peer controlling
the assigned hero receives the hull's order authority. The campaign commander keeps
authority where there is no such peer. The naval receiver verifies possession again
on each order. This extension applies only to the owned naval mission.

The client binds only matching living local Agent identity and admitted replicas.
It projects managed ownership into original naval controllers without client AI.
An owned coordinator composes/retires the original order view as authority changes;
selection overlays release it. Cleanup preserves replacement owners/controllers.
Server original AI handover failures propagate after remaining managed cleanup.
Canonical campaign team ownership remains unchanged. This source candidate is
not installed; native UI/deployment/full-cycle acceptance remains open.
See [verification and limits](../../artifacts/verification/coastal-order-lifecycle-20261111/RESULT.md).

## Naval campaign-relative ownership and local viewing side — 2026-11-10

The dedicated naval mission retains the captured campaign PlayerTeam throughout
peer side/spectator changes. Selection changes MissionPeer.Team and helm access;
original naval crew caches/ship assignments keep their startup TeamSide keys.
On the client the stock peer-team message still updates local PlayerTeam for
viewing and hostility. An exact current-owned naval Team.TeamSide prefix preserves
the manifest-relative key for the two combat teams only, independently of that
local view. Other teams/missions/roles use the stock getter. No static owner cache,
client simulation or native calls are introduced by this compatibility boundary.
See [server evidence](../../artifacts/verification/coastal-side-ownership-20261110/RESULT.md)
and [client evidence and limits](../../artifacts/verification/coastal-client-side-20261110/RESULT.md).
Native opposite-side/full-cycle verification remains pending.

<!-- naval-object-identity-20261108 -->
Runtime naval object identity: native creation maps root/direct children; the
manifest maps all nested IDs after native initialization, then reindexes existing
team detachments before bounds/ack. Preserve dictionary/data identities and native
cleanup. Server-confirmed local pilot exposes stock UI with autoUpdate=false;
client physics remains suppressed. D626's immediate sail action capture/authenticated
full native input/control revision routing is retained unchanged.

2026-11-09 installed6955A746/98F39BB6/private43B3FD49, native repeat pending.
Exact owned server composition now restores original TeamAINavalComponent,
NavalOrderControllers and offense/defense tactic options before fleet/crew spawn,
query expiry/reset and stock deployment. Do not globally enable detachment ticks.
Original scene wind/water helpers run once per owned role. All other battle
factories, roster/side/crew/result identities remain unchanged.

Server remains the sole simulation/crew/order authority. A separate bounded
presentation contract transmits primitive authoritative body kinematics and sail
state. Client uses only native render entities/cloth APIs, with no local actuator
update or force application. This keeps the original cloth animation while avoiding
duplicate simulation. Snapshot identity, strict ordered sail inventory, native
force enum, finite bounds, complete fragment assembly and revisions guard every
render transition. No campaign object or physics getter crosses JSON serialization.

The private v6 delta relative to v5 suppresses only the dedicated render-only
foam method and retains the other7355 predecessor bodies; earlier audited private
projections remain. This candidate does not alter private/native/resource files. Server body-frame capture is required for authoritative pose, but the old
global getter is not established as the movement root. Only bounded optional
runtime comparison can resolve the actual no-motion state.

2026-11-09 installed6955A746/98F39BB6/private43B3FD49; profiles/resources unchanged.
Spectator ownership crash corrected by exact current-owned SideNone spectator zero
power; retain foreign/noncanonical/null/noncurrent/wrong-side guards.104 actual
stock/query/tactic assertions pass; predecessor5819 reproduces actual query failure.
Compiled change ONLY GetTotalTeamPower;16365 server/22128 client methods unchanged.
Dedicated build49 warnings0 errors/install pass, no new live diagnostic/probe.
ACTUAL98F3 manual repeat: host110316/DS134384/session5f9901086f1e4085a58993f1ff7f9ce4,
opening977c15f569264bbcb0ad8c42e3a2f90c, original1v4/61v62/coastal07. Native login,
side/hero possession and fleet passed; user confirms movement/turning AND sail
visual toggle. Existing bounded trace proves native AI/oar/sail force, translating
and rotating physical body. ROWER RETURN FAILS; soldier drifts with jerks/off ship.
Server body moves while GetGlobalFrame remains initial; exact causal bridge still
under investigation (native deck/navmesh/standing-point and agent linkage). Do not
claim global getter explains every symptom or add arbitrary synchronization.
Normal exit restored campaign: fresh returned Map00:27:03Z matches both exact live
roles; completed checkpointC728F7E2/serviceCC0866FF at00:27:20Z,70 other saves exact.
Both roles then closed normally; authoritative CIM00:30:17Z proves zero roles. All older manifests,
including currentD875/A2 launcher, consumed. New native research in
coastal-crew-transform-20261109, no further production change/build yet. No auth
automation or sky.launch_app. Physical Esc stopped CUA; user explicitly restored work/control on this continuation. Full naval cycles0;
all22 original cases/gates retained, crew/boarding/combat/result/rewards/persistence
and repeat acceptance remain open.
Read [actual current native outcome](../../artifacts/verification/coastal-native-ai-visuals-20261109/team-power-contract/spectator-contract/NATIVE_RESULT.md).
Earlier pending/live notes below are historical.

<!-- naval-possession-20261108 -->
Native reciprocal ownership: MissionPeer is the normal managed entry point.
Any direct NetworkCommunicator.ControlledAgent fallback must guard reference
equality; native same-agent assignment is destructive (Game.dll121200/220D0).
Naval B64DE9EB corrects this without a new owner/state/protocol. Native remote
movement/look and user attack/weapon switch now pass; focused helm F remains open.


Naval selection/authority,2026-11-08: dedicated arena remains the sole crew and
ship owner. Existing shared selection UI/protocol chooses side and an exact living
entry,then possesses that existing agent. Health/equipment/casualty identity remain
unchanged. Native Agent.MissionPeer establishes None controller for the remote DS
agent and Player only on its owning client. Never follow it with local-SP takeover.
Captured player leadership is explicit native formation/ship captain before naval
deployment; surrogate MP character identity cannot supply campaign captainship.
Replica installs stock helm/oar stop-use cleanup and stock culling cache maintenance,
while physics ticks stay suppressed. Native6D/F0 proved94 identities/UI but failed
control and disconnected for Inactivity. D2/D549 placed hero at helm but retained
server station while client Player ownership detached it.72DAC710 always releases
the AI station with auto-attach before remote ownership; native station release and weapon wield confirmed, but attack/F still fail. Full native cycles0.


Native lobby death bookkeeping requires a respawn-period value even when the
co-op mission deliberately owns spawning without stock SpawnComponent. The scoped
guard provides bookkeeping period0 only for known owned server spawning and keeps
the complete native death/casualty/scoreboard/network callback. It does not add a
spawner or generate respawns. Actual naval server137992 crashed on this absent
dependency during disconnect,after client153184 had already initiated restoration.
Subsequent server122512 survived actual disconnect and fresh Map recovery. Its
explicit phase trace proves server naval-duel-runtime-failed caused the return;
the prior153184 initiating reason remains unproven.

Dedicated water rendering is separated at one private derived method: v5 replaces
ShipWaterEffects.PlaceParticles with ret because dedicated packages omit hull
render MetaMesh. Every other7355 private CIL body remains identical,including
floaters/water balance/naval physics and deployment caller/enabled state. Exact
versioned predecessor provenance and transactional backups prevent takeover of
foreign/modified scripts. Official client/native/resource payloads are untouched.
Detached dependency/migration tests do not establish native combat acceptance.

Naval boundary dependency, source/build/detached-verified2026-11-08: the original
boundary view-model requires a stock MissionBoundaryCrossingHandler event source.
Candidate99AFE9BC adds exactly one client-only handler, preserving default10s and
server authority. Actual constructor negative/positive controls and isolated
client init/tick/remove PASS; message dispatch/native lifetime acceptance remains
open. Latest native6C/host154008 options dependency is present, boundary handler
absent; user manually closed server151472. See the
[boundary correction](../../artifacts/verification/coastal-boundary-20261107/RESULT.md).

Naval client composition, source/build/detached-verified2026-11-07: the owned
CoopOpenSeaDuel mission uses its own view key. Native shared defaults plus17 audited
explicit client views preserve rendering/camera/status/markers and one MP escape/
options pair. The server remains sole ship simulation/input authority; scoped native
view prefixes prevent only the exact current replica's local SP movement/action
mutations. Existing network helm/sail/boarding transport is unchanged. No fake SP
team/campaign/naval-agents owner or single-callback null suppression. Native repeat
remains required; see the coastal-client-views verification report.
The client factory also owns the native mission options event component before its
escape/options views; this does not add a simulation or campaign lifetime owner.

The naval helper resolves types only from one exact already-loaded ordinary
assembly. Native CLR4 module loading can leave that assembly outside short-name
Type.GetType binding; no extra assembly is loaded by this resolver. Missing or
ambiguous identities reject before factory/input construction. See the
[loaded-view correction](../../artifacts/verification/coastal-loaded-views-20261107/RESULT.md).

<!-- interrupted-recovery-20261107 -->
Interrupted recovery, source/native-verified2026-11-07: default-off
`COOPSPECTATOR_HOST_CHECKPOINT_RECOVERY=1` with an ordinary absolute owned root
temporarily owns campaign lifetime only. It requires automatic capture/missions
disabled, no network/other owner, exact incomplete request/service/native metadata,
matching current progress/world/manager/original slot and no pending exact or
ambiguous result. It never supplies a battle outcome or simulation owner. Existing
public teardown/resume and durable abandonment/completion are reused once. Any
failed/partial native action stops without retry or fabricated completion.
Native host144788 passed; all71 saves exact. See the native recovery report.

Naval module identity, source/build-verified2026-11-06: the dedicated resource-only
adapter is now CoopNavalResources, replacing the longer CoopSpectatorNavalResources
directory to fit the shipping native XML loader's raw relative path budget. The
previous tree is preserved outside Modules by the controlled native-path staging.
The canonical client still owns official NavalDLC plus its XML-only catalog; both
dedicated alias IDs are rejected in the client startup layout. Naval identity
covers the alias/projection version, while base identity is unchanged. No gameplay
submodule, network authority, result owner or feature default changes. Native
acceptance of this installed retry remains pending; see the current host guide.


Host siege integration11/source-verified2026-11-03 extends the same transition owner
with detached standard on-walls siege values. No Mission/SiegeEvent/weapon reference
survives reservation release before campaign unload. Dedicated authority/spawner,
checkpoint world ownership and result journal are unchanged. After exact restoration,
both engine sides are validated before the stock campaign state API is called.
Live-mission clients retain their previous adapter. Native siege acceptance pending;
see HOST_CAMPAIGN_BATTLE_PARTICIPATION.md and verification11 RESULT.

Host participation, source-verified 2026-11-02: the approved opt-in host transition
owns exact pre-open capture, a fresh reusable service checkpoint, native game-mode
replacement and exact restoration. Dedicated remains the sole battle simulation
owner; native aftermath remains campaign-owned. Before destroying the MP game,
every issued request must settle and the owned LobbyClient must acknowledge Idle
after public Logout. AtLobby is not a released session. r10 proves automatic login
and two same-PID failure returns. r12 additionally proves two complete base field
victories, fresh repeated joins, same-PID restoration and native aftermath/map
return with one consumption per result. The same service slot was overwritten;
approved schema2 now binds storage to the exact serialized native world while
retaining runtime journal/result identity. Cross-reload source/contracts pass;
native r13 reload/reuse passes across fresh journal IDs and two full field cycles
in one host/dedicated pair. Schema1 canaries are preserved; ambiguous world IDs stop.
See [canonical host ownership and limitations](HOST_CAMPAIGN_BATTLE_PARTICIPATION.md).

b26 Naval resource initialization refreshes exact official primary material
templates once after alias texture activation and before first UI root. Source
templates predate activation and retain Native's binding; stock team-color copies
recompute theirs. The bounded catalog comes from the active alias's linked
TileSets/ValidMaterials.xml. Only existing diffuse texture identity is reassigned
through Material.SetTexture; host palettes/equipment/authority stay unchanged.
Campaign/dedicated/base/official/mixed contexts remain excluded by the role gate.

Shared base-module candidate: campaign-owned launch prepares verified local Windows
directory junctions from server SandBox/SandBoxCore to the running game's modules.
The server's native resource/module discovery is unchanged; no host data/native
authority crosses this filesystem boundary. Private server binaries/configuration
remain independent. See [ownership and migration](SHARED_SERVER_MODULES.md).

Auto-battle presentation uses the existing campaign-map mission, transporting the
current native host scoreboard as an exclusive CAS1/CMN12 display tree. It does not
start a dedicated combat mission or a client simulation. Detached stock movie
bindings have no simulation/action authority. Protocol71/bridge66 coherent roles
required. See CAMPAIGN_AUTO_BATTLE_WINDOW.md; native/fidelity acceptance remains open.

b292 settlement tooltip candidate extends the leased host-formatted tooltip path
with owner-bound prepared settlement sources, not campaign simulation on clients.
CMN11/protocol70/bridge65/tooltip6 requires coherent installation. Native property,
hero and string providers preserve native hidden-information rules; each peer
owns hover independently. Host command delegates are never copied. Read
CAMPAIGN_SETTLEMENT_MENU_OVERLAY.md for audit and remaining native gates.

Settlement top-panel b289 candidate uses prepared native host fields and ordered
portrait lists in CMN10/protocol69/bridge64. Clients own detached stock bindings,
local list browsing and render-only unregistered resources, with no campaign
commands or native SettlementMenuOverlayVM construction. See
CAMPAIGN_SETTLEMENT_MENU_OVERLAY.md; native/hover fidelity remains open.

Detached encounter-portrait candidate (2026-10-27): current host-disclosed crafting
definitions travel with the encounter menu. The client map mission owns
unregistered smithy-style items. A local thumbnail request supplies its Equipment
only to the stock renderer for its exact CharacterCode. Gameplay item state and
dedicated authority remain unchanged. No remote provider name, pointer or native
ID is admitted. Native rendering remains pending; see
[resource ownership](CAMPAIGN_CRAFTED_VISUAL_RESOURCES.md).

Current aftermath architecture uses CAF2, protocol65/bridge60/tooltip5/catalog10.
See [current checkpoint](HANDOFF_2026-10-25_AFTERMATH.md); older candidate notes below
are retained history. Local loot inspection and hero/gear projection are connected;
independent prisoner selection remains unwired.

2026-10-24 inspection candidate: per-client item/hero/equipment interests reuse
the existing leased tooltip channel. Dedicated and host independently admit current
published Loot rows; only the host reads campaign equipment. Full detached CAF2
cards return to the requesting peer, never as host-hover/shared selection state.
Tooltip format4, protocol63/bridge58 require coherent roles. Client hover/application
and native provider acceptance remain open; see the canonical aftermath document.

Aftermath source candidate (2026-10-23): the existing host Loot-mode PartyVM or
SPInventoryVM supplies a detached CAF1 binding tree; the client owns read-only
IViewModel adapters and copied stock movie layouts. Native campaign VMs/commands
are never constructed on the client. Final applied-result gates permit map-backed
presentation while the host is still choosing prisoners/loot. The existing atomic
menu channel carries CMN8/protocol61/bridge56. See
[aftermath ownership and validation](CAMPAIGN_MAP_AFTERMATH_SCREENS.md).

Siege overlay candidate b199: prepared host MapSiegeVM values cross the existing
atomic menu envelope (52/47/10,CMN7/CSO2). The client owns a detached VM and stock
movie on its menu layer; command methods are inert and production controller is
disabled. No campaign model/command objects cross the boundary. Movie lifetime
follows enclosing menu ownership; native visual/input acceptance is pending.

Siege-tent source candidate b191: the existing campaign visual is the sole source
of disclosed camp geometry/local frames. Clients instantiate their own tent/flag
entities and private banner materials in the replica scene; they do not access
campaign MapScreen caches or derive army strength. Reset invalidates texture
callbacks before removing owned geometry. Protocol51/bridge46/catalog10 carries
presentation only; no siege command authority is transferred. Native acceptance
is still required before claiming visual or lifecycle parity.

2026-10-22 bottom-bar source candidate: only the current host's prepared MapBarVM
supplies time, ordered statistics/navigation and visibility. Detached values cross
host bridge40; no native VM, callbacks or campaign commands cross this boundary.
Protocol45 now carries the bar and menu atomically to detached client values;
stock MapBar now has detached read-only client binding in source, not native
acceptance. Client owns its layer/movie/sprite lease and local camera/expansion;
host retains time/navigation/army authority. Hints remain pending. See
[native boundary and current evidence](CODE_MAP.md#native-bottom-bar-implementation-boundary-2026-10-22-research).

2026-10-17 map-event ownership (source candidate, protocol42/bridge37/catalog9):
the host's existing MapEventVisualsVM owns world-battle disclosure. Capture also
checks current MapEvent.IsVisible, excludes settlement events and copies only
bounded positions with snapshot-local IDs. Clients never enumerate campaign
events. Settlement event types instead come from admitted native nameplate VMs
and use the existing entity state path. Replica-owned stock movies/VMs project
the received presentation without creating campaign models. Snapshot-local IDs
must not be interpolated across updates. See
[source and native acceptance gates](CODE_MAP.md#world-battle-marker-native-boundary-2026-10-17-research).

Gated encounter portrait candidate (2026-10-17): the host owns observed pose and
disclosure; protocol40/bridge35 carries it with visible encounter parties. The
client creates only replica-specific thumbnail requests with pose-separated keys.
The stock image provider base/cache retains native resource ownership, and a
narrow request-scoped hook supplies the host pose without changing host RNG.
This introduces a non-copy-local client Native GauntletUI reference, no dedicated
dependency or battle authority change. Not deployed/native-accepted. See
[implementation boundaries](CODE_MAP.md#replica-portrait-rendering-candidate-2026-10-17).

Standalone land-conversation source extension: an exact native opening binds a
successful same-campaign map anchor. Only that mission's existing dialogue VM
can supply text/HUD; map native visuals are not read during the mission and no
client choice authority is added. Bounded mission scene/visible actor/camera
capture and owned rendering are connected in source, not native-verified.
See [ownership and verification limits](CAMPAIGN_MAP_MISSION_DIALOGUE.md).

Dialogue HUD candidate copies host-prepared display values, including native
hidden-strength substitutions and hidden-hero silhouettes. MP creates detached
presentation VMs only; stock widgets own thumbnails. No campaign-party object or
choice authority crosses the boundary. See [scope](CAMPAIGN_MAP_CONVERSATION_HUD.md).

The passive replica map is not a timed match. Its new lifetime guard keeps stock
match expiry from acquiring battle-end authority; campaign lifecycle or explicit
native mission ending still owns teardown. No transport or battle authority was
changed. See [candidate and evidence boundary](CAMPAIGN_MAP_LOBBY_LIFETIME.md).

Map hover presentation now has a detached host-authoritative frame/color record
(protocol 28/bridge 23/catalog 8). Clients own only the two decal entities in their
isolated replica scene, never native host visuals or battle-scene objects. Current
local pick admission controls display; catalog possession alone does not grant it.
Movement-target source now has a separate host recipe on the ordered state path
(29/24/8), repeated current-disclosure admission, fresh-revision gates and four
owned replica decal slots. Installed cmp-b43/native acceptance has not changed.
See [movement ownership](CAMPAIGN_MAP_MOVEMENT_TARGETS.md) and
[hover ownership and verification boundary](CAMPAIGN_MAP_HOVER_DECALS.md).

Tooltip local relay source now has a distinct launcher-inherited run GUID, exact
host/dedicated PID/start/path binding and fixed run-local files. It does not borrow
AutomaticCampaignMissions authority. The host polls on its owner thread; the
dedicated endpoint now receives exact-peer-gated requests from the native mission
controller. Local file binding is not remote-peer authentication. The client stock
presenter owns only a private marker registration and detached rows, never campaign
providers; global hide/unregister requires exact ownership. Native verification is
open. See [network ownership](CAMPAIGN_MAP_RESUME_2026-09-26.md#tooltip-native-network-candidate-2026-09-28-source-only)
and [presenter ownership](CAMPAIGN_MAP_RESUME_2026-09-26.md#tooltip-stock-presenter-candidate-2026-09-28-not-native-verified).

Current cmp-b10 host authority includes wall/preparation presentation (25/21/6).
Only disclosed host inputs cross the transport; clients apply to owned map roots
after level filtering and hide unknown/failed states. No local campaign simulation
or physical battle-scene mutation. See [implementation and bounded native result](CAMPAIGN_MAP_RESUME_2026-09-26.md#wall-and-siege-preparation-candidate-2026-09-27).

cmp-b9 authoring helper removal is owned-map initialization only, never campaign
or physical mission scene logic. Protocol remains 24/20/5. See
[scope](CAMPAIGN_MAP_RESUME_2026-09-26.md#fortification-authoring-helper-candidate-2026-09-27).

cmp-b8 level ownership: host reads its native visual selection after disclosure
admission; clients resolve semantic flags against their owned scene. Unknown state
keeps roots hidden; no local campaign state or guessed civilian defaults.
See [implementation and bounded result](CAMPAIGN_MAP_RESUME_2026-09-26.md#host-selected-settlement-levels-2026-09-27-bounded-native-result).

cmp-b5 static geometry ownership: only host-admitted settlement projections may
reveal client-owned roots. Camera/label visibility cannot grant admission. Missing
or ambiguous bindings stay hidden; no client campaign simulation or hidden queries.
See [candidate and limits](CAMPAIGN_MAP_RESUME_2026-09-26.md#static-settlement-geometry-admission-2026-09-27).

Map camera ownership (2026-09-27 candidate): host owns visible entities and the
reference frame; each client owns only its local follow/detached mode. Explicit
return is not a campaign command. Tracking/inspection comes from host state, not
client camera distance. See [behavior and evidence](CAMPAIGN_MAP_RESUME_2026-09-26.md#host-camera-following-and-settlement-presentation-2026-09-27).

## Automatic campaign mission ownership (source, native acceptance pending)

With both map and automatic-mission opt-ins, the supported campaign-owned server
launcher establishes a fresh process-bound local session. `CoopCampaignMissionHost`
owns campaign intent and exact applied-aftermath proof; `CoopCampaignMissionChannel`
owns bounded atomic transport and detached identity/freshness admission;
`CoopCampaignMissionServer` alone dispatches map/battle transitions through the
native ListedServer manager. Existing battle behaviors still own battle completion
and ending. Campaign legacy start/end and hero-creator paths cannot issue competing
commands during a bound session. Default behavior remains unchanged when disabled.
See [source details and open native gates](CAMPAIGN_MAP_AUTOMATIC_LIFECYCLE.md).

Local file ownership (2026-09-09): CoopAutomationRuntimeBridge.ResolveCoopFolderPath delegates to the pure runtime contract with a lazy production Documents provider. Exact field smoke selects only its validated local state/bridge directory; disabled/non-smoke callers retain the original directory. All shared module Documents factories now use this boundary, including optional diagnostics and helper modes. Phase remains under state/phase. The runner owns sentinel creation; the server independently admits its bytes and observes real result suppression. Attempt-v2 evidence explicitly describes local preservation and no personal-result access. [Source map and validation](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#11-local-only-file-isolation-2026-09-09).

The default-off FieldDedicatedSpawnSmokeV1 profile binds an immutable run-owned field roster before the existing dedicated bootstrap opens CoopBattle / MultiplayerBattle. A dedicated-only observer reads native materialization once at PreBattleHold and requests normal early abort with result suppression. Physical spawn authority and disabled production paths are preserved. See [M4 field spawn smoke](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md); native proof remains pending.

Last source verification: **2026-08-28**
Last automation-control source verification: **2026-09-02**
Last automation-control live verification: **2026-09-02**

## System objective

`BannerlordCoopSpectator3` projects a live single-player campaign encounter into a multiplayer mission without surrendering the campaign's exact identity and aftermath rules. The campaign host captures the encounter, a dedicated server simulates the mission authoritatively, remote clients join the exact scene safely, and the result is applied back to the original campaign exactly once.

The implementation deliberately combines native Bannerlord systems with narrow cooperative adapters. It does not implement a replacement engine, a fully replicated campaign, or a second custom agent-spawn simulation.

## Runtime roles and authority

| Role | Owns | Must not own |
|---|---|---|
| Campaign host | Campaign state, encounter detection, battle snapshot construction, dedicated launch/notification, final campaign writeback | Authoritative remote mission simulation after handoff |
| Dedicated server | Mission topology, teams, native physical spawns, AI, combat, deployment, phases, control, casualties, final result | Campaign mutation |
| Remote client | Safe scene loading, local rendering, UI, player intent, acknowledged materialization, controlled-agent presentation | Physical spawn authority, campaign truth, result authority |
| Local file bridges | Same-machine coordination, command requests, status, result exchange, diagnostics | Network truth for remote mission peers |
| TCP prototype layer | Host/listener state and campaign-level start notifications | Mission agent/state synchronization |
| Bannerlord mission network | Pre-mission contract and in-mission authoritative messages | Direct campaign persistence |

## High-level component graph

```text
SubModule.cs (client/campaign startup)
  |-- CoopRuntime / NetworkManager -------------------- TCP host-state/start channel
  |-- BattleDetector --------------------------------- capture + launch + writeback
  |-- CoopLobbyAutomationController ------------------ default-off run-scoped lobby intent
  |-- Harmony patches -------------------------------- native compatibility boundaries
  |-- campaign behaviors ----------------------------- dispatcher/journal/hero/map prototype
  `-- optional game-mode registration

DedicatedServer/SubModule.cs
  |-- game-mode registration and official Battle override
  |-- exact-scene and runtime safety patches
  |-- delayed mission observer ----------------------- attach after native mission stabilizes
  `-- CoopMissionSpawnLogic + CoopMissionNetworkBridge

Mission mode
  |-- native multiplayer lobby/battle/deployment behaviors
  |-- CoopMissionNetworkBridge ----------------------- authoritative mission transport
  |-- CoopMissionSpawnLogic -------------------------- server runtime owner
  |-- scenario-specific runtime/controller
  |-- CoopBattlePowerNetworkController
  `-- client views/selection UI

BattleSnapshotMessage
  |-- scene/topology/atmosphere
  |-- sides -> parties -> ordered troop entries
  |-- identity/body/equipment/mount/combat profile/perks
  |-- siege context and engine state
  `-- campaign binding and casualty policy
```

## Startup composition

### Client and campaign assembly

`SubModule.cs` is the client/campaign entry point. On load it:

- resets exact-runtime process state;
- initializes `CoopRuntime.Network` and `BattleDetector`;
- subscribes network handlers;
- applies attribute and manually grouped Harmony patches;
- registers available multiplayer modes when `HAS_GAMEMODE` is compiled;
- installs assembly-load reapplication for targets loaded after the module.

On campaign start it registers:

- `HostStateBroadcaster`;
- `SpectatorStateReceiver`;
- `ClientBattleNotification`;
- `MainThreadDispatcherPumpBehavior`;
- `BattleResultWritebackJournalBehavior`;
- `PlayerHeroCreationCampaignBehavior`;
- the campaign-map prototype publisher only when explicitly enabled.

For non-campaign games it installs cooperative wrappers for agent stats, strike magnitude, damage application, mission difficulty, and battle morale.

Notable client patch state:

- main `BattleShellSuppressionPatch` application is disabled because the broad mission-loading interception caused native access violations;
- diagnostics-only siege client loading hooks remain enabled;
- the finished-loading readiness gate is enabled;
- experimental late-join hooks for `HandleLateNewClientAfterLoadingFinished`, `SendAgentsToPeer`, and `SendMissilesToPeer` are disabled;
- exact bootstrap, pre-spawn loadout, network-object bootstrap, culture/class compatibility, and display-name consumers are enabled.

### Dedicated assembly

`DedicatedServer/SubModule.cs` is compiled only by the dedicated project. It:

- registers cooperative modes and overrides official `Battle` with `CoopBattle`;
- applies dedicated-compatible Harmony patches;
- registers SandBox scene-script types needed by exact campaign scenes;
- probes scene/runtime state when diagnostic flags are enabled;
- keeps a mission observer that waits for a stable native mission before attaching cooperative behavior owners;
- installs the same five mission-model wrappers used by the client assembly;
- integrates with the dedicated web-panel path.

The dedicated observer skips normal battle startup for hero creator and campaign-map prototype modes. For a battle mission it can attach `CoopMissionNetworkBridge` and `CoopMissionSpawnLogic` dynamically, then run their dedicated bootstrap/observer ticks.

The dedicated build enables the narrowed battle-shell suppression behavior, but the dangerous manual mission-load bypass remains disabled inside the patch. This is not equivalent to the disabled broad client hook.

## Mission-mode architecture

### General cooperative battle

`MissionMultiplayerCoopBattleMode` is the primary mode for field, village, sally-out, hideout-adjacent land, and other campaign-derived battle shells.

It chooses the native multiplayer shell by scene context:

- campaign/battle-map scene: `MultiplayerBattle`;
- non-battle-map fallback: `MultiplayerTeamDeathmatch`.

It resolves `SiegeAssaultMissionOpenBridge` before opening the mission. Exact siege assault with deployment is delegated to `MissionMultiplayerCoopSiegeAssaultWithDeploymentMode`.

The server behavior set is native-first: lobby, custom battle behavior, timer, team selection, mission boundaries, polls/admin, optional native helpers, cooperative network bridge and battle-power controller. `CoopMissionSpawnLogic` is deferred on dedicated runtime so the observer can attach it after mission stabilization; it can be inserted directly outside that path.

The client behavior set adds native client battle/visual/equipment/team/boundary helpers plus cooperative network/power behaviors and views. Battle-map clients intentionally keep `MissionLobbyEquipmentNetworkComponent`, because native Gauntlet loadout initialization dereferences it.

Scenario-specific commander deployment support is appended for field, village, sally-out, and generic land contracts.

### Siege assault with deployment

`MissionMultiplayerCoopSiegeAssaultWithDeploymentMode` wraps native `SiegeMissionWithDeployment` behavior rather than simulating siege deployment from scratch.

The stack includes native warmup, battle timer, siege interaction, siege spawn, team selection, boundaries, siege engines, deployment handlers/controllers, and cooperative runtime layers. On the client, the siege lobby equipment component and single-player formation-marker UI remain disabled by feature policy, while the custom cooperative selection overlay remains enabled.

The server remains the only physical spawner. Initial siege client materialization is paced and acknowledged; later reinforcement waves remain native. The old staged custom reinforcement system is present but disabled.

### Isolated modes

- Day and night hideouts use separate modes, contracts, controllers, and scene manifests. The night path adds ambush signaling and phase control.
- Hero creation uses a dedicated mission network and a file-backed campaign request/result bridge.
- The campaign map prototype has isolated network, rendering, bridge, and scene-load state and is disabled by default.
- `TdmClone` code remains for experimentation, but its feature switch is off.

### Campaign-map replica and dialogue projection

Settlement occupant badge source update (2026-09-28): the campaign alone admits
the native in-range settlement party grid. Bounded kind/bandit/clan-banner data
crosses the existing catalog (wire26/bridge22/binary7), not full party/roster
objects. Nonempty badge updates require chunked catalog transport; range loss
clears the client projection. The client owns passive native-grid binding items,
not campaign events/parties or choice authority. Native acceptance pending; see
[current candidate](CAMPAIGN_MAP_RESUME_2026-09-26.md#settlement-occupant-badge-candidate-2026-09-28).

Nameplate dependency boundary (2026-09-26 source candidate): only the campaign
publisher calls installed `SandBox.ViewModelCollection.SandBoxUIHelper` to resolve
native healthy/wounded/prisoner text and attached-army aggregation. The client
assembly references it with `Private=false`; the dedicated assembly does not.
Multiplayer consumes bounded host-localized strings, not campaign roster objects.
This does not change authority or enable client campaign actions. Build-verified,
not runtime-verified; see [current evidence](CAMPAIGN_MAP_RESUME_2026-09-26.md).

The campaign process is the sole source of truth for the map replica. `CoopCampaignMapPrototypePublisherBehavior` publishes only objects already visible to the host, their bounded display/catalog and dynamic state, and the currently rendered map-conversation text. The local file bridge is a same-machine handoff to the dedicated process; it is not remote network authority.

For dialogue, `CoopCampaignMapConversationCapture` reads the already formatted native `MapConversationVM.DialogController` owned by `GauntletMapConversationView`. It does not advance the conversation, invoke an answer, or reconstruct campaign dialogue rules. Barter is outside the current milestone and projects as inactive. Unavailable or structurally invalid native state fails closed to an inactive dialogue.

The separate `CoopCampaignMapConversationTableauCapture` now optionally reads the host's initialized rendered actors during dialogue capture instead of querying hidden rosters, keeping camera/body/equipment/color data separate from campaign authority (2026-09-26 source). The descriptor crosses bridge schema 17 and protocol 21 in the same atomic dialogue payload. Unavailable visuals retain text-only dialogue. The client scene owner described below now consumes that descriptor with independent scene/lifecycle ownership; it never initializes the native campaign tableau cache or creates physical mission agents. Initial action capture is not full live animation/audio synchronization. This source candidate is not deployed/live-verified.

The dedicated `CoopCampaignMapPrototypeNetworkController` assigns its own monotonically increasing dialogue revision and prepares a bounded binary payload containing all text/options and optional tableau. A server-only chunk message carries at most 256 payload bytes, paced at two chunks per peer per tick over the native reliable channel. The client validates metadata, hash, bounded decompression, embedded revision and all content before publishing one complete dialogue. New revisions replace unfinished transfers; late join gets the current state, and disconnect/mission reset clear owned queues. No client answer message exists. The previous single text-header/option wire messages are replaced, so all roles need coherent protocol 21 binaries.

`CoopCampaignMapConversationView` renders the accepted projection with the native `SPConversation` movie in the isolated multiplayer mission. Answer commands are deliberately no-op: the campaign host remains the only actor that can select a response. The separate hideout boss-conversation path is unchanged.

The source candidate now also owns `CoopCampaignMapConversationTableauView`: a passive scene layer, separate scene/camera/agent-renderer controller, and up to three visual-only actors. Equal descriptors preserve this scene across text updates; replacement, close and mission-screen finalization dispose owned resources. Readiness is polled with a monotonic 15-second limit and optional failures retain text. The layer does not clear the scene automatically; the owner detaches rendering before clearing its own native resources. No shared native campaign tableau/cache or physical-agent lifecycle is used. This renderer is build/test-verified only; initial-action data still lacks continuous facial/reaction/audio parity.

## The battle snapshot

`BattleStartMessage` carries launch metadata and a `BattleSnapshotMessage`. The snapshot is the cross-process logical description of the encounter.

Top-level data includes:

- `BattleId`, `InstanceId`, campaign-binding version, campaign ID, and casualty rules;
- exact scene, map patch, terrain direction, mission shell, battle size, corpse/mount/wave limits;
- scenario kind and siege subtype/context;
- time of day, weather, atmosphere, difficulty, and player side;
- crafted weapon definitions;
- attacker/defender sides and frozen captain data.

Each side contains culture, banner, appearance, morale, parties, and mission-ready entry order. Each party carries campaign identity, role/modifier/perk data, and troop entries. Each troop entry can carry:

- stable entry/party/side IDs and count/wounded state;
- original campaign character and multiplayer-safe spawn-template IDs;
- hero identity, name, body, age, gender, culture, banner, and combat profile;
- complete equipment slots, modifiers, amounts, crafted-item keys, and mount data;
- server pre-spawn contract flags and perk information.

`BattleSnapshotRuntimeState.SetCurrent` normalizes the snapshot, builds lookup projections, annotates spawn contracts, and exposes the current in-memory view to mission systems.

## Communication architecture

### TCP coordination layer

`NetworkManager`, `TcpClientConnection`, and `TcpLineProtocol` provide a small line-based TCP channel. Campaign behaviors use it for host state and start notification. Work scheduled from the network thread is marshalled through `MainThreadDispatcher`.

This layer predates the full mission transport. Avoid extending it with agent-level or mission-authority state.

### Pre-mission topology layer

`CoopPreMissionTopologyNetworkComponent` is inserted before the base network component. The server advertises a compact contract containing the scene/mode/scenario facts required to decide whether a client may open the mission.

The client defers native `LoadMission` or `InitializeCustomGame` until a matching contract activates. A mismatch or ten-second timeout triggers a controlled abort instead of opening a potentially incompatible campaign scene.

`CoopPreMissionTopologyRuntimeState` owns the active contract, schema/hash validation, a five-minute contract lifetime, and scene/battle-index matching. `PendingBattleMissionStartupState` carries scenario context across the deferred open boundary.

### In-mission layer

`CoopMissionNetworkBridge` owns the main Bannerlord mission-message protocol. It transports:

- the full battle snapshot;
- entry availability/status;
- authoritative materialized agent-index to entry-ID mappings;
- player selection, spawn, lifecycle, and control state;
- battle phase and battle power;
- commander formation/deployment state;
- siege-machine, siege-object-ID, ladder, and boundary state;
- scenario-specific initial materialization readiness;
- reconnect-finalization readiness;
- the disabled experimental materialized-reinforcement batch protocol.

Full snapshot transport V2 is always selected in current source. It uses schema version 1, a manifest, compressed chunks, an initial four-chunk window, at most eight in-flight chunks per peer, range acknowledgements every four new chunks, retry timers, a completion acknowledgement, integrity checks, and abort messages.

The full snapshot is validated against the already accepted pre-mission contract. A mismatch is terminal for the mission; it is not silently repaired.

### File bridges

Most persistent bridge files are stored below:

`Documents\Mount and Blade II Bannerlord\CoopSpectator`

Key files:

| File | Direction/purpose |
|---|---|
| `battle_roster.json` | Campaign host to dedicated initial battle payload |
| `battle_result.json` | Dedicated authoritative result to campaign host |
| `battle_entry_status.txt` | Current entry availability/status |
| `battle_phase_status.txt` | Current battle phase/status |
| `battle_phase_start.request` | Local start-battle request |
| `battle_select_side.request` | Local side selection request |
| `battle_select_troop.request` | Local troop/entry selection request |
| `battle_select_spectator.request` | Local spectator request |
| `battle_selection_current.txt` | Current local selection projection |
| `battle_spawn_now.request` | Local immediate-spawn request |
| `battle_force_respawnable.request` | Local respawn-state request |
| `hero_creation_request.json` / `result.json` / `progress.json` | Campaign and hero-creator mission exchange |
| `campaign_map_prototype_*.txt` | Prototype host/catalog/dynamic map state |
| `role_matrix_stream_progress.txt` / `role_matrix_unsafe.csv` | Synthetic role-matrix tooling |
| `battle_agent_spawn_trace.txt` | Opt-in exact spawn trace |
| `battle_entry_compatibility.txt` | Exact entry compatibility report |
| `battle_runtime_bundle.txt` | Diagnostic bundle/path manifest |

`HostSelfJoinRedirectState` uses temporary marker files instead of the Documents bridge folder.

The initial battle-test client-control bridge is deliberately separate from production battle bridges. It uses `%TEMP%\CoopSpectator\Automation\<RunId>\commands\client-join.request.json` and `state\client-join.status.json`, binds the intent to a token hash and loaded module hash, and writes status with strict atomic replacement. It is orchestration state only: it requests a normal lobby join but does not own network truth, battle readiness, mission phases, or results.

`AtomicBridgeFileIO` is the common safe-write/read helper. Preserve stable-read and atomic-write semantics for JSON/status bridges; partial reads can corrupt startup or writeback decisions.

### Battle-test automation control plane

Milestone 2A adds an isolated non-runtime control plane below `%TEMP%\CoopSpectator\Automation\<RunId>`. It does not replace any campaign, dedicated, mission-network, battle-phase, spawn, result, or writeback authority.

`scripts/Invoke-CoopTest.ps1` is the only current general runner entry point. For non-runtime `Doctor`, `Contracts`, and `CompileOnly`, source-prepared runtime `Feasibility`, aggregate-owned campaign `Record`, `Inspect`, and `Recover`, and exact-run `Cancel`, it owns:

- a fresh exact run root and exclusive runner lock;
- manifest schema 1, protocol 1.1 capability gates, and backward-readable protocol 1.0 requests;
- a random nonce whose SHA-256 fingerprint, never plaintext, is persisted;
- the `Runner/runner-01` role instance, process identity, capabilities, lease/heartbeat, atomic status, and ordered events;
- categorized artifacts, assertion records, stable terminal outcomes, and non-pass reproduction metadata.

`CoopAutomationRunContract` defines the cross-role identity and compatibility model, while `CoopAutomationProtocolFileIO` defines the verified local same-volume file semantics. Protocol 1.1 adds explicit `RoleHealthV1`, `CancellationV1`, `RecoveryV2`, and `FailureEvidenceV1` capability negotiation without reinterpreting historical 1.0 payloads. The client-join request retains schema 3 compatibility with exact `Runner/runner-01 -> MultiplayerClient/multiplayer-client-01` identity and explicit native platform-login evidence.

Milestone 2B.1 adds `CoopAutomationRuntimeContract` and `CoopAutomationRuntimeBridge`. An explicitly enabled role must validate the exact run root, token, expected loaded assembly SHA-256, and `Suppress` result policy before publishing `ModuleReady`. The aggregate runner records a local server only after verifying that the requested UDP endpoint belongs to the exact dedicated process or its descendant. The client then revalidates a token-bound run-scoped owner record, live PID/path/start time, and UDP endpoint instead of trusting or mutating the production host marker.

The dedicated server does not bind/list the local endpoint before native `start_game`. Therefore the external `Feasibility` runner may authorize a minimum vanilla `TeamDeathmatch` bootstrap only after dedicated loaded-hash and result-suppression gates plus an authoritative readiness acknowledgement. The clean `70a40db` rerun proved that `ModuleReady` is published from `OnSubModuleLoad` before the native `IGameNetworkHandler.OnHandleConsoleCommand` path is ready. Revision 10 then established immediate provisional process ownership, bounded exact identity promotion, and exact cleanup.

Clean published-revision run `m2b2c-client-handoff-live-20260831-01` live-verified that ownership/cleanup path but disproved the next transport assumption: the starter created or rebound a native console while redirected stdout/stderr remained empty, and its PID-correlated `rgl_log` did not contain the `Console.WriteLine` readiness text.

Milestone 2B.2D adds `CoopAutomationDedicatedControlContract` and `CoopAutomationDedicatedControlBridge`. The bridge observes the public `InitialListedGameServerState.OnActivated` lifecycle event, publishes run/token/hash/process-bound readiness, claims one fixed allowlisted bootstrap request atomically, invokes `GameNetwork.HandleConsoleCommand` from the dedicated main tick, and verifies native option, usable-map, and listed-server state before publishing seven ordered acknowledgements. Redirected standard handles and native logs are supplementary only. Run `m2b2d-live-feasibility-20260901-01` runtime-confirmed dedicated SHA-256 `BD328AAC4F2A64C28D3EDCE28BCE3D72FF164BDAF817D9460B302ED538702A78`, all seven acknowledgements, native `start_game`, UDP ownership, real client launch, and the client loaded hash. Revision 12 corrects the aggregate UTC/process-handoff defect exposed before lobby connection. Clean rerun `m2d-live-r2-01` then confirmed that correction plus graceful exact cleanup and exposed the next source boundary: `TaleWorlds.MountAndBlade.NetworkMain` is defined by `TaleWorlds.MountAndBlade.dll`, not `TaleWorlds.MountAndBlade.Multiplayer.dll`. The default-off client adapter now resolves the exact defining assembly and fails distinctly for missing assembly/type/property evidence. This shared bootstrap and lobby path precede all battle adapters and have no campaign fixture, cooperative battle authority, campaign result publication, or L2/L3 evidence status. See [BATTLE_TEST_AUTOMATION_M2B2D_DEDICATED_CONTROL.md](BATTLE_TEST_AUTOMATION_M2B2D_DEDICATED_CONTROL.md).

Published native-login run `m2e-live-r1-01` loaded exact client SHA-256 `8089FC9FF0DB230AC358D4B5DDE611B73FEEBA16E6B7BFF3EB3126866E7C1FBB`, resolved the exact `NetworkMain.GameClient`, invoked one gated `LobbyState.TryLogin()` task, reached `AtLobby`, and completed 52 successful custom-server-list responses. It did not click UI, store credentials, bypass platform authentication, or retry blindly. No entry passed every selector, but retained evidence did not include list-entry fields and therefore cannot prove server absence. Installed-runtime inspection found that the runner conflated scene `Map` with the separate serialized `UniqueMapId` field. Runner-only correction `e55f1bd` omits that optional filter when no authoritative native value is available while retaining run-unique name/port/game-type, singular-match, and owned-host gates.

Clean corrected-selection run `m2e1-live-r1-01` selected the exact run-owned server and proved native join through `GameNetwork.StartMultiplayerOnClient(...)`, but remained at non-terminal `JoinAccepted`. Installed-runtime IL inspection located the missed observer at an absent historical lobby signature. Corrections `d1af692` and `3fdcda3` moved notification to the actual lowest-level post-rewrite boundary and retained timeout evidence. Clean published compile `m2e1-handoff-pub-compile-20260901-01` from `a7bd528` produced client SHA-256 `7CC2D759806D2F02D8BEBA15BCBC01EF61DDE4975004728F3D7E6C8332977E97`, and controlled transaction `m2e1-handoff-stage-r1` installed only its DLL/PDB while retaining the complete prior client tree. Clean run `m2e1-handoff-live-r1-01` then loaded that exact client, observed the post-rewrite `NetworkHandoff`, reached terminal `Connected`, retained native join success plus server `CreatePlayer`, returned `Pass`, and completed exact graceful cleanup. Because this connection gate precedes every mission adapter, the finding, correction, and proof are shared by every battle type.

The external aggregate remains responsible for evidence and cleanup. The runner preserves terminal client status through thrown wait failures and a validated cleanup fallback; after `3fdcda3`, it also preserves the last validated non-terminal status on external timeout while retaining the timeout outcome. It inventories exact client-PID native logs separately from dedicated logs before cleanup completes. Neither evidence correction changes native login authority or campaign/battle authority.

Milestone 2B.3A implements the remaining runner-safety boundary in source and contracts: dedicated/client heartbeat and progress projection, monotonic health timing, distinct `NoHeartbeat`/`NoProgress`, canonical shared-resource locks, exact aggregate cancellation, `RecoveryV2`, and owned structured crash/modal/hang evidence. Clean run `m2b3a-live-r1-01` live-confirmed role health, exact identities, connection, graceful cleanup, result isolation, and passing-path crash/hang absence, while exposing one concatenated lock record. The corrected architecture constructs those ids in a tested core function and validates expected/acquired cardinality before product launch. Clean published run `m2b3a-lockfix-pub-c-01` passed 22/22, and `m2b3a-live-r2-01` then acquired and released the exact six independent resources while repeating the complete passing connection/cleanup evidence. These mechanisms reuse the existing client and dedicated application ticks, remain automation-profile gated, and add no battle adapter. Milestone 2B is complete; Milestone 3 fixture work may begin under a separately approved plan. See [BATTLE_TEST_AUTOMATION_M2B3_SAFETY_CLOSURE.md](BATTLE_TEST_AUTOMATION_M2B3_SAFETY_CLOSURE.md).

Milestone 3A adds `CoopAutomationFixtureContract` and `CoopAutomationFixtureRecorder` without adding a second scenario or serializer authority. The only production integration follows the existing `BattleRosterFileHelper.WriteRoster` `File.WriteAllText` boundary. Under both the valid automation profile and a separate fixture-record flag, the recorder reads the exact resulting bytes, verifies the loaded module identity, admits only an ordinary mixed SCN-001 field snapshot with two populated sides plus infantry, cavalry, and a hero/captain, and writes immutable run-scoped payload/metadata/status artifacts. Other battle adapters are observed only to reject them from this first-slice capture; their production paths are unchanged. Disabled recording performs no recorder I/O. This architecture is source/contract and compile-verified only; no real fixture or L2/L3 evidence exists yet. See [BATTLE_TEST_AUTOMATION_M3_FIELD_FIXTURE.md](BATTLE_TEST_AUTOMATION_M3_FIELD_FIXTURE.md).

Milestone 3B adds `scripts/Start-CoopFieldFixtureCapture.ps1` and the aggregate `Record` command. Exact installed-1.4.8 launcher inspection establishes the fixed direct campaign shape rather than reusing the multiplayer wrapper. The aggregate requires clean local/upstream source, explicit installed client identity, free runtime resources, `Suppress`, a fresh run root, and shared locks; the child validates that contract again before inheriting the nonce only through its environment. Provisional campaign ownership precedes fallible process enrichment. The aggregate accepts only exact run/fixture/hash/revision/game-version status and metadata, treats non-field `Skipped` as retryable within the same campaign process, stops after an accepted payload, discovers only exact descendants, performs identity-bound cleanup, and retains PID-correlated logs plus protected-result evidence. The first diagnostic capture exposed two stale independent-runner literals; correction `baf5c69` aligns them with the canonical C# constants and guards that parity. Clean run `m3b-live-capture-02` then recorded and independently hash/length/provenance/qualification-validated one private exact ordinary-field payload, preserved the protected result, and left no product process or port listener. This layer does not edit launcher configuration or saves, start a multiplayer client, require a full battle, sanitize the payload, provide an independent content oracle, or claim L2/L3. See [BATTLE_TEST_AUTOMATION_M3_FIELD_FIXTURE.md](BATTLE_TEST_AUTOMATION_M3_FIELD_FIXTURE.md).

Milestone 3C keeps the exact raw capture and its broader run root private, then creates a distinct shareable authority rather than relabeling the raw bytes. `scripts/New-CoopSanitizedFieldFixture.ps1` is pinned to the independently reviewed private SHA-256, refuses source overwrite/nonempty output/implicit repository output, replaces campaign-derived identities deterministically, preserves static game replay content, and emits only a sanitized payload plus linked metadata. A separately authored oracle owns expected counts, composition, references, equipment, and evidence limits. `CoopAutomationFixture.ContractTests` verifies the three-file repository allowlist, privacy patterns, both provenance hashes, production-schema deserialization, first-field admission, independent values, and non-field mutation rejection. The sanitizer is byte-stable across Windows PowerShell 5.1 and PowerShell 7. This is a contract-replay authority only; runtime mission ownership remains with Milestone 4.

The compile-only build plane is separate from both installed modules and repository module output folders. `Directory.Build.props` redirects all build/package state below the run root only when `CoopCompileOnly=true`; both main project files independently suppress their deployment targets in that mode. Normal developer builds retain their historical deployment behavior because the property defaults to false.

## Exact agent transfer architecture

The exact-agent path separates logical identity, spawn preparation, physical creation, client replay, and post-spawn authority:

1. The snapshot resolves a stable troop entry.
2. `ExactTransferContractBuilder` builds body, equipment, mount, peer, wield, control, cleanup, and spawn policy.
3. `ExactTransferContractValidator` rejects incomplete or inconsistent contracts.
4. `ExactTransferContractRuntimeCache` and `ExactTransferRuntimeState` retain per-entry progress.
5. `ExactCampaignPreSpawnLoadoutPatch` modifies `AgentBuildData` before native `Mission.SpawnAgent`.
6. Native server logic creates the physical agent and sends the native network message.
7. `BattleMapSpawnHandoffPatch` observes, defers, groups, and replays initial client creation in scenario-specific paced corridors.
8. The authoritative materialized-entry mapping binds agent index/generation to stable entry identity.
9. Peer ownership, equipment, mount link, commander state, death, and cleanup advance the exact-transfer state machine.

The active architecture deliberately keeps `EnableExactCampaignRuntimeObjectRegistry=false` and `EnableExactCampaignPreSpawnLoadoutInjection=true`: multiplayer-safe character identities remain in the network layer, while exact body and equipment are inserted before native spawn.

## State ownership

| State | Primary owner |
|---|---|
| Current battle snapshot and projections | `BattleSnapshotRuntimeState` |
| Pre-mission contract | `CoopPreMissionTopologyRuntimeState` |
| Deferred mission start | `PendingBattleMissionStartupState` |
| Battle phase | `CoopBattlePhaseRuntimeState` |
| Peer side/entry authority | `CoopBattleAuthorityState` |
| Selection intent/request | `CoopBattleSelectionIntentState`, `CoopBattleSelectionRequestState` |
| Spawn intent/request/result | `CoopBattleSpawnIntentState`, `CoopBattleSpawnRequestState`, `CoopBattleSpawnRuntimeState` |
| Peer lifecycle and reconnect | `CoopBattlePeerLifecycleRuntimeState`, `CoopBattlePeerReconnectState` |
| Composed peer session view | `CoopBattlePeerSessionState` |
| Controlled agent mapping | `CoopBattleAgentControlRuntimeState` |
| Exact per-entry transfer | `ExactTransferContractRuntimeCache`, `ExactTransferRuntimeState` |
| Result de-duplication | `BattleResultWritebackJournalBehavior`, campaign guard contracts |
| Automation run identity/lease/outcomes | `CoopAutomationRunContract`, `scripts/Invoke-CoopTest.ps1` |
| Automation file publication | `CoopAutomationProtocolFileIO`, runner atomic JSON/JSONL helpers |
| Exact field-fixture admission/integrity | `CoopAutomationFixtureContract` |
| Default-off exact campaign-roster recording | `CoopAutomationFixtureRecorder`, post-write `BattleRosterFileHelper.WriteRoster` hook |
| Aggregate-owned private field-fixture capture | `scripts/Invoke-CoopTest.ps1 -Command Record`, `scripts/Start-CoopFieldFixtureCapture.ps1` |
| Reviewed shareable field-fixture derivative | `scripts/New-CoopSanitizedFieldFixture.ps1`, `Tests/Fixtures/Automation/field-current` |
| Independent committed field-fixture oracle | `Tests/Fixtures/Automation/field-current/fixture.oracle.json`, enforced by `CoopAutomationFixture.ContractTests` |

Many owners are static and process-wide. Mission transition cleanup is therefore architectural, not cosmetic.

## Feature configuration

Current source defaults in `Infrastructure/ExperimentalFeatures.cs`:

### Enabled stable/current paths

- custom cooperative selection overlay, including siege replay;
- early native siege team bootstrap;
- initial native siege spawn-logic bootstrap;
- field-materialized siege replay compatibility;
- full native siege army spawn;
- field, village, siege-assault, and siege-ambush initial materialization;
- exact siege campaign scene-initializer profile;
- custom selection movie load;
- direct campaign battle scene runtime;
- exact native army and object-catalog bootstrap;
- runtime item registry;
- campaign-character multiplayer hero-class fallback;
- exact pre-spawn loadout injection;
- battle-map client equipment network component.

### Disabled experiments/isolation paths

- custom `TdmClone` experiment;
- siege single-player formation-marker UI;
- siege lobby equipment component;
- siege server team bootstrap in the later battle-flow phase;
- staged materialized siege reinforcements;
- runtime character/hero-class object registry.

### Explicit opt-in paths

- campaign map prototype: `COOPSPECTATOR_CAMPAIGN_MAP_PROTOTYPE=1`;
- battle-test client lobby control: `COOPSPECTATOR_TEST_AUTOMATION=1` plus matching `COOPSPECTATOR_AUTOMATION_RUN_ID`, `COOPSPECTATOR_AUTOMATION_RUN_ROOT`, and `COOPSPECTATOR_AUTOMATION_RUN_TOKEN`; the server password is an optional child-environment secret and is never persisted;
- verbose diagnostics master gate: `COOPSPECTATOR_VERBOSE_DIAGNOSTICS=1`;
- most targeted high-volume diagnostics additionally require their own environment variable. See [BUILD_TEST_DEBUG.md](BUILD_TEST_DEBUG.md).

## Dependency and deployment boundaries

Siege decal replica candidate (2026-10-23): only campaign owner-thread capture
now also reads prepared siege machine entities through a separate capture object.
The latest source uses protocol54/bridge49 with CSM1 machines and CSD1 decals inside
CSO4, retaining outer menu/interface identity and freshness. Machines carry actual
host-selected admitted prefab/frame/clip data, not production commands or authority.
Source b206 builds and map contracts pass; machine rendering/native acceptance are
pending. Installed b204 remains unchanged. The previous decal-only boundary below
is historical.

Previous decal-only candidate: campaign owner-thread capture
reads prepared SettlementVisualManager decal arrays. Protocol53/bridge48 carries
validated CSD1 inside CSO3 inside the atomic menu/interface payload. Clients own
separate GameEntity/Decal instances, with no campaign command binding. Admission
uses existing menu freshness/conversation/modal gates; clearing resets applied
sample identity so the same admitted sample can be recreated after suspension.
No installed deployment or native acceptance is implied by the isolated b204 build.

- Client code may reference CampaignSystem and client UI assemblies.
- Dedicated code must compile through its explicit linked-source list and dedicated reference profile.
- `GameMode/` is conditionally included in the client build, but explicitly linked into the dedicated build.
- Both module manifests load the same assembly/type name in different runtime products; edits to shared startup assumptions can affect both even though the `SubModule` source differs.
- Exact scenes require staged SandBox/SandBoxCore data and scene assets on dedicated runtime.
- Module XML and GUI assets are part of runtime behavior, not packaging-only decoration.

## Architectural interpretation rules

- Native behavior names in a mission stack do not imply native campaign authority; the dedicated mission still consumes a frozen campaign snapshot.
- A client visual repair is not equivalent to exact pre-spawn identity. Prefer the pre-spawn contract path when it is available.
- A valid numerical agent index is not a durable identity because Bannerlord can reuse indices after removal.
- A successful mission open is not proof of readiness; snapshot, entry-map, scenario materialization, and player/session gates are separate.
- A successful build is not proof of a safe runtime because many failures occur in native mission loading, synchronized message handling, or sequential cleanup.
