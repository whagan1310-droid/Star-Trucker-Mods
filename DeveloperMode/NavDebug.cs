using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Il2Cpp;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;

namespace DeveloperMode;

// World-space navigation overlay. Road and waypoint data live in "world" space,
// which FloatingOriginManager converts to the shifted scene space.
internal static class NavDebug
{
    public static bool ShowRoads;
    public static bool ShowLinks;
    public static bool ShowNpc;
    public static bool ShowObstacles;
    public static bool ShowHitboxes;
    public static bool ShowRoute;
    public static bool ShowTrail;
    public static bool ShowReadout;
    public static bool AllLayers;
    public static float Range = 1500f;

    public static bool Recording => _log != null;
    public static string Status = "";

    private sealed class CachedRoad { public List<Vector3> Points = new List<Vector3>(); public bool Large; }
    private sealed class CachedLink { public Vector3 A, B; public bool Both, Large; }

    private static readonly List<CachedRoad> Roads = new List<CachedRoad>();
    private static readonly List<CachedLink> Links = new List<CachedLink>();
    private static readonly List<Vector3> Trail = new List<Vector3>();
    private static readonly List<AIVehicleBase> Vehicles = new List<AIVehicleBase>();
    private static readonly List<Collider> TruckColliders = new List<Collider>();
    private static readonly List<Collider> ZoneColliders = new List<Collider>();
    private static IntPtr _graph;
    private static float _refresh;
    private static float _logTimer;
    private static StreamWriter _log;
    private static string _logPath;
    private static AIVehicleBase _nearest;
    private static string _lastError;
    private static Camera _cam;
    private static Vector3 _origin;
    private static Vector3 _camPos;
    private static int _drawn;

    private static bool Any => ShowRoads || ShowLinks || ShowNpc || ShowObstacles || ShowHitboxes || ShowRoute || ShowTrail || ShowReadout || Recording;

    public static void ClearTrail() => Trail.Clear();

    public static void Reset()
    {
        Roads.Clear();
        Links.Clear();
        Trail.Clear();
        Vehicles.Clear();
        TruckColliders.Clear();
        ZoneColliders.Clear();
        _graph = IntPtr.Zero;
        _nearest = null;
        _refresh = 0f;
    }

    public static bool TrafficOff
    {
        get { try { return TrafficManager.DisableNPCVehicles; } catch { return false; } }
    }

    public static void SetTrafficOff(bool off)
    {
        try
        {
            TrafficManager.DisableNPCVehicles = off;
            TrafficManager.ForceRefreshTraffic();
            Status = off ? "NPC traffic disabled." : "NPC traffic enabled.";
            _refresh = 0f;
        }
        catch (Exception ex) { Status = "Traffic switch failed: " + ex.Message; }
    }

    public static void ToggleRecording()
    {
        if (_log != null)
        {
            StopRecording();
            return;
        }
        try
        {
            string dir = Path.Combine(MelonEnvironment.UserDataDirectory, "NavDebug");
            Directory.CreateDirectory(dir);
            _logPath = Path.Combine(dir, "trip-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".csv");
            _log = new StreamWriter(_logPath, false, Encoding.UTF8);
            _log.WriteLine("time,who,x,y,z,speed,targetX,targetY,targetZ,offRoute,state,thrust,steerX,steerY,roll");
            Status = "Recording to " + _logPath;
        }
        catch (Exception ex) { Status = "Recording failed: " + ex.Message; _log = null; }
    }

    public static void StopRecording()
    {
        if (_log == null) return;
        try { _log.Dispose(); } catch { }
        _log = null;
        Status = "Saved " + _logPath;
    }

    public static void CheckDevUI()
    {
        try
        {
            var ui = UnityEngine.Object.FindObjectOfType<DevUI>();
            if (ui == null)
            {
                Status = "The game's built-in DevUI is not loaded in this build.";
                return;
            }
            ui.SetDevUIEnabled(true);
            Status = "Built-in DevUI enabled.";
        }
        catch (Exception ex) { Status = "DevUI check failed: " + ex.Message; }
    }

    public static void Tick(float dt)
    {
        if (!Any || !GameAccess.InSave) return;
        try
        {
            var truck = StarTruck.Get();
            if (truck == null) return;
            Vector3 world = FloatingOriginManager.ToWorldPosition(truck.transform.position);

            _refresh -= dt;
            if (_refresh <= 0f)
            {
                _refresh = 1f;
                Refresh(truck, world);
            }

            if (ShowTrail && (Trail.Count == 0 || (Trail[Trail.Count - 1] - world).sqrMagnitude > 64f))
            {
                Trail.Add(world);
                if (Trail.Count > 1500) Trail.RemoveAt(0);
            }

            if (_log != null)
            {
                _logTimer -= dt;
                if (_logTimer <= 0f && Time.deltaTime > 0f)
                {
                    _logTimer = 0.5f;
                    WriteLog(truck, world);
                }
            }
        }
        catch (Exception ex) { Report(ex); }
    }

    private static void Refresh(StarTruck truck, Vector3 world)
    {
        var nav = NavManager.IsInstanceCreated() ? NavManager.Instance : null;
        var graph = nav != null ? nav.NavGraph : null;
        IntPtr ptr = graph != null ? graph.Pointer : IntPtr.Zero;
        if (ptr != _graph)
        {
            Reset();
            _graph = ptr;
            if (graph != null) BuildCache(graph);
        }

        Vehicles.Clear();
        _nearest = null;
        float best = float.MaxValue;
        foreach (var v in GameAccess.FindAll<AIVehicleBase>())
        {
            if (v == null) continue;
            Vehicles.Add(v);
            float d = (v.WorldPosition - world).sqrMagnitude;
            if (v.NavLayer != NavLayer.LargeVehicle) d *= 4f;
            if (d < best) { best = d; _nearest = v; }
        }

        TruckColliders.Clear();
        ZoneColliders.Clear();
        if (ShowHitboxes)
        {
            AddColliders(truck.gameObject, TruckColliders, false, 12);
            for (int i = 0; i < truck.HitchedTrailersCount; i++)
            {
                var c = truck.GetHitchedContainer(i);
                if (c != null) AddColliders(c.gameObject, TruckColliders, false, 8);
            }
            foreach (var zone in GameAccess.FindAll<TriggerZoneFullyInside>())
            {
                if (zone == null || zone.coll == null) continue;
                if ((zone.transform.position - truck.transform.position).magnitude < Range)
                    ZoneColliders.Add(zone.coll);
            }
            foreach (var zone in GameAccess.FindAll<AmenityTriggerZone>())
            {
                if (zone == null || zone.m_collider == null) continue;
                if ((zone.transform.position - truck.transform.position).magnitude < Range)
                    ZoneColliders.Add(zone.m_collider);
            }
        }
    }

    private static void AddColliders(GameObject go, List<Collider> list, bool triggers, int max)
    {
        var found = new List<Collider>();
        foreach (var c in go.GetComponentsInChildren<Collider>())
            if (c != null && c.enabled && c.isTrigger == triggers) found.Add(c);
        found.Sort((a, b) => b.bounds.size.sqrMagnitude.CompareTo(a.bounds.size.sqrMagnitude));
        for (int i = 0; i < found.Count && i < max; i++) list.Add(found[i]);
    }

    private static void BuildCache(NavGraph graph)
    {
        foreach (var road in GameAccess.FindAll<Road>())
        {
            if (road == null) continue;
            float len = road.GetSplineLength();
            if (len <= 1f) continue;
            var r = new CachedRoad { Large = (road.GetLayerMask() & NavLayer.LargeVehicle) != 0 };
            int n = Mathf.Clamp(Mathf.CeilToInt(len / 40f), 2, 200);
            for (int i = 0; i <= n; i++) r.Points.Add(road.EvaluatePosOnly(i / (float)n));
            Roads.Add(r);
        }
        var links = graph.m_allLinks;
        for (int i = 0; links != null && i < links.Count; i++)
        {
            var l = links[i];
            if (l == null || l.SrcNode == null || l.DestNode == null || l.Road != null) continue;
            Links.Add(new CachedLink
            {
                A = l.SrcNode.Waypoint.WorldPosition,
                B = l.DestNode.Waypoint.WorldPosition,
                Both = l.Bidirectional,
                Large = (l.NavLayers & NavLayer.LargeVehicle) != 0
            });
        }
        Status = $"Cached {Roads.Count} roads and {Links.Count} links.";
    }

    private static void WriteLog(StarTruck truck, Vector3 world)
    {
        var p = truck.physics;
        var info = AppDomain.CurrentDomain.GetData("TripCruseControl.Telemetry") as float[];
        string state = AppDomain.CurrentDomain.GetData("TripCruseControl.State") as string ?? "manual";
        Vector3 target = info != null && info.Length >= 4 ? new Vector3(info[0], info[1], info[2]) : Vector3.zero;
        float off = info != null && info.Length >= 4 ? info[3] : 0f;
        Row("player", world, p.speed, target, off, state, p.thrust, p.steer.x, p.steer.y, p.rollAmount);
        if (_nearest != null)
        {
            var e = _nearest.Engine;
            Row("npc", _nearest.WorldPosition, e != null ? e.Velocity.magnitude : 0f, _nearest.m_targetPosRealWorldSpace, 0f,
                _nearest.m_state.ToString(), _nearest.m_targetSpeedPercent, 0f, 0f, 0f);
        }
        _log.Flush();
    }

    private static void Row(string who, Vector3 a, float speed, Vector3 t, float off, string state, float th, float sx, float sy, float roll)
    {
        _log.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0:0.00},{1},{2:0.0},{3:0.0},{4:0.0},{5:0.0},{6:0.0},{7:0.0},{8:0.0},{9:0.0},{10},{11:0.00},{12:0.00},{13:0.00},{14:0.00}",
            Time.time, who, a.x, a.y, a.z, speed, t.x, t.y, t.z, off, state.Replace(',', ';'), th, sx, sy, roll));
    }

    public static List<string> Readout()
    {
        var lines = new List<string>();
        try
        {
            lines.Add($"Roads {Roads.Count}  Links {Links.Count}  NPC vehicles {Vehicles.Count}");
            var v = _nearest;
            if (v == null) { lines.Add("No NPC vehicle nearby."); return lines; }
            var e = v.Engine;
            var truck = StarTruck.Get();
            float dist = truck != null ? Vector3.Distance(truck.transform.position, v.transform.position) : 0f;
            lines.Add($"Nearest NPC: {v.name} ({v.NavLayer}) {dist:0} m away");
            lines.Add($"State {v.m_state}  On road {v.IsOnRoad()}  Stuck {v.IsStuck}  Queue {(v.m_waypointQueue != null ? v.m_waypointQueue.Count : 0)}");
            if (e != null)
            {
                var cfg = e.EngineConfig;
                lines.Add($"Speed {e.m_currentForwardSpeed:0.0} / target {e.m_targetForwardSpeed:0.0} m/s ({v.m_targetSpeedPercent:P0})  Mode {e.EngineMode}");
                if (cfg != null) lines.Add($"Lane {cfg.PreferredLane}  Max speed {cfg.MaxForwardSpeed:0}  Keep-right {v.m_keepRightOffsetFromNavLink:0.0} m");
            }
            lines.Add($"Look-ahead {v.m_lookAheadDist:0} m  Target {Vector3.Distance(v.WorldPosition, v.m_targetPosRealWorldSpace):0} m ahead");
            lines.Add($"Avoidance {v.m_avoidanceVec.magnitude:0.00}  Brake scale {v.m_avoidanceBrakingSpeedScale:0.00}  Impatient {v.m_isImpatient}");
            var link = v.m_currentLink;
            if (link != null) lines.Add($"Link {(link.Road != null ? link.Road.name : "free")}  {link.Speed}  {link.Distance:0} m");
        }
        catch (Exception ex) { lines.Add("Readout error: " + ex.Message); }
        return lines;
    }

    public static void Draw()
    {
        if (!Any || !GameAccess.InSave) return;
        var ev = Event.current;
        if (ev == null || ev.type != EventType.Repaint) return;
        var saved = GUI.matrix;
        var savedColor = GUI.color;
        try
        {
            _cam = InteractRaycaster.MainCamera;
            if (_cam == null) _cam = Camera.main;
            if (_cam != null)
            {
                _camPos = _cam.transform.position;
                _origin = FloatingOriginManager.ToScenePosition(Vector3.zero);
                _drawn = 0;
                DrawWorld();
            }
            GUI.matrix = saved;
            GUI.color = savedColor;
            if (ShowReadout && !OverlayGui.Visible)
            {
                var lines = Readout();
                GUI.color = new Color(0f, 0f, 0f, 0.7f);
                GUI.DrawTexture(new Rect(10, 260, 520, lines.Count * 20 + 10), Texture2D.whiteTexture);
                GUI.color = Color.white;
                for (int i = 0; i < lines.Count; i++)
                    GUI.Label(new Rect(18, 265 + i * 20, 510, 22), lines[i]);
            }
        }
        catch (Exception ex) { Report(ex); }
        finally { GUI.matrix = saved; GUI.color = savedColor; }
    }

    private static void DrawWorld()
    {
        if (ShowRoads)
            foreach (var r in Roads)
            {
                if (!r.Large && !AllLayers) continue;
                var col = r.Large ? new Color(0.2f, 0.8f, 1f, 0.8f) : new Color(0.6f, 0.6f, 0.6f, 0.5f);
                for (int i = 1; i < r.Points.Count; i++) WLine(r.Points[i - 1], r.Points[i], col, 2f);
            }

        if (ShowLinks)
            foreach (var l in Links)
            {
                if (!l.Large && !AllLayers) continue;
                var col = l.Both ? new Color(1f, 0.9f, 0.2f, 0.8f) : new Color(1f, 0.5f, 0.1f, 0.9f);
                WLine(l.A, l.B, col, 2f);
                Vector3 dir = (l.B - l.A).normalized;
                Vector3 side = Vector3.Cross(dir, Vector3.up).normalized * 8f;
                Vector3 tip = Vector3.Lerp(l.A, l.B, 0.6f);
                WLine(tip, tip - dir * 16f + side, col, 2f);
                WLine(tip, tip - dir * 16f - side, col, 2f);
            }

        if (ShowTrail)
            for (int i = 1; i < Trail.Count; i++) WLine(Trail[i - 1], Trail[i], new Color(1f, 0.2f, 0.9f, 0.9f), 2f);

        if (ShowRoute && AppDomain.CurrentDomain.GetData("TripCruseControl.Route") is float[] route)
        {
            for (int i = 3; i + 2 < route.Length; i += 3)
                WLine(new Vector3(route[i - 3], route[i - 2], route[i - 1]), new Vector3(route[i], route[i + 1], route[i + 2]), Color.green, 4f);
            if (AppDomain.CurrentDomain.GetData("TripCruseControl.Telemetry") is float[] t && t.Length >= 3)
                Cross(new Vector3(t[0], t[1], t[2]) + _origin, 8f, Color.green);
        }

        if (ShowNpc)
            foreach (var v in Vehicles)
            {
                if (v == null) continue;
                Vector3 pos = v.transform.position;
                if ((pos - _camPos).magnitude > Range) continue;
                Vector3 target = v.m_targetPosRealWorldSpace + _origin;
                Line(pos, target, Color.red, 2f);
                Cross(target, 5f, Color.red);
                if (v.m_avoidanceVec.sqrMagnitude > 0.001f) Line(pos, pos + v.m_avoidanceVec.normalized * 30f, Color.yellow, 3f);
                Vector3 prev = target;
                var node = v.m_targetNode;
                if (node != null) { var n = node.Waypoint.WorldPosition + _origin; Line(prev, n, new Color(1f, 0.4f, 0.4f, 0.6f), 1.5f); prev = n; }
                var q = v.m_waypointQueue;
                if (q != null)
                {
                    var arr = q.ToArray();
                    for (int i = 0; i < arr.Length && i < 12; i++)
                    {
                        var n = arr[i].Waypoint.WorldPosition + _origin;
                        Line(prev, n, new Color(1f, 0.4f, 0.4f, 0.5f), 1.5f);
                        prev = n;
                    }
                }
            }

        if (ShowObstacles && NavManager.IsInstanceCreated())
        {
            var obs = NavManager.Instance.NavObstacles;
            var truck = StarTruck.Get();
            if (obs != null && truck != null)
            {
                var list = obs.GetNearbyObstacles(FloatingOriginManager.ToWorldPosition(truck.transform.position), Mathf.Min(Range, 800f), truck);
                for (int i = 0; list != null && i < list.Count && i < 60; i++)
                {
                    var o = list[i];
                    Cross(o.RealWorldPos + _origin, Mathf.Max(2f, o.Radius), new Color(1f, 0.3f, 0.1f, 0.8f));
                }
            }
        }

        if (ShowHitboxes)
        {
            foreach (var c in TruckColliders) if (c != null) Box(c, new Color(0.4f, 1f, 0.4f, 0.8f));
            foreach (var c in ZoneColliders) if (c != null) Box(c, new Color(1f, 1f, 1f, 0.8f));
        }
    }

    private static void Box(Collider c, Color col)
    {
        var box = c.TryCast<BoxCollider>();
        Vector3 center, ext;
        Transform t = null;
        if (box != null) { center = box.center; ext = box.size * 0.5f; t = box.transform; }
        else { var b = c.bounds; center = b.center; ext = b.extents; }
        var p = new Vector3[8];
        for (int i = 0; i < 8; i++)
        {
            var v = center + new Vector3((i & 1) == 0 ? -ext.x : ext.x, (i & 2) == 0 ? -ext.y : ext.y, (i & 4) == 0 ? -ext.z : ext.z);
            p[i] = t != null ? t.TransformPoint(v) : v;
        }
        for (int i = 0; i < 8; i++)
            for (int bit = 1; bit < 8; bit <<= 1)
                if ((i & bit) == 0) Line(p[i], p[i | bit], col, 1.5f);
    }

    private static void Cross(Vector3 c, float r, Color col)
    {
        Line(c - Vector3.right * r, c + Vector3.right * r, col, 2f);
        Line(c - Vector3.up * r, c + Vector3.up * r, col, 2f);
        Line(c - Vector3.forward * r, c + Vector3.forward * r, col, 2f);
    }

    private static void WLine(Vector3 a, Vector3 b, Color col, float w)
    {
        a += _origin; b += _origin;
        float r2 = Range * Range;
        if ((a - _camPos).sqrMagnitude > r2 && (b - _camPos).sqrMagnitude > r2) return;
        Line(a, b, col, w);
    }

    private static void Line(Vector3 a, Vector3 b, Color col, float w)
    {
        if (_drawn > 2500) return;
        Vector3 fwd = _cam.transform.forward;
        float da = Vector3.Dot(a - _camPos, fwd), db = Vector3.Dot(b - _camPos, fwd);
        const float near = 1f;
        if (da < near && db < near) return;
        if (da < near) a = Vector3.Lerp(a, b, (near - da) / (db - da));
        else if (db < near) b = Vector3.Lerp(b, a, (near - db) / (da - db));
        Vector3 sa = _cam.WorldToScreenPoint(a), sb = _cam.WorldToScreenPoint(b);
        var p1 = new Vector2(sa.x, Screen.height - sa.y);
        var p2 = new Vector2(sb.x, Screen.height - sb.y);
        Vector2 d = p2 - p1;
        float len = d.magnitude;
        if (len < 0.5f || float.IsNaN(len)) return;
        if ((p1.x < 0 && p2.x < 0) || (p1.y < 0 && p2.y < 0) || (p1.x > Screen.width && p2.x > Screen.width) || (p1.y > Screen.height && p2.y > Screen.height)) return;
        float c = d.x / len, s = d.y / len;
        var m = Matrix4x4.identity;
        m.m00 = c; m.m01 = -s; m.m03 = p1.x;
        m.m10 = s; m.m11 = c; m.m13 = p1.y;
        GUI.matrix = m;
        GUI.color = col;
        GUI.DrawTexture(new Rect(0f, -w * 0.5f, len, w), Texture2D.whiteTexture);
        _drawn++;
    }

    private static void Report(Exception ex)
    {
        string msg = ex.GetType().Name + ": " + ex.Message;
        Status = "Nav Debug error: " + msg;
        if (msg == _lastError) return;
        _lastError = msg;
        MelonLogger.Warning("Nav Debug: " + ex);
    }
}
