using System;
using HarmonyLib;
using Il2Cpp;
using UnityEngine;

namespace TripCruseControl;

// Low-level truck control. Mirrors the game's DockingComputer: an angle error
// becomes a target turn rate, and the rate error becomes a stick input.
internal static class Pilot
{
    public static bool Engaged;
    public static Vector2 Steer;
    public static float Thrust;
    public static float Roll;
    public static float TargetSpeed;
    public static float AngleError;
    public static float ForwardSpeed;
    public static float Speed;
    public static Vector3 LocalAngVel;
    public static float YawSign = 1f, PitchSign = 1f, RollSign = 1f;
    public static bool RawMode;
    public static float LegalCap;     // speed limit ceiling in m/s while cruising, 0 = none
    public static float ThrustRamp;   // max thrust change per second, 0 = unlimited

    public static float FixedCruise => Mathf.Min(TopSpeed, Mathf.Clamp(ModConfig.CruiseSpeed.Value, 15f, 150f));
    public static float Cruise => SpeedLimits.Estimate(GameAccess.CurrentSectorId(), Trailers > 0);

    // Final settle once nearly stopped, the same step Auto-Dock uses before takeover.
    public static void Settle()
    {
        var truck = GameAccess.Truck;
        if (truck == null) return;
        try
        {
            truck.CruiseControl?.RequestState(false);
            truck.ForceVelocity(Vector3.zero);
            truck.ForceAngularVelocity(Vector3.zero);
        }
        catch (Exception ex) { Log.Error("Settle", ex); }
    }

    private static float _integral;
    private static float _lastTarget;

    // Steering used while towing. The cab can swing much faster than a trailer follows,
    // so the turn rate and how quickly it builds are both limited.
    public static float TowRate = 0.22f;      // rad/s at speed
    public static float TowRateSlow = 0.25f; // rad/s when maneuvering
    public static float TowGain = 0.65f;
    public static float TowAccel = 0.3f;    // rad/s per second
    public static float TowInner = 2.5f;
    public static float TowFeed = 2.5f;        // stick needed to hold a turn rate
    public static float TowSlew = 1.5f;      // stick units per second
    public static float TowBend = 32f;       // degrees of bend before turning eases off
    public static float TowThrustRamp = 1.2f;
    // Smoother steering for an empty truck on the open road. Maneuvers keep the direct controller.
    public static float CruiseRate = 0.3f, CruiseRateSlow = 0.4f, CruiseGain = 0.7f, CruiseAccel = 0.5f, CruiseFeed = 2.2f, CruiseInner = 3.2f, CruiseSlew = 2.5f, CruiseThrustRamp = 1.5f;
    public static float CruiseLead = 0.6f, CruisePush = 0.4f;
    public static bool Smooth;               // use cruising steering for the next command
    public static bool Pivoting;             // turning on the spot while cruising
    private static bool _smoothNow;
    public static Vector3 CurveRate;         // world angular velocity for the next command
    public static float Bend;                // angle between cab and first trailer
    public static int Trailers;
    private static Vector3 _wantRate;
    private static float _bendYaw, _bendPitch;

    private static void ResetTow() { _wantRate = Vector3.zero; _smoothNow = false; Smooth = false; }

    // Turn rate available to a loaded rig at a given speed.
    public static float TowTurnRate(float speed, int trailers)
    {
        if (trailers == 0) return Mathf.Lerp(CruiseRateSlow, CruiseRate, Mathf.InverseLerp(10f, 40f, speed));
        float r = Mathf.Lerp(TowRateSlow, TowRate, Mathf.InverseLerp(10f, 40f, speed));
        return r * Mathf.Max(0.6f, 1f - 0.15f * (trailers - 1));
    }

    public static void Engage()
    {
        var truck = GameAccess.Truck;
        if (truck == null) return;
        SeatWatch.StopBraking();
        Engaged = true;
        _integral = 0f;
        ResetTow();
        Steer = Vector2.zero; Thrust = 0f; Roll = 0f;
        try
        {
            truck.CruiseControl?.RequestState(false);
            truck.physics.ForceDriverAssistOn(true);
        }
        catch (Exception ex) { Log.Error("Engage", ex); }
    }

    public static void Release()
    {
        LegalCap = 0f;
        if (!Engaged) return;
        Engaged = false;
        Steer = Vector2.zero; Thrust = 0f; Roll = 0f; TargetSpeed = 0f;
        try
        {
            var truck = GameAccess.Truck;
            if (truck == null || truck.physics == null) return;
            truck.physics.steer = Vector2.zero;
            truck.physics.thrust = 0f;
            truck.physics.roll = 0f;
            truck.physics.ForceDriverAssistOn(false);
        }
        catch (Exception ex) { Log.Error("Release", ex); }
    }

    public static bool DockingActive
    {
        get
        {
            var t = GameAccess.Truck;
            return t != null && t.dockingComputer != null && t.dockingComputer.IsActive;
        }
    }

    public static float TopSpeed
    {
        get
        {
            var t = GameAccess.Truck;
            float top = 0f;
            try { if (t != null && t.CruiseControl != null) top = t.CruiseControl.GetTopSpeed(); } catch { }
            if (top <= 1f)
            {
                var tw = GameAccess.Tweakers;
                top = tw != null ? tw.thrusterMaxForwardSpeed : 40f;
            }
            return Mathf.Clamp(top, 10f, 200f);
        }
    }

    public static void Sample()
    {
        var truck = GameAccess.Truck;
        if (truck == null || truck.physics == null) return;
        var rb = truck.physics.RigidBody;
        if (rb == null) return;
        var tr = truck.transform;
        Vector3 v = rb.velocity;
        Speed = v.magnitude;
        ForwardSpeed = Vector3.Dot(v, tr.forward);
        LocalAngVel = tr.InverseTransformDirection(rb.angularVelocity);
        Trailers = truck.HitchedTrailersCount;
        Bend = _bendYaw = _bendPitch = 0f;
        if (Trailers > 0)
        {
            var c = truck.GetHitchedContainer(0);
            if (c != null)
            {
                // Trailers can be hitched either way round.
                Vector3 f = c.transform.forward;
                if (Vector3.Dot(f, tr.position - c.transform.position) < 0f) f = -f;
                Bend = Vector3.Angle(tr.forward, f);
                Vector3 l = tr.InverseTransformDirection(f);
                _bendYaw = -Mathf.Atan2(l.x, l.z) * Mathf.Rad2Deg;
                _bendPitch = -Mathf.Atan2(l.y, Mathf.Sqrt(l.x * l.x + l.z * l.z)) * Mathf.Rad2Deg;
            }
        }
    }

    // face: desired forward direction. up: desired up. speed: signed forward speed.
    public static void Command(Vector3 face, Vector3 up, float speed, float dt, float precision = 1f)
    {
        var truck = GameAccess.Truck;
        if (truck == null) return;
        Sample();
        if (RawMode) { Smooth = false; return; }
        var tr = truck.transform;
        float gain = Mathf.Clamp(ModConfig.SteerGain.Value, 0.2f, 3f);

        if (face.sqrMagnitude < 1e-4f) face = tr.forward;
        face.Normalize();
        Vector3 local = tr.InverseTransformDirection(face);
        AngleError = Vector3.Angle(tr.forward, face);

        float yawErr = Mathf.Atan2(local.x, local.z);
        float pitchErr = Mathf.Atan2(local.y, Mathf.Sqrt(local.x * local.x + local.z * local.z));
        if (local.z < 0f && Mathf.Abs(yawErr) > 2.6f && Mathf.Abs(local.x) < 0.2f) yawErr = Mathf.Sign(LocalAngVel.y == 0 ? 1 : LocalAngVel.y) * 2.6f;

        var tw = GameAccess.Tweakers;
        float maxRate = 0.6f;
        if (tw != null && tw.maxSteerSpeed > 0.05f) maxRate = tw.maxSteerSpeed > 5f ? tw.maxSteerSpeed * Mathf.Deg2Rad : tw.maxSteerSpeed;
        maxRate = Mathf.Clamp(maxRate, 0.2f, 1.5f);

        bool wasSmooth = _smoothNow;
        _smoothNow = Smooth && Trailers == 0; Smooth = false;
        if (_smoothNow)
        {
            if (!wasSmooth) _wantRate = new Vector3(LocalAngVel.y, -LocalAngVel.x, -LocalAngVel.z);
            CruiseCommand(tr, up, yawErr, pitchErr, speed, dt, gain, maxRate);
            return;
        }
        if (Trailers > 0)
        {
            TowCommand(tr, up, yawErr, pitchErr, speed, dt, gain * Mathf.Min(precision, 1.15f), precision);
            return;
        }

        float yaw = Axis(yawErr, LocalAngVel.y, maxRate, gain * precision);
        // Positive pitch input raises the nose, which is negative rotation about local X.
        float pitch = Axis(pitchErr, -LocalAngVel.x, maxRate, gain * precision);

        float roll = 0f;
        Vector3 upProj = Vector3.ProjectOnPlane(up, tr.forward);
        if (upProj.sqrMagnitude > 0.01f && AngleError < 70f)
        {
            // Positive when the target up lies to the right, i.e. negative rotation about Z.
            float rollErr = Vector3.SignedAngle(tr.up, upProj, tr.forward) * -Mathf.Deg2Rad;
            roll = Axis(rollErr, -LocalAngVel.z, maxRate * 0.7f, gain * 0.8f);
        }

        Steer = new Vector2(Mathf.Clamp(yaw * YawSign, -1f, 1f), Mathf.Clamp(pitch * PitchSign, -1f, 1f));
        Roll = Mathf.Clamp(roll * RollSign, -1f, 1f);
        SetSpeed(speed, dt, precision);
    }

    private static void TowCommand(Transform tr, Vector3 up, float yawErr, float pitchErr, float speed, float dt, float gain, float precision)
    {
        float max = TowTurnRate(Speed, Trailers) * Mathf.Clamp(precision, 0.8f, 1.25f);
        Vector2 want = new Vector2(yawErr, pitchErr) * (TowGain * gain);
        if (CurveRate.sqrMagnitude > 0f)
        {
            // Turn rate the curve itself needs, so the cab does not have to lag behind to keep turning.
            Vector3 c = tr.InverseTransformDirection(CurveRate);
            want += new Vector2(c.y, -c.x);
            CurveRate = Vector3.zero;
        }
        want = Vector2.ClampMagnitude(want, max);
        // Let the trailer catch up before bending the rig further.
        want.x = EaseBend(want.x, _bendYaw);
        want.y = EaseBend(want.y, _bendPitch);

        float rollWant = 0f;
        Vector3 upProj = Vector3.ProjectOnPlane(up, tr.forward);
        if (upProj.sqrMagnitude > 0.01f && AngleError < 70f)
        {
            float rollErr = Vector3.SignedAngle(tr.up, upProj, tr.forward) * -Mathf.Deg2Rad;
            if (Mathf.Abs(rollErr) > 0.03f) rollWant = Mathf.Clamp(rollErr * 0.5f * gain, -0.15f, 0.15f);
        }

        float step = TowAccel * Mathf.Max(1f, precision) * dt;
        _wantRate.x = Mathf.MoveTowards(_wantRate.x, want.x, step);
        _wantRate.y = Mathf.MoveTowards(_wantRate.y, want.y, step);
        _wantRate.z = Mathf.MoveTowards(_wantRate.z, rollWant, step);

        float slew = TowSlew * dt;
        float yaw = Mathf.Clamp(_wantRate.x * TowFeed + (_wantRate.x - LocalAngVel.y) * TowInner, -1f, 1f);
        float pitch = Mathf.Clamp(_wantRate.y * TowFeed + (_wantRate.y + LocalAngVel.x) * TowInner, -1f, 1f);
        float roll = Mathf.Clamp((_wantRate.z + LocalAngVel.z) * TowInner * 0.8f, -0.6f, 0.6f);
        Steer = new Vector2(Mathf.MoveTowards(Steer.x, yaw * YawSign, slew), Mathf.MoveTowards(Steer.y, pitch * PitchSign, slew));
        Roll = Mathf.MoveTowards(Roll, roll * RollSign, slew);
        SetSpeed(speed, dt, Mathf.Min(precision, 1f));
    }

    private static void CruiseCommand(Transform tr, Vector3 up, float yawErr, float pitchErr, float speed, float dt, float gain, float maxRate)
    {
        float max = Mathf.Min(maxRate, Pivoting ? 0.45f : TowTurnRate(Speed, 0));
        Vector2 curve = Vector2.zero;
        if (CurveRate.sqrMagnitude > 0f)
        {
            Vector3 c = tr.InverseTransformDirection(CurveRate);
            curve = new Vector2(c.y, -c.x);
            CurveRate = Vector3.zero;
        }
        // The game ramps steering in over a couple of seconds, so steer for where the nose will be.
        Vector2 rate = new Vector2(LocalAngVel.y, -LocalAngVel.x);
        Vector2 want = (new Vector2(yawErr, pitchErr) - (rate - curve) * CruiseLead) * (CruiseGain * (Pivoting ? 1.3f : 1f) * gain) + curve;
        want = Vector2.ClampMagnitude(want, max);

        float rollWant = 0f;
        Vector3 upProj = Vector3.ProjectOnPlane(up, tr.forward);
        if (upProj.sqrMagnitude > 0.01f && AngleError < 70f)
        {
            float rollErr = Vector3.SignedAngle(tr.up, upProj, tr.forward) * -Mathf.Deg2Rad;
            if (Mathf.Abs(rollErr) > 0.04f) rollWant = Mathf.Clamp(rollErr * 0.5f * gain, -0.2f, 0.2f);
        }

        float step = CruiseAccel * (Pivoting ? 1.4f : 1f) * dt;
        _wantRate.x = Mathf.MoveTowards(_wantRate.x, want.x, step);
        _wantRate.y = Mathf.MoveTowards(_wantRate.y, want.y, step);
        _wantRate.z = Mathf.MoveTowards(_wantRate.z, rollWant, step);

        float slew = CruiseSlew * dt;
        float yaw = Mathf.Clamp(_wantRate.x * CruiseFeed + (_wantRate.x - LocalAngVel.y) * CruiseInner, -1f, 1f);
        float pitch = Mathf.Clamp(_wantRate.y * CruiseFeed + (_wantRate.y + LocalAngVel.x) * CruiseInner, -1f, 1f);
        float roll = Mathf.Clamp((_wantRate.z + LocalAngVel.z) * CruiseInner * 0.8f, -0.6f, 0.6f);
        Steer = new Vector2(Mathf.MoveTowards(Steer.x, yaw * YawSign, slew), Mathf.MoveTowards(Steer.y, pitch * PitchSign, slew));
        Roll = Mathf.MoveTowards(Roll, roll * RollSign, slew);
        SetSpeed(speed, dt, 1f);
    }

    private static float EaseBend(float rate, float bend)
    {
        if (rate * bend <= 0f) return rate;
        return rate * Mathf.Lerp(1f, 0.6f, Mathf.InverseLerp(TowBend * 0.7f, TowBend * 1.3f, Mathf.Abs(bend)));
    }

    private static float Axis(float err, float rate, float maxRate, float gain)
    {
        float target = Mathf.Clamp(err * 1.3f * gain, -maxRate, maxRate);
        float input = (target - rate) * 4f * gain + err * 0.3f;
        if (Mathf.Abs(err) < 0.004f && Mathf.Abs(rate) < 0.01f) return 0f;
        return Mathf.Clamp(input, -1f, 1f);
    }

    public static void SetSpeed(float speed, float dt, float precision = 1f)
    {
        TargetSpeed = speed;
        if (Mathf.Abs(speed) < 12f) LegalCap = 0f;
        // Speed cameras measure the whole velocity, slide included.
        float held = LegalCap > 0f && speed > 12f && speed > LegalCap - 3f ? Mathf.Max(ForwardSpeed, Speed) : ForwardSpeed;
        float err = speed - held;
        bool strict = LegalCap > 0f && speed > 12f && held > LegalCap + 0.5f;
        if (Mathf.Sign(speed) != Mathf.Sign(_lastTarget) || Mathf.Abs(speed) < 0.05f) _integral = 0f;
        _lastTarget = speed;

        if (Mathf.Abs(speed) < 0.05f)
        {
            // Driver assist finishes the stop; braking hard near zero would reverse.
            Thrust = Mathf.Abs(ForwardSpeed) < 0.6f ? 0f : Mathf.Clamp(-ForwardSpeed * 0.25f, -1f, 1f);
            return;
        }

        float k = (Mathf.Abs(speed) < 12f ? 0.3f : 0.14f) * precision;
        if (Mathf.Abs(err) < 6f) _integral = Mathf.Clamp(_integral + err * (speed > 45f ? 0.05f : 0.03f) * dt, -0.3f, speed > 45f ? 0.8f : 0.5f);
        else if (speed > 45f && err > 0f) _integral = Mathf.Min(_integral, 0.3f);
        else _integral *= 0.98f;
        // Measured: about 0.4 thrust holds 45 m/s on a stock truck.
        float ff = Mathf.Clamp(speed / TopSpeed * 0.65f, -0.3f, 0.7f);
        // Near top speed a stock truck needs most of its throttle just to hold pace.
        if (speed > 45f) ff = Mathf.Lerp(ff, Mathf.Min(0.95f, speed / TopSpeed), Mathf.InverseLerp(45f, 65f, speed) * Mathf.InverseLerp(0.6f, 0.95f, speed / TopSpeed));
        float want = Mathf.Clamp(ff + err * k + _integral, -1f, 1f);
        if (strict) want = Mathf.Min(want, Mathf.Clamp(ff * 0.5f - (held - LegalCap) * 0.5f, -1f, 1f));
        float ramp = ThrustRamp;
        if (Trailers > 0)
        {
            // Ease into throttle and brakes so the trailer does not shove the cab.
            float r = want < Thrust && err < -4f ? TowThrustRamp * (ObstacleAvoider.Urgent ? 5f : 2f) : strict && want < Thrust ? TowThrustRamp * 3f : TowThrustRamp;
            ramp = ramp > 0f ? Mathf.Min(ramp, r) : r;
        }
        else if (_smoothNow)
        {
            // Sideways slide only dies away while the main thrusters push.
            if (speed > 12f && err > -6f && want < CruisePush && !strict)
            {
                float slide = Mathf.Sqrt(Mathf.Max(0f, Speed * Speed - ForwardSpeed * ForwardSpeed));
                want = Mathf.Max(want, CruisePush * Mathf.InverseLerp(4f, 12f, slide) * Mathf.InverseLerp(-4f, 0f, err));
            }
            float r = want < Thrust && err < -4f ? CruiseThrustRamp * (ObstacleAvoider.Urgent ? 5f : 2.5f) : strict && want < Thrust ? CruiseThrustRamp * 3f : CruiseThrustRamp;
            ramp = ramp > 0f ? Mathf.Min(ramp, r) : r;
        }
        Thrust = ramp > 0f ? Mathf.MoveTowards(Thrust, want, ramp * dt) : want;
        // Avoid flipping into reverse while slowing down.
        if (speed > 0f && ForwardSpeed < 1f && Thrust < 0f) Thrust = 0f;
        if (speed < 0f && ForwardSpeed > -1f && Thrust > 0f) Thrust = 0f;
    }

    public static void Hold(float dt)
    {
        var truck = GameAccess.Truck;
        if (truck == null) return;
        Sample();
        if (RawMode) return;
        Steer = Vector2.zero; Roll = 0f; AngleError = 0f;
        ResetTow();
        SetSpeed(0f, dt);
    }

    public static void Apply()
    {
        if (!Engaged) return;
        try
        {
            var truck = GameAccess.Truck;
            if (truck == null || truck.physics == null) return;
            if (DockingActive || GameAccess.Warping || truck.IsInBrakeGateSequence()) return;
            var p = truck.physics;
            Vector2 s = Steer;
            var prefs = Preferences.instance;
            if (prefs != null && prefs.truckPitchInvertY) s.y = -s.y;
            p.steer = s;
            p.thrust = Thrust;
            p.roll = Roll;
            p.boost = false;
        }
        catch (Exception ex) { Log.Error("Apply controls", ex); }
    }

    // StarTruck.Update copies either DockingComputer or player input into the physics controller.
    [HarmonyPatch(typeof(StarTruck), "Update")]
    private static class StarTruckUpdatePatch
    {
        private static void Postfix() => Apply();
    }

    [HarmonyPatch(typeof(TruckPhysicsController), "FixedUpdate")]
    private static class PhysicsFixedUpdatePatch
    {
        private static void Prefix() => Apply();
    }
}
