using System;
using System.Collections.Generic;
using Il2Cpp;
using UnityEngine;

namespace TripCruseControl;

// Posted speed limits, read from the speed cameras in the current sector.
// The game stores every limit in miles per hour.
internal static class SpeedLimits
{
    private sealed class Cam { public Vector3 Pos; public float Mph, Radius; }
    private struct OnRoute { public float Along, Mph, Radius; }

    private const float MphToMs = 0.44704f;
    public const float OpenRoadMph = 120f;      // pace in sectors without cameras
    private const float TypicalMph = 125f;      // guess for sectors not visited yet
    private const float Zone = 250f;            // how far before and after a camera its limit is held
    private const float Reach = 400f;           // how far off the route a camera still applies
    private const float PassReach = 1200f;      // passing boosts stay legal this close to a camera

    // Fastest pace the rig holds its line at while following limits.
    // A loaded rig starts to weave much above 52 m/s.
    public static float StableSolo = 70f, StableTow = 52f;

    private static readonly List<Cam> Cams = new List<Cam>();
    private static readonly List<OnRoute> Route = new List<OnRoute>();
    private static string _sector;
    private static float _scanned = -100f, _average;
    private static bool _enforced = true;
    private static NavPath _forPath;
    private static float _forLength;

    public static bool Follow => ModConfig.FollowSpeedLimit != null && ModConfig.FollowSpeedLimit.Value;
    public static float Percent => Mathf.Clamp(ModConfig.SpeedLimitPercent.Value, 50f, 100f) / 100f;
    public static int Count { get { Ensure(); return Cams.Count; } }

    public static void Invalidate() { _sector = null; _forPath = null; Cams.Clear(); Route.Clear(); }

    private static void Ensure()
    {
        float now = Time.realtimeSinceStartup;
        if (_sector != null && now - _scanned < (Cams.Count > 0 ? 30f : 10f)) return;
        Scan();
    }

    public static void Scan()
    {
        _scanned = Time.realtimeSinceStartup;
        _forPath = null;
        Cams.Clear(); _average = 0f;
        _sector = GameAccess.CurrentSectorId();
        try
        {
            var cfg = GameAccess.ActiveConfig;
            _enforced = cfg == null || cfg.SpeedCamerasEnabled;
            float sum = 0f; int sets = 0;
            foreach (var set in GameAccess.FindAll<SpeedTrapSet>())
            {
                if (set == null) continue;
                // With cameras switched off the game removes them, but their limit is still posted.
                float mph = set.m_speedLimit;
                if (mph < 20f || mph > 400f) continue;
                int before = Cams.Count;
                var traps = set.m_speedTraps;
                for (int i = 0; traps != null && i < traps.Length; i++)
                {
                    var t = traps[i];
                    if (t == null || !t.gameObject.activeInHierarchy) continue;
                    var c = new Cam { Pos = GameAccess.WorldOf(t), Mph = mph, Radius = 60f };
                    var z = t.m_detectionColliderObjectTransform;
                    var col = z != null ? z.GetComponentInChildren<Collider>() : null;
                    if (col != null)
                    {
                        GameAccess.ZoneBox(col, z, out var center, out _, out var half);
                        c.Pos = GameAccess.ToWorld(center);
                        c.Radius = Mathf.Clamp(Mathf.Max(half.x, Mathf.Max(half.y, half.z)), 20f, 300f);
                    }
                    else if (z != null) c.Pos = GameAccess.ToWorld(z.position);
                    Cams.Add(c);
                }
                if (Cams.Count == before)
                {
                    if (_enforced) continue;
                    Cams.Add(new Cam { Pos = GameAccess.WorldOf(set), Mph = mph, Radius = 60f });
                }
                sum += mph; sets++;
            }
            if (sets > 0) _average = sum / sets;
            if (_sector.Length > 0 && !GameAccess.Warping) Learning.Remember("limit:" + _sector, _average);
        }
        catch (Exception ex) { Log.Error("Speed limits", ex); }
    }

    private static float Stable(bool tow) => tow ? StableTow : StableSolo;

    // Cruise speed in m/s for a posted limit, or for open road when mph is 0.
    private static float Pace(float mph, bool tow)
    {
        float v = mph > 0f ? mph * Percent * MphToMs : OpenRoadMph * MphToMs;
        return Mathf.Min(Pilot.TopSpeed, Mathf.Min(Stable(tow), v));
    }

    // Typical cruise speed in a sector, used for arrival estimates.
    public static float Estimate(string sector, bool tow)
    {
        if (!Follow) return Pilot.FixedCruise;
        float mph;
        if (sector != null && sector == GameAccess.CurrentSectorId()) { Ensure(); mph = _average; }
        else if (sector == null || !Learning.Recall("limit:" + sector, out mph)) mph = Learning.AverageOf("limit:", TypicalMph);
        return Pace(mph, tow);
    }

    // ---------- Along a route ----------

    private static void Map(NavPath path)
    {
        Ensure();
        if (_forPath == path && _forLength == path.Length) return;
        _forPath = path; _forLength = path.Length;
        Route.Clear();
        foreach (var c in Cams)
        {
            float d = path.Project(c.Pos, 0f, 0f, float.MaxValue, out float off);
            if (off < Reach + c.Radius) Route.Add(new OnRoute { Along = d, Mph = c.Mph, Radius = c.Radius });
        }
        Route.Sort((a, b) => a.Along.CompareTo(b.Along));
    }

    // The limit that applies here: the nearest camera ahead on the route, else the
    // last one passed, else the nearest one in the sector. 0 when there is none.
    public static float Posted(NavPath path, float progress, Vector3 pos)
    {
        Ensure();
        if (Cams.Count == 0) return 0f;
        if (path == null || path.Points.Count < 2) return Nearest(pos);
        Map(path);
        if (Route.Count == 0) return Nearest(pos);
        float inside = 0f, ahead = 0f;
        foreach (var r in Route)
        {
            if (Mathf.Abs(r.Along - progress) < Zone + r.Radius) inside = inside <= 0f ? r.Mph : Mathf.Min(inside, r.Mph);
            if (ahead <= 0f && r.Along >= progress) ahead = r.Mph;
        }
        if (inside > 0f) return inside;
        return ahead > 0f ? ahead : Route[Route.Count - 1].Mph;
    }

    private static float Nearest(Vector3 pos)
    {
        float best = float.MaxValue, mph = 0f;
        foreach (var c in Cams)
        {
            float d = (c.Pos - pos).sqrMagnitude;
            if (d < best) { best = d; mph = c.Mph; }
        }
        return mph;
    }

    public static float Cruise(float mph, bool tow) => Follow ? Pace(mph, tow) : Pilot.FixedCruise;

    // Fastest speed allowed now so the truck is under the limit at every camera ahead.
    public static float Cap(NavPath path, float progress, Vector3 pos, float decel)
    {
        Ensure();
        if (Cams.Count == 0) return float.MaxValue;
        Map(path);
        float share = Follow ? Percent : 0.9f;
        float cap = float.MaxValue;
        foreach (var r in Route)
        {
            float zone = Zone + r.Radius;
            if (r.Along < progress - zone) continue;
            float v = r.Mph * share * MphToMs;
            float gap = Mathf.Max(0f, r.Along - zone - progress);
            cap = Mathf.Min(cap, Mathf.Sqrt(v * v + 2f * decel * 0.8f * gap));
        }
        // Cameras the truck passes while off its route.
        foreach (var c in Cams)
            if ((c.Pos - pos).sqrMagnitude < (Zone + c.Radius) * (Zone + c.Radius)) cap = Mathf.Min(cap, c.Mph * share * MphToMs);
        return cap;
    }

    // Ceiling for passing boosts near cameras.
    public static float PassCap(NavPath path, float progress)
    {
        Ensure();
        if (Cams.Count == 0) return float.MaxValue;
        Map(path);
        float share = Follow ? Percent : 0.9f, cap = float.MaxValue;
        foreach (var r in Route)
            if (r.Along > progress - Zone - r.Radius && r.Along < progress + PassReach) cap = Mathf.Min(cap, r.Mph * share * MphToMs);
        return cap;
    }

    // ---------- Display ----------

    public static bool Metric
    {
        get
        {
            try { var p = Preferences.instance; return p != null && (p.distanceUnits == DisplayDistanceUnits.KILOMETRES || p.distanceUnits == DisplayDistanceUnits.METRES); }
            catch { return false; }
        }
    }

    public static string Unit => Metric ? "km/h" : "mph";
    public static float Show(float ms) => Metric ? ms * 3.6f : ms / MphToMs;
    public static float ShowLimit(float mph) => Metric ? mph * 1.609344f : mph;

    public static string Distance(float metres)
    {
        float d = Metric ? metres / 1000f : metres / 1609.344f;
        return (d < 10f ? d.ToString("0.0") : d.ToString("0")) + (Metric ? " km" : " mi");
    }
}
