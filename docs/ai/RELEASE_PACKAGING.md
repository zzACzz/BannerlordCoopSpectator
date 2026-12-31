# Release Packaging Standard

## Current b34 two-PC test baseline (2026-10-31)

The user authorized a source checkpoint/push and a fresh local test archive after
accepting b34 water and map rendering. Fresh archive target:
`dist/previews/Warhost_MapReplica_TwoPC_b34_20261031_r2.zip`.
Earlier archives remain immutable. This authorization supersedes the previous
archive-creation hold; no archive upload, release or tag is requested.

Reuse exact successful isolated runs `naval-b34` and `naval-c26` through
`CreateTwoPcPreviewPackage.ps1`; do not rebuild or deploy merely to package.
Client SHA256:B94F4F4488E2ECEC9FFFA2C5F7C92DA018120A79E1B8B1476F64A583656F114B.
Dedicated SHA256:5BA1F212316D90CADA1CAA1991CDE36B734626E5582FF978D399D621F7C2EE13.
Both builds, all27 contract projects and all18 focused compiled checks passed
for that candidate. Package creation rechecks output hashes, default flags,
copied payloads and every ZIP entry. Record the final ZIP hash at delivery;
MANIFEST.json records the source checkpoint and exact payload identities.

Local acceptance covers initial/post-village/post-reload Naval water, hero and
Training Field appearance, and background recovery. A separate base-game b34
siege on empire_town_d completed with2000 initial foot agents, native
reinforcements, final campaign writeback and map return. This was one peer,
attacker-side, not the tester's two-client khuzait_city_b defender reproduction.
Two-PC acceptance and that freeze diagnosis remain open. Preserve background
map updates; retain normal trace-off launchers and exclude private evidence,
PDBs, heavy game resources, machine-local links and abandoned tooltip assets.
See docs/TWO_PC_PREVIEW_TEST_EN.md for installation and matching content profiles.

Earlier package status below is historical and does not override this baseline.

CURRENT WATER ISSUE: b26 preview below is immutable DEVELOPMENT only; r93 reports
black water in MP after connected reload, campaign normal. See adjacent preview
KNOWN_ISSUES notice and NAVAL_WATER_RELOAD_2026-10-30.md. It is not the final
accepted two-PC candidate. No b27 correction/archive exists.

Verified development preview2026-10-30: Warhost_MapReplica_TwoPC_b26_20261030_preview.zip,
11606667bytes, SHA2568011361A85B28946FFDD9D0016341DC6BE83DDBF1393895180F10F88BBC8EF77.
Created from isolated naval-b26/all27 naval-c19; both compiled default checks pass,
50 payload files+manifest, every ZIP entry hash verified. Normal trace-off BAT,
no private diagnostics/PDB/abandoned tooltip/heavy resources. Naval field and base
night-hideout/map return are user-accepted; sustained/reload/remaining scenarios
and two-PC acceptance remain open. This is a development test artifact, not a
public release. Read r93/PACKAGE.md and docs/TWO_PC_PREVIEW_TEST_EN.md.

## Shared base-module source candidate (2026-10-29)

New source no longer embeds SandBox/SandBoxCore resource subsets in any host
layout. The campaign launcher creates validated machine-local directory links
before dedicated startup; no link is archived. Keep private dedicated binaries
and XML payloads. See SHARED_SERVER_MODULES.md for migration, rollback and native
acceptance gates. Existing b299 ZIP below is immutable and predates this change;
do not describe it as a shared-module build. No replacement archive is produced.

## Default-on map replica testing preview (2026-10-28)

User requested automatic replica startup by default and a package for remote testers.
Verified artifact: `dist/previews/Warhost_MapReplica_TwoPC_b299_20261028.zip`,
11,566,650 bytes, SHA256
`E672ADB1393F8F8B832F047EE2EFA51C7114895CB7F0CBDFA58E763F8DF3F4FD`.
Sources cmp-b299 (both isolated builds) and cmp-c202 (all26 projects); eight
compiled client checks and five fresh-process defaults cases on the dedicated
binary pass. Manifest records source checkpoint plus dirty snapshot, build/test
IDs, tested Native v1.4.8 and default-on capabilities. Ten defaults cases across
both binaries are retained in Verification/replica-defaults.txt. All50 ZIP entries
enumerated;49 payload entries length/hash-verified, plus MANIFEST.json.

Package layout remains Client (both game installations) / Host (host dedicated
module only). Includes English current instructions and Harmony license; excludes
the abandoned CoopCampaignLootTooltip.xml experiment and PDB/debug/private files.
It contains no saves, networking credentials or machine configuration. No upload,
tag, public release or Git commit is implied. Metadata remains0.3.2; preview name
and file hashes identify it. Two-PC acceptance remains for the user/testers.

Map replica, owned automatic mission transitions and functional siege-flight
capture now default ON in the compiled mod, not via the BAT. Each previous
environment gate supports explicit0 opt-out. Diagnostics/test automation and
portrait-pose observer remain default OFF. Existing exact native call-site and
process/campaign ownership guards are retained. No separate console map command
is needed for a campaign-launched server. Standalone servers are not adopted.
This overrides historical default-off map guidance below.

## Two-PC development preview exception (2026-10-17)

For a user-requested local test archive, `scripts/CreateTwoPcPreviewPackage.ps1`
accepts explicit successful isolated build and full-contract run roots plus a
fresh package name. It writes only `dist/previews/<name>` and its ZIP, refuses
existing destinations, and does not build, deploy, publish or touch public release
assets. The archive separates Client (both PCs) and Host (dedicated module only).
Source assets exclude stale module bin directories; binaries/dependencies come
from the exact isolated output, with the existing standard multiplayer runtime
copies from the installed game/server. Client ModuleData is mirrored to the host.
Build output hashes, matching descriptors, copied files and ZIP entry hashes are
checked. A manifest, build/test evidence, Harmony license and the English manual
test instructions are included. This is not a clean public release: metadata may
remain v0.3.2, so the preview name and hashes identify it. No speculative diagnosis
may be advertised as a confirmed fix. Document current rollout gates explicitly;
the b299 map defaults above supersede the old opt-in map preview behavior.

Verified preview: `dist/previews/BannerlordCoop_TwoPC_b124_20261017_r4.zip`,
11,338,876 bytes, SHA256
`FDD6A4B27C5C9283E31DC222F9F98E43D937C947000D4E5E0390F1131164ECAB`.
Sources: portrait-render-b124-20261017 (both isolated builds) and
portrait-render-c119-20261017 (all26 contracts). All47 ZIP entries were enumerated;
46 payload entries were length/hash verified against the staging manifest, with
MANIFEST.json as the remaining entry. No installation or publication occurred.
Earlier attempts are NOT delivery artifacts: initial staging stopped at a
PowerShell reserved variable; r2 ZIP failed slash-normalized entry verification;
r3 stopped before ZIP creation because Compression assembly loading was missing.
The corrected r4 writes forward-slash entry names explicitly and passed validation.

This document is the source of truth for creating release archives for
Coop Warhost (formerly BannerlordCoopCampaign). It covers local artifact creation and validation only.
Publishing, tagging, committing, pushing, or uploading artifacts always requires
separate explicit user approval.

## Version and document sources

- Read the release version from `Module/CoopSpectator/SubModule.xml`.
- The dedicated module version in
  `Module/CoopSpectatorDedicated/SubModule.xml` must match it.
- Release documents must already exist under `dist/releases/<version>`:
  - `CHANGELOG_<version>_EN.md`
  - `CHANGELOG_<version>_UA.md`
  - `README_<version>_EN.md`
  - `README_<version>_UA.md`
- Local release documents are authoritative. If an uploaded asset is edited
  manually, synchronize the local file before recreating archives.

## Third-party notice (RULE, 2026-12-31)

Every archive that holds `0Harmony.dll` must hold its MIT license text. The
source files are `Module/CoopSpectator/THIRD_PARTY_NOTICES.md` and
`Module/CoopSpectatorDedicated/THIRD_PARTY_NOTICES.md` (Harmony 2.4.2, Andreas
Pardeike; text copied from the `Lib.Harmony` 2.4.2 package). The script copies
whole module folders, so the file reaches all four module archives by itself.
The README of each release has a "Third-Party Software" section. When the
`Lib.Harmony` version in the two `.csproj` files changes, update both notice
files. v0.5.0 and earlier shipped Harmony without any notice.

## Bundled game libraries must match the game version (RULE, 2026-12-31)

The module folders bundle copies of the game's own libraries:
`SandBox.dll` and `TaleWorlds.CampaignSystem.dll` (dedicated module, both `bin`
folders) and `TaleWorlds.MountAndBlade.Multiplayer.dll` (client module; the
host archive takes its copy from the dedicated server).

`scripts/Install-CoopVerifiedBuild.ps1` replaces ONLY the five
`CoopSpectator.dll` copies. After a game update the bundled libraries in
`Module/*/bin` and in the installed game and server therefore stay at the old
game version, and `-SkipBuild` packages exactly those. Found on 2026-12-31: the
game was v1.5.8, the bundled copies were dated 2026-11-12, and every live run
on v1.5.8 until then had used the old copies.

Before `-SkipBuild` packaging, compare and refresh them:

- `Module/CoopSpectatorDedicated/bin/Win64_Shipping_Server/SandBox.dll` and
  `TaleWorlds.CampaignSystem.dll` from the dedicated build output (the target
  `StageDedicatedSandBoxSceneScriptRuntime` copies them from the game);
- `Module/CoopSpectator/bin/Win64_Shipping_Client/TaleWorlds.MountAndBlade.Multiplayer.dll`
  from `Modules/Multiplayer/bin/Win64_Shipping_Client` of the game.

Then bring the installed game and server in line with the archives, so the
pre-release test runs what the release ships.

## v0.6.0 release assets (2026-12-31)

Published on GitHub on the user's word the same day: tag `v0.6.0` on branch
`feature/war-sails-remaining-battles`, release "Coop Warhost v0.6.0" with the
same six assets as v0.5.0 (two archives, four documents) and the English
changelog as its text. `main` was not moved. The Nexus uploads are the user's.

Built from `work/claude-build/v060` (client `D7633B88`, dedicated `F41755C3`),
suite 26 of 29 (the three environment failures), five check scripts pass.
Game v1.5.8 build 128017; bundled game libraries refreshed to it.

| Asset under `dist/releases/v0.6.0/` | Files | SHA-256 |
| --- | --- | --- |
| `CoopWarhost_v0.6.0_Client.zip` | 34 | `A8D50117B3392704666582F46059A0161520721F579EBD5AE8753BCF4FF03134` |
| `CoopWarhost_v0.6.0_Host.zip` | 17 | `43E808B4D4A93B9A4A08EBC2575CBC57B812BC5964895156A0F092CCBB609A50` |
| `Nexus/CoopWarhost_v0.6.0_Client.zip` | 35 | `AC80A443BFEEE03DD774D6BEF661C3A73BAA4703777FF43E806804671FEA9830` |
| `Nexus/CoopWarhost_v0.6.0_HostLite.zip` | 21 | `E3DBFCBF89021B19C5348FA3B51866EC5560889549AC071285A56555EEB976FD` |
| `Nexus/CoopWarhost_v0.6.0_Launcher.zip` | 1 | `FB7F41B4CEACDB0C43AA4ABFAEDA487BE72214575F0104DE0D682A2D2B25C331` |

The three Nexus archives were rebuilt once more the same day after the user
added two items to the changelog (crew morale, tournament battles); the table
holds the final hashes (the client and HostLite hashes changed, the launcher
archive came out identical).

Checked independently of the script: versions v0.6.0 in both descriptors, the
notice in all four module archives, no script or `.pdb` file in the Nexus
client and HostLite, Nexus entries identical to the GitHub ones.

State on Nexus Mods at that moment: a TEST client archive (v0.5.0 inside, no
notice) is public as "V0.6.0 Client" and must be replaced by the release one;
the launcher file is uploaded, quarantined, and a review was requested by
e-mail. Its `Warhost.cmd` is byte-identical to the one in the release launcher
archive, so the launcher is NOT uploaded again.

NOT verified in a battle with these exact files when published: the refreshed
game libraries on the server, the Nexus launcher, the ws48 sea-battle changes.
The user chose to publish without that run.

## Preferred commands

Build once and create both GitHub and Nexus assets:

```powershell
pwsh ./scripts/CreateReleasePackage.ps1 -ReleaseAssetsOnly
```

Reuse already built module files and create both asset sets:

```powershell
pwsh ./scripts/CreateReleasePackage.ps1 -SkipBuild -ReleaseAssetsOnly
```

Create only one asset set when needed:

```powershell
pwsh ./scripts/CreateReleasePackage.ps1 -SkipBuild -GitHubAssetsOnly
pwsh ./scripts/CreateReleasePackage.ps1 -SkipBuild -NexusAssetsOnly
```

`NexusAssetsOnly` requires the matching GitHub client and host archives to
already exist because the Nexus payload is derived and verified against them.

## Artifact matrix

### GitHub client

Path:

```text
dist/releases/<version>/CoopWarhost_<version>_Client.zip
```

Root entries:

```text
Modules/CoopSpectator/...
Warhost.cmd
```

`Warhost.cmd` is the only supported start since v0.5.0 (it replaced
`run_mp_with_mod_from_game_root.bat` in the GitHub client archive on 2026-12-11).
It needs `CoopPrepareContentProfile.ps1` and `CoopShaderCacheModeSwitch.ps1`
from the module folder.

The module includes `CoopShaderCacheModeSwitch.ps1`. Standalone README and
CHANGELOG files remain separate GitHub release assets.

### GitHub host

Path:

```text
dist/releases/<version>/CoopWarhost_<version>_Host.zip
```

Root entries:

```text
Modules/CoopSpectatorDedicated/...
```

### Nexus client

Path:

```text
dist/releases/<version>/Nexus/CoopWarhost_<version>_Client.zip
```

Root entries:

```text
Modules/CoopSpectator/...
CHANGELOG_<version>_EN.md
CHANGELOG_<version>_UA.md
README_<version>_EN.md
README_<version>_UA.md
```

The Nexus client archive must not contain any script file (the GitHub client
archive keeps all three of these):

```text
Warhost.cmd
Modules/CoopSpectator/CoopPrepareContentProfile.ps1
Modules/CoopSpectator/CoopShaderCacheModeSwitch.ps1
```

### Nexus launcher

Path:

```text
dist/releases/<version>/Nexus/CoopWarhost_<version>_Launcher.zip
```

One entry: `Warhost.cmd`, source `Nexus/Warhost.cmd` (NOT the `Warhost.cmd` of
the repository root). It is uploaded to the mod page as a separate file.

DECISION (2026-12-31, the user): this layout is for Nexus Mods only; GitHub
releases stay as they are, with `Warhost.cmd` and both `.ps1` helpers.

RULE (2026-12-31, evidence below): Nexus Mods quarantines EVERY upload that
holds a script file (`.bat`, `.cmd`, `.ps1`), whatever the file does, until a
moderator releases it by hand. No automatic check can be passed with a launcher
inside. So:

- the client and HostLite archives hold only XML, DLL and `.md` files and pass
  on their own;
- the launcher is its own upload; it is quarantined at once and needs ONE
  request for a manual review (support@nexusmods.com or a site moderator, with a
  link to the mod page; do not delete the quarantined file while waiting). A new
  review is needed only when `Nexus/Warhost.cmd` itself changes;
- until it is released, the mod description points to the launcher in the GitHub
  release.

Evidence, read from the mod page on 2026-12-31. Each file has a status icon:
green "Safe to use" (automatic), blue "Manually verified" (a moderator), red
"File under quarantine".

| Contents | Uploads | Status |
| --- | --- | --- |
| XML + DLL (+ `.md`) only (6 read from their file lists; the four V0.1.2 uploads show no file list) | 10 | green, all 10 |
| with a `.bat` (V0.1.3, V0.2.1, V0.3.2 Client; `CoopMPRun.bat` alone) | 4 | blue, all 4: released by a moderator |
| with a `.bat`, `.cmd` or `.ps1`, not reviewed (two `.bat` alone, V0.3.0 Client with a `.ps1`, V0.5.0 Client, V0.6.0 Client) | 5 | red, all 5 |

No upload with a script file ever passed automatically (0 of 9).

CORRECTION: an earlier version of this section said "a plain `.bat` that only
starts the game passes" and blamed the word PowerShell. That was wrong: those
uploads carry the blue icon, a moderator released them. The proof was the upload
of 2026-12-31 (`CoopWarhost V0.6.0 Client`: 27 XML, 3 DLL and the PowerShell-free
`Warhost.cmd`): VirusTotal showed 0 of 61 engines, no Sigma rule and no
PowerShell process, and Nexus still quarantined it.

What the PowerShell-free launcher is still for: the GitHub `Warhost.cmd` needs
two `.ps1` helpers INSIDE `Modules/CoopSpectator`, which put the whole client
archive into quarantine. `Nexus/Warhost.cmd` needs no helper file, so the client
archive can be clean and only one small file waits for a moderator. Its
VirusTotal behaviour report is also clean (the GitHub layout shows one HIGH and
five MEDIUM Sigma rules, all about PowerShell), which helps the manual review.
`CreateReleasePackage.ps1` and `CoopBattleStartup.ContractTests` refuse the
words `powershell`, `pwsh` and `.ps1` in it.

How the Nexus start works without a script helper:

- Host (items 1, 2): identical to the GitHub launcher.
- Join (items 3, 4): the batch file holds the two module lists itself (same order
  as `CoopPrepareContentProfile.ps1`; a contract test compares them) and empties
  the Direct3D 11 shader cache with `rd` before and after the game.
- Campaign resources: when `Modules/CoopSpectatorMapResources` (or, for War
  Sails, `Modules/CoopSpectatorNavalCatalog`) is missing, the launcher first
  starts the game with `COOPSPECTATOR_PREPARE=Base|Naval` and the short list
  `Native*SandBoxCore*Sandbox*Multiplayer*CoopSpectator`. The mod
  (`Infrastructure/CoopClientContentPreparation.cs`, first call of the
  `SubModule` constructor) builds the resource modules with the same
  `Prepare` methods the script calls, writes `prepared` or `failed|reason` to
  the file named by `COOPSPECTATOR_LAUNCH_RESULT` and ends the process.
- Outdated resources (a game update): in an ordinary start of this launcher the
  mod writes `stale` and ends the process; the launcher runs the preparation
  start once and starts the game again.
- Without those two variables (the GitHub start) the mod neither prepares nor
  ends the process.
- RULE: a start that ends on purpose must restore `safely_exited = 1` in the
  engine's `Configs/engine_config.txt` before it ends (the engine writes 0 at
  start and 1 on a normal exit, and offers safe mode when it finds 0). The mod
  does this in `CoopClientContentPreparation.MarkSafelyExited`, without a
  byte-order mark. Found live on 2026-12-31: every test start that was only
  killed made the next start wait at the safe-mode question.

Differences from the script helper, accepted: no background cleanup of the
shader cache when the player closes the launcher window during the game (the
cache is emptied at the next start through the launcher), a cache that cannot be
emptied gives a warning instead of blocking the start, and a second multiplayer
client on the same PC is detected by a named marker
(`Local\CoopWarhostMultiplayerClient`) instead of process command lines.

`scripts/CreateReleasePackage.ps1` builds this layout (`$nexusLauncher`,
`$nexusClientExclusions`, `$nexusLauncherZip`, `New-SingleFileZipArchive`). It
was run end to end for v0.6.0 on 2026-12-31 with
`powershell -NoProfile -ExecutionPolicy Bypass -File scripts/CreateReleasePackage.ps1 -SkipBuild -ReleaseAssetsOnly`
(Windows PowerShell 5.1; `pwsh` is not installed on this PC and is not needed).

### Nexus HostLite

Path:

```text
dist/releases/<version>/Nexus/CoopWarhost_<version>_HostLite.zip
```

Root entries:

```text
Modules/CoopSpectatorDedicated/...
CHANGELOG_<version>_EN.md
CHANGELOG_<version>_UA.md
README_<version>_EN.md
README_<version>_UA.md
```

## Required validation

The packaging script must fail before assigning final Nexus filenames unless all
of these conditions hold:

1. Client and dedicated `SubModule.xml` versions match the requested release.
2. Packaged `CoopSpectator.dll` files match the current module binaries by
   SHA-256.
3. Every Nexus module file matches the corresponding GitHub archive entry by
   path, length, and SHA-256, except for the two explicitly excluded client
   launcher/cache files.
4. All four release documents are present at the archive root and match their
   local source files by SHA-256.
5. The Nexus client and HostLite archives contain no `.bat`, `.cmd`, `.ps1`, `.vbs`, `.js`, `.exe` or `.pdb` files; the Nexus launcher archive holds exactly `Warhost.cmd`.
6. Nexus archives contain no unexpected wrapper directory or extra root entry.
7. Temporary `.partial_*.zip` files are removed after success or failure.

The script prints final SHA-256 values after successful Nexus packaging. Record
those values when handing the artifacts to the user.

## Safe operating procedure

1. Inspect the worktree and preserve unrelated or user-authored changes.
2. Prepare version metadata and all four release documents.
3. Build and test only after explicit approval.
4. Run `ReleaseAssetsOnly` to create both platform-specific asset sets.
5. Inspect the script's validation result and final hashes.
6. Do not publish, tag, stage, commit, or push without separate live approval.

Do not use old Nexus archives as binary sources. They are structure references
only; every new release must use the current version's verified GitHub payload.
