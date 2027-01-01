using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using MelonLoader.Utils;
using UnityEngine;

namespace G3GModManager;

// Finishes queued file moves and relaunches the game once this process has exited.
internal static class Restarter
{
    private const string SteamUrl = "steam://rungameid/2380050";
    private static readonly Dictionary<string, (string from, string to)> Queued = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase);
    private static bool _restart, _started;

    public static void Queue(string key, string from, string to) => Queued[key] = (from, to);
    public static bool Unqueue(string key) => Queued.Remove(key);

    public static void Restart()
    {
        _restart = true;
        Log.Info("Restarting the game.");
        Application.Quit();
    }

    public static void OnQuit()
    {
        if (_started || (!_restart && Queued.Count == 0)) return;
        _started = true;
        try
        {
            var sb = new StringBuilder();
            sb.Append($"Wait-Process -Id {Process.GetCurrentProcess().Id} -Timeout 120 -ErrorAction SilentlyContinue; Start-Sleep -Milliseconds 1500;");
            foreach (var q in Queued.Values)
                sb.Append($"New-Item -ItemType Directory -Force -Path {Q(Path.GetDirectoryName(q.to))} | Out-Null; for($i=0;$i -lt 10;$i++){{ try {{ [IO.File]::Move({Q(q.from)},{Q(q.to)}); break }} catch {{ Start-Sleep 1 }} }};");
            if (_restart)
            {
                string root = MelonEnvironment.GameRootDirectory;
                string target = root.IndexOf("steamapps", StringComparison.OrdinalIgnoreCase) >= 0 ? SteamUrl : Process.GetCurrentProcess().MainModule.FileName;
                sb.Append($"Start-Sleep -Seconds 2; Start-Process {Q(target)};");
            }
            var psi = new ProcessStartInfo("powershell.exe", "-NoProfile -NonInteractive -WindowStyle Hidden -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(sb.ToString())))
            { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetTempPath() };
            Process.Start(psi);
        }
        catch (Exception ex) { Log.Error("Could not start the restart helper", ex); }
    }

    private static string Q(string s) => "'" + s.Replace("'", "''") + "'";
}
