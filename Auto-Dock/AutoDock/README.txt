Auto-Dock 1.0.11
Author: GAM3RGOON
Game: Star Trucker 1.76.0.0
Requires: MelonLoader 0.7.5
Nexus: https://www.nexusmods.com/startrucker/mods/30

INSTALL
1. Install MelonLoader 0.7.5 for Star Trucker if it is not already installed.
2. Copy Mods\AutoDock.dll into:
   Star Trucker\Mods\
3. Launch the game. MelonLoader should log:
   Auto-Dock 1.0.11 loaded.

HOW TO USE
1. Load a new game or a saved game.
2. Fly close to an available docking bay. The truck does not need to be lined up in reverse.
3. An Auto-Dock popup appears in the center of the screen.
4. Confirm, or press K, to hand the truck to the game's Auto-Dock computer.
   The mod takes over, settles speed and cruise control if needed, then the truck reverses into the bay, the docking cinematic plays, and you arrive in the normal docked station state.
5. Cancel, press Escape, or fly out of range to dismiss the popup and dock manually.
6. K is the backup activate key. It works even if the popup was cancelled, as long as a dock is still in range.

The popup stays hidden on the main menu, while already docked, and while Auto-Dock is already running.
After Confirm, no second popup appears. Finish the dock in game.
Precision Strafe is unchanged and can still be used for manual alignment.

MODES
Edit UserData\AutoDock.cfg after the first launch.

UseVanillaRules = false  (default)
- Free Auto-Dock popup for any open available dock.
- No CB radio fee.
- No Atlas Prime unlock.
- No Rank 10 Docking Computer required.
- Takes over even if the truck is too fast or cruise control is on.
- Still refuses a hitched trailer, because vanilla Auto-Dock cannot complete that dock.

UseVanillaRules = true
- Same popup, but only when vanilla Auto-Dock would be allowed.
- CB fee, Atlas Prime unlock, and Rank 10 Docking Computer rules stay in place.

PromptRangeMeters = 120
- How close the truck must be before the popup appears.
- Raise this value to be asked from farther away.

ActivateKey = K
- Backup key that starts Auto-Dock when a dock is in range.
- Change this if K conflicts with another mod.
- Older configs that used F are moved to K once.

MANUAL TEST
- Load a save and approach a station dock from the side or front, without lining up in reverse.
- Confirm the popup appears once the truck is close.
- Confirm Auto-Dock and verify the popup closes, then reverse-in, cinematic, and docked station UI.
- Cancel and confirm manual docking still works.
- Set UseVanillaRules = true and repeat.
- Confirm the popup stays hidden on the main menu and after a successful dock.
- Check MelonLoader\Latest.log for errors.

TRIP-CRUSE-CONTROL
Trip-Cruse-Control 2.0.0 can use Auto-Dock for supply stops. The Auto-Dock popup stays hidden
while a trip is driving, and UseVanillaRules still applies.

MASTER DEFAULT RESET
To put every setting back to its default, close the game, open UserData\AutoDock.cfg,
set MasterDefaultReset = true, and start the game again. It switches itself back to false.
G3G-Mod-Manager has a Master Default Reset button that does the same thing in game.

UNINSTALL
Delete Mods\AutoDock.dll.
UserData\AutoDock.cfg can also be deleted.
