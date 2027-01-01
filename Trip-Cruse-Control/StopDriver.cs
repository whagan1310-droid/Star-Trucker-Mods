using System;
using System.Collections.Generic;
using Il2Cpp;
using UnityEngine;

namespace TripCruseControl;

// Drives to a zone, lines up, and stops inside it. Shared by fuel, parking, and weigh stops.
internal sealed class ZoneApproach
{
    public Vector3 Center, Dir, Up, Target;
    private int _phase;
    private float _t;

    // The open side of a garage that is closed at the back.
    public static Vector3 OpenSide(Vector3 center, Quaternion rot)
    {
        Vector3 f = rot * Vector3.forward, r = rot * Vector3.right, best = f; float bs = -1f;
        foreach (var d in new[] { f, -f, r, -r })
        {
            float s = Maneuver.FreeRun(center, d, 200f) + (Mathf.Abs(Vector3.Dot(d, f)) > 0.5f ? 10f : 0f);
            if (s > bs) { bs = s; best = d; }
        }
        return best;
    }

    public ZoneApproach(Collider c, Transform t, string id, bool wholeRig, bool garage = false)
    {
        Maneuver.Zone(c, t, id, out Center, out Quaternion rot, out Vector3 half);
        Up = rot * Vector3.up;
        bool tow = GameAccess.Truck.HitchedTrailersCount > 0;
        float run = (tow ? 120f : 80f) + Maneuver.RigLength();
        Dir = garage ? -OpenSide(Center, rot) : Maneuver.ChooseEntry(Center, rot, half, run, id);
        run = Mathf.Clamp(Maneuver.FreeRun(Center, -Dir, run + 20f) - 20f, 40f, run);
        float along = Mathf.Abs(Vector3.Dot(Dir, rot * Vector3.forward)) > 0.7f ? half.z : half.x;
        float off = wholeRig ? Mathf.Min(Maneuver.RigCenterOffset(), Mathf.Max(0f, along - 16f)) : 0f;
        Target = Center + Dir * off;
        Log.Info($"Zone {id} center={Center} half={half} dir={Dir}");
        if (Maneuver.Lined(Center, Dir, run + 150f)) { HighwayDriver.Reset(); _phase = 1; }
        else HighwayDriver.Go(Center - Dir * run, Up, null, 16f, tow ? 10f : 6f, Dir);
    }

    public bool Moving => _phase < 2;
    public bool Near(float d) => _phase > 0 || HighwayDriver.Remaining < d;

    // 0 moving, 1 stopped at target, -1 gave up
    public int Tick(float dt)
    {
        _t += dt;
        if (_phase == 0)
        {
            if (HighwayDriver.Tick(dt, 20f) || (HighwayDriver.Remaining < 200f && Maneuver.Lined(Center, Dir, 400f, 80f))) { HighwayDriver.Reset(); _phase = 1; _t = 0f; }
            return 0;
        }
        if (_phase == 1)
        {
            if (Maneuver.Follow(Target, Dir, Up, false, 12f / HighwayDriver.Care, dt, 3f)) { _phase = 2; _t = 0f; }
            else if (_t > 90f) return -1;
            return 0;
        }
        return Maneuver.Stop(dt) || _t > 10f ? 1 : 0;
    }
}

internal static class Screens
{
    public static void Close(Il2Cppcom.monsterandmonster.Menu.ScreenController s)
    {
        try { s.OnCancelButton(); } catch (Exception ex) { Log.Error("Close screen", ex); }
    }
    public static void ForceClose(Il2Cppcom.monsterandmonster.Menu.ScreenController s)
    {
        try { s.TriggerScreenBack(); } catch (Exception ex) { Log.Error("Force close screen", ex); }
    }
}

internal enum DockStep { Moving, Near, Docked, Blocked }

// Drives up to a docking bay and docks. Shared by supply stops and destination trips.
internal sealed class DockApproach
{
    public readonly DockingBay Bay;
    public string Why = "";
    public string Status;
    private int _phase, _tries;
    private float _t, _retry;
    private bool _waitSeat;

    public DockApproach(DockingBay bay, string what)
    {
        Bay = bay; Status = "Driving to " + what;
        HighwayDriver.Go(ApproachPoint(bay, 120f), Hitch(bay).up, null, 15f, 0f);
    }

    public bool Docking => _phase == 2;

    private static Transform Hitch(DockingBay b) => b.HitchPoint != null ? b.HitchPoint.transform : b.transform;

    public static Vector3 ApproachPoint(DockingBay b, float dist)
    {
        var hp = Hitch(b);
        return GameAccess.ToWorld(hp.position) + hp.forward * dist;
    }

    public static bool Free(DockingBay b) =>
        b != null && b.m_state != DockingBay.State.Docked
        && (b.BayAvailability == DockingBay.Availability.Available || (b.BayAvailability == DockingBay.Availability.ManagedByStation && b.HasPermissionToDock()));

    private void Next(int phase, string status) { _phase = phase; _t = 0f; Status = status; Log.Info("Docking: " + status); }
    private DockStep Blocked(string why) { Why = why; return DockStep.Blocked; }

    public DockStep Tick(float dt, bool highwayOnly)
    {
        var truck = GameAccess.Truck;
        _t += dt;
        switch (_phase)
        {
            case 0:
                if (highwayOnly && HighwayDriver.Remaining < 200f) return DockStep.Near;
                if (HighwayDriver.Tick(dt, 20f)) { HighwayDriver.Reset(); Next(1, "Slowing for docking"); }
                break;
            case 1:
            {
                if (Pilot.Engaged && !Maneuver.Stop(dt) && _t < 10f) break;
                if (_t < 1.5f) break;
                if (_waitSeat)
                {
                    if (!GameAccess.Seated) { Status = "Sit down to dock"; return DockStep.Moving; }
                    _waitSeat = false; _t = 0f; Status = "Slowing for docking"; break;
                }
                _retry -= dt;
                if (_retry > 0f) break;
                Pilot.Release();
                string why = AutoDockLink.Request(Bay);
                if (why != null)
                {
                    // Docking is briefly refused right after undocking.
                    if (++_tries < 6 && (why.IndexOf("moment", StringComparison.OrdinalIgnoreCase) >= 0 || why.Contains("PrevDockedTimer") || why.Contains("TooFast") || why.StartsWith("Slow down")))
                    { _retry = 2.5f; break; }
                    if (SeatWatch.Learn(SeatNeed.Dock)) { _waitSeat = true; _tries = 0; Hud.Toast("Sit down to dock. The autopilot will carry on.", 6f); break; }
                    return Blocked(why);
                }
                Next(2, "Auto docking");
                break;
            }
            default:
                if (truck.IsDocked) return DockStep.Docked;
                if (_t > 15f && !Pilot.DockingActive && !Bay.m_autoDocking) return Blocked("Docking stopped");
                if (_t > 180f) return Blocked("Docking took too long");
                break;
        }
        return DockStep.Moving;
    }
}

// Leaves a docking bay and hands back to the autopilot once clear.
internal sealed class Undock
{
    private float _t, _sub, _free;

    public Undock(float delay = 4f) { _sub = 4f - delay; }

    // 0 working, 1 undocked, -1 gave up
    public int Tick(float dt)
    {
        _t += dt;
        if (!GameAccess.Truck.IsDocked)
        {
            _free += dt;
            if (_free <= 3f) return 0;
            if (!Pilot.Engaged) Pilot.Engage();
            return 1;
        }
        _sub += dt;
        if (_sub > 4f)
        {
            _sub = 0f;
            var choice = GameAccess.ActiveScreen<DockedChoiceScreen>();
            if (choice != null) choice.OnContinueButton();
            else if (Maneuver.LeverState == MaglockLever.HitchState.Hitched) Maneuver.PullLever();
        }
        return _t > 30f ? -1 : 0;
    }
}

internal sealed class UndockDriver : Driver
{
    private readonly Undock _u = new Undock(0.5f);
    public override bool ServicesScreens => true;
    public UndockDriver() { Status = "Undocking"; Pilot.Release(); }
    protected override StepResult Run(float dt)
    {
        int r = _u.Tick(dt);
        return r > 0 ? StepResult.Done : r < 0 ? Ask("Undock from the station") : StepResult.Running;
    }
}

internal sealed class StopDriver : Driver
{
    private readonly PlannedStop _stop;
    private readonly JobTripInfo _job;
    private readonly bool _highwayOnly;
    private AmenityTriggerZone _zone;
    private DockApproach _dock;
    private Undock _undock;
    private ZoneApproach _go;
    private readonly HashSet<IntPtr> _tried = new HashSet<IntPtr>();
    private long _sleepUntil, _sleptAt;
    private bool _acted, _restricted;
    private int _closes;
    private float _sub;

    public override bool ServicesScreens => true;
    private float _fuelBefore = float.MaxValue;

    public override SeatNeed Needs
    {
        get
        {
            if (Phase == 20) return _stop.Kind == StopKind.Fuel ? SeatNeed.Fuel : _stop.Kind == StopKind.Sleep ? SeatNeed.Sleep : SeatNeed.Shop;
            if (_highwayOnly) return SeatNeed.None;
            if (Phase == 10) return _dock != null && !_dock.Docking ? SeatNeed.Dock : SeatNeed.None;
            bool before = (Phase == 1 && _go != null && _go.Moving) || (Phase == 2 && _stop.Kind == StopKind.Sleep && _zone == null);
            if (!before) return SeatNeed.None;
            return _stop.Kind == StopKind.Fuel ? SeatNeed.Fuel : _stop.Kind == StopKind.Sleep ? SeatNeed.Sleep : SeatNeed.Shop;
        }
    }

    public StopDriver(PlannedStop stop, JobTripInfo job, bool highwayOnly) { _stop = stop; _job = job; _highwayOnly = highwayOnly; }

    private AmenityTriggerZone FindZone(StationAmenity type)
    {
        AmenityTriggerZone best = null; float bd = float.MaxValue;
        foreach (var z in GameAccess.FindAll<AmenityTriggerZone>())
        {
            if (z == null || z.amenityType != type || _tried.Contains(z.Pointer)) continue;
            float d = Vector3.Distance(GameAccess.TruckWorld, GameAccess.WorldOf(z));
            if (d < bd) { bd = d; best = z; }
        }
        return best;
    }

    private static DockingBay FindShopDock()
    {
        DockingBay best = null; float bd = float.MaxValue;
        var bays = DockingBay.AllActiveBays;
        for (int i = 0; bays != null && i < bays.Count; i++)
        {
            var b = bays[i];
            if (b == null || b.AmenityType != StationAmenity.Shop || !DockApproach.Free(b)) continue;
            float d = Vector3.Distance(GameAccess.TruckWorld, GameAccess.WorldOf(b));
            if (d < bd) { bd = d; best = b; }
        }
        return best;
    }

    private void Approach(AmenityTriggerZone z, string what)
    {
        _zone = z; _tried.Add(z.Pointer);
        _go = new ZoneApproach(z.m_collider, z.transform, z.name, _stop.Kind == StopKind.Sleep);
        Next(1, "Driving to " + what);
    }

    protected override StepResult Run(float dt)
    {
        switch (_stop.Kind)
        {
            case StopKind.Fuel: return Fuel(dt);
            case StopKind.Sleep: return Sleep(dt);
            default: return Supply(dt);
        }
    }

    private StepResult Drive(float dt, string ask)
    {
        if (_highwayOnly && _go.Near(250f)) { _stop.Done = true; return Ask(ask); }
        int r = _go.Tick(dt);
        if (r < 0) return Fail("Could not reach the stop");
        if (r > 0) { _acted = false; _closes = 0; _sub = 0f; Next(2, "Waiting at the stop"); }
        return StepResult.Running;
    }

    // SeatWatch holds the truck here until the driver sits down.
    private StepResult WaitForDriver(float dt, int next)
    {
        if (Pilot.Engaged) Pilot.Hold(dt);
        _sub = 0f; _acted = false;
        Next(next, "Waiting at the stop");
        return StepResult.Running;
    }

    private bool OpenTerminal(float dt)
    {
        _sub += dt;
        var term = TruckAmenityTerminal.instance;
        if (term != null && term._terminalActive && _sub > 2f) { _sub = -4f; term.ShowAmenityScreen(); return true; }
        return false;
    }

    private void CloseStep(Il2Cppcom.monsterandmonster.Menu.ScreenController s, float dt)
    {
        _sub += dt;
        if (_sub < 1.5f) return;
        _sub = 0f;
        if (_closes++ < 2) Screens.Close(s); else Screens.ForceClose(s);
    }

    // ---------- Fuel ----------
    private StepResult Fuel(float dt)
    {
        var screen = Phase >= 2 ? GameAccess.ActiveScreen<RefuelScreen>() : null;
        switch (Phase)
        {
            case 0:
            {
                if (GameAccess.FuelFraction > 0.95f) return StepResult.Done;
                var z = FindZone(StationAmenity.FuelPump);
                if (z == null) return _tried.Count > 0 ? Ask("Refuel the truck") : Skip("No fuel pump found here");
                Approach(z, "the fuel pump");
                break;
            }
            case 1: return Drive(dt, "Refuel the truck");
            case 20: return WaitForDriver(dt, 2);
            case 2:
                Pilot.Hold(dt);
                if (screen != null) { _sub = 0f; Next(3, "Refueling"); break; }
                OpenTerminal(dt);
                if (Timer > 15f && SeatWatch.Learn(SeatNeed.Fuel)) { _tried.Clear(); Next(20, "Waiting for the driver"); break; }
                if (Timer > 15f)
                {
                    Log.Warn($"Fuel pump did not open (in={_zone.m_truckInTrigger} full={_zone.m_truckFullyInTrigger} active={_zone.m_amenityActive}).");
                    if (_tried.Count >= 2) { _stop.Done = true; return Ask("Refuel the truck"); }
                    Next(0, "Trying another fuel pump");
                }
                break;
            case 3:
            {
                if (screen == null) return StepResult.Done;
                _sub += dt;
                if (!_acted)
                {
                    if (_sub < 1.5f) break;
                    _acted = true; _sub = 0f;
                    _fuelBefore = GameAccess.Fuel != null ? GameAccess.Fuel.fuelAmount : float.MaxValue;
                    screen.OnFuelButton();
                    break;
                }
                if (_sub < 1f) break;
                // The game can clear its counter once fuelling stops.
                float added = Mathf.Max(screen.m_fuelLitres, GameAccess.Fuel != null ? GameAccess.Fuel.fuelAmount - _fuelBefore : 0f);
                bool enough = added >= _stop.Litres + 20f && _stop.Litres > 0f && _stop.Litres + screen.m_startingFuel < screen.m_maxFuelCapacity - 50f;
                if (screen.m_isFuelling && (enough || Timer > 60f)) { screen.OnFuelButton(); _sub = 0f; break; }
                if (!screen.m_isFuelling)
                {
                    if (added < 1f && GameAccess.FuelFraction < 0.9f) { _stop.Done = true; return Ask("Finish refueling"); }
                    _sub = 0f; Next(4, "Leaving the fuel pump");
                }
                break;
            }
            case 4:
                if (screen == null) { if (Timer > 1f) return StepResult.Done; break; }
                CloseStep(screen, dt);
                if (Timer > 12f) { _stop.Done = true; return Ask("Close the refuel screen"); }
                break;
        }
        return StepResult.Running;
    }

    private StepResult Skip(string why)
    {
        Log.Warn(why);
        Hud.Toast(why + ". Skipping this stop.", 6f);
        return StepResult.Done;
    }

    // ---------- Sleep ----------
    public static bool CanSleepHere()
    {
        var meta = GalacticMapState.currentSector;
        if (meta == null || !meta.restrictedParking) return true;
        foreach (var z in GameAccess.FindAll<AmenityTriggerZone>()) if (z != null && z.amenityType == StationAmenity.ParkingBay) return true;
        return false;
    }

    private static string CabDanger()
    {
        try
        {
            var save = GameAccess.TruckSave; var tw = GameAccess.Tweakers;
            var t = save != null ? save.temperatureControlUnit : null;
            if (t == null) return null;
            if (t.currentTruckTemperatureC >= tw.temperatureHighDangerThreshold) return "The cab is overheating";
            if (t.currentTruckTemperatureC <= tw.temperatureLowDangerThreshold) return "The cab is freezing";
        }
        catch { }
        return null;
    }

    private StepResult NoParking(string ask)
    {
        if (_stop.Optional) return Skip("No legal parking found here");
        _stop.Done = true;
        return Ask(ask);
    }

    private StepResult Sleep(float dt)
    {
        var screen = Phase >= 2 ? GameAccess.ActiveScreen<SleepScreen>() : null;
        switch (Phase)
        {
            case 0:
            {
                _sleepUntil = _stop.Until > 0 ? _stop.Until : _stop.Minutes > 0f ? GameAccess.AddMinutes(GameAccess.NowTicks, _stop.Minutes) : _job.WindowBegin;
                if (GameAccess.MinutesBetween(GameAccess.NowTicks, _sleepUntil) < 3f) return StepResult.Done;
                var meta = GalacticMapState.currentSector;
                var z = FindZone(StationAmenity.ParkingBay);
                if (z != null)
                {
                    if (_zone == null && z.m_truckInTrigger && (z.m_truckFullyInTrigger || !z.requireTruckFullyInsideTrigger)) { _zone = z; _tried.Add(z.Pointer); Next(2, "Waiting at the stop"); break; }
                    Approach(z, "a parking bay"); break;
                }
                if (meta != null && meta.restrictedParking) return NoParking("No legal parking found here. Sleep until " + GameAccess.Clock(_sleepUntil));
                if (_highwayOnly) { _stop.Done = true; return Ask("Sleep until " + GameAccess.Clock(_sleepUntil)); }
                Next(2, "Stopping to rest");
                break;
            }
            case 1: return Drive(dt, "Park and sleep until " + GameAccess.Clock(_sleepUntil));
            case 20: return WaitForDriver(dt, 2);
            case 2:
            {
                if (!Maneuver.Stop(dt) && Timer < 15f) break;
                if (Timer < 2f) break;
                if (screen != null) { _acted = false; _sub = 0f; _closes = 0; Next(3, "Sleeping"); break; }
                _sub += dt;
                var bed = GameAccess.Find<SleepingBed>();
                if (bed != null && bed.available && _sub > 1.5f) { _sub = -4f; bed.OnInteract(); }
                if (Timer > 25f && SeatWatch.Learn(SeatNeed.Sleep)) { Next(20, "Waiting for the driver"); break; }
                if (Timer > 25f) { _stop.Done = true; return Ask("Sleep until " + GameAccess.Clock(_sleepUntil)); }
                break;
            }
            case 3:
            {
                if (screen == null) { Next(5, "Waking up"); break; }
                _sub += dt;
                if (!_acted)
                {
                    if (_sub < 1.5f) break;
                    // Same rules as SleepScreen.CurrentParkingType, whose tuple result interop cannot read.
                    bool inBay = GameAccess.Get(screen.insideParkingBay);
                    var meta = GalacticMapState.currentSector;
                    if (!inBay && meta != null && meta.restrictedParking)
                    {
                        Log.Warn("Parking is restricted here.");
                        _restricted = true; Next(4, "Leaving"); _sub = 0f; break;
                    }
                    var tw = GameAccess.Tweakers;
                    float step = Mathf.Max(1f, tw.minSleepIncrement);
                    float left = GameAccess.MinutesBetween(GameAccess.NowTicks, _sleepUntil);
                    if (_stop.Until > 0 && left + _stop.Slack < step) { _acted = false; _sub = 0f; Next(4, "Leaving"); break; }
                    float mins = Mathf.Clamp(Mathf.Floor((left + _stop.Slack) / step) * step, step, tw.maxSleepDuration * 60f);
                    screen.m_sleepDial.hoursToSleep = mins / 60f;
                    _sleptAt = GameAccess.NowTicks;
                    Log.Info($"Sleeping {mins:0} min " + (inBay ? "in a parking bay." : "in open space."));
                    _acted = true; _sub = 0f;
                    break;
                }
                if (_acted && _closes == 0 && _sub > 0.5f) { _closes = 1; screen.OnRestClicked(); break; }
                if (_closes == 1 && (screen.rested || GameAccess.MinutesBetween(GameAccess.NowTicks, _sleepUntil) < 6f && TimeSkipper.instance != null && TimeSkipper.instance.skipRoutine == null && _sub > 5f))
                { _closes = 0; _sub = -1f; Next(4, "Waking up"); break; }
                if (_sub > 90f) { _stop.Done = true; return Ask("Finish resting"); }
                break;
            }
            case 4:
                if (screen == null) { Next(5, "Waking up"); break; }
                CloseStep(screen, dt);
                if (Timer > 15f) { _stop.Done = true; return Ask("Close the sleep screen"); }
                break;
            case 5:
                if (Timer < 3f || GameAccess.GamePaused) break;
                if (_restricted)
                {
                    _restricted = false;
                    if (_tried.Count < 3 && FindZone(StationAmenity.ParkingBay) != null) { Next(0, "Trying another parking bay"); break; }
                    return NoParking("Sleep until " + GameAccess.Clock(_sleepUntil));
                }
                var life = GameAccess.LifeSupport;
                if (life != null && GameAccess.Get(life.truckO2LowWarningBinding)) { _stop.Done = true; return Ask("Low oxygen. Sort out the air supply"); }
                float again = _stop.Until > 0 ? Mathf.Max(6f, RoutePlanner.SleepStep) : 10f;
                if (GameAccess.MinutesBetween(GameAccess.NowTicks, _sleepUntil) > again && _acted)
                {
                    // The game wakes the driver early when something is wrong.
                    string danger = CabDanger();
                    if (danger != null) { _stop.Done = true; return Ask(danger + ". Sort out the climate control"); }
                    if (GameAccess.MinutesBetween(_sleptAt, GameAccess.NowTicks) < 2f) { _stop.Done = true; return Ask("Sleep was interrupted. Check the truck"); }
                    _sub = 0f; _acted = false; Next(2, "Resting again"); break;
                }
                return StepResult.Done;
        }
        return StepResult.Running;
    }

    // ---------- Supplies ----------
    private StepResult Supply(float dt)
    {
        var truck = GameAccess.Truck;
        var screen = Phase >= 2 ? GameAccess.ActiveScreen<ShopScreen>() : null;
        switch (Phase)
        {
            case 0:
            {
                var z = FindZone(StationAmenity.Shop);
                if (z != null) { Approach(z, "the shop"); break; }
                if (truck.IsDocked) { Next(2, "Opening the shop"); break; }
                if (truck.HitchedTrailersCount > 0) return Skip("Cannot dock at a shop with a trailer");
                var bay = FindShopDock();
                if (bay == null) return Skip("No open shop dock found here");
                _dock = new DockApproach(bay, "the shop dock");
                Next(10, _dock.Status);
                break;
            }
            case 1: return Drive(dt, _stop.Label);
            case 20: return WaitForDriver(dt, 2);
            case 10:
                switch (_dock.Tick(dt, _highwayOnly))
                {
                    case DockStep.Near: _stop.Done = true; return Ask(_stop.Label);
                    case DockStep.Blocked: _stop.Done = true; return Ask(_dock.Why + ". Dock and " + _stop.Label.ToLowerInvariant());
                    case DockStep.Docked: _sub = 0f; Next(2, "Opening the shop"); break;
                    default: Status = _dock.Status; break;
                }
                break;
            case 2:
            {
                if (Pilot.Engaged) Pilot.Hold(dt);
                if (screen != null) { _sub = 0f; Next(3, "Buying supplies"); break; }
                var choice = GameAccess.ActiveScreen<DockedChoiceScreen>();
                if (choice != null) { _sub += dt; if (_sub > 2f) { _sub = -4f; choice.OnShopButton(); } }
                else OpenTerminal(dt);
                if (Timer > 30f && SeatWatch.Learn(SeatNeed.Shop)) { Next(20, "Waiting for the driver"); break; }
                if (Timer > 30f) { _stop.Done = true; return Ask(_stop.Label); }
                break;
            }
            case 3:
                if (screen == null) { Next(5, "Leaving the shop"); break; }
                if (Timer < 1.5f) break;
                Buy(screen);
                _sub = 0f; _closes = 0;
                Next(4, "Leaving the shop");
                break;
            case 4:
                if (screen == null) { _sub = 0f; Next(5, "Leaving the shop"); break; }
                CloseStep(screen, dt);
                if (Timer > 12f) { _stop.Done = true; return Ask("Close the shop"); }
                break;
            case 5:
            {
                _undock ??= new Undock();
                int r = _undock.Tick(dt);
                if (r > 0) return StepResult.Done;
                if (r < 0) { _stop.Done = true; return Ask("Undock from the station"); }
                break;
            }
        }
        return StepResult.Running;
    }

    private void Buy(ShopScreen screen)
    {
        var logic = screen.screenLogic;
        var items = logic.ShopItemsList();
        int cells = 0, filters = 0;
        var list = new List<InventoryPanel.ItemDesc>();
        for (int i = 0; items != null && i < items.Count; i++) if (items[i]?.description != null && !items[i].greyedOut) list.Add(items[i]);
        list.Sort((a, b) => a.itemPrice.CompareTo(b.itemPrice));
        foreach (var it in list)
        {
            var tags = it.description.tags;
            if ((tags & InventoryItemTags.PowerCell) != 0 && cells < _stop.Cells) { logic.OnItemClicked(it); cells++; }
            else if ((tags & InventoryItemTags.CarbonScrubber) != 0 && filters < _stop.Filters) { logic.OnItemClicked(it); filters++; }
        }
        if (cells + filters > 0 && (cells < _stop.Cells || filters < _stop.Filters)) Log.Warn("The shop had fewer supplies than planned.");
        if (cells + filters == 0) { Hud.Toast("This shop has none of the supplies needed.", 6f); return; }
        var r = logic.CompleteTrade();
        Log.Info($"Bought {cells} cells and {filters} filters: {r}");
        if (logic.IsTradeResultSuccess(r)) { logic.ResetAfterTransaction(); Hud.Toast($"Bought {cells} power cells and {filters} air filters.", 6f); }
        else Hud.Toast("The shop refused the purchase (" + r + ").", 6f);
    }
}
