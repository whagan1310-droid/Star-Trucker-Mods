# Developer Mode — Nexus page

Live page: https://www.nexusmods.com/startrucker/mods/28

File ID: 8784348
Unique Mod ID: 29390461206556
Short Unique File ID: F8qdHWXx6

Paste the marked blocks into the Nexus Add a Mod form. This file does not publish the page.

## First page: Create your draft mod page

Fill this page first, then click Create draft.

- Mod Name: Developer Mode
- Short description: paste the short description block below. Nexus allows 350 characters or less.
- Game: Star Trucker
- Category: Miscellaneous

Star Trucker currently lists Miscellaneous as the mod category.

## Later form fields

- Version: 1.2.4
- Author: GAM3RGOON
- Language: English
- Tags: Gameplay, Quality of Life
- Game version: 1.76.0.0
- Requirements:
  - Off-site: MelonLoader 0.7.5 — https://melonwiki.xyz/#/
  - Notes: Install MelonLoader for Star Trucker before this mod.
- File to upload: DeveloperMode-1.2.4.zip
- Images to upload: Assets\G3G-Bill1-1980x1080.jpg as the header, plus an in-game shot of the overlay when you have one

## Permissions

Free to use. Credit GAM3RGOON. Do not reupload this mod without asking. The source repo stays under the MIT license.

## Short description

Paste this into the short description box. 193 of 350 characters.

```text
In-game Developer Mode for Star Trucker. Press ~ after a save is loaded to open the overlay. Change settings, use trainer options, edit the player and truck, spawn items, and quicksave with F5.
```

## Detailed description

Paste this into the Full description box. It matches the Nexus headings: Description, Installation instructions, Main features, Requirements, and Shout outs.

```text
[size=4][b]Description[/b][/size]
Developer Mode adds an in-game overlay for Star Trucker. After a new game or saved game is loaded, press ~ to open it. From there you can change Custom Game Settings, use trainer options, edit the player and truck, move time, spawn items, draw nav debug, and set a custom splash screen.

Back up your saves before using cash, XP, skill point, or Custom Game Settings edits. Those values write into the current save.

How to use
1. Load a new game or a saved game.
2. Press ~ to open the overlay. This is the ` / ~ key, left of 1.
3. Press Esc to close the overlay.
4. Press F5 to quicksave the current slot.

The overlay is available only after a new game or saved game is loaded. Opening it pauses the game, frees the mouse, and centers the console. Drag the title bar to move the overlay. Use the mouse wheel to scroll a tab.

F5 uses the same safety checks as a normal save. It waits if a save is already running, and it refuses while docking, warping, scanning, or recovering the truck.

The keys can be changed in UserData\DeveloperMode.cfg as ToggleKey and QuicksaveKey.

Settings
Change Custom Game Settings mid-save, including Starting Balance, Credit Limit, and Repayment Window. Extra sliders cover fuel consumption, power cell drain, hull damage, job rewards, shop prices, and repair costs. Starting Balance is stored on the save. It does not grant cash by itself. Use the Player tab to change current credits.

Trainer
Unlimited Fuel, Unlimited Life Support Oxygen, Unlimited Suit Oxygen / Suit Energy, No Hull Damage, No Hull Breaches, No Cargo Damage, Instant Repairs, Unlimited Credits, Unlimited Skill Points, Credits Multiplier, Experience Multiplier, Add 1K Credits, Add 100 Experience, Unlimited Objects Health / Energy, No Jump Gate Time Passing, time scale, and game-speed slowdown.

Player
Set or add credits and XP. Set skill points spent, total skill points earned, and unused skill points.

Truck
Thrust, braking, and max speed multipliers. Live fuel, battery, oxygen, hull, and suit readouts. Repair now, refill now, and refill all batteries, including spare power cells, cases, and the smuggling compartment.

Time
Advance or rewind 10 minutes and 1 hour. Time scale, slowdown, and jump-gate time passing.

Items
Search or scroll every catalogue item, including quest items. Click an item to spawn one copy in the truck / airlock. Refresh the list if the catalogue was not ready when the overlay opened.

Nav Debug
Draw road splines, nav links, NPC paths, and obstacles. Draw outline hitboxes for the truck, trailers, cargo bays, and amenity zones. Draw the route planned by Trip-Cruse-Control and the trail actually driven. Switch NPC traffic off or on. Record NPC and autopilot trips to a CSV file in UserData\NavDebug.

Splash
Shows a custom splash screen with the studio logos when the game starts. Turn it on or off, and choose After or Before the studio logos. Changes apply the next time the game starts.

The built-in splash image is stored inside DeveloperMode.dll. To use your own JPG or PNG, put it in the UserData folder and set CustomSplashImage in UserData\DeveloperMode.cfg. Edit that file while the game is closed.

Master Default Reset
To put every setting back to its default, close the game, open UserData\DeveloperMode.cfg, set MasterDefaultReset = true, and start the game again. It switches itself back to false. G3G-Mod-Manager also has a Master Default Reset button for this mod. Vanilla difficulty presets are stored in the save and are left alone.

Uninstall
Delete Mods\DeveloperMode.dll. UserData\DeveloperMode.cfg and UserData\NavDebug can also be deleted.

[size=4][b]Installation instructions[/b][/size]
1. Get MelonLoader from the official wiki: https://melonwiki.xyz/#/
2. Install the Microsoft Visual C++ 2015-2019 Redistributable, 64-bit.
3. Install the .NET 6 Desktop Runtime, x64.
4. Close Star Trucker.
5. Run the MelonLoader installer. If Star Trucker is not listed, click Add Game Manually and pick Star Trucker.exe.
6. Select MelonLoader 0.7.5. Do not turn on Nightly builds.
7. Click Install.
8. Start the game once from Steam, then close it.
9. Download DeveloperMode-1.2.4.zip and copy Mods\DeveloperMode.dll into:
...\SteamLibrary\steamapps\common\Star Trucker\Mods
10. Start the game from Steam.

On Steam: right-click Star Trucker, then Manage, then Browse local files.

After install, the file should sit here:
...\Star Trucker\Mods\DeveloperMode.dll

Settings appear after the first launch in:
...\Star Trucker\UserData

Do not put the DLL in UserData.

MelonLoader should log:
Developer Mode 1.2.4 by GAM3RGOON

[size=4][b]Main features[/b][/size]
- Overlay opened with ~ after a save is loaded
- F5 quicksave of the current slot
- Custom Game Settings, including finance options vanilla locks after a new game
- Trainer toggles for fuel, oxygen, hull, credits, skill points, and time
- Player credits, XP, and skill points
- Truck thrust, braking, speed, repair, and battery refill
- Item spawner with catalogue search and thumbnails
- Nav debug drawings, NPC traffic switch, and trip recording
- Custom splash screen on game start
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

- Header image: DeveloperMode\Assets\G3G-Bill1-1980x1080.jpg
- In-game screenshots: add the Developer Mode overlay after a save is loaded

## Changelog

- 1.2.4: Adds the Nexus page link so Mod Manager can open https://www.nexusmods.com/startrucker/mods/28
- 1.2.3: In-game overlay with settings, trainer, player, truck, time, items, nav debug, custom splash, and F5 quicksave.
