using System.Collections.Generic;
using Il2Cpp;
using UnityEngine;

namespace TripCruseControl;

// Turns a raw route into one a loaded rig can follow: wide arcs out of the
// current heading and into the arrival heading, and rounded corners between.
internal static class PathShaper
{
    private const float Step = 20f;
    private static float Wide = 13f;

    public static float Radius(int trailers) => trailers == 0 ? 100f : 110f + 25f * Mathf.Min(trailers - 1, 3);

    public static NavPath Shape(Vector3 from, Vector3 heading, Vector3 goal, Vector3 up, NavGraph.Node fixedEnd, float approachSpeed, Vector3 arriveDir, int trailers)
    {
        heading.Normalize();
        float R = Radius(trailers);
        bool empty = trailers == 0;
        Wide = empty ? 10f : 13f;
        // An empty truck can turn on the spot, so it skips long loops.
        float slack = empty ? 0.6f : 1f;
        bool aimed = arriveDir.sqrMagnitude > 0.5f;
        if (aimed) arriveDir.Normalize();

        // Finish with a straight run along the arrival heading.
        Vector3 entry = goal;
        float runIn = 0f;
        if (aimed && fixedEnd == null)
        {
            foreach (float len in new[] { 60f + 40f * trailers, 60f })
            {
                Vector3 e = goal - arriveDir * len;
                if (PathBuilder.Clear(e, goal, 10f)) { entry = e; runIn = len; break; }
            }
            if (runIn == 0f) aimed = false;
        }

        float direct = Vector3.Distance(from, entry);
        List<Vector3> head = null, tail = null;
        NavPath mid = null;

        // A slow empty truck facing away turns on the spot before setting off.
        if (empty && Pilot.Speed < 15f && direct > 1f && Vector3.Angle(heading, entry - from) > 100f)
        {
            Vector3 toward = (entry - from).normalized;
            heading = Vector3.Slerp(heading, toward, 0.75f).normalized;
            if (Vector3.Angle(heading, toward) > 60f) heading = toward;
        }

        // Close targets are reached with one continuous arc.
        Vector3 endDir = aimed ? arriveDir : (entry - from).normalized;
        if (direct < 650f && fixedEnd == null && !(empty && direct < 120f)) mid = Whole(from, heading, entry, endDir, up, R, direct + 8f * R * slack, aimed);

        if (mid == null)
        {
            PathBuilder.ArriveDir = aimed ? arriveDir : Vector3.zero;
            mid = PathBuilder.BuildRaw(from, heading, entry, up, fixedEnd, approachSpeed);
            PathBuilder.ArriveDir = Vector3.zero;
            if (mid.Points.Count < 2) return mid;
            // A long way round on the traffic routes is worse than one open arc.
            if (fixedEnd == null && direct >= 650f && direct < 1800f && mid.Length > direct * 1.6f + 300f)
            {
                var alt = Whole(from, heading, entry, endDir, up, R, mid.Length, aimed);
                if (alt != null) mid = alt;
            }
        }

        if (!mid.Shaped)
        {
            // Leave along the current heading.
            if (Vector3.Angle(heading, mid.DirOver(80f, 120f)) > 12f)
            {
                foreach (float d in new[] { R * 2.2f, R * 3.2f, R * 4.5f, R * 1.5f })
                {
                    if (d > mid.Length - 40f) continue;
                    var arc = ClearArc(from, heading, mid.At(d).Pos, mid.DirOver(d, 60f), up, R, d + 6.5f * R * (empty ? 0.8f : 1f));
                    if (arc == null) continue;
                    head = arc;
                    mid = Slice(mid, d, mid.Length);
                    break;
                }
            }

            // Arrive along the requested heading.
            if (aimed && runIn > 0f && Vector3.Angle(arriveDir, mid.DirOver(mid.Length - 60f, 100f)) > 20f)
            {
                foreach (float d in new[] { R * 3f, R * 4.5f, R * 6f, R * 2.2f, R * 1.5f })
                {
                    float at = mid.Length - d;
                    if (at < 40f) continue;
                    var arc = ClearArc(mid.At(at).Pos, mid.DirOver(at, 60f), entry, arriveDir, up, R, d + (d > R * 5f ? 6.5f : 4f) * R * slack);
                    if (arc == null) continue;
                    tail = arc;
                    mid = Slice(mid, 0f, at);
                    break;
                }
            }
        }

        var joined = new NavPath { UsedGraph = mid.UsedGraph, Blocked = mid.Blocked };
        joined.Segs.AddRange(mid.Segs);
        if (head != null) foreach (var p in head) joined.Add(p, up);
        foreach (var p in mid.Points) joined.Add(p.Pos, p.Up, p.Speed, p.Road, p.Seg);
        if (tail != null) foreach (var p in tail) joined.Add(p, up);
        if (runIn > 0f) joined.AddLine(goal, up);
        if (joined.Points.Count < 2) return joined;

        var pts = Resample(joined);
        // The approach limit only matters for the last stretch.
        if (approachSpeed > 0f)
            for (int i = 0; i < pts.Count; i++)
            {
                var p = pts[i];
                bool last = joined.Length - p.Dist < 250f;
                if (p.Speed == approachSpeed && approachSpeed != 18f && !last && !p.Road) p.Speed = 0f;
                pts[i] = p;
            }
        if (head == null && !mid.Shaped) Straighten(pts, 0, true);
        if (tail == null && !mid.Shaped && runIn == 0f && fixedEnd == null) Straighten(pts, pts.Count - 1, false);
        Round(pts, trailers, !mid.Shaped);
        if (approachSpeed > 0f)
            for (int i = Mathf.Max(0, pts.Count - 12); i < pts.Count; i++)
                if (pts[i].Speed <= 0f) { var p = pts[i]; p.Speed = approachSpeed; pts[i] = p; }
        SmoothUp(pts);

        var outp = new NavPath { UsedGraph = joined.UsedGraph, Blocked = joined.Blocked };
        outp.Segs.AddRange(joined.Segs);
        foreach (var p in pts) outp.Add(p.Pos, p.Up, p.Speed, p.Road, p.Seg);
        return outp;
    }

    private static NavPath Slice(NavPath src, float a, float b)
    {
        var dst = new NavPath { UsedGraph = src.UsedGraph, Blocked = src.Blocked };
        dst.Segs.AddRange(src.Segs);
        var p0 = src.At(a); dst.Add(p0.Pos, p0.Up, p0.Speed, p0.Road, p0.Seg);
        foreach (var p in src.Points) if (p.Dist > a && p.Dist < b) dst.Add(p.Pos, p.Up, p.Speed, p.Road, p.Seg);
        var p1 = src.At(b); dst.Add(p1.Pos, p1.Up, p1.Speed, p1.Road, p1.Seg);
        return dst;
    }

    private static List<PathPoint> Resample(NavPath src)
    {
        int n = Mathf.Max(2, Mathf.CeilToInt(src.Length / Step));
        var pts = new List<PathPoint>(n + 1);
        for (int i = 0; i <= n; i++) pts.Add(src.At(src.Length * i / n));
        return pts;
    }

    // Cuts across a kink near either end when the shortcut is clear.
    private static void Straighten(List<PathPoint> pts, int anchor, bool forward)
    {
        int n = pts.Count, dir = forward ? 1 : -1;
        int reach = Mathf.Min(n - 1, 40);
        for (int k = reach; k >= 6; k -= 3)
        {
            int j = anchor + dir * k;
            Vector3 a = pts[anchor].Pos, b = pts[j].Pos;
            float chord = Vector3.Distance(a, b);
            if (chord > k * Step * 0.97f) continue;   // already straight
            bool road = false;
            for (int i = 1; i < k; i++) if (pts[anchor + dir * i].Road) { road = true; break; }
            if (road) continue;
            if (!PathBuilder.Clear(a, b, Wide + 7f)) continue;
            for (int i = 1; i < k; i++)
            {
                var p = pts[anchor + dir * i];
                p.Pos = Vector3.Lerp(a, b, i / (float)k);
                pts[anchor + dir * i] = p;
            }
            return;
        }
    }

    // Replaces each corner with the widest curve that fits in open space.
    private static void Round(List<PathPoint> pts, int trailers, bool corners0 = true)
    {
        int n = pts.Count;
        if (n < 8) return;
        var ang = new float[n];
        for (int i = 4; i < n - 4; i++) ang[i] = Vector3.Angle(pts[i].Pos - pts[i - 4].Pos, pts[i + 4].Pos - pts[i].Pos);

        var corners = new List<int>();
        for (int i = 4; i < n - 4; i++)
        {
            if (ang[i] < 12f) continue;
            int peak = i;
            while (i < n - 4 && ang[i] >= 12f) { if (ang[i] > ang[peak]) peak = i; i++; }
            corners.Add(peak);
        }

        int reach = Mathf.RoundToInt((trailers == 0 ? 280f : 260f + 40f * Mathf.Min(trailers - 1, 2)) / Step);
        int floor = 1;
        for (int c = 0; corners0 && c < corners.Count; c++)
        {
            int k = corners[c];
            int ceil = c + 1 < corners.Count ? (k + corners[c + 1]) / 2 : n - 2;
            int w = Mathf.Min(reach, Mathf.Min(k - floor, ceil - k));
            for (; w >= 3; w = w * 2 / 3)
            {
                if (!Open(pts, k - w, k + w)) continue;
                var curve = Curve(pts[k - w].Pos, pts[k].Pos, pts[k + w].Pos, 2 * w);
                if (!ClearAlong(curve, Wide)) continue;
                for (int i = 0; i <= 2 * w; i++) { var p = pts[k - w + i]; p.Pos = curve[i]; pts[k - w + i] = p; }
                floor = k + w;
                break;
            }
            floor = Mathf.Max(floor, k);
        }

        // Light pass to take the edges off what is left.
        var cur = new Vector3[n];
        for (int it = 0; it < 6; it++)
        {
            for (int i = 1; i < n - 1; i++) cur[i] = Vector3.Lerp(pts[i].Pos, (pts[i - 1].Pos + pts[i + 1].Pos) * 0.5f, 0.5f);
            for (int i = 1; i < n - 1; i++) { var p = pts[i]; p.Pos = cur[i]; pts[i] = p; }
        }
    }

    private static bool Open(List<PathPoint> pts, int a, int b)
    {
        int road = 0;
        for (int i = a; i <= b; i++) { if (pts[i].Road) road++; if (pts[i].Speed > 0f && b - a > 20) return false; }
        if (road > 0 && (road > (b - a) * 0.6f || b - a > 16)) return false;
        return true;
    }

    private static List<Vector3> Curve(Vector3 a, Vector3 c, Vector3 b, int n)
    {
        var l = new List<Vector3>(n + 1);
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n, u = 1f - t;
            l.Add(a * (u * u) + c * (2f * u * t) + b * (t * t));
        }
        return l;
    }

    private static void SmoothUp(List<PathPoint> pts)
    {
        for (int i = 1; i < pts.Count; i++)
        {
            var p = pts[i];
            Vector3 prev = pts[i - 1].Up;
            if (p.Up.sqrMagnitude < 0.1f) p.Up = prev;
            else if (prev.sqrMagnitude > 0.1f) p.Up = Vector3.RotateTowards(prev, p.Up, 4f * Mathf.Deg2Rad, 0f);
            pts[i] = p;
        }
    }

    private static NavPath Whole(Vector3 from, Vector3 heading, Vector3 entry, Vector3 endDir, Vector3 up, float R, float maxLen, bool aimed)
    {
        var arc = ClearArc(from, heading, entry, endDir, up, R, maxLen);
        if (arc == null && aimed)
        {
            // Swing out to a point off to one side when every direct arc is blocked.
            Vector3 side = Vector3.Cross(up, endDir).normalized;
            if (side.sqrMagnitude < 0.1f) side = Vector3.Cross(Vector3.right, endDir).normalized;
            Vector3 lift = Vector3.Cross(endDir, side).normalized;
            float best = maxLen + 3f * R;
            foreach (var o in new[] { side, -side, (side + lift * 0.5f).normalized, (-side + lift * 0.5f).normalized, (side - lift * 0.5f).normalized, (-side - lift * 0.5f).normalized })
                foreach (float k in new[] { 2.5f, 4f })
                {
                    Vector3 w = entry + o * (R * k) - endDir * (R * 1.5f);
                    Vector3 wd = (entry - w - o * (R * 0.5f)).normalized;
                    var a1 = ClearArc(from, heading, w, wd, up, R, best);
                    if (a1 == null) continue;
                    var a2 = ClearArc(w, wd, entry, endDir, up, R, best - Length(a1));
                    if (a2 == null) continue;
                    a1.AddRange(a2.GetRange(1, a2.Count - 1));
                    best = Length(a1); arc = a1;
                    break;
                }
        }
        if (arc == null) return null;
        var p = new NavPath { Shaped = true };
        foreach (var q in arc) p.Add(q, up);
        return p;
    }

    // Shortest arc that misses everything, trying other turn directions, radii, and planes.
    public static List<Vector3> ClearArc(Vector3 a, Vector3 da, Vector3 b, Vector3 db, Vector3 up, float R, float maxLen)
    {
        Vector3 ab = b - a;
        Vector3 level = up.sqrMagnitude > 0.1f ? up.normalized : Vector3.up;
        Vector3 nrm = Vector3.Cross(da, ab.normalized) + Vector3.Cross(ab.normalized, db) + Vector3.Cross(da, db) * 0.5f;
        if (nrm.magnitude < 0.15f) nrm = level;
        nrm.Normalize();
        if (Vector3.Dot(nrm, level) < 0f) nrm = -nrm;
        // Keep turns mostly level; a rig handles a flat turn far better than a loop.
        bool flat = Mathf.Abs(Vector3.Dot(level, da)) < 0.7f && Mathf.Abs(Vector3.Dot(level, db)) < 0.7f;
        if (flat && Mathf.Abs(Vector3.Dot(ab, level)) < Mathf.Max(ab.magnitude, 2f * R) * 0.6f) nrm = Vector3.Slerp(level, nrm, 0.35f).normalized;
        if (Mathf.Abs(Vector3.Dot(nrm, da)) > 0.8f) nrm = Vector3.Cross(da, Vector3.right).sqrMagnitude > 0.1f ? Vector3.Cross(da, Vector3.right).normalized : Vector3.up;

        var cands = new List<(float cost, List<Vector3> arc)>();
        void Gather(Vector3 n, float r, float penalty)
        {
            foreach (var c in Arcs(a, da, b, db, n, r))
                if (c.len <= maxLen) cands.Add((c.len + penalty, c.arc));
        }
        List<Vector3> First()
        {
            cands.Sort((x, y) => x.cost.CompareTo(y.cost));
            foreach (var c in cands) if (ClearAlong(c.arc, Wide < 12f ? 9f : 10f)) return c.arc;
            cands.Clear();
            return null;
        }

        Gather(nrm, R, 0f);
        var hit = First();
        if (hit != null) return hit;

        Gather(nrm, R * 0.8f, 150f);
        Gather(nrm, R * 1.4f, 50f);
        Vector3 axis = ab.sqrMagnitude > 1f ? ab.normalized : da;
        foreach (float tilt in new[] { 30f, -30f, 60f, -60f })
        {
            Vector3 n = Quaternion.AngleAxis(tilt, axis) * nrm;
            if (Mathf.Abs(Vector3.Dot(n, da)) > 0.75f || Mathf.Abs(Vector3.Dot(n, db)) > 0.75f) continue;
            Gather(n, R, 100f + Mathf.Abs(tilt) * 5f);
        }
        return First();
    }

    // Every turn-straight-turn curve between two poses, laid in the plane with normal nrm.
    private static List<(float len, List<Vector3> arc)> Arcs(Vector3 a, Vector3 da, Vector3 b, Vector3 db, Vector3 nrm, float R)
    {
        var all = new List<(float, List<Vector3>)>();
        Vector3 ab = b - a;
        Vector3 x = Vector3.ProjectOnPlane(da, nrm).normalized;
        Vector3 y = Vector3.Cross(nrm, x);
        Vector2 q = new Vector2(Vector3.Dot(ab, x), Vector3.Dot(ab, y));
        float h = Vector3.Dot(ab, nrm);
        Vector2 dbp = new Vector2(Vector3.Dot(db, x), Vector3.Dot(db, y));
        float th1 = dbp.sqrMagnitude > 0.01f ? Mathf.Atan2(dbp.y, dbp.x) : 0f;

        foreach (int s0 in new[] { 1, -1 })
            foreach (int s1 in new[] { 1, -1 })
            {
                Vector2 c0 = new Vector2(0f, s0 * R);
                Vector2 c1 = q + new Vector2(-Mathf.Sin(th1), Mathf.Cos(th1)) * (s1 * R);
                Vector2 dc = c1 - c0; float D = dc.magnitude;
                float phi = Mathf.Atan2(dc.y, dc.x), tan, straight;
                if (s0 == s1) { tan = phi; straight = D; }
                else
                {
                    if (D < 2f * R) continue;
                    tan = phi + s0 * Mathf.Asin(2f * R / D);
                    straight = Mathf.Sqrt(D * D - 4f * R * R);
                }
                float t = Mod2Pi(s0 * tan), u = Mod2Pi(s1 * (th1 - tan));
                float len = (t + u) * R + straight;
                if (len < 1f || Mathf.Abs(h) > Mathf.Max(40f, len * 0.7f)) continue;
                var res = new List<Vector3>();
                int n = Mathf.Max(2, Mathf.CeilToInt(len / Step));
                for (int i = 0; i <= n; i++)
                {
                    float s = len * i / n;
                    Vector2 p = Vector2.zero; float th = 0f;
                    Walk(ref p, ref th, Mathf.Min(s, t * R), s0, R);
                    Walk(ref p, ref th, Mathf.Clamp(s - t * R, 0f, straight), 0, R);
                    Walk(ref p, ref th, Mathf.Max(0f, s - t * R - straight), s1, R);
                    float f = Mathf.SmoothStep(0f, 1f, i / (float)n);
                    res.Add(a + x * p.x + y * p.y + nrm * (h * f));
                }
                res[res.Count - 1] = b;
                all.Add((len, res));
            }
        return all;
    }

    private static void Walk(ref Vector2 p, ref float th, float len, int turn, float R)
    {
        if (len <= 0f) return;
        if (turn == 0) { p += new Vector2(Mathf.Cos(th), Mathf.Sin(th)) * len; return; }
        Vector2 c = p + new Vector2(-Mathf.Sin(th), Mathf.Cos(th)) * (turn * R);
        th += turn * len / R;
        p = c - new Vector2(-Mathf.Sin(th), Mathf.Cos(th)) * (turn * R);
    }

    private static float Mod2Pi(float a)
    {
        a %= 2f * Mathf.PI;
        if (a < 0f) a += 2f * Mathf.PI;
        return a > 2f * Mathf.PI - 0.02f ? 0f : a;
    }

    private static float Length(List<Vector3> l)
    {
        float s = 0f;
        for (int i = 1; i < l.Count; i++) s += Vector3.Distance(l[i - 1], l[i]);
        return s;
    }

    public static bool ClearAlong(List<Vector3> l, float radius)
    {
        for (int i = 0; i < l.Count - 1; i += 4)
        {
            Vector3 a = l[i], b = l[Mathf.Min(l.Count - 1, i + 4)];
            Vector3 d = b - a; float len = d.magnitude;
            if (len < 1f) continue;
            if (Maneuver.FreeRun(a, d / len, len, radius, null, true) < len) return false;
        }
        return true;
    }
}
