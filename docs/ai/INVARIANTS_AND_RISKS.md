# Invariants and Risks

Native code patch (2026-12-06): `DedicatedServer/CoopNativeFootIkGuard.cs` is the
only place that writes into a native image (one byte of Game.dll, dedicated
server only). It must stay signature-gated (exact instruction bytes and both
float constants), run once per process before agents exist, and never throw.
After any game update it silently disables itself; re-derive the RVAs from a new
crash dump instead of loosening the byte check. See `README.md` top entries.

Fleet deployment transfers reject booked fighters and either locked endpoint.
Only manually assigned fighters can be booked. The native non-swap transfer
receives sufficient desired deck/reserve capacity before each batch. The server
checks that the two resulting deck ledgers differ only by the requested fighters.
The hull lock also excludes that ship from redistribution on reserve/restore.
Captain assignment never invokes the native swap path.

2026-11-14 current: clientC277BC80/dedicated99508FA3 installed. The protected naval opening admits both native port blockade events and verifies the original port and event subtype before campaign writeback. Participating shipless allies can serve on allied hulls. Both builds, 140 dedicated checks, 27 client checks, 1593 playback checks and both campaign suites passed. Verified 1542 launch identities and 71 saves. Live blockade, deployment, equipped ballista and newly admitted scenes remain pending. Two-machine verification is deferred. Full cycles0/all22 retained.
[Naval port blockade implementation and verification](../../artifacts/verification/naval-blockade-20261114/RESULT.md).

2026-11-14 predecessor: client6F8E9C70/dedicated8649232F installed. The naval opener admits ordinary river and under-bridge encounters using exact campaign scene metadata, the native shared spawn path and the captured river flag. File checks cover 27 naval scene/terrain registrations. Both builds, 140 dedicated checks, 27 client checks, 1593 playback checks and both campaign suites passed. Verified 1542 launch identities and 71 saves. Live scene, deployment and equipped ballista checks remain pending. Two-machine verification is deferred. Full cycles0/all22 retained.
[River and under-bridge scene admission](../../artifacts/verification/naval-river-admission-20261114/RESULT.md).

2026-11-14 predecessor: client4328CEFC/dedicatedB16F3CDF installed. The naval opener accepts official coastal scenes with exact registry identity and authored spawn paths. File checks cover all 12 coastal and both open-sea scenes. Both builds, 138 dedicated checks, 27 client checks, 1593 playback checks and both campaign suites passed. Verified 1542 launch identities and 71 saves. Live checks on newly admitted scenes, deployment and equipped ballista remain pending. Two-machine verification is deferred. Full cycles0/all22 retained.
[Official coastal scene admission and verification](../../artifacts/verification/naval-coastal-admission-20261114/RESULT.md).

2026-11-14 predecessor: clientCE327C6D/dedicated8D2357F1 installed. Native helm aim resets on loss of an eligible gunner. Matching cancellation works after dismount, and fresh aim cannot revive an expired shot. Both builds, 138 dedicated checks, 27 client checks, 1593 playback checks and both campaign suites passed. Verified 1542 launch identities and 71 saves. Live deployment and equipped ballista checks remain pending. Two-machine verification is deferred. Full cycles0/all22 retained.
[Naval ballista handoff and verification](../../artifacts/verification/coastal-ballista-handoff-20261114/RESULT.md).

2026-11-14 predecessor: client689CD342/dedicated30FEF409 installed. A helm-fired ballista waits for native rotation to reach both clamped shot angles before firing once. The pending shot is bound to the current gunner and expires or clears on aim, helm or gunner loss. Both builds, 131 dedicated checks, 25 client checks, 1593 playback checks and startup/result suites passed. Verified 1542 launch identities and 71 saves. Live deployment and ballista checks remain pending. Two-machine verification is deferred. Full cycles0/all22 retained.
[Naval ballista shot alignment and verification](../../artifacts/verification/coastal-ballista-shot-20261114/RESULT.md).

2026-11-14 predecessor: client02CC20F6/dedicated38F6FC9D installed. Pre-H ship deployment orders return a private outcome for the exact request. Rejected crew transfers report deck and reserve capacity, stale selection or source exhaustion. Both builds, 121 dedicated checks, 25 client checks and 1593 playback checks passed, along with startup and campaign result suites. Verified 1542 launch identities and 71 saves. Solo deployment and equipped ballista checks remain pending. Two-machine verification is deferred. Full cycles0/all22 retained.
[Naval deployment feedback and solo test](../../artifacts/verification/coastal-deployment-feedback-20261114/RESULT.md).

2026-11-14 predecessor: client36E1F790/dedicated816D9A8F installed. The naval commander can transfer selected active crew between friendly ships before H. Exact source, authority, deck and reserve capacity are verified before native transfer; the stock position message follows the formation update. Both builds, 117 dedicated checks, 11 deployment and 9 ballista client checks, 1593 playback checks, startup and result suites passed. Verified 1542 launch identities and 71 saves. Solo deployment repeat prepared. Native deployment, ballista and two-machine stability remain pending. Full cycles0/all22 retained.
[Naval crew transfer and solo test](../../artifacts/verification/coastal-crew-allocation-20261113/RESULT.md).

2026-11-13 predecessor: client9DD3DB73/dedicated21262BA1 installed. The naval commander can reassign a hull to an empty formation or swap with a second hull through a vacant authorized regular formation before H. Native transfer preserves hulls and crew identities, then the fleet snapshot and order authority update. Both builds, 108 dedicated checks, 11 deployment and 9 ballista client checks, 1593 playback checks, startup and result suites passed. Verified 1542 launch identities and 71 saves. Solo transfer repeat prepared. Crew allocation and native deployment/ballista checks remain open. Two-machine verification deferred. Full cycles0/all22 retained.
[Naval ship reassignment and solo test](../../artifacts/verification/coastal-ship-assignment-20261113/RESULT.md).

2026-11-13 predecessor: clientE8F024C0/dedicatedB9A40B9F installed. The naval commander can assign or clear a live NPC hero captain before H. The original deployment controller owns crew placement and client fleet snapshots carry captain identities. Both builds, 97 dedicated checks, 10 deployment and 9 ballista client checks, 1593 playback checks, startup and result suites passed. Verified 1542 launch identities and 71 saves. Native captain acceptance needs a multi-ship side with an additional hero. Ship reassignment, crew allocation and native ballista verification remain open. Two-machine validation deferred by user. Full cycles0/all22 retained.
[Naval captain assignment and verification](../../artifacts/verification/coastal-captain-assignment-20261113/RESULT.md).

2026-11-13 predecessor: client98103CEF/dedicated858F206F installed. Multi-ship deployment has positional facing in the ship and troop menus. The server validates exact formation authority and candidate collisions before turning hulls and updating replica revisions. Both builds, 84 dedicated checks, 7 facing and 9 ballista client checks, 1593 playback checks, startup and result suites passed. Verified 1542 launch identities and 71 saves. Solo deployment repeat prepared. Native deployment and ballista checks pending. Two-machine validation deferred by user. Full cycles0/all22 retained.
[Naval deployment facing and solo test](../../artifacts/verification/coastal-deployment-controls-20261113/RESULT.md).

2026-11-13 predecessor: clientE0EACAF3/dedicatedC503BB76 installed. Equipped naval ships use the stock helm ballista interface and server-authoritative native aim/fire. Client and server builds, 75 dedicated checks, 9 client input checks, 1593 playback checks, startup and result suites passed. Verified 1542 launch identities and 71 saves. Native ballista and multi-ship placement tests pending. The retained 1v4 opening has no ballista. Two-machine validation deferred by user. Full cycles0/all22 retained.
[Naval ballista implementation and verification](../../artifacts/verification/coastal-ballista-20261113/RESULT.md).

2026-11-13 predecessor: clientE3AFCD73/dedicatedA3738C03 installed. Naval orders use per-connection campaign commander/delegated captain authority and exact hull selection. Pre-H placement moves selected hulls together after native collision and boundary checks. Native crew teleport retained, placement revision resets replica playback. Both builds, 59 dedicated checks, 1593 playback checks, startup and result suites pass. Verified 1542 launch identities and 71 current saves. Solo placement repeat prepared. Two-machine validation deferred by user. Ballista, full deployment controls and remaining outcomes open. Full cycles0/all22 retained.
[Naval orders, ship placement and solo test](../../artifacts/verification/coastal-multi-ship-placement-20261113/RESULT.md).
[Independent guest helm, installation and test](../../artifacts/verification/coastal-guest-helm-20261113/RESULT.md).
[Live progression and save/reload](../../artifacts/verification/coastal-combat-xp-aftermath-20261113/native40540/RESULT.md).
[Guest selection and scored weapon source candidate](../../artifacts/verification/coastal-guest-selection-20261113/RESULT.md).
[Installed naval progression and live verification](../../artifacts/verification/coastal-combat-xp-aftermath-20261113/RESULT.md).
[Confirmed helm R and defeat return](../../artifacts/verification/coastal-hook-camera-20261113/native29252/RESULT.md).
[Combat experience source verification](../../artifacts/verification/coastal-combat-xp-integration-20261113/RESULT.md).
[Helm camera correction and live test](../../artifacts/verification/coastal-hook-camera-20261113/RESULT.md).
[Helm hook command, validation and current native limits](../../artifacts/verification/coastal-helm-hooks-20261113/RESULT.md).
Earlier current/installed notes below are historical.

2026-11-12 current: client211616A6/server80DD1CD9 installed. Native24532/29360 passed occupied helm takeover and return, failed own/enemy crew alignment/visibility (client occupied helm separation up to106m). Scene-wrapper equality prevented paired motion evidence; diagnostic-only correction passes12 whole-capture/2 predecessor and74+74 admission checks, one compiled predicate changes per role. All71 saves/1542 pins verified; completedDE7F963C/service808E6411; zero roles at install. Fresh game-only repeat prepared. User also requires fast single-loading-screen entry/return and faster server startup; baseline57.39s entry/30.39s return. XP parked; full cycles0/all22 retained.
[Current scene identity evidence](../../artifacts/verification/coastal-motion-scene-20261112/RESULT.md).
[Transition requirements and measured baseline](../../artifacts/verification/coastal-transition-latency-20261112/REQUIREMENTS.md).
Previous current/installed/launch notes below are historical.

2026-11-12 bound playback age as well as sample count: a stable30-31 sample queue can remain seconds behind forever. Startup/resume rebasing must keep hull/oars on one time, mark discontinuity and never multiply normal speed.46F86A7A removes the reproduced delay; complete native agent/ship alignment and bridge lifecycle are still unverified. Initial helm success did not survive the previous movement test.
[Current evidence and limits](../../artifacts/verification/coastal-playback-start-20261112/RESULT.md).
Previous current/installed/launch notes below are historical.

2026-11-12 original Agent.IsAIControlled returns false for network clients even
with AI Controller. Do not globally redefine it. Only exact owned helm standing
points may expose fresh server-confirmed friendly-NPC requests; never assign their
occupants locally. Preserve foreign/player/stale/revoked cases. Native menu grouping
must retain original commands and gamepad behavior. Bridge motion and combat-XP
remain unresolved despite Completed return. [Current evidence](../../artifacts/verification/coastal-order-helm-live-20261112/RESULT.md).
Previous current/installed/launch notes below are historical.

2026-11-12 installed client0B90E7D2 corrects naval fighter-menu ownership. Native
4300/30728 passed fleet/join/initialization and accepted Defender, but original
Deployment camera flag hid the shared class selector. Exact-owned naval client
now retains it; all other modes keep the original guard. Framework71 candidate/
39 predecessor checks pass; only one compiled method changes,22650 unchanged.
User exited to recovery campaign and closed both roles; completedD8788DB0/service
1470604B, all70 other saves exact/inventory71. Both client copies installed with
1542 verified pins; fresh native-selection-deployment-repeat prepared. Manual
native repeat pending; server0A3645E2/privateC80A0E5F unchanged. Full cycles0/all22.
[Current evidence](../../artifacts/verification/coastal-selection-deployment-20261112/RESULT.md).
Earlier current/pending entries below are historical.

2026-11-12 native client AfterStart cannot assume PlayerTeam exists. Never enter
Deployment before canonical local side synchronization; original camera reads Side
without a null guard. Initial spectator Battle is presentation only and must not
complete deployment or bypass authenticated server start. Test the original camera
listener, not only an intercepted mode setter. Native scene acceptance is separate.
[Evidence](../../artifacts/verification/coastal-deployment-entry-20261112/RESULT.md).

2026-11-11 helm access must use current authenticated actor and original live root;
capture permission does not authorize steering before transfer. Never substitute
global MainAgent/PlayerTeam. Original permission setter can auto-release after
disconnect: client mirrors only its managed field, while server owns revocation.
Format4 requires matching role deployment and whole native inventory validation.
Original steering fields are presentation only; native visuals/gameplay still need
verification. [Current guarantees and limits](../../artifacts/verification/coastal-helm-authority-20261111/RESULT.md).
Earlier current/pending entries below are historical.

2026-11-11 oar packets must not assign station users. Validate exact ordered machine
inventory and entire envelope before publication; require newer revision after each
local pilot-object change, including reused agent indices. Exact weak ownership
survives disconnect. Original generic standing-point movement remains intentional.
Managed checks prove a seating/release conflict, not native crew bounce/cadence
resolution. Helm capture/release authority still needs audit before installation.
[Evidence and limits](../../artifacts/verification/coastal-oar-presentation-20261111/RESULT.md).
Earlier current/pending entries below are historical.

2026-11-11 original client agent dependency calls are explicitly cut only for exact
registered components; no authoritative NavalAgentsLogic or AI is composed. Original
foreign calls remain intact. Weak identity guards survive disconnect and supplement
public block flags; no client physics-weight accumulation. Original machine ticks
still mix presentation and actions and require the next audit. [Verified limits](../../artifacts/verification/coastal-agent-presentation-20261111/RESULT.md).
Earlier current/pending entries below are historical.


2026-11-11 registry invariants: reference identity survives authoritative ID changes;
register after full initialization and roll back failed events. Original damage tick,
local live deletion and ammo reset are suppressed only for exact client ownership.
Original end remains available after disconnect. Agent presentation is still absent;
its original authoritative actions need a separate audit. [Verified boundary](../../artifacts/verification/coastal-client-registry-20261111/RESULT.md).
Earlier current/pending entries below are historical.


2026-11-11 client assignment invariants: exact manifest root set, unique live slots,
whole-snapshot prevalidation, monotonic revision and irreversible pending/completed
removal. Snapshot never physically deletes an existing root. Original network
deletion uses original cleanup, with deployment pooling disabled only for the exact
client behavior. Component composition remains incomplete: current client lacks
AgentNavalComponent/NavalAgentsLogic; their original ticks contain authoritative
actions and cannot be enabled wholesale. [Evidence and next audit](../../artifacts/verification/coastal-fleet-assignments-20261111/RESULT.md).


2026-11-11 naval live ownership: immutable captured Side/Slot is not current command
authority. Require exact original registry root identity and canonical indexed
formation; reject removed, unassigned and foreign roots. Do not cache standing-point
permission across original deployment callbacks. Client registry registration also
enables tick/end/deployment behavior and requires explicit lifecycle audit before
activation. [Verified server scope and pending client risk](../../artifacts/verification/coastal-fleet-lifetime-20261111/RESULT.md).


2026-11-11 naval phase: a higher authority revision cannot regress an opening's
phase. Role grants exist only in ready Deployment/BattleActive; loading/finishing
cannot admit commands. Client completion follows exact server confirmation once;
postdeployment agent stats/equipment remain server-owned. Native presentation is
still unverified. [Scope and next boundary](../../artifacts/verification/coastal-deployment-client-20261111/RESULT.md).


2026-11-11 source-only outcomes: reserve routes are explicit original origin events,
not inferred deaths. Only owned original ship-removal context translates a combat
Deleted callback to routed; deployment/teardown remain service operations. Canonical
campaign winner/player/enemy-retreat must agree across crew and fleet. No sunk,
retreated or winning-side ship can be recorded as captured. Result publication is
immutable and precedes host acknowledgement/physical close; later cleanup cannot
reopen it. Native acceptance remains open; see [verified scope](../../artifacts/verification/coastal-native-outcomes-20261111/RESULT.md).


2026-11-11 source-only original deployment: never run manual and original crew
spawners together. Canonical combat teams must exist before native agents/spawner
EarlyStart, which must precede the spectator. Original roots must match captured
origin/formation/manifest identities before acknowledging crew setup. Possession
is not battle start. Only authenticated ready owner/current living selected actor
may finish original deployment once. Service replacement is not a casualty.
Current factory rejects dynamic deployment root replacement, and combat-phase
Deleted removal still requires an audited native retreat/end context. Do not install
or treat source contracts as native acceptance. See [open integration boundaries](../../artifacts/verification/coastal-native-cutover-20261111/NEXT.md).


2026-11-11 logical naval results: a physical replacement is not a second protected
individual. Only the current physical victim may receive hits/removal; historical
physical attackers remain resolvable. UnmaterializedRoutedCount is a subset of
RoutedCount, never an extra survivor total or fake materialization. Active+removed
equals materialized+unmaterialized-routed; their total cannot exceed protected
healthy count. Legacy producers keep the zero subset. Native cutover remains
pending; see [tests and exact limits](../../artifacts/verification/coastal-logical-results-20261111/RESULT.md).

2026-11-11 source-only naval identity boundary: never register or serialize a logical
CoopOpenSeaTroopCharacter ID, mutate its shared template, or change Game.PlayerTroop.
Only exact current-arena references may map to the admitted template; foreign
logical references refuse serialization. Agent queries also require the current
mission. Original GetBattleTier and campaign GetPower use distinct inputs. Server
hero branches now differ from the old surrogate; native spawn/client acceptance
remains required. See [tests and explicit limits](../../artifacts/verification/coastal-troop-identity-20261111/RESULT.md).

2026-11-11 local / 2026-11-10 22:43Z: naval command transport is implemented in
source and isolated naval-order-build (client6D93A8DE/serverEC39CB75), NOT installed.
216 actual compiled/native-type checks pass; builds77/49 warnings,0 errors. The
original naval algorithms execute on the server with exact owner/formation/target
validation; owned clients send commands without simulating ship orders. Native
order UI, permanent commander roles, presentation feedback and original deployment
remain open. Installed client6CB21CC8/server93D89812/private43B3FD49 unchanged;
zero game/server/helper roles verified. The old prepared repeat is held during
integration. No app input or launch; physical Escape resumption still pending.
Latest native crew/oar/appearance failures remain; full cycles0/all22 cases.
See [transport implementation and limits](../../artifacts/verification/coastal-order-transport-20261111/RESULT.md).

2026-11-10 21:52Z: installed client6CB21CC8/server93D89812/private43B3FD49.
Canonical naval assignment identity is now preserved on both roles: server peer
selection retains campaign PlayerTeam; client local viewing side still changes,
but exact-owned combat TeamSide keys remain manifest-relative. Actual previous
compiled/native-type lookups reproduce swapped crew/ship identities. Server66 and
client44 assertions pass; client77/server49 warnings,0 errors. Only the named
selection/getter registration bodies change; other battle code remains identical.
Completed351F881D/service1572C16B and all71 saves unchanged; zero roles at install.
Fresh preparation is in naval-client-side-build/native-repeat (check preflight);
no native launch. Earlier motion/banner/side manifests are superseded. Computer Use
still awaits explicit resumption after physical Escape. Latest native remains
smooth hull only; crew/oar/appearance failures, commander/start and full original
integration remain open. Full accepted cycles0/all22 original scenarios retained.
See [current client/role evidence](../../artifacts/verification/coastal-client-side-20261110/RESULT.md),
[server ownership evidence](../../artifacts/verification/coastal-side-ownership-20261110/RESULT.md)
and [original commander integration findings](../../artifacts/verification/coastal-side-ownership-20261110/COMMANDER_NEXT.md).
Earlier current/installed/pending entries below are historical.

2026-11-10 01:33Z: current installed clientDA933C7A/server924587F3/private43B3FD49.
Adds the omitted AgentBuildData banner before naval equipment initialization;
early campaign-team bootstrap and bounded managed phase observations retained.
Old compiled server reproduces missing banner; candidate16 assertions and dedicated
build pass (49 warnings,0 errors). Only SpawnFighter changes,16,469 server methods
unchanged. All71 saves preserved, completed351F881D/service1572C16B, zero roles.
Fresh1483-pin repeat prepared, not launched. Await explicit Computer Use resumption
following physical Escape. Latest native E272/D30 remains smooth hull PASS;
bouncing/sinking crew, fast oars and campaign shield/UI/clothing appearance FAIL.
Current appearance candidate requires native verification; commander/start and
all22/full cycles0 remain open. See [current evidence](../../artifacts/verification/coastal-shield-banner-20261110/RESULT.md).
Earlier current/pending/installed entries below are historical.

2026-11-10: installed bounded motion-observation candidate clientDA933C7A/serverBD040DDA0,
private43B3FD49 unchanged; includes D97 early campaign-team appearance correction.
Only existing default-off16-sample traces add managed rowing arrays/playback clocks;
all gameplay/native calls unchanged by observation addition. Both builds pass,
compiled audit client22,217/server16,467 unchanged methods. Fresh1483-pin repeat
prepared01:22:42Z, not launched. Physical Escape stopped Computer Use; await explicit
resumption for native interaction. Authoritative01:23:47Z: all5 installed files match,
zero roles. Latest native E272/D30: smooth hull passes; bouncing/sinking crew,
excessive oar tempo and shield/UI/clothing appearance fail. Closed351F881D/service1572C16B,
all70 other saves exact. Commander/start remains open; full cycles0/all22 scenarios.
See [current candidate evidence](../../artifacts/verification/coastal-motion-observation-20261110/RESULT.md),
[team bootstrap correction](../../artifacts/verification/coastal-team-bootstrap-20261110/RESULT.md)
and [latest native result](../../artifacts/naval-playback-build/native-repeat/RESULT.md).
Earlier pending states below are historical.

2026-11-10 00:05Z: installed naval integration candidate clientA9128797/serverAC926C12,
private43B3FD49 unchanged. Naval teams/crew now receive campaign colors/banner and
exact origins; original power controller/view composed. Exact owned naval arena
is excluded from the land pre-spawn patch. Original allocation predicates are
observed only under bounded explicit diagnostics, without extra native calls.
39 compiled/native-type assertions and power contracts pass; builds77/49 warnings,
0 errors. Native crew return/visual acceptance is NOT fixed or proven; strict
coordinate rejection remains and now supplies values. All71 saves unchanged,
completed576C3D45/serviceCE13AFF2, zero roles at install. Fresh1483-pin repeat
prepared00:06Z, not launched. Physical Escape stopped CUA; user explicitly resumed
in the next turn. Commander/start integration and all22/full cycles0 remain open.
See [integration candidate evidence](../../artifacts/verification/coastal-crew-reassignment-20261110/RESULT.md).

2026-11-09 23:47Z: latest native oar repeat FAILED on installed client8D5ECD99/
server1F6DA99B/private43B3FD49. All5 visual inventories reject cached oar-gate
coordinates before storing the whole visual state; oars and updated sails are
not accepted. Server receives/acknowledges pre-boarding helm return orders and
runs stock allocation, but stations remain empty after release (38 bounded
samples). Exact assignment failure remains unresolved. User also reports missing
commander/order control, campaign colors/banners and strength-ratio UI. These
remain in the full Goal. Normal user closure is verified: completed checkpoint
576C3D45/serviceCE13AFF2, all70 other saves exact, zero roles at23:47:10Z.
No fresh returned Map ack was captured. All22 gates/full native cycles0 remain.
Earlier native-pending and prepared-launch statements below are historical.
See [failed repeat and verified closure](../../artifacts/oar-visual-build/native-repeat/RESULT.md).

2026-11-09 23:32Z: installed oar-presentation candidate client8D5ECD99/server1F6DA99B,
private43B3FD49 unchanged. Version2 naval visual envelope supplies both side phases
and all oar extraction states to original geometry/animation consumers.101 actual
managed/native-type assertions and20 bounded diagnostic checks pass; builds77/49
warnings,0 errors. Client22,141/server16,379 methods unchanged, shared battle logic
and prior startup/exit fixes retained. All71 saves unchanged, completed0884792F /
service56C3B072, zero roles. Fresh1483-pin native repeat prepared, NOT launched;
Computer Use awaits explicit resumption after prior physical Escape. Native visual
acceptance pending. User confirms return order BEFORE boarding AT HELM; do not
infer boarding lock. Commander/battle-start gap and all22/full cycles0 remain.
See [oar presentation evidence](../../artifacts/verification/coastal-oar-visuals-20261110/RESULT.md).

2026-11-09 23:10Z: native exit repair PASSED DFAB/838F/private43B3. Bounded bridge
tail consumed before semantic rejection; five-link shutdown packets survive.
Checkpoint0884792F completed/service56C3B072/all70 other saves exact; zero roles.
User reports return-to-oars ignored and commander/start unavailable. Do not infer
these are visual-only, or unlock shared deployment/commands without exact naval
phase and peer/team ownership. Full cycles0/all22 gates remain.
See [native exit evidence](../../artifacts/message-exit-build/native-repeat/RESULT.md).

2026-11-09 22:56Z: interrupted checkpoint recovery PASSED in host142604.
Native completionD6C5C8BE/service29E36652 and all70 other saves verified; zero
roles at closure. No client force-stop or manual save. User started auxiliary
server157364 and a singleplayer battle after recovery; that empty test server
was stopped by exact process identity and user closed the client without saving.
Fresh normal naval repeat verifies all1483 file/resource pins and launches
host160264 at22:59:11.4089109Z. InstalledDFAB/838F/private43B3 unchanged;
native exit acceptance is still pending. The new launch manifest is consumed.
See [recovery evidence](../../artifacts/message-exit-build/recovery/closure-save-audit.json).

2026-11-09 22:46Z: installed naval exit-reader repair clientDFAB3D18/server838F3042,
private43B3FD49 unchanged. Stock sentinel failure reproduced with actual old1A41
reader; fixed readers each pass57 assertions and retain semantic rejection after
fully consuming bounded bridges. Only OnRead changes;22,152 client/16,395 server
methods unchanged. Builds pass77/49 warnings,0 errors. Protected incomplete
checkpoint698F7821/service29E36652 and70 other saves remain exact; zero roles at
installation. Existing exact recovery helper prepared, user explicitly resumed
computer control; native recovery/exit repeat remains pending. Oar visuals open;
full cycles0/all22 original acceptance gates remain. Older states below historical.
See [exit reader evidence](../../artifacts/verification/coastal-message-exit-20261110/RESULT.md).

2026-11-09 22:31Z follow-up: user confirms rower release stays on deck, but
Leave Game CRASHES the client. Dump proves MBNetworkBitException for
CoopOpenSeaShipUpdate during GameNetworkMessage.Read after mission-over.
Checkpoint698F7821 is still incomplete; service29E36652 is intact and all70
other saves remain exact at22:33Z. Normal recovery FAILED; no full-cycle pass.
Computer Use stopped by physical Escape. See the native result linked below.

2026-11-09 22:29Z native repeat: server170276DC restores body-to-owner transport.
All16 samples have exact visual/global positions; standing crew and helm exit
pass current observation and user confirmation. Player boarding-bridge traversal
works. Enemy automatic grappling is user-confirmed. Oar animation is visibly
absent and remains open; full combat/result/recovery acceptance is pending.
Host161584/DS82372/session4c82597d/openinga173e337 remain live. Full cycles0;
all22 original acceptance gates remain required. Earlier pending statements
below are historical for this specific transport repeat.
See [native transport result](../../artifacts/startup-frame-build/native-repeat/NATIVE_RESULT.md).

Naval startup frame candidate (2026-11-09): creating the fleet before any peer or
crew exists allows a zero-dt native mission tick. Rgl clear_current_frame_tick_entities
only clears the queue count; it does not clear each entity's external-change bit,
which gates dynamic body-to-entity transport. Server170276DC finishes queued
changes once through Scene.HandleCurrentFrameTickEntities after DeployFleet,
before manifest publication. This is native state mutation at startup, not a
new scene tick or pose-copy loop. Only naval AfterStart changes; shared land
scheduling/spawn code stays exact. Its actual native effect is still unverified.
See [evidence and scope](../../artifacts/verification/coastal-crew-transform-20261109/STARTUP_FRAME_QUEUE_PLAN.md).

Naval result integration (2026-11-09): use actor-object identity plus a unique
spawn ordinal, never a reusable agent index alone, for terminal-event and fatal
hit association. Keep one naval counter/result owner and the existing campaign
application/journal owner. An environmental casualty with complete hit capture
must not trigger casualty-pool XP; legacy results retain the old default.
The existing explicit default-off 16-sample native control trace now also reads
public physics/frame/kinematic flags; those are runtime-sensitive reads at the
existing main-thread sample boundary, not raw process-memory probes. No frame
setter or extra scene tick was introduced. Full native acceptance is pending.
BodyFlags.Disabled (entity+180 bit1) is a native transfer gate and differs from
EntityFlags (+30C). GetHasFrameChanged=true can also mean active physics; it does
not prove the external-change bit is set. Native Game.dll already calls Scene.Tick
and PostTick. Do not duplicate scheduling or add raw native calls. C62F39AA adds
only BodyFlag, PhysicsDescBodyFlag and GetPhysicsState to the same bounded trace.
C62F native samples excluded Disabled and confirmed active physics, yet global
frame stayed initial. Do not fix this by clearing Disabled or duplicating ticks.
Public GetBodyVisualWorldTransform exposes the smoothed pose consumed by native
body-to-entity transport; compare it with current raw body/global poses before
choosing a transfer or smoothing fix. Crew/player overboard remains a failure.
D37D4FB3 adds this simultaneous raw/visual-body comparison and public visibility,
dynamic-body and parent-state reads within the same bounded trace. It introduces
no setter or scene scheduling change. Its actual eight-sample native repeat
confirms moving raw AND smoothed bodies, static global frame, visible root,
active dynamic physics and no parent. Stale smoothing is excluded; this does not
prove the exact failing transfer gate. Crew/player still fall. Recovery and save
preservation passed; all22 original gates/full-cycle acceptance remain open.
See [implementation evidence](../../artifacts/verification/coastal-crew-transform-20261109/IMPLEMENTATION.md).

<!-- naval-cloth-v4-current-start -->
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

<!-- naval-cloth-v4-current-end -->


Naval crew capacity/conservation, source/build/managed-test verified2026-11-07:
available campaign roster size is not a ship's total crew capacity. The ordinary
fleet allocator assigns each healthy fighter only to its original party/side,
within captured TotalCrewCapacity, retaining excess as explicit unassigned counts
and unchanged snapshot/result entries. Player and heroes have assignment priority.
Only assigned crew beyond authored main-deck seats are below-deck reserves; they
still require native authored crew-spawn positions. Do not invent reinforcement
frames, borrow foreign-party capacity, clip the protected roster or fabricate losses.
Before manifest/result acceptance, per-entry conservation requires healthy equals
materialized plus queued plus unassigned, and materialized equals active plus
removed. Checks run at allocation and before result publication, not in a tick path.
Actual original1v4 server fleet/allocation/BattleReady and fresh Map recovery pass;
client login failed before replica acknowledgement/crew spawn. No combat or result
acceptance follows. Steam process presence does not prove SteamAPI.IsSteamRunning;
the same native login failure occurred in field controls. Preserve ordinary login
and recovery; do not reinitialize SDK/native platform state or change security/job
state by guess. See [native evidence](../../artifacts/runtime/host-coastal-crew-capacity-20261107/NATIVE_RESULT.md)
and [managed verification](../../artifacts/verification/coastal-crew-capacity-20261107/RESULT.md).

Native naval XML path invariant, source/probe-verified2026-11-06: budget the
unnormalized working-directory-relative spelling used by shipping TiXmlHelper,
including bin/Win64_Shipping_Server/../../Modules/<adapter>/NestedPrefabs. Capacity
is260 including the terminator; raw length260 or above must fail before native
startup. Normalized File.Exists, profile hashes and modern PowerShell opens do
not prove a legacy native process can open that spelling. CoopNavalResources
shortens the actual longest path263 to254 while retaining every authored folder
and entity. This loader runs before battle selection across naval scenarios.

Superseding source correction 2026-12-06 (unbuilt): the adapter no longer projects
loose `NestedPrefabs`; the dedicated packed reader serves nested prefabs from
`DsAssetPackages/nested_prefabs_packed.xml`. Remaining invariants: (1) adapter
staging lives in `<installation>/CoopStage/<8 hex>` and MUST stay shallower than
the installed `Modules/<adapter>` path, because file calls in the game process
reject paths of 260 characters or more and directories of 248 or more;
(2) `RequireAdapterPathBudget` runs before any directory is created or moved and
also applies the native unnormalized spelling budget to every dedicated package
file. Never stage inside `CoopSpectator.SharedModuleBackups/<transaction>`; that
directory now holds only renamed previous adapters and `RESTORE.txt`.
Never remove story-named resources merely to make ordinary naval startup pass.
No OS long-path switch or native memory patch is part of this correction.
See [exact dump and probe evidence](../../artifacts/runtime/host-coastal-path-20261106/RESULT.md).


Correction12/source-verified2026-11-03: a fixed siege scene must be selected with
its complete context before any field patch lookup; changing only its name leaves
dangerous mixed data. A single context flag also suppresses field direction. Keep
the exact host guard and existing guarded siege predicate; never apply this flag
to normal field/relief fallback. r18 red evidence preserved, both builds/contracts
pass, native field/village/siege regression of12 remains pending in r19.

Host siege integration11/source-verified2026-11-03: require exact current standard
on-walls scene/shell/side/walls/engine identities before publishing/unloading. After
restore, validate both sides and stock active-slot cardinality before any engine
mutation; never retry a partially thrown native setter. Existing restoration owner
holds failures. Hall/ambush/sally/relief takeover and full siege outcomes remain
unverified. Actual2000 concurrency requires native counts, not a roster/budget label.
No new hot-path diagnostics. External private dump collection can pause the owned
process and consume gigabytes; keep identity/free-space bounds and never auto-upload.
See r18 LIVE_STATE and host guide for exact current runtime status.

Counter correction10 invariant: reading an inactive projectile owner/captain/commander
must not register a spawn, increment materialized/active counts, reset terminal
guards or overwrite the live mapping of a reused index. Historical entry resolution
requires the same mission and exact origin or an identical cached Agent reference.
The real r15 arrow hit0.21868s after its owner's wound. Preserve damage/progression;
reject re-enrollment rather than discarding late events or capping valid spawns.
Both builds/all27 canonical projects/compiled purity checks pass; native r16 delayed
hit and field/village gates remain pending. No new runtime diagnostics/native writes.

2026-11-03: r15 village and field scene/lifecycle transitions pass in the same roles,
but field result counters are not fully accepted. One NPC snapshot1/materialized2/
OtherRemoved1 has only one exact native pre-spawn call in the retained log. Do not
infer an extra physical fighter or harmlessness from either counter. Tracking and
reconciliation are shared across scenarios; inspect exact identity/call ordering
before a separately approved fix. See HOST_BATTLE_RESULT_COUNTER_FINDING_2026-11-03.md.

r14 confirms that a fixed village scene and field patch metadata are incompatible.
Pre-open capture must resolve its owned native initializer scene BEFORE selecting
the entire scene context. Overriding only the name afterward can retain a nonnegative
field index while direction is cleared; that is not a valid village contract.
Do not unblock combat by dropping the existing materialization/readiness checks.
Field captures must retain valid patch context; ordinary live-mission routing stays
separate. Correction09 was approved/implemented, both builds/all27 checks pass;
r15 village raid capture/combat/native aftermath/continuation pass. Current-candidate
field regression remains pending; r14 is closed/recovered. This does not admit other
village maps/outcomes, remaining seven host adapters or full XP/event fidelity.

Host participation, source-verified 2026-11-02: new MultiplayerGame replaces the
campaign; it does not suspend it. Never assume SP/MP numeric object-ID parity or
return null from generic MissionState.OpenNew to unchecked native callers. Native
checkpoint adapters require fresh exact ownership and may not overwrite an
unresolved transition or ordinary save. Exception (2026-12-06): an unresolved record
whose exclusive `checkpoint.lock` is free has no live owner (its process died
mid-battle) and is retired by the next `CoopHostCampaignCheckpoint` constructor:
battle quarantined in the abandonment journal, `pending-result-*.json` moved to
`retired/`, service save copied to `coop_interrupted_<battle start>.sav` (newest 5
kept), record marked Completed. A crash loses the battle, never the campaign. Not
applied when `COOPSPECTATOR_HOST_CHECKPOINT_RECOVERY=1`. Release must await every issued native
request and actual LobbyClient Idle; AtLobby and an issued Logout are insufficient.
Keep the native tick owner alive until acknowledgement. Do not cancel native tasks,
adopt a stale session, reinitialize Steam or weaken server selectors by guess.
Original matchmaking preference awaits can resume after Logout clears PlayerData.
Retire presentation only for the explicitly released exact host LobbyState; keep
original continuations running and active/unowned/later lobbies unaffected. Install
these optional multiplayer VM hooks after native lobby ownership and before login,
not through eager Type.GetType during global PatchAll: native32496 demonstrated
that failed resolution there aborts subsequent unrelated manual patch registration.
Schema2 storage uses the exact supported serialized native world ID, separately
from runtime result/journal identity. Never make the journal deterministic to reuse
a filename. Reject unsupported IDs (including legacy oldSave), incomplete/foreign
schema records and changed bytes before unloading. Historical schema1 files are
preserved; no implicit migration or recency-based adoption. Native r13 accepts
ordinary reload with fresh journal IDs, same v2 slot and no prior result replay.
This does not authorize ambiguous world IDs or weaken full current resume checks. See
[canonical evidence and risk boundaries](HOST_CAMPAIGN_BATTLE_PARTICIPATION.md).

r12 accepts two base field victories and same-session checkpoint reuse, including
player knockout and both native aftermath/map returns. This does not establish
defeat/capture/death/disconnect safety or complete XP/combat-event fidelity.
All63 prior saves remained unchanged through r12 closure;29 files restored or
preserved. Those roles are closed. Fresh r13 staging protects64 saves/43 preimages;
do not restore files beneath an active role. Read current r13 state before acting.

Native physical scene and backend advertised Map are separate state. Never relax
client scene matching to accommodate stale advertisement. Owned mission dispatch
must refresh the normal native listing after current options are validated.
UpdateCustomGameDataOnLobby is an inspected private version-sensitive entry point;
bind its exact instance/no-argument/void signature or fail closed. Publication is
asynchronous; calling it cannot replace exact client-side list acknowledgement.

b34/r102 candidate water retirement is runtime-sensitive: only the exact scene
whose canonical/shader-gated initializer started may run one public view-clear/
DeleteWaterWakeRenderer pair, before entity/layer finalization. Consume the gate
before both operations; partial setup must retire, shader rejection must not.
If view clear throws, skip Delete like stock; never retry a failed retirement.
Existing layer finalization remains responsible for destruction.
No arbitrary native writes, global GPU/texture release or extra scene tick.
Stock/native cleanup asymmetry justifies this candidate, not visual root-cause
acceptance. b32 retained in r103 preimages; its initial/reloaded water accepted, VillageBattle
water failed. Same owning view is shared across all seven battle kinds and reload.

Native Naval identity is a rendering prerequisite: r96 SP1/MP0 at native manager
+93C and exact code prove alias-only loading skips wake program assignments.
Candidate canonical admission is constructor-sensitive: validate current load
order, exact known four official definitions, not-yet-constructed status and owned
XML-only catalog before clearing that module's public managed list. Never clear
unknown gameplay modules or edit official files/native flags. DS must keep raw
official NavalDLC outside its incompatible scanner. Native menu/flag/no-gameplay,
water/map/reload/battle/background acceptance remains unproven for b31.

b27 late water creation is REJECTED and removed: full current scene/view readiness,
five ready frames and resource checking did not prevent the SAME native31C296
worker crash as old r78 early creation. Missing-renderer proof is not proof of a
safe creation contract. No more timing variants, retries, extra Scene.Tick/global
allocation/loading changes without new evidence. Background rendering must remain.
Current installed b26 has known black water; compiled guards cannot prove fidelity.

b26 refreshes shared Naval source material bindings once before render objects,
using only official primary imports and each material's unchanged diffuse texture
through the public API. This changes native resource state and requires actual
post-init binding/pixel validation; a count or compiled check alone is not visual
proof. No arbitrary offsets, recoloring, global material reset or tick-loop work.
The same defect affects map/dialogue/thumbnail/battle/aftermath; do not narrow
acceptance to prisoners. Preserve all7 configurations and user saves across runs.

Shared base-module paths must never be deployment copy destinations. Preparation
validates both exact sources first, holds a per-server lock, refuses active or
unverifiable matching servers and unknown links, and renames originals outside
Modules. Remove only a verified owned junction, never recurse through it. A link
is not a read-only filesystem mount. Retained copies/legacy hideout overrides and
manual recovery rules are documented in [shared modules](SHARED_SERVER_MODULES.md).

Auto-battle replicas may read the already-active native scoreboard only. Never
construct/Initialize/Tick SPScoreboardVM or BattleSimulation, invoke simulation
commands/events or apply results. Bind exact MapScreen._battleSimulationView and
revalidate current source/owner/screen/campaign. CAS1 cannot overlap ordinary menu
or aftermath. Missing/failed/hidden state revokes the old window. Shared detached
value serialization does not grant native command or setter targets on clients.
See CAMPAIGN_AUTO_BATTLE_WINDOW.md for unresolved native/tooltip fidelity gates.

Settlement panel hover interests must bind active context/overlay/session/menu,
exact prepared source and portrait target, plus current successful publication
and peer lease. Never resolve raw client hero/settlement IDs or invoke native
hover commands (crime wrapper emits an event). Only audited providers may run in
the existing owner-thread text/language transaction, with current-source recheck.
GetHeroKingdomRank variation copies need isolation checks before HERO writes.
Missing nested popup data sources are not a hidden state: keep an explicitly
hidden detached child and inert commands. See CAMPAIGN_SETTLEMENT_MENU_OVERLAY.md.

MissionEnded=true is combat-result state, not completed multiplayer teardown.
The listed manager refuses it. Only the exact owned, still-Continuing mission may
use the native lobby Ending route after existing result/application admission (or
explicit reload abandonment). Keep UDP unload and observed teardown; never reset
MissionEnded, replay results or use elapsed time as persistence proof. See
CAMPAIGN_MISSION_NATIVE_ENDED_CLOSE.md.

Settlement top panels must copy the active native owner's prepared fields/lists,
not query hidden settlement simulation or construct native overlay VMs. Its crime
tooltip producer emits an event and is not a safe passive getter. b289 leaves
new-panel tooltip interests disabled pending a separate audit/admission path;
non-null passive hint wrappers preserve stock display binding parents. See
CAMPAIGN_SETTLEMENT_MENU_OVERLAY.md.

Encounter portrait resources must never consume registered ItemObject IDs only
on a client: native equipment packets serialize those IDs. The2026-10-27 candidate
uses owned ID-zero smithy previews and verifies the item counter is unchanged.
Equipment substitution is exact-thumbnail-request/code scoped; nested stock calls
mask it and finalizers restore it. Never strip weapon slots, reassign IDs,
decrement counters or unregister objects to make a portrait succeed. Native
lifetime/mesh acceptance remains open; see CAMPAIGN_CRAFTED_VISUAL_RESOURCES.md.

Current aftermath baseline is protocol65/bridge60/tooltip5/catalog10/CAF2. Independent
loot cards, hero models and equipment slots are connected and bounded native checks
passed; older candidate claims below are historical. Independent prisoner selection,
full scenario acceptance and original silent-exit/terrain findings remain open.
See [current handoff](HANDOFF_2026-10-25_AFTERMATH.md).

Detached aftermath setters must not recursively echo a rejected widget write.
Gauntlet bindings are two-way, and native widgets may coerce values synchronously.
Keep host data unchanged, suppress equal-value echoes, and guard per-property
restoration notifications against reentry. b256 has a bounded failing-before/
passing-after managed test; relation to r49's silent MP exits remains unproven.

Aftermath card channel candidate uses protocol63/bridge58/tooltip4. Admission must
bind session, live lease, exact current window, disclosed row and selectable hero.
Opaque correlation alone is not authority. Response must preserve exact interest
and generation/sequence. Native generator transitive effects and text restoration
still need runtime proof; client hover/card application is not implemented. Do not
deploy mixed candidates or treat codec passes as native provider safety evidence.

Aftermath inspection clarification (2026-10-24): host mutations remain authoritative,
but each client owns hover, inspected row/hero and tooltip state. Never display a
host-hover ItemMenu for a different local row or invoke shared campaign commands
to satisfy a client inspection. The earlier b240 host-hover mirror is superseded;
see CAMPAIGN_MAP_AFTERMATH_SCREENS.md. Independent inspection is not yet implemented.

Aftermath replicas read only prepared annotated UI properties from the exact
active Loot state/top-screen/source owner on the host thread. Never create or
refresh PartyVM/SPInventoryVM, traverse their campaign logic, invoke tooltip
delegates or transfer troops/items from a client. Only detached primitive/list/VM
binding values may cross CAF1, subject to strict total bounds. Same-campaign map
anchors cannot authorize a different save/session. Host result-key/final-stage
proof remains mandatory before the server returns to the replica map. Native
stock-widget/tableau behavior still needs runtime verification; managed binding
tests do not establish full visual or input parity.

Siege overlay b199 is connected but not native-accepted. Stock widget dependencies
include a construction-controller widget even for passive bindings. Never pass
native MapSiegeVM or invoke selection/update/tooltip producers on the client.
Validate menu close, conversation/modal suspension, late join, siege assault/sally
return and teardown. Following uses native captured camera distance; detached zoom
tracks a local distance and still needs terrain-clamp/rotation/reattach acceptance.
Production choices and tooltips remain missing, not proven1:1 read-only parity.

Siege-tent capture is an unwired, runtime-sensitive read of native entity/mesh
handles. Use only the publishing thread and the current disclosed party's prepared
visual. Never call native visual creation or derive hidden strength to reproduce
flag scale. Bound traversal, reject ambiguous geometry and revoke failed/stale
presentation; do not substitute a human for an intentional tent. b188 compile
success establishes API compatibility only, not native lifetime/visual safety.

Party-animation capture reads native skeletons and is runtime-sensitive even
without writes. Require publishing-thread/map ownership, current disclosure,
unchanged visual identities and matching catalog body shape. Never turn an absent
native human (including siege tents) into an invented idle figure. Bridge44 batches
are publication/session/catalog-bound and limited to64 poses; network revisions
must be translated by the server, not copied from host-file counters. No new
hot-path diagnostics are enabled. Rendering, native lifetime and full-density
refresh validation remain open; isolated builds/contracts cannot establish them.

Protocol50/bridge45 renderer follow-up must preserve the native campaign animation
clock (0.25*real dt, including stop/wait/fast-forward), not assume wall-clock playback.
Only exact catalog-built actors may accept poses; validate the complete mounted
tuple before setting any native action. Do not force an obsolete action over a
native successor on release. Dialogue playback still defaults to its prior0..10
domain; map instances explicitly admit0..16. Native scene tick interaction and
restoration to travel after raids/battles remain unverified.

Bottom-bar capture must run on the host UI thread and read existing prepared VMs
only. Do not construct MapBarVM or invoke native Tick/Refresh/commands in MP:
these subscribe to campaign events and read/write campaign state. Missing or
replaced source clears output. The detached UI must preserve host visual button
states without granting campaign time/navigation/army-management authority.
Current bridge40 source is not native-verified; client presentation is pending.

World battle markers must originate from the existing host event view and satisfy
both prepared and current disclosure. Host viewport culling must not replace
disclosure when the client uses a detached camera. The capture candidate reads
private managed view metadata and native campaign-position conversion; it is not
native-accepted and currently has no callers. Missing metadata, invalid coordinates
or overflow must clear presentation rather than retain stale events. Snapshot-local
IDs cannot be used as persistent interpolation identities. Settlement-related events
must use their separate native presentation path, not duplicate standalone markers.

SettlementMapEventType is copied from the existing host nameplate, not inferred
from undisclosed campaign events and not filtered with quest/production range rules.
Only disclosed settlements may carry a nonzero value; removal and event end must
propagate0. The native range0..5 is separate from quest flags. Protocol42/bridge37
source integration still requires live raid/siege/rebellion/sally-out comparisons.

Portrait pose observation is a default-off, runtime-sensitive candidate even
though it only reads managed pose outputs. Native generic cache implementations
may share patched code: every callback must filter the concrete character cache.
Preserve original RNG calls/results and exceptions; never infer equipment changes
from pose differences. Successful substitute-method tests do not prove native
hook safety. Internal observations must not be published unless attached to a
currently host-visible portrait. Encounter-only capture/transport is now in source
behind the explicit gate; replica-owned rendering remains unimplemented. See
[transport boundaries](CODE_MAP.md#visible-encounter-portrait-pose-transport-2026-10-13-candidate).

2026-10-17 follow-up supersedes the unimplemented-rendering statement: a separate
replica provider and request-scoped pose override now exist, still default-off
and not native-accepted. Do not widen the override to all CharacterCode requests,
reuse ordinary cache keys or suppress native exceptions. Keep the stock base's
resource release lifecycle and verify it in native repeated-menu/rejoin tests.

Standalone mission-dialogue source exception is limited to exact land
Conversation opening/behavior/view ownership. MissionMode.Conversation alone
must never admit hideout/settlement/battle paths. Only a successful same-campaign
map publication can anchor the overlay; failure/close must not keep an old line
alive. Never run host camera/agent update methods to capture their presentation,
or claim the fixed map tableau reproduces a full terrain conversation scene.
Bounded scene capture must remain read-only, reject unsupported visible actors,
and bind framed poses to the matching descriptor. Builds do not establish native
terrain/lighting or packet safety. See [scope and remaining 3D gates](CAMPAIGN_MAP_MISSION_DIALOGUE.md).

Replica conversation HUD must never recompute hidden strength, discover additional
parties/quests or resolve hidden hero identities. Copy the host's visible native
VM, reject stale hidden payload and validate image codes/resources before stock
thumbnail work. Thumbnail generation is runtime-sensitive; isolated contracts do
not prove visual safety/parity. See [gates](CAMPAIGN_MAP_CONVERSATION_HUD.md).
The static StoryMode dragon_banner supplement is shared MP catalog data: deploy
identical client/dedicated XML before fresh startup. Never remove portrait slot4
to hide an unavailable item; preserve fail-closed resource validation. Existing
field/village/siege/hideout loadout selection and base catalog order stay unchanged.

A replica map has no battle spawn session: stock match expiry must not own its
ending. The lifetime candidate excludes only the server map's Playing lobby tick;
native waiting, client inactivity and explicit Ending/UDP processing stay intact.
Shared-method patching requires native expiration and map/battle transition proof.
See [confirmed dump and remaining gates](CAMPAIGN_MAP_LOBBY_LIFETIME.md).

Replica dialogue reconstruction must not deactivate or steal focus from a local
escape menu, options screen or inquiry. Native options live on the same
MissionScreen: TopScreen equality alone
does not establish dialogue ownership; the active MissionOptions layer blocks
reconstruction. The options view is added only to the isolated map client, not
globally to stock battle view stacks. Deferred Escape belongs to a single input
layer and is cancelled on focus loss/replacement/teardown. The stock menu remains
the owner of disconnect and its confirmations; no remote dialogue answer is sent.
See [source policy and outstanding native gates](CAMPAIGN_MAP_ESCAPE_INPUT.md).

Movement-target source integration must not be mistaken for native acceptance.
Host capture, server and client enforce current disclosure; ordered empty states
clear cancellation and a two-second monotonic receipt limit hides stale targets.
Catalog/dynamic synchronization must reach the sample's revisions before display.
Client hover or detached camera cannot author host movement. Native decal handles
belong only to the replica scene and must be released before it; all battle-return
paths still need regression. See [integration gates](CAMPAIGN_MAP_MOVEMENT_TARGETS.md).

Hover decals must use admitted host-native frames/diplomatic colors, never guessed
banner/nameplate colors or restored authoring helpers. Native entities belong only
to the replica scene and are released before scene teardown. Invalid/absent frames,
hidden targets or lost input must not retain a visible ring. Native material/frame
calls remain runtime-sensitive: source/codec tests do not prove rendered parity.
Map return from every battle path remains a regression surface. See
[candidate, transport versions and open gates](CAMPAIGN_MAP_HOVER_DECALS.md).

Body visibility does not imply pick admission. Non-main raft parties remain
renderable but must not receive ordinary hover information. The custom pinned
summary was removed in b298; local map clicks must not issue campaign orders. Recheck the
current native raft state before host tooltip capture; stale publication cannot
authorize it. State transitions and removal clear hover payloads even when map
input is yielding to another UI. Main-party exemption is retained; prisoner and
army redirection rules are still pending.

Map picking candidate must use only the owned replica scene, never Mission.Scene
or a campaign scene. Known collision handles do not grant disclosure: current
dynamic visibility, body admission and parent-inclusive geometry visibility must
all pass. Remove owned mobile pick bodies before their scene, clear static handle
references and hit arrays, and never dereference stale/unknown handles. Native
query/body calls require live verification; no radius fallback may hide a failed
native implementation. See [candidate boundary](CAMPAIGN_MAP_RESUME_2026-09-26.md#native-scene-picking-candidate-2026-09-28-not-runtime-verified).

Current native handlers enforce exact peer/lease/session/age/disclosure and bounded
per-peer/aggregate chunk budgets before submitting to the local relay. The
presenter may show only the current hover/mode response, must clear on map input
loss, and must never hide another component's global tooltip. No campaign provider
is invoked on MP. Earlier unwired descriptions are historical; native capture/
relay/render safety and parity remain unverified. See [network boundary](CAMPAIGN_MAP_RESUME_2026-09-26.md#tooltip-native-network-candidate-2026-09-28-source-only)
and [presentation boundary](CAMPAIGN_MAP_RESUME_2026-09-26.md#tooltip-stock-presenter-candidate-2026-09-28-not-native-verified).

Local tooltip frames require exact launcher-owned run/process identity and bounded
age/round/request correlation. Same-user files are not a security boundary against
that user's other processes. Remote clients never select paths or process IDs.
Track three fixed run-owned relay files in future native cleanup. Host formatting
is runtime-sensitive and not native-verified; no MP handler submits requests yet.
See [ownership and acceptance boundary](CAMPAIGN_MAP_RESUME_2026-09-26.md#launcher-owned-tooltip-relay-2026-09-28-source-candidate).

Tooltip grants must echo the current client challenge; reset challenge and interest
together at lifecycle loss. Enforce message direction in actual native handlers.
Successful decoding/correlation never grants access. Host tooltip lookup requires
fresh successful publication; failed/partial publication invalidates prior proof.
The source entry is not live yet and native restoration/visual acceptance remain
open. See [host-entry boundary](CAMPAIGN_MAP_RESUME_2026-09-26.md#tooltip-semantic-envelopes-and-host-lookup-2026-09-28-unwired).

The unwired native-tooltip adapter restores global text-variable entries, idle
parser stacks and audited thread-local grammar state; it rejects shared-empty
writable templates. It does not clone arbitrary nested TextObjects or guarantee
replacement models are side-effect-free. No native capture success is established
by pure tests, compilation or the isolated installed-library grammar probe. See
[candidate and remaining gates](CAMPAIGN_MAP_RESUME_2026-09-26.md#host-native-tooltip-capture-candidate-2026-09-28-unwired).

Tooltip lease grants must be authenticated and scoped to the current exact peer,
map and host session. Neither session ID alone nor a reused peer index establishes
that lifetime. Every render/send rechecks current disclosure; request-age bounds
must not be renewed by transit time. The new policy helpers remain unwired. See
[request lifetime and integration obligations](CAMPAIGN_MAP_RESUME_2026-09-26.md#tooltip-request-lifetime-boundary-2026-09-28-candidate).

Detached tooltip correlation is not authorization: host visibility, peer/mission
ownership and freshness must be admitted separately before sending or displaying
rows. Never use menu-context provider arguments or force IsInspected. Native
provider calls can replace process-global text variables; do not treat them as
side-effect-free, invoke the host's visible tooltip, or call global ClearAll for
cleanup. The payload helper has no live callers yet. See
[isolation audit and remaining gates](CAMPAIGN_MAP_RESUME_2026-09-26.md#tooltip-provider-isolation-and-detached-payload-foundation-2026-09-28).

Deferred map reconciliation must consume latest admitted stores, not an older
merged payload. Stale replay can resurrect hidden entities as well as suppress
party reappearance. Reconcile membership and overlays together; never repair
only the main party or bypass host visibility. See
[ordering correction](CAMPAIGN_MAP_RESUME_2026-09-26.md#deferred-reconciliation-ordering-correction-2026-09-28).

Mobile-body correction: logical MainParty admission is not permission to draw its
body in a settlement. Hide only owned mobile body/fallbacks; preserve camera and
settlement occupant metadata. Label projection does not imply body visibility.
Pinned UI focus must not prevent host-update invalidation. Settlement 3D banners
and naval/tent variants remain separate gaps. See
[source correction / gates](CAMPAIGN_MAP_RESUME_2026-09-26.md#mobile-body-admission-correction-2026-09-28).

Settlement occupant badge candidate (26/22/7): do not enumerate/publish occupants
unless the settlement passed disclosure and the host's native in-range gate.
Apply native garrison/militia/disguise/army exclusions; transmit only badge kind,
bandit flag and already admitted clan heraldry. Never infer client parties or
replace absent banners. Range loss must suppress retained catalog badges. Large
lists require chunking before a native direct header, bounded allocation and
complete-revision admission. Capture/sort temporal parity, transition cost,
remote peers and battle re-entry still require native evidence.
See [candidate](CAMPAIGN_MAP_RESUME_2026-09-26.md#settlement-occupant-badge-candidate-2026-09-28).

cmp-b10 improves observed Vostrum geometry but does not establish full parity.
Wall/preparation state must be validated and applied after level visibility while
the owned root is hidden. Capture mirrors installed native inputs, not actual
post-refresh child visibility; game-version compatibility, active siege/damage,
live banners, remote peers and adjacent battle lifecycle gates remain open.
See [native result and acceptance boundary](CAMPAIGN_MAP_RESUME_2026-09-26.md#wall-and-siege-preparation-candidate-2026-09-27).

cmp-b9 native helper removal must never touch live replacement banners or siege
anchors. Snapshot/ancestry validation precedes all removals; native acceptance
pending. See [candidate and limits](CAMPAIGN_MAP_RESUME_2026-09-26.md#fortification-authoring-helper-candidate-2026-09-27).

cmp-b8 level-only candidate passed bounded Avalyps/Lavenia native comparison, not
full parity: Vostrum geometry extras remain. Private
host field versioning and owned native child lifetime/visibility are sensitive.
Unknown state must hide; never infer a civilian level. Wall/preparation/banner
overrides and companion-mission dialogue remain open.
See [scope](CAMPAIGN_MAP_RESUME_2026-09-26.md#host-selected-settlement-levels-2026-09-27-bounded-native-result).

cmp-b5 root admission passed source/build/tests and bounded visible-map use only;
native hide/reappearance transitions remain unverified. Missing/ambiguous roots
remain hidden; discard references before native destruction. Stock tag coverage
does not establish arbitrary-map coverage, variant parity or reveal readiness.
Native Avalyps/Lavenia comparison failed building-variant parity. Party-menu
companion Conversation is not captured; do not generalize map-dialogue success.
See [candidate and limits](CAMPAIGN_MAP_RESUME_2026-09-26.md#static-settlement-geometry-admission-2026-09-27).

Settlement geometry gap (2026-09-27 source audit): hidden nameplate removal does
not hide stock Main_map settlement geometry. Do not claim host-only geometry
disclosure until roots and variant visibility are bound to host state. The cmp-b4
authoring-circle correction is confined to owned map scene setup; native entity
removal remains runtime-sensitive and requires fresh visual/lifetime verification.
See [investigation](CAMPAIGN_MAP_RESUME_2026-09-26.md#settlement-scene-presentation-investigation-2026-09-27).

Map camera/presentation (2026-09-27 candidate): manual view freedom must never
expand host visibility or mutate campaign state. Return-button clicks must not
select objects behind UI; dialogue blocks map input. Hidden deltas clear settlement
tracked/inspected bits. Protocol 23/bridge 19 requires coherent roles. Contract tests
do not prove native camera smoothness, button hit-testing or multi-peer behavior.
Tracked edge labels may bypass camera culling only after host disclosure admission.
Preserve actual projected coordinates and WSign for native edge placement; a
(-1000,-1000) sentinel would lose the tracked object's direction. cmp-b3 corrects
the native cmp-b2 Tevea failure; cmp-b3 passed bounded native left-edge/zoom
comparison and attached-camera dialogue wheel/close checks. Behind-camera labels,
untracking, native pan/rotation and detached-dialogue preservation remain open.
See [candidate and open gates](CAMPAIGN_MAP_RESUME_2026-09-26.md#host-camera-following-and-settlement-presentation-2026-09-27).

Dialogue motion invariant (2026-09-27, source candidate): live phase must not enter
immutable tableau/text equality or restart their chunk transfer. Only exact
descriptor hash + dialogue revision + increasing sequence + matching 1-3 actor
count admits a pose. Future/stale samples do not create or reopen a scene. Motion
has a 512-byte cap, finite bounded fields, one latest pending client sample with
0.5-second local expiry, and yields to unfinished text transfers. Native body
reads/writes are potentially runtime-sensitive despite being visual-only; resolve
all actor actions before mutation and never affect physical battle agents. No new
hot-path diagnostics. Native cmt-b25 transport/retention passed but smoothness
FAILED: user-observed jerking actors. Direct repeated phase writes can create
discontinuities; double ticking remains unproven. cmt-b22 modules were restored.
This is not facial-channel or full visual parity evidence.
Correction candidate: same-action packets steer bounded playback speed rather than
seeking phase; native cyclic flags/duration determine wrapping, not string names.
First pose/action replacement may seed phase. Expired samples stop correcting after
0.5 seconds, and resource replacement clears playback. The user confirmed smooth
body motion in the inspected cmt-b27 dialogue; first/repeat retention and both
closes passed, with b27 retained after exact cleanup. This does not establish
facial/HUD parity, exact remote phase timing or adjacent battle regression.
See [bounded native acceptance](CAMPAIGN_MAP_RESUME_2026-09-26.md#cmt-b27-native-rate-steering-result).

Automatic mission adapter risk boundary (2026-09-26, source-only): its separate
default-off gate must remain until native acceptance. Session input requires exact
live process/campaign identity and fresh monotonic heartbeat. A successful command
is never mission readiness. Only the exact synchronously opened native Mission is
owned, and only an owned map may be ended by this adapter. Battle teardown requires
the authoritative result-publication callback; map return additionally requires
matching applied aftermath, final stage and actual host MapState. No host HTTP
fallback, foreign mission adoption, retry loop or inter-stage map is permitted.
Native-sensitive operations are the ListedServer reflection surface, option
selection, pre-open topology publication and Mission identity/state observation;
they require field, siege/lords-hall, hideout and abort/retreat runtime evidence.
See [lifecycle acceptance checklist](CAMPAIGN_MAP_AUTOMATIC_LIFECYCLE.md).

Current field verification boundary (2026-09-10): `m4zclive-l1-01` returned `Timeout/NoHeartbeat` before control readiness/bootstrap although the later retained role-status snapshot has a recent heartbeat. That historical run did not retain the failed read/decision; do not assert a dead server, a proven false alarm, a mission failure or a dependency-load root cause. The subsequent source/contract correction retains the rejected observation separately from later finalization snapshots; it does not recover historical data or establish native progression. Automatic bounded timeout finalization, graceful exact cleanup, full temporary-install restoration and preservation of all five dumps passed for the historical run. Native-crash handling and mission progression remain unverified. [Live evidence](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#26-clean-zero-client-live-attempt-stops-before-bootstrap-2026-09-10), [focused correction](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#27-exact-role-health-rejection-source-and-contract-correction-2026-09-10).

Role-health evidence invariant (2026-09-10): preserve the rejected read and its classifier UTC before finalization; a later readable/fresh status MUST NOT replace that observation or justify retroactive acceptance. Missing/not-visible, read/parse failure and a stale timestamp remain distinct evidence even when their existing outcome is `NoHeartbeat`. Keep identity/capability/schema rejection and the five-second heartbeat/180-second progress defaults unchanged. Diagnostic projection must remain bounded, detached and failure-only, and its own failure MUST NOT supersede the primary rejection. [Canonical field contract, activation, cost and limitations](BUILD_TEST_DEBUG.md#exact-role-health-rejection-evidence-2026-09-10).

Scoreboard dependency invariant (2026-09-09, implemented at source/L1 in `a6fe74f`): every mission stack containing `MissionScoreboardComponent` while `GameNetwork.IsServerOrRecorder` can be true MUST also contain a valid `MissionMultiplayerGameModeBaseClient` before `AfterStart`, or MUST remove the complete scoreboard contract only when all dependent server components and clear/remove lifecycle calls remain safe. Direct CoopBattle and full TdmClone now use a pure decision plus one minimal server bridge inserted immediately before the scoreboard, followed by a fail-closed assertion. Existing game-mode client dependencies suppress insertion, and scoreboard-free stacks do nothing. Reusable hideout construction retains its established wrapper bridge; siege and other safe modes remain unchanged. Never guard or swallow only `AfterStart`: the exact engine class also dereferences `_mpGameModeBase.RoundComponent` in `OnRemoveBehavior` and `OnClearScene`. No default-on hot-path diagnostic or lifecycle Harmony suppression is permitted. Focused tests, 24/24 and both CompileOnly builds passed; native lifecycle regression and L2 remain unverified. [Implementation, evidence and next gate](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#19-scoreboard-server-dependency-source-and-contract-closure-2026-09-09).

Failure-finalization invariant (2026-09-09, source/L1): a full live `CimInstance` process set MUST NOT exist inside the Runner or enter terminal JSON. Process acquisition MUST use the exact provisionally owned isolated collector, project only the five required scalar fields, and enforce total time, private-memory, output-size and record-count limits. One validated lightweight capture SHOULD be reused for descendant discovery, fatal-helper correlation and crash/hang publication. Optional collector failure MUST remain structured, MUST NOT erase the primary Crash/Timeout artifact, and MUST NOT prevent exact cleanup; destination write failure remains separately fatal. CrashUploader/WerFault require exact path plus owned-tree or command-line PID correlation; Watchdog remains non-fatal. These rules affect shared Feasibility, DedicatedSpawnSmoke and Record cleanup, not any battle adapter. Dual-shell focused contracts, 24/24 and both CompileOnly builds passed; real live failure finalization remains unverified and native `0xc0000005`/L2 remain open. [Implementation and evidence](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#17-bounded-failure-evidence-source-and-contract-closure-2026-09-09).

Latest native field boundary (2026-09-09): clean `m4pl-p1-l1-01` proves the corrected parent-liveness contract through control readiness, seven acknowledgements, confirmed `start_game`, one `start_mission`, and `MissionOpening`. It then proves only a dedicated APPCRASH `0xc0000005`; no dump or fault module exists, so no native root cause may be asserted. The subsequent shared failure-evidence finalizer stalled at approximately 6.0 GiB private memory, stopped servicing its lease, and required exact identity-checked manual Runner termination; child terminal evidence is incomplete, attempt 2 was Not Run, and L2 remains open. Before another native attempt, bounded failure finalization MUST be established across Feasibility and all shared battle paths: do not retain/serialize a full heavyweight live `CimInstance`, keep watchdog handling non-fatal, preserve exact WER/CrashUploader correlation, service cancellation/lease, bound memory/time, and guarantee terminal artifacts plus cleanup. Only then enable or verify dump capture for one fresh rerun. Full 218/32-file restoration, protected result, processes, ports and 8/8 lock probes passed. [Canonical evidence](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#16-clean-published-liveness-corrected-rerun-native-mission-opening-crash-and-failure-evidence-stall-2026-09-09).

Previous live field boundary (2026-09-09): the first attempt exposed an opening-readiness namespace mismatch and a stalled child failure path; original installations/resources were restored, but no mission or L2 pass was reached. The readiness literal is now corrected to the exact ListedServer interface while retaining the native idle guard and one-shot mission command. Shared failure handling now separates fatal reporters from cleanup-owned Watchdog, shortens only support-role cleanup, initializes the Windows PowerShell 5.1 hash command, and records failure-evidence/cleanup phases. At that stage bounded diagnostics did not reproduce the prior stall or high-memory observation, so automatic live-failure cleanup and native L2 remained unverified. [Failure audit and correction boundary](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#13-bounded-failure-diagnostic-and-sourcecontract-correction-2026-09-09).

Previous clean field blocker (2026-09-09): `m4r27-live-01-01` loaded the corrected exact dedicated DLL but cancelled before readiness when `Assert-CoopSpawnSmokeParent` rejected a repeated liveness check. Initial admission and immutable parent/child run, nonce and PID bindings succeeded; the combined rejection did not retain its failed subcondition. Preserve orphan detection and exact binding, but require per-fact rejection evidence and a measured freshness contract that tolerates supported startup scheduling. Do not remove the guard, add a blind sleep, extend mission timeouts, or infer a readiness/battle defect from this earlier orchestration failure. Automatic cleanup, watchdog non-fatal semantics, full restoration, ports and locks passed. [Clean rerun audit](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#14-clean-m4-l2-rerun-parentliveness-cancellation-2026-09-09).

Parent-liveness correction invariant (2026-09-09): output capture MUST remain time-sliced and lossless at completion; a high-volume child MUST NOT monopolize the parent lease-renewal loop. Parent admission MUST retain distinct manifest/lease/intent/heartbeat/process facts. A transient unreadable snapshot MAY use the last exact acceptance only through the pure bounded fallback classifier, within the configured heartbeat window and only while the cached exact process identity remains live. Identity mismatch, non-Active status, invalid/stale heartbeat, expired read grace and process loss MUST fail closed and SHOULD retain the failure-only rejection artifact, including the fallback decision when evaluated. Never increase the mission timeout, remove the heartbeat, accept a PID without start-time identity, or treat source/L1 verification as native L2. [Correction evidence](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#15-parentliveness-source-and-contract-correction-2026-09-09).

Local field isolation (2026-09-09): a requested smoke profile with invalid configuration or path MUST fail without falling back to Documents. Local result evidence requires an existing RunId-bound sentinel, real Suppress decisions and explicit RunLocal scope; missing files or legacy global claims cannot pass. Never reinterpret a local checksum as proof that the personal campaign file was measured. The previous OneDrive backup/restore staging wrapper is obsolete. No diagnostic flag or native scan was added; same-process reset and native regression remain unverified. [Contracts and scope](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#11-local-only-file-isolation-2026-09-09).

Milestone 4A's native-agent observer is retained only under explicit default-off FieldDedicatedSpawnSmokeV1. Native reads remain potentially runtime-sensitive. Never retry start_mission, relax the pinned fixture/hero identities, bypass production/active-battle peer gates or claim same-process reset from two fresh processes. The separately approved 2026-09-10 exception permits only the bound zero-client field mission's initial clock/peer admission through `PreBattleHold`; its canonical conditions and lifecycle are in [RUNTIME_FLOWS.md](RUNTIME_FLOWS.md#field-automation-zero-client-pre-battle-admission-2026-09-10-source-contract). Preserve real pause, exact mission/snapshot identity, native-only spawning and result suppression. Unknown state, clients, failure, mission replacement/end or active battle must not receive the exception. The targeted native IL corridor is version-sensitive: fail installation before native commands when it does not match, and remove only its dedicated Harmony owner. Native progression and cleanup remain unverified. See [M4 admission, isolation, cleanup and verification boundaries](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md).

Last source verification: **2026-09-09** (`a6fe74f`; `m4sd-c1` 24/24; `m4sd-b1` client/dedicated CompileOnly passed with installed inventories unchanged)
Last automation-control source/contract verification: **2026-09-09** (`m4b-readiness-runner-contracts-20260909-01`; exact fatal-helper classification, role-specific cleanup grace, Windows PowerShell 5.1 hash initialization, failure-phase markers, and field readiness; 24/24)
Last exact-fixture verification: **2026-09-02** (`baf5c69`; corrected clean contracts 23/23; both compile-only projects passed; `m3b-live-capture-02` captured one exact private mixed field payload with hash/provenance/qualification, protected-result, and cleanup checks passing; content/privacy oracle and replay pending)
Last controlled client/dedicated staging verification: **2026-09-02** (`m2b3a-pub-b-01`, `m2b3a-stage-01`; clean `5d6a6c6` client `A363B19B...C91C0075` and dedicated `2E1494BC...C0CA1414` installed with complete pre-images; no product process launched)
Last dedicated/client-control runtime verification: **2026-09-02** (`m2b3a-live-r2-01`; exact loaded identities, live role health, terminal `Connected`, six independently acquired/released resources, exact cleanup, protected-state preservation, and passing-path crash/hang absence confirmed)

## Non-negotiable runtime invariants

Campaign-map merge invariant (2026-09-26): full and incremental consumers MUST use the same tested `CoopCampaignMapReplicaStateProjection.Merge`. Do not reintroduce per-consumer field lists: previous copies independently omitted markers or label-color/hidden-information fields. Transport/clone tests alone do not prove end-to-end projection. Every visible-state property must have a tested source; visual equipment arrays must remain detached. The matching `cmr-b10` candidate now has bounded live movement/dialogue evidence, not exhaustive per-field visual parity proof.

Campaign-map nameplate distinction (2026-09-26 source candidate): party count/name text uses the host-relative native diplomacy/army palette, not faction banner or cloth color. Keep transported `NameplateColor` separate; clients must not reconstruct campaign diplomacy. Current source is wire 22/bridge 18/catalog 4 (atomic dialogue/tableau payload plus native nameplate projection; the live-tested `cmr-b10` used 20/16/4). Coherent `cmr-b10` passed bounded live startup, selection, zoom, movement and read-only dialogue lifecycle without an observed crash; this is not exhaustive visual/performance proof. Exact-owned cleanup and 64-file config/save preservation passed; the candidate remains installed. Attached/settlement/raft label suppression MUST NOT drive model visibility: the overlay's return value is model projection eligibility, while `IsVisibleOnMap` includes label-specific suppression. Label distance is spatial camera distance, not projected depth; the party head anchor is a fixed 0.8 world units. Event-position and main-party portrait/navigator parity remain incomplete.

Hidden-number boundary: `IsPartyInformationHidden` requires zero transmitted party/army count, size and cohesion fields; clients display `?` and suppress those army numeric rows. Native nameplate count/extra strings cannot contain hidden numbers, but preserve native `?` suffix presence. Masking only the UI while sending the true number is not acceptable. Hide/reveal must invalidate the dynamic projection even when both numeric values are zero. Host helper healthy/attached-army formatting is implemented but not live-verified. Native tooltip visibility, remaining main-party-specific presentation and broader catalog information remain pending parity checks. Do not claim complete no-leak or native-tooltip parity from this numerical guard alone. New strings are bounded, but reduced two-entity batches increase initial snapshot message count; measure transfer/performance in the next coherent native run.

### 1. One physical agent spawner

Map-dialogue tableau contract (2026-09-26, source-wired but not deployed): validate a maximum of three visible actors and 64 KiB before allocating/decompressing the visual transfer. Camera/actor frames must be finite, orthonormal and right-handed; separate scale is bounded. Identifiers cannot carry filesystem paths. Missing native readiness/fields must leave the optional visual capture unavailable, not query a hidden roster. Close/invalidation must discard delayed earlier chunks, and a mission reset must clear revision state. The renderer resolves installed resources and owns its scene lifecycle; structural descriptor validity does not prove native resource safety. Native map-tableau calls are runtime-sensitive even when read-only. Host capture is now called only during the opt-in map publisher's active dialogue; native capture is not runtime-verified. The client renderer is now source-wired but not deployed/runtime-verified. Its 15-second monotonic readiness limit does not preempt Scene.Read or individual native calls. No unbounded resource wait or hot-path diagnostic is added; one failure/cleanup summary per attempt is permitted.

Native server mission logic is the only owner allowed to create physical battle agents. Cooperative code may:

- supply snapshot-driven troop data;
- inject body/equipment into `AgentBuildData` before spawn;
- delay and replay the native client `CreateAgent` message;
- bind stable entry identity and peer control after materialization;
- repair presentation only when the exact pre-spawn path cannot express a safe field.

It must not create a second client-side or server-side physical agent for the same logical entry.

Why protected: duplicate creators cause ownership conflicts, duplicate corpses, wrong death routing, invalid native pointers, mismatched agent indices, and non-deterministic cleanup.

### 2. Stable entry identity outranks agent index

The durable identity is the snapshot entry ID plus the current materialization/generation context. Agent indices are temporary transport/runtime handles and can be reused after removal.

Never:

- match a delayed creation packet to an entry by index alone;
- delete a pending packet solely because a removal/death references the same index;
- apply old ownership, equipment, death, or control state to a new generation;
- treat list position as stable campaign identity.

### 3. Topology contract precedes campaign-scene open

A remote client must receive and validate the compact pre-mission scene/mode/scenario contract before opening a campaign-derived mission. The later full snapshot cannot safely repair a client that already opened the wrong scene or mission shell.

Mismatch and timeout must fail closed with a controlled abort.

### 4. Full snapshot identity must match topology

Battle ID, instance ID, scene, game mode, battle index, scenario, schema, and hashes must remain consistent across:

- campaign capture;
- `battle_roster.json`;
- dedicated mission start;
- pre-mission topology contract;
- V2 snapshot manifest/chunks;
- runtime snapshot state;
- materialized entry map;
- reconnect state;
- `battle_result.json` and writeback journal.

Do not silently substitute a “close enough” scene or payload after a peer accepted a different contract.

### 5. Initial materialization is not reinforcement handling

The client pacing queue exists to distribute the initial native agent burst. After the client sends the valid scenario-specific readiness acknowledgement, active-battle `CreateAgent` messages are native reinforcements and must remain immediate.

The initial-complete marker resets only for a new mission/general cleanup, not for every later entry-map update. Reopening it during battle can strand reinforcements in a completed initial queue and route their death/removal traffic to stale agents.

### 6. Server authority is final

Clients send intent for side, entry, spectator mode, spawn, commander orders, formation orders, siege-machine selection, ladder interaction, and AI-control handoff. The server validates and publishes the accepted state.

Local bridge files and UI state must never override server authority.

### 7. Readiness is multi-dimensional

Do not collapse these into one boolean:

- pre-mission contract active;
- full snapshot applied/acknowledged;
- entry-status snapshot current;
- authoritative agent-entry map current/acknowledged;
- scenario initial materialization ready;
- village/field/deployment boundary ready;
- side/entry selected;
- commander/deployment ready;
- reconnect finalization ready;
- native mission loading finished.

Each has a different owner, invalidation event, and transmission/version.

### 8. Per-mission static state is fully reset

The code uses substantial static process state. Every new mission, normal end, startup abort, and relevant disconnect/reconnect replacement must clear or rebind it.

Protected reset surfaces include snapshot, topology, phase, authority, selection, spawn, lifecycle, reconnect, control, exact transfer cache, agent ledger, deferred create-agent queue, initial readiness, commander/deployment, boundaries, siege object maps, machine/ladder state, result state, and observer guards.

### 9. Campaign writeback is exactly once

The campaign host must validate active campaign identity and stable result identity, apply all affected systems successfully, then journal the result. A failed attempt that did not journal may retry; a journaled result must not apply again.

Multi-stage casualties must be aggregated once. Do not apply stage deltas and then apply the same final total.

The in-save journal alone is not enough: a save made before the battle has no entry, and the shared `battle_result.json` outlives the battle. A successfully applied result is therefore also retired in `CoopBattleResultAppliedJournal` (outside saves); the tick consumer must check it before taking a lease. Only the explicit checkpoint restore (`_hostRestoredResult`) may apply a retired result.

### 10. Scenario contracts remain isolated

Field, village, siege assault, sally out, siege ambush, relief, lords hall, and hideout paths have different native mission stacks and assumptions.

Examples:

- external siege assault is foot-only; siege ambush can use rider/mount groups;
- field and village deployment boundaries have separate geometry/readiness contracts;
- lords hall is an indoor stage with separate result bridging;
- blockade variants are explicitly unsupported;
- hideout day/night paths use different controllers and phase rules.

Never broaden a condition from one scenario to `IsBattleMap`/`IsSiege` without proving the other subtype behavior.

### 11. Native behavior composition and order are contracts

Many TaleWorlds behaviors resolve peers, teams, spawn logic, siege controllers, lobby equipment, or views during early lifecycle callbacks. Removing or moving a behavior can crash later code that appears unrelated.

Preserve server/client separation and validate required behavior presence after composing a stack.

### 12. Client and dedicated reference profiles stay separate

Both products emit an assembly named `CoopSpectator`, but they compile different entry points and reference sets. Dedicated must use its explicit linked-source graph and compatible server references. Client-only Campaign/UI dependencies must not leak into dedicated runtime.

### 13. Diagnostics do not become production work

Per-frame, per-agent, synchronized-message, native-object, and full-roster diagnostics must be disabled by default and require explicit verbose opt-in. Log formatting and collection must remain inside the gate.

Diagnostics that mutate native/runtime state are not “just logging” and need a separate safety justification.

Temporary diagnostic code must be removed before the task is considered complete unless the approved plan explicitly retains it as production diagnostics. Retention requires explicit approval and documentation of:

- its default disabled/enabled state;
- every activation mechanism;
- expected execution frequency and performance cost;
- output volume and storage location;
- native, network, synchronization, and lifecycle risks;
- the scenarios and runtime roles in which it was validated.

### 14. Campaignless conversation safety does not fabricate campaign state

`CampaignlessConversationMissionSafetyPatch` may short-circuit `ConversationMission.OneToOneConversationAgent` with a null result only when `Campaign.Current` or its `ConversationManager` is unavailable. When both exist, the original native getter must run unchanged.

The dedicated build has no campaign state and therefore always uses the guarded null path if this getter is reached. The patch is a crash guard, not a replacement conversation manager and not permission to run campaign-only conversation behavior on multiplayer/dedicated roles.

### 15. Exact-siege scene occlusion changes only on a matching remote client

`CoopSiegeSceneOcclusionSafetyContract` may disable scene occlusion only when all of these facts are true:

- the role is a remote client, not server/listen server;
- a matching active pre-mission topology contract exists;
- the scenario is a siege battle;
- the mission shell equals `SiegeMissionWithDeployment`;
- runtime and topology scene names are both present and equal after normalization.

Missing/mismatched topology, non-siege scenarios, different mission shells, and server/listen-server roles must preserve native occlusion. The accepted decision is applied in `MissionMultiplayerCoopSiegeAssaultWithDeploymentClient.OnBehaviorInitialize` before base initialization/renderer activation.

### 16. Battle-test lobby control remains run-scoped and non-authoritative

`CoopLobbyAutomationController` is disabled unless the complete explicit automation profile is present. It may request the normal TaleWorlds lobby join only after the request matches the `RunId`, run-token hash, loaded client-module hash, command lifetime, exact server identity, run-scoped owned-host record, still-live dedicated PID/path/start time, and active local UDP port. Automation must neither trust nor mutate the production persisted local-host marker.

Scene `Map` and native serialized `GameServerEntry.UniqueMapId` are distinct identities. The runner must never copy or infer the latter from the former. It may request a non-empty unique-map selector only from an authoritative native value for the same registered scene; otherwise it must omit that optional selector while retaining the run-unique name, exact port/game type, singular-match rejection, and owned-host proof. This boundary is shared by every battle type.

`NetworkHandoff` evidence must originate from the actual `GameNetwork.StartMultiplayerOnClient(string,int,int,int)` patch after the final one-shot address rewrite. Optional version-specific lobby reflection patches must not be the sole observer and must not emit a duplicate notification. `Connected` additionally requires both `GameNetwork.IsClient` and `GameNetwork.IsSessionActive`; native join success alone must not fabricate the terminal acknowledgement.

Before server discovery, the controller may invoke only the exact installed public `LobbyState.TryLogin()` path, from the main application tick, after proving the exact active `LobbyState`, reference equality with the resolved `NetworkMain.GameClient`, `Idle`, no login already active, and no known privilege denial. It must retain at most one returned task, publish explicit waiting/success/fault/cancellation/denial/still-idle evidence, and never click UI, accept credentials, bypass platform checks, cancel a TaleWorlds-owned task, or retry blindly. This login boundary precedes and therefore applies equally to every battle type.

The controller must not create an alternate connection path, rewrite any address except through the existing validated local-host loopback patch, issue `start_game`, open a mission, fabricate readiness, or publish battle results. The server password must remain environment-only and absent from commands, artifacts, status, and logs. Status publication must remain strictly atomic and state-change-driven; per-tick logging is prohibited.

Request expiry may block a native join from starting. Once TaleWorlds owns the native join task, the module must not claim that the operation was cancelled or terminally expired; the external runner owns the timeout and exact-process cleanup decision.

### 17. Compile-only and run ownership never imply runtime proof

`CoopCompileOnly=true` must always require an absolute caller-owned output root, suppress all three installation deployment targets, suppress the client's implicit dedicated build, and keep output/intermediate/package state below the exact run root. The proof must compare recursive before/after SHA-256 inventories of the installed client, legacy-client, and dedicated module trees.

Every automation run root is fresh and exclusively owned by its `RunId`. Persist only the nonce fingerprint; reject cross-run, nonce, role-instance, duplicate, stale, reordered, malformed, partial, incompatible-protocol, and identity-mismatched records. An expired lease is abandoned evidence to inspect, not permission to delete or reuse the root.

An L0/L1 `Pass` proves only the named environment assertion, contract inventory, or compile operation. It must not be reported as loaded-binary, client/server connection, mission-open, battle-lifecycle, natural-completion, result, or writeback evidence.

### 18. Dedicated readiness and commands require an observable run-scoped channel

`ModuleReady`, process liveness, service authentication, a fixed delay, or an unacknowledged write must never be treated as proof that the dedicated command handler is ready or that a bootstrap command was accepted.

For the exact staged profile, `DedicatedCustomServer.Starter.exe` may create or rebind a native console after process creation. Redirected stdout/stderr may remain empty even while native logs and service heartbeats continue, and PID-correlated `rgl_log` output does not necessarily include .NET `Console.WriteLine` text. Redirected standard input/output and native logs are therefore supplementary evidence only.

The Milestone 2B.2D source path enforces this invariant: the external runner owns one fixed allowlisted command intent, the variable server-name field accepts only ASCII letters, digits, dot, underscore, or hyphen, and the exact dedicated role publishes run/token/hash/process-bound atomic acknowledgements for readiness, applied options, usable-map acceptance, and start-game progression. The control path remains disabled by default, exposes no generic production command surface, and performs no per-tick file I/O or logging when automation is disabled. Run `m2b2d-live-feasibility-20260901-01` runtime-confirmed the loaded hash, readiness, all seven acknowledgements, native `start_game`, and UDP ownership.

### 19. JSON dates and optional native logs must not destroy ownership or outcome evidence

Run-scoped process timestamps may deserialize as ISO strings or `System.DateTime` values depending on the PowerShell provider. Validation must normalize the original value directly. Converting a deserialized `DateTime` to a culture-dependent string before parsing can apply the local UTC offset twice, reject an exact live PID as reuse, and prevent cleanup. A client launch handoff must retain the original launch window, parent PID, launch-operation ID, process start/path/hash, and role identity; the aggregate must register the validated identity before any later fallible enrichment.

Exact dedicated and client `rgl_log` plus `rgl_log_errors` evidence remains required for every started owned role. A role-PID watchdog log is profile-dependent: capture and validate it when present, otherwise record explicit optional `NotProduced`. Dedicated and client inventories must remain distinct; a terminal client status must survive a thrown wait failure into the aggregate report, and a timeout after valid progress must retain the last run/token-validated non-terminal status with `IsTerminal=false`. Evidence retention must not supersede the timeout outcome. Missing optional evidence must not supersede the primary runtime outcome, while a present stale or identity-incompatible file remains a runner evidence failure.

Owned-process correlation must never be treated as proof of fatality by itself. Exact client/dedicated `CrashUploader.exe` and system `WerFault.exe` paths are fatal reporters; `Watchdog.exe` is an owned support process unless independent fatal evidence exists. Support-role cleanup may use a one-second graceful budget, while primary campaign/dedicated/client roles retain 15 seconds. Both paths must preserve exact PID/path/start-time validation and forced-termination evidence. Failure evidence and cleanup must emit separate phase markers so a future stall can be localized without enabling production hot-path diagnostics.

### 20. Campaign-map dialogue is a display-only host projection

The campaign host remains the only dialogue authority. Capture may read only the already formatted native `MapConversationVM.DialogController` state owned by the active `GauntletMapConversationView`; it must not call continue, choose an answer, synthesize campaign objects, or infer hidden dialogue state. Barter and unreadable/invalid native state project as inactive.

The local bridge and dedicated network messages must bound every string and option count. The dedicated process assigns a mission-local monotonic revision, sends only server-to-client messages, and includes the current complete revision for late join. The client must not publish a partial or mixed revision, and its `SPConversation` commands must remain no-op. Voting, progression, market/inventory reservation, hero-edit locking, and all campaign mutation require separate contracts and are outside this milestone.

This path is isolated from hideout boss dialogue. A correction to map-dialogue capture, transport, or presentation must not be applied to hideout, settlement, battle, or other conversation types without their own contract and runtime verification.

The 2026-09-26 baseline live run verified text/option lifecycle and read-only client actions, not full visual parity: dialogue tableau/characters/banner and actual persuasion/relation projection remain incomplete. The map-only ordinary-answer correction supplies inert native binding defaults, not fabricated persuasion state. Adjacent hideout null-persuasion and battle-control/hideout-stealth generic Position bindings are latent review findings, not verified regressions or fixed behavior. See [current evidence and UI correction limits](CAMPAIGN_MAP_RESUME_2026-09-26.md).

## Known current limitations and unverified areas

### Source-verified limitations

- `TdmClone` is disabled.
- Custom staged siege reinforcement materialization is disabled; native reinforcements are the stable path.
- Runtime character/hero-class object registry is disabled; surrogate identity plus exact pre-spawn loadout is active.
- Broad client battle-shell suppression is disabled after native access-violation crashes; diagnostics-only hooks remain.
- Invasive late-join hooks for native late-client handling and agent/missile sends are disabled.
- Siege single-player formation-marker UI and siege lobby equipment component are disabled.
- Blockade and blockade sally out are unsupported.
- Core battle roster and phase/start-request paths are still shared under the normal Documents profile and have no automation `RunId`. Milestone 2B.1 makes only result publication fail-closed: a complete explicit automation profile with exact `Suppress` records a run-scoped decision and cannot write campaign-consumable `battle_result.json`; an invalid enabled profile rejects publication instead of falling back to production. This permits only the minimum vanilla connectivity bootstrap, not a campaign fixture or L2/L3 battle run.
- The default-off normal-lobby automation path has real client launch, exact loaded hashes, exact `NetworkMain` resolution, successful one-shot native login, `AtLobby`, exact server selection, native join acceptance, post-rewrite GameNetwork handoff, terminal `Connected`, server `CreatePlayer`, separate PID-native logs, and exact graceful cleanup evidence. Clean run `m2e1-handoff-live-r1-01` loaded corrected client `7CC2D759...2977E97` and closed the formal connection gate.
- The run-scoped dedicated readiness/request/acknowledgement path is Bannerlord-runtime-verified for exact SHA-256 `BD328AAC4F2A64C28D3EDCE28BCE3D72FF164BDAF817D9460B302ED538702A78`, all seven acknowledgements, native `start_game`, and UDP ownership. This connectivity bootstrap still provides no campaign, cooperative mission, L2, or L3 proof.
- Milestone 2B.3A implements the shared runner controls: schema-2 role heartbeat/progress/state-revision/error projection, distinct `NoHeartbeat`/`NoProgress`, canonical shared locks, real console and explicit cancellation contracts, RecoveryV2, and exact owned crash/modal/hang evidence paths. Clean run `m2b3a-live-r1-01` confirmed role health, identity, connection, cleanup, result isolation, and passing-path crash/hang absence while exposing a concatenated lock id. The runner-only correction builds ids independently and validates expected/acquired cardinality. Clean aggregate `m2b3a-lockfix-pub-c-01` passed 22/22, and `m2b3a-live-r2-01` recorded and released the exact six resources independently. RUN-008 is closed. The 2026-09-09 correction further makes watchdog ownership non-fatal, centralizes exact fatal reporters, and distinguishes support versus primary cleanup grace; `m4b-readiness-runner-contracts-20260909-01` passed 24/24. Continue treating any later combined/missing lock artifact, uncorrelated helper process, or missing failure-phase marker as a blocker rather than falling back to old behavior.
- The Milestone 2A runner, protocol, full 20-project aggregate, and compile-only mode are source/build/test verified. They intentionally provide no staging, loaded-hash, process-cleanup, connection, mission, or battle evidence; those remain Milestone 2B or later.

### Recorded runtime gaps

From the July 2026 materialization status:

- reconnect into an already active external siege was not practically verified;
- exact final ownership of every captured lord was not separately verified;
- a nonfatal `EquipWeaponFromSpawnedItemEntity` missing mission-object warning remained observable;
- exact cross-process `MBGUID` identity for crafted weapons was not proven; stable pre-registered mirror keys are the safe path;
- field-specific materialization/boundary behavior should not be transferred to other scenarios without its own test phase.
- the campaignless conversation and remote exact-siege occlusion decision contracts passed focused tests on 2026-08-29, but their Harmony/native renderer behavior was not runtime-verified in Bannerlord after the checkpoint commits;
- campaign-map tagged-mesh visual ticking is source-verified, but its visual result and per-frame cost were not runtime-verified after checkpoint `28ec8ca`.
- the 2026-08-31 Milestone 1 probe loaded installed client and dedicated modules version `0.3.1`, while repository outputs were version `0.3.2` with different hashes; the successful launches are installed-profile evidence only;
- the same probe confirmed that Steam must already be running for the direct multiplayer client launch on the named machine profile;
- the dedicated module authenticated without `start_game`, but port `7210` remained unbound and client connection/control were not tested because result isolation was not yet safe.
- clean published-revision run `m2b2c-client-handoff-live-20260831-01` verified dedicated provisional/verified ownership, exact graceful cleanup, released ports/lock, unchanged installed hashes, and unchanged protected result; it timed out on the unobservable redirected console-readiness channel before any command or client launch.
- the 2026-08-31 post-M1 client-control implementation passed isolated source compilation, request/server-selection/atomic-status contracts, PowerShell parsing, and launcher `-ValidateOnly` checks; no game process was started, and no live normal-lobby handoff or connection was observed;
- the developer reports stable manual battle runs before releasing `0.3.2`; this is separate manual regression evidence and does not alter the M1 fact that its own locally loaded artifacts were `0.3.1`.
- `m2a-contracts-20260831-07` passed all 20 contract projects and `m2a-compile-only-20260831-03` compiled both `0.3.2` assemblies without changing installed module inventories; neither run launched Bannerlord or verified runtime loading.

### Planned but not source-verified

`docs/EXACT_SIEGE_UNUSED_MACHINE_FINALIZATION_FIX_TZ_2026-08-21_V3.md` specifies a two-phase server operation that:

- builds and validates a no-side-effect finalization plan;
- preserves exactly selected machines;
- disables/removes unused machines from native AI/controller state;
- publishes state only after successful application;
- waits for both sides and supports repeated calls/late join;
- enforces postconditions and contract tests.

The 2026-08-28 source review found extensive selection, auto-deploy, visual normalization, controller synchronization, and detachment logic, but did not find the named unused-machine finalization operation or its specified result/barrier contract. Treat the V3 document as a pending design until source and tests prove otherwise.

### Version uncertainty

Project comments mention both Bannerlord 1.3.14 and required 1.4.8 runtime files. Any native/Harmony/decompilation conclusion is version-bound until hashes and installation versions are recorded.

The initial automation feasibility profile is recorded in [BATTLE_TEST_AUTOMATION_M1_FEASIBILITY.md](BATTLE_TEST_AUTOMATION_M1_FEASIBILITY.md) with Steam manifest build IDs, runtime build marker, executable hashes, module hashes, and exact evidence boundaries. It does not resolve the broader supported-version matrix.

## Risk map by subsystem

| Subsystem | Risk | Typical failure | Required review |
|---|---|---|---|
| `BattleDetector` | Critical | wrong scenario, incomplete snapshot, duplicated/incorrect aftermath | all scenario adapters, campaign IDs, result journal |
| `CoopMissionBehaviors` | Critical | stale state, duplicate spawn owner, stuck phase, wrong result | server/client split, reset paths, sequential battle |
| `CoopMissionNetworkBridge` | Critical | protocol deadlock, stale ack, mismatch, excessive traffic | message schema, send/handler pair, invalidation, reconnect |
| `BattleMapSpawnHandoffPatch` | Critical | client crash, duplicate/missing agent, stale index | all materialization scenarios, native handler ownership |
| Game-mode behavior stacks | Critical | native startup crash or missing component | server/client list, order, lifecycle callback dependencies |
| Exact army/object/item bootstrap | High | unresolved identity, wrong DLL/catalog state | client/dedicated catalogs, stable ordering, fallback policy |
| Exact pre-spawn loadout | High | wrong body/equipment or native payload incompatibility | hero/troop/mount/crafted item, server/client parity |
| Siege machine controller | Critical | AI waits forever, invisible active object, bad detachment | both sides, native controller lists, point/weapon identity |
| Remote exact-siege occlusion guard | High | native renderer crash or over-broad loss of occlusion | remote-only role, accepted topology, exact shell/scene, adjacent scenarios |
| Campaignless conversation safety patch | High | native getter crash or suppressed valid campaign conversation | Harmony target/version, campaign/null paths, client and dedicated registration |
| Campaign map prototype visual tick | High | native access violation from missing atmosphere state, stale tagged meshes, missing animation, or excessive per-frame work | load atmosphere data after `Scene.Read` and before optimization/ticking, tag collection, scene release, render-ready gate, runtime profiling |
| Campaign map prototype visibility/marker projection | High | leaking host-hidden objects, stale quest markers, or settlement/party semantic drift | derive flags from stock campaign UI helpers and tracked quest state, clear all marker/event fields for hidden objects, fail closed on unknown bits/schema, compare host/client screenshots after dynamic movement |
| Campaign map synchronous dialogue projection | High | partial revision, stale dialogue, client-side authority leak, or native Gauntlet binding crash | host read-only capture, bounded complete-revision assembly, server-to-client-only schema, late join, open/change/close runtime screenshots |
| Deployment boundaries | High | invalid orders, flags in wrong place, client/server mismatch | scenario-specific geometry, version/hash ack, rollback |
| Control/reconnect state | High | wrong peer controls agent, stale peer index | disconnect/rejoin, index migration, death/respawn |
| Result bridge/writeback | Critical | lost or duplicated campaign effects | atomic/stable read, IDs, journal timing, stage aggregation |
| UI/prefab binding | Medium/High | native Gauntlet crash or unusable selection | view-model/XML binding, required native components |
| Project/deploy targets | Critical operational | overwrite wrong installation or load stale DLL | resolved paths, side effects, DLL stamps, restart |

## High-risk files and why

### `Mission/CoopMissionBehaviors.cs`

Large coupled owner for spawn, phase, result, teams, selection, reinforcement, materialization readiness, and dedicated observation. A change near one scenario often uses shared static data. Search all call sites and reset methods before editing.

### `Mission/CoopMissionNetworkBridge.cs`

Combines protocol transport with deployment/siege synchronization. Message handlers run in sensitive synchronized contexts; some send work is deliberately deferred because direct sends from synchronization callbacks crashed dedicated runtime.

Never add chunk sends or large work directly to a synchronized callback without checking the existing post-synchronize safety comments/path.

### `Patches/BattleMapSpawnHandoffPatch.cs`

Interposes on native creation/removal/equipment traffic. Small ordering mistakes can become native access violations. Check rider/mount grouping, external-siege foot projection, initial-complete boundary, reused index generations, and native handler invocation exactly once.

### `Campaign/BattleDetector.cs`

Both input and output edge of the entire system. It can make a fix appear successful in mission while corrupting campaign aftermath. Any change to the snapshot schema or scenario detection must trace through dedicated consumption, client network transfer, result production, and writeback.

### `Infrastructure/SiegeAssault/CoopSiegeMachineDeploymentController.cs`

Touches deployment points, siege weapons, synchronized objects, scene entities, native controller collections, formations, detachments, and AI. Fail-open visibility changes can leave invisible active machines; partial mutations can desynchronize native and cooperative state.

### Project files

`AfterTargets=Build` causes external writes. A routine compile command can update installed game/server modules and stage large asset trees. Never run through an unverified worktree/root.

## Unsafe anti-patterns

- “The agent index matches, so this is the same troop.”
- “The client can spawn a visual surrogate now and reconcile later.”
- “Battle phase is active, so all initial creation packets are reinforcements.”
- “The full snapshot arrived, so the client may open whatever scene it requested.”
- “The bridge file says selected, so the server should accept it.”
- “This worked for field battle, so use it for all land/siege missions.”
- “The patch class exists, therefore the patch is active.”
- “The technical specification is newer, therefore it is implemented.”
- “The build succeeded, therefore the correct installed DLL ran.”
- “A log-only change is harmless in a per-agent callback.”
- “Clear the one dictionary that failed; other static state will self-correct.”
- “Catch the native compatibility error and continue with partially mutated siege state.”
- “Copy the missing client DLL into dedicated until it compiles.”
- “Reserialize the fixture DTO; it should produce the same bytes as the production boundary.”
- “A captured user campaign file is safe to commit because only test automation reads it.”
- “A qualifying fixture proves that the mission or full battle completed.”

## Change checklists

### Snapshot schema or serializer

- [ ] Update model, binary serializer, and any legacy codec together.
- [ ] Preserve/advance schema/version deliberately.
- [ ] Update manifest/hash validation and size limits.
- [ ] Update server capture and client runtime projection.
- [ ] Check dedicated explicit compile includes.
- [ ] Check result/writeback if the field affects identity or aftermath.
- [ ] Add round-trip/invalid-input contract coverage.
- [ ] Test a large roster and reconnect retransmission.
- [ ] Update `ARCHITECTURE.md` and `RUNTIME_FLOWS.md`.

### Exact automation fixture

Milestone 3B keeps campaign capture outside production authority. Only the aggregate `Record` command may supply the fixture environment. It requires clean local/upstream identity, an explicit installed client hash, a fresh exact run root, `Suppress`, all shared runtime locks, and no pre-existing product process. The child command line contains only the fixed singleplayer module list; the nonce remains environment-only, the server-password variable is removed, and neither appears in launch/reproduction artifacts. A non-field `Skipped` status may be followed by another selection in the same owned campaign process, but no status may be adopted from another run or fixture. Exact descendant discovery and cleanup must never degrade into name-based process killing.

The remaining high-risk boundary is user state, not the recorder hot path: Bannerlord can write normal configuration/log/save data after the user loads or starts a campaign. The launcher itself edits no save and the live procedure must use a purpose-made copy. Run `m3b-live-capture-02` now proves that the exact private pre-mission file boundary can be captured and cleaned up under the stated controls. Its raw fixture and metadata can contain campaign identifiers and remain private outside Git until independent content/privacy review. A valid payload hash and qualification count still prove only that boundary; they do not prove mission loading, multiplayer connection, natural battle completion, writeback, or L2/L3.

- [ ] Capture only an existing production boundary; do not create a second authoritative scenario model.
- [ ] Hash the exact observed bytes before parsing, sanitizing, copying, or normalizing line endings.
- [ ] Bind metadata to the full source revision, loaded module hash/version, game version, run id, battle identity, boundary, serializer, and compatibility status.
- [ ] Keep recording separately opt-in and perform no recorder I/O when disabled.
- [ ] Reject path escape, overwrite with different bytes, corruption, unsupported schema, and incomplete provenance.
- [ ] Evaluate field, village, siege assault, sally out, siege ambush, relief, lords hall, and both hideout stages before changing shared roster capture.
- [ ] Keep raw user/campaign data outside Git until privacy and redaction review is complete.
- [ ] Build an independent literal oracle for critical values; do not use the production snapshot builder as its authority.
- [ ] State whether evidence is source/contract-only, captured, replayed, L2, L3 controlled, or L3 natural.
- [ ] Check dedicated explicit compile includes for every new shared source file.

### Network message or readiness gate

- [ ] Find definition, registration, sender, handler, acknowledgement, retry, reset, and peer-removal paths.
- [ ] Define version/transmission identity and stale-message behavior.
- [ ] Avoid sends from known unsafe synchronized callbacks.
- [ ] Check join, reconnect, timeout, abort, and second mission.
- [ ] Confirm a missing peer cannot block forever and a stale peer cannot satisfy readiness.
- [ ] Update runtime flow and diagnostics.

### Spawn/materialization/equipment

- [ ] Confirm native server remains the sole physical spawner.
- [ ] Trace stable entry identity and generation.
- [ ] Check hero and regular troop, infantry/ranged/mounted where legal.
- [ ] Check rider/mount ordering and cleanup.
- [ ] Check crafted/static mirror items and modifiers/ammo.
- [ ] Preserve initial vs reinforcement boundary.
- [ ] Evaluate field, village, siege assault, siege ambush, sally out, hideouts, relief, and lords hall.
- [ ] Test death/removal, index reuse, respawn, reconnect, and sequential battle.

### Mission behavior stack or startup patch

- [ ] Compare server and client factories.
- [ ] Check `EarlyStart`, `AfterStart`, load-finished, and observer attachment timing.
- [ ] Confirm required native companion components.
- [ ] Confirm dedicated explicit source includes and target assemblies.
- [ ] Check exact scene, official multiplayer scene, hero creator, hideout, and prototype exclusions.
- [ ] Validate controlled abort on topology mismatch.

### Siege machine/ladder/deployment

- [ ] Separate authoritative selection from local visuals.
- [ ] Resolve stable mission-object and deployment-point identity.
- [ ] Validate both attacker and defender, including empty side.
- [ ] Check native controller collections before and after mutation.
- [ ] Check detachments and formation membership.
- [ ] Check visibility, disabled state, hit points, destruction, ladders, gates, and AI path/tactic behavior.
- [ ] Avoid partial application; use preflight plus explicit result if implementing V3 finalization.
- [ ] Check repeated calls, late join, and next mission reset.

### Result/aftermath

- [ ] Validate campaign ID and stable result ID.
- [ ] Preserve stable file read and atomic write.
- [ ] Apply before journaling; retry only unjournaled failures.
- [ ] Check killed/wounded totals, multi-stage aggregation, hero HP/death, capture owner, XP, loot, prisoners, morale, settlement ownership, and encounter continuation.
- [ ] Evaluate every scenario adapter, not just the reported battle type.
- [ ] Test duplicate result consumption and sequential battles.

### Diagnostics

- [ ] State the hypothesis and exact decision the probe will distinguish.
- [ ] Gate through verbose mode plus a focused flag.
- [ ] Keep string construction and scans inside the gate.
- [ ] Deduplicate/rate-limit frequent events.
- [ ] Do not mutate runtime state unless explicitly designed and approved.
- [ ] Remove or disable after evidence is collected.
- [ ] Document flag, expected markers, log path, and cleanup.

## Regression matrix for shared runtime changes

| Axis | Cases |
|---|---|
| Scenario | field, village, siege assault, sally out, siege ambush, relief, lords hall, day hideout, night hideout, unsupported blockade guard |
| Side | attacker, defender, spectator |
| Role | campaign host, dedicated server, local client, remote client |
| Agent | ordinary troop, hero, commander, ranged/ammo, mounted where legal |
| Lifecycle | load, select, deploy, start, reinforcement, death, respawn, end, writeback |
| Network | first join, delayed packet, disconnect, reconnect, stale acknowledgement, peer index change |
| Sequence | first mission, controlled abort, retry, second mission |
| Result | victory/defeat, killed/wounded, hero capture, siege stages, hideout boss/ambush |

Not every fix needs every cell, but shared changes must explain which cells are irrelevant and why.

## Documentation risks

Siege decal candidate (2026-10-23): captured native frames already include decal
scaling; do not apply slot scale a second time. Raw GetFactor1 must pair with
SetFactor1, not SetFactor1Linear. The four materials are a closed native mapping.
Only owned replica entities may be removed. Owner-thread native capture and
decal lifetime still require in-game verification; a successful b204 build does
not establish visibility, pulsing-color fidelity, modal recovery or teardown safety.
The applied-reference optimization assumes admitted client presentation objects
remain immutable; network receipt currently replaces them and sends observers a
clone. If mutation is introduced, that optimization must be revisited.

Siege machine capture candidate (2026-10-23): reading GameEntity prefab/frame and
skeleton animation is native-sensitive despite being read-only. b205 compiles but
does not prove object lifetime safety. The capture requires owner-thread map state,
current siege/manager and visible settlement, bounds the typed lists, and rechecks
owners. It is not yet invoked. Never call it from network callbacks or let retained
native wrappers outlive the capture. Do not replace unknown prefabs with approximate
machines; extend verified resource admission explicitly. Projectile visibility and
effects need their own representation; machine capture alone is not full siege parity.

Projectile identity follow-up uses a bounded managed-reference registry across
both complete siege-side populations; visible list indices are not identities.
Native SettlementVisual.Tick is called by SettlementVisualManager.OnTick through
TWParallel.For. Any future trajectory observation hook must not assume owner-thread
execution, traverse campaign globals from workers, or retain native wrappers.
The private trajectory calculation also serves machine animation; call-site/actual
missile identity is required, not side/slot matching. See siege playback research.
Machine phases additionally require a positive managed instance ID, same native
bombardment cycle, clip and nondecreasing phase. Never blend replacement machines
solely by side/slot/prefab. Source format is now CSM2/CSO8, protocol58/bridge53.
Sampled translation/phase playback is bounded and non-extrapolating, not exact
ballistic or short-flight reconstruction. Runtime fidelity remains unverified.

Historical projectile identity follow-up uses a bounded managed-reference registry across
both complete siege-side populations; visible list indices are not identities.
ShotId is monotonic within the capture instance and must remain enclosed by session
admission. CSP2/CSO6 with protocol56/bridge51 requires coordinated installation.
Missing state removes visuals but does not prove an impact. No native identity
acceptance or smooth playback is claimed by the pure identity/codec tests.

Projectile renderer candidate b210 uses the same owned replica-scene boundary:
only disclosed visible roots, bounded closed resource admission, exact host frames
and separate child-zero flight visibility. Never derive damage, trajectory or
impact events from a reused list index. Callback/physics suppression requires
native verification for fire/particle prefabs. Sampled positions may step or miss
short flights; smooth identity-bound playback remains a fidelity gate, not waived
by successful compilation. Town/castle, pause/fast-forward, reserve/destruction,
siege exit, assault/sally return and reconnect require runtime checks.

Machine renderer b207 creates only owned replica prefabs with callbacks/physics
disabled. This must be runtime-checked: missing native initialization cannot be
assumed harmless merely because compilation passes. The captured global transform
already contains prefab scale/offset. Skeleton clips are admitted by prefab pairing,
phases sampled with local playback stopped; sampled motion may visibly step until
host-clock interpolation is implemented/verified. Do not claim smoothness or full
bombardment fidelity from static machine presence. Clear roots before map-scene
teardown and verify departure, modal hide/restore and battle-return lifetimes.

- Dated documents are not ordered by authority; a later date may be a proposal rather than a completed change.
- Existing files mix Ukrainian and English and sometimes preserve old mode names or architecture.
- Runtime evidence may refer to a source revision not identifiable from the document alone.
- Project and script default paths may target `C:\dev\projects\...` while active work occurs in a Codex worktree.
- Comments can lag feature flags.

Use current source first, and update this knowledge base whenever a protected invariant or verified limitation changes.
# Independent aftermath visual projection — 2026-10-25

Source protocol64 requires7-bit protocol range127 on every map message. Never mix
with installed b262 protocol63/bridge58. Hero preview must not select the host hero;
only owned prepared model/slots cross transport. Bind replies to current screen,
hero and equipment mode, renew generation on host snapshot changes, hide pending/
revoked visuals and reject prior-hero replies. No live row ID is allocated for
detached equipment slots; independent slot hints remain unimplemented. Native
constructor/helper/rendering safety and original card crash remain unproven.
