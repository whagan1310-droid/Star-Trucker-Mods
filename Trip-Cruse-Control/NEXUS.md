# Trip-Cruse-Control — Nexus page

Live page: https://www.nexusmods.com/startrucker/mods/29

File ID: 8784534
Unique Mod ID: 29390461206557
Short Unique File ID: 3tDYINmkI

Paste the marked blocks into the Nexus Add a Mod form. This file does not publish the page.

## First page: Create your draft mod page

Fill this page first, then click Create draft.

- Mod Name: Trip-Cruse-Control
- Short description: paste the short description block below. Nexus allows 350 characters or less.
- Game: Star Trucker
- Category: Miscellaneous

Star Trucker currently lists Miscellaneous as the mod category.

## Later form fields

- Version: 2.4.8
- Author: GAM3RGOON
- Language: English
- Tags: Gameplay, Quality of Life
- Game version: 1.76.0.0
- Requirements:
  - Off-site: MelonLoader 0.7.5 — https://melonwiki.xyz/#/
  - Notes: Install MelonLoader for Star Trucker before this mod.
  - Optional: Auto-Dock 1.0.8 or later
  - Optional: Developer Mode 1.1.0 or later
- File to upload: Trip-Cruse-Control-2.4.8.zip
- Images to upload: a header image, plus in-game shots of the trip planner, HUD, and destination list when you have them

## Permissions

Free to use. Credit GAM3RGOON. Do not reupload this mod without asking. The source repo stays under the MIT license.

## Short description

Paste this into the short description box. 190 of 350 characters.

```text
Autopilot for Star Trucker freight jobs. Press T to plan a route, then let the truck drive, jump, hitch, and park. Highway only or full auto. Optional story jobs and travel to the next stop.
```

## Detailed description

Paste this into the Full description box. It matches the Nexus headings: Description, Installation instructions, Main features, Requirements, and Shout outs.

```text
[size=4][b]Description[/b][/size]
Trip-Cruse-Control adds an autopilot for Star Trucker. Accept a standard freight job, undock, and sit down. The trip planner opens. Press T at any time to open it again.

Choose Auto or Manual trailer pickup, then Full auto or Highway only. Pick Safest, Fastest, or Cheapest. Each route shows arrival time, costs, and net profit. Press Approve to lock the route and charge the service fee.

Full auto drives the roads, jumps, hitching, stops, and parking in the delivery bay. Highway only drives the roads and jumps, then returns control near each bay or stop. Your last choices are remembered.

The approved route is highlighted on the galaxy map. A trip panel shows speed, the speed limit, the current sector, the current step, the next stop, jumps left, estimated arrival, and fuel.

After a delivery, a popup asks where to go next. Press T with no active job and no trailer to open that list, even while docked. Closest lists the nearest job board, fuel, shop, black market, body shop, paint shop, upgrades, and parking. Browse by zone lists unlocked sectors.

Story jobs are off by default. Turn them on in the trip planner or with StoryJobs = true in UserData\TripCruseControl.cfg. The autopilot handles one story step at a time. Trailer hauls work like standard jobs. For a sector, waypoint, meeting, or station, it drives there and hands control back nearby. Quizzes, item collection, and other steps stay with you.

Hold a steering, throttle, brake, or roll control to take over. T pauses or resumes. Shift+T opens the paused-trip options. F8 opens HUD options. F9 shows the debug panel. F10 frees the mouse while that panel is open.

You can walk around the cab while the autopilot drives. If you go outside the truck, it stops and waits. Starting a new trip requires sitting down.

The default service fee is 10% of the job payout. FeePreset can be Free, Five, Default, or Custom. Trips without a job are free inside the current sector when shorter than 10 miles. Otherwise they cost $100 per jump. Only the service fee is charged on approval. Tolls, fuel, supplies, and fines are charged by the game when they happen.

Standard freight jobs, optional story jobs, and travel without a trailer are supported. Handyman, courier, mining, defense, and other special jobs are not supported.

[size=4][b]Installation instructions[/b][/size]
1. Get MelonLoader from the official wiki: https://melonwiki.xyz/#/
2. Install the Microsoft Visual C++ 2015-2019 Redistributable, 64-bit.
3. Install the .NET 6 Desktop Runtime, x64.
4. Close Star Trucker.
5. Run the MelonLoader installer. If Star Trucker is not listed, click Add Game Manually and pick Star Trucker.exe.
6. Select MelonLoader 0.7.5. Do not turn on Nightly builds.
7. Click Install.
8. Start the game once from Steam, then close it.
9. Download Trip-Cruse-Control-2.4.8.zip and copy Mods\TripCruseControl.dll into:
...\SteamLibrary\steamapps\common\Star Trucker\Mods
10. Start the game from Steam.

On Steam: right-click Star Trucker, then Manage, then Browse local files.

After install, the file should sit here:
...\Star Trucker\Mods\TripCruseControl.dll

Settings appear after the first launch in:
...\Star Trucker\UserData

Do not put the DLL in UserData.

MelonLoader should log:
Trip-Cruse-Control 2.4.8 loaded.

Optional: install Auto-Dock 1.0.8 or later if you want that mod to handle docking during a trip.

[size=4][b]Main features[/b][/size]
- Trip planner opened with T after a freight job is accepted
- Auto or Manual trailer pickup
- Full auto or Highway only driving
- Safest, Fastest, and Cheapest routes with time, cost, and profit
- Galaxy map highlight and a trip HUD
- Next-destination travel after a delivery
- Optional story-job autopilot, one step at a time
- Speed-limit cruise, traffic following, passing, and yielding
- Weigh-station requests, fuel stops, and timed-delivery waits
- Walk the cab while the autopilot drives
- Service fee presets, including Free
- Works with Auto-Dock when that mod is installed
- Master Default Reset

[size=4][b]Requirements[/b][/size]
MelonLoader 0.7.5
https://melonwiki.xyz/#/

Star Trucker 1.76.0.0

Optional:
Auto-Dock 1.0.8 or later
Developer Mode 1.1.0 or later

[size=4][b]Shout outs[/b][/size]
[color=#D4D4D8]Author: GAM3RGOON
Thanks to the MelonLoader team.
This is a free unofficial mod. It is not made by Monster and Monster or Raw Fury.[/color]
```

## Images

- Header image: add one when you have it
- In-game screenshots: trip planner, trip HUD, and the next-destination list

## Changelog

- 2.4.8: Adds the Nexus page link so Mod Manager can open https://www.nexusmods.com/startrucker/mods/29
- 2.4.7: Autopilot for freight jobs, optional story jobs, next-destination travel, trip HUD, and route planning.
