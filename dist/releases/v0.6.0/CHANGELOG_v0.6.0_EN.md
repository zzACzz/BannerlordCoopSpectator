# Coop Warhost v0.6.0 — Changelog

This version of the mod has been tested with the following game and dedicated server versions:

* Client: **Mount & Blade II: Bannerlord v1.5.8**, build **128017**.
* Server: **Mount & Blade II Dedicated Server v1.5.8**.

Read `README_v0.6.0_EN.md` before updating: delete the old mod folders first.

## Added

- Support for game version v1.5.8.
- War Sails: coastal raids and port sallies are played as co-op battles.
- War Sails: large fleets.
- War Sails: you can take the helm of a ship from an AI helmsman and command the fleet.
- War Sails: fleet deployment has a pool of unassigned crew. Shift moves five troops, Ctrl moves a whole row.
- War Sails: crew morale in fleet battles. Losses lower the morale of the fighters nearby. Nobody flees at sea: a wavering fighter hits and shoots a quarter weaker, a broken one at half strength. Morale perks and figureheads now matter. The host can turn this off.
- War Sails: campaign rules work at sea: casualties, the Mariner skill and the naval combat penalty, perks of heroes, captains, ships, ballistae and the army leader, effects of ships and figureheads on the crew.
- War Sails: ship collisions with their outcomes, and a fire bar for your ship.
- War Sails: after death you can pick another fighter; after death at the helm the camera stays with the ship.
- War Sails: holding Alt shows the names of friendly players in sea battles, and any player can pick the host's hero, as in land battles.
- Guests see ships and the parley at sea on the host's campaign map.
- Battles take the sky and the weather from the campaign, at sea with wind and waves.
- A warning when the host address is wrong or the server does not answer.
- Nexus Mods: a launcher that needs no PowerShell scripts, as a separate file.

## New for Players from Nexus Mods

The v0.5.0 client was not available on Nexus Mods, so these v0.5.0 features are new there too:

- Tournament battles: players pick a team and a fighter, the host can place bets and skip rounds, the stands have an audience.
- Guests see the host's campaign map: parties, settlement menus, conversations, barter, messages, and the prisoner and loot screens.
- War Sails support and naval battles, one launcher `Warhost.cmd`, combat rules taken from the campaign.

The full list is in the v0.5.0 changelog.

## Changed

- The archives now include the license of Harmony, the library the mod uses (`THIRD_PARTY_NOTICES.md`).

## Fixed

- A guest's game crashed at the parley at sea.
- With War Sails on game v1.5.8 the multiplayer screen never finished loading.
- The server crashed when sails caught fire.
- A crash when a player took over a fighter.
- Debris stayed afloat after a sea battle.
- The naval combat penalty was applied more than once.

## Found a Bug?

This version may contain bugs. If you find a bug or get a crash, write in the comments to the mod or on the mod's Discord server. You can also follow updates and look for people to play with there:

https://discord.gg/v3yaZ5ak8d

You can support development here:

https://www.patreon.com/c/BannerlordCoopCampaign
