using System;
using System.Collections.Generic;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace TripCruseControl;

internal static class Log
{
    public static string LastError = "";
    private static readonly Dictionary<string, float> Seen = new Dictionary<string, float>();

    public static void Info(string msg) => MelonLogger.Msg("[Trip] " + msg);

    public static void Warn(string msg)
    {
        if (Throttle(msg)) MelonLogger.Warning("[Trip] " + msg);
    }

    public static void Error(string where, Exception ex)
    {
        LastError = where + ": " + ex.Message;
        if (Throttle(LastError)) MelonLogger.Error("[Trip] " + where + ": " + ex);
    }

    private static bool Throttle(string key)
    {
        float now = Time.realtimeSinceStartup;
        if (Seen.TryGetValue(key, out float t) && now - t < 30f) return false;
        Seen[key] = now;
        return true;
    }

    public static T Try<T>(string where, Func<T> f, T fallback = default)
    {
        try { return f(); }
        catch (Exception ex) { Error(where, ex); return fallback; }
    }
}

// "World" positions are the fixed sector coordinates used by roads and waypoints.
// "Scene" positions are Unity transform positions shifted by FloatingOriginManager.
internal static class GameAccess
{
    private static TruckPersistence _persist;
    private static HullState _hull;
    private static PauseController _pause;
    private static MaglockLever _lever;
    private static readonly Dictionary<Type, float> NextFind = new Dictionary<Type, float>();

    public static T Find<T>() where T : UnityEngine.Object
    {
        try { return UnityEngine.Object.FindObjectOfType<T>(); }
        catch (Exception ex) { Log.Error("Find " + typeof(T).Name, ex); return null; }
    }

    public static T[] FindAll<T>() where T : UnityEngine.Object
    {
        try
        {
            var found = UnityEngine.Object.FindObjectsOfType<T>();
            if (found == null) return Array.Empty<T>();
            var arr = new T[found.Length];
            for (int i = 0; i < arr.Length; i++) arr[i] = found[i];
            return arr;
        }
        catch (Exception ex) { Log.Error("FindAll " + typeof(T).Name, ex); return Array.Empty<T>(); }
    }

    private static T Cached<T>(ref T slot) where T : UnityEngine.Object
    {
        if (slot != null) return slot;
        float now = Time.realtimeSinceStartup;
        if (NextFind.TryGetValue(typeof(T), out float next) && now < next) return null;
        NextFind[typeof(T)] = now + 2f;
        slot = Find<T>();
        return slot;
    }

    public static void ClearCache()
    {
        _persist = null; _hull = null; _pause = null; _lever = null;
        NextFind.Clear();
    }

    public static GameSettings Settings { get { try { return GameSettings.Get(); } catch { return null; } } }
    public static NewGameSettings ActiveConfig { get { try { return GameSettings.ActiveConfig; } catch { return null; } } }
    public static StarTruck Truck { get { try { return StarTruck.ready ? StarTruck.Get() : null; } catch { return null; } } }

    public static bool TryMonitorColors(out string id, out Color light, out Color tint, out Color warn)
    {
        id = ""; light = Color.white; tint = Color.black; warn = Color.white;
        try
        {
            var manager = CustomizationManager.instance;
            if (manager == null || manager.MonitorColoursManifest == null) return false;
            CustomizationState state = null;
            foreach (var candidate in FindAll<CustomizationState>())
            {
                if (candidate == null || !candidate.isActiveAndEnabled || candidate.CurrentCustomizationState == null) continue;
                state = candidate;
                if (candidate.gameObject.scene.name != null && candidate.gameObject.scene.name.IndexOf("Front", System.StringComparison.OrdinalIgnoreCase) < 0) break;
            }
            if (state == null) return false;
            id = state.CurrentCustomizationState.equippedMonitorColours ?? "";
            if (id.Length == 0) return false;
            var scheme = manager.MonitorColoursManifest.GetMonitorColours(id);
            if (scheme == null) return false;
            light = scheme.MonitorScreenLightColor;
            tint = scheme.MonitorScreenTintColor;
            warn = scheme.MonitorScreenChannelWarningColor;
            return true;
        }
        catch (Exception ex) { Log.Error("Monitor colours", ex); return false; }
    }
    public static TruckPersistence TruckSave => Cached(ref _persist);
    public static HullState Hull => Cached(ref _hull);
    public static PauseController Pause => Cached(ref _pause);

    public static MaglockLever Lever
    {
        get
        {
            var t = Truck;
            if (t != null && t.dockingComputer != null && t.dockingComputer.m_maglockLever != null) return t.dockingComputer.m_maglockLever;
            return Cached(ref _lever);
        }
    }

    public static FuelTank Fuel { get { var s = TruckSave; return s != null ? s.fuelTank : null; } }
    public static LifeSupport LifeSupport { get { var s = TruckSave; return s != null ? s.lifeSupport : null; } }

    public static GameplayTweakers Tweakers
    {
        get
        {
            if (GameplayTweakers.instance != null) return GameplayTweakers.instance;
            var t = Truck;
            return t != null ? t.tweakers : null;
        }
    }

    public static bool InSave
    {
        get
        {
            try
            {
                if (!StarTruck.ready || !PlayerProperties.ready || !GameSettings.ready || ActiveConfig == null) return false;
                var save = SaveState.instance;
                return save == null || save.saveSlotIdx != SaveState.SLOT_ID_UNSET;
            }
            catch { return false; }
        }
    }

    public static bool GamePaused
    {
        get
        {
            try
            {
                if (Time.timeScale <= 0f) return true;
                var p = Pause;
                return p != null && p.GameIsPaused();
            }
            catch { return false; }
        }
    }

    public static bool Warping
    {
        get
        {
            try
            {
                var w = WarpDrive.s_instance;
                return w != null && (!w.IsInactive || w.IsSceneLoadingOrUnloading);
            }
            catch { return false; }
        }
    }

    public static bool Seated
    {
        get
        {
            try
            {
                var t = Truck;
                if (t == null) return false;
                var b = t.playerInSeatBinding;
                return b == null || b.Get();
            }
            catch { return true; }
        }
    }

    // True while the player is inside the truck, seated or walking.
    public static bool InCab
    {
        get
        {
            if (Seated) return true;
            try { var p = PlayerLocation.instance; return p == null || Get(p.playerInTruck, true); }
            catch { return true; }
        }
    }

    public static bool OutsideCamera
    {
        get { try { var c = CameraStateExternal.s_instance; return c != null && c.Active; } catch { return false; } }
    }

    public static float TruckSpeed
    {
        get
        {
            try { var t = Truck; return t != null && t.physics != null ? t.physics.RigidBody.velocity.magnitude : 0f; }
            catch { return 0f; }
        }
    }

    public static NavGraph Graph
    {
        get
        {
            try { return NavManager.IsInstanceCreated() ? NavManager.Instance.NavGraph : null; }
            catch { return null; }
        }
    }

    public static bool Get(TruckSystemsBindingBool b, bool fallback = false)
    {
        try { return b != null ? b.Get() : fallback; } catch { return fallback; }
    }

    public static string SectorId(SectorIdentifier s) { try { return s != null ? s.name : ""; } catch { return ""; } }

    public static SectorIdentifier CurrentSector()
    {
        try { var m = GalacticMapState.currentSector; return m != null ? m.sectorId : null; } catch { return null; }
    }

    public static string CurrentSectorId() => SectorId(CurrentSector());

    public static SectorMetadata Meta(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        try { return GalacticMapState.GetSectorById(id); } catch { return null; }
    }

    public static SectorIdentifier Sector(string id) { var m = Meta(id); return m != null ? m.sectorId : null; }

    public static string SectorLabel(string id)
    {
        try
        {
            var m = Meta(id);
            if (m != null)
            {
                string n = m.displayName;
                if (!string.IsNullOrEmpty(n)) return n;
                if (!string.IsNullOrEmpty(m.sectorName)) return m.sectorName;
            }
        }
        catch { }
        return string.IsNullOrEmpty(id) ? "Unknown" : id;
    }

    public static Vector3 ToWorld(Vector3 scene) => FloatingOriginManager.ToWorldPosition(scene);
    public static Vector3 ToScene(Vector3 world) => FloatingOriginManager.ToScenePosition(world);
    public static Vector3 WorldOf(Component c) => ToWorld(c.transform.position);
    public static Vector3 TruckWorld { get { var t = Truck; return t != null ? ToWorld(t.transform.position) : Vector3.zero; } }

    public static long NowTicks { get { try { return GalacticTime.ready ? GalacticTime.ticks : 0; } catch { return 0; } } }
    public static float MinutesBetween(long from, long to) => (float)((to - from) / (double)TimeSpan.TicksPerMinute);
    public static long AddMinutes(long t, float m) => t + (long)(m * (double)TimeSpan.TicksPerMinute);

    private static MelonPreferences_Entry<bool> _noJumpTime;
    private static bool _jumpsInstant, _lookedForDev;

    // Game minutes that pass during a jump. Other mods, such as Developer Mode, can turn this off.
    public static float JumpMinutes(SectorIdentifier a, SectorIdentifier b)
    {
        if (a == null || b == null) return 0f;
        if (_noJumpTime == null && !_lookedForDev)
        {
            _lookedForDev = true;
            try { _noJumpTime = MelonPreferences.GetEntry<bool>("DeveloperMode", "NoJumpGateTimePassing"); } catch { }
        }
        if (_noJumpTime != null ? _noJumpTime.Value : _jumpsInstant) return 0f;
        try
        {
            return Mathf.Max(0f, GalacticMapState.TravelTimeBetweenSectorsInMinutes(a, b));
        }
        catch { return 0f; }
    }

    // Notices when some other mod stops time passing during jumps.
    public static void ObserveJump(string a, string b, float passed)
    {
        try
        {
            SectorIdentifier sa = Sector(a), sb = Sector(b);
            if (sa == null || sb == null || a == b) return;
            var w = WarpDrive.s_instance;
            if (w != null) passed += Mathf.Max(0f, w.m_timeDilationMinutesLeft);
            float expected = GalacticMapState.TravelTimeBetweenSectorsInMinutes(sa, sb);
            if (expected < 10f) return;
            bool instant = passed < expected * 0.25f;
            if (instant != _jumpsInstant && _noJumpTime == null) Log.Info($"A {expected:0} min jump took {passed:0.0} min; " + (instant ? "planning without jump time." : "planning with jump time again."));
            _jumpsInstant = instant;
        }
        catch (Exception ex) { Log.Error("Check jump time", ex); }
    }

    public static string Clock(long ticks)
    {
        try { return ticks > 0 ? new DateTime(ticks).ToString("HH:mm") : "--:--"; } catch { return "--:--"; }
    }

    public static string Duration(float minutes)
    {
        int m = Mathf.Max(0, Mathf.RoundToInt(minutes));
        return m >= 60 ? $"{m / 60}h {m % 60:00}m" : $"{m}m";
    }

    public static float FuelFraction
    {
        get
        {
            var f = Fuel; var tw = Tweakers;
            if (f == null || tw == null || tw.maxFuelCapacity <= 0) return 1f;
            return Mathf.Clamp01(f.fuelAmount / (float)tw.maxFuelCapacity);
        }
    }

    public static long Credits { get { try { return BankManager.credits; } catch { return 0; } } }

    public static bool CanAfford(long amount)
    {
        if (amount <= 0) return true;
        try
        {
            long after = BankManager.credits - amount;
            if (after >= 0) return true;
            return ModConfig.UseCreditLimit.Value && BankManager.IsWithinCreditLimit(after);
        }
        catch (Exception ex) { Log.Error("Afford check", ex); return false; }
    }

    public static void Charge(long amount)
    {
        if (amount <= 0) return;
        AutoDockLink.SetFeeExempt(true);
        try { BankManager.RemoveCredits(amount, BankManager.TransactionCategory.VentureExpenses); }
        finally { AutoDockLink.SetFeeExempt(false); }
    }

    public static void Refund(long amount)
    {
        if (amount > 0) BankManager.AddCredits(amount, BankManager.TransactionCategory.VentureExpenses);
    }

    public static float Miles(float metres)
    {
        try { return ConversionUtils.Distance(metres, DistanceUnits.MILES); } catch { return metres / 1609.34f; }
    }

    public static string MilesText(float metres) { float m = Miles(metres); return (m < 10f ? m.ToString("0.0") : m.ToString("0")) + " mi"; }

    public static string Money(long v) => (v < 0 ? "-$" : "$") + Math.Abs(v).ToString("N0");

    public static float GetF(TruckSystemsBindingFloat b, float fallback = 0f)
    {
        try { return b != null ? b.Get() : fallback; } catch { return fallback; }
    }

    public static T ActiveScreen<T>() where T : MonoBehaviour
    {
        foreach (var s in FindAll<T>()) if (s != null && s.isActiveAndEnabled) return s;
        return null;
    }

    public static void Press(InteractTarget target)
    {
        if (target == null) return;
        target.OnPrimaryInteract(true);
        target.OnPrimaryInteract(false);
    }

    // Center, axes and half extents of a zone collider in scene space.
    public static void ZoneBox(Collider c, Transform fallback, out Vector3 center, out Quaternion rot, out Vector3 half)
    {
        if (c == null) { center = fallback.position; rot = fallback.rotation; half = new Vector3(15, 15, 30); return; }
        var box = c.TryCast<BoxCollider>();
        if (box != null)
        {
            var t = box.transform;
            center = t.TransformPoint(box.center);
            rot = t.rotation;
            Vector3 s = Vector3.Scale(box.size, t.lossyScale) * 0.5f;
            half = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
            return;
        }
        var mc = c.TryCast<MeshCollider>();
        if (mc != null && mc.sharedMesh != null)
        {
            var t = mc.transform;
            var mb = mc.sharedMesh.bounds;
            center = t.TransformPoint(mb.center);
            rot = t.rotation;
            Vector3 s = Vector3.Scale(mb.extents, t.lossyScale);
            half = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
            return;
        }
        var b = c.bounds;
        center = b.center; rot = fallback.rotation; half = b.extents;
    }
}
