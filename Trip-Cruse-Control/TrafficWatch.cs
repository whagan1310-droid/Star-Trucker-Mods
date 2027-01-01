using System;
using System.Collections.Generic;
using Il2Cpp;
using UnityEngine;

namespace TripCruseControl;

internal enum TrafficKind { Same, Oncoming, Crossing, Stopped, Parked }

internal struct TrafficPart { public Vector3 Pos; public float R, Along, Off; }

// One NPC vehicle with all of its trailers, or one parked trailer.
internal sealed class TrafficVehicle
{
    public IntPtr Id;
    public string Name = "";
    public bool Npc, Drone, Queued;
    public readonly List<TrafficPart> Parts = new List<TrafficPart>();
    public Vector3 Pos, Vel, Fwd;
    public float Speed, Cruise, Width;
    public TrafficKind Kind;
    public float Along, Rear, Front;     // extent along our route
    public float VAlong, Lateral, Height, Off;
    public float StillFor;
    public int Seen;

    // Where the vehicle intends to go, starting at its cab.
    public readonly List<Vector3> Route = new List<Vector3>();
    public float RouteLength;
    public float Length => Mathf.Max(0f, Mathf.Max(Front - Rear, Body));
    public float Body;
}

// Groups the game's obstacle spheres into whole vehicles and reads each
// vehicle's own route so its movement can be predicted.
internal static class TrafficWatch
{
    public static readonly List<TrafficVehicle> All = new List<TrafficVehicle>();
    private static readonly Dictionary<IntPtr, TrafficVehicle> Known = new Dictionary<IntPtr, TrafficVehicle>();
    private static readonly List<IntPtr> Stale = new List<IntPtr>();
    private static readonly List<Vector3> Junctions = new List<Vector3>();
    private static IntPtr _junctionGraph;
    private static int _tick;

    public static void Clear() { All.Clear(); Known.Clear(); }

    public static TrafficVehicle Find(IntPtr id) => Known.TryGetValue(id, out var v) && v.Seen == _tick ? v : null;

    public static void Update(StarTruck truck, NavPath path, float progress, Vector3 pos, float range, float rig, float dt)
    {
        _tick++;
        All.Clear();
        if (!NavManager.IsInstanceCreated()) return;
        var nav = NavManager.Instance.NavObstacles;
        if (nav == null) return;
        var list = nav.m_obstacles;
        for (int i = 0; list != null && i < list.Count; i++)
        {
            var o = list[i];
            if (o == null) continue;
            Vector3 w = o.WorldPosition;
            float reach = range + o.BoundingRadius;
            if ((w - pos).sqrMagnitude > reach * reach) continue;
            if (Own(truck, o)) continue;

            var owner = o.Owner;
            var ai = owner != null ? owner.TryCast<AIVehicleBase>() : null;
            // Stations and other fixed structures are covered by the solid geometry sweep.
            if (ai == null && (o.m_rigidBody == null || o.BoundingRadius > 60f)) continue;

            IntPtr id = ai != null ? ai.Pointer : o.Pointer;
            if (!Known.TryGetValue(id, out var v))
            {
                v = new TrafficVehicle { Id = id, Npc = ai != null, Name = ai != null ? ai.name : o.name };
                if (ai != null) v.Drone = ai.NavLayer == NavLayer.Drone;
                Known[id] = v;
            }
            if (v.Seen != _tick)
            {
                bool fresh = v.Seen == 0 || v.Seen < _tick - 10;
                v.Seen = _tick;
                v.Parts.Clear();
                All.Add(v);
                Read(v, ai, o, w, fresh, dt);
            }

            var sph = o.Spheres;
            int n = sph != null ? sph.Count : 0;
            for (int k = 0; k < Mathf.Max(1, n); k++)
            {
                Vector3 p = w; float r = o.BoundingRadius;
                if (n > 0) { p = GameAccess.ToWorld(o.transform.TransformPoint(sph[k].origin)); r = sph[k].radius; }
                float along = path.Project(p, progress, rig + 250f, range + 100f, out float off);
                v.Parts.Add(new TrafficPart { Pos = p, R = r, Along = along, Off = off });
            }
        }

        foreach (var v in All) Classify(v, path, progress, rig, range, dt);

        if (_tick % 20 == 0)
        {
            Stale.Clear();
            foreach (var kv in Known) if (kv.Value.Seen < _tick - 20) Stale.Add(kv.Key);
            foreach (var k in Stale) Known.Remove(k);
        }
    }

    private static void Read(TrafficVehicle v, AIVehicleBase ai, NavObstacle o, Vector3 w, bool fresh, float dt)
    {
        v.Route.Clear(); v.RouteLength = 0f;
        if (ai == null)
        {
            v.Pos = w; v.Vel = o.Velocity; v.Speed = v.Vel.magnitude;
            v.Fwd = v.Speed > 2f ? v.Vel / v.Speed : o.transform.forward;
            v.Cruise = v.Speed; v.Queued = false;
            v.Route.Add(w);
            return;
        }

        v.Pos = ai.WorldPosition;
        v.Body = ai.m_vehicleLength;
        var eng = ai.Engine;
        v.Vel = eng != null ? eng.Velocity : o.Velocity;
        v.Speed = v.Vel.magnitude;
        Vector3 fwd = ai.transform.forward;
        v.Fwd = v.Speed > 3f ? v.Vel / v.Speed : fwd;
        v.StillFor = v.Speed < 4f ? (fresh ? 0f : v.StillFor + dt) : 0f;

        bool driving = ai.m_state == AIVehicleBase.State.PathFollowing || ai.m_state == AIVehicleBase.State.Spawning;
        var link = ai.m_currentLink;
        float cruise = v.Speed;
        try
        {
            var cfg = eng != null ? eng.EngineConfig : null;
            if (cfg != null && driving)
            {
                float pct = link != null && link.Road != null ? cfg.NavSpeedPercentRoad : link != null && link.Speed == NavSpeed.Slow ? cfg.NavSpeedPercentSlow : cfg.NavSpeedPercentDefault;
                cruise = Mathf.Max(v.Speed, cfg.MaxForwardSpeed * pct);
            }
        }
        catch { }
        v.Cruise = cruise;
        // A vehicle that is slowed or stopped on its route will move again.
        v.Queued = driving && link != null && !ai.m_stuck && v.StillFor < 15f;

        v.Route.Add(v.Pos);
        if (!driving || v.Speed < 1.5f && !v.Queued) return;
        try
        {
            var target = ai.m_targetNode;
            if (target == null) { AddLeg(v, v.Pos + v.Fwd * 600f); return; }
            Vector3 keep = KeepRight(ai, link);
            if (link != null && link.Road != null) AddRoad(v, link);
            else AddLeg(v, target.Waypoint.WorldPosition + keep);

            var q = ai.m_waypointQueue;
            if (q != null && q.Count > 0 && v.RouteLength < 900f)
            {
                var prev = target;
                var arr = q.ToArray();
                for (int i = 0; i < arr.Length && i < 4 && v.RouteLength < 900f; i++)
                {
                    var nx = arr[i];
                    if (nx == null) break;
                    if (nx.Pointer == prev.Pointer) continue;
                    var l = PathBuilder.LinkBetween(prev, nx);
                    if (l != null && l.Road != null) AddRoad(v, l, true);
                    else AddLeg(v, nx.Waypoint.WorldPosition + KeepRight(ai, l));
                    prev = nx;
                }
            }
        }
        catch (Exception ex) { Log.Error("Traffic route", ex); }
        if (v.Route.Count < 2) AddLeg(v, v.Pos + v.Fwd * 400f);
    }

    private static Vector3 KeepRight(AIVehicleBase ai, NavGraph.Link l)
    {
        if (l == null || l.Road != null) return Vector3.zero;
        float off = l.Bidirectional ? ai.m_keepRightOffsetFromNavLink : ai.m_keepRightOffsetFromNavLinkOnOneWayLinks;
        if (off == 0f) return Vector3.zero;
        Vector3 d = (l.DestNode.Waypoint.WorldPosition - l.SrcNode.Waypoint.WorldPosition).normalized;
        Vector3 up = l.DestNode.Waypoint.WorldUp;
        return Vector3.Cross(up.sqrMagnitude > 0.1f ? up : Vector3.up, d).normalized * off;
    }

    private static void AddRoad(TrafficVehicle v, NavGraph.Link l, bool fromStart = false)
    {
        var road = l.Road;
        float len = road.GetSplineLength();
        if (len < 1f) return;
        bool rev = l.RoadDir < 0;
        Vector3 last = v.Route[v.Route.Count - 1];
        float t0 = 0f;
        if (!fromStart)
        {
            float best = float.MaxValue;
            for (int i = 0; i <= 20; i++)
            {
                float t = i / 20f;
                float d = (road.EvaluatePosOnly(rev ? 1f - t : t) - last).sqrMagnitude;
                if (d < best) { best = d; t0 = t; }
            }
        }
        Vector3 shift = last - road.EvaluatePosOnly(rev ? 1f - t0 : t0);
        if (fromStart) shift = Vector3.ClampMagnitude(shift, 70f);
        for (float s = 120f; v.RouteLength < 900f; s += 120f)
        {
            float t = Mathf.Min(1f, t0 + s / len);
            AddLeg(v, road.EvaluatePosOnly(rev ? 1f - t : t) + shift);
            if (t >= 1f) break;
        }
    }

    private static void AddLeg(TrafficVehicle v, Vector3 p)
    {
        float d = Vector3.Distance(v.Route[v.Route.Count - 1], p);
        if (d < 5f) return;
        v.Route.Add(p); v.RouteLength += d;
    }

    // Predicted cab position after travelling s metres along the vehicle's route.
    public static Vector3 Predict(TrafficVehicle v, float s, out Vector3 dir)
    {
        dir = v.Fwd;
        if (s <= 0f) return v.Pos + v.Fwd * s;
        for (int i = 1; i < v.Route.Count; i++)
        {
            Vector3 seg = v.Route[i] - v.Route[i - 1]; float len = seg.magnitude;
            if (len < 0.01f) continue;
            dir = seg / len;
            if (s <= len) return v.Route[i - 1] + dir * s;
            s -= len;
        }
        return v.Route[v.Route.Count - 1] + dir * s;
    }

    private static void Classify(TrafficVehicle v, NavPath path, float progress, float rig, float range, float dt)
    {
        v.Rear = float.MaxValue; v.Front = float.MinValue; v.Width = 0f; v.Off = float.MaxValue;
        foreach (var p in v.Parts)
        {
            v.Rear = Mathf.Min(v.Rear, p.Along - p.R);
            v.Front = Mathf.Max(v.Front, p.Along + p.R);
            v.Width = Mathf.Max(v.Width, p.R);
            v.Off = Mathf.Min(v.Off, p.Off - p.R);
        }
        v.Along = path.Project(v.Pos, progress, rig + 250f, range + 100f, out _);
        ObstacleAvoider.Frame(path, v.Along, out var f, out var r, out var u);
        Vector3 rel = v.Pos - path.At(v.Along).Pos;
        v.Lateral = Vector3.Dot(rel, r); v.Height = Vector3.Dot(rel, u);
        v.VAlong = Vector3.Dot(v.Vel, f);
        // Trailers fill the space between the spheres.
        if (v.Npc && v.Body > 25f && Mathf.Abs(Vector3.Dot(v.Fwd, f)) > 0.7f)
        {
            float tail = v.Along - Mathf.Sign(Vector3.Dot(v.Fwd, f)) * v.Body;
            v.Rear = Mathf.Min(v.Rear, tail); v.Front = Mathf.Max(v.Front, tail);
        }

        // Blend the current heading with where the vehicle is headed.
        Vector3 dir = v.Fwd;
        if (v.Npc && v.Route.Count > 1)
        {
            Vector3 ahead = Predict(v, 120f, out _) - v.Pos;
            if (ahead.sqrMagnitude > 100f) dir = (v.Speed > 4f ? Vector3.Slerp(v.Fwd, ahead.normalized, 0.5f) : ahead).normalized;
        }
        float dot = Vector3.Dot(dir, f);
        bool wasSame = v.Kind == TrafficKind.Same && v.Cruise > 0f && v.Seen > 0;

        if (!v.Npc) { v.Kind = v.Speed > 4f && dot > 0.6f ? TrafficKind.Same : TrafficKind.Parked; return; }
        if (v.Speed < 4f && !v.Queued) { v.Kind = TrafficKind.Stopped; return; }
        if (dot > (wasSame ? 0.55f : 0.7f)) v.Kind = TrafficKind.Same;
        else if (dot < -0.7f) v.Kind = TrafficKind.Oncoming;
        else v.Kind = TrafficKind.Crossing;
    }

    private static bool Own(StarTruck truck, NavObstacle o)
    {
        var rb = o.m_rigidBody;
        if (rb != null && truck.physics != null && rb.Pointer == truck.physics.RigidBody.Pointer) return true;
        var t = o.transform;
        if (t.IsChildOf(truck.transform)) return true;
        for (int i = 0; i < truck.HitchedTrailersCount; i++)
        {
            var c = truck.GetHitchedContainer(i);
            if (c == null) continue;
            if (rb != null && c.rb != null && rb.Pointer == c.rb.Pointer) return true;
            if (t.IsChildOf(c.transform)) return true;
        }
        return false;
    }

    // Waypoints where three or more traffic routes meet.
    public static List<Vector3> JunctionList()
    {
        var g = GameAccess.Graph;
        if (g == null) { Junctions.Clear(); return Junctions; }
        if (g.Pointer == _junctionGraph) return Junctions;
        _junctionGraph = g.Pointer; Junctions.Clear();
        var nb = new Dictionary<IntPtr, HashSet<IntPtr>>();
        var at = new Dictionary<IntPtr, Vector3>();
        void Link(NavGraph.Node a, NavGraph.Node b)
        {
            if (!nb.TryGetValue(a.Pointer, out var s)) { nb[a.Pointer] = s = new HashSet<IntPtr>(); at[a.Pointer] = a.Waypoint.WorldPosition; }
            s.Add(b.Pointer);
        }
        var nodes = g.GetNodes(NavLayer.LargeVehicle);
        for (int i = 0; nodes != null && i < nodes.Count; i++)
        {
            var n = nodes[i];
            if (n == null || n.Links == null) continue;
            for (int j = 0; j < n.Links.Count; j++)
            {
                var l = n.Links[j];
                if (l == null || (l.NavLayers & NavLayer.LargeVehicle) == 0 || l.DestNode == null) continue;
                Link(n, l.DestNode); Link(l.DestNode, n);
            }
        }
        foreach (var kv in nb) if (kv.Value.Count >= 3) Junctions.Add(at[kv.Key]);
        return Junctions;
    }

    public static void Invalidate() { _junctionGraph = IntPtr.Zero; Junctions.Clear(); Clear(); }
}
