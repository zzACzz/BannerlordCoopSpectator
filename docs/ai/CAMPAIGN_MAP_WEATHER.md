# Campaign map weather on the guest's map (ws41, 2026-12-28)

Status: transport live-verified on two PCs (2026-12-29, guest log `map weather
applied`), drawing NOT yet seen: in that run no storm reached the guest (bug
below, fixed in ws42) and no heavy rain cell existed, so only one snow column
and the wet mask were due. Whether the guest actually shows them is still open.

## How the game draws map weather (installed DLLs, decompiled 2026-12-28)

`SandBox.View.Map.Managers.MapWeatherVisualManager` (one per map view):

- Grid: `Campaign.DefaultWeatherNodeDimension` = 32, so 32x32 weather nodes over
  the terrain. `MapWeatherCampaignBehavior.AllWeatherNodes[i * 32 + j]` sits at
  `(i/32 * width, j/32 * height)`; a node exists only where land is near, so the
  open sea has none. The rain mask pixel of a position is `y * 32 + x`
  (`MapWeatherVisual.MaskPixelIndex`); note the swapped order against the node array.
- Rain mask: `_rainData` = `byte[32*32*2]`, per pixel a wet byte and a cloud
  byte. `MapWeatherVisual.Tick` writes wet = 125 when
  `GetWeatherEffectOnTerrainForPosition` is Wet, else 200 for heavy rain, else 0;
  cloud = max(wet, 200 for a blizzard); a clear dirty node gets cloud 200 with
  probability 0.1 (drifting cloud shadows). Every frame the manager fades
  `_rainDataTemporal` toward `_rainData` (`1 - exp(-1.8 * (realDt + dt))`, cast
  to byte) and calls `Scene.SetLandscapeRainMaskData`.
- Columns: a pooled `campaign_rain_prefab` (heavy rain, event 2) or
  `campaign_snow_prefab` (blizzard, event 4) at the node position plus half a
  cell, z = 26.
- Camera: weather event at the camera position. Heavy rain shows
  `map_camera_rain_prefab` at the camera frame elevated by -5 while camera z <
  65, plays `event:/map/ambient/bed/rain` and sets
  `MBMapScene.ApplyRainColorGrade` (read by the scene script
  `TaleWorlds.MountAndBlade.View.Scripts.MapColorGradeManager`, grade 160 below
  z 50). Storm (event 5) does the same with `map_camera_storm_prefab` while z <
  50. Blizzard plays `event:/map/ambient/bed/snow` only.
- `WeatherNode.CurrentWeatherEvent` is never assigned by the game; do not read it.
  The event of a node is `MapWeatherModel.GetWeatherEventInPosition`.

War Sails: `NavalDLC.Map.StormManager.SpawnedStorms`; `NavalDLCMapWeatherModel`
answers event 5 for an otherwise clear position within `1.25 * EffectRadius` of
an active storm and wet terrain within `sqrt(1.2) * EffectRadius` (current and
six earlier positions). `NavalDLC.View.Map.Visuals.StormVisual` puts
`psys_mapicon_lightclouds | psys_mapicon_darkclouds | psys_mapicon_typhoon`
(storm type 0, 1, 2) at the storm position, z = 0, and plays
`event:/map/ambient/node/hurricane` with parameter `StormIntensity` = type.

All seven prefabs exist in `Modules/Native/Prefabs/map_icons.xml` and
`Modules/NavalDLC/Prefabs/naval_map_icons.xml`; both modules are loaded by a guest.

## Data model and transport

- `Infrastructure/CoopCampaignMapWeather.cs` (pure, linked in the map contract
  tests and the dedicated project): `CoopCampaignMapWeather` (terrain size,
  1024 cells in rain mask order, up to 16 storms), `CoopCampaignMapWeatherCodec`
  (magic `CMW1`, run-length coded cells, canonical: a decode re-encodes and
  compares), `CoopCampaignMapWeatherAssembler`.
- Cell byte: bits 0-1 wet level, bits 2-3 cloud level (0, 1 = 125, 2 = 200),
  bits 4-6 the weather event WITHOUT storms (0..4). A storm is never a cell event;
  `EventAt(x, y)` rebuilds event 5 from the storm list the way the model does.
- Host: `Campaign/CoopCampaignMapWeatherCapture.cs`, once a second, read only.
  Wet and cloud levels come from `MapWeatherVisualManager._rainData` (reflection,
  includes the random cloud shadows); if that is unavailable they are derived
  from the model. Events come from the model per weather node. Storms are read by
  reflection (`NavalDLC.NavalDLCManager.Instance.StormManager.SpawnedStorms`,
  active ones only), positions rounded to 0.25, ids from a weak table.
  A failure publishes no weather and logs once per reason:
  `CoopCampaignMapWeatherCapture: map weather is not published, guests keep the last one. Reason=...`.
- Host frame: `CoopCampaignMapPrototypeHostSnapshot.Weather` (null = unknown).
  Bridge line `Weather=<base64>`; optional like `Feed`, an unreadable line never
  rejects the frame, so `HostBridgeSchemaVersion` stays 68.
  `TryValidateHostSnapshot` fails with `weather` on an invalid object.
- Server: `Mission/CoopCampaignMapPrototypeNetworkController.Weather.cs`, the
  battle marker pattern. A frame without weather keeps the last state. A change
  bumps the revision and sends the whole state in one tick (at most 10 chunks of
  256 bytes; a calm map is 29 bytes).
- Message: `CoopCampaignMapWeatherChunkMessage`
  (`Network/Messages/CoopCampaignMapWeatherNetworkMessages.cs`). A new message
  type shifts the mod's message ids, hence `ProtocolVersion` 75.
- Guest: `CoopCampaignMapPrototypeNetworkController.CurrentClientWeather` and
  `CurrentClientWeatherRevision`.

## Drawing on the guest

`UI/CoopCampaignMapPrototypeMissionView.Weather.cs`, called after
`TickMapSceneVisuals` (`TickMapWeather`) and from `ReleaseSceneLayer`
(`ReleaseMapWeather`).

- The guest's map is a real `Main_map` scene with scene scripts running;
  `Patches/CoopCampaignMapPrototypeSceneLoadPatch.SnowAndRainSetDataToScenePrefix`
  already creates the dynamic rain texture (`CreateDynamicRainTexture(32, 32)`).
  The patch now records that scene; the mask is handed over only when
  `HasRainMask(scene, 32)` is true.
- Mask fade as in the game, with `2 * dt` (real time plus campaign time at normal
  speed). It stops calling the engine once no byte changes.
- Columns, camera effects, colour grade flag and bed sounds follow the game code
  above, for the GUEST's own camera (`Scene.LastFinalRenderCameraFrame`), because
  a guest can move its camera away from the host.
- Storm clouds glide between the one-second positions.
- Deliberate differences: the other camera effect is hidden when rain turns into
  a storm (the game leaves it); nothing is drawn while another screen covers the map.
- Any exception stops weather for this scene and logs once
  (`map weather stopped, the map goes on without it`). First state per scene logs
  `map weather applied. WetCells= RainColumns= SnowColumns= Storms= RainMask=`.
- `MBMapScene.ApplyRainColorGrade` is process-wide; it is reset on release.

## Two-PC run of 2026-12-29 and ws42

- Storms never left the host. `NavalDLC.NavalDLCManager.Instance` is a public
  static FIELD; the capture asked `AccessTools.Property` for it, got null and
  returned an empty list without a word. Proof: the host's last frame
  (`Documents\Mount and Blade II Bannerlord\...\campaign_map_prototype_host_state.txt`,
  line `Weather=`) had six clear-but-wet cells around the host's ship, which is
  the storm rule of `NavalDLCMapWeatherModel`, and zero storms. ws42 reads the
  field and logs once `War Sails storms are not published ... Reason=not found: ...`
  when a member is missing. `WeatherTests.ValidateStormMembers` checks the seven
  members against the installed `NavalDLC.dll` (metadata only, skipped without the game).
- The host's map in that run: 28 Snowy, 3 Blizzard, 1 LightRain cells. Snowy and
  LightRain draw no column in the game either.
- A multiplayer game has none of the campaign map sound events
  (`Could not find the event index for: event:/map/ambient/...` at start-up,
  rain, snow and hurricane included). `TaleWorlds.Engine.SoundEvent` hands an id
  of -1 to native code unchecked, so the guest now resolves the id first
  (`CreateWeatherSound`) and creates no event for a missing name; one log line
  per event name. Weather on a guest is therefore silent until the map sound
  bank is loaded there (not done).
- Log lines, written on change only: host `CoopCampaignMapWeatherCapture: map
  weather published. WetCells= CloudShadows= RainColumns= SnowColumns= Storms=`;
  guest `map weather applied.` with the same fields plus `ShownColumns=`,
  `ShownStorms=` (scene entities that exist) and `RainMask=`.
- Decoder for a `Weather=` line of the host's frame file: the layout is in
  `CoopCampaignMapWeatherCodec`; the event letters of that run are in the
  shared session notes.

## Open, to check live

1. Does the wet ground and cloud shadow show at all (`RainMask=True` in the log)?
2. Do the rain and snow columns render and animate in the guest's scene?
3. Does `MapColorGradeManager` tick there, i.e. does the picture turn grey under rain?
4. Are the three sound events audible in a multiplayer game (sound banks)?
5. Storm clouds at sea: right place, right height?

Not replicated: wind on the water of the map, lightning of a thunderstorm beyond
what the prefab itself plays.
