# G3G-Mod-Manager — Nexus page

Live page: https://www.nexusmods.com/startrucker/mods/27

Paste the marked blocks into the Nexus Add a Mod form. This file does not publish the page.

## First page: Create your draft mod page

Fill this page first, then click Create draft.

- Mod Name: G3G-Mod-Manager
- Short description: paste the short description block below. Nexus allows 350 characters or less.
- Game: Star Trucker
- Category: Miscellaneous

Star Trucker currently lists Miscellaneous as the mod category.

## Later form fields

- Version: 1.0.2
- Author: GAM3RGOON
- Language: English
- Tags: MelonLoader, UI, Quality of Life
- Game version: 1.76.0.0
- Requirements:
  - Off-site: MelonLoader 0.7.5 — https://melonwiki.xyz/#/
  - Notes: Install MelonLoader for Star Trucker before this mod.
- File to upload: G3G-Mod-Manager-1.0.2.zip
- Images to upload: G3G-Mod-Manager.jpg as the header, plus in-game shots of the Mods button and the manager window when you have them

## Permissions

Free to use. Credit GAM3RGOON. Do not reupload this mod without asking. The source repo stays under the MIT license.

## Short description

Paste this into the short description box. 156 of 350 characters.

```text
An in-game mod manager for Star Trucker. Turn mods on and off, edit their settings and hotkeys, and open their Nexus pages from the main menu or pause menu.
```

## Detailed description

Paste this into the detailed description box.

```text
WHAT IT DOES

G3G Mod Manager is an in-game manager for Star Trucker mods. Open it from the main menu or the pause menu. From there you can turn mods on and off, change settings and hotkeys, open a mod's Nexus page, and check the log.

FEATURES

- Mods button on the main menu, below New Game
- Mods button on the pause menu
- Turn mods on and off, then restart the game
- Edit mod settings without leaving the game
- Change hotkeys and see key conflicts
- Save a Nexus link for each mod and open it in your browser
- Optional log viewer with warning and error counts
- Master Default Reset for GAM3RGOON mods

INSTALL

1. Get MelonLoader from the official wiki: https://melonwiki.xyz/#/
2. Install the Microsoft Visual C++ 2015-2019 Redistributable, 64-bit.
3. Install the .NET 6 Desktop Runtime, x64.
4. Close Star Trucker.
5. Run the MelonLoader installer. If Star Trucker is not listed, click Add Game Manually and pick Star Trucker.exe.
6. Select MelonLoader 0.7.5. Do not turn on Nightly builds.
7. Click Install.
8. Start the game once from Steam, then close it.
9. Download G3G-Mod-Manager-1.0.2.zip and copy Mods\G3GModManager.dll into:
   ...\SteamLibrary\steamapps\common\Star Trucker\Mods
10. Start the game from Steam.

On Steam: right-click Star Trucker, then Manage, then Browse local files.

After install, the file should sit here:
...\Star Trucker\Mods\G3GModManager.dll

Settings appear after the first launch in:
...\Star Trucker\UserData

Do not put the DLL in UserData.

MelonLoader should log:
G3G-Mod-Manager 1.0.2 by GAM3RGOON loaded.

HOW TO USE

1. On the main menu, choose Mods, below New Game.
2. In a save, pause and choose Mods on the pause menu.
3. Press Esc or Close to go back.
4. Use the mouse and keyboard inside the manager.

TURNING MODS ON AND OFF

Use the switch next to a mod, then press Restart Game. Changes apply on the next launch. Mods that are off are kept in UserData\G3GModManager\Disabled\. If Windows will not let a running mod move, it is moved after the game closes. G3G Mod Manager itself is always on. A mod that failed to load shows the error on its page.

NEXUS LINKS

Paste a link into the Nexus link field on a mod's page and press Enter. Only https:// links are accepted. Open on Nexus opens it in your browser. Some mods come with a link already filled in. Clear the field to remove it.

SETTINGS

- Tick boxes turn options on and off.
- Numbers have a slider, - and + buttons, and mouse-wheel adjustment over the slider. Click the number to type an exact value.
- Choices use the < and > arrows.
- Click a key, then press the new key. Esc cancels.
- Text boxes support Ctrl+A, Ctrl+C, Ctrl+X, and Ctrl+V. Enter confirms.

Save keeps your changes. Undo drops them. Reset puts one setting back to its default. Reset all does that for the whole page; press Save to keep it.

JSON config files named after a mod, such as UserData\StarTruckerJobFix.json, can be edited too. Those changes apply after a restart. Some mods only read their settings at startup, so restart if a change does not show up. Settings that cannot be matched to a mod appear under Other settings.

MASTER DEFAULT RESET

Mods by GAM3RGOON have a Master Default Reset button. Click it twice to put every setting of that mod back to its default and save right away. The same reset is in each of those mods' config files as MasterDefaultReset.

HOTKEYS

The Hotkeys tab lists every mod's keys. A warning appears when two mods share a key or when the game already uses it.

LOG

The log viewer is off by default. To turn it on, select G3G Mod Manager at the bottom of the mod list, tick Log Viewer, and press Save. A Log tab appears, and warning and error counts show next to each mod. Filter by mod or level, or copy the lines shown. MelonLoader's own log file is not affected.

SETTINGS AND FILES

UserData\G3GModManager.cfg          LogViewer and MasterDefaultReset
UserData\G3GModManager\links.json   Your saved links
UserData\G3GModManager\known.json   Names of mods you have turned off
UserData\G3GModManager\Disabled\    Mods you have turned off

To reset G3G Mod Manager from the config, close the game, open UserData\G3GModManager.cfg, set MasterDefaultReset = true, and start the game again. It switches itself back to false. Saved links and which mods are on or off are kept.

UNINSTALL

Turn any disabled mods back on first, or move their DLLs from UserData\G3GModManager\Disabled\ back to Mods\. Then delete Mods\G3GModManager.dll, UserData\G3GModManager.cfg, and UserData\G3GModManager\.

CREDITS

Author: GAM3RGOON
Requires: MelonLoader 0.7.5
This is a free unofficial mod. It is not made by Monster and Monster or Raw Fury.
```

## Images

- Header image: G3G-Mod-Manager.jpg
- In-game screenshots: add the main-menu Mods button, the pause-menu Mods button, and the manager window

## Changelog

- 1.0.2: Adds the Nexus page link so Mod Manager can open https://www.nexusmods.com/startrucker/mods/27
- 1.0.1: In-game mod manager with main-menu and pause-menu Mods buttons, settings, hotkeys, Nexus links, and an optional log viewer.
