StarBoards 1.0.1
Author: GAM3RGOON
Game: Star Trucker 1.76.0.0
Requires: MelonLoader 0.7.5

Puts your own images on the red "Your Ad Here" billboards, with separate images
for each sector or zone.

INSTALL
1. Install MelonLoader 0.7.5 for Star Trucker if it is not already installed.
2. Copy Mods\StarBoards.dll into:
   Star Trucker\Mods\
3. Launch the game. MelonLoader should log:
   StarBoards 1.0.1 by GAM3RGOON loaded.

HOW TO USE
Press H in a loaded game to open the StarBoards menu. Press H or Esc to close it.
The menu shows your current sector and zone and lets you change the mode, preview
images, reload the image folders, and clear finished billboards.

MODES
Handyman (default) - Take a Handyman Paste Job. The sections you paste show your
                     image, and the finished billboard keeps it. Other billboards
                     keep the red placeholder.
Always             - Every billboard shows your images. If you take a Paste Job,
                     that billboard clears so you can paste it normally.

IMAGE FOLDERS
Put JPG or PNG files in Star Trucker\UserData\StarBoards\
  Sectors\<sector name>\   checked first
  Zones\<zone name>\       checked next
  Default\                 used everywhere else
If all three are empty, billboards keep the game's artwork.
The first time you load a save, StarBoards creates a folder for every zone and
sector that has billboards. Three sample images are placed in Default.
After changing files while playing, use "Reload image folders" in the menu.

IMAGE SIZES
Any size works. For an exact fit:
  Short billboards - 2048 x 1084
  Long billboards  - 2048 x 736
Images are limited to 2048 pixels on the longest side.
Long billboards prefer wide images (2.3:1 or wider) and short billboards prefer
the rest. If a folder has no image of the matching shape, any image in it is used.
With several matching images, billboards get a mix and each keeps the same one.

SETTINGS
Star Trucker\UserData\StarBoards.cfg
  Mode      Handyman or Always.
  KeepDays  In-game days a finished billboard keeps your image. 0 = permanently.
  ImageFit  Fit shows the whole image over a dimmed, blurred background.
            Fill covers the whole billboard and trims the edges.
  MenuKey   Key that opens the menu. Default H.

SAVING
Finished billboards are stored per save slot in UserData\StarBoards\boards.json.
They are saved and loaded together with the game, so a billboard finished after
your last save is gone if you quit without saving. The game's save file is not
modified.

MASTER DEFAULT RESET
To put every setting back to its default, close the game, open UserData\StarBoards.cfg,
set MasterDefaultReset = true, and start the game again. It switches itself back to false.
G3G-Mod-Manager has a Master Default Reset button that does the same thing in game.
Your images and finished billboards are kept.

UNINSTALL
Delete Mods\StarBoards.dll, UserData\StarBoards.cfg, and the UserData\StarBoards folder.
