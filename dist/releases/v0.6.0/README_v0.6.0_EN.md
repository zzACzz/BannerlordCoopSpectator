# Coop Warhost v0.6.0 — Installation Guide

Coop Warhost was previously published as BannerlordCoopCampaign.

## Updating from an Older Version

1. Close the game and the dedicated server.
2. Delete the old `CoopSpectator` folder from `Modules` in the game folder.
3. Delete the old `CoopSpectatorDedicated` folder from `Modules` in the dedicated server folder.

You no longer need the `SandBox` and `SandBoxCore` folders you copied into the dedicated server for older versions. The mod now uses the game's own folders and moves the old copies to `CoopSpectator.SharedModuleBackups` in the dedicated server folder.

## Client Installation

The steps below are for the archive from GitHub. If you downloaded the mod from Nexus Mods, read the next section as well.

1. Right-click the archive `CoopWarhost_v0.6.0_Client.zip`.
2. Open **Properties**.
3. Check if there is a Security message at the bottom saying: "This file came from another computer and might be blocked to help protect this computer."
4. If the message exists, click **Unblock**.
5. Click **Apply**.
6. Extract the archive into your `Mount & Blade II Bannerlord` game folder.

After extraction `Warhost.cmd` is in the game folder, next to `Modules`.

## Client Installation from Nexus Mods

On Nexus Mods the launcher is a separate file, because Nexus holds every archive with a script file for a manual check.

1. Download the client file and extract it into your `Mount & Blade II Bannerlord` game folder.
2. Download the launcher file and put `Warhost.cmd` from it into the game folder, next to `Modules`.

If the launcher file is not available on Nexus Mods yet, take `CoopWarhost_v0.6.0_Client.zip` from GitHub instead and follow the section above. Do not mix the two: the launcher from GitHub does not work with the client file from Nexus Mods.

https://github.com/zzACzz/BannerlordCoopSpectator/releases

With the launcher from Nexus Mods, the first time you choose item 3 or 4 the game window opens and closes once by itself, and then the game starts. It prepares campaign resources. The same happens once after a game update.

## Host Installation

1. Right-click the archive `CoopWarhost_v0.6.0_Host.zip` (on Nexus Mods the file is called HostLite).
2. Open **Properties**.
3. Check if there is a Security message at the bottom saying: "This file came from another computer and might be blocked to help protect this computer."
4. If the message exists, click **Unblock**.
5. Click **Apply**.
6. Extract the archive into the root folder of `Mount & Blade II Dedicated Server`.

The host also needs the client installation.

## Starting the Game

Run `Warhost.cmd` from the game folder and choose:

1. Host a campaign - base game
2. Host a campaign - War Sails
3. Join a co-op battle - base game
4. Join a co-op battle - War Sails

Everyone in one session must pick the same content: base game or War Sails.

Do not start the mod from the standard game launcher. That start is not supported.

## War Sails

Items 2 and 4 need the War Sails DLC. Every player in the session must have the same version of it installed.

## Connecting to a Public Server

1. Run `Warhost.cmd` and choose **3** (or **4** for War Sails).
2. Open the **Play** tab.
3. Open **Custom Server List**.
4. Join the server.

## Connecting to a VPN Server

1. Run `Warhost.cmd` and choose **1** (or **2** for War Sails).
2. Start a campaign or load a save.
3. Open the in-game menu.
4. Open the **Coop Dedicated Server** tab.
5. Press the **VPN/Overlay** button.
6. Enter the host VPN IP address below the button.
7. Close the campaign. The server IP is saved and does not need to be entered every launch.
8. Run `Warhost.cmd` and choose **3** (or **4** for War Sails).
9. Open the **Play** tab.
10. Open **Custom Server List**.
11. Join the server.

## Creating a VPN Server

1. Launch multiplayer.
2. Open the multiplayer console using `Alt + ~`.
3. Enter `customserver.gettoken`. This is required for creating a dedicated server.
4. Exit multiplayer.
5. Run `Warhost.cmd` and choose **1** (or **2** for War Sails).
6. Start a campaign or load a save.
7. Open the in-game menu.
8. Open the **Coop Dedicated Server** tab.
9. Press the **VPN/Overlay** button.
10. Enter your VPN network IP address.
11. Configure the server name, password, admin password, and maximum player count.
12. Press **Start Server**. A dedicated server console will appear and launch the coop battle server.

Campaign battles will be recreated on the dedicated server, and their results will be transferred back into the campaign. The host joins each battle automatically from the campaign.

## Starting a Public Server

1. Run `Warhost.cmd` and choose **1** (or **2** for War Sails).
2. Start a campaign or load a save.
3. Open **Coop Dedicated Server**.
4. Select **Public**.
5. Configure the server name, optional password, admin password, and maximum player count.
6. Click **Start Server**.

## Known Limitation

Joining a campaign battle that is already in progress is not yet supported.

## Third-Party Software

The mod includes Harmony 2.4.2 by Andreas Pardeike (`0Harmony.dll`), a library for patching .NET methods at runtime, under the MIT license. The full license text is in `THIRD_PARTY_NOTICES.md` in the mod folder.

https://github.com/pardeike/Harmony

## Found a Bug?

This version may contain bugs. If you find a bug or get a crash, write in the comments to the mod or on the Discord server:

https://discord.gg/v3yaZ5ak8d
