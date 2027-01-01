using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace G3GModManager;

internal static class Links
{
    private const string Nexus = "https://www.nexusmods.com/startrucker/mods/";
    private static readonly Dictionary<string, string> Known = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["StarTruckerDockCharging"] = Nexus + "10",
        ["Better Handling"] = Nexus + "11",
        ["Velcro Mod"] = Nexus + "12",
        ["UnbreakableUpgrades"] = Nexus + "19",
        ["IncreasedCabinWeight"] = Nexus + "21",
        ["StarTruckerJobFix"] = Nexus + "22",
        ["G3GModManager"] = Nexus + "27",
        ["G3G-Mod-Manager"] = Nexus + "27",
        ["DeveloperMode"] = Nexus + "28",
        ["Developer Mode"] = Nexus + "28",
        ["TripCruseControl"] = Nexus + "29",
        ["Trip-Cruse-Control"] = Nexus + "29",
        ["AutoDock"] = Nexus + "30",
        ["Auto-Dock"] = Nexus + "30",
        ["StarCB"] = Nexus + "33",
        ["Star-CB"] = Nexus + "33",
        ["StarTruckMP.Client"] = Nexus + "32",
        ["Star Trucker MP ReBorn"] = Nexus + "32",
    };

    private static Dictionary<string, string> _saved;
    private static string FilePath => Path.Combine(ModConfig.Dir, "links.json");

    private static Dictionary<string, string> Saved
    {
        get
        {
            if (_saved == null)
            {
                var d = Store.Read<Dictionary<string, string>>(FilePath);
                _saved = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                if (d != null) foreach (var kv in d) _saved[kv.Key] = kv.Value ?? "";
            }
            return _saved;
        }
    }

    public static string Get(ModEntry m)
    {
        if (Saved.TryGetValue(m.Id, out var s)) return Valid(s) ? s : "";
        if (Valid(m.DownloadLink)) return m.DownloadLink.Trim();
        return Known.TryGetValue(m.Id, out var k) ? k : "";
    }

    public static bool Valid(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return false;
        url = url.Trim();
        return url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && url.IndexOf(' ') < 0
            && Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps && u.Host.Contains(".");
    }

    public static bool IsNexus(string url) =>
        Valid(url) && (new Uri(url.Trim()).Host is var h) && (h.Equals("nexusmods.com", StringComparison.OrdinalIgnoreCase) || h.EndsWith(".nexusmods.com", StringComparison.OrdinalIgnoreCase));

    public static bool Set(ModEntry m, string url)
    {
        url = (url ?? "").Trim();
        if (url.Length > 0 && !Valid(url)) return false;
        Saved[m.Id] = url;
        Store.Write(FilePath, Saved);
        return true;
    }

    public static void Open(string url)
    {
        if (Valid(url)) Application.OpenURL(url.Trim());
    }
}
