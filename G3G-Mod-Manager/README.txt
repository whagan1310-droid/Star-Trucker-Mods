G3G-Mod-Manager 1.0.2
Author: GAM3RGOON
Game: Star Trucker 1.76.0.0
Requires: MelonLoader 0.7.5
Nexus: https://www.nexusmods.com/startrucker/mods/27

An in-game mod manager. Turn mods on and off, edit their settings and hotkeys,
open their Nexus pages, and check the log.

INSTALL
1. Install MelonLoader 0.7.5 for Star Trucker if it is not already installed.
2. Copy Mods\G3GModManager.dll into:
   Star Trucker\Mods\
3. Launch the game. MelonLoader should log:
   G3G-Mod-Manager 1.0.2 by GAM3RGOON loaded.

HOW TO USE
Choose Mods, below New Game, on the main menu. In a save, pause and choose
Mods on the pause menu. Press Esc or Close to go back.
Use the mouse and keyboard inside the manager.

TURNING MODS ON AND OFF
Use the switch next to a mod, then press Restart Game. Changes apply on the
next launch. Mods that are off are kept in UserData\G3GModManager\Disabled\.
If Windows will not let a running mod move, it is moved after the game closes.
G3G-Mod-Manager itself is always on.
A mod that failed to load shows the error on its page.

NEXUS LINKS
Paste a link into the Nexus link field on a mod's page and press Enter. Only
https:// links are accepted. Open on Nexus opens it in your browser.
Some mods come with a link already filled in. Clear the field to remove it.

SETTINGS
- Tick boxes turn options on and off.
- Numbers have a slider, - and + buttons, and mouse-wheel adjustment over the
  slider. Click the number to type an exact value.
- Choices use the < and > arrows.
- Click a key, then press the new key. Esc cancels.
- Text boxes support Ctrl+A, Ctrl+C, Ctrl+X, and Ctrl+V. Enter confirms.
Save keeps your changes and Undo drops them. Reset puts one setting back to
its default. Reset all does that for the whole page; press Save to keep it.
JSON config files named after a mod, such as UserData\StarTruckerJobFix.json,
can be edited too. Those changes apply after a restart.
Some mods only read their settings at startup, so restart if a change does not
show up. Settings that cannot be matched to a mod appear under Other settings.

MASTER DEFAULT RESET
Mods by GAM3RGOON have a Master Default Reset button. Click it twice to put
every setting of that mod back to its default and save right away.
The same reset is in each of those mods' config files as MasterDefaultReset.

HOTKEYS
The Hotkeys tab lists every mod's keys. A warning appears when two mods share
a key or when the game already uses it.

LOG
The log viewer is off by default. To turn it on, select G3G-Mod-Manager at the
bottom of the mod list, tick Log Viewer, and press Save. A Log tab appears, and
warning and error counts show next to each mod. Filter by mod or level, or copy
the lines shown. MelonLoader's own log file is not affected.

FILES
UserData\G3GModManager.cfg          LogViewer and MasterDefaultReset
UserData\G3GModManager\links.json   Your saved links
UserData\G3GModManager\known.json   Names of mods you have turned off
UserData\G3GModManager\Disabled\    Mods you have turned off

MASTER DEFAULT RESET FROM THE CONFIG
Close the game, open UserData\G3GModManager.cfg, set MasterDefaultReset = true,
and start the game again. It switches itself back to false. Saved links and
which mods are on or off are kept.

UNINSTALL
Turn any disabled mods back on first, or move their DLLs from
UserData\G3GModManager\Disabled\ back to Mods\. Then delete
Mods\G3GModManager.dll, UserData\G3GModManager.cfg, and UserData\G3GModManager\.
