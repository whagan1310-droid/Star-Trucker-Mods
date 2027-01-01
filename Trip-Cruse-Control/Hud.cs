using System;
using MelonLoader;
using UnityEngine;

namespace TripCruseControl;

internal static class Ui
{
    public static readonly Color Panel = new Color(0.07f, 0.05f, 0.03f, 0.95f);
    public static Color Edge = new Color(0.76f, 0.53f, 0.10f, 1f);
    public static Color Title = new Color(0.84f, 0.60f, 0.12f, 1f);
    public static readonly Color Text = new Color(0.93f, 0.90f, 0.84f, 1f);
    public static readonly Color Muted = new Color(0.70f, 0.65f, 0.57f, 1f);
    public static Color Warn = new Color(0.90f, 0.68f, 0.20f, 1f);
    public static readonly Color Bad = new Color(1f, 0.42f, 0.35f, 1f);
    public static readonly Color Good = new Color(0.55f, 0.88f, 0.5f, 1f);
    public static readonly Color Btn = new Color(0.22f, 0.17f, 0.12f, 1f);
    public static Color Sel = new Color(0.54f, 0.36f, 0.06f, 1f);
    private static string _scheme;
    private static float _schemeCheck;

    private static Matrix4x4 _m; private static int _fs, _bs; private static TextAnchor _al; private static bool _wrap;
    public static float W, H;
    public static bool Shadow;      // outline text drawn over the bare game view

    public static void FollowDash()
    {
        bool follow = ModConfig.HudFollowMonitorColours == null || ModConfig.HudFollowMonitorColours.Value;
        if (!follow)
        {
            if (_scheme == "gold") return;
            _scheme = "gold";
            Edge = new Color(0.76f, 0.53f, 0.10f, 1f);
            Title = new Color(0.84f, 0.60f, 0.12f, 1f);
            Warn = new Color(0.90f, 0.68f, 0.20f, 1f);
            Sel = new Color(0.54f, 0.36f, 0.06f, 1f);
            return;
        }
        if (_scheme == "gold") { _scheme = null; _schemeCheck = 0f; }
        if (Time.realtimeSinceStartup < _schemeCheck) return;
        _schemeCheck = Time.realtimeSinceStartup + 0.5f;
        if (!GameAccess.TryMonitorColors(out string id, out Color light, out Color tint, out Color warn)) return;
        if (id == _scheme) return;
        _scheme = id;
        Title = Opaque(light);
        Edge = Title;
        Sel = DarkEnough(tint) ? Opaque(tint) : Color.Lerp(Title, Color.black, 0.45f);
        Warn = Lum(warn) > 0.08f ? Opaque(warn) : Title;
    }

    private static Color Opaque(Color c) => new Color(c.r, c.g, c.b, 1f);
    private static float Lum(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
    private static bool DarkEnough(Color c) => c.a > 0.2f && Lum(c) > 0.08f && Lum(c) < 0.45f;

    public static void Begin()
    {
        FollowDash();
        _m = GUI.matrix;
        float s = Mathf.Max(0.75f, Screen.height / 1080f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
        W = Screen.width / s; H = Screen.height / s;
        var l = GUI.skin.label;
        _fs = l.fontSize; _al = l.alignment; _wrap = l.wordWrap; _bs = GUI.skin.button.fontSize;
        l.fontSize = 15; l.wordWrap = true; GUI.skin.button.fontSize = 15;
    }

    public static void End()
    {
        var l = GUI.skin.label;
        l.fontSize = _fs; l.alignment = _al; l.wordWrap = _wrap; GUI.skin.button.fontSize = _bs;
        GUI.matrix = _m; GUI.color = Color.white; GUI.contentColor = Color.white; GUI.enabled = true;
    }

    public static void Fill(Rect r, Color c) { GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = Color.white; }

    public static void Box(Rect r, float alpha = 0.95f)
    {
        Fill(r, new Color(Panel.r, Panel.g, Panel.b, alpha));
        Fill(new Rect(r.x, r.y, r.width, 3f), Edge);
    }

    public static void Label(Rect r, string t, Color c, int size = 15, TextAnchor a = TextAnchor.UpperLeft)
    {
        var l = GUI.skin.label; l.fontSize = size; l.alignment = a;
        if (Shadow) { GUI.contentColor = new Color(0f, 0f, 0f, 0.85f); GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), t ?? ""); }
        GUI.contentColor = c; GUI.Label(r, t ?? ""); GUI.contentColor = Color.white;
    }

    public static bool Button(Rect r, string t, bool selected = false, bool enabled = true)
    {
        var e = Event.current;
        bool hover = enabled && e != null && r.Contains(e.mousePosition);
        Color bg = selected ? Sel : Btn;
        if (hover) bg = Color.Lerp(bg, Color.white, 0.12f);
        if (!enabled) bg.a = 0.4f;
        Fill(r, bg);
        Label(r, t, enabled ? Text : Muted, 15, TextAnchor.MiddleCenter);
        if (hover && e.type == EventType.MouseDown && e.button == 0) { e.Use(); return true; }
        return false;
    }
}


// Progress readout, toasts, and the live debug panel.
internal static class Hud
{
    private struct Info
    {
        public string Name, Status, Next, Arrival, Hint, Sector;
        public TripState State;
        public int Jumps;
        public float Progress, Speed, Limit, Distance, Fuel;
        public bool Trip, Jumping;
    }

    private static string _toast = "";
    private static float _toastUntil;
    public static bool Tuning;
    private static float _helpBottom, _helpCheck, _limit, _limitCheck;
    private static Rect _drawn;
    private static bool _shown;

    public static void Toast(string msg, float secs) { _toast = msg; _toastUntil = Time.realtimeSinceStartup + secs; }

    private static bool ViewAllows => GameAccess.OutsideCamera ? ModConfig.HudInOutsideCamera.Value : GameAccess.Seated ? ModConfig.HudInSeat.Value : ModConfig.HudWhileWalking.Value;

    private static bool TripShown => TripController.Active && ModConfig.ShowHud.Value && !PopupGui.Visible
        && (TripController.State == TripState.Warping || !GameAccess.GamePaused) && ViewAllows;

    private static bool IdleShown => !TripController.Active && ModConfig.SpeedometerWithoutTrip.Value && !PopupGui.Visible
        && GameAccess.InSave && !GameAccess.GamePaused && !GameAccess.Warping && GameAccess.OutsideCamera;

    public static void Tick()
    {
        Ui.FollowDash();
        if (Input.GetKeyDown(ModConfig.DebugKey.Value))
        {
            ModConfig.ShowDebug.Value = !ModConfig.ShowDebug.Value;
            if (!ModConfig.ShowDebug.Value) SetTuning(false);
            ModConfig.Save();
        }
        // F10 frees the mouse for the sliders without pausing.
        if (ModConfig.ShowDebug.Value && Input.GetKeyDown(KeyCode.F10)) SetTuning(!Tuning);
        if (Tuning) { Cursor.visible = true; Cursor.lockState = CursorLockMode.None; }

        bool trip = TripShown, idle = !trip && IdleShown;
        bool driving = TripController.State == TripState.Driving || TripController.State == TripState.Warping;
        bool hide = ((trip && driving) || HudOptions.Open) && ModConfig.HudSpot == 0;
        ControlHelp.Tick(hide);
        float dt = Time.unscaledDeltaTime;
        if ((_helpCheck -= dt) <= 0f) { _helpCheck = 0.25f; _helpBottom = (trip || idle) && !hide ? ControlHelp.Bottom() : 0f; }
        if ((_limitCheck -= dt) <= 0f)
        {
            _limitCheck = 0.5f;
            try
            {
                if (HudOptions.Open) _limit = SpeedLimits.Posted(null, 0f, GameAccess.TruckWorld);
                else if (!(trip || idle) || GameAccess.Warping || TripController.State == TripState.Warping) _limit = 0f;
                else _limit = HighwayDriver.Active ? HighwayDriver.Posted : SpeedLimits.Posted(null, 0f, GameAccess.TruckWorld);
            }
            catch (Exception ex) { _limit = 0f; Log.Error("HUD speed limit", ex); }
        }
    }

    private static CursorLockMode _lock; private static bool _vis;
    private static void SetTuning(bool on)
    {
        if (on == Tuning) return;
        Tuning = on;
        if (on) { _lock = Cursor.lockState; _vis = Cursor.visible; }
        else { Cursor.lockState = _lock; Cursor.visible = _vis; ModConfig.Save(); }
    }

    public static void Draw()
    {
        bool toast = Time.realtimeSinceStartup < _toastUntil;
        bool hud = TripShown, idle = !hud && IdleShown;
        bool dbg = ModConfig.ShowDebug.Value;
        if (!toast && !hud && !idle && !dbg) return;
        Ui.Begin();
        try
        {
            _shown = false;
            if (hud) DrawPanel(Live(), _helpBottom);
            else if (idle) DrawPanel(new Info { Speed = GameAccess.TruckSpeed, Limit = _limit }, _helpBottom);
            if (toast)
            {
                var r = new Rect(Ui.W / 2f - 320f, Ui.H * 0.78f, 640f, 44f);
                // Stay clear of a trip panel at the bottom of the screen.
                if (_shown && r.Overlaps(_drawn)) r.y = _drawn.y - r.height - 12f;
                Ui.Box(r, 0.9f);
                Ui.Label(r, _toast, Ui.Text, 16, TextAnchor.MiddleCenter);
            }
            if (dbg) DrawDebug();
        }
        catch (Exception ex) { Log.Error("HUD", ex); }
        finally { Ui.End(); }
    }

    private static string Hint(TripState st)
    {
        string k = ModConfig.ActivateKeyCode.ToString();
        return st == TripState.Driving ? (GameAccess.Seated ? k + " or drive controls to take over" : k + " to pause")
            : st == TripState.Paused ? k + " to resume, Shift+" + k + " for options" : st == TripState.GaveUp ? k + " for options" : "";
    }

    private static Info Live()
    {
        var st = TripController.State;
        return new Info
        {
            Trip = true, State = st, Jumping = st == TripState.Warping,
            Name = TripController.Job.Name, Sector = GameAccess.SectorLabel(GameAccess.CurrentSectorId()),
            Status = TripController.Status + (HighwayDriver.Note.Length > 0 ? " (" + HighwayDriver.Note + ")" : ""),
            Next = TripController.NextStop, Jumps = TripController.JumpsLeft, Arrival = GameAccess.Clock(TripController.Eta),
            Progress = TripController.Progress, Speed = GameAccess.TruckSpeed, Limit = _limit,
            Distance = TripController.NextStopDistance, Fuel = GameAccess.FuelFraction, Hint = Hint(st)
        };
    }

    // Sample panel for the options menu. Returns where it was drawn.
    public static Rect DrawPreview()
    {
        var i = new Info
        {
            Trip = true, State = TripState.Driving, Name = "Preview", Sector = PreviewSector(), Status = "Driving to the jump gate", Next = "Bay 12 in Medusa Six",
            Jumps = 2, Arrival = GameAccess.Clock(GameAccess.AddMinutes(GameAccess.NowTicks, 45f)), Progress = 0.4f,
            Limit = _limit > 0f ? _limit : 120f, Distance = 5200f, Fuel = GameAccess.FuelFraction, Hint = ModConfig.ActivateKeyCode + " or drive controls to take over"
        };
        i.Speed = i.Limit * 0.44704f * 0.95f;
        if (TripController.Active && TripController.Job != null)
        {
            var l = Live();
            i.Name = l.Name; i.Next = l.Next; i.Jumps = l.Jumps; i.Arrival = l.Arrival; i.Progress = Mathf.Max(0.1f, l.Progress);
            if (!string.IsNullOrEmpty(l.Sector) && l.Sector != "Unknown") i.Sector = l.Sector;
            if (l.Distance > 0f) i.Distance = l.Distance;
        }
        DrawPanel(i, 0f);
        return _drawn;
    }

    private static void DrawPanel(Info i, float below)
    {
        bool speedo = !i.Trip || ModConfig.HudSpeedometer.Value;
        bool limit = ModConfig.HudSpeedLimit.Value && i.Limit > 0f && !i.Jumping;
        bool dist = i.Trip && ModConfig.HudDistance.Value && i.Distance > 0f;
        bool fuel = i.Trip && ModConfig.HudFuel.Value;
        bool bar = i.Trip && ModConfig.HudProgress.Value;
        bool hint = i.Trip && ModConfig.HudKeyHints.Value && i.Hint.Length > 0;
        bool gauge = speedo || limit;

        float w = i.Trip ? 400f : limit ? 290f : 210f;
        float h = 16f + (gauge ? 78f : 0f);
        if (i.Trip) h += 22f + 40f + 20f + 22f + (fuel ? 22f : 0f) + (bar ? 11f : 0f) + (hint ? 20f : 0f);

        float s = Mathf.Clamp(ModConfig.HudSize.Value, 0.6f, 1.6f);
        float pw = w * s, ph = h * s, m = 40f;
        int spot = ModConfig.HudSpot;
        bool right = spot == 0 || spot == 2 || spot == 5;
        bool left = spot == 4;
        bool bottom = spot == 1 || spot == 2;
        bool middle = spot == 4 || spot == 5;
        float px = right ? Ui.W - pw - m : left ? m : (Ui.W - pw) / 2f;
        float py = middle ? (Ui.H - ph) / 2f : bottom ? Ui.H - ph - m : m;
        if (spot == 0 && below > 0f) py = Mathf.Min(Mathf.Max(m, below * Ui.H + 10f), Ui.H - ph - 10f);
        _drawn = new Rect(px, py, pw, ph); _shown = true;

        var saved = GUI.matrix;
        GUI.matrix = saved * Matrix4x4.TRS(new Vector3(px, py, 0f), Quaternion.identity, new Vector3(s, s, 1f));
        float alpha = Mathf.Clamp01(ModConfig.HudOpacity.Value);
        Ui.Shadow = alpha < 0.55f;
        try
        {
            if (alpha > 0.01f) Ui.Fill(new Rect(0f, 0f, w, h), new Color(Ui.Panel.r, Ui.Panel.g, Ui.Panel.b, alpha));
            Ui.Fill(new Rect(0f, 0f, w, 3f), new Color(Ui.Edge.r, Ui.Edge.g, Ui.Edge.b, Mathf.Max(0.35f, alpha)));
            float x = 12f, y = 9f, iw = w - 24f;
            if (i.Trip) { DrawTitle(i, x, y, iw); y += 22f; }
            if (gauge) { DrawGauge(i, x, y, iw, speedo, limit); y += 78f; }
            if (!i.Trip) return;
            Ui.Label(new Rect(x, y, iw, 40f), i.Status, i.State == TripState.GaveUp ? Ui.Bad : i.State == TripState.Paused ? Ui.Warn : Ui.Text); y += 40f;
            Ui.Label(new Rect(x, y, dist ? iw - 70f : iw, 20f), "Next: " + i.Next, Ui.Muted, 14);
            if (dist) Ui.Label(new Rect(x, y, iw, 20f), SpeedLimits.Distance(i.Distance), Ui.Text, 14, TextAnchor.UpperRight);
            y += 20f;
            Ui.Label(new Rect(x, y, iw, 20f), $"Jumps left: {i.Jumps}    Arrival: {i.Arrival}", Ui.Muted, 14); y += 22f;
            if (fuel)
            {
                Color c = i.Fuel < 0.15f ? Ui.Bad : i.Fuel < 0.3f ? Ui.Warn : Ui.Text;
                Ui.Label(new Rect(x, y, 100f, 20f), $"Fuel {Mathf.RoundToInt(i.Fuel * 100f)}%", c, 14);
                Ui.Fill(new Rect(x + 100f, y + 9f, iw - 104f, 4f), Ui.Btn);
                Ui.Fill(new Rect(x + 100f, y + 9f, (iw - 104f) * i.Fuel, 4f), i.Fuel < 0.3f ? c : Ui.Good);
                y += 22f;
            }
            if (bar) { y += 2f; Ui.Fill(new Rect(x, y, iw, 5f), Ui.Btn); Ui.Fill(new Rect(x, y, iw * i.Progress, 5f), Ui.Edge); y += 9f; }
            if (hint) Ui.Label(new Rect(x, y, iw, 20f), i.Hint, Ui.Muted, 13);
        }
        finally { Ui.Shadow = false; GUI.matrix = saved; }
    }

    private static string PreviewSector()
    {
        try
        {
            string live = GameAccess.SectorLabel(GameAccess.CurrentSectorId());
            if (!string.IsNullOrEmpty(live) && live != "Unknown") return live;
        }
        catch { }
        return "Medusa Six";
    }

    private static void DrawTitle(Info i, float x, float y, float iw)
    {
        bool on = i.State == TripState.Driving || i.State == TripState.Warping;
        Color title = on ? Ui.Good : Ui.Title;
        string sector = i.Sector ?? "";
        float sectorW = 0f;
        var style = GUI.skin.label;
        int oldSize = style.fontSize;
        bool oldWrap = style.wordWrap;
        style.fontSize = 14;
        style.wordWrap = false;
        if (sector.Length > 0)
        {
            sectorW = Mathf.Min(style.CalcSize(new GUIContent(sector)).x + 6f, iw * 0.42f);
            Ui.Label(new Rect(x + iw - sectorW, y, sectorW, 22f), sector, Ui.Muted, 14, TextAnchor.UpperRight);
        }
        float leftW = Mathf.Max(40f, iw - sectorW - (sectorW > 0f ? 8f : 0f));
        string prefix = "TRIP CRUSE CONTROL  ";
        string name = i.Name ?? "";
        string head = prefix + name;
        if (style.CalcSize(new GUIContent(head)).x > leftW)
        {
            while (name.Length > 0 && style.CalcSize(new GUIContent(prefix + name + "...")).x > leftW)
                name = name.Substring(0, name.Length - 1);
            head = name.Length > 0 ? prefix + name + "..." : prefix.TrimEnd();
        }
        style.fontSize = oldSize;
        style.wordWrap = oldWrap;
        Ui.Label(new Rect(x, y, leftW, 22f), head, title, 14);
    }

    private static void DrawGauge(Info i, float x, float y, float w, bool speedo, bool limit)
    {
        int v = Mathf.RoundToInt(SpeedLimits.Show(i.Speed));
        int lim = Mathf.RoundToInt(SpeedLimits.ShowLimit(i.Limit));
        bool over = i.Limit > 0f && !i.Jumping && v > lim;
        float sx = x;
        if (speedo)
        {
            Ui.Label(new Rect(x - 2f, y - 4f, 130f, 72f), i.Jumping ? "--" : v.ToString(), over ? Ui.Bad : Color.white, 54, TextAnchor.MiddleRight);
            Ui.Label(new Rect(x + 132f, y + 34f, 60f, 24f), SpeedLimits.Unit, Ui.Muted, 17);
            sx = x + w - 66f;
            if (i.Trip && !i.Jumping)
            {
                // Bar showing the speed against the limit.
                float full = i.Limit > 0f ? lim * 1.1f : Mathf.Max(160f, v);
                Ui.Fill(new Rect(x + 4f, y + 68f, 170f, 4f), Ui.Btn);
                Ui.Fill(new Rect(x + 4f, y + 68f, 170f * Mathf.Clamp01(v / full), 4f), over ? Ui.Bad : Ui.Edge);
                if (limit) Ui.Fill(new Rect(x + 4f + 170f / 1.1f, y + 65f, 2f, 10f), Color.white);
            }
        }
        if (!limit) return;
        // Road sign.
        var r = new Rect(sx, y + 2f, 64f, 70f);
        Ui.Fill(r, over ? Ui.Bad : new Color(0.1f, 0.1f, 0.1f, 1f));
        Ui.Fill(new Rect(r.x + 3f, r.y + 3f, r.width - 6f, r.height - 6f), new Color(0.95f, 0.95f, 0.92f, 1f));
        bool sh = Ui.Shadow; Ui.Shadow = false;
        Ui.Label(new Rect(r.x - 4f, r.y + 6f, r.width + 8f, 18f), "LIMIT", Color.black, 12, TextAnchor.MiddleCenter);
        Ui.Label(new Rect(r.x - 6f, r.y + 22f, r.width + 12f, 40f), lim.ToString(), over ? new Color(0.8f, 0.1f, 0.05f) : Color.black, 28, TextAnchor.MiddleCenter);
        Ui.Shadow = sh;
        if (!speedo) Ui.Label(new Rect(sx + 72f, y + 34f, 60f, 24f), SpeedLimits.Unit, Ui.Muted, 17);
    }

    private static void DrawDebug()
    {
        float y0 = 260f;
        // Keep clear of the trip panel.
        if (_helpBottom > 0f) y0 = Mathf.Max(y0, _helpBottom * Ui.H + 10f);
        if (_shown && _drawn.xMax > Ui.W - 380f)
            y0 = _drawn.y < Ui.H / 2f ? Mathf.Max(y0, _drawn.yMax + 12f) : Mathf.Max(10f, _drawn.y - 482f);
        y0 = Mathf.Min(y0, Mathf.Max(10f, Ui.H - 480f));
        var r = new Rect(Ui.W - 380f, y0, 360f, 470f);
        Ui.Box(r, 0.85f);
        float x = r.x + 12f, y = r.y + 8f, w = r.width - 24f;
        void L(string s, Color? c = null) { Ui.Label(new Rect(x, y, w, 20f), s, c ?? Ui.Text, 14); y += 20f; }
        L("TRIP DEBUG", Ui.Title);
        L($"State: {TripController.State}  leg {TripController.Leg}");
        L(TripController.Status, Ui.Muted);
        float len = HighwayDriver.Path != null ? HighwayDriver.Path.Length : 0f;
        L($"Path: {HighwayDriver.Progress:0} / {len:0} m   off route {HighwayDriver.OffRoute:0.0} m");
        L($"Speed: {Pilot.ForwardSpeed:0.0} / {Pilot.TargetSpeed:0.0} m/s  (x{HighwayDriver.SpeedScale:0.00})");
        L($"Cruise: {HighwayDriver.CruiseNow:0.0} m/s  limit {(HighwayDriver.Posted > 0f ? HighwayDriver.Posted.ToString("0") + " mph" : "none")}");
        L($"Steer: {Pilot.Steer.x:+0.00;-0.00} {Pilot.Steer.y:+0.00;-0.00}  roll {Pilot.Roll:+0.00;-0.00}  thrust {Pilot.Thrust:+0.00;-0.00}");
        L($"Heading error {Pilot.AngleError:0.0}  avoid {ObstacleAvoider.Offset.magnitude:0} m");
        L($"Trailer bend {Pilot.Bend:0}  traffic gap {(HighwayDriver.Active && ObstacleAvoider.Gap < 999f ? ObstacleAvoider.Gap.ToString("0") + " m" : "-")}");
        L($"Traffic: {ObstacleAvoider.Vehicles} near  {(ObstacleAvoider.Passing ? "passing" : ObstacleAvoider.Yielding ? "yielding" : ObstacleAvoider.Why)}");
        L($"Maneuver: along {Maneuver.Along:0.0}  lateral {Maneuver.Lateral:0.0}");
        Ui.Label(new Rect(x, y, w, 40f), "Last error: " + (Log.LastError.Length > 0 ? Log.LastError : "none"), Log.LastError.Length > 0 ? Ui.Bad : Ui.Muted, 13); y += 42f;
        void S(string n, MelonPreferences_Entry<float> e, float a, float b)
        {
            Ui.Label(new Rect(x, y, 130f, 20f), $"{n} {e.Value:0.##}", Ui.Text, 13);
            e.Value = GUI.HorizontalSlider(new Rect(x + 135f, y + 5f, w - 135f, 16f), e.Value, a, b);
            y += 26f;
        }
        if (SpeedLimits.Follow) S("Limit %", ModConfig.SpeedLimitPercent, 50f, 100f);
        else S("Cruise m/s", ModConfig.CruiseSpeed, 20f, 100f);
        S("Steer gain", ModConfig.SteerGain, 0.3f, 2.5f);
        S("Look ahead", ModConfig.LookAhead, 0.5f, 2f);
        S("Turn slowing", ModConfig.TurnSlowdown, 0.4f, 2f);
        S("Follow gap", ModConfig.FollowDistance, 0.5f, 3f);
        L(Tuning ? "F10 to lock the mouse" : "F10 to use the sliders", Ui.Muted);
    }
}
