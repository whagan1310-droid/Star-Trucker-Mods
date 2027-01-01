using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace G3GModManager;

internal sealed class Scroll { public float Pos, Content, View; public float Max => Mathf.Max(0f, Content - View); }

// Neon-styled IMGUI controls.
internal static class Ui
{
    public static readonly Color Bg = new Color(0.035f, 0.03f, 0.08f, 0.98f);
    public static readonly Color Panel = new Color(0.07f, 0.06f, 0.14f, 1f);
    public static readonly Color Row = new Color(0.10f, 0.09f, 0.19f, 1f);
    public static readonly Color Btn = new Color(0.15f, 0.12f, 0.28f, 1f);
    public static readonly Color Cyan = new Color(0.10f, 0.90f, 1f, 1f);
    public static readonly Color Purple = new Color(0.68f, 0.36f, 1f, 1f);
    public static readonly Color Pink = new Color(1f, 0.35f, 0.85f, 1f);
    public static readonly Color Text = new Color(0.92f, 0.93f, 1f, 1f);
    public static readonly Color Muted = new Color(0.62f, 0.62f, 0.78f, 1f);
    public static readonly Color Dim = new Color(0.40f, 0.40f, 0.52f, 1f);
    public static readonly Color Warn = new Color(1f, 0.72f, 0.25f, 1f);
    public static readonly Color Bad = new Color(1f, 0.38f, 0.45f, 1f);
    public static readonly Color Good = new Color(0.35f, 0.95f, 0.65f, 1f);

    public static float W, H;
    public static bool Blocked;
    private static Matrix4x4 _m;
    private static GUIStyle _style;
    private static GUIContent _content;
    private static Texture2D _grad, _check, _art;
    private static bool _artTried, _inGroup, _clickedField;
    private static Rect _clip;
    private static Vector2 _off, _mouse;
    private static bool _clipped;
    private static Vector2 Mouse => _mouse - _off;
    private static object _drag;
    private static readonly Dictionary<string, float> Heights = new Dictionary<string, float>();

    // Text editing
    public static object Focus;
    public static string Buffer = "";
    private static int _max = 400;
    private static bool _all;
    private static Action<string> _commit;
    private static float _repeat;

    public static Color A(Color c, float a) => new Color(c.r, c.g, c.b, a);

    public static void Begin()
    {
        _m = GUI.matrix;
        float s = Mathf.Min(Screen.height / 1080f, Screen.width / 1500f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
        W = Screen.width / s; H = Screen.height / s;
        if (_style == null)
        {
            _style = new GUIStyle(GUI.skin.label);
            _style.normal.textColor = Color.white;
            _style.richText = false;
            _style.padding = new RectOffset();
            _style.margin = new RectOffset();
            _content = new GUIContent();
        }
        if (_grad == null) MakeTextures();
        _clickedField = false; _inGroup = _clipped = false; _off = Vector2.zero;
        var e = Event.current;
        _mouse = e.mousePosition;
        if (e.rawType == EventType.MouseUp) _drag = null;
    }

    public static void End()
    {
        if (_inGroup) { GUI.EndGroup(); _inGroup = false; }
        _off = Vector2.zero;
        var e = Event.current;
        if (Focus != null && !_clickedField && e.rawType == EventType.MouseDown) Commit();
        GUI.matrix = _m; GUI.color = Color.white; GUI.contentColor = Color.white;
    }

    private static void MakeTextures()
    {
        _grad = new Texture2D(64, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        for (int i = 0; i < 64; i++) _grad.SetPixel(i, 0, Color.Lerp(Cyan, Purple, i / 63f));
        _grad.Apply();
        _check = new Texture2D(32, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        Vector2 a = new Vector2(6, 16), b = new Vector2(13, 9), c = new Vector2(26, 23);
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                var p = new Vector2(x, y);
                float d = Mathf.Min(Seg(p, a, b), Seg(p, b, c));
                _check.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(3f - d)));
            }
        _check.Apply();
    }

    private static float Seg(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return Vector2.Distance(p, a + ab * t);
    }

    public static Texture2D Art
    {
        get
        {
            if (_art != null || _artTried) return _art;
            _artTried = true;
            try
            {
                using var st = typeof(Ui).Assembly.GetManifestResourceStream("G3GModManager.Header.jpg");
                using var mem = new MemoryStream();
                st.CopyTo(mem);
                var bytes = mem.ToArray();
                var data = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<byte>(bytes.Length);
                Marshal.Copy(bytes, 0, data.Pointer + 32, bytes.Length);
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (ImageConversion.LoadImage(tex, data, true))
                {
                    tex.wrapMode = TextureWrapMode.Clamp; tex.filterMode = FilterMode.Bilinear; tex.hideFlags = HideFlags.HideAndDontSave;
                    _art = tex;
                }
            }
            catch (Exception ex) { Log.Warn("Could not load the header image: " + ex.Message); }
            return _art;
        }
    }

    // ---------- Drawing ----------

    public static void Fill(Rect r, Color c)
    {
        if (Event.current.type != EventType.Repaint) return;
        GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = Color.white;
    }

    public static void Grad(Rect r, float a = 1f)
    {
        if (Event.current.type != EventType.Repaint) return;
        GUI.color = new Color(1, 1, 1, a); GUI.DrawTexture(r, _grad, ScaleMode.StretchToFill, true); GUI.color = Color.white;
    }

    public static void Frame(Rect r, Color c, float t = 1f)
    {
        Fill(new Rect(r.x, r.y, r.width, t), c); Fill(new Rect(r.x, r.yMax - t, r.width, t), c);
        Fill(new Rect(r.x, r.y + t, t, r.height - 2 * t), c); Fill(new Rect(r.xMax - t, r.y + t, t, r.height - 2 * t), c);
    }

    public static void Glow(Rect r)
    {
        for (int i = 6; i >= 1; i--)
        {
            float o = i * 3f;
            var g = new Rect(r.x - o, r.y - o, r.width + 2 * o, r.height + 2 * o);
            Grad(new Rect(g.x, g.y, g.width, 3f), 0.16f - i * 0.022f);
            Grad(new Rect(g.x, g.yMax - 3f, g.width, 3f), 0.16f - i * 0.022f);
            Fill(new Rect(g.x, g.y + 3f, 3f, g.height - 6f), A(Cyan, 0.16f - i * 0.022f));
            Fill(new Rect(g.xMax - 3f, g.y + 3f, 3f, g.height - 6f), A(Purple, 0.16f - i * 0.022f));
        }
    }

    private static void Style(int size, TextAnchor a, bool wrap, bool bold)
    {
        _style.fontSize = size; _style.alignment = a; _style.wordWrap = wrap;
        _style.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        _style.clipping = TextClipping.Clip;
    }

    public static void Label(Rect r, string t, Color c, int size = 16, TextAnchor a = TextAnchor.MiddleLeft, bool wrap = false, bool bold = false)
    {
        if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(t)) return;
        Style(size, a, wrap, bold);
        _content.text = t;
        GUI.contentColor = c; GUI.Label(r, _content, _style); GUI.contentColor = Color.white;
    }

    public static float Height(string t, float w, int size = 14)
    {
        if (string.IsNullOrEmpty(t)) return 0f;
        string k = size + "|" + (int)w + "|" + t;
        if (Heights.TryGetValue(k, out float h)) return h;
        Style(size, TextAnchor.UpperLeft, true, false);
        _content.text = t;
        h = Mathf.Ceil(_style.CalcHeight(_content, w));
        if (Heights.Count > 4000) Heights.Clear();
        Heights[k] = h;
        return h;
    }

    public static float Width(string t, int size = 16, bool bold = false)
    {
        Style(size, TextAnchor.MiddleLeft, false, bold);
        _content.text = t ?? "";
        return _style.CalcSize(_content).x;
    }

    // ---------- Input ----------

    public static bool Hover(Rect r)
    {
        if (Blocked) return false;
        var p = Mouse;
        return r.Contains(p) && (!_clipped || _clip.Contains(p));
    }

    public static bool Click(Rect r)
    {
        var e = Event.current;
        if (e.type == EventType.MouseDown && e.button == 0 && Hover(r)) { e.Use(); if (Focus != null) Commit(); return true; }
        return false;
    }

    public static bool Button(Rect r, string t, bool on = false, bool enabled = true, int size = 16, Color? tint = null)
    {
        bool hov = enabled && Hover(r);
        Color edge = tint ?? (on ? Cyan : Purple);
        Fill(r, on ? Color.Lerp(Btn, edge, 0.35f) : hov ? Color.Lerp(Btn, edge, 0.25f) : enabled ? Btn : A(Btn, 0.5f));
        Frame(r, A(edge, !enabled ? 0.2f : on || hov ? 1f : 0.55f));
        Label(r, t, enabled ? (on ? Color.white : Text) : Dim, size, TextAnchor.MiddleCenter, false, on);
        return enabled && Click(r);
    }

    public static bool Tick(Rect r, bool v, bool enabled = true)
    {
        var box = new Rect(r.x, r.y + (r.height - 26f) / 2f, 26f, 26f);
        bool hov = enabled && Hover(r);
        Fill(box, v ? A(Cyan, enabled ? 0.9f : 0.4f) : Bg);
        Frame(box, hov ? Color.white : v ? Cyan : Purple, 2f);
        if (v && Event.current.type == EventType.Repaint) { GUI.color = Bg; GUI.DrawTexture(box, _check); GUI.color = Color.white; }
        return enabled && Click(r) ? !v : v;
    }

    public static bool Switch(Rect r, bool v, bool enabled = true)
    {
        var t = new Rect(r.x, r.y + (r.height - 22f) / 2f, 44f, 22f);
        Fill(t, v ? A(Cyan, enabled ? 0.55f : 0.25f) : A(Dim, 0.4f));
        Frame(t, v ? Cyan : Dim);
        Fill(new Rect(v ? t.xMax - 19f : t.x + 3f, t.y + 3f, 16f, 16f), v ? Color.white : Muted);
        return enabled && Click(t) ? !v : v;
    }

    // Returns the 0..1 position. wheel reports -1/0/1.
    public static float Slider(object id, Rect r, float f, out bool moved, out int wheel)
    {
        moved = false; wheel = 0;
        var e = Event.current;
        bool hov = Hover(r);
        if (hov && e.type == EventType.MouseDown && e.button == 0) { if (Focus != null) Commit(); _drag = id; e.Use(); moved = true; }
        else if (ReferenceEquals(_drag, id) && e.type == EventType.MouseDrag) { e.Use(); moved = true; }
        if (moved) f = Mathf.Clamp01((Mouse.x - r.x) / r.width);
        if (hov && e.type == EventType.ScrollWheel) { wheel = e.delta.y < 0 ? 1 : -1; e.Use(); }
        float cy = r.y + r.height / 2f;
        Fill(new Rect(r.x, cy - 3f, r.width, 6f), A(Dim, 0.45f));
        float fx = Mathf.Clamp01(f) * r.width;
        if (fx > 0.5f) Grad(new Rect(r.x, cy - 3f, fx, 6f));
        var knob = new Rect(r.x + fx - 6f, cy - 11f, 12f, 22f);
        if (hov || ReferenceEquals(_drag, id)) Fill(new Rect(knob.x - 3, knob.y - 3, 18, 28), A(Cyan, 0.3f));
        Fill(knob, Color.white);
        return f;
    }

    // ---------- Text fields ----------

    public static void Field(object id, Rect r, string value, Action<string> commit, int max = 400, string hint = "", bool selectAll = false, TextAnchor a = TextAnchor.MiddleLeft)
    {
        var e = Event.current;
        bool foc = ReferenceEquals(Focus, id);
        bool hov = Hover(r);
        if (hov && e.type == EventType.MouseDown && e.button == 0)
        {
            _clickedField = true; e.Use();
            if (!foc) { if (Focus != null) Commit(); Focus = id; Buffer = value ?? ""; _commit = commit; _max = max; _all = selectAll && Buffer.Length > 0; foc = true; }
            else _all = false;
        }
        Fill(r, Bg);
        Frame(r, foc ? Cyan : hov ? Purple : A(Purple, 0.45f), foc ? 2f : 1f);
        var inner = new Rect(r.x + 8f, r.y, r.width - 16f, r.height);
        if (!foc)
        {
            if (string.IsNullOrEmpty(value)) Label(inner, hint, Dim, 15, a);
            else Label(inner, value, Text, 15, a);
            return;
        }
        string shown = Buffer;
        float tw = Width(shown, 15);
        if (_all) Fill(new Rect(a == TextAnchor.MiddleCenter ? inner.center.x - tw / 2f : inner.x, r.y + 5f, Mathf.Min(tw, inner.width), r.height - 10f), A(Purple, 0.6f));
        else if ((int)(Time.realtimeSinceStartup * 2f) % 2 == 0) shown += "|";
        Label(inner, shown, Color.white, 15, tw > inner.width - 8f ? TextAnchor.MiddleRight : a);
    }

    public static void Commit()
    {
        var c = _commit; string b = Buffer;
        Focus = null; _commit = null; _all = false;
        c?.Invoke(b);
    }

    public static void CancelEdit() { Focus = null; _commit = null; _all = false; }

    public static void TypeKeys()
    {
        if (Focus == null) return;
        bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) { Commit(); return; }
        if (ctrl)
        {
            if (Input.GetKeyDown(KeyCode.A)) _all = Buffer.Length > 0;
            if (Input.GetKeyDown(KeyCode.C)) GUIUtility.systemCopyBuffer = Buffer;
            if (Input.GetKeyDown(KeyCode.X)) { GUIUtility.systemCopyBuffer = Buffer; Buffer = ""; _all = false; }
            if (Input.GetKeyDown(KeyCode.V)) Insert((GUIUtility.systemCopyBuffer ?? "").Replace("\r", "").Replace("\n", " "));
            return;
        }
        if (Input.GetKeyDown(KeyCode.Backspace) || Input.GetKeyDown(KeyCode.Delete)) { Erase(); _repeat = Time.realtimeSinceStartup + 0.45f; }
        else if (Input.GetKey(KeyCode.Backspace) && Time.realtimeSinceStartup >= _repeat) { Erase(); _repeat = Time.realtimeSinceStartup + 0.04f; }
        string typed = Input.inputString;
        if (!string.IsNullOrEmpty(typed)) Insert(typed);
    }

    private static void Erase()
    {
        if (_all) { Buffer = ""; _all = false; }
        else if (Buffer.Length > 0) Buffer = Buffer.Substring(0, Buffer.Length - 1);
    }

    public static void Insert(string s)
    {
        foreach (char c in s)
        {
            if (char.IsControl(c)) continue;
            if (_all) { Buffer = ""; _all = false; }
            if (Buffer.Length < _max) Buffer += c;
        }
    }

    // ---------- Scrolling ----------

    public static void BeginScroll(Rect r, Scroll s)
    {
        s.View = r.height;
        s.Pos = Mathf.Clamp(s.Pos, 0f, s.Max);
        // Groups only clip drawing; input is worked out from the window position.
        if (Event.current.type == EventType.Repaint) { GUI.BeginGroup(r, GUIContent.none, GUIStyle.none); _inGroup = true; }
        _off = r.position; _clipped = true; _clip = new Rect(0, 0, r.width, r.height);
    }

    public static void EndScroll(Rect r, Scroll s, float content)
    {
        var e = Event.current;
        if (e.type == EventType.ScrollWheel && Hover(_clip)) { s.Pos += e.delta.y * 22f; e.Use(); }
        if (_inGroup) { GUI.EndGroup(); _inGroup = false; }
        _off = Vector2.zero; _clipped = false;
        s.Content = content;
        s.Pos = Mathf.Clamp(s.Pos, 0f, s.Max);
        if (s.Max <= 0f) return;
        var track = new Rect(r.xMax - 8f, r.y, 8f, r.height);
        float th = Mathf.Max(40f, r.height * s.View / s.Content);
        var hit = new Rect(track.x - 6f, track.y, 14f, track.height);
        if (e.type == EventType.MouseDown && e.button == 0 && Hover(hit)) { _drag = s; e.Use(); }
        if (ReferenceEquals(_drag, s))
        {
            s.Pos = Mathf.Clamp01((Mouse.y - r.y - th / 2f) / Mathf.Max(1f, r.height - th)) * s.Max;
            if (e.type == EventType.MouseDrag) e.Use();
        }
        Fill(track, A(Dim, 0.25f));
        Fill(new Rect(track.x, r.y + (r.height - th) * (s.Pos / s.Max), 8f, th), ReferenceEquals(_drag, s) || Hover(hit) ? Cyan : Purple);
    }
}
