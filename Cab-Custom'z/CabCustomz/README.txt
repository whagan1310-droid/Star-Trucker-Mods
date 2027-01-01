Cab Custom'z 1.0.22
Author: GAM3RGOON
Game: Star Trucker 1.76.0.0
Requires: MelonLoader 0.7.5

This package adds Cab Custom'z Star Strips: THE CAPN, THE-CAPN-MY-CAPN, and G-3-G.
Windscreens load from Mods\CabCustomz\strips.json and the strips folder.
Truck liveries load from Mods\CabCustomz\liveries.json and the liveries folder.
This build ships the three current Star Strips. The livery manifest is ready for later original art.

INSTALL
1. Install MelonLoader 0.7.5 for Star Trucker if it is not already installed.
2. Copy Mods\CabCustomz.dll into:
   Star Trucker\Mods\
3. Copy Mods\CabCustomz\ into:
   Star Trucker\Mods\
   That folder holds strips.json, liveries.json, strip atlases, and thumbnails.
4. Launch the game. MelonLoader should log:
   Cab Custom'z 1.0.22 loaded.

HOW TO USE
1. Load a new game or a saved game.
2. Dock and open cab customization.
3. Open Star Strips.
4. Select THE CAPN, THE-CAPN-MY-CAPN, or G-3-G. Vanilla Star Strips stay in the list.
5. Apply the selected strip to use it on the truck.

ADD A NEW STAR STRIP WITHOUT A REBUILD
1. Paint a 2048x2048 color atlas.
2. Make a 512x512 thumbnail.
3. Copy both files into Star Trucker\Mods\CabCustomz\strips\
4. Add one row to strips.json with id, displayName, description, atlas, thumbnail, and sortOrder.
5. Restart the game.

ADD A TRUCK LIVERY WITHOUT A REBUILD
1. Paint a 4096x4096 color livery. Keep unused UV islands transparent.
2. Make a 680x256 thumbnail.
3. Copy both files into Star Trucker\Mods\CabCustomz\liveries\
4. Add one row to liveries.json with id, displayName, description, texture, thumbnail, sortOrder, and isSDF.
5. Restart the game.
Custom truck liveries rewrite to the vanilla carrier StarTruck_Basic_10, then swap the live texture.
Trailer liveries are not included in this pass.

THE CAPN uses The Capn wordmark from capn3, with the Capn skull from capn2
only at the windscreen center.
THE-CAPN-MY-CAPN keeps that same center lockup and adds capn4 beside the skull.
G-3-G uses this windscreen layout:
- Front center: g3g-2.jpg, g3g.jpg, g3g-2.jpg
- Wrap bands: blank
- Left and right side windows: MonsterAndMonster1.png, Gam3rGoon-logo.jpg
Images are resized to fit each Star Strip band.
The menu thumbnails are 512x512.

MANUAL TEST
- Load a save, open cab customization, Star Strips.
- Confirm THE CAPN, THE-CAPN-MY-CAPN, and G-3-G appear and vanilla strips still work.
- Confirm G-3-G shows g3g-2, g3g, g3g-2 across the windscreen center.
- Confirm G-3-G shows blank wrap bands and Monster & Monster plus Gam3rGoon on both side windows.
- Confirm the game stays smooth while a custom strip is equipped.
- Check MelonLoader\Latest.log for texture or material errors.

MASTER DEFAULT RESET
To put every setting back to its default, close the game, open UserData\CabCustomz.cfg,
set MasterDefaultReset = true, and start the game again. It switches itself back to false.
G3G-Mod-Manager has a Master Default Reset button that does the same thing in game.
A save that already has a custom strip or livery equipped keeps it. Change those in the game's customization menu.

UNINSTALL
Delete Mods\CabCustomz.dll and Mods\CabCustomz\.
UserData\CabCustomz.cfg can also be deleted.
If an older Cab Cuztum'z install is still present, also delete
Mods\CabCuztumz.dll, Mods\CabCuztumz\, and UserData\CabCuztumz.cfg.
