using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace G3GModManager;

internal static class ManagerGui
{
    public static bool Visible;
    public static int Tab;
    public static ModEntry Selected;
    public static Setting Capturing;
    public static string LinkEdit = "";
    public static ModEntry LogMod;
    public static int LogLevel;

    internal static readonly Scroll ListScroll = new Scroll(), PageScroll = new Scroll(), KeyScroll = new Scroll(), LogScroll = new Scroll();
    private static readonly object LinkId = new object();
    private static List<HotkeyRow> _keys = new List<HotkeyRow>();
    private static readonly Dictionary<Setting, string> Clashes = new Dictionary<Setting, string>();
    private static readonly Dictionary<ModEntry, (int w, int e)> Counts = new Dictionary<ModEntry, (int, int)>();
    private static List<LogLine> _log = new List<LogLine>();
    private static List<ModEntry> _logMods = new List<ModEntry>();
    private static string _note = "", _lastError = "";
    private static Color _noteColor;
    private static float _noteUntil, _openedAt;
    private static bool _askClose, _confirmReset, _clashDirty = true;
    private static Action _later;

    public static void Open()
    {
        if (Visible) return;
        try
        {
            ModCatalog.Refresh();
            Hotkeys.Forget();
            _keys = Hotkeys.Rows(); _clashDirty = true;
            Select(Selected != null && ModCatalog.Mods.Contains(Selected) ? Selected : ModCatalog.Mods.Count > 0 ? ModCatalog.Mods[0] : null);
            _note = ""; _askClose = false; Capturing = null; _later = null;
            LoadLog();
            if (Tab == 2 && !ModConfig.LogViewer.Value) Tab = 0;
            Visible = true; _openedAt = Time.realtimeSinceStartup;
            MenuButtonHook.Block();
        }
        catch (Exception ex) { Log.Error("Could not open the mod manager", ex); }
    }

    public static void Close()
    {
        if (!Visible) return;
        Ui.CancelEdit(); Capturing = null; _askClose = false;
        Settings.UndoAll();
        Visible = false;
        MenuButtonHook.Release();
    }

    private static void RequestClose()
    {
        Ui.Commit();
        if (Settings.AnyDirty) _askClose = true; else Close();
    }

    public static void Select(ModEntry m)
    {
        if (m != Selected) PageScroll.Pos = 0f;
        Selected = m; _confirmReset = false;
        LinkEdit = m != null && !m.Other ? Links.Get(m) : "";
    }

    public static void Tick()
    {
        if (!Visible) return;
        if (!MenuButtonHook.MenuVisible) { Close(); return; }
        Cursor.visible = true; Cursor.lockState = CursorLockMode.None;
        if (Capturing != null)
        {
            var k = Hotkeys.Pressed();
            if (k == KeyCode.Escape) Capturing = null;
            else if (k != KeyCode.None) Bind(k);
            return;
        }
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (Ui.Focus != null) Ui.CancelEdit();
            else if (_askClose) _askClose = false;
            else RequestClose();
            return;
        }
        Ui.TypeKeys();
    }

    public static void Bind(KeyCode k)
    {
        if (Capturing == null) return;
        if (!Hotkeys.Assign(Capturing, k)) Note("That key can't be used for this setting.", Ui.Warn);
        Capturing = null; _clashDirty = true;
    }

    private static void Note(string s, Color c) { _note = s; _noteColor = c; _noteUntil = Time.realtimeSinceStartup + 6f; }

    // ---------- Actions ----------

    public static void Toggle(ModEntry m, bool on)
    {
        string err = ModCatalog.SetEnabled(m, on);
        _clashDirty = true;
        if (err != null) Note(err, Ui.Bad);
        else if (m.Pending) Note($"{m.Name} will be {(on ? "on" : "off")} after a restart.", Ui.Warn);
        else Note($"{m.Name} stays {(on ? "on" : "off")}.", Ui.Muted);
    }

    public static void Save(IEnumerable<SettingsGroup> groups)
    {
        Ui.Commit();
        bool before = ModConfig.LogViewer.Value;
        string err = groups == null ? Settings.SaveAll() : Settings.Save(groups);
        if (err != null) Note(err, Ui.Bad); else Note("Settings saved.", Ui.Good);
        _confirmReset = false;
        if (before != ModConfig.LogViewer.Value) { LoadLog(); if (!ModConfig.LogViewer.Value && Tab == 2) Tab = 0; }
    }

    public static void Undo(IEnumerable<SettingsGroup> groups)
    {
        Ui.CancelEdit();
        if (groups == null) Settings.UndoAll(); else Settings.Undo(groups);
        _clashDirty = true; _confirmReset = false;
        Note("Changes undone.", Ui.Muted);
    }

    public static void ResetAll(ModEntry m)
    {
        if (Settings.HasMasterReset(m))
        {
            Ui.CancelEdit();
            bool before = ModConfig.LogViewer.Value;
            string err = Settings.MasterReset(m);
            _clashDirty = true; _confirmReset = false;
            if (err != null) Note(err, Ui.Bad); else Note($"{m.Name} is back to its default settings.", Ui.Good);
            if (before != ModConfig.LogViewer.Value) { LoadLog(); if (!ModConfig.LogViewer.Value && Tab == 2) Tab = 0; }
            return;
        }
        Ui.CancelEdit(); Settings.Reset(m.Groups); _clashDirty = true; Note("Defaults restored. Press Save to keep them.", Ui.Warn); }

    public static void SaveLink(string v)
    {
        if (Selected == null) return;
        v = (v ?? "").Trim();
        if (v == Links.Get(Selected)) { LinkEdit = v; return; }
        if (Links.Set(Selected, v)) { LinkEdit = v; Note(v.Length > 0 ? "Link saved." : "Link removed.", Ui.Good); }
        else { LinkEdit = v; Note("Links must start with https://", Ui.Bad); }
    }

    private static void LoadLog()
    {
        Counts.Clear();
        if (!ModConfig.LogViewer.Value) return;
        LogReader.Load();
        _logMods = new List<ModEntry>();
        foreach (var l in LogReader.Lines) if (l.Mod != null && !_logMods.Contains(l.Mod)) _logMods.Add(l.Mod);
        _logMods.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        foreach (var m in _logMods) { LogReader.Count(m, out int w, out int e); Counts[m] = (w, e); }
        FilterLog();
    }

    public static void FilterLog()
    {
        _log = LogReader.Lines.FindAll(l => (LogMod == null || l.Mod == LogMod) && (int)l.Level >= LogLevel);
        LogScroll.Content = _log.Count * 24f; LogScroll.Pos = LogScroll.Content;
    }

    public static int LogCount => _log.Count;

    public static void CopyLog()
    {
        var sb = new StringBuilder();
        foreach (var l in _log) sb.AppendLine(LogReader.Format(l));
        GUIUtility.systemCopyBuffer = sb.ToString();
        Note($"Copied {_log.Count} log lines.", Ui.Good);
    }

    private static string Clash(Setting s)
    {
        if (_clashDirty) { Clashes.Clear(); _clashDirty = false; }
        if (!Clashes.TryGetValue(s, out var c)) Clashes[s] = c = Hotkeys.Clash(s, _keys);
        return c;
    }

    // ---------- Window ----------

    public static void Draw()
    {
        if (!Visible) return;
        Ui.Begin();
        try
        {
            Ui.Blocked = _askClose || Time.realtimeSinceStartup - _openedAt < 0.15f;
            DrawWindow();
            Ui.Blocked = false;
            if (_askClose) DrawAsk();
            _lastError = "";
        }
        catch (Exception ex) { if (_lastError != ex.Message) { _lastError = ex.Message; Log.Error("Drawing failed", ex); } }
        finally { Ui.Blocked = false; Ui.End(); }
        var a = _later; _later = null;
        a?.Invoke();
    }

    private static void DrawWindow()
    {
        Ui.Fill(new Rect(0, 0, Ui.W, Ui.H), new Color(0.01f, 0f, 0.04f, 0.75f));
        float w = Mathf.Min(1440f, Ui.W - 60f), h = Mathf.Min(1000f, Ui.H - 60f);
        var win = new Rect((Ui.W - w) / 2f, (Ui.H - h) / 2f, w, h);
        Ui.Glow(win);
        Ui.Fill(win, Ui.Bg);
        Ui.Grad(new Rect(win.x, win.y, w, 3f)); Ui.Grad(new Rect(win.x, win.yMax - 3f, w, 3f));
        Ui.Fill(new Rect(win.x, win.y, 3f, h), Ui.Cyan); Ui.Fill(new Rect(win.xMax - 3f, win.y, 3f, h), Ui.Purple);

        // Header
        float x = win.x + 24f, y = win.y + 20f, hh = 170f;
        var art = Ui.Art;
        float tx = x;
        if (art != null)
        {
            var ar = new Rect(x, y, hh * art.width / art.height, hh);
            if (Event.current.type == EventType.Repaint) GUI.DrawTexture(ar, art, ScaleMode.ScaleToFit, false);
            Ui.Frame(new Rect(ar.x - 2, ar.y - 2, ar.width + 4, ar.height + 4), Ui.Purple, 2f);
            tx = ar.xMax + 28f;
        }
        Ui.Label(new Rect(tx, y + 4f, 700f, 44f), "G3G MOD MANAGER", Ui.Cyan, 36, TextAnchor.MiddleLeft, false, true);
        int on = 0, off = 0;
        foreach (var m in ModCatalog.Mods) if (!m.Other) { if (m.Enabled) on++; else off++; }
        Ui.Label(new Rect(tx, y + 52f, 700f, 26f), $"{on} mod{(on == 1 ? "" : "s")} on   |   {off} off   |   {_keys.Count} hotkeys", Ui.Muted, 17);

        float ty = y + hh - 44f;
        if (Ui.Button(new Rect(tx, ty, 150f, 44f), "Mods", Tab == 0, true, 18)) { Tab = 0; Capturing = null; }
        if (Ui.Button(new Rect(tx + 162f, ty, 150f, 44f), "Hotkeys", Tab == 1, true, 18)) { Tab = 1; Capturing = null; _clashDirty = true; }
        if (ModConfig.LogViewer.Value && Ui.Button(new Rect(tx + 324f, ty, 150f, 44f), "Log", Tab == 2, true, 18)) { Tab = 2; Capturing = null; _later = LoadLog; }
        if (Ui.Button(new Rect(win.xMax - 164f, y, 140f, 40f), "Close  (Esc)")) _later = RequestClose;

        float by = y + hh + 18f;
        Ui.Grad(new Rect(x, by, w - 48f, 2f), 0.7f);
        var body = new Rect(x, by + 16f, w - 48f, win.yMax - by - 16f - 64f);
        if (Tab == 0) DrawMods(body); else if (Tab == 1) DrawKeys(body); else DrawLog(body);

        // Footer
        var foot = new Rect(x, win.yMax - 54f, w - 48f, 38f);
        float right = foot.xMax;
        if (ModCatalog.RestartNeeded)
        {
            right -= 180f;
            if (Ui.Button(new Rect(right, foot.y, 180f, 38f), "Restart Game", true, true, 17, Ui.Pink))
                _later = () => { Save(null); Close(); Restarter.Restart(); };
            right -= 250f;
            Ui.Label(new Rect(right, foot.y, 238f, 38f), "Restart needed to apply changes", Ui.Warn, 15, TextAnchor.MiddleRight);
        }
        if (Time.realtimeSinceStartup < _noteUntil) Ui.Label(new Rect(foot.x, foot.y, right - foot.x - 10f, 38f), _note, _noteColor, 16);
        else Ui.Label(new Rect(foot.x, foot.y, right - foot.x - 10f, 38f), "Scroll over a slider to fine-tune it. Click a number to type a value.", Ui.Dim, 15);
    }

    private static void DrawAsk()
    {
        Ui.Fill(new Rect(0, 0, Ui.W, Ui.H), new Color(0, 0, 0, 0.6f));
        var r = new Rect(Ui.W / 2f - 260f, Ui.H / 2f - 90f, 520f, 180f);
        Ui.Fill(r, Ui.Panel); Ui.Frame(r, Ui.Cyan, 2f);
        Ui.Label(new Rect(r.x, r.y + 24f, r.width, 30f), "You have unsaved changes", Ui.Text, 22, TextAnchor.MiddleCenter, false, true);
        Ui.Label(new Rect(r.x, r.y + 60f, r.width, 24f), "Save them before closing?", Ui.Muted, 16, TextAnchor.MiddleCenter);
        float bx = r.x + 30f, by = r.y + 112f;
        if (Ui.Button(new Rect(bx, by, 146f, 40f), "Save", true)) _later = () => { Save(null); Close(); };
        if (Ui.Button(new Rect(bx + 157f, by, 146f, 40f), "Discard", false, true, 16, Ui.Bad)) _later = Close;
        if (Ui.Button(new Rect(bx + 314f, by, 146f, 40f), "Cancel")) _askClose = false;
    }

    // ---------- Mods tab ----------

    private static Color StatusColor(ModEntry m) =>
        m.Other || m.Self ? Ui.Purple : m.Pending ? Ui.Warn : !m.Enabled ? Ui.Dim : !m.Loaded ? Ui.Bad : Ui.Good;

    private static void DrawMods(Rect body)
    {
        var list = new Rect(body.x, body.y, 400f, body.height);
        Ui.Fill(list, Ui.Panel);
        var inner = new Rect(list.x + 8f, list.y + 8f, list.width - 12f, list.height - 16f);
        Ui.BeginScroll(inner, ListScroll);
        float y = -ListScroll.Pos, rw = inner.width - 18f;
        foreach (var m in ModCatalog.Mods)
        {
            var r = new Rect(0, y, rw, 58f);
            y += 62f;
            if (r.yMax < 0 || r.y > inner.height) continue;
            bool sel = m == Selected;
            var sw = new Rect(r.xMax - 56f, r.y + 14f, 44f, 30f);
            if (!m.Other && Ui.Hover(sw) && Event.current.type == EventType.MouseDown && m.CanToggle) { Event.current.Use(); Ui.Commit(); var mm = m; _later = () => Toggle(mm, !mm.Enabled); }
            if (Ui.Click(r)) { var mm = m; _later = () => { Capturing = null; Select(mm); }; }
            Ui.Fill(r, sel ? Color.Lerp(Ui.Row, Ui.Purple, 0.35f) : Ui.Hover(r) ? Ui.Btn : Ui.Row);
            if (sel) { Ui.Frame(r, Ui.Cyan); Ui.Fill(new Rect(r.x, r.y, 4f, r.height), Ui.Cyan); }
            Ui.Label(new Rect(14f, r.y + 6f, rw - 150f, 26f), (m.Dirty ? "* " : "") + m.Name, m.Enabled ? Ui.Text : Ui.Muted, 17, TextAnchor.MiddleLeft, false, true);
            string sub = m.Other ? $"{m.SettingCount} settings" : (m.Version.Length > 0 ? "v" + m.Version + "   " : "") + m.Status;
            Ui.Label(new Rect(14f, r.y + 31f, rw - 80f, 20f), sub, StatusColor(m), 14);
            if (Counts.TryGetValue(m, out var c) && c.w + c.e > 0)
            {
                float bx = sw.x - 8f;
                if (c.e > 0) bx = Badge(bx, r.y + 9f, c.e + "!", Ui.Bad);
                if (c.w > 0) Badge(bx, r.y + 9f, c.w + "!", Ui.Warn);
            }
            if (!m.Other) Ui.Switch(sw, m.Enabled, m.CanToggle);
        }
        Ui.EndScroll(inner, ListScroll, y + ListScroll.Pos);

        var page = new Rect(list.xMax + 16f, body.y, body.width - list.width - 16f, body.height);
        Ui.Fill(page, Ui.Panel);
        if (Selected != null) DrawPage(page, Selected);
    }

    private static float Badge(float right, float y, string t, Color c)
    {
        float w = Ui.Width(t, 13, true) + 12f;
        var r = new Rect(right - w, y, w, 20f);
        Ui.Fill(r, Ui.A(c, 0.2f)); Ui.Frame(r, c);
        Ui.Label(r, t, c, 13, TextAnchor.MiddleCenter, false, true);
        return r.x - 6f;
    }

    private static void DrawPage(Rect page, ModEntry m)
    {
        float x = page.x + 22f, w = page.width - 44f, y = page.y + 16f;
        Ui.Label(new Rect(x, y, w - 220f, 36f), m.Name, Ui.Cyan, 28, TextAnchor.MiddleLeft, false, true);
        string meta = m.Other ? "Settings that could not be matched to a mod." : string.Join("   |   ", Parts(m));
        Ui.Label(new Rect(x, y + 38f, w - 220f, 22f), meta, Ui.Muted, 15);
        if (!m.Other)
        {
            var sw = new Rect(x + w - 44f, y + 6f, 44f, 30f);
            Ui.Label(new Rect(sw.x - 190f, sw.y, 180f, 30f), m.Status, StatusColor(m), 16, TextAnchor.MiddleRight, false, true);
            bool v = Ui.Switch(sw, m.Enabled, m.CanToggle);
            if (v != m.Enabled) _later = () => Toggle(m, v);
        }
        y += 74f;

        if (!m.Other)
        {
            string link = Links.Get(m);
            Ui.Label(new Rect(x, y, 100f, 34f), "Nexus link", Ui.Muted, 15);
            Ui.Field(LinkId, new Rect(x + 100f, y, w - 290f, 34f), LinkEdit, SaveLink, 300, "Paste a https://www.nexusmods.com/... link (Ctrl+V)");
            string label = link.Length == 0 || Links.IsNexus(link) ? "Open on Nexus" : "Open link";
            if (Ui.Button(new Rect(x + w - 178f, y, 178f, 34f), label, false, true, 15, Ui.Cyan))
                _later = () => { string l = Links.Get(m); if (l.Length > 0) Links.Open(l); else Note("Add a link first.", Ui.Warn); };
            y += 48f;
        }
        Ui.Fill(new Rect(x, y, w, 1f), Ui.A(Ui.Purple, 0.5f));
        y += 10f;

        bool has = m.SettingCount > 0;
        var area = new Rect(x, y, w + 12f, page.yMax - y - (has ? 66f : 16f));
        Ui.BeginScroll(area, PageScroll);
        float cy = -PageScroll.Pos, cw = area.width - 22f;
        if (m.Error.Length > 0)
        {
            float eh = Mathf.Min(300f, Ui.Height(m.Error, cw - 24f, 15));
            var er = new Rect(0, cy, cw, eh + 54f);
            Ui.Fill(er, Ui.A(Ui.Bad, 0.12f)); Ui.Frame(er, Ui.Bad);
            Ui.Label(new Rect(12f, cy + 8f, cw - 24f, 24f), "This mod failed to load", Ui.Bad, 17, TextAnchor.MiddleLeft, false, true);
            Ui.Label(new Rect(12f, cy + 40f, cw - 24f, eh), m.Error, Ui.Text, 15, TextAnchor.UpperLeft, true);
            cy += er.height + 12f;
        }
        else if (!has)
            Ui.Label(new Rect(0, cy + 20f, cw, 30f), m.Loaded ? "This mod has no settings." : "Turn this mod on and restart to see its settings.", Ui.Muted, 17, TextAnchor.MiddleCenter);

        foreach (var g in m.Groups)
        {
            if (g.Json != null) { Ui.Label(new Rect(0, cy, cw, 26f), $"From {g.Title}. Changes apply after a restart.", Ui.Warn, 15); cy += 30f; }
            string sec = null;
            foreach (var s in g.Items)
            {
                string title = s.Section.Length > 0 ? s.Section : m.Groups.Count > 1 ? g.Title : "";
                if (title != sec && title.Length > 0)
                {
                    cy += 8f;
                    Ui.Label(new Rect(2f, cy, cw, 28f), title.ToUpperInvariant(), Ui.Purple, 16, TextAnchor.MiddleLeft, false, true);
                    float tw = Ui.Width(title.ToUpperInvariant(), 16, true) + 14f;
                    Ui.Fill(new Rect(tw, cy + 14f, cw - tw, 1f), Ui.A(Ui.Purple, 0.4f));
                    cy += 34f;
                }
                sec = title;
                cy += DrawSetting(s, cy, cw, area.height) + 6f;
            }
        }
        Ui.EndScroll(area, PageScroll, cy + PageScroll.Pos);

        if (!has) return;
        float fy = page.yMax - 54f;
        bool dirty = m.Dirty || Ui.Focus is Setting f && m.Groups.Exists(g => g.Items.Contains(f));
        if (Ui.Button(new Rect(x + w - 140f, fy, 140f, 38f), "Save", dirty, dirty, 17)) _later = () => Save(m.Groups);
        if (Ui.Button(new Rect(x + w - 292f, fy, 140f, 38f), "Undo", false, dirty, 17)) _later = () => Undo(m.Groups);
        bool master = Settings.HasMasterReset(m);
        float rw = master ? 220f : _confirmReset ? 220f : 140f;
        if (Ui.Button(new Rect(x, fy, rw, 38f), _confirmReset ? "Click again to reset" : master ? "Master Default Reset" : "Reset all", _confirmReset, true, 16, Ui.Bad))
        {
            if (_confirmReset) { _confirmReset = false; _later = () => ResetAll(m); } else _confirmReset = true;
        }
        var hint = new Rect(x + rw + 12f, fy, w - rw - 316f, 38f);
        if (_confirmReset && master) Ui.Label(hint, "Restores and saves all defaults", Ui.Bad, 15);
        else if (dirty) Ui.Label(hint, "Unsaved changes", Ui.Warn, 15, TextAnchor.MiddleRight);
    }

    private static List<string> Parts(ModEntry m)
    {
        var p = new List<string>();
        if (m.Version.Length > 0) p.Add("Version " + m.Version);
        if (m.Author.Length > 0) p.Add("by " + m.Author);
        p.Add(m.Rel);
        return p;
    }

    private static float DrawSetting(Setting s, float y, float w, float view)
    {
        float ctl = Mathf.Min(470f, w * 0.5f), lw = w - ctl - 110f;
        string desc = s.Desc, clash = s.Kind == Kind.Key ? Clash(s) : "";
        float dh = Ui.Height(desc, lw, 14), ch = Ui.Height(clash, lw, 14);
        float h = Mathf.Max(52f, 40f + dh + (ch > 0 ? ch + 4f : 0f));
        if (y + h < 0 || y > view) return h;
        var r = new Rect(0, y, w, h);
        Ui.Fill(r, Ui.Row);
        if (s.Dirty) Ui.Fill(new Rect(0, y, 4f, h), Ui.Warn);
        float ly = dh + ch > 0 ? y + 8f : y + (h - 24f) / 2f;
        Ui.Label(new Rect(14f, ly, lw, 24f), s.Label, Ui.Text, 17, TextAnchor.MiddleLeft, false, true);
        if (dh > 0) Ui.Label(new Rect(14f, ly + 26f, lw, dh), desc, Ui.Muted, 14, TextAnchor.UpperLeft, true);
        if (ch > 0) Ui.Label(new Rect(14f, ly + 28f + dh, lw, ch), clash, Ui.Warn, 14, TextAnchor.UpperLeft, true);

        var c = new Rect(w - ctl - 84f, y + (h - 32f) / 2f, ctl, 32f);
        DrawControl(s, c);
        if (s.Kind != Kind.ReadOnly && Ui.Button(new Rect(w - 72f, c.y, 62f, 32f), "Reset", false, !s.IsDefault, 13))
        { s.Value = s.Default; _clashDirty = true; }
        return h;
    }

    private static void DrawControl(Setting s, Rect c)
    {
        switch (s.Kind)
        {
            case Kind.Bool:
            {
                bool v = (bool)s.Value;
                var t = new Rect(c.xMax - 90f, c.y, 90f, c.height);
                bool n = Ui.Tick(t, v);
                Ui.Label(new Rect(t.x + 36f, c.y, 60f, c.height), v ? "On" : "Off", v ? Ui.Cyan : Ui.Muted, 16);
                if (n != v) s.Set(n);
                break;
            }
            case Kind.Number:
            {
                double v = (double)s.Value;
                if (Ui.Button(new Rect(c.x, c.y, 32f, 32f), "-", false, true, 20)) s.Set(Nudge(s, v, -1));
                float sw = c.width - 32f * 2 - 100f - 44f;
                float f = (float)((v - s.Min) / (s.Max - s.Min));
                float nf = Ui.Slider(s, new Rect(c.x + 48f, c.y, sw, 32f), f, out bool moved, out int wheel);
                if (moved) s.Set(Math.Max(s.Min, Math.Min(s.Max, s.Snap(s.Min + nf * (s.Max - s.Min)))));
                if (wheel != 0) s.Set(Nudge(s, v, wheel));
                if (Ui.Button(new Rect(c.x + 64f + sw, c.y, 32f, 32f), "+", false, true, 20)) s.Set(Nudge(s, v, 1));
                string shown = s.Format(s.Value);
                Ui.Field(s, new Rect(c.xMax - 100f, c.y, 100f, 32f), shown, t =>
                {
                    if (t == shown) return;
                    if (double.TryParse(t.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double d)) s.Set(d);
                    else Note($"\"{t}\" is not a number.", Ui.Bad);
                }, 16, "", true, TextAnchor.MiddleCenter);
                break;
            }
            case Kind.Choice:
            {
                int n = s.Choices.Length;
                int i = Array.FindIndex(s.Choices, o => string.Equals(o, (string)s.Value, StringComparison.OrdinalIgnoreCase));
                var r = new Rect(c.xMax - 320f, c.y, 320f, 32f);
                int step = 0;
                if (Ui.Button(new Rect(r.x, r.y, 36f, 32f), "<", false, n > 1, 18)) step = -1;
                var mid = new Rect(r.x + 40f, r.y, r.width - 80f, 32f);
                Ui.Fill(mid, Ui.Bg); Ui.Frame(mid, Ui.A(Ui.Purple, 0.45f));
                Ui.Label(mid, s.Format(s.Value), Ui.Cyan, 16, TextAnchor.MiddleCenter);
                if (n > 1 && Ui.Click(mid)) step = 1;
                if (Ui.Button(new Rect(r.xMax - 36f, r.y, 36f, 32f), ">", false, n > 1, 18)) step = 1;
                if (step != 0 && n > 0) s.Set(s.Choices[((i < 0 ? (step > 0 ? -1 : 0) : i) + step + n) % n]);
                break;
            }
            case Kind.Key:
                DrawKey(s, new Rect(c.xMax - 320f, c.y, 320f, 32f));
                break;
            case Kind.Text:
                Ui.Field(s, c, (string)s.Value, t => s.Set(t), s.MaxLength, "(empty)");
                break;
            default:
                Ui.Label(c, s.Format(s.Value), Ui.Muted, 15, TextAnchor.MiddleRight);
                break;
        }
    }

    public static double Nudge(Setting s, double v, int dir)
    {
        double n = Math.Round(s.Snap(v) + dir * s.Step, 6);
        if (!s.HardLimits && s.Min >= 0 && n < 0) n = 0;
        return n;
    }

    private static void DrawKey(Setting s, Rect r)
    {
        bool cap = Capturing == s;
        if (Ui.Button(new Rect(r.x, r.y, r.width - 76f, r.height), cap ? "Press a key..." : s.Format(s.Value), cap, true, 16, Ui.Cyan))
            Capturing = cap ? null : s;
        if (Ui.Button(new Rect(r.xMax - 70f, r.y, 70f, r.height), "Clear", false, !Hotkeys.Unbound(s.Value as string), 14))
        { Hotkeys.Assign(s, KeyCode.None); Capturing = null; _clashDirty = true; }
    }

    // ---------- Hotkeys tab ----------

    private static void DrawKeys(Rect body)
    {
        Ui.Fill(body, Ui.Panel);
        float x = body.x + 22f, w = body.width - 44f, y = body.y + 14f;
        int clashes = 0; bool dirty = false;
        foreach (var k in _keys) { if (Clash(k.Setting).Length > 0) clashes++; if (k.Setting.Dirty) dirty = true; }
        Ui.Label(new Rect(x, y, w, 30f), clashes > 0 ? $"{clashes} hotkey{(clashes == 1 ? " shares" : "s share")} a key with something else." : "No hotkey clashes found.", clashes > 0 ? Ui.Warn : Ui.Good, 17);
        y += 40f;
        var area = new Rect(x, y, w + 12f, body.yMax - y - 66f);
        Ui.BeginScroll(area, KeyScroll);
        float cy = -KeyScroll.Pos, cw = area.width - 22f;
        if (_keys.Count == 0) Ui.Label(new Rect(0, 20f, cw, 30f), "None of your mods have hotkeys.", Ui.Muted, 17, TextAnchor.MiddleCenter);
        foreach (var k in _keys)
        {
            var s = k.Setting; string clash = Clash(s);
            float tw = cw - 980f;
            string info = clash.Length > 0 ? clash : s.Desc;
            float ih = Ui.Height(info, tw, 14), h = Mathf.Max(50f, ih + 20f);
            if (cy + h >= 0 && cy <= area.height)
            {
                Ui.Fill(new Rect(0, cy, cw, h), Ui.Row);
                if (s.Dirty) Ui.Fill(new Rect(0, cy, 4f, h), Ui.Warn);
                Ui.Label(new Rect(14f, cy, 250f, h), k.Mod.Name, Ui.Cyan, 16, TextAnchor.MiddleLeft, false, true);
                Ui.Label(new Rect(270f, cy, 270f, h), s.Label, Ui.Text, 16);
                Ui.Label(new Rect(550f, cy + (h - ih) / 2f, tw, ih), info, clash.Length > 0 ? Ui.Warn : Ui.Muted, 14, TextAnchor.UpperLeft, true);
                float by = cy + (h - 32f) / 2f;
                DrawKey(s, new Rect(cw - 410f, by, 320f, 32f));
                if (Ui.Button(new Rect(cw - 76f, by, 64f, 32f), "Reset", false, !s.IsDefault, 13)) { s.Value = s.Default; _clashDirty = true; }
            }
            cy += h + 6f;
        }
        Ui.EndScroll(area, KeyScroll, cy + KeyScroll.Pos);
        float fy = body.yMax - 54f;
        if (Ui.Button(new Rect(x + w - 140f, fy, 140f, 38f), "Save", dirty, dirty, 17)) _later = () => Save(null);
        if (Ui.Button(new Rect(x + w - 292f, fy, 140f, 38f), "Undo", false, dirty, 17)) _later = () => Undo(null);
        Ui.Label(new Rect(x, fy, 700f, 38f), "Click a key, then press the new one. Esc cancels.", Ui.Muted, 15);
    }

    // ---------- Log tab ----------

    private static void DrawLog(Rect body)
    {
        Ui.Fill(body, Ui.Panel);
        float x = body.x + 22f, w = body.width - 44f, y = body.y + 16f;
        int i = LogMod == null ? -1 : _logMods.IndexOf(LogMod), step = 0;
        if (Ui.Button(new Rect(x, y, 36f, 34f), "<", false, true, 18)) step = -1;
        var mid = new Rect(x + 40f, y, 260f, 34f);
        Ui.Fill(mid, Ui.Bg); Ui.Frame(mid, Ui.A(Ui.Purple, 0.45f));
        Ui.Label(mid, LogMod == null ? "All mods" : LogMod.Name, Ui.Cyan, 16, TextAnchor.MiddleCenter);
        if (Ui.Click(mid)) step = 1;
        if (Ui.Button(new Rect(mid.xMax + 4f, y, 36f, 34f), ">", false, true, 18)) step = 1;
        if (step != 0)
        {
            int n = _logMods.Count + 1; i = ((i + 1 + step) % n + n) % n - 1;
            LogMod = i < 0 ? null : _logMods[i]; FilterLog();
        }
        string[] levels = { "All", "Warnings + errors", "Errors only" };
        float lx = x + 370f;
        for (int l = 0; l < 3; l++)
        {
            float bw = l == 1 ? 180f : 120f;
            if (Ui.Button(new Rect(lx, y, bw, 34f), levels[l], LogLevel == l, true, 15)) { LogLevel = l; FilterLog(); }
            lx += bw + 8f;
        }
        if (Ui.Button(new Rect(x + w - 120f, y, 120f, 34f), "Copy", false, _log.Count > 0, 15)) CopyLog();
        if (Ui.Button(new Rect(x + w - 250f, y, 120f, 34f), "Refresh", false, true, 15)) _later = LoadLog;

        var box = new Rect(x, y + 50f, w, body.yMax - y - 66f);
        Ui.Fill(box, Ui.Bg);
        var area = new Rect(box.x + 10f, box.y + 8f, box.width - 14f, box.height - 16f);
        Ui.BeginScroll(area, LogScroll);
        const float rh = 24f;
        int first = Mathf.Max(0, (int)(LogScroll.Pos / rh)), last = Mathf.Min(_log.Count, first + (int)(area.height / rh) + 2);
        for (int n = first; n < last; n++)
        {
            var l = _log[n]; float ly = n * rh - LogScroll.Pos;
            Color c = l.Level == Level.Error ? Ui.Bad : l.Level == Level.Warning ? Ui.Warn : Ui.Text;
            Ui.Label(new Rect(0, ly, 80f, rh), l.Time, Ui.Dim, 14);
            Ui.Label(new Rect(84f, ly, 190f, rh), l.Source, l.Mod != null ? Ui.Cyan : Ui.Purple, 14);
            int nl = l.Text.IndexOf('\n');
            Ui.Label(new Rect(284f, ly, area.width - 300f, rh), nl < 0 ? l.Text : l.Text.Substring(0, nl) + " ...", c, 14);
        }
        if (_log.Count == 0) Ui.Label(new Rect(0, 20f, area.width, 30f), "No log lines match this filter.", Ui.Muted, 17, TextAnchor.MiddleCenter);
        Ui.EndScroll(area, LogScroll, _log.Count * rh);
    }
}
