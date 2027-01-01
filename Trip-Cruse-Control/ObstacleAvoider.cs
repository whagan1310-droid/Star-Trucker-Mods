using System;
using System.Collections.Generic;
using Il2Cpp;
using UnityEngine;

namespace TripCruseControl;

// Looks down the planned route. Slower traffic is followed, or passed when a
// free lane is available. Crossing traffic is given way. Oncoming traffic and
// solid objects get one sideways shift, held until the whole rig is past.
internal static class ObstacleAvoider
{
    private struct Obj { public Vector3 Pos, Vel; public float R, Along, VAlong; public bool Traffic, Follow; }

    private static readonly List<Obj> Objs = new List<Obj>();
    private static readonly List<IntPtr> Seen = new List<IntPtr>();
    private static readonly List<float> Junctions = new List<float>();

    public static Vector2 Offset;       // current shift in the route frame (right, up)
    public static float SpeedLimit;     // m/s, float.MaxValue when clear
    public static bool Waiting;
    public static bool Urgent;
    public static bool Yielding;
    public static bool Walled;          // a structure blocks the route and there is no way past it
    public static string Note = "";
    public static int Count => Objs.Count;
    public static int Vehicles { get { int n = 0; foreach (var v in TrafficWatch.All) if (v.Npc) n++; return n; } }
    public static float Gap = 999f;     // distance to traffic being followed
    public static string Last = "";
    public static string Why = "";      // reason the last pass was not taken
    public static float Want = 45f;     // speed the route allows without traffic
    public static bool Passing => _pass != IntPtr.Zero;
    public static float Boost = 1f;     // extra speed allowed while passing
    public static float Top = 45f;      // fastest the truck may go to finish a pass
    private static float _passV;
    private static bool _ready;

    private const float ScanEvery = 0.25f;
    private static Vector2 _want;
    private static float _hold, _scan, _limit = float.MaxValue, _held, _heldFor, _near, _rig, _body, _range;
    private static bool _blocked;
    private static Vector3 _pos, _heading;
    private static IntPtr _pass;
    private static float _passFor, _passCool, _passWant;
    private static float _yieldAt = -1f, _yieldFor, _yieldClear, _yieldCool;
    private static NavPath _forPath;

    private static readonly float[] Rings = { 12f, 20f, 30f, 42f, 56f };
    private static readonly Vector2[] Dirs =
    {
        new Vector2(1, 0), new Vector2(-1, 0), new Vector2(0, 1), new Vector2(0, -1),
        new Vector2(0.7f, 0.7f), new Vector2(-0.7f, 0.7f), new Vector2(0.7f, -0.7f), new Vector2(-0.7f, -0.7f)
    };

    public static void Reset()
    {
        Offset = _want = Vector2.zero; SpeedLimit = _limit = float.MaxValue; Gap = 999f;
        Waiting = _blocked = Urgent = Yielding = Walled = false; Note = ""; Last = ""; Why = ""; _hold = _scan = _heldFor = 0f; Objs.Clear();
        _pass = IntPtr.Zero; _passFor = _passCool = _passWant = 0f; Boost = 1f; _ready = false;
        _yieldAt = -1f; _yieldFor = _yieldClear = _yieldCool = 0f; _forPath = null;
        TrafficWatch.Clear();
    }

    // Speed above the old cruising pace; scanning reaches further to match it.
    private static float Fast => Mathf.Max(0f, Pilot.Speed - 45f);

    // Metres of open space kept behind traffic travelling the same way.
    public static float FollowGap(float speed)
    {
        float scale = Mathf.Clamp(ModConfig.FollowDistance.Value, 0.5f, 3f);
        return Mathf.Min(400f, (80f + Mathf.Max(0f, speed) * 2.5f) * scale);
    }

    public static void Frame(NavPath path, float d, out Vector3 fwd, out Vector3 right, out Vector3 up)
    {
        fwd = path.DirOver(d, 60f);
        up = path.At(d).Up;
        right = Vector3.Cross(up, fwd);
        if (right.sqrMagnitude < 0.01f) right = Vector3.Cross(Vector3.right, fwd);
        right.Normalize();
        up = Vector3.Cross(fwd, right);
    }

    private static Vector3 On(NavPath path, float d, Vector2 c)
    {
        Vector3 on = path.At(d).Pos;
        if (c.sqrMagnitude < 0.01f) return on;
        Frame(path, d, out _, out var r, out var u);
        return on + r * c.x + u * c.y;
    }

    public static Vector3 Shift(NavPath path, float d)
    {
        if (Offset.sqrMagnitude < 0.01f) return Vector3.zero;
        Frame(path, d, out _, out var r, out var u);
        return r * Offset.x + u * Offset.y;
    }

    public static void Tick(StarTruck truck, NavPath path, float progress, Vector3 pos, float decel, float dt)
    {
        _scan -= dt;
        if (_scan <= 0f)
        {
            _scan = ScanEvery;
            try { Scan(truck, path, progress, pos, decel, ScanEvery); }
            catch (Exception ex) { Log.Error("Avoidance", ex); _want = Vector2.zero; _limit = float.MaxValue; Urgent = Yielding = false; _pass = IntPtr.Zero; }
        }
        // Shift at a rate that keeps the correction angle small.
        float rate = Mathf.Clamp(Pilot.Speed * 0.16f, 2.5f, 7f + Fast * 0.1f);
        if (Passing) rate = Mathf.Clamp(Pilot.Speed * 0.1f, 2.5f, 5f + Fast * 0.06f);
        else if (_want.magnitude < Offset.magnitude) rate = Mathf.Min(rate * 0.6f, 3.5f);
        Offset = Vector2.MoveTowards(Offset, _want, rate * dt);
        SpeedLimit = _limit;
    }

    private static void FindJunctions(NavPath path)
    {
        _forPath = path; Junctions.Clear();
        foreach (var j in TrafficWatch.JunctionList())
        {
            float d = path.Project(j, 0f, 0f, float.MaxValue, out float off);
            if (off < 160f && d > 50f) Junctions.Add(d);
        }
        Junctions.Sort();
    }

    private static float NextJunction(float progress)
    {
        foreach (float j in Junctions) if (j > progress - 40f) return j;
        return float.MaxValue;
    }

    private static void Scan(StarTruck truck, NavPath path, float progress, Vector3 pos, float decel, float dt)
    {
        Objs.Clear();
        if (_forPath != path) FindJunctions(path);
        _pos = pos;
        _heading = Pilot.Speed > 5f ? truck.velocity.normalized : truck.transform.forward;
        int trailers = truck.HitchedTrailersCount;
        _rig = Maneuver.RigLength();
        float stopDist = Pilot.Speed * Pilot.Speed / (2f * decel);
        _range = Mathf.Clamp(FollowGap(Pilot.Speed) + 200f + Pilot.Speed * 8f, 400f, 800f + Fast * 20f);
        _near = Mathf.Clamp(120f + Pilot.Speed * 6f, 150f, 400f);
        if (Fast > 0f) _near = Mathf.Min(750f, Mathf.Max(_near + Fast * 8f, Mathf.Min(stopDist + 100f, _near + Fast * 15f)));
        _body = trailers > 0 ? 11f : 9f;   // half width of the rig plus margin
        float body = _body;

        TrafficWatch.Update(truck, path, progress, pos, _range, _rig, dt);
        GatherSolid(path, progress, pos, Mathf.Min(path.Length, progress + _near), body);

        _limit = float.MaxValue; _blocked = false; Waiting = false; Urgent = false; Walled = false; Gap = 999f;
        bool threat = false, traffic = false, solid = false;
        bool onRoad = path.At(progress).Road || path.At(progress + 100f).Road;
        float room = Mathf.InverseLerp(60f, 250f, path.Length - progress);

        Yield(path, progress, decel, dt);

        // Nearest vehicle ahead in our lane.
        TrafficVehicle lead = null;
        Vector2 lane = Passing ? Vector2.zero : Offset;
        foreach (var v in TrafficWatch.All)
        {
            if (v.Kind != TrafficKind.Same || v.Front < progress) continue;
            if (v.Id == _pass) continue;
            if (!InLane(path, v, lane, body + 6f) && (Passing || !InLane(path, v, Vector2.zero, body + 6f))) continue;
            if (v.Rear < progress) continue;
            if (lead == null || v.Rear < lead.Rear) lead = v;
        }

        UpdatePass(path, progress, lead, dt);

        foreach (var v in TrafficWatch.All)
        {
            if (v.Front < progress - _rig - 20f) continue;
            bool same = v.Kind == TrafficKind.Same;
            if (same)
            {
                if (v.Front <= progress) continue;
                bool passed = Passing && v.Id == _pass;
                bool inWay = Passing
                    ? InLane(path, v, _want, body + (passed ? -2f : 2f)) || (!passed && InLane(path, v, Offset, body - 2f)) || (InLane(path, v, Offset, body - 4f) && v.Rear - progress < 100f)
                    : InLane(path, v, Offset, body + 6f) || InLane(path, v, Vector2.zero, body + 6f) || InFront(v, body + 4f);
                if (!inWay) continue;
                float gap = v.Rear - progress - 15f;
                float lv = Mathf.Max(0f, v.VAlong);
                Gap = Mathf.Min(Gap, gap);
                float keep = FollowGap(lv);
                if (passed) keep = Mathf.Min(keep, 40f);
                else if (_ready && lead != null && v.Id == lead.Id) keep = Mathf.Min(keep, 90f);
                float follow = gap > keep ? Mathf.Sqrt(lv * lv + 2f * decel * (gap - keep)) : lv + Mathf.Max(-lv * 0.6f - 2f, (gap - keep) * 0.25f);
                if (gap < 30f) { follow = Mathf.Min(follow, lv * 0.5f); Urgent = true; }
                else if (gap < keep * 0.6f) Urgent = true;
                if (follow < Pilot.Speed + 5f) { _limit = Mathf.Min(_limit, Mathf.Max(0f, follow)); if (follow < Want - 1f) traffic = true; }
                continue;
            }
            if (v.Off > 80f) continue;
            foreach (var p in v.Parts)
            {
                if (p.Off - p.R > 80f) continue;
                // Crossing traffic is handled by yielding unless it is already in the lane.
                if (v.Kind == TrafficKind.Crossing && ModConfig.YieldToTraffic.Value && p.Off - p.R > body + 4f) continue;
                Objs.Add(new Obj { Pos = p.Pos, Vel = v.Vel, R = p.R, Along = p.Along, VAlong = v.VAlong, Traffic = true, Follow = v.Kind == TrafficKind.Crossing && ModConfig.YieldToTraffic.Value });
            }
        }

        foreach (var o in Objs)
        {
            float ahead = o.Along - progress;
            if (o.Follow || ahead < -_rig || ahead > _near) continue;
            if (Clearance(path, o, Vector2.zero, progress) < body + 4f) { threat = true; if (o.Traffic) traffic = true; else solid = true; }
        }

        // Near the end of the route, come back onto the line.
        if (Passing) { }
        else if (threat && room > 0f)
        {
            _hold = (_rig + 30f) / Mathf.Max(8f, Pilot.Speed) + 1.5f;
            if (_want.sqrMagnitude < 1f || !Fits(path, _want, progress, body))
            {
                Vector2 pick = Choose(path, progress, pos, body, (onRoad ? 20f : 56f) * room, out bool ok);
                if (ok) _want = pick; else _blocked = true;
            }
        }
        else if (room <= 0f) _want = Vector2.zero;
        else
        {
            _hold -= dt;
            // Stay out of the lane while another vehicle is alongside in it.
            if (_hold <= 0f && (_want.sqrMagnitude < 1f || !Alongside(path, progress, Vector2.zero))) _want = Vector2.zero;
        }

        // Brake for anything still in the way.
        foreach (var o in Objs)
        {
            float ahead = o.Along - progress;
            if (ahead <= 0f || ahead > _near) continue;
            bool inLane = Clearance(path, o, Offset, progress) < body - 2f;
            bool inFront = ahead < 200f + Fast * 4f && Actual(o.Pos, o.R) < body - 3f;
            if (!inLane && !inFront) continue;
            float gap = Mathf.Max(0f, ahead - o.R - (o.Traffic ? 60f : 30f));
            float closing = Mathf.Max(0f, -o.VAlong);
            float allowed = Mathf.Sqrt(2f * decel * gap);
            // While shifting around it, only ease off.
            if (!_blocked && !o.Follow && _want.sqrMagnitude > 1f) allowed = Mathf.Max(allowed, gap > 80f ? 16f : 10f);
            if (closing > 5f && !o.Follow) allowed = Mathf.Max(allowed, 10f);
            // Past the point where shifting is allowed, creep on rather than stop short.
            if (room <= 0f) allowed = Mathf.Max(allowed, o.Traffic ? 4f : 8f);
            if (allowed < Pilot.Speed + 5f)
            {
                _limit = Mathf.Min(_limit, allowed);
                if (gap < 60f) Urgent = true;
                if (o.Traffic) traffic = true; else solid = true;
            }
        }

        // Stop short of a building that crosses the route.
        if (_blocked && !onRoad && !Passing && path.Length - progress > 120f)
        {
            float wall = WallAhead(path, progress, pos);
            if (wall < 160f + Fast * 8f)
            {
                Walled = true; solid = true;
                _limit = Mathf.Min(_limit, Mathf.Sqrt(2f * decel * Mathf.Max(0f, wall - 45f)));
                if (wall < 100f) Urgent = true;
            }
        }

        // Hold a limit briefly so traffic on the edge of the lane does not pump the brakes.
        if (_limit < float.MaxValue) { _held = _limit; _heldFor = 2f; }
        else if ((_heldFor -= dt) > 0f) { _limit = _held; return; }
        Waiting = _limit < 3f && (traffic || Yielding);
        Note = Yielding ? "Yielding to traffic" : Passing ? "Passing traffic" : traffic ? (Waiting ? "Waiting for traffic" : "Traffic ahead") : Walled ? "Obstacle ahead" : solid ? "Avoiding debris" : "";
    }

    // Distance along the route to a large fixed structure, when one is in the way.
    private static float WallAhead(NavPath path, float progress, Vector3 pos)
    {
        float stop = Mathf.Min(path.Length - 40f, progress + 180f + Fast * 8f);
        Vector3 prev = pos; float gone = 0f;
        for (float d = progress + 40f; d <= stop + 20f; d += 40f)
        {
            Vector3 next = On(path, Mathf.Min(d, stop), Offset);
            if (Detour.Wall(prev, next, 5f, out float at)) return gone + at;
            gone += at; prev = next;
        }
        return float.MaxValue;
    }

    // ---------- Following ----------

    private static bool InLane(NavPath path, TrafficVehicle v, Vector2 c, float margin)
    {
        if (v.Off > margin + c.magnitude) return false;
        foreach (var p in v.Parts)
            if (Vector3.Distance(p.Pos, On(path, p.Along, c)) - p.R < margin) return true;
        return false;
    }

    private static bool InFront(TrafficVehicle v, float margin)
    {
        foreach (var p in v.Parts) if (Actual(p.Pos, p.R) < margin) return true;
        return false;
    }

    private static bool Alongside(NavPath path, float progress, Vector2 c)
    {
        foreach (var v in TrafficWatch.All)
        {
            if (v.Kind == TrafficKind.Parked) continue;
            float behind = _rig + 30f + Mathf.Max(0f, v.VAlong - Pilot.Speed) * 6f;
            if (v.Front < progress - behind || v.Rear > progress + 80f) continue;
            if (InLane(path, v, c, _body + 4f)) return true;
        }
        return false;
    }

    // ---------- Passing ----------

    private static float LeadSpeed(TrafficVehicle v) => Mathf.Max(v.VAlong, v.Cruise * 0.9f);

    private static void UpdatePass(NavPath path, float progress, TrafficVehicle lead, float dt)
    {
        _passCool -= dt;
        _ready = false;
        if (Passing)
        {
            _passFor += dt;
            Boost = Mathf.Clamp(_passV / Mathf.Max(1f, Want), 1f, 1.3f);
            var v = TrafficWatch.Find(_pass);
            if (v == null) { EndPass(path, progress, 2f); return; }
            // Done once the whole rig is clear ahead of it.
            if (v.Front < progress - _rig - 40f)
            {
                // Carry on past the next slow vehicle when it is close.
                if (lead != null && lead.Rear - progress < 350f && lead.VAlong < _passV - 5f && !InLane(path, lead, _want, _body + 2f) && LaneFree(path, progress, lead, _want, 15f))
                { _pass = lead.Id; _passFor = 0f; return; }
                EndPass(path, progress, 3f); return;
            }
            bool alongside = v.Rear < progress + 50f;
            bool blocked = InLane(path, v, _want, _body - 3f) || !LaneFree(path, progress, v, _want, 6f);
            bool spent = _passFor > 70f || path.Length - progress < 250f || (v.Kind != TrafficKind.Same && v.Kind != TrafficKind.Stopped);
            if ((blocked || spent) && !alongside) { Why = "aborted"; EndPass(path, progress, 10f); }
            else if (alongside && _passFor > 90f) { _pass = IntPtr.Zero; Boost = 1f; _passCool = 10f; _hold = 0f; }
            return;
        }
        Boost = 1f;

        if (lead == null) { if (_passCool <= 0f) Why = ""; _passWant = 0f; return; }
        if (!ModConfig.PassTraffic.Value || _passCool > 0f || Yielding || _want.sqrMagnitude > 1f) { _passWant = 0f; return; }
        if (!lead.Npc || lead.Drone) return;
        float gap = lead.Rear - progress - 15f;
        if (gap > FollowGap(lead.VAlong) + 300f) { _passWant = 0f; return; }

        // A little extra speed keeps the pass short.
        float lv = LeadSpeed(lead);
        _passV = Mathf.Clamp(lv + 15f, Want, Mathf.Max(Want, Mathf.Min(Top, Want * 1.3f)));
        if (_passV - lv < 6f) { Why = "not slower"; _passWant = 0f; return; }
        if (gap < 60f) { Why = "too close"; return; }

        var cands = PassLanes(path, progress, lead);
        if (cands.Count == 0) { _passWant = 0f; return; }
        if (!PassRoom(path, progress, lead, out float time, out float dist)) { _passWant = 0f; return; }
        _ready = true;
        if ((_passWant += dt) < 0.75f) return;

        foreach (var c in cands)
        {
            if (!LaneFree(path, progress, lead, c, Mathf.Min(time, 25f))) { Why = "lane busy"; continue; }
            if (!OpenLane(path, progress, c, dist)) { Why = "lane obstructed"; continue; }
            _pass = lead.Id; _passFor = 0f; _want = c; Why = "";
            Boost = Mathf.Clamp(_passV / Mathf.Max(1f, Want), 1f, 1.3f);
            Log.Info($"Passing {lead.Name} ({lead.VAlong:0} m/s) at {_passV:0} m/s in lane {c.x:+0;-0},{c.y:+0;-0} m, about {time:0} s.");
            return;
        }
        _ready = false; _passWant = -1f;
    }

    private static void EndPass(NavPath path, float progress, float cool)
    {
        _pass = IntPtr.Zero; _passCool = cool; _passWant = 0f; _hold = 0f; Boost = 1f;
        if (!Alongside(path, progress, Vector2.zero)) _want = Vector2.zero;
    }

    // Whether the pass can be finished before the route turns sharply, narrows, or ends.
    private static bool PassRoom(NavPath path, float progress, TrafficVehicle lead, out float time, out float dist)
    {
        float closing = Mathf.Max(1f, _passV - LeadSpeed(lead));
        time = (lead.Front - progress + _rig + 30f) / closing + 2f;
        dist = time * _passV;
        var seg = path.SegAt(progress) ?? path.SegAt(progress + 150f);
        bool lanes = seg != null && seg.Lanes > 1;
        if (time > (lanes ? 60f : 45f)) { Why = "takes too long"; return false; }
        // On a multi-lane road it is enough to get past the other cab before the lanes end.
        float must = lanes ? Mathf.Max(300f, (lead.Front - progress) / closing * _passV) : dist;
        if (path.Length - progress < dist + 200f) { Why = "route ends"; return false; }
        if (lanes && seg.End - progress < must * 0.85f) { Why = "road ends"; return false; }
        foreach (float j in Junctions)
        {
            if (j < progress + 60f || j - progress > must) continue;
            // A junction only rules out a pass when other traffic is using it.
            Vector3 jp = path.At(j).Pos;
            foreach (var v in TrafficWatch.All)
            {
                if (!v.Npc || v.Drone || v.Id == lead.Id || v.Kind == TrafficKind.Same && InLane(path, v, Vector2.zero, _body)) continue;
                if (v.Kind == TrafficKind.Oncoming && lanes) continue;
                if ((v.Pos - jp).sqrMagnitude < 400f * 400f || (TrafficWatch.Predict(v, v.Speed * time * 0.7f, out _) - jp).sqrMagnitude < 300f * 300f) { Why = "busy junction ahead"; return false; }
            }
        }
        for (float d = 0f; d < Mathf.Max(must, dist); d += 100f)
        {
            var p = path.At(progress + d);
            if (p.Speed > 0f && p.Speed < Mathf.Min(Want - 5f, 45f)) { Why = "slow zone"; return false; }
            if (Vector3.Angle(path.DirOver(progress + d, 100f), path.DirOver(progress + d + 200f, 100f)) > (p.Road ? 45f : 25f)) { Why = "bend ahead"; return false; }
            if (!lanes && p.Road && d < dist * 0.8f) { Why = "road ahead"; return false; }
        }
        return true;
    }

    private static readonly List<Vector2> Cands = new List<Vector2>();

    private static List<Vector2> PassLanes(NavPath path, float progress, TrafficVehicle lead)
    {
        Cands.Clear();
        var seg = path.SegAt(progress) ?? path.SegAt(progress + 150f);
        if (seg != null)
        {
            if (seg.Lanes < 2) { Why = "one lane"; return Cands; }
            float need = lead.Width + _body + 3f;
            // Prefer a marked lane; otherwise the far side of our half of the road.
            float bestL = float.MaxValue, bestR = float.MaxValue;
            foreach (float l in seg.LaneShifts)
            {
                float sep = l - lead.Lateral;
                if (Mathf.Abs(sep) < need) continue;
                if (sep < 0f && -sep < bestL) bestL = -sep;
                if (sep > 0f && sep < bestR) bestR = sep;
            }
            if (bestL == float.MaxValue && lead.Lateral - seg.LeftEdge >= need) bestL = need;
            if (bestR == float.MaxValue && seg.RightEdge - lead.Lateral >= need) bestR = need;
            if (bestL < float.MaxValue) Cands.Add(new Vector2(lead.Lateral - bestL, 0f));
            if (bestR < float.MaxValue) Cands.Add(new Vector2(lead.Lateral + bestR, 0f));
            if (Cands.Count == 0) Why = "lanes too narrow";
            return Cands;
        }
        if (!ModConfig.PassInOpenSpace.Value) { Why = "no lanes"; return Cands; }
        float wide = lead.Width + _body + 16f;
        Cands.Add(new Vector2(lead.Lateral - wide, 0f));
        Cands.Add(new Vector2(lead.Lateral + wide, 0f));
        Cands.Add(new Vector2(lead.Lateral, wide));
        return Cands;
    }

    // No other vehicle will be in the passing lane while we use it.
    private static bool LaneFree(NavPath path, float progress, TrafficVehicle lead, Vector2 c, float time)
    {
        float myV = Mathf.Max(Pilot.Speed, _passV);
        foreach (var v in TrafficWatch.All)
        {
            if (v.Id == lead.Id) continue;
            if (v.Kind == TrafficKind.Crossing)
            {
                if (Conflict(path, progress, v, myV, Mathf.Min(time, 15f), 20f, out _, out _)) return false;
                continue;
            }
            if (!InLane(path, v, c, _body + 4f)) continue;
            // Relative position now and at the end of the pass.
            float r0a = v.Rear - progress, r0b = v.Front - progress;
            float move = (v.VAlong - myV) * time;
            float lo = Mathf.Min(r0a, r0a + move), hi = Mathf.Max(r0b, r0b + move);
            if (hi > -_rig - 60f && lo < 120f) return false;
        }
        return true;
    }

    private static bool OpenLane(NavPath path, float progress, Vector2 c, float dist)
    {
        Vector3 prev = _pos;
        float end = Mathf.Min(dist, 900f + Mathf.Max(0f, _passV - 45f) * 15f);
        for (float d = 150f; d <= end + 100f; d += 150f)
        {
            Vector3 to = On(path, progress + d, c);
            Vector3 seg = to - prev; float len = seg.magnitude;
            if (len > 1f && Maneuver.FreeRun(prev, seg / len, len, c.magnitude > 45f ? 16f : 10f, null, true) < len) return false;
            prev = to;
        }
        return true;
    }

    // ---------- Yielding ----------

    // Finds the first moment a vehicle's predicted path meets ours.
    private static bool Conflict(NavPath path, float progress, TrafficVehicle v, float myV, float horizon, float margin, out float at, out float tHit)
    {
        at = tHit = 0f;
        if (v.Route.Count < 2) return false;
        float theirV = Mathf.Max(v.Speed, v.Queued ? v.Cruise * 0.5f : 0f);
        if (theirV < 2f) return false;
        float len = v.Length;
        float reach = v.Width + _body + margin;
        for (float t = 0f; t <= horizon; t += 1f)
        {
            float s = theirV * t;
            float mine = progress + myV * t;
            // Check the cab and the tail of the other vehicle.
            for (int k = 0; k < 3; k++)
            {
                if (k > 0 && len < 30f) break;
                Vector3 p = TrafficWatch.Predict(v, s - len * k * 0.5f, out Vector3 dir);
                if ((p - path.At(mine).Pos).sqrMagnitude > (reach + _rig + 60f) * (reach + _rig + 60f)) continue;
                float d = path.Project(p, mine, _rig + 40f, 60f, out float off);
                if (off > reach) continue;
                if (d < mine - _rig - 10f || d > mine + 40f) continue;
                // Traffic running parallel in its own lane is not crossing.
                if (Vector3.Dot(dir, path.DirOver(d, 60f)) < -0.85f && off > v.Width + _body) continue;
                at = d; tHit = t; return true;
            }
        }
        return false;
    }

    private static void Yield(NavPath path, float progress, float decel, float dt)
    {
        if (!ModConfig.YieldToTraffic.Value) { Yielding = false; return; }
        _yieldCool -= dt;
        float myV = Mathf.Max(Mathf.Max(Pilot.Speed, Want * 0.7f), 12f);
        float junction = NextJunction(progress);
        bool nearJ = junction - progress < 500f + Fast * 10f;

        int crossing = 0, busy = 0;
        float first = float.MaxValue, soonest = float.MaxValue;
        Vector3 jp = nearJ ? path.At(junction).Pos : Vector3.zero;
        foreach (var v in TrafficWatch.All)
        {
            if (!v.Npc || v.Drone || v.Kind == TrafficKind.Stopped) continue;
            if (v.Kind == TrafficKind.Same && v.Off < _body + 10f) continue;
            if (v.Front < progress && v.Off < 40f) continue;
            if (nearJ && v.Kind != TrafficKind.Same && (v.Pos - jp).sqrMagnitude < 350f * 350f) busy++;
            // Vehicles that will join our lane ahead count as crossing too.
            if (v.Kind == TrafficKind.Oncoming && v.Off < 80f) continue;
            if (!Conflict(path, progress, v, myV, 14f + Mathf.Min(6f, Fast * 0.25f), 12f, out float at, out float t)) continue;
            if (at < progress + 10f) continue;
            crossing++;
            if (at < first) first = at;
            soonest = Mathf.Min(soonest, t);
        }

        bool heavy = crossing >= 2 || (crossing >= 1 && busy >= 3);
        if (crossing > 0 && _yieldCool <= 0f)
        {
            float stopAt = first - 90f;
            if (heavy && nearJ && Mathf.Abs(junction - first) < 250f) stopAt = Mathf.Min(stopAt, junction - 160f);
            if (!Yielding)
            {
                // Too late to stop short: carry on through.
                float need = Pilot.Speed * Pilot.Speed / (2f * decel * 1.8f);
                if (first - progress < need + 20f && soonest > 0f && Pilot.Speed > 10f) return;
                Yielding = true; _yieldFor = 0f; _yieldAt = stopAt;
                Log.Info($"Yielding to {crossing} crossing vehicle(s){(nearJ ? $" at a junction ({busy} nearby)" : "")}.");
            }
            else _yieldAt = Mathf.Min(_yieldAt, stopAt);
            _yieldClear = heavy ? 2.5f : 1.2f;
        }
        else if (Yielding && (_yieldClear -= dt) <= 0f) { Yielding = false; return; }
        if (!Yielding) return;

        _yieldFor += dt;
        // Give up waiting if traffic never clears.
        if (_yieldFor > 25f) { Yielding = false; _yieldCool = 12f; Log.Info("Traffic did not clear; moving on."); return; }
        float gap = Mathf.Max(0f, _yieldAt - progress);
        float allowed = gap < 8f ? 0f : Mathf.Sqrt(2f * decel * gap);
        if (allowed < Pilot.Speed + 5f)
        {
            _limit = Mathf.Min(_limit, allowed);
            if (gap < Pilot.Speed * Pilot.Speed / (2f * decel) * 0.8f) Urgent = true;
        }
    }

    // ---------- Avoiding ----------

    // Gap between an object and the line the rig is actually travelling on.
    private static float Actual(Vector3 p, float r)
    {
        Vector3 rel = p - _pos;
        float along = Vector3.Dot(rel, _heading);
        if (along <= 0f || along > 250f + Fast * 5f) return float.MaxValue;
        return (rel - _heading * along).magnitude - r;
    }

    private static Vector2 Choose(NavPath path, float progress, Vector3 pos, float body, float max, out bool ok)
    {
        Vector2 best = _want; float bestCost = float.MaxValue; ok = false;
        foreach (float r in Rings)
        {
            if (r > max + 4f) break;
            for (int i = 0; i < Dirs.Length; i++)
            {
                Vector2 c = Dirs[i] * r;
                if (!Fits(path, c, progress, body + 3f)) continue;
                float cost = r + (c - _want).magnitude * 0.6f + (i == 1 ? 4f : 0f) + (i >= 2 ? 3f : 0f);
                if (cost >= bestCost) continue;
                if (!OpenShift(path, progress, pos, c)) continue;
                bestCost = cost; best = c; ok = true;
            }
            if (ok) break;
        }
        return best;
    }

    private static bool OpenShift(NavPath path, float progress, Vector3 pos, Vector2 c)
    {
        Vector3 prev = pos;
        for (float d = 70f; d <= 220f; d += 70f)
        {
            Vector3 to = On(path, progress + d, c);
            Vector3 seg = to - prev; float len = seg.magnitude;
            if (len > 1f && Maneuver.FreeRun(prev, seg / len, len, 11f, null, true) < len) return false;
            prev = to;
        }
        return true;
    }

    private static bool Fits(NavPath path, Vector2 c, float progress, float body)
    {
        foreach (var o in Objs)
        {
            if (o.Along < progress - 10f || o.Along > progress + _near + 50f) continue;
            if (Clearance(path, o, c, progress) < body) return false;
        }
        // Do not move over into traffic running alongside.
        foreach (var v in TrafficWatch.All)
        {
            if (v.Kind != TrafficKind.Same || v.Front < progress - _rig - 60f || v.Rear > progress + _near) continue;
            if (InLane(path, v, Vector2.zero, body)) continue;
            if (InLane(path, v, c, body)) return false;
        }
        return true;
    }

    // Gap between an object's surface and the shifted route.
    private static float Clearance(NavPath path, Obj o, Vector2 c, float progress)
    {
        Vector3 p = o.Pos;
        if (o.Traffic && !o.Follow)
        {
            float t = Mathf.Clamp((o.Along - progress) / Mathf.Max(10f, Pilot.Speed), 0f, 3f);
            p += o.Vel * (t * 0.5f);
        }
        return Vector3.Distance(p, On(path, o.Along, c)) - o.R;
    }

    // Solid geometry and heavy debris crossing the route ahead.
    private static void GatherSolid(NavPath path, float progress, Vector3 pos, float end, float body)
    {
        Seen.Clear();
        float stop = Mathf.Min(end, path.Length - 40f);
        Vector3 prev = pos;
        for (float d = progress + 50f; d <= stop + 25f; d += 50f)
        {
            Vector3 next = path.At(Mathf.Min(d, stop)).Pos;
            Sweep(path, progress, prev, next, body + 2f);
            prev = next;
        }
        // Also cover where the rig is actually heading.
        if (Pilot.Speed > 8f) Sweep(path, progress, pos, pos + _heading * Mathf.Min(stop - progress, 40f + Pilot.Speed * 2.5f), body - 2f);
    }

    private static void Sweep(NavPath path, float progress, Vector3 a, Vector3 b, float radius)
    {
        Vector3 seg = b - a; float len = seg.magnitude;
        if (len < 5f) return;
        var hits = Physics.SphereCastAll(GameAccess.ToScene(a), radius, seg / len, len, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            var c = hits[i].collider;
            if (c == null || PathBuilder.Ignorable(c, hits[i].distance) || PathBuilder.IsOwn(c)) continue;
            var rb = c.attachedRigidbody;
            IntPtr key = rb != null ? rb.Pointer : c.Pointer;
            if (Seen.Contains(key)) continue;
            Seen.Add(key);
            if (rb != null && !rb.isKinematic)
            {
                // Light clutter and road beacons are not worth swerving for.
                if (rb.mass < 20000f) continue;
                if (PathBuilder.IsTraffic(rb) || c.GetComponentInParent<CargoContainer>() != null) continue;
            }
            var bb = c.bounds;
            float r = (bb.extents.x + bb.extents.y + bb.extents.z) / 3f;
            Vector3 p;
            if (r < 45f) p = GameAccess.ToWorld(bb.center);
            else
            {
                // Large structures: treat the contact area as a local obstacle.
                r = 25f;
                p = GameAccess.ToWorld(hits[i].point) - hits[i].normal * r;
            }
            float along = path.Project(p, progress, 0f, Mathf.Max(450f, _near + 50f), out _);
            Objs.Add(new Obj { Pos = p, R = r, Along = along });
            Last = c.name;
        }
    }
}
