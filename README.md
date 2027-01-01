# Star Trucker Mods

Unofficial MelonLoader mods for Star Trucker by GAM3RGOON.

These are free PC mods for Star Trucker. They add cab tools, driving helpers, cab art, billboards, a log book, and an in-game mod manager. They are not made by Monster and Monster or Raw Fury.

Game: Star Trucker 1.76.0.0  
Requires: MelonLoader 0.7.5  
Platform: PC / keyboard

## Mods

| Mod | Version | What it does |
| --- | --- | --- |
| [Auto-Dock](Auto-Dock/AutoDock/README.txt) | 1.0.11 | Helps line up and dock the truck. [Nexus](https://www.nexusmods.com/startrucker/mods/30) |
| [Cab Custom'z](Cab-Custom'z/CabCustomz/README.txt) | 1.0.22 | Adds Star Strips and cab art |
| [Developer Mode](DeveloperMode/README.txt) | 1.2.4 | In-game developer tools. [Nexus](https://www.nexusmods.com/startrucker/mods/28) |
| [G3G-Mod-Manager](G3G-Mod-Manager/README.txt) | 1.0.2 | In-game mod manager. [Nexus](https://www.nexusmods.com/startrucker/mods/27) |
| [StarBoards](StarBoards/README.txt) | 1.0.1 | Custom billboards |
| [Star-Cab-Master](Star-Cab-Master/README.txt) | 1.0.0 | Cab climate, dock recovery, and related cab tools |
| [Star-CB](Star-CB/README.txt) | 1.0.1 | Quick CB mic pickup. [Nexus](https://www.nexusmods.com/startrucker/mods/33) |
| [Trip-Cruse-Control](Trip-Cruse-Control/README.txt) | 2.4.8 | Trip cruise and driving assist. [Nexus](https://www.nexusmods.com/startrucker/mods/29) |
| [What-LogBook](What-LogBook/README.txt) | 1.0.4 | Log book overlay |

Each mod folder has its own `README.txt` with use steps.

## Install

### 1. Install MelonLoader

Get MelonLoader from the official wiki: [https://melonwiki.xyz/#/](https://melonwiki.xyz/#/)

1. Install the Microsoft Visual C++ 2015-2019 Redistributable, 64-bit.
2. Install the [.NET 6 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/6.0), x64. Star Trucker needs this.
3. Download the MelonLoader installer from the official wiki.
4. Close Star Trucker.
5. Run the installer. If Star Trucker is not listed, click **Add Game Manually** and pick `Star Trucker.exe`.
6. Select MelonLoader **0.7.5**. Do not turn on Nightly builds.
7. Click **Install**.
8. Start the game once from Steam, then close it. MelonLoader will create the `Mods` and `UserData` folders.

On Steam, you can find the game folder with: right-click Star Trucker > **Manage** > **Browse local files**.

### 2. Find the game folder

The game folder looks like this:

`...\SteamLibrary\steamapps\common\Star Trucker`

Example:

`E:\SteamLibrary\steamapps\common\Star Trucker`

![Star Trucker game folder after MelonLoader is installed](docs/star-trucker-game-folder.png)

Two folders matter for these mods:

| Folder | What goes here |
| --- | --- |
| `...\Star Trucker\Mods` | Mod files. Put the `.dll` files here. |
| `...\Star Trucker\UserData` | Mod settings. MelonLoader creates `.cfg` files here after the first launch. Do not put mod DLLs in this folder. |

### 3. Install a mod

1. Download the zip for the mod you want from the [Releases](https://github.com/whagan1310-droid/Star-Trucker-Mods/releases) page.
2. Open the zip.
3. Copy everything inside the zip's `Mods` folder into:

   `...\SteamLibrary\steamapps\common\Star Trucker\Mods`

4. Start the game from Steam.

Most mods are one file, such as `StarCB.dll`. After install, that file should sit here:

`...\Star Trucker\Mods\StarCB.dll`

Cab Custom'z also needs its extra folder:

```text
...\Star Trucker\Mods\CabCustomz.dll
...\Star Trucker\Mods\CabCustomz\
```

### 4. Settings

After the first launch, settings files appear in:

`...\SteamLibrary\steamapps\common\Star Trucker\UserData`

Examples:

```text
...\Star Trucker\UserData\AutoDock.cfg
...\Star Trucker\UserData\StarCB.cfg
...\Star Trucker\UserData\G3GModManager.cfg
```

Edit those files only while the game is closed, unless the mod README says otherwise.

G3G-Mod-Manager is optional. It can turn the other mods on and off from the main menu or pause menu.

## File structure

After MelonLoader and these mods are installed, the folders look like this:

```text
...\SteamLibrary\steamapps\common\Star Trucker\
    Star Trucker.exe
    MelonLoader\
    Mods\
        AutoDock.dll
        CabCustomz.dll
        CabCustomz\
        DeveloperMode.dll
        G3GModManager.dll
        StarBoards.dll
        StarCabMaster.dll
        StarCB.dll
        TripCruseControl.dll
        WhatLogBook.dll
    Plugins\
    UserData\
        AutoDock.cfg
        CabCustomz.cfg
        DeveloperMode.cfg
        G3GModManager.cfg
        StarBoards.cfg
        StarCabMaster.cfg
        StarCB.cfg
        TripCruseControl.cfg
        WhatLogBook.cfg
    UserLibs\
    Star Trucker_Data\
```

You only copy files into `Mods`. `UserData` fills in after you start the game.

## Build

You need the .NET 6 SDK, Star Trucker, and MelonLoader 0.7.5.

The project files default to:

`E:\SteamLibrary\steamapps\common\Star Trucker`

If the game is somewhere else, pass `GameDir`:

```powershell
dotnet build ".\Auto-Dock\AutoDock\AutoDock.csproj" -c Release -p:GameDir="D:\SteamLibrary\steamapps\common\Star Trucker"
```

Build one mod:

```powershell
dotnet build ".\Star-CB\StarCB.csproj" -c Release
```

Build all 9:

```powershell
dotnet build ".\Auto-Dock\AutoDock\AutoDock.csproj" -c Release
dotnet build ".\Cab-Custom'z\CabCustomz\CabCustomz.csproj" -c Release
dotnet build ".\DeveloperMode\DeveloperMode.csproj" -c Release
dotnet build ".\G3G-Mod-Manager\G3GModManager.csproj" -c Release
dotnet build ".\StarBoards\StarBoards.csproj" -c Release
dotnet build ".\Star-Cab-Master\StarCabMaster.csproj" -c Release
dotnet build ".\Star-CB\StarCB.csproj" -c Release
dotnet build ".\Trip-Cruse-Control\TripCruseControl.csproj" -c Release
dotnet build ".\What-LogBook\WhatLogBook.csproj" -c Release
```

The built DLL is in that project's `bin\Release` folder. Copy it into `Star Trucker\Mods\`. Cab Custom'z also needs the files from `CabCustomz\Assets` copied into `Star Trucker\Mods\CabCustomz\`.

## License

MIT. See [LICENSE](LICENSE).
