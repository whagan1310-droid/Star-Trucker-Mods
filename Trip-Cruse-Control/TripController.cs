using System;
using System.Collections.Generic;
using HarmonyLib;
using Il2Cpp;
using UnityEngine;

namespace TripCruseControl;

internal enum TripState { Idle, Driving, Warping, Paused, GaveUp, Settling }

internal static class TripController
{
    public static TripState State = TripState.Idle;
    public static JobTripInfo Job;
    public static RoutePlan Plan;
    public static string Reason = "";
    public static bool AutoPickup, HighwayOnly;
    public static long Refunded;
    public static int Leg;

    private static Driver _driver;
    private static PlannedStop _stop;
    private static float _timer, _check, _hullStart, _idleWait;
    private static int _breaches;
    private static bool _ignoreSafety, _waitForHitch, _weighed, _waitedJit, _leftGarage;
    private static bool _scaleGo, _scaleDeclined, _securityPause;
    private static float _securityWait;
    private static string _sector = "";
    private static float _maxProgress;
    private static bool _cutscene;
    private static float _loose, _cutWait, _storyCheck, _gone, _changed;
    private static string _changeKey = "";
    private static HashSet<string> _before;
    private static string _restedIn = "";
    private static long _jumpStart;

    public static bool Active => State != TripState.Idle;
    public static string Status => _cutscene && State == TripState.Driving ? "Waiting for the cutscene" : SeatWatch.Waiting.Length > 0 && State == TripState.Driving ? SeatWatch.Waiting : _driver != null ? _driver.Status : State == TripState.Warping ? "Jumping" : State == TripState.Settling ? "Waiting for payment" : Reason;

    public static int JumpsLeft
    {
        get { int n = 0; if (Plan != null) for (int i = Leg; i < Plan.Legs.Count; i++) if (Plan.Legs[i].To != null) n++; return n; }
    }

    public static string NextStop
    {
        get
        {
            if (Plan == null) return "";
            if (_stop != null) return _stop.Label;
            for (int i = Leg; i < Plan.Legs.Count; i++)
            {
                var l = Plan.Legs[i];
                foreach (var s in Plan.Stops) if (!s.Done && s.Sector == l.Sector && s.BeforePickup == !l.Loaded) return s.Label;
                if (l.To == null && Job.Dest != null) return Job.Dest.Label;
                if (l.To == null && Job.Story != null && (l.Loaded || Job.StoryTravel || Job.Story.Kind == StoryKind.Pickup)) return Job.Story.Label;
                if (l.To == null) return (l.Loaded ? "Bay " + Job.DropBay : "Trailer pickup") + " in " + GameAccess.SectorLabel(l.Sector);
            }
            return "";
        }
    }

    // Metres left to the next stop, or -1 when unknown.
    public static float NextStopDistance
    {
        get
        {
            if (Plan == null || Leg >= Plan.Legs.Count || State == TripState.Warping) return -1f;
            float d = 0f;
            for (int i = Leg; i < Plan.Legs.Count; i++)
            {
                var l = Plan.Legs[i];
                float part = l.Dist;
                if (i == Leg)
                {
                    if (HighwayDriver.Active) part = HighwayDriver.Remaining;
                    else if (_driver != null) part = 0f;
                    else if (_lastLeg == Leg && _lastLeft >= 0f) part = _lastLeft;
                }
                d += part;
                if (_stop != null || l.To == null) return d;
                foreach (var s in Plan.Stops) if (!s.Done && s.Sector == l.Sector && s.BeforePickup == !l.Loaded) return d;
            }
            return d;
        }
    }
    private static int _lastLeg = -1;
    private static float _lastLeft = -1f;

    public static long Eta
    {
        get
        {
            if (Plan == null) return 0;
            float m = 0f;
            int last = Job.Jit ? Plan.LastJump : -1;
            for (int i = Leg; i < Plan.Legs.Count; i++)
            {
                var l = Plan.Legs[i];
                float frac = i == Leg && HighwayDriver.Active && HighwayDriver.Path.Length > 1f ? HighwayDriver.Remaining / HighwayDriver.Path.Length : 1f;
                if (last >= 0 && i == last + 1 && Leg <= last) m = Mathf.Max(m, GameAccess.MinutesBetween(GameAccess.NowTicks, RoutePlanner.EnterAt(Job)));
                m += l.DriveMin * frac + l.WarpMin;
            }
            if (last < 0) foreach (var s in Plan.Stops) if (!s.Done && s.Kind == StopKind.Sleep) m += s.Minutes;
            long eta = GameAccess.AddMinutes(GameAccess.NowTicks, m);
            return Job.Jit && eta < Job.WindowBegin ? Job.WindowBegin : eta;
        }
    }

    public static float Progress
    {
        get
        {
            if (Plan == null || Plan.Dist <= 0f) return 0f;
            float d = 0f;
            for (int i = 0; i < Leg && i < Plan.Legs.Count; i++) d += Plan.Legs[i].Dist;
            if (Leg < Plan.Legs.Count && HighwayDriver.Active && HighwayDriver.Path.Length > 1f)
                d += Plan.Legs[Leg].Dist * Mathf.Clamp01(HighwayDriver.Progress / HighwayDriver.Path.Length);
            _maxProgress = Mathf.Max(_maxProgress, Mathf.Clamp01(d / Plan.Dist));
            return _maxProgress;
        }
    }

    public static bool Start(JobTripInfo job, RoutePlan plan, bool autoPickup, bool highwayOnly)
    {
        if (Active || !GameAccess.CanAfford(plan.Total)) return false;
        GameAccess.Charge(plan.Fee);
        Destinations.Clear();
        if (job.Dest != null || job.StoryTravel) autoPickup = true;
        StoryJobs.Started(job);
        _before = job.Story != null ? StoryJobs.ActiveIds() : null;
        _cutscene = false; _loose = _gone = _changed = 0f; _changeKey = ""; _storyCheck = 2f;
        Job = job; Plan = plan; AutoPickup = autoPickup; HighwayOnly = highwayOnly;
        plan.Locked = true;
        _lastLeg = -1; _lastLeft = -1f;
        Leg = 0; Refunded = 0; _maxProgress = 0f; _waitedJit = false; _restedIn = ""; _weighed = false; _leftGarage = false; _ignoreSafety = false;
        _scaleGo = _scaleDeclined = _securityPause = false; _securityWait = 0f;
        _sector = GameAccess.CurrentSectorId();
        Learning.BeginTrip();
        if (job.Story != null) Log.Info($"Story step {job.Story.Key}: {job.Story.Text} -> {job.Story.Label}");
        Log.Info($"Trip approved: {job.Name} via {plan.PathText}, fee {plan.Fee}, auto pickup {autoPickup}, highway only {highwayOnly}.");
        BeginLeg();
        if (!autoPickup && !job.Hitched) { _waitForHitch = true; Pause("Hitch the trailer, then press " + ModConfig.ActivateKeyCode, false); return true; }
        Engage();
        return true;
    }

    private static void BeginLeg()
    {
        var l = Plan.Legs[Leg];
        Learning.BeginLeg(l.Key, l.From != null && l.To != null);
    }

    private static void Engage()
    {
        State = TripState.Driving; Reason = ""; _driver = null; _stop = null; _timer = 0f; _check = 1f; _waitForHitch = false;
        _securityPause = false; _securityWait = 0f;
        HighwayDriver.Reset();
        Controls.ResetTakeover();
        SeatWatch.Reset();
        var h = GameAccess.Hull;
        _hullStart = h != null ? h.IntegrityPercentage : 1f;
        _breaches = h != null ? h.activeBreaches : 0;
        AutoDockLink.SuppressPopup(true);
        Pilot.Engage();
        Locate();
    }

    // Finds the current leg in the locked route.
    private static bool Locate()
    {
        string here = GameAccess.CurrentSectorId();
        bool loaded = Job.Hitched;
        for (int pass = 0; pass < 2; pass++)
            for (int i = pass == 0 ? Leg : 0; i < Plan.Legs.Count; i++)
                if (Plan.Legs[i].Sector == here && Plan.Legs[i].Loaded == loaded) { Leg = i; return true; }
        return false;
    }

    public static void Hotkey()
    {
        switch (State)
        {
            case TripState.Idle:
                if (JobTrip.ActiveJobs().Count == 0 && !Destinations.Towing) PopupGui.OpenTravel(false);
                else PopupGui.Open(null);
                break;
            case TripState.Driving: Pause("Paused", false); PopupGui.OpenPaused(); break;
            case TripState.Paused: Resume(); break;
            case TripState.GaveUp: PopupGui.OpenPaused(); break;
            case TripState.Warping: Hud.Toast("Cannot pause during a jump.", 3f); break;
        }
    }

    public static void Resume()
    {
        if (State != TripState.Paused && State != TripState.GaveUp) return;
        var truck = GameAccess.Truck;
        if (truck == null) return;
        if (!GameAccess.Seated && !SeatWatch.Allowed) { Hud.Toast("Sit in the driver's seat first.", 4f); return; }
        if (!GameAccess.InCab) { Hud.Toast("Come back inside the truck first.", 4f); return; }
        if (truck.IsDocked && Job.Dest == null) { Hud.Toast("Undock first.", 4f); return; }
        if (Job.Story != null)
        {
            if (StoryJobs.InCutscene) { Hud.Toast("Wait for the cutscene to finish.", 4f); return; }
            _gone = 99f; _changed = 99f; _changeKey = null;
            if (WatchStory(0f, true) && State != TripState.Paused && State != TripState.GaveUp) return;
            _gone = _changed = 0f; _changeKey = "";
        }
        if (!AutoPickup && !Job.Hitched) { Hud.Toast("Hitch the job's trailer first.", 4f); return; }
        if (!Locate() && Job.Dest != null)
        {
            var np = new RoutePlanner.Travel().Plan(Job.Dest);
            if (np == null) { Hud.Toast("No route from here.", 4f); return; }
            np.Fee = Plan.Fee; np.Locked = true; Plan = np; Leg = 0;
            Log.Info("Replanned after leaving the route: " + np.PathText);
        }
        else if (!Locate())
        {
            // The player left the approved route; plan the rest the same way.
            var plans = RoutePlanner.Plan(Job, AutoPickup);
            if (plans.Count == 0) { Hud.Toast("No route from here.", 4f); return; }
            var np = plans.Find(p => p.Title.Contains(Plan.Kind.ToString())) ?? plans[0];
            np.Fee = Plan.Fee; np.Locked = true; Plan = np; Leg = 0;
            Log.Info("Replanned after leaving the route: " + np.PathText);
        }
        _sector = GameAccess.CurrentSectorId();
        _ignoreSafety = Safety() != null;
        _restedIn = "";
        Engage();
    }

    public static void Pause(string why, bool safety)
    {
        _ = Progress;
        if (HighwayDriver.Active) { _lastLeg = Leg; _lastLeft = HighwayDriver.Remaining; }
        StopDriving();
        Learning.Interrupt();
        State = TripState.Paused; Reason = why;
        _securityPause = why == "Security stop";
        _securityWait = _securityPause ? 2f : 0f;
        Log.Info("Trip paused: " + why);
        if (safety) Hud.Toast("Autopilot paused: " + why, 8f);
    }

    public static void AnswerScale(bool go)
    {
        if (State != TripState.Paused) return;
        _scaleGo = go;
        _scaleDeclined = !go;
        Log.Info(go ? "Going to the scale." : "Skipping the scale.");
        Resume();
    }

    private static void GiveUp(string why)
    {
        float p = Progress;
        StopDriving();
        State = TripState.GaveUp; Reason = why;
        long total = (long)Math.Round(Plan.Fee * (1f - p));
        long pay = Math.Max(0, total - Refunded);
        if (pay > 0) { GameAccess.Refund(pay); Refunded += pay; }
        Log.Warn($"Autopilot gave up at {p:P0}: {why}. Refunded {pay}.");
        Log.LastError = why;
        Hud.Toast($"Autopilot stopped: {why}." + (pay > 0 ? $" Refunded {GameAccess.Money(pay)}." : ""), 10f);
    }

    public static void Cancel()
    {
        if (!Active) return;
        Log.Info("Trip cancelled by the player.");
        End();
    }

    private static void StopDriving()
    {
        try { _driver?.Abort(); } catch { }
        _driver = null; _stop = null;
        HighwayDriver.Reset();
        SeatWatch.Reset();
        Pilot.ThrustRamp = 0f;
        if (!SeatWatch.Braking && !SeatWatch.Brake()) Pilot.Release();
        AutoDockLink.SuppressPopup(false);
    }

    public static void End()
    {
        StopDriving();
        _cutscene = false;
        State = TripState.Idle; Job = null; Plan = null; Reason = ""; Leg = 0;
        _scaleGo = _scaleDeclined = _securityPause = false; _securityWait = 0f;
        HighwayDriver.SpeedScale = 1f; HighwayDriver.Care = 1f; HighwayDriver.SpeedCap = 0f;
        AppDomain.CurrentDomain.SetData("TripCruseControl.State", null);
    }

    public static void Tick()
    {
        float dt = Time.deltaTime;
        if (SeatWatch.Braking) { try { SeatWatch.TickBrake(dt); } catch (Exception ex) { Log.Error("Braking", ex); SeatWatch.StopBraking(); Pilot.Release(); } }
        if (!Active) return;
        try
        {
            AppDomain.CurrentDomain.SetData("TripCruseControl.State", State + ": " + Status);
            switch (State)
            {
                case TripState.Warping: TickWarp(dt); return;
                case TripState.Settling: TickSettle(Time.unscaledDeltaTime); return;
                case TripState.Paused:
                case TripState.GaveUp:
                    _check -= Time.unscaledDeltaTime;
                    if (_check > 0f || GameAccess.Warping) return;
                    _check = 1f;
                    if (Job.Story != null && !Job.Active)
                    {
                        if (StoryJobs.Done(Job)) FinishStory(Job.Story.Kind == StoryKind.Haul && Job.Story.End == StoryEnd.Bay ? "Delivery complete: " + Job.Name : "Step complete: " + Job.Name);
                        else if ((_gone += 1f) > 4f && StoryJobs.Successor(Job, _before) == null) { Hud.Toast("Trip ended.", 4f); End(); }
                    }
                    else if (!Job.Active) { Hud.Toast("Trip ended.", 4f); End(); }
                    else if (_waitForHitch && Job.Hitched) { _waitForHitch = false; Hud.Toast("Trailer hitched. Press " + ModConfig.ActivateKeyCode + " to start driving.", 6f); }
                    else if (State == TripState.Paused) WatchPaused();
                    return;
            }

            if (GameAccess.Warping) { EnterWarp(); return; }
            var truck = GameAccess.Truck;
            if (truck == null) return;
            bool screens = _driver != null && _driver.ServicesScreens;
            if (Job.Story != null && HoldForCutscene(screens)) return;
            if (dt <= 0f)
            {
                // Amenity screens pause the game; keep servicing them.
                if (screens && !HighwayDriver.Active) Step(Time.unscaledDeltaTime);
                return;
            }
            if (GameAccess.GamePaused && !screens)
            {
                if (SecurityActive()) Pause("Security stop", true);
                return;
            }

            string here = GameAccess.CurrentSectorId();
            if (here != _sector && here.Length > 0) { EnterWarp(); return; }
            if (truck.IsInBrakeGateSequence()) return;
            if (!SeatWatch.Allowed && !GameAccess.Seated && !screens) { Pause("You left the seat", false); return; }
            if (!Pilot.DockingActive && SeatWatch.Takeover(dt)) { Pause("Manual takeover", false); return; }

            _check -= dt;
            if (_check <= 0f)
            {
                _check = 0.5f;
                if (Job.Story != null) { if (WatchStory(0.5f, false)) return; }
                else if (!Job.Active) { GiveUpOrEnd(); return; }
                string danger = Safety();
                if (danger == null) _ignoreSafety = false;
                else if (!_ignoreSafety) { Pause(danger, true); return; }
                if (!(_driver is StopDriver) && !(_driver is WeighDriver))
                {
                    WatchScale();
                    if (State != TripState.Driving) return;
                }
                TuneSpeed();
            }
            if (SeatWatch.Hold(_driver, dt)) return;
            if (HighwayDriver.Active) Learning.Track(dt);
            Step(dt);
        }
        catch (Exception ex)
        {
            Log.Error("Trip", ex);
            if (Active) GiveUp("Internal error: " + ex.Message);
        }
    }

    private static void GiveUpOrEnd()
    {
        if (_driver is DropoffDriver) { BeginSettle(); return; }
        Hud.Toast("The job is no longer active.", 5f);
        End();
    }

    private static void TuneSpeed()
    {
        bool loaded = Job.Hitched;
        float s = loaded ? Job.SpeedScale : 1f;
        HighwayDriver.Care = loaded ? Job.Care : 1f;
        Pilot.ThrustRamp = loaded && Job.Fragile > 0 ? 1.5f : 0f;
        if (Job.Jit && loaded && !(_driver is StopDriver))
        {
            float drive = 0f, warp = 0f;
            int last = Plan.LastJump;
            bool outside = last >= 0 && Leg <= last;
            for (int i = Leg; i < (outside ? last + 1 : Plan.Legs.Count); i++)
            {
                var l = Plan.Legs[i];
                float frac = i == Leg && HighwayDriver.Active && HighwayDriver.Path.Length > 1f ? HighwayDriver.Remaining / HighwayDriver.Path.Length : 1f;
                drive += l.DriveMin * frac; warp += l.WarpMin;
            }
            if (!outside) foreach (var st in Plan.Stops) if (!st.Done && st.Kind == StopKind.Sleep) warp += st.Minutes;
            float avail = GameAccess.MinutesBetween(GameAccess.NowTicks, outside ? RoutePlanner.EnterAt(Job) : Job.WindowBegin) - warp;
            // Longer waits before the last jump are spent asleep.
            bool crawl = !outside || avail - drive < RoutePlanner.SleepStep + 1f || Leg == last;
            if (crawl && drive > 0.1f && avail > drive) s *= Mathf.Clamp(drive / avail, 0.6f, 1f);
        }
        HighwayDriver.SpeedScale = s;
    }

    private static string Safety()
    {
        try
        {
            if (SecurityActive()) return "Security stop";
            var ls = GameAccess.LifeSupport; var tw = GameAccess.Tweakers;
            if (ls != null && (GameAccess.Get(ls.truckO2LowWarningBinding) || GameAccess.Get(ls.truckO2DepletedBinding))) return "Low oxygen";
            var h = GameAccess.Hull;
            if (h != null)
            {
                float hp = h.IntegrityPercentage;
                if (h.activeBreaches > _breaches) return "Hull breach";
                if (_hullStart - hp > 0.15f || (hp < tw.hullIntegrityWarningThreshold && hp < _hullStart - 0.02f)) return "Heavy hull damage";
            }
            var save = GameAccess.TruckSave;
            if (save != null)
            {
                if ((save.mainThrusterLeft != null && save.mainThrusterLeft.IsOverheated) || (save.mainThrusterRight != null && save.mainThrusterRight.IsOverheated)) return "Thrusters overheated";
                var t = save.temperatureControlUnit;
                if (t != null && t.currentTruckTemperatureC >= tw.temperatureHighDangerThreshold) return "Cab overheating";
                if (t != null && t.currentTruckTemperatureC <= tw.temperatureLowDangerThreshold) return "Cab freezing";
            }
            if (GameAccess.Fuel != null && GameAccess.Fuel.fuelAmount <= 0) return "Out of fuel";
        }
        catch (Exception ex) { Log.Error("Safety check", ex); }
        return null;
    }

    private static bool SecurityActive()
    {
        try { return SecurityCheckpoint.IsSequenceActive; }
        catch (Exception ex) { Log.Error("Security check", ex); return false; }
    }

    private static void WatchScale()
    {
        var pending = WeighDriver.Pending();
        if (pending == null) { _scaleDeclined = false; return; }
        if (_weighed || _scaleDeclined || PopupGui.Visible) return;
        if (_scaleGo)
        {
            Learning.Interrupt(); HighwayDriver.Reset(); _stop = null;
            _driver = new WeighDriver(pending, HighwayOnly, Leg < Plan.Legs.Count ? Plan.Legs[Leg].To : null);
            return;
        }
        Pause("Scale requested", false);
        PopupGui.OpenScale();
    }

    private static void WatchPaused()
    {
        if (PopupGui.ScaleOpen)
        {
            if (WeighDriver.Pending() != null) return;
            PopupGui.Close();
            Resume();
            return;
        }
        if (!_securityPause) return;
        if (!GameAccess.InCab) { _securityPause = false; Reason = "Come back inside the truck, then press " + ModConfig.ActivateKeyCode; return; }
        if (!GameAccess.Seated) { _securityPause = false; Reason = "You left the seat"; return; }
        if (GameAccess.Seated && SeatWatch.Takeover(1f))
        {
            _securityPause = false;
            Reason = "Manual takeover";
            Log.Info("Security resume cancelled by manual takeover.");
            return;
        }
        if (SecurityActive() || GameAccess.GamePaused) { _securityWait = 2f; return; }
        _securityWait -= 1f;
        if (_securityWait > 0f) return;
        if (!GameAccess.Seated && !SeatWatch.Allowed) return;
        if (Safety() != null) return;
        _securityPause = false;
        Log.Info("Security check finished; resuming cruise.");
        Hud.Toast("Security check complete. Cruise resumed.", 4f);
        Resume();
    }

    private static void Step(float dt)
    {
        if (_driver == null)
        {
            _driver = Choose();
            if (_driver == null) return;
            TuneSpeed();
        }
        var r = _driver.Tick(dt);
        if (r == StepResult.Running) return;
        var d = _driver; string why = d.Reason;
        _driver = null;
        HighwayDriver.Reset();
        if (_stop != null && r == StepResult.Done) _stop.Done = true;
        // A pause part way there leaves the weigh-in pending, so resuming picks it up again.
        if (d is WeighDriver) _weighed = true;
        _stop = null;
        switch (r)
        {
            case StepResult.Failed:
                if (Job.Story != null && !Job.Active) break;
                GiveUp(why); break;
            case StepResult.NeedPlayer: Pause(why + ", then press " + ModConfig.ActivateKeyCode, false); break;
            default:
                if (d is GateDriver g) { if (g.TooEarly) _restedIn = ""; else EnterWarp(); }
                else if (d is DropoffDriver) BeginSettle();
                else if (d is DestinationDriver dd) Arrive(dd);
                else if (d is StoryDriver sd) FinishStory(sd.Message, sd.Missing);
                else if (d is PickupDriver && Job.Story != null && Job.Story.Kind == StoryKind.Pickup) FinishStory("Trailer hitched.");
                else if (d is PickupDriver) { Locate(); BeginLeg(); Learning.Interrupt(); }
                break;
        }
    }

    private static Driver Choose()
    {
        if (Job.Story != null && !Job.Active) return null;
        if (!Locate())
        {
            if (Job.Story != null && !Job.Hitched && Plan.Legs[Leg].Loaded && (_loose += Time.deltaTime) < 3f) return null;
            _loose = 0f;
            if (!Job.Hitched && !AutoPickup) { _waitForHitch = true; Pause("Hitch the trailer, then press " + ModConfig.ActivateKeyCode, false); }
            else GiveUp("Off the approved route");
            return null;
        }
        var l = Plan.Legs[Leg];
        if (Job.Dest != null && GameAccess.Truck.IsDocked)
        {
            // Resumed after docking at the destination.
            if (l.To == null && Destinations.DockedAt(Job.Dest.Kind)) return new DestinationDriver(Job.Dest, HighwayOnly);
            return new UndockDriver();
        }
        if ((Job.Dest != null || (Job.Story != null && !l.Loaded)) && !_leftGarage)
        {
            _leftGarage = true;
            var leave = LeaveGarageDriver.Needed();
            if (leave != null) return leave;
        }
        bool timed = Job.Jit && l.Loaded && l.To != null && Plan.LastJump >= Leg;
        if (timed) Plan.RefreshJumps();
        foreach (var s in Plan.Stops)
        {
            if (s.Done || s.Sector != l.Sector || s.BeforePickup == l.Loaded) continue;
            if (s.Kind == StopKind.Sleep && timed) continue;
            if (s.Kind == StopKind.Sleep)
            {
                float rest = 0f;
                for (int i = Leg; i < Plan.Legs.Count; i++) rest += Plan.Legs[i].DriveMin + Plan.Legs[i].WarpMin;
                s.Minutes = GameAccess.MinutesBetween(GameAccess.NowTicks, Job.WindowBegin) - rest + 1f;
                if (s.Minutes < 5f) { s.Done = true; continue; }
            }
            _stop = s; Learning.Interrupt();
            return new StopDriver(s, Job, HighwayOnly);
        }
        if (timed) return TimedJump(l);
        if (l.To != null) return new GateDriver(l.To);
        if (Job.Dest != null) return new DestinationDriver(Job.Dest, HighwayOnly);
        if (Job.StoryTravel) return new StoryDriver(Job, HighwayOnly);
        Job.RefreshDropBay();
        if (!l.Loaded) return new PickupDriver(Job, HighwayOnly);
        if (Job.Story != null && Job.Story.End == StoryEnd.Sector) return new StoryDriver(Job, HighwayOnly);
        if (Job.Jit && !_waitedJit)
        {
            _waitedJit = true;
            // Story deliveries only get a drop bay once the window opens.
            float lead = Job.Story != null ? 0f : l.DriveMin * 0.7f;
            float early = GameAccess.MinutesBetween(GameAccess.NowTicks, Job.WindowBegin) - lead;
            if (early > 8f)
            {
                _stop = new PlannedStop { Kind = StopKind.Sleep, Sector = l.Sector, Minutes = early + 1f };
                return new StopDriver(_stop, Job, HighwayOnly);
            }
            if (early > (lead > 0f ? 0.2f : 0f)) return new WaitDriver(GameAccess.AddMinutes(Job.WindowBegin, -lead));
        }
        return new DropoffDriver(Job, HighwayOnly);
    }

    // Waits outside the destination sector so a timed delivery arrives after its window opens.
    private static Driver TimedJump(RouteLeg l)
    {
        int last = Plan.LastJump;
        long now = GameAccess.NowTicks, enter = RoutePlanner.EnterAt(Job);
        // Leave a little late rather than early: the drive to the gate is only an estimate.
        long leave = GameAccess.AddMinutes(enter, -Plan.ToDestination(Leg, Leg == last ? 0.7f : 1f));
        float early = GameAccess.MinutesBetween(now, leave);

        bool planned = false, later = false;
        foreach (var s in Plan.Stops)
        {
            if (s.Done || s.Kind != StopKind.Sleep) continue;
            if (s.Sector == l.Sector) { planned = true; s.Done = true; continue; }
            for (int i = Leg + 1; i <= last; i++) if (Plan.Legs[i].Sector == s.Sector) later = true;
        }

        float rest = Mathf.Max(6f, RoutePlanner.SleepStep);
        bool canSleep = StopDriver.CanSleepHere();
        bool here = Leg == last || planned;
        if (!here && !later && early >= rest && canSleep && !l.Unsafe)
        {
            here = true;
            for (int i = Leg + 1; i <= last; i++) if (!Plan.Legs[i].Unsafe) here = false;
        }
        if (here && early >= rest && _restedIn != l.Sector)
        {
            if (canSleep || Leg == last)
            {
                _restedIn = l.Sector;
                _stop = new PlannedStop { Kind = StopKind.Sleep, Sector = l.Sector, Minutes = early, Until = leave, Slack = RoutePlanner.SleepSlack(Job, Plan), Optional = Leg < last };
                Learning.Interrupt();
                Log.Info($"Resting in {l.Sector} for {early:0} min before the jump; delivery window opens {GameAccess.Clock(Job.WindowBegin)}.");
                return new StopDriver(_stop, Job, HighwayOnly);
            }
        }
        if (Leg < last) return new GateDriver(l.To);

        if (early > 20f)
        {
            Pause("Wait until " + GameAccess.Clock(leave) + " before jumping, then press " + ModConfig.ActivateKeyCode, false);
            return null;
        }
        // Sleep that fell short is made up at the gate; a much longer wait sends the truck back to rest.
        float hold = Mathf.Max(early + l.DriveMin, 10f) + 2f;
        return new GateDriver(l.To, () => GameAccess.AddMinutes(RoutePlanner.EnterAt(Job), -GameAccess.JumpMinutes(GameAccess.Sector(l.Sector), GameAccess.Sector(l.To))), hold);
    }

    private static void EnterWarp()
    {
        _jumpStart = GameAccess.NowTicks; _restedIn = "";
        SeatWatch.Reset();
        if (Plan != null && Leg < Plan.Legs.Count) Learning.EndLeg(HighwayDriver.SpeedScale < Job.SpeedScale - 0.01f ? 0f : Plan.Legs[Leg].BaseMin, Plan.Legs[Leg].Dist);
        _ = Progress;
        _driver = null; _stop = null;
        HighwayDriver.Reset();
        Pilot.Release();
        State = TripState.Warping; _timer = 0f; _idleWait = 0f;
        Log.Info("Jump started from " + _sector);
    }

    private static void TickWarp(float dt)
    {
        _timer += Time.unscaledDeltaTime;
        var truck = GameAccess.Truck;
        if (GameAccess.Warping || truck == null || !GameAccess.InSave) { _idleWait = 0f; if (_timer > 300f) { Log.Warn("Jump took too long."); End(); } return; }
        if (truck.IsInBrakeGateSequence() && _timer < 240f) { _idleWait = 0f; return; }
        _idleWait += dt;
        if (_idleWait < 3f) return;
        string here = GameAccess.CurrentSectorId();
        if (here == _sector && _timer < 30f) return;
        // Wait for the trailer to reattach after loading.
        var save = GameAccess.TruckSave;
        if (save != null && save.awaitingCargoLoading && _idleWait < 20f) return;
        if (Leg < Plan.Legs.Count && Plan.Legs[Leg].Loaded && !Job.Hitched && _idleWait < 15f) return;
        if (Job.Story != null && StoryJobs.InCutscene && _idleWait < 300f) return;
        if (_jumpStart > 0) GameAccess.ObserveJump(_sector, here, GameAccess.MinutesBetween(_jumpStart, GameAccess.NowTicks));
        _sector = here; _weighed = false; _scaleGo = _scaleDeclined = false;
        GameAccess.ClearCache();
        PathBuilder.Invalidate();
        Log.Info("Arrived in " + here + (Job.Jit && here == Job.DropSector ? $" {GameAccess.MinutesBetween(Job.WindowBegin, GameAccess.NowTicks):0.0} min after the delivery window opened" : ""));
        if (Job.Story != null && !Locate())
        {
            // Story scripts can move the truck.
            var plans = RoutePlanner.Plan(Job, AutoPickup);
            if (plans.Count > 0) Swap(plans[0]);
        }
        if (!Locate()) { GiveUp("Arrived in an unexpected sector"); return; }
        BeginLeg();
        Engage();
    }

    private static void Arrive(DestinationDriver d)
    {
        var dest = Job.Dest;
        Learning.Commit(Pilot.Cruise);
        Log.Info($"Arrived: {dest.Label}. {d.Message}");
        string msg = d.Message;
        long back = d.Missing ? Plan.Fee - Refunded : 0;
        if (back > 0) { GameAccess.Refund(back); msg += $" Refunded {GameAccess.Money(back)}."; }
        // Start watching before the trip releases Auto-Dock's popup.
        if (!d.Missing) Destinations.Arrived(dest, d.Spot, d.HasSpot, d.Parked);
        End();
        Hud.Toast(msg + " Press " + ModConfig.ActivateKeyCode + " to pick the next destination.", 10f);
    }

    private static void BeginSettle()
    {
        StopDriving();
        State = TripState.Settling; _timer = 0f;
        Log.Info("Trailer released in " + Job.DropBay);
    }

    private static void TickSettle(float dt)
    {
        _timer += dt;
        bool paid = !Job.Active || GameAccess.ActiveScreen<DeliveryScreen>() != null;
        if (!paid && _timer < 30f) return;
        if (paid)
        {
            Learning.Commit(Pilot.Cruise * Job.SpeedScale);
            Log.Info($"Trip complete: {Job.Name}.");
            Hud.Toast("Delivery complete: " + Job.Name, 8f);
        }
        else Hud.Toast("Trailer dropped in bay " + Job.DropBay + ".", 6f);
        if (Job.Story != null) { End(); return; }
        string done = Job.Id;
        End();
        Destinations.Delivered(done);
    }

    // ---------- Story trips ----------

    // Cutscenes take the truck over; the autopilot lets go and picks up again afterwards.
    private static bool HoldForCutscene(bool screens)
    {
        if (StoryJobs.InCutscene)
        {
            if (!_cutscene)
            {
                if (screens) return false;
                _cutscene = true;
                SeatWatch.Reset();
                try { _driver?.Abort(); } catch { }
                _driver = null; _stop = null;
                HighwayDriver.Reset();
                Pilot.Release();
                Learning.Interrupt();
                Log.Info("Pausing for a cutscene.");
            }
            _cutWait = 2f;
            return true;
        }
        if (!_cutscene) return false;
        if (GameAccess.GamePaused) return true;
        _cutWait -= Time.unscaledDeltaTime;
        if (_cutWait > 0f) return true;
        _cutscene = false;
        Log.Info("Cutscene finished.");
        PathBuilder.Invalidate();
        if (GameAccess.CurrentSectorId() != _sector) { EnterWarp(); return true; }
        if (!Job.Active) { Pilot.Engage(); _check = 0f; return false; }
        if (!Locate())
        {
            var plans = RoutePlanner.Plan(Job, AutoPickup);
            if (plans.Count > 0) Swap(plans[0]);
        }
        Engage();
        return false;
    }

    private static void Swap(RoutePlan np)
    {
        np.Fee = Plan.Fee; np.Locked = true;
        Plan = np; Leg = 0; _maxProgress = 0f;
    }

    private static void FinishStory(string msg, bool missing = false)
    {
        Log.Info($"Story trip complete: {Job.Name} ({Job.Story.Key}). {msg}");
        long back = missing ? Plan.Fee - Refunded : 0;
        if (back > 0) { GameAccess.Refund(back); msg += $" Refunded {GameAccess.Money(back)}."; }
        else if (Plan.Jumps > 0) Learning.Commit(Pilot.Cruise * Job.SpeedScale);
        End();
        Hud.Toast(msg, 8f);
    }

    private static bool Reroute(JobTripInfo next, bool paused)
    {
        bool auto = next.StoryTravel || AutoPickup;
        var plans = RoutePlanner.Plan(next, auto);
        if (plans.Count == 0) { GiveUp("No route to the new destination in " + GameAccess.SectorLabel(next.DropSector)); return true; }
        var np = plans.Find(p => p.Title.Contains(Plan.Kind.ToString())) ?? plans[0];
        Log.Info($"Story reroute: {next.Story.Key} -> {next.Story.Label} via {np.PathText}");
        try { _driver?.Abort(); } catch { }
        _driver = null; _stop = null;
        HighwayDriver.Reset();
        SeatWatch.Reset();
        Learning.Interrupt();
        Job = next; AutoPickup = auto; _waitedJit = false; _restedIn = ""; _gone = _changed = 0f; _changeKey = "";
        Swap(np);
        StoryJobs.Started(next);
        _before = StoryJobs.ActiveIds();
        Hud.Toast("Destination changed. Rerouting to " + next.Story.Label + ".", 6f);
        if (!paused) BeginLeg();
        return true;
    }

    // Follows the story while driving. Returns true when the trip changed or ended.
    private static bool WatchStory(float dt, bool paused)
    {
        var st = Job.Story;
        string here = GameAccess.CurrentSectorId();
        bool live = StoryJobs.Live(Job);
        bool done = live && StoryJobs.Done(Job);

        if (!live || done)
        {
            if (_driver is StoryDriver sd && sd.Stopping) return false;
            bool arrived = here == Job.DropSector;
            if (st.End == StoryEnd.Bay && (_driver is DropoffDriver || (arrived && !Destinations.Towing))) { BeginSettle(); return true; }
            if (st.Kind == StoryKind.Pickup && Job.Hitched) { FinishStory("Trailer hitched."); return true; }
            if (st.Kind == StoryKind.Travel && arrived)
            {
                string msg = st.End == StoryEnd.Sector ? "Arrived in " + GameAccess.SectorLabel(here) + "." : "Arrived. Over to you.";
                if (_driver is StoryDriver d) { d.Stop(msg); return false; }
                FinishStory(msg); return true;
            }
            if (st.End == StoryEnd.Bay && done) { BeginSettle(); return true; }
            // The story moved on before the truck got there.
            _gone += dt;
            var next = live ? JobTrip.Read(Job.Job) : StoryJobs.Successor(Job, _before);
            if (next != null && next.Supported && next.Story != null) return Reroute(next, paused);
            if (!live && _gone < 5f) { if (_driver != null) { try { _driver.Abort(); } catch { } _driver = null; _stop = null; HighwayDriver.Reset(); } return true; }
            FinishStory(live ? "The story has moved on. Over to you." : "This story job has ended.");
            return true;
        }
        _gone = 0f;
        if (_driver is StopDriver || _driver is WeighDriver || (_driver is StoryDriver s0 && s0.Stopping)) return false;
        _storyCheck -= dt;
        if (!paused && _storyCheck > 0f) return false;
        _storyCheck = 1.5f;

        string dest = StoryJobs.Dest(Job, out var type);
        bool moved = dest.Length > 0 && dest != st.SeenDest && dest != Job.DropSector;
        JobTripInfo n = null;
        if (moved && st.Kind == StoryKind.Haul && Job.Hitched && type != ActiveQuestState.QuestDestinationType.TrailerPickUp)
        {
            n = StoryJobs.Successor(Job, null);
            if (n == null) { n = JobTrip.Read(Job.Job); if (n.Supported && n.Story != null) { if (n.DropSector != dest) StoryJobs.Redirect(n, dest); } else n = null; }
        }
        else if (!st.Redirected)
        {
            n = JobTrip.Read(Job.Job);
            if (n.Supported && n.Story != null)
            {
                // A hidden bay being revealed is not a new destination.
                bool same = n.Story.Target(n) == st.Target(Job)
                    || (st.BayHidden && n.Story.Kind == st.Kind && n.Story.Goal == st.Goal && n.DropSector == Job.DropSector)
                    || (st.Kind == StoryKind.Pickup && n.Story.Kind == StoryKind.Haul && n.Story.Cargo == st.Cargo && !Job.Hitched);
                if (same)
                {
                    if (moved && st.Kind == StoryKind.Travel && st.End == StoryEnd.Sector) StoryJobs.Redirect(n, dest);
                    else
                    {
                        if (n.Jit && n.Story.Kind == st.Kind && n.DropSector == Job.DropSector) { Job.Jit = true; Job.HasDeadline = true; Job.WindowBegin = n.WindowBegin; Job.WindowEnd = n.WindowEnd; }
                        st.SeenDest = dest.Length > 0 ? dest : st.SeenDest; _changed = 0f; _changeKey = ""; return false;
                    }
                }
            }
            else if (n.Story == null && st.Kind == StoryKind.Travel && here == Job.DropSector) return false;
            else if (st.Kind == StoryKind.Pickup) return false;
        }
        else if (moved && st.Kind == StoryKind.Travel) { n = JobTrip.Read(Job.Job); if (n.Supported && n.Story != null) StoryJobs.Redirect(n, dest); else n = null; }
        if (n == null) return false;

        // Wait for the change to settle; steps can flicker while the story advances.
        string key = n.Supported && n.Story != null ? n.Story.Target(n) : "none";
        if (!paused)
        {
            if (key != _changeKey) { _changeKey = key; return false; }
        }
        if (key == "none")
        {
            if (st.Kind == StoryKind.Haul && StoryJobs.CurrentTask(Job) == st.Task) return false;
            FinishStory("The next step needs you to play it yourself.");
            return true;
        }
        return Reroute(n, paused);
    }

    public static List<string> RemainingRoute()
    {
        var r = new List<string>();
        if (Plan == null) return r;
        for (int i = Leg; i < Plan.Legs.Count; i++)
            if (r.Count == 0 || r[r.Count - 1] != Plan.Legs[i].Sector) r.Add(Plan.Legs[i].Sector);
        return r;
    }

    private sealed class WaitDriver : Driver
    {
        private readonly long _until;
        public WaitDriver(long until) { _until = until; Status = "Waiting for the delivery window"; }
        protected override StepResult Run(float dt)
        {
            Pilot.Hold(dt);
            Status = "Waiting " + GameAccess.Duration(GameAccess.MinutesBetween(GameAccess.NowTicks, _until) + 0.5f) + " for the delivery window";
            return GameAccess.NowTicks >= _until ? StepResult.Done : StepResult.Running;
        }
    }
}

// Shows the approved route on the galaxy map.
internal static class MapRoute
{
    public static int Shown;

    public static void Show(TabContent_MapPanel panel)
    {
        try
        {
            if (!TripController.Active || panel == null || panel.m_mapContent == null) return;
            var route = TripController.RemainingRoute();
            if (route.Count < 2) return;
            var list = new Il2CppSystem.Collections.Generic.List<SectorIdentifier>();
            foreach (var id in route) { var s = GameAccess.Sector(id); if (s != null) list.Add(s); }
            panel.m_mapContent.ClearHighlightedRoute();
            panel.m_mapContent.HighlightRoute(list);
            Shown++;
        }
        catch (Exception ex) { Log.Error("Map route", ex); }
    }

    [HarmonyPatch(typeof(TabContent_MapPanel), "HighlightCurrentJourney")]
    private static class HighlightPatch { private static void Postfix(TabContent_MapPanel __instance) => Show(__instance); }

    [HarmonyPatch(typeof(TabContent_MapPanel), "OnTabActivate")]
    private static class ActivatePatch { private static void Postfix(TabContent_MapPanel __instance) => Show(__instance); }

    [HarmonyPatch(typeof(TabContent_MapPanel), "RefreshRouteAndSectorStates")]
    private static class RefreshPatch { private static void Postfix(TabContent_MapPanel __instance) => Show(__instance); }
}
