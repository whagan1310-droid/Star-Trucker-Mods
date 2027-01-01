What-LogBook 1.0.4
Author: GAM3RGOON
Game: Star Trucker 1.76.0.0
Requires: MelonLoader 0.7.5

INSTALL
1. Install MelonLoader 0.7.5 for Star Trucker if it is not already installed.
2. Copy Mods\WhatLogBook.dll into:
   Star Trucker\Mods\
3. Launch the game. MelonLoader should log:
   What-LogBook 1.0.4 loaded.

WHAT THE WORK LOG NAMES ARE
- Driver Handle is the Steam / platform display name. The Work Log reads it for display only. It is not stored in the save, and it is not the CB radio handle.
- Vehicle Plate is the truck license plate label. The default plate is Lucky-J. The same label is saved with the truck, shown on the physical plate, and can already be edited at a dock through License Plate customization.
- The CB radio is a separate cab interactable used for NPC chatter. It does not use Driver Handle or Vehicle Plate.
- Neither field is used for fines, police, jobs, or radio checks.

HOW TO USE
1. Load a new game or a saved game.
2. Open the Log Book. The What-LogBook overlay appears while the Log Book is on screen.
3. Click a field, type a Driver Handle and Vehicle Plate, then click Apply. Backspace deletes characters and stays in the field. Esc, Hide, or L closes the overlay so you can leave the Log Book. While a field is selected, L types the letter instead of hiding the overlay. Click outside the fields to use L to hide.
4. Driver Handle changes only the Work Log text. The Steam name stays the same.
5. Vehicle Plate updates the Work Log and the real truck plate, then saves with the game.
6. Click Reset to vanilla to clear both overrides. Driver Handle returns to the Steam name. Vehicle Plate returns to the plate that was on the truck when the save loaded.
7. Press L to hide or show the overlay while the Log Book is open.
8. Leave a field empty to keep the current vanilla value.

CONFIG
Edit UserData\WhatLogBook.cfg after the first launch.

DriverHandle =
- Work Log driver handle. Empty keeps the Steam / platform name.
- Maximum 32 characters.

VehiclePlate =
- Truck license plate label. Empty keeps the current plate.
- Maximum 12 characters so the physical plate stays readable.

ToggleKey = L
- Hides or shows the overlay while the Log Book is open.

MANUAL TEST
- Open the Log Book and confirm the overlay appears.
- Change Driver Handle and confirm only the Work Log text changes.
- Change Vehicle Plate and confirm the Work Log and the truck plate both update.
- Save, reload, and confirm the plate is still the custom value.
- Reset to vanilla and confirm Driver Handle returns to the Steam name.
- Check MelonLoader\Latest.log for errors.

MASTER DEFAULT RESET
To put every setting back to its default, close the game, open UserData\WhatLogBook.cfg,
set MasterDefaultReset = true, and start the game again. It switches itself back to false.
G3G-Mod-Manager has a Master Default Reset button that does the same thing in game.
A custom plate already saved on the truck stays until you change it again.

UNINSTALL
Delete Mods\WhatLogBook.dll.
UserData\WhatLogBook.cfg can also be deleted.
A custom plate already saved on the truck stays until you change it again at a dock or with this mod.
