using System;
using System.Collections.Generic;
using Il2Cpp;
using UnityEngine;

namespace TripCruseControl;

internal enum StepResult { Running, Done, Failed, NeedPlayer }

// Slow, precise movement modeled on DockingComputer.ProcessMoveToWaypoint.
internal static class Maneuver
{
    public static float Along, Lateral;

    private static DockingComputerConfig Cfg
    {
        get { var t = GameAccess.Truck; return t != null && t.dockingComputer != null ? t.dockingComputer.m_config : null; }
    }

    public static float SpeedFor(float dist)
    {
        float s = dist * 0.4f;
        try { var c = Cfg; if (c != null && c.m_targetForwardSpeedFromDistance != null) s = c.m_targetForwardSpeedFromDistance.Evaluate(dist); }
        catch { }
        return Mathf.Max(s, 0f);
    }

    // Moves the truck origin along a straight line ending at target, travelling in direction dir.
    // reverse: the truck backs along dir. Returns true when the target is reached.
    public static bool Follow(Vector3 target, Vector3 dir, Vector3 up, bool reverse, float maxSpeed, float dt, float tol = 1f, float endSpeed = 0f)
    {
        var truck = GameAccess.Truck;
        Pilot.Sample();
        Vector3 pos = GameAccess.TruckWorld;
        dir.Normalize();
        Vector3 rel = target - pos;
        Along = Vector3.Dot(rel, dir);
        Vector3 lat = rel - dir * Along;
        Lateral = lat.magnitude;

        bool towing = !reverse && truck.HitchedTrailersCount > 0;
        Vector3 drift = Vector3.ProjectOnPlane(truck.velocity, dir);
        bool calm = !reverse && !towing;
        Vector3 aim;
        if (calm)
        {
            float look = Mathf.Clamp(Along * 0.5f, 22f, 50f);
            aim = (lat + dir * look).normalized;
            if (Vector3.Angle(truck.transform.forward, dir) < 70f) aim = Vector3.RotateTowards(dir, aim, 45f * Mathf.Deg2Rad, 0f);
            float blend = Mathf.InverseLerp(4f, 22f, Along);
            aim = Vector3.Slerp(dir, aim, Mathf.Max(blend, Mathf.InverseLerp(1f, 4f, Lateral) * 0.6f));
            aim = aim.normalized * Mathf.Max(12f, Pilot.Speed) - Vector3.ClampMagnitude(drift, 6f) * 1.2f;
        }
        else if (towing)
        {
            // Merge onto the line gradually so the trailer arrives straight.
            float look = Mathf.Clamp(Along * 0.5f, 28f, 70f) + 8f * (truck.HitchedTrailersCount - 1);
            aim = Vector3.RotateTowards(dir, (lat + dir * look).normalized, 40f * Mathf.Deg2Rad, 0f);
            if (Vector3.Angle(truck.transform.forward, dir) > 70f) aim = (lat + dir * look).normalized;
            float blend = Mathf.InverseLerp(5f, 30f, Along);
            aim = Vector3.Slerp(dir, aim, Mathf.Max(blend, Lateral > 3f ? 0.5f : 0f));
            aim = aim.normalized * 15f - Vector3.ClampMagnitude(drift, 5f);
        }
        else
        {
            float look = Mathf.Clamp(Mathf.Abs(Along) * 0.6f, 10f, 35f);
            aim = lat + dir * look;
            // Near the end, hold the axis like the docking computer does.
            float blend = Mathf.InverseLerp(4f, 18f, Mathf.Abs(Along));
            aim = Vector3.Slerp(dir, aim.normalized, Mathf.Max(blend, Lateral > 1.5f ? 0.5f : 0f));
            aim = aim.normalized * 12f - drift * 2f;
        }

        float speed = Mathf.Min(maxSpeed, Mathf.Max(endSpeed, SpeedFor(Mathf.Max(0f, Along))));
        if (Along > tol && speed < 1.2f) speed = 1.2f;
        if (Along <= tol * 0.5f) speed = endSpeed;

        Vector3 face = reverse ? -aim : aim;
        float err = Vector3.Angle(truck.transform.forward, face);
        if (calm)
        {
            speed *= Mathf.Lerp(1f, 0.1f, Mathf.InverseLerp(15f, 50f, err));
            Pilot.Smooth = true; Pilot.Pivoting = true;
            Pilot.Command(face, up, speed, dt);
            return Along <= tol;
        }
        speed *= Mathf.Lerp(1f, towing ? 0.5f : 0.1f, Mathf.InverseLerp(8f, 35f, err));
        if (towing && err > 35f && Along > 20f) speed = Mathf.Max(speed, 5f);
        Pilot.Command(face, up, reverse ? -speed : speed, dt, towing ? 1.2f : 1.3f);
        return Along <= tol;
    }

    // Rotates in place. Returns true when aligned.
    public static bool Face(Vector3 face, Vector3 up, float dt, float tol = 5f)
    {
        Pilot.Command(face, up, 0f, dt, 1.2f);
        var tr = GameAccess.Truck.transform;
        return Vector3.Angle(tr.forward, face) < tol && Vector3.Angle(tr.up, up) < tol * 2.5f && Pilot.LocalAngVel.magnitude < 0.08f;
    }

    // Brakes to a stop. Returns true once still.
    public static bool Stop(float dt, float limit = 0.4f)
    {
        Pilot.Hold(dt);
        if (Pilot.Speed < 1.2f && Pilot.LocalAngVel.magnitude < 0.05f) { Pilot.Settle(); return true; }
        return Pilot.Speed < limit;
    }

    // Flies directly to a nearby point. Returns true on arrival.
    public static bool MoveTo(Vector3 target, Vector3 up, float maxSpeed, float dt, float radius = 6f)
    {
        var truck = GameAccess.Truck;
        Pilot.Sample();
        Vector3 rel = target - GameAccess.TruckWorld;
        float d = rel.magnitude;
        if (d < radius) { Pilot.Hold(dt); return true; }
        float err = Vector3.Angle(truck.transform.forward, rel);
        float speed = Mathf.Min(maxSpeed, Mathf.Max(2f, SpeedFor(d)));
        speed *= Mathf.Lerp(1f, 0f, Mathf.InverseLerp(10f, 40f, err));
        Vector3 drift = Vector3.ProjectOnPlane(truck.velocity, rel.normalized);
        Pilot.Command(rel.normalized * Mathf.Max(10f, Pilot.Speed) - drift, up, speed, dt, 1.2f);
        return false;
    }

    // Distance from the truck origin back to the end of the last trailer.
    public static float RigLength()
    {
        var truck = GameAccess.Truck;
        int n = truck != null ? truck.HitchedTrailersCount : 0;
        return 15f + n * 45f;
    }

    public static float RigCenterOffset()
    {
        var truck = GameAccess.Truck;
        int n = truck != null ? truck.HitchedTrailersCount : 0;
        return n == 0 ? 0f : 15f + n * 22.5f;
    }

    // Picks the clearest direction to travel through a zone.
    public static Vector3 ChooseEntry(Vector3 center, Quaternion rot, Vector3 half, float runUp, string id, bool preferLong = true)
    {
        var o = BayOverrides.Get(id);
        Vector3 f = rot * Vector3.forward, r = rot * Vector3.right;
        var cands = new List<Vector3>();
        if (preferLong && half.x > half.z * 1.3f) cands.AddRange(new[] { r, -r, f, -f });
        else cands.AddRange(new[] { f, -f, r, -r });
        Vector3 from = GameAccess.TruckWorld;
        Vector3 approach = (center - from).normalized;
        Vector3 best = cands[0]; float bestScore = float.MinValue;
        for (int i = 0; i < cands.Count; i++)
        {
            Vector3 d = cands[i];
            float score = (i < 2 ? 150f : 0f);
            score += FreeRun(center, -d, runUp + 80f) * 2f;
            score += FreeRun(center, d, 100f) * 2f;
            // Prefer entering from the side the truck is coming from.
            score += Vector3.Dot(d, approach) * 120f;
            var truck = GameAccess.Truck;
            if (truck != null && truck.HitchedTrailersCount > 0)
            {
                // A loaded rig needs room to swing onto the line, and space for the whole trailer.
                score += FreeRun(center, -d, runUp + 250f, 12f);
                if (Vector3.Distance(from, center) < 500f) score += Vector3.Dot(d, truck.transform.forward) * 200f;
            }
            if (score > bestScore) { bestScore = score; best = d; }
        }
        return o.Flip ? -best : best;
    }

    public static float FreeRun(Vector3 fromWorld, Vector3 dir, float max, float radius = 7f, Rigidbody ignore = null, bool skipTraffic = false)
    {
        try
        {
            var hits = Physics.SphereCastAll(GameAccess.ToScene(fromWorld), radius, dir, max, ~0, QueryTriggerInteraction.Ignore);
            float best = max;
            for (int i = 0; i < hits.Length; i++)
            {
                var c = hits[i].collider;
                if (c == null || PathBuilder.IsOwn(c) || PathBuilder.Ignorable(c, hits[i].distance)) continue;
                var rb = c.attachedRigidbody;
                if (rb != null && ignore != null && rb.Pointer == ignore.Pointer) continue;
                if (rb != null && !rb.isKinematic && rb.mass < 2000f) continue;
                if (skipTraffic && PathBuilder.IsTraffic(rb)) continue;
                if (hits[i].distance < best) best = hits[i].distance;
            }
            return best;
        }
        catch (Exception ex) { Log.Error("Free run", ex); return max; }
    }

    // True when a loaded rig is already on the approach line and can drive straight in.
    public static bool Lined(Vector3 center, Vector3 dir, float maxBack, float minBack = 40f)
    {
        var truck = GameAccess.Truck;
        if (truck == null || truck.HitchedTrailersCount == 0) return false;
        Vector3 rel = center - GameAccess.TruckWorld;
        float back = Vector3.Dot(rel, dir);
        float lat = (rel - dir * back).magnitude;
        return back > minBack && back < maxBack && lat < Mathf.Clamp(back * 0.12f, 8f, 30f) && Vector3.Angle(truck.transform.forward, dir) < 20f;
    }

    public static void Zone(Collider c, Transform t, string id, out Vector3 center, out Quaternion rot, out Vector3 half)
    {
        GameAccess.ZoneBox(c, t, out Vector3 sc, out rot, out half);
        center = GameAccess.ToWorld(sc) + rot * BayOverrides.Get(id).Offset;
    }

    public static MaglockLever.HitchState LeverState
    {
        get { var l = GameAccess.Lever; return l != null ? l.GetIconState() : MaglockLever.HitchState.Error; }
    }

    public static void PullLever()
    {
        var l = GameAccess.Lever;
        Log.Info("Pulling maglock lever (" + LeverState + ").");
        if (l != null) l.OnInteract();
        else GameAccess.Press(GameAccess.Truck.maglockLeverInteractTarget);
    }
}

// Shared state for the per-step drivers.
internal abstract class Driver
{
    public string Status = "";
    public string Reason = "";
    protected int Phase;
    protected float Timer;

    protected void Next(int phase, string status)
    {
        Phase = phase; Timer = 0f; Status = status;
        Log.Info($"{GetType().Name}: {status}");
    }

    protected StepResult Fail(string why) { Reason = why; return StepResult.Failed; }
    protected StepResult Ask(string why) { Reason = why; return StepResult.NeedPlayer; }

    public StepResult Tick(float dt)
    {
        Timer += dt;
        if (HighwayDriver.Failed) return Fail(HighwayDriver.FailReason);
        return Run(dt);
    }

    protected abstract StepResult Run(float dt);
    public virtual void Abort() { }
    // The step ahead, for steps that may need someone in the driver's seat.
    public virtual SeatNeed Needs => SeatNeed.None;
    public void Carry() => Timer = 0f;
    // True while the driver has to keep running through game screens and cinematics.
    public virtual bool ServicesScreens => false;
}
