using Il2Cpp;
using UnityEngine;

namespace TripCruseControl;

// Finds the job's trailer, reverses into alignment the way DockingComputer backs into a dock, and hitches.
internal sealed class PickupDriver : Driver
{
    private readonly JobTripInfo _job;
    private readonly bool _highwayOnly;
    private CargoContainer _cargo;
    private MaglockHitchPoint _hitch;
    private Vector3 _out, _up, _anchorLocal = new Vector3(0f, 4.8f, -15.2f);
    private float _stage = 50f, _final = 14.5f;
    private int _tries, _pulls;
    private bool _manual;

    public override SeatNeed Needs => !_highwayOnly && !_manual && ((Phase >= 1 && Phase <= 4) || Phase == 6) ? SeatNeed.Hitch : SeatNeed.None;

    public PickupDriver(JobTripInfo job, bool highwayOnly) { _job = job; _highwayOnly = highwayOnly; }

    // Truck origin when its anchor sits `gap` metres out from the trailer hitch, facing away.
    private Vector3 Pose(float gap)
    {
        Vector3 anchor = GameAccess.ToWorld(_hitch.anchorPosition) + _out * gap;
        Quaternion rot = Quaternion.LookRotation(_out, _up);
        return anchor - rot * _anchorLocal;
    }

    private bool Choose()
    {
        _cargo = _job.FindCargo();
        if (_cargo == null) return false;
        var truck = GameAccess.Truck;
        _anchorLocal = truck.transform.InverseTransformPoint(truck.maglockConnector.anchorPosition);
        var cfg = truck.dockingComputer != null ? truck.dockingComputer.m_config : null;
        if (cfg != null)
        {
            _stage = Mathf.Clamp(cfg.m_waypointOffsetFromHitchPoint.z, 30f, 70f);
            _final = Mathf.Clamp(cfg.m_finalTargetOffsetFromHitchPoint.z + _anchorLocal.z, -1.5f, 1f);
        }
        _up = _cargo.transform.up;
        float best = float.MinValue; _hitch = null;
        foreach (var hp in _cargo.HitchPoints())
        {
            if (hp == null || hp.mechanicalHitchInstance != null) continue;
            Vector3 o = hp.transform.forward;
            Vector3 a = GameAccess.ToWorld(hp.anchorPosition);
            float free = Maneuver.FreeRun(a + o * 8f, o, 120f, 6f, _cargo.rb);
            float score = free - Vector3.Distance(a, GameAccess.TruckWorld) * 0.01f;
            if (score > best) { best = score; _hitch = hp; _out = o; }
        }
        if (_hitch != null) Log.Info($"Pickup cargo {_cargo.trackingId} out={_out} score={best:0}");
        return _hitch != null;
    }

    private bool CanHitch()
    {
        var mc = GameAccess.Truck.maglockConnector;
        if (mc == null || !mc.hitchPossible) return false;
        var hp = mc.availableHitchPoint;
        return hp == null || hp.cargo == null || hp.cargo.trackingId == _cargo.trackingId;
    }

    protected override StepResult Run(float dt)
    {
        var truck = GameAccess.Truck;
        if (_job.Hitched) return StepResult.Done;
        if (truck.HitchedTrailersCount > 0) return Ask("Unhitch the other trailer first");
        if (Phase > 0 && (_cargo == null || _hitch == null)) { Next(0, "Looking for the trailer"); return StepResult.Running; }
        if (Phase > 1) { _out = _hitch.transform.forward; _up = _cargo.transform.up; }

        switch (Phase)
        {
            case 0:
                if (_job.Story != null)
                {
                    // Story steps often unlock towing a moment after they begin.
                    if (!StoryJobs.CanTow(_job.Story.Cargo)) { Pilot.Hold(dt); Status = "Waiting to be allowed to tow"; return Timer > 10f ? Ask("The trailer can't be towed yet. Hitch it yourself") : StepResult.Running; }
                    if (!Choose())
                    {
                        Pilot.Hold(dt);
                        if (_cargo != null && Timer > 3f) return Ask("This trailer is unusual. Hitch it yourself");
                        return Timer > 20f ? Ask("Could not find the trailer. Hitch it yourself") : StepResult.Running;
                    }
                    if (StoryJobs.Unusual(_cargo))
                    {
                        _manual = true;
                        HighwayDriver.Go(Pose(120f), _up, null, 15f, 0f);
                        Next(1, "Driving to the trailer");
                        break;
                    }
                }
                else if (!Choose()) { Pilot.Hold(dt); return Timer > 20f ? Fail("Could not find the job's trailer") : StepResult.Running; }
                HighwayDriver.Go(Pose(_stage), _up, null, 18f, 4f);
                Next(1, "Driving to the trailer");
                break;
            case 1:
                if (_highwayOnly && HighwayDriver.Remaining < 200f) return Ask("Hitch the trailer");
                if (_manual)
                {
                    if (HighwayDriver.Tick(dt, 30f)) { HighwayDriver.Reset(); Next(8, "Stopping near the trailer"); }
                    break;
                }
                if (HighwayDriver.Tick(dt, 15f)) { HighwayDriver.Reset(); Next(2, "Getting into position"); }
                break;
            case 2:
                if (Maneuver.MoveTo(Pose(_stage), _up, 8f, dt, 5f) || Timer > 25f) Next(3, "Turning around to reverse");
                break;
            case 3:
                if (Maneuver.Face(_out, _up, dt, 4f) || Timer > 25f) Next(4, "Reversing to the trailer");
                break;
            case 4:
            {
                bool there = Maneuver.Follow(Pose(_final), -_out, _up, true, 6f, dt, 0.3f);
                if (CanHitch() && Maneuver.Along < 3f) { _pulls = 0; Pilot.Settle(); Maneuver.PullLever(); Next(5, "Hitching"); break; }
                if (there || Maneuver.Along < -1f)
                {
                    Pilot.Hold(dt);
                    if (Maneuver.Lateral < 1.5f && Pilot.AngleError < 8f) Next(6, "Settling at the hitch");
                    else return Retry();
                }
                else if (Timer > 60f) return Retry();
                break;
            }
            case 5:
                Pilot.Hold(dt);
                if (Timer > 4f)
                {
                    if (++_pulls > 1) { Next(6, "Settling at the hitch"); break; }
                    Maneuver.PullLever(); Timer = 0f;
                }
                break;
            case 6:
            {
                Pilot.Hold(dt);
                if (CanHitch() && _pulls < 2) { _pulls++; Maneuver.PullLever(); Next(5, "Hitching"); break; }
                if (Timer < 2f) break;
                if (SeatWatch.Learn(SeatNeed.Hitch)) { _pulls = 0; Timer = 0f; break; }
                if (_job.Story != null) return Ask("Hitch the trailer yourself");
                float gap = Vector3.Distance(truck.maglockConnector.anchorPosition, _hitch.anchorPosition);
                float ang = Vector3.Angle(truck.transform.forward, _out);
                if (gap < 3f && ang < 12f)
                {
                    Log.Warn($"Lever hitch unavailable; using fallback hitch (gap {gap:0.0} m, {ang:0} deg).");
                    Pilot.Settle();
                    truck.ForceHitchCargo(_cargo);
                    _pulls = 5; Next(7, "Hitching");
                    break;
                }
                return Retry();
            }
            case 7:
                Pilot.Hold(dt);
                if (Timer > 5f) return Ask("Hitch the trailer");
                break;
            case 8:
                if (Maneuver.Stop(dt) || Timer > 12f) return Ask("This trailer is unusual. Hitch it yourself");
                break;
        }
        return StepResult.Running;
    }

    private StepResult Retry()
    {
        Log.Warn($"Hitch attempt failed: along={Maneuver.Along:0.0} lat={Maneuver.Lateral:0.0} err={Pilot.AngleError:0.0} lever={Maneuver.LeverState}");
        _pulls = 0;
        if (++_tries > 2) return Ask("Hitch the trailer");
        Next(2, "Trying the hitch again");
        return StepResult.Running;
    }
}
