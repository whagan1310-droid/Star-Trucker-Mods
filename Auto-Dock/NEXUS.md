# Auto-Dock — Nexus page

Live page: https://www.nexusmods.com/startrucker/mods/30

File ID: 8784945
Unique Mod ID: 29390461206558
Short Unique File ID: m2Lsjkfqf

Paste the marked blocks into the Nexus Add a Mod form. This file does not publish the page.

## First page: Create your draft mod page

Fill this page first, then click Create draft.

- Mod Name: Auto-Dock
- Short description: paste the short description block below. Nexus allows 350 characters or less.
- Game: Star Trucker
- Category: Miscellaneous

Star Trucker currently lists Miscellaneous as the mod category.

## Later form fields

- Version: 1.0.11
- Author: GAM3RGOON
- Language: English
- Tags: Gameplay, Quality of Life
- Game version: 1.76.0.0
- Requirements:
  - Off-site: MelonLoader 0.7.5 — https://melonwiki.xyz/#/
  - Notes: Install MelonLoader for Star Trucker before this mod.
- File to upload: AutoDock-1.0.11.zip
- Images to upload: a header image, plus an in-game shot of the Auto-Dock popup when you have them

## Permissions

Free to use. Credit GAM3RGOON. Do not reupload this mod without asking. The source repo stays under the MIT license.

## Short description

Paste this into the short description box. 166 of 350 characters.

```text
Auto-Dock for Star Trucker. Approach an open dock from any side and confirm the popup, or press K. The truck reverses into the bay and docks. Cancel to dock yourself.
```

## Detailed description

Paste this into the Full description box. It matches the Nexus headings: Description, Installation instructions, Main features, Requirements, and Shout outs.

```text
[size=4][b]Description[/b][/size]
Auto-Dock helps you dock in Star Trucker. Fly close to an open docking bay from the side or front. The truck does not need to be lined up in reverse. A popup appears in the center of the screen. Confirm, or press K, and the truck reverses into the bay, the docking cinematic plays, and you arrive in the normal docked station state.

How to use
1. Load a new game or a saved game.
2. Fly close to an available docking bay. The truck does not need to be lined up in reverse.
3. An Auto-Dock popup appears in the center of the screen.
4. Confirm, or press K, to hand the truck to the game's Auto-Dock computer.
5. Cancel, press Escape, or fly out of range to dismiss the popup and dock manually.

K is the backup activate key. It works even if the popup was cancelled, as long as a dock is still in range.

The popup stays hidden on the main menu, while already docked, and while Auto-Dock is already running. After Confirm, no second popup appears. Finish the dock in game. Precision Strafe is unchanged and can still be used for manual alignment.

Settings
Edit UserData\AutoDock.cfg after the first launch.

UseVanillaRules = false is the default. The popup is free for any open available dock. There is no CB radio fee, no Atlas Prime unlock, and no Rank 10 Docking Computer requirement. Auto-Dock still refuses a hitched trailer, because vanilla Auto-Dock cannot complete that dock.

UseVanillaRules = true keeps the same popup, but only when vanilla Auto-Dock would be allowed. The CB fee, Atlas Prime unlock, and Rank 10 Docking Computer rules stay in place.

PromptRangeMeters = 120 sets how close the truck must be before the popup appears. Raise this value to be asked from farther away.

ActivateKey = K is the backup key. Change it if K conflicts with another mod.

Trip-Cruse-Control can use Auto-Dock for supply stops. The Auto-Dock popup stays hidden while a trip is driving, and UseVanillaRules still applies.

Master Default Reset
To put every setting back to its default, close the game, open UserData\AutoDock.cfg, set MasterDefaultReset = true, and start the game again. It switches itself back to false. G3G-Mod-Manager also has a Master Default Reset button for this mod.

Uninstall
Delete Mods\AutoDock.dll. UserData\AutoDock.cfg can also be deleted.

[size=4][b]Installation instructions[/b][/size]
1. Get MelonLoader from the official wiki: https://melonwiki.xyz/#/
2. Install the Microsoft Visual C++ 2015-2019 Redistributable, 64-bit.
3. Install the .NET 6 Desktop Runtime, x64.
4. Close Star Trucker.
5. Run the MelonLoader installer. If Star Trucker is not listed, click Add Game Manually and pick Star Trucker.exe.
6. Select MelonLoader 0.7.5. Do not turn on Nightly builds.
7. Click Install.
8. Start the game once from Steam, then close it.
9. Download AutoDock-1.0.11.zip and copy Mods\AutoDock.dll into:
...\SteamLibrary\steamapps\common\Star Trucker\Mods
10. Start the game from Steam.

On Steam: right-click Star Trucker, then Manage, then Browse local files.

After install, the file should sit here:
...\Star Trucker\Mods\AutoDock.dll

Settings appear after the first launch in:
...\Star Trucker\UserData

Do not put the DLL in UserData.

MelonLoader should log:
Auto-Dock 1.0.11 loaded.

[size=4][b]Main features[/b][/size]
- Popup when the truck is close to an open available dock
- Confirm, or press K, to start Auto-Dock
- Works without reverse alignment
- Cancel, press Escape, or fly out of range to dock by hand
- Optional vanilla rules for the CB fee, Atlas Prime unlock, and Rank 10 Docking Computer
- Adjustable popup range
- Works with Trip-Cruse-Control supply stops
- Master Default Reset

[size=4][b]Requirements[/b][/size]
MelonLoader 0.7.5
https://melonwiki.xyz/#/

Star Trucker 1.76.0.0

[size=4][b]Shout outs[/b][/size]
[color=#D4D4D8]Author: GAM3RGOON
Thanks to the MelonLoader team.
This is a free unofficial mod. It is not made by Monster and Monster or Raw Fury.[/color]
```

## Images

- Header image: add one when you have it
- In-game screenshots: add the Auto-Dock popup near a station dock

## Changelog

- 1.0.11: Adds the Nexus page link so Mod Manager can open https://www.nexusmods.com/startrucker/mods/30
- 1.0.10: Auto-Dock popup near an open bay, Confirm or K to dock, optional vanilla rules, adjustable range, and Master Default Reset.
