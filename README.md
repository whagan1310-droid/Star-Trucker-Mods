# Star Trucker Mods

Unofficial MelonLoader mods for Star Trucker by GAM3RGOON.

Game: Star Trucker 1.76.0.0  
Requires: MelonLoader 0.7.5  
Platform: PC / keyboard

These mods are free and unofficial. They are not made by Monster and Monster or Raw Fury.

## Mods

| Mod | Version | What it does |
| --- | --- | --- |
| [Auto-Dock](Auto-Dock/AutoDock/README.txt) | 1.0.10 | Helps line up and dock the truck |
| [Cab Custom'z](Cab-Custom'z/CabCustomz/README.txt) | 1.0.22 | Adds Star Strips and cab art |
| [Developer Mode](DeveloperMode/README.txt) | 1.2.3 | In-game developer tools |
| [G3G-Mod-Manager](G3G-Mod-Manager/README.txt) | 1.0.1 | In-game mod manager |
| [StarBoards](StarBoards/README.txt) | 1.0.1 | Custom billboards |
| [Star-Cab-Master](Star-Cab-Master/README.txt) | 1.0.0 | Cab climate, dock recovery, and related cab tools |
| [Star-CB](Star-CB/README.txt) | 1.0.0 | Quick CB mic pickup |
| [Trip-Cruse-Control](Trip-Cruse-Control/README.txt) | 2.4.7 | Trip cruise and driving assist |
| [What-LogBook](What-LogBook/README.txt) | 1.0.4 | Log book overlay |

Each mod folder has its own `README.txt` with install and use steps.

## Install

1. Install MelonLoader 0.7.5 for Star Trucker.
2. Download the zip for the mod you want from the [Releases](https://github.com/whagan1310-droid/Star-Trucker-Mods/releases) page.
3. Open the zip and copy everything in `Mods` into `Star Trucker\Mods\`.
4. Copy `README.txt` if you want the local notes.
5. Start the game.

G3G-Mod-Manager is optional. It can turn the other mods on and off from the main menu or pause menu.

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
