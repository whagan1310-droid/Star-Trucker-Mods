using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Json;
using MelonLoader;
using MelonLoader.Utils;

namespace G3GModManager;

internal sealed class ModEntry
{
    public string Id = "", Name = "", Version = "", Author = "", DownloadLink = "", AssemblyName = "", Error = "";
    public string Rel = "";          // path under the Mods folder
    public Assembly Assembly;
    public object Instance;
    public bool Loaded, Present, Enabled, Self, Other;
    public readonly List<SettingsGroup> Groups = new List<SettingsGroup>();

    public bool Pending => !Other && !Self && Present != Enabled;
    public bool CanToggle => !Other && !Self;

    public string Status
    {
        get
        {
            if (Other) return "Settings";
            if (Self) return "Always on";
            if (Pending) return Enabled ? "On after restart" : "Off after restart";
            if (!Enabled) return "Off";
            return Error.Length > 0 && !Loaded ? "Failed to load" : "On";
        }
    }

    public int SettingCount { get { int n = 0; foreach (var g in Groups) n += g.Items.Count; return n; } }
    public bool Dirty { get { foreach (var g in Groups) if (g.Dirty) return true; return false; } }
}

internal sealed class SavedMod
{
    public string Name { get; set; }
    public string Version { get; set; }
    public string Author { get; set; }
    public string Link { get; set; }
    public string Assembly { get; set; }
}

internal static class ModCatalog
{
    public static readonly List<ModEntry> Mods = new List<ModEntry>();
    private static Dictionary<string, SavedMod> _known;
    private static bool _built;

    public static string DisabledDir => Path.Combine(ModConfig.Dir, "Disabled");
    private static string KnownFile => Path.Combine(ModConfig.Dir, "known.json");

    public static bool RestartNeeded
    {
        get { foreach (var m in Mods) if (m.Pending) return true; return Settings.RestartNeeded; }
    }

    public static void Refresh()
    {
        if (!_built) { Build(); _built = true; }
        Settings.Refresh();
    }

    private static void Build()
    {
        Mods.Clear();
        _known = Store.Read<Dictionary<string, SavedMod>>(KnownFile) ?? new Dictionary<string, SavedMod>();
        string root = Path.GetFullPath(MelonEnvironment.ModsDirectory);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var mod in MelonMod.RegisteredMelons)
        {
            try
            {
                string loc = mod.MelonAssembly?.Location;
                if (string.IsNullOrEmpty(loc)) continue;
                string rel = Rel(root, loc);
                if (rel == null || !seen.Add(rel)) continue;
                var e = new ModEntry
                {
                    Rel = rel, Id = Path.GetFileNameWithoutExtension(rel), Name = mod.Info.Name ?? "", Version = mod.Info.Version ?? "",
                    Author = mod.Info.Author ?? "", DownloadLink = mod.Info.DownloadLink ?? "", Assembly = mod.MelonAssembly.Assembly,
                    Instance = mod, Loaded = true, Present = true, Enabled = true, Self = mod is G3GModManagerMod
                };
                e.AssemblyName = e.Assembly.GetName().Name;
                if (e.Name.Length == 0) e.Name = e.Id;
                _known[rel] = new SavedMod { Name = e.Name, Version = e.Version, Author = e.Author, Link = e.DownloadLink, Assembly = e.AssemblyName };
                Mods.Add(e);
            }
            catch (Exception ex) { Log.Warn("Skipped a mod: " + ex.Message); }
        }

        // Mods MelonLoader tried to load and rejected.
        foreach (var asm in MelonAssembly.LoadedAssemblies)
        {
            try
            {
                if (string.IsNullOrEmpty(asm.Location)) continue;
                string rel = Rel(root, asm.Location);
                if (rel == null || seen.Contains(rel)) continue;
                var e = FromFile(rel, true);
                e.Assembly = asm.Assembly;
                e.AssemblyName = asm.Assembly?.GetName().Name ?? e.AssemblyName;
                foreach (var r in asm.RottenMelons) { e.Error = (r.errorMessage ?? "") + (string.IsNullOrEmpty(r.exception) ? "" : "\n" + r.exception); break; }
                if (e.Error.Length == 0) e.Error = LogReader.ErrorFor(e) ?? "MelonLoader did not start this mod. Check MelonLoader/Latest.log for details.";
                seen.Add(rel); Mods.Add(e);
            }
            catch (Exception ex) { Log.Warn("Skipped a failed mod: " + ex.Message); }
        }
        foreach (var f in Files(root))
        {
            string rel = Rel(root, f);
            if (rel == null || !seen.Add(rel)) continue;
            var e = FromFile(rel, true);
            e.Error = LogReader.ErrorFor(e) ?? "MelonLoader could not load this file. Check MelonLoader/Latest.log for details.";
            Mods.Add(e);
        }
        if (Directory.Exists(DisabledDir))
            foreach (var f in Directory.GetFiles(DisabledDir, "*.dll", SearchOption.AllDirectories))
            {
                string rel = Rel(DisabledDir, f);
                if (rel == null || !seen.Add(rel)) continue;
                Mods.Add(FromFile(rel, false));
            }

        Mods.Sort((a, b) => a.Self != b.Self ? (a.Self ? 1 : -1) : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        Store.Write(KnownFile, _known);
    }

    private static IEnumerable<string> Files(string root)
    {
        if (!Directory.Exists(root)) yield break;
        foreach (var f in Directory.GetFiles(root, "*.dll")) if (f.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) yield return f;
    }

    private static string Rel(string root, string path)
    {
        string full = Path.GetFullPath(path), r = Path.GetFullPath(root).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
        return full.StartsWith(r, StringComparison.OrdinalIgnoreCase) ? full.Substring(r.Length) : null;
    }

    private static ModEntry FromFile(string rel, bool present)
    {
        var e = new ModEntry { Rel = rel, Id = Path.GetFileNameWithoutExtension(rel), Present = present, Enabled = present };
        if (_known.TryGetValue(rel, out var k) && k != null)
        {
            e.Name = k.Name ?? e.Id; e.Version = k.Version ?? ""; e.Author = k.Author ?? ""; e.DownloadLink = k.Link ?? ""; e.AssemblyName = k.Assembly ?? e.Id;
        }
        else { e.Name = e.Id; e.AssemblyName = e.Id; }
        return e;
    }

    // Returns an error message, or null on success.
    public static string SetEnabled(ModEntry e, bool on)
    {
        if (!e.CanToggle || e.Enabled == on) return null;
        string live = Path.GetFullPath(Path.Combine(MelonEnvironment.ModsDirectory, e.Rel));
        string off = Path.GetFullPath(Path.Combine(DisabledDir, e.Rel));
        string from = on ? off : live, to = on ? live : off;

        if (Restarter.Unqueue(e.Rel)) { e.Enabled = on; return null; }
        if (!File.Exists(from)) return "Could not find " + from;
        if (File.Exists(to)) return "A file with the same name is already in " + Path.GetDirectoryName(to);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            File.Move(from, to);
            Log.Info($"{e.Name} turned {(on ? "on" : "off")} for the next launch.");
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            Restarter.Queue(e.Rel, from, to);
            Log.Info($"{e.Name} is in use and will be turned {(on ? "on" : "off")} after the game closes.");
        }
        catch (Exception ex) { return "Could not move the mod: " + ex.Message; }
        e.Enabled = on;
        return null;
    }
}

internal static class Store
{
    private static readonly JsonSerializerOptions Opt = new JsonSerializerOptions { WriteIndented = true };

    public static T Read<T>(string path) where T : class
    {
        try { return File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllText(path)) : null; }
        catch (Exception ex) { Log.Warn($"Could not read {Path.GetFileName(path)}: {ex.Message}"); return null; }
    }

    public static void Write<T>(string path, T value)
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllText(path, JsonSerializer.Serialize(value, Opt)); }
        catch (Exception ex) { Log.Warn($"Could not write {Path.GetFileName(path)}: {ex.Message}"); }
    }
}
