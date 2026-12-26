# Build, Test, and Debug Guide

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

2026-11-12 naval-playback-start-build client46F86A7A: build77 warnings/0 errors;2370 timestamp/matrix assertions,32 predecessor reproduction,345 client and67 menu/helm regression checks pass.22654 compiled bodies unchanged after three compiler-lambda name normalizations; only Accept/Advance changed. Both copies installed with preimages;1542 pins/all71 saves verified, zero roles at install.
[Current evidence and limits](../../artifacts/verification/coastal-playback-start-20261112/RESULT.md).
Previous current/installed/launch notes below are historical.

2026-11-12 installed client37119269: isolated naval-order-helm-live-build passes
77 warnings/0 errors. Framework67/previous8; client345, entry71, presentation104
checks pass. Scope audit normalizes only generated ordinals;22647 bodies unchanged.
Two client copies backed up/installed;1542 pins/all71 saves verified. Host36444
native repeat pending. [Commands, fixtures and limits](../../artifacts/verification/coastal-order-helm-live-20261112/RESULT.md).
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

2026-11-12 deployment entry: Framework4.8 original MissionScreen listener and
Mission.SetMissionMode checks33 pass; predecessor reproduces native null-team crash
for both sides. Existing1.5.7 client suite345 passes. Do not mock the mode setter
when claiming camera-lifecycle safety. Compiled audit changes only two naval client
methods,22,649 unchanged. ClientED171896 installed; native recovery/repeat pending.
[Commands and limits](../../artifacts/verification/coastal-deployment-entry-20261112/RESULT.md).

2026-11-12 installed client594709A1 corrects eager optional VM binding exposed by
native32496. RunFrameworkProbe.ps1 with Mode framework-deferred passes50 assertions
using.NET Framework4.8 and the installed Harmony binary; startup11 passes;
22,646 bodies unchanged. Build77 warnings/0 errors. Native recovery11508 confirms
full startup patch registration and successful no-result checkpoint recovery.
Fresh repeat remains the join/return/gameplay gate. [Evidence](../../artifacts/verification/coastal-join-compat-20261112/RESULT.md).

2026-11-12 join/lifetime client4DD0F683: build77 warnings/0 errors; new RunProbe.ps1
passes47 checks using actual native join and both resumed preference await failure
branches. Previous installed0780 reproduces both failures in15 checks; startup11
also passes. Compiled audit retains22,642 bodies. Probe substitutes network and
uses the existing.NET8 test Harmony binary; game's.NET Framework startup/join/
return remain native gates. Exact crash inner exception is available using WinDbg
`.loadby sos clr; !pe <inner-address>`; inspect inner managed exceptions rather than
stopping at TargetInvocationException. [Evidence and install state](../../artifacts/verification/coastal-join-compat-20261112/RESULT.md).

2026-11-12 fleet observer: dedicated0A3645E2 builds49 warnings/0 errors; new
RunProbe.ps1 passes95 original formation/forwarding-route assertions and reproduces
the failure on installed predecessorB85AE17B. Existing server suite398 passes;
16,900 compiled bodies unchanged. Engine factory/scene/anchor boundaries are
substituted: these checks are not native gameplay acceptance. Native16508/17008
proved startup success, fleet failure and completed campaign recovery.
[Evidence, commands and installation](../../artifacts/verification/coastal-fleet-spawn-20261112/RESULT.md).

2026-11-12 Native1.5.7 startup compatibility: isolated role builds pass77/49 warnings,
0 errors; RunStartup.ps1 passes actual native Harmony binding checks client11/server22
on.NET8. Initial dedicated6180 crash is identified in `%TEMP%/CoopSpectatorDedicated_error.txt`;
dedicated RGL logs are under `%TEMP%/CoopSpectatorDedicated_logs/logs` and dumps under
its `crashes` child, not only the default ProgramData log directory. Fixed exact
RegisterGame signature selection and client join/camera patch binding; native repeat
is separate evidence. [Current version/install/startup report](../../artifacts/verification/coastal-version-compat-20261112/RESULT.md).
Older version pins and repeat launch manifests below are historical.

2026-11-11 naval-helm-authority-build client920FBE2E/server6954396D:77/49 warnings,
0 errors. ValidateAuthorityClient.ps1 passes345 assertions; ValidateAuthorityServer.ps1
passes398. Audit.ps1 verifies22,465 client/16,751 server unchanged bodies and17 shared
contract families. StageCandidate Prepare/Apply installed all five pinned DLL paths;
all71 saves unchanged, zero roles. PrepareRepeat generates fresh exact launch pins.
Native acceptance remains pending. [Commands and artifacts](../../artifacts/verification/coastal-helm-authority-20261111/RESULT.md).
Earlier current/pending entries below are historical.


2026-11-11 naval-client-registry-build client4FFFA932:77 warnings/0 errors,210 managed
assertions. Original deployment/end execute with engine boundaries substituted.
Audit:22,442 client and16,816 server existing bodies unchanged; eleven shared contract
families match. Server964243FB retained, no install/native acceptance. [Commands and limits](../../artifacts/verification/coastal-client-registry-20261111/RESULT.md).
Earlier current/pending entries below are historical.


2026-11-11 naval-fleet-assignments-build client26D31E62/server964243FB builds77/49
warnings,0 errors. Stage client170/server344/packet234-per-role checks total982;
compiled audit admits only arena/client and new assignment message types. Engine
SetFormation/Scene.RemoveEntity boundaries are substituted; no native pass/install.
[Commands, artifacts and limitations](../../artifacts/verification/coastal-fleet-assignments-20261111/RESULT.md).


2026-11-11 source-only naval-fleet-lifetime-build dedicated1DDE6521 builds with49
warnings/0 errors and passes330 server receiver/authority/native-type assertions.
Client8B0A0B98 is unchanged. Stage Audit admits only arena-family body changes;
shared contracts remain identical. No installation or new native acceptance.
See [commands, evidence and pending client work](../../artifacts/verification/coastal-fleet-lifetime-20261111/RESULT.md).


2026-11-11 source-only naval-deployment-client-build client8B0A0B98/server6B37FDA9
passes77/49 warnings,0 errors. Stage ValidateAuthorityClient/Server/Packet runs
122+216+234-per-role assertions; Audit confines changes to owned client/arena and
authority message. NOT INSTALLED; old repeat held. [Exact candidates and limits](../../artifacts/verification/coastal-deployment-client-20261111/RESULT.md).


2026-11-11 latest source-only outcomes candidate: naval-native-outcomes-build,
clientB7219ECA/serverB53571E4,77/49 warnings,0 errors. Stage Validate.ps1 passes182
original-type/deployment/outcome checks; Contracts.ps1 passes full startup and result
suites with workspace-confined temporary files. Audit.ps1 checks scoped compiled
changes and equal role contracts. NOT INSTALLED; fresh repeat still held. See
[exact identities and remaining work](../../artifacts/verification/coastal-native-outcomes-20261111/RESULT.md).


2026-11-11 latest source-only original deployment candidate: naval-native-cutover-build
clientE82D5D30/serverFC28A7E2,77/49 warnings,0 errors. New stage Validate.ps1 runs126
original-type/composition/result-binding checks; ValidatePacket.ps1 runs33 packet
checks per role. Audit.ps1 confines compiled differences to owned naval types plus
exact topology registration and verifies shared role contracts. Artifacts and
known limits: [RESULT](../../artifacts/verification/coastal-native-cutover-20261111/RESULT.md).
Not installed; old native-repeat held. Do not launch before NEXT.md dependencies.


2026-11-11: isolated naval-logical-results-build clientE174A853/serverBEF9BA23 pass
77/49 warnings,0 errors. Full result contract suite passes, including72 ledger
assertions. The stage's Validate.ps1 confines test temporary writes/deletion to a
verified workspace directory; initial sandbox temp access failed. Installed modules
unchanged, zero roles00:47Z, no installation. See [commands and evidence](../../artifacts/verification/coastal-logical-results-20261111/RESULT.md).

2026-11-11: isolated naval-troop-identity-build serverB6BD81FC passes330 managed
checks and builds with49 warnings,0 errors. Lifecycle clientE4D8079F is unchanged;
no client rebuild. Installed6CB21CC8/93D89812/private43B3FD49 remain unchanged and
zero roles were verified00:14Z. The old native repeat stays held; no app launch,
input or save write. See [commands, hashes and scope](../../artifacts/verification/coastal-troop-identity-20261111/RESULT.md).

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

2026-11-10: installed naval compatibility candidate clientEA5926AC/serverD48D65F4,
private43B3FD49 unchanged. Exact remote-player exclusion only at stock naval
allocation count call; rigid replica matrices restored before native creation/
updates. Original allocator failure reproduced and corrected in19 detached
checks; actual packet/math gate failure215/360 corrected in368 checks; prior39
observations/integration pass. Builds77/49warnings,0errors. Shared battle logic
unchanged; strict0.01 oar map retained. Source/compiled scope audited. All71 saves
unchanged at install; completedFCCF37CC/serviceFEC9FA3C; zero roles. Native result
pending; physical Escape stopped Computer Use on attempted window inventory.
No new game launch. Full cycles0/all22 original gates and commander/start remain.
Prior A912/AC92 native repeat confirmed power UI, failed all5 oar maps and return
orders; normal recovery/closure verified. See [compatibility evidence](../../artifacts/verification/coastal-naval-compat-20261110/RESULT.md)
and [previous native result](../../artifacts/naval-integration-build/native-repeat/RESULT.md).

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

2026-11-09 23:10Z: native exit repair PASSED DFAB/838F/private43B3. Sessiond7b59057,
opening78603b91; four mission-over messages with five bridge entries safely
rejected. Fresh Map recovery, completed0884792F/service56C3B072,70 other saves
exact; zero roles after user closure. Oar visuals and reported commander/start/
return-to-oars failures remain open. Full cycles0/all22 gates remain.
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

2026-11-09 current candidate: installed client1A41E8F0/server170276DC/private43B3FD49
at22:16Z. One startup frame-queue finalization in AfterStart; all16395 other
methods unchanged from D37D. Dedicated build49 existing warnings/0errors and
startup contracts438 host/66 siege plus full suite pass. Transaction and exact
D37D rollback: artifacts/startup-frame-build/deployment-result.json. Completed
checkpoint766E9C69/serviceC7D7D5C9 and70 other saves preserved; zero roles at stage.
Fresh launcher all150 pins matched; GUI host161584 launched22:18:22Z. Manifest
consumed, native result pending, no crew fix acceptance.
See [startup frame plan](../../artifacts/verification/coastal-crew-transform-20261109/STARTUP_FRAME_QUEUE_PLAN.md).

Previous D37D diagnostic: installed client1A41E8F0/serverD37D4FB3,
private43B3FD49 unchanged. `artifacts/visual-frame-build/deployment-result.json`
records the dedicated-only transaction and exact rollback serverC62F39AA.
The CIL comparison found one changed trace method, 16,395 unchanged, none added
or removed. Dedicated compilation: 49 existing code warnings, zero errors;
restore used the existing offline shared package cache. Completed28EF4C61
checkpoint,90FF96BB service and all70 other saves were preserved.
Native predecessor C62F repeat still fails crew transport;
all16 samples exclude BodyFlags.Disabled. Normal recovery completed at21:40Z:
checkpoint28EF4C61/service90FF96BB,70 other saves exact. Zero roles at21:43:15Z.
D37D actual repeat (host155004/server159088, sessiona0255302) also FAILS crew
transport. Eight samples prove moving raw/visual bodies with static global frame.
Fresh Map recovery passed22:02:16Z, completed checkpoint766E9C69/serviceC7D7D5C9;
all70 other saves exact after closure. Zero roles verified22:06:02Z. Evidence:
artifacts/visual-frame-build/native-repeat. Both launcher manifests are consumed;
regenerate pins against current completed state before any subsequent launch.
See [frame-gate plan and findings](../../artifacts/verification/coastal-crew-transform-20261109/FRAME_GATE_PLAN.md).

Previous first-slice implementation: client1A41E8F0/server9601B327,
private43B3FD49 unchanged; canonical Module DLLs synchronized to the installed
pair. One reusable output root is `artifacts/current-build`; it uses the existing
user NuGet cache and creates no per-run package tree. The dedicated Harmony path
now normalizes its trailing separator and retains the net6.0 runtime asset.
Client/dedicated builds pass77/49warnings,0errors; result, hero-progression and
startup contracts pass. `RunResultTests.ps1` isolates the entire result suite in
repository-local temporary storage with publication suppression. Installation
record `artifacts/current-build/deployment-result.json` preserves the completed
checkpoint/service and all70 unrelated saves, with zero live roles before/after.
Native9601 repeated the body/global-frame divergence and recovered normally.
Full-cycle acceptance remains zero; older installed identities below are historical.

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


2026-11-07 latest naval: capacity correctionB468810D/18FEE2E1 PASSED actual
five-ship fleet/allocation and BattleReady in the original1v4/61v62 coastal07
openingf58e1e1d/sessionf55be5d6. Client native login FAILED with Steam-not-running,
despite live Steam in the same Windows session. User manual Login retry also failed.
No native crew/boarding/combat/result acceptance; full naval passes0. This platform
failure also appeared in earlier field controls; ordinary manual startup passed
the historical paired control, but the exact execution-context cause is unknown.
Both roles recovered fresh matching Map and then CLOSED. Completed service981359D5
matches checkpoint; all70 other saves exact,total71. Correction retains all123
available fighters,20 compiled allocator checks/461 startup checks/result guard
and both Release builds pass. Client/private301CAEAD/resources/profiles unchanged.
See [actual native outcome](../../artifacts/runtime/host-coastal-crew-capacity-20261107/NATIVE_RESULT.md).
Next: paired normal Explorer/manual launch with unchanged admitted candidate.
Earlier live/pending notes below are historical.


2026-11-07 latest: native v3 startup/recovery passed; ship creation returned null
before script initialization. DsAssetPackages existence selects packed nested
prefab XML, with no loose fallback. The file was absent. The correction adds exact
bounded XML copy/verification and preserved TPAC-only predecessor regeneration;
private v3 gameplay bytes and TPAC projection remain unchanged. Both normal builds
pass77/49warnings,0errors; shared real-junction/migration/resource contracts,
compiledPS5.1 and461 startup assertions pass. Initial network restores failed;
local dependency sources succeeded. InstalledB468810D/221CDB26:4174-path audit and
71 save hashes pass,1481 non-launching checks pass;private301CAEAD unchanged.
Naval profile0f054c0e/base unchanged. Native repeat pending. See
[current correction](../../artifacts/runtime/host-coastal-packed-prefabs-20261107/PLAN.md).

2026-11-07 current: proper TPAC startup passed actual fresh Map binding; see
[native startup evidence](../../artifacts/runtime/host-coastal-ds-projection-20261106/RESULT.md).
Authored-geometry v3 is installed:4169-path audit/all71 saves exact;1480 non-launching
checks pass. GUI host123804 launched Nov6 22:45UTC. Both builds77/49 warnings,
0errors;192 original/v3 dimension calls/1152 bit-identical finite scalars;0 v3
render accesses;20 actual bridge scope checks;86 geometry/projection checks;
24 exact v2/v3 migration checks;267022 CIL assertions (7331 unchanged/25 changed
bodies);7 actual patched cleanup checks;461 startup assertions;shared Windows
resource contracts/compiledPS5.1 pass. Current writer regenerates prior stock/naval
outputs exactly, including69 official stock whole-file matches. No native v3 battle
pass yet. See [current plan](../../artifacts/runtime/host-coastal-authored-geometry-20261107/PLAN.md).

2026-11-06 correction: C188E78B/80B994A1 direct TPAC alias FAILED native startup,
Rgl17788d/material shader resolution before managed initialization. Do not repeat
that candidate. Research-only type selection reproduces69 comparable official
dedicated packages exactly;18,930 matched assets retain all metadata and compressed
payload bytes. Production file-only projector and corruption/ownership checks are
under validation. Sail/boarding authored CPU dimensions remain a separate pending
contract because stock dedicated packing strips render meshes. No native pass.
See [current evidence](../../artifacts/runtime/host-coastal-ds-assets-20261106/RESULT.md).

2026-11-06 dedicated package path: normal C188E78B/80B994A1 builds pass0errors,
461 startup assertions, shared real-junction/resource/transport/ownership/migration
contracts, Windows PowerShell5.1 compiled adapter tests,7 cleanup+56 existing guards
and52 method preparations. Normal builds have0 probe methods/calls. One exact
DsAssetPackages alias exposes canonical official TPACs;2758 paths/all71 saves pass,
70 TPAC SHA256 inputs(9900498177 bytes) retained. Header version2 is not a native
payload-compatibility pass. GUI host112556 launched, full naval native pending.
See [verification](../../artifacts/verification/coastal-ds-assets-20261106/RESULT.md)
and [runtime](../../artifacts/runtime/host-coastal-ds-assets-20261106/RESULT.md).

2026-11-06 current rope v2: native trace proves RopePileBaked.OnInit; preserve
returned hook Vec3/MatrixFrame calculations. Candidate D7F89B1C/FF739923 passes
both builds(77/49 existing warnings,0errors),461 startup assertions,267022 CIL
assertions(7332 unchanged/exactly24 changed bodies),11 projection+21 migration
checks and22+10+24 guards;52 naval methods prepare. Separate-process geometry
comparison:48 varied inputs/144 returns/1152 finite scalars are bit-identical,
with zero v2 mesh accesses. Only2 missing API sites remain in excluded story code.
Staged2684 paths/all71 saves preserved; GUI host121960 launched, native pending.
Use [verification](../../artifacts/verification/coastal-rope-compat-20261106/RESULT.md)
and [runtime](../../artifacts/runtime/host-coastal-rope-20261106/RESULT.md).

2026-11-06 native follow-up:1101CB12/E1EE9053 + private942F8A9D installed/audited.
Coastal first-ship initialization now throws NullReferenceException, rather than
the previous missing API. Host and fresh dedicated Map recovery both pass, but
no fleet/full-cycle acceptance. Both roles closed; all70 non-owned saves exact.
Task-local dotnet-trace9.0.661903 and a reader/owned-PID recorder are prepared;
initial .nettrace has0 exception events and covers shutdown only. Do not treat
it as a diagnostic battle. See [current evidence](../../artifacts/runtime/host-coastal-script-compat-20261106/RESULT.md).

2026-11-06 CURRENT naval: private managed script compatibility passes both builds,
461 startup assertions,11 projection integrity checks,24 lifecycle/real-bounds
transport checks,49 real-method JIT preparations and32 existing guard checks.
Independent IL comparison retains7335 method bodies and admits exactly21 changes;
dedicated missing API sites remain only in excluded story code. This is offline
evidence, not native fleet/boarding/combat acceptance. Official/native DLLs remain
unchanged. Use [current retry](../../artifacts/runtime/host-coastal-script-compat-20261106/RESULT.md)
and its audited staging receipt, not earlier candidates or live-role notes.

2026-11-06 latest naval: native callback mapping proves PrefabExists checks only
ordinary prefabs, while actual creation resolves nested prefabs first. The
incompatible naval predicate is corrected; whole-fleet catalog admission and
actual entity/script guards remain. Both builds,461 startup assertions and108
compiled guard checks pass. DLL-only candidate F5CB246D/3DB9647B is installed;
resources/profiles unchanged; all71 saves preserved at staging. GUI host87016 is
loading; native fleet/full-cycle acceptance remains pending. Earlier claims that
PrefabExists=false proved absence from the nested registry are superseded.
See [current retry](../../artifacts/runtime/host-coastal-prefab-api-20261106/RESULT.md).


2026-11-06 native retry update: current host138540/dedicated123008 passed native
startup and fresh session binding. Coastal opening2ecf00c3 failed before ship
creation: lightlongship_ship_nested was unavailable to GameEntity.PrefabExists.
The current checkpoint completed bounded recovery; all62 ordinary saves unchanged.
No combat/result/full-cycle acceptance. Static registry/lookup investigation is
active; see [current evidence](../../artifacts/runtime/host-coastal-path-20261106/RESULT.md).


2026-11-06 native-path candidate: client7BE9E669/dedicated942BA5EB are installed;
both isolated builds pass77/49 existing warnings,0errors. Focused startup395+66,
resource raw-path boundaries, compiled net472 resource/texture and full1275-source
projection checks pass. Resource full-run logs retain a missing-runner-variable
failure, a temporary directory move failure of unresolved cause, and final isolated
pass. No full27 rerun is claimed. The dedicated resource alias is CoopNavalResources;
legacy long-ID launchers are incompatible. Use the GUI-only local helper in
[the current retry](../../artifacts/runtime/host-coastal-path-20261106/RESULT.md);
it launches the existing game directly and records exact ownership without invoking
a terminal. Canonical installation locks and all71 save hashes verified at staging.
Native fleet battle/full-cycle acceptance remains pending.


2026-11-03 correction12: isolated client50F46677warnings0errors, dedicated38A711
49warnings0errors,focused388+66,full host-siege-scene-contracts-20261103-12 passes
27/27 first attempt. Both compiled historical-counter guards pass. r18 closed
naturally/all65 saves unchanged. Fresh r19 staging preserves45preimages/all65 saves,
releases locks and verifies launch/readiness under actual PS5.1/7 without starting
a game. Read verification/host-siege-scene-20261103-12/RESULT and r19 LIVE_STATE;
the fixed-context source/build proof is not yet native siege acceptance.

2026-11-03 integration11/r18: final isolated clientCF998B77warnings0errors;
dedicated38A71149warnings0errors. Focused388+66 pass; canonical11b27/27 pass after
initial unrelated runner helper cleanup refusal (retained). Both compiled inactive-
history purity guards pass. See artifacts/verification/host-siege-20261103-11/RESULT.md.
r18 manual wrapper is prepared for Осада міста/immediate2000. Its artifact readers
explicitly use UTF-8 and normalize JSON arrays for Windows PowerShell5.1/7; source
scripts with Unicode literals use BOM. Both real shells pass Launch-Manual -VerifyOnly
and Verify-Ready without starting a game. Run-local external full/normal dump helper
tests pass; no global WER changes/native dump or performance acceptance yet.
Read artifacts/runtime/host-siege-cycle-r18-20261103/LIVE_STATE.md before native action.

r17 CLOSED after two actual native attempts: normal5v7/9v7 victories and once-only
returns pass,strict delayed-hit checks inconclusive.64 ordinary files unchanged,
completed service06B772...AE3A,total65,zero roles/candidate10 retained,no new build.
See r17 RESULT/artifact-admission-checks for corrected target eligibility and first
postbattle/second pre-completion copy provenance. New user request: other battles/
large siege observation. Existing detailed combat-event cap16384 can cause drops;
pooled entries have no individual attacker spawn identity. Do not infer native bug
acceptance from aggregate counts or exhausted logs. Host siege opening/aftermath
integration is separate pending work requiring an approved concrete plan.

r17 native follow-up: first5v7 victory cycle accepted, delayed-hit gate inconclusive.
Artifact admission's nominal4/all7-individual assumption was too restrictive; actual
roster has3 single opposing archers and2 pooled entries. Corrected target admission
excludes pooled entries; strict delayed-hit checker remains byte-identical. Actual
old duplicate still red,3 retained no-event cases still inconclusive. Original4v7,
later7v7 and actual5v7 are admitted for individually provable targets; village rejected.
See r17 artifact-admission-checks and field-01 RESULT for explicit postbattle copy
provenance. Source/build/diagnostics unchanged, current service9CBC1C...5CCD completed,
64 ordinary files unchanged. Same roles remain open for final attempt2.

2026-11-03 r17 preparation reuses exact installed correction10 and its unchanged
Mission/BattleDetector source pins/full27 evidence. No new production build needed.
Fresh artifact Prepare-Only verifies zero real roles, preserves45 controlled files/
all65 current save hashes and completed serviceBBA4E3...F36E7, releases shared locks;
targets already match so no binary replacement. Eleven scripts parse. Unchanged
strict delayed-hit checker still rejects actual r15 and reports3 actual r16 no-event
cases inconclusive. Target boundary accepts original4v7/seven one-member archers,
rejects7v7/village fixtures. Verify-Ready confirms zero roles/all65 saves/preimages/
candidate/locks. Native manual startup and qualifying hit still pending. See r17
PREPARATION; runtime scripts bind fresh roles/session and current-mission boundaries,
allow at most2 attempts and retain raw private logs before strict result rejection.

Native r16 CLOSED: field4v7 defeat/captivity, field7v7 victory and village Raid28v41
victory PASS bounded scene/lifecycle/accounting regression. Every result consumed
once after native Idle/exact checkpoint restore. Counts agree/OtherRemoved0 throughout.
Exact single-NPC delayed-hit acceptance remains INCONCLUSIVE. Village entries pool
multiple agents and combat hits lack an attacker spawn ID, so same-entry temporal
pairs cannot prove a projectile came from the already-removed individual. Do not
weaken the existing checker or claim full native bug acceptance from clean totals.
Both roles closed, all64 ordinary saves unchanged, temporary fixture removed,
total65/one service. Exact candidate10 retained. No new production edit/build after10.
Artifact observer retains exact checks with bounded atomic-file read retries;
Capture-FieldResult also admits an explicitly confirmed village raid continuation.
See r16 RESULT/closure and counter finding. No CPU/RAM/GPU comparison performed.

Historical preparation/earlier current notes below are superseded by this entry.

Counter correction10,2026-11-03: both isolated compile-only builds PASS77/49 existing
warnings,0 errors; full canonical10 PASS27/27. Compiled inactive-control-flow/read-only
history checks PASS client/dedicated; actual old4328 library and r15 delayed-hit result
are rejected. Logs/summary/scripts under artifacts/verification/host-counter-20261103-10.
Initial metadata audit expected a ReferenceEquals call token, while Release compiled
it into reference-comparison branches; corrected the audit to admit both forms,
without changing production code. No new canonical project or weakened test.
ClientCE60D7/server38A711 staged for r16,45 fresh preimages/all65 saves unchanged,
locks released/no automatic game launch. Native real delayed-hit proof and field/
village repetitions pending. Require a qualifying post-terminal NPC damage event;
no such event means inconclusive, not success. Read r16 PLAN and counter finding.

2026-11-03 follow-up: r15 current-candidate field scene/lifecycle regression PASS
after the accepted village raid/actual ordinary reload in same host/server. Patch99
and direction retained; authoritative victory/native Idle/exact restore/one additional
consumption, user-confirmed loot/map and64 field-baseline files unchanged.2 total
consumptions/2 completed transitions. Separate field counter finding remains open:
one NPC counter exceeds snapshot despite one logged pre-spawn call. Do not equate
this scoped acceptance with exact ledger fidelity; see the dedicated counter note.
No additional runtime edit/build/test-suite changes followed correction09.

Village correction09,2026-11-02: both fresh isolated compile-only builds PASS,
client77/server49 existing warnings and zero errors; full canonical09 PASS27/27.
Logs/results under artifacts/verification/host-village-20261102-09. Actual r14
wire fixture remains rejected by the unchanged boundary check; fresh r15 native
capture PASSES index-1/coordinates0/0/no direction. Source change is
one line preferring the owned initializer before scene/patch context selection.
ClientDA19FBA63FD596EF10F0347DFF67F70180580250395AE566D732F3F28743DBCD
staged for r15; dedicated byte-identical4328.45 fresh preimages/all65 saves unchanged
and shared locks released; staging did not launch a game. Subsequent r15 native
village raid28v41 PASS: interactive combat, victory, Idle/exact restore,1 consumption,
completed checkpoint, user-confirmed loot/prisoners/raid continuation. Other64 prior
saves unchanged,total65. Roles remain open for current-candidate field regression,
which is pending. No source assertions/tests weakened. See r15 RESULT/acceptance.

Checkpoint storage08,2026-11-02: both isolated builds pass77/49 warnings, zero errors;
targeted388 assertions and all27 canonical08b projects pass. Initial08 was blocked
by sandbox CIM access before tests;08b used normal required system-read access.
ClientDEF52E/dedicated4328 now have bounded r13 native ordinary reload/reuse acceptance:
fresh journal IDs, two full field cycles through one v2 service and no old replay.
r13 roles are CLOSED; all64 prior saves unchanged at closure, count64 ->65 ->65,
1 v2 service. Accepted installation retained without preimage rollback for r14.
User-requested base village r14 reuses these exact binaries, no rebuild/copy;
45 fresh preimages/all65 saves captured before manual startup. The existing exact
world-owned service is the one intentional overwrite; other64 files are protected.
Native r14 village attempt FAILED readiness: exact scene plus field patch95.
Both roles closed after native Idle/exact restore without outcome, completed
checkpoint/durable abandonment/0 applied results. Other64 prior saves unchanged.
No source edit/build for this failed run. Verify-VillageCapture.ps1 rejects the
actual captured fixture; require that same boundary check to pass a corrected
fresh native run. Read r14 FIX_PLAN; user subsequently approved correction09/r15.
r12 cleanup verified63 prior saves/29 files; r13 staging made43 fresh preimages and
protected64 saves without launching. Native ordinary-save reload/reuse passes
in r13. Use explicit real Temp paths for elevated runner evidence: sandbox TEMP
may point at a different directory. No failed infrastructure run is a product fail.

Host participation validation, 2026-11-02: isolated client07 and dedicated07
builds pass with77/49 warnings and zero errors. All27 canonical c7 projects pass;
no project count change. Tests validate actual installed PE ownership of NetworkMain
and LobbyState, public Logout(TextObject) signature, pending-task retention and
release acknowledgement. BANNERLORD_DEDICATED_SERVER_ROOT explicitly enables the
installed PE check of the exact private listing-refresh method; c7 exercised it.
Exact outputs/runs are in the
[host guide](HOST_CAMPAIGN_BATTLE_PARTICIPATION.md). Native acceptance is separate.
COOPSPECTATOR_HOST_PLATFORM_TRACE=1 explicitly enables bounded passive server-list
metadata and platform boundary traces; it is off by default. Never print complete
native logs or process environments. Stage only pinned compile-only outputs with
fresh installation preimages, save hashes, no existing game roles and normal manual
startup. r11 is closed; native release/fresh second login pass, stale advertised
Map is proven. r12 stages unchanged accepted clientDB3A with dedicated07 (4328),
41 fresh preimages preservingDB3A/b34 and all63 save hashes. Fresh client07DE8319
is compatibility-build evidence only and is not deployed. Stage did not launch.
r12 native acceptance now covers two consecutive base field victories in host111816
with dedicated112020, both exact scene advertisements/joins, native Logout/Idle,
same-PID restore and one aftermath consumption per result. The user confirmed the
second loot/map return. Same service reused; all63 prior saves unchanged, total64.
Roles subsequently closed with verified cleanup. Other scenarios/outcomes, native
cross-reload service acceptance, complete XP/event fidelity and measured resource
comparison remain open.

b34/r102 both isolated builds PASS, all27 c26 PASS, all18 compiled checks PASS.
Installed for r103 native verification; consult current live role records.
Extended map contract tests cover exact-scene retirement/partial setup/failing
view clear and Delete/no retries/new scene. Test-CanonicalNavalWater now checks
the public pair and shared release-before-layer-clear ordering in compiled code.
Do not run the updated check against old b32 and report a product regression.
Private r101 WaterMeshInspector builds successfully; two historical saved dumps
lack the required native heap ranges, so they do NOT validate assigned materials.
It stays outside production. Before r103 staging, installed b32/seven configs/normal BAT matched exactly;
r103 now owns fresh preimages and its trace launcher. See r102 offline record.

b32 isolated client/dedicated PASS, all27 c24 PASS, all18 compiled checks PASS.
Test-CanonicalNavalWater replaces baseline-only Test-NoReplicaWaterAllocation;
do not claim both pass b32. Private reader now prints four bounded wake-program
headers (raw+10/+38) after exact native/role checks, no engine calls or writes.
Client1FA7E38F78776CBE615C5CED7D9C263298BE21539D662246627CC16EA55E485E;
dedicated unchanged from b31. r100 native first-map appearance/safety pending.

Current canonical admission b31: both isolated builds PASS, installed inventories
unchanged during builds; all27 c23 PASS and all18 compiled checks PASS, including
Test-NavalClientModuleAdmission and Test-NoReplicaWaterAllocation. Constructor
ordering verified against actual stock LoadSubModules IL and official definitions.
Client5C1922A5ABB90C66790D23AB95C7604F0F89528ACF398684B001371130F709A4,
DS5BA1F212316D90CADA1CAA1991CDE36B734626E5582FF978D399D621F7C2EE13.
r98 native menu gate pending. Earlier c22 timed stream assertion failed during
concurrent build; c23 full rerun alone passes, harness assertions unchanged.

Current rollback b28: isolated client/dedicated PASS/all27 c21 PASS/all17 compiled
checks PASS, including Test-NoReplicaWaterAllocation. Source excludes rejected
b27 water initializer. b28 client SHA AFA5CC2C83AE574B1401E015CF394A4AA9910F42FA0793BB63FEFEFEA350A6F6;
dedicated byte-identical to b26. b28 NOT deployed; installed all12 b26 preimages
restored and all7 configs match after r95. b27 had green managed checks but FAILED
native at31C296; read r95/REJECTED.md. No new gameplay run pending.

2026-10-30 latest b26: both isolated builds PASS, all27 naval-c19 projects PASS,
all16 compiled checks under artifacts/runtime/naval-b26-managed-checks PASS.
Test-NavalTextureAdmission now verifies bounded official catalog names and compiled
ordering (catalog before activation before existing-texture refresh), preserving
resource/shader identity without executing native calls. Native r90 logs497/497
refreshed templates, but its read happened before initialization; post-init native
binding and pixel acceptance remain r91 gates. Client SHA256
D5F4804BABE702BF727776B61D30044C1C0A7AF525BE62043A80E05AA98B96E2,
MVID6c89aedf-4e89-47ac-909b-1e1a237ac850; dedicated unchanged from b24/b25.
Use elevated full-system exact path/start inventory for owned role lifecycle.
Sandbox Get-Process can falsely hide external roles; never restore from that alone.

2026-10-29 Naval candidate: naval-b7 client/dedicated builds pass; naval-c4 all27
contracts pass, including real schema20 binary battle transport across seven
scenario shapes and an actual legacy19 fixture. Ten compiled net472 checks pass
under artifacts/runtime/naval-b7-managed-checks. Read WAR_SAILS_RESOURCE_SUPPORT.md
for source scope and native gates. r73 aftermath/input is user-accepted and CLOSED
with all7 config hashes matching. Native Naval acceptance is still pending.

Aftermath bundle/focus candidate af-b2: both isolated builds, all27 af-c2 contract
projects and eight compiled detached checks pass. Test sources exercise retained
dependency/file admission and all256 focus-policy combinations. No native game is
constructed by these checks. r73 installation/campaign launch is separately
recorded in AFTERMATH_PUBLICATION_BUNDLE_2026-10-29.md; native acceptance pending.

Shared-base-module candidate: deploy no longer creates/copies SandBox/SandBoxCore
resource trees or stock hideout clones. The approved campaign launcher prepares
directory links at runtime; private scene-script DLL staging remains. Canonical
contract inventory now has27 projects, including real Windows junction migration,
source preservation and failure rollback. Read SHARED_SERVER_MODULES.md before
deployment/native testing; old copy instructions below are historical.
Both sm-b2 builds, all27 sm-c1 projects and Test-SharedServerModules.ps1 against
the compiled net472 client passed. No native acceptance follows from these tests.

b302 isolated reward-details candidate: both builds/all26 c203 pass. Eight compiled
checks pass; AutoBattleRewardBindings includes plain auto-battle checks and actual
installed closure/row metadata tests, plus structured detached UI behavior.
This does not execute the native reward provider or live text formatter. Native
formatting/restoration/rendering remain acceptance gates. Installed modules and
the b299 tester ZIP remain unchanged; see CAMPAIGN_AUTO_BATTLE_WINDOW.md.

b299 rollout: both isolated builds and all26 c202 contracts pass. Eight compiled
client checks include Test-ReplicaDefaults.ps1; the same defaults script passes
against the dedicated binary. Each case uses a fresh child with process-only
environment: absent gates, explicit map0 with child gates1, automatic0, flights0,
all1. Diagnostics/automation must remain false. No native game is constructed.
No new default-off portrait behavior or global user/machine settings are changed.
Current native/two-PC acceptance is bounded separately; see RELEASE_PACKAGING.md.

b298 adds camera English labels/removes pinned summary and local plain scoreboard
hints. Both builds and seven detached compiled checks pass; logs under
artifacts/runtime/autobattle-b298-managed-checks. New hint checks use native plain
HintViewModel metadata/prepared text and injected display actions; no simulator.
c199/c200 each failed an obsolete source assertion, not a native game execution.
Corrected targeted map contracts and final full c201 aggregate pass.
Use the runner for canonical source-root environment and isolated test resources.

2026-10-28 auto-battle candidate b296: both isolated builds and all26 c198
contracts pass. All seven detached compiled checks pass; logs retained under
artifacts/runtime/autobattle-b296-managed-checks. Test-AutoBattleBindings loads
installed managed metadata and the detached adapter only, verifies the actual
MapScreen simulation owner field, side updates and inert simulation commands.
It never constructs a native simulation. Native rendering/progress/result and
transition acceptance remain separate gates; see CAMPAIGN_AUTO_BATTLE_WINDOW.md.

2026-10-28 settlement hint candidate b292: both isolated builds, all26 c195
contracts and six compiled checks pass. SettlementMenuTests covers source-owner
leases, replaced/hidden/unknown/out-of-range targets, current publication/peer
admission, namespace fencing, deep copy and typed tooltip payloads. The compiled
settlement bindings script also checks hidden popup/default contexts, independent
stat/portrait hover, stable model resources, source replacement/finalization and
unchanged encounter hover. Native tooltip values, placement, Alt and transitions
still need r67 manual acceptance. No multi-peer proof follows from these checks.

Settlement panel candidate check:
`powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-SettlementMenuBindings.ps1 -CandidateDirectory <isolated-client-bin>`.
This loads managed metadata/candidate only, validates native scalar property types
and stock XML bindings, detached labels/list updates, action isolation and list
revocation. It never constructs a native settlement overlay or starts the game.
Combined b289/c191 builds/contracts pass; native village/town/castle and ambush
return acceptance must use a fresh coherent staging run.

Detached encounter portrait candidate check:
`powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-DetachedPortraitScope.ps1 -CandidateDirectory <isolated-client-bin>`.
Use Windows PowerShell5 after an isolated CompileOnly build. It loads installed
managed metadata and the candidate without starting a game/native renderer.
Checks: exact-request scope, unrelated-code pass-through, nested-call masking,
exception restoration, binding revocation/in-flight lifetime and the read-only
ItemObject counter layout. Native rendering remains a separate acceptance gate;
see CAMPAIGN_CRAFTED_VISUAL_RESOURCES.md.

Current b274 evidence and exact isolated build/test commands are consolidated in
[the aftermath handoff](HANDOFF_2026-10-25_AFTERMATH.md). It supersedes the older
installed/candidate version notes below. Never deploy mixed protocol65/bridge60 roles.

Detached loot session lifetime check:
`scripts/Test-LootInspectionSession.ps1 -CandidateDirectory <b255-or-later-client-bin>`
injects a fake local channel into CoopCampaignLootInspection and verifies matching
responses, stable hover, stale-item rejection and host-removal cleanup. No game or
native network initialization; not native provider/rendering acceptance. b255 passes.

2026-10-24 aftermath network candidate b251: tooltip4/protocol63/bridge58/CAF2,
full map contracts and both isolated builds pass with installed inventories
unchanged. Installed b240 remains tooltip3/protocol61/bridge56/CAF1: never mix these
roles. No native card acceptance or new deployment is claimed. Follow the canonical
aftermath document before staging a complete client hover/application candidate.

Detached aftermath UI check: Windows PowerShell
`scripts/Test-AftermathBindings.ps1 -CandidateDirectory <isolated-client-bin>`
loads the installed TaleWorlds.Library and candidate, creates detached replicas
only and exercises actual IViewModel dispatch, nested list paths, in-place updates,
ignored client setters/commands and teardown. No game/scene/campaign is started.
b233 passed this check. Prefabs CoopCampaignPrisoners.xml and CoopCampaignLoot.xml
must be installed alongside coherent protocol61/bridge56 modules for native tests.

Offline siege trajectory call-site inspection: run Windows PowerShell with
`scripts/Test-SiegeFlightNativeCallSite.ps1 -CandidateDirectory <isolated-client-bin>`.
The directory must contain the candidate CoopSpectator.dll and 0Harmony.dll.
It reads installed SandBox.View IL and invokes the candidate matcher without
installing Harmony patches or starting the game. b219 matched 936 -> 941
instructions for MVID 4b56e072-e521-4518-8c8c-171ba8e3f483. This is not native
runtime acceptance; see SIEGE_PRESENTATION_PLAYBACK_2026-10-23.md.

2026-10-21 menu-hint-b135-20261021: isolated CompileOnly passed client and dedicated,
with installed module inventories unchanged. The default-off menu hint probe
requires both COOPSPECTATOR_VERBOSE_DIAGNOSTICS=1 and
COOPSPECTATOR_MENU_HINT_DIAGNOSTICS=1 in the client process. It is limited to64
managed-only records per process; see CODE_MAP.md's encounter hint investigation.
Not deployed or native-accepted; retained b134 remains installed.

2026-10-17 portrait-render-b124 passed both isolated builds without installed
mutation, after b123 failed ambiguous FaceGen resolution (now fully qualified).
portrait-render-c118 passed all26 projects, including23 observer/override checks.
c119 passed all26 with the strengthened exception-scope test before the requested two-PC
preview package. No native visual acceptance or new game launch is claimed.

## Portrait observer gate (2026-10-13, source/build/test only)

Current follow-up `portrait-transport-b122-20261013` compiled both roles without
installed mutation. Source now carries encounter pose in CMN4/protocol40/bridge35
(catalog9 unchanged); coherent deployment is mandatory. Renderer integration is
still pending. `portrait-transport-c117-20261013` passed all26 projects,
including17 patched-substitute observer checks; this is not native acceptance.

The candidate observer requires both `COOPSPECTATOR_CAMPAIGN_MAP_PROTOTYPE=1`
and `COOPSPECTATOR_PORTRAIT_POSE_OBSERVER=1` before startup. Leave the latter
unset for normal runs. It does not yet synchronize portrait poses to clients.
No hot-path logging is added; installation/failure is logged once at startup.
`portrait-observer-c116-20261013` passed all26 contract projects, including14
patched-substitute observer checks. c115 failed the inherited Harmony target
check and is superseded, not a pass. `portrait-observer-b121-20261013` passed
both isolated builds with installed inventories unchanged; b120 failed restricted
CIM access before compilation. Installed b114 is unchanged; native acceptance
requires a fresh, owned run and explicit observer gate, not reuse of closed r18.
See [implementation and limits](CODE_MAP.md#gated-portrait-observation-candidate-2026-10-13).

## Map bearing correction, 2026-10-13 (deployed; movement acceptance pending)

Installed TaleWorlds.Library Vec2.RotationInRadians uses atan2(-x,y).
Native MobilePartyVisual uses this bearing with RotateAboutUp; the replica
previously encoded atan2(y,x), introducing a quarter-turn basis error.
QuantizeDirection now follows the native convention for host and other parties.
Four cardinal-direction assertions replace the incorrect +Y quarter-turn oracle.
The complete CoopCampaignMapPrototype.ContractTests executable passed with
COOPSPECTATOR_REPOSITORY_ROOT set and temporary-file access permitted. Earlier
attempts lacked the environment variable, then failed on sandbox file access.
Isolated map-facing-b93-20261013 CompileOnly passed both client and dedicated
builds and verified installed module inventories unchanged.
map-facing-c100-20261013 passed all25 contract projects. Fresh r14 deployed seven
files with seven configuration preimages; client loaded MVID
47154383-f4a9-4531-8d8f-9cbb114146e0 and dedicated loaded MVID
256811ba-0521-49d0-ab83-b03700512812. The user took over native testing after
physical Escape. Server StartMap command=1 at10:50:25 and client render-ready
at10:50:40 prove automatic startup, not moving-turn or battle-cycle acceptance.
No native moving-turn acceptance yet. A separately
reported frozen heading still requires moving observation. Battle adapters are
unchanged; map re-entry across battle types remains a regression requirement.
Local run evidence: artifacts/runtime/map-facing-r14-20261013/OBSERVATION.md.
Run remains open; configuration restoration is pending. Do not stop the user's
manual session or adopt independently launched processes without authorization.
User-operated r14 field-victory cycle is now log-verified: EndMap10:51:37,
StartBattle10:51:54, BattleActive10:52:43, Attacker victory and campaign result
consumption10:53:27, StartMap command4 at10:54:42, client render-ready10:54:46.
Visual facing and post-return input are still pending; this does not validate
other battle types or claim full Goal completion.

## Intermission culture correction candidate (2026-10-11, not deployed)

Update: r13 is now live on coherently staged cmp-b92, with all three loaded
identities verified. User-assisted first join rendered the automatic map;
the native correction was logged and the inspected MP log had no intermission
or null-argument exceptions. Native Quit/rejoin and cleanup are pending. See
[live evidence](../../artifacts/runtime/intermission-r13-20261011/OBSERVATION.md).
This supersedes the not-deployed/installed-cmp-b91 status below.

Closed r12 MP log25284 at22:41:12 records ArgumentNullException(key) from
MBObjectManager.GetObject inside MPIntermissionVM.OnIntermissionStateUpdated.
Installed native IL has two B lookups guarded by the A identifier (guards at
02c1/052b, B reads at02d3/053d). The general branch assigns the B display property
only later, at061a. This establishes a native null-guard/ordering defect consistent
with the trace, not the exact failing call site or a system-black-screen cause.

IntermissionVmCrashGuardPatch now recognizes exactly two audited instruction
sequences, replacing their guard/read operands with a current CultureTeam2 reader.
It uses CurrentMapOptions (enum1), honors the already-set end-game flag, changes
no options or VM properties, preserves instruction labels/exception blocks and
returns the entire original sequence if cardinality/shape differs. No native
agent/scene state is touched. Existing exception finalizers remain as compatibility
fallback; their silence is not proof the correction installed. Startup must log
the two-lookups correction, and fresh join must no longer produce the exception.

Focused IntermissionCulture.ContractTests passed: four operand replacements,
original/label preservation, zero/one/three-site and malformed partial rejection,
A/B null/empty combinations, stale B replacement, current-options mode and end-game
suppression. Tests use API stubs, not a live native VM; they do not establish full
binary compatibility, voting, color rendering or network lifecycle correctness.
Canonical manifest now includes25 projects. cmp-b92 passed both isolated builds
with installed inventories unchanged. Full cmp-c99 completed successfully: all25
contract projects passed. This is automated-test evidence, not native acceptance.
The subsequent focused test also emits and executes corrected instruction streams
in a DynamicMethod with short and long conditional branches. All18 combinations
of A null/empty/present, B null/empty/present and end-game false/true passed:
empty/end-game states perform zero object lookups; populated states perform two
lookups with current B, never the stale display property. This checks evaluation
stack/branch behavior against stubs, not the installed VM's complete method.
Installed cmp-b91 remains the runtime baseline. Native map join/rejoin and shared
field/village/siege/hideout lobby transitions remain regression gates because the
patched VM is shared across custom modes. No all-mode acceptance is claimed.

Documentation impact: this section owns implementation/evidence; CODE_MAP indexes
the focused test. Map protocol, scene ownership and battle authority are unchanged.

Host-gaze source candidate requires protocol37/bridge32/catalog8/tableau5/pose4.
cmp-b91 is coherently installed after closed r12; do not mix it with older roles.
cmp-b91 both isolated builds passed with unchanged installed inventories;
cmp-c98 passed all24 contracts. Native three-actor dialogue/text rendering passed;
user motion comparison passed for the inspected scene; cleanup restored all seven
configs and confirmed all22 recorded identities absent. Broader parity remains open. See
[scope and evidence](CAMPAIGN_MAP_MISSION_DIALOGUE.md#host-gaze-candidate-2026-10-11-r12-in-progress).

Post-r10 four-actor candidate requires protocol36/bridge31/catalog8/tableau5/pose3
across all three roles. cmp-b90 both isolated builds passed with installed
inventories unchanged. Final cmp-c96 passed all24 contract projects. Subsequent
r11 deployed cmp-b90 coherently and verified all three loaded identities. Bounded
Tristania/guards text and map-return checks passed; trace contains three actors,
so four-visible-actor native acceptance is still open. r11 closed with all23 owned
identities absent and seven configs matching; cmp-b90 retained. Use Windows
PowerShell5.1 for retained r11 helpers (PowerShell7 JSON date conversion caused a
fail-closed timestamp mismatch). Do not mix protocol versions across roles.

2026-10-11 standalone dialogue photo-atmosphere candidate changes wire formats to
protocol35/bridge30/catalog8/tableau4/pose2. cmp-c94 all24 contracts and cmp-b88
both isolated builds passed with installed inventories unchanged during those
commands. Subsequent r10 staging installed cmp-b88 coherently and verified all
three loaded identities. Map and companion text/options render. User comparison
accepts the bounded Iara lighting result; host closure returned MP to the map.
Repeat dialogue/map return and zoom/detach/camera return passed. Run closed with
all23 owned identities absent and seven configs matching preimages; cmp-b88
retained. Other scenes/weather and full visual acceptance remain open.
Native rendering is not verified by a successful isolated build or contracts.
See [candidate scope](CAMPAIGN_MAP_MISSION_DIALOGUE.md#native-photo-atmosphere-candidate-2026-10-11-not-deployed).

For campaign-map replica testing, use the [agent runbook](CAMPAIGN_MAP_TEST_RUNBOOK.md)
and [current handoff](CAMPAIGN_MAP_HANDOFF_2026-10-09.md). They document the
campaign-menu-owned server, prescribed MP shortcut, input boundaries, evidence
and exact cleanup; connection-only automation is not a substitute.

Tooltip network cmp-b32/b33 and presenter cmp-b34 isolated builds passed;
cmp-c32/c33/c34 all 24 projects passed (345 chunk/network assertions plus presenter
ownership/lifecycle tests). cmp-b35/b36 both builds and cmp-c35/c36 all 24 projects
passed; evidence copied to artifacts/verification. Native map-tooltip-r1-20260928
has now staged cmp-b36 with exact preimages; acceptance/cleanup pending. Protocol
27/22/7 requires coherent campaign/client/server deployment; installed cmp-b19
previously used 26/22/7. Build/test evidence is not native acceptance.
See [current verification boundary](CAMPAIGN_MAP_RESUME_2026-09-26.md#tooltip-stock-presenter-candidate-2026-09-28-not-native-verified).

Tooltip relay cmp-b30/b31 both isolated builds and cmp-c30/c31 all 24 projects
passed, installed inventories unchanged; final map suite includes 910 relay checks.
Evidence: artifacts/verification/cmp-{b,c}{30,31}.
Tests create only a fresh GUID-owned temporary directory and remove its
three fixed files/empty directory; no game/native formatter launch. See
[relay acceptance boundary](CAMPAIGN_MAP_RESUME_2026-09-26.md#launcher-owned-tooltip-relay-2026-09-28-source-candidate).

Tooltip envelopes: cmp-b28 both builds/cmp-c28 all 24 projects passed, including
1974 wire/handshake assertions. No installed mutation or product launch. Host
published-target entry cmp-b29 both builds/cmp-c29 all 24 projects passed, including
549 target-admission assertions. Evidence: artifacts/verification/cmp-{b,c}{28,29}.
Installed inventories remain unchanged. See
[candidate and acceptance boundary](CAMPAIGN_MAP_RESUME_2026-09-26.md#tooltip-semantic-envelopes-and-host-lookup-2026-09-28-unwired).

Tooltip language isolation: cmp-b24/b25 both builds and cmp-c24/c25 all 24 projects
pass, installed inventories unchanged. Nine real installed language processors
passed isolated managed state restoration; NOT native tooltip/UI acceptance.
Request-policy cmp-b26/b27 both builds and cmp-c26/c27 all 24 projects passed;
final assertions include 3612 client-interest and 2505 server-gate checks. Evidence
is under artifacts/verification/cmp-{b,c}{24,25,26,27}. No product process launched.
Installed cmp-b19 is retained. See [probe and boundaries](CAMPAIGN_MAP_RESUME_2026-09-26.md#tooltip-language-state-isolation-2026-09-28-source-and-managed-probe).

Host-tooltip capture adapter is unwired: cmp-b22 compiled both roles; cmp-c22
exposed a test assertion incorrectly using the dictionary's case-insensitive
Contains for key-spelling verification. Final cmp-b23 both builds/cmp-c23 all
24 projects pass (520 transaction assertions), without installed changes or
product launch. Evidence: artifacts/verification/cmp-{b,c}{22,23}. Installed cmp-b19
remains; native isolation/visual gates are open. See
[candidate and limitations](CAMPAIGN_MAP_RESUME_2026-09-26.md#host-native-tooltip-capture-candidate-2026-09-28-unwired).

Detached tooltip foundation: cmp-b20 built both roles with installed inventories
unchanged; cmp-c20 passed 23/24 projects and exposed an uncaught malformed-payload
InvalidDataException. The decoder now rejects it; corrected cmp-b21 built both
roles without installed changes and cmp-c21 passed all 24 projects (907 tooltip
assertions). Evidence: artifacts/verification/cmp-{b,c}{20,21}. This is not
installed or connected to runtime; installed cmp-b19 remains. See
[foundation and acceptance boundaries](CAMPAIGN_MAP_RESUME_2026-09-26.md#tooltip-provider-isolation-and-detached-payload-foundation-2026-09-28).

Deferred reconciliation: body assertions 656 pass; cmp-b19 both isolated builds
and cmp-c19 all 24 contract projects pass. Native map-body-r2 passed two settlement
entry/exit cycles, body reappearance, pinned-party invalidation and camera checks.
All 24 exact-owned identities are absent, seven configs match, no new configs or
product processes; coherently installed cmp-b19 is retained. Full parity and
battle-return regression remain open. See
[ordering defect and candidate](CAMPAIGN_MAP_RESUME_2026-09-26.md#deferred-reconciliation-ordering-correction-2026-09-28).

Mobile-body correction: intermediate cmp-b17 builds/cmp-c17 all 24 contracts pass;
final focus-aware info invalidation passed cmp-b18 both builds/cmp-c18 all 24
contracts. Fresh map-body-r1-20260928 loaded cmp-b18 in all three roles.
Entry hiding/pinned-panel invalidation and camera detach/return passed, but exit
reappearance FAILED. All 22 owned identities exited, seven configs match, no new
configs/products; all five module preimages (cmp-b16) restored. See
[source and native acceptance gate](CAMPAIGN_MAP_RESUME_2026-09-26.md#mobile-body-admission-correction-2026-09-28).

Settlement badge candidate: cmp-b13 isolated builds and cmp-c14 all 24 projects
passed after cmp-b12/cmp-c13 were denied sandbox access to NuGet.Config before
compilation. Final allocation/test refinements passed cmp-b14 both roles and
cmp-c15 all 24 projects. Actual host UI list capture then required an explicit
client-only Core.ViewModelCollection reference (cmp-b15 CS0012). Corrected
cmp-b16 built both roles; cmp-c16 passed all 24 projects. Evidence retained in
artifacts/verification/<run-id>.
Native map-badges-r1-20260928 loaded cmp-b16 in all three roles. Bounded ordinary/
lord badge and departure checks plus camera detach/return passed. All 22 owned
identities absent, seven configs restored, no new configs/products; cmp-b16 retained.
Mixed badge ordering, dialogue/battle re-entry and full parity are not accepted.
See [scope and transport routing](CAMPAIGN_MAP_RESUME_2026-09-26.md#settlement-occupant-badge-candidate-2026-09-28).

cmp-b11 both isolated builds and cmp-c12 all 24 contracts passed for nameplate
banner color preservation; build-time installed inventories unchanged. Candidate
passed bounded native color/camera checks in map-banner-r1-20260928. All 22 owned
identities absent, seven configs restored/no new configs/products; cmp-b11 retained.
Dialogue/battle re-entry was not repeated in this narrow run.
See [evidence and scope](CAMPAIGN_MAP_RESUME_2026-09-26.md#banner-color-preservation-candidate-2026-09-28).

cmp-b10 both isolated builds/cmp-c11 all 24 projects passed. Native wall/preparation
run passed bounded geometry/camera/map-dialogue checks. All 23 recorded PIDs absent,
seven configs match/no new configs/products; cmp-b10 retained and hash-verified.
The successful standalone postflight is authoritative; a preceding combined
diagnostic had exit 1 because its trailing Get-Process found no owned PIDs.
See [evidence and limits](CAMPAIGN_MAP_RESUME_2026-09-26.md#wall-and-siege-preparation-candidate-2026-09-27).

cmp-b9 both isolated builds and cmp-c10 all 24 projects passed for fortification
helper cleanup; installed inventories unchanged/no product launch. Installed cmp-b8
remains; candidate native verification pending. See [evidence](CAMPAIGN_MAP_RESUME_2026-09-26.md#fortification-authoring-helper-candidate-2026-09-27).

cmp-b8 builds both roles without installed mutation/product launch; cmp-c9 passes
24/24 after the documented compile/source-test corrections. Coherent 24/20/5
native run map-level-r1-20260927 passed bounded village variants/camera/dialogue;
Vostrum extras remain. All 22 owned identities absent, seven configs match, no new
configs/products; cmp-b8 retained. No full parity or battle regression acceptance.
See [evidence](CAMPAIGN_MAP_RESUME_2026-09-26.md#host-selected-settlement-levels-2026-09-27-bounded-native-result).

cmp-b5/cmp-c6: both isolated builds and all 24 projects pass for root admission plus
circle cleanup. Installed inventories unchanged at build. map-geometry-r1-20260927
then loaded cmp-b5 in all three roles: bounded map/camera/map-dialogue passed,
building variants failed comparison and companion-mission dialogue was absent.
All owned product processes exited; seven configs match, no new configs remain;
cmp-b5 stays installed. This is not full native acceptance.
See [candidate and limits](CAMPAIGN_MAP_RESUME_2026-09-26.md#static-settlement-geometry-admission-2026-09-27).

Historical scene-helper candidate (2026-09-27): cmp-b4 built both roles without
deployment/product launch and cmp-c5 passed all 24 projects. Native authoring-circle
removal is source/build-verified only; installed cmp-b3 remains unchanged.
See [evidence and geometry gaps](CAMPAIGN_MAP_RESUME_2026-09-26.md#settlement-scene-presentation-investigation-2026-09-27).

Map follow/presentation candidate (2026-09-27): cmp-c4 passed all 24 projects;
cmp-b3 built both roles with unchanged installed inventories. Protocol 23/bridge
19/catalog 4. Installed cmp-b3 now passed bounded native tracked-edge/zoom,
detach/return and dialogue wheel-input/close camera checks. Independent postflight
confirmed seven configs restored, no new configs/owned/product processes and
retained cmp-b3 hashes. Evidence: `artifacts/runtime/map-edge-r1-20260927`; see
[canonical scope](CAMPAIGN_MAP_RESUME_2026-09-26.md#host-camera-following-and-settlement-presentation-2026-09-27).

Current M4 boundary (2026-09-10): clean published `438b434` passed `m4zclive-c1` (24/24, including 432 focused assertions and exact native clock-IL metadata) and `m4zclive-b1` (both CompileOnly builds, 77/49 warnings, zero errors, unchanged installed inventories). The self-tested `m4zclive-s1` DeployWithRestore transaction staged only the two dedicated CoopSpectator DLLs and preserved five existing crash dumps. `m4zclive-l1-01` loaded the exact candidate but ended `Timeout/NoHeartbeat` before control readiness/bootstrap; the second attempt was Not Run. Automatic bounded timeout evidence, graceful dedicated cleanup, free resources and complete module/dump restoration passed. Investigate the role-health decision/read evidence before another live attempt; a later fresh heartbeat does not prove what the failing read saw. See [live evidence and next boundary](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#26-clean-zero-client-live-attempt-stops-before-bootstrap-2026-09-10). Mission progression and native-crash finalization remain unverified; `DeployPersistent` remains separately unimplemented.

Latest scoreboard dependency source verification (2026-09-09): published `a6fe74f` adds a pure dependency contract plus a minimal server bridge and inserts it immediately before the scoreboard only when a direct CoopBattle or full TdmClone server stack lacks any `MissionMultiplayerGameModeBaseClient`. Hideout wrappers retain their established bridge; siege and other safe modes are unchanged. No engine lifecycle suppression or default-on hot-path diagnostics were added. Focused tests passed, `m4sd-c1` passed 24/24, and `m4sd-b1` built client `A517CED3...80C371` and dedicated `74B03C00...2BD4B7` with 77/49 warnings, zero errors and unchanged installed inventories. This is not native proof; controlled staging and one bounded live attempt require separate approval. [Implementation and evidence](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#19-scoreboard-server-dependency-source-and-contract-closure-2026-09-09).

Latest exact crash diagnosis (2026-09-09): preflight recovered `C:\dumps\DedicatedCustomServer.Starter.exe.15968.dmp`, the 1,157,623,635-byte full WER dump correlated to the prior mission-opening PID/time (SHA-256 `E5348288...F0E5CF124`). `dotnet-dump` identifies `System.NullReferenceException` in `MissionScoreboardComponent.AfterStart`; `_mpGameModeBase` is null while mission, lobby, network and scoreboard-data fields are populated. Exact `TaleWorlds.MountAndBlade.dll` decompilation shows an unguarded `_mpGameModeBase.RoundComponent` access on server/recorder. The CoopBattle battle-map server stack retained the scoreboard but excluded its required `MissionMultiplayerGameModeBaseClient`; full TdmClone server had the latent same dependency. Published `a6fe74f` now corrects those construction paths at source/L1. Do not rerun the old binaries; the next runtime operation is controlled staging of the exact corrected candidate followed by one bounded native attempt. [Exact dump evidence and audit](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#18-recovered-full-dump-and-exact-managed-failure-diagnosis-2026-09-09).

Latest failure-finalization source verification (2026-09-09): published `c100cb8` replaces three full in-process `Win32_Process` snapshots with one reused out-of-process lightweight capture. Production limits are 5 seconds, 256 MiB private memory, 4 MiB output and 4,096 records; the exact collector PID/path/parent/launch window is provisionally registered before waiting. Dual-shell contracts passed normal, timeout, memory, failure, production-snapshot, no-leak and failed-collector `crash.json` publication cases. Final `m4fe-c3` passed 24/24 (`contracts.json` SHA-256 `67C32070...EEC96A9`). Final `m4fe-b2` passed both Release CompileOnly builds with 77/49 warnings, zero errors, no product process, and byte-identical installed inventories SHA-256 `B817EEA...B1E6B`. No post-correction native run occurred. [Exact implementation, evidence and limits](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#17-bounded-failure-evidence-source-and-contract-closure-2026-09-09).

Latest clean native M4 result (2026-09-09): clean published `6d38780` passed `m4pl-p1-c1` 24/24 and both `m4pl-p1-b1` CompileOnly builds with unchanged installed inventory. Controlled transaction `m4pl-p1-s1` staged only dedicated SHA-256 `0F7FA25...5382`; `m4pl-p1-l1-01` proved the parent-liveness correction, reached control readiness, completed seven acknowledgements, confirmed `start_game`, issued one `start_mission`, and reached `MissionOpening`. The dedicated process then generated WER APPCRASH `0xc0000005`; fault module and stack remain unknown because the archive contains no dump. Live `Write-CoopRuntimeFailureEvidence` finalization emitted Start but no Completed/crash/hang artifact and grew to approximately 6.0 GiB private memory; stale-lease cancellation failed closed, exact identity-checked manual Runner termination was required, parent returned exit 40, and child 2 was Not Run. Full 218/32-file restoration, original DLL hashes, protected result, zero processes/ports and 8/8 exclusive lock probes passed. Fix the shared bounded failure finalizer before enabling dump capture for one fresh native rerun; do not retry blindly. [Full evidence and required order](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#16-clean-published-liveness-corrected-rerun-native-mission-opening-crash-and-failure-evidence-stall-2026-09-09).

Prior parent-liveness source verification (2026-09-09): parent admission now exposes exact per-fact failure codes, a pure bounded read-fallback result and a failure-only artifact while preserving the ten-second deadline, exact process identity and orphan protection. Shared stdout/stderr capture is time-sliced to 100 ms per stream per poll and still drains every line at completion. The focused Windows PowerShell 5.1/PowerShell 7 harness directly passed allowed/expired/process-loss fallback cases and retained 8,000 burst lines; final short-path run `m4pl-c3-01` passed 24/24; `m4pl-b3-01` built both modules with 77/49 warnings, zero errors and unchanged installed inventories. A longer validation RunId exceeded the Windows path limit for the longest contract executable, so keep aggregate contract RunIds short. No native rerun occurred during that source-only stage. [Exact implementation and evidence](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#15-parentliveness-source-and-contract-correction-2026-09-09).

Previous local field validation (2026-09-09): clean ebf9cd3 passed m4b-local-contracts-20260909-01 (24/24) and m4b-local-compile-20260909-01 (both projects). m4b-local-live-20260909-01 then returned Timeout before mission; child failure handling stalled and required exact manual cleanup. The local-only transaction restored both original dedicated DLLs and verified complete dedicated/client inventories plus free ports and locks. The child manifest/lease remain deliberately unfinished evidence; do not reuse its run ID or infer automatic cleanup success. [Exact hashes, retained helper and artifact paths](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#12-first-clean-local-only-live-attempt-2026-09-09).

Latest M4 correction verification (2026-09-09): the exact ListedServer readiness interface, centralized fatal reporter policy, non-fatal watchdog ownership, one-second support cleanup, Windows PowerShell 5.1 hash initialization, and failure-only phase markers are implemented. Bounded diagnostics passed in both supported shells but did not reproduce the prior live stall or high memory. m4b-readiness-runner-contracts-20260909-01 passed 24/24; m4b-readiness-runner-compile-20260909-01 built both projects with 77/49 warnings, zero errors, no product launch, and byte-identical installed inventories. A fresh staged native L2 run remains separate. [Correction evidence and limits](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#13-bounded-failure-diagnostic-and-sourcecontract-correction-2026-09-09).

Previous clean M4 rerun (2026-09-09): `m4r27-c-01` passed 24/24 and `m4r27-b-01` built both modules without installed mutation. Transaction `m4r27-stage-01` temporarily installed exact dedicated SHA-256 `0F7FA25...5382`. Child `m4r27-live-01-01` loaded it but cancelled during server startup because a repeated combined parent-liveness check rejected the still-running parent after initial admission. The exact failed fact is not retained; do not label heartbeat age or shared-file readability as proven root cause. Automatic dedicated cleanup, native-log capture, non-fatal watchdog classification, local-result preservation, full 218/32-file restoration, free ports, and eight lock probes passed. Child 2 was Not Run; no readiness or L2 evidence was reached. [Full audit](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#14-clean-m4-l2-rerun-parentliveness-cancellation-2026-09-09).

Local field storage (2026-09-09): all module Documents bridges under FieldDedicatedSpawnSmokeV1 use the validated run root. The smoke runner creates an exact local result sentinel and reports attempt-v2 RunLocal evidence; it does not read or transact personal OneDrive files. Do not reuse the old m4b-stage-20260909-01 Documents backup wrapper. m4-local-contracts-20260909-01 passed 24/24; m4-local-compile-20260909-01 compiled both modules with installed inventories unchanged (77 client / 49 dedicated warnings, zero errors). Publication/staging/native launch remain separate approvals. [Details and exact hashes](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#11-local-only-file-isolation-2026-09-09).

Milestone 4A uses the 24-project inventory and run-owned CompileOnly outputs. DedicatedSpawnSmoke is a live dedicated operation and was **not executed** in 4A. It requires an explicit installed dedicated hash and runs two isolated child contexts; no campaign/client is launched. See [M4 commands and artifacts](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#8-validation-evidence).

Last source verification: **2026-09-09** (`a6fe74f`; focused contract passed; `m4sd-c1` 24/24; `m4sd-b1` both CompileOnly builds passed with installed inventories unchanged)
Last automation-control source verification: **2026-09-09** (`m4b-readiness-runner-contracts-20260909-01`; fatal-helper and role-specific cleanup policy passed in Windows PowerShell 5.1/PowerShell 7.6.5 and the full 24/24 inventory)
Last automation-control live verification: **2026-09-02** (`m2b3a-live-r2-01`; exact client/dedicated loaded identities, live schema-2 role health, formal `Connected`, six independently acquired/released resources, graceful exact cleanup, free ports, protected-state preservation, and no crash/hang artifact confirmed)
Last exact-fixture verification: **2026-09-02** (`m3b-live-capture-02`, exact private source retained outside Git; deterministic derivative SHA-256 `B47D7AF7...579D49D`; independent oracle and hash-gated contract replay passed; final `m3c-sanitized-contracts-02`, 23/23; `m3c-sanitized-compile-01`, client and dedicated passed with installed inventories unchanged)

## Safety first: builds deploy

The main projects are not compile-only by default.

### Client project side effects

`CoopSpectator.csproj` defines `DeployModToGame` after `Build`. A normal build can:

- remove the installed legacy `Modules\CoopSpectatorMP` directory;
- copy the client module descriptor, DLLs, XML data, and GUI assets into the installed Bannerlord tree;
- copy a multiplayer dependency when found;
- invoke `BuildAndDeployDedicatedModule` by default because `BuildDedicatedServerModule=true`.

### Dedicated project side effects

`DedicatedServer/CoopSpectatorDedicated.csproj` defines build/deployment targets that can:

- replace the output Harmony runtime asset;
- stage `SandBox.dll` and `TaleWorlds.CampaignSystem.dll` from the client installation;
- create/update the installed `Modules\CoopSpectatorDedicated` tree;
- copy server/client binaries and module XML data;
- retain base scenes/XML in the game installation (shared by runtime directory links);
- copy `TaleWorlds.MountAndBlade.Multiplayer.dll` into the dedicated client bin.

Therefore:

1. Present a plan and obtain explicit approval before any build.
2. Confirm the exact `BannerlordRootDir` and `DedicatedServerRootDir` first.
3. Stop and report if installed directories are absent or point at an unexpected game version.
4. Treat a build as an external deployment operation, not a read-only validation step.
5. Restart a running dedicated process after deployment before trusting runtime results.

### Development-owned installation policy

This project may treat exact client and dedicated module roots as development-owned test surfaces when an environment profile or approved plan explicitly names and classifies them that way. On such an installation, development progress and a coherent current candidate take priority over preserving the exact module version that existed before the run.

For a development-owned installation:

- a successfully deployed and hash-verified current candidate SHOULD remain installed after build or runtime validation;
- an exact pre-deployment backup and restoration to an older candidate are not required for normal completion;
- client and dedicated targets, selected output hashes, changed-path allowlists, process shutdown/restart, and post-deployment loaded identity remain mandatory evidence;
- an interrupted or partially verified deployment blocks the next runtime run until the complete intended current artifact is reapplied under the installation lock and its inventory/hashes are verified;
- repair MUST converge on the approved current candidate, not reconstruct or guess the previous module state.

The development-owned classification covers only the exact approved module roots. It does not authorize changing campaign saves, Documents data, Steam state, game configuration, unrelated modules, or other user files. A new or unknown machine remains protected until its exact installation roots are classified explicitly.

The specification names this policy `DeployPersistent`. The current automation runner does not yet expose a verified `DeployPersistent` command mode, so do not pass an invented switch or relabel historical `DeployWithRestore` transactions. Until implementation is separately approved and verified, direct project deployment may follow the policy only when the build plan explicitly provides the installation lock, exact targets, changed-path boundary, identity checks, and partial-deployment repair procedure.

`CoopCompileOnly=true`, together with an explicit run-owned `CoopCompileOutputRoot`, disables all three client/dedicated deployment targets and redirects build/package outputs. This is verified by recursive installed inventories, most recently in `m4a-compile-20260908-02`. `BuildDedicatedServerModule=false` alone only prevents the chained dedicated build and does not disable client deployment.

### Known write-surface matrix

| Invocation | Compiles | Repository writes | Installed client writes | Installed dedicated writes |
|---|---:|---:|---:|---:|
| Normal `CoopSpectator.csproj` build | Yes | `bin/`, `obj/` | Yes | Yes by default through the chained dedicated build |
| Client build with `BuildDedicatedServerModule=false` | Yes | `bin/`, `obj/` | Yes | No chained dedicated build |
| `CoopSpectatorDedicated.csproj` build | Yes | dedicated `bin/`, `obj/`, staged output | No writes expected; reads client assets | Yes |
| Contract-test `dotnet run` | Yes | test `bin/`, `obj/`; possible test-specific temporary output | No expected module deployment | No expected module deployment |
| `scripts/CoopDevLoop.ps1` with no action switches | Yes | build outputs | Yes | Yes |
| `scripts/CreateReleasePackage.ps1` without `-SkipBuild` | Yes | build outputs and recreated `dist/` packages | Yes through project targets | Yes through project targets |
| `scripts/CreateReleasePackage.ps1 -SkipBuild -GitHubAssetsOnly` | No | recreates GitHub client/host archives and temporary staging under `dist/releases/` | No | No |
| `scripts/CreateReleasePackage.ps1 -SkipBuild -NexusAssetsOnly` | No | recreates validated Nexus client/HostLite archives under `dist/releases/<version>/Nexus/` | No | No |
| `scripts/CreateReleasePackage.ps1 -SkipBuild -ReleaseAssetsOnly` | No | recreates both GitHub and Nexus archive sets under `dist/releases/<version>/` | No | No |
| `scripts/Test-RepositoryHygiene.ps1` | No | no content/output writes; Git may refresh index metadata | No | No |
| `scripts/Invoke-CoopTest.ps1 -Command Doctor|Contracts|CompileOnly` | `Contracts`/`CompileOnly` only | Writes only the selected temporary automation run root; compile-only outputs remain below it | No | No |
| `scripts/Invoke-CoopTest.ps1 -Command Feasibility` | No | Writes only the selected temporary automation run root; product runtimes may write normal external logs/configuration | No module writes | No module writes |
| `scripts/Invoke-CoopTest.ps1 -Command Record` | No | Writes the selected temporary automation run root; launches one exact campaign process and may observe its exact descendants; Bannerlord may write normal logs/configuration/save state after user actions | No module writes | No module writes |
| `scripts/Invoke-CoopTest.ps1 -Command Inspect|Recover` without `-ApplyRecovery` | No | Read-only for the existing run | No | No |
| `scripts/Start-CoopBattleTestClient.ps1 -ValidateOnly` | No | No expected repository or run-root writes | No | No |
| `run_battle_test_client.bat` / standalone live `Start-CoopBattleTestClient.ps1` | No | Current source fails before run-root creation; standalone mode cannot prove dedicated ownership | No | No |
| `Start-CoopBattleTestClient.ps1 -UseExistingRunContract` | No | Writes only the aggregate runner's selected temporary automation run root; Bannerlord writes its normal external logs/configuration | No | No |
| `Start-CoopFieldFixtureCapture.ps1 -ValidateOnly` | No | No expected repository or run-root writes | No | No |
| `Start-CoopFieldFixtureCapture.ps1 -UseExistingRunContract` | No | Aggregate-owned only; writes immutable process handoff below the selected run root and launches the exact singleplayer process | No | No |

This table records current project/script behavior, not a guarantee that an arbitrary command is safe. Every approved plan containing one of these operations must still state the exact command and resolved destinations. A row that writes installed modules is a persistent development deployment only when the plan explicitly selects the development-owned policy and includes its identity and partial-deployment repair checks.

## Build profiles

### Client/campaign

Campaign-map source dependency added 2026-09-26: both client reference profiles
use installed `Modules/SandBox/bin/Win64_Shipping_Client/SandBox.ViewModelCollection.dll`
with `Private=false` for public host-side nameplate helpers. It is not copied to
the dedicated install or added to the dedicated reference graph. `cmr-b7` built
both roles without installed mutation; native helper loading and text/packet
behavior still require the matching fresh runtime candidate.

- Project: `CoopSpectator.csproj`
- Framework: `.NET Framework 4.7.2`
- Platform: `x64`
- Output: `Module\CoopSpectator\bin\Win64_Shipping_Client`
- Package: `Lib.Harmony 2.4.2`
- Game references: installed client DLLs when present, otherwise selected local DLL fallbacks.
- `GameMode/` is excluded by default and re-included with `HAS_GAMEMODE` only if a compatible multiplayer assembly is found.
- `DedicatedServer/`, `Tests/`, build outputs, and temporary decompilation trees are excluded.

### Dedicated

- Project: `DedicatedServer\CoopSpectatorDedicated.csproj`
- Framework: `.NET Framework 4.7.2`
- Platform: `x64`
- Constant: `COOPSPECTATOR_DEDICATED`
- Assembly name: `CoopSpectator`
- Output: dedicated module server bin, copied to server and client bin locations.
- Source graph: explicit linked list of shared game modes, mission behaviors, network messages, infrastructure, models, and patches.
- Recommended reference profile: `UseDedicatedServerRefs=true`.

Never resolve a compile failure by copying arbitrary client DLLs into the dedicated reference set or the reverse. Compile-time/runtime assembly drift can produce successful builds followed by native startup failures, missing methods, or Harmony target mismatches.

## Version caveat

Current project metadata is inconsistent:

- a client project comment recommends Bannerlord `1.3.14` references;
- the dedicated project explicitly errors when required Bannerlord `1.4.8` SandBox scene-script runtime files are missing;
- dated reverse-engineering reports also record Bannerlord `1.4.8` evidence.

Do not “fix” the comment or declare support from this documentation alone. Before a release or low-level compatibility change, capture:

- installed game and dedicated server versions;
- file versions and hashes of relevant TaleWorlds assemblies;
- the actual reference paths printed by the build;
- the runtime module/DLL paths in client and server logs;
- a scenario smoke-test matrix for that exact pair.

## Approved build command patterns

Run only after explicit approval and after substituting the active worktree/install paths.

### Client plus default chained dedicated deployment

```powershell
dotnet build .\CoopSpectator.csproj -c Debug `
  /p:BannerlordRootDir="C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord" `
  /p:DedicatedServerRootDir="C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Dedicated Server"
```

### Client only, still deploying the client module

```powershell
dotnet build .\CoopSpectator.csproj -c Debug `
  /p:BuildDedicatedServerModule=false `
  /p:BannerlordRootDir="C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord"
```

### Dedicated with dedicated references

```powershell
dotnet build .\DedicatedServer\CoopSpectatorDedicated.csproj -c Debug `
  /p:UseDedicatedServerRefs=true `
  /p:BannerlordRootDir="C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord" `
  /p:DedicatedServerRootDir="C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Dedicated Server"
```

`BUILD_RUNBOOK.md` contains shorter historical commands, but its dedicated root example omits the current default Steam segment. Prefer explicit paths verified on the current machine.

### Side-effect-free compile-only mode

`Directory.Build.props` and both main project files support `CoopCompileOnly=true`. The mode defaults to false, so the historical developer deployment workflow above remains unchanged. When true, the caller must provide an absolute `CoopCompileOutputRoot`; output, intermediate files, project extensions, and restored packages are redirected below that root, while `DeployModToGame`, `BuildAndDeployDedicatedModule`, and `DeployServerToDedicated` are disabled.

Prefer the reviewed runner instead of calling the projects manually:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Invoke-CoopTest.ps1 `
  -Command CompileOnly `
  -RunId m2a-local-compile-01
```

The runner writes below `%TEMP%\CoopSpectator\Automation\<RunId>`, recursively inventories the installed client, legacy-client, and dedicated module trees before and after, compiles the client and dedicated projects independently, and fails if any installed inventory changes. It does not stage or load the resulting DLLs.

The authoritative 2026-08-31 proof is `m2a-compile-only-20260831-03`; both version `0.3.2` outputs compiled, all four assertions passed, and the before/after installed-inventory JSON files shared SHA-256 `9A467236DE7B7FACF18B8C54B947EE8CACEA2D2D2C3B754C3EA3510BE37010CA`.

## Contract tests

Contract tests are standalone `net8.0` executables. They are the safest automated validation layer because most link narrow pure production contracts rather than loading Bannerlord.

Run one project:

```powershell
dotnet run --project .\Tests\CoopBattleStartup.ContractTests\CoopBattleStartup.ContractTests.csproj -c Release
```

Run all contract-test projects through the canonical inventory:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Invoke-CoopTest.ps1 `
  -Command Contracts `
  -RunId m2a-local-contracts-01 `
  -All
```

The runner requires `Tests/contract-tests.manifest.json` to equal the discovered project inventory, continues after an isolated project failure, and writes structured JSON/Markdown results plus combined, stdout, and stderr logs for every project.

The older ad-hoc equivalent is retained only for diagnosis:

```powershell
Get-ChildItem .\Tests -Recurse -Filter *.csproj |
  Sort-Object FullName |
  ForEach-Object {
    dotnet run --project $_.FullName -c Release
    if ($LASTEXITCODE -ne 0) { throw "Contract test failed: $($_.FullName)" }
  }
```

The original 20-project Milestone 2A inventory covered the categories below. The current canonical manifest contains 24 projects, including subsequent runtime, runner, fixture and spawn-smoke contracts; `m4a-contracts-20260908-01` passed all 24:

- campaignless conversation safety;
- battle power/HUD math;
- result campaign guard and stable read cache;
- battle startup, commander, mount, equipment, and relief contracts;
- campaign map prototype codecs and bounds;
- dedicated siege hero-class/perk safety;
- ladder/merlon visual parity and ladder interaction;
- hero battle progression and hero creation;
- hideout boss/ambush rules;
- remote siege occlusion safety;
- shader-cache mode-switch script behavior;
- siege formation membership safety;
- SandBox scene-script registration;
- native aftermath/casualty aggregation;
- run-scoped client join request/server-selection/status behavior;
- general automation protocol, outcome, lease/recovery, known-issue, and file-fault contracts;
- compile-only project guards.

Test interpretation:

- Passing contract tests prove deterministic contract behavior at the linked source revision.
- They do not load native mission scenes, exercise Harmony targets, transmit real Bannerlord messages, or validate client visuals.
- A new native/runtime fix should add a pure contract test when its decision can be extracted without native state, then still receive the appropriate real mission run.

No tests were run during the 2026-08-28 documentation pass.

The authoritative Milestone 2A full run `m2a-contracts-20260831-07` passed all 20 projects and emitted 20 passing assertion records without launching a product process. See [BATTLE_TEST_AUTOMATION_M2A_IMPLEMENTATION.md](BATTLE_TEST_AUTOMATION_M2A_IMPLEMENTATION.md).

Focused validation recorded on 2026-08-29:

- `CampaignlessConversationMissionSafety.ContractTests` passed for checkpoint `9c939c5`;
- `CoopRemoteSiegeOcclusionSafety.ContractTests` passed for checkpoint `fcc8920`;
- no client/dedicated module build, deployment, native mission load, two-machine run, or visual validation was performed for those checkpoints.

## Repository and line-ending hygiene

Source-verified on 2026-08-29.

The canonical repository policy is:

- `.gitattributes` stores text as LF;
- `.bat` and `.cmd` are the only CRLF text exceptions;
- known DLL, executable, symbol, dump, archive, and image formats are explicitly binary;
- `.editorconfig` mirrors the same editor-facing line-ending policy without forcing a repository-wide encoding rewrite;
- repository-local Git configuration is `core.autocrlf=false`, `core.eol=lf`, and `core.safecrlf=true`.

Validate before a commit while approved changes are still present:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Test-RepositoryHygiene.ps1 -AllowDirty
```

Validate again after the commit:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Test-RepositoryHygiene.ps1
```

The script checks the repository-local Git configuration, index/worktree EOL metadata reported by `git ls-files --eol`, declared LF/CRLF policy, mixed endings, and final working-tree cleanliness. It treats files classified by Git as binary/non-text as outside text normalization.

`.gitignore` excludes repository-local build checks, `work/`, the known accidental PowerShell host directory, generated root/`dist` ZIP files, and unpacked `dist/BannerlordCoopCampaign_v*/` packages. Tracked release artifacts remain tracked; ignore rules do not hide later modifications to them.

Line-ending policy changes must remain isolated from production fixes. If normalization produces a large content diff rather than metadata-only refresh, stop before commit and inspect the affected paths and encodings.

## Development helper scripts

### `scripts/Invoke-CoopTest.ps1`

Milestone 2A commands are non-runtime only:

```powershell
# Named L0 environment report. Exit 10 is expected while the runtime matrix/hashes are blocked.
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Invoke-CoopTest.ps1 -Command Doctor -RunId doctor-01

# Full canonical L1 inventory.
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Invoke-CoopTest.ps1 -Command Contracts -RunId contracts-01 -All

# Independent client/dedicated L1 builds below the run root, with installed-tree proof.
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Invoke-CoopTest.ps1 -Command CompileOnly -RunId compile-01
```

`RunId` roots are fresh-only. Do not delete or reuse a failed root implicitly. The manifest stores only a nonce fingerprint; non-pass runs add a redacted reproduction descriptor with a distinct proposed retry ID. `Doctor` accepts `-MachineProfileName` or `COOPSPECTATOR_MACHINE_PROFILE`; an omitted value becomes `LOCAL-<machine>-UNVERIFIED` and must not be presented as a supported runtime matrix.

### `scripts/CoopDevLoop.ps1`

Actions:

- `-BuildClient`
- `-BuildDedicated`
- `-RestartDedicated`
- `-LaunchClient`
- `-RestartClient`
- `-CheckLogs`
- `-UseRelease`

With no action switches it builds client and dedicated, then checks logs. It can forcibly stop running Bannerlord/dedicated processes when restart switches are used.

Critical path caveat: its default `ProjectRoot` is `C:\dev\projects\BannerlordCoopSpectator3`, which may not be the active Codex worktree. Always pass the resolved worktree explicitly:

```powershell
$projectRoot = (Resolve-Path .).Path
powershell -ExecutionPolicy Bypass -File .\scripts\CoopDevLoop.ps1 `
  -ProjectRoot $projectRoot `
  -BuildClient -BuildDedicated -CheckLogs
```

This example still builds/deploys and requires approval.

The script's default log markers focus on native agent visuals, spawn ownership, and controlled-agent handoff. Update the marker list when the current investigation needs different evidence; do not infer general health from those five markers alone.

### `run_battle_test_client.bat` and `scripts/Start-CoopBattleTestClient.ps1`

These files implement the initial default-off, run-scoped multiplayer-client validation and normal-lobby join intent. They do not build, deploy, run the shader-cache helper, issue `start_game`, or automate UI. Standalone `-ValidateOnly` remains supported. A live launch requires `-UseExistingRunContract` and inherits the aggregate runner's existing token, root, expected hash, `Suppress` result policy, and exact owned-server evidence.

The historical short entry point is:

```text
run_battle_test_client.bat <RunId> "<ExactServerName>" <ExpectedInstalledClientSha256> [Port]
```

Current source intentionally rejects its live launch after validation because the wrapper has no exact dedicated-process contract. Use `scripts/Invoke-CoopTest.ps1 -Command Feasibility` for a separately approved live connectivity probe.

The live launcher requires all of the following before process creation:

- Steam is already running in the current interactive user session;
- the Bannerlord executable, `SubModule.xml`, installed `CoopSpectator.dll`, and bundled `0Harmony.dll` exist;
- the installed client module's SHA-256 exactly equals the command's expected hash;
- the `RunId` is fresh and has no existing request or status under `%TEMP%\CoopSpectator\Automation\<RunId>`.

After launch and before the native join request, the automation profile requires `state/dedicated-host.json` to match the `RunId`, token hash, server name/port, and exact still-live dedicated PID/path/start time, and requires that UDP port to be active. Automation neither trusts nor mutates the production persisted local-host marker.

The optional server password is deliberately not a command-line parameter. Set it only in the current shell before launch:

```powershell
$env:COOPSPECTATOR_AUTOMATION_SERVER_PASSWORD = '<password>'
```

or in `cmd.exe`:

```text
set COOPSPECTATOR_AUTOMATION_SERVER_PASSWORD=<password>
```

The launcher passes the secret only through the child environment. Request, status, launch artifact, and logs record only whether it was supplied. Clear the shell variable after the run.

For a non-launching environment/hash check, call the PowerShell core directly:

```powershell
pwsh -NoProfile -File .\scripts\Start-CoopBattleTestClient.ps1 `
  -RunId M2B-validate-only `
  -ServerName AC_COOP `
  -ExpectedClientModuleSha256 <64-hex-sha256> `
  -ValidateOnly
```

`-ValidateOnly` does not create the run root or start Bannerlord. A live run writes:

- `commands/client-join.request.json` — token-hash-, RunId-, command-, lifetime-, module-hash-, and server-bound intent;
- `state/client-join.status.json` — strictly atomic module acknowledgement;
- `artifacts/processes/client-launch.provisional.json` — immediate PID/path/parent/launch-window ownership before fallible enrichment;
- `artifacts/processes/client-launch.json` — schema-v4 complete verified PID/path/hash/parent/start/launch-window identity and atomic ownership handoff to the aggregate runner;
- `artifacts/processes/client-launch.cleanup.json` — best-effort primary-error and exact-cleanup evidence when handoff fails before final publication;
- `work/client-launch.lock` — exclusive launcher ownership for the selected `RunId`.

Milestone 2B.2D adds these fixed dedicated-control files:

- `state/dedicated-control.ready.json` — lifecycle-event readiness for the exact run, token hash, role, process, start time, executable path, and loaded module hash;
- `commands/dedicated-bootstrap.request.json` — runner-owned fixed `ConnectionFeasibilityV1` request;
- `commands/processed/dedicated-bootstrap.request.json` — atomically claimed request;
- `state/dedicated-bootstrap.status.json` — validation/progress plus the exact seven-step terminal acknowledgement history.

The module status distinguishes readiness, lobby/server wait, native join request/acceptance, network handoff, connection, failure, and safe pre-join cancellation. `coop.automation_join status` reads the in-process summary; `coop.automation_join cancel` refuses to label an already started native join as cancelled.

Current on-disk boundary: controlled transaction `m2b3a-stage-01` installed the exact clean-published Revision 17 client DLL `A363B19BFFBDA8EEDEE99EEB90E12DA0BFD508C2EA67DE70A5ACAC9DC91C0075`, client PDB `E031D36E6F3F114A171EDDE12E6DFA2B7E14BCCFBC98BD57B9BC737640595DEF`, and dedicated DLL `2E1494BCAEE1DCE440B4373BBA99A4F724B9C32519AACD486DE8F041C0CA1414` in both dedicated bins. The complete preceding 32-file client and 218-file dedicated trees remain under the run-owned backup root. Runs `m2b3a-live-r1-01` and `m2b3a-live-r2-01` promoted and reconfirmed both installed DLL identities as `ConfirmedLoadedHash`. The Revision 18 shared-lock fix changed only runner scripts and contracts, so no restaging was required. Earlier staging and backup chains remain retained as historical evidence.

The staging transaction itself established `ConfirmedPathHashOnly`. All four live attempts later established `ConfirmedLoadedHash` for the dedicated module only. Clean-revision rerun `m2b2-live-feasibility-rerun-20260831-01` used PID `123600`, exact hash `1A9723A3249582FABCF08D3778C10CF448944B928549E6D9582FA7F3C0770626`, and `ResultPolicy=Suppress`. It emitted six separate commands but did not reach native command acceptance or server visibility, so the client was not launched and its loaded hash, correlated handoff, and connection remain unverified. Do not use this as L2/L3 battle evidence. See [BATTLE_TEST_AUTOMATION_M2B2_FEASIBILITY.md](BATTLE_TEST_AUTOMATION_M2B2_FEASIBILITY.md).

### `scripts/Invoke-CoopTest.ps1` Milestone 2B.1 controls

`Feasibility` requires a fresh `RunId`, exact installed client/dedicated hashes, Steam, no pre-existing Bannerlord/dedicated/crash-reporter process, and an unowned requested UDP port. It enables fail-closed `Suppress`, launches the exact dedicated role, requires its loaded hash and structured lifecycle acknowledgement, publishes the fixed `ConnectionFeasibilityV1` request, and requires all seven native-state acknowledgements before checking UDP ownership and launching the client through `-UseExistingRunContract`. Redirected standard input is not used for bootstrap commands; stdout/stderr and exact PID-native logs remain supplementary artifacts. This command is connectivity evidence only, never L2/L3 battle evidence.

The first live attempt (`m2b2-live-feasibility-20260831-01`) reached exact dedicated-module acknowledgement but emitted all six bootstrap commands as one concatenated console line. No UDP listener appeared, no client or campaign was launched, and no cooperative mission began. The runner then exceeded its intended bound while repeatedly querying process ancestry. `Inspect` and `Recover -ApplyRecovery` found exactly the recorded dedicated identity and stopped it gracefully without a forced termination; ports `7210` and `7777` were free afterward and the protected global result hash remained unchanged.

The corrected runner obtains six explicit commands from `scripts/CoopAutomationRunner.Core.ps1`. Descendant registration now takes one CIM process snapshot with a 10-second operation timeout, traverses that snapshot in memory with cycle and duplicate protection, caps discovery at 256 descendants, and caps registration at 30 seconds. A discovery failure is recorded as `RunnerInternalError`, but exact root cleanup still runs. `artifacts/processes/runtime-process-tree-snapshot.json` preserves the bounded discovery evidence.

`Tests/CoopAutomationRunner.ContractTests` exercises the exact six-command sequence in Windows PowerShell 5.1 and PowerShell 7, alternate map/game values, nested and unrelated process branches, cycles, duplicate PIDs, empty input, and the descendant cap. Run `m2b2-fix-final-contracts-20260831-01` passed the complete 22/22 inventory. Compile-only run `m2b2-fix-compile-only-20260831-01` passed with installed module inventories unchanged. The client PE hash differed because of dirty-tree debug metadata, but ILSpy decompilation produced identical IL for that output and the staged clean client DLL. No production game hot path was changed.

Clean committed rerun `m2b2-live-feasibility-rerun-20260831-01` confirmed the discrete commands and completed one 316-process descendant snapshot in 808 ms, but timed out waiting for UDP port `7210`. Native log timing proves the first command was written at `10:04:23.414`, before engine initialization completed, login began at `10:04:25.094`, login succeeded at `10:04:25.525`, and the first alive response arrived at `10:04:27.377`. `ModuleReady` is written from `OnSubModuleLoad` and must no longer be treated as native console readiness. Require a distinct authoritative readiness acknowledgement and per-command acceptance/readback; do not add a fixed sleep.

The run-specific feasibility report preserved the correct `Timeout`, while the final manifest incorrectly became `RunnerInternalError` because `Process.WaitForExit(int)` leaked a Boolean into the aggregate PowerShell result pipeline. Milestone 2B.2C suppresses both Boolean-returning waits, rejects zero/multiple/incomplete aggregate results, normalizes Windows PowerShell ordered dictionaries, and records `PrimaryOutcome` separately from a legitimately superseding terminal result. It introduced exact-PID collection of `rgl_log_<PID>.txt`, `rgl_log_errors_<PID>.txt`, and `watchdog_log_<PID>.txt` from `C:\ProgramData\Mount and Blade II Bannerlord\logs`. Revision 12 keeps the first two required but records a missing server-PID watchdog log as optional `NotProduced`, because the first dedicated-control live run proved that this exact dedicated profile may not create it.

The Milestone 2B.2C source redirected and continuously drained dedicated stdout/stderr. After loaded-hash confirmation it attempted to require the exact native `InitialListedGameServerState.OnActivate` ready message, then exact option/start-game/scene readbacks before beginning the UDP deadline. Synthetic capture contracts passed under Windows PowerShell 5.1 and PowerShell 7, and final full run `m2b2c-full-contracts-20260831-03` passed 22/22. Clean live evidence later proved that those synthetic pipes do not model the exact starter's native-console behavior. Fixed startup sleeps remain forbidden, and redirected standard handles are now supplementary rather than authoritative.

Clean live run `m2b2c-live-feasibility-20260831-01` from pushed revision `e62f536` successfully created dedicated PID `113376`, but its immediate `Get-Process.Path` was null. `Get-CoopProcessIdentity` passed the null path to `Get-FileHash -LiteralPath`, so the run became `AssertionFailed` before provisional ownership, stdout/stderr capture, or the process-start event. The role later published exact `ModuleReady`, proving the launch and loaded module were valid. The empty generated cleanup inventory did not contain the still-live starter/Watchdog; exact manual recovery validated their identity/parent chain, gracefully stopped the starter, forcibly stopped only Watchdog, and left all ports, installed hashes, and the protected result unchanged. Treat this as `RunnerInternalError`, never a product assertion or battle failure.

The post-live aggregate correction now records a provisional launch identity before any path/start/hash enrichment. Bounded identity resolution accepts a validated `Win32_Process.ExecutablePath` fallback when `Process.Path` is null, requires the exact requested path and launch-time/parent evidence, promotes the inventory entry in place, and classifies enrichment failure as `RunnerInternalError` while exact cleanup still runs. Focused tests passed in Windows PowerShell 5.1 and PowerShell 7, final run `m2b2c-r10-contracts-20260831-02` passed 22/22, and final run `m2b2c-r10-compile-20260831-02` built both modules with installed inventories unchanged and no product process launch.

`Inspect` renders an existing run without mutation. `Recover` also remains read-only unless `-ApplyRecovery` is supplied; the apply form acquires the abandoned run lock and revalidates each recorded PID, executable path, and start time immediately before stopping it. It does not delete the run root.

The current `0.3.2` binaries include the game-side runtime foundation and remain bound to clean pushed revision `12abf36` by the Milestone 2B.2A staging record. Milestone 2B.2C changes no game-side source, so restaging was not required. Aggregate correction `8f68d43` and client-launcher handoff correction `711f2ca` are published. The client launcher records provisional ownership immediately after `Process.Start`, performs bounded exact path/start/parent enrichment, publishes the final artifact as the ownership handoff, and cleans the exact client on every earlier exception. Focused cross-PowerShell tests, `m2b2c-client-handoff-contracts-20260831-01` (22/22), and `m2b2c-client-handoff-compile-20260831-01` passed without product launch or installed-inventory change.

Clean run `m2b2c-client-handoff-live-20260831-01` started from exact local/remote revision `711f2ca`. Dedicated PID `153416` was provisionally owned and exactly promoted; the loaded module published the expected hash and remained active through TaleWorlds login/heartbeat traffic. The run correctly timed out before the first command because redirected `stdout.txt` and `stderr.txt` stayed empty. Exact PID-native logs were retained, but they did not contain the .NET `Console.WriteLine` readiness marker. Cleanup used graceful close without a forced stop, left no owned process or required port, released the runner lock, and preserved installed hashes plus the protected result. The client was never launched. This established the requirement for a separately approved run-scoped dedicated readiness/request/acknowledgement channel before another live attempt.

Milestone 2B.2D implements that channel in source. `CoopAutomationDedicatedControlBridge` binds the public `InitialListedGameServerState.OnActivated` event through reflection, performs bounded request polling only for a validated enabled profile, invokes `GameNetwork.HandleConsoleCommand` from `SubModule.OnApplicationTick`, and verifies the native option/map/listed-server state. Published-revision run `m2b2d-prestage-contracts-20260901-01` passed 22/22; `m2b2d-prestage-compile-20260901-01` built both modules and proved all installed inventories unchanged. `m2b2d-stage-20260901-01` then staged the exact dedicated output SHA-256 `BD328AAC4F2A64C28D3EDCE28BCE3D72FF164BDAF817D9460B302ED538702A78` in both bins, retained the exact prior tree, and preserved the client plus protected result. Post-stage doctor run `m2b2d-poststage-doctor-20260901-01` reports `InstalledDedicatedHashDiffersFromRepositoryOutput` only because the ignored repository output was intentionally not synchronized, plus the expected `RuntimeVersionCombinationNotYetVerified`. A live `Feasibility` run must therefore pass both installed hashes explicitly.

Clean run `m2b2d-live-feasibility-20260901-01` passed the dedicated control boundary: exact loaded dedicated hash, lifecycle readiness, all seven acknowledgements, native `start_game`, `IsPlaying=true`, selected map/game type, and UDP ownership. It launched the real client, which later published the selected loaded hash and `WaitingForLobby`. The aggregate imported `client-launch.json` incorrectly: PowerShell had already deserialized `EntryStartUtc` into a UTC `System.DateTime`, but `[string]` removed the zone and a second `.ToUniversalTime()` shifted it by the local offset. Never stringify a deserialized timestamp before normalization; call `ConvertTo-CoopUtcDateTime` on the original value.

The corrected launcher publishes schema-v4 `client-launch.json` with a complete verified process identity. The aggregate validates and records that identity before live revalidation, preserving exact cleanup authority if a later step fails. Focused contracts cover string/`DateTime` UTC values, shifted-time rejection, parent and launch-operation retention, and optional watchdog evidence in both supported PowerShell versions. Canonical short-root run `m2d-c-01` passed 22/22. The earlier long-root attempt failed before one long-named siege executable started because the generated Windows path was too long; use concise run IDs for contract runs until contract-build path shortening is separately implemented.

Clean rerun `m2d-live-r2-01` passed the complete dedicated bootstrap, owned UDP endpoint, schema-v4 client identity import, exact loaded hashes, unchanged protected result, and graceful automatic cleanup. The client remained at `WaitingForLobby` and expired. The native client log nevertheless recorded `NetworkMain Initialized` and multiplayer-lobby activation. ILSpy then proved that `TaleWorlds.MountAndBlade.NetworkMain` is defined in `TaleWorlds.MountAndBlade.dll`, while `CoopLobbyAutomationDriver` searched only `TaleWorlds.MountAndBlade.Multiplayer.dll`; `Assembly.GetType` does not search referenced assemblies. The driver now binds the exact defining assembly and reports missing assembly, type, property, and null-client states separately. Focused contracts reject the historical wrong-assembly lookup, full run `m2d-r13-c1` passed 22/22, and compile-only output root `networkmain-resolver-20260901` produced client SHA-256 `2437D2386E306C12154553D641B477E123A247938C9C2F944F870BB36F5D6887` with zero errors while leaving installed client/dedicated hashes unchanged. This is source/contract evidence only until the corrected client is staged and the live connection gate is repeated.

Published-revision build `m2d-r13-pub-b1` produced fresh client SHA-256 `1C500501CE25D4A520782F61B338F9D8D0A4C591A4748E80991A521B63379250`. It was not byte-identical to `2437...6887`, but low-level comparison found equal size and 620/620 identical ILSpy-decompiled C# files; only generated `HintPath` build-root/PDB metadata differed. Use the fresh published artifact for an exact build-to-stage evidence chain instead of assuming deterministic managed binaries. Transaction `m2d-client-stage-r2` retained the complete previous 32-file client tree, installed the prepared tree, changed only the DLL/PDB pair, and preserved the dedicated trees plus protected result.

Live run `m2d-live-r3-01` loaded exact client hash `1C500...79250`, passed the complete dedicated bootstrap, resolved `NetworkMain.GameClient`, and reached `WaitingForLobby` with `LobbyState=Idle`. The stock client remained on `Not Logged In`, so a running Steam process is necessary but not sufficient for native lobby readiness. Installed-runtime ILSpy shows that stock `MPAuthenticationVM.ExecuteLogin()` calls public `LobbyState.TryLogin()`, which performs the platform privilege checks and creates the native login provider. Revision 13 source now invokes that exact path at most once on the main application tick, only under the complete default-off profile and exact active-state/client/idle gates, and reports explicit task/outcome evidence without UI automation, credentials, bypasses, or retries.

When a client join wait fails, the runner now attaches the terminal `state/client-join.status.json` object to the exception and falls back to a run/token-validated final status read during cleanup before writing `feasibility.json`. It also inventories exact client-PID native logs separately from the dedicated inventory on every outcome. Focused runner contracts passed under Windows PowerShell 5.1 and PowerShell 7; final canonical run `m2e-contracts-20260901-03` passed 22/22 after the last test update.

After commit and push, clean revision `6ed40e8` passed 22/22 contracts in `m2e-pub-contracts-r1`. Compile-only run `m2e-pub-compile-r1` then built both product projects without changing installed inventories or launching Bannerlord. Its selected client DLL SHA-256 is `8089FC9FF0DB230AC358D4B5DDE611B73FEEBA16E6B7BFF3EB3126866E7C1FBB`, and its PDB SHA-256 is `90CE68CC0C9BF48881C0215C4AB60469EC951A331B95D3F646DD075D293A10F5`. The builds retained the existing warning baseline (77 client, 49 dedicated), reported zero errors, and emitted no diagnostic against the changed automation source files.

Transaction `m2e-client-stage-r1` installed exactly that DLL/PDB pair by moving the complete prior 32-file client tree into its run-owned backup and moving the validated complete prepared tree into the game module path. Postflight matched installed and backup fingerprints, kept both dedicated DLLs at `BD328...02A78`, preserved the protected result, and found no product process or port owner. Steam was not running during that staging postflight, so launcher `ValidateOnly` was deferred at that point.

Clean bounded live run `m2e-live-r1-01` later supplied the missing loaded-runtime and authentication evidence. It loaded exact client hash `8089...C1FBB` and dedicated hash `BD328...02A78`, passed the complete dedicated bootstrap, confirmed native `start_game` and UDP `7210`, invoked one native `LobbyState.TryLogin()` task, and reached `AtLobby` with `PlatformLoginOutcome=Succeeded`. It then received 52 successful custom-server-list responses, but no entry passed every active request selector; no `RequestJoinCustomGame(...)` call or network handoff followed. The retained artifacts do not include list-entry fields, so this is not proof that exact server name/port was absent. This selection boundary precedes all battle types.

The terminal `RequestExpired` message from that run says expiry occurred before platform login or join was started. The preserved schema-3 status proves login was attempted and succeeded, so the wording is a reporting defect and must not be used as the root-cause classification. The run correctly remained non-pass, gracefully cleaned both exact processes without force, left ports free, preserved installed hashes and protected `battle_result.json`, and automatically captured separate exact-PID native logs. Do not extend the timeout or change battle adapters to address this result.

Lowest-level inspection found that the aggregate runner had supplied scene `Map` value `mp_tdm_map_001` as the optional request `UniqueMapId`. Installed `1.4.8` sends a separate serialized `UniqueSceneId`, or null, for that lobby field; the exact selector therefore could reject the correct server. Published correction `e55f1bd` omits the unavailable optional filter and retains exact run-unique name, port, game type, singular-match behavior, and owned-host validation. Focused contracts passed, and non-runtime canonical run `m2e1-c1` passed 22/22 without building or launching the product or changing installed modules.

Clean corrected-selection run `m2e1-live-r1-01` used exact clean revision `9c3930b`, installed client hash `8089...C1FBB`, and dedicated hash `BD328...02A78`. It selected `AC_COOP_m2e1-live-r1-01`, completed native join acceptance, invoked actual `GameNetwork.StartMultiplayerOnClient(...)`, rewrote the same-machine address to `127.0.0.1`, entered `InCustomGame`, logged `Join game successful`, received `CreatePlayer`, and visibly displayed `Awaiting Server`. The formal status remained non-terminal `JoinAccepted`, so the runner returned `Timeout` after its 420-second bound. Cleanup gracefully stopped both exact processes, left ports free, retained PID-native logs, and preserved the installed hashes plus protected result.

Do not extend the timeout or modify battle adapters for that historical result. Installed-runtime IL inspection proves `LobbyGameStateCustomGameClient.StartMultiplayer()` is parameterless and calls `GameNetwork.StartMultiplayerOnClient(string,int,int,int)`. The old reflection patch expected an absent four-argument lobby method and was the only handoff notifier. Published correction `d1af692` makes the actual GameNetwork patch notify after the final address rewrite; `3fdcda3` carries the last validated non-terminal status into a timeout report without changing the outcome. Focused tests passed, canonical run `m2e1-handoff-fix-contracts-20260901-01` passed 22/22, and clean-published run `m2e1-handoff-pub-compile-20260901-01` from `a7bd528` produced selected client DLL `7CC2D759806D2F02D8BEBA15BCBC01EF61DDE4975004728F3D7E6C8332977E97` plus PDB `92D3135A10D05B663169F24D4BC18BB948497BDFCF09C50350344EB23BF7ABAE`; the dedicated output remained `BD328...02A78`. Transaction `m2e1-handoff-stage-r1` installed only the clean DLL/PDB pair and retained the complete previous client tree. Clean run `m2e1-handoff-live-r1-01` then loaded those exact identities, observed `NetworkHandoff`, reached terminal `Connected`, returned `Pass`, captured native join and server `CreatePlayer` evidence, gracefully stopped both exact roles without force, left ports free, and preserved the protected result. Do not claim a campaign, mission, L2, or L3 result from this connection-only run.

Milestone 2B.3A implements that battle-type-independent runner-safety boundary in source and contracts. Dedicated/client role status now carries heartbeat, progress, state-entry/revision, monotonic age, authoritative-source, structured-error, and capability evidence; the runner distinguishes `NoHeartbeat` from `NoProgress`. Canonical shared-resource locks cover the bridge root, both installations, machine profile, and requested/default UDP ports. Aggregate `Ctrl+C` and exact-run `Cancel` are contract-tested through a real Windows console control event and explicit token-bound cancellation. `Recover` is preview-only by default, refuses active-lock/PID-reuse cases, revalidates exact ownership before action, verifies lock release, and never deletes the run root. Owned helper correlation uses allowlisted exact paths plus process ancestry or an exact command-line PID, and publishes structured `FatalAutomationFailure`, `crash.json`, or `hang.json` evidence.

Focused protocol, runtime, join, and runner contracts passed; the runner suite passed under Windows PowerShell 5.1 and PowerShell 7.6.4. Final aggregate run `m2b3a-final-c-01` passed the complete 22/22 inventory with protocol 1.1 and verified runner-lock release. Final compile-only run `m2b3a-final-b-01` built both modules below its run root, launched no product process, proved the installed module inventories unchanged, and verified runner-lock release. Its dirty-tree DLL hashes are diagnostic evidence only and are not staging candidates. The first applied recovery probe against a completed run exposed an empty-collection `StrictMode` defect before `recovery.json` publication; the source was corrected, and the repeated apply produced schema `coop-runtime-recovery-v2`, outcome `Recovered`, zero process actions, verified lock release, and `DeletedRunRoot=false`. Clean publication, a fresh clean compile, controlled staging, and a live failure-oriented verification remain separate gates; no game process or installed module was changed by this source/contract phase. See [BATTLE_TEST_AUTOMATION_M2B3_SAFETY_CLOSURE.md](BATTLE_TEST_AUTOMATION_M2B3_SAFETY_CLOSURE.md).

Clean-published runs `m2b3a-pub-c-01` and `m2b3a-pub-b-01` used exact local/upstream revision `5d6a6c6`, passed 22/22, built client `A363B19B...C91C0075` plus PDB `E031D36E...40595DEF` and dedicated `2E1494BC...C0CA1414`, launched no product process, and preserved installed inventories. Controlled transaction `m2b3a-stage-01` retained complete 32-file client and 218-file dedicated pre-images, changed only the client DLL/PDB and two dedicated DLLs, preserved legacy/protected state, and required no rollback. Its first apply command was rejected by the PowerShell parser before execution; direct revalidation proved state still `Prepared`, no backup existed, and installed hashes were unchanged before the corrected transaction ran.

Post-stage doctor `m2b3a-poststage-doctor-01` reported only the expected stale ignored-output hash differences and unverified runtime combination; `m2b3a-poststage-client-validate-01` accepted the exact client hash/version and live Steam session without product launch. Clean run `m2b3a-live-r1-01` loaded the selected identities, published live dedicated/client schema-2 heartbeat and progress, completed all seven native bootstrap acknowledgements, native login, exact server selection, and terminal `Connected`, then gracefully stopped both exact roles without force. Ports and protected result were unchanged, no owned process remained, and neither `crash.json` nor `hang.json` existed.

Artifact audit prevented a false RUN-008 closure: `shared-runtime-locks.json` contained one record whose resource id was all six intended ids joined by spaces. Lowest-level reproduction in both PowerShell 5.1 and 7.6.4 showed that the inline `@('prefix:' + value, ...)` argument expression collapses to one string, while the lock primitive itself correctly handles a prebuilt array. The correction moves construction into `Get-CoopSharedRuntimeResourceIdsCore`, uses independent `String.Concat` additions, validates expected/acquired cardinality before product launch, and contract-tests each independent collision plus requested/default-port deduplication. Focused tests and dirty-source aggregate `m2b3a-lockfix-c-01` passed. Clean published aggregate `m2b3a-lockfix-pub-c-01` then passed 22/22 from exact revision `c6507e9`; no DLL changed, so restaging was not required.

Repeat run `m2b3a-live-r2-01` returned `Pass` from exact clean local/upstream revision `c6507e9`. Its shared-lock artifact contains the expected bridge root, game installation, dedicated installation, machine profile, UDP `7210`, and UDP `7777` as six distinct ids backed by six distinct lock paths. Release evidence contains the same six ids, every `ReleasedAndReacquired=true`, and no failure. The run also repeated seven bootstrap acknowledgements, native platform login, terminal `Connected`, live role health, graceful cleanup without force, zero remaining owned processes, free ports, unchanged installed hashes and protected result, six retained native log files with no fatal signal, and no `crash.json` or `hang.json`. RUN-008 and the Milestone 2B runtime-safety gate are closed. This run opened no campaign, mission, or battle and provides no L2/L3 pass evidence.

### Milestone 4 readiness and failure-path correction

The first clean local field attempt is preserved as historical failure evidence in the M4 report. Before any second native attempt, a bounded synthetic diagnostic exercised the shared failure writer and exact cleanup under PowerShell 7.6.5 and Windows PowerShell 5.1. Failure-evidence calls completed below 0.4 seconds and peak private memory stayed below 200 MiB. Cleanup of a non-responsive helper took about 17.9 seconds because the generic 15-second graceful wait was applied to support roles. The exact earlier stall and greater-than-4.6-GiB observation were not reproduced.

The corrected runner now treats exact client/dedicated `CrashUploader.exe` and system `WerFault.exe` as fatal reporters. A correlated `Watchdog.exe` remains owned and is cleaned, but does not alone classify a run as `Crash`. `RuntimeSupport` and `RuntimeFailureSupport` receive a one-second grace before exact forced termination; primary campaign/dedicated/client roles retain 15 seconds. Failure-only events bracket evidence capture and runtime cleanup. Windows PowerShell 5.1 explicitly imports the exact built-in `Microsoft.PowerShell.Utility` manifest if `Get-FileHash` is initially unavailable. These shared policies apply to Feasibility, DedicatedSpawnSmoke, and later runtime consumers.

The field readiness observer now names `TaleWorlds.MountAndBlade.ListedServer.IIntermissionState`, while retaining the native `IsNewTaskAssignable` test and one-shot command. This code remains reachable only through the explicit default-off `FieldDedicatedSpawnSmokeV1` profile.

Canonical non-runtime verification commands:

```powershell
pwsh -NoProfile -ExecutionPolicy Bypass -File .\scripts\Invoke-CoopTest.ps1 `
  -Command Contracts `
  -RunId m4b-readiness-runner-contracts-20260909-01 `
  -All

pwsh -NoProfile -ExecutionPolicy Bypass -File .\scripts\Invoke-CoopTest.ps1 `
  -Command CompileOnly `
  -RunId m4b-readiness-runner-compile-20260909-01 `
  -GameRoot 'C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord' `
  -DedicatedServerRoot 'C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Dedicated Server'
```

The first command passed the canonical 24/24 inventory. The second produced version 0.3.2 client SHA-256 `25D1234F72C0B85EED7AE4C5E4CFC0AA903FEDA2D08520446560293F58E9FB18` and dedicated SHA-256 `0F7FA25AED9C6C7F2D4B3C250D73991B26EAA29189C5703FE753CB12C0D85382`; installed before/after inventories are byte-identical with JSON SHA-256 `35D7049344D13EDCBFEAE2D3E389880AD7EBFA8464EE60AA8A8B83B96AEFBC86`. No product process ran. These dirty-working-tree outputs are verification artifacts and must not be staged as runtime binaries. See the M4 report before approving publication, clean build, controlled staging, or a native rerun.

Clean published rerun preparation used short run IDs `m4r27-c-01` and `m4r27-b-01`; the latter produced client SHA-256 `90EDDB7670CEEA5797F3D6764EBDE637D38C3EFFDC0801A0E94AC80FEF0AB528` and the same dedicated IL-bearing output SHA-256 `0F7FA25AED9C6C7F2D4B3C250D73991B26EAA29189C5703FE753CB12C0D85382`. The new transaction helper is retained only under `m4r27-stage-01` and is pinned to those artifacts, revision `c3ec15a`, and `m4r27-live-01`; it must not be repurposed. The live child cancellation occurred before `ModuleReady`, so do not debug the ListedServer readiness observer or any battle adapter from this result. The next source stage belongs to `Assert-CoopSpawnSmokeParent`: retain orphan protection, expose the rejected subcondition, and contract-test a measured parent freshness rule in both shells instead of extending an unrelated mission timeout.

That source stage is now implemented but not live-proved. `Get-CoopSpawnSmokeParentAdmissionCore` owns the deterministic fact classification; `Assert-CoopSpawnSmokeParent` owns exact live process validation and the bounded last-accepted fallback for unreadable shared snapshots. Investigate any future cancellation from `spawn-smoke-parent-rejection.json`, not from the aggregate exception alone. Do not reuse `m4r27-stage-01`: after publication, a fresh transaction must pin the new revision, exact clean outputs and a fresh RunId before any native rerun.

### Exact role-health rejection evidence (2026-09-10)

`Read-CoopJsonShared` preserves its existing parsed-value/null return contract. Its optional `-ReadEvidence ([ref]$fact)` captures one read's start/end UTC, phase, outcome, exception type and HResult. `MissingOrNotVisible` means `File.Exists` returned false; it is not proof of absence. Other outcomes are `Empty`, `JsonNull`, `NoValue`, `MalformedJson`, `AccessDenied`, `ReadFailed` and `ReadSucceeded`. Raw JSON and exception messages/objects are not copied into this new evidence.

`Assert-CoopRuntimeRoleHealth` uses a single `DecisionUtc` for the unchanged classifier and, on rejection, attaches `CoopRoleHealthFailure` using `New-CoopRoleHealthFailureEvidenceCore`. The fixed `coop-role-health-failure-v1` projection contains read facts, rejection stage/classification, expected run/role, token-match boolean, observed schema/role/state/timestamps, heartbeat/progress ages and configured deadlines. Strings are detached, capped at 256 UTF-16 units without cutting a surrogate pair, and complex values are replaced by `[UnsupportedValueType]`; the new projection is below 64 KiB of JSON. This cap applies to the projection, not the entire existing crash/hang artifact. No raw token, provider graph or native object is added. Projection failure cannot replace the primary rejection.

Both `Invoke-CoopFeasibility` and `Invoke-CoopDedicatedSpawnSmokeAttempt` keep the projection in a fresh run-local variable and pass it to the existing failure writer as `RoleHealthFailure`. In `artifacts/crashes/hang.json` or `crash.json`, this field records the rejected observation; `RoleStatuses` and top-level `Last*` remain later finalization snapshots and must not be used as the original decision input. Calls without a health rejection retain a null field. Schema/identity/capability errors still use their existing assertion-failure path; attaching evidence does not make them timeouts or add a new crash/hang publication path.

Activation is an explicitly invoked automation role-health check, with no new game diagnostic flag or per-frame logging. Each check adds a small read-metadata record; detailed bounded projection and serialization happen only after failure. No retry, cached acceptance, native read, process scan or deadline extension is added. Heartbeat age strictly greater than five seconds and progress age strictly greater than 180 seconds retain their defaults.

The focused `--failure-evidence-only --artifacts-root <absolute-private-path>` entry runs real production functions extracted from the PowerShell AST in both supported shells. It covers rejected reads followed by a healthy overwrite, detached/bounded data, both consumer catch/writer call sites, diagnostic failure preserving the primary timeout, unchanged identity/deadline rules and existing failed-collector/event-tail publication. [Exact results and runtime limits](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#27-exact-role-health-rejection-source-and-contract-correction-2026-09-10). This source/contract correction cannot recover the lost read from `m4zclive-l1-01` and is not Bannerlord runtime verification.

### Milestone 3A exact field-fixture source and contracts

`CoopAutomationFixtureRecorder` is disabled unless both `COOPSPECTATOR_TEST_AUTOMATION=1` and `COOPSPECTATOR_AUTOMATION_FIXTURE_RECORD=1` are present. A valid capture additionally requires the standard run id/root/token/expected module hash/`Suppress` contract plus:

```text
COOPSPECTATOR_AUTOMATION_FIXTURE_ID=<safe-id>
COOPSPECTATOR_AUTOMATION_SOURCE_REVISION=<full-40-or-64-hex-revision>
COOPSPECTATOR_AUTOMATION_GAME_VERSION=<observed-version>
```

Do not set these manually in a normal Steam launch. The next approved capture launcher must construct the complete environment and loaded-build identity as one transaction.

The recorder reads the exact `battle_roster.json` bytes only after the existing `File.WriteAllText` returns. Accepted run artifacts are:

```text
artifacts\fixtures\field-current\battle_roster.raw.json
artifacts\fixtures\field-current\fixture.metadata.json
state\fixture-record.status.json
```

No raw fixture is committed. The reviewed shareable derivative is stored separately under `Tests/Fixtures/Automation/field-current`; it never replaces or relabels the exact private bytes. Treat any future raw run artifact as private until its campaign/user identifiers are independently reviewed. Never normalize, reformat, or line-ending-convert the exact payload before hash verification.

Focused fixture tests preserve CRLF/spacing exactly, prove disabled-mode no-I/O, enforce immutable repeated metadata, reject all non-SCN-001 adapters, and reject corrupted bytes, length/schema mismatch, and path escape. Canonical `m3a-contracts-03` passed 23/23. Final `m3a-compile-03` compiled both projects below the run root, launched no product process, and proved installed inventories unchanged. The first compile `m3a-compile-01` is retained as diagnostic evidence: the client passed and the dedicated explicit source list exposed the missing shared-file includes; after adding exactly those two includes, the targeted server build and final full compile passed.

See [BATTLE_TEST_AUTOMATION_M3_FIELD_FIXTURE.md](BATTLE_TEST_AUTOMATION_M3_FIELD_FIXTURE.md). These checks do not prove that Bannerlord produced a real fixture.

### Milestone 3B controlled field-fixture capture

Installed-1.4.8 IL inspection establishes the exact launcher construction: `/singleplayer` from `LauncherVM.GameTypeArgument`, followed by the topology-sorted `_MODULES_` block from `LauncherModsVM.ModuleListCode`. The current singleplayer selection is reproduced without editing `LauncherData.xml`:

```text
/singleplayer _MODULES_*Native*SandBoxCore*CustomBattle*Sandbox*StoryMode*CoopSpectator*_MODULES_
```

The standalone launcher is validation-only unless it inherits the active aggregate `Record` contract:

```powershell
powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass `
  -File .\scripts\Start-CoopFieldFixtureCapture.ps1 `
  -RunId validate-only-01 `
  -FixtureId field-current `
  -ExpectedClientModuleSha256 <installed-client-sha256> `
  -SourceRevision <full-clean-revision> `
  -GameVersion v1.4.8 `
  -ValidateOnly
```

The approved live entry point is the aggregate:

```powershell
powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass `
  -File .\scripts\Invoke-CoopTest.ps1 `
  -Command Record `
  -RunId <fresh-run-id> `
  -FixtureId field-current `
  -ExpectedClientModuleSha256 <exact-staged-client-sha256> `
  -RuntimeTimeoutSeconds 1800
```

`Record` requires clean local/upstream identity, running Steam, no product process, free required ports, exact installed hash, and all shared runtime locks. It launches no dedicated or multiplayer role itself. After the campaign appears, the user loads a purpose-made save and starts one ordinary field battle containing infantry, mounted troops, and a hero/captain. A `Skipped` status remains non-terminal so another ordinary field battle may be selected in the same campaign process. The run stops after `Recorded`; full mission or battle completion is not required.

The runner validates exact payload length/SHA-256/provenance/qualification, performs exact process-tree cleanup, copies the campaign PID-correlated logs, proves the protected result unchanged, and writes a redacted reproduction descriptor. The raw payload remains private and must not be committed before independent identity/content/privacy review.

Source evidence: `m3b-contracts-01` passed 23/23; `m3b-compile-01` passed both projects with installed inventories unchanged; `m3b-dirty-block-01` returned `EnvironmentBlocked` and launched no product process. Controlled transaction `m3b-stage-01` retained a complete 32-file pre-image and installed only client DLL/PDB SHA-256 `2A1E17E4...250FFB4`; the dedicated module remained unchanged. Diagnostic run `m3b-live-capture-01` produced valid private bytes but exposed two stale aggregate literals relative to the canonical C# payload kind/boundary. Published correction `baf5c69` restores that parity and adds a cross-language guard. Corrected `m3b-fix-pub-contracts-01` passed 23/23 and `m3b-fix-pub-compile-01` passed both projects without installed mutation.

Clean run `m3b-live-capture-02` returned `Pass` from exact runner revision `baf5c69` with the explicitly pinned staged client hash. It retained 451,762 exact payload bytes with SHA-256 `ECF29661E44B64C1AEE77EC2B44E61F63926287A3A05A9BFD6DC545EC073B9C7`, two populated sides, 30 infantry stacks, 17 mounted stacks, and 4 hero/captain stacks. Status/metadata/runner hashes matched; the protected global result was unchanged; exact cleanup left no product process or UDP 7210 listener. `PrivateRawArtifact=true`, `SanitizationReviewed=false`, `IndependentOracleComplete=false`, `FullBattleCompleted=false`, and `L2OrL3PassClaimed=false` remain authoritative for that capture run. Do not commit or share the raw payload; Milestone 3C links only its reviewed derivative by hash.

### Milestone 3C reviewed shareable field fixture

The private `m3b-live-capture-02` payload and broader run root remain outside Git. Their source identity is length 451,762 and SHA-256 `ECF29661E44B64C1AEE77EC2B44E61F63926287A3A05A9BFD6DC545EC073B9C7`.

Generate a derivative only from that reviewed source into a new absent or empty temporary directory:

```powershell
pwsh.exe -NoLogo -NoProfile `
  -File .\scripts\New-CoopSanitizedFieldFixture.ps1 `
  -SourceFixtureRoot <private-field-current-root> `
  -ExpectedSourcePayloadSha256 ECF29661E44B64C1AEE77EC2B44E61F63926287A3A05A9BFD6DC545EC073B9C7 `
  -OutputRoot <new-temporary-output-root>
```

Do not use `-AllowRepositoryOutput` until the temporary output has passed independent privacy/content review. The sanitizer refuses source overwrite, nonempty output, an unsupported source hash, and repository output without that explicit switch. It emits only `battle_roster.sanitized.json` and `fixture.sanitized.metadata.json`; it does not copy `battle_roster.raw.json`, recorder metadata, saves, or logs.

The reviewed committed derivative is 259,744 bytes with SHA-256 `B47D7AF7FA057C36CA8EF759A6D597C00007158A22E3A556AC57A1299579D49D`. Windows PowerShell 5.1 and PowerShell 7 produced identical payload and metadata bytes. The three committed files are:

```text
Tests\Fixtures\Automation\field-current\battle_roster.sanitized.json
Tests\Fixtures\Automation\field-current\fixture.sanitized.metadata.json
Tests\Fixtures\Automation\field-current\fixture.oracle.json
```

`fixture.oracle.json` is authored from the independent read-only audit, not from recorder qualification. `CoopAutomationFixture.ContractTests` enforces the three-file allowlist, hashes/lengths, raw-file absence, privacy patterns, deterministic identities, 2 sides, 3 parties, 47 positive stacks, 74 units, 17 mounted, 11 ranged, 4 heroes, mission-order multiplicity, side/party references, equipment/mount coverage, production-schema deserialization, ordinary-field admission, and non-field mutation rejection.

Focused fixture contracts passed. Final canonical run `m3c-sanitized-contracts-02` passed all 23 projects after the committed encoding/oracle assertions were complete. `m3c-sanitized-compile-01` built the client and dedicated projects under the run root and proved all installed inventories unchanged. These checks launch no product process and prove no mission, multiplayer connection, battle completion, L2, or L3 behavior.

### `scripts/CreateReleasePackage.ps1`

Unless `-SkipBuild` is specified, it performs client and dedicated Release builds. It then deletes/recreates only the `dist/` directories and ZIP files selected by the active mode.

Asset-only modes:

- `-GitHubAssetsOnly`: creates the full GitHub client and host archives.
- `-NexusAssetsOnly`: requires the matching GitHub archives to exist, then derives client and HostLite Nexus archives, embeds both localized README/CHANGELOG pairs, removes BAT/PS1/PDB files, and validates retained entries by path, length, and SHA-256.
- `-ReleaseAssetsOnly`: creates the GitHub archives first and then the derived Nexus archives in one run.

`-LightOnly` remains the legacy light-package mode. The canonical artifact names, root layouts, exclusions, validation rules, and publication boundaries are documented in [RELEASE_PACKAGING.md](RELEASE_PACKAGING.md).

This script is destructive inside `dist/` and writes release packages. Verify exact targets before execution and never use it as a compile smoke test.

### `scripts/DllInventoryAudit.ps1`

Scans installed client/dedicated trees and writes a report plus CSV. It is useful for assembly availability and version drift, but it mutates repository report artifacts and its embedded historical conclusion may be stale. Plan its outputs before running it.

## Runtime logs and artifacts

### Main game logs

The module writes through `TaleWorlds.Library.Debug.Print` with prefix:

```text
[CoopSpectator] LEVEL: message
```

Common current locations from the development script:

- client: `C:\ProgramData\Mount and Blade II Bannerlord\logs\rgl_log_*.txt`;
- dedicated: `%LOCALAPPDATA%\Temp\CoopSpectatorDedicated_logs\logs\rgl_log_*.txt`.

Actual locations can change with launcher/runtime configuration. Prefer the latest non-error `rgl_log_*.txt` belonging to the process under investigation, and correlate process ID/time with the runtime bundle.

### Milestone 1 verified launch profile

The bounded `M1-20260831T013501Z-4114d2df` feasibility run on 2026-08-31 established an installed-runtime profile without building, deploying, opening a mission, or connecting a client. The canonical report is [BATTLE_TEST_AUTOMATION_M1_FEASIBILITY.md](BATTLE_TEST_AUTOMATION_M1_FEASIBILITY.md).

Verified launch facts for that named profile:

- the dedicated module loaded in `DedicatedCustomServer.Starter.exe` when launched directly with the explicit module list, port, and run-owned log directory;
- the Starter process remained the role process; `Watchdog.exe` and `conhost.exe` were owned descendants rather than a replacement dedicated child;
- the dedicated stock token-file authentication flow worked without passing token content on the command line;
- omitting the startup configuration and `start_game` allowed module/authentication feasibility to be tested without opening a mission, but port `7210` did not become a listening game port;
- direct multiplayer client launch exited before module load when Steam was unavailable and succeeded after Steam was running in the same interactive session;
- the client shader-cache helper and UI automation were not used;
- both roles closed gracefully by exact PID/path/start-time ownership and required no forced termination.

For that M1 run, the loaded modules were installed version `0.3.1`, while the repository outputs were `0.3.2` with different hashes. Those commands are therefore diagnostic evidence for that historical installed profile only. The developer separately reports that `0.3.2` was released after stable manual battle runs; the M1 mismatch limits only what that specific automated probe proves and does not classify `0.3.2` as unstable. The later `m2b-install-20260831-01` operation first closed the `0.3.2` on-disk staging gate, and `m2b2-stage-20260831-02` subsequently replaced it with the clean committed Milestone 2B.1 runtime-safety build. The normal-lobby control path is still not Bannerlord-runtime-verified. L2/L3 still require role-confirmed loaded hashes, result isolation, and a successful connection-only rerun.

### Battle bridge/diagnostic folder

Usually:

```text
%USERPROFILE%\Documents\Mount and Blade II Bannerlord\CoopSpectator
```

Important artifacts:

- `battle_roster.json`
- `battle_result.json`
- phase/entry/selection/spawn request/status files
- `battle_agent_spawn_trace.txt`
- `battle_entry_compatibility.txt`
- `battle_runtime_bundle.txt`
- hero creation and campaign map prototype files.

The runtime bundle records process/log/crash paths and links to exact trace artifacts. Use it to correlate evidence from multiple processes.

### Shared diagnostic overrides

`CoopDebugConfig` can share possession/morale overrides through:

```text
%PROGRAMDATA%\Mount and Blade II Bannerlord\CoopSpectator\debug_overrides.txt
```

This file affects runtime diagnostics outside the repository. Record and restore its state after an approved targeted investigation.

## Diagnostic flags

### Independent functional opt-in

```text
COOPSPECTATOR_CAMPAIGN_MAP_PROTOTYPE=1
```

This enables an experimental feature, not merely logging. Keep it separate from diagnostic runs unless the prototype is the subject.

### Master diagnostic gate

Campaign-map dialogue load investigation (2026-09-26, source candidate):
`CoopCampaignMapConversationTableauView` snapshots
`COOPSPECTATOR_VERBOSE_DIAGNOSTICS` when opening each visual attempt. When true,
it logs fixed load-stage names with elapsed milliseconds (scene read, atmosphere,
actors, tableau target attachment, first readiness check and readiness completion).
The 2026-09-27 candidate removes full-scene preload and scene-readiness calls
from the terrain-disabled dialogue scene; map readiness remains unchanged.
That experiment reproduced shader errors in dialogue-terrain-r1-20260927.
The off-screen TableauView candidate also reproduced both shader errors in
dialogue-texture-r1-20260927; cleanup completed. The next narrow source candidate
removes Scene.CheckResources from the terrain-disabled dialogue scene, leaving
native texture drawing plus bounded view/actor readiness. In dialogue-request-r1,
three actors/background rendered without observed shader errors but View=False
removed the target at 15 seconds. The new source replaces this world-view flag
with owned-target configuration and loaded texture draw submission, retaining
all actor resource checks and the deadline. This is operational readiness, not
pixel or 1:1 acceptance. cmt-b18 visibly drew actors then timed out with
TargetConfigured=False; cmt-b19 records the already-successful synchronous
configuration and uses registration epochs for optional callbacks. Both builds
and all 24 cmt-c17 contracts passed. dialogue-configured-r1-20260927 reached
readiness in 63/50 ms, retained both scenes beyond 50 seconds and closed to map;
visual framing/appearance parity remains open. All owned roles exited and seven
configs were restored; see the canonical cmt-b19 result in the resume document.
cmt-b20 subsequently corrected physical viewport sizing and passed repeated
48/49 ms native readiness with retention beyond one minute; face/animation/HUD
parity remains open. Its exact-owned processes/configurations were cleaned up.
See the cmt-b20 native viewport result in the same resume document.

cmt-b22 uses bounded immediate face preparation for the three owned actors.
Both builds/all 24 cmt-c20 projects passed; native first/repeated readiness 42/51 ms,
face scar/age details, retention, read-only answers and both closes passed in
`artifacts/runtime/dialogue-face-r1-20260927`. All eleven owned identities exited;
seven configs match, no new configs/product processes, original Steam preserved.
Installed candidate/test saves remain. Native logs are not error-free; distinguish
absence of X3129/X4008 from FMOD/guarded intermission/optional assembly warnings.
No full 1:1 or battle-regression acceptance follows from this bounded run.

Body-pose candidate cmt-b25 (protocol 22/bridge 18) compiled both roles with
installed inventories unchanged. All 24 cmt-c23 projects passed, including 719
pose assertions. cmt-c21 found an uncaught corrupt-input InvalidDataException;
cmt-c22 found an overbroad source assertion, both corrected before final runs.
Explicit staging retained five module/seven config preimages in
`artifacts/runtime/dialogue-pose-r1-20260927`. Native transport/first dialogue/text
update/close passed, but smoothness FAILED (user-observed jerking actors). All
twelve owned identities exited, seven configs match, no new config/product
processes, Steam preserved, and all five cmt-b22 module preimages restored.
Repeat dialogue was not completed. Only explicit verbose mode records the first applied pose per
dialogue revision, using admitted managed values with no extra native queries.
Target callback errors defer to the owning tick.
Rate-steering correction: cmt-c24/cmt-b26 failed before compilation because the
sandbox denied NuGet.Config reads. Permission-reviewed cmt-c25 passed all 24
projects (4,331 pose/playback assertions) and cmt-b27 built both roles with installed
inventories unchanged. Fresh dialogue-smooth-r1-20260927 loaded cmt-b27 in all three
roles. The user confirmed smooth first-dialogue body motion; first/repeated readiness
46/53 ms, retention, read-only/text update/both closes passed. Seven configs match,
all twelve owned identities are gone, no new configs/product processes, original
Steam/test saves preserved. Independent postflight 08:40:39 UTC confirms all five
installed cmt-b27 files; no rollback. Protocol 22/bridge 18 unchanged. Full parity
and battle regression are not claimed; see the canonical cmt-b27 native result.
A failure adds only cached target configuration/submission booleans and an at-most-three-bit
actor resource mask. No actor identity, dialogue content, extra native scan,
per-frame log, timer extension or forced shader recompilation is added. Default
normal execution emits none of these diagnostics. Native scene/resource calls
remain runtime-sensitive and may block outside the managed readiness deadline.
Enable the environment variable only for an explicitly scoped child process and
retain the launch/config audit; do not persist it globally. Current motivation
and evidence are in [the cmt-b7 report](CAMPAIGN_MAP_RESUME_2026-09-26.md#cmt-b7-native-dialogue-failure-and-restoration).

Most verbose probes require:

```text
COOPSPECTATOR_VERBOSE_DIAGNOSTICS=1
```

Then enable only the targeted second-level flag:

| Flag | Area |
|---|---|
| `COOP_DEBUG_TEXTS` | debug UI text |
| `COOP_DEBUG_DEDICATED_STDIO` | dedicated standard-output diagnostics |
| `COOPSPECTATOR_OOB_DIAGNOSTICS` | order-of-battle counts/formations |
| `COOPSPECTATOR_FIELD_BOUNDARY_DIAGNOSTICS` | field deployment boundary geometry |
| `COOPSPECTATOR_VILLAGE_BOUNDARY_DIAGNOSTICS` | village boundary geometry |
| `COOPSPECTATOR_POSSESSION_DIAGNOSTICS` | controlled agent/corpse/possession |
| `COOPSPECTATOR_MORALE_DIAGNOSTICS` | siege morale/panic/retreat |
| `COOPSPECTATOR_NAVAL_MORALE_TRACE` or the line `naval_morale=1` in the shared override file | fleet battle crew morale: a line per ship every 5 s and a line per casualty; needs no verbose mode |
| `COOPSPECTATOR_NAVAL_HELM_TRACE` or the line `naval_helm=1` in the shared override file | fleet battle helm: `CoopOpenSea: helm trace (server), battle start.` per ship (helm object id, pilot, formation captain, picked captain), then every 2 s `helm trace (server).` (is the player allowed, named refusal) and `helm trace (client).` (every condition of the original use-key offer: disabled flags, user, replaceable, reach, height, the helmsman's offset from the helm point, the server-sent permission) for the ship the player's fighter belongs to. The same switch adds `CoopOpenSea: use key trace (client).`, one line per press of the F key (at most 40 a mission): every condition the original use-key step checks before it sends the use request, the screen's layers with their hold on the keyboard, and the last vacancy answer the game's own focus step got (`GameVacancyCalls`, `GameVacancyObject`, `GameVacancyStock`, `GameVacancy`) |
| `COOPSPECTATOR_WEATHER_TRACE` or the line `weather=1` in the shared override file | campaign process only, once per mission as soon as it runs: `BattleDetector: weather trace, battle scene. Network=` with the rain, snow, fog, indoor flag and hour the battle scene reports (the STOCK scene only in a battle the campaign opens itself, with no co-op server started; `Network=True` is the co-op network scene), the campaign hour and night flag, the map weather event, and the same fields of the mission record; needs no verbose mode |
| `COOPSPECTATOR_NAVAL_WAVES_TRACE` or the line `naval_waves=1` in the shared override file | Diagnostics of the sea's waves, read only. Every 5 s the server writes `CoopServerSeaWaves: trace.` with the sea under one ship of each side (centre, bow, stern, left, right), the hull height, pitch and roll, and both sides write `CoopSeaWaveProbe: sample.` five times a second for the first five minutes (sea strength, wind, `WaveClock`, the water level at three fixed points; on the server also the sea's clock, its offset to the host's and the wave step's cost in ms). Two logs of one battle matched by their clock times show whether the seas are equal and in step |
| `COOPSPECTATOR_FLAT_SEA` or the line `flat_sea=1` in the shared override file | Turns the dedicated server's waves OFF. They are on by default in every sea mission (`DedicatedServer/CoopServerSeaWaves.cs`): the server's `Rgl.dll` leaves `create_water_renderer` empty, so the mod builds the engine's water renderer by hand once per process, attaches it to each sea mission's scene and computes its waves every tick on the clock the host's client reports (`CoopOpenSeaWaveClock`, every 2 s from every client). It writes into engine memory and runs only against the `Rgl.dll` build named by the hash in the file; on another build the sea stays flat and the log says `CoopServerSeaWaves: waves not started.` with the reason. Lines without any switch: `CoopServerSeaWaves: creating or reusing / constructed / attached / first wave simulation done / wave step done / the sea's clock jumps to the client's / detached`. Use the switch if the waves ever crash a server |
| `COOPSPECTATOR_WAVE_CLOCK_FOLLOW` or the line `wave_clock_follow=1` in the shared override file of the server's machine | TEST switch of the dedicated server, sea missions. Normally the server's sea follows the host's wave clock and the server tells its sea clock (`CoopOpenSeaSeaClock`, every 2 s) to every other player, whose client moves its waves to it (`Mission/CoopClientSeaClock.cs`). With the switch the server follows nobody and tells the host too, so one machine exercises the second player's path. Server lines: no `CoopServerSeaWaves: the sea's clock jumps to the client's`, probe `ClockReports=0` |
| `COOPSPECTATOR_WAVE_CLOCK_OWN` or the line `wave_clock_own=1` in the shared override file | Game client, sea missions: keeps the game's own wave clock. Without it a client that receives the server's sea clock rewrites the four displacement bytes of one `lea` in its wave step (`TaleWorlds.Native.dll`, in memory only) so that the step reads a timer table of the mod: the tactical timer plus a shift that follows the server (jump on the first message or a gap over 2 s, else 0.1 s/s; `Infrastructure/CoopSeaClockFollow.cs`). Runs only against the library build named by the hash in the file, otherwise the player gets one notice; the bytes are put back when the sea mission goes away. Client lines `CoopClientSeaClock: the wave step reads the mod's clock / the wave clock jumps to the server's / the server's sea clock is not followed / reads the engine's clock again`; with `naval_waves=1` the probe's client lines carry `ClockRedirected ShiftedClock ClockShift ClockTarget ServerClocks ClockJumps` |
| `COOPSPECTATOR_SEA_FLOOR_RAYS` or the line `sea_floor_rays=1` in the shared override file | Dedicated server, sea missions: turns `DedicatedServer/CoopSeaFloorGuard.cs` OFF. By default, at the start of every sea mission the guard adds the body flag `DoNotCollideWithRaycast` to each level physics sheet that lies five metres or more under the water and is stretched more than fifty times horizontally (`Infrastructure/CoopSeaFloorRule.cs`; in `battle_terrain_coastal_04` that is the `editor_plane` sea floor, scale 6000, 101 m deep). Reason: the engine anchors a fighter's formation place on a ship's navigation mesh to the object its ground query (`CommonCollisionExcludeFlagsForAgent`) hits and converts with the transpose of that object's frame, so a stretch of k moves the place k squared times away; with the sea floor as anchor the place lands tens of millions of kilometres off and the next terrain height query kills the server in `PhysXCommon_64.dll` (crash of 2026-12-26). Physical collisions are untouched. The server log says what was done: `CoopSeaFloorGuard: sea floor hidden from fighters' ground queries. ... GroundBefore= GroundAfter=`, one line per stretched object left alone, and an error line if the flag did not hide the sheet (it is then taken off again). |
| `COOPSPECTATOR_COMBAT_MODEL_DIAGNOSTICS` | cooperative combat model |
| `COOPSPECTATOR_HIDEOUT_BOSS_CHOREOGRAPHY_DIAGNOSTICS` | hideout boss choreography |
| `COOPSPECTATOR_SIEGE_TEAM_ADD_DIAGNOSTICS` | native siege team-add boundary |
| `COOPSPECTATOR_DEDICATED_SCENE_CONTRACT_DIAGNOSTICS` | dedicated scene resolution |
| `COOPSPECTATOR_EXACT_SCENE_BOOTSTRAP_DIAGNOSTICS` | exact-scene file/catalog/bootstrap |
| `COOPSPECTATOR_BATTLE_SELECTION_NAME_DIAGNOSTICS` | selection identity/name projection |
| `COOPSPECTATOR_BATTLE_ENTRY_STATUS_DIAGNOSTICS` | entry status/readiness |
| `COOPSPECTATOR_BATTLE_MAP_CONTRACT_DIAGNOSTICS` | initializer/live mission/deployment contract |
| `COOPSPECTATOR_BATTLE_SHELL_DIAGNOSTICS` | mission loading shell |
| `COOPSPECTATOR_EXACT_ARMY_RUNTIME_DIAGNOSTICS` | exact live army scan |
| `COOPSPECTATOR_EXACT_AGENT_CONTRACT_DIAGNOSTICS` | per-entry transfer trace/bundle |
| `COOPSPECTATOR_EXACT_CREATE_AGENT_PAYLOAD_DIAGNOSTICS` | experimental payload profile sweep |
| `COOPSPECTATOR_EXACT_SIEGE_SYNC_DIAGNOSTICS` | siege mission-object synchronization |
| `COOPSPECTATOR_EXACT_CREATE_AGENT_DIAGNOSTICS` | high-volume create-agent corridor |
| `COOPSPECTATOR_AI_WIELD_DIAGNOSTICS` | live AI weapon-wield state |

Other source-local flags also exist for AI hold, captain perks, and hideout mannequin isolation. Search the exact use site before enabling them; some may be gated differently or alter isolation behavior.

### Temporary standalone scene-loading observation

`COOPSPECTATOR_MISSION_SCENE_LOADING_DIAGNOSTICS=1` additionally requires
`COOPSPECTATOR_VERBOSE_DIAGNOSTICS=1`. Scope both to the exact test multiplayer
child; do not persist them globally. The owned standalone dialogue scene is
sampled at approximately 0/2/10 seconds (three samples per attempt, twelve per
process); no host/battle scene or forced resource preparation is touched. Native
getter calls remain runtime-sensitive and this probe is not a readiness fix.
Remove after diagnosis. See [candidate and evidence](CAMPAIGN_MAP_MISSION_DIALOGUE.md#bounded-scene-loading-probe-2026-10-11-not-native-verified).

### Diagnostic discipline

- Enable one narrow probe set at a time.
- Record the process, scene, battle/scenario ID, peer count, phase, and timestamps.
- Disable it after the run.
- Do not leave per-agent, per-frame, synchronized-message, or live-agent-scan diagnostics active in normal runtime.
- Never add string formatting or full-agent iteration to a hot path outside the gate.
- If a probe touches native state, synchronized objects, agent equipment, or mission behavior collections, classify it as risky runtime code even if its stated purpose is logging.

## Low-level investigation workflow

Use source first, then descend to lower levels when the contract is unclear.

1. Reproduce with a narrow scenario and collect both client and dedicated logs.
2. Align timestamps with `battle_runtime_bundle.txt`, process IDs, result/roster files, and the exact battle ID.
3. Identify the last managed log boundary and whether the failure is managed exception, native access violation, deadlock/stall, or protocol mismatch.
4. Search current source and all affected battle types before changing anything.
5. Use `ilspycmd` against the exact installed DLL to inspect native managed contracts, overloads, field ownership, and behavior order. Record DLL hash/version and decompiled symbol names.
6. Use WinDbg for crash dumps, native stacks, exception records, loaded modules, and managed/native boundary correlation.
7. Use IDA Free only when decompiled managed code and WinDbg evidence cannot explain the native transition.
8. Convert the decision rule into a pure contract and contract test where possible.
9. Add runtime diagnostics only if the existing logs cannot distinguish hypotheses, and keep them gated.
10. Validate the fix across the scenario matrix and sequential mission/reconnect boundaries.

Do not generalize behavior discovered in one game DLL version without checking the actual runtime version.

## Smoke-test matrix after runtime changes

Select the smallest matrix proportional to the change, but any shared spawn/network/phase/result change should include:

| Dimension | Minimum cases |
|---|---|
| Process topology | one-machine host + dedicated/client, then remote second machine |
| Scenario | affected case plus field, village, siege assault, and relevant special subtype |
| Agent type | infantry, ranged, mounted where legal, hero/commander |
| Timing | initial join, battle start, reinforcement, death/respawn, battle end |
| Lifecycle | first battle, second sequential battle, abort/retry |
| Network | assigned peer ready, disconnect, reconnect/late join where supported |
| Result | casualties, wounded, hero outcome, prisoners/loot, exactly-once journal |

For siege changes additionally cover attacker/defender, empty machine selection, auto-deploy, machine destruction, ladders/gates, and AI progress.

## Build/runtime mismatch checklist

If source appears fixed but runtime behavior is unchanged:

1. Confirm the command used the intended worktree, not the script's default project root.
2. Capture source DLL output timestamp/size/hash.
3. Capture installed client module DLL timestamp/size/hash.
4. Capture installed dedicated server and dedicated client-bin DLL timestamps/size/hash.
5. Confirm both module descriptors and module IDs loaded.
6. Confirm the runtime log prints the expected assembly path/version and patch registration markers.
7. Confirm the dedicated process was restarted after deployment.
8. Check stale `CoopSpectatorMP`, alternate module copies, `dist/`, or launcher module lists.
9. Check client/dedicated reference paths and multiplayer DLL source.
10. Only then treat the mismatch as a logic failure.
