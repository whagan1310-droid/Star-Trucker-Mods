using System;
using System.Collections.Generic;
using Il2Cpp;
using UnityEngine;

namespace TripCruseControl;

// Weigh stations are one-way lanes: traffic enters at the open end and stops
// before the barrier at the far end, which lifts once the check is done.
internal sealed class WeighDriver : Driver
{
    private readonly WeighStationManager _mgr;
    private readonly bool _highwayOnly;
    private readonly string _onward;
    private WeighStation _st;
    private Vector3 _center, _dir, _up, _target;
    private float _half, _width, _run, _still;
    private int _tries;
    private bool _open;

    public override SeatNeed Needs => !_highwayOnly && Phase >= 1 && Phase <= 3 ? SeatNeed.Weigh : SeatNeed.None;

    public WeighDriver(WeighStationManager m, bool highwayOnly, string onward = null) { _mgr = m; _highwayOnly = highwayOnly; _onward = onward; }

    public static WeighStationManager Pending()
    {
        var m = GameAccess.Find<WeighStationManager>();
        return m != null && m.m_requestWeighIn && !m.m_weighInCompleted ? m : null;
    }

    // Direction of travel through a station. The barrier marks the exit.
    public static Vector3 LaneDir(WeighStation s, Vector3 center, Quaternion rot)
    {
        Vector3 f = rot * Vector3.forward;
        try
        {
            var root = s.transform.parent != null ? s.transform.parent : s.transform;
            var barrier = root.Find("WeighStation_Barriers");
            if (barrier != null && barrier.childCount > 0)
            {
                float side = Vector3.Dot(GameAccess.WorldOf(barrier.GetChild(0)) - center, f);
                if (Mathf.Abs(side) > 20f) return side > 0f ? f : -f;
            }
        }
        catch (Exception ex) { Log.Error("Weigh barrier", ex); }
        return -f;
    }

    private void Choose()
    {
        var truck = GameAccess.Truck;
        Vector3 pos = GameAccess.TruckWorld, fwd = truck.transform.forward;
        Vector3? next = null;
        if (_onward != null) { var g = GateDriver.Find(_onward); if (g != null) next = GameAccess.WorldOf(g); }

        var all = new List<WeighStation>();
        var list = _mgr.m_weighStationInstances;
        for (int i = 0; list != null && i < list.Length; i++) if (list[i] != null) all.Add(list[i]);
        if (all.Count == 0) all.AddRange(GameAccess.FindAll<WeighStation>());

        float best = float.MaxValue;
        foreach (var s in all)
        {
            if (s == null || !s.gameObject.activeInHierarchy) continue;
            Maneuver.Zone(s.coll, s.transform, "weigh", out var c, out var r, out var h);
            Vector3 d = LaneDir(s, c, r);
            if (BayOverrides.Get("weigh").Flip) d = -d;
            Vector3 entry = c - d * (h.z + 200f);
            Vector3 to = entry - pos;
            float cost = to.magnitude;
            cost += (1f - Vector3.Dot(fwd, to.normalized)) * 250f;
            cost += (1f - Vector3.Dot(d, to.normalized)) * 400f;
            if (next.HasValue)
            {
                Vector3 on = next.Value - c;
                cost += on.magnitude + (1f - Vector3.Dot(d, on.normalized)) * 250f;
            }
            if (s.isFullyInside) cost = -1f;
            if (cost < best) { best = cost; _st = s; _center = c; _dir = d; _up = r * Vector3.up; _half = h.z; _width = h.x; }
        }
    }

    protected override StepResult Run(float dt)
    {
        if (_mgr == null) return StepResult.Done;
        bool finished = _mgr.m_weighInCompleted || !_mgr.m_requestWeighIn;
        if (finished && Phase < 4)
        {
            if (_st == null || Phase < 2 || Vector3.Distance(GameAccess.TruckWorld, _center) > _half + 60f) return StepResult.Done;
            _still = 0f; Next(4, "Leaving the weigh station");
        }
        if (Phase > 0 && _st == null) return StepResult.Done;

        switch (Phase)
        {
            case 0:
            {
                Choose();
                if (_st == null) return Ask("Report to the weigh station");
                _target = _center + _dir * Mathf.Min(Maneuver.RigCenterOffset(), Mathf.Max(0f, _half - 30f));
                _run = _half + 140f + Maneuver.RigLength();
                _run = Mathf.Clamp(Maneuver.FreeRun(_center, -_dir, _run + 20f, 10f) - 20f, _half + 40f, _run);
                Log.Info($"Weigh station {(_st.transform.parent != null ? _st.transform.parent.name : _st.name)} center={_center} dir={_dir} run={_run:0}");
                if (_st.isFullyInside) { Next(3, "Weighing in"); break; }
                if (!_highwayOnly && Maneuver.Lined(_center, _dir, _run + 150f, 0f)) { Next(2, "Entering the weigh station"); break; }
                HighwayDriver.Go(_center - _dir * _run, _up, null, 18f, 12f, _dir);
                Next(1, "Driving to the weigh station");
                break;
            }
            case 1:
                if (_highwayOnly && HighwayDriver.Remaining < 250f) return Ask("Stop at the weigh station");
                if (HighwayDriver.Remaining < 150f && Maneuver.Lined(_center, _dir, _run + 200f, _half + 60f)) { HighwayDriver.Reset(); Next(2, "Entering the weigh station"); break; }
                if (HighwayDriver.Tick(dt, 25f)) { HighwayDriver.Reset(); Next(2, "Entering the weigh station"); }
                break;
            case 2:
            {
                var truck = GameAccess.Truck;
                Vector3 rel = _center - GameAccess.TruckWorld;
                float back = Vector3.Dot(rel, _dir);
                float lat = (rel - _dir * back).magnitude;
                float err = Vector3.Angle(truck.transform.forward, _dir);
                // Go around again rather than clip the lane walls.
                if (back < _half + 50f && back > _half - 10f && (lat > _width * 0.6f || err > 25f)) return Retry($"off line (lat={lat:0}, err={err:0})");
                if (back < -_half) return Retry("past the lane");

                float max = Mathf.Lerp(11f, 18f, Mathf.InverseLerp(_half + 60f, _half + 200f, back)) / HighwayDriver.Care;
                max = Mathf.Min(max, 3f + Mathf.Max(0f, Vector3.Dot(_target - GameAccess.TruckWorld, _dir)) * 0.15f);
                bool there = Maneuver.Follow(_target, _dir, _up, false, max, dt, 4f);
                if (there || (_st.isFullyInside && Maneuver.Along < 15f)) { _still = 0f; Next(3, "Weighing in"); }
                else if (Timer > 100f) return Retry("timed out");
                break;
            }
            case 3:
            {
                Pilot.Sample();
                if (!_st.isFullyInside && Timer > 4f && Maneuver.FreeRun(GameAccess.TruckWorld, _dir, 40f) > 30f && Timer < 20f)
                {
                    // Creep forward until the whole rig is inside.
                    Maneuver.Follow(_target + _dir * 25f, _dir, _up, false, 3f, dt, 2f);
                    break;
                }
                Pilot.Hold(dt);
                _still = Pilot.Speed < 0.6f ? _still + dt : 0f;
                if (_still > 1f && Pilot.Speed > 0.05f) { Pilot.Settle(); _still = 0f; }
                if (!_st.isFullyInside && Timer > 25f) return Retry("rig not fully inside");
                if (Timer > 30f && SeatWatch.Learn(SeatNeed.Weigh)) break;
                if (Timer > 60f) return Ask("Finish the weigh-in");
                break;
            }
            case 4:
            {
                // Wait for the barrier, then drive straight out before turning.
                Vector3 exit = _center + _dir * (_half + 60f + Maneuver.RigLength());
                if (!_open)
                {
                    float toBarrier = _half + 60f - Vector3.Dot(GameAccess.TruckWorld - _center, _dir);
                    bool clear = toBarrier <= 0f || Maneuver.FreeRun(GameAccess.TruckWorld, _dir, toBarrier, 8f) >= toBarrier;
                    _still = clear ? _still + dt : 0f;
                    if (_still < 1.5f && Timer < 25f) { Pilot.Hold(dt); break; }
                    _open = true;
                }
                if (Maneuver.Follow(exit, _dir, _up, false, 14f, dt, 10f, 12f) || Timer > 60f) return StepResult.Done;
                break;
            }
        }
        return StepResult.Running;
    }

    private StepResult Retry(string why)
    {
        Log.Warn("Weigh station approach failed: " + why);
        if (++_tries > 2) return Ask("Stop at the weigh station");
        HighwayDriver.Go(_center - _dir * _run, _up, null, 15f, 10f, _dir);
        Next(1, "Lining up with the weigh station again");
        return StepResult.Running;
    }
}
