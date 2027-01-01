using System;
using HarmonyLib;
using Il2Cpp;
using UnityEngine;

namespace TripCruseControl;

// Lines up with the cargo bay, pulls the trailers fully inside, stops, and unhitches.
internal sealed class DropoffDriver : Driver
{
    private static string _insideBay = "";
    private readonly JobTripInfo _job;
    private readonly bool _highwayOnly;
    private CargoBay _bay;
    private Vector3 _center, _dir, _up, _start, _end;
    private float _runUp;
    private int _tries, _pulls;
    private bool _released;
    private float _poll, _loose;

    public override SeatNeed Needs => !_highwayOnly && Phase >= 1 && Phase <= 4 ? SeatNeed.Unhitch : SeatNeed.None;

    public DropoffDriver(JobTripInfo job, bool highwayOnly) { _job = job; _highwayOnly = highwayOnly; }

    public static CargoBay FindBay(string id)
    {
        try
        {
            var t = CargoTracker.Get();
            var b = t != null ? t.GetCargoBayInCurrentSectorById(id) : null;
            if (b != null) return b;
        }
        catch (Exception ex) { Log.Error("Find bay", ex); }
        foreach (var b in GameAccess.FindAll<CargoBay>()) if (b != null && b.bayId != null && b.bayId.Trim() == id.Trim()) return b;
        return null;
    }

    private bool Inside()
    {
        var truck = GameAccess.Truck;
        int n = truck.HitchedTrailersCount;
        if (n == 0) return false;
        if (Maneuver.LeverState == MaglockLever.HitchState.DropOffPossible) return true;
        for (int i = 0; i < n; i++)
        {
            var c = truck.GetHitchedContainer(i);
            if (c == null || !(c.FullyInsideDestinationCargoBay || _bay.FullyInside(c.gameObject))) return false;
        }
        return true;
    }

    protected override StepResult Run(float dt)
    {
        var truck = GameAccess.Truck;
        if (_released && truck.HitchedTrailersCount == 0) return StepResult.Done;
        if (truck.HitchedTrailersCount == 0)
        {
            if (_job.Story == null) return Fail("The trailer came loose before delivery");
            // Story scripts can release the trailer themselves.
            Pilot.Hold(dt); _loose += dt;
            return _loose > 4f ? Fail("The trailer came loose before delivery") : StepResult.Running;
        }

        switch (Phase)
        {
            case 0:
            {
                if (_job.Story != null)
                {
                    _poll -= dt;
                    if (_poll > 0f) { Pilot.Hold(dt); break; }
                    _poll = 1f;
                    _job.RefreshDropBay();
                    _bay = _job.DropBay.Length > 0 ? FindBay(_job.DropBay) : null;
                    if (_bay == null || !StoryJobs.DropReady(_job))
                    {
                        float early = _job.Jit ? GameAccess.MinutesBetween(GameAccess.NowTicks, _job.WindowBegin) : 0f;
                        if (early > -0.1f && early < 30f)
                        {
                            Timer = 0f;
                            Status = "Waiting " + GameAccess.Duration(Mathf.Max(0f, early) + 0.5f) + " for the delivery window";
                            break;
                        }
                        Status = "Waiting for a drop bay";
                        if (Timer < 20f || (StoryJobs.Talking && Timer < 120f)) break;
                        return Ask("No drop bay was assigned. Deliver the trailer yourself");
                    }
                }
                else
                {
                    _job.RefreshDropBay();
                    _bay = FindBay(_job.DropBay);
                }
                if (_bay == null) return Timer > 15f ? Fail("Could not find bay " + _job.DropBay) : StepResult.Running;
                _insideBay = "";
                Maneuver.Zone(_bay.coll, _bay.transform, _job.DropBay, out _center, out Quaternion rot, out Vector3 half);
                _up = rot * Vector3.up;
                _runUp = 130f + Maneuver.RigLength();
                _dir = Maneuver.ChooseEntry(_center, rot, half, _runUp, _job.DropBay);
                float free = Maneuver.FreeRun(_center, -_dir, _runUp + 20f);
                _runUp = Mathf.Clamp(free - 20f, 70f, _runUp);
                Setup();
                Log.Info($"Bay {_job.DropBay} center={_center} half={half} dir={_dir} runUp={_runUp:0}");
                if (Inside()) { Next(4, "Stopping in the bay"); break; }
                if (!_highwayOnly && Maneuver.Lined(_center, _dir, _runUp + 150f)) { HighwayDriver.Reset(); Next(3, "Entering bay " + _job.DropBay); break; }
                HighwayDriver.Go(_start, _up, null, 18f, 10f, _dir);
                Next(1, "Driving to bay " + _job.DropBay);
                break;
            }
            case 1:
                if (_highwayOnly && HighwayDriver.Remaining < 250f) return Ask("Park the trailer in bay " + _job.DropBay + " and unhitch");
                if (HighwayDriver.Remaining < 400f && Inside()) { HighwayDriver.Reset(); Next(4, "Stopping in the bay"); break; }
                if (HighwayDriver.Remaining < 150f && Maneuver.Lined(_center, _dir, _runUp + 200f, 80f)) { HighwayDriver.Reset(); Next(3, "Entering bay " + _job.DropBay); break; }
                if (HighwayDriver.Tick(dt, 25f)) { HighwayDriver.Reset(); Next(2, "Lining up with bay " + _job.DropBay); }
                break;
            case 2:
            {
                // Pull forward while turning so the trailer swings in behind.
                Vector3 to = _center - GameAccess.TruckWorld;
                float err = Vector3.Angle(truck.transform.forward, to);
                if (Inside()) { Next(4, "Stopping in the bay"); break; }
                if (err < 15f || Timer > 20f) { Next(3, "Entering bay " + _job.DropBay); break; }
                Pilot.Command(to, _up, err < 90f || truck.HitchedTrailersCount > 1 ? 7f : 5f, dt, 1.25f);
                break;
            }
            case 3:
            {
                float max = 12f / HighwayDriver.Care;
                // Slow down once the trailers are near the middle of the bay.
                float toMid = Vector3.Dot(_center + _dir * Maneuver.RigCenterOffset() - GameAccess.TruckWorld, _dir);
                bool inside = Inside();
                if (toMid < 30f || inside) max = Mathf.Min(max, 5f);
                // Give a swinging trailer time to straighten before it crosses the bay.
                if (!inside && toMid < 70f && Pilot.Bend > 10f) max = Mathf.Min(max, 3f);
                bool end = Maneuver.Follow(_end, _dir, _up, false, max, dt, 2f);
                if (inside && (toMid < 12f || end || Maneuver.FreeRun(GameAccess.TruckWorld, _dir, 40f) < 35f)) { Next(4, "Stopping in the bay"); break; }
                if (end) { Next(6, "Waiting for the trailer to settle"); break; }
                if (Timer > 90f + 30f * (truck.HitchedTrailersCount - 1)) return Retry();
                break;
            }
            case 6:
            {
                Pilot.Command(_dir, _up, 0f, dt);
                if (Inside()) { Next(4, "Stopping in the bay"); break; }
                if (Timer > 8f || (Timer > 3f && Pilot.Bend < 3f)) return Retry();
                break;
            }
            case 4:
                if (!Maneuver.Stop(dt) && Timer < 12f) break;
                if (Timer > 12f) Pilot.Settle();
                if (Timer < 1f) break;
                if (!Inside()) return Retry();
                _released = true;
                Maneuver.PullLever();
                Next(5, "Unhitching");
                break;
            case 5:
                Pilot.Hold(dt);
                if (Timer > 5f)
                {
                    if (++_pulls > 1 && SeatWatch.Learn(SeatNeed.Unhitch)) { _pulls = 0; Next(4, "Stopping in the bay"); break; }
                    if (_pulls > 2) return Ask("Unhitch the trailer in bay " + _job.DropBay);
                    Maneuver.PullLever(); Timer = 0f;
                }
                break;
        }
        return StepResult.Running;
    }

    private void Setup()
    {
        _start = _center - _dir * _runUp;
        _end = _center + _dir * (Maneuver.RigCenterOffset() + 20f);
    }

    private StepResult Retry()
    {
        _released = false;
        if (++_tries > 2) return Fail($"Could not get the trailer into bay {_job.DropBay}");
        Log.Warn($"Bay {_job.DropBay} entry failed (inside='{_insideBay}', lat={Maneuver.Lateral:0.0}, bend={Pilot.Bend:0}). A correction can be added to TripCruseControl.bays.txt as {GameAccess.CurrentSectorId()}/{_job.DropBay}.");
        if (_tries == 2 && Maneuver.FreeRun(_center, _dir, _runUp) > _runUp * 0.8f) _dir = -_dir;
        Setup();
        float extra = Mathf.Clamp(Maneuver.FreeRun(_start, -_dir, 80f) - 20f, 0f, 60f);
        HighwayDriver.Go(_start - _dir * extra, _up, null, 15f, 9f, _dir);
        Next(1, "Trying bay " + _job.DropBay + " again");
        return StepResult.Running;
    }

    [HarmonyPatch(typeof(CargoBay), "OnFullyInside")]
    private static class FullyInsidePatch
    {
        private static void Postfix(CargoBay __instance, GameObject insideObject)
        {
            try
            {
                if (__instance == null || insideObject == null || !TripController.Active) return;
                var c = insideObject.GetComponentInParent<CargoContainer>();
                if (c != null && c.hitched && __instance.bayId == TripController.Job.DropBay) _insideBay = __instance.bayId;
            }
            catch { }
        }
    }
}
