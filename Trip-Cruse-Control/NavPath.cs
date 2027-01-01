using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Il2Cpp;
using MelonLoader.Utils;
using UnityEngine;

namespace TripCruseControl;

internal struct PathPoint
{
    public Vector3 Pos;   // world space
    public Vector3 Up;
    public float Dist;    // distance along the path
    public float Speed;   // speed cap in m/s, 0 = none
    public bool Road;
    public int Seg;
}

internal sealed class PathSeg
{
    public Road Road;
    public float Dir;
    public float Start, End;
    // Lanes on our side of the road, as sideways shifts from the planned line.
    public int Lanes = 1;
    public readonly List<float> LaneShifts = new List<float>();
    public float LeftEdge, RightEdge;
}

// A sampled polyline in world space built from the game's nav graph.
internal sealed class NavPath
{
    public readonly List<PathPoint> Points = new List<PathPoint>();
    public readonly List<PathSeg> Segs = new List<PathSeg>();
    public float Length => Points.Count > 0 ? Points[Points.Count - 1].Dist : 0f;
    public bool UsedGraph, Shaped, Blocked;

    public PathSeg SegAt(float d)
    {
        var p = At(d);
        return p.Road && p.Seg >= 0 && p.Seg < Segs.Count ? Segs[p.Seg] : null;
    }
    public float RoadLength;

    public void Add(Vector3 pos, Vector3 up, float speed = 0f, bool road = false, int seg = -1)
    {
        float d = 0f;
        if (Points.Count > 0)
        {
            var last = Points[Points.Count - 1];
            float step = Vector3.Distance(last.Pos, pos);
            if (step < 1f) return;
            d = last.Dist + step;
            if (road) RoadLength += step;
        }
        Points.Add(new PathPoint { Pos = pos, Up = up, Dist = d, Speed = speed, Road = road, Seg = seg });
    }

    public void AddLine(Vector3 to, Vector3 up, float speed = 0f)
    {
        if (Points.Count == 0) { Add(to, up, speed); return; }
        Vector3 from = Points[Points.Count - 1].Pos;
        int n = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(from, to) / 30f));
        for (int i = 1; i <= n; i++) Add(Vector3.Lerp(from, to, i / (float)n), up, speed);
    }

    public int IndexAt(float dist)
    {
        int lo = 0, hi = Points.Count - 1;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            if (Points[mid].Dist <= dist) lo = mid; else hi = mid - 1;
        }
        return lo;
    }

    public PathPoint At(float dist)
    {
        if (Points.Count == 1) return Points[0];
        dist = Mathf.Clamp(dist, 0f, Length);
        int i = Mathf.Min(IndexAt(dist), Points.Count - 2);
        var a = Points[i]; var b = Points[i + 1];
        float t = Mathf.InverseLerp(a.Dist, b.Dist, dist);
        return new PathPoint { Pos = Vector3.Lerp(a.Pos, b.Pos, t), Up = Vector3.Slerp(a.Up, b.Up, t), Dist = dist, Speed = b.Speed, Road = b.Road, Seg = b.Seg };
    }

    public Vector3 DirAt(float dist)
    {
        if (Points.Count < 2) return Vector3.forward;
        float a = Mathf.Clamp(dist - 5f, 0f, Mathf.Max(0f, Length - 10f));
        Vector3 d = At(a + 15f).Pos - At(a).Pos;
        return d.sqrMagnitude > 0.01f ? d.normalized : Vector3.forward;
    }

    // Direction of travel averaged over a longer stretch.
    public Vector3 DirOver(float dist, float span)
    {
        if (Points.Count < 2) return Vector3.forward;
        float a = Mathf.Clamp(dist - span * 0.5f, 0f, Mathf.Max(0f, Length - span));
        Vector3 d = At(a + span).Pos - At(a).Pos;
        return d.sqrMagnitude > 0.01f ? d.normalized : DirAt(dist);
    }

    // Projects pos onto the path, searching only a window around the current progress.
    public float Project(Vector3 pos, float around, float back, float ahead, out float off)
    {
        float best = float.MaxValue, bestD = around;
        int start = IndexAt(Mathf.Max(0f, around - back));
        for (int i = start; i < Points.Count - 1; i++)
        {
            var a = Points[i]; var b = Points[i + 1];
            if (a.Dist > around + ahead) break;
            Vector3 ab = b.Pos - a.Pos;
            float t = Mathf.Clamp01(Vector3.Dot(pos - a.Pos, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
            float sq = (a.Pos + ab * t - pos).sqrMagnitude;
            if (sq < best) { best = sq; bestD = Mathf.Lerp(a.Dist, b.Dist, t); }
        }
        off = best == float.MaxValue ? (Points.Count > 0 ? Vector3.Distance(pos, Points[0].Pos) : 0f) : Mathf.Sqrt(best);
        return bestD;
    }

    public void Publish()
    {
        var arr = new float[Points.Count * 3];
        for (int i = 0; i < Points.Count; i++) { arr[i * 3] = Points[i].Pos.x; arr[i * 3 + 1] = Points[i].Pos.y; arr[i * 3 + 2] = Points[i].Pos.z; }
        AppDomain.CurrentDomain.SetData("TripCruseControl.Route", arr);
    }
}

internal static class PathBuilder
{
    private sealed class Edge { public NavGraph.Link Link; public Vector3 A, B; public List<Vector3> Pts; }

    private static IntPtr _graphPtr;
    private static readonly List<Edge> Edges = new List<Edge>();

    public static void Invalidate() { _graphPtr = IntPtr.Zero; Edges.Clear(); TrafficWatch.Invalidate(); }

    private static void EnsureCache(NavGraph g)
    {
        if (g.Pointer == _graphPtr && Edges.Count > 0) return;
        Invalidate();
        _graphPtr = g.Pointer;
        var nodes = g.GetNodes(NavLayer.LargeVehicle);
        for (int i = 0; nodes != null && i < nodes.Count; i++)
        {
            var n = nodes[i];
            if (n == null || n.Links == null) continue;
            for (int j = 0; j < n.Links.Count; j++)
            {
                var l = n.Links[j];
                if (l == null || (l.NavLayers & NavLayer.LargeVehicle) == 0) continue;
                var e = new Edge { Link = l, A = l.SrcNode.Waypoint.WorldPosition, B = l.DestNode.Waypoint.WorldPosition, Pts = new List<Vector3>() };
                if (l.Road != null)
                {
                    float len = l.Road.GetSplineLength();
                    int k = Mathf.Clamp(Mathf.CeilToInt(len / 50f), 2, 100);
                    for (int s = 0; s <= k; s++)
                    {
                        float t = s / (float)k;
                        e.Pts.Add(l.Road.EvaluatePosOnly(l.RoadDir < 0 ? 1f - t : t));
                    }
                }
                else { e.Pts.Add(e.A); e.Pts.Add(e.B); }
                Edges.Add(e);
            }
        }
        Log.Info($"Nav graph cached: {Edges.Count} large-vehicle links.");
    }

    private static float Closest(Edge e, Vector3 p, out float along, out Vector3 point)
    {
        float best = float.MaxValue, acc = 0f;
        along = 0f; point = e.A;
        for (int i = 1; i < e.Pts.Count; i++)
        {
            Vector3 a = e.Pts[i - 1], ab = e.Pts[i] - a;
            float len = ab.magnitude;
            float t = len > 0.01f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / (len * len)) : 0f;
            Vector3 c = a + ab * t;
            float d = (c - p).sqrMagnitude;
            if (d < best) { best = d; along = acc + len * t; point = c; }
            acc += len;
        }
        return Mathf.Sqrt(best);
    }

    private static float EdgeLength(Edge e)
    {
        float s = 0f;
        for (int i = 1; i < e.Pts.Count; i++) s += Vector3.Distance(e.Pts[i - 1], e.Pts[i]);
        return s;
    }

    private struct Cand { public Edge E; public float Off, Along; public Vector3 P; }

    private static List<Cand> Candidates(Vector3 p, int count)
    {
        var list = new List<Cand>();
        foreach (var e in Edges)
        {
            var type = e.Link.DestNode.Waypoint.Type;
            if (type == Waypoint.WaypointType.GateIn && e.Link.Road == null) continue;
            float off = Closest(e, p, out float along, out Vector3 c);
            list.Add(new Cand { E = e, Off = off, Along = along, P = c });
        }
        list.Sort((a, b) => a.Off.CompareTo(b.Off));
        if (list.Count > count) list.RemoveRange(count, list.Count - count);
        return list;
    }

    public static NavGraph.Link LinkBetween(NavGraph.Node a, NavGraph.Node b)
    {
        if (a?.Links == null || b == null) return null;
        for (int i = 0; i < a.Links.Count; i++)
        {
            var l = a.Links[i];
            if (l != null && l.DestNode != null && l.DestNode.Pointer == b.Pointer && (l.NavLayers & NavLayer.LargeVehicle) != 0) return l;
        }
        return null;
    }

    // Builds a path from the truck to a goal. fixedEnd pins the last graph node (gates).
    // arriveDir, when set, is the direction the truck should be travelling on arrival.
    public static NavPath Build(Vector3 from, Vector3 heading, Vector3 goal, Vector3 up, NavGraph.Node fixedEnd = null, float approachSpeed = 0f, Vector3 arriveDir = default)
    {
        var truck = GameAccess.Truck;
        _trailers = truck != null ? truck.HitchedTrailersCount : 0;
        _detours = 3;
        try { return PathShaper.Shape(from, heading, goal, up, fixedEnd, approachSpeed, arriveDir, _trailers); }
        catch (Exception ex) { Log.Error("Path shaping", ex); ArriveDir = Vector3.zero; return BuildRaw(from, heading, goal, up, fixedEnd, approachSpeed); }
    }

    private static int _trailers, _detours = 3;
    private static float Rad => _trailers > 0 ? 13f : 10f;
    private static float TurnScale => _trailers > 0 ? 1f : 0.5f;
    public static Vector3 ArriveDir;

    public static NavPath BuildRaw(Vector3 from, Vector3 heading, Vector3 goal, Vector3 up, NavGraph.Node fixedEnd = null, float approachSpeed = 0f)
    {
        var path = new NavPath();
        path.Add(from, up);
        float direct = Vector3.Distance(from, goal);
        var g = GameAccess.Graph;
        try
        {
            if (g != null && (direct > 350f || fixedEnd != null && direct > 200f))
            {
                EnsureCache(g);
                if (TryGraph(g, path, from, heading, goal, up, fixedEnd, approachSpeed)) { path.UsedGraph = true; return path; }
            }
        }
        catch (Exception ex) { Log.Error("Path build", ex); path = new NavPath(); path.Add(from, up); }

        AddClear(path, goal, up, approachSpeed);
        // Short hops around a large structure may still need the traffic routes.
        if (path.Blocked && g != null && direct <= 350f && direct > 120f)
        {
            try
            {
                EnsureCache(g);
                var alt = new NavPath();
                alt.Add(from, up);
                if (TryGraph(g, alt, from, heading, goal, up, fixedEnd, approachSpeed) && !alt.Blocked) { alt.UsedGraph = true; return alt; }
            }
            catch (Exception ex) { Log.Error("Path build", ex); }
        }
        return path;
    }

    private static Opt Best(NavGraph g, List<Cand> starts, List<Cand> ends, Vector3 from, Vector3 heading, NavGraph.Node fixedEnd)
    {
        float bestCost = float.MaxValue;
        Cand bs = default, be = default;
        List<NavGraph.Node> bestNodes = null;

        foreach (var s in starts)
        {
            foreach (var e in ends)
            {
                // Same edge, goal ahead.
                if (fixedEnd == null && s.E == e.E && e.Along > s.Along)
                {
                    float c0 = s.Off * 3f + e.Off * 3f + (e.Along - s.Along) + TurnCost(s, heading);
                    if (c0 < bestCost) { bestCost = c0; bs = s; be = e; bestNodes = new List<NavGraph.Node>(); }
                    continue;
                }
                var a = s.E.Link.DestNode;
                var b = fixedEnd ?? e.E.Link.SrcNode;
                var nodes = new List<NavGraph.Node>();
                float cost = s.Off * 3f + (EdgeLength(s.E) - s.Along);
                if (fixedEnd == null) cost += e.Off * 3f + e.Along;
                Vector3 toS = s.P - from;
                if (toS.magnitude > 30f) cost += (1f - Vector3.Dot(toS.normalized, heading)) * (200f * TurnScale);
                cost += TurnCost(s, heading);
                if (fixedEnd == null && e.Off > 80f && ArriveDir.sqrMagnitude > 0.5f) cost += (1f - Vector3.Dot(EdgeDir(e.E, false), ArriveDir)) * 300f;
                if (cost >= bestCost) continue;
                if (a.Pointer != b.Pointer)
                {
                    if (!g.FindPath(a, b, NavLayer.LargeVehicle)) continue;
                    var res = g.ResultPath;
                    for (int i = 0; i < res.Count; i++) nodes.Add(res[i]);
                    if (nodes.Count == 0) continue;
                    if (nodes[0].Pointer != a.Pointer)
                    {
                        if (nodes[nodes.Count - 1].Pointer == a.Pointer) nodes.Reverse();
                        else nodes.Insert(0, a);
                    }
                    Vector3 prevDir = EdgeDir(s.E, true);
                    for (int i = 1; i < nodes.Count; i++)
                    {
                        var l = LinkBetween(nodes[i - 1], nodes[i]);
                        Vector3 seg = nodes[i].Waypoint.WorldPosition - nodes[i - 1].Waypoint.WorldPosition;
                        cost += l != null ? Mathf.Max(l.Distance, 1f) : seg.magnitude;
                        if (seg.sqrMagnitude > 1f) { cost += BendCost(prevDir, seg.normalized); prevDir = seg.normalized; }
                    }
                    if (fixedEnd == null) cost += BendCost(prevDir, EdgeDir(e.E, false));
                }
                else
                {
                    nodes.Add(a);
                    if (fixedEnd == null) cost += BendCost(EdgeDir(s.E, true), EdgeDir(e.E, false));
                }
                if (cost < bestCost) { bestCost = cost; bs = s; be = e; bestNodes = nodes; }
            }
        }
        return bestNodes != null ? new Opt { Cost = bestCost, S = bs, E = be, Nodes = bestNodes } : null;
    }

    private sealed class Opt { public float Cost; public Cand S, E; public List<NavGraph.Node> Nodes; }

    private static bool TryGraph(NavGraph g, NavPath path, Vector3 from, Vector3 heading, Vector3 goal, Vector3 up, NavGraph.Node fixedEnd, float approachSpeed)
    {
        var starts = Candidates(from, 10);
        var ends = fixedEnd != null ? new List<Cand> { new Cand() } : Candidates(goal, 6);
        var pick = Best(g, starts, ends, from, heading, fixedEnd);
        if (pick == null) return false;

        // The nearest way on or off the traffic routes can run through a building.
        bool inOk = Clear(from, pick.S.P, Rad), outOk = fixedEnd != null || Clear(pick.E.P, goal, Rad);
        bool rerouted = false;
        if (!inOk || !outOk)
        {
            var wideS = inOk ? starts : Reachable(from, true, 8);
            var wideE = outOk ? ends : Reachable(goal, false, 8);
            var alt = wideS.Count > 0 && wideE.Count > 0 ? Best(g, wideS, wideE, from, heading, fixedEnd) : null;
            // A small obstacle is cheaper to steer around than a long way round.
            if (alt != null && (alt.Cost < pick.Cost + 800f || !Minor(inOk, from, pick.S.P, up) || !Minor(outOk, pick.E.P, goal, up)))
            {
                Log.Info($"Routing around an obstacle (cost {pick.Cost:0} -> {alt.Cost:0}).");
                pick = alt; inOk = outOk = rerouted = true;
            }
        }
        Cand bs = pick.S, be = pick.E;
        var bestNodes = pick.Nodes;

        float direct = Vector3.Distance(from, goal);
        if (fixedEnd == null && (bs.Off + be.Off) > direct * 0.8f && (Clear(from, goal, Rad) || !(inOk && outOk))) return false;

        var first = new NavPath();
        AppendLink(first, bs.E.Link, up);
        float nearD = first.Project(rerouted ? bs.P : from, 0f, 0f, float.MaxValue, out _);
        float startD = nearD;
        Vector3 exit = rerouted ? be.P : goal;
        // Merge at a shallow angle, and never past the exit on the same link.
        float lead = Mathf.Clamp(bs.Off * 1.5f, 80f, _trailers > 0 ? 450f : 350f);
        if (bestNodes.Count == 0) lead = Mathf.Min(lead, Mathf.Max(0f, (first.Project(exit, 0f, 0f, float.MaxValue, out _) - startD) * 0.5f));
        startD = Mathf.Min(first.Length, startD + lead);
        if (inOk && bs.Off > 40f && !Clear(from, first.At(startD).Pos, Rad))
        {
            float half = Mathf.Lerp(nearD, startD, 0.5f);
            startD = Clear(from, first.At(half).Pos, Rad) ? half : nearD;
        }
        var entry = first.At(startD);
        AddClear(path, entry.Pos, entry.Up, 0f);

        if (bestNodes.Count == 0)
        {
            float endD = first.Project(exit, 0f, 0f, float.MaxValue, out _);
            AppendRange(path, first, startD, endD);
        }
        else
        {
            AppendRange(path, first, startD, first.Length);
            for (int i = 1; i < bestNodes.Count; i++)
            {
                var l = LinkBetween(bestNodes[i - 1], bestNodes[i]);
                if (l != null) AppendLink(path, l, up);
                else path.AddLine(bestNodes[i].Waypoint.WorldPosition, UpOf(bestNodes[i], up));
            }
            if (fixedEnd == null)
            {
                var last = new NavPath();
                AppendLink(last, be.E.Link, up);
                float endD = last.Project(exit, 0f, 0f, float.MaxValue, out _);
                AppendRange(path, last, 0f, endD);
            }
        }
        if (fixedEnd == null)
        {
            // Avoid doubling back past the goal to reach a graph node.
            int cut = -1; float bestD = float.MaxValue;
            for (int i = 0; i < path.Points.Count; i++)
            {
                float d = Vector3.Distance(path.Points[i].Pos, goal);
                if (d < bestD) { bestD = d; cut = i; }
            }
            float lastD = Vector3.Distance(path.Points[path.Points.Count - 1].Pos, goal);
            if (cut > 0 && path.Length - path.Points[cut].Dist > 150f && bestD < lastD + 50f && Clear(path.Points[cut].Pos, goal))
                path.Points.RemoveRange(cut + 1, path.Points.Count - cut - 1);
            else cut = path.Points.Count - 1;
            if (cut > 1)
            {
                // Leave the link early so the exit is a gentle fork.
                float back = Mathf.Clamp(Vector3.Distance(path.Points[cut].Pos, goal) * 1.5f, 60f, 400f);
                float exitD = path.Points[cut].Dist - back;
                int i = path.IndexAt(Mathf.Max(path.Points[cut].Dist * 0.5f, exitD));
                if (i > 0 && i < cut && Clear(path.Points[i].Pos, goal, _trailers > 0 ? 14f : 10f)) path.Points.RemoveRange(i + 1, path.Points.Count - i - 1);
            }
            AddClear(path, goal, up, approachSpeed);
        }
        else if (Vector3.Distance(path.Points[path.Points.Count - 1].Pos, goal) > 5f) path.AddLine(goal, up, approachSpeed);
        return path.Points.Count > 1;
    }

    // Whether a blocked leg can be fixed with a short sidestep.
    private static bool Minor(bool ok, Vector3 a, Vector3 b, Vector3 up) => ok || Bend(a, b, up, 120f, out _);

    // Points along nearby links with an open line to or from p, nearest first.
    private static List<Cand> Reachable(Vector3 p, bool joining, int count)
    {
        var all = new List<Cand>();
        foreach (var e in Candidates(p, 60))
        {
            if (e.Off > 2500f) break;
            all.Add(e);
            float len = EdgeLength(e.E);
            if (len < 300f) continue;
            int n = Mathf.Clamp(Mathf.CeilToInt(len / 250f), 2, 8);
            for (int k = 0; k <= n; k++)
            {
                float along = len * k / n;
                if (Mathf.Abs(along - e.Along) < 100f) continue;
                Vector3 q = PointAt(e.E, along);
                all.Add(new Cand { E = e.E, Off = Vector3.Distance(p, q), Along = along, P = q });
            }
        }
        all.Sort((a, b) => a.Off.CompareTo(b.Off));
        var res = new List<Cand>();
        var seen = new List<(Vector3 p, bool ok)>();
        foreach (var c in all)
        {
            int known = seen.FindIndex(s => (s.p - c.P).sqrMagnitude < 60f * 60f);
            bool ok;
            if (known >= 0) ok = seen[known].ok;
            else
            {
                if (seen.Count >= 70) break;
                ok = joining ? Clear(p, c.P, Rad) : Clear(c.P, p, Rad);
                seen.Add((c.P, ok));
            }
            // One point per link is enough; both directions of a two-way link are kept.
            if (!ok || res.Exists(r => r.E == c.E)) continue;
            res.Add(c);
            if (res.Count >= count) break;
        }
        return res;
    }

    private static Vector3 PointAt(Edge e, float along)
    {
        for (int i = 1; i < e.Pts.Count; i++)
        {
            float len = Vector3.Distance(e.Pts[i - 1], e.Pts[i]);
            if (along <= len) return Vector3.Lerp(e.Pts[i - 1], e.Pts[i], len > 0.01f ? along / len : 0f);
            along -= len;
        }
        return e.Pts[e.Pts.Count - 1];
    }

    private static Vector3 EdgeDir(Edge e, bool end)
    {
        int n = e.Pts.Count;
        return (end ? e.Pts[n - 1] - e.Pts[n - 2] : e.Pts[1] - e.Pts[0]).normalized;
    }

    // A loaded rig pays for every turn, and heavily for doubling back.
    private static float TurnCost(Cand s, Vector3 heading)
    {
        Vector3 d = s.E.Pts.Count > 2 ? EdgeDir(s.E, s.Along > EdgeLength(s.E) * 0.5f) : EdgeDir(s.E, true);
        return (1f - Vector3.Dot(d, heading)) * 350f * TurnScale;
    }

    private static float BendCost(Vector3 a, Vector3 b)
    {
        float ang = Vector3.Angle(a, b);
        return ang < 30f ? 0f : ((ang - 30f) * 3f + (ang > 100f ? 300f : 0f)) * (_trailers > 0 ? 1f : 0.75f);
    }

    private static Vector3 UpOf(NavGraph.Node n, Vector3 fallback)
    {
        Vector3 u = n.Waypoint.WorldUp;
        return u.sqrMagnitude > 0.1f ? u.normalized : fallback;
    }

    private static void AppendRange(NavPath dst, NavPath src, float a, float b)
    {
        if (src.Points.Count == 0 || b <= a) return;
        int seg = -1;
        if (src.Segs.Count > 0)
        {
            var s = src.Segs[0];
            seg = dst.Segs.Count;
            var copy = new PathSeg { Road = s.Road, Dir = s.Dir, Start = dst.Length, Lanes = s.Lanes, LeftEdge = s.LeftEdge, RightEdge = s.RightEdge };
            copy.LaneShifts.AddRange(s.LaneShifts);
            dst.Segs.Add(copy);
        }
        var p0 = src.At(a);
        dst.Add(p0.Pos, p0.Up, p0.Speed, p0.Road, seg);
        foreach (var p in src.Points)
            if (p.Dist > a && p.Dist < b) dst.Add(p.Pos, p.Up, p.Speed, p.Road, seg);
        var p1 = src.At(b);
        dst.Add(p1.Pos, p1.Up, p1.Speed, p1.Road, seg);
        if (seg >= 0) dst.Segs[seg].End = dst.Length;
    }

    private static void AppendLink(NavPath path, NavGraph.Link l, Vector3 up)
    {
        float cap = l.Speed == NavSpeed.Slow ? 18f : 0f;
        var road = l.Road;
        if (road == null)
        {
            Vector3 a = l.SrcNode.Waypoint.WorldPosition, b = l.DestNode.Waypoint.WorldPosition;
            Vector3 u = UpOf(l.DestNode, up);
            // NPC trucks keep 20-45 m right on two-way free links.
            if (l.Bidirectional && l.DestNode.Waypoint.Type == Waypoint.WaypointType.Regular)
            {
                Vector3 ld = (b - a).normalized;
                Vector3 right = Vector3.Cross(u, ld).normalized * 30f;
                float len2 = Vector3.Distance(a, b);
                if (len2 > 200f)
                {
                    // Hold the offset through the junction; the shaper rounds the joins.
                    if (path.Points.Count == 0) path.Add(a + right, u, cap);
                    else path.AddLine(a + ld * 60f + right, u, cap);
                    path.AddLine(b - ld * 60f + right, u, cap);
                    return;
                }
            }
            if (path.Points.Count == 0) path.Add(a, u, cap);
            path.AddLine(b, u, cap);
            return;
        }
        float dir = l.RoadDir < 0 ? -1f : 1f;
        float len = road.GetSplineLength();
        var style = road.RoadStyle;
        float offset = style != null ? style.GetLaneOffset(0) : 0f;
        // Lane 0 runs along the edge of the road. Keep to the middle of our side.
        if (style != null && style.LanesPerDirection > 1)
        {
            float mid = 0f;
            for (int i = 0; i < style.LanesPerDirection; i++) mid += style.GetLaneOffset(i);
            offset = mid / style.LanesPerDirection;
        }
        int seg = path.Segs.Count;
        var ps = new PathSeg { Road = road, Dir = dir, Start = path.Length };
        if (style != null)
        {
            ps.Lanes = Mathf.Max(1, style.LanesPerDirection);
            for (int i = 0; i < ps.Lanes; i++) ps.LaneShifts.Add(style.GetLaneOffset(i) - offset);
            // Keep the rig a little inside the edges of its side of the road.
            float half = style.LaneWidth * ps.Lanes * 0.5f, mid = style.GetCarriagewayCenterWidth() - offset;
            ps.LeftEdge = mid - half + 10f; ps.RightEdge = mid + half - 10f;
        }
        path.Segs.Add(ps);
        int n = Mathf.Clamp(Mathf.CeilToInt(len / 20f), 2, 400);
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n;
            road.EvaluateSpline(dir < 0 ? 1f - t : t, out Vector3 pos, out _, out Vector3 u, out Vector3 right);
            pos += right.normalized * dir * offset;
            if (i == 0 && path.Points.Count > 0 && Vector3.Distance(path.Points[path.Points.Count - 1].Pos, pos) > 30f) path.AddLine(pos, u, cap);
            path.Add(pos, u.sqrMagnitude > 0.1f ? u.normalized : up, cap, true, seg);
        }
        ps.End = path.Length;
    }

    // Adds an off-road leg, bending around static geometry when the straight line is blocked.
    public static void AddClear(NavPath path, Vector3 goal, Vector3 up, float speed)
    {
        Vector3 from = path.Points[path.Points.Count - 1].Pos;
        if (Vector3.Distance(from, goal) > 60f && !Clear(from, goal, Rad))
        {
            if (Bend(from, goal, up, 320f, out Vector3 w)) path.AddLine(w, up, speed);
            else
            {
                // Too big to pass with a single bend.
                var around = _detours-- > 0 ? Detour.Find(from, goal, up, Rad) : null;
                if (around != null) foreach (var p in around) path.AddLine(p, up, speed);
                else path.Blocked = true;
            }
        }
        path.AddLine(goal, up, speed);
    }

    private static bool Bend(Vector3 from, Vector3 goal, Vector3 up, float max, out Vector3 w)
    {
        float rad = Rad;
        Vector3 dir = (goal - from).normalized;
        Vector3 side = Vector3.Cross(up, dir).normalized;
        if (side.sqrMagnitude < 0.1f) side = Vector3.Cross(Vector3.right, dir).normalized;
        Vector3 lift = Vector3.Cross(dir, side).normalized;
        Vector3 mid = (from + goal) * 0.5f;
        Vector3[] dirs = { lift, side, -side, -lift, (lift + side).normalized, (lift - side).normalized };
        foreach (float r in new[] { 60f, 120f, 200f, 320f })
        {
            if (r > max) break;
            foreach (var d in dirs)
            {
                w = mid + d * r;
                if (Clear(from, w, rad) && Clear(w, goal, rad)) return true;
            }
        }
        w = default;
        return false;
    }

    // Moving traffic is handled while driving, so route planning looks past it.
    public static bool IsTraffic(Rigidbody rb)
    {
        if (rb == null || rb.isKinematic) return false;
        var root = rb.transform.root;
        return root.GetComponent<AIVehicleBase>() != null || root.name.StartsWith("NPC", StringComparison.Ordinal);
    }

    public static bool Clear(Vector3 fromWorld, Vector3 toWorld, float radius = 8f)
    {
        Vector3 a = GameAccess.ToScene(fromWorld), b = GameAccess.ToScene(toWorld);
        Vector3 d = b - a;
        float len = d.magnitude;
        if (len < 40f) return true;
        d /= len;
        try
        {
            var hits = Physics.SphereCastAll(a + d * 20f, radius, d, len - 35f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                var c = hits[i].collider;
                if (c == null || IsOwn(c) || Ignorable(c, hits[i].distance)) continue;
                var rb = c.attachedRigidbody;
                if (rb != null && !rb.isKinematic && (rb.mass < 2000f || IsTraffic(rb))) continue;
                return false;
            }
        }
        catch (Exception ex) { Log.Error("Clearance check", ex); }
        return true;
    }

    // Overlaps at the start of a cast and colliders the truck never touches are not obstacles.
    public static bool Ignorable(Collider c, float dist)
    {
        if (dist <= 0.01f) return true;
        int layer = TruckLayer;
        if (layer >= 0 && Physics.GetIgnoreLayerCollision(layer, c.gameObject.layer)) return true;
        return false;
    }

    private static int _truckLayer = -2;
    public static int TruckLayer
    {
        get
        {
            if (_truckLayer != -2) return _truckLayer;
            _truckLayer = -1;
            var truck = GameAccess.Truck;
            if (truck == null) { _truckLayer = -2; return -1; }
            float best = 0f;
            foreach (var c in truck.GetComponentsInChildren<Collider>())
            {
                if (c == null || c.isTrigger || c.attachedRigidbody == null || c.attachedRigidbody.Pointer != truck.physics.RigidBody.Pointer) continue;
                float s = c.bounds.size.sqrMagnitude;
                if (s > best) { best = s; _truckLayer = c.gameObject.layer; }
            }
            return _truckLayer;
        }
    }

    public static bool IsOwn(Collider c)
    {
        var truck = GameAccess.Truck;
        if (truck == null) return false;
        var rb = c.attachedRigidbody;
        if (rb == null) return c.transform.IsChildOf(truck.transform);
        if (rb.Pointer == truck.physics.RigidBody.Pointer) return true;
        if (rb.transform.IsChildOf(truck.transform)) return true;
        for (int i = 0; i < truck.HitchedTrailersCount; i++)
        {
            var t = truck.GetHitchedContainer(i);
            if (t != null && t.rb != null && t.rb.Pointer == rb.Pointer) return true;
        }
        return false;
    }
}

// Optional per-bay corrections: "sector/bay = x,y,z,flip" in the bay's local frame.
internal static class BayOverrides
{
    public struct Entry { public Vector3 Offset; public bool Flip; }
    private static Dictionary<string, Entry> _map;

    public static Entry Get(string id)
    {
        if (_map == null) Load();
        return _map.TryGetValue(GameAccess.CurrentSectorId() + "/" + id, out var e) ? e : default;
    }

    public static void Load()
    {
        _map = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        try
        {
            string file = Path.Combine(MelonEnvironment.UserDataDirectory, "TripCruseControl.bays.txt");
            if (!File.Exists(file))
            {
                File.WriteAllText(file, "# Approach corrections for bays that keep failing.\n# sector/bayId = x,y,z,flip   (metres in the bay's local frame, flip=1 reverses the entry direction)\n# ExampleSector/A1 = 0,0,0,1\n");
                return;
            }
            foreach (var raw in File.ReadAllLines(file))
            {
                var line = raw.Trim();
                int eq = line.IndexOf('=');
                if (line.StartsWith("#") || eq < 0) continue;
                var p = line.Substring(eq + 1).Split(',');
                float F(int i) => i < p.Length && float.TryParse(p[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : 0f;
                _map[line.Substring(0, eq).Trim()] = new Entry { Offset = new Vector3(F(0), F(1), F(2)), Flip = F(3) > 0.5f };
            }
        }
        catch (Exception ex) { Log.Error("Bay overrides", ex); }
    }
}
