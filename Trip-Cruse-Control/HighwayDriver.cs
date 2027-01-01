using System;
using System.Collections.Generic;
using Il2Cpp;
using UnityEngine;

namespace TripCruseControl;

// Follows a NavPath the way AIVehicleBase does: speed-scaled look-ahead,
// slower turns, braking for traffic ahead, and a stuck failsafe.
internal static class HighwayDriver
{
    public static NavPath Path;
    public static float Progress;
    public static float OffRoute;
    public static Vector3 Target;
    public static float SpeedScale = 1f;
    public static float SpeedCap;
    public static float Care = 1f;    // >1 for fragile or multi-trailer loads
    private static float _limitSmooth = float.MaxValue, _smoothSpeed;
    public static bool Failed;
    public static string FailReason = "";
    public static string Note = "";
    public static float Avoidance;
    public static float MaxOff, SumOff;
    public static int OffSamples;

    // Towing guidance tuning.
    public static float TowLookBase = 40f, TowLookPerSpeed = 2f, TowDrift = 0.6f, TowAccel = 3.5f, TowTurnUse = 0.55f, TowGrip = 3.5f;

    // Guidance tuning without a trailer.
    public static float CruiseLookBase = 40f, CruiseLookPerSpeed = 2.6f, CruiseDrift = 1.1f, CruiseTurnUse = 0.6f, CruiseGrip = 2.8f, CruiseCurve = 0.6f, CruiseFilter = 4f;

    private static Vector3 _goal, _up, _arriveDir, _face;
    private static NavGraph.Node _end;
    private static float _approach, _arriveSpeed;
    private static float _stuckTime, _offTime, _waitTime, _scan, _wallTime, _pushTime;
    private static Vector3 _stuckAnchor;
    private static int _replans;
    private static bool _joined, _pivot;
    public static float Posted;     // speed limit in mph, 0 = none
    public static float CruiseNow;  // cruise speed in m/s before slowdowns
    private static readonly float[] Telemetry = new float[4];

    public static float Remaining => Path != null ? Mathf.Max(0f, Path.Length - Progress) : 0f;
    public static bool Active => Path != null;

    public static void Reset()
    {
        Path = null; Progress = 0f; OffRoute = 0f; Failed = false; FailReason = ""; Note = "";
        _replans = 0; Avoidance = 0f; Posted = 0f; CruiseNow = 0f; Pilot.LegalCap = 0f; _limitSmooth = float.MaxValue; _face = Vector3.zero;
        ObstacleAvoider.Reset();
        Pilot.Sample();
        _smoothSpeed = Pilot.Speed;
        AppDomain.CurrentDomain.SetData("TripCruseControl.Route", null);
        AppDomain.CurrentDomain.SetData("TripCruseControl.Telemetry", null);
    }

    // Carries on along the same path after stopping on it for a while.
    public static void Carry()
    {
        _stuckTime = _offTime = _waitTime = _wallTime = _pushTime = 0f; _stuckAnchor = GameAccess.TruckWorld;
        _limitSmooth = float.MaxValue;
        Pilot.Sample();
        _smoothSpeed = Pilot.Speed;
    }

    // arriveDir: the heading the truck should have on arrival, or zero for any.
    public static void Go(Vector3 goalWorld, Vector3 up, NavGraph.Node end = null, float approachSpeed = 0f, float arriveSpeed = 0f, Vector3 arriveDir = default)
    {
        Reset();
        _goal = goalWorld; _up = up; _end = end; _approach = approachSpeed; _arriveSpeed = arriveSpeed; _arriveDir = arriveDir;
        MaxOff = SumOff = 0f; OffSamples = 0;
        SpeedLimits.Scan();
        _scan = 0f;
        Plan();
    }

    private static void Plan()
    {
        var truck = GameAccess.Truck;
        Vector3 pos = GameAccess.TruckWorld;
        Path = PathBuilder.Build(pos, truck.transform.forward, _goal, _up, _end, _approach, _arriveDir);
        Progress = 0f; _stuckTime = _offTime = _waitTime = _wallTime = _pushTime = 0f; _stuckAnchor = pos; _joined = false; _face = Vector3.zero;
        Pilot.Sample();
        _pivot = truck.HitchedTrailersCount == 0 && Path.Points.Count > 1 && Vector3.Angle(truck.transform.forward, Path.At(60f).Pos - pos) > 50f;
        ObstacleAvoider.Reset();
        Path.Publish();
        Log.Info($"Path planned: {Path.Length:0} m, {Path.RoadLength:0} m on roads, graph={Path.UsedGraph}, {Path.Segs.Count} road segments{(Path.Blocked ? ", partly blocked" : "")}.");
    }

    // Returns true on arrival.
    public static bool Tick(float dt, float arriveRadius = 15f)
    {
        if (Path == null || Failed) return false;
        var truck = GameAccess.Truck;
        if (truck == null) return false;
        Pilot.Sample();
        Vector3 pos = GameAccess.TruckWorld;
        Vector3 endPos = Path.Points[Path.Points.Count - 1].Pos;
        float toEnd = Vector3.Distance(pos, endPos);
        int trailers = truck.HitchedTrailersCount;
        bool tow = trailers > 0;
        // An empty truck uses the same smooth guidance, except when it has to turn around on the spot.
        bool smooth = tow || !_pivot;

        if (Path.Points.Count < 2 || toEnd < arriveRadius || (Remaining < arriveRadius && toEnd < arriveRadius * 2.5f))
        {
            if (_arriveSpeed <= 0f) Pilot.Hold(dt);
            return true;
        }

        Progress = Mathf.Max(Progress - 5f, Path.Project(pos, Progress, 30f, 150f + Pilot.Speed * 3f, out OffRoute));
        var here = Path.At(Progress);
        if (here.Road) { _joined = true; }
        if ((_joined || Progress > 300f) && Progress > 150f && Remaining > 150f)
        {
            MaxOff = Mathf.Max(MaxOff, OffRoute); SumOff += OffRoute; OffSamples++;
        }

        if (_pivot && Vector3.Angle(truck.transform.forward, Path.At(Progress + 50f).Pos - pos) < 20f && Pilot.LocalAngVel.magnitude < 0.25f) { _pivot = false; _face = Vector3.zero; }

        _scan -= dt;
        if (_scan <= 0f) { _scan = 0.5f; Posted = SpeedLimits.Posted(Path, Progress, pos); }
        float decel = Decel(truck);
        float legal = SpeedLimits.Cap(Path, Progress, pos, decel);
        CruiseNow = SpeedLimits.Cruise(Posted, tow);
        float cruise = Mathf.Min(Pilot.TopSpeed, Mathf.Min(legal, CruiseNow * SpeedScale));
        if (SpeedCap > 0f) cruise = Mathf.Min(cruise, SpeedCap);
        float top = Mathf.Min(Pilot.TopSpeed, Mathf.Min(legal, SpeedLimits.PassCap(Path, Progress)));
        if (SpeedLimits.Follow) top = Mathf.Min(top, tow ? SpeedLimits.StableTow : SpeedLimits.StableSolo);
        ObstacleAvoider.Top = SpeedCap > 0f || Care > 1.05f ? cruise : Mathf.Max(cruise, top);
        cruise = Mathf.Min(Mathf.Max(cruise, ObstacleAvoider.Top), cruise * ObstacleAvoider.Boost);
        Pilot.LegalCap = legal < float.MaxValue ? legal : 0f;

        float lookScale = Mathf.Clamp(ModConfig.LookAhead.Value, 0.4f, 2.5f);
        float look;
        if (smooth)
        {
            // A longer look-ahead damps weaving; drifting wide lengthens it further.
            // Above the old cruising pace the look-ahead keeps growing so the rig stays steady.
            float fast = Mathf.Max(0f, Pilot.Speed - 45f);
            look = (tow ? Mathf.Clamp(TowLookBase + 10f * (trailers - 1) + Pilot.Speed * TowLookPerSpeed, 40f, 170f + fast * 2.5f)
                        : Mathf.Clamp(CruiseLookBase + Pilot.Speed * CruiseLookPerSpeed, 40f, 170f + fast * 3f)) * lookScale;
            look += Mathf.Min(OffRoute, 60f) * 0.3f;
            // Close in on the line before handing over to the final approach.
            if (!tow && _arriveDir.sqrMagnitude > 0.5f) look = Mathf.Lerp(Mathf.Min(look, 40f), look, Mathf.InverseLerp(80f, 300f, Remaining));
        }
        else look = 50f;
        var aim = Path.At(Progress + look);
        Vector3 target = aim.Pos;
        // Carry the aim point past the end so the heading holds on arrival.
        if (smooth && Progress + look > Path.Length && (_arriveSpeed > 0f || tow)) target += Path.DirOver(Path.Length, 60f) * (Progress + look - Path.Length);

        float speed = cruise;
        if (here.Speed > 0f) speed = Mathf.Min(speed, here.Speed);

        // Slow ahead of turns and capped sections.
        Avoidance = Mathf.Clamp01(ObstacleAvoider.Offset.magnitude / 40f);

        float early = (tow ? 60f : 120f) + Mathf.Max(0f, Pilot.Speed - 45f) * (tow ? 6f : 2f);
        float plan = Mathf.Max(Pilot.Speed, cruise);
        float horizon = Mathf.Min(Path.Length, Progress + early + plan * plan / (2f * decel));
        float slow = Mathf.Clamp(ModConfig.TurnSlowdown.Value, 0.3f, 2.5f) * Care;
        float turnUse = Pilot.TowTurnRate(25f, trailers) * (tow ? TowTurnUse : CruiseTurnUse);
        for (float d = Progress + 20f; d <= horizon; d += 20f)
        {
            // Speed at which the rig's limited turn rate can follow this curve.
            float rad = Vector3.Angle(Path.DirOver(d - 50f, 60f), Path.DirOver(d + 50f, 60f)) * Mathf.Deg2Rad;
            float cap = rad < 0.05f ? cruise : Mathf.Max(9f, turnUse / slow * (100f / rad));
            // Long sweeping turns need a steadier pace too.
            float sweep = Vector3.Angle(Path.DirOver(d - 120f, 100f), Path.DirOver(d + 120f, 100f)) * Mathf.Deg2Rad;
            if (sweep > 0.3f) cap = Mathf.Min(cap, Mathf.Max(18f, turnUse * 0.8f / slow * (240f / sweep)));
            // An empty truck slides wide when a turn asks for more sideways grip than it has.
            if (!tow)
            {
                if (rad > 0.08f) cap = Mathf.Min(cap, Mathf.Max(12f, Mathf.Sqrt(CruiseGrip / slow * (100f / rad))));
                if (sweep > 0.2f) cap = Mathf.Min(cap, Mathf.Max(16f, Mathf.Sqrt(CruiseGrip * 1.2f / slow * (240f / sweep))));
            }
            // Above the old cruising pace a loaded rig slides wide in turns its thrusters can't hold.
            else if (cap > 40f)
            {
                float grip = TowGrip / slow;
                if (rad >= 0.05f) cap = Mathf.Min(cap, Mathf.Max(40f, Mathf.Sqrt(grip * (100f / rad))));
                if (sweep > 0.15f) cap = Mathf.Min(cap, Mathf.Max(40f, Mathf.Sqrt(grip * 1.2f * (240f / sweep))));
            }
            var p = Path.At(d);
            if (p.Speed > 0f) cap = Mathf.Min(cap, p.Speed);
            float allowed = Mathf.Sqrt(cap * cap + 2f * decel * Mathf.Max(0f, d - Progress - early));
            speed = Mathf.Min(speed, allowed);
        }
        ObstacleAvoider.Want = speed / ObstacleAvoider.Boost;
        ObstacleAvoider.Tick(truck, Path, Progress, pos, decel, dt);
        speed = Mathf.Min(speed, Mathf.Sqrt(_arriveSpeed * _arriveSpeed + 2f * decel * Mathf.Max(0f, Remaining - arriveRadius * 0.5f)));
        speed = Mathf.Max(speed, Mathf.Min(4f, cruise));

        target += ObstacleAvoider.Shift(Path, Progress + look);
        Vector3 face = target - pos;
        float err = Vector3.Angle(truck.transform.forward, face);
        if (smooth)
        {
            // Trailers stop the truck from turning on the spot, so keep rolling through the turn.
            float turnSpeed = Mathf.Max(9f, speed * Mathf.Lerp(1f, 0.35f, Mathf.InverseLerp(10f, 50f, err)));
            speed = Mathf.Min(speed, turnSpeed);
            // Hold speed while the rig is still swinging round.
            if (tow)
            {
                if (Pilot.Bend > 20f || (err > 8f && Pilot.LocalAngVel.magnitude > 0.1f)) speed = Mathf.Min(speed, Mathf.Max(14f, Pilot.ForwardSpeed));
                // Above the old cruising pace, wait for a slide to settle before speeding up and ease off gently when wide.
                if (speed > 42f)
                {
                    float slip = Vector3.Angle(truck.velocity, truck.transform.forward);
                    float wide = Mathf.Max(0f, OffRoute - ObstacleAvoider.Offset.magnitude);
                    float ease = Mathf.Max(Mathf.InverseLerp(14f, 30f, slip), Mathf.InverseLerp(20f, 50f, wide));
                    if (ease > 0f)
                    {
                        float hold = Mathf.Max(42f, Pilot.ForwardSpeed);
                        float want = Mathf.Lerp(hold, 42f, ease);
                        speed = Mathf.Min(speed, Mathf.Max(want, _smoothSpeed - 1.5f * dt));
                    }
                }
            }
            else if (Pilot.Speed > 10f)
            {
                // Ease off while sliding, and wait for the slide to settle before speeding up.
                float slip = Vector3.Angle(truck.velocity, truck.transform.forward);
                speed = Mathf.Min(speed, Mathf.Max(14f, cruise * Mathf.Lerp(1f, 0.5f, Mathf.InverseLerp(12f, 35f, slip))));
                if (slip > 8f || (err > 10f && Pilot.LocalAngVel.magnitude > 0.12f)) speed = Mathf.Min(speed, Mathf.Max(16f, Pilot.Speed));
            }
            if (err > 30f && Remaining > 60f) speed = Mathf.Max(speed, Mathf.Min(9f, cruise));
            // An empty truck that ends up facing away stops and turns around.
            if (!tow && err > 80f && (Pilot.Speed < 15f || Remaining < 150f)) { _pivot = true; speed = 0f; }
        }
        else
        {
            // Turn mostly on the spot so the truck does not carry sideways speed out of the turn.
            speed = Mathf.Min(speed, 8f) * Mathf.InverseLerp(55f, 20f, err);
        }

        float limit = ObstacleAvoider.SpeedLimit;
        if (limit < float.MaxValue && _limitSmooth == float.MaxValue) _limitSmooth = Mathf.Max(limit, _smoothSpeed);
        if (_limitSmooth < float.MaxValue)
        {
            float goal = Mathf.Min(limit, cruise + 10f);
            _limitSmooth = Mathf.MoveTowards(_limitSmooth, goal, dt * (goal < _limitSmooth ? (ObstacleAvoider.Urgent ? 20f : tow ? 6f : 8f) : 5f));
            if (limit == float.MaxValue && _limitSmooth >= cruise) _limitSmooth = float.MaxValue;
        }
        Note = ObstacleAvoider.Note;
        if (ObstacleAvoider.Waiting || limit < 3f) _waitTime += dt; else _waitTime = Mathf.Max(0f, _waitTime - dt * 0.5f);
        if (_limitSmooth < speed) speed = _waitTime > 12f && !ObstacleAvoider.Yielding && !ObstacleAvoider.Walled ? Mathf.Max(_limitSmooth, Mathf.Min(6f, speed)) : _limitSmooth;

        float accel = (tow ? TowAccel / Care : (Pilot.Speed > 20f ? 3.5f : 5f) / Care) * (ObstacleAvoider.Passing ? 1.4f : 1f);
        // Ease into the last few m/s below a speed limit so the truck does not overshoot.
        float ceiling = Mathf.Min(legal, SpeedLimits.Follow ? cruise : float.MaxValue);
        if (ceiling < float.MaxValue) accel = Mathf.Min(accel, Mathf.Max(1f, (ceiling - Pilot.Speed) * (tow ? 0.25f : 0.5f)));
        if (speed > _smoothSpeed + 0.01f) speed = Mathf.MoveTowards(Mathf.Max(_smoothSpeed, Mathf.Max(2f, Pilot.ForwardSpeed)), speed, accel * dt);
        _smoothSpeed = speed;
        Target = target;

        // Correct for sideways drift by aiming against the velocity error.
        Vector3 vel = truck.velocity;
        if (smooth && !tow)
        {
            Vector3 f = face.normalized;
            float w = Mathf.InverseLerp(5f, 12f, Pilot.Speed) * Mathf.InverseLerp(70f, 40f, err);
            Vector3 drift = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(vel, f), Pilot.Speed * 0.4f);
            f = (f * Mathf.Max(15f, Pilot.Speed) - drift * (CruiseDrift * w)).normalized;
            _face = _face.sqrMagnitude < 0.5f ? f : Vector3.Slerp(_face, f, 1f - Mathf.Exp(-dt * CruiseFilter)).normalized;
            face = _face;
            float ahead = Pilot.Speed * 0.8f;
            Vector3 d0 = Path.DirOver(Progress + ahead, 60f), d1 = Path.DirOver(Progress + ahead + 80f, 60f);
            float span = Mathf.Min(80f, Mathf.Max(20f, Remaining - ahead - 30f));
            Vector3 axis = Vector3.Cross(d0, d1);
            if (axis.sqrMagnitude > 1e-6f && err < 45f && Remaining > ahead + 40f)
                Pilot.CurveRate = axis.normalized * (Vector3.Angle(d0, d1) * Mathf.Deg2Rad / span * Pilot.Speed * Mathf.Lerp(1f, CruiseCurve, Mathf.InverseLerp(15f, 35f, Pilot.Speed)));
        }
        else if (smooth)
        {
            Vector3 f = face.normalized;
            float w = Mathf.InverseLerp(6f, 14f, Pilot.Speed) * Mathf.InverseLerp(50f, 25f, err);
            Vector3 drift = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(vel, f), Mathf.Max(10f, Pilot.Speed * 0.22f));
            f = (f * Mathf.Max(20f, Pilot.Speed) - drift * (TowDrift * w)).normalized;
            // Filter out sudden jumps in the aim direction.
            _face = _face.sqrMagnitude < 0.5f ? f : Vector3.Slerp(_face, f, 1f - Mathf.Exp(-dt * 3f)).normalized;
            face = _face;
            float lead = Mathf.Max(0f, Pilot.Speed - 45f) * 1.2f;
            Vector3 d0 = Path.DirOver(Progress + lead, 60f), d1 = Path.DirOver(Progress + lead + 80f, 60f);
            float span = Mathf.Min(80f, Mathf.Max(20f, Remaining - lead - 30f));
            Vector3 axis = Vector3.Cross(d0, d1);
            if (axis.sqrMagnitude > 1e-6f && err < 45f)
                Pilot.CurveRate = axis.normalized * (Vector3.Angle(d0, d1) * Mathf.Deg2Rad / span * Pilot.Speed * 0.5f);
        }

        Pilot.Smooth = true;
        Pilot.Pivoting = !smooth;
        Pilot.Command(face, aim.Up, speed, dt);
        Publish();
        Watchdog(pos, dt, err);
        return false;
    }

    public static float Decel(StarTruck truck)
    {
        var tw = GameAccess.Tweakers;
        // thrusterBrakingScale is a force; stock is roughly 375000.
        float scale = tw != null && tw.thrusterBrakingScale > 1000f ? Mathf.Clamp(tw.thrusterBrakingScale / 375000f, 0.5f, 3f) : 1f;
        float mass = truck.HitchedTrailersCount > 0 ? 0.6f + truck.HitchedTrailersNormalisedMass + 0.3f * (truck.HitchedTrailersCount - 1) : 0f;
        return Mathf.Clamp(3f * Mathf.Sqrt(scale) / (1f + mass * 0.6f) / Care, 0.8f, 5f);
    }

    private static void Watchdog(Vector3 pos, float dt, float err)
    {
        if (Vector3.Distance(pos, _stuckAnchor) > 15f || ObstacleAvoider.Yielding || _waitTime > 0.5f && _waitTime < 12f) { _stuckAnchor = pos; _stuckTime = 0f; }
        else _stuckTime += dt;
        _offTime = OffRoute > Mathf.Max(150f, Pilot.Speed * 3f) ? _offTime + dt : 0f;
        _wallTime = ObstacleAvoider.Walled ? _wallTime + dt : Mathf.Max(0f, _wallTime - dt);
        // Pushing hard without moving means the rig is against something.
        _pushTime = _smoothSpeed > 8f && Pilot.Speed < 1.5f && !_pivot ? _pushTime + dt : 0f;

        if (_stuckTime > 25f || _offTime > 6f || _wallTime > 3f || _pushTime > 10f)
        {
            string why = _wallTime > 3f ? "blocked by an obstacle" : _offTime > 6f ? "off route" : "stuck";
            if (++_replans > 2) { Failed = true; FailReason = "Autopilot is " + why; return; }
            Log.Warn($"Autopilot {why}; replanning ({_replans}).");
            Plan();
        }
    }

    public static void Publish()
    {
        Telemetry[0] = Target.x; Telemetry[1] = Target.y; Telemetry[2] = Target.z; Telemetry[3] = OffRoute;
        AppDomain.CurrentDomain.SetData("TripCruseControl.Telemetry", Telemetry);
    }
}
