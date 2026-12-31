# AI Knowledge Base

PUBLIC NAME (2026-12-10): the mod is shown to players as **Coop Warhost** (module `<Name>` in both
`SubModule.xml` files, the loaded message, the dedicated settings title, the `Warhost.cmd` menu header,
release READMEs, archive prefix `CoopWarhost_` in `scripts/CreateReleasePackage.ps1`). Nothing internal was
renamed: module ids `CoopSpectator` / `CoopSpectatorDedicated`, folders, `CoopSpectator.dll`, namespaces, game
type ids, the `Warhost.cmd` file name and the `WarhostPrepared` folder are unchanged. The rename is safe for
saves and joins: `MBSaveLoad.GetSaveMetaData` stores module ids and `ModuleInfoModel.Equals` compares
`Id` + `Version` only (decompiled 2026-12-10). The installer copies DLLs only, so `SubModule.xml` and
`Warhost.cmd` must be copied to the game and server folders by hand after such a change.

2026-12-10 (branch `feature/map-replica-windows`, INSTALLED (+ `CoopTournament.xml` copied to the game module by hand) `work/claude-build/tourn4`, live-unverified; client A4B9CEE5, dedicated D63380B2; contains stages 2-3; install needs Previous hashes of tourn1 AND manual copy of `Module/CoopSpectator/GUI/Prefabs/CoopTournament.xml`): Tournament stage 4 - bets (host only). Opening schema `Version = 4`: opening `LeaderboardMax`, `MaximumBet` (native GetMaximumBet: 150 x DeepPockets bonus), `HeroGold`; participant `Level`, `LeaderboardWins`. `CoopTournamentSession`: `BetOdd` ports native `TournamentBehavior.CalculateBet` for the current round (clamp 1.1..4, floor to tenths, 0 once the hero is eliminated); `TryPlaceBet(match, host, amount)` only right before a match the hero is in, per-round limit `MaximumBet`, total limit `HeroGold`; `Expected += (int)(odd * amount)`, zeroed on elimination. Result `CoopTournamentResult.Bets` = ordered `{matchNumber, amount}`; `TryValidate(opening, out eliminatedRound, out stake, out payout)` REPLAYS bets with the same session rules, so the host recomputes money itself and never trusts server totals. `CoopHostTournamentOpening.ApplyResult`: stake leaves the hero (capped by current gold), goes to the town if eliminated, payout paid if the hero seat won (native order). Network: action `PlaceBet` (ActionRange 0..8, amount in the Team field, TeamRange -1..65535); menu state `Bet` (`CoopTournamentBetState`, host only). Client: stock bet box/window of `CoopTournament.xml`; slider writes `WageredDenars` through `LocalSetter`, `ExecuteBet` sends the amount. Known limits: guests see no bet box; gold shown is opening gold minus bets (campaign is suspended); money is applied only when the result is applied after the tournament.

2026-12-10 (branch `feature/map-replica-windows`, SUPERSEDED by tourn4 (never installed) `work/claude-build/tourn3`, live-unverified; client A90EA119, dedicated 7AB54F64; contains stage 2 too; install needs Previous hashes of tourn1 AND manual copy of `Module/CoopSpectator/GUI/Prefabs/CoopTournament.xml`): Tournament stage 3 - skip round / skip all / leave. Opening schema `CoopTournamentOpening.Version = 3`: each participant carries `Skills` (order `CoopTournamentOpening.SkillIds`: OneHanded, TwoHanded, Polearm, Bow, Crossbow, Throwing, Riding), captured in `CoopHostTournamentOpening.CopyBracket`, required by `CanOpenArena`. `CoopTournamentSession.TrySimulate(match, host, power, random)` ports native `TournamentFightMissionController.Simulate` (hero's team forfeits first; attacker `turn` cycles, random enemy target, defence -= attack until removed; guard forces an end) and records ordinary removals, so `CoopTournamentResult.TryValidate` and host `ApplyResult` are unchanged. `CoopTournamentArena.SimulationPower(seat)` ports `CharacterObject.GetSimulationAttackPower` from captured weapons+armor+skills (native ammo bonus is dead code and is omitted; NaN defence of unarmored fighters replaced by base 4000). Actions appended: `SkipRound`, `SkipAll`, `Leave` (ActionRange 0..7). Server rules: host only, between matches; Skip/SkipAll refused while the hero is in the current match (native rule), SkipAll stops at the hero's match; Leave simulates everything left, then publishes the result (campaign) or ends the mission (standalone). Menu state `CanSkip`/`CanLeave`; client Leave asks the native forfeit confirmation (`str_tournament_forfeit_game`). Known limits: old fallback menu has no skip/leave buttons; no leave during a running match; bets are stage 4.

2026-12-10 (branch `feature/map-replica-windows`, SUPERSEDED by tourn3 (never installed) `work/claude-build/tourn2`, live-unverified; client 1C7CA11B, dedicated 055292C2; install needs Previous hashes of tourn1 AND a manual copy of NEW prefab `Module/CoopSpectator/GUI/Prefabs/CoopTournament.xml` to the game module): Tournament stage 2 - campaign-style between-match screen. `CoopTournament.xml` is a generated copy of stock SandBox `Tournament.xml` (sub-prefabs Tournament.Round/Match/Team/Participant and brushes come from the SandBox module the guest already loads) with: Watch `IsEnabled=@CanWatch`, Skip/SkipAll `IsVisible=@CanSkip`, Leave `IsVisible=@CanLeave`, bet box `IsVisible=@CanBet`, plus a `CoopSeatSelection` panel (Teams -> Seats, commands ExecuteJoin/ExecuteSelect/ExecuteSpectate). Data: server `CoopTournamentArena.CreateScreen()` -> `CoopTournamentMenuState.Screen` (`CoopTournamentScreenState`: names, portrait codes built once via `CharacterCode.CreateFrom(armorCode, body, ...)`, `CoopTournamentSession.DescribeRounds()` with native match states 0 unfinished/1 current/2 over/3 active). Client `UI/CoopTournamentMenuView.cs` applies `CoopTournamentScreenPresentation.Build(...)` (native TournamentVM property names) to a detached `CoopCampaignAftermathVM`; commands map Join->Fight, Watch->Watch, Leave->Close. Fallbacks: if the menu JSON exceeds 96x256 B the server drops `Screen`; if the movie fails to load the old `CoopTournamentMenu` is used for the rest of the mission. Known limits: Skip round and bets hidden (stages 3-4); participant scores empty; layer is rebuilt on every menu state (portraits may flicker); JSON size with 16 portrait codes not measured live. Tests: `TournamentScreenTests.cs` (map prototype project), `ValidateScreenPresentation` (battle startup project).

2026-12-10 (branch `feature/map-replica-windows`, INSTALLED `work/claude-build/tourn1` (+ menu prefab copied by hand), live-unverified; client E99BBAA3, dedicated 5224FD07): tournament rework stage 1 of 4 (user target: host and guests pick a side, then a fighter; native-looking between-match screen; skip/leave; betting). DECISION by user: campaign rewards and `HostEliminatedRound` follow the HERO SEAT (`Opening.HostParticipantId`) whoever drives it, so `CoopHostTournamentOpening.ApplyResult` is unchanged. Stage 1: `CoopTournamentSession.TrySelectSeat` reserves an exact participant id; the host defaults to the hero seat, may move/spectate (`_hostVacatedHeroSeat`, reset each match), the vacated hero seat opens to guests or a bot; `DescribeSeats` -> `CoopTournamentMenuState.Seats`; new `CoopTournamentAction.SelectSeat` (appended; command `Team` field range widened to -1..16, so old and new builds cannot play tournaments together); `CoopTournamentMenu.xml` shows fighter buttons under each team for everyone. INSTALL NOTE: `Install-CoopVerifiedBuild.ps1` copies DLLs only - the changed `Module/CoopSpectator/GUI/Prefabs/CoopTournamentMenu.xml` must be copied to the game's `Modules/CoopSpectator/GUI/Prefabs` by hand. Native facts: `FightTournamentGame` max 4 teams x 4 fighters; native leave = `TournamentBehavior.EndTournamentViaLeave` (skip-simulate all remaining matches); bets: `PlaceABet`, max 150 (x DeepPockets), paid only if the hero wins. Remaining stages: 2 stock `Tournament` movie on a detached VM, 3 skip round / leave, 4 betting (opening schema 3 + result writeback).

2026-12-10 (branch `feature/map-replica-windows`, BUILT `work/claude-build/anchor1`, NOT installed, live-unverified; client 85996772, dedicated unchanged BA32136B): guest saw an empty replica while the host sat on prisoners/loot after a battle the host fought in. Proven in VVS and two local host logs: `HostBattleParticipation: ApplyingAftermath` is followed by `capture:aftermath-anchor-unavailable` until the host returns to the map. Cause: host participation ends and reloads the campaign (`ResetApplicationTickPublisher` + new publisher/session), and the contract goes RestoringCampaign -> ApplyingAftermath in one step, so PartyState opens before any MapState frame fed `CoopCampaignAftermathMapAnchor`. Fix: `CoopHostBattleAction.ApplyResult` (issued once per phase) now verifies/rebinds immediately but defers the apply itself via `_applyPending` until `CoopCampaignMapPrototypePublisherBehavior.EnsureAftermathAnchor()` reports an anchor for the current campaign (it zeroes the publish interval), bounded by `CoopHostAftermathAnchorWait.LimitSeconds` = 3; tournaments skip the wait; pending is dropped if the phase leaves ApplyingAftermath. Shared by field/siege/hideout/hall/naval. UNPROVEN: whether a map frame can be captured at that moment (host still under the loading presentation). Verify in the host log: no `aftermath-anchor-unavailable` after `ApplyingAftermath`, and an `authoritative host map state active` line before `Completed`.

2026-12-09 (branch `feature/map-replica-windows`, INSTALLED `work/claude-build/raidfix1`, live-unverified; client FFF58048, dedicated BA32136B): two raid replica fixes, both proven from the two-PC logs. (a) Missing raid loot icons: `CoopCampaignVisualItemResolver.TryResolveImage` rejected items without `ItemComponent`; plain trade goods (`pottery`, `grain`, `hides`, `hardwood` in SandBoxCore `horses_and_others.xml`) have none, while `butter`/animals do. Now component-less items are admitted for icons only when `ItemType == Goods` (the metadata-only MP stubs the guard exists for are not Goods). Also affects the aftermath loot screen. (b) No party animation during a raid: `BroadcastPartyPoses` required the peer's transfer to be completed at exactly `_networkCatalogRevision`. Any catalog delta touching an entity with `SettlementPartyBadges`/`HoverDecal` falls back to a FULL chunked transfer (~22 KB wire, 88 chunks, ~8 s) and the catalog revision moved every few seconds (140->159 in 50 s), so no pose was ever forwarded. Now `ServerCatalogTransportState.PriorAppliedRevision` carries the peer's last applied revision across transfer replacement and poses are stamped per peer via `CoopCampaignMapPartyPose.ResolvePeerAppearanceRevision`; the guest-side check against its own completed revision and visual presence is unchanged. No wire change, protocol stays 73. NOT fixed (root): badge/decal deltas still trigger full catalog transfers.

2026-12-09 (branch `feature/map-replica-windows`, INSTALLED `barter1`, live-unverified): read-only mirror of the host's map barter panel. Host: `Campaign/CoopCampaignBarterCapture.cs` reads `GauntletMapConversationView._barterView._barterDataSource` (BarterVM) by reflection when `IsCreated && IsActive`, captures it with `CoopCampaignAftermathCapture.CapturePreparedWithPolicy`; `CoopCampaignMapMenuCapture.TryCapture` now publishes it as a Menu presentation (`MenuId = "barter:<window>"`, `menu.Barter`) while a conversation is in progress. This is legal because the conversation capture already publishes the dialogue INACTIVE while `MapConversationVM.IsBarterActive`, so the menu/conversation exclusion rules are untouched. Format: `Infrastructure/CoopCampaignBarterPresentation.cs` (codec magic CBT1), menu codec magic CMN13, `ProtocolVersion` 73 (old tester builds incompatible). Guest: `UI/CoopCampaignMapPrototypeMissionView.Barter.cs` loads the STOCK `BarterScreen` movie (client module list includes Sandbox, same as `SPScoreboard`) on a detached `CoopCampaignAftermathVM`, sprite category `ui_barter`; no command handlers, so Offer/Reset/Cancel/row clicks are inert. Mission (settlement-scene) barter via `MissionGauntletBarterView` is NOT mirrored yet. Tests: `BarterPresentationTests.cs`. Build `work/claude-build/barter1` (client F195243A, dedicated A85AEAEB). Also: the weapon-quality-modifier lead for the VVS ranged failure is REFUTED (masterwork weapon + crossbow worked in the user's test; `weapon-slot-modifier-mismatch` only skips the strict adapter, fallback works).

2026-12-09 (later): INSTALLED `work/claude-build/feed1` (client A9473268; dedicated 263D2814); 25/28 contract projects pass, the 3 failures are the known environment ones (AutomationRunner, AutomationSpawnSmoke, SharedServerModules). Live unverified. Contents: (a) `CoopHostHallOpening`
caps attackers to `selected.Count()` via `TakeSelectedParticipants` before the hall
limit (found by code reading, never seen live). (b) New replica channel for the
host's left-side campaign messages: `Campaign/CoopCampaignMapFeedCapture.cs`
(static `InformationManager.DisplayMessageInternal` hook, map only, not as network
client) -> `CoopCampaignMapPrototypeHostSnapshot.Feed` -> bridge line `Feed=`
(optional on read) -> `CoopCampaignMapPrototypeNetworkController.Feed.cs`
(`BroadcastFeed`, once per sequence via `CoopCampaignMapFeedCursor`) ->
`CoopCampaignMapFeedMessage` -> guest `InformationManager.DisplayMessage`. Pure
logic and codec: `Infrastructure/CoopCampaignMapFeed.cs`; tests
`FeedTransportTests.cs` pass. A new message type changes mod message indices:
client and dedicated must ship together. `hideoutsel1` predates these edits.
Leads, unproven: host-controlled agents never reload ranged weapons (no
`SetWeaponReloadPhase`/`SetWeaponAmmoData` for the host's own agent 166 crossbow even
in the guest log; AI agents reload); no `CoopCampaignMapPartyPose` messages at all
during the raid (19:34-19:35) while catalog chunks were retransmitted continuously.

2026-12-09: BUILT, NOT installed: `work/claude-build/hideoutsel1` (client D7ECA822;
dedicated 67DFE77F). Two-PC run of archive 20261209_6F3B17C4 (host VVS, base game,
guest AC): `Warhost.cmd` items 1 (host) and 3 (join) work live; map replica and one
field battle completed, no crash. The day hideout was refused six times with "The
native ready roster differs from the selected hideout roster". Decompiled v1.5.7:
`MapEventSide.MakeReadyParty` ->
`DefaultTroopSupplierProbabilityModel.EnqueueTroopSpawnProbabilitiesAccordingToUnitSpawnPrioritization`
queues EVERY healthy troop of the party (selected heroes 3.x, selected troops 2.x,
other heroes 1.x, rest 0.x; `sizeOfSide`/`forcePriorityTroops` are unused) and
`MapEventSide.GetAllTroops` returns that whole sorted list, so the old comparison
only passed when the whole healthy party was selected (host party: 109). Fix:
`CoopHideoutBossPhaseContract.TakeSelectedParticipants` keeps the first
`selected.Count()` origins before the comparison in `CoopHostHideoutOpening`; the
snapshot was already narrowed to the selection in `BattleDetector` ("projected
vanilla hideout selected roster"). Night hideout does not use the supplier for
attackers. `CoopHostHallOpening` takes `MaxAttackerSideTroopCount` from the same
list without capping at the selection size - left unchanged, unreviewed live.
OPEN from the same run: host second fighter (mounted companion, agent 36) - every
wield of the ranged weapon in Weapon1 is followed 0.6-0.7 s later by server
`SetWieldedItemIndex None`, ammo 0, reload phase 0; cause unknown, host dedicated
log not supplied. Replica gaps reported: no raid animation, part of raid loot
missing, no left-side campaign log messages, no barter/peace offer window.

2026-12-09: two-PC test archive `dist/previews/BannerlordCoop_TwoPC_20261209_6F3B17C4.zip`
(12343564 bytes, SHA256 5B481A36A871E27C67E7F3AE0A6A79BC2332B19ABDAF99152B03D3D58CA8B058,
56 entries, every entry hash verified). Client 6F3B17C4 (warhostcmd1), dedicated
FC6FB774 (navalver1), mod version 0.5.0, source revision ea08d7b plus the
uncommitted working tree. Assembled with the copy/verify logic of
`CreateTwoPcPreviewPackage.ps1` (that script itself needs build-agent run roots
and a fully green suite, which this machine cannot produce) plus `Client/Warhost.cmd`
and a package-only `TEST_FOCUS_EN.md`. Contract suite 25 of 28: not passed are
CoopAutomationRunner (needs pwsh.exe), CoopAutomationSpawnSmoke
(ZeroClientClockInstallFailed) and SharedServerModules (loose NestedPrefabs
directory gone) - the same three as for the 2026-12-06 preview.
CoopCampaignMapPrototype needs `COOPSPECTATOR_REPOSITORY_ROOT` set. Not uploaded.

2026-12-09: INSTALLED (plus `Warhost.cmd` in the game root), NOT live-tested: `work/claude-build/warhostcmd1` (client
6F3B17C4; dedicated unchanged FC6FB774). New root `Warhost.cmd` is the supported
start: menu 1/2 = host base/War Sails (same arguments as
`scripts/Launch-CoopCampaign.cmd`, verified by `--verify-only`), 3/4 = join
base/War Sails (same `CoopPrepareContentProfile.ps1` + shader-cache path as
`run_mp_with_mod_from_game_root.bat`, minus its diagnostic file); also
`Warhost.cmd <1-4> [--verify-only]`. The join branch was NOT run live. The old
two scripts stay because packaging and automation reference them; packaging is
not switched yet. The stock-launcher auto-restart is now OFF by default
(`COOPSPECTATOR_STOCK_RELAUNCH=1` re-enables it; `COOPSPECTATOR_NO_RELAUNCH` is
gone): after it the 18:00 lords-hall battle showed horse visuals inside
dismounted troops on the host client while the dedicated log was identical to
the good 16:38 run (`Mount=False`, no mount agents). The only client difference
found was module order: launcher restart gave
`...StoryMode*Multiplayer*CoopSpectator*NavalDLC`, the tested cmd order is
`...StoryMode*NavalDLC*Multiplayer*CoopSpectator`. Order as the cause is a
HYPOTHESIS; the mechanism was not found. When Multiplayer is missing the mod now
only logs and shows a "start with Warhost.cmd" inquiry after the loaded message
(unverified whether the mod loads far enough without Multiplayer to show it).

2026-12-09: INSTALLED, NOT live-tested: `work/claude-build/navalver1` (client 019B7373;
dedicated FC6FB774). v050 broke the War Sails dedicated start with "Modified
current private naval scripts are preserved": the projected server
`NavalDLC.dll` embeds an `AssemblyNameReference` to this mod with its assembly
version (`CoopNavalScriptProjection.Il.cs` `RewritePlank`), so ANY version bump
changes the image hash, and `ValidateInventory` compared the on-disk file with
the image the new build would produce. It now proves ownership by the file
matching its OWN receipt hash (`parts[5]`), same game root and official/engine
hashes; `PrepareCore` then replaces the stale image and keeps the old one under
`CoopSpectator.SharedModuleBackups`. Offline check on a scratch copy of the
server folder: v050 throws, navalver1 replaces (C80A0E5F -> B7E2A16C), a repeat
is a no-op, a tampered DLL still throws. Server-side `Verify` is unchanged and
was not run offline (needs the server runtime); first live start confirms it.
Stock launcher Multiplayer tab shows only Native and
`Multiplayer`/`MultiplayerOptional` modules (`HasMultiplayerCategory`), so
SandBoxCore, Sandbox and NavalDLC can never be ticked there.

2026-12-09: INSTALLED (DLLs and both SubModule.xml), NOT live-tested: `work/claude-build/v050`
(client 87A0CFD8; dedicated D4E1BF09). Mod version is 0.5.0 in both csproj
files, both `Module/*/SubModule.xml` and the in-game loaded message.
`Install-CoopVerifiedBuild.ps1` copies only the five DLLs: the two installed
`SubModule.xml` files (game `Modules/CoopSpectator`, server
`Modules/CoopSpectatorDedicated`) differ from the repo only by the version line
and must be copied separately. New `CoopStockLauncherRelaunch` (first call in
`SubModule.OnSubModuleLoad`): the stock launcher shows only
`ModuleCategory.Singleplayer` modules in single-player mode (decompiled
`LauncherModsVM.IsVisible`), so it never passes the official Multiplayer module
although the mod depends on it. The launcher also hosts the game in its own
process and passes one argument string to `TaleWorlds.Starter.Library`, so the
rule reads `TaleWorlds.Engine.Utilities.GetFullCommandLineString()`, not
`Environment.GetCommandLineArgs()`. When `CoopSpectator` is listed without
`Multiplayer` it starts `Bannerlord.exe` once with `Multiplayer` inserted before
the mod (guard env `COOPSPECTATOR_RELAUNCHED`, opt-out `COOPSPECTATOR_NO_RELAUNCH`)
and hard-kills the current process. NATIVE-SENSITIVE and unverified live:
watchdog/crash-uploader reaction, Steam overlay. Guests are meant to use the
same launch and pick Multiplayer in the main menu; whether that menu entry
exists in this profile is unverified, so `run_mp_with_mod_from_game_root.bat`
stays. The module tags `SingleplayerModule`/`MultiplayerModule` in our manifest
are ignored by this game version; only `ModuleCategory` is read.

2026-12-09: INSTALLED, NOT live-tested: `work/claude-build/hallpower1`
(client 37262621; dedicated A6D88BAF - the dedicated binary CHANGES, so the
2026-12-06 two-PC preview no longer matches it). The lords-hall fight showed the
stock TDM header: the 16:22 client log of `european_castle_keep_a_l1_interior`
has neither `CoopBattlePowerNetworkController` nor `CoopBattlePowerScoreView` in
the wrapped Battle stack, because `CoopBattlePowerNetworkController.
SupportsStandardBattleMission` admitted only validated field and village fights.
It now also admits `SupportsLordsHallMission` (`LordsHallScenarioContract.
IsValidatedScenario`), and `TryEnsureDedicatedObserverBattlePower` attaches the
server controller for it. The client needs no other change:
`TryAddStandardCampaignBattlePowerHeader` uses the same rule. Server-side absence
was derived from source, no dedicated log was read. Still on the stock header:
day/night hideout, sally out, siege-engine ambush, relief; the wall assault has
its own view without header replacement. The stock header stays visible until
agents of both sides exist (same as field). Wounded-host hall start (woundedhall2/3)
is now live-confirmed by the user without reloading the save.

2026-12-07: INSTALLED, NOT live-tested (stale result renamed to
`battle_result.stale_20261207.json` on the dev PC): `work/claude-build/resultretire1`
(client BFEA0581; dedicated unchanged E3E8A9F2; includes woundedhall3). Bug (old,
all land battle types; naval excluded by the `OpenSeaFleet` reject): the shared
`battle_result.json` stays on disk and `BattleDetector.
TryConsumeBattleResultWritebackAudit` re-applied it to any loaded save of the same
campaign whose in-save journal lacks the entry, i.e. every save made BEFORE that
battle. Seen live: the pre-hall save loaded with 12+15+1 healthy defenders, 10 ms
later the previous run's result was applied (first load: `Removed=27` -> 1 defender
left, 1-vs-1 hall fight; later loads: `Removed=1` -> 0 defenders, town taken).
The save file itself was never modified. Fix: `Infrastructure/
CoopBattleResultAppliedJournal.cs` (`HostCampaignCheckpoints/<campaign>/
applied-results.json`, outside saves, bounded 64) is written after
`TryMarkConsumedAfterSuccess`; an Allowed result whose key is there is ignored
(`ignored a battle_result already applied before this save was loaded`), except
`_hostRestoredResult` (checkpoint restore applies its own result). Lookup is
cached per campaign+key (the consume runs every campaign tick). Trade-off: a crash
after application but before any save now means replaying the battle. A result
applied by an older build is NOT in the journal: remove the stale
`battle_result.json` once. Contract: `ValidateAppliedResultJournal` in
`Tests/CoopBattleResultCampaignGuard.ContractTests`.

2026-12-07: INSTALLED, NOT live-tested: `work/claude-build/woundedhall3`
(client E8240F5B; dedicated unchanged E3E8A9F2). Closes the known gap of
`woundedhall2`: `CoopCampaignMissionHost.Attach` now calls
`RefreshWoundedHostMenu()` after the dedicated identity is captured, so starting
the server while the encounter menu is open re-evaluates the wounded-host attack
option without a reload. Only the `Attach` refresh is unverified; the rest was
live-verified as `woundedhall2` (entry below).

2026-12-07: INSTALLED and LIVE-VERIFIED (one PC, host only, save "Битва в залі
доповнення", launched with `scripts\Launch-CoopCampaign.cmd naval`): wounded host,
server started, save reloaded -> log `server-not-ready` at 20:41:02.131, reset
acknowledged .541, `eligible-network-lords-hall` .548; Attack enabled; stock troop
selection 19/19; hall battle on the server, fighter list without the hero (strongest
troop became COMMANDER); `WinnerSide=Attacker`, `exact result applied; campaign
restored`. KNOWN GAP: starting the server while the encounter menu is already open
does not refresh it (`no-owned-server` stays until a reload or another menu
refresh). A start through the stock launcher (no official Multiplayer module in
`_MODULES_`) enables Attack but the opening stops with `official Multiplayer lobby
components were not loaded at startup`. Build: `work/claude-build/woundedhall2`
(client 6844F96A; dedicated unchanged E3E8A9F2). `woundedhall1` failed live: the
attack option stayed disabled after loading the pre-hall save. Likely cause (log
timing + decompiled `GameMenuVM`, no direct proof): the `encounter` menu opens and
evaluates option conditions once (20:19:10.727), before
`owned-session reset acknowledged` (20:19:11.302) makes
`CoopCampaignMissionHost.CanAttemptBattleStart` true; stock re-runs conditions
only on `MenuContext.Refresh()`. Fix: `CoopCampaignMissionHost.
RefreshWoundedHostMenu()` (wounded hero + open menu) after the reload
acknowledgement, in `RebindHostCheckpoint` and `CancelPreparedHostBattle`. The
same timing affected the wounded naval admission (same predicate). New log line
on each changed decision: `WoundedMainHeroCampaignShellState: encounter attack
gate. Eligibility=... ServerReady= OwnsServer=`; hall refusals add
`NetworkRefusal=<first failing condition>`
(`CoopHostHallOpening.DescribeWoundedHostRefusal`).

2026-12-07: INSTALLED, NOT live-tested: `work/claude-build/woundedhall1`
(clientBD8E3F6C; dedicated unchanged E3E8A9F2). A wounded main hero could not start
the lord's hall fight even with the server running (user save made before the hall
stage; any hall fight, DLC or not): `WoundedMainHeroCampaignShellState.
CanVirtualizeCurrentEncounter` refused it unconditionally
(`lords-hall-priority-roster-unsupported`), a rule written for the stock hall
mission. Now it is admitted when `CoopHostHallOpening.CanOwnWoundedHostOpening`
holds (participation enabled, command owner, `CanAttemptBattleStart`, player map
event, attacker, hall stage, valid content profile) -> summary
`eligible-network-lords-hall`. Stock flow then opens the troop selection (wounded
are removed, `GetStrongestAndPriorTroops` tolerates an absent player) and
`OpenSiegeLordsHallFightMission` is reserved as the network battle.
`CoopHostBattleOpening.Prefix` rejects the stock hall mission first thing when the
hero is wounded and that condition no longer holds. No contract test: the
condition reads live campaign statics. Unverified: the server hall battle with no
host hero in the cohort (fighter choice, result, return to the siege).
Still refused for a wounded host: hideout, siege ambush, sea raid.

2026-12-06 tester preview: `dist/previews/BannerlordCoop_TwoPC_20261206_85E25A83.zip`
(12,337,599 bytes, SHA256 4844AA85B7218E03ACD241537CFFC2E3F48DB944A6F3529A1C345AB864E59A34,
55 entries hash-verified; build `delegate1`, client85E25A83/dedicatedE3E8A9F2). Same
layout as `CreateTwoPcPreviewPackage.ps1`, but built by a one-off copy of that script
because the official one requires a full-suite pass: `Invoke-CoopTest.ps1 -Command
Contracts -All` gave 25/28 on this machine. The 3 failures are environmental:
`CoopAutomationSpawnSmoke` and `CoopAutomationRunner` need `pwsh.exe` (not
installed); `SharedServerModules` expects loose `CoopNavalResources/NestedPrefabs`.
MANIFEST.json states this. The archive adds `TEST_FOCUS_EN.md` (what changed, the
open late-battle server FPS drop, what logs to send). Not uploaded or sent.
Found while comparing with the local install: the installed client module has a
stale `GUI/Prefabs/CoopNavalCrewPanel.xml` (2026-11-16; repo 2026-11-21 binds
`@CardHeight`, present in `UI/CoopNavalOrderView.Crew.cs`) and lacks
`GUI/Prefabs/CoopTournamentMenu.xml`; `Install-CoopVerifiedBuild.ps1` does not
copy GUI prefabs. The archive ships the repo versions.

OPEN, cause unknown: late-battle dedicated server slowdown, 2026-12-06 21:27-21:35
(8-minute 3v2 fleet battle). Server log `FPS dropped below` lines: 40-45 FPS until
21:30:40, 13 by 21:31:00, 4-8 from 21:32 to mission end; client saw
`SynchronizeMissionTimeTracker` fall from 30 to 14 per minute. Started 12 s after
the third AIControlOn (21:30:38) and did NOT recover after AIControlOff (21:33:17),
so "formation AI while on" is not the explanation. Not reproduced in a 3-minute
battle with three delegations (50-58 FPS). No stacks captured yet; capture script:
`%TEMP%\claude\s\319237309441\scratchpad\Capture-ServerLag.ps1` (cdb -pv native
stacks + dotnet-dump Mini), run while the lag is live.

2026-12-06: INSTALLED (77 saves verified), NOT live-tested: `work/claude-build/delegate1`
(client85E25A83 / dedicatedE3E8A9F2; current Previous* hashes; includes footik1). Stock "Delegate Command" for the captain's
own ship in fleet battles (not raids). Background: after the own-ship fix
(client6E9FDD9F) the own ship correctly gets only crew orders, as in campaign;
the stock menu hides its `order_toggle_ai` (AIControlOn/Off) toggle when
`GameNetwork.IsMultiplayer`, so an unpiloted own ship had no way to move
(user report 2026-12-06: own ship ignored orders, other ship obeyed).
Client (`Mission/CoopOpenSeaDuelClient.Orders.cs`, `InstallDelegateCommandToggle`,
soft-fail with one error log): transpiler on `NavalDLC.View.VisualOrders.
NavalTroopVisualOrderProvider.GetOrders` replaces both `IsMultiplayer` reads;
postfix on `GenericToggleVisualOrder.OnGetFormationHasOrder` reports the local
flag `_delegatedOwnShip` (formation AI state is not replicated; no server ack).
The flag clears on any other order to the own ship, when `Agent.Main` pilots the
helm, leaves the formation, or the phase is not BattleActive. AIControl orders
are sent only for the single own ship during BattleActive.
Server: `ReceiveNavalOrder` accepts AIControlOn/Off only as Simple, one
formation == sender's `Agent.Formation`, after battle start; stock
`OrderController.SetOrder` flips `Formation.IsAIControlled`; then
`DelegatePlayerShip` issues `SetShipEngageOrder(true)` and sets
`FleetShip.PlayerDelegated`. `UpdateDelegatedPlayerShip` (per ship tick) ends
delegation when the formation is no longer AI-controlled (AIControlOff, or stock
`BeforeSetOrder` after any other order) -> `ShipOrder.SetShipStopOrder`, or when
a human pilots the helm. Logs: `CoopOpenSea: own ship command delegated to AI` /
`returned to the player`. Unknown until live test: whether server formation AI
adds its own ship orders; whether anything re-clears `IsAIControlled` right
after the order (symptom: "returned" log immediately after "delegated").
Checks: both builds, contract tests, adapter test; archived probe still stops at
105 PASS as on the installed DLL.

2026-12-06: installed, NOT yet live-tested: client6E9FDD9F (dedicated
unchanged D236F19F; `work/claude-build/ownship1`; 77 saves verified). Commander who moved to the
ship of formation 1 could only move that ship; formation 0's ship ignored orders.
Cause (client): stock `NavalDLCHelpers.IsAgentCaptainOfFormationShip` treats
formation index 0 as the player's ship, so the order UI offered crew orders
(`NavalTroopVisualOrderProvider`: charge/follow/fire) for the ship left behind
and ship orders (`NavalShipVisualOrderProvider`) for the boarded one. Fix in
`Mission/CoopOpenSeaDuelClient.Orders.cs`: prefix `BeforePlayerShipTest` — for
`Agent.Main` in an owned non-raid open-sea mission, own ship = ship of the
agent's current formation. Server unchanged (it tests `ship.Captain`).

2026-12-06: INSTALLED (77 saves verified), NOT live-tested: `work/claude-build/footik1`
(clientAE5D8603 / dedicated01CE2470; these are the current Previous* hashes) adds `DedicatedServer/CoopNativeFootIkGuard.cs`,
the workaround for the server crash described in the next entry. Mechanism now
established: sample count N = 2 + 30 * quality, quality = movement object
+0x25F8. Clients recompute quality every frame from `rglEngine_interface::
animation_quality_multiplier` (engine +0x1C4 = 1.0 -> quality 0.5 -> N = 17; Game.dll
RVA 0x1129b0, virtual slot 46 = setter RVA 0xd60e0); on the dedicated server that
update did not run for the agent, quality stayed at the default 1.0 -> N = 32, and
the stock loop's N+1 overrun hits the 32-slot stack buffers. No managed API sets
the multiplier; the mod does not touch it. Long segment came from a foot probe
missing the ship deck (ground z = sea floor), so naval fleet battles and raids
are the exposed battle types; land battles always have ground under the foot.
Guard: on first `InstallOriginalDeploymentAdapters` (once per process) it checks
exact bytes at Game.dll RVA 0xd2248/0xd2254 and constants -30.0 (RVA 0x19069c) /
-20.0 (RVA 0x190694), then rewrites one displacement byte at RVA 0xd2258
(0x40 -> 0x38) so `mulss` uses -20.0: N <= 22. (Those are the v1.5.7 values. Since
ws46, game v1.5.8: constants at RVA 0x19068c / 0x190684, byte 0x30 -> 0x28; see
`GAME_VERSION_PINS.md`.) Any mismatch (game update) -> no
write, one log line `CoopNativeFootIkGuard: not applied, ...`; success logs
`applied, foot ground samples capped at 22 per leg`. Until a naval mission starts
the patch is not active. Checks: both builds, contract tests, adapter test pass.
The archived server probe (`woundednaval1/probe/Probe.dll`) stops after 105 PASS
with a NullReference in `ReceiveNavalOrder` for BOTH the installed D236F19F and
the new DLL, so it is a probe/environment drift, not a regression; not
investigated. Still unknown: which agent, why its previous foot position was
garbage, why the server skips the quality update.

Dedicated server native crash 2026-12-06 19:53:53 mid-battle
(200 s in, melee; battle result therefore never returned). `c0000409
FAST_FAIL_STACK_COOKIE_CHECK_FAILURE` on the main thread: `MissionState.
TickMission` -> native -> `rglParallel_for_task::owner_run` -> `rglSkeleton::
force_update_mt` -> `rglAnim_tree::integrate_skeleton` -> Game.dll (no symbols).
No managed frames above the tick. Same dedicated DLL finished an earlier battle.
Dump analysis (2026-12-06): faulting function Game.dll RVA 0xd2200..0xd3dbe
(server build v1.5.7.0/125802) is the per-agent two-leg ground/foot sampling;
it keeps 32 slots per leg on its stack (bool flags at rbp+0x550 + leg*32, cookie
at rbp+0x590) and passes max count `2 - (int)(agent[+0x25F8] * -30)` = 32 to
RVA 0xd8020, whose sampling loop is bounded only by accumulated float distance
(`step = dist/(N-1)`), so a clamped (too long) segment can emit N+1 = 33 samples.
Leg 1 returned 33: the 33rd flag zeroed the cookie's low byte (found ...4400,
expected ...4485). Leg 1's segment was absurd: start (23020.2, 82347.5) vs agent
at (4727, 4761, 21.8); the agent's stored per-leg state (agent+0x3610, 0x64 per
leg) held diverged positions (4124,4180), (-2007,67754) and ground z -80.818
(sea floor). So: stock engine off-by-one, triggered by a diverged foot state of
one agent on a ship deck during melee. NOT established: which agent (native
ptr 0x4057b260000), why its foot state diverged, whether the mod contributes.
No teleports happened in battle (all 150 `AgentTeleportToFrame` were during
deployment); last event before the crash was agent 31 killed.
Analyse with cdb from the WinDbg store package (`amd64\cdb.exe -z dump.dmp -c
".ecxr; kn 40; q"`). Evidence copy (temporary): `%TEMP%\claude\s\319237309441\
scratchpad\crash_20261206_1953`.

Empty-ship selection (entry below) verified live 2026-12-06.

2026-12-06: installed, NOT yet live-tested: client3AC29B54 (dedicated
unchanged D236F19F; `work/claude-build/emptyship1`; 77 saves verified). After moving all crew off a
ship in the fleet-deployment crew panel, that ship could not be selected again
(stock `OrderController.IsFormationSelectable(Formation, Agent)` needs a unit
with Health > 0). Fix in `Mission/CoopOpenSeaDuelClient.Orders.cs`: Harmony
postfix `AllowEmptyDeploymentShip` returns true only for a crewless formation
that owns a ship of the commander's authorized fleet while
`IsFleetDeploymentPresented`; `SendNavalOrder` drops crewless formations when a
crewed one is also selected (server rejects any order naming a crewless ship:
`CoopOpenSeaDuelArena.Orders.cs` `f.CountOfUnits <= 0`). Selection is
client-local (server swallows stock selection packets in owned naval missions).
Known limits: placing a lone crewless ship still answers "unavailable"; the
55-byte target could be JIT-inlined into already-compiled callers, in which case
the postfix has no effect (verify live).

Verified live 2026-12-06: finished battle applies its result (entry below).

2026-12-06: installed clientD5C3C1D2/dedicatedD236F19F
(`work/claude-build/resultpath1`; 76 saves verified). A finished naval battle returned the campaign to
its pre-battle state: `RetainAuthoritativeResult` failed with "Could not find a
part of the path" because `<Documents>\CoopSpectator\HostCampaignCheckpoints\v2\
<64-hex key>\pending-result-<instance>-<digest>.json.<guid>.tmp` was 324 chars
(287 without the temp suffix; >260 even for a default Documents path, all battle
types). Fix: file is now `result-<instance>.json`
(`CoopHostCampaignCheckpointContract.ResultFileName`; content digest still
verified), `CoopCampaignMissionChannel.WriteAtomic` uses a sibling `<guid>.tmp`,
retire/recovery scans accept both name patterns. Startup contract tests pass (incl.
path-length check), probes 270+5 and adapter test pass. Pending live: a finished
battle applies its result. Pre-existing, unrelated: `CoopCampaignMapPrototype.
ContractTests` fails in `ControlHintTests` with "Value cannot be null (path1)" on
unmodified HEAD sources too. Also seen: fleet deployment is finished with H (hint
shown once only); each server start wipes `%TEMP%\CoopSpectatorDedicated_logs`
including crash dumps.

2026-12-06: installed clientD291F7EF/dedicatedADC6098E
(`work/claude-build/woundedalloc1`; 76 saves verified). Live wounded-host fleet battle crashed the
dedicated server while loading (dump: `ArgumentNullException` in
`NavalShipAgents.IsOriginInReserves` <- `NavalTeamSideSpawnContext.
AllocateAndDeployInitialTroopsOfPlayerTeam`): stock code reserves the
`IsPlayerCharacter` origin on the flagship and makes it captain; a wounded host
has no origin. Fix: prefix `CoopOpenSeaDuelArena.AllocateWoundedHostTeam` routes a
wounded host's team to stock `AllocateAndDeployInitialTroopsOfTeam`. All other
`IsPlayerCharacter/IsPlayerTroop/MainAgent` uses in NavalDLC mission logic were
reviewed and are null-safe. Probes 270/270 + 5/5 + adapter test pass, but no probe
executes the real allocation: only a live wounded-host battle verifies it
(pending, with deployment stand-in, flagship captain and ship control).
Checkpoint auto-retire below WAS verified live in the same run.

2026-12-06: installed client77A19193 (75 saves verified; dedicated unchanged 59FED329;
`work/claude-build/checkpointretire1`). Root cause of "battle preparation stopped"
on every battle of a world: a host process that died mid-battle left
`checkpoint.json` `Completed=false` forever and `CanReplace` refused all later
battles. Fix: `CoopHostCampaignCheckpoint.RetireAbandoned` (see the checkpoint
exception in `INVARIANTS_AND_RISKS.md`); `RejectOpening` now shows the reason.
Contract tests pass (658). Pending: live test on locked world
`4EFB1B5D…` (expect one "interrupted battle was closed" message, a
`coop_interrupted_20261121_*.sav` in Game Saves, battle starts). Unverified live:
that the copied save loads from the stock menu. Scratch probe sources in
`work/claude-build/woundednaval1/probe` were renamed `*.cs.txt` because the client
csproj compiles any `.cs` under `work/`.

2026-12-06: installed client668BE506/dedicated59FED329 (built in
`work/claude-build/woundednaval1`; 75 saves verified). A wounded main hero could not
attack in fleet battles: `WoundedMainHeroCampaignShellState` excluded naval and
blockade encounters because the dedicated arena required a healthy campaign
player (`CoopOpenSeaDuelCrew.Prepare`, arena host side/ship, and
`OriginalDeploymentPlayer`). Now the menu gate lifts only when
`CoopHostOpenSeaOpening.CanOwnWoundedHostOpening` holds; the stock naval opener
is refused for a wounded host if the network battle is not reserved; the server
takes host side and party from the roster entry (`HostEntry`), keeps the wounded
hero out of the crew, and gives stock `SetupTeams`/`FinishDeployment` one stable
crew stand-in. Sea raids (`OpenNavalRaidMission`) keep the stock wounded gate.
Passed: both builds, the 270-check dedicated probe rebuilt with prefabs read
from `_repro_backup_20261206` (the archived `Probe.dll` reads the removed loose
`NestedPrefabs`), 5 `HostEntry` checks, adapter test. Pending: live fleet battle
with a wounded hero (attack allowed, host picks another fighter; attack still
refused when the whole party is wounded) and the clean-server naval battle below.

2026-12-06: installed client23C55F85/dedicated22E9FD8E (dedicated bytes unchanged:
the adapters compile into the client only). Both compile-only builds and
`scripts/Test-NavalResourceAdapter.ps1` passed; 75 saves verified by the installer.
Server `CoopNavalResources` is still parked in `_repro_backup_20261206`, so the
next Start Server exercises clean staging. A tester's clean install failed
at Start Server with a .NET path-length error; reproduced locally by moving the
installed `CoopNavalResources` out of server `Modules` (kept in
`<server>/_repro_backup_20261206`). Cause: adapter staging under
`CoopSpectator.SharedModuleBackups/Naval-<utc>-<guid>/CoopNavalResources.pending`
is 73 characters deeper than the installed adapter, so loose `NestedPrefabs` files
reached 271-314 characters at the default Steam root (last file written: 259).
Developer machines never staged because an existing adapter was reused.
Correction: `CoopNavalResourceAdapter` no longer writes or requires loose
`NestedPrefabs` (dedicated Rgl 1.5.7 dispatch 1803e3d30 calls packed reader
18026ca30 when `DsAssetPackages` exists and skips loose reader 18026c360 after it
succeeds), stages in `<installation>/CoopStage/<8 hex>`, and checks the path
budget before creating anything. `CoopMapVisualResourceAdapter` uses the same
staging and check. Content profile recipe is unchanged; an existing adapter that
still contains `NestedPrefabs` remains valid. Pending: clean-server launch and
one naval battle.
See [path invariant](INVARIANTS_AND_RISKS.md).

2026-11-26: installed client427B92A8/dedicated22E9FD8E. Ordinary field and
village battles now use the campaign power bar in place of the multiplayer
header. Verified both client entry paths and the installed HUD bindings.
Campaign wall sieges already mount the standalone campaign power view.
[Battle header verification](ORDINARY_BATTLE_TEST_QUEUE.md#field-and-village-battle-header).

2026-11-26: installed client931B6A3B/dedicated22E9FD8E. The Ostican return check
runs before the first native campaign update, the dedicated wall deployment
phase is restored, and daytime hideouts retain the selected roster. Both builds,
all 28 contract projects and 36 targeted checks passed. Live acceptance remains queued.
[Ostican evidence and ordinary battle queue](ORDINARY_BATTLE_TEST_QUEUE.md#ostican-follow-up-2026-11-26).

2026-11-16: installed client720C83E4/dedicated50B4CD85. Naval Deploy binds
possession to the chosen side and fighter. A lost choice reopens the picker.
Both builds, all 28 contract projects, two-peer contention checks and 17
continuous guest checks passed. The tester archive now documents automatic
host entry and an uninterrupted guest connection. The two-machine run remains
pending.
[Contested selection and second battle verification](../../artifacts/naval-resume-20261116/RESULT.md#contested-fighter-possession-and-continuous-guest-selection).

2026-11-16: installed client5BC648AE/dedicatedD7B17ADA. The client ignites an
admitted replica sail using its current authoritative pose. The server skips
duplicate flashes on already burning hulls. Both builds, all 28 contract
projects and focused native and replication checks passed. Actual fire visuals
and continuous guest passage into a second battle remain in the live test queue.
[Incendiary effect verification](../../artifacts/naval-resume-20261116/RESULT.md#incendiary-impact-and-sail-presentation-parity).

2026-11-16: installed client1EFB2CC6/dedicatedDC7CBE1B. Client activation of
the next naval battle waits for the retired mission and an exact ship manifest.
The client shares the native 120-second transition budget for a verified
preparation and rejects a consumed opening at a reused battle index. Both
builds, all 28 contract projects and focused client and dedicated probes passed.
[Client mission handoff verification](../../artifacts/naval-resume-20261116/RESULT.md#deferred-naval-client-activation).

2026-11-16: installed clientD1671168/dedicated520720E9. Existing campaign-map
guests can receive the exact next naval topology before scene open and the
authored ship manifest after fleet creation. Raid landing presentation also
preserves attachment-point availability for the exact landed hull. All 28
contract projects and focused connection, selection and landing probes passed.
Live guest continuity and raid disembarkation remain in the test queue.
[Connected guest transition](../../artifacts/naval-resume-20261116/RESULT.md#connected-guests-and-raid-landing-stations).

2026-11-16: installed clientCCC6E44A/dedicated53EB3F15. The shared land
deployment bridge resolves the current native frame and the tournament uses
the native Steam account identity. Both builds, all 28 contract projects,
native frame and polygon probes, and naval regressions passed. Use the current
[battle test queue](ORDINARY_BATTLE_TEST_QUEUE.md) to verify the full campaign cycles.

2026-11-16: installed client05DBA37D/dedicated2023F892. The village landing
preview now accepts each campaign side at sea and preserves original side
labels, fighter IDs, fleet ownership and the winner. Both builds, all 28
contract projects and targeted client and dedicated checks passed. The
existing tester archive was replaced. Live raid and two-PC tests remain open.
[Raid side mapping](../../artifacts/naval-resume-20261116/RESULT.md#campaign-defender-at-sea).

2026-11-16: installed clientF4B8427D/dedicated453BDA94. Use
`Launch-CoopCampaign.cmd naval --raid` to enable the village landing preview.
It accepts a host from either side when the campaign attacker is at sea. Both
builds, all 28 contract projects and the focused naval probes passed. The same
tester archive was replaced. A live landing, campaign writeback, encounters in
which the campaign defender starts at sea, and two-PC verification remain open.
[Raid mission integration](../../artifacts/naval-resume-20261116/RESULT.md#native-raid-mission-integration).

2026-11-16: installed client049045E9/dedicated926A29BD. Raid capture now records
native rank order by exact party and original troop type for both sides. The
server can bind that order to exact fighter entries and unique troop origins.
Both builds, 28 contract projects and the focused native and dedicated roster
probes passed. The native raid mission and two-PC validation remain open.
[Raid roster verification](../../artifacts/naval-resume-20261116/RESULT.md#naval-raid-roster-and-party-identity).

2026-11-16: installed clientD6453284/dedicated5AC646A0. The dedicated catalog
resolves captured raid scenes from the official War Sails and SandBox mounts.
The data probe checked 77 village bindings on 15 exact scenes with three
authored landing lanes each. Both builds, all 28 contract projects and the
existing naval probes passed. Playable network raids still need the native
landing and shore defender path. The tester archive was replaced in place.
[Raid scene verification](../../artifacts/naval-resume-20261116/RESULT.md#naval-raid-scene-admission).

2026-11-16: installed client61C8559F/dedicated6DB3D81D. The stock helm cut-loose
action now reaches the server in co-op after native bridge and enemy checks.
Both builds, 28 contract projects and the client and dedicated probes passed.
In-game bridge release, AI pursuit, visible incendiary impacts and two-PC play
still require live verification. The existing tester ZIP was updated in place.
[Current naval verification](../../artifacts/naval-resume-20261116/RESULT.md#cut-loose-from-the-helm).

2026-11-16: installed clientFCEC1323/dedicated20786F01. The previous build
completed equipped open sea 2v3 and coastal 1v4 on the same process, with
commander and regular fighter possession, exact results, and campaign return
after both. The incendiary fix restores base hull and sail fire damage and
captured figurehead resistance for owned naval ships. The stock multiplayer
damage model returned zero for both. Both builds, all 28 contract projects,
270 dedicated naval checks, the client probe, and 10 focused fire checks
passed. Live direct-hit fire presentation on this build needs confirmation.

Use the repository campaign launcher in War Sails mode. The standard Steam
campaign launcher omitted the official Multiplayer module in the 15:02 attempt.
The next launch took 75.6 s in preparation, of which 74.6 s was resource
adapter preparation. Read-only follow-up and paired battle facts are retained.

The installed build retains the native teardown transition, exclusive
companion ship control and the labelled crew sliders. A two-PC repeat still
needs the second machine. The land deployment view is a separate open issue.
[Current naval verification](../../artifacts/naval-resume-20261116/RESULT.md).

2026-11-15 latest: clientDEB184C5 installed. The stock Steam campaign launch
omitted Multiplayer, leaving a null LobbyState screen listener before the host
could join the village. Campaign host entry now checks the three official
multiplayer submodules before reserving a transition. The new two-profile
campaign launcher uses the working naval module order in both profiles, adding
NavalDLC only for War Sails. The village checkpoint recovered without a save.
The base village repeat reached the server but stayed at side selection. The
installed 1.5.7 SpawnAgent signature has four parameters and the existing land
pre-spawn patch still searches for two, blocking the equipment readiness gate.
[Crash diagnosis and verification](../../artifacts/host-native-lobby-readiness-build/RESULT.md).

2026-11-15 latest: client21F3C138/dedicated4860EA5A installed. The normal Steam
launch now enables protected host entry and the matching listed server identity,
admits supported land battles using the valid War Sails profile, and enables
eligible fleet openings. Both builds, default and opt-out checks, both campaign
suites, 267 dedicated checks, client naval probes and 1,543 launch pins passed.
Live village, field, DLC land and naval entries remain open.
[Ordinary launcher host entry](../../artifacts/verification/ordinary-host-entry-20261115/RESULT.md).

2026-11-15 latest: clientFA040AB0/dedicated7ADB36DE installed. The ship card slider
uses a resolvable handle, both stock sprite categories are loaded, and the search
uses the fighter selector frame. The dedicated fixture verifies stock ship orders
and one-time engagement when an assigned companion becomes AI-controlled. Both
builds, client checks, 267 dedicated checks, 1,593 playback checks, 1,543 launch
pins and 73 saves passed. Repeat in-game layout, ship motion and manual commands.
[Deployment controls and companion orders](../../artifacts/verification/naval-deployment-controls-20261115/RESULT.md).

2026-11-15: client21A98C76/dedicatedD262E009 installed. Fleet deployment uses
field-style cards with crew locks and reusable captain portraits. Party rows
group regular troops by original type and ship. Exact typed batch transfer and
bookings are verified in the dedicated fixture. Both builds, client probes,
258 dedicated checks, 1,593 playback checks, both campaign suites, 1,543 launch
pins and 73 saves passed. The dedicated exercise verifies delegation of both hulls,
switching fighters, repossession and disconnect. The live 2v3 test confirmed
possession and transfer of the same campaign hero. In-game layout and multi-peer
captain checks remain open.
[Fleet roster, locks and commanders](../../artifacts/verification/naval-deployment-roster-20261115/RESULT.md).

2026-11-14: live equipped 2v3 session e32286b8 confirmed possession, manual
crew transfers, the fleet changing from five hulls to four and back, active
combat, and exact campaign restoration. The follow-up puts a crew slider and
captain slot on each left-hand ship card, a searchable Party-style roster on
the right, and permits explicit relocation of the controlled campaign hero.
[Fleet deployment panels](../../artifacts/verification/naval-deployment-panels-20261114/RESULT.md).

2026-11-14 current: client9D9A9205/dedicated2C9F62F7 installed. Ship selection opens a searchable deck roster with exact manual assignment, server-owned reservations, field-style sliders, auto-placement and a finish-deployment button. Both builds, client probes, 236 dedicated checks and 1593 playback checks passed. Six fire-impact serialization checks passed. All 1543 launch inputs and 73 saves verified. Live 2v3 validation remains open.
[Naval deployment crew roster](../../artifacts/verification/naval-crew-roster-20261114/RESULT.md).

2026-11-14 current: client67E26EDD/dedicatedE1E4D801 installed. The live equipped 2v3 test confirmed fleet buoys, survival past the old inactivity limit, victory and campaign return. The follow-up adds a bidirectional deck crew slider, visible crew confirmation, helmsman projectile credit and native hull/sail ignition on replicas. Both builds, 230 dedicated checks, client probes and 1593 playback checks passed. The installer verified 1543 launch pins and 73 saves. Live confirmation, temporary fire impact effects, post-boarding AI and reserve hulls remain open.
[Crew slider and naval fire](../../artifacts/verification/naval-crew-slider-20261114/RESULT.md).

2026-11-14 current: client46E41DC6/dedicated204A994A installed. Commander deployment now offers a numeric deck crew total by moving regular fighters from another ship through the existing server-authoritative transfer. The count excludes lower-deck reserves. The client build, existing client probes and 1593 playback checks passed. The installer verified 1542 launch pins and 73 saves. Live verification, reserve hulls and helmsman ballista feedback remain open.
[Deck crew count](../../artifacts/verification/naval-deck-crew-count-20261114/RESULT.md).

2026-11-14 current: client3E84DEDA/dedicated204A994A installed. The equipped 2v3 test confirmed fleet placement and found a native inactivity kick during deployment, absent buoys and separated crew after moving ships. The repeat applied its battle result and restored the campaign. The new build skips inactivity for owned naval missions, sends exact boundaries and synchronizes crew positions after placement. Both builds, 68 client checks, 223 dedicated checks and 1593 playback checks passed. Live retest, helm-shot damage feedback, campaign-style fleet and crew controls, and two-machine validation remain pending.
[Naval deployment follow-up](../../artifacts/verification/naval-station-release-20261114/RESULT.md).

2026-11-14 current: client90CCF730/dedicated559149DA installed. The equipped 2v3 live repeat verified the selected archer before H, manual ballista use with NPC handoff, shot, reload and exact campaign return. A displaced NPC at the pilot point was confirmed on the client. The client fix applies the exact native seat position once on assignment. 33 client and 1593 playback checks passed. The visual repeat before H is pending.
[Naval ballista gunner position](../../artifacts/verification/naval-ballista-position-20261114/RESULT.md).

2026-11-14 current: client8FB86484/dedicated559149DA installed. Dedicated admission reuses its own script registration's verified naval content profile and checks that each local private catalog matches the records captured in that verification. The isolated check matched full recomputation (11,202 ms full, 9 ms reuse). Both builds, established naval probes and campaign suites passed. All 73 saves and 1542 launch inputs were verified. The active 2v3 repeat awaits in-game climbing, deployment, ballista and transition timing.
[Dedicated naval content profile reuse](../../artifacts/verification/naval-server-profile-20261114/RESULT.md).

2026-11-14 current: client433C10A9/dedicated05620CCE installed. Reusing the naval resource adapter now performs one strict package check in the ownership pass. The removed duplicate check measured 574–1084 ms in isolation. Both builds, the naval probes and playback, the three contract suites, 73 campaign saves and all 1542 launch inputs passed verification. Repeat the equipped 2v3 save for live climbing, commander deployment, player-operated ballista and transition timing.
[Naval resource adapter reuse](../../artifacts/verification/naval-adapter-reuse-20261114/RESULT.md).

2026-11-14 current: client296BCF2F/dedicated05620CCE installed. The naval launcher reuses the resource adapter's verified content identity when preparing the private scripts in the same launch. The isolated preparation measurement was 18.566 s with recomputation and 2.181 s with reuse, preserving exact script and receipt bytes. Dedicated startup verification is unchanged. Both builds, 209 dedicated checks, 27 client checks, 1593 playback checks and both campaign suites passed. All 73 saves and 1542 launch identities verified. Live transition timing, climbing, commander deployment and player-operated ballista remain pending.
[Naval startup profile reuse](../../artifacts/verification/naval-startup-profile-20261114/RESULT.md).

2026-11-14 current: clientC12364A3/dedicatedFB0C4404 installed. The 2v3 repeat reached the server, selected a veteran archer, and returned to campaign cleanly. The archer used a climbing net before H and later became stuck below the sea on both roles. Both roles now initialize the exact native net before use and skip duplicate deployment callbacks. Replicas attach the climber on the native occupancy update. Both builds and 209 dedicated, 27 client and 1593 playback checks passed. The original stop component restores gravity and releases attachment for either stop result. All 73 saves were verified. Live climbing, commander deployment and player-operated ballista checks remain pending.
[Climbing net diagnosis and repeat](../../artifacts/verification/naval-climbing-net-20261114/RESULT.md).

2026-11-14 current: clientA88B3B7A/dedicated42E7ADD4 installed. The equipped 2v3 battle entered the dedicated mission, the selected fighter was controlled before H, the NPC ballista fired ten times, and the defeat returned cleanly to the campaign. The follow-up opens the native fleet orders during deployment and allows the original interaction to replace a friendly NPC gunner. Both builds and targeted verification passed. Repeat `Битва з балістою` for visible placement and manual fire. Two-machine testing is deferred.
[Equipped 2v3 playtest and follow-up](../../artifacts/verification/naval-2v3-playtest-20261114/RESULT.md).

2026-11-14 current: client2F166238/dedicatedED8A710D installed. The observed equipped 2v3 encounter captured a valid southern open-sea patch but opened in singleplayer because admission excluded that patch. Both roles already support the protected patch. The recorded opening passes admission and exact binding, and the production catalog reconstructs its five hulls and equipped fire ballista. Both builds, 198 dedicated checks, 27 client checks, 1593 playback checks and both campaign suites passed. Repeat the same save with the new launcher. Two-machine verification remains deferred.
[Equipped 2v3 open-sea entry](../../artifacts/verification/naval-open-sea-patch-20261114/RESULT.md).

2026-11-14 predecessor: clientBB4875E6/dedicated59F3FF94 installed. Per-ship visual snapshots use bounded compression when it saves bytes. A full fleet fixture transferred 19,967 bytes in 48 fragments instead of 62,677 bytes in 128 fragments. Both builds, 193 dedicated checks, 27 client checks, 1593 playback checks and both campaign suites passed. Verified 1542 launch identities and 71 saves. Live performance and battle behavior are pending. Two-machine verification remains deferred.
[Large fleet visual transfer](../../artifacts/verification/naval-fleet-motion-transfer-20261114/RESULT.md).

2026-11-14 predecessor: client334C1E6C/dedicated20341F7E installed. Larger naval manifests use bounded compression within the existing packet budget and retain the exact opening digest and all ship object identities. The equipped eight-versus-eight fixture transferred 21,308 bytes from 104,793 bytes of JSON. Both builds, 159 dedicated checks, 27 client checks, 1593 playback checks and both campaign suites passed. Verified 1542 launch identities and 71 saves. The user is preparing the qualifying campaign save. Live multi-versus-multi and equipped ballista checks take priority over raid work. Two-machine verification remains deferred.
[Large fleet transfer and verification](../../artifacts/verification/naval-large-fleet-transfer-20261114/RESULT.md).

2026-11-14 predecessor: client119CB355/dedicated8B7B1361 installed. Naval ship upgrade import now resolves official artillery before deserialization. The fleet opening requires enough fighters for every hull within the native eight-per-side limit. The 151 dedicated checks include all seven Battle Knarr ballista variants and sixteen distinct fleet assignments. Both builds, 27 client checks, 1593 playback checks and both campaign suites passed. Verified 1542 launch identities and 71 saves. Prioritize live multi-versus-multi and equipped ballista checks ahead of raid work. Two-machine verification remains deferred.
[Equipped warships and large fleet verification](../../artifacts/verification/naval-equipped-fleets-20261114/RESULT.md).

2026-11-14 predecessor: clientC277BC80/dedicated99508FA3 installed. The protected naval opening admits both native port blockade events and verifies the original port and event subtype before campaign writeback. Participating shipless allies can serve on allied hulls. Both builds, 140 dedicated checks, 27 client checks, 1593 playback checks and both campaign suites passed. Verified 1542 launch identities and 71 saves. Live blockade, deployment, equipped ballista and newly admitted scenes remain pending. Two-machine verification is deferred. Full cycles0/all22 retained.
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

2026-11-12 current: client46F86A7A installed. Native36444 passed menu/initial helm but failed moving crew visibility/deck alignment and renewed helm access. Sixteen observations show3.10-3.24s hull lag. Startup/resume clock anchoring corrected;2370 playback checks and client/menu regressions pass. CompletedE554859F/serviceFB1AAF59, all71 saves/1542 pins verified. Fresh manual repeat prepared; full cycles0/all22 retained.
[Current evidence and limits](../../artifacts/verification/coastal-playback-start-20261112/RESULT.md).
Previous current/installed/launch notes below are historical.

2026-11-12 current: client37119269 is installed; host36444 launched for manual
repeat. Native36172/17580 passed selection/H/victory return, but orders/occupied
helm/bridge motion and combat-XP gaps prevent full acceptance. New client groups
native keyboard troop orders and exposes only freshly authorized friendly-NPC helm
requests. Build and targeted regressions pass; all71 saves/1542 pins verified.
Full cycles0/all22 retained. [Current evidence and limits](../../artifacts/verification/coastal-order-helm-live-20261112/RESULT.md).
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

2026-11-12 installed clientED171896 fixes native26252 deployment-entry crash:
AfterStart presents a spectator; Deployment waits for ready replicas, server phase
and matching canonical player/peer team. Original screen/mission tests33,
predecessor reproductions3 and existing client345 pass; only two compiled methods
changed. Both client copies installed,1543 recovery pins/all71 saves verified.
Recovery31324 passed with no save; completedCCBA623F/serviceF82E1155, all70 other saves
exact/inventory71. User closed game; fresh1542-pin ordinary host4300 launched05:52:22Z
with user retaining navigation control. Native gameplay remains pending. Dedicated
0A3645E2/privateC80A0E5F unchanged; full cycles0/all22 retained.
[Current evidence](../../artifacts/verification/coastal-deployment-entry-20261112/RESULT.md).
Earlier current/pending entries below are historical.

2026-11-12 current installed client594709A1 defers owned lobby guards until exact
native lobby ownership, before login. It fixes4DD0F683's eager optional-assembly
PatchAll failure. Framework50/startup11 checks and build pass; native11508 confirms
complete startup patch registration and completed campaign recovery72B8287E/
serviceF8F516EE. User closed extra server14088 and game; all70 other saves exact,
inventory71, zero roles. Fresh native-join-deferred-repeat passes1542 pins and is
ready for native battle verification. Dedicated0A3645E2/privateC80A0E5F/content
f3d27625 remain. Full cycles0/all22 retained. [Current evidence](../../artifacts/verification/coastal-join-compat-20261112/RESULT.md).
Earlier current/pending pins below are historical.

2026-11-12 native fleet PASS: host6832/server30980 deployed original4vs1 ships.
Client join failed because its shared caller still used the old join signature;
subsequent dump proves a late original matchmaking refresh after logout. Campaign
recovery20752 completed623AFF31/service5FFAA64E, all70 other saves exact/inventory71,
zero roles. Client candidate4DD0F683 fixes exact enum Player join and retires only
the explicitly released host lobby presentation. Build77 warnings/0 errors;
47 current checks,15 predecessor reproductions and11 startup checks pass.
Installation/native repeat state is recorded in the [current join/lifetime report](../../artifacts/verification/coastal-join-compat-20261112/RESULT.md).
Dedicated0A3645E2/privateC80A0E5F/contentf3d27625 retained. Full cycles0/all22 retained.
Earlier current/pending launch and save pins below are historical.

2026-11-12 startup native PASS: host16508/server17008 registered and ran campaign
map; next fleet creation failed because original formation SpawnShip bypassed the
origin-only observer. Campaign recovery completedEE778E9A/serviceB3E86527; all70
other saves exact/inventory71; user closed both roles. Installed correction0A3645E2
observes the original formation route, retains all manifest guards and passes95
new actual-method assertions plus398 existing server checks. All1542 pins/71 saves
verified; fresh host6832 launched04:45:01Z. Native repeat pending;
client0780F6B4/privateC80A0E5F/contentf3d27625 unchanged. Full cycles0/all22 retained.
[Current fleet correction and installation evidence](../../artifacts/verification/coastal-fleet-spawn-20261112/RESULT.md).
Earlier launch/save state below is historical.

2026-11-12 04:21Z startup follow-up installed client0780F6B4/serverB85AE17B;
privateC80A0E5F/contentf3d27625 unchanged. Actual dedicated6180 crash was the
obsolete13-argument RegisterGame selector; corrected to exact1.5.7 full15-argument
route. Client enum-join and camera overload startup failures are also corrected.
Both builds and actual native-method startup probes11/22 pass;22,640 client and
16,902 server bodies unchanged. All71 saves and1542 launch/resource pins verified;
completedE573EA36/service7F88E7B2 retained. Fresh host16508 launched04:21:00Z from
native-startup-repeat; server readiness/native battle acceptance pending. Full
cycles0/all22 unchanged. [Current failure/correction/install evidence](../../artifacts/verification/coastal-version-compat-20261112/RESULT.md).
The initial post-update candidate and first launch below are superseded.

2026-11-12 post-update: Native1.5.7/WarSails1.3.7 compatibility installed:
client58A96C7F/serverA48C2359/privateC80A0E5F, contentf3d27625. Both role builds,
client345/server398 native-type checks, projection audit and four shared contract
suites pass. All71 saves preserved; completedE573EA36/service7F88E7B2; zero roles
at install. Fresh launch preparation is active; native acceptance still pending,
full cycles0/all22. Old discovery404 and launch pins are historical.
[Current compatibility/install evidence](../../artifacts/verification/coastal-version-compat-20261112/RESULT.md).

2026-11-12 02:40Z: installed naval candidate920FBE2E/6954396D unchanged. Host8452
relaunched after reboot, but dedicated34032/15536 fail original official service
discovery with HTTP404 before mission readiness. Exact unauthenticated GET still404;
same request/native build succeeded November10. Cause of remote404 not established.
Campaign recovered, completed checkpointE573EA36/service7F88E7B2, all70 other saves
exact/inventory71. Native cycles0/all22 unchanged. [Diagnosis and next action](../../artifacts/verification/coastal-discovery-20261112/RESULT.md).
Earlier launch/preflight/save pins below are historical; do not replay them live.

2026-11-11 installed client920FBE2E/server6954396D completes original remote helm
capture and format4 presentation, retaining prior oar/agent/registry integration.
Both builds and client345/server398 managed checks pass;17 shared contracts match.
All71 saves preserved; zero roles at installation. Fresh native repeat preparation
is in naval-helm-authority-build; actual preflight governs launch. Native crew/oar/
appearance, commander/start and full cycle remain unverified. Full cycles0/all22.
[Current evidence and next work](../../artifacts/verification/coastal-helm-authority-20261111/RESULT.md).
Earlier current/pending entries below are historical.


2026-11-11 current source-only client4FFFA932/server964243FB completes original
client ship registry, once-only machine deployment and mission-end removal.
Client build and210 managed assertions pass; server/shared contracts unchanged.
NOT INSTALLED: client agent presentation and native crew/oar/appearance acceptance
remain. Full cycles0/all22. [Current evidence and next integration](../../artifacts/verification/coastal-client-registry-20261111/RESULT.md).
Earlier current/pending entries below are historical.


2026-11-11 current source-only client26D31E62/server964243FB synchronizes complete
native fleet assignments and routes exact client deletion through original cleanup.
Both builds and982 managed assertions pass. NOT INSTALLED: client AllShips/agent
presentation composition and native crew/oar/appearance acceptance remain. Full
cycles0/all22. [Current evidence and next integration](../../artifacts/verification/coastal-fleet-assignments-20261111/RESULT.md).
Earlier current/pending entries below are historical.


2026-11-11 current source-only dedicated1DDE6521 resolves live naval ownership from
original root registry/formation, preserving campaign provenance. Build and330
managed assertions pass; client8B0A0B98 unchanged. NOT INSTALLED: client assignment/
lifetime and native crew/oar/appearance acceptance remain. Full cycles0/all22.
See [current server boundary and next integration](../../artifacts/verification/coastal-fleet-lifetime-20261111/RESULT.md).
Earlier current/pending entries below are historical.


2026-11-11 current source-only client8B0A0B98/server6B37FDA9 now synchronizes naval
deployment phase, prebattle commander orders and confirmed H start presentation.
Both builds and806 targeted managed checks pass. NOT INSTALLED; native capture/
removal assignment, crew/oar/appearance acceptance remain. Full cycles0/all22.
See [current source and next work](../../artifacts/verification/coastal-deployment-client-20261111/RESULT.md).
Earlier current/pending entries below are historical.


2026-11-11 01:35Z: source-only clientB7219ECA/serverB53571E4 composes original naval
end/retreat, logical reserve routing and validated fleet capture outcomes. Both builds
and182 original-type checks plus startup/result suites pass. NOT INSTALLED; client
deployment/replica lifecycle and native crew/oar/appearance acceptance remain open.
Installed6CB21CC8/93D89812/private43B3FD49 unchanged, zero roles. Full cycles0/all22.
See [current outcomes and next work](../../artifacts/verification/coastal-native-outcomes-20261111/RESULT.md).
Earlier current/pending entries below are historical.


2026-11-11 01:08Z: source-only clientE82D5D30/serverFC28A7E2 now wires the original
naval spawner/deployment and authenticated H start. Manual crew queues/spawning
are removed.192 managed checks pass, both builds77/49 warnings,0 errors. NOT
INSTALLED: original retreat/end, reserve routing and client deployment presentation
remain incomplete. Installed6CB21CC8/93D89812/private43B3FD49 unchanged; zero roles.
Latest native crew/oar/appearance failures remain; full cycles0/all22. See
[current composition and next work](../../artifacts/verification/coastal-native-cutover-20261111/RESULT.md).
Earlier current/pending entries below are historical.


2026-11-11 00:47Z: source-only logical-result candidate clientE174A853/serverBEF9BA23
preserves one fighter across physical generations and explicitly counts routed
unmaterialized reserves. Full campaign-result contract suite passes; ledger72
assertions/11 scenarios. Both builds pass77/49 warnings,0 errors. Original spawner
composition/start remains pending; not installed. Installed6CB21CC8/93D89812/
private43B3FD49 unchanged, zero roles. Full native cycles0/all22. See
[result boundary and next cutover](../../artifacts/verification/coastal-logical-results-20261111/RESULT.md).

2026-11-11 00:33Z: source-only dedicated96E40123 adds a protected per-individual
supplier for the original naval allocator.72 managed checks exercise original
supplier/context consumption for both player sides and service-removal callbacks;
16,622 existing server bodies unchanged. It is NOT activated in mission composition
or installed. Installed6CB21CC8/93D89812/private43B3FD49 remain; zero roles verified.
Original sole spawning/deployment, results and native crew/oar/appearance acceptance
remain open; full cycles0/all22. See [supplier prerequisite and limits](../../artifacts/verification/coastal-native-supplier-20261111/RESULT.md).

2026-11-11 00:14Z: source-only serverB6BD81FC now supplies exact per-entry naval
hero/player identity, captured statistics and original campaign power. Six original
naval player queries and two native character-reference writer sites are adapted;
registered network templates and other payload fields remain unchanged.330 managed
checks pass; dedicated49 warnings,0 errors. ClientE4D8079F unchanged. NOT installed:
6CB21CC8/93D89812/private43B3FD49 remain, zero roles. Original sole spawner/deployment,
native UI and crew/oar/appearance acceptance remain open; full cycles0/all22.
See [current identity integration and limits](../../artifacts/verification/coastal-troop-identity-20261111/RESULT.md).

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

2026-11-09 23:10Z: native naval exit repair PASSED on installed DFAB/838F/private43B3.
Sessiond7b59057/opening78603b91: four shutdown messages each consume five bridge
entries and reject safely; no MBNetworkBitException. Fresh exact Map recovery,
completed checkpoint0884792F/service56C3B072, all70 other saves unchanged. User
closed both roles; authoritative closure audit proves zero roles at23:10:51Z.
New user report: return-to-oars order ignored, battle start/commander control
unavailable. Audit deployment/roles/order transport separately from oar visuals.
Full cycles0/all22 acceptance gates remain. Earlier pending exit states historical.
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

2026-11-09 Goal active; installed naval candidate:
client1A41E8F0/server170276DC/private43B3FD49. Server1702 finalizes queued startup
frames once after fleet creation, before an empty server's dt=0 tick can discard
them. Native source/PE evidence establishes the queue-loss hazard; actual causal
acceptance is pending. Only AfterStart changed from D37D,16,395 methods unchanged.
Build/startup contracts passed; installed22:16Z with exact D37D rollback and saves
preserved. Fresh startup-frame-build launcher pins all150 matched before GUI launch22:18:22Z;
host161584 is live, native result pending. The launcher manifest is consumed.
See [startup frame candidate](../../artifacts/verification/coastal-crew-transform-20261109/STARTUP_FRAME_QUEUE_PLAN.md).
The server9601 native repeat still showed body/global-frame divergence; its
checkpoint recovered normally. C62F native repeat confirms active body physics
and no Disabled flag, but unchanged entity frame and falling crew/player.
D37D actual repeat confirms both raw and smoothed body motion, while the entity
global frame remains initial and crew/player fall. Eight samples exclude stale
smoothing, Disabled, hidden entity and parent attachment; the exact transfer gate
is still unresolved. Fresh Map recovery passed at22:02Z; completed checkpoint
766E9C69/serviceC7D7D5C9 and all70 other saves were verified after closure.
Authoritative CIM at22:06:02Z proves zero roles. The D37D manifest is consumed.
See [current frame-gate evidence](../../artifacts/verification/coastal-crew-transform-20261109/FRAME_GATE_PLAN.md).
Naval hits/casualties now use shared
combat-event capture and the existing host XP/result pipeline, with a per-mission
spawn ledger and an explicit complete-capture flag to prevent environmental
casualty fallback XP. Both builds and focused result/progression/startup contracts
pass; full native verification is pending. Deck/rower transport and
remaining original-handler integration are open; full cycles0/all22 gates remain.
See [implementation and native scheduling evidence](../../artifacts/verification/coastal-crew-transform-20261109/IMPLEMENTATION.md).
Older installed/research-only statements below are historical.

2026-11-09 original-first naval audit: all 31 explicit campaign factory handlers
reviewed, including six inherited bases and 601 core/naval counterpart methods.
Decision: 16 originals on specified roles, 9 data/lifecycle adapters, 4 targeted
compatibility adaptations, 2 campaign-process-boundary integrations. No full
replacement of naval simulation algorithms proven necessary. This supersedes
earlier reuse/replacement interpretations, not the native transport findings.
Research only; installed build and all 22 acceptance gates unchanged, full cycles 0.
Read [the complete original-reuse audit](../../artifacts/verification/coastal-crew-transform-20261109/ORIGINAL_REUSE_AUDIT.md).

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


2026-11-07 latest naval: authored-geometry candidate1505D162/9A5E5664 PASSED native
startup and exact Map recovery, but FAILED first ship before scripts: null prefab
entity. Host123804/DS145364/session9fa143ce/opening3594c866, actual1v4/61v62/coastal07.
Native dispatch3d6100 selects packed reader264b30 when DsAssetPackages exists;
its nested_prefabs_packed.xml is missing, so loose1275 entities are bypassed.
Both roles closed; all70 other saves exact, owned completed serviceA7A9196A.
Packed-directory correctionB468810D/221CDB26 is installed:4174-path audit,71 saves
unchanged,1481 launcher checks pass;private301CAEAD/70TPACs unchanged. Naval profile
0f054c0e/base unchanged. Native repeat pending. Full naval passes0. Continue
[packed prefab correction](../../artifacts/runtime/host-coastal-packed-prefabs-20261107/PLAN.md).
Earlier pending/live notes below are historical.

2026-11-07 latest naval: proper dedicated TPAC candidate35105494/4940027B PASSED
actual startup/fresh Map binding onNov6 (host114092/DS142984/session76f24476).
All71 saves/checkpoint unchanged; zero roles on resume and4165-path audit passes.
Authored geometry v3 is installed/audited4169 paths, all71 saves exact;1480 launcher
checks pass. GUI host123804 launched Nov6 22:45UTC; native v3 battle pending. Private301CAEAD,
client1505D162/server9A5E5664, naval c0dbac49/base unchanged.192 original/v3 sail
dimension calls yield1152 bit-identical scalars with0 render accesses;20 bridge
scope checks,86 geometry checks,24 migration checks,267022 CIL checks and461
startup assertions pass. Full naval combat passes remain0. Continue
[current geometry retry](../../artifacts/runtime/host-coastal-authored-geometry-20261107/PLAN.md).
Earlier current/pending notes below are historical.

2026-11-06 latest naval: direct client TPAC alias C188E78B/80B994A1 FAILED native
startup twice, Rgl.dll/c0000005/RVA17788d in material shader resolution. The watchdog
also failed before CLR initialization (empty dump). Host112556 exited via menus
without saving; no new mission/checkpoint. Proper file-only server-package
projection is being implemented: research reproduces69 official dedicated files
byte-for-byte, with18,930 exact matched assets across76 packages. Dedicated packing
omits render meshes, so authored sail/boarding CPU dimensions need their own
contract; no fake physics or zero dimensions. Native passes remain0. Continue
[the current investigation](../../artifacts/runtime/host-coastal-ds-assets-20261106/RESULT.md).
Earlier pending/reuse notes below describe rejected or historical candidates.

2026-11-06 latest naval: actual diagnostic proved authored hull/sail resources
absent despite correct root physics description. Native directory selector0x2b5a60
requires DsAssetPackages when the client package/source pair is unavailable; the
adapter exposed only AssetPackages. Exact dedicated alias is corrected/verified,
normal clientC188E78B/server80B994A1 installed,2758 paths and all71 saves exact.
All70 original TPACs hashed; private v2 script bytes/base profile unchanged; naval
profile1ce748bd. No probe methods/calls in normal builds. Partial-ship order cleanup
passed actual both-role Map recovery in the prior run; owned serviceE83B35D9...,
all70 other saves exact. Current GUI host112556 launched; native package/fleet/
boarding/full-cycle acceptance pending. Continue [dedicated package retry](../../artifacts/runtime/host-coastal-ds-assets-20261106/RESULT.md).

2026-11-06 current naval retry: the bounded native exception capture proved the
first-ship NullReferenceException is in RopePileBaked.OnInit. The v2 private script
projection removes only rope rendering accesses, preserving stock hook geometry;
48 varied comparisons are bit-identical with a null server mesh. Both builds,
461 startup assertions,267022 CIL assertions,32 projection/migration checks and
56 compiled guards pass;52 real methods prepare. Candidate D7F89B1C/FF739923 and
private9B613920 are installed:2684 paths verified, all71 saves unchanged. Only
naval profile changed; authored resource payload/base profile unchanged. GUI host
121960 has launched; native fleet/boarding/full-cycle acceptance remains pending.
Read [current rope retry](../../artifacts/runtime/host-coastal-rope-20261106/RESULT.md).
Earlier candidate/live-role notes below are historical.

2026-11-06 latest native script-compat retry: installed1101CB12/E1EE9053 with
private naval DLL942F8A9D and naval profile6a84f485.2680 installed/preserved paths
and all71 saves passed staging. Real coastal factory no longer throws the prior
missing API, but first-ship initialization throws NullReferenceException with an
empty inner logged stack. No fleet/combat/full-cycle pass. Host checkpoint and
fresh matching dedicated Map recovery both passed; the old cleanup loop did not
recur. Both roles subsequently CLOSED around00:08UTC; all70 non-owned files,
including62 ordinary saves, remain exact after exit. Project-local Microsoft
exception tracing/reader is prepared; the initial trace captured shutdown only,
not a battle repeat. Continue [current investigation](../../artifacts/runtime/host-coastal-script-compat-20261106/RESULT.md).

2026-11-06 latest naval: the real first-ship factory crossed the old predicate
and exposed14 missing dedicated Engine APIs (35 call sites,2 story-only).
Host checkpoint recovery completed; dedicated partial-start cleanup looped and
did NOT establish fresh map recovery. Both roles later closed. The user explicitly
prioritized completing naval compatibility and repeating the same coastal battle.
A private deterministic NavalDLC derivative preserves7335 method bodies, changes
exactly21 admitted render-cache/bridge bodies and replaces only2 bridge getters
with real single-meta-mesh bounds. Official/native DLLs remain unchanged.
Both builds,461 startup assertions,11 projection integrity checks,24 lifecycle/
geometry checks,49 real-method JIT preparations and32 existing guard checks pass.
Installation is in progress; native fleet/boarding/full-cycle acceptance is pending.
Use [the script compatibility retry](../../artifacts/runtime/host-coastal-script-compat-20261106/RESULT.md).
All live-role statements below are historical.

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


2026-11-06 CURRENT naval: the new native startup failure is established from the
21:54:20 UTC dump as a failed 263-character raw relative XML path, followed by an
unchecked native write. The shortened CoopNavalResources adapter and final native
path capacity guard are built and installed, preserving all 1275 entities/45 folders.
Focused/source/compiled checks pass; base identity and all 71 saves are unchanged
at staging. Current GUI-launched host138540 is live; native fleet/full-cycle
acceptance remains pending. Use [the native-path retry](../../artifacts/runtime/host-coastal-path-20261106/RESULT.md).
Earlier nested/prefab preparation notes below are historical for installed identity.


2026-11-05 CURRENT naval: last native attempt confirms core ShipVisual was already
registered but the engine lacked lightlongship_ship_nested. Host recovered and
both roles closed. Approved resource correction projects all 1275 official packed
nested prefab entities into the native loose NestedPrefabs format, preserving
45 folders and every authored subtree. Naval identity includes the packed source;
base identity unchanged. Both builds, resource/startup contracts and 102 existing
compiled checks pass. Result guard final pass follows intermittent fixture
failures (cause unresolved). New DLLs and resources installed with exact preserved
preimages, original save unchanged, zero roles; PS5.1/7 launchers verified.
Native prefab/fleet acceptance still pending; use the new manual launcher:
[nested prefab retry](../../artifacts/runtime/host-coastal-nested-20261105/RESULT.md).

2026-11-04 CURRENT. The approved r21 land scenario build is installed. Both builds
and all 27 contract projects passed. The test queue lists nine land scenarios.
Eight have available save files, including the verified village copy. Relief
requires a matching save. Native r21 acceptance is pending. See
[r21 queue and status](../../artifacts/runtime/host-all-land-r21-20261104/LIVE_STATE.md).

2026-11-03 CURRENT. The r19 Zeonica attacker assault passed with 2000 concurrent
agents and one result application after campaign return. Both roles closed.
The approved r20 daytime hideout path is installed for the selected-roster test.
Both builds and 27 contract projects passed. Live hideout verification is pending.
See [r20 status](../../artifacts/runtime/host-hideout-day-r20-20261103/LIVE_STATE.md)
and [r19 siege result](../../artifacts/runtime/host-siege-scene-r19-20261103/RESULT.md).

2026-11-03 CURRENT: approved siege scene correction12 IMPLEMENTED; r19 PREPARED,
native repeat pending. Fixed siege selection returns before map-patch lookup and
the same context flag suppresses field direction. Only BattleDetector changed
17added/16removed vs fresh preimage; guard/counter/field predicate retained. Builds
77/49warnings0errors,focused388+66,canonical27/27,compiled counter guards pass.
r18 CLOSED naturally/all65 saves unchanged/no checkpoint or2000 materialization.
Client50F466/DS38A711 staged with45 fresh preimages/all65 unchanged/locks released;
actual PS5.1/7 launch preflight/readiness pass. User asked to launch r19 manually.
Read [verification12](../../artifacts/verification/host-siege-scene-20261103-12/RESULT.md)
and [r19 current state](../../artifacts/runtime/host-siege-scene-r19-20261103/LIVE_STATE.md).
Older r18 open-role/pending-approval/prepared notes below are historical.

2026-11-03 CURRENT r18 native attempt REJECTED before checkpoint/unload. Exact
host101104/DS92328 remain OPEN, session7cc0b6f255f8424a9d4536430103ad55. Zeonica
attacker UI2045v577/budget2000. Fixed empire_town_d incorrectly retains field patch100,
coords/direction; host guard stops mixed capture. All65 saves unchanged/no new
current-session checkpoint/prior service completed. No2000-agent battle or hang
reproduction yet. Read [r18 RESULT](../../artifacts/runtime/host-siege-cycle-r18-20261103/RESULT.md)
and [proposed correction](../../artifacts/runtime/host-siege-cycle-r18-20261103/siege-01/capture-rejection/FIX_PLAN.md).
Source correction pending explicit approval; do not replace live DLLs or start a
second game. Earlier prepared/zero-role notes below are superseded.

2026-11-03 CURRENT: approved host siege integration11 is implemented and r18 PREPARED,
native pending. Typed standard on-walls openers/detached state and validated stock
restored-engine writeback added; field/village/counter source retained. Both isolated
builds77/49 warnings0errors;388+66 focused assertions and canonical11b27/27 pass.
ClientCF998B/dedicated38A711 staged with45 preimages/all65 saves unchanged/locks
released. User selected Осада міста and explicitly waived smaller siege prerequisite.
First manual launch failed before game creation due artifact UTF-8/JSON-array5.1
compatibility; corrected, actual5.1/7 preflight+readiness pass,zero roles at verification.
Read [verification11](../../artifacts/verification/host-siege-20261103-11/RESULT.md)
and [r18 current state](../../artifacts/runtime/host-siege-cycle-r18-20261103/LIVE_STATE.md).
Actual2000, siege aftermath/multi-stage and prior two-client hang remain unverified.
Older notes stating siege integration is absent or awaiting approval are superseded.

2026-11-03 CURRENT: r17 CLOSED after2/2 targeted attempts.5v7 and9v7 victories on
unchanged correction10 passed normal counts/Idle/exact restore/once-only aftermath,
user-confirmed loot/map; strict delayed-hit proof INCONCLUSIVE both.0 single-member
post-terminal projectile events; pooled timing pairs2/1 ambiguous. All64 ordinary
saves unchanged,total65,current completed service06B772...AE3A,candidate retained,
zero roles/no forced stop/no rollback. Read r17 RESULT/LIVE_STATE/closure.json.
User proposes moving observation into other battles/large sieges (2000). Host siege
pre-open integration is absent; existing siege aftermath needs a mission. Native
event cap16384 and pooled attacker identity limit observation. New concrete plan
awaits approval; no source/build/environment changes for siege work yet.

2026-11-03 CURRENT: targeted r17 field-01 normal victory cycle PASS, delayed hit
INCONCLUSIVE. Same new host111088/dedicated73228,session5908cefbe98a453e83713dc25198cb3c
remain open. Actual5v7/battle_terrain_n,counts5/7/OtherRemoved0, native Idle/exact
restore/one consumption,user-confirmed prisoners/loot/map,other64 saves unchanged.
Completed current service9CBC1C...5CCD. Artifact admission corrected to accept3
individual opposing archers and exclude2 pooled entries; initial nominal4/all7
assumption was too strict. Strict delayed-hit checker/source/build unchanged.
Opening binding observed during mission; roster/checkpoint copies explicitly postbattle.
User asked to reload original in SAME game/server,stop before Attack for second/final
attempt. Read r17 LIVE_STATE/field-01 RESULT; no qualifying native bug pass yet.

2026-11-03 CURRENT: user-approved targeted delayed-hit r17 PREPARED, not launched.
Unchanged correction10 clientCE60D7/server38A711, validated source/full27 evidence,
45 fresh preimages/all65 saves unchanged, completed predecessorBBA4E3...F36E7 copied,
zero real roles and released shared install locks. No source/build/diagnostic changes.
Strict checker unchanged: actual r15 duplicate rejected; all3 r16 no-event results
remain inconclusive. Target boundary admits original4v7/seven individual archers,
rejects later7v7/village fixtures. At most2 native attempts; keep another opponent
alive so the delayed hit arrives before battle end. Manual fresh startup pending.
Read artifacts/runtime/host-delayed-hit-r17-20261103/PLAN,PREPARATION,LIVE_STATE and
the [counter finding](HOST_BATTLE_RESULT_COUNTER_FINDING_2026-11-03.md) before action.
Native qualifying delayed-hit acceptance is still PENDING, no performance claim.

2026-11-03 CURRENT: r16 CLOSED, three native cycles on correction10 accepted for
scene/lifecycle/ordinary accounting: field4v7 defeat/captivity, field7v7 victory,
then village Raid28v41/empire_village_004 victory. Same host102808/dedicated95596;
each reached native Idle before exact restore and consumed its result exactly once.
All entry counts agree,OtherRemoved0. User confirmed each applicable aftermath.
The qualifying single-NPC post-terminal projectile case remains INCONCLUSIVE;
pooled village entry events cannot identify an individual delayed projectile owner.
See [counter finding](HOST_BATTLE_RESULT_COUNTER_FINDING_2026-11-03.md), r16 RESULT,
LIVE_STATE and per-cycle acceptance. Both roles closed; exact unchanged temporary
village fixture removed, all64 ordinary saves unchanged,total65/one v2 service.
Completed serviceBBA4E3...F36E7 and clientCE60D7/server38A711 retained, no rollback.
No measured CPU/RAM/GPU comparison or full defect/feature acceptance.

Historical preparation and earlier current notes below are superseded by this entry.

2026-11-03 CURRENT: user-approved counter correction10 IMPLEMENTED and r16 PREPARED.
Inactive result lookup now reads existing same-mission/exact-origin history without
registration/counter/cache writes; live enrollment/index reuse behavior is retained.
Both isolated10 builds PASS77/49 warnings,0 errors; full canonical10 PASS27/27;
compiled read-only inactive-path checks PASS both candidates. Old4328 and the actual
r15 delayed-hit result remain red. Native qualifying delayed-hit/field/village
acceptance is PENDING. ClientCE60D7/server38A711 installed after zero-role checks,
45 fresh preimages/all65 saves unchanged; locks released, no automatic game launch.
Read r16 PLAN/LIVE_STATE and verification10 RESULT before action. Original small
fight unchanged; user-overwritten Атака на поселення is preserved, not a fresh
precombat village fixture. No Goal/commit/package/default enablement.

Root cause resolved from r15 events: archer wounded112.73125, arrow hits112.94993;
old querying re-enrolled the inactive owner after live cache cleanup. See the
updated counter finding for exact evidence, source/compiled chain and limitations.
r15 roles are now CLOSED (closure.json).63/64 field-baseline files unchanged at
closure; the user saved the village-named ordinary slot. Completed service verified,
no generic rollback. Historical open-role/unresolved notes below are superseded.

2026-11-03 CURRENT: r15 base village raid AND current-candidate field scene/lifecycle
regression accepted in the SAME host110636/dedicated77424; roles remain open.
Village28v41 -> actual ordinary reload -> field4v7/battle_terrain_n/patch99 with
direction. Both victories, native Idle/exact restore,1 result consumption per
transition, completed stable-world service and user-confirmed aftermath passed.
Field user confirmed prisoners/loot/map. Other64 FIELD-baseline files unchanged,
total65; one ordinary file changed during user save/reload BEFORE that baseline
and its current bytes are preserved. Service now completed SHA4F01F7...0C945.
Field result-counter discrepancy remains OPEN: one NPC snapshot1/counter2,
OtherRemoved1; only1 exact pre-spawn call logged, no extra physical fighter proven.
Do not claim full exact ledger fidelity. Read
[counter finding](HOST_BATTLE_RESULT_COUNTER_FINDING_2026-11-03.md), r15 RESULT,
field-regression/acceptance.json and LIVE_STATE before acting. No new source fix.

Historical r15 village acceptance:
Same host110636/dedicated77424, empire_village_004/Raid28v41. Fresh native capture
has index-1/coordinates0/0/no field direction; exact equipment17 accepted entries,
69 materialized agents, interactive user combat and attacker victory. Native
Logout/Idle -> exact checkpoint restore ->1 consumed audit/1 completed transition.
User confirmed prisoners/loot/raid continuation; native raiding menu also observed.
Existing v2 service intentionally overwritten/completed (SHA204CB5...718B); other64
prior saves unchanged,total65. Field regression was subsequently checked above.
Its predecessor service/all65 hashes are preserved under r15/field-regression;
user asked to save needed progress, load original test smal fight in the SAME game
and stop before Attack7v. See r15 RESULT/village-acceptance/LIVE_STATE and real roles.

Approved village correction09 is implemented and installed for r15.
Only runtime edit: BattleDetector.TryBuildCampaignSceneSelectionContextSafe reads
the owned pre-open initializer scene before selecting the complete scene context.
Both isolated09 builds PASS77/49 warnings, zero errors; full canonical09 PASS27/27.
ClientDA19FB/server4328 staged with45 fresh controlled preimages; all65 saves
unchanged during preparation, shared locks released, no automatic game launch.
Native village raid acceptance passed; other village situations/maps/outcomes,
remaining scenarios and full ledger fidelity are not inferred.
See artifacts/verification/host-village-20261102-09/RESULT.md. No Goal/commit/release.

r14 village test FAILED interactive readiness; both roles CLOSED.
Exact empire_village_004/Raid28v41 joined and its full snapshot was acknowledged,
but captured village data retained field patch95. The existing village/equipment
contract correctly blocks readiness. Root cause: native pre-open initializer is
used only after scene/patch selection. See r14 RESULT, FIX_PLAN and captured red
fixture. r14 made no source fix; the subsequent approved09 correction is above.
Native Idle/exact checkpoint restore without outcome passed before closure;
checkpoint completed, failed instance durably abandoned,0 results consumed. Other64
prior saves unchanged; existing owned v2 service intentionally overwritten,total65.
Late own result retained privately and not applied. Accepted DEF52E/4328 retained.

Historical r14 preparation: user requested base village acceptance. Fresh preparation
verifies unchanged accepted clientDEF52E/dedicated4328,45 controlled preimages/all65
save hashes and released shared installation locks, without replacing binaries or
launching. User asked to manually launch r14 Start-Host-Canary.cmd, load original
Атака на поселення and reach its village battle-start choice without opening it.
Read r14 PLAN/LIVE_STATE, expected-checkpoint.json and real roles before action.
Exactly one existing world-owned v2 service is expected to change; other64 files
must remain unchanged. r13 is CLOSED via
closure.json; accepted installation retained for r14, no preimage rollback.

r13 schema2 checkpoint reload/reuse NATIVELY ACCEPTED.
Same host67300/dedicated46764: two full field victories separated by an actual
ordinary reload, fresh journal IDs, SAME v2 storage/name, exact restore and one
consumption per result. User confirmed both loot/map returns. All64 prior saves
unchanged; count64 ->65 ->65, exactly1 v2 service. Read r13 RESULT/LIVE_STATE and
reload-acceptance.json/real identities before acting. Roles subsequently closed;
all64 prior files unchanged at closure, accepted binaries retained for r14.
ClientDEF52E/dedicated4328; both isolated08 builds pass
77/49 warnings, zero errors; targeted388 assertions and all27 canonical08b projects
pass. A stable native-world key owns storage while runtime result identity stays
unchanged. Native ordinary-save reload acceptance passed. Staging protected64
saves/43 preimages; no game was
launched by staging. r12 is CLOSED: all63 prior saves unchanged,29 files restored
or preserved, service saves/evidence retained. No Goal, commit or release.

r12 TWO BASE FIELD CYCLES ACCEPTED. Same host111816/
dedicated112020, clientDB3A/server4328.4v7 then13v16: own join -> user plays Yorig ->
authoritative victory -> native Logout/Idle -> same-PID restore -> aftermath once
-> global map. Player knockout also exercised in battle2. Same service overwritten;
all63 prior saves unchanged, total64. User confirmed second loot/map return and
explicitly resumed after Esc. Cleanup subsequently completed. Read r12 RESULT.md, LIVE_STATE.md,
field-acceptance.json and actual role identities before any action.
Both isolated07 builds/all27 c7 contracts pass. Accepted native field coverage is
two victories, including player knockout; all-nine/Naval land, broader failure,
complete XP/event fidelity, ambiguous legacy IDs and performance gates
remain open. Host participation remains default-off. No Goal or release.

Historical status snapshots below are superseded by the current note above.

r11 CLOSED; both native logouts reached Idle before restoring
the campaign, and the second transition authenticated freshly in the same PID.
Server discovery now has an exact cause: own name/session/port/mode match, but
advertised Map=empire_town_d instead of battle_terrain_n. No join issued.
All62 prior saves unchanged;29 files restored/preserved, clientDB3A retained and
dedicated b34 restored; no roles. See r11 RESULT and the current host guide.
New source adds the stock native listing refresh before owned StartMission;
both07 builds/all27 c7 contracts PASS, first native publication/join/full field
cycle accepted; second result/all-nine/Naval/failure/performance gates remain open.
r10 CLOSED. Automatic native login reached AtLobby, but exact
server selection never matched; no battle join issued. Two failure recoveries in
one host PID reused one service slot. All61 pre-existing saves unchanged;29 files
restored/preserved. Client272344F6...44A0D4A retained; both dedicated copies b34.
No game roles remain. See [current host guide](HOST_CAMPAIGN_BATTLE_PARTICIPATION.md)
and artifacts/runtime/host-field-cycle-r10-20261102/RESULT.md.
ClientDB3ADAF0...169E2D has bounded r11 native release acceptance: explicit native
Logout -> Idle before teardown, all-issued-request tracking, bounded opt-in server
metadata. No full host battle,
all-nine/Naval/two-successful-cycle/performance acceptance. No Goal or release.

Historical status snapshots below are superseded by the current note above.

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

2026-11-02 CURRENT: r4/r5/r6 and the successful stock Steam control are CLOSED.
Client8197BB96...14B2B7 is installed; both dedicated copies remain b34. Both isolated
builds and all27 canonical c4 projects PASS. Native acceptance of the latest early
login ownership fix and the full host battle remains OPEN. Stock multiplayer via
Steam reached AtLobby in PID117748, running the actual game inside Launcher.exe.
Direct startup with process-only SteamAppId and the full unchanged installed BAT
started from tools both reproduced Steam-not-running; neither fixed the failure.
r6 cleanup verifies all60 saves and all10 controlled files unchanged, no game roles.
The user is asked to launch the SAME installed BAT manually with Base selected and
leave its one game open, to distinguish execution context from module behavior.
Read host-platform-login-r5 and host-bat-login-r6 RESULT/cleanup before another run.
Do not modify Steam registry, inject arbitrary launch context or infer a cause from
the stale registry PID (also present during successful stock login). No Goal active.
This entry supersedes stale current facts below.

ACTUAL CURRENT: host field retry r4 ACTIVE, PID87416, one host only. Read
artifacts/runtime/host-field-cycle-r4-20261102/LIVE_STATE.md and actual roles first.
Client CD17CBC7...E7F7EE6 and both dedicated copies1F31B3EE...5982F1 staged with fresh
preimages after both builds/all27 c3 projects passed. Source includes late-result
quarantine and owned-login-feedback cleanup. Native acceptance still pending.
r3 idle cycle passed again, reused the same service slot;57 ordinary saves and six
configs unchanged. Steam API was unavailable BEFORE and throughout the mode cycle;
the user restarted Steam. Do not attribute that existing failure to teardown.
This current entry supersedes all closed/installed facts below. No Goal is active.

2026-11-02 latest: host field canary r2 CLOSED and rejected for full acceptance.
Exact4v7 pre-open capture/save/owned dedicated setup and same-PID checkpoint return
worked, but native Steam login failed. A late empty server-finalizer result was
wrongly admitted by the ordinary audit after recovery. Source now adds durable
abandoned-instance rejection and exact login-feedback cleanup; native proof pending.
All58 pre-existing saves verified unchanged;29 preimages restored/verified. Client
rolled back to A7B70DCF...C33B69; both dedicated copies to b34. No game roles remain.
Read artifacts/runtime/host-field-cycle-r2-20261102/RESULT.md and cleanup.json.
Next bounded explicit platform trace must distinguish pre-existing login failure
from mode-teardown effects. Full battle/all-nine/Naval acceptance remains OPEN.
This entry supersedes older installed/live facts below. No Goal is active.

2026-11-02 current host participation: service-checkpoint route APPROVED. Actual
base native mode cycle PASS in PID103676, then graceful closure; six configs and
57 ordinary saves unchanged. Installed client A7B70DCF...C33B69 is the default-off
probe candidate (b34 preimage retained); dedicated remains b34. Later source adds
opt-in field/village battle integration and bound server acknowledgements, still
under implementation/acceptance. Full host battle cycle and Naval coverage NOT
proven. Read HOST_CAMPAIGN_BATTLE_PARTICIPATION.md and r1 RESULT before runtime work.
No Goal is active. Older status notes below are historical.
2026-11-01 host participation: exact 1.4.8 lifecycle/catalog investigation and
uncalled pure transition/checkpoint contracts are documented in
[HOST_CAMPAIGN_BATTLE_PARTICIPATION.md](HOST_CAMPAIGN_BATTLE_PARTICIPATION.md).
No native host transition or save/load adapter is active; installed b34 remains
the runtime baseline. The same-process reusable-checkpoint alternative is under
discussion. Normal approval mode applies; no Goal is active.

2026-10-31 CHECKPOINT / b34 two-PC test baseline: user authorized committing and
pushing the accumulated source and creating a fresh local test archive. The
earlier archive hold is superseded for this creation; archive upload/publication
is not requested. Use RELEASE_PACKAGING.md and TWO_PC_PREVIEW_TEST_EN.md.
r103 water acceptance below remains bounded local evidence. A separate base-game
siege on empire_town_d completed on b34:2622 healthy roster troops,2000 initial
foot agents (1500 attacker/500 defender), native reinforcements, final result
writeback and connected map return. One multiplayer peer; this does not reproduce
the tester's two-client khuzait_city_b defender freeze or establish its cause.
This chat is in normal approval mode; older Goal ACTIVE notes are historical.

ACTUAL r103 CLOSED / b34 locally accepted: user water PASS initially, after
VillageBattle empire_village_002 through aftermath, and connected save reload;
hero/training/background also accepted. Read r103/ACCEPTANCE.md. Exact reload
handshake PASS,17creates/0throws; durations are bounded observations, not full
scenario/remote proof. All7 configs/normal BAT restored, all12 installed files
and catalog/official sources verify, zero game roles. b34 retained. No test pending.
USER HOLD: WAIT WITH THE ARCHIVE. Local creation already completed; no distribution.
No further packaging/archive modification/distribution until user resumes.
Goal ACTIVE; remaining native/base/remote coverage separate, only one PC available.
Earlier CURRENT/ACTIVE notes below are historical.


r103/b34 INITIAL+AFTER VILLAGE WATER PASS (user), connected reload NOW pending.
Actual VillageBattle empire_village_002; postbattle assigned3 flowmaps/two materials
captured, current normal bound in river(copy) and static water, no creation throws.
Read r103/ACCEPTANCE.md and LIVE_STATE before action. Same roles36548/100920/94440;
before-reload protocol captured011502. Keep games open for After/Reloaded captures.
No new launch/cleanup. All offline checks pass; Goal ACTIVE/remote untested.


ACTUAL r103 ACTIVE / b34 INSTALLED: paired water retirement candidate, both builds/
all27 c26/all18 compiled checks PASS.12 fresh b32 preimages/seven configs, XML-only
catalog unchanged. Campaign36548 start2026-10-31T01:01:39.7852846Z. Manual first-map
water check requested; NO battle/reload yet. Read r103/LIVE_STATE and r102/RESULT.
Keep maps for initial scene/wake/assigned-material capture. b33 NEVER installed;
b34 follows stock and skips Delete if view clear fails. Visual cause not proven.
Goal ACTIVE; use actual owned roles before any action. Native acceptance pending.


NEW SOURCE b34/r102 (NOT installed): paired exact-scene public water retirement
before common layer/scene finalization, matching stock MapScreen.ClearGPUMemory.
Native finalization already frees the wake but omits assigned flowmap slot7
clear/rebind before entities disappear; this is new static evidence, not proof
of the remaining visual cause. Read r102/PLAN.md. Isolated builds pending.
Installed b32/r100 CLOSED/all7 match/normal BAT/no roles remains the partial
baseline. User is closing games; no launch/deployment/manual test pending.
Private r101 assigned-mesh reader compiled, saved dumps lack native ranges;
actual live assigned-material comparison remains open. Goal ACTIVE.

ACTUAL CURRENT r100 CLOSED / b32 PARTIAL: initial and post-save-reload water
user-correct, after battle dark again. Movement user-stable. Read r100/PARTIAL.md
FIRST: captured bad/good both have wake128/8/.994 and same four prepared programs;
post-join flag1/gameplay0 proven.116 source templates differ only in expected new
wake normal texture. Remaining cause is NOT missing wake/native identity; inspect
assigned material copies/full headers/render-view targets before another fix.
User closed all3 roles; all7 hashes match/normal BAT restored, b32 retained.
430.003s/14creates/0throws, no10min/full scenario/two-PC claim. No new run pending.
Goal ACTIVE. Do not add retries/extra Scene.Tick/global flags by guess.

ACTUAL CURRENT r100/b32 INSTALLED: both builds/all27 c24/all18 compiled checks
PASS. Fresh12 b31 preimages/seven configs, exact existing XML-only catalog reused
unchanged. Campaign76120 started2026-10-31T00:08:51.8154023Z. Manual user first-map
water check requested (waves/shore shading), no battle/reload yet; leave roles for
post-join native feature and four raw wake program headers. Read r100/LIVE_STATE.md
and actual roles before any capture/cleanup. Client1FA7E38F...55E485E, DS identical
to b31. Native water setup is sensitive and not accepted yet. Goal ACTIVE.

NEW SOURCE b32/r99 (NOT INSTALLED): adds one stock water setup only after actual
canonical Naval admission/current ready lease AND public water_simulation_macro /
grad_fold_clear definition. r98 now proves missing wake after b31's corrected
native admission; this is new causal evidence, not a delay variant. Both b32
builds/focused compiled water check PASS, full c24 RUNNING/remaining checks pending.
Read r99/PLAN.md. Installed b31/r98 CLOSED/all7 match/normal BAT/no roles. No new
user test pending. Goal ACTIVE; water/native/two-PC acceptance still OPEN.

CURRENT r98 CLOSED23:57:07Z: canonical b31 admission passes actual menu gate
(MP flag1/gameplay0, SP1/gameplay4), but first-map water remains flat/dark in
user screenshots; post-map wake0 versus SP present. Read r98/RESULT.md FIRST.
374.886s closed map/5creates/0throws, not a10min/background fidelity pass. User
closed roles; all7 configs match/normal trace-off BAT restored. b31/new10-file
XML-only catalog retained; b26 backups preserved. No game/user test pending.
Next: stock water setup with proven canonical admission AND public shader flag
prerequisite, not a timing variant. No b32 yet. Goal ACTIVE/water/two-PC OPEN.

ACTUAL CURRENT r98 / b31 MENU PASS: manual MP96940 start23:44:41.3648548Z has
native Naval identity1/canonical NavalDLC/11 constructed submodules/0 Naval
gameplay. SP102848 start23:43:45.6672320Z control1/gameplay4. Exact loaded client
MVID610277c4-0d42-405c-9b83-0d036db6a3b9, SHA5C1922A5...0F709A4. Read
r98/MENU_GATE.md and LIVE_STATE.md. Existing roles first-map water check requested,
no battle/reload. Both builds/all27 c23/all18 compiled checks PASS;12 preimages/
seven configs/separate new10-file XML-only catalog manifest. Official files
unchanged, DS5BA1F212...7C2EE13. b26 backups retained. Goal ACTIVE; no water/map/
native lifetime/two-PC claim. No new archive/commit. Earlier notes historical.

NEW CANDIDATE r97 / naval-b31 (not installed): constructor-time validated public
managed SubModules-list admission keeps canonical NavalDLC native identity while
excluding four known campaign gameplay submodules before construction. Separate
CoopSpectatorNavalCatalog contains only projected XML; DS keeps old resource alias.
Both b31 builds PASS/installed inventories unchanged. New focused compiled checks
PASS on b30; repeat against b31 pending. c22 new module/catalog contracts and26/27
projects PASS, unrelated runner-core timed stream assertion FAILED; c23 repeat
alone RUNNING, inspect its real process/status before any retry. r96 closed/all7
match/no game roles. Source differs from installed b26; no new user test pending.
Read artifacts/runtime/naval-native-admission-r97-20261031/PLAN.md. Goal ACTIVE.

CURRENT r96 CLOSED20:49:54Z / native identity prerequisite PROVEN: exact b26
menu comparison reads module-manager+93C =1 in SP with NavalDLC, =0 in MP with
CoopSpectatorNavalResources. Exact Native code skips four wake program pointer
assignments when0, then copies those unassigned fields to crashing31C296.
Read artifacts/runtime/naval-feature-r96-20261030/RESULT.md FIRST. Both roles
exited gracefully/all7 configs match; no deployment/launcher/water change.
Installed b26 retained; rollback b28 not installed. No user run pending.
Next: investigate supported canonical native module admission without campaign
submodule activation; do not write the native flag or repeat an initializer.
Goal ACTIVE (resumed2026-10-31). Water/native Naval admission/two-PC remain OPEN.

CURRENT r95 CLOSED / b27 REJECTED: late water allocation after full readiness
still crashes at Native module RVA31C296, the SAME instruction as rejected r78.
New crash reads null; old crash read garbage. Read r95/REJECTED.md and
NAVAL_WATER_RELOAD_2026-10-30.md FIRST. Preserved dump/logs; all12 installed
preimages restored to b26, all7 configuration hashes match, normal trace-off BAT,
no game roles. Source b27 initializer/policy/tests removed after preservation.
Rollback b28 isolated builds/all27 c21/all17 compiled checks PASS, including new
Test-NoReplicaWaterAllocation; b28 is NOT deployed. Installed client remains
D5F4804B...98B96E2 / MVID6c89aedf-4e89-47ac-909b-1e1a237ac850; DS unchanged.
r94 proves initial MP wake missing, SP present128/8/0.994, Had0 in BOTH.
Timing/readiness alone is insufficient; do not try another delay/extra tick/global
setter without new native evidence. Offline dump analysis next; no user run pending.
Goal ACTIVE. Water/two-PC remain OPEN; b26 preview has known water issue.

Earlier run notes below are historical; actual lifecycle above takes precedence.

ACTUAL CURRENT r94 PASSIVE WATER RUN: user available now; same b26, no b27/code
change. Fresh12 files/seven preimages; campaign52612 (19:45:48.3146301Z) launched.
Manual server/MP and INITIAL water appearance before reload requested. Read
r94/LIVE_STATE.md, r94/PLAN.md and NAVAL_WATER_RELOAD_2026-10-30.md. Native state
reader prepared; capture initial before asking reload. Actual owned/loaded records
govern live identities. r93 CLOSED/all7 configs match. Goal ACTIVE, water unproven.

ACTUAL NEWEST r93 CLOSED19:32:22Z: user closed games; all7 configurations match,
normal trace-off BAT restored, no game/debugger roles. Stable map1292.072s across
reload,27 creates/0throws; user confirms background/hero/training recovery, BUT
MP water black while campaign water normal. Read NAVAL_WATER_RELOAD_2026-10-30.md
first for exact offline callbacks, correct old crash RVA31C296 and stock guarded
water recovery contract. Live Had/wake/flowmap data NOT captured before closure;
do not claim a cause or ship an initializer. Same b26, no b27. r94 passive reader/
run plan prepared ONLY, no deployment or launch. Preview remains DEVELOPMENT with
known water issue. Goal ACTIVE; next native comparison needs manual client login.

HIGHEST CURRENT r93 WATER FAILURE: after connected reload, user reports black
water ONLY in MP98912; campaign91640 normal. Exact same DS98064/session with new
epoch/reset-ack/map recovery proven; all8 character materials still bind alias4.
Hero/training/background otherwise accepted. Read NAVAL_WATER_RELOAD_2026-10-30.md
and r93/LIVE_STATE.md FIRST. Keep current windows for read-only native scene/water
comparison. Source b26; no b27 or speculative water change. Do NOT repeat rejected
r78 initializer. Preview ZIP is immutable DEVELOPMENT only, known-issues notice
added; no final two-PC acceptance. Goal ACTIVE. Earlier positive water notes are
bounded historical results, not a pass of the current reload case.

ACTUAL CURRENT r93: r92 base night hideout bandit_forest_sv/map return accepted,
10 creates/0throws; r92 CLOSED/all7 config hashes match/normal BAT restored.
r93 stages12 files/seven preimages and runs Naval campaign91640 (19:02:46.8503226Z),
DS98064 (19:05:18.8764911Z), manual client/10min actual background map use pending.
Read r93/LIVE_STATE.md and actual roles before launch/cleanup. Same b26, no new fix.
New verified development ZIP b26_20261030_preview (50files+manifest, SHA
8011361A85B28946FFDD9D0016341DC6BE83DDBF1393895180F10F88BBC8EF77); see
r93/PACKAGE.md. Archive creation does not prove remote use. Goal ACTIVE; soak,
save reload/remaining native scenarios/two-PC still open. All older notes history.

CURRENT r92 BASE REGRESSION: b26/r91 user accepts corrected materials and ordinary
FieldBattle return, correct water/Training Field. r91 CLOSED/all7 configs match,
normal BAT restored/all3 graceful; b26 retained. 33 creates/0throws, measured live
owned-map439s, explicitly NOT10min. Native scene battle_terrain_001. Read
r91/ACCEPTANCE.md. Fresh r92 stages12 files/seven preimages and launches base-only
campaign75628 (01:41:09.3910355Z); manual base save/server/client and battle or
hideout check requested. Consult actual r92 records before another launch/cleanup.
Goal ACTIVE; final background/soak/save-reload/scenario/two-PC gates remain open.

ACTUAL LATEST b26/r91: user accepts correct boots/weapons on map/loot/prisoners.
Post-init native read proves all8 inspected templates bind their owning alias4;
visible hero metadata retained. Read NAVAL_MATERIALS_2026-10-30.md and
r91/ACCEPTANCE.md. Campaign92084/DS90700/manual MP84240 exact loaded identities
verified. New ~10min background/recruitment/land-battle-return check pending;
keep roles open and consult actual run records before cleanup. No full base,
seven-scenario or two-PC pass. Second PC unavailable. Goal ACTIVE; no archive.

NEWEST b26/r91: r89 offline metadata proves source material stale tileset binding
differs from stock team-color copies. Read NAVAL_MATERIALS_2026-10-30.md and
r89/RESULT.md. Once-only public same-texture refresh of official primary imports
added after activation. Both builds/all27 c19/all16 compiled checks PASS. r90
read before initialization confirms sources bind Native despite owning alias4;
later log confirms497/497 refreshes. User closed the automatic client due missing
Steam login before post-init read. r90 CLOSED/all7 match/normal BAT restored.
Fresh r91 stages12 files/seven preimages and launches campaign92084 for manual
Steam-supported client launch and targeted weapon/boot acceptance. Consult actual
r91 records for process/loaded identity/cleanup before further action.
Goal ACTIVE; visual/base/soak/scenario/two-PC gates remain open. No archive/commit.

NEWEST r89: actual visible hero metadata captured immutably at005655302; read
r89/RESULT.md and NAVAL_MATERIALS_2026-10-30.md. Correct boot material/texture
assignments across six LODs, but yellow sampling remains unexplained. Source
still b25; no speculative rebind/copy/palette/native-field fix and no b26 build.
User may close windows after capture. Lifecycle MUST use full-system CIM and
exact path/start checks; sandbox-only Get-Process falsely hid live roles. Consult
r89 actual cleanup before launch/restoration. Goal ACTIVE; no archive/commit/push.

ACTUAL LATEST r87/b25 PARTIAL: user screenshots show black/textured main garments
but yellow boots/weapons persist. Read r87/PARTIAL.md and NAVAL_MATERIALS_2026-10-30.md.
Native0+alias4 activation is proven; remaining material rebind/copy difference is
under research, no second fix applied. Previous10min request withdrawn as stale.
All roles exited; consult r87 cleanup. Second PC unavailable; no archive. Goal ACTIVE.

Completion audit ledger: [Naval acceptance matrix](NAVAL_ACCEPTANCE_MATRIX_2026-10-30.md).
It distinguishes concrete local proof from still-open native/soak/base/scenario/
two-PC gates and preserves the handoff's naval-combat boundary. Do not mark the
Goal complete using compiled contracts or a short map load alone.

NEWEST2026-10-30: r86 read-only native comparison proves campaign Native0/NavalDLC5
texture modules active, but MP only Native0 despite registered Naval alias4.
Read [Naval materials](NAVAL_MATERIALS_2026-10-30.md) and r86/RESULT.md. r86 CLOSED,
both graceful exits/all7 configs match. b25 initializes the alias's texture pages
once through the stock API before first UI root. Both builds/16 compiled checks
PASS; all27 c18 PASS. Fresh r87 stages12 coherent b25 files/seven config preimages
for native activation+garment acceptance. Campaign100028/DS69716/MP88724 exact
identities/MVIDs verified; external native read proves Native0+alias4 texture
activation. User rendering/soak result pending; read r87/LIVE_STATE.md. Goal
ACTIVE; no archive/commit/push.

LATEST2026-10-30: r85/b24 user accepts Training Field model and no crash through
prisoners/loot opening. Hero clothes remain gold/flat in MP map/aftermath but black
in campaign. Read [Naval materials](NAVAL_MATERIALS_2026-10-30.md) and r85/ACCEPTANCE.md.
r85 CLOSED/all7 configs restored; b24 kept installed with normal trace-off BAT.
Fresh r86 is read-only texture activation comparison at main menu, campaign94680;
manual MP login-only launch requested. Consult actual processes before cleanup.
No material fix/native soak/base/two-PC acceptance yet; Goal ACTIVE.

CURRENT2026-10-30 r84/b23 FAILED on prisoners after a Naval land battle. Read
[aftermath portrait cause](NAVAL_AFTERMATH_PORTRAIT_2026-10-30.md) and r84/FAILED.md.
Saved dump proves ordinary thumbnail generation admitted a ready but componentless
northern_round_shield; new source shares component-aware selection across UI paths.
Training prefab is explicitly unavailable in MP; small official prefab projection
is being added without StoryMode gameplay. r84 CLOSED/all12 preimages/all7 configs
restored, zero game/debugger roles. Installed b9 is still Naval-unstable. New source
validation: b24 both isolated builds/all27 c17/15 compiled checks PASS. Fresh r85
stages12 coherent files/seven configuration preimages for native acceptance;
campaign73732 loaded exact b24 MVID, both resource adapters prepared. Manual MP
join/training model/land battle prisoners+loot return pending. Read r85/LIVE_STATE.md
and actual live records before another action. Goal ACTIVE. Older CURRENT entries
are history.

CURRENT 2026-10-30 training follow-up: r83/b21 user accepts movement/recruitment/
background rendering without a crash and confirms water is correct. Its measured
map lifetime is ~3 minutes, not10; no broad battle/two-PC pass. r83 CLOSED/all12
preimages/all7 configs restored. Read [Training Field](TRAINING_FIELD_REPLICA_2026-10-30.md).
b23 adds the exact official prefab under host-visible Special/level0 admission,
preserving authored children/rotation. Both builds/all27 c16/15 compiled checks
PASS. Fresh r84 installed12 files/seven preimages, campaign86364 launched;
native model availability/rendering pending. Goal ACTIVE, no archive/commit/push.

CURRENT 2026-10-30: r82 proves failed exact player construction matches the native
crash pointer; read [visual provenance](WAR_SAILS_VISUAL_PROVENANCE_2026-10-30.md)
and r82/CONFIRMED_CAUSE.md. Ready original northern_round_shield has no component;
its complete preloaded mirror exists. b21 validates components and retires partial
native allocations through public Reset. Both isolated builds/all27 c15/15 compiled
checks pass. r82 CLOSED/all12 preimages/all7 configs restored. Fresh r83 installed12
files/seven config preimages, campaign98812 launched; manual MP native acceptance
pending. No focus veto or rejected water experiment restored. Goal ACTIVE.

CURRENT HANDOFF 2026-10-30: read
[Naval crash / model handoff](HANDOFF_2026-10-30_NAVAL_CRASH.md) first.
User requested continuation in a new chat, with exact last-working boundaries.
Latest base acceptance is r74/naval-b7 (ordinary campaign only); af-b2/r73
previously accepted shared-resource aftermath/input recovery. No crash-free
Naval version exists. Installed rollback b9 remains Naval-unstable; source b17
rollback is tested but not installed or a crash fix. r79/r80/r81 CLOSED/restored.
No game/manual test pending, no new archive/commit/push. Originating Goal ACTIVE;
destination chat must check its own mechanism. All older state below is history.

CURRENT2026-10-29: r81/b16 FAILED immediately after replica load, same native
TickVisuals null read. Both focus veto and deferred-reset experiments REMOVED.
Read WAR_SAILS_SCENE_LIFECYCLE_2026-10-29.md and r81/FAILED.md. Native creation/
ownership remains unproven; partial constructor allocation is a research lead,
not a verified cause. r81 CLOSED/all12 module preimages restored/all7 configs
match, no game/debugger roles remain; dumps retained. Installed b9 is NOT stable
Naval. Source b17 rollback both builds/all27 naval-c12/focused compiled check PASS,
not installed. No further manual test requested or game launched. Goal ACTIVE;
background fidelity, water/Training Field/native stability/DLC gates incomplete.

2026-10-29 latest r80/b15 FAILED: another native TickVisuals crash after recruiting/
movement, plus unacceptable background-motion freeze. Focus veto REMOVED. Read
WAR_SAILS_SCENE_LIFECYCLE_2026-10-29.md and r80/FAILED.md. ClrMD saved-state evidence
matches the failing native MBAgentVisuals pointer to a no-longer-owned map visual;
exact prior owner/field semantics remain unproven. b16 defers retirement through
stock ResetNextFrame and restores background rendering. Both builds/all27 naval-c11/
twelve compiled checks PASS, native acceptance OPEN. r80 CLOSED/all12 preimages
restored/all7 configs match. r81 installed12 files/seven fresh config preimages;
campaign94992 launched and user asked to repeat recruiting/leaving/background
movement. Goal ACTIVE; water/Training Field/broader DLC gates still incomplete.

2026-10-29 latest: r79/b13 FAILED after OS focus loss, same native TickVisuals
null read as r77. Both new dumps retained; r79 CLOSED/all12 preimages restored,
all7 configs match. Read WAR_SAILS_SCENE_LIFECYCLE_2026-10-29.md and r79/FAILED.md.
b15 now handles actual MissionScreen.IsFocusLost, defers native entity updates
while receiving state, and reconciles latest stores on return. Both builds/all27
naval-c10/twelve compiled checks PASS; native focus/recovery acceptance OPEN.
r80 installed12 files/seven fresh config preimages; campaign89204 launched and
user asked to load Naval save/start/join/switch windows. No water initializer;
black water/Training Field/DLC battle gates remain open. Goal ACTIVE.

2026-10-29 lifecycle follow-up: read WAR_SAILS_SCENE_LIFECYCLE_2026-10-29.md.
The retained WER dump lacks the native object/view heap pages; exact null-field
identity remains unknown. A separate concrete stale-readiness defect is corrected
in source: current top view/loading admission, loading progress, revocation and
recovery; native diagnostic reads require ready+verbose. Both naval-b13 builds and
twelve compiled checks and all27 naval-c9 contracts pass; native acceptance open.
No water initializer is restored. r79 installed12 verified files/seven fresh config
preimages and launched campaign92628; its loaded b13 MVID is verified. User manual
Naval load/start/join pending. r79 records determine actual deployment/cleanup state.
Goal ACTIVE; black water, Training Field and broader DLC acceptance remain open.

2026-10-29 latest: r78/naval-b10 REJECTED after immediate native worker crash
MP51056 while loading Naval replica. The water initializer and test script were
removed; b11 rollback builds PASS. r78 CLOSED with all12 exact module/launcher
preimages restored and all7 configs matching. Installed client is naval-b9 again,
which still has the delayed Naval TickVisuals crash: NOT a stable DLC build.
Both WER dumps retained/hash-verified in r78/evidence/preserved-wer. No game roles
running/next test requested. Read r78/REJECTED.md and WAR_SAILS_RESOURCE_SUPPORT.md.
Goal remains ACTIVE; native lifecycle/water/training model/battle gates incomplete.

2026-10-29 current Goal ACTIVE again (user mechanism resumed); GOAL_MODE.md applies.
r77 naval-b9 successfully starts server and renders the War Sails map, but MP77780
crashed in native MBMapScene.TickVisuals. Missing official water-wake initialization
is repaired in naval-b10; crash causality/native acceptance remains UNPROVEN.
Both builds/all27 naval-c7/twelve compiled checks pass. r77 CLOSED/all7 configs
match, original dumps retained. Training Field is independently missing because
dynamic custom settlement prefabs/level0 are not supported; black water observed.
Fresh r78 installed12 files/seven preimages and launched Naval campaign22936;
user requested to compare water and observe around10 minutes. Native retry pending.
Read WAR_SAILS_RESOURCE_SUPPORT.md. No commit,
push or archive performed; do not mark the full Goal achieved.

2026-10-29 current official-DLC scan correction: r76 passed map/profile preparation
but both server attempts exited on the native NavalDLC base-version scan. Approved
naval-b9 removes raw official-module linking and relocates only exact journal-owned
legacy junctions outside Modules. Both builds/all27 naval-c6/eleven compiled checks
pass. r76 CLOSED/all7 configs match. Fresh r77 installed12 files/seven preimages;
actual owned link relocation and repeat preparation PASS with source profile and
resource adapter unchanged. Native server retry pending. Read
WAR_SAILS_RESOURCE_SUPPORT.md; do not restore the obsolete raw link inside Modules.
Goal stays PAUSED; no archive/commit/push requested.

2026-10-29 current War Sails owner correction: naval-b8 both builds, naval-c5
all27 contracts and eleven compiled checks pass. r75 exposed a pre-server
unknown-owner guard despite successful native Naval map loading. Source now uses
the stock active-module/actual-file ordering rule for campaign and replica, and
retries transient content failures. r75 CLOSED/all7 configs match; user save
Тест доповнення preserved. Fresh r76 installed12 verified files/seven new config
preimages and launched Naval campaign64448. Native server/map retry pending. Read
WAR_SAILS_RESOURCE_SUPPORT.md. Goal stays PAUSED; normal fix plan approved.

2026-10-29 War Sails candidate: read WAR_SAILS_RESOURCE_SUPPORT.md. Final naval-b7
both builds, naval-c4 all27 contracts and ten compiled net472 checks pass. Binary
battle schema20 preserves ContentProfileId, including seven scenario shapes;
legacy schema19 stays readable without guessing its content selection. Naval
projection uses local small ModuleData metadata and shared heavy assets.
Native Naval acceptance is PENDING. User accepts the r74 base campaign regression;
r74 CLOSED with all7 configuration hashes matching and no owned IDs remaining.
Fresh r75 stages the same12 coherent files and seven new preimages for the first
official NavalDLC campaign launch. User will create a new test campaign, then
start server and the working MP shortcut. No new ZIP,
commit or push. Goal stays PAUSED; normal-mode implementation was approved.

2026-10-29 final af-b2/af-c2: both builds, all27 contracts and eight compiled checks
pass. r73 CLOSED: nine coherent files installed/seven fresh config preimages;
campaign51340 loaded MVID e5e5c8c8-5445-4bb7-a0d3-507e57dc60e4. User accepts
Prisoners/Loot and camera input. All7 configuration hashes match after cleanup;
no owned IDs remain. Read AFTERMATH_PUBLICATION_BUNDLE_2026-10-29.md. No new ZIP,
commit or push. Shared-module links/backups retained; Goal still PAUSED.

2026-10-29 approved aftermath follow-up: read
[publication bundle and input recovery](AFTERMATH_PUBLICATION_BUNDLE_2026-10-29.md).
r72 exposed missing Prisoners/Loot (`aftermath-dynamic-anchor-unavailable`) and
camera keys restored by Escape. Source now retains an owned frame/catalog/dynamic
bundle, restores live dependencies after aftermath and adds conservative scene/null
focus recovery with modal vetoes. Native acceptance pending; managed tests do not
prove the user scenario repaired. r72 CLOSED, all7 configs match, no game roles
remain; shared-module junctions retained. Goal remains PAUSED; fix plan approved.

2026-10-29 approved implementation: [shared server modules](SHARED_SERVER_MODULES.md)
adds transactional Windows junction preparation for SandBox/SandBoxCore before
campaign-owned server launch, Steam-library/explicit path discovery, reversible
legacy-copy preservation and no-copy deployment/packaging. Both sm-b2 builds,
all27 sm-c1 contracts and compiled net472 scratch check pass. r72 installed nine
coherent files and retained seven configuration preimages. Retried campaign96160,
user DS94308/MP97004 prove actual junction migration, startup and full field battle
with map return. Other scene/multi-PC gates remain open. New manual aftermath
and camera-input findings are recorded in SHARED_SERVER_MODULES.md. The b299 ZIP is
unchanged. Source-only b302 notes below predate this new installed candidate.
Read this document before building/installing or restoring any module link.

2026-10-29 checkpoint / next task: read
[shared-module handoff](HANDOFF_2026-10-29_SHARED_MODULES.md). User requested commit
and push before removing SandBox/SandBoxCore copies from the dedicated install.
Goal tool currently reports PAUSED, overriding historical active-status notes.
Source b302 remains uninstalled; b299 remains the installed/tester baseline.
The first remote two-PC attempt failed: campaign NavalDLC versus base-only MP/DS
resources, with confirmed missing equipment/crafting dependencies blocking field
battle readiness. Map label mismatch is strongly indicated; missing parties still
need diagnosis. No DLC fix/shared-module implementation or two-PC pass is claimed.
Private evidence and generated archives are excluded from the checkpoint.

2026-10-28 source b302 ONLY: prepared auto-battle renown/influence/morale detail
rows added with exact native closure IL/field admission, no callback execution,
isolated host text formatting and local read-only rendering. Both builds, all26
c203 and eight compiled checks pass; no installation/package. b299 remains the
installed/tester baseline and its ZIP hash unchanged. Read
CAMPAIGN_AUTO_BATTLE_WINDOW.md before any further native test. Full Goal active.

2026-10-28 newest b299 installed; r69/r70 CLOSED, seven config hashes match and
no game roles retained. User accepts b298 English camera UI/removed custom card.
Replica, automatic owned map/battle/map and functional siege-flight capture now
default ON; explicit0 opt-outs retained. Diagnostics/automation/portrait observer
stay off. Both b299 builds, all26 c202 and eight compiled client checks plus
dedicated defaults checks pass. Verified50-entry tester ZIP:
dist/previews/Warhost_MapReplica_TwoPC_b299_20261028.zip. See RELEASE_PACKAGING.md
for hash/layout and docs/TWO_PC_PREVIEW_TEST_EN.md for installation/test instructions.
No new native default-launch/two-PC proof follows from compiled flag checks.
Full Goal remains active; no public upload/commit performed.

2026-10-28 newest r69/b298 OPEN: nine coherent files verified, seven fresh config
preimages retained. Campaign85732 started2026-10-28T05:14:13.0121836Z; user asked
to launch server/client with their working shortcut. No native acceptance yet.
Both builds, all26 c201 contracts and seven compiled checks pass. English replica
camera controls, removed custom pinned card and plain scoreboard hints ready to test.
See map-camera-english-r69-20261028/OBSERVATION.md. Goal remains active.

2026-10-28 source b298: English replica camera labels/instructions and
custom click-pinned summary removed; native hover/Alt retained. Adds plain local
scoreboard hints without native simulation callbacks. Both builds and seven
compiled checks pass; final c201 aggregate passes after obsolete source assertions
were corrected (targeted map contracts also pass). Installed in r69 above.
r68/b296 CLOSED: user confirms live auto-battle numbers match campaign. Seven
config hashes restored/match, no product processes retained. Native result/rewards
and further lifetime gates remain open. Read CAMPAIGN_AUTO_BATTLE_WINDOW.md.

2026-10-28 current source b296: implementing the user's auto-battle window request
with the current native SPScoreboard presentation, no local simulation. CAS1 is an
exclusive CMN12 member; protocol71/bridge66/tooltip6/catalog10/CAF3/CML2. c198 all26
contracts and all seven detached compiled checks pass; both b296 builds pass.
b293-b295 were never installed. Existing aftermath helper API is preserved;
the private recursive capture test now supplies the explicit optional policy. Installed
b292/r67 is CLOSED, all7 configs match; no game roles deliberately retained.
Read CAMPAIGN_AUTO_BATTLE_WINDOW.md before staging/native test. Full Goal active.

2026-10-28 current: user accepts b292 settlement top interface/tooltips, requests
replication of the auto-battle progress/result window when host chooses Send troops.
r67 CLOSED after user exited all roles; all7 config hashes match. Direct native
evidence covers Walls/Level1 and Food216.51/change+41.56; screenshot retained, plus
user militia/all-working confirmation. Wider Goal/multi-peer proof remains open.
Installed b292: protocol70/bridge65/tooltip6/catalog10/CMN11/CAF3/CML2. Native
GauntletMapBattleSimulationView audit started; do not construct a native simulator
on clients. See CAMPAIGN_SETTLEMENT_MENU_OVERLAY.md for bounded acceptance.

2026-10-28 newest r67: b292 installed coherently (nine verified files/seven fresh
config preimages); campaign74532 launched2026-10-28T03:20:29.7478561Z. Both isolated
builds, all26 c195 contracts and six compiled checks passed. Adds independent settlement
statistic/control/portrait tooltips with current owner-scoped capabilities and
audited native providers. Protocol70/bridge65/tooltip6/catalog10/CMN11/CAF3/CML2.
Native hover/Alt/transition acceptance pending. User accepts b290 upper panel and
popup fix; r66 CLOSED with all7 config hashes matching. Read
CAMPAIGN_SETTLEMENT_MENU_OVERLAY.md. Full Goal remains active.

2026-10-28 newest r66: b290 coherently installed (nine verified files/seven config
preimages), campaign launch requested. Both isolated builds, all26 c192 contracts
and six compiled checks pass. Fixes b289's null CardSelectionPopup binding, which
showed a large empty stock popup with Missing footer. Native corrected appearance
pending. r65 CLOSED, all7 configurations match; user accepts ambush return. Direct
paired comparison confirmed Morenia Castle top values match. Settlement-panel
hover fidelity remains open. Protocol69/bridge64/tooltip5/catalog10/CMN10/CAF3/CML2.
Read CAMPAIGN_SETTLEMENT_MENU_OVERLAY.md for current correction and test gap.

2026-10-28 current r65: unchanged coherent b289 re-staged after user reboot (nine
verified files/seven fresh config preimages), campaign launch requested. Both b289
builds, all26 c191 contracts and six compiled checks pass. Native settlement-panel
and ambush-return acceptance pending user report. Protocol69/bridge64/tooltip5/
catalog10/CMN10/CAF3/CML2. r64 CLOSED, all7 config hashes match; only inspected test
DS map switch was restored. Do not follow older b287-installed snapshots below.

2026-10-27 combined candidate b289: missing settlement top panel is source-wired
to the stock SettlementOverlay movie, including prepared labels/flags/banners and
ordered portrait lists; ambush native-ended close route is corrected. Both builds,
all26 c191 contracts and compiled settlement bindings pass. b288 never installed.
User requested one combined test. b287/r63 remains installed until fresh staging.
New panel hover tooltip interests remain open; do not claim full Goal acceptance.

2026-10-27 current native r63/b287: user accepts cold pre-citadel main-hero portrait
and village battle/return. Current gap: settlement/notable top overlay is absent
(paired user PNGs retained). Siege-ambush withdrawal produced an applied final
result but no network mission close. Source b288 addresses the native MissionEnded
close-route deadlock; build/contracts pending. Read
CAMPAIGN_MISSION_NATIVE_ENDED_CLOSE.md and CAMPAIGN_SETTLEMENT_MENU_OVERLAY.md.
Do not restart/replace the user's manual test without coordinating completion.

2026-10-27 source candidate b287 adds unregistered smithy-style encounter portrait
resources and exact-request-scoped equipment rendering. Both isolated builds and
all26 c189 contracts pass. No registered item IDs may change. Read
CAMPAIGN_CRAFTED_VISUAL_RESOURCES.md before staging; b282 stays prohibited.
Installed b281/r61 remains the native baseline until a fresh deployment supersedes
it. Cold prebattle hero rendering is not yet native-accepted.

2026-10-27 newest: user r61 accepts b281 prisoner equipment/portraits/independent
selection; the prebattle main-hero portrait remains. r61 CLOSED, all7 config hashes
restored. Installed b281 retained. Source b283 has bounded portrait-dependency data
transport (protocol68/bridge63/CMN9) and pure readiness tests ONLY; native preparation
is deliberately UNWIRED after proving ItemObject numeric IDs depend on creation
order and are serialized in equipment packets. Do NOT install cmp-b282 client-only
prototype. Both cmp-b283 builds and all26 cmp-c188 contracts pass, no installed
mutation. Next: server/client resource identity/ledger agreement, then native test.
Read CAMPAIGN_CRAFTED_VISUAL_RESOURCES.md before any resource creation/deployment.

2026-10-27 newest override: r60 CLOSED, all7 config hashes match. User accepts b279
prisoner screen visibility, citadel cohort selection and Loot appearance. Remaining
native bugs: prebattle hero portrait; prisoner hero model/row portraits. Source
b281 adds full aftermath crafted-alias projection and independent prisoner selection.
Both isolated builds, all26 cmp-c186 contracts and four detached checks pass.
r61 staged nine coherent b281 files with seven config preimages; no game launched,
native rendering acceptance pending. Protocol67/bridge62/tooltip5/catalog10,
CAF3/CML2. Read CAMPAIGN_MAP_AFTERMATH_SCREENS.md and
CAMPAIGN_CRAFTED_VISUAL_RESOURCES.md. Prebattle resource preparation remains to be
implemented; do not mistake battle-preloaded resource success for cold-join proof.

2026-10-27 newest: r59 CLOSED with all7 config hashes restored. Its unchanged
dedicated process successfully reset on save load, ran citadel and returned to map.
Prisoner rejection is proven byte-limit. User additionally reports naked hero on
citadel Loot and full-army keep selection. b279 adds CAF3 string references, exact
crafted-item preview aliases and LordsHall cohort-only selection. Both builds,
all26 cmp-c184 contracts and three detached checks pass. r60 staged nine coherent
b279 files with seven config preimages; NO game process launched. Protocol66 /
bridge61 / tooltip5 / catalog10 / CAF3 / CML2. Three fixes need native validation;
do not publish the two-PC archive. See CAMPAIGN_MAP_AFTERMATH_SCREENS.md and
CAMPAIGN_SAVE_RELOAD.md. Older b278-installed/pending notes below are historical.

2026-10-27 ACTIVE correction: save reload must reset/rebind the already-owned
server, including same-campaign rewinds; permanent rejection/manual restart is not
the requested behavior. [Save-reload work and r58 evidence](CAMPAIGN_SAVE_RELOAD.md).
b278 wires load completion, owned reset transport,
native teardown readiness, generation fencing and same-ID BattleDetector reset.
Both isolated builds pass, c181 is26/26 and three detached compiled checks pass.
Native save-reload recovery remains UNVERIFIED. CML2 requires coherent host/server
installation. r59 staged nine coherent b278 files with seven config preimages;
campaign63908 started2026-10-27T06:52:16.4511712Z, loaded MVID verified. User is
preparing siege -> prisoners/loot -> load citadel save with server/client retained.
The manual siege test failed prisoner replication; opt-in rejection
codes are prepared, but its cause is not yet known. Do not create the two-PC archive.

Current user-test checkpoint: [2026-10-25 aftermath handoff](HANDOFF_2026-10-25_AFTERMATH.md).
Use that document for the installed b274 identity, verified scope, open issues and
single-machine test matrix. Dated progress entries below are historical; newest
terminal evidence supersedes earlier staged/pending statements. The user will run
the next scenario sweep manually; do not restart games or prepare a two-machine
archive until their test results are available.

2026-10-25 r57 CLOSED after user shutdown: fresh product inventory empty, all7
configuration hashes restored and verified. b274 retained. First Dragon Banner
fragment thumbnail/card native acceptance is recorded below and in aftermath doc.
Continue independent prisoner inspection next; broad Goal remains active/incomplete.

2026-10-25 r57 staged coherent b274 (nine files, seven config preimages); all26 c179
pass. Native first Dragon Banner fragment thumbnail and full local item card now
render and match host orientation/text. Independent Iara mannequin and helmet card
remain visible while host selects Halgard. Comparison PNGs retained in r57/evidence.
Other2 fragment visuals not native-tested. User will close roles; cleanup PENDING.
No prisoner independence, terrain fix or broad Goal completion claimed. b274 installed.

2026-10-25 r56 CLOSED: fresh product inventory empty, all7 config hashes restored.
User reports hover continuity fixed; bounded agent captures retain model/slots and
equipped-item card. Dragon Banner First Piece spinner remains. Source b274 appends
all3 StoryMode fragment mirrors, initializes the exact zero banner effect during
MP submodule object initialization before Items XML, and normalizes first-fragment
thumbnail pose only. Both isolated builds and detached checks pass; all26 c179
running. NOT installed/native accepted. r57 prepared scripts only. Installed b273.
Unused prisoner target/admission foundation passes contracts but remains unwired.
See CAMPAIGN_MAP_AFTERMATH_SCREENS.md for boundaries and current evidence.

2026-10-25 r56 staged coherent b273, campaign launched; all26 c178 passed. Seven
config preimages retained. Protocol65/bridge60/tooltip5/catalog10. Native continuous
preview on hover PENDING. Installed b273 supersedes older b271 staging notes below.

2026-10-25 b273 both isolated builds and detached checks pass, including real
focus-only changes, independent other-hero updates, same selection/mode echoes,
actual selected-equipment change and stale prior-equipment replies. c177 was25/26:
old protocol assertion in settlement transport fixture fixed; c178 rerun in progress.
r56 prepared, NOT staged. Installed b271 retained, r55 CLOSED all7config hashes match.

2026-10-25 r55 CLOSED all7config hashes restored. Native b271 item/gear cards and
independent armor/weight render, but preview blink remains. Exact bridge comparison
shows only focus fields change on hover; whole-root equality was insufficient.
Source b273 sends a per-hero equipment-version key and rejects stale version replies;
protocol65/bridge60 (tooltip5/catalog10 unchanged), coherent installation required.
Both isolated builds and binding/session checks pass; all26 c177 running. Installed
b271 retained. See canonical aftermath doc and r55 observation before next staging.

2026-10-25 r55 staged coherent b271 (nine files, seven config preimages), campaign
launched. All26 c176 and detached checks passed. Native hover/layout/gear acceptance
PENDING; installed b271 supersedes older installed-b268 notes below. r54 closed.

2026-10-25 r54 CLOSED all7config hashes match; native b268 model/card visible but
hover blink/card layout/slot inspection fail. Source b271 adds semantic snapshot
comparison, fresh per-item card widgets, independent hero armor/weight/color and
canonical gear targets through existing bounded channel. Both isolated builds,
map contracts and detached checks pass; all26 c176 running. Not installed/native
accepted. See CAMPAIGN_MAP_AFTERMATH_SCREENS.md before staging a next run.

2026-10-25 r54 staged coherent b268 (nine files, seven config preimages), campaign
launch prepared. Child visibility tests pass; native rendering acceptance pending.
This supersedes installed-b266 statements below. r53 closed all7config hashes match.

2026-10-25 r53 CLOSED: user stopped roles, fresh inventory empty, seven config
hashes restored. b266 native test changed independent hero equipment but mannequin
and item cards remained invisible. Matching-card trace proves delivery only.
Source b268 puts visibility flags in MainCharacter/ItemMenu child contexts; both
isolated builds and detached binding/session tests pass (new assertions fail b266).
Native acceptance pending; installed b266 until coherent r54 staging.

2026-10-25 r53 staged coherent b266 (nine files, seven config preimages), all26
c175 passed. Native independent model/slot validation pending. No native acceptance
or completion claimed; do not follow older installed-b262 statements below.

2026-10-25 source b266 integrates independent Loot hero model/12 slots through
loadout targets and AftermathLoadout replies. Protocol64/bridge59/tooltip5 uses
shared7-bit protocol range127. Both builds, full map contracts and detached binding/
session checks pass; native acceptance pending. r53 is prepared, not installed.
Installed remains b262; r52 closed with all7 configuration hashes matching.
Cards, independent slot hints/weight, prisoner selection and other fidelity gates
remain open. See CAMPAIGN_MAP_AFTERMATH_SCREENS.md before any staging/test.

2026-10-24 source b264: independent hero-only target/disclosure contracts pass;
unwired host visual projection prepares selected hero mannequin plus12 equipment
slots without changing live selection. Detached slots deliberately have no live
ReplicaRowId; network/UI delivery and slot-inspection admission remain unfinished.
Both isolated builds and detached binding/session checks pass. Installed r52 stays
b262, staged with seven config preimages; no product process launched for r52.

2026-10-24 r51 CLOSED: user exited roles, fresh inventory empty, all7 configs match.
b262 retained. Native equipment/most item icons improved; item cards still absent,
local hero arrows change name only, stale Plains Battle hint persists, Dragon
Banner icon spins. r52 prepares a manual-session diagnostic wrapper calling the
unchanged original BAT with temporary inspection env1, avoiding failed automated
Steam detection. Not staged/launched yet; objective remains incomplete.

2026-10-24 r51: nine coherent b262 files staged, seven config preimages retained.
Both builds and detached binding/session tests passed; all26 c174 contracts passed.
Aftermath VM now projects campaign item/equipment/portrait resources through existing
verified preloaded mirrors, cached per owned node. Native visual/card acceptance is
pending. Use scoped inspection diagnostics on MP launch; source remains unwired for
independent prisoner previews. r50 is closed; see canonical aftermath document.

2026-10-24 latest: r50 CLOSED after user shutdown, all seven configuration hashes
match and no owned processes remain. b256 remains installed. Simulated-battle
Prisoners -> Loot reached both clients but independent cards failed manual and
automated hover; most item images spin and equipped models appear partly naked.
No crash fix is accepted. Retained MP exit codeFFFFFFFF coincided with announced
user shutdown, not an independently proven crash. Source b260 adds explicit-opt-in
bounded inspection-stage logging; both builds and detached binding/session tests
pass without installation. See canonical aftermath document.

2026-10-24 latest runtime: r49 CLOSED with all seven configuration hashes restored
and no owned processes remaining. r50 staged nine coherent b256 files and retained
seven configuration preimages after the product guard confirmed no active roles.
Native acceptance is pending; b256 is a separately proven binding-feedback guard,
not a proven explanation of either silent MP exit. Retain a client exit handle
before the next test. Source-only b258 prisoner-preview work is NOT deployed.

2026-10-24 latest: r49 MP exit reproduced after Send troops without entering a
battlefield. Source b256 fixes a separately proven setter-feedback recursion hazard;
both builds, binding/session tests and all26 c173 contracts pass, but this is not
yet the proven exit cause. r50 deployment/restoration was safely deferred because
user server39208 remains running. b254 stays installed; r49 cleanup remains open.
No further blind b254 repeats; coordinate server shutdown before coherent b256 test.

2026-10-24 live r49 IN PROGRESS: nine coherent b254 files staged with seven config
preimages; campaign PID56904 loaded candidate MVID and Continue Campaign reached
the host map. Injected Escape did not open pause. Server/MP/card native acceptance
not run; cleanup pending. This supersedes installed-b240 statements below.
See local r49 OBSERVATION.md and canonical aftermath document.

2026-10-24 latest b254/c172: native base-class dispatch for local inspection is
corrected and verified against installed ViewModel; both isolated builds and all26
contracts pass. Client hover/card wiring exists but is not native-accepted. Installed
b240 is unchanged and incompatible with protocol63/bridge58. Follow the current
independent-loot section in CAMPAIGN_MAP_TEST_RUNBOOK.md and canonical aftermath
document before staging. Broader independence/terrain/full Goal gates remain open.

2026-10-24 latest source b251: independent Loot card interests now use current-row/
hero admission and the existing per-peer tooltip relay. Tooltip4/protocol63/bridge58
carry full CAF2 cards. Full map contracts and both isolated builds pass; no installed
mutation. Client hover/card application and native provider acceptance remain open.
Installed b240 is retained. See CAMPAIGN_MAP_AFTERMATH_SCREENS.md; older snapshots
below are historical.

2026-10-24 current aftermath state: r48 is CLOSED; cleanup.json proves all seven
configuration hashes match and no owned processes remain. b240 remains installed.
Source b242 is isolated-build verified, not deployed. Independent inspection is
still pending. Native SetItem also emits InventoryItemInspectedEvent; remote hover
must not invoke the host's ProcessItemTooltip or this side-effecting entry directly.
See the canonical aftermath document. Older live-run notes below are historical.

2026-10-24 aftermath clarification: clients independently inspect loot/prisoners;
only host mutations/shared-list changes synchronize. The b240 host-hover mirror
was misaligned and is removed from source. b241 fixes missing unannotated native
tooltip fields and adds typed color (protocol62/bridge57/CAF2); builds, map tests
and detached installed-library row checks pass. Independent inspection is still
unimplemented. Installed b240/r48 is unchanged; see the canonical aftermath document.

Latest runtime r48 IN PROGRESS: b240 staged (ten files, seven config preimages),
campaign launched; native loot-tooltip checks pending. No dark-terrain fix included.
See the aftermath document and local r48 observation; r47 is closed.

Loot tooltip candidate b240: passive host visibility/position capture
and a separate stock-layout movie; both isolated builds and full map contracts pass.
Not native-accepted. Installed b240 supersedes the earlier installed-b238 snapshot;
the separate MP dark-terrain report is still unresolved. See the aftermath document.

Latest aftermath runtime: r47 CLOSED on b238 with seven config hashes restored,
no game roles, Steam/saves preserved. Prisoners and loot render in MP; tooltip,
modal and banner-image fidelity gaps remain. User reported MP-only black/blue field
ground (campaign normal); cause unproven. Full Goal remains open.
See [prisoners and loot](CAMPAIGN_MAP_AFTERMATH_SCREENS.md) for the stale dynamic
catalog correction and exact hero/input-key capture admission. Older snapshots below
are historical; b238 is installed, protocol61/bridge56/CMN8/CAF1.

Aftermath screens source candidate: [prisoners and loot](CAMPAIGN_MAP_AFTERMATH_SCREENS.md).
CMN8/protocol61/bridge56, detached host UI bindings and read-only stock-layout
client movies are connected. Full map contracts and isolated b233 both-role builds
pass; installed-library binding checks pass without game startup. Not deployed or
native-accepted; installed b231 and closed r44 remain the last live evidence.

r44 CLOSED after user tests: no game/server roles remain, all seven configuration
hashes match; b231 retained and Steam/saves preserved. See the 2026-10-23 handoff.

Model handoff: [2026-10-23 checkpoint](CAMPAIGN_MAP_HANDOFF_2026-10-23.md).
It records installed b231, bounded user acceptance, current live-run cleanup
responsibility and default-off flight-observer launch requirements.

r44/b231 user acceptance: siege shots now look correct and smooth; repeated siege
and menu open/close also passed the user's checks. All three loaded identities
match the candidate. Broader regression and full Goal acceptance remain open;
run cleanup is pending. See SIEGE_PRESENTATION_PLAYBACK_2026-10-23.md for scope.

r44 staged b231: seven installed files verified and seven configuration preimages
retained after all26 c170 contracts and both builds passed. Scoped campaign launcher
enables the default-off flight observer. No game launched/native acceptance yet;
older installed-b217 statements below are historical. See local r44 OBSERVATION.md.

Latest source: siege flight orientation/scale connected, protocol60/bridge55,
CSF2/CSP4/CSO10. Isolated b230 builds and all26 c169 contracts pass without
installed mutation; offline native call-site matching passes. Native acceptance
and visual regression remain pending; installed b217 is unchanged.
See SIEGE_PRESENTATION_PLAYBACK_2026-10-23.md for current evidence and limits.

Latest source now attaches retained flight history and evaluates flight positions
on the buffered host timeline. Map tests pass for short flights, pause and late
join. Native orientation/scale and visual acceptance remain open; installed b217
is unchanged. New observer still requires explicit environment opt-in.

Latest source trajectory transport: protocol59/bridge54/catalog10, CSP3/CSO9 with
optional CSF1 flight data. Full map contracts pass. Host journal attachment and
client flight rendering remain incomplete; installed b217 stays58/53. Never mix
candidate and installed roles. See siege playback investigation for evidence.

r43 CLOSED: user exited games, elevated inventory found no game roles, all seven
configuration hashes match after restoring the generated server-map change.
b217 retained; user reports machines normal but projectiles jerky/missing.
Projectile fidelity acceptance FAILED. Detached full-flight math foundation passes
map contracts but is not yet captured/transported/rendered. See siege playback research.

Latest source b217: sampled projectile translation and matching-instance/cycle
machine phases use shared timing. CSM2/CSO8, protocol58/bridge53. Full map contracts
and both isolated builds pass; c168 passed all 26 contract projects. r43 staged
b217 with seven installed files and seven configuration preimages retained; no
game launched by this run yet. Earlier installed-b211 notes are historical. Native acceptance,
orientation, short-flight coverage and trail/impact fidelity remain open.

Siege smoothing research: [identity and playback requirements](SIEGE_PRESENTATION_PLAYBACK_2026-10-23.md).
Native missile lists compact after collision; side/index is not a persistent shot
identity. Source candidate b213 integrates stable ShotId capture/transport/render
keys (56/51, CSP2/CSO6), passes map contracts and both isolated builds. Installed
b211 is unchanged. Smooth playback is still unimplemented; native acceptance open.
Follow-up b214 adds host siege timing capture/CSO7 transport (57/52), with map
contracts and both isolated builds passing. Playback consumption remains pending.
Follow-up b215 connects bounded sampled projectile translation; full map tests and
both isolated builds pass. No deployment/native acceptance; machine phase and full
flight/trail fidelity remain open. See the playback investigation for limitations.

2026-10-23 r42 CLOSED: all authorized game roles exited and seven configuration
hashes match preimages. Steam/saves preserved, b211 retained. Host probe found one
flight-child particle component for three projectile resources; manual MP launch
worked after agent-launch Steam login failure but supplied no replica probe lines.
User reports partial trail and possibly jerky animation. Full trail/smoothness
acceptance remains open; see r42 OBSERVATION.md. Earlier status below is historical.

2026-10-23 r42 IN PROGRESS: diagnostic b211 staged after both builds and c167
all26 contracts passed. Seven installed files verified/seven config preimages.
Campaign launched with opt-in particle-count probe; MP must use scoped launcher
for comparative diagnostics. No trail cause/fix accepted. r41 is closed.

2026-10-23 r41 CLOSED after explicit user shutdown and elevated process check.
All seven configuration hashes restored/verified; b210 retained, Steam/saves
untouched. User reports siege firing works but projectile trail is missing.
Trail initialization/movement investigation continues; do not claim full parity.
The earlier IN PROGRESS entries below are historical.

2026-10-23 r41 IN PROGRESS: b210 installed, seven files verified and seven
configuration preimages retained. Campaign launched; no projectile native
acceptance yet. Await UI handoff after previous physical Escape. Do not duplicate
user-started multiplayer. See r41 OBSERVATION.md under artifacts/runtime.

2026-10-23 r40 CLOSED after user exited games: all seven configurations match
preimages, Steam/saves preserved. Projectile candidate b210 (55/50/10, CSO5/CSP1)
passed both isolated builds and c166 all26 contracts. Capture, transport and
owned rendering are connected; deployment/native acceptance remain pending.
Installed b207 retained. Earlier IN PROGRESS notes are historical.

2026-10-23 r40 is IN PROGRESS on b207. Agent paired screenshots confirm visible
ram and ranged siege models; user reports firing/stopping works. Projectiles are
still absent. Physical Escape interrupted further input; do not resume UI control
without a user handoff. No cleanup performed. The projectile DTO foundation is
source-only and not yet test/build verified or connected to the runtime.
See artifacts/runtime/map-siege-machines-r40-20261023/OBSERVATION.md.

2026-10-23 r39 CLOSED on b204: blue siege slot outlines render and the host-camera
return button worked. User reports the camp flag now looks normal in this scene;
engine models are still missing, independently observed against campaign.
All three authorized game roles exited gracefully and all seven configurations
match preimages. Steam/saves preserved. Source-only animation/resource admission
foundations pass map contracts but are not deployed. Full siege fidelity remains
open. The IN PROGRESS note below is historical.

2026-10-23 r39 is IN PROGRESS on staged b204: seven files verified and seven
configuration preimages retained. Campaign loaded MVID matches the candidate.
The user is manually loading/connecting; do not duplicate their client or take
input control before handoff. Native decal acceptance and cleanup are pending.
See artifacts/runtime/map-siege-decals-r39-20261023/OBSERVATION.md locally.
This supersedes the installed-b199 statement immediately below.

2026-10-23 siege decal candidate b204 passed both isolated builds with installed
module inventories unchanged; c164 passed all 26 contract projects. Capture,
CSO3/CSD1 transport and owned decal rendering are connected in source
(protocol53/bridge48/catalog10). Native appearance and lifecycle acceptance are
NOT RUN; b199 remains the last installed revision. Closed r38 is the latest
native observation. See CODE_MAP's siege audit for scope and remaining gates.

2026-10-23 r38 is CLOSED: all three loaded identities verified; user-authorized
campaign, dedicated and multiplayer processes exited gracefully. The inspected
generated server-map change was restored and all seven configuration hashes match.
Steam/saves preserved, b199 retained. See r38 OBSERVATION.md for bounded siege
progress acceptance and remaining model/slot/fidelity gaps.

2026-10-23 r38 b199 native observation: siege camp progress, wall health and
defender construction indicators render and update in both campaign and replica.
Paused paired evidence is retained in r38 OBSERVATION.md. Built siege engine models
and ground slot outlines remain absent; full siege acceptance is still open.
Campaign is paused, all three roles remain running, cleanup is pending.
The staging-only notes below are historical.

2026-10-23 r38 staged b199 after both isolated builds and c163 all26 contract
projects passed. Seven files installed with seven configuration preimages and
module backups retained. No game launched yet; native siege overlay acceptance
remains pending. Installed protocol52/bridge47/catalog10, CMN7/CSO2 now supersedes
historical installed-b194 notes below. See local r38 OBSERVATION.md.

2026-10-23 b199 connects the stock siege overlay movie to detached client bindings.
CSO2 includes native camera distance; the full map-contract executable and both
isolated builds passed. No deployment/native acceptance yet; b194 remains installed.
See CODE_MAP siege audit for rendering ownership and remaining fidelity gates.

2026-10-23 detached siege UI bindings passed b197 isolated builds. The mission
view does not load them yet; native camera-range admission, depth order and remaining
tooltip/production presentation fidelity are open. Installed b194 remains unchanged.
See CODE_MAP's siege audit for the binding and native-camera findings.

2026-10-23 siege overlay capture/transport is connected in source (52/47/10,
CMN7), with b196 both isolated builds and the full map-contract executable passing.
Renderer/native acceptance remain open; installed b194 is unchanged. The dated
foundation/capture-only notes below are historical stages. See CODE_MAP's siege audit.

2026-10-23 siege overlay capture candidate compiles in both isolated b195 roles,
with installed inventories unchanged. It reads prepared native bindings only;
publisher/transport/renderer integration and native acceptance remain open.
Installed b194 is retained and r37 is closed. See the current siege audit below.

2026-10-23 siege overlay foundation now has a detached validated model and CSO1
codec, with tests passing in the full map-contract executable. It is not connected
to host capture, transport or rendering; no new visual acceptance is claimed.
See [siege audit](CODE_MAP.md#map-party-event-animation-and-siege-audit-2026-10-23).

2026-10-23 latest siege observation: b194 is retained after CLOSED r37.
The flag cloth now spreads and shows its emblem, but fold/lighting parity is
not accepted. Camp preparation progress, siege slot outlines and machine/wall
indicators remain absent. All three user-authorized game roles exited; all seven
configuration hashes match their preimages. Steam and saves were preserved.
See [r37 observation](../../artifacts/runtime/map-siege-wind-r37-20261023/OBSERVATION.md).
Older installed/running statements below are historical snapshots.

2026-10-23 r35 native siege observation: b191 is installed (superseding the older
installed-b187 statements below). Zeonica menu, upper panel and tent render, but
the flag and siege overlays are missing. Host CST1 carries no banner. Native
inspection identifies the flag as a ClothSimulator component omitted by the
MetaMesh-only sampler. The bounded cloth sampler correction passed isolated b193
client/dedicated compilation; it is not installed or native-accepted. b192 failed
before compilation because sandbox CIM access was unavailable. See
[r35 observation](../../artifacts/runtime/map-siege-tent-r35-20261023/OBSERVATION.md).

2026-10-23 siege-tent source continuation: protocol51/bridge46/catalog10 now carries
explicit tent presentation through host and binary catalog formats; focused map
contracts pass. b191 connects native capture and owned client rendering and passed
both isolated builds; native siege acceptance remains open. Installed b187/r34
remains50/45/9. See the current tent section in
[CODE_MAP](CODE_MAP.md#map-party-event-animation-and-siege-audit-2026-10-23).

r34 is now CLOSED: user exited all three game roles; fresh process query found
none. After the user denied changing settings, the single physics_tick_rate
difference was restored from its hash-verified preimage. All seven configurations
match; Steam and saves are preserved. b187 remains installed, b191 not staged.

2026-10-23 source continuation: party-animation host capture, bounded file transport,
server forwarding, client receipt admission and exact-actor rendering are connected.
The subsequent clock-domain correction uses protocol50/bridge45/catalog9 and CMP2.
b184 passed both isolated builds and c157 passed all26 contract projects for the
clock-corrected candidate. r32 installed b184; user confirmed battle animation but
reported it persisting after Surrender without a battlefield mission. r32 is closed,
all seven configurations matched; r33 staged the b186 release-sentinel correction
after both builds and all26 c158 contracts passed. r33 native release acceptance
FAILED: user repeated Surrender and attack motion persisted; host still publishes
act_none. All three loaded identities match b186. Further diagnosis is required.
Follow-up b187 adds one-time owned actor reconstruction on explicit-action
release/revocation. Both isolated builds and all26 c159 contracts passed. r33 is
closed with seven configuration hashes restored; r34 staged b187 with backups.
In r34 the user repeated Surrender and confirmed the lingering animation is fixed;
all three loaded identities match b187. This is bounded manual acceptance, not
raid/mounted/siege regression coverage. The user subsequently also confirmed an
actual bandit battle and correct post-battle animation. Cleanup remains pending.
Siege-tent detached presentation validation and focused tests now exist, but host
capture, transport and rendering are not integrated; no siege visual pass is claimed.
Native smoothness/safety, pause/fast-forward
and dense-party refresh capacity remain unverified/open.
See [animation integration](CODE_MAP.md#map-party-event-animation-and-siege-audit-2026-10-23).

2026-10-23 latest runtime: r31 CLOSED on b173 (protocol48/bridge43/catalog9).
Control-hint capture, transport and rendering are connected source candidates;
c154 passed all26 contract projects and b173 passed both isolated builds.
Campaign PID34920 and user-launched MP PID51936 report the candidate client MVID.
MP visibly renders the replica map, raid panel and bottom bar. Automated party-button
hover did not display a hint; the subsequent user comparison reports bottom-bar
data matching campaign. This is bounded user acceptance, not exhaustive provider
coverage. Postflight found no game/server processes and all seven configurations
already matching their preimages. Steam/saves preserved, b173 retained.
See the r31 observation for bounded evidence.
Historical r30 CLOSED on b162: Alt expansion/release/menu-return passed, three
authorized roles exited and seven configurations matched. Full Goal, sieges and
broader fidelity/regression gates remain open.
See [current boundaries](CODE_MAP.md#bottom-bar-remaining-hint-boundary-2026-10-22-research)
and [r31 evidence](../../artifacts/runtime/map-control-hints-r31-20261022/OBSERVATION.md).
The dated entries below are historical snapshots, not current installed state.

2026-10-22 latest verification: source candidate b160 (protocol46/bridge41/catalog9)
built both roles without installed changes; `bar-hints-c141-20261022` passed all
26 canonical contract projects. Bottom-bar statistic/gold hints and mirror material
thumbnail framing are implemented candidates, NOT native-accepted. Installed b150
remains after closed r28: three roles exited, seven configurations matched and
Steam/test saves were preserved. Never mix b150 and b160 roles. See
[current capture boundaries](CODE_MAP.md) and
[next native acceptance checklist](CAMPAIGN_MAP_TEST_RUNBOOK.md#bottom-bar-candidate-acceptance-2026-10-22-not-yet-run).
Older dated entries below describe historical revisions, not current authorization.

2026-10-21: the user confirmed the external player's deployment stall was caused
by the host not launching/joining a separate multiplayer client. Do not treat that
case as a remaining topology or village-classification failure. Both PCs must join
the dedicated battlefield; see TWO_PC_PREVIEW_TEST_EN.md for the explicit workflow.
Replica acceptance resumed in fresh r20 with retained b134 and new configuration
preimages. Campaign loaded the verified candidate; marker/raid visual tests remain
pending. r19 process identities are historical and must not be reused.

2026-10-17 live preparation resumed with explicit user permission after manual
tests ended. b134 both isolated builds and c132 all26 contract projects passed.
Fresh `map-events-r19-20261017` staged seven files with seven configuration
preimages; campaign loaded the verified b134 MVID. Native map-event acceptance
is pending. Earlier manual-test no-mutation notes below are historical, not the
current authorization. Do not reuse old process IDs or infer a visual pass.

2026-10-17 latest source: protocol42/bridge37/catalog9. World battle markers
now have host capture, chunk transfer and detached rendering; settlement map
event types are carried through full/dynamic state. b131 both isolated builds
and c128 all26 contracts passed; none of this is new native visual acceptance.
The two-PC village loading report exposed a missing `_village` scene suffix:
campaign `battania_village` was incorrectly replaced with a field map patch.
The shared classifier candidate is compiled/tested, not deployed or runtime
accepted. See [evidence and next gates](VILLAGE_FIELD_LOADING_INVESTIGATION_2026-10-17.md).
The user is still manually testing: do not touch installed modules, configs or
game processes. The b124 r4 archive remains immutable. Earlier chronological
"current" statements below describe their dated revisions, not current source.

2026-10-17 battle-marker capture and host-file transport are source candidates
(bridge36/protocol40), not deployed or native-accepted. Client marker transfer and
rendering remain open. c121 passed26 projects; b125 passed both isolated builds.
Later codec/integration checks are pending; see
[marker boundary and current integration](CODE_MAP.md#world-battle-marker-native-boundary-2026-10-17-research).
The user is manually installing/testing the immutable b124 r4 archive; do not
overwrite installed modules or take over game processes without coordination.

2026-10-17 encounter portrait renderer is now a gated source candidate using
replica-only, pose-separated thumbnail requests and scoped pose substitution.
b124 builds and final c119 all26 tests passed. Not deployed or native-accepted; installed
b114 remains unchanged. See
[renderer ownership and open gates](CODE_MAP.md#replica-portrait-rendering-candidate-2026-10-17).

Current source adds visible encounter portrait pose capture and atomic transport
(CMN4/protocol40/bridge35/catalog9), behind the explicit observer gate. b122 both
isolated builds and c117 all26 contracts passed without installed mutation.
Client pose-specific rendering remains unimplemented, so portrait parity is not
fixed. b114 is still installed. See
[current transport boundary](CODE_MAP.md#visible-encounter-portrait-pose-transport-2026-10-13-candidate).

Latest portrait observer candidate: b121 both isolated builds and c116 all26
contract projects passed, including14 patched-substitute checks. The observer
is explicitly default-off and not deployed. Host-visible lookup, transport and
client pose override remain open; no portrait parity fix is claimed. Installed
b114 remains unchanged and r18 is closed. See
[observer source and limits](CODE_MAP.md#gated-portrait-observation-candidate-2026-10-13).

Portrait pose evidence foundation is source/build/contract verified (b117 both
isolated builds; c113 all25 contracts), but not wired into native capture, network
transport or rendering. No portrait parity fix is claimed. See CODE_MAP's
encounter/portrait section. Product processes remain closed after r18.

Encounter overlay source candidate now has host capture, atomic menu transport
(protocol39/bridge34/catalog9) and detached stock EncounterOverlay UI bindings.
b114 isolated builds and c111 all25 contract projects passed (1712 menu checks).
Deployed in r18 with all three loaded identities verified. Native field encounter
menu/upper strip renders, but banner/portrait/world-marker parity fails. A source
nine-grid banner correction passed b116 both isolated builds/c112 all25 contracts,
but is not deployed. r18 is closed: all owned processes absent and seven configs
match preimages; b114 retained. Hero thumbnail native random-pose selection and
cache reuse require explicit synchronization, not equipment substitution. See
[current encounter implementation and gaps](CODE_MAP.md#native-encounter-overlay-investigation-2026-10-13).

r17 b107 native village-defense battle completed and returned automatically to
the raid panel; raid interruption by a hostile dialogue also replicated. Full
progress and visual parity remain open. The user closed the game; r17 is now
CLOSED: all ten recorded identities absent, all seven configuration hashes match,
test saves preserved. Only the exact-owned remaining console helper needed termination.
Preloaded-item fallback for missing plunder icons is source-only; isolated b109
compiled both roles without changing installed module inventories; c105 passed
all25 contract projects. Installed b107 is retained; b109 is not deployed.

r16 is CLOSED: native village menu failed because BattleSize=-1 was rejected.
b107 admits that native sentinel; c103 passes all25 projects. r17 has staged b107
and launched campaign PID24516 with loaded identity verified; native acceptance
and cleanup remain pending. See
[r17 observation](../../artifacts/runtime/menu-sentinel-r17-20261013/OBSERVATION.md).

Native menu/raid run `menu-raid-r16-20261013` is IN PROGRESS on b106: eight files
staged, seven configuration preimages retained, campaign loaded identity verified.
Fresh c102 passed all25 contract projects. Server/MP and native acceptance are
pending; cleanup is not complete. See
[run observation](../../artifacts/runtime/menu-raid-r16-20261013/OBSERVATION.md).

2026-10-13 read-only raid/pre-battle menu candidate: host capture, bounded menu
transport and detached stock-menu binding are in source (protocol38/bridge33/catalog9).
Both isolated b106 builds and281 menu checks pass; r16 has staged this candidate,
but native menu/raid acceptance remains unverified.
Raid world effects are now connected in source; raid-effects-b105 built both roles
and raid-menu-c101 passed all25 contract projects. Encounter overlays and all native
input/visual parity gates remain open. See
[canonical implementation and gaps](CODE_MAP.md#read-only-campaign-menu-candidate-2026-10-13).

2026-10-13 bearing correction: map-facing-b93-20261013 passed both isolated
builds; map-facing-c100-20261013 passed all25 contracts. r14 installed the
candidate and logs confirm automatic server map startup/client render readiness.
User-controlled moving-turn and battle-cycle checks remain pending; cleanup is
not complete. See [current bearing evidence](BUILD_TEST_DEBUG.md#map-bearing-correction-2026-10-13-deployed-movement-acceptance-pending)
and the manual-vs-automatic launch caveat in [test runbook](CAMPAIGN_MAP_TEST_RUNBOOK.md).

Standalone host-gaze source candidate uses protocol37/bridge32/tableau5/pose4,
catalog8. cmp-b91 both isolated builds and cmp-c98 all24 contracts passed.
cmp-b91 is retained after closed r12; three-actor rendering/text synchronization,
bounded user motion comparison and map/camera return passed. See
[gaze candidate](CAMPAIGN_MAP_MISSION_DIALOGUE.md#host-gaze-candidate-2026-10-11-r12-in-progress).

Fresh r11 closed on cmp-b90: automatic map, Tristania plus two guards, dialogue
text advancement and return to map passed. Trace proves THREE visible actors,
not four-actor native acceptance. All23 owned identities absent; seven config
hashes match. cmp-b90 retained. See
[r11 evidence and limits](CAMPAIGN_MAP_MISSION_DIALOGUE.md#r11-bodyguard-regression-2026-10-11-closed).

2026-10-11 post-r10 source candidate admits four standalone human dialogue actors
while preserving the map's three-actor limit. Protocol36/bridge31/tableau5/pose3,
catalog8; framed pose cap853 and corrected host bridge Base64 bound1140.
cmp-b90 both isolated builds passed without installed mutation; final cmp-c96
passed all24 contract projects. Installed cmp-b90 retained after r11; four-visible-actor acceptance open.
See [coverage and candidate](CAMPAIGN_MAP_MISSION_DIALOGUE.md#post-r10-coverage-audit-ordinary-bodyguard-dialogue-2026-10-11).

2026-10-11 r10: cmp-b88 is now coherently staged and loaded in all three roles.
User-assisted join renders the map; companion greeting/text/options replicate.
User comparison found no visible campaign/MP difference in the Iara dialogue;
this is bounded visual acceptance, not all-scene/weather parity. Host closure
also returned MP to the map. Repeat dialogue, zoom/manual detach and camera
return passed. Run closed: all23 owned identities absent, seven configs match;
cmp-b88 retained. Other scenes/weather and full Goal acceptance remain open.
See [current r10 evidence](CAMPAIGN_MAP_MISSION_DIALOGUE.md#r10-photo-atmosphere-observation-2026-10-11-run-in-progress).
This supersedes the not-deployed/current-installed status immediately below.

2026-10-11 photo-atmosphere source candidate: the retained host log proves that
r9 chose TOD_photo_01_00_SemiCloudy, not the descriptor's interpolated preset.
The candidate uses the same native photo selector for detached land dialogue,
keeps its lighting and transfers the host sun direction. Protocol35/bridge30/
tableau4 requires all three rebuilt roles. cmp-c94 passed all24 contracts and
cmp-b88 both isolated builds with installed inventories unchanged. Not deployed
or native-verified; cmp-b87 retained.
See [candidate and native evidence](CAMPAIGN_MAP_MISSION_DIALOGUE.md#native-photo-atmosphere-candidate-2026-10-11-not-deployed).

2026-10-11 r9: cmp-b87 still FAILS companion dialogue lighting/background
parity. Greeting renders and host closure returns MP to the map. All22 recorded
identities are absent and seven configurations are restored; cmp-b87 retained.
The bounded lighting log proves descriptor receipt, not effective native state.
See [r9 evidence and research boundary](CAMPAIGN_MAP_MISSION_DIALOGUE.md#r9-descriptor-observation-2026-10-11-parity-failed-run-closed).
This supersedes the r8 installed-candidate status below.

2026-10-11 r8: cmp-b86 standalone preload executes, but paired companion dialogue
still FAILS lighting parity (MP darker/bluer). Text/options/close and returned-map
zoom pass. Run closed: seven configs restored, no owned/product processes;
cmp-b86 retained. See [r8 result](CAMPAIGN_MAP_MISSION_DIALOGUE.md#r8-standalone-preload-result-2026-10-11-parity-failed).
This supersedes the not-deployed/not-native-verified candidate status below.

2026-10-11 r7 native observation: cmp-b84 replica map and companion dialogue render,
but lighting/background parity still FAILS. Bounded terrain/heightmap/loading
getters are true at all three samples through10 seconds; waiting longer is not
an established fix. r7 is closed: seven configs restored, no owned/product
processes. Standalone-preload candidate cmp-b86/cmp-c92 passed both builds/all24
tests but is not deployed or native-verified. See
[r7 evidence and limits](CAMPAIGN_MAP_MISSION_DIALOGUE.md#r7-bounded-loading-observation-2026-10-11-visual-parity-failed).

2026-10-11 recovery: interrupted cmp-b83/cmp-c89 have no terminal evidence and
are not passes. Fresh cmp-b84 passed both isolated builds with installed modules
unchanged; cmp-c90 passed all24 projects. The default-off bounded standalone
scene-loading probe is source/build/test verified, not deployed/native-verified.
See [probe scope and next gate](CAMPAIGN_MAP_MISSION_DIALOGUE.md#bounded-scene-loading-probe-2026-10-11-not-native-verified).

2026-10-09 continuation: cmp-b77 fixes native companion visual capture admission.
r3 renders the companion/forest scene in MP, replicates text/options and closes
back to a usable map, but lighting differs significantly: NOT 1:1 acceptance.
r1/r2/r3 are closed with seven configs restored and no owned/product processes.
New source removes the temporary capture probe and projects bounded host lighting
to the owned scene (protocol34/bridge29/tableau3); cmp-b78 both builds and
cmp-c83/c84 all24 contracts passed. Fresh r4 on cmp-b78 renders night lighting,
but remains darker/bluer than campaign: NOT 1:1 acceptance. Text/options/read-only
and close/map zoom passed. r4 is closed: seven configs restored, no owned/product
processes, cmp-b78 retained. Earlier r3 evidence is not lighting-fix acceptance.
Post-r4 owned-target effect-profile hypothesis passed cmp-b80 both builds and
cmp-c86 all24 contracts (cmp-c85 failed a corrected duplicate test declaration).
Fresh r5 on cmp-b80 FAILED lighting parity: MP is substantially brighter than
the paired host night dialogue. Native join/automatic map/dialogue rendered.
r5 is closed: seven configs match, no owned/product processes remain; b80 is
retained as an unaccepted candidate. See the same canonical investigation below.
Post-r5 source removes the rejected effect-profile branch; cmp-b81 both isolated
builds and cmp-c87 all24 contracts passed. Installed b80 was not changed; source
and installed candidate intentionally differ. Lighting parity remains open.
Next source candidate explicitly admits view-level shadows only for standalone
dialogue replicas, matching installed MissionScreen initialization. cmp-b82 both
isolated builds/cmp-c88 all24 contracts passed. Fresh r6 has staged cmp-b82,
verified all three loaded identities and launched the server through campaign UI.
Fresh r6 FAILED lighting parity: MP remains darker/bluer, with visible background
differences. Dialogue text/options, close-to-map and zoom/manual detach passed.
r6 is closed: seven configs match, no owned/product processes remain; cmp-b82
is retained as an unaccepted candidate. View shadows alone did not solve parity.
See [current investigation](CAMPAIGN_MAP_MISSION_DIALOGUE.md#native-investigation-2026-10-09-in-progress).

Start here after reboot/model handoff: [2026-10-09 checkpoint](CAMPAIGN_MAP_HANDOFF_2026-10-09.md)
and [agent test runbook](CAMPAIGN_MAP_TEST_RUNBOOK.md). They summarize the latest
evidence and supersede older chronological "current/running/pending" notes below.
No native run is assumed alive after shutdown. Full Goal acceptance remains open.
Fresh 2026-10-09 checkpoint checks: cmp-b74 both isolated builds and cmp-c79 all
24 contract projects passed, installed inventories unchanged, no product launch.

New mission-dialogue 3D source candidate uses protocol33/bridge28/catalog8 with
tableau2/pose2: bounded land scene, host camera/visible actors/climate and separate
frame/animation updates. Native capture is connected, but NOT deployed or native-
verified; full lighting, mounts/crowds and visual parity remain open. Final cmp-b73
passed both isolated builds; cmp-c78 passed all 24 contract projects. See
[candidate and limits](CAMPAIGN_MAP_MISSION_DIALOGUE.md).

Companion mission dialogue: cmp-b65 reproduced the known Party/Talk gap. Source
now binds an exact standalone land-conversation mission to a successful map
publication and reads its prepared native text/HUD. Failure/close clears the
mission dialogue; no client choice, battle-lifecycle or map-visual reads are added.
The subsequent bounded 3D source candidate is connected but not native-verified,
so this is NOT 1:1 acceptance. See [integration and next gates](CAMPAIGN_MAP_MISSION_DIALOGUE.md).
cmp-b70 passed both isolated builds with installed inventories unchanged;
cmp-c75 passed all24 projects (96 lease/integration checks). Nothing newly
deployed/native-verified; installed cmp-b65 remains.

Ordered settlement markers are now integrated in source (protocol32/bridge27/catalog8):
existing host UI lists, full/dynamic transport, order-only deltas, removal clearing
and ordered client lists. cmp-b65 both isolated builds and cmp-c69 all24 contract
projects pass (126313 order /87 transport assertions); earlier test defects are documented.
Fresh map-markers-r1-20260929 staged cmp-b65 (32/27/8), preserving seven module
and seven configuration preimages. All three loaded identities match; native AC_COOP
join and automatic map entry passed. Paired initial markers and Ethemisa production-
then-issue reveal passed (evidence02-07), as did user-assisted camera return.
Companion mission dialogue remains absent (known gap). Run closed: seven configs
match, no owned/product processes/new configs, installed cmp-b65 retained.
Other native regression gates remain open.
See [integration and native gates](CAMPAIGN_MAP_EVENT_DISCLOSURE.md#ordered-marker-integration-2026-09-29-source-candidate).

Dialogue HUD candidate adds host-prepared upper powers/portraits/party counts,
quest markers and speaker banner (31/26/8). cmp-b60 both isolated builds and
cmp-c61 all24 contract projects passed. Native r2 restores the defender portrait,
but the host remains a silhouette: full parity is NOT accepted. All three HUD runs
are closed; seven configs and five cmp-b57 module preimages restored, no owned
products remain. cmp-b61/r3 confirms rejection of missing dragon_banner; the narrow
static StoryMode supplement passed cmp-b62 both builds/cmp-c63 all24 projects.
Fresh r4 passed bounded gates on cmp-b62 with identical client/dedicated mirror
catalogs and seven module/config preimages. Both portraits now render in the paired
hostile greeting (29/22); read-only answer, text update, dialogue close and map
zoom/camera-return checks passed. Host dialogue open/close under MP Options and
map/input recovery also passed. Native Quit/rejoin and post-rejoin map input passed;
automatic village battle/victory/map return and post-return zoom passed. User-assisted
host-camera return passed. r4 is closed: seven config preimages match, no owned
processes remain, and cmp-b62 modules are retained. Full parity remains open. See
[canonical source, native investigation and verification gates](CAMPAIGN_MAP_CONVERSATION_HUD.md).

cmp-b55 dedicated stability FAILED after rejoin: recovered dump proves the
stock Playing match-timeout path dereferences the map's absent SpawnComponent.
The map-only lifetime candidate passed cmp-b57 both builds/cmp-c58 all 24 contract
projects. Its fresh native run survived 1839.988 mission seconds in the original
mission, with post-threshold dialogue/map/camera/tooltip checks. Native Quit/rejoin
also passed in the same original mission (05:51:49 rejoin, post-rejoin tooltip).
One native field-victory map/battle/map cycle also passed with post-return input.
Controlled host dialogue open/close under Options and map/input recovery also passed.
The run is closed: all 23 recorded identities absent, seven configs match, no new
configs/products; cmp-b57 and permitted test saves retained. Full acceptance is open. See
[dump diagnosis, scoped correction and native gates](CAMPAIGN_MAP_LOBBY_LIFETIME.md).
The prior live/menu progress below is historical and is not stability acceptance.

Settlement event disclosure candidate filters uninspected issue/tournament icons
before publication/display. [Native rules and gates](CAMPAIGN_MAP_EVENT_DISCLOSURE.md).
Not yet native-verified.

cmp-b51 user confirmed physical Escape opens the replica map menu; retention and
wheel isolation passed, but Options closed the menu without opening settings.
Newer source adds the missing native options view, forwards dialogue-layer Escape,
and defers host dialogue reconstruction during local modals, including same-screen
options. cmp-b51 run is closed with actual Quit/rejoin, camera return and main-party
tooltip rendering verified; seven configs restored and owned products absent.
cmp-b55/cmp-c56 passed both builds/all 24 projects, and a fresh options/modal run
is in progress on staged cmp-b55. Full menu/dialogue acceptance remains open. See
[input ownership and evidence](CAMPAIGN_MAP_ESCAPE_INPUT.md).

Settlement-nameplate relation correction is source/build/contract verified:
cmp-b50 both isolated builds, cmp-c51 all 24 projects (164 relation assertions).
Protocol 30 / bridge 25 / catalog 8 transports host-owned diplomacy through dynamic
state and stock Relation binding. cmp-b50 bounded enemy village/castle, dialogue
return and camera checks passed; run closed with configs restored and 24 owned
identities absent. Rejoin failed to start because Escape was unresponsive; full
native acceptance remains pending. See
[evidence, shared-scenario scope and native gates](CAMPAIGN_MAP_SETTLEMENT_RELATION.md).

Movement-target source candidate now connects host capture, state transport,
disclosure/readiness gates and owned replica decals (29/24/8). cmp-b48 passed both
isolated builds; cmp-c49 passed all 24 projects (237 layout/408 transport checks).
Native run map-movement-target-r1-20260928 closed with bounded point/village/fort,
camera/dialogue and automatic field-victory map-return evidence. User confirmed
post-return tooltips. None of 22 owned identities remain; seven configs match,
no new configs/products; cmp-b48 retained with module preimages. Enemy settlement
nameplate backgrounds remain neutral (Relation is hardcoded zero); pursuit-ring
alignment, reconnect and other battle types remain unverified. Full acceptance
is open. See local [run result](../../artifacts/runtime/map-movement-target-r1-20260928/RESULT.md) and
[native rules, tests and integration gates](CAMPAIGN_MAP_MOVEMENT_TARGETS.md).

Hover-ring source candidate now transports host-native frame/diplomatic color
and renders owned stock decals (protocol 28/bridge 23/catalog 8). cmp-b42 both
isolated builds and cmp-c43 all 24 projects passed. Final cmp-b43/cmp-c44 also
passed. cmp-b43 bounded native village/town/party hover, second zoom, camera return
and dialogue/map restoration checks passed. All 24 owned identities are absent,
seven configs match; cmp-b43 retained with recoverable module preimages. Full
native acceptance, battle-return/rejoin and host movement-target indicators remain
open. Dialogue speaker-banner parity also remains open. See
[implementation and required verification](CAMPAIGN_MAP_HOVER_DECALS.md).

Post-checkpoint ordinary picking refinement: non-main raft exclusion now applies
to client hover/pinned info, shared tooltip target admission and live host capture.
State invalidation clears stale hover/payload. cmp-b40 both isolated builds and
cmp-c42 all 24 projects passed; installed cmp-b39 unchanged. Native raft acceptance
NOT RUN. See [refinement](CAMPAIGN_MAP_RESUME_2026-09-26.md#raft-hover-admission-refinement-2026-09-28-source-only).

Published checkpoint overview: [2026-09-28 scope, verification and remaining work](CAMPAIGN_MAP_CHECKPOINT_2026-09-28.md).
Raw artifacts/ evidence is local-only and is intentionally not included in Git.

Native scene picking cmp-b39 passed bounded ordinary-land hover, second zoom,
camera return, read-only dialogue lifecycle and settlement entry/exit checks.
Both builds/all 24 cmp-c41 projects passed. All 22 test-owned identities are absent,
seven configs match, no new configs; cmp-b39 retained with module preimages.
Hover gold ring, army/prisoner/raft semantics and battle-return/rejoin remain open.
See [result and limits](../../artifacts/runtime/map-picking-r1-20260928/RESULT.md).
The cmp-b37 tooltip result below is historical evidence, not cmp-b39 acceptance.

Latest tooltip correction: cmp-b37 / map-tooltip-r2-20260928 received user
confirmation that flicker is gone. Bounded village retention, party switch and
hover-exit clearing passed; 305 requests, zero Denied control messages. Both
builds/all 24 cmp-c39 projects passed. All owned/product processes are absent,
seven configs match, no new configs; cmp-b37 retained. See [result and limits](../../artifacts/runtime/map-tooltip-r2-20260928/RESULT.md).
Battle-return/rejoin, dialogue/camera regression and full parity remain open.
Earlier live/preparation statements below are historical.

Latest tooltip native result: cmp-b36 / map-tooltip-r1-20260928 matched the observed
normal party/village native cards and user-confirmed Alt expansion, but FAILED
stability (continuous flicker). All 22 owned identities are absent, seven configs
match and five cmp-b19 module preimages are restored. See [result](../../artifacts/runtime/map-tooltip-r1-20260928/RESULT.md).
Source follow-up adds terminal-receipt request pacing and non-disruptive native
card refresh; cmp-b37 both builds and all 24 cmp-c39 contracts passed. The fresh
map-tooltip-r2-20260928 run is live with all three loaded identities verified;
MP awaits user Login. Native correction acceptance and cleanup are pending.
Earlier IN PROGRESS notes below are historical.

Tooltip native run map-tooltip-r1-20260928 is now IN PROGRESS on staged cmp-b36,
with five cmp-b19 module preimages and seven config preimages. Both final builds
and all 24 cmp-c36 projects passed. Native acceptance/cleanup are pending; this
supersedes installed-cmp-b19 statements below. See [live preparation](../../artifacts/runtime/map-tooltip-r1-20260928/README.md).

Latest tooltip source connects native peer messages, launcher-owned relay,
host capture and the stock tooltip presenter (27/22/7). cmp-b33/b34 both builds and
cmp-c33/c34 all 24 projects passed. Installed cmp-b19 is unchanged; native tooltip
acceptance NOT RUN. Earlier foundation entries below describe historical
integration boundaries, not current wiring. See [network](CAMPAIGN_MAP_RESUME_2026-09-26.md#tooltip-native-network-candidate-2026-09-28-source-only)
and [stock presenter](CAMPAIGN_MAP_RESUME_2026-09-26.md#tooltip-stock-presenter-candidate-2026-09-28-not-native-verified).

Tooltip local relay now has source launcher ownership hooks and a host tick; its
dedicated endpoint has no native MP producer yet. Final cmp-b31 both builds and
cmp-c31 all 24 projects passed (910 relay assertions). Native tooltip/UI/relay acceptance NOT
RUN, installed cmp-b19 unchanged. See [candidate and remaining work](CAMPAIGN_MAP_RESUME_2026-09-26.md#launcher-owned-tooltip-relay-2026-09-28-source-candidate).

Tooltip continuation adds challenge-bound semantic envelopes and a host-only
published-target lookup entry; still NO live relay or native packet/UI integration.
cmp-b28 both builds/cmp-c28 all 24 projects passed (1974 wire/handshake assertions).
Host-entry cmp-b29 both builds/cmp-c29 all 24 projects passed (549 admission assertions). Installed cmp-b19 is
unchanged. See [candidate and next integration gate](CAMPAIGN_MAP_RESUME_2026-09-26.md#tooltip-semantic-envelopes-and-host-lookup-2026-09-28-unwired).

Tooltip source follow-up now includes bounded language-state restoration, a
writable-template guard, and unwired client-interest/per-peer request policies.
cmp-b25 both builds/cmp-c25 all 24 projects passed; isolated installed-library
restoration passed for all nine processors. Final cmp-b27 both builds/cmp-c27 all
24 projects passed (3612 client-interest/2505 server-gate assertions).
Native capture/relay/stock rendering are NOT integrated or accepted;
installed cmp-b19 is unchanged. See [isolation](CAMPAIGN_MAP_RESUME_2026-09-26.md#tooltip-language-state-isolation-2026-09-28-source-and-managed-probe)
and [request lifetime](CAMPAIGN_MAP_RESUME_2026-09-26.md#tooltip-request-lifetime-boundary-2026-09-28-candidate).

Tooltip follow-up is source-only: a detached native-row payload/strict bounded
codec exists, but has no runtime callers. Host capture, semantic per-peer
transport and stock rendering remain open. cmp-b21 both builds and cmp-c21 all
24 contract projects pass (907 tooltip assertions). Installed cmp-b19 is unchanged. See
[foundation and provider-isolation audit](CAMPAIGN_MAP_RESUME_2026-09-26.md#tooltip-provider-isolation-and-detached-payload-foundation-2026-09-28).

Current source corrects a stale deferred map reconciliation: a queued catalog
projection could overwrite a newer dynamic state on the next frame. The drain
now projects the latest admitted stores, including visibility and membership.
All 656 body assertions pass; cmp-b19 both builds and cmp-c19 all 24 projects pass.
Native map-body-r2 passed two settlement entry/exit cycles, body reappearance,
pinned-party invalidation and camera detach/return. All 24 owned identities are
absent, seven configs match, no new configs/products; cmp-b19 is retained. Full
hover fidelity and battle-return regression remain open. See
[ordering correction](CAMPAIGN_MAP_RESUME_2026-09-26.md#deferred-reconciliation-ordering-correction-2026-09-28).

Current source corrects the extra mobile body inside settlements while retaining
the logical host/camera anchor and occupant badges. Intermediate cmp-b17/cmp-c17
passed; final focus-aware panel invalidation passed cmp-b18 both builds and
cmp-c18 all 24 projects. Fresh map-body-r1-20260928 loaded cmp-b18 in all three
roles. Entry hiding/pinned-panel invalidation and camera detach/return passed,
but the body did NOT reappear after exit: native acceptance FAILED. All 22 owned
identities exited, seven configs match, no new configs/products, and all five
module preimages (cmp-b16) were restored. See
[body admission and remaining gates](CAMPAIGN_MAP_RESUME_2026-09-26.md#mobile-body-admission-correction-2026-09-28).

Current cmp-b16 (26/22/7) passed bounded native settlement occupant badge checks:
ordinary occupant, departure clear, and the host lord banner on entry to Avalyps.
Both builds/all 24 cmp-c16 contracts passed; all three loaded identities verified.
Camera detach/return passed. All 22 owned identities absent, seven configs match,
no new configs/products; cmp-b16 retained. Mixed ordering, dialogue/battle re-entry
and full parity remain open. A mounted party visual remains incorrectly visible
inside the village; native hover tooltips also remain unimplemented.
See [candidate and remaining gates](CAMPAIGN_MAP_RESUME_2026-09-26.md#settlement-occupant-badge-candidate-2026-09-28).

Current source follow-up preserves supplied host banner colors in party/settlement
nameplates instead of overriding them with faction colors. Both cmp-b11 builds
and all 24 cmp-c12 contracts passed. Native map-banner-r1-20260928 passed bounded
party/settlement color comparison and camera detach/return. All 22 owned identities
are absent, seven configs match, no new configs/products; cmp-b11 retained.
Separate 3D fortification flags
remain unimplemented. See [banner audit and scope](CAMPAIGN_MAP_RESUME_2026-09-26.md#banner-color-preservation-candidate-2026-09-28).
The previously empty settlement occupant badge list now has the source candidate
above; host admission and native verification gates are recorded canonically.

Current cmp-b10 wall/preparation transport and owned visibility overrides use
25/21/6. Both builds/all 24 cmp-c11 tests passed. Native map-wall-r1-20260927
passed bounded Vostrum geometry, host zoom, camera detach/return and read-only
dialogue update/close. All 23 recorded PIDs absent, seven configs restored, no new
configs/products; cmp-b10 retained. Full parity/siege/battle regressions remain open.
See [implementation and live-run boundary](CAMPAIGN_MAP_RESUME_2026-09-26.md#wall-and-siege-preparation-candidate-2026-09-27).

Historical source cmp-b9 removes stock fortification gate/banner authoring helpers from
the owned replica scene before binding/rendering. Both builds/all 24 cmp-c10
contracts pass; no deployment/native verification. Installed cmp-b8 remains.
Wall/preparation/live banner and full parity work remain open.
See [candidate and next gates](CAMPAIGN_MAP_RESUME_2026-09-26.md#fortification-authoring-helper-candidate-2026-09-27).

Latest source candidate cmp-b8: host-selected settlement level/state variants cross
protocol 24/bridge 20/catalog 5 and apply to owned scene descendants before reveal.
Both builds/all 24 cmp-c9 projects passed. Native Avalyps/Lavenia variants now match
the observed host footprint; Vostrum extras/full parity remain open. Camera detach/
return and read-only dialogue/update/close passed. All 22 owned identities absent,
seven configs match, no new configs/products; installed cmp-b8 retained.
See [implementation and remaining geometry gaps](CAMPAIGN_MAP_RESUME_2026-09-26.md#host-selected-settlement-levels-2026-09-27-bounded-native-result).

Latest cmp-b5 bounded native result: automatic map, detach/explicit return and
map-overlay dialogue passed; extra settlement building variants remain visible.
Party-menu companion Conversation is a separate unsupported dialogue path.
Both builds/all 24 cmp-c6 projects passed. All test-owned product processes exited,
seven configs were restored, no new configs remain; installed cmp-b5 is retained.
Root hide/reappearance transitions and full visual parity are not accepted.
See [candidate and limits](CAMPAIGN_MAP_RESUME_2026-09-26.md#static-settlement-geometry-admission-2026-09-27).

Historical source step (2026-09-27): cmp-b4 removes native authoring settlement circles
only from the owned replica scene. Both builds and all 24 cmp-c5 contracts passed,
installed cmp-b3 unchanged; correction not deployed/native-verified. Investigation
also confirms missing host binding for settlement geometry/visual variants,
including hidden-root admission: nameplate parity is not geometry disclosure proof.
See [native investigation and next gates](CAMPAIGN_MAP_RESUME_2026-09-26.md#settlement-scene-presentation-investigation-2026-09-27).

Historical map stage (2026-09-27): installed cmp-b3 passed bounded tracked Tevea
left-edge/host-zoom comparison, local detach/explicit return and attached-camera
preservation after dialogue wheel input/close. Read-only Tristania dialogue and
text update passed; visual readiness 44 ms. All 24 cmp-c4 projects and both cmp-b3
builds passed before deployment. Protocol 23/bridge 19/catalog 4.
Run `map-edge-r1-20260927` postflight confirms no owned/product processes, seven
configs restored, no new configs and retained cmp-b3 hashes. Test-owned Steam was
removed; test saves remain. Full parity and broader regression remain open.
See [behavior and acceptance boundary](CAMPAIGN_MAP_RESUME_2026-09-26.md#host-camera-following-and-settlement-presentation-2026-09-27).

Current correction (2026-09-27): same-action body poses now steer bounded playback
rate instead of repeatedly seeking phase. cmt-b27 built both roles without installed
changes; all 24 cmt-c25 projects passed (4,331 pose/playback assertions). The user
confirmed smooth body motion like campaign on cmt-b27. First/repeated readiness
46/53 ms, retention, read-only answers, text update and both closes passed.
All twelve owned identities are gone; seven configs match, no new configs/product
processes, original Steam/test saves preserved. Installed cmt-b27 retained and
independently hash-verified. No full facial/HUD/map 1:1 or battle regression claim.
See [native result and remaining gates](CAMPAIGN_MAP_RESUME_2026-09-26.md#cmt-b27-native-rate-steering-result).

Historical native result (2026-09-27): cmt-b25 body-pose transport/first dialogue/text
transition/close passed, but the user observed jerking actors versus smooth host
motion. Animation acceptance FAILED; repeat opening was not completed. All twelve
owned identities exited, seven configs match, no new config/product processes,
original Steam preserved, and all five cmt-b22 module preimages restored. Source
at that point contained b25; the newer b27 result above supersedes that state. Evidence:
artifacts/runtime/dialogue-pose-r1-20260927. See the canonical candidate below.

Historical candidate preparation (2026-09-27): separate live body-pose transport is wired
from initialized host tableau to ready owned client actors. Protocol 22/bridge 18;
cmt-b25 is now installed for a fresh native run. Pose-only changes preserve text/UI
and scene identity, with exact descriptor/revision/sequence binding. cmt-b23 builds
passed; cmt-c21 exposed a corrupt-input decoder exception (23/24), now corrected.
After the decoder correction, cmt-b24 built successfully; cmt-c22 exposed an
overbroad source assertion matching ActionIndexCache.Create as scene creation.
That assertion now targets actual scene/actor allocation. Final cmt-b25 builds
and all 24 cmt-c23 projects passed (719 pose assertions). Campaign/menu-owned
server/shortcut MP loaded identities are verified; map start was automatic.
The native failure and cleanup above supersede this preparation status.
See [pose candidate and limits](CAMPAIGN_MAP_RESUME_2026-09-26.md#live-body-pose-channel-candidate-2026-09-27).

Latest native result (2026-09-27): cmt-b22 restored visible scar/age face details
in first/repeated dialogue; readiness 42/51 ms and retention beyond one minute
each passed, as did read-only answers, text updates and both closes to map.
Both builds/all 24 cmt-c20 projects passed. All eleven exact-owned identities
exited; seven configs match, no new configs/product processes, original Steam
preserved. Test saves and installed cmt-b22 retained. Facial animation, poses,
top HUD and map parity remain open; no 1:1 acceptance. Evidence:
artifacts/runtime/dialogue-face-r1-20260927. See
[candidate](CAMPAIGN_MAP_RESUME_2026-09-26.md#bounded-face-preparation-candidate).

Current native result (2026-09-27): cmt-b20 removes gross dialogue-image scaling
and displacement; background framing matches the host. First/repeated readiness
48/49 ms, three actors retained beyond one minute each, read-only answers/text
update/both closes passed. Faces/animation/top HUD and map camera still differ;
no 1:1 acceptance. Both builds/all 24 cmt-c18 projects passed. All eleven owned
identities exited, seven configs match, zero new configs/product processes,
original Steam preserved; test saves/installed cmt-b20 retained. See
[viewport native result](CAMPAIGN_MAP_RESUME_2026-09-26.md#cmt-b20-native-viewport-result).

Previous native result (2026-09-27): cmt-b19 passed first/repeated dialogue operational
readiness (63/50 ms), stayed visible beyond 50 seconds each, and returned to the
map on both closes. Read-only client answer handling was verified. Framing,
appearance and HUD still differ; no 1:1 acceptance. Both builds and all 24 cmt-c17
contracts passed. All eleven owned identities exited, seven configs match, no new
configs/product processes remain, original Steam preserved; installed cmt-b19 and
test saves retained. Evidence: `artifacts/runtime/dialogue-configured-r1-20260927`.
See [current dialogue result](CAMPAIGN_MAP_RESUME_2026-09-26.md#cmt-b19-native-result).

Historical follow-up (2026-09-27): cmt-b18 also timed out twice, including after
visible actors/background. TargetConfigured=False while loaded submission and
all three actors were ready. All eleven owned identities exited, seven configs
match, no new configs/product processes remain, Steam is preserved. Evidence:
`artifacts/runtime/dialogue-ready-r1-20260927`. Source now admits successful
synchronous owned-target configuration rather than awaiting PaintNeeded, with
epoch-bound stale callback rejection. The newer verification is recorded above.
No 1:1 dialogue or overall goal acceptance is claimed.

Earlier source correction (2026-09-27): tableau readiness now uses the exact native
target callback, loaded-target draw submission and all actor resources, not the
world-view flag. cmt-b18 built both roles and cmt-c16 passed all 24 projects;
installed for a fresh `dialogue-ready-r1-20260927` run (native acceptance/cleanup
PENDING). cmt-b16 displayed three dialogue actors/background on the second opening without
terrain shader errors, but the false view-ready flag removed them after 15 seconds.
Framing differs: no 1:1 pass. Map/text worked. All eleven owned identities exited,
seven configs match, no new configs/product processes remain, Steam is preserved.
Evidence: `artifacts/runtime/dialogue-request-r1-20260927`. Test saves remain.
See [resource isolation](CAMPAIGN_MAP_RESUME_2026-09-26.md#scene-wide-resource-request-isolation-2026-09-27).

Historical candidate (2026-09-27): cmt-b14 replaces the independent
dialogue world SceneLayer with an off-screen TableauView texture beneath the
read-only SPConversation UI. Both isolated builds and all 24 cmt-c13 contracts
passed. Native 3D dialogue FAILED with the same terrain shader errors; the
texture target does not eliminate reproduction. Map join, text fallback/update/
close worked. All eleven owned identities exited, seven config preimages match,
no new configs/product processes remain and original Steam is preserved.
Evidence: `artifacts/runtime/dialogue-texture-r1-20260927`. Test saves and installed
cmt-b14 remain; do not reuse ended PIDs or infer shader acceptance from contracts.
See [texture candidate](CAMPAIGN_MAP_RESUME_2026-09-26.md#off-screen-dialogue-target-candidate-2026-09-27).

Latest dialogue run (2026-09-27): cmt-b11 reproduced both terrain shader errors
despite removing full-scene preload/readiness calls. It is NOT a native fix.
Both role builds and all 24 cmt-c11 contracts passed. Native map join and dialogue
text fallback/update/close worked; independent 3D rendering failed. All eleven
owned identities exited, seven configuration preimages match, no new config
files exist and Steam is preserved. Test saves and installed cmt-b11 remain.
Evidence: `artifacts/runtime/dialogue-terrain-r1-20260927`. See
[candidate evidence](CAMPAIGN_MAP_RESUME_2026-09-26.md#terrain-disabled-tableau-investigation-2026-09-27).

Previous lifecycle run (2026-09-27): cml-b6 passed one automatic map -> field battle
-> map cycle with the same connected MP client and no console command. Host
movement/daylight and read-only dialogue text replicated. User assisted Login,
the H hotkeys and the attack order. The server's Attacker victory was applied
to the campaign before StartMap command=4; returned MP rendering was ready at
06:44:21.430. The dialogue terrain-shader failure reproduced and visual parity,
repeat/adjacent scenarios and the native MP Draw end-screen mismatch remain open.
All exact-owned product/support processes exited; all seven configuration
preimages match, no new config files were found, test saves remain. Steam and
installed cml-b6 are retained. Evidence: `artifacts/runtime/campaign-lifecycle-r2-20260927`.
cml-c5 passed all 24 projects. See [lifecycle acceptance boundary](CAMPAIGN_MAP_AUTOMATIC_LIFECYCLE.md).

Native lifecycle attempt (2026-09-27): coherent cml-b5 campaign and menu-owned
server loaded; automatic map opening was dispatched without a console command,
but the adapter faulted because it read Mission.Current before native Initialize.
No multiplayer was launched. Exact-owned product/support processes are gone and
all seven configuration preimages match; test saves remain. Steam is retained for
the corrected follow-up run. Source correction captures the exact OpenNew return
inside the synchronous dispatch, without adopting a later same-kind mission.
See [lifecycle correction and acceptance boundary](CAMPAIGN_MAP_AUTOMATIC_LIFECYCLE.md)
and `artifacts/runtime/campaign-lifecycle-20260927/README.md`.

Automatic mission lifecycle (2026-09-26): host/server main-thread adapters,
session-bound binary intent, pinned battle roster, exact native opening and
applied-result gates are now wired in source behind the separate default-off
`COOPSPECTATOR_AUTOMATIC_CAMPAIGN_MISSIONS` gate. Native map -> battle -> map
acceptance remains NOT RUN; installed cmt-b7 is unchanged. Initial cml-b4 compiled
both roles; final cml-b5 built both with installed inventories unchanged and
cml-c4 passed all 24 projects (305 channel / 4,305 lifecycle assertions).
See [current implementation and native acceptance boundary](CAMPAIGN_MAP_AUTOMATIC_LIFECYCLE.md).
The active campaign is user-designated test-only: future test autosaves may remain;
continue preserving unrelated saves and restoring temporary configuration.

Latest native evidence (2026-09-26, `cmt-b7`): **map mission ran; read-only dialogue text/open/update/close passed, but independent 3D dialogue failed twice.** Both attempts raised `pbr_terrain`/`pbr_terrain_gbuffer` shader compiler errors (X3129/X4008) and ended in visual readiness timeout; no rendered-actor parity is claimed. All exact-owned test processes are now gone, all 64 configuration/save preimages match, and Steam is preserved. This supersedes the earlier awaiting-command/live-process notes below. See [native failure and restoration](CAMPAIGN_MAP_RESUME_2026-09-26.md#cmt-b7-native-dialogue-failure-and-restoration).

Latest source-only follow-up: `cmt-b9` includes the resolved actor-scale correction, independent native readiness checks, and default-off load-stage diagnostics. Both isolated builds and all 24 `cmt-c9` contracts passed; it is not deployed or native-verified. The installed candidate remains `cmt-b7`, with no test roles running. See [source investigation](CAMPAIGN_MAP_RESUME_2026-09-26.md#post-run-readiness-investigation-source-only). Automatic map -> battle -> map is now a requested but [not-yet-implemented lifecycle](CAMPAIGN_MAP_AUTOMATIC_LIFECYCLE.md).

Latest native continuation (2026-09-26): **cmt-b7 is coherently installed and loaded in campaign, dedicated and multiplayer; dialogue rendering is still unverified.** The campaign menu started the server, the prescribed desktop shortcut started multiplayer, and Safe Mode No was selected. User-assisted Login succeeded; AC_COOP join succeeded at 17:16:51 and the client awaits mission start. Literal console input still needs user assistance after direct and on-screen-keyboard attempts. Three owned roles remain alive; cleanup is not executed. See [live continuation](CAMPAIGN_MAP_RESUME_2026-09-26.md#dialogue-candidate-native-run-started-2026-09-26). This supersedes earlier installed-candidate statements below, not their historical evidence.

Current source follow-up: **2026-09-26, independent 3D dialogue scene and atomic transport are implemented in source, not deployed or live-verified.** Protocol 21/bridge 17 carries the host-visible actor/camera/atmosphere descriptor; the client owns a separate passive scene, preserves it across text updates and explicitly cleans it up on close. `cmt-b7` compiled both roles without installed changes; `cmt-c7` passed all 24 contracts, including descriptor, payload and visual-lifetime checks. Installed/live behavior remains `cmr-b10` (20/16/4) below. Fresh native rendering/cleanup proof and animation/HUD parity remain pending. See [implementation boundary](CAMPAIGN_MAP_RESUME_2026-09-26.md#independent-client-dialogue-scene-source-implementation).

Current campaign-map candidate: **2026-09-26, `cmr-b10` partial live pass after both isolated builds and 24/24 `cmr-c10` contract projects passed.** Wire 20/bridge 16/catalog 4 is coherently installed and its loaded identities verified across campaign, dedicated and multiplayer. The user-assisted literal campaign command opened the replica mission; city selection, zoom, later host movement and read-only dialogue open/update/close were observed without a crash during this approximately eight-minute mission. A client answer click did not advance the host dialogue. The initial 397-entity catalog transferred, but comprehensive native packet/performance and visual 1:1 acceptance remain open. All exact-owned test processes were removed, all 64 configuration/save preimages match, no new config/save files exist, and Steam was preserved. The user closed OSK. The candidate remains installed intentionally. Main-party portrait/navigation, dialogue 3D tableau, settlement icons and banner/marker differences remain incomplete. See [resume evidence and remaining gates](CAMPAIGN_MAP_RESUME_2026-09-26.md).

Latest campaign-map prototype runtime verification: **2026-09-25, partial live pass.** The corrected host/dedicated/client run loaded the isolated `Main_map` scene without a crash, preserved host-visible marker parity, synchronized later party movement, passed all 24 contracts and both CompileOnly builds, and completed exact test-process/configuration cleanup. Literal RGL console input and client camera/selection interaction remain open. See [runtime evidence and next gate](CAMPAIGN_MAP_PROTOTYPE_RUNTIME_2026-09-25.md).

Current field automation stage: **Milestone 3 complete; Milestone 4 remains open. Published `438b434` passed clean 24/24 contracts (including 432 focused assertions and exact clock-IL inspection) and both CompileOnly builds. The fresh native child loaded the exact candidate but returned `Timeout/NoHeartbeat` while waiting for dedicated control readiness; no bootstrap or mission opened, and attempt two was Not Run.** Automatic timeout evidence/cleanup and full temporary-install restoration passed. The retained final role status contains a recent heartbeat, so missing/read-failed versus stale data at the original decision remains unresolved. See [live evidence and next boundary](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#26-clean-zero-client-live-attempt-stops-before-bootstrap-2026-09-10). The mode/clock/initial-peer corrections remain unverified inside a Bannerlord mission; no L2 pass is claimed.

Latest M4 scoreboard dependency correction: **2026-09-09**, published `a6fe74f`. A pure decision contract, minimal server bridge, ordered insertion helper and fail-closed invariant cover direct CoopBattle plus full TdmClone without Harmony suppression or default-on hot-path diagnostics. Focused contracts passed; `m4sd-c1` passed 24/24; `m4sd-b1` built client `A517CED3...80C371` and dedicated `74B03C00...2BD4B7` with 77/49 warnings, zero errors, no product launch and unchanged installed inventories. No module was staged and no native process ran. [Source/L1 closure and next live gate](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#19-scoreboard-server-dependency-source-and-contract-closure-2026-09-09).

Latest M4 dump diagnosis: **2026-09-09**. `C:\dumps\DedicatedCustomServer.Starter.exe.15968.dmp` is the 1,157,623,635-byte full dump for the previously documented PID/time and has SHA-256 `E5348288...F0E5CF124`. `dotnet-dump` places the sole meaningful exception on OS thread `0x20f0` in the Harmony wrapper for `MissionScoreboardComponent.AfterStart`; the live object has non-null mission/lobby/network/scoreboard fields but null `_mpGameModeBase`. The exact engine method dereferences that field's `RoundComponent` on a server. Field/land/village/sally-out paths share the CoopBattle risk, and the full TdmClone server path has the latent same defect; hideout, siege, CoopTdm, hero-creator and campaign-map paths already supply or avoid the dependency. No source, installed module, registry or game process changed. [Recovered-dump diagnosis and next fix gate](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#18-recovered-full-dump-and-exact-managed-failure-diagnosis-2026-09-09).

Latest M4 failure-finalization correction: **2026-09-09**, published `c100cb8`. All full `Win32_Process` acquisition used by finalization now runs in an exact provisionally owned child process with 5-second, 256-MiB, 4-MiB-output and 4,096-record limits; only five lightweight fields cross the boundary. Timeout, high-memory and collector failure are structured and cannot prevent primary crash/hang artifact publication; raw `CimInstance` records are not serialized. WER/CrashUploader correlation and non-fatal Watchdog policy remain unchanged. Focused tests passed in Windows PowerShell 5.1 and PowerShell 7; `m4fe-c3` passed 24/24 and `m4fe-b2` built both modules without product launch or installed mutation. Runtime correction remains Not Run. [Source/contract closure and next live gate](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#17-bounded-failure-evidence-source-and-contract-closure-2026-09-09).

Latest liveness-corrected live attempt: **2026-09-09**, `m4pl-p1-l1` from clean published `6d38780`. Child 1 loaded dedicated SHA-256 `0F7FA25...5382`, remained admitted by the corrected parent-liveness path, reached control readiness, completed all seven bootstrap acknowledgements, confirmed `start_game`, issued one `start_mission`, and reached `MissionOpening`. The dedicated process then produced WER APPCRASH `0xc0000005`; the report names no fault module and contains no dump, so the native root cause is unknown. Shared failure finalization started but did not complete, reached approximately 6.0 GiB private memory, and required exact identity-checked manual Runner termination after fail-closed cancellation refused stale ownership. Parent exit 40, child terminal evidence incomplete, child 2 Not Run, no L2 pass. The one-use transaction and independent postflight restored all 218 dedicated and preserved all 32 client files, original DLL hashes, protected result, ports, processes and 8/8 locks. [Canonical audit and next boundary](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#16-clean-published-liveness-corrected-rerun-native-mission-opening-crash-and-failure-evidence-stall-2026-09-09).

Previous field live attempt: **2026-09-09**, m4b-local-live-20260909-01 from clean ebf9cd3: exact dedicated hash and seven bootstrap acknowledgements confirmed; parent Timeout, incorrect readiness interface name and stalled failure handling found. Manual exact cleanup completed; original 218-file dedicated and 32-file client inventories verified, ports/locks clear. Second attempt Not Run; no L2 pass. Fresh contracts passed 24/24 and both builds passed. [Evidence, restoration and remaining work](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#12-first-clean-local-only-live-attempt-2026-09-09).

Latest M4 correction verification: **2026-09-09**, bounded synthetic failure diagnostics passed under PowerShell 7.6.5 and Windows PowerShell 5.1; the prior live stall/high-memory observation was not reproduced. Exact ListedServer readiness, fatal reporter versus watchdog semantics, support cleanup grace, PowerShell 5.1 hash initialization, and failure-phase markers are implemented. `m4b-readiness-runner-contracts-20260909-01` passed 24/24; `m4b-readiness-runner-compile-20260909-01` built both modules without product launch or installed mutation. [Correction evidence and limits](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#13-bounded-failure-diagnostic-and-sourcecontract-correction-2026-09-09).

Previous clean M4 rerun: **2026-09-09**, `m4r27-live-01` from exact published `c3ec15a`. Child 1 loaded corrected dedicated SHA-256 `0F7FA25...5382` but cancelled before readiness when the combined 10-second parent-liveness admission rejected the still-running parent. The failed subcondition was not recorded; heartbeat staleness versus a transient shared read remains unresolved. Automatic exact cleanup, non-fatal watchdog handling, local result preservation, full 218/32-file restoration, free ports, and eight released-lock probes passed. Child 2 was Not Run; no L2 pass. [Exact audit and next boundary](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#14-clean-m4-l2-rerun-parentliveness-cancellation-2026-09-09).

Latest M4 parent-liveness correction: **2026-09-09**, exact admission facts, a pure bounded read-fallback decision and one failure-only rejection artifact added; unreadable shared snapshots receive only an existing-window grace with a still-live cached exact parent; immutable, stale and process-loss facts still fail closed. Output capture is limited to 100 ms per stream per poll without dropping completion output. The focused dual-shell harness directly passed allowed/expired/process-loss fallback cases and retained 8,000 burst lines; final short-path run `m4pl-c3-01` passed 24/24, and both `m4pl-b3-01` builds passed with installed inventories unchanged. No native rerun or L2 claim. [Source, contracts, hashes and limits](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#15-parentliveness-source-and-contract-correction-2026-09-09).

Latest local-isolation verification: **2026-09-09** (m4-local-contracts-20260909-01, 24/24; m4-local-compile-20260909-01, both modules compiled without installed changes). Field-profile bridges use local run storage; the personal result is not accessed. See [local ownership, evidence and audit](BATTLE_TEST_AUTOMATION_M4_FIELD_SPAWN_SMOKE.md#11-local-only-file-isolation-2026-09-09).

Last source verification: **2026-09-09**
Last bounded runtime-feasibility verification: **2026-09-02** (`m2b3a-live-r2-01`, exact clean revision `c6507e9`; exact dedicated/client loaded hashes, live schema-2 heartbeat/progress, complete bootstrap, native login, terminal `Connected`, six independently acquired/released resources, graceful cleanup, protected-state preservation, and no crash/hang artifact confirmed)
Last automation-control source/contract verification: **2026-09-09** (`m4b-readiness-runner-contracts-20260909-01`; fatal-helper ownership/classification, role-specific cleanup grace, Windows PowerShell 5.1 hash initialization, and failure-phase markers passed in both supported shells and the full 24/24 inventory)
Last field automation source/contract verification: **2026-09-09** (`a6fe74f`; focused startup contracts passed; `m4sd-c1`, 24/24; `m4sd-b1`, both modules compiled with installed inventories unchanged; scoreboard dependency correction present, native field L2 pending)
Last automation-foundation verification: **2026-08-31** (`m2a-contracts-20260831-07` and `m2a-compile-only-20260831-03`, no product process launched)
Last controlled on-disk staging verification: **2026-09-02** (`m2b3a-pub-b-01` and `m2b3a-stage-01`, clean pushed revision `5d6a6c6`; complete 32-file client and 218-file dedicated pre-images retained; client `A363B19B...C91C0075` and dedicated `2E1494BC...C0CA1414` installed; protected result unchanged; no product process launched)
Last Milestone 2B.1 source/contract/compile verification: **2026-08-31** (`m2b1-final-contracts-20260831-03`, 21/21, and `m2b1-final-compile-only-20260831-02`; no product process launched; installed modules unchanged)
Last live-runner correction verification: **2026-08-31** (aggregate correction `8f68d43` and client handoff correction `711f2ca` published; focused Windows PowerShell 5.1/7 coverage passed; `m2b2c-client-handoff-contracts-20260831-01` passed 22/22; `m2b2c-client-handoff-compile-20260831-01` passed; installed modules unchanged)
Last clean live validation: **2026-09-02** (`m2b3a-live-r2-01`; client `A363B19B...C91C0075` and dedicated `2E1494BC...C0CA1414` loaded; live role health, exact server selection, terminal `Connected`, six independent shared locks, protected-state preservation, exact automatic cleanup, and passing-path crash/hang absence confirmed)
Repository: `BannerlordCoopSpectator3`
Verification scope: static review of source, project files, module descriptors, tests, scripts, existing documentation, selected installed game assemblies, and ILSpy output, plus the separately documented Milestone 1 installed-runtime probe, post-M1 client-control validation, Milestone 2A contracts/compile-only proof, controlled `0.3.2` staging, Milestone 2B.1 runtime-safety source/contracts, published ownership/handoff corrections, Milestone 2B.2D dedicated control, and live runs through `m2b3a-live-r2-01`. The latest clean live run reconfirmed both loaded identities, retained the full bootstrap, completed native login and exact run-owned server selection, reached terminal `Connected`, published live role heartbeat/progress, acquired six expected resources through six distinct lock paths, cleaned both exact roles gracefully, verified all six releases, released both ports, preserved the protected result, and created no crash/hang artifact. Milestone 2B is complete. Campaign and battle behavior remain unverified by this connection-only run.

## Purpose

This directory is the canonical living documentation for future Codex work. It is intentionally organized by engineering question rather than development date. Dated files in the parent `docs/` directory remain valuable evidence, but many describe intermediate states, experiments, or planned changes.

The project converts a single-player Bannerlord campaign encounter into a synchronized multiplayer mission, runs the authoritative battle on a dedicated server, and writes the result back into the host campaign. The difficult part is preserving exact campaign identity, equipment, armies, scene topology, deployment, casualties, and aftermath while using Bannerlord's multiplayer networking and mission runtime safely.

## Document map

| Document | Use it for |
|---|---|
| [Naval original-reuse audit, 2026-11-09](../../artifacts/verification/coastal-crew-transform-20261109/ORIGINAL_REUSE_AUDIT.md) | All 31 original handlers: 16 unchanged on specified roles, 13 adaptations (9 contract/lifecycle + 4 specific compatibility), 2 necessary campaign-bound integrations; method evidence, corrected prior interpretations, native gates; research only |
| [Naval mission contract audit, 2026-11-09](../../artifacts/verification/coastal-crew-transform-20261109/MISSION_CONTRACT.md) | Stock composition, model gaps and native body/entity/navigation research; reuse/replacement interpretations superseded by the original-reuse audit above; no new native acceptance |
| [ARCHITECTURE.md](ARCHITECTURE.md) | System boundaries, authority, data ownership, major components, and active feature flags |
| [CODE_MAP.md](CODE_MAP.md) | Finding the correct file, class, subsystem, adapter, patch, UI, bridge, or test |
| [RUNTIME_FLOWS.md](RUNTIME_FLOWS.md) | Campaign-to-mission startup, topology handshake, snapshot transfer, spawn/materialization, phases, reconnect, completion, and scenario routing |
| [BUILD_TEST_DEBUG.md](BUILD_TEST_DEBUG.md) | Reference profiles, side-effecting builds, contract tests, scripts, logs, diagnostics, and safe validation |
| [GOAL_MODE.md](GOAL_MODE.md) | Autonomous Goal-mode authorization, precedence, allowed actions, boundaries, and stopping conditions |
| [GAME_VERSION_PINS.md](GAME_VERSION_PINS.md) | After a Steam update of the game, War Sails or the dedicated server: every hash, byte pattern and native offset the mod pins, the current values (v1.5.8), and the procedure to port them |
| [RELEASE_PACKAGING.md](RELEASE_PACKAGING.md) | Canonical GitHub/Nexus archive layouts, packaging commands, exclusions, validation, and publication boundaries |
| [BATTLE_TEST_AUTOMATION_AUDIT.md](BATTLE_TEST_AUTOMATION_AUDIT.md) | Source-verified feasibility findings, unsafe assumptions in the supplied proposal, and the required evidence ladder |
| [BATTLE_TEST_AUTOMATION_SPEC.md](BATTLE_TEST_AUTOMATION_SPEC.md) | Canonical staged requirements and acceptance criteria for battle-test automation |
| [BATTLE_TEST_AUTOMATION_M1_FEASIBILITY.md](BATTLE_TEST_AUTOMATION_M1_FEASIBILITY.md) | Named-machine runtime-feasibility evidence, capability decisions, blockers, and the revised pre-runtime gate plan |
| [BATTLE_TEST_AUTOMATION_CLIENT_JOIN_IMPLEMENTATION.md](BATTLE_TEST_AUTOMATION_CLIENT_JOIN_IMPLEMENTATION.md) | Post-M1 run-scoped launcher/lobby-control implementation, validation evidence, requirement audit, and remaining runtime gates |
| [BATTLE_TEST_AUTOMATION_M2A_IMPLEMENTATION.md](BATTLE_TEST_AUTOMATION_M2A_IMPLEMENTATION.md) | Completed non-runtime runner/protocol/compile-only implementation, authoritative L0/L1 evidence, requirement audit, and Milestone 2B boundary |
| [BATTLE_TEST_AUTOMATION_M2B_STAGING.md](BATTLE_TEST_AUTOMATION_M2B_STAGING.md) | Controlled `0.3.2` on-disk installation identity, retained `0.3.1` pre-images, post-install doctor evidence, and the remaining loaded-hash gate |
| [BATTLE_TEST_AUTOMATION_M2B1_RUNTIME_FOUNDATION.md](BATTLE_TEST_AUTOMATION_M2B1_RUNTIME_FOUNDATION.md) | Fail-closed runtime identity/result-isolation source, exact owned-host/cleanup/recovery control, native bootstrap correction, contract evidence, and live-run boundary |
| [BATTLE_TEST_AUTOMATION_M2B2_STAGING.md](BATTLE_TEST_AUTOMATION_M2B2_STAGING.md) | Current committed-source staging identity, retained prior `0.3.2` trees, clean-build hash chain, post-stage doctor evidence, and the connection-only live gate |
| [BATTLE_TEST_AUTOMATION_M2B2_FEASIBILITY.md](BATTLE_TEST_AUTOMATION_M2B2_FEASIBILITY.md) | Live feasibility evidence, exact dedicated/client identities, bounded recovery, runner corrections, corrected resolver proof, and native platform-login boundary |
| [BATTLE_TEST_AUTOMATION_M2B2C_RUNNER_CORRECTION.md](BATTLE_TEST_AUTOMATION_M2B2C_RUNNER_CORRECTION.md) | Ownership corrections, clean live ownership/cleanup proof, disproved redirected-console assumption, exact PID-log evidence, and the next dedicated-control gate |
| [BATTLE_TEST_AUTOMATION_M2B2D_DEDICATED_CONTROL.md](BATTLE_TEST_AUTOMATION_M2B2D_DEDICATED_CONTROL.md) | Structured dedicated lifecycle/request/seven-acknowledgement implementation, native decompilation basis, contract/compile evidence, and staging/runtime boundary |
| [BATTLE_TEST_AUTOMATION_M3_FIELD_FIXTURE.md](BATTLE_TEST_AUTOMATION_M3_FIELD_FIXTURE.md) | Default-off exact post-write campaign-roster capture contract, first-field admission, integrity/privacy boundaries, source/contract evidence, and remaining real-capture/oracle/reproduction gates |
| [INVARIANTS_AND_RISKS.md](INVARIANTS_AND_RISKS.md) | Protected contracts, known limitations, high-risk files, regression matrix, and change checklists |

The repository-root [AGENTS.md](../../AGENTS.md) is the concise instruction and routing entry point.

## Sixty-second mental model

```text
Campaign host
  detects a native campaign encounter
  builds BattleStartMessage + full BattleSnapshotMessage
  writes battle_roster.json and starts/notifies the dedicated mission
            |
            v
Dedicated server
  opens the exact campaign scene through a multiplayer mission shell
  sends a compact pre-mission topology contract before client scene load
  owns native physical agent creation and authoritative mission state
            |
            v
Remote client
  refuses unsafe scene load until the topology contract matches
  opens the mission, receives the chunked full snapshot, and acknowledges it
  paces initial native CreateAgent replay for supported large-battle scenarios
  selects a side/entry, controls an authoritative agent, and renders UI
            |
            v
Battle end
  dedicated writes battle_result.json with authoritative entry outcomes
  campaign host validates campaign/result identity, applies aftermath once,
  journals the writeback, and exits/continues the native campaign flow
```

There are two distinct communication layers:

1. `NetworkManager` and its TCP line protocol handle the older campaign-host coordination path, including host state and `BATTLE_START` notifications.
2. Bannerlord mission networking handles the pre-mission topology contract and all in-mission authoritative state. `CoopMissionNetworkBridge` is the central in-mission transport.

Local bridge files are a third mechanism, but they coordinate processes, commands, and tooling on a machine. They are not a replacement for authoritative mission networking.

## Current verified runtime snapshot

### Builds and module identity

- Client project: `CoopSpectator.csproj`, `net472`, `x64`, assembly version `0.3.2`.
- Dedicated project: `DedicatedServer/CoopSpectatorDedicated.csproj`, `net472`, `x64`, constant `COOPSPECTATOR_DEDICATED`.
- Both outputs use assembly name `CoopSpectator`, but compile different `SubModule` implementations and different source/reference profiles.
- Client module ID: `CoopSpectator`.
- Dedicated module ID: `CoopSpectatorDedicated`.
- The client build conditionally compiles `GameMode/` when a compatible `TaleWorlds.MountAndBlade.Multiplayer.dll` is available.
- The normal client build triggers client deployment and, by default, a dedicated build/deployment. See [BUILD_TEST_DEBUG.md](BUILD_TEST_DEBUG.md) before building.

### Registered game modes

- `CoopBattle`: primary campaign battle mode; also replaces the official `Battle` registration.
- `CoopTdm`: cooperative TDM-derived mode.
- `CoopHeroCreator`: multiplayer hero-creation mission.
- `CoopHideoutDay` and `CoopHideoutNight`: isolated hideout paths.
- `CoopCampaignMapPrototype`: disabled unless `COOPSPECTATOR_CAMPAIGN_MAP_PROTOTYPE=1`.
- `TdmClone`: compiled support exists but its experiment flag is disabled.
- Official `TeamDeathmatch` remains the stable listed baseline; passive diagnostics injection is enabled.

### Scenario support

Supported when their scenario contracts validate:

- ordinary field battle;
- village battle;
- siege assault with deployment;
- sally out;
- siege ambush;
- relief battle;
- lords hall stage;
- day hideout assault;
- night hideout ambush.

Explicitly rejected:

- blockade;
- blockade sally out;
- any supported scenario whose active mission does not satisfy its required contract.

Do not interpret the presence of an adapter as unconditional support. `BattleDetector.TryGetUnsupportedCoopMissionReason` validates live mission facts and fails closed for invalid contracts.

### Active materialization strategy

- The native server mission stack is the only physical spawner.
- The full campaign snapshot provides exact logical identity and loadout data.
- Multiplayer-safe surrogate characters remain the network identity mechanism.
- `ExactCampaignPreSpawnLoadoutPatch` injects snapshot body/equipment before native spawn.
- Client initial `CreateAgent` replay is paced for field, village, siege assault, and siege ambush paths.
- Native reinforcements remain active; custom staged siege reinforcement materialization is disabled.
- The runtime object registry experiment is disabled.
- Full snapshot transport V2 is active with schema version 1, manifests, chunk windows, range acknowledgements, retries, completion acknowledgement, and abort handling.

### Battle-test client control

- A default-off, run-scoped multiplayer-client launcher and normal-lobby join controller now exist in source.
- The request is bound to a `RunId`, token hash, expected loaded client hash, exact server name/port, and a run-scoped owned-host proof tied to a live PID/path/start time and active UDP port.
- The path passed isolated contract/source compilation and non-launching environment validation on 2026-08-31.
- Current transaction `m2b3a-stage-01` installed clean-published Revision 17 client SHA-256 `A363B19B...C91C0075` and dedicated SHA-256 `2E1494BC...C0CA1414`, retained complete 32-file client and 218-file dedicated pre-images, and preserved the protected result. Run `m2b3a-live-r1-01` promoted both identities to `ConfirmedLoadedHash`. The subsequent shared-lock correction is runner-only and requires no restaging.
- The launcher and client module do not issue `start_game` or automate battle phases/results. The Milestone 2B `Feasibility` runner may authorize only the minimum vanilla `TeamDeathmatch` bootstrap after loaded-hash, suppression, and exact owned-role readiness. The default-off run/token/hash/process-bound dedicated lifecycle/request/acknowledgement channel is runtime-verified through all seven steps and UDP ownership. Native platform login, exact server selection, native join, post-rewrite handoff, and terminal `Connected` are now runtime-confirmed without UI automation, credentials, bypass, or blind retry. The bootstrap is not campaign or L2/L3 battle evidence.

### Battle-test non-runtime foundation

- `scripts/Invoke-CoopTest.ps1` owns fresh run roots and exposes non-runtime `Doctor`, `Contracts`, and `CompileOnly`, bounded connectivity `Feasibility`, private campaign `Record`, read-only `Inspect`, fail-closed exact-run `Cancel`, and opt-in exact `Recover` control. Protocol 1.1 capability gates cover role health, cancellation, recovery, and failure evidence. Runtime commands acquire canonical shared-resource locks before product launch, classify `NoHeartbeat` separately from `NoProgress`, and correlate owned helpers without name-only matching. Exact `CrashUploader.exe`/`WerFault.exe` paths are fatal signals; an owned `Watchdog.exe` is cleanup support, not crash evidence by itself. `Record` additionally requires clean local/upstream source and an explicit installed client hash, uses exact installed-1.4.8 singleplayer arguments, validates a runner-owned campaign handoff and exact fixture bytes, and preserves private/non-oracle/non-L2 boundaries. `scripts/CoopAutomationRunner.Core.ps1` supplies strict request/status, bounded process observation, provisional/verified identity, PID-reuse-resistant cleanup, one-snapshot descendant primitives, centralized fatal-helper policy, and role-specific cleanup grace.
- `Tests/contract-tests.manifest.json` is the canonical 24-project inventory. Latest run `m4b-readiness-runner-contracts-20260909-01` passed all 24; `m4b-readiness-runner-compile-20260909-01` passed both builds with installed inventories unchanged and no product launch. Milestone 3B run `m3b-contracts-01` passed all 23 and `m3b-compile-01` passed both builds without installed mutation; this remains local source/contract evidence, not a clean-published or runtime fixture claim.
- `CoopCompileOnly=true` redirects all build/package state below the run root and disables installation deployment; clean pushed run `m2e-pub-compile-r1` compiled both version `0.3.2` assemblies and proved installed module inventories unchanged, producing the exact client later installed by `m2e-client-stage-r1`.
- Protocol 1.0 covers run/nonce/role identity, leases, ordered events, stable outcomes/reasons, known-issue annotations, atomic/append file behavior, recovery classification, and fault injection.
- Later live runs supplied explicit installed hashes and confirmed both loaded identities, native login, exact server selection, native join, formal handoff, terminal connection, role heartbeat/progress, graceful exact cleanup, and passing-path crash/hang absence. The Milestone 1 capability matrix is fully `Confirmed`. Milestone 2B source/contracts cover shared machine locks, aggregate cancellation, recovery, and structured crash/modal/hang evidence; `m2b3a-live-r2-01` closes its final live gap by acquiring and releasing all six shared resources independently.
- Milestone 3A adds a default-off exact post-write `battle_roster.json` recorder and integrity/admission contracts. Milestone 3B adds `Start-CoopFieldFixtureCapture.ps1` plus aggregate `Record`, exact campaign ownership/cleanup, bounded `Skipped`/`Failed`/`Recorded` handling, protected-result verification, and a credential-free reproduction descriptor. `m3b-dirty-block-01` rejected dirty source without launching Bannerlord. Milestone 3 is complete: `m3b-live-capture-02` supplied the private exact capture and Milestone 3C supplied the reviewed derivative, independent oracle and hash-gated replay. Milestone 4 now has field-only source/contracts, local isolation, exact readiness, and corrected shared failure semantics; native mission, automatic live-failure cleanup, full battle, and live L2/L3 proof remain pending.

### Runtime evidence retained from dated reports

The most relevant recorded manual evidence is summarized in [CURRENT_EXACT_BATTLE_MATERIALIZATION_RUNTIME_2026-07-27.md](../CURRENT_EXACT_BATTLE_MATERIALIZATION_RUNTIME_2026-07-27.md):

- field battle materialization and deployment boundaries were validated on one and two machines;
- village materialization and boundaries were validated on one and two machines;
- external siege initial materialization, native reinforcements, sequential battles, final completion, and result writeback were exercised successfully;
- active-battle external-siege reconnect was still unverified in that report;
- exact final ownership of every captured lord was not separately verified;
- the custom staged siege reinforcement path remained frozen.

Treat those results as evidence for the recorded revision, not as an automatic guarantee after later code changes.

## Evidence taxonomy

Use these labels when maintaining this knowledge base:

- **Source-verified**: directly confirmed in current source/configuration.
- **Build-verified**: the named project/configuration compiled successfully; this does not prove runtime behavior.
- **Test-verified**: the named automated or contract tests passed for the recorded revision.
- **Runtime-verified**: backed by a named log, dump, or recorded manual run for a known revision.
- **Regression-verified**: the stated affected and adjacent scenarios/roles were rerun successfully.
- **Planned**: described in a technical specification but not confirmed in current source.
- **Historical**: useful explanation of an earlier architecture, failure, or experiment.
- **Unknown**: requires a fresh source or runtime investigation.

Important current example: [EXACT_SIEGE_UNUSED_MACHINE_FINALIZATION_FIX_TZ_2026-08-21_V3.md](../EXACT_SIEGE_UNUSED_MACHINE_FINALIZATION_FIX_TZ_2026-08-21_V3.md) is a detailed **planned** design. During the 2026-08-28 source review, the named two-phase unused-machine finalization operation was not found in `CoopSiegeMachineDeploymentController` or `CoopMissionNetworkBridge`. Do not cite that specification as implemented behavior without re-checking the source.

## Requirement and completion audit

The mandatory completion protocol is defined in [AGENTS.md](../../AGENTS.md). Before a task governed by a technical specification or approved plan is called complete:

1. Convert every mandatory requirement and acceptance criterion into an auditable checklist item.
2. Link each item to implementation evidence, validation evidence, affected scenarios/roles, and documentation impact.
3. Mark each item `Satisfied`, `Partially Satisfied`, `Not Satisfied`, or `Not Verifiable`.
4. Distinguish source inspection, implementation, build, automated tests, Bannerlord runtime verification, and regression verification.
5. Do not report 100% completion while a mandatory item is partial, unsatisfied, or lacks verification required by its acceptance criteria.

If runtime validation was not performed, use precise language such as “implemented and source-verified, but not runtime-verified in Bannerlord.”

## How to start a task

| Task | Read first | Then inspect |
|---|---|---|
| Campaign encounter detection or aftermath | `RUNTIME_FLOWS.md` | `Campaign/BattleDetector.cs`, `Campaign/*Adapter.cs`, result contracts |
| Mission startup or scene mismatch | `ARCHITECTURE.md`, `RUNTIME_FLOWS.md` | topology component/state, mission mode, open patches |
| Spawn, equipment, mount, hero, or visual parity | `INVARIANTS_AND_RISKS.md` | snapshot model, exact transfer contracts, pre-spawn patch, spawn handoff patch |
| Battle phase, readiness, selection, respawn | `RUNTIME_FLOWS.md` | mission behaviors, network bridge, authority/session/runtime state classes |
| Siege deployment, machines, ladders, or AI | all three core maps | siege mode, siege infrastructure, network bridge, siege patches, latest focused reports |
| UI or player commands | `CODE_MAP.md` | `UI/`, `Commands/`, matching GUI prefab |
| Build/runtime mismatch | `BUILD_TEST_DEBUG.md` | both project files, module descriptors, actual DLL stamps and logs |
| Release packaging or archive layout | `RELEASE_PACKAGING.md`, `BUILD_TEST_DEBUG.md` | `scripts/CreateReleasePackage.ps1`, release documents, module descriptors, generated archives |
| Battle-test automation | `BATTLE_TEST_AUTOMATION_AUDIT.md`, `BATTLE_TEST_AUTOMATION_SPEC.md`, `BATTLE_TEST_AUTOMATION_M1_FEASIBILITY.md`, `BATTLE_TEST_AUTOMATION_CLIENT_JOIN_IMPLEMENTATION.md`, `BATTLE_TEST_AUTOMATION_M2A_IMPLEMENTATION.md`, `BATTLE_TEST_AUTOMATION_M2B_STAGING.md`, `BATTLE_TEST_AUTOMATION_M2B1_RUNTIME_FOUNDATION.md`, `BATTLE_TEST_AUTOMATION_M2B2_STAGING.md`, `BATTLE_TEST_AUTOMATION_M2B2_FEASIBILITY.md`, `BATTLE_TEST_AUTOMATION_M2B2C_RUNNER_CORRECTION.md`, `BATTLE_TEST_AUTOMATION_M2B2D_DEDICATED_CONTROL.md`, `BATTLE_TEST_AUTOMATION_M2B3_SAFETY_CLOSURE.md`, `BATTLE_TEST_AUTOMATION_M3_FIELD_FIXTURE.md` | compile-only targets, aggregate runner/protocol, exact fixture admission/recording/integrity, historical and current-source controlled staging evidence, live feasibility evidence and runner correction, runtime identity/result isolation, role health, shared runtime locks, cancellation/recovery, exact failure evidence, run-scoped launcher/control files, dedicated lifecycle/request/acknowledgement bridge, mission readiness, result publication/writeback, scenario adapters, installed-runtime capability evidence |
| New diagnostics | `INVARIANTS_AND_RISKS.md`, `BUILD_TEST_DEBUG.md` | `ExperimentalFeatures.cs`, `CoopDebugConfig.cs`, target hot path |

## Maintenance workflow

Every implementation plan must include a `Documentation Impact` section. When an approved change alters behavior:

1. List the living documents read, documents to update, documents to create, and relevant documents intentionally unchanged with a reason.
2. Re-read the affected implementation and adjacent scenario adapters.
3. Update the narrowest relevant living document in the same approved change.
4. Keep each technical fact in one canonical home; link or summarize from other documents instead of duplicating the full statement.
5. Update cross-document links or tables only where the relationship changed.
6. Record a new verification date only for sections whose affected source facts were rechecked.
7. Add runtime evidence only after a real run; distinguish it from build or source verification.
8. Preserve dated reports. If a report is obsolete, label it historical from the living index rather than rewriting it.
9. If the change creates a new lasting subsystem, add it to `CODE_MAP.md`; if it changes authority or ownership, also update `ARCHITECTURE.md` and `INVARIANTS_AND_RISKS.md`.
10. Include required documentation updates in the final requirement-compliance audit.

### Change-to-document matrix

| Change type | Required living documentation |
|---|---|
| New directory, subsystem, major type, command, or test | `CODE_MAP.md` |
| Authority, ownership, dependency, module, or feature default | `ARCHITECTURE.md` |
| Startup sequence, messages, state transition, readiness, reconnect, result flow | `RUNTIME_FLOWS.md` |
| Build target, deployment behavior, script, environment variable, log path, test command | `BUILD_TEST_DEBUG.md` |
| Guardrail, unsafe pattern, known limitation, regression surface | `INVARIANTS_AND_RISKS.md` |
| Any of the above | this index if navigation or the current snapshot changes |

## Known documentation hazards

- Root and dated documents span many revisions from March through August 2026. Their dates matter.
- `PROJECT_CONTEXT.md` and `BUILD_RUNBOOK.md` are useful but predate several exact-scene and materialization changes.
- Some dated files are implementation plans, not completion reports.
- The client project comment recommends Bannerlord `1.3.14`, while dedicated staging explicitly refers to required Bannerlord `1.4.8` SandBox runtime files. Treat the supported game version as unresolved until installation metadata, assembly versions, and a runtime matrix are checked together.
- Generated packages and copied DLLs can outlive the source that produced them. Never infer source state from `dist/`, module `bin/`, root DLL copies, or ZIP files alone.
