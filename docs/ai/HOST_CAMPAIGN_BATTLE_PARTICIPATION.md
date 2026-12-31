# Host Participation from the Campaign

2026-11-16: the current village test reached `empire_village_003` on the
dedicated server, transferred both side rosters and built 97 actors. The
commander request acquired the tracked main hero's order lease but remained
on the selection screen. The client was still in the allowed `UnitSelection`
stage and never received the village boundary packet. The exact 1.5.7 team
deployment plan stores its native `MatrixFrame` in `_deploymentZoneFrame`.
The shared server capture/client apply binding now resolves that field first
and accepts `_deploymentFrame` on legacy engine binaries. The same binding is
used by the field, sally-out, and siege deployment branches. Hideout and fleet
deployment have separate owners.

The Steam conversion in the current game writes the account ID to `Id2`.
Tournament opening and host authority both use that field. Authority requires
a unique live matching connection, and leaving releases the actual peer's
tournament seat. The nine land scenario adapters use the existing protected
campaign checkpoint and host join. Use a base profile for town tournaments.
Eight named land scenarios match their preserved save hashes. The village
retest, siege relief, tournament, and the other current-build campaign cycles
remain in the [battle test queue](ORDINARY_BATTLE_TEST_QUEUE.md).

2026-11-15: ordinary campaign launches now enable host participation and the
matching dedicated registration identity by default. Explicit process-local
`COOPSPECTATOR_HOST_BATTLE_PARTICIPATION=0` disables that route. Keep matching
client/server content profiles. Supported land adapters admit the valid War
Sails profile and the naval capture/duel flags now default on for eligible owned
openings. See the [ordinary launcher evidence](../../artifacts/verification/ordinary-host-entry-20261115/RESULT.md).

2026-11-14 current: clientC277BC80/dedicated99508FA3 installed. The protected naval opening admits both native port blockade events and verifies the original port and event subtype before campaign writeback. Participating shipless allies can serve on allied hulls. Both builds, 140 dedicated checks, 27 client checks, 1593 playback checks and both campaign suites passed. Verified 1542 launch identities and 71 saves. Live blockade, deployment, equipped ballista and newly admitted scenes remain pending. Two-machine verification is deferred. Full cycles0/all22 retained.
[Naval port blockade implementation and verification](../../artifacts/verification/naval-blockade-20261114/RESULT.md).

<!-- naval-cloth-v4-current-start -->
2026-11-08 historical: unchanged clientB2BF3415/server7480060F native repeat FAILED.
Sessionce7d9f32/opening699936ce passed five-ship creation, side/main-hero selection
and native helm use: hero62/object629. User confirms F switches to overhead view,
but ship movement and ship UI fail. Server142728 crashed in Decal.SetMaterial via
MissionOar.OarFoamDecal.Fill/rowing; client114596 then crashed during cleanup in
DetachmentManager.OnAgentRemoved (KeyNotFoundException). Retained dumps read in
place with exact DACs; no live attach/new dump/mod rebuild/cache/resource audit.
Both roles exited. Latest checkpointF1D3EFC4/serviceE0CC6366 is INCOMPLETE and
requires exact current-owner recovery; prior completedE498EFE/service9E3F is
superseded. Other70 saves exact at21:06:14UTC. Existing launch pins are stale.
User requested a new naval-only chat and pause of the original Goal after transfer.
Full naval cycles0; all22 cases/original gates retained. Read
[actual result](../../artifacts/runtime/host-coastal-object-phase-20261108/NATIVE_RESULT.md)
and [naval handoff](../../artifacts/runtime/host-coastal-object-phase-20261108/HANDOFF.md).
Older installed/current/live notes below are historical.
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


2026-11-07 latest: authored geometry candidate passed fresh Map startup/recovery
but first native ship creation returned null before scripts. Actual opening
3594c866/coastal07 captured1ship61crew vs4ships62crew. Native packed directory
selection bypasses loose prefabs because DsAssetPackages exists, but the required
nested_prefabs_packed.xml was absent. Both roles closed, all70 other saves exact,
owned checkpoint completed/serviceA7A9196A. Full naval passes0. Exact packed-file
correctionB468810D/221CDB26 is installed:4174-path audit/71 saves exact,1481 helper
checks pass,private301CAEAD/70TPACs unchanged. Native repeat pending. See
[current correction](../../artifacts/runtime/host-coastal-packed-prefabs-20261107/PLAN.md).

2026-11-07 source/compiled support audit: only the two exact open-sea scenes and
coastal07 have the protected network opener. River/under-bridge/raid capture is
not network implementation; blockade variants are explicitly rejected.35 unique
current-mode navigation resource names exist; actual native import unverified.
See [support evidence](../../artifacts/runtime/host-coastal-packed-prefabs-20261107/SCENARIO_SUPPORT.md).

2026-11-07 latest: dedicated package startup is fixed and passed fresh matching
Map binding onNov6; all71 saves/checkpoint unchanged, no battle opened. On resume
both roles are closed and4165 installed/preserved paths pass. The next private v3
reads exact authored sail/boarding bounds without render components; stock frame,
lateen and center equations remain unchanged (192 cases/1152 identical scalars).
Client1505D162/server9A5E5664/private301CAEAD are installed;4169-path audit and
all71 save hashes pass,1480 non-launching checks pass. GUI host123804 launched
Nov6 22:45UTC; base identity unchanged. Full naval combat/result/restore pending.
Continue [current geometry retry](../../artifacts/runtime/host-coastal-authored-geometry-20261107/PLAN.md).

2026-11-06 latest naval: installed client-package alias FAILED dedicated startup
twice before mission/CLR initialization (Rgl17788d material shader resolution).
Host112556 exited normally without saving; no battle result or new checkpoint.
Proper private server-package projection is under validation, with69 exact stock
file reproductions as evidence. Stock server packages omit render meshes: the
sail/boarding gameplay geometry requires separate authored CPU data. Prior missing
mesh diagnostics alone are not a resource-loading defect. No full naval pass;
continue [current package investigation](../../artifacts/runtime/host-coastal-ds-assets-20261106/RESULT.md).

2026-11-06 current naval: partial-ship cleanup now passes actual host/dedicated
fresh Map recovery. Owned serviceE83B35D9...,all70 others exact. One-shot diagnostic
proves missing exact hull/sail resources; native loader expects DsAssetPackages,
which the adapter lacked. The exact alias is corrected; normal C188E78B/80B994A1
installed with2758 paths/all71 saves verified, no probe methods/calls. Naval profile
1ce748bd/private v2 script bytes/base profile preserved as documented. GUI host
112556 launched; no current fleet/boarding/combat/full-cycle pass yet. Continue
[the package-path retry](../../artifacts/runtime/host-coastal-ds-assets-20261106/RESULT.md).

2026-11-06 current naval: actual exception trace identifies RopePileBaked.OnInit.
Host and fresh dedicated Map recovery passed on v1 attempt03; owned service
FB315BDC..., all70 other saves exact. Roles then closed for v2 installation.
Private rope rendering-only correction preserves stock endpoint/projectile frames
bit-for-bit across48 varied inputs with no server mesh; ordinary land routes stay
unchanged. Client D7F89B1C/server FF739923/private9B613920 installed after zero-role
checks,2684 audited paths/all71 saves unchanged. GUI host121960 is loading the
original coastal1v4 save. No fleet/boarding/combat/full-cycle pass yet. Continue
[the rope retry](../../artifacts/runtime/host-coastal-rope-20261106/RESULT.md).

2026-11-06 latest native outcome: private script compatibility removes the old
missing-member failure; first ship now fails initialization with an unresolved
NullReferenceException. Host checkpoint and fresh dedicated Map recovery pass;
no fleet/crew/boarding/combat/result pass. Both roles later closed normally; all
70 non-owned saves remain unchanged after exit. A bounded external exception
capture is prepared to identify the original throw, without guessing another
simulation suppression. See [current retry](../../artifacts/runtime/host-coastal-script-compat-20261106/RESULT.md).

2026-11-06 CURRENT naval: the previous real factory failed in SailVisual because
14 Engine APIs are absent from the dedicated runtime. Host checkpoint recovery
completed, but dedicated partial-machine cleanup looped; neither fleet nor fresh
server map recovery passed. Both roles closed. The user prioritized naval
compatibility and a repeat. The private script projection and scoped abort cleanup
pass offline validation; native fleets/real mesh bounds/boarding/full-cycle remain
pending. See [current retry](../../artifacts/runtime/host-coastal-script-compat-20261106/RESULT.md).
Earlier live-role and native-pending notes describe historical candidates.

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


2026-11-06 current naval: the loose projection exposed a native startup path
limit. The preserved dump contains the exact failed requested/converted filename
and working directory: raw relative spelling263, normalized231. A legacy-manifest
probe reproduces open failure while modern PowerShell does not. The native XML
loader continues with size-1 and writes to address-1 before any managed module.
The installed correction uses CoopNavalResources and rejects raw native XML paths
of260 or more before preparation commit/reuse. All1275 definitions/45 folders and
authored subtrees remain; base identity unchanged. Both builds/focused contracts,
compiled checks and full source projection pass; native retry/full aftermath is
pending in [the current run](../../artifacts/runtime/host-coastal-path-20261106/RESULT.md).
Previous long-ID resources and DLLs are preserved exactly outside the active path.


## Ordinary naval opening capture

2026-11-05 current: the prefab-guard attempt stopped before any ship creation at
check-prefab:Attacker:0. ShipVisual registration reported added=False; the native
engine had no lightlongship_ship_nested. The host restored the exact completed
checkpoint and both roles closed. Native read-only analysis of the dedicated
Rgl.dll established that its loose nested prefab loader consumes
NestedPrefabs/<folder>/<folder>.xml with a prefab_definition/entity wrapper.
The official AssetPackages/nested_prefabs_packed.xml contains two sibling XML
roots with 1275 definitions in 45 folders. Merely linking AssetPackages did not
make these ship prefabs available in the observed server registry.

The approved resource adapter now writes a private loose projection with exact
authored entity subtrees, preserving hierarchy, GUID links, scripts, variables,
transforms and physics. The packed bytes and projection version participate only
in naval content identity. Base identity remains unchanged. Full official
projection, resource contracts, builds, startup and 102 existing compiled checks
pass. Installed server resources and client catalog share the new naval identity;
their prior trees are preserved with restoration journals. No game was launched
automatically. Native prefab availability and the complete network battle remain
pending. Read [current retry](../../artifacts/runtime/host-coastal-nested-20261105/RESULT.md).
The following prefab-candidate preparation note is historical.

2026-11-05: boundary correction reached native selectorReady True with four
coastal paths, then the stock CreateMissionShip prefab callback failed at the
first attacker ship. Host recovered its exact checkpoint, server acknowledged
the loaded world and both roles closed. The staged approved candidate adds the
core ShipVisual registration requirement, checks every captured engine prefab
before creation, and guards only the exact owned ship initialization callback.
It preserves stock initialization and original exceptions. Actual prior null
entity versus missing visual is still unresolved. Both builds, startup contracts
and 102 compiled/library checks pass; result guard passes outside the sandbox
after fixture failures inside it. Original save unchanged, zero roles. Native
prefab readiness, ship creation and the full naval cycle remain pending. See
[ship factory retry](../../artifacts/runtime/host-coastal-prefabs-20261105/RESULT.md).

Set `COOPSPECTATOR_HOST_OPEN_SEA_CAPTURE=1` with
`COOPSPECTATOR_HOST_BATTLE_PARTICIPATION=1` and a campaign-owned dedicated
session. The ordinary naval battle and raid openers write the bounded
`open-sea-opening.json` in the current mission
session directory. Match its opening ID to the campaign log for the current
attempt. Regular battles distinguish open sea, coast, river and under-bridge
scenes. The raid records its settlement, naval side and selected troops. The
opening also records each participating party's available crew, the exact scene,
native wind and waves, and each ship's party, hull, saved random value,
durability, crew capacity, figurehead, sail pattern and equipped pieces. The
native mission remains playable and is excluded from land-battle publication.

Under the same flag the dedicated process loads the installed `StoryMode.dll`
before `NavalDLC.dll` when the naval resource adapter is active. It registers
the official naval scene scripts in the engine registry without initializing
the campaign submodules. The dedicated process checks the capture against its
admitted host and content profile. It imports the official ship catalogs into
the current game's object registry and verifies the original sea scene, both
fleet identities, equipped pieces and physics references. The import applies the
installed XML schemas before native deserialization and uses invariant decimal
parsing only during the import. The server binds admitted catalog entries to
the stock ship-origin interface with captured campaign physics and independent
hull and sail health. A successful
`open-sea-catalog-admission.json` includes revision one of the fleet state,
bound to the opening digest. The receipt reports script registration separately
from catalog admission.

The protected host transition prepares the naval profile before saving. When
the new multiplayer game starts in the same process, it admits the official
naval item and crafting entries to the native XML merge for that game only.
It restores the original inclusion metadata after each merge, checks that the
new registry contains the naval items and crafting pieces, and imports the same
ship catalogs as the dedicated server before accepting the profile.

Standalone multiplayer (a player who is not the host) starts with the
resource-only client catalog: items and crafting pieces, no ship types. Since
ws40 (2026-12-28) the sea mission imports the ship catalogs there too:
`CoopOpenSeaDuelClient.EnsureShipCatalog` calls
`CoopNavalShipCatalog.EnsureLoaded(Game.Current.ObjectManager, <game>/Modules/NavalDLC)`
before it rebuilds the fleets. `EnsureLoaded` runs once per object registry,
skips a registry that already owns the ship hull type (the host process) and
remembers a failed import, because type registration cannot be repeated. Before
ws40 such a player was refused at every sea battle with
`The captured hull does not resolve to its native ship prefab` and stayed in the
lobby.

The same player also had none of the War Sails battle code: its submodule list
is emptied at start (`CoopNavalClientModuleAdmission`), so the stock loader
brings in no naval assembly and none of the registrations its submodules make.
Two-PC run of 2026-12-29 21:14 (build ws43): the catalogs were imported, then
the player was refused with `The audited native ship-control override is
unavailable` and stayed in the lobby. Cause: `NavalDLC.GauntletUI.dll` was not
loaded, so `NavalViewCreator.CreateMissionShipControlView` returned the base
view.

Since ws45 `Infrastructure/CoopNavalClientRuntime.cs` gives such a player the
mission part of what the stock submodules give the host, and constructs no
submodule object:
- `LoadAssemblies` (from the `SubModule` constructor, only when the admission
  ran): `StoryMode.dll` (referenced by `NavalDLC.dll`),
  `StoryMode.ViewModelCollection.dll`, `StoryMode.View.dll`,
  `StoryMode.GauntletUI.dll` (since ws47, see the rule below), `NavalDLC.dll`,
  `NavalDLC.ViewModelCollection.dll`, `NavalDLC.View.dll`,
  `NavalDLC.GauntletUI.Widgets.dll`, `NavalDLC.GauntletUI.AutoGenerated.dll`,
  `NavalDLC.GauntletUI.dll`, each from the installed game only.
  RULE (ws47): every assembly loaded here must be able to list ALL its types
  in this player's process, so every assembly it refers to must be loaded or
  lie in the game's `bin` folder. The game answers an unresolved reference
  only with an already loaded assembly (`AssemblyLoader.OnAssemblyResolve`),
  and it calls a bare `Assembly.GetTypes()` over all loaded assemblies in
  places with no guard: the static constructors of
  `TaleWorlds.Diamond.MessageJsonConverter`, `LoginResultObjectJsonConverter`
  and `FunctionResultJsonConverter`. ws45/ws46 loaded
  `NavalDLC.GauntletUI.dll` without `StoryMode.GauntletUI.dll` (one class
  derives from it): the converter failed inside a background task, the lobby
  login was never posted (`Logging in`, then no
  `Http Post Request to .../Data/Login`) and the lobby screen loaded for ever,
  before any battle, for every join with War Sails. `LoadAssemblies` now lists
  the types of each assembly it loaded and refuses with the missing reference;
  `scripts/Test-NavalGuestTypeScan.ps1 -CandidateDirectory <client bin>`
  reproduces this player's assembly set with the game's strict resolution and
  runs the same listings and converters (run it after every change of the
  list and after every game update). The earlier offline dry run missed the
  fault because its resolver searched the module folders, which the game
  does not. The constructor
  runs before any stock `OnSubModuleLoad` (`Module.LoadSubModules` constructs
  all submodules first), so the registries that scan the loaded assemblies see
  them: `WidgetInfo.CollectWidgetTypes`, `GeneratedPrefabContext`
  (`GetPrefabAssemblies`), `ViewCreatorManager.CollectTypes`.
- `Register` (first line of the client `OnSubModuleLoad`): every non-abstract
  `ScriptComponentBehavior` of `NavalDLC.dll` and `NavalDLC.View.dll` plus core
  `ShipVisual` through `Managed.AddTypes` (the installed game has 51 such
  classes in the two assemblies; the map replica keeps
  `CampaignMapAmbientOccluder` and `PirateSpawnPoint`, which it patches first,
  so `ScriptsAdded` should read 49, or 50 if the core had not registered
  `ShipVisual`); `NavalShipControlsHotKeyCategory`; the three order menu
  providers (`NavalRaid/NavalShip/NavalTroopVisualOrderProvider`). Log line:
  `CoopNavalClientRuntime: War Sails battle code prepared for a player who is
  not the host. ScriptsAdded=...`.
- `CreateOverride(baseView)`: the stock creator accepts an `[OverrideView]`
  class only from an assembly of a constructed submodule
  (`ModuleHelper.GetActiveGameAssemblies`), and with naval overrides collected
  but inactive it would call `Activator.CreateInstance(null)`. So for this
  player `CoopOpenSeaClientViews.NavalView` reads the base view type from the
  stock creator's own IL and constructs the declared override directly. The
  host still goes through the stock creator. The status view is
  `MissionGauntletNavalAgentStatus` for every player (the ship-control view
  reads it).
- Not given: the loading window, port and cheat hotkeys, tooltips, name
  markers, campaign hooks.

Live state: the two-PC run of 2026-12-31 19:47-20:13 (ws47) is the first in
which a joining player logged in, loaded and played sea battles with this
runtime. Since ws48 a sea battle also shows the names of friendly players on
Alt (`UI/CoopNavalPeerMarkerView.cs`) and lets any player take the host's hero
(`CoopOpenSeaDuelArena.Selection.CanSelectCrew`); see the ws48 entry of
`CODE_MAP.md` for what was reviewed. RULE: a sea battle's client views are
composed by the mod (`CoopOpenSeaClientViews.Create`), so nothing of the stock
`MultiplayerBattle` view list arrives by itself; compare that list when a land
battle shows something a sea battle does not.

Side effects on that player outside sea battles: stock views are unchanged
(for a base that also has a stock override the creator picks the last *active*
one); scenes that contain ship scripts (`conversation_scene_sea` has 14
`rope_segment` and 9 `rope_segment_cosmetics`) now run them, as on the host;
naval generated prefabs replace stock ones of the same name, as on the host.
No naval or story assembly defines a network message, so message numbering
against the server is unchanged.

A failed preparation is kept and shown in the lobby refusal with the way to
repair it (`Verify the files of the game and of War Sails in Steam`).

NOT live-verified: no player other than the host has entered a sea battle yet.
More blockers may follow (sounds, battle logic); only a run shows them. The
reflection was dry-run against the installed assemblies in a separate process
(type scan, override lookup, creator IL), not inside the game.

The default-off `COOPSPECTATOR_HOST_OPEN_SEA_DUEL=1` mode admits up to eight
ships per side on the two open-sea maps and official coastal, river and
under-bridge scenes. Coastal and river admission require matching registry
metadata and authored spawn paths. River scenes use the native shared path
and retain the captured river-water flag.
The server uses the native scene deployment path and formation plans. It publishes
each ship's runtime ID in fleet order, bound to the exact protected opening.
The client rebuilds each ship and its formation using the same native upgrade
rules. The server sends transforms, durability and boarding links per ship.

Before publishing the fleet manifest, the server assigns fighters only to their
original party's ships, capped by each captured total crew capacity. Available
fighters beyond that capacity retain their snapshot/result entries as unassigned,
following stock naval semantics. They are not ship reserves or fabricated losses.
After the host acknowledges the replicas, initial crews use authored deck positions;
genuine below-deck reserves require authored crew-spawn positions/native intervals.
The host's hero starts on the ship chosen for their party.
The first candidate uses stock campaign equipment and rejects crafted weapons.

The helm accepts the host's movement axes, sail toggle and boarding request
only while that host's live hero is at the original ship's steering station.
The server clears stale helm input after 400 ms and chooses a valid stock hook
attachment point on the other ship. The client reproduces the boarding bridge
from the server's ship IDs and authored deck offsets, with joint forces disabled
on the replica. This candidate holds the ships other than the host's at anchor.

The server records crew casualties once per agent and publishes one result with
the final fleet state for an unambiguous winner. The restored encounter checks
the fleet against the protected opening and uses the existing journal and
encounter continuation to consume losses. Live client attachment to a moving
deck, helm and boarding behavior, ship damage, and a campaign return with real
casualties remain acceptance gates. The build and managed native API binding
checks do not establish these runtime behaviors. The ordinary campaign run at
02:11 spawned one galley and three bandit ships on `battle_terrain_coastal_07`.
Use the saved encounter menu from that run for the first network fleet test.

See the [ordinary battle test queue](ORDINARY_BATTLE_TEST_QUEUE.md) for the
land fixtures and the naval acceptance cases.

CURRENT2026-11-03 correction12: r18 rejected siege capture with field patch100 and
field direction before any checkpoint/unload. It is CLOSED naturally,all65 saves
unchanged. Approved fix returns a complete fixed siege context before global-map
lookup; the same IsFixedSiegeScene flag selects false/0/0 direction. The host guard
stays strict; predicate/field resolver/counter remain unchanged. Both builds,
focused388+66 and full27 contracts pass. Fresh r19(client50F466/DS38A711) prepared
for original Осада міста,actual2000 target; native repeat/aftermath still pending.
Read verification12 RESULT and r19 LIVE_STATE. Historical pending-approval/open
r18 statements below are superseded, not fresh runtime evidence.

CURRENT r18 native rejection2026-11-03: fixed city assault capture still inherits
global-map patch/direction. Exact guard rejects it before checkpoint/unload; native
siege acceptance remains pending. host101104/DS92328 OPEN,all65 saves unchanged,
no current service transition. See r18 RESULT/LIVE_STATE and proposed FIX_PLAN for
the two-method correction; explicit approval pending. Do not weaken the guard.

CURRENT2026-11-03: approved integration11 adds standard OnTheWalls siege host capture
at typed CampaignMission WithDeployment/NoDeployment openers, exact detached scene/
wall/engine validation and restored-campaign stock engine writeback. No SP mission
is created for capture. Existing same-process checkpoint/native Idle/journal owner
is reused. Both builds/focused388+66/canonical27 pass; native siege acceptance pending.
Hall/ambush/sally/relief host takeover and full multi-stage behavior are not claimed.
See [verification11](../../artifacts/verification/host-siege-20261103-11/RESULT.md) and
[r18 current state](../../artifacts/runtime/host-siege-cycle-r18-20261103/LIVE_STATE.md).
r18 uses user-selected Осада міста and immediate2000 target. All65 saves preserved;
first launcher encoding/array compatibility failure corrected on actual PS5.1/7,
no game created at last verification. Older absent-integration notes below are historical.

r17 CLOSED: targeted field5v7 and9v7 victories pass bounded lifecycle/accounting;
each Idle/exact restore/one consumption,user loot/map. Both strict rare-event
checks INCONCLUSIVE.0 individual post-terminal projectile events; pooled pairs
remain ambiguous. Both roles closed,no forced stop,64 ordinary saves unchanged,
total65/latest completed06B772...AE3A,candidate10 retained. See r17 RESULT/closure.
User requests continuing other battle types/large sieges. Source still excludes
host siege opening,Transition admits field/village only,and engine aftermath requires
live Mission. A dedicated host siege integration/acceptance plan is required before
claiming that path works. No next-scope source/build/environment changes made.

r17 field-01 normal cycle accepted on same new host111088/dedicated73228: actual5v7
victory,counts5/7/OtherRemoved0,Idle/exact restore/one consumption,user-confirmed
prisoners/loot/map,64 ordinary saves unchanged. Delayed-hit proof INCONCLUSIVE;
second/final attempt pending in SAME game/server. Artifact admission corrected for
3 single opposing targets/2 pooled entries; strict checker and product unchanged.
See r17 LIVE_STATE/field-01 RESULT for identity, copy timing and retained evidence.

2026-11-03 r17 targeted delayed-hit preparation PASS, native manual startup pending.
Same correction10 remains installed/source-pinned; no new build/runtime diagnostic.
Fresh45 controlled preimages/all65 save hashes unchanged, completedBBA4E3...F36E7
predecessor copied, real zero roles/released shared locks. Original test smal fight
has seven opposing individual archer entries, so existing result data can identify
the owner. Keep another opponent alive until the projectile lands; after BattleEnded
new hit recording stops. At most2 real attempts, no event means inconclusive.
Read r17 PLAN/PREPARATION/LIVE_STATE. No native green or broader acceptance inferred.

2026-11-03 r16 CLOSED on clientCE60D7/server38A711. Same host102808/dedicated95596
completed field4v7 defeat/captivity, field7v7 victory and village Raid28v41 victory.
Each passed native Idle/exact current restore/one consumption/completed checkpoint
and user-confirmed applicable aftermath. All entry counts agree,OtherRemoved0.
The exact single-NPC delayed projectile regression remains INCONCLUSIVE; pooled
village entry events cannot prove the same physical shooter. See the counter finding
and artifacts/runtime/host-counter-cycle-r16-20261103/RESULT.md for scope/evidence.
Both roles closed, all64 ordinary saves unchanged, one unchanged temporary fixture
removed,total65/one v2 service. Latest completed serviceBBA4E3...F36E7 and candidate10
retained. No performance comparison or full defect/all-scenario acceptance.

Historical preparation/earlier current notes below are superseded by this entry.

2026-11-03 CURRENT: approved historical-result lookup correction10 is staged for r16,
clientCE60D7/server38A711. Both isolated builds/all27 canonical projects and both
compiled inactive-path read-only checks PASS. Actual old delayed arrow fixture red;
fresh native qualifying delayed-hit/field/village acceptance pending.45 preimages/
all65 saves unchanged at staging, shared locks released, no game auto-launch.
Cause: the r15 archer's arrow landed0.21868s after its wound; old lookup re-enrolled
its inactive owner after live cache cleanup. Current helper reads same-mission
historical identity without touching counters, terminal guards or live index mappings.
See HOST_BATTLE_RESULT_COUNTER_FINDING_2026-11-03.md and r16 PLAN/LIVE_STATE.
r15 is CLOSED; latest completed service verified.63/64 field-baseline files unchanged
at closure, one ordinary village slot saved by the user. Accepted09 bytes were
retained before this fresh staging; no generic rollback. Historical notes below
are superseded by this current record. Broader feature acceptance remains open.

2026-11-03 CURRENT: r15 village raid plus current-candidate field SCENE/LIFECYCLE
regression accepted on same host110636/dedicated77424. Actual ordinary reload gave
fresh campaignf07ea80cf11f42cb8f6a0854ef8c1498; field4v7/battle_terrain_n/patch99,
direction present, native victory/Idle/exact restore/once-only aftermath/map pass.
2 total consumed audits,1 per transition. Service reused/completed SHA4F01F7...0C945;
other64 field-baseline saves unchanged,total65. One ordinary file changed during
requested user save/reload before this baseline; new bytes preserved. Roles open.
Separate exact-counter finding OPEN: defender raider snapshot1/materialized2,
OtherRemoved1, one logged native pre-spawn call. Extra physical agent not proven;
do not claim exact ledger acceptance. See HOST_BATTLE_RESULT_COUNTER_FINDING_2026-11-03.md
and r15 field-regression/acceptance.json. No counter/source fix implemented.

Historical r15 village acceptance: full base village raid cycle passed. Same
host110636/dedicated77424, empire_village_004/Raid28v41. Corrected native capture
has index-1/coordinates0/0/no field direction.17 exact equipment entries admitted,
69 agents materialized; user-controlled combat/attacker victory, native Logout/Idle,
exact checkpoint restore,1 consumed audit and1 completed transition all passed.
User confirmed prisoners/loot/continued raiding; raiding menu also observed in UI.
Existing v2 service reused/completed (SHA204CB5...718B); other64 prior saves unchanged,
total65. Roles remain open. Current-candidate field regression pending in SAME game;
completed service/all65 hashes preserved under r15/field-regression before reload.
No acceptance for other village maps/situations/outcomes, remaining adapters or
full XP/event fidelity follows. Read r15 RESULT/village-acceptance/LIVE_STATE.

User-approved correction09 implemented:
TryBuildCampaignSceneSelectionContextSafe now prefers the owned native initializer
scene before field-patch selection. Existing village validation/equipment/readiness
remain unchanged. Other scenarios were assessed; only the existing opt-in field/
village opener supplies this initializer, ordinary capture and Naval gates remain.
Both isolated09 builds PASS77/49 warnings/0 errors; full canonical09 PASS27/27.
Staged clientDA19FB/server4328 with45 fresh preimages/all65 save hashes unchanged,
released shared locks and zero game roles at staging. Manual r15 launch subsequently
succeeded. Native village combat/aftermath passed separately from managed checks;
current-candidate field regression pending. See r15 PLAN/RESULT and verification09.

r14 village test FAILED readiness and is CLOSED. One host107296/
dedicated107012 joined exact empire_village_004/Raid28v41 and acknowledged the full
snapshot, but the village capture retained field patch95. Existing contract rejects
that incompatible context; all69 agents remained held before interactive combat.
The pre-open initializer overrides the scene too late, after field patch selection.
See r14 RESULT/FIX_PLAN and captured fixture check for the rejected native boundary.
Native Idle/exact checkpoint restoration without outcome passed before closure;
checkpoint completed, durable abandoned-instance guard verified,0 consumed results.
Other64 prior saves unchanged, one owned service overwrite,total65. Late own result
was not applied. Accepted clientDEF52E/dedicated4328 were retained before r15 staging.

Historical preparation: user requested base village test r14 on unchanged accepted
clientDEF52E/dedicated4328.45 fresh controlled preimages/all65 save hashes captured,
shared installation locks released; binaries not replaced, game not auto-launched.
Manual startup/original Атака на поселення requested; native VillageBattle still
pending. Read r14 PLAN/LIVE_STATE and exact roles first. Same native world means
one expected existing v2 service overwrite; other64 prior saves must not change.
r13 roles are CLOSED (closure.json), accepted installation retained, no rollback.

r13 schema2 storage NATIVELY ACCEPTED across ordinary reload.
Same host67300/dedicated46764, two full field victories with an ordinary
reload/fresh journal CampaignIds between them, SAME v2 service and new exact bytes.
Both native Logout/Idle -> exact restore -> once-only aftermath -> user-confirmed
loot/map returns pass. All64 prior saves unchanged, count64 ->65 ->65, exactly1 v2
service. No old replay,2 consumed audits/2 Completed transitions. See r13 RESULT,
LIVE_STATE, reload-acceptance.json and actual roles before acting. Roles subsequently
closed with64 prior files verified unchanged; accepted installation retained for r14.
ClientDEF52E/dedicated4328;
both isolated08 builds pass77/49 warnings, zero errors; targeted388 assertions and
all27 canonical08b projects pass. Runtime result CampaignId is unchanged. Native
ordinary-save reload acceptance passed; r13 staging protected64 saves with43
preimages and did not launch. Read r13 PLAN/LIVE_STATE and real roles first.
r12 is CLOSED: all63 prior saves unchanged,29 files restored/preserved, DB3A client
retained and dedicated b34 restored before the fresh r13 staging. Services retained.

r12 TWO COMPLETE BASE FIELD CYCLES accepted in the same host
PID111816/owned dedicated112020:4v7 battle_terrain_n then13v16 battle_terrain_029.
Native own join, user-controlled Yorig, authoritative victories, Logout -> Idle,
exact checkpoint restoration, one native aftermath consumption per result and
global map return passed. Battle2 included player knockout and preserved a prior
wounded member excluded from spawning. User confirmed second loot/map sequence.
All63 prior saves unchanged; total64, same service reused. Roles subsequently closed,
cleanup completed. User explicitly resumed after Esc. Read r12 RESULT/LIVE_STATE,
field-acceptance.json and exact observations/real identities before any action.

r11 CLOSED. Two native Logout -> Idle acknowledgements preceded
same-PID checkpoint returns; second transition logged in freshly from Idle. Both
failed server selection because the exact own name/session/port/mode entry still
advertised empire_town_d, while the owned physical mission was battle_terrain_n.
All62 prior saves unchanged;29 files restored/preserved. ClientDB3A retained, both
dedicated b34 restored, no roles. Read r11 RESULT/LIVE_STATE and cleanup.json.

New server07 candidate4328B41B775E27C604ADBF472DC8181D27AC71AFD051172660A01166C77FDFC3
invokes stock UpdateCustomGameDataOnLobby before owned StartMission. Both isolated07
builds/all27 c7 projects PASS; installed native signature verified. r12's actual
updated advertisement, two exact joins and two full field cycles passed. Use native-accepted
clientDB3A for r12; the fresh07 client compatibility build is not deployed.

r10 CLOSED. Native automatic login reached AtLobby on the first
transition; about54 successful server-list responses never passed all exact
selectors, so no battle join was issued. Two checkpoint returns passed in one PID,
reusing one service slot. The second MP game retained an authenticated client but
lost its old handler, showing Not Logged In. All61 prior saves unchanged;29 files
restored/preserved, client272344 retained and dedicated b34 restored. No game roles.
Read artifacts/runtime/host-field-cycle-r10-20261102/RESULT.md and cleanup.json.

ClientDB3ADAF0CEE8313AC6949AA5F585DA02FB70DF328183B65316DB7C1870169E2D
is the native-accepted r12 release client used with dedicated4328 and retained in
fresh r13 preimages; current clientDEF52E has bounded r13 native reload acceptance.
Both07 builds and all27 c7 projects PASS, including installed PE ownership,
logout and listing-refresh signatures.
Retained after r11 bounded native acceptance, then accepted for both r12 field cycles.
All-nine/Naval land coverage, battle failure/
disconnect outcomes, full event fidelity and resource comparisons remain open.
Legacy ordinary reload storage has source/contract and bounded native acceptance;
ambiguous oldSave identities remain unsupported. No Goal, commit, package or release.

## Native listed-server metadata (source-verified 2026-11-02)

r11's exact list entry proved stale Map publication, not absence or name/port/type
mismatch. The owned adapter applied correct current options and started the correct
physical scene, but native StartMissionAux does not call the separate listing update.
Stock rotation uses private instance void UpdateCustomGameDataOnLobby(), which sends
UpdateCustomGameData(current mode,map,count), derives the native unique scene ID and
invokes the dedicated handler's UpdateGameProperties route. The shared owned Start
now invokes that exact inspected method once after current Map/GameType validation
and before StartMission. Binding fails closed on an unavailable/wrong signature.
No selector is relaxed; native publication is asynchronous and the client still
waits for the exact received entry. The method is version-sensitive/native-sensitive;
all nine land scenarios and the map stage share the fix. r12 confirms actual
listing publication for two base field scenes; other scenarios remain unverified.
No rendering, result or spawn owner changes are involved.

## Native lobby release barrier (source and bounded native proof 2026-11-02)

r11 proved two actual AtLobby -> Idle transitions before campaign restoration,
plus fresh Working/Connected/SessionRequested/AtLobby on the second game in the same
PID. See lifecycle-summary.log and RESULT. This is failure-recovery acceptance,
not successful battle/results or all-scenario acceptance.

The installed LobbyState is defined in TaleWorlds.MountAndBlade.Multiplayer.dll;
NetworkMain is defined in TaleWorlds.MountAndBlade.dll despite the shared namespace.
The installed native LobbyState.OnFinalize removes the client handler without
logout. A fresh LobbyState binds a new handler in TryLogin only when the shared
LobbyClient is Idle. Retaining AtLobby across game destruction therefore cannot
authorize reuse of the session/handler. See private LobbyState.cs and LobbyClient.cs
decompilations plus NATIVE_TYPE_OWNERSHIP_CORRECTION.md in the research artifact root.

CoopHostBattleJoin now waits for every issued native login/list/join request,
including reentrant login tasks, before release. It keeps the exact native game
and client owners alive, ends the owned mission/network, invokes public instance
void LobbyClient.Logout(TextObject) once with a null reason, and awaits native Idle.
Issuing Logout is not acknowledgement. AtRoot cannot bypass this barrier. An owner
change or failed logout holds recovery rather than destroying a still-owned client.
No SDK reinitialization, task cancellation or private native-state writes are used.
This release boundary is shared by all nine land scenarios; currently only the
opt-in base field/village pre-open adapters are wired, so other scenarios are not
claimed as implemented or runtime-accepted.

Unknown server selection is investigated with explicit-only
COOPSPECTATOR_HOST_PLATFORM_TRACE=1. Default is off. Each transition emits at most
three distinct metadata reports, at most three own-name/base-name candidates each,
with exact-name candidates first. Reports include name, port, map, game type and
UniqueMapId; no address, account, password or authentication payload. Reading DTO
metadata is passive; Logout is runtime-sensitive and has bounded r11/r12 native
acceptance, with broader scenario/outcome coverage still open.
The selector remains exact session-tagged name + port + scene Map + game type;
UniqueMapId is diagnostic only. No foreign server is adopted to make a test pass.

Historical status snapshots and original foundation notes below are superseded by
this current section and the current requirement audit.

2026-11-02 CURRENT CORRECTION: r9 CLOSED, one manually started host81836 and owned
DS113440. Steam running=True at ALL five native boundaries. Checkpoint, exact
server readiness and same-PID failure recovery passed; login was NOT issued.
8197 introduced the WRONG LobbyState assembly resolver. Actual installed metadata
proves LobbyState belongs to TaleWorlds.MountAndBlade.Multiplayer, while NetworkMain
belongs to TaleWorlds.MountAndBlade. Earlier "core LobbyState" claims are incorrect.
Corrected source builds as client272344F6...44A0D4A (NOT installed); dedicated1F31.
Native PE-metadata red/green regression and both builds PASS. Canonical c5 was
interrupted without a result; c5b rerun must be checked. r9 cleanup verifies60
pre-existing saves unchanged and29 restored/preserved files. Installed client8197,
both DS restored to b34. Read r9 RESULT/LIVE_STATE and native ownership correction.
No game roles remain. No full battle/all-nine/Naval/performance acceptance; no Goal.
This current note supersedes all older current/type-owner assertions below.

2026-11-02 LATEST: manual unchanged BAT control r7 PASSED native AtLobby with
client8197 in89576; user closed it. Tools r8 repeated four observed Steam values
but still failed login; all60 saves/all10 files unchanged, owned game closed.
No final startup cause established; do not attempt security/job bypass or native
Steam reinitialization. r9 is STAGED for manual host campaign startup, client8197
and both dedicated1F31 with fresh preimages, all27 c4 PASS. User asked to open
Start-Host-Canary.cmd, load test smal fight and reach Attack without pressing it.
Check r9 owned-process.json, LIVE_STATE.md and REAL roles; no second game launch.
Full battle/all-nine/Naval/performance acceptance remains OPEN. No Goal active.
This current note supersedes older current facts below.

Current, 2026-11-02: r4/r5/r6 and the successful stock Steam control are CLOSED.
Client8197BB96...14B2B7 is installed; both dedicated copies remain b34. Both isolated
builds and all27 canonical c4 projects PASS. Native acceptance of the latest early
stock TryLogin ownership and correct LobbyState assembly resolver remains OPEN.
r4 bounded native evidence rejects the late empty finalizer after checkpoint return;
r3 independently passed the idle cycle and reused its service slot. No successful
full host battle, all-nine coverage, Naval acceptance or performance comparison yet.

Stock Steam-launched multiplayer reached AtLobby in PID117748, whose executable
remains Launcher.exe while running the actual game. The former "launcher only"
inference was incorrect. r5 process-local SteamAppId alone did not fix login. r6
used the exact unchanged installed BAT with --base, including map resources and
normal shader-cache preparation; the same native Steam-not-running failure occurred.
Thus missing BAT preparation does not explain the difference. The user is asked
to run that same BAT manually and leave one game open, isolating execution context.
r6 verifies all60 saves and all10 controlled files unchanged, zero game roles.
Do not modify Steam registry or reinitialize native platform state by guess. Its
stale registry PID was also present during successful login. Read r5/r6 RESULT and
cleanup records before launching or adopting a role. Entries below are historical.

Latest native evidence: field canary r2 CLOSED, full acceptance FAILED. One host
PID115704 captured exact4v7 troops before physical SP mission, saved in2.47s,
published the bound dedicated battle and reached the stock MP lobby. Native Steam
login failed. Exact checkpoint return succeeded in that PID with ordinary slot
unchanged, but recovery was not safe: a late empty dedicated-finalizer result was
subsequently consumed by ordinary audit. No numerical troop/gold change was logged.
See `artifacts/runtime/host-field-cycle-r2-20261102/RESULT.md` and exact evidence.

Current source adds durable per-campaign abandoned-instance rejection before
ordinary audit release/server reset, save/load journal compatibility, immediate
failed-login recognition and dismissal of only feedback created by the exact owned
login. Targeted guard/durable-file checks pass; fresh builds pass77/49 warnings and
zero errors. All27 canonical rechecks and native fixes acceptance are pending.
The bounded read-only platform trace is explicit-only and disabled by default.
Do not add native Steam reinitialization or global-state writes based on guesses.

After r2 cleanup all58 pre-existing saves are unchanged and29 preimages verify;
client rolled back to A7B70DCF...C33B69 and dedicated to b34. No game roles remain.
Later entries below describing A7 as current remain correct only until the next
recorded deployment. Other implementation-status prose below is historical.

Status, 2026-11-02: **service-checkpoint architecture explicitly approved**.
The user selected one reusable service save per campaign. No Goal is active.
The actual base-game campaign -> native MultiplayerGame/LobbyState -> exact
checkpoint campaign cycle PASSED in one PID (103676). This was a lifetime probe,
not a server battle. Read `artifacts/runtime/host-checkpoint-cycle-r1-20261102/RESULT.md`.

The client native save/load adapter and opt-in mode-cycle probe compile and were
executed successfully. Subsequent source adds opt-in base field/village pre-open
capture, a production transition/join owner, detached lifecycle heartbeat,
server readiness/result-byte acknowledgement, and restored-result admission.
That full battle path is still under implementation/native acceptance. It is
NOT enabled by default and is NOT part of the installed probe DLL.

Actual installed client is A7B70DCF...C33B69 (probe candidate); b34 preimage is
retained. Both dedicated copies remain b34 (5BA1F212...2EE13). The native run is
closed; six configurations and 57 original saves are unchanged. No game roles
remain. Do not deploy unverified source or describe the full feature as complete.

## Stable service storage across ordinary-save reloads (schema2)

r2 and r4 reload the same original `test smal fight` campaign, with the same native
Manifest.UniqueGameId but different newly generated journal CampaignIds and service
save names. An original save lacking the new serialized behavior identity receives
a random GUID on each load in EnsureCampaignIdLocked. Repeated battles within one
loaded campaign remain stable, but repeated loads of that old original save do not
yet satisfy the one-service-slot-per-campaign requirement in schema1. This is shared behavior
across all nine land scenarios, not a field-only issue. Do not delete the existing
test saves/manifests or conflate their unresolved ownership to hide the problem.

Approved schema2 now separates stable storage from runtime result ownership.
The installed native type saves UniqueGameId at member80 and creates a12-character
case-sensitive ASCII alphanumeric value with Helpers.MiscHelper.GenerateCampaignId(12).
Its pre-v1.2.2 migration can assign the shared literal `oldSave`; unsupported or
ambiguous IDs are rejected before creating checkpoint files or unloading campaign.
No random fallback, normalization or journal CampaignId change is used.

StorageKey is the uppercase SHA256 digest of UTF8 bytes of the domain
`CoopSpectator/HostCampaignCheckpoint/v2`, one NUL byte, then exact UniqueGameId.
The manifest lives under
HostCampaignCheckpoints/v2/<StorageKey>/checkpoint.json, with an exclusive lease in
the same directory. SaveName is coop_host_v2_<StorageKey>. The schema2 record and
native metadata carry the exact world/storage key and current runtime battle
identity. Replacement requires a completed exact-world record and matching bytes;
absent/changed/unowned/unresolved records fail closed. Resume additionally requires
the exact current session/campaign/battle/instance/roster, current native world,
metadata, fresh bytes and loaded journal/instance. Sharing storage grants no result
or resume authority to a previous loaded campaign's transition.

Schema1 files are preserved, not automatically adopted, deleted or selected by
recency. The first v2 cycle creates one additional slot; subsequent reloads of the
same native world reuse it. Native-world copies share their serialized world ID;
hashing does not strengthen the native generator's uniqueness or distinguish save
branches. This change applies to the shared checkpoint owner for all nine land
scenarios, without enabling missing pre-open adapters or changing outcome handling.

Targeted388 assertions and all27 canonical08b projects pass, including cross-journal
storage reuse, foreign/stale result rejection, malformed/schema1 records, changed
bytes, unsupported IDs and unresolved transitions. Both isolated08 builds pass;
clientDEF52E and identical dedicated4328 passed r13 native ordinary reload/reuse,
fresh runtime journal isolation and two full field cycles. All64 prior saves stayed
unchanged; count64 ->65 ->65, one v2 service. See r13 RESULT/LIVE_STATE.

## Required outcome

One host game process must perform campaign -> owned dedicated battle -> exact
native aftermath -> original campaign map, including repeated battles and bounded
failure recovery. The dedicated remains the sole physical simulation/spawn owner.
Remote players retain map replica -> battle -> map replica and background updates.
An additional simultaneous host game client does not satisfy the requirement.

## Exact installation and evidence

Source baseline: `57a26401514385aa6347f741ce25038de371852d`, branch
`codex/v0.1.1-refresh`. Existing untracked research, packages and GUI work were
preserved. No game/dedicated processes were observed with Get-Process.

Both installed Native descriptors report v1.4.8. Steam build IDs are 24573425
(game) and 24571419 (dedicated). Managed file versions are often 1.0.0.0 and must
not be treated as the product-version proof.

| Installed assembly | SHA-256 |
|---|---|
| TaleWorlds.Core.dll | 3E5CECE8CA42FAF3FDDE27632519ED2A6F86D1EC6D1A742867729F00001689BF |
| TaleWorlds.ObjectSystem.dll | D76E1D883A6D9A4EFE6F9F3B4D14DA41A414C7B587F7280705255DC99ABD9977 |
| TaleWorlds.MountAndBlade.dll, client | 19387F31557FF840D14F378F6BBDF1D58FCFF406AB9FF2294DFBB3E49A50B87E |
| TaleWorlds.CampaignSystem.dll | 1F8E33E2ED73E6EC653D7629180AFB70649DDC6E5BD1657A802A264EFDA1C3AE |
| TaleWorlds.MountAndBlade.Multiplayer.dll | 3E7E3B22DB1E2E4AB286EFF82C65BC545FFFB438065593C06D34DCB3EC82FB7E |
| SandBox.dll | 587C6E94C425745C1478F632F3B66226FF8298666CB27E8E6D9A62488DF5956A |
| TaleWorlds.SaveSystem.dll | AEE0F88D156BA286CF85624F91E2CEE4E2A4DA3AE2689A603F33ED247B28AAC7 |
| CoopSpectator.dll, installed client b34 | B94F4F4488E2ECEC9FFFA2C5F7C92DA018120A79E1B8B1476F64A583656F114B |
| CoopSpectator.dll, both dedicated module copies | 5BA1F212316D90CADA1CAA1991CDE36B734626E5582FF978D399D621F7C2EE13 |

Private exact-type decompilations and the assembly/path manifest are retained in
`artifacts/research/host-participation-20261101-01/`. These are local investigation
artifacts, not release/package input. No native execution or runtime feasibility
claim follows from decompilation.

## Engine findings

1. `MBGameManager.StartNewGame(MBGameManager)` creates a GameLoadingState and
   calls `GameStateManager.Current.CleanAndPushState`. Constructing a different
   GameManagerBase also immediately replaces its static Current.
2. `MultiplayerGameManager.DoLoadingForGameManager` calls Game.CreateGame with
   MultiplayerGame. Game.CreateGame calls MBObjectManager.Init, replacing the
   global object manager. This is not an in-memory campaign suspension API.
3. `Game.Destroy` invokes GameType.OnDestroy, destroys its object manager, clears
   event state and clears current game/state references. Campaign.OnDestroy
   destroys the map wrapper and clears campaign behaviors and Current.
4. Conversely, MissionState.OpenNew uses the existing Game.Current and pushes a
   mission state. GameNetwork.StartMultiplayerOnClient changes the network role;
   TerminateClientSide returns it to Single. This leaves a same-game mission
   approach worth investigating; it does NOT prove its catalog/model/resource
   compatibility or make the whole requested lifecycle impossible.
5. MultiplayerGame registers BasicCharacterObject as type 43 and BasicCultureObject
   as type 17. A campaign already has CharacterObject/CultureObject registrations.
   MBObjectManager.CreateObjectFromXmlNode selects the first matching element name;
   simply appending the multiplayer registrations and loading XML can select a
   campaign registration. Network object references encode numeric MBGUID values.
   Numeric identity parity must not be assumed or repaired by guessing private IDs.
6. Native LobbyState.TryLogin requires initialized platform/network peers, native
   permission checks, its session handler and a ChatBox game handler. The existing
   automation driver additionally admits only the exact active native LobbyState.
   Self-join address markers do not establish any of these lifecycle conditions.
7. The accepted campaign launch record did not explicitly select the Multiplayer
   module. MultiplayerSubModule owns normal network ticking and its OnGameLoaded
   calls MultiplayerMain.Initialize. A proposed host profile must verify actual
   loaded submodules, UI/resource registration and network ticking, not just the
   presence of a copied Multiplayer DLL.

## Early capture and aftermath boundaries

BattleDetector.Tick currently waits for Mission.Current, assigns the instance ID,
validates the live scenario, then captures and publishes the roster.
PopulateMissionInitializerContext reads the live mission initializer. Hideout and
lords-hall participant ordering reads native controllers. These dependencies must
be replaced with equally exact pre-open inputs, not removed.

The exact native SandBoxMissions.OpenBattleMission(MissionInitializerRecord)
dereferences the returned Mission after MissionState.OpenNew. A generic OpenNew
prefix returning null is therefore unsafe. Any suppression must audit the complete
typed outer opener and its callers. Native hideout/ambush/hall opener parameters
and preparation helpers expose selected rosters before physical spawn; safe reuse
and equivalence still require implementation and tests.

BattleDetector's result context refresh resets state when Campaign.Current changes.
Its strong active-battle check also depends on Mission.Current and runtime snapshot
identity. A future owner must retain a detached exact identity/result inbox across
teardown, without weakening the ordinary campaign/result guard or losing a result
when mission statics reset. Native aftermath preparation, journal commit, follow-up
stages and map-return proof remain existing owners' responsibilities.

## Approved same-process checkpoint architecture

This alternative preserves the latest logical campaign through a new exact
checkpoint, performs normal game teardown/creation inside the SAME process, then
loads only that checkpoint and applies the authoritative result. It does not mean
loading an older player save or restarting the executable. It is a candidate,
not an implemented or runtime-proven fallback.

The user asked whether one separate reusable coop save would be overwritten before
each battle. The answer is one stable service slot PER CAMPAIGN, reused only after
the preceding transition resolves. After battle, the fresh PRE-BATTLE campaign is
loaded first; the server result is then applied once. No server-produced campaign
save exists. The user subsequently explicitly approved this service-checkpoint route on
2026-11-02.

Native evidence supports further investigation: PlayerEncounter serializes its
map event, sides and encounter state, and Campaign serializes PlayerEncounter.
SandBoxGameManager accepts a native LoadResult. This does not prove every scenario
can be checkpointed/resumed at the desired boundary.

Important native save side effects:

- SaveHandler.SaveAs queues normal save work, but Ironman mode redirects it to
  the ordinary Ironman slot. Do not use that route assuming it creates a separate
  service slot for all campaigns.
- MBSaveLoad.SaveAsCurrentGame changes ActiveSaveSlotName. A service checkpoint
  must preserve ordinary save-slot behavior without private-field writes.
- Game.Save accepts an ISaveDriver and metadata, and SaveManager can load through
  an explicit driver. A concrete adapter must preserve native save preparation,
  completion/error handling, required metadata and the original campaign manager
  kind, including StoryMode where applicable.
- Before unloading, require successful save completion, exact fresh content and
  identity verification. Before loading, recheck the same owned bytes. A failed
  checkpoint keeps the live campaign. Never overwrite an unresolved transition's
  checkpoint or an existing unowned slot.

The in-memory mission alternative would need proven catalog translation/model
compatibility. A process restart is a separate fallback and is not selected.
Neither alternative authorizes a second simultaneous game client.

### Preservation-route tradeoff

The user requested a comparison before selecting the route; no selection or
native activation approval has been inferred from that request.

| Axis | Live campaign retained in memory | Fresh reusable service checkpoint |
|---|---|---|
| Host executable count | One | One |
| Transition work | Potentially less loading; not measured | Save, normal game teardown/creation, then campaign reload; not measured |
| Unsaved progress | Remains in live objects if suspension is correct | Must be captured in a successful fresh checkpoint before any unload |
| Engine compatibility work | Prove coexistence of campaign and network catalogs, models, screens and resources | Prove normal mode changes and exact save/resume at every supported scenario boundary |
| Native resource ownership | Campaign and network owners may coexist; requires explicit safe isolation | Sequential owners can use stock cleanup/initialization; runtime safety still unproven |
| Memory | Retained campaign/map objects can remain resident; no measurement | Campaign can be released during battle; actual process/GPU reclamation must be measured |
| Failure recovery | Correct live campaign must survive partially started native networking | Verified checkpoint provides a restoration source; never apply an incomplete result |
| Main risk | Shared native/global state corruption or stale object identity | Wrong/stale checkpoint, serialization boundary, restore failure, or duplicate aftermath |
| Repeated battles | Must prove complete per-mission reset | Must prove repeated save/mode/resume and safe slot reuse |

Engineering recommendation for a first implementation: investigate the fresh
checkpoint route because it uses the stock lifetime boundary between games and
avoids assuming SP/MP registry coexistence. This is a source-based design
recommendation, not evidence that it is already faster, fully safe, or complete.

## Implemented contract foundation

`Infrastructure/CoopHostBattleParticipationContract.cs` is a pure per-stage owner:

- immutable session/campaign/battle/instance/roster-digest binding;
- monotonically ordered observations and bounded transition waits;
- protection before roster publication and one-shot join issuance;
- full network/join quiescence before campaign restoration;
- result retention across teardown, rejection of changing result identity;
- application only in the restored campaign with network released;
- completion only after acknowledgement of the exact journaled result;
- unresolved failures stay on hold without inventing an outcome or replaying joins.

`Infrastructure/CoopHostCampaignCheckpointContract.cs` defines stable service-slot
identity and exact ownership/freshness admission. It performs no I/O. A matching
hash alone cannot authorize loading another battle's checkpoint. An unresolved
transition or changed/unowned slot cannot authorize overwrite.

These types are client-compiled but uncalled. They add no diagnostics, engine
reflection, spawn owner, hook, per-frame work, configuration or deployment.
Tests are linked into the existing CoopBattleStartup.ContractTests project;
the canonical project count remains 27.

## Validation and remaining gates

Evidence root: `artifacts/verification/host-participation-20261101-01/`.
Initial focused run passed 300 new participation assertions and existing startup
checks. Final focused run passed 320 assertions, including checkpoint ownership,
stable per-campaign slot naming, stale-content rejection and refusal to revive an
expired join with a late acknowledgement. Existing startup checks also passed.

Both manual isolated builds passed with zero errors (client 77 warnings, dedicated
49 warnings; no warnings identify the added host contract files). The client was
rebuilt after the deadline/canonical-name review corrections. A 46-fact installed
module inventory/absence comparison was unchanged after the first build pair;
the final post-verification inventory is also unchanged (`installed-final-unchanged.json`).
Isolated final client SHA-256 is
`CDEAA95F9D103BE1441424CC6219522D18D3FA332ADB4C62EB24E5A7B10C1B2C`.
The isolated dedicated hash is identical to installed b34, as expected because
the new client-only foundation is not linked into the dedicated product.

The canonical Contracts and CompileOnly runners were attempted with unique run IDs
`host-participation-contracts-20261101-01` and
`host-participation-compile-20261101-01`. Both returned RunnerInternalError (40)
because CIM access was denied before executing the requested verification.
Do not report these runner attempts as passing.

The final canonical retry `host-participation-contracts-20261101-02` ran outside
the restricted execution environment with the same explicit local package source
and passed **all 27 projects**, including the final 320 host assertions. The runner
and real-junction/map tests required access denied in the sandbox. No game was
started. The earlier manual pass had missing-local-package and sandbox access
failures; those results are retained rather than rewritten. Final canonical
results, status and host-test log are copied into `canonical-contracts/` below
the workspace evidence root. Neither package sources nor runtime framework
selection was changed globally or in project configuration.

The manual equivalent uses the unchanged canonical 27-project manifest, isolated
CoopCompileOnly output roots, the exact installed client/dedicated reference roots,
and installed module inventories before/after. Offline package sources are copied
from existing local caches into the evidence root. RuntimeFrameworkVersion 8.0.23
selects available local reference packs; this is a process-local command property,
not a project/environment configuration change. Initial online restore failed
NU1301; the local-source focused retry passed.

Required before native activation: choose/prove the preservation route, implement
pre-open adapters for every supported scenario, retain host lifecycle heartbeat
during intentional suspension, admit exact dedicated readiness before joining,
restore native aftermath without an SP simulation, and prove bounded cleanup.
Then run the small field cycle, two sequential battles, join/disconnect failures,
all affected scenario/base/DLC regressions and an actual second-PC run when available.
CPU, RAM and GPU comparisons have not been measured.

## Mandatory requirement audit

| Requirement | Status | Evidence / remaining work |
|---|---|---|
| 1. Early interception; no parallel SP battle | Partially Satisfied | Opt-in field/village typed pre-open interception; native field cycles and r15 village raid28v41 passed, other adapters open |
| 2. Complete exact snapshot | Partially Satisfied | r15 village coherent capture/combat and current-candidate field patch/binding/return passed; field counter discrepancy and broader fidelity/scenarios remain open |
| 3. Exact own server/session/battle; bounded joins | Partially Satisfied | r12 two exact own listings/joins pass after stock publication fix; other scenarios/outcomes open |
| 4. Dedicated-only physical simulation | Partially Satisfied | Existing spawner authority retained; two integrated base field cycles accepted, other adapters open |
| 5. Preserve unsaved campaign progress | Partially Satisfied | r12 current-state captures/repeated returns and r13 actual ordinary reload/fresh journal IDs/same v2 storage pass; all-scenario coverage and ambiguous legacy world IDs remain open |
| 6. Inactive receipt and exactly-once aftermath | Partially Satisfied | r12 two authoritative results/native aftermaths consumed once; visible losses/prisoners/loot match, complete XP/event fidelity open |
| 7. Failure, retreat, defeat, capture, death | Partially Satisfied | Join-timeout recovery, r12 knockout/victory and r14 connected pre-battle disconnect -> Idle/exact restore/no outcome/durable abandonment pass; combat disconnect/other outcomes open |
| 8. Cleanup and repeated battles | Partially Satisfied | r12 two full field cycles in the same PID reuse one service; native Logout/Idle and fresh second join pass; all-scenario/long-run cleanup remains open |
| 9. Remote transitions/background map | Not Verifiable | Existing background implementation retained; integrated host/remote regression not run |
| 10. Preserve b34 base/DLC behavior | Partially Satisfied | No new rendering/spawn changes; new integrated base/DLC runtime regression open |
| 11. All nine supported scenarios; no naval expansion | Partially Satisfied | Shared lifecycle audited; only opt-in field/village interception wired; remaining scenarios/Naval land open |
| Isolated builds/contracts | Satisfied for this stage | Both08 builds, targeted388 assertions/all27 c8b; installed PE ownership/logout/listing signatures pass; clientDEF52E native reload/reuse accepted in r13 |
| Native full cycle, repetition and recovery | Partially Satisfied | r12 two sequential field cycles and r13 two cycles across ordinary reload/fresh journal IDs; r11 timeout recovery; broader failure/scenario coverage open |
| Two-machine test | Not Verifiable | Not performed |
| Measured load comparison | Not Satisfied | No measurements; no improvement claimed |
| English canonical documentation | Satisfied for this stage | Current guide/audit, living maps, r12 RESULT/cleanup and r13 PLAN updated; original foundation sections are historical |
| Distribution/public release | Satisfied | No archives created, modified or distributed |

This is not completion of the requested feature. Preserve the distinction between
implemented pure contracts, source feasibility evidence and native acceptance.

## Exact source/document change inventory

- Added: `Infrastructure/CoopHostBattleParticipationContract.cs`,
  `Infrastructure/CoopHostCampaignCheckpointContract.cs`.
- Added: `Tests/CoopBattleStartup.ContractTests/HostBattleParticipationTests.cs`.
  Updated that project's csproj and Program.cs to link/run the contracts.
- Added this canonical guide. Added narrow navigation/scope notes to README,
  ARCHITECTURE, CODE_MAP, RUNTIME_FLOWS, INVARIANTS_AND_RISKS, BUILD_TEST_DEBUG and
  CAMPAIGN_MAP_AUTOMATIC_LIFECYCLE in `docs/ai/`.
- Existing runtime owners, scenario adapters, module descriptors, rendering,
  network protocol, installed modules, saves and launch configuration are unchanged.
- RELEASE_PACKAGING and the two-PC release-test guide are intentionally unchanged:
  no distribution change or new runtime acceptance evidence exists.
- `git diff --check` passes. Existing tracked-file edits are narrow insertions;
  no line-ending rewrite, staging, commit, branch operation or package creation
  was performed.
