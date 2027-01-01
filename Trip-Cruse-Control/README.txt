Trip-Cruse-Control 2.4.8
Author: GAM3RGOON
Game: Star Trucker 1.76.0.0
Requires: MelonLoader 0.7.5
Nexus: https://www.nexusmods.com/startrucker/mods/29
Optional: Auto-Dock 1.0.8 or later, Developer Mode 1.1.0 or later

INSTALL
1. Install MelonLoader 0.7.5 for Star Trucker if it is not already installed.
2. Copy Mods\TripCruseControl.dll into:
   Star Trucker\Mods\
3. Launch the game. MelonLoader should log:
   Trip-Cruse-Control 2.4.8 loaded.

HOW TO USE
1. Accept a standard freight job and undock. The trip planner opens once you are in the seat.
   Press T at any time to open it again.
2. Choose how to pick up the trailer:
   Auto   - the autopilot drives to the trailer, reverses in, and hitches it.
   Manual - you hitch the trailer yourself, then press T to start driving.
3. Choose how much the autopilot drives:
   Full auto    - roads, jumps, hitching, stops, and parking in the delivery bay.
   Highway only - roads and jumps. Control returns to you near each bay or stop.
   Your last choices are remembered.
4. Pick a route. Safest, Fastest, and Cheapest each show arrival time, costs, and net profit.
   Routes that are identical are merged into one.
5. Press Approve. The service fee is charged and the route is locked.
6. The approved route is highlighted on the galaxy map. A panel at the bottom center shows
   your speed, the speed limit, the current sector, the current step, the next stop and how
   far it is, jumps left, estimated arrival, and fuel. The title is green while cruise is on
   and uses the HUD colour when it is paused or you have taken over.

NEXT DESTINATION
After a delivery, a popup asks where to go next and the autopilot drives the empty truck there.
Press T with no active job and no trailer to open it at any time, even while docked.
If you have a job, use the Travel button in the job planner.

- Closest lists the nearest place for each service: job board, fuel, shop, black market,
  body shop, paint shop, upgrades, and parking. Fuel moves to the top when it is low.
  Body and paint shops appear once the game unlocks truck customization.
  Parking is listed for the current sector only.
- Browse by zone lists every unlocked sector, nearest first. Pick a sector to see its services,
  or travel to the sector itself.
- The autopilot docks for you or pulls into the stop, then hands control back so you can
  refuel, shop, or pick a job. In Highway only mode it stops nearby.
- When you close the service screen or undock, the popup opens again for the next stop.
  The place you just used is left out of the Closest list. If you accepted a job, the job
  planner opens after you undock.
- Trips take the fastest route, avoid sectors that ban contraband you carry, and refuel on the way if needed.

STORY JOBS
Story jobs are off by default. Turn them on with the Story jobs button in the trip planner,
the Turn on story jobs button shown for a story job, or StoryJobs = true in the config.
The autopilot handles one step of a story job at a time.
- Trailer hauls work like standard jobs, with the same route and pickup choices.
  If the drop bay is not known yet, the autopilot drives to the sector and waits for it there.
- For steps that send you to a sector, a waypoint, a meeting, or a station, the autopilot
  drives there and hands control back nearby. You talk, dock, and do the rest yourself.
- For any other step, such as a quiz or collecting items, the planner tells you to play it yourself.
- Objectives the game is still hiding are ignored.
- If the story changes the destination during a trip, the autopilot reroutes at no extra charge.
- The autopilot pauses during cutscenes and carries on afterwards.
- If a trailer cannot be towed yet or is an unusual load, control returns to you to hitch it.
- With AutoOffer on, the planner offers the next drivable step once any CB conversation has ended.
- Some story jobs have one-off scripted events. When the autopilot cannot handle one,
  it hands control back to you.

CONTROLS
T          Open the planner or destination list, pause the trip, or resume it.
Shift+T    Open the options for a paused trip (resume, cancel, or HUD options).
Driving    Hold any steering, throttle, brake, or roll control to take over.
           This follows your own keyboard, controller, or joystick bindings.
F8         Open or close HUD options.
F9         Show or hide the live debug panel.
F10        Free the mouse to use the tuning sliders while the debug panel is open.

On startup the mod checks your game bindings and warns if T is already used.
Older configs that used G or Z are moved to T.

HUD
- The trip panel sits at the right middle by default, clear of Truck Controls and other
  popups in the top right corner. The title is green while the autopilot is driving or
  jumping, and uses the dash Monitor Colours when the trip is paused or stopped. The current sector name is shown
  on the right of the title row. If you move the panel to the top right, Truck Controls is
  hidden there while the autopilot drives. Your game setting for Truck Controls is not changed.
- The speedometer turns red when you are over the speed limit. Speed and distance follow the
  game's mph or km/h setting. The limit is only shown in sectors that have speed cameras.
- Trip messages appear in the lower middle of the screen.
- HUD options, the planner, and the trip panel follow the truck's Monitor Colours.
  HUD options can switch that to Gold, a darker burnt gold.
- Press F8, or use the HUD options button in the trip planner, the destination list, or the pause menu.
  A live preview shows each change. You can set the position (top right, bottom center,
  bottom right, top center, left middle, right middle), size, and background opacity, and
  switch the speedometer, speed limit, distance, fuel level, progress bar, and key hints
  on or off.
- Separate switches show or hide the HUD in the outside camera, in the driver's seat, and
  while walking in the cab. The speedometer can also be shown in the outside camera when no
  trip is running (off by default).

LEAVING THE SEAT
- You can get up and walk around the cab while the autopilot drives. Turn this off with
  AllowLeavingSeat to have the trip pause when you leave the seat.
- Walking keys do not take over the truck, and driving keys are ignored for a moment after
  you sit back down.
- Starting a new trip requires sitting down. Press T anywhere in the cab to pause or resume.
- If you go outside the truck, the autopilot stops and waits until you come back in.
- Jumps, docking, refueling, shopping, sleeping, hitching, and dropping off all carry on
  while you are out of the seat. If one of them fails, the truck stops and asks you to sit
  down, then carries on once you are back in the seat.
- If the trip ends or pauses while you are out of the seat, the truck brakes to a stop.

SPEED
- The autopilot cruises at 95% of the posted speed limit, read from the sector's speed cameras.
  Change this with SpeedLimitPercent (50 to 100). The limit of the nearest camera ahead on the
  route is used.
- In sectors without speed cameras the truck cruises at about 120 mph.
- The truck brakes early enough to be under a lower limit before it reaches the camera.
- With a trailer the truck tops out at about 115 mph (52 m/s), where the rig still holds a
  steady line, and takes bends more gently at that pace.
- Speed is still limited by the truck's top speed, and the truck still slows for turns,
  traffic, fragile or heavy cargo, and timed deliveries.
- Set FollowSpeedLimit = false to use the fixed CruiseSpeed instead.

ROUTE PLANNING
- Uses the game's real gate distances, warp times, tolls, and fuel prices, including custom game settings.
- Avoids sectors that are too hot, too cold, or too electrically active for the cargo,
  bad weather, and sectors that ban contraband you carry.
- Adds fuel stops before fuel drops below the reserve.
- Adds a supply stop for power cells and air filters before pickup, because stations cannot be
  docked at with a trailer. If supplies may run out mid-haul, the planner warns you.
- For Just in Time jobs and timed story deliveries the autopilot waits before the last jump,
  so it enters the destination sector just after the delivery window opens. It slows down or
  holds short of the gate for a short wait and sleeps at a legal parking spot for a long one.
  If the cab overheats or freezes during that sleep, the autopilot hands control back to you.
- If Developer Mode's No Jump Gate Time Passing option is on, jumps are planned as taking no time.
- Warns when no route can arrive on time.
- Fuel use and travel times from completed trips are saved in UserData\TripCruseControl.learned.txt
  and blended into later estimates. Times for driving at the speed limit are kept separate
  from those for a fixed cruise speed. Delete that file to reset them.

DRIVING WITHOUT A TRAILER
- Steering and throttle are eased in, and the autopilot corrects for sideways sliding
  so the truck holds a steady line.
- Routes use rounded curves, and the truck slows down well before bends.
- If the route starts behind the truck, it turns around on the spot before setting off.
- The final approach into gates, garages, and other stops uses the same gentle steering.

DRIVING WITH A TRAILER
- Steering, throttle, and braking are eased in so the trailer stays in line.
- Routes avoid sharp turns, corners are rounded into wide curves, and the rig slows before them.
- On roads the rig keeps to the middle of its side.
- The rig lines up well before bays, stops, and weigh stations and drives in straight.
  If a retry is needed it loops around in a wide arc.

TRAFFIC
- Each NPC truck and its trailers are tracked as one vehicle, and the autopilot reads
  the route that vehicle plans to take.
- Traffic going the same way is followed at a distance that grows with speed,
  about 180 m at 40 m/s. Change it with FollowDistance. Traffic waiting in a queue is followed too.
- On roads with two or more lanes in your direction, slower traffic is passed in a free lane.
  The truck may speed up to finish the pass, but stays under the speed limit near cameras.
  Turn this off with PassTraffic.
- Between roads, slower traffic is passed only where there is plenty of clear space.
  Turn this off with PassInOpenSpace.
- The autopilot slows or stops for traffic crossing its route and waits longer at busy junctions.
  If traffic does not clear within 25 seconds it moves on. Turn this off with YieldToTraffic.
- Oncoming traffic and large debris are avoided with one steady sideways move.
  Small debris is ignored.

STOPS AND SAFETY
- Jumps use the gate and the jump lever, so normal tolls and gate rules apply.
- The autopilot refuels, buys supplies, and sleeps when required.
- When the game requests a weigh-in, cruise stops and asks GO TO SCALE. Yes diverts to
  the scale, then continues the trip. No skips the scale and keeps the original route.
- Weigh stations are entered from the open end. The one that adds the least distance to the
  route is chosen, and the rig drives out through the barrier afterwards. If you take over
  on the way, resuming continues to the weigh station.
- Routes go around buildings and other large structures. If one still blocks the way,
  the truck stops and looks for another route, and hands control back if there is none.
- Fragile, hazardous, heavy, and multi-trailer loads are driven more gently.
- The trip pauses on a security stop, low oxygen, heavy hull damage, a hull breach,
  overheating, or an empty tank. After a security stop that cruise paused for, it resumes
  itself when the check is finished. Other safety pauses still need T.

FEE
Edit UserData\TripCruseControl.cfg after the first launch.
FeePreset = Default
- Free = no fee
- Five = 5% of the job payout
- Default = 10% of the job payout
- Custom = use CustomFeePercent

Trips without a job are free inside the current sector when shorter than FreeTravelMiles (10).
Otherwise they cost TravelFeePerJump ($100) per jump, or one jump's fee for a longer trip in the
same sector. FeePreset = Free makes these trips free too.

Story hauls with a known payout use the normal percentage. A job with several deliveries
splits its payout between them. All other story trips use the fee for trips without a job.

Only the service fee is charged on approval. The game charges tolls, fuel, supplies, and fines
when they happen. Approval is blocked if you cannot cover the estimated total.
If the autopilot gives up, it refunds the share of the fee for the part of the trip not driven.
Cancelling a trip yourself gives no refund.

OTHER SETTINGS
ActivateKey, HudOptionsKey, DebugKey, AutoOffer, OfferNextDestination, ShowHud, ShowDebug, UseCreditLimit,
FollowSpeedLimit, SpeedLimitPercent, AllowLeavingSeat, CruiseSpeed (m/s), SteerGain, LookAhead, TurnSlowdown, FollowDistance (0.5 to 3), FuelReserve,
PassTraffic, PassInOpenSpace, YieldToTraffic, StoryJobs.
The HUD options are saved as HudPosition, HudSize, HudOpacity, the other Hud* switches,
SpeedometerWithoutTrip, and HudFollowMonitorColours.

If one bay keeps failing, add a correction to UserData\TripCruseControl.bays.txt.
The log line for the failure includes the sector and bay name to use.

AUTO-DOCK
With Auto-Dock 1.0.8 or later installed, its popup stays hidden during a trip and it handles
docking for supply stops and destinations. Without it, the game's normal docking rules are used,
and you are asked to dock yourself when those rules block it.

LIMITS
Standard freight jobs, optional story jobs, and travel without a trailer. Handyman, courier,
mining, defense, and other special jobs are not supported.

MASTER DEFAULT RESET
To put every setting back to its default, close the game, open UserData\TripCruseControl.cfg,
set MasterDefaultReset = true, and start the game again. It switches itself back to false.
G3G-Mod-Manager has a Master Default Reset button that does the same thing in game.

UNINSTALL
Delete Mods\TripCruseControl.dll.
UserData\TripCruseControl.* files can also be deleted.
