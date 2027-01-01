using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using MelonLoader.Utils;

namespace G3GModManager;

internal enum Level { Info, Warning, Error }

internal sealed class LogLine
{
    public string Time = "", Source = "", Text = "";
    public Level Level;
    public ModEntry Mod;
}

// Reads MelonLoader's current log without changing it.
internal static class LogReader
{
    public static readonly List<LogLine> Lines = new List<LogLine>();
    private static readonly Regex Head = new Regex(@"^\[(\d\d:\d\d:\d\d)[^\]]*\]\s?(.*)$");
    private static readonly Regex Tag = new Regex(@"^\[([^\]]+)\]\s?(.*)$");
    private const int MaxLines = 3000;

    public static void Load()
    {
        Lines.Clear();
        try
        {
            string path = Path.Combine(MelonEnvironment.MelonLoaderDirectory, "Latest.log");
            if (!File.Exists(path)) return;
            var byName = new Dictionary<string, ModEntry>();
            foreach (var m in ModCatalog.Mods) if (!m.Other) byName[Settings.Norm(m.Name)] = m;
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var sr = new StreamReader(fs, Encoding.UTF8);
            LogLine last = null; string raw;
            while ((raw = sr.ReadLine()) != null)
            {
                if (raw.Length == 0) continue;
                var h = Head.Match(raw);
                if (!h.Success)
                {
                    if (last != null && last.Text.Length < 4000) last.Text += "\n" + raw;
                    continue;
                }
                var l = new LogLine { Time = h.Groups[1].Value };
                string body = h.Groups[2].Value;
                var t = Tag.Match(body);
                if (t.Success && (t.Groups[1].Value == "WARNING" || t.Groups[1].Value == "ERROR"))
                {
                    l.Level = t.Groups[1].Value == "ERROR" ? Level.Error : Level.Warning;
                    body = t.Groups[2].Value;
                    t = Tag.Match(body);
                }
                if (t.Success && byName.TryGetValue(Settings.Norm(t.Groups[1].Value), out var m)) { l.Mod = m; l.Source = m.Name; body = t.Groups[2].Value; }
                else if (t.Success) { l.Source = t.Groups[1].Value; body = t.Groups[2].Value; }
                else
                {
                    l.Source = "MelonLoader";
                    // Some mods log without a name tag.
                    string head = Settings.Norm(body.Length > 80 ? body.Substring(0, 80) : body);
                    foreach (var kv in byName) if (kv.Key.Length >= 6 && head.Contains(kv.Key)) { l.Mod = kv.Value; l.Source = kv.Value.Name; break; }
                }
                l.Text = body;
                if (body.Length == 0 || body.Trim('-', ' ').Length == 0) { last = null; continue; }
                Lines.Add(l); last = l;
            }
            if (Lines.Count > MaxLines) Lines.RemoveRange(0, Lines.Count - MaxLines);
        }
        catch (Exception ex) { Log.Warn("Could not read the log: " + ex.Message); }
    }

    public static void Count(ModEntry m, out int warnings, out int errors)
    {
        warnings = errors = 0;
        foreach (var l in Lines)
            if (l.Mod == m) { if (l.Level == Level.Warning) warnings++; else if (l.Level == Level.Error) errors++; }
    }

    public static string ErrorFor(ModEntry m)
    {
        if (Lines.Count == 0) Load();
        string file = Path.GetFileName(m.Rel);
        string name = Settings.Norm(m.Name);
        foreach (var l in Lines)
            if (l.Level != Level.Info && (l.Text.IndexOf(file, StringComparison.OrdinalIgnoreCase) >= 0 || Settings.Norm(l.Source) == name || (name.Length >= 6 && Settings.Norm(l.Text).Contains(name))))
                return l.Text;
        return null;
    }

    public static string Format(LogLine l) =>
        $"[{l.Time}] {(l.Level == Level.Error ? "[ERROR] " : l.Level == Level.Warning ? "[WARNING] " : "")}[{l.Source}] {l.Text}";
}
