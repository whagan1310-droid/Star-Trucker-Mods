Developer Mode 1.2.4
Author: GAM3RGOON
Game: Star Trucker 1.76.0.0
Requires: MelonLoader 0.7.5
Nexus: https://www.nexusmods.com/startrucker/mods/28

INSTALL
1. Install MelonLoader 0.7.5 for Star Trucker if it is not already installed.
2. Copy Mods\DeveloperMode.dll into:
   Star Trucker\Mods\
3. Launch the game. MelonLoader should log:
   Developer Mode 1.2.4 by GAM3RGOON

HOTKEY
- ~ opens and closes the Developer Mode overlay. This is the ` / ~ key, left of 1.
- Esc closes the overlay while it is open.
- F5 quicksaves the current slot after a new game or saved game is loaded.
- Quicksave uses the same safety checks as a normal save. It waits if a save is already running, and it refuses while docking, warping, scanning, or recovering the truck.
- The overlay is available only after a new game or saved game is loaded.
- Opening the overlay pauses the game, frees the mouse, and centers the larger console.
- The keys can be changed in UserData\DeveloperMode.cfg (ToggleKey, QuicksaveKey).
- Drag the title bar to move the overlay. Use the mouse wheel to scroll a tab.

TABS
Settings
- Change Custom Game Settings mid-save, including finance options vanilla locks after a new game:
  Starting Balance, Credit Limit, Repayment Window.
- Extra numeric sliders for fuel consumption, power cell drain, hull damage, job rewards, shop prices, and repair costs.
- Starting Balance is stored on the save. It does not grant cash by itself. Use the Player tab to change current credits.

Trainer
- Unlimited Fuel
- Unlimited Life Support Oxygen
- Unlimited Suit Oxygen / Suit Energy
- No Hull Damage / No Hull Breaches / No Cargo Damage
- Instant Repairs
- Unlimited Credits / Unlimited Skill Points
- Credits Multiplier / Experience Multiplier
- Add 1K Credits / Add 100 Experience
- Unlimited Objects Health / Energy
- No Jump Gate Time Passing
- Time scale and game-speed slowdown

Player
- Set or add credits
- Set or add XP
- Set skill points spent
- Set total skill points earned (this raises XP so earned points match)
- Set unused skill points

Truck
- Thrust, braking, and max speed multipliers
- Live fuel, battery, oxygen, hull, and suit readouts
- Repair now / refill now
- Refill all batteries: recharges installed and spare power cells, including those in cases
  and the smuggling compartment. Systems that lost power come back on when you close the overlay.

Time
- Advance or rewind 10 minutes and 1 hour
- Time scale, slowdown, and jump-gate time passing

Items
- Search or scroll every catalogue item, including quest items
- Each row shows the item's inventory thumbnail beside the name
- Click an item to spawn one copy in the truck / airlock
- Refresh the list if the catalogue was not ready when the overlay opened

Nav Debug
- Draw road splines, nav links and their direction, NPC paths and targets, and obstacles
- Draw outline hitboxes for the truck, trailers, cargo bays, and amenity zones
- Draw the route planned by Trip-Cruse-Control and the trail actually driven
- Live readout for the nearest NPC: target, speed, lane, and avoidance
- Switch NPC traffic off or on
- Record NPC and autopilot trips to a CSV file in UserData\NavDebug
- Drawings stay visible after the overlay closes

Splash
- Shows a custom splash screen alongside the studio logos when the game starts
- Turn it on or off, and choose whether it appears After or Before the studio logos
- Preview the image that will be used
- Changes apply the next time the game starts

CUSTOM SPLASH SCREEN
The built-in image is stored inside DeveloperMode.dll, so no extra files are needed.
Images of any shape are centered on a black background without stretching or cropping.
These settings live in UserData\DeveloperMode.cfg:
- CustomSplashEnabled = true or false (default true)
- CustomSplashPosition = "After" or "Before" (default "After")
- CustomSplashImage = "" uses the built-in image. To use your own JPG or PNG, put it in
  the UserData folder and enter its file name, for example CustomSplashImage = "mysplash.png".
  A full path also works. Use forward slashes, for example "C:/Pictures/mysplash.png".
  If the file is missing or unreadable, the built-in image is used.
Edit the file while the game is closed.

SAVES
Back up your saves before using cash, XP, skill point, or Custom Game Settings edits.
Those values write into the current save.
F5 writes the current slot the same way a pause-menu manual save does.

Toggle state and extra numeric sliders persist in UserData\DeveloperMode.cfg.
Vanilla difficulty presets persist with the save.

MASTER DEFAULT RESET
To put every setting back to its default, close the game, open UserData\DeveloperMode.cfg,
set MasterDefaultReset = true, and start the game again. It switches itself back to false.
G3G-Mod-Manager has a Master Default Reset button that does the same thing in game.
Vanilla difficulty presets are stored in the save and are left alone.

UNINSTALL
Delete Mods\DeveloperMode.dll.
