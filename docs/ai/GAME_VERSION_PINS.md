# Game version pins and how to port them after a game update

Read this when Steam has updated Bannerlord, War Sails or the Dedicated Server and the mod refuses
to start a server, loses its waves, or logs `not applied` / `another build`.

Current pins: **game v1.5.8** (client and dedicated server files dated 2026-12-31). Ported from
v1.5.7 on 2026-12-31 (build `ws46`). The mod supports exactly one game version at a time.

## Symptom that starts a port

Host presses "start server" and gets
`Cannot prepare shared campaign modules. Unsupported official naval script source: ...\NavalDLC.dll`.
Since ws46 the text also says which game version this build is made for. Nothing is launched, no
file of the game is changed. Old binaries are not kept by Steam, so every comparison below uses the
baselines saved in the repository.

## The pins

| # | File | What is pinned | Checked against | Failure when stale |
|---|------|----------------|-----------------|--------------------|
| 1 | `DedicatedHelper/CoopNavalScriptProjection.cs` | `OfficialHash` (game `Modules/NavalDLC/bin/Win64_Shipping_Client/NavalDLC.dll`), `EngineHash` (server `bin/Win64_Shipping_Server/TaleWorlds.Engine.dll`), `PackedHash` (`nested_prefabs_packed.xml`) | file SHA-256 | server does not start (message above) |
| 2 | `DedicatedHelper/CoopNavalScriptProjection.Il.cs` | IL shape of 30 methods of `NavalDLC.dll` (offsets `0x7..0x16`, `0xbc1..0xbd1`, `0xc8..0xf0`, `0x59..0x81`, `0x6..0x26`, `0x4d..0x7c`, last offsets `0x9b2`, `0x1a9`, `0x29`, call inventories) | the rewrite throws `Unexpected ... shape` | server does not start |
| 3 | `DedicatedHelper/CoopNavalAuthoredGeometry.cs`, `DedicatedHelper/CoopNavalOarGeometry.Records.cs` | 24 mesh metadata records: package file, name, length, SHA-256, bounds offsets | `Missing authored geometry metadata` / `Unsupported authored ... metadata` | server does not start |
| 4 | `DedicatedServer/CoopServerSeaWaves.cs` | `KnownLibrarySha256` of server `Rgl.dll` + 23 struct offsets of `rglWater_renderer` / `rglScene` | hash, then export names | no waves on the server: ships float on a flat sea (logged once, battle still runs) |
| 5 | `DedicatedServer/CoopNativeFootIkGuard.cs` | server `Game.dll`: bytes at RVA `0xd2248` and `0xd2254`, constants -30.0 / -20.0 and their RVAs | exact bytes | guard not applied: the stock stack overrun in the foot sampler can crash the server in sea battles |
| 6 | `Mission/CoopClientSeaClock.cs` | client `TaleWorlds.Native.dll`: `KnownLibrarySha256`, 24 bytes at `StepCodeRva`, `OriginalDisplacement`, `TimerTableRva` | hash, bytes, then the timer table against `MBCommon.GetTotalMissionTime()` | a player who is not the host sees ships out of step with the waves (told once on screen) |

Pins 4 to 6 fail closed: the game is left untouched. Pins 1 to 3 stop the server start.

### Values for v1.5.8

- `NavalDLC.dll` `1C21BF8BB6330BD730BE0B06DED79E3085B702E79023E78FAF091C722D860BFB`
- server `TaleWorlds.Engine.dll` `223CCAEE44996684F16F650B49EF7247C4A59377F557A6065C88294B14EDE737`
- `nested_prefabs_packed.xml` `AF57EB40173599434D7B1E49A33987DE94ACFF8E372E96B4D4AECDA8F274A309` (same as v1.5.7)
- server `Rgl.dll` `C7D28D53B025ECC0239201E554F1A9686EC33DFD5938065A168D57311D003492`; all 23 offsets equal to v1.5.7
- server `Game.dll` `B19382955D5110422669739D0EC277B29B814CFEAC00B460B8DD345198A35C44` (not pinned by hash): function
  `0xd2200` unchanged in place, `mulss xmm0,[rip+..]` at `0xd2254` is now `F3 0F 59 05 30 E4 0B 00`,
  -30.0 at RVA `0x19068c`, -20.0 at `0x190684` (both 0x10 lower than in v1.5.7), patched byte `0x30 -> 0x28`
- client `TaleWorlds.Native.dll` `8B7F22407FA3456BA11F5C5208792D953E10E88E83FBF1A9369A87FBDD96956E`: wave step function
  `0x1be180..0x1be4b6`, step code at `0x1BE1CC` (0x3E0 higher than v1.5.7), `lea rbp,[rip+0xBEDC1E]`, timer table
  still at `0xDABDF8`; `rbp` is read only at `0x1be1dd` and `0x1be483` inside that function

### What v1.5.8 changed (1.5.7 -> 1.5.8), for judging later reports

- `NavalDLC.dll`: `NavalPhysics.UpdateShipPhysics` (inertia floor 0.1, angular velocity limit 4 pi through the new engine
  call `GameEntityPhysicsExtensions.SetAngularVelocityLimit`), `ShipFloatsamManager.OnShipRamming`, raid defence AI
  (`TacticNavalRaidDefense`, `TeamAINavalRaidDefenderComponent`, new `BehaviorNavalRaidSkirmishLine` /
  `BehaviorNavalRaidScreenedSkirmish`), wages and construction models, storyline quest 5. None of the 30 rewritten
  methods changed.
- `NavalDLC.View.dll`: map ship sailing sound only. `NavalDLC.GauntletUI.dll`, `NavalDLC.ViewModelCollection.dll`: build paths only.
- War Sails packages: 21 of the 24 pinned mesh records moved to another `meshes_shared_N.tpac`; their bytes are identical.
- `TaleWorlds.MountAndBlade.dll`: `ActionIndexCache.Index` is now computed from a private `_indexPlusOne` (so the default
  value is `act_none`); `Module` shows a message box and aborts when a mod's submodule throws while loading;
  `HumanAIComponent` formation catch-up; skirmish behaviours set an arrangement order; `MissionBattleSchedulerClientComponent.QuitMission`.
- `SandBox.dll`: `DisguiseMissionLogic` only. `TaleWorlds.MountAndBlade.View.dll`: `ThumbnailCacheManager` got a lock.
- Not compared (no v1.5.7 baseline survived): `TaleWorlds.Core`, `CampaignSystem`, `Engine`, `Library`, `GauntletUI`,
  `ViewModelCollection`, `StoryMode`, `Multiplayer`. Both mod projects compile against v1.5.8 and every string-named
  reflection target the mod uses still exists by name.

## Porting procedure

Tools: Python with `pefile` and `capstone`; `ilspycmd`; the scripts in `scripts/game-update/`. All steps read files only.

1. **Confirm it is an update.** Compare file dates under the game and server `bin` folders and hash the six files above.
2. **Pin 4 (server waves).** For each listing in `scripts/game-update/baseline-<old>/rgl_*.txt` run
   `python scripts/game-update/natdis.py "<server>/bin/Win64_Shipping_Server/Rgl.dll" "<export name>"` and compare the
   instruction streams with `norm()` from `natdis.py` (it hides addresses). If the constructor
   `??0rglWater_renderer@@QEAA@PEAVrglScene@@_N@Z`, `start_water_renderer_cpu_simulation`,
   `update_cpu_simulation_params` and `create_render_resources` are identical, only the hash changes. If not, re-derive
   every offset from the new listings (the class comment in `CoopServerSeaWaves.cs` says what each one is).
   Leaf exports (`get_water_renderer`, `set_time`, `get_module_manager`) have no usable `.pdata` bounds: disassemble a
   fixed byte range. `set_time` must still store the clock at `[rcx+0x620]`.
3. **Pin 5 (foot guard).** `natdis.py "<server>/bin/Win64_Shipping_Server/Game.dll" 0xd2200`; if the function moved,
   search for `F3 0F 10 81 F8 25 00 00` (load of quality at `+0x25F8`) followed by `F3 0F 59 05`. Read the float the
   `mulss` targets (must be -30.0) and the float 8 bytes below it (must be -20.0); the patched displacement byte is the
   original minus 8. Update `LoadQualityRva`, `MultiplyRva`, `ThirtyRva`, `TwentyRva`, both displacement bytes and the
   `Multiply` byte array.
4. **Pin 6 (client wave clock).** Search the client `TaleWorlds.Native.dll` for
   `48 63 83 64 60 00 00 48 8D 2D ?? ?? ?? ?? 0F 57 C9 F3 48 0F 2A 4C C5 00`. Exactly one hit is expected.
   `StepCodeRva` = hit, `DisplacementRva` = hit + 10, `AfterLoadRva` = hit + 14, `OriginalDisplacement` = the four
   wildcard bytes, `TimerTableRva` = `AfterLoadRva + OriginalDisplacement`. Disassemble the whole function and confirm
   `rbp` is used only by the two `cvtsi2ss xmm1,[rbp+rax*8]` reads (plus `push`/`pop`).
5. **Pin 3 (mesh records).** `python scripts/game-update/tpacfind.py "<game>/Modules/NavalDLC/AssetPackages" <repo>`
   prints `same`, `MOVED old -> new` or `CHANGED` for each of the 24 records. `MOVED` needs only the package name.
   `CHANGED` means the mesh itself changed: decode the record again before trusting any offset.
6. **Pins 1 and 2 (server scripts).** Update the two hashes. Keep the former pair in `PreviousOfficialHash` /
   `PreviousEngineHash`: `ValidateInventory` accepts a current-format image made from the previous pair as owned (the
   file must still match the hash in its own receipt) and `PrepareCore` then replaces it and keeps a backup under
   `<server>/CoopSpectator.SharedModuleBackups`. Without that the first start after an update fails with
   `Modified current private naval scripts are preserved`. Then build the client project and call the private
   `CoopNavalScriptProjection.Build(gameRoot, serverRoot)` by reflection from Windows PowerShell 5.1 with an
   `AssemblyResolve` handler over the game `bin` folders (it only reads). It runs every shape check of pin 2.
   Decompile the result with `ilspycmd -il` and compare with the official library using `scripts/game-update/ilcmp.py`:
   the rewrite must have changed exactly the methods listed in `Rewrite()`.
   The dedicated build cannot run this in PowerShell 5.1 (its Harmony is a .NET 6 assembly); the server runs it itself.
7. **Managed API drift.** Build both projects (`docs/ai/BUILD_TEST_DEBUG.md`). Compile errors show removed members.
   String-named targets (`AccessTools`, `GetMethod("...")`, `Type.GetType("...")`) are not seen by the compiler:
   list them and check each name against the new assemblies. Decompile `TaleWorlds.MountAndBlade.dll`, `SandBox.dll`,
   `TaleWorlds.MountAndBlade.View.dll` and the four `NavalDLC*.dll` and diff against the previous decompile after
   normalising `[CD]:\\BuildAgent` and line endings.
8. **Baselines for the next time.** Save new listings to `scripts/game-update/baseline-<new>/` and update the values above.
9. Contract tests, the four `scripts/Test-Naval*.ps1` / `Test-CanonicalNavalWater.ps1` checks and
   `scripts/Test-NavalGuestTypeScan.ps1` (a new reference between the game's libraries can make the multiplayer login of
   a joining player hang, see RULE (ws47) in `HOST_CAMPAIGN_BATTLE_PARTICIPATION.md`), install, new second-PC archive.
   Host, server and every guest must be on the same game version and the same mod build.

## Not verified by any of the above

Whether the rewritten scripts, the wave clock and the foot guard behave correctly at run time on the new version is
only shown by a live sea battle: look for `CoopNativeFootIkGuard: applied`, `CoopClientSeaClock: the wave step reads
the mod's clock` (guest log) and the absence of `another build` in the server log.
