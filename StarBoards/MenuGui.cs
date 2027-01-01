using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Il2Cpp;
using Il2CppStarTruckSaveData;
using UnityEngine;
using Key = UnityEngine.InputSystem.Key;

namespace StarBoards;

internal static class MenuGui
{
    private static readonly int[] DayChoices = { 0, 3, 7, 14, 30 };
    private static readonly Color Accent = new Color(1f, 0.62f, 0.15f, 1f);

    private static bool _visible, _confirmClear, _keysChecked, _previewLong;
    private static int _closeFrame = -1, _page;
    private static string _note = "", _lastError = "", _previewFile;
    private static PauseController _pause;
    private static Il2CppSystem.Object _pauser;
    private static CursorLockMode _lock;
    private static bool _cursor;
    private static float _scale = 1f;

    public static bool Visible => _visible;
    public static bool SuppressPauseInput => _visible || _closeFrame == Time.frameCount;

    public static void Tick()
    {
        if (_visible && !BoardRenderer.InGame) { Close(); return; }
        if (!_keysChecked && BoardRenderer.InGame) CheckKey();
        if (Input.GetKeyDown(ModConfig.MenuKey.Value)) Toggle();
        else if (_visible && Input.GetKeyDown(KeyCode.Escape)) { _closeFrame = Time.frameCount; Close(); }
        Hold();
    }

    public static void Toggle() { if (_visible) Close(); else Open(); }

    private static void Open()
    {
        if (!BoardRenderer.InGame) return;
        // Leave the key alone while the game is paused, which includes other mods' menus with text fields.
        if (Time.timeScale == 0f) return;
        try
        {
            _pause = UnityEngine.Object.FindObjectOfType<PauseController>();
            if (_pause != null && _pause.GameIsPaused()) { _pause = null; return; }
        }
        catch { _pause = null; }
        _visible = true;
        _confirmClear = false;
        _note = "";
        _cursor = Cursor.visible;
        _lock = Cursor.lockState;
        _scale = Time.timeScale > 0f ? Time.timeScale : 1f;
        try
        {
            _pauser = GameSettings.instance;
            if (_pause != null && _pauser != null) _pause.AddPauser(_pauser);
        }
        catch (Exception ex) { Log.Warn("Could not pause the game: " + ex.Message); }
        Hold();
    }

    private static void Close()
    {
        if (!_visible) return;
        _visible = false;
        try { if (_pause != null && _pauser != null) _pause.RemovePauser(_pauser); }
        catch (Exception ex) { Log.Warn("Could not resume the game: " + ex.Message); }
        _pause = null;
        _pauser = null;
        Time.timeScale = _scale;
        Cursor.visible = _cursor;
        Cursor.lockState = _lock;
        ModConfig.Save();
    }

    public static void Hold()
    {
        if (!_visible) return;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
        if (Time.timeScale != 0f) Time.timeScale = 0f;
    }

    private static void CheckKey()
    {
        try
        {
            if (!ControlBindings.ready || ControlBindings.instance == null) return;
            _keysChecked = true;
            string n = ModConfig.MenuKey.Value.ToString();
            if (n.StartsWith("Alpha")) n = "Digit" + n.Substring(5);
            else if (n.StartsWith("Keypad")) n = "Numpad" + n.Substring(6);
            if (!Enum.TryParse(n, true, out Key key)) return;
            var hits = new List<string>();
            foreach (var p in typeof(ControlBindings).GetProperties(BindingFlags.Public | BindingFlags.Static))
            {
                if (p.PropertyType != typeof(ControlBindingState)) continue;
                var kb = (p.GetValue(null) as ControlBindingState)?.keyBinding;
                if (kb != null && kb.type == ControlBindingType.KEY && kb.id == (int)key) hits.Add(p.Name);
            }
            if (hits.Count > 0) Log.Warn($"Menu key {ModConfig.MenuKey.Value} is also bound to {string.Join(", ", hits)} in the game. Change MenuKey in UserData/StarBoards.cfg.");
        }
        catch { _keysChecked = true; }
    }

    public static void Draw()
    {
        if (!_visible) return;
        var skin = GUI.skin;
        int lf = skin.label.fontSize, bf = skin.button.fontSize;
        skin.label.fontSize = 16;
        skin.button.fontSize = 16;
        try { DrawWindow(); _lastError = ""; }
        catch (Exception ex) { if (_lastError != ex.Message) { _lastError = ex.Message; Log.Error("Menu draw failed", ex); } }
        finally
        {
            skin.label.fontSize = lf;
            skin.button.fontSize = bf;
            GUI.color = Color.white;
            GUI.contentColor = Color.white;
        }
    }

    private static void Fill(Rect r, Color c)
    {
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    private static void Text(float x, float y, float w, string s, Color? c = null)
    {
        GUI.contentColor = c ?? Color.white;
        GUI.Label(new Rect(x, y, w, 26f), s);
        GUI.contentColor = Color.white;
    }

    private static void DrawWindow()
    {
        float w = Mathf.Min(720f, Screen.width - 40f), h = Mathf.Min(720f, Screen.height - 40f);
        var win = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
        Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, 0.6f));
        Fill(new Rect(win.x - 2, win.y - 2, w + 4, h + 4), Accent);
        Fill(win, new Color(0.07f, 0.07f, 0.09f, 1f));

        float x = win.x + 20f, cw = w - 40f, y = win.y + 14f;
        Text(x, y, cw, "STARBOARDS", Accent);
        y += 30f;
        string zone = BoardRenderer.ZoneName.Length > 0 ? "   ·   " + BoardRenderer.ZoneName : "";
        Text(x, y, cw, $"Sector: {BoardRenderer.SectorName}{zone}");
        y += 24f;
        int total = BoardRenderer.Boards.Count;
        Text(x, y, cw, total == 0 ? "This sector has no billboards." : $"Billboards here: {total}   ·   Showing your images: {BoardRenderer.ShownCount}");
        y += 36f;

        bool always = ModConfig.Mode.Value == BoardMode.Always;
        if (Row(x, ref y, cw, "Mode", always ? "Always" : "Handyman"))
        {
            ModConfig.Mode.Value = always ? BoardMode.Handyman : BoardMode.Always;
            Changed();
        }
        Text(x, y, cw, always ? "Every billboard shows your images." : "Your images go up on billboards you fill in Handyman Paste Jobs.", new Color(0.75f, 0.75f, 0.75f));
        y += 32f;

        int days = ModConfig.KeepDays.Value;
        if (Row(x, ref y, cw, "Finished billboards last", days <= 0 ? "Permanently" : days + " in-game days"))
        {
            int i = Array.IndexOf(DayChoices, days);
            ModConfig.KeepDays.Value = DayChoices[(i + 1) % DayChoices.Length];
            Changed();
        }
        bool fill = ModConfig.Fit.Value == ImageFit.Fill;
        if (Row(x, ref y, cw, "Image fit", fill ? "Fill (trim edges)" : "Fit (whole image)"))
        {
            ModConfig.Fit.Value = fill ? ImageFit.Fit : ImageFit.Fill;
            ModConfig.Save();
            BoardRenderer.Reload();
        }
        y += 8f;

        var files = ImageLibrary.Files;
        float ph = Mathf.Max(120f, win.yMax - y - 135f);
        if (files.Count == 0)
        {
            Text(x, y, cw, "No images found. Billboards keep the game's artwork.");
            y += 26f;
            Text(x, y, cw, "Add JPG or PNG files to " + Short(ImageLibrary.SectorDir));
            y += ph - 26f;
        }
        else
        {
            _page = Mathf.Clamp(_page, 0, files.Count - 1);
            if (_previewFile != files[_page]) { _previewFile = files[_page]; _previewLong = ImageLibrary.IsLong(ImageLibrary.AspectOf(_previewFile)); }
            Text(x, y, cw, $"Images from {ImageLibrary.SourceLabel}   ·   {_page + 1} of {files.Count}: {Path.GetFileName(files[_page])}");
            y += 28f;
            float aspect = _previewLong ? 2.78f : 1.89f;
            float bw = Mathf.Min(cw, (ph - 66f) * aspect), bh = bw / aspect;
            var area = new Rect(x + (cw - bw) / 2f, y, bw, bh);
            Fill(area, Color.black);
            var tex = ImageLibrary.Preview(files[_page], aspect);
            if (tex != null) GUI.DrawTexture(area, tex, ScaleMode.StretchToFill, false);
            else Text(area.x + 10, area.y + 10, bw, "This image could not be loaded.");
            y += ph - 60f;
            if (GUI.Button(new Rect(x, y, 90, 30), "< Prev")) _page = (_page + files.Count - 1) % files.Count;
            if (GUI.Button(new Rect(x + 96, y, 90, 30), "Next >")) _page = (_page + 1) % files.Count;
            if (GUI.Button(new Rect(x + cw - 220, y, 220, 30), _previewLong ? "Preview: long board" : "Preview: short board")) _previewLong = !_previewLong;
            y += 32f;
        }
        y += 10f;

        float half = (cw - 10f) / 2f;
        if (GUI.Button(new Rect(x, y, half, 32), "Reload image folders"))
        {
            BoardRenderer.Reload();
            _confirmClear = false;
            _note = $"Reloaded {ImageLibrary.Files.Count} image(s).";
        }
        int done = BoardStore.Count;
        string clear = _confirmClear ? "Click again to clear all" : $"Clear finished billboards ({done})";
        if (GUI.Button(new Rect(x + half + 10, y, half, 32), clear))
        {
            if (done == 0) _note = "There are no finished billboards in this save.";
            else if (!_confirmClear) { _confirmClear = true; _note = "This clears finished billboards in every sector for this save."; }
            else { BoardStore.Clear(); BoardRenderer.Refresh(); _confirmClear = false; _note = "Cleared. This takes effect for good the next time the game saves."; }
        }
        y += 40f;
        Text(x, y, cw, _note.Length > 0 ? _note : "Images for this sector: " + Short(ImageLibrary.SectorDir), new Color(0.75f, 0.75f, 0.75f));
        Text(x, win.yMax - 34f, cw, $"{ModConfig.MenuKey.Value} or Esc to close", new Color(0.6f, 0.6f, 0.6f));
        if (GUI.Button(new Rect(x + cw - 110, win.yMax - 40f, 110, 30), "Close")) Close();
    }

    private static string Short(string dir) => "UserData/StarBoards/" + dir.Substring(Math.Min(dir.Length, ImageLibrary.Root.Length + 1)).Replace('\\', '/');

    private static void Changed()
    {
        ModConfig.Save();
        BoardRenderer.Refresh();
    }

    private static bool Row(float x, ref float y, float w, string label, string value)
    {
        Text(x, y + 3, w - 240, label);
        bool hit = GUI.Button(new Rect(x + w - 240, y, 240, 30), value);
        y += 36f;
        return hit;
    }
}
