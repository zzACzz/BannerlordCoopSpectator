# Ordinary campaign battle test queue

## Field and village battle header

The November 26 client `427B92A8` uses the existing campaign power bar and
banner presentation for validated ordinary field and village battles. Both
mission construction routes share the same scene-bound rule. On the previous
client, a fixed child index pointed to the spectator hint in the installed
multiplayer HUD instead of the stock power bar. The replacement could never
bind on field or village scenes. The client now binds the stock team header,
power bar and multiplayer morale panel visibility directly. Once the campaign
view has current power data, it replaces those top elements. Loss of readiness
or view teardown restores the native visibility.

The Ostican wall assault uses the separate campaign view without the
multiplayer header replacement. Check its current presentation during the
scheduled siege run. In field and village runs, verify a single top bar with
both banners after joining and confirm power updates as troops are lost.

Both isolated builds, the battle-power contracts, three compiled route checks
and 28 focused checks of the installed template and native view-model passed.
The dedicated binary is `22E9FD8E`. Installation verified 75 saves. The game
and server remained closed during this work.

The compiled client also passed a fixture replay using seven captured battle
rosters. The production topology path built, accepted and activated each
message. The header view was installed once for the base field scene
`battle_terrain_026` and War Sails village `vlandia_village_l`. A scene mismatch
did not register the view. The same call left the city siege, citadel, night
hideout, sortie and engine ambush on their existing presentation routes.
This replay verifies registration and scope before a mission is rendered.

## Ostican follow-up, 2026-11-26

The War Sails Ostican wall assault automatically joined the dedicated server,
fought through an attacker win and wrote its authoritative result. The server
observation pins the archived roster and result SHA-256 values to the same
opening as the protected campaign save. The game was closed with the checkpoint
still pending, before result application. The wall outcome has no keep stage.

The protected save recorded `MainPartyFood=-113.35` from before 813 members
deserted. The installed engine recalculated the starving party's balance for
1,454 members during its first paused update. The native code and archived
inputs yield `-72.70`. The original trace captured the hunger event 127 ms
before the fingerprint rejection, without printing the live balance. The
restored campaign clock matches the saved ticks. The new checkpoint code
compares the exact restored campaign before that update, releases the loading
overlay on terminal failure, and retains a server-verified result beside its
checkpoint until normal completion. `COOPSPECTATOR_HOST_RESUME_PROGRESS_TRACE=1`
enables one pre/post-update diagnostic for an owned restore.

The wall deployment controller mounts before initial spawn. It waits for the
native teams and peer roster acknowledgements before initializing both sides,
retains each side's machine points and closes deployment after commander
confirmation. The separate battle start releases the pre-battle hold. Zeonica
in the base profile reproduced the original premature finish. The daytime
hideout opener now passes a copy of the selected roster to the native supplier,
whose queue preparation removes entries from its input.

The follow-up was performed without launching the game or the dedicated
server. Client `931B6A3B` and dedicated `22E9FD8E` passed both isolated builds,
all 28 contract projects and 36 targeted checks against the installed engine
assemblies and the original Ostican archive. Installation verified five
module copies and all 75 save hashes. The next live acceptance covers Ostican,
a base town and fortress assault, the citadel in War Sails, and the daytime
hideout. Compare both commander sides and include a starving-party field
return. Guest source review checked connection-scoped snapshots and commander
authority, late possession, and the host result acknowledgement that returns
connected guests to the map. The original
Ostican result remains available for separately verified recovery. This
candidate changes the normal return and retains pending results for recovery.

### Current save preflight

Both installed modules match the current November 26 builds. The newest client and
dedicated game logs are from November 21. The normal launcher has the
required module files for its base and War Sails profiles.

The incomplete field checkpoint owns world `7xZrJ2ZNlNVA`. All 46 ordinary
saves in that world are blocked at new battle reservation, including the
named Zeonica, fortress, daytime hideout, citadel and engine-ambush fixtures.
The archived server log records a field victory and a result file. The live
and archived server observations are byte-identical and end before result
publication, with an empty completed battle key and result SHA-256. The
checkpoint and result should stay preserved for separate recovery.

The incomplete Ostican checkpoint owns War Sails world `oZqSfV01Ya50`, with
nine ordinary saves including the named fleet fixtures. For Ostican the
retained server observation does contain the completed roster key and the
matching SHA-256 of the archived attacker victory. That establishes stronger
result evidence for this checkpoint. A normal campaign reload only resumes
an owned live transition. It will not apply either archived result on restart.

`8.sav` is an independent base fixture with a completed checkpoint. The
serialized party and encounter both point to `hideout_mountain_2` at encounter
start. The installed settlement data maps it to `mountain_hideout_004_sv`, a
supported daytime scene. The daytime attack menu and cohort remain live checks.
`Тест доповнення.sav` is an independent War Sails world. It has no ships, active
encounter, or siege camp and can serve as a campaign baseline.

All 18 independent ordinary save payloads were checked. None has a staged
fortress assault, town assault, or War Sails citadel. Base setup candidates
include `7.sav` near Garontor Castle, `3232323.sav` near Varagos Castle, and
`33.sav` near Amprela. Their positions were matched to the installed campaign
map. Their current diplomacy and siege menus still require the game.

For the next opening commander on a wall, look for native armies ready,
commander deployment accepted without a spawn queue, and battle active after
separate confirmation and start input. A deployment skip can be legitimate
for a late-joining commander after confirmation. For return, match joining,
combat, restoration, and exact result application by battle instance across
the host and dedicated logs.

Run each campaign with its matching game content profile. The land acceptance
matrix below covers both the base profile and War Sails. Naval cases use War
Sails. The combined build uses the same client and server binaries for both
profiles. Close the game and its owned server normally before switching
profiles.

Use [Launch-CoopCampaign.cmd](../../scripts/Launch-CoopCampaign.cmd) and choose
B for the base campaign or N for War Sails. Start the dedicated server from
within the campaign. The two profiles include the official Multiplayer module
in the same order as the successful naval runs. After the first land fight,
keep the server running and load or enter the next land encounter. Record
whether the host is connected automatically on the same server process.

The [historical pinned fleet launcher](../../artifacts/ordinary-host-entry-build/ballista-2v3-repeat/CoastalHostLauncher.exe)
records the equipped 2v3 fixture. Its pinned client and server hashes are for
an older installation. Use the normal launcher for the current build. The earlier
coastal playtest verified helm, rowing, boarding, victory and return. The last
equipped run confirmed selection of the main hero and two replacement fighters,
ship removal and restoration during deployment, and application of the battle
result. See the [deployment controls record](../../artifacts/verification/naval-deployment-controls-20261115/RESULT.md)
for the current build and remaining live checks.

The [file-only fixture audit](../../artifacts/runtime/scenario-acceptance-20261105/FIXTURE_AUDIT.md)
records historical land save hashes. The eight named land cases and the second
engine-ambush candidate were rechecked on 2026-11-16 and match those hashes.
Verify actual menus and troop composition in each run. The historical r21
launcher pins older binaries.

## Land profile

| Order | Battle | Fixture and verification |
| --- | --- | --- |
| 1 | Village | Start with `Атака на поселення`, which reproduced the deployment regression. Choose personal attack, select the commander and check that Deploy advances to formation placement. Finish combat and return through the loot and raid menus. Repeat with a regular fighter using `coop_test_village_r21`. |
| 2 | Field | Load `test smal fight`. Attack the forest bandits in person. Check commander and fighter selection, deployment, prisoners and loot. |
| 3 | Daytime hideout | Load `Атака на логово день`. Choose the daytime attack, record the selected troops and check the boss phase. |
| 4 | Night hideout | Load `Атака на логово ніч`. Choose the night ambush. Check the sentry routes, selected companions, call for troops, and boss phase. |
| 5 | Siege assault | Load `Осада міста`. Lead the attack on Zeonica. Check deployment, the wall-stage result and the campaign return. If the defenders retreat to the keep, continue the fight there on the same server. |
| 6 | Sally out | Load `Контраатака при облозі`. Confirm the menu offers a counterattack against the besieging army. |
| 7 | Siege-engine ambush | Load `Початок атаки на машини` or `Атака на машини`. Choose the attack on siege engines. Compare their state on return. |
| 8 | Lords hall | Load `Битва в цитаделі` or continue from a successful wall stage. Check the chosen troop roster and the hall result. |
| 9 | Siege relief | Use a save with the player's army outside a friendly besieged settlement and with the relief option available. A matching fixture is still needed. |
| 10 | Town tournament | Use a base campaign in a town with an active fight tournament. Join from the arena menu and compare the bracket result and prize after return. An active tournament save has yet to be identified. |

## Land acceptance in both content profiles

The 2026-11-21 read-only save audit found all seven preferred files below and
matched their historical SHA-256 values. Their saved module lists contain the
base campaign modules. No matching War Sails saves were confirmed by the audit.
Record the exact save and active module profile for each run. Current menus,
troop selection and full results require live verification.

The 2026-11-21 War Sails host log (process 4388) and dedicated log (process
19656) show four completed results: open sea 3v2, coastal 4v1, field on
`battle_terrain_p`, and village on `vlandia_village_l`. The same dedicated
process dispatched all four battle endings. The host applied each result and
continued the campaign. The naval maps both reached active combat. The logs
contain naval deployment results but lack individual active naval order
decisions, so they cannot establish why a specific movement order stopped.

The 2026-11-21 base-profile run used host process 10764 and dedicated process
47616. The Zeonica siege on `empire_town_d` opened and reached active combat.
The host played the defending commander and reported that its placement
stage was skipped. The server suppressed the stock deployment controller,
the native mission marked deployment finished at initial spawn, and the
commander request bypassed the deployment screen through the finished-stage
branch. The host applied the attacker win and restored the campaign at
15:56:11. The result was final and offered no keep continuation.

The following field battle on `battle_terrain_029` joined automatically on
that server. The host entered the defender's deployment and gained control.
The client last processed mission traffic at 15:59:46. The dedicated server
published its result at 16:00:25, while the client remained on the combat
frame. The host did not record a field result or a campaign return. Windows
sleep began at 16:07:20 and the lobby certificate failure was logged on wake
at 16:45:59. Both occurred after mission traffic had stopped. The host closed
without saving with the user's approval. The dedicated process had already
exited. Record these as separate deployment and client stall failures.

Both runs loaded the same client and dedicated assemblies (installed SHA-256
prefixes `720C83E4` and `50B4CD85`) on Bannerlord 1.5.7.125802. The last field
mission message came from the commander's order interface. The dedicated log
then recorded the commander's removal and the host moving to spectator. No
matching host memory dump was found. The order interface and commander removal
are observations for reproduction. The blocking call remains unknown.

The unresolved field checkpoint and the pending server result share the same
battle instance. The named base fixtures in this queue belong to that checkpoint's
native campaign world. The checkpoint guard prevents a second opening in that
world, and the no-result recovery path rejects a matching pending result. Use a
different world for an independent control and retain the existing result and
roster before starting any new battle. The current normal release has no
restart path that can acknowledge and apply this completed result to the
protected campaign. See [checkpoint ownership](../../Campaign/CoopHostCampaignCheckpoint.cs)
and [the recovery guard](../../Campaign/CoopHostCheckpointRecovery.cs).

An ordinary save loaded by the operator reached the field encounter outside
Vostrum at 18:47. The host captured 30 attackers and 44 defenders for
`battle_terrain_029` and wrote the new roster. The checkpoint constructor then
blocked the opening before dedicated battle dispatch or host connection. The
existing unresolved checkpoint and the original pending result were retained.
This retry confirms that another ordinary slot in the same campaign world does
not permit the protected checkpoint to be replaced.

An independent base world reached a field battle outside Diathma without a
preceding siege. The host automatically joined `battle_terrain_biome_130`,
selected the attacking commander, completed formation placement, and gained
control during the 123-versus-104 engagement. Combat started at 18:56:04.646.
Host mission traffic paused between 18:56:18.373 and 18:57:01.840 while the server
continued mission ticks. The operator reported a frozen frame. Host processing
resumed near an order-interface action and loss of window focus. The logs do
not identify which event, if any, caused the recovery. The server recorded the
attacker win at 18:58:53, the host applied the result and restored the campaign
at 18:59:21, and the same dedicated process reopened the map. This run completed
with a prolonged interruption. A local process dump opened in the debugger,
but was captured at 18:58:42, after host mission traffic had resumed.
The Windows Application and System event windows around both field stalls
contained no matching game hang, graphics driver, hardware, or power event.

The same dedicated process accepted the next campaign map, and the operator
reached `hideout_seaside_3`. Selecting the 15-person daytime assault cohort
failed at 19:07:41 before checkpoint reservation or battle dispatch. The
installed native troop supplier consumes matching entries from the passed
priority roster in place. The daytime opener gives it the actual selection and
then compares the prepared troop IDs with that mutated selection. The stock
mission also limits the first spawn phase to the original selection count.
The nighttime opener takes a different attacker roster path. See
[the hideout opener](../../Campaign/CoopHostHideoutOpening.cs).

The operator entered a different hideout for the night run. The same host and
dedicated processes automatically opened `forest_hideout_004_sv` and gave the
host control of the sole infiltrating hero. The server activated 14 sentries
and retained 39 allies for reinforcement. A sentry raised the alarm and the
hero was defeated during stealth. The dedicated server published the defender
win at 19:12:49, and the host applied the result and restored the campaign at
19:13:10. This validates entry, stealth combat, and the defeat transition.
Reinforcement, the boss encounter, and the victory transition remain open.

Morenia Castle initially showed the native enemy-alert cooldown. After the
cooldown expired, the ambush option prepared `empire_siege_001` with terrain
type `SiegeAmbush`. The host rejected the opening at 19:17:56 on the same
unresolved world checkpoint as the Vostrum retry. The dedicated server did not
receive an ambush command. This verifies the native entry and the shared
checkpoint block. Live ambush combat and siege-engine writeback remain open.

With the operator's approval, the interrupted checkpoint was temporarily
isolated and Morenia was retried from the 240-troop fixture. The dedicated
server opened the ambush and the host joined automatically. The server sent
`BattleDataReady=True` for side selection, and the client confirmed all
156 expected agents present. The client stalled on troop visual preparation
before side selection. The pre-selection gate checks live weapons
and visuals separately from agent presence. The client logged three living
hero agents with banner items where the exact equipment contract expected
crafted weapons. Its overlay preserved those active weapon slots. The logs
show a local selection barrier with no battle result. Historical completed
Morenia runs used the same total armies with a 150-unit battle-size budget
and 30 initial agents. The current retry used the full 1041 available troops
as its budget and materialized 156 initial agents. Those runs also used
different native and mod builds, so troop count alone is not an explanation.
Both roles registered the four crafted item names, and the host decoded
four StoryMode banner objects from stock spawn packets in their place.
The exterior siege selection gate rejected those live weapon slots. See the
[exact substitutions and native evidence](CAMPAIGN_CRAFTED_VISUAL_RESOURCES.md#2026-11-21-battle-equipment-mismatch).

A navigation-only client visited Morenia Castle and then Zeonica. It reached
the campaign siege menus, then shut down at 19:42:56 before a new dedicated
server or battle opening. Use the earlier Zeonica run for the city-siege
result. The castle assault remains unverified.

After the game closed, the original checkpoint record and service save were
returned to their live paths. Their SHA-256 hashes, and those of the shared
roster and result files, match the pre-isolation backups. The temporary hold
paths are absent. The original pending field result and matching session
files remain archived separately from the pre-isolation shared files.

At 20:31:23, the standalone Morenia citadel fixture resolved
`empire_castle_keep_a_l2_interior` and captured 19 attackers and 27 defenders.
The original field checkpoint stopped the opening. A later approved isolation
enabled a fresh citadel run. Host process 34336 joined at 20:40:46 and controlled
attacker agent 30 at 20:41:02. Dedicated process 21260 initialized the selected
19-attacker and 27-defender cohort and entered active combat at 20:41:04.767.
On the host client, companion agent 29 received two banner objects in place of
crafted weapons. Its creation and wield handlers raised index exceptions. The
host then crashed in `TaleWorlds.Native.dll`. The native dump identifies the
same agent by index and position. The server stayed alive after the 20:41:24
host disconnection and produced no citadel result.
[Equipment and crash evidence](CAMPAIGN_CRAFTED_VISUAL_RESOURCES.md#2026-11-21-battle-equipment-mismatch)

The corrected pair (client `CBDAEE76`, dedicated `8819288C`) completed the
standalone Morenia citadel from the same save. The server accepted the item
identity proof at 21:18:31.472, and the host accepted Halgard's exact weapons.
The host applied the terminal hall result at 21:20:01.826 and entered the
settlement aftermath menus. The next opening on the same server was a
SallyOut and also passed the item identity check.

The SallyOut host paused for about 295 seconds after a Charge order. The
dedicated server completed the battle during the pause. The full host dump
shows the order and formation UI on the same call stack with 15,825 orphaned
order models subscribed to the order and selection events. The installed
callback type lacks `RefreshVisuals`. The local replacement routine requires
that member after constructing each model and abandons the unsuccessful
model without unregistering it. The test also recorded 169 infantry moving
from the infantry slot to the slot already containing 82 ranged troops
during commander deployment. Diagnose the initial formation policy separately
from the proven order callback leak. Evidence is in
`.codex_tmp/item-id-live-20261121/sortie-formation-stall`.

The next commander-order candidate checks callback and UI compatibility
before constructing a replacement, limits attempts to one per native model,
and keeps the native model when the requested callback contract is absent.
The order bar stages and verifies its new movie before releasing the old
movie. Rejected or retired models detach their own subscriptions from their
captured mission, team, controller, and formation rows. Stock teardown owns
the committed model with scoped cleanup for that model.

Client `8D5846BB` and dedicated `D639AAA9` compiled and were hash-verified
at install. Battle startup contracts and seven isolated order-bar binding
cases passed. The live retest used the original `Початок атаки на машини`
save and the gate sortie on `battle_terrain_biome_097`. Client 24340 and
dedicated 50132 worked through automatic entry, five minutes of combat, a
final attacker win, and campaign application at 22:25:25.404. The largest
client battle-time sync gap was 2.062 seconds. Three Charge orders and the
other sampled orders kept the three handler counts at 1, 3, and 4. The
incompatible callback contract left the stock order model in use.

In the no-input deployment check, six ranged troops began in the infantry
slot. Mounted normalization transferred those six to ranged, giving separate
163 infantry, 88 ranged, 62 cavalry, and 33 horse archers. Dedicated formation
counts at battle start matched the client audit. The previous mass transfer of
169 troops did not recur. No formation assignment policy was changed by this
candidate. Evidence is under
`.codex_tmp/commander-order-live-20261121/evidence`.

The same client and dedicated processes also completed the Morenia
siege-engine ambush. The server verified the item map at 22:27:48.194.
The host joined `empire_siege_001`, accepted the exact hero weapons, and
started combat at 22:28:06.183. The server published a final defender win
at 22:31:16.842. The result records the ram at 4010 of 5000 health and the
siege tower at 0 of 5000. The host applied the result and restored the
campaign at 22:31:32.192. All 25 order lifetime audit records across
the sortie and ambush showed 1 selection, 3 order, and 4 formation
handlers. The original four service and bridge files were restored and
hash-verified after both processes closed. The two results and logs are
retained under the evidence path above.

To verify a wall-to-citadel continuation, also play a wall assault in the same
settlement and retain its non-final result with `DefenderPushedBack=True`.
Confirm the hall result applies that prior wall stage and completes the siege.
The standalone citadel fixture starts after the wall stage.

| Case | Base candidate and saved state | War Sails fixture | Scenario checks |
| --- | --- | --- | --- |
| City siege assault | `Осада міста.sav`, v1.4.7. The historical queue identifies Zeonica. The saved main party has no active encounter yet. | Needed | Lead the assault. Verify host entry, side and fighter selection, commander deployment, siege engines and wall combat. Continue to the keep when offered. |
| Castle siege assault | `Облога фортеці.sav`, v1.4.8. The saved main party has no active encounter yet. | Needed | Identify the besieged castle and lead the assault. Check deployment, ladders or towers, gate access, casualties and campaign ownership after victory. |
| Citadel or lord's hall | `Битва в цитаделі.sav`, v1.4.7. The encounter points to Morenia Castle with an active siege and a waiting battle. Inspect the keep continuation menu. | Needed | Record the selected cohort before entry. Confirm only that cohort participates, the chosen fighter is controlled, and the hall result resumes the same campaign siege. |
| Siege-engine ambush | `Початок атаки на машини.sav`, with `Атака на машини.sav` as the alternate, both v1.4.7. Both place the main party in besieged Morenia Castle at encounter Begin. | Needed | Choose the engine attack. Record engine types and durability before combat. Damage an engine, withdraw through the native result flow, and compare its campaign state. |
| Daytime hideout attack | `Атака на логово день.sav`, v1.4.6. The saved main party has no active encounter yet. | Needed | Choose the daytime attack, record its selected troops, gain control of the chosen fighter, and complete the boss phase and rewards. |
| Night hideout ambush | `Атака на логово ніч.sav`, v1.4.7. Main party and encounter are at `hideout_forest_11`, encounter Begin. | Needed | Choose the night option. Check the chosen companions, stealth start, sentries, troop call and boss phase, then compare campaign casualties and rewards. |

For each profile, launch with `Launch-CoopCampaign.cmd` using B or N, load its
fixture, and start the dedicated server through the campaign menu. Enter the
encounter through its native attack option. Confirm that the existing host
window joins automatically.
Select the commander on the first pass and a regular fighter on a separate
repeat. Complete the scenario's native deployment stage where it exists, then
start combat. Record the exact battle ID, selected entry, scene and phase when
entry or control fails.

After combat, compare casualties, selected cohort, engine damage, ownership
and rewards where applicable. Finish prisoners, loot and encounter menus until
the host reaches the global map. Keep that server process running and enter
another battle in the same profile. Record both battle IDs and the server
process ID. After both results, verify an ordinary save and reload preserve the
campaign outcome. Preserve the original fixtures for repeats.

The current host validation scope covers ordinary fleet battles and the
specified land cases. Guest compatibility is a source review in this round.
The game routes guests through per-connection readiness, side, and fighter
selection. Navy uses fleet acknowledgements, siege and ambush wait for their
scene objects, and the keep uses its assigned cohort. The host starts combat
and owns the campaign results. Additional players have a native connection
and replicated map return, with actual remote play still unverified.
Normal battle close and the next mission require host acknowledgement of the
exact result. A host stall before that acknowledgement can hold connected guests
in the previous mission. The base field log records one remote connection that
received topology and disconnected before the host stall. It contains no guest
control or completed guest transition. See [mission lifecycle](../../Infrastructure/CoopCampaignMissionLifecycle.cs).

The historical r21 queue and fleet launcher pin older installations and open
the normal game menu. Their save names identify the intended fixture for the
operator to load. The reviewed automation runner's `Record` and
`DedicatedSpawnSmoke` commands cover field capture and isolated field spawning.
The current launcher plus native encounter menus provides the entry path for
these siege and hideout runs.

## War Sails profile

| Order | Battle | Fixture and verification |
| --- | --- | --- |
| 1 | Open sea, one ship against one | Save before a regular encounter in open water. Use small crews that fit on the main decks and stock equipment. Verify the host can take the helm, steer and close on the anchored opponent. With an eligible target at the helm, R orders grappling. Verify both crews stay on their decks and the host crosses the working boarding bridge. Complete the fight and compare casualties and ship damage with the restored campaign. |
| 2 | Open sea, one attacking ship against two | Put two ships of the same hull on the defending side if possible. Damage one and check the two ship records after returning. |
| 3 | Open sea, two attacking ships against one | Repeat the asymmetric test in the other direction. Check attacker crew assignment and casualty ownership. |
| 4 | Open sea, equipped two ships against three | Use `Битва з балістою`. Choose the commander. Move part of one troop type using the Party quantity slider and check that the type appears once for each ship. Book the transferred crew and use the general slider to move unbooked fighters in both directions. Verify the booked fighters stay aboard. Lock a ship and confirm neither slider can change its crew, then unlock it. Pick one hero portrait and set both captain slots. Verify neither assignment moves the hero. On a repeat, transfer the controlled hero, leave the vacated hull in reserve through H and check its health and upgrades after campaign return. Verify ballista operation with both ships active. |
| 5 | Coastal waters, one ship against four | Use `Бій 1 проти 4 кораблів меню`. The coastal fixture was used to verify rowing, helm, boarding and campaign return. [The latest confirmed progression run](../../artifacts/verification/coastal-combat-xp-aftermath-20261113/native40540/RESULT.md) verified hero experience after an ordinary save and reload. Compare the five hulls, reserve and casualty ownership, and verify grappling cancellation before attachment. |
| 6 | River | Network entry is implemented. Verify the exact campaign scene, shared spawn path, river water, both fleets, fighter selection and campaign return. |
| 7 | Under a bridge | Network entry is implemented for the matching official scene registration. Verify deployment at the crossing, navigation and boarding, fighter selection and campaign return. |
| 8 | Naval raid | Launches by default (`COOPSPECTATOR_HOST_NAVAL_RAID=0` keeps it on the host). Start the server from the campaign. Verify commander and regular fighter selection, H, landing, combat on shore and exact campaign return. With 2-3 ships verify the deployment crew panel (captains, crew transfer, crew lock), a captain commanding several ships after the start and the `Delegate Command` toggle. Use a normal coastal raid first. Repeat with an interrupted raid that brings a village relief fleet in from the sea after looting has begun. Check both host placements when matching fixtures are available. [Scene verification](../../artifacts/naval-resume-20261116/RESULT.md#naval-raid-scene-admission). |
| 9 | Port blockade and sortie | Both campaign event types are admitted through fleet battle. Run each with the original port and verify selection, allied party ownership, fleet outcomes and the port's campaign continuation. |
| 10 | Fleet battle inside a village raid | Implemented, never run live, launches only with `COOPSPECTATOR_HOST_NAVAL_RAID=1` (`CoopOpenSeaOpening.RaidFleetLaunchEnabled`; `Launch-CoopCampaign.cmd naval --raid` sets it). Stock `MenuHelper.EncounterAttackConsequence` opens `OpenNavalBattleMission` for a `Raid` map event when looting has begun and every healthy mobile party on both sides is at sea. The host must be on the raider side without being attacked directly: join an AI raid from the sea or sail in an army whose leader raids, then wait for a relief fleet to join the defenders. The opening records `RaidFleetVillageId`, keeps event type `Raid` and uses the ordinary fleet arena. Verify fleets, crews, ship outcomes and that the raid continues or ends as in stock. |

Storyline set pieces call `NavalMissions.Open*` directly and have no network
opening. `BattleDetector` recognises any stock naval battle that owns no
protected opening by `NavalShipsLogic` (reason `naval-native-mission`), sends
nothing to the dedicated server and tells the host to play it alone.

Naval raid capture accepts the stock troop supplier model and the story
campaign wrapper `StoryModeTroopSupplierProbabilityModel` over it
(`CoopOpenSeaOpening.IsStockRaidPriorityModel`). Any other model keeps the raid
on the host and shows the player which model blocks it. Live run 2026-12-12 failed here in a story campaign before this rule.

Raid shore defenders: stock `TeamAINavalRaidDefenderComponent.
OnUnitAddedToFormationForTheFirstTime` adds the campaign behaviour set only
off-network; under `GameNetwork.IsServer` it adds the multiplayer set, and
`TacticNavalRaidDefense.Defend` then throws `MBException: Behavior weight could
not be set` as soon as the village scene has an eligible choke point (dedicated
crash 2026-12-12 on `vlandia_village_m_navalraid`, 21 raiders against 37
militia). `CoopOpenSeaDuelArena.AdaptRaidDefenderBehaviors` routes an owned raid
to the campaign set. Confirmed live 2026-12-12: the raid ran to its result.

Raid orders: a raid is commanded on land with the stock `OrderController` and
stock order packets, not the ship order message. Server
`CoopOpenSeaDuelArena.ResolveRaidOrderRole` grants role 1 to the campaign
commander of a side from the deployment phase, over all regular formations of
the team. `AllowStockNavalOrderPacket` passes stock order packets only after
the battle start and only from a peer holding a role (`HoldsRaidOrderRole`);
`CommanderDeploymentMissionNetworkComponentPatch.TryResolveOrderLease` skips
naval arenas because raid village scenes match the land scene test. The client
adds `NavalOrderTroopPlacer`, `MissionFormationTargetSelectionHandler` and
`CoopNavalOrderView` in a raid too and keeps the stock team controllers
(`CoopNavalOrderView.EnsureControllers`). Orders come from stock
`NavalRaidVisualOrderProvider`. Orders after landing confirmed live 2026-12-12
with one ship; orders from the battle start and ground-point orders
(`NavalOrderTroopPlacer.CanUpdate`) not yet run live.

Raid deployment and captains (never run live): the stock campaign raid has no
order-of-battle screen and no captains. A raid commander with two or three
ships gets the fleet crew panel in the deployment phase
(`CoopOpenSeaDuelClient.IsFleetDeploymentPresented`): captain per ship, crew
transfer and crew lock. Ship placement, facing, reserve and auto-place stay
sea-battle only (`CanPlaceDeploymentShips` is false in a raid; server
`ReceiveNavalOrder` admits only `DeploymentCaptain`, crew transfers and
`DeploymentSetCrewLock` in a raid). The raid deployment menu holds only
`Assign Captain` and `Transfer Crew`
(`CoopOpenSeaOrderPresentation.ShowRaidDeploymentOrders`); a single-ship
commander gets the order menu at the battle start. A moved AI troop gets the
shore point of its new ship (`RetargetRaidLanding`, stock
`AgentNavalAIComponent.ActivateSwimToShore`). After the start a ship's
formation belongs to its captain: a player possessing that hero gets role 2
over those formations, otherwise the formation stays AI-led. Each ship's
formation is remembered in `FleetShip.RaidFormation` because a landed crew
keeps its formation after the hull is abandoned. A role-2 sender gets a stock
controller created outside the team-general flag
(`CoopOpenSeaOrderRole.EnsureOwnedController`), else the stock constructor
would hand it every formation.

Captain rule, raids and sea battles (`CoopOpenSeaFleetCommand.Resolve`,
contract test `OpenSeaOpeningTests.VerifyFleetCommand`): one hero may captain
several ships, up to the whole fleet; the commander keeps the ships without a
captain and those he captains himself. Captains take over at the battle start.

Delegate Command in a raid: stock hides `order_toggle_ai` in multiplayer;
`ShowRaidDelegateCommand` shows it in an owned raid. The server runs the stock
`AIControlOn` / `AIControlOff` orders. Formation AI state is not replicated, so
the client shows the state it last requested (`NoteRaidOrder`), cleared by any
other order to the formation and by a changed order authority, as the server
binds a changed role as player-commanded.

Occupied ship stations: a network client never reports remote NPCs as AI, so
stock hides the use key on every taken station, while the server's stock use
handler still releases an AI user for a player. The client offers any ship
station held by a friendly NPC (`CoopOpenSeaStationHandoff.Offers`, applied in
`CoopOpenSeaDuelClient.AllowReplicaStationHandoff`); the ballista keeps its own
rule and the helm additionally needs the mirrored per-player permission. In the
2026-12-12 run the host got no use key on a helm held by a bot and sent no
request; the failing client condition was not recorded. Repeat with
`COOPSPECTATOR_NAVAL_CLIENT_CONTROL_TRACE=1` and read `helm=... disabled=` in
the host log if the key is still missing.

For each naval case, record the campaign save, scenario, player side, ship
identities, party ownership and hull and sail health before starting. Compare
positions and durability on the server and connected client during battle. After
returning, compare hull and sail damage, sunk ships and crew losses against the
same campaign ships and party rosters. Save and reload once to confirm the
result persists and the same result was applied only once. Use a fresh fixture
for the next case.

For case 8, no current save is confirmed to open the authored landing. In the
War Sails campaign, stay afloat and approach Tevea or Zestea near Poros. The
village must be unlooted, have a resisting militia, and belong to a different
faction. Prefer a faction already at war. Bring at least 15 healthy fighters
and shallow-draft ships with room for at least 15. Save on the campaign map
before taking hostile action. Open the village's hostile-action menu, choose
the raid, continue to the encounter and choose Attack. Select ships and troops
in the native menu. If the militia submits without an attack option, try a
village with a larger militia.

For the latest 2v3 repeat, first check that the ship cards have their backgrounds
and that the Party search displays its frame. Drag each ship slider and apply the
new count before assigning a companion to the second independently crewed ship.
After H, confirm the ship advances toward the enemy with its AI companion. The
host's manual orders and helm requests must leave the assigned hull to that
companion. Verify Stop, Engage and Skirmish on a hull under the host's command.

For the fire check, use the equipped White Griffin and aim at the hostile
upper hull or sail. Record the target and whether the hit itself shows a fire
effect. Local hull fire requires a qualifying hit near an authored fire node.
For sails, keep hitting until the sail durability is depleted and then check
the ignition. Compare the result from the helm and the operator position.
The retained result from 2026-11-16
already proves that the burning ammunition reached fighters and that four
hits were credited to the hero. A fighter hit does not establish a hull fire
or sail ignition. Keep the first completed battle's server running for the
next opening, and record one process ID for both.

For the two-machine repeat, keep both clients on the same build. Use the
campaign commander on the host and a regular fighter from the opposite side on
the guest. Confirm that one player's side and fighter selection leaves the
other player's selection intact. After the host starts the battle, check one
station handoff, the same hull and crew positions on both screens, and the host's
campaign return. Record the result for the same opening on both machines.
After the result, leave the guest connected on the campaign-map replica while
the host returns to the original campaign. Start an independent naval encounter
from the host and verify that the same guest connection loads the new mission,
receives the new fighter list, and can gain control again. Record the dedicated
process ID, guest connection, and both battle IDs.

While both players are choosing on the same side, select the same individual
fighter on both PCs and press Deploy nearly together. Confirm the first
request takes that fighter and the other player's picker returns to the
available roster. Confirm the other player can take an exact replacement
without changing the first player's control.

Run a second 2v3 repeat with an eligible companion on the host's side. During
deployment, assign that companion to both hulls using the same portrait. The guest
selects that companion. After H the guest should be able to issue a joint order to
both hulls. When the guest changes fighters or disconnects, the assigned
companion keeps its hulls under AI control. Selecting that companion again
restores the guest's combat orders. With a new setup, clear an assignment before
H and verify that the host can order that hull. With three or four friendly ships,
select a destination in deployment and confirm each other ship's slider
identifies the selected partner and adjusts only the displayed pair.
