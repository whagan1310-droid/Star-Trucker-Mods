using System;
using UnityEngine;

namespace TripCruseControl;

[Flags]
internal enum SeatNeed { None = 0, Dock = 1, Fuel = 2, Sleep = 4, Hitch = 8, Unhitch = 16, Jump = 32, Garage = 64, Weigh = 128, Shop = 256 }

// Lets the autopilot keep driving while the player walks around the cab.
internal static class SeatWatch
{
    // Steps that need someone in the driver's seat. Every step worked while standing in testing,
    // so this only fills in when one fails during play.
    public static SeatNeed Required = SeatNeed.None;

    public static string Waiting = "";      // why the truck is holding, or ""
    public static bool Braking;
    private static bool _wasSeated = true, _armed = true;
    private static float _grace, _outFor, _inFor, _brakeFor, _remind, _sat;
    private static SeatNeed _need;

    public static bool Allowed => ModConfig.AllowLeavingSeat.Value;

    public static void Reset()
    {
        Waiting = ""; _need = SeatNeed.None; _outFor = _inFor = _sat = 0f;
        _wasSeated = GameAccess.Seated; _grace = 0f; _armed = true;
    }

    // A step failed while the player was standing: ask for the driver from now on.
    public static bool Learn(SeatNeed n)
    {
        if (!Allowed || GameAccess.Seated || (Required & n) != 0) return false;
        Required |= n;
        Log.Warn($"{n} did not work with the driver out of the seat; waiting for the driver.");
        return true;
    }

    // True once the player takes over with the driving controls.
    public static bool Takeover(float dt)
    {
        bool seated = GameAccess.Seated;
        if (!seated) { _wasSeated = false; Controls.ResetTakeover(); return false; }
        if (!_wasSeated) { _wasSeated = true; _grace = 2.5f; _armed = false; }
        if (!_armed)
        {
            // Walking keys may still be held while sitting down.
            _grace -= dt;
            if (_grace > 0f || Controls.AnyHeld()) { Controls.ResetTakeover(); return false; }
            _armed = true;
        }
        return Controls.Takeover(dt);
    }

    // Holds the truck while the player is outside it or a step needs a seated driver.
    public static bool Hold(Driver d, float dt)
    {
        if (!Allowed) { Release(d); return false; }
        bool seated = GameAccess.Seated;
        bool outside = !seated && !GameAccess.InCab;
        if (outside) { _outFor += dt; _inFor = 0f; } else { _inFor += dt; _outFor = 0f; }

        if (Waiting.Length == 0)
        {
            if (Pilot.DockingActive) return false;
            SeatNeed need = SeatNeed.None;
            if (_outFor > 0.5f) Waiting = "Waiting for you to come back inside";
            else if (!seated && d != null && (need = d.Needs & Required) != 0 && (!HighwayDriver.Active || HighwayDriver.Remaining < 260f))
                Waiting = "Sit down to " + Verb(need);
            else return false;
            _need = need;
            _remind = 0f;
            Learning.Interrupt();
            Log.Info("Holding: " + Waiting);
        }
        else if (_need == SeatNeed.None ? _inFor > 1.5f : (_sat = seated ? _sat + dt : 0f) > 1f)
        {
            Release(d);
            return false;
        }

        if ((_remind -= dt) <= 0f)
        {
            _remind = 30f;
            Hud.Toast(_need == SeatNeed.None ? "Autopilot is waiting. Come back inside to carry on." : Waiting + ". The autopilot will carry on.", 6f);
        }
        if (Pilot.Engaged) Pilot.Hold(dt);
        return true;
    }

    private static void Release(Driver d)
    {
        _sat = 0f;
        if (Waiting.Length == 0) return;
        Waiting = ""; _need = SeatNeed.None;
        Log.Info("Carrying on.");
        if (HighwayDriver.Active) HighwayDriver.Carry();
        d?.Carry();
    }

    private static string Verb(SeatNeed n)
    {
        switch (n)
        {
            case SeatNeed.Dock: return "dock";
            case SeatNeed.Fuel: return "refuel";
            case SeatNeed.Sleep: return "rest";
            case SeatNeed.Hitch: return "hitch the trailer";
            case SeatNeed.Unhitch: return "drop off the trailer";
            case SeatNeed.Jump: return "jump";
            case SeatNeed.Garage: return "pull in";
            case SeatNeed.Weigh: return "weigh in";
            default: return "visit the shop";
        }
    }

    // ---------- Braking after the trip lets go ----------

    // Takes over from the autopilot when nobody is in the seat to stop the truck.
    public static bool Brake()
    {
        var t = GameAccess.Truck;
        if (!Pilot.Engaged || t == null || GameAccess.Seated || GameAccess.Warping || Pilot.DockingActive || t.IsDocked) return false;
        Pilot.Sample();
        if (Pilot.Speed < 1f) return false;
        Braking = true; _brakeFor = 0f;
        Log.Info($"Braking to a stop from {Pilot.Speed:0} m/s with the driver out of the seat.");
        return true;
    }

    public static void StopBraking() { Braking = false; }

    public static void TickBrake(float dt)
    {
        if (!Braking) return;
        var t = GameAccess.Truck;
        if (t == null || !Pilot.Engaged) { Braking = false; return; }
        if (GameAccess.Seated || GameAccess.Warping || Pilot.DockingActive || t.IsDocked || t.IsInBrakeGateSequence()) { Braking = false; Pilot.Release(); return; }
        if (dt <= 0f) return;
        _brakeFor += dt;
        if (Maneuver.Stop(dt) || _brakeFor > 40f) { Braking = false; Pilot.Release(); }
    }
}
