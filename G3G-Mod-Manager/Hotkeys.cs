using System;
using System.Collections.Generic;
using System.Reflection;
using Il2Cpp;
using Il2CppStarTruckSaveData;
using UnityEngine;
using Key = UnityEngine.InputSystem.Key;

namespace G3GModManager;

internal sealed class HotkeyRow { public ModEntry Mod; public Setting Setting; }

internal static class Hotkeys
{
    private static Dictionary<int, List<string>> _game;
    private static KeyCode[] _codes;

    public static List<HotkeyRow> Rows()
    {
        var rows = new List<HotkeyRow>();
        foreach (var m in ModCatalog.Mods)
            foreach (var g in m.Groups)
                foreach (var s in g.Items)
                    if (s.Kind == Kind.Key) rows.Add(new HotkeyRow { Mod = m, Setting = s });
        return rows;
    }

    public static void Forget() => _game = null;

    public static bool Unbound(string k) => string.IsNullOrEmpty(k) || k.Equals("None", StringComparison.OrdinalIgnoreCase);

    public static string Pretty(string k)
    {
        if (Unbound(k)) return "None";
        if (k.StartsWith("Alpha") && k.Length == 6) return k.Substring(5);
        if (k == "BackQuote") return "` (BackQuote)";
        return Settings.Pretty(k);
    }

    // The key pressed this frame, or KeyCode.None.
    public static KeyCode Pressed()
    {
        if (!Input.anyKeyDown) return KeyCode.None;
        _codes ??= (KeyCode[])Enum.GetValues(typeof(KeyCode));
        foreach (var c in _codes)
        {
            if (c == KeyCode.None || c >= KeyCode.Mouse0) continue;
            if (Input.GetKeyDown(c)) return c;
        }
        return KeyCode.None;
    }

    // Stores a pressed key in the form the setting uses.
    public static bool Assign(Setting s, KeyCode c)
    {
        if (s.Type != null && s.Type.FullName == "UnityEngine.InputSystem.Key")
        {
            if (c == KeyCode.None) { s.Set("None"); return true; }
            if (!TryMap(c, out var k)) return false;
            s.Set(k.ToString()); return true;
        }
        s.Set(c.ToString());
        return true;
    }

    private static bool Code(Setting s, out KeyCode c)
    {
        string v = s.Value as string ?? "";
        c = KeyCode.None;
        if (Unbound(v)) return false;
        if (s.Type != null && s.Type.FullName == "UnityEngine.InputSystem.Key")
        {
            if (v.StartsWith("Digit")) v = "Alpha" + v.Substring(5);
            else if (v.StartsWith("Numpad")) v = "Keypad" + v.Substring(6);
            else if (v == "Enter") v = "Return";
            else if (v == "LeftCtrl") v = "LeftControl";
            else if (v == "RightCtrl") v = "RightControl";
        }
        return Enum.TryParse(v, true, out c) && c != KeyCode.None;
    }

    public static string Clash(Setting s, List<HotkeyRow> rows)
    {
        if (!Code(s, out var c)) return "";
        var hits = new List<string>();
        foreach (var r in rows)
            if (r.Setting != s && r.Mod.Enabled && Code(r.Setting, out var o) && o == c) hits.Add($"{r.Mod.Name} ({r.Setting.Label})");
        string text = hits.Count > 0 ? "Also used by " + string.Join(", ", hits) + "." : "";
        string game = GameClash(c);
        if (game.Length > 0) text += (text.Length > 0 ? " " : "") + "Bound in the game to " + game + ".";
        return text;
    }

    private static string GameClash(KeyCode c)
    {
        if (!TryMap(c, out var key)) return "";
        if (_game == null)
        {
            try
            {
                if (!ControlBindings.ready || ControlBindings.instance == null) return "";
                var map = new Dictionary<int, List<string>>();
                foreach (var p in typeof(ControlBindings).GetProperties(BindingFlags.Public | BindingFlags.Static))
                {
                    if (p.PropertyType != typeof(ControlBindingState)) continue;
                    try
                    {
                        var b = (p.GetValue(null) as ControlBindingState)?.keyBinding;
                        if (b == null || b.type != ControlBindingType.KEY) continue;
                        if (!map.TryGetValue(b.id, out var l)) map[b.id] = l = new List<string>();
                        l.Add(Settings.Pretty(p.Name));
                    }
                    catch { }
                }
                _game = map;
            }
            catch (Exception ex) { Log.Warn("Could not read game key bindings: " + ex.Message); _game = new Dictionary<int, List<string>>(); }
        }
        return _game.TryGetValue((int)key, out var hits) ? string.Join(", ", hits) : "";
    }

    private static bool TryMap(KeyCode code, out Key key)
    {
        string n = code.ToString();
        if (n.StartsWith("Alpha")) n = "Digit" + n.Substring(5);
        else if (n.StartsWith("Keypad")) n = "Numpad" + n.Substring(6);
        switch (code)
        {
            case KeyCode.Return: n = "Enter"; break;
            case KeyCode.BackQuote: n = "Backquote"; break;
            case KeyCode.LeftControl: n = "LeftCtrl"; break;
            case KeyCode.RightControl: n = "RightCtrl"; break;
            case KeyCode.LeftAlt: n = "LeftAlt"; break;
        }
        return Enum.TryParse(n, out key) && key != Key.None;
    }
}
