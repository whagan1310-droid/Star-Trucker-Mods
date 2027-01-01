using System;
using System.Collections.Generic;
using UnityEngine;

namespace TripCruseControl;

// Finds a way around buildings and other large structures when the straight line is blocked.
internal static class Detour
{
    private static int _mask;
    private static int _maskFor = -3;

    private static int Mask
    {
        get
        {
            int layer = PathBuilder.TruckLayer;
            if (layer == _maskFor) return _mask;
            _maskFor = layer; _mask = ~0;
            if (layer >= 0)
                for (int i = 0; i < 32; i++) if (Physics.GetIgnoreLayerCollision(layer, i)) _mask &= ~(1 << i);
            return _mask;
        }
    }

    private static bool Solid(Collider c)
    {
        if (c == null) return false;
        var rb = c.attachedRigidbody;
        if (rb == null) return true;
        if (PathBuilder.IsOwn(c)) return false;
        return rb.isKinematic || (rb.mass >= 2000f && !PathBuilder.IsTraffic(rb));
    }

    // Distance to the first solid object along a segment, or the segment length when clear.
    public static float Reach(Vector3 fromWorld, Vector3 toWorld, float radius)
    {
        Vector3 d = toWorld - fromWorld; float len = d.magnitude;
        if (len < 1f) return len;
        var hits = Physics.SphereCastAll(GameAccess.ToScene(fromWorld), radius, d / len, len, Mask, QueryTriggerInteraction.Ignore);
        float best = len;
        for (int i = 0; i < hits.Length; i++)
        {
            float h = hits[i].distance;
            if (h <= 0.01f || h >= best || !Solid(hits[i].collider)) continue;
            best = h;
        }
        return best;
    }

    public static bool Open(Vector3 a, Vector3 b, float radius)
    {
        float len = Vector3.Distance(a, b);
        return len < 1f || Reach(a, b, radius) >= len;
    }

    public static bool Free(Vector3 p, float radius)
    {
        var cols = Physics.OverlapSphere(GameAccess.ToScene(p), radius, Mask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < cols.Length; i++) if (Solid(cols[i])) return false;
        return true;
    }

    // True when something fixed and large sits across the segment.
    public static bool Wall(Vector3 a, Vector3 b, float radius, out float at)
    {
        Vector3 d = b - a; float len = d.magnitude;
        at = len;
        if (len < 1f) return false;
        var hits = Physics.SphereCastAll(GameAccess.ToScene(a), radius, d / len, len, Mask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            float h = hits[i].distance;
            if (h <= 0.01f || h >= at) continue;
            var c = hits[i].collider;
            if (c == null) continue;
            var rb = c.attachedRigidbody;
            if (rb != null && (!rb.isKinematic || PathBuilder.IsOwn(c))) continue;
            Vector3 s = c.bounds.size;
            if (Mathf.Max(s.x, Mathf.Max(s.y, s.z)) < 80f) continue;
            at = h;
        }
        return at < len;
    }

    // Waypoints between a and b that go around whatever blocks the line. Null when none is found.
    public static List<Vector3> Find(Vector3 a, Vector3 b, Vector3 up, float radius)
    {
        try
        {
            float len = Vector3.Distance(a, b);
            if (len < 40f || len > 4000f) return null;
            Vector3 dir = (b - a) / len;
            Vector3 side = Vector3.Cross(up, dir);
            if (side.sqrMagnitude < 0.01f) side = Vector3.Cross(Vector3.right, dir);
            side.Normalize();
            Vector3 lift = Vector3.Cross(dir, side).normalized;

            // Keep the ends a little off nearby geometry.
            Vector3 a0 = a + dir * 15f, b0 = b - dir * 12f;
            float hit = 15f + Reach(a0, b0, radius);
            float back = 12f + Reach(b0, a0, radius);
            float far = Mathf.Max(hit, len - back);

            var route = Bypass(a0, b0, dir, side, lift, hit - 15f, far - 15f, radius);
            if (route == null) route = Search(a, b, dir, side, lift, Mathf.Max(7f, radius - 3f));
            return route;
        }
        catch (Exception ex) { Log.Error("Detour", ex); return null; }
    }

    // One or two waypoints that step around the obstacle.
    private static List<Vector3> Bypass(Vector3 a, Vector3 b, Vector3 dir, Vector3 side, Vector3 lift, float near, float far, float radius)
    {
        float len = Vector3.Distance(a, b);
        var cands = new List<(float cost, Vector3[] pts)>();
        float mid = Mathf.Clamp((near + far) * 0.5f, 0f, len);
        float before = Mathf.Max(0f, near - 90f), after = Mathf.Min(len, far + 90f);
        for (int k = 0; k < 12; k++)
        {
            float ang = k * 30f * Mathf.Deg2Rad;
            Vector3 o = side * Mathf.Cos(ang) + lift * Mathf.Sin(ang);
            float tilt = Mathf.Abs(Mathf.Sin(ang)) * 80f;
            foreach (float r in new[] { 100f, 160f, 240f, 340f, 460f, 600f, 800f })
            {
                if (r > len * 1.5f + 200f) break;
                Vector3 w = a + dir * mid + o * r;
                cands.Add((Vector3.Distance(a, w) + Vector3.Distance(w, b) + tilt, new[] { w }));
                Vector3 w1 = a + dir * before + o * r, w2 = a + dir * after + o * r;
                cands.Add((Vector3.Distance(a, w1) + Vector3.Distance(w1, w2) + Vector3.Distance(w2, b) + tilt + 40f, new[] { w1, w2 }));
            }
        }
        cands.Sort((x, y) => x.cost.CompareTo(y.cost));
        int budget = 500;
        foreach (var c in cands)
        {
            if (budget <= 0) break;
            Vector3 prev = a; bool ok = true;
            foreach (var p in c.pts)
            {
                budget--;
                if (!Open(prev, p, radius)) { ok = false; break; }
                prev = p;
            }
            if (!ok) continue;
            budget--;
            if (Open(prev, b, radius)) return new List<Vector3>(c.pts);
        }
        return null;
    }

    private struct Cell : IEquatable<Cell>
    {
        public int X, Y, Z;
        public Cell(int x, int y, int z) { X = x; Y = y; Z = z; }
        public bool Equals(Cell o) => X == o.X && Y == o.Y && Z == o.Z;
        public override bool Equals(object o) => o is Cell c && Equals(c);
        public override int GetHashCode() => (X * 73856093) ^ (Y * 19349663) ^ (Z * 83492791);
    }

    private static readonly Cell[] Steps = BuildSteps();
    private static Cell[] BuildSteps()
    {
        var l = new List<Cell>();
        for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++)
        {
            int n = Math.Abs(x) + Math.Abs(y) + Math.Abs(z);
            if (n == 1 || n == 2) l.Add(new Cell(x, y, z));
        }
        return l.ToArray();
    }

    // Coarse grid search for tighter or more awkward surroundings.
    private static List<Vector3> Search(Vector3 a, Vector3 b, Vector3 dir, Vector3 side, Vector3 lift, float radius)
    {
        float len = Vector3.Distance(a, b);
        float step = Mathf.Clamp(len / 14f, 45f, 110f);
        int span = Mathf.CeilToInt(len / step);
        int wide = Mathf.Max(8, span), tall = Mathf.Max(6, span / 2);
        Vector3 P(Cell c) => a + dir * (c.X * step) + side * (c.Y * step) + lift * (c.Z * step);

        var start = new Cell(0, 0, 0);
        var from = new Dictionary<Cell, Cell>();
        var done = new HashSet<Cell>();
        var open = new PriorityQueue<(Cell c, Cell prev, float g), float>();
        open.Enqueue((start, start, 0f), len);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        int expanded = 0;

        while (open.Count > 0 && expanded < 400 && clock.ElapsedMilliseconds < 120)
        {
            var (c, prev, gc) = open.Dequeue();
            if (done.Contains(c)) continue;
            Vector3 p = P(c);
            // Steps are only checked when reached, which keeps the search cheap.
            if (!c.Equals(start) && !Open(P(prev), p, radius)) continue;
            done.Add(c); from[c] = prev; expanded++;

            float left = Vector3.Distance(p, b);
            if (!c.Equals(start) && (left < step * 4f || expanded % 6 == 0) && Open(p, b + (p - b).normalized * 10f, radius))
            {
                var cells = new List<Vector3> { b };
                for (var k = c; !k.Equals(start); k = from[k]) cells.Add(P(k));
                cells.Add(a);
                cells.Reverse();
                return Pull(cells, radius);
            }
            foreach (var s in Steps)
            {
                var n = new Cell(c.X + s.X, c.Y + s.Y, c.Z + s.Z);
                if (n.X < -6 || n.X > span + 6 || Math.Abs(n.Y) > wide || Math.Abs(n.Z) > tall || done.Contains(n)) continue;
                Vector3 q = P(n);
                float ng = gc + Vector3.Distance(p, q) * (s.Z != 0 ? 1.15f : 1f);
                open.Enqueue((n, c, ng), ng + Vector3.Distance(q, b) * 1.4f);
            }
        }
        return null;
    }

    // Drops waypoints that can be skipped in a straight line.
    private static List<Vector3> Pull(List<Vector3> pts, float radius)
    {
        var res = new List<Vector3>();
        int i = 0;
        while (i < pts.Count - 1)
        {
            int j = pts.Count - 1;
            while (j > i + 1 && !Open(pts[i], pts[j], radius)) j--;
            if (j < pts.Count - 1) res.Add(pts[j]);
            i = j;
        }
        return res;
    }
}
