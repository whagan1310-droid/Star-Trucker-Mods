Star-Cab-Master 1.0.0
Author: GAM3RGOON
Game: Star Trucker 1.76.0.0
Requires: MelonLoader 0.7.5

Rebuild of Kryptur's dock charging and the Velcro cab hold, with hard-case
charging, filter and UCC recovery, auto climate, and solar-flare sunscreen.

INSTALL
1. Install MelonLoader 0.7.5 for Star Trucker if it is not already installed.
2. Remove StarTruckerDockCharging.dll and Velcro Mod.dll from the Mods folder
   if they are still there. This mod replaces both.
3. Copy Mods\StarCabMaster.dll into:
   Star Trucker\Mods\
4. Launch the game. MelonLoader should log:
   Star-Cab-Master 1.0.0 by GAM3RGOON loaded.

DOCK RECOVERY
While the truck is docked:
- Installed power cells recharge, matching the old dock-charging rate.
- Damaged cells charge slower, then recover hit points toward 100% New.
- Batteries inside Container_Secure_L, Container_Secure_L_Blue,
  Container_Secure_L_Green, and Container_Secure_L_Red also recharge and repair.
- Scrubber_01 air filters recover to 100% New.
- Gravity, suit station, and climate UCCs recover to 100% New.
- Recovery uses real time. Sleeping does not skip ahead.
- Loose shelf batteries outside those hard cases stay uncharged.

AUTO CLIMATE AND SUNSCREEN
- If the climate UCC is installed and working, the heater and blower dials
  move to warm or cool the cab toward a comfortable temperature.
- When a solar flare starts, a warning appears.
- If the sunscreen is unlocked, it closes for the flare and reopens afterward
  only if this mod closed it.
- If the sunscreen is still locked, the warning still appears.

UCC DURABILITY
Gravity, suit station, and climate UCCs wear at half the vanilla rate.

VELCRO
While the gravity generator is on, cab items stay put. This still works with
the vanilla cargo nets. The nets remain a separate truck upgrade.

CONFIG
Edit UserData\StarCabMaster.cfg after the first launch.
Every feature is on by default and can be turned off.
ChargePointsPerMinute default 30.
HpRecoverPercentPerMinute default 20.

MASTER DEFAULT RESET
To put every setting back to its default, close the game, open
UserData\StarCabMaster.cfg, set MasterDefaultReset = true, and start the game
again. It switches itself back to false.
G3G-Mod-Manager has a Master Default Reset button that does the same thing in game.

UNINSTALL
Delete Mods\StarCabMaster.dll.
UserData\StarCabMaster.cfg can also be deleted.
