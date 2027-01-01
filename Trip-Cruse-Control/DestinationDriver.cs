using UnityEngine;

namespace TripCruseControl;

// Finds the nearest spot for a service in the destination sector and docks or pulls in.
internal sealed class DestinationDriver : Driver
{
    private const int Find = 0, ToZone = 1, InZone = 2, ToDock = 3, ToWait = 4, Wait = 5, Halt = 6;
    private const float WaitSeconds = 30f;

    private readonly Destination _dest;
    private readonly bool _highwayOnly;
    private readonly string _name;
    private Spot _spot;
    private ZoneApproach _go;
    private DockApproach _dock;
    private float _poll;
    private bool _waited;

    public string Message = "";
    public Vector3 Spot;
    public bool HasSpot, Missing, Parked;

    public DestinationDriver(Destination dest, bool highwayOnly)
    {
        _dest = dest; _highwayOnly = highwayOnly;
        _name = Destinations.Spot(dest.Kind);
        Status = "Looking for the " + _name;
    }

    public override SeatNeed Needs
    {
        get
        {
            if (_highwayOnly) return SeatNeed.None;
            if (Phase == ToDock && _dock != null && !_dock.Docking) return SeatNeed.Dock;
            if (Phase == ToZone && _go != null && _go.Moving && _spot?.Zone != null && _spot.Zone.timelinePrefab != null && !Taken()) return SeatNeed.Garage;
            return SeatNeed.None;
        }
    }

    public override bool ServicesScreens => Phase == InZone || (Phase == ToDock && _dock != null && _dock.Docking) || (Phase == ToZone && Taken());

    // Garages stop the truck themselves and play a cinematic as soon as it enters.
    private bool Taken()
    {
        var z = _spot?.Zone;
        if (z == null) return false;
        if (z.m_awaitingTimelineCinematic) return true;
        return z.timelinePrefab != null && (z.m_amenityActive || (z.m_truckInTrigger && GameAccess.GamePaused && !_highwayOnly));
    }

    private StepResult Finish(string msg)
    {
        Message = msg;
        if (_spot != null) { Spot = _spot.Pos; HasSpot = true; Parked = _spot.Zone != null && Phase != Halt; }
        return StepResult.Done;
    }

    private void HandBack(string msg)
    {
        Message = msg;
        HighwayDriver.Reset();
        if (!Pilot.Engaged) Pilot.Engage();
        Next(Halt, "Stopping");
    }

    protected override StepResult Run(float dt)
    {
        var truck = GameAccess.Truck;
        switch (Phase)
        {
            case Find:
            {
                if (_dest.Kind == Service.Sector) return Finish("Arrived in " + GameAccess.SectorLabel(_dest.Sector) + ".");
                if (truck.IsDocked)
                {
                    _spot = Destinations.CurrentDock();
                    return Finish("Docked at the " + _name + ".");
                }
                _poll -= dt;
                if (_poll > 0f) break;
                _poll = 1f;
                var spots = Destinations.Spots().FindAll(s => s.Kind == _dest.Kind);
                // Spots can take a moment to appear after a jump.
                if (spots.Count == 0)
                {
                    if (Timer <= 8f) return StepResult.Running;
                    Missing = true;
                    return Finish("The " + _name + " here is closed.");
                }
                if (_dest.Avoid.HasValue && spots.Exists(s => !_dest.Avoids(s))) spots.RemoveAll(_dest.Avoids);
                Vector3 me = GameAccess.TruckWorld;
                spots.Sort((a, b) => a.Rank(me).CompareTo(b.Rank(me)));
                var free = spots.Find(s => s.Free);
                if (free == null)
                {
                    _spot = spots[0];
                    if (_waited) return Finish("No " + _name + " dock is free.");
                    _waited = true;
                    var hp = _spot.Bay.HitchPoint != null ? _spot.Bay.HitchPoint.transform : _spot.Bay.transform;
                    HighwayDriver.Go(DockApproach.ApproachPoint(_spot.Bay, 200f), hp.up, null, 15f, 0f);
                    Next(ToWait, "Driving to the " + _name);
                    break;
                }
                _spot = free;
                if (free.Bay != null)
                {
                    _dock = new DockApproach(free.Bay, "the " + _name);
                    Next(ToDock, _dock.Status);
                }
                else if (free.Zone.m_truckInTrigger) return Finish("Arrived at the " + _name + ".");
                else
                {
                    _go = new ZoneApproach(free.Zone.m_collider, free.Zone.transform, free.Zone.name, false, free.Zone.timelinePrefab != null);
                    Next(ToZone, "Driving to the " + _name);
                }
                break;
            }
            case ToZone:
            {
                if (Taken()) { HighwayDriver.Reset(); Pilot.Release(); return Finish("Arrived at the " + _name + "."); }
                if (_highwayOnly && _go.Near(250f)) { HandBack("Near the " + _name + "."); break; }
                int r = _go.Tick(dt);
                if (r < 0) return _spot.Zone.m_truckInTrigger ? Finish("Arrived at the " + _name + ".") : Fail("Could not reach the " + _name);
                if (r > 0) Next(InZone, "Pulling in");
                break;
            }
            case InZone:
            {
                var z = _spot.Zone;
                if (Taken()) { Pilot.Release(); return Finish("Arrived at the " + _name + "."); }
                bool ready = z.m_amenityActive || GameAccess.GamePaused || _dest.Kind == Service.Parking;
                if (!ready && Pilot.Engaged) Pilot.Hold(dt);
                if ((ready && Timer > 1f) || Timer > 6f)
                {
                    if (!ready) Log.Warn($"{z.name} did not activate (in={z.m_truckInTrigger} full={z.m_truckFullyInTrigger}).");
                    return Finish("Arrived at the " + _name + ".");
                }
                break;
            }
            case ToDock:
            {
                // Another truck may take the bay on the way.
                _poll -= dt;
                if (_poll <= 0f && HighwayDriver.Active && HighwayDriver.Remaining < 600f)
                {
                    _poll = 1f;
                    if (!DockApproach.Free(_dock.Bay)) { HighwayDriver.Reset(); Next(Find, "Looking for another dock"); break; }
                }
                switch (_dock.Tick(dt, _highwayOnly))
                {
                    case DockStep.Near: HandBack("Near the " + _name + "."); break;
                    case DockStep.Blocked: return Finish(_dock.Why + ". Dock yourself.");
                    case DockStep.Docked: return Finish("Docked at the " + _name + ".");
                    default: Status = _dock.Status; break;
                }
                break;
            }
            case ToWait:
                if (_highwayOnly && HighwayDriver.Remaining < 200f) { HandBack("Near the " + _name + "."); break; }
                if (HighwayDriver.Tick(dt, 25f)) { HighwayDriver.Reset(); Next(Wait, "Waiting for a free dock"); }
                break;
            case Wait:
                Pilot.Hold(dt);
                _poll -= dt;
                if (_poll > 0f) break;
                _poll = 2f;
                if (Destinations.Spots().Exists(s => s.Kind == _dest.Kind && s.Free && !_dest.Avoids(s))) { Next(Find, "A dock is free"); break; }
                if (Timer > WaitSeconds) return Finish("No " + _name + " dock is free.");
                break;
            case Halt:
                if (Maneuver.Stop(dt) || Timer > 12f) return Finish(Message);
                break;
        }
        return StepResult.Running;
    }
}

// Pulls straight out of a garage before the next trip.
internal sealed class LeaveGarageDriver : Driver
{
    private readonly Vector3 _target, _dir, _up;
    private readonly bool _reverse;

    private LeaveGarageDriver(Vector3 target, Vector3 dir, Vector3 up, bool reverse)
    { _target = target; _dir = dir; _up = up; _reverse = reverse; Status = "Leaving the garage"; }

    public static LeaveGarageDriver Needed()
    {
        foreach (var z in GameAccess.FindAll<Il2Cpp.AmenityTriggerZone>())
        {
            if (z == null || z.timelinePrefab == null) continue;
            Maneuver.Zone(z.m_collider, z.transform, z.name, out Vector3 c, out Quaternion rot, out Vector3 half);
            if (!z.m_truckInTrigger && Vector3.Distance(c, GameAccess.TruckWorld) > Mathf.Max(half.x, half.z)) continue;
            Vector3 open = ZoneApproach.OpenSide(c, rot);
            bool reverse = Vector3.Dot(GameAccess.Truck.transform.forward, open) < 0f;
            Log.Info("Leaving garage " + (reverse ? "in reverse." : "forwards."));
            return new LeaveGarageDriver(c + open * 70f, open, rot * Vector3.up, reverse);
        }
        return null;
    }

    protected override StepResult Run(float dt)
    {
        if (Maneuver.Follow(_target, _dir, _up, _reverse, 8f, dt, 5f, _reverse ? 0f : 5f) || Timer > 40f) return StepResult.Done;
        return StepResult.Running;
    }
}
