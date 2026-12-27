# Full Mod Audit — Task for the Auditor

- Project: Coop Warhost — repository `BannerlordCoopSpectator3`, module ids `CoopSpectator` and `CoopSpectatorDedicated`, version 0.5.0
- Task written: 2026-12-27
- Audience: an AI auditor starting with no knowledge of this project
- Deliverable: one report, `docs/FULL_MOD_AUDIT_REPORT_<YYYY-MM-DD>.md`, in English
- Language versions: this English text is the authoritative version for the auditor. A Ukrainian translation for the project owner is in `docs/FULL_MOD_AUDIT_TASK_2026-12-27_UA.md`; if the two differ, this one governs.

## 0. The task in one paragraph

Audit the whole mod, read-only, and write a findings report that another agent can fix from without repeating your investigation. The report must answer one question: **what in this mod can crash the game or the server, corrupt or lose the host's campaign, desynchronize players, endanger a player's machine or credentials, or block a public release — and how certain is each claim?** You do not fix code, edit documentation, make ordinary builds, or launch the game. Depth matters more than breadth: a short list of proven, precisely located defects is worth more than a long list of suspicions.

## 1. The project in sixty seconds

The mod turns a single-player Bannerlord campaign encounter into a multiplayer mission that friends can join.

1. **Campaign host** (single-player game with the client module) detects a native encounter, builds a full battle snapshot (sides, parties, troops, heroes, equipment, scene) and starts or notifies a dedicated server.
2. **Dedicated server** (separate product with the dedicated module) opens the exact campaign scene inside a multiplayer mission, is the only spawner of physical agents, and is authoritative for the whole mission.
3. **Remote clients (guests)** join through Bannerlord's multiplayer stack, refuse to load the scene until a topology contract matches, receive the snapshot in chunks, pick a side and a fighter, and play.
4. **Battle end**: the dedicated server writes an authoritative result; the host validates it and applies the aftermath to the campaign **exactly once**.

Around this core the mod also has: a read-only campaign-map replica for guests (map, menus, dialogue, barter mirror, message feed, aftermath screens), tournaments with seat selection and betting, hideouts, sieges with deployment, naval battles (War Sails DLC: open sea and coastal), a hero creator, a dedicated-server helper with web-panel login, a launcher script (`Warhost.cmd`), release packaging for GitHub and Nexus, and a default-off battle-test automation harness.

Three communication layers exist and must not be confused: a small TCP line protocol (`Network/NetworkManager.cs`) for host state and start notifications; Bannerlord mission networking (`Mission/CoopMissionNetworkBridge.cs`, `Network/Messages/`) for everything in-mission; and local bridge files under `Documents\Mount and Blade II Bannerlord\CoopSpectator` for same-machine coordination.

## 2. Baseline and scope

**Baseline.** Audit the commit that `HEAD` points to when you start and record its full SHA in the report. When this task was written `HEAD` was `82f47a3` on `feature/war-sails-remaining-battles`, 22 commits ahead of `main` (`567adbe`), with a clean working tree apart from untracked `artifacts/` and `dist/previews/`. The owner keeps developing in this checkout, so pin every citation to the baseline: if the working tree moves during the audit, read files with `git show <baseline-sha>:<path>` instead of from disk. Do not check out, switch, or create branches.

**In scope**

| Area | Paths |
|---|---|
| Production source, client and dedicated | `Campaign/`, `Mission/`, `Infrastructure/`, `Patches/`, `Network/`, `UI/`, `GameMode/`, `MissionModels/`, `Multiplayer/`, `Commands/`, `DedicatedServer/`, `DedicatedHelper/`, `SubModule.cs`, `CoopRuntime.cs` |
| Module data and UI | `Module/CoopSpectator/`, `Module/CoopSpectatorDedicated/` (XML, GUI prefabs, shipped `.ps1`) |
| Build and release | `CoopSpectator.csproj`, `DedicatedServer/CoopSpectatorDedicated.csproj`, `Directory.Build.props`, `scripts/`, `Warhost.cmd`, `*.bat`, release documents in `dist/` |
| Tests | `Tests/` — as evidence of coverage and for test quality, not as product code |
| Living documentation | `docs/ai/` — only for the truthfulness of statements that steer future agents (workstream M) |
| Repository contents and history | what git tracks, for hygiene, licensing and secrets (workstream J) |

**Out of scope**

- Fixing anything, refactoring, or rewriting documentation.
- Runtime testing in Bannerlord: no game, server or launcher runs. Where only a live run can settle a question, write the experiment down (section 9, rule 4).
- `.codex_tmp/`, `artifacts/`, `work/`, `bin/`, `obj/` as code to review. They matter only as hygiene or licensing facts and as historical evidence.
- Dated reports in `docs/` and in the repository root: historical evidence only; many describe abandoned states.
- The quality of TaleWorlds' own code. Decompile it to prove how the engine behaves, not to review it.

## 3. What you may and may not do

`AGENTS.md` and `CLAUDE.md` forbid any change without the owner's explicit approval. Being handed this task is that approval for the short list in 3.2 and for nothing else. The reason for the strictness: in this project an ordinary build is a deployment — `CoopSpectator.csproj` and `DedicatedServer/CoopSpectatorDedicated.csproj` run post-build targets that overwrite the installed game and server modules.

### 3.1 Always allowed (no side effects)

- Reading any file and searching; read-only git commands such as `git log`, `git show`, `git diff`, `git blame`, `git ls-files`, `git grep`, `git rev-list`.
- Decompiling installed game assemblies with `ilspycmd` (also `windbg` or IDA Free if needed), with output directed to the scratch directory named in 3.2.
- Reading logs under `C:\ProgramData\Mount and Blade II Bannerlord\logs\` and bridge files under `Documents\Mount and Blade II Bannerlord\CoopSpectator`.

### 3.2 Pre-approved side effects (exactly these)

1. Create the report file `docs/FULL_MOD_AUDIT_REPORT_<YYYY-MM-DD>.md`. Only if the main file would exceed about 150 KB, also create appendix files `docs/FULL_MOD_AUDIT_REPORT_<YYYY-MM-DD>_<workstream>.md`.
2. Create and use the scratch directory `work/audit-<YYYY-MM-DD>/` (git-ignored) for notes, inventories and decompiler output.
3. Run these side-effect-free validation commands, after re-reading "Safety first: builds deploy" and its write-surface matrix in `docs/ai/BUILD_TEST_DEBUG.md`:
   - `powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Invoke-CoopTest.ps1 -Command Contracts -RunId audit-contracts-<yyyyMMdd>-01 -All`
   - `powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Invoke-CoopTest.ps1 -Command CompileOnly -RunId audit-compile-<yyyyMMdd>-01`
   - `scripts/Test-RepositoryHygiene.ps1` (read-only checks; it has an `-AllowDirty` switch)

   The first two write only below `%TEMP%\CoopSpectator\Automation\<RunId>`. Three contract projects are recorded as failing for environment reasons (`CoopAutomationRunner`, `CoopAutomationSpawnSmoke`, `SharedServerModules`); check whether that explanation still holds instead of assuming it.

### 3.3 Never, without a new explicit approval from the owner

- Any other build or packaging: `dotnet build`, `msbuild`, `scripts/CoopDevLoop.ps1`, `scripts/CreateReleasePackage.ps1`, `scripts/CreateTwoPcPreviewPackage.ps1`, `scripts/Claude-BuildAgent.ps1`, `scripts/Install-CoopVerifiedBuild.ps1`.
- Launching Bannerlord, the dedicated server, `Warhost.cmd`, any `.bat` or `.cmd`, or any script that launches them: every `Invoke-CoopTest.ps1` command other than `Contracts` and `CompileOnly`, and the `Start-Coop*.ps1` scripts.
- Any other script under `scripts/` or `Module/`, unless you have read it completely and it is provably read-only.
- Editing, moving or deleting any existing file; any git command that changes the index, history, branches or stashes; any change to game installations, saves, the `Documents` folder, Steam, or environment configuration.
- Sending repository content or personal data to any external service.

If the audit needs something outside this boundary, stop and ask the owner in chat with a concrete plan.

## 4. Orientation — read in this order

The knowledge base is large; several files exceed 100 KB. Read the named sections and search the rest; do not load whole files.

| # | Read | Why |
|---|---|---|
| 1 | `AGENTS.md` (the same rules are in `CLAUDE.md`) | Project rules: approvals, lowest-level research, diagnostics policy, language of documents and of the final chat message |
| 2 | `docs/ai/README.md` from the heading "Purpose" to the end (about lines 3145–3374) | Mental model, evidence taxonomy, task routing, documentation hazards. Lines 1–3144 are a reverse-chronological change log: search it by keyword, newest entries first |
| 3 | `docs/ai/ARCHITECTURE.md` from "System objective" (about line 442) | Roles and authority, communication layers, state ownership, feature defaults. The dated sections above it describe the naval and campaign-map additions |
| 4 | `docs/ai/INVARIANTS_AND_RISKS.md` from "Non-negotiable runtime invariants" (about line 957) | Twenty numbered invariants, known limitations, risk map by subsystem, high-risk files, unsafe anti-patterns, regression matrix. Cite the invariant number when a finding violates one |
| 5 | `docs/ai/RUNTIME_FLOWS.md` from "Runtime state machines" (about line 877) | Flows 1–13 and the scenario routing matrix |
| 6 | `docs/ai/CODE_MAP.md` from "Repository map" (about line 2233) | Where things live: entry points, adapters, network files, Harmony patch map, console commands, tests, search recipes |
| 7 | `docs/ai/BUILD_TEST_DEBUG.md`: "Safety first: builds deploy", "Contract tests", "Runtime logs and artifacts", "Diagnostic flags" | What is safe to run; where logs and flags are |
| 8 | `docs/ai/RELEASE_PACKAGING.md` | Archive layouts and what ships to players |
| 9 | Topic documents as needed: `HOST_CAMPAIGN_BATTLE_PARTICIPATION.md`, `CAMPAIGN_SAVE_RELOAD.md`, `TOURNAMENT_NETWORK_MISSION.md`, `SHARED_SERVER_MODULES.md`, `WAR_SAILS_*.md`, `NAVAL_*.md`, `CAMPAIGN_MAP_*.md` | Per-subsystem contracts |

Documentation is a map, not evidence. The knowledge base itself warns that a patch class existing does not mean the patch is active, and that a newer specification does not mean it is implemented. Source at the baseline outranks every document.

## 5. Measured facts at `82f47a3` (re-measure if your baseline differs)

Measured with `git ls-files` and `git grep -I -c -E` over tracked `*.cs`, excluding `.codex_tmp/`; the pattern counts also exclude `Tests/`. The numbers are orientation aids, not findings.

| Directory | Files | Lines |
|---|---:|---:|
| `Mission/` | 39 | 85,975 |
| `Infrastructure/` | 299 | 83,332 |
| `Patches/` | 58 | 46,948 |
| `Campaign/` | 91 | 34,211 |
| `Tests/` | 119 | 30,614 |
| `UI/` | 63 | 28,355 |
| `DedicatedServer/` | 38 | 11,678 |
| `Network/` | 39 | 9,034 |
| `GameMode/` | 30 | 6,501 |
| `MissionModels/` | 7 | 5,267 |
| `DedicatedHelper/` | 16 | 4,508 |
| `Multiplayer/`, `Commands/`, root | 13 | 4,515 |
| **Total own C#** | **812** | **about 351,000** |

Largest files: `Mission/CoopMissionBehaviors.cs` (47,026 lines), `Patches/BattleMapSpawnHandoffPatch.cs` (26,769), `Mission/CoopMissionNetworkBridge.cs` (19,450), `Campaign/BattleDetector.cs` (14,877), `UI/CoopMissionSelectionView.cs` (7,688), `Infrastructure/ExactCampaignArmyBootstrap.cs` (5,533), `Infrastructure/SiegeAssault/ExactCampaignSiegeAssaultWithDeploymentRuntime.cs` (3,757), `Infrastructure/SiegeAssault/CoopSiegeMachineDeploymentController.cs` (3,430), `Infrastructure/ExactCreateAgentCorridorDiagnostics.cs` (3,280), `Mission/CoopHideoutBossPhaseController.cs` (3,220), `Patches/BattleShellSuppressionPatch.cs` (3,152).

| Pattern in production code | Files | Hits |
|---|---:|---:|
| `catch` blocks | 362 | 2,620 |
| bare `catch` or `catch {` | 149 | 949 |
| Reflection (`AccessTools.`, `BindingFlags.`) | 180 | 1,250 |
| `[HarmonyPatch` attributes | 17 | 39 |
| Manual `.Patch(` or `PatchAll(` calls | 86 | 271 |
| Static collections (`static` `Dictionary<`, `List<`, `HashSet<`, `Queue<`, `ConcurrentDictionary<`) | 115 | 449 |
| `GameNetworkMessage` subclasses | 28 | 74 |
| Message definitions `FromClient` | 16 | 34 |
| Message definitions `FromServer` | 21 | 46 |
| Threads, tasks, `lock` | 85 | 498 |
| File write, delete, move, copy | 39 | 181 |
| Environment-variable reads | 44 | 75 |
| Native interop (`DllImport`, `unsafe`, `Marshal.`) | 12 | 129 |
| Process start | 5 | 25 |
| Sockets | 2 | 26 |
| HTTP | 2 | 11 |
| Console commands (`CommandLineArgumentFunction`) | 6 | 31 |

Other facts:

- Version `0.5.0` in both project files and both `SubModule.xml` files; the knowledge base gives the target as `net472`, x64.
- 28 contract-test projects under `Tests/`, inventory in `Tests/contract-tests.manifest.json`.
- Game-mode classes in `GameMode/` cover the main co-op battle, a TDM-derived mode, siege assault with deployment, hideout day and night, hero creator, campaign-map prototype, tournament, open-sea duel, and a disabled TDM clone. Derive the registered set and its gating from the `AddMultiplayerGameMode` calls in `SubModule.cs` and `DedicatedServer/SubModule.cs`.

## 6. Threat model, intended behaviour, and leads

**Assets to protect**: the host's campaign and save; the stability of a running session; each player's machine and files; credentials (dedicated web-panel admin password, server password, custom-server token, platform identity); campaign information the host has not revealed to guests.

**Actors and situations to consider**

1. A guest who joined the dedicated server, possibly with a modified client: can they crash the server or other clients, take control they should not have, forge or corrupt the result, or read hidden campaign data?
2. Any machine that can reach an open port: the TCP coordination listener, the dedicated UDP port, the web panel.
3. Version skew: players or a server running different builds of the mod, a different game version, or without the War Sails DLC.
4. Ordinary failure: crash, Alt+F4, disconnect or power loss at each phase.
5. Players publishing logs or diagnostic bundles: what personal or secret data do those contain?

Other mods in the same process and local malware are out of scope.

**Intended behaviour — do not report as defects**

- A player may switch sides and control an enemy fighter, enemy heroes included (owner decision, 2026-12-20). Do not propose checks that block it.
- Tournament rewards and elimination follow the hero seat, whoever drives it (owner decision, 2026-12-10).
- The dedicated server is the only mission authority and the campaign host is the only campaign authority.
- Blockade and blockade sally-out are unsupported on purpose. Report them only if they do not fail closed with a useful message.
- Disabled experiments (`TdmClone`, staged siege reinforcements, runtime object registry, broad client battle-shell suppression, invasive late-join hooks) are disabled on purpose. Report them only if their code is still reachable, still patches something, or misleads.

**The owner's standing rule for player-facing errors**: where the code knows the cause, the message must say what the player should do; a catch-all handler must not guess a cause and should point to the log instead. Use this as an audit criterion in workstream N.

**Leads noticed while preparing this task — unverified, treat as starting points**

- L1. `Network/NetworkManager.cs:52` creates `new TcpListener(IPAddress.Any, port)`. Who can connect, is anything authenticated, are line length and rate bounded, and what can an unauthenticated peer trigger?
- L2. `DedicatedHelper/WebPanelAuth.cs` posts the admin password to `"http://" + host + ":" + port`. Can `host` be anything other than loopback? Where is the password stored, and can it reach a log?
- L3. Git tracks eight `TaleWorlds.*.dll` files and three `tmp_*.exe` files in the root, the tool caches `.dotnet_cli/` and `.dotnet-home/`, two `.zip` packages, and 1,130 files under `.codex_tmp/` including decompiled game source — although `.codex_tmp/` is listed in `.gitignore`. No `LICENSE` or third-party notice was found at the root.
- L4. `docs/ai/README.md`, section "Current verified runtime snapshot", still gives assembly version `0.3.2` and a 24-project test inventory; source gives `0.5.0` and 28.
- L5. The supported game version is unresolved: documents mention 1.3.14 and 1.4.8, and a December entry cites decompilation of v1.5.7.
- L6. The change log states that a new message type shifts the mod's message indices ("client and dedicated must ship together"), that a widened field range made old and new builds unable to play tournaments together, and that `ProtocolVersion` 73 broke older tester builds. What does a player actually see on a mismatch?
- L7. `scripts/Install-CoopVerifiedBuild.ps1` copies DLLs only; prefabs and `SubModule.xml` are copied by hand. Can release archives or shipped scripts leave a player with mixed DLL and prefab versions?
- L8. Open items recorded in the change log at the top of `docs/ai/README.md`: search it for `OPEN`, `UNPROVEN`, `NOT fixed`, `Known limits`, `live-unverified`.

## 7. Workstreams

Priority: finish the **P0** workstreams before going deep on P1; do P2 as far as the budget allows. State honestly what was not covered (section 11, coverage ledger).

### A. Campaign integrity and result writeback — P0

Goal: prove or disprove that the host's campaign can be corrupted, duplicated or lost.

- Exactly-once aftermath: trace every path from `battle_result.json` (and the tournament, hideout, lords-hall, naval and auto-battle equivalents) to campaign mutation. Find any path that applies twice, applies partially, or applies a stale or foreign result.
- Identity binding: what ties a result to this campaign, this encounter and this battle index? What happens with a result from another save, from an earlier battle, or from a tampered file?
- Interruption at each phase: host crash or exit, dedicated crash, guest disconnect, save and reload in mid-flow (`docs/ai/CAMPAIGN_SAVE_RELOAD.md`), leaving through the menu. Is the campaign left consistent, and can the player continue?
- Casualties, wounds, hero death and capture, prisoners, loot, experience, gold (the host replays tournament bets — check the replay), party sizes, siege state.
- Save compatibility: does the mod add anything to the save, and does a save still load after the mod is removed or updated?

Where: `Campaign/BattleDetector.cs`, `Campaign/*Adapter*.cs`, the `CoopHost*` types, result contracts and guards in `Infrastructure/`, `AtomicBridgeFileIO`.

### B. Native-sensitive code: patches, reflection, interop, threading — P0

Goal: find the places where a wrong assumption becomes an access violation, a silent no-op, or a hidden corruption.

- Harmony: for every patch, is the target resolved for the supported game version; what happens when it is not found (fail closed, fail open, or crash); can a prefix skip native logic; are exceptions contained; is the patch registered in the product where it is needed and gated as documented?
- Reflection: handling of missing members, caching, version drift, use inside per-tick or per-agent paths.
- Interop, unsafe code, and IL rewriting (`DedicatedHelper/CoopNavalScriptProjection.Il.cs`).
- Threading: what runs off the main thread (TCP layer, timers, tasks), how it reaches game state (`MainThreadDispatcher`), unsynchronized static state, and sends made from synchronized network callbacks — the knowledge base records crashes from that.
- Exception handling: classify the bare `catch` sites. Which ones hide a failed mutation and let the mission continue in a half-applied state? The knowledge base names that as an anti-pattern.

### C. State lifecycle across missions — P0

Goal: verify invariant 8 ("per-mission static state is fully reset") and its neighbours.

- For every static field that holds per-battle, per-mission or per-peer data: which lifecycle event resets it, in which product, and is that event guaranteed on abort, disconnect, failed load, and mode switch (battle, map replica, tournament, naval, hero creator)?
- Consecutive battles in one server process; reconnect and late join; reuse of agent indices (invariant 2).
- Unbounded growth: caches, queues, event subscriptions without unsubscription, retained scene or agent references.

### D. Network protocol and trust boundary — P0

Goal: every message a peer can send is bounded, validated and authorized.

- For each client-to-server message: does the handler check that this peer may do this (host-only actions, ownership of the agent or seat, current phase), validate ranges, and survive duplicates, reordering and replays?
- Compression ranges and field widths: a value outside the declared range is a classic source of native failure. Compare writers, readers and declared ranges.
- Chunked transfers (snapshot, catalog, menus): size limits, memory bounds, decompression limits, timeout and abort paths, retransmission storms.
- Mismatch between peers (mod build, protocol version, game version, DLC, module list): is it detected early, failed closed, and explained to the player together with the fix?
- The TCP line protocol and any other listener (lead L1).
- Information disclosure through the map replica: fog of war, hidden parties, quest state, host gold and inventory.

Where: `Mission/CoopMissionNetworkBridge.cs`, `Network/`, the `*NetworkController*` types in `Mission/`, contracts and codecs in `Infrastructure/`.

### E. Scenario parity — P0

The project rule is that a defect must be checked against every other battle type. Build the scenario matrix (INV-5 in section 8) and use it to hunt asymmetries: a guard, reset or fix present for one scenario and absent for its siblings; a contract validated for field battle and merely assumed for village, siege, hideout or naval. Derive the scenario list from source (`BattleDetector.TryGetUnsupportedCoopMissionReason`, the adapters, the game modes), not from documents. At the time of writing the documents name: field, village, siege assault with deployment, sally out, siege ambush, relief, lords hall, hideout day and night, naval open sea and coastal, tournament, training field, plus host participation as a fighter and the auto-battle window.

### F. Host-side tooling, files, credentials and privacy — P1

- Process launches (`DedicatedHelper/DedicatedHelperLauncher.cs`, `Infrastructure/CoopStockLauncherRelaunch.cs`): argument construction, quoting, secrets on command lines.
- Web-panel login and stored settings (lead L2, `Campaign/CoopDedicatedServerSettingsVM.cs`, `DedicatedHelper/DedicatedServerLaunchSettings.cs`): where passwords and tokens live, in what form, and whether they can reach logs or diagnostic bundles.
- File operations: for every delete, move and recursive copy — is the path constant, configured, or derived from network or user data; can it escape the mod's own directories; is deletion safe across directory junctions (`DedicatedHelper/WindowsDirectoryJunction.cs`, `DedicatedHelper/SharedServerModules.cs`)?
- Scripts that run on players' machines: `Warhost.cmd`, `Module/CoopSpectator/CoopPrepareContentProfile.ps1`, `Module/CoopSpectator/CoopShaderCacheModeSwitch.ps1`. What do they change outside the mod folder, is it reversible, and what happens on failure halfway, with spaces or non-ASCII characters in paths, a redirected `Documents` folder, a non-default Steam library, or a non-Steam installation?
- Logs: personal data (names, addresses, platform ids, local paths) and secrets.

### G. Diagnostics, logging and performance — P1

- Project rule: diagnostics in a hot path are off by default or behind an explicit verbose gate. Find violations: per-tick, per-agent or per-message logging, string building for disabled logs, file I/O on the main thread, reflection or LINQ allocation in ticks.
- Diagnostic and experimental code that ships: `GameMode/MissionBehaviorDiagnostic.cs`, `GameMode/MissionMinimalClientDiagnosticMode.cs`, `GameMode/MissionMinimalServerDiagnosticMode.cs`, `Multiplayer/TestMpLaunchPoC.cs`, `Infrastructure/ExactCreateAgentCorridorDiagnostics.cs`, and the automation harness (`Multiplayer/Automation/`, `COOPSPECTATOR_TEST_AUTOMATION`). Is each one inert unless explicitly enabled?
- Console commands: can an ordinary player in a release build run something that corrupts state or cheats the campaign?

### H. Compatibility and versioning — P1

- Establish the supported game version or versions from project files, module dependencies, the installed game and assembly versions; resolve lead L5.
- War Sails: behaviour when the host, the server or a guest lacks the DLC; the content-preparation pipeline for the dedicated server (the `CoopNaval*` files and `SharedServerModules.cs` in `DedicatedHelper/`): correctness, idempotence, recovery after a failed run, and error messages.
- Module dependencies and load order in both `SubModule.xml` files; the bundled Harmony version and how it coexists with other mods.
- Localization: hard-coded player-facing strings and missing translations.

### I. Build, release and supply chain — P1

- What exactly goes into each release archive (`scripts/CreateReleasePackage.ps1`, `scripts/CreateTwoPcPreviewPackage.ps1`, `docs/ai/RELEASE_PACKAGING.md`): completeness, development leftovers, debug symbols, private data, and redistributed third-party or TaleWorlds files.
- Version consistency across project files, module descriptors, change logs and READMEs.
- Build side effects and their guards; reproducibility; hash verification in install scripts (lead L7).
- Third-party components and their licences.

### J. Repository hygiene, licensing and secrets — P1

- What is tracked that should not be (lead L3), and what legal or size risk it carries if the repository is public. Recommend "stop tracking, keep locally" rather than deletion: `scripts/CreateTwoPcPreviewPackage.ps1:69` copies `artifacts/hotfix-v032-server-harmony/LICENSE-Harmony.txt`, research documents cite text evidence under `artifacts/`, and rewriting history is a separate decision for the owner.
- Secrets and personal data in tracked files and in history: tokens, passwords, platform ids, addresses, e-mail, local user paths, captured campaign files. Never copy a live secret into the report — give path, line and type, and tell the owner at once.
- Line endings and `.gitattributes`.

### K. Architecture and maintainability — P2

This is not a call to refactor. Identify the specific couplings that produce defects: shared statics used by several scenarios, logic duplicated between the client and dedicated `SubModule`, drift between the two projects' source lists (a file compiled into one product and not the other), duplicated constants and protocol numbers, dead code behind disabled flags, and the seams along which the five largest files could be split with the least risk.

### L. Test coverage — P2

Map the 28 contract projects to the risk map in `docs/ai/INVARIANTS_AND_RISKS.md`. Which critical decisions have no automated check? Do tests link production source, or copies that can drift? Name the ten most valuable missing contract tests: pure decision logic that can be extracted without native state.

### M. Documentation truthfulness — P2

Spot-check the statements in `docs/ai/` that agents act on: current snapshot, scenario support, feature defaults (`Infrastructure/ExperimentalFeatures.cs`), build safety, test inventory. List each stale statement with the correct fact and its source location. Do not edit the documents.

### N. Player-facing failure paths — P2

For every refusal, abort and timeout a player can hit: is there a visible message, does it say what to do (the owner's rule in section 6), is it localized, and can the player get stuck — endless loading, a phase that never advances, an input dead end — with no way out?

## 8. Mandatory inventories

These tables make the audit checkable and are the backbone of the P0 workstreams. Build them first, keep them in the scratch directory, and put the final versions in the report appendix. A finding cites the inventory row it came from.

| ID | Inventory | One row per | Minimum columns |
|---|---|---|---|
| INV-1 | Network messages | `GameNetworkMessage` subclass | direction; writer and reader locations; declared ranges and sizes; handler; sender-authority check; phase check; behaviour on invalid input; registered on client, dedicated or both |
| INV-2 | Harmony patches | patched method | target type and method; how it is resolved; prefix, postfix, transpiler or finalizer; whether it can skip the original; registration site; product; gating flag; behaviour if the target is missing; exception policy; target confirmed in the installed game version |
| INV-3 | Per-mission static state | static field holding battle, mission or peer data | owner type; contents; reset site; triggering lifecycle event; products; gaps |
| INV-4 | External side effects | process start, socket, HTTP call, file write, delete or move, junction, registry or environment access | location; origin of the path or endpoint (constant, configuration, user, network); validation; failure behaviour |
| INV-5 | Scenario matrix | supported or rejected scenario | detection; contract validation and fail-closed reason; snapshot specifics; game mode; materialization path; phases; reconnect and late join; completion; writeback; contract tests; latest recorded runtime evidence with its date; known gaps |
| INV-6 | Feature flags and environment variables | flag or variable | default; read site; effect; documented or not; safe in a release build or not |
| INV-7 | Console commands | command | product; gating; what an ordinary player could do with it |

INV-1, INV-2, INV-5, INV-6 and INV-7 must be complete. For INV-3 and INV-4, complete coverage is required in the five high-risk files named in `docs/ai/INVARIANTS_AND_RISKS.md` ("High-risk files and why"), in `Campaign/`, in `Network/` and in `DedicatedHelper/`; elsewhere a documented sample of at least 20% of the matching files per directory is acceptable.

## 9. Evidence rules

1. **Prove it in source.** A finding gives the exact path and line at the baseline and quotes the decisive lines briefly. Trace the whole path: caller, guard, both products. Before reporting, try to refute it: look for the guard that prevents it, check that the file is compiled into the product in question (the dedicated project uses an explicit linked-source list), that the patch is actually registered, and that the feature flag is on by default.
2. **Engine behaviour is proven by decompilation**, not by memory of the Bannerlord API. Decompile the assembly from the installed game or server with `ilspycmd`, record the file's version and SHA-256, and cite type and method. The copies under `.codex_tmp/decompiled_*` are of unknown version: use them for navigation only, unless you confirm that they match.
3. **Use the project's evidence labels**: Source-verified, Build-verified, Test-verified, Runtime-verified, Regression-verified, Planned, Historical, Unknown (defined in `docs/ai/README.md`, "Evidence taxonomy"). A static audit mostly produces Source-verified claims; say so.
4. **Separate findings from hypotheses.** If a claim needs a live run to settle, it is a hypothesis: record the exact experiment (scenario, roles, steps, what to look for in which log) so the owner can run it. Hypotheses get their own section and are not counted as findings.
5. **Check against what is already known.** Before filing, search `docs/ai/INVARIANTS_AND_RISKS.md` ("Known current limitations and unverified areas") and the change log at the top of `docs/ai/README.md`. A known item is not a new finding; list it in the known-issues table with its current status: still present, fixed, or worse than documented.
6. **Every finding names the affected roles and scenarios.** Roles: campaign host, dedicated server, guest. Scenarios: rows of INV-5. "All" is acceptable only if you checked.
7. **Sub-agents are for breadth, not for conclusions.** You may fan inventories and searches out to sub-agents, but re-open the cited code yourself for every Critical and High finding before it enters the report.

## 10. Severity and confidence

| Severity | Meaning |
|---|---|
| S0 Critical | Corrupts, duplicates or loses campaign state or a save; destroys or overwrites files outside the mod's own directories; exposes a credential or token; lets a remote peer execute code or write files on another machine |
| S1 High | Crash, hang or permanent soft-lock of host, server or guest in a supported scenario; a desynchronization that changes the battle outcome; an unauthenticated remote party can disrupt a session; hidden campaign data leaks to guests; a legal or licensing problem that blocks publishing |
| S2 Medium | Recoverable failure; wrong visuals or UI with gameplay impact; a leak or slowdown that builds over consecutive battles; a failure with no usable message for the player |
| S3 Low | Cosmetic defects, maintainability, stale documentation, hygiene |

Confidence: **Confirmed** (complete source trace, plus a test, decompilation or log where engine behaviour is involved), **Probable** (complete trace with one stated external assumption), **Hypothesis** (not a finding; see rule 4 in section 9).

Likelihood: Always, Common, Rare, or Adversarial only. Report severity and likelihood separately instead of blending them.

## 11. Deliverable

One report in English at `docs/FULL_MOD_AUDIT_REPORT_<YYYY-MM-DD>.md`, structured so that an agent can jump straight to what it needs:

1. **Header**: baseline SHA and branch; game and server versions with assembly hashes; dates; commands executed and their results; what was not executed.
2. **Executive summary**, at most one page: overall state, the five most serious problems, and release readiness in one sentence per area.
3. **Findings register**: one table row per finding — ID, severity, confidence, likelihood, workstream, title, location, roles, scenarios — sorted by severity.
4. **Finding cards**, one per finding, with these fields in this order:
   - `ID` in the form `AUD-<workstream letter>-<number>` (stable), title, severity, confidence, likelihood
   - Location: `path:line` at the baseline, all relevant sites
   - What is wrong, in two to five sentences
   - Evidence: quoted lines, decompiled signature, test or log reference; evidence label
   - Failure scenario: concrete trigger, then the observable wrong result
   - Affected roles and scenarios; violated invariant number, if any
   - Direction of the fix (no patch), effort (S, M or L), what the fix could break, and how to verify it
5. **Remediation plan**: the ten changes with the best risk reduction for the effort, in order, with the dependencies between them.
6. **Known-issues status table** (rule 5 in section 9).
7. **Hypotheses and experiments** (rule 4 in section 9), marking those that need a two-machine run.
8. **Coverage ledger**: per workstream — status (complete, partial, not started), what was examined (files, and line ranges for the large files), method, and what remains unexamined and why.
9. **Appendix**: inventories INV-1 to INV-7.

Finish with a chat message to the owner that follows `AGENTS.md` and `CLAUDE.md` (Ukrainian, English terms explained in brackets, the closing `Навчальний блок`): the top findings in plain language, the coverage reached, and the decisions the owner now has to make.

## 12. Done means

- [ ] Baseline SHA recorded; every location resolves at that SHA.
- [ ] INV-1, INV-2, INV-5, INV-6 and INV-7 complete; INV-3 and INV-4 complete for the mandatory areas and sampled elsewhere, with the sample stated.
- [ ] All P0 workstreams (A to E) complete, or the uncovered remainder listed precisely in the coverage ledger.
- [ ] The five high-risk files were examined region by region for the checks in B, C and D; the ledger lists the line ranges read.
- [ ] Every Critical and High finding carries a failure scenario, roles, scenarios and an evidence label, and survived the refutation step in rule 1 of section 9.
- [ ] No finding rests on a document, on a decompiled copy of unknown version, or on memory of the API alone.
- [ ] Known issues are separated from new findings, and hypotheses from both.
- [ ] The intended behaviours in section 6 are not reported as defects.
- [ ] No secret appears in the report.
- [ ] The report states which commands ran and their results, and confirms with `git status` before and after that nothing outside section 3.2 changed.
- [ ] A workstream with zero findings shows in the ledger what was examined to reach zero.

## 13. Suggested order of work

1. Orientation (section 4); record the baseline; find the installed game and server paths and versions (`docs/ai/BUILD_TEST_DEBUG.md` gives the default Steam locations — verify them).
2. Build the inventories (section 8). They are mechanical, can be done in parallel, and reveal most asymmetries by themselves.
3. Deep dives A to E, then F to J, then K to N.
4. Run the pre-approved validation commands; mine the compile log for warnings as extra leads.
5. Refutation pass over the Critical and High findings; deduplicate; write the report; send the final chat message.

Working notes: the context of a long audit will be compacted, so write inventories and confirmed findings to `work/audit-<YYYY-MM-DD>/` as you go and resume from those files.

Tell the owner in chat at once, without waiting for the final report, if you confirm an S0 finding or find a live secret. Ask before proceeding if something needs an action outside section 3, or if the baseline can no longer be pinned.

## Appendix — earlier partial audits (historical context)

No whole-mod audit was found. Earlier focused ones: `docs/HOSTED_BATTLE_RUNTIME_ARCHITECTURE_AUDIT_2026-04-26.md`, `docs/RECONNECT_AND_DEDICATED_CRASH_AUDIT_2026-05-10.md`, `docs/BATTLE_EXACT_VISUAL_MANNEQUIN_AUDIT_2026-05-11.md`, `BATTLE_DATA_NETWORK_ARCHITECTURE_AUDIT_2026-05-03.md`, `ARCHITECTURE_AUDIT_EXACT_TRANSFER_REMOTE_MOUNTED_HERO_2026-05-01.md`, `CAMPAIGN_TO_MP_1_TO_1_TRANSFER_AUDIT_2026-03-19.md`, `SNAPSHOT_CHARACTER_RESOLUTION_AUDIT_2026-03-18.md`, `docs/ai/BATTLE_TEST_AUTOMATION_AUDIT.md`, and the naval audits under `artifacts/verification/coastal-crew-transform-20261109/`. They predate large parts of the current code: use them to understand why things are built the way they are, not as current findings.
