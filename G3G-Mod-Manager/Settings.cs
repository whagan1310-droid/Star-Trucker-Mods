using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;

namespace G3GModManager;

internal enum Kind { Bool, Number, Choice, Key, Text, ReadOnly }

internal sealed class Setting
{
    public SettingsGroup Group;
    public string Id = "", Label = "", Desc = "", Section = "";
    public Kind Kind;
    public Type Type;
    public object Value, Saved, Default;
    public double Min, Max, Step;
    public bool Integer, HardLimits;
    public int MaxLength = 400;
    public int Order = 1000;
    public string[] Choices, ChoiceLabels;
    public MelonPreferences_Entry Entry;
    public Action<Setting> AfterSave;

    public bool Dirty => !Equals(Value, Saved);
    public bool IsDefault => Default == null || Equals(Value, Default);

    public void Set(object v)
    {
        if (Kind == Kind.Number && v is double d)
        {
            if (double.IsNaN(d) || double.IsInfinity(d)) return;
            if (HardLimits) d = Math.Max(Min, Math.Min(Max, d));
            if (Integer) d = Math.Round(d);
            v = d;
        }
        if (v is string s && s.Length > MaxLength) v = s.Substring(0, MaxLength);
        Value = v;
    }

    public void Range(double min, double max, double step = 0, bool hard = true)
    {
        Min = min; Max = max; HardLimits = hard;
        Step = step > 0 ? step : NiceStep((max - min) / 100.0, Integer);
    }

    public static double NiceStep(double raw, bool integer)
    {
        if (raw <= 0) return integer ? 1 : 0.1;
        double p = Math.Pow(10, Math.Floor(Math.Log10(raw))), f = raw / p;
        double s = (f < 1.5 ? 1 : f < 3.5 ? 2 : f < 7.5 ? 5 : 10) * p;
        return integer ? Math.Max(1, Math.Round(s)) : s;
    }

    public double Snap(double v)
    {
        if (Step <= 0) return v;
        return Math.Round(Math.Round((v - Min) / Step) * Step + Min, 6);
    }

    public void Choose(params string[] c) { Kind = Kind.Choice; Choices = c; ChoiceLabels = c; }

    public string Format(object v)
    {
        if (v == null) return "";
        if (v is double d) return Integer ? ((long)d).ToString(CultureInfo.InvariantCulture) : d.ToString("0.###", CultureInfo.InvariantCulture);
        if (Kind == Kind.Choice && Choices != null)
        {
            int i = Array.FindIndex(Choices, c => string.Equals(c, v.ToString(), StringComparison.OrdinalIgnoreCase));
            if (i >= 0) return ChoiceLabels[i];
        }
        if (Kind == Kind.Key) return Hotkeys.Pretty(v.ToString());
        return v.ToString();
    }
}

internal sealed class SettingsGroup
{
    public string Id = "", Title = "", File = "";
    public MelonPreferences_Category Category;
    public JsonObject Json;
    public MelonPreferences_Entry MasterReset;
    public readonly List<Setting> Items = new List<Setting>();
    public bool Dirty { get { foreach (var s in Items) if (s.Dirty) return true; return false; } }
    public Setting Find(string id) => Items.Find(s => s.Id == id);
}

internal static class Settings
{
    public static bool RestartNeeded;
    private static readonly List<SettingsGroup> All = new List<SettingsGroup>();
    private static readonly Regex Tags = new Regex("<[^>]+>");

    public static bool AnyDirty { get { foreach (var g in All) if (g.Dirty) return true; return false; } }

    public static void Refresh()
    {
        if (AnyDirty) return;
        All.Clear();
        ModCatalog.Mods.RemoveAll(m => m.Other);
        foreach (var m in ModCatalog.Mods) m.Groups.Clear();
        ModEntry other = null;

        var owners = FindOwners();
        foreach (var cat in MelonPreferences.Categories.ToArray())
        {
            try
            {
                if (cat == null || cat.IsHidden || cat.Entries.Count == 0) continue;
                var g = FromCategory(cat);
                if (g.Items.Count == 0) continue;
                if (!owners.TryGetValue(cat, out var owner)) owner = Match(g);
                if (owner == null)
                {
                    if (other == null) { other = new ModEntry { Id = "_other", Name = "Other settings", Other = true, Enabled = true, Present = true }; ModCatalog.Mods.Add(other); }
                    owner = other;
                    foreach (var s in g.Items) s.Section = g.Title;
                }
                owner.Groups.Add(g); All.Add(g);
            }
            catch (Exception ex) { Log.Warn($"Could not read settings for {cat?.Identifier}: {ex.Message}"); }
        }

        try
        {
            foreach (var f in Directory.GetFiles(MelonEnvironment.UserDataDirectory, "*.json"))
            {
                string n = Norm(Path.GetFileNameWithoutExtension(f));
                var owner = ModCatalog.Mods.Find(m => m.Loaded && (Norm(m.Id) == n || Norm(m.AssemblyName) == n || Norm(m.Name) == n));
                if (owner == null) continue;
                try
                {
                    var g = FromJson(f);
                    if (g != null && g.Items.Count > 0) { owner.Groups.Add(g); All.Add(g); }
                }
                catch (Exception ex) { Log.Warn($"Could not read {Path.GetFileName(f)}: {ex.Message}"); }
            }
        }
        catch (Exception ex) { Log.Warn("Could not look for JSON settings: " + ex.Message); }
    }

    // ---------- Matching ----------

    private static Dictionary<MelonPreferences_Category, ModEntry> FindOwners()
    {
        var map = new Dictionary<MelonPreferences_Category, ModEntry>();
        const BindingFlags bf = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        foreach (var m in ModCatalog.Mods)
        {
            if (!m.Loaded || m.Assembly == null) continue;
            Type[] types;
            try { types = m.Assembly.GetTypes(); }
            catch (ReflectionTypeLoadException ex) { types = ex.Types; }
            catch { continue; }
            foreach (var t in types)
            {
                if (t == null || t.ContainsGenericParameters) continue;
                try
                {
                    foreach (var f in t.GetFields(bf | BindingFlags.Static | BindingFlags.Instance))
                    {
                        var ft = f.FieldType;
                        if (!typeof(MelonPreferences_Category).IsAssignableFrom(ft) && !typeof(MelonPreferences_Entry).IsAssignableFrom(ft)) continue;
                        object inst = f.IsStatic ? null : m.Instance;
                        if (!f.IsStatic && (inst == null || !t.IsInstanceOfType(inst))) continue;
                        var v = f.GetValue(inst);
                        var cat = v as MelonPreferences_Category ?? (v as MelonPreferences_Entry)?.Category;
                        if (cat != null && !map.ContainsKey(cat)) map[cat] = m;
                    }
                }
                catch { }
            }
        }
        return map;
    }

    private static ModEntry Match(SettingsGroup g)
    {
        string id = Norm(g.Id), title = Norm(g.Title), file = Norm(Path.GetFileNameWithoutExtension(g.File));
        if (file == "melonpreferences") file = "";
        foreach (var m in ModCatalog.Mods)
        {
            if (!m.Loaded) continue;
            foreach (var n in new[] { Norm(m.Id), Norm(m.AssemblyName), Norm(m.Name) })
                if (n.Length > 0 && (n == id || n == title || n == file)) return m;
        }
        foreach (var m in ModCatalog.Mods)
        {
            if (!m.Loaded) continue;
            foreach (var n in new[] { Norm(m.Id), Norm(m.AssemblyName), Norm(m.Name) })
                if (n.Length >= 5 && id.Length >= 5 && (n.StartsWith(id) || id.StartsWith(n))) return m;
        }
        return null;
    }

    public static string Norm(string s)
    {
        var sb = new StringBuilder();
        foreach (char c in s ?? "") if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
        return sb.ToString();
    }

    public static string Pretty(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        s = s.Replace('_', ' ').Trim();
        if (s.Contains(' ')) return s.Length > 1 && char.IsUpper(s[1]) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);
        var sb = new StringBuilder();
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (i > 0 && char.IsUpper(c) && (char.IsLower(s[i - 1]) || char.IsDigit(s[i - 1]) || (i + 1 < s.Length && char.IsLower(s[i + 1]) && char.IsUpper(s[i - 1])))) sb.Append(' ');
            sb.Append(i == 0 ? char.ToUpperInvariant(c) : c);
        }
        return sb.ToString();
    }

    private static string Clean(string s) => string.IsNullOrEmpty(s) ? "" : Tags.Replace(s, "").Replace("\r", "").Replace('\n', ' ').Trim();

    // ---------- MelonPreferences ----------

    private static string FileOf(MelonPreferences_Category cat)
    {
        try
        {
            const BindingFlags bf = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
            var f = typeof(MelonPreferences_Category).GetField("File", bf)?.GetValue(cat) ?? typeof(MelonPreferences).GetField("DefaultFile", bf)?.GetValue(null);
            return f?.GetType().GetField("FilePath", bf)?.GetValue(f) as string ?? "";
        }
        catch { return ""; }
    }

    private static SettingsGroup FromCategory(MelonPreferences_Category cat)
    {
        var g = new SettingsGroup { Id = cat.Identifier, Title = string.IsNullOrEmpty(cat.DisplayName) ? cat.Identifier : cat.DisplayName, Category = cat, File = FileOf(cat) };
        foreach (var e in cat.Entries)
        {
            if (e == null || e.IsHidden) continue;
            if (e.Identifier == "MasterDefaultReset" && e.GetReflectedType() == typeof(bool)) { g.MasterReset = e; continue; }
            try
            {
                var t = e.GetReflectedType();
                object def = null;
                try { def = e.GetType().GetProperty("DefaultValue")?.GetValue(e); } catch { }
                var s = new Setting { Group = g, Id = e.Identifier, Type = t, Entry = e, Desc = Clean(e.Description) };
                s.Label = string.IsNullOrEmpty(e.DisplayName) || e.DisplayName == e.Identifier ? Pretty(e.Identifier) : e.DisplayName;
                object v = e.BoxedValue;
                if (t == typeof(bool)) { s.Kind = Kind.Bool; s.Value = v; s.Default = def; }
                else if (IsNumber(t))
                {
                    s.Kind = Kind.Number; s.Integer = IsInteger(t);
                    s.Value = Convert.ToDouble(v, CultureInfo.InvariantCulture);
                    s.Default = def != null ? Convert.ToDouble(def, CultureInfo.InvariantCulture) : s.Value;
                    GuessRange(s);
                    var val = e.Validator;
                    if (val != null)
                    {
                        var lo = val.GetType().GetProperty("MinValue")?.GetValue(val); var hi = val.GetType().GetProperty("MaxValue")?.GetValue(val);
                        if (lo != null && hi != null) s.Range(Convert.ToDouble(lo), Convert.ToDouble(hi));
                    }
                }
                else if (t == typeof(KeyCode) || t.FullName == "UnityEngine.InputSystem.Key") { s.Kind = Kind.Key; s.Value = v.ToString(); s.Default = def?.ToString(); }
                else if (t.IsEnum && !t.IsDefined(typeof(FlagsAttribute), false)) { s.Choose(Enum.GetNames(t)); s.ChoiceLabels = Array.ConvertAll(s.Choices, Pretty); s.Value = v.ToString(); s.Default = def?.ToString(); }
                else if (t == typeof(string))
                {
                    s.Kind = Kind.Text; s.Value = (string)v ?? ""; s.Default = (string)def ?? "";
                    if (LooksLikeKey(s)) s.Kind = Kind.Key;
                }
                else { s.Kind = Kind.ReadOnly; try { s.Value = e.GetValueAsString() ?? ""; } catch { s.Value = v?.ToString() ?? ""; } }
                s.Saved = s.Value;
                g.Items.Add(s);
            }
            catch (Exception ex) { Log.Warn($"Skipped setting {e.Identifier}: {ex.Message}"); }
        }
        Tailored.Apply(g);
        var sorted = new List<Setting>(g.Items);
        var idx = new Dictionary<Setting, int>();
        for (int i = 0; i < sorted.Count; i++) idx[sorted[i]] = i;
        sorted.Sort((a, b) => a.Order != b.Order ? a.Order.CompareTo(b.Order) : idx[a].CompareTo(idx[b]));
        g.Items.Clear(); g.Items.AddRange(sorted);
        return g;
    }

    private static bool IsInteger(Type t) => t == typeof(int) || t == typeof(long) || t == typeof(short) || t == typeof(byte) || t == typeof(uint) || t == typeof(ushort) || t == typeof(sbyte) || t == typeof(ulong);
    private static bool IsNumber(Type t) => IsInteger(t) || t == typeof(float) || t == typeof(double) || t == typeof(decimal);

    private static bool LooksLikeKey(Setting s)
    {
        string n = (s.Id + " " + s.Label).ToLowerInvariant();
        if (!(n.Contains("key") || n.Contains("toggle") || n.Contains("hotkey") || n.Contains("bind"))) return false;
        string v = (string)s.Value, d = (string)s.Default;
        return IsKeyName(v) && (d.Length == 0 || IsKeyName(d)) && (n.Contains("key") || n.Contains("bind") || d.Length > 0 && d != "None" || v != "None");
    }

    private static bool IsKeyName(string v) => v.Length > 0 && !char.IsDigit(v[0]) && v.IndexOf(',') < 0 && Enum.TryParse<KeyCode>(v, true, out _);

    private static readonly Regex[] RangeRx =
    {
        new Regex(@"(?:range|between|from|min|valid|allowed|values?)\D{0,12}(-?\d+(?:\.\d+)?)\s*%?\s*(?:to|and|-|–|\.\.)\s*(?:max\D{0,4})?(-?\d+(?:\.\d+)?)", RegexOptions.IgnoreCase),
        new Regex(@"[\(\[]\s*(-?\d+(?:\.\d+)?)\s*(?:to|-|–|\.\.)\s*(-?\d+(?:\.\d+)?)\s*[\)\]]", RegexOptions.IgnoreCase),
    };

    private static void GuessRange(Setting s)
    {
        double v = (double)s.Value, d = (double)s.Default;
        foreach (var rx in RangeRx)
        {
            var m = rx.Match(s.Desc);
            if (!m.Success) continue;
            double lo = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), hi = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            if (hi > lo && v >= lo && v <= hi) { s.Range(lo, hi); return; }
        }
        double top = Math.Max(Math.Abs(v), Math.Abs(d));
        double max = top <= 0 ? 10 : top <= 1 && !s.Integer ? (top < 1 ? 1 : 3) : top * (s.Integer && top < 5 ? 4 : 3);
        if (max > 10) { double p = Math.Pow(10, Math.Floor(Math.Log10(max))); max = Math.Ceiling(max / p * 2) / 2 * p; }
        double min = Math.Min(v, d) < 0 ? -max : 0;
        s.Range(min, Math.Round(max, 3), 0, false);
    }

    // ---------- JSON ----------

    private static SettingsGroup FromJson(string path)
    {
        var opt = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        if (!(JsonNode.Parse(File.ReadAllText(path), null, opt) is JsonObject root)) return null;
        var g = new SettingsGroup { Id = Path.GetFileNameWithoutExtension(path), Title = Path.GetFileName(path), File = path, Json = root };
        var notes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in root) if (kv.Key.StartsWith("//")) notes[kv.Key.Substring(2).Trim()] = kv.Value?.ToString() ?? "";
        string section = "";
        foreach (var kv in root)
        {
            if (kv.Key.StartsWith("//"))
            {
                string k = kv.Key.Substring(2).Trim();
                if (k.StartsWith("-")) section = Pretty(k.Trim('-', ' '));
                continue;
            }
            if (notes.TryGetValue(kv.Key, out var note) && note.IndexOf("not read at runtime", StringComparison.OrdinalIgnoreCase) >= 0) continue;
            if (!(kv.Value is JsonValue jv)) continue;
            var el = jv.GetValue<JsonElement>();
            var s = new Setting { Group = g, Id = kv.Key, Label = Pretty(kv.Key), Desc = Clean(note), Section = section };
            switch (el.ValueKind)
            {
                case JsonValueKind.True: case JsonValueKind.False: s.Kind = Kind.Bool; s.Value = el.GetBoolean(); break;
                case JsonValueKind.Number:
                    s.Kind = Kind.Number; s.Value = el.GetDouble(); s.Default = s.Value;
                    string raw = el.GetRawText();
                    s.Integer = raw.IndexOfAny(new[] { '.', 'e', 'E' }) < 0;
                    GuessRange(s); break;
                case JsonValueKind.String: s.Kind = Kind.Text; s.Value = el.GetString() ?? ""; break;
                default: continue;
            }
            s.Default = s.Saved = s.Value;
            g.Items.Add(s);
        }
        return g;
    }

    // ---------- Saving ----------

    // Returns an error message, or null.
    public static string Save(IEnumerable<SettingsGroup> groups)
    {
        string err = null;
        foreach (var g in groups)
        {
            if (!g.Dirty) continue;
            try
            {
                if (g.Category != null)
                {
                    var changed = g.Items.FindAll(s => s.Dirty);
                    foreach (var s in changed)
                    {
                        object v = s.Value;
                        if (s.Kind == Kind.Number) v = Convert.ChangeType(v, s.Type, CultureInfo.InvariantCulture);
                        else if (s.Type.IsEnum) v = Enum.Parse(s.Type, (string)v);
                        s.Entry.BoxedValue = v;
                        if (s.Kind == Kind.Number) s.Value = Convert.ToDouble(s.Entry.BoxedValue, CultureInfo.InvariantCulture);
                        s.Saved = s.Value;
                    }
                    foreach (var s in changed) s.AfterSave?.Invoke(s);
                    g.Category.SaveToFile(false);
                }
                else if (g.Json != null)
                {
                    foreach (var s in g.Items)
                    {
                        if (!s.Dirty) continue;
                        switch (s.Kind)
                        {
                            case Kind.Bool: g.Json[s.Id] = (bool)s.Value; break;
                            case Kind.Number:
                                double d = (double)s.Value;
                                string raw = s.Integer ? ((long)d).ToString(CultureInfo.InvariantCulture) : d.ToString("0.0#####", CultureInfo.InvariantCulture);
                                g.Json[s.Id] = JsonNode.Parse(raw); break;
                            default: g.Json[s.Id] = (string)s.Value; break;
                        }
                    }
                    File.WriteAllText(g.File, g.Json.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
                    foreach (var s in g.Items) s.Saved = s.Value;
                    RestartNeeded = true;
                }
            }
            catch (Exception ex) { err = $"Could not save {g.Title}: {ex.Message}"; Log.Error("Save settings", ex); }
        }
        return err;
    }

    public static string SaveAll() => Save(All);
    public static void Undo(IEnumerable<SettingsGroup> groups) { foreach (var g in groups) foreach (var s in g.Items) s.Value = s.Saved; }
    public static void UndoAll() => Undo(All);
    public static bool HasMasterReset(ModEntry m) =>
        !m.Other && (m.Groups.Exists(g => g.MasterReset != null) || m.Author.Equals("GAM3RGOON", StringComparison.OrdinalIgnoreCase));

    // Restores and saves every default of one mod. Returns an error message, or null.
    public static string MasterReset(ModEntry m)
    {
        try
        {
            foreach (var g in m.Groups)
            {
                if (g.MasterReset == null) continue;
                g.MasterReset.BoxedValue = true;
                // Older builds without a live handler leave the flag set.
                if ((bool)g.MasterReset.BoxedValue) { g.MasterReset.BoxedValue = false; Reset(new[] { g }); continue; }
                foreach (var s in g.Items)
                {
                    if (s.Entry == null || s.Kind == Kind.ReadOnly) continue;
                    object v = s.Entry.BoxedValue;
                    s.Value = s.Saved = s.Kind == Kind.Number ? Convert.ToDouble(v, CultureInfo.InvariantCulture)
                        : s.Kind == Kind.Bool ? v : v?.ToString() ?? "";
                }
            }
            Reset(m.Groups.FindAll(g => g.MasterReset == null));
            return Save(m.Groups);
        }
        catch (Exception ex) { Log.Error("Master reset", ex); return "Could not reset the settings: " + ex.Message; }
    }

    public static void Reset(IEnumerable<SettingsGroup> groups) { foreach (var g in groups) foreach (var s in g.Items) if (s.Default != null && s.Kind != Kind.ReadOnly) s.Value = s.Default; }
}
