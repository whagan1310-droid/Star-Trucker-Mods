using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Il2Cpp;
using MelonLoader.Utils;
using UnityEngine;

namespace TripCruseControl;

// Measured fuel use and travel times from completed trips.
internal static class Learning
{
    private struct Sample { public float Value; public int N; }
    private static Dictionary<string, Sample> _data;
    private static readonly Dictionary<string, (float v, float w)> Pending = new Dictionary<string, (float, float)>();

    private static float _dist, _secs, _fuel, _lastFuel, _pace;
    private static Vector3 _last;
    private static string _leg;
    private static long _legStart;
    private static bool _legClean;

    private static string File_ => Path.Combine(MelonEnvironment.UserDataDirectory, "TripCruseControl.learned.txt");

    private static void Load()
    {
        if (_data != null) return;
        _data = new Dictionary<string, Sample>();
        try
        {
            if (!File.Exists(File_)) return;
            foreach (var line in File.ReadAllLines(File_))
            {
                var p = line.Split('\t');
                if (p.Length == 3 && float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float v) && int.TryParse(p[2], out int n))
                    _data[p[0]] = new Sample { Value = v, N = n };
            }
        }
        catch (Exception ex) { Log.Error("Load learned estimates", ex); }
    }

    // Travel times for driving at the speed limit are kept apart from those at a fixed speed.
    private static string Key(string key) => SpeedLimits.Follow ? "fast:" + key : key;
    private static string _mode = "";

    public static bool Recall(string key, out float v)
    {
        Load();
        bool ok = _data.TryGetValue(key, out var s) && s.N > 0;
        v = s.Value; return ok;
    }

    public static float AverageOf(string prefix, float fallback)
    {
        Load();
        float sum = 0f; int n = 0;
        foreach (var kv in _data) if (kv.Key.StartsWith(prefix)) { sum += kv.Value.Value > 0f ? kv.Value.Value : fallback; n++; }
        return n > 0 ? sum / n : fallback;
    }

    public static void Remember(string key, float v)
    {
        Load();
        if (_data.TryGetValue(key, out var s) && s.N > 0 && Mathf.Abs(s.Value - v) < 0.5f) return;
        _data[key] = new Sample { Value = v, N = 1 };
        try { Save(); } catch (Exception ex) { Log.Error("Save learned estimates", ex); }
    }

    private static void Save()
    {
        var lines = new List<string>();
        foreach (var kv in _data) lines.Add(kv.Key + "\t" + kv.Value.Value.ToString("R", CultureInfo.InvariantCulture) + "\t" + kv.Value.N);
        File.WriteAllLines(File_, lines);
    }

    // Blends the game's estimate with measurements; trust grows with each sample.
    public static float Blend(string key, float estimate) => BlendFixed(Key(key), estimate);

    public static float BlendFixed(string key, float estimate)
    {
        Load();
        if (!_data.TryGetValue(key, out var s) || s.N <= 0) return estimate;
        float w = Mathf.Min(0.85f, s.N / (s.N + 1.5f));
        return Mathf.Lerp(estimate, s.Value, w);
    }

    public static int Samples { get { Load(); return _data.TryGetValue(Key("speed"), out var s) ? s.N : 0; } }

    public static void BeginTrip() { Pending.Clear(); _mode = Key(""); _dist = _secs = _fuel = _pace = 0f; _leg = null; _lastFuel = -1f; }

    public static void BeginLeg(string key, bool clean)
    {
        _leg = key; _legStart = GameAccess.NowTicks; _legClean = clean; _lastFuel = -1f;
    }

    public static void Interrupt() { _legClean = false; _lastFuel = -1f; }

    public static void Track(float dt)
    {
        var f = GameAccess.Fuel;
        if (f == null) return;
        Vector3 p = GameAccess.TruckWorld;
        float fuel = f.fuelAmount;
        if (_lastFuel >= 0f)
        {
            float d = Vector3.Distance(p, _last);
            if (d < 200f)
            {
                _dist += d; _secs += dt; _pace += HighwayDriver.CruiseNow * dt;
                if (fuel < _lastFuel) _fuel += _lastFuel - fuel;
            }
        }
        _last = p; _lastFuel = fuel;
    }

    // plannedMinutes is the estimate before any learned correction.
    public static void EndLeg(float plannedMinutes, float plannedDist)
    {
        if (_leg != null && _legClean)
        {
            float m = GameAccess.MinutesBetween(_legStart, GameAccess.NowTicks);
            if (m > 0.2f && m < 60f)
            {
                Pending["leg:" + _leg] = (m, 1f);
                if (plannedDist > 500f && plannedMinutes > 0.2f) Pending["ratio:" + _leg] = (Mathf.Clamp(m / plannedMinutes, 0.3f, 4f), 1f);
            }
        }
        _leg = null;
    }

    public static void Commit(float cruise)
    {
        Load();
        try
        {
            if (_dist > 1500f && _secs > 30f)
            {
                // The pace changes from sector to sector, so compare with what was actually asked for.
                if (_mode.Length > 0 && _pace > 0f) cruise = _pace / _secs * (cruise / Mathf.Max(10f, Pilot.Cruise));
                Add(_mode + "speed", Mathf.Clamp(_dist / _secs / Mathf.Max(10f, cruise), 0.3f, 1.3f));
                if (_fuel > 5f) Add(_mode + "fuel", Mathf.Clamp(_fuel / _dist, 0.005f, 0.5f));
            }
            foreach (var kv in Pending)
            {
                if (kv.Key.StartsWith("ratio:")) Add(_mode + "timeRatio", kv.Value.v);
                else Add(_mode + kv.Key, kv.Value.v);
            }
            Save();
            Log.Info($"Learned from trip: {_dist:0} m in {_secs:0} s using {_fuel:0} L.");
        }
        catch (Exception ex) { Log.Error("Save learned estimates", ex); }
        Pending.Clear();
    }

    private static void Add(string key, float v)
    {
        _data.TryGetValue(key, out var s);
        float w = 1f / Mathf.Min(s.N + 1, 8);
        s.Value = s.N == 0 ? v : Mathf.Lerp(s.Value, v, w);
        s.N++;
        _data[key] = s;
    }
}
