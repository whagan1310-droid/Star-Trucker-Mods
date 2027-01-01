using System;
using System.Collections.Generic;
using Il2Cpp;
using UnityEngine;

namespace StarCabMaster;

internal static class DockRecovery
{
    private static readonly HashSet<string> HardCaseIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "Container_Secure_L",
        "Container_Secure_L_Blue",
        "Container_Secure_L_Green",
        "Container_Secure_L_Red"
    };

    private static readonly Dictionary<IntPtr, float> ChargeAcc = new Dictionary<IntPtr, float>();
    private static readonly Dictionary<IntPtr, float> HpAcc = new Dictionary<IntPtr, float>();
    private static readonly HashSet<IntPtr> Seen = new HashSet<IntPtr>();
    private static readonly List<GrabbableObject> Work = new List<GrabbableObject>();
    private static bool _wasDocked;
    private static bool _loggedDock;

    public static void Reset()
    {
        ChargeAcc.Clear();
        HpAcc.Clear();
        Seen.Clear();
        Work.Clear();
        _wasDocked = false;
        _loggedDock = false;
    }

    public static void Tick()
    {
        if (!AnyRecoveryEnabled() || !GameAccess.InSave)
        {
            if (_wasDocked)
                Reset();
            return;
        }

        bool docked = GameAccess.IsDocked;
        if (!docked)
        {
            if (_wasDocked)
            {
                MelonLoader.MelonLogger.Msg("Star-Cab-Master: undocked, recovery paused.");
                ChargeAcc.Clear();
                HpAcc.Clear();
            }
            _wasDocked = false;
            _loggedDock = false;
            return;
        }

        if (!_loggedDock)
        {
            MelonLoader.MelonLogger.Msg("Star-Cab-Master: docked, recovery started.");
            _loggedDock = true;
        }
        _wasDocked = true;

        Collect();
        float dt = Time.deltaTime;
        if (dt <= 0f)
            return;

        Seen.Clear();
        for (int i = 0; i < Work.Count; i++)
        {
            var item = Work[i];
            try
            {
                if (item == null || !item.IsInitialised)
                    continue;
                Seen.Add(item.Pointer);
                Recover(item, dt);
            }
            catch
            {
                // Ignore objects that are mid-despawn.
            }
        }
        Cleanup(ChargeAcc);
        Cleanup(HpAcc);
    }

    private static void Collect()
    {
        Work.Clear();
        var added = new HashSet<IntPtr>();

        try
        {
            var slots = UnityEngine.Object.FindObjectsOfType<TruckSystemSlot>();
            if (slots != null)
            {
                for (int i = 0; i < slots.Length; i++)
                {
                    var slot = slots[i];
                    if (slot == null || !slot.isActiveAndEnabled)
                        continue;
                    var contained = slot.containedObject;
                    if (contained == null)
                        continue;
                    if ((ModConfig.DockRecovery.Value && contained.isChargeable)
                        || (ModConfig.FilterRecovery.Value && IsFilter(contained))
                        || (ModConfig.UccRecovery.Value && IsUcc(contained)))
                        Add(contained, added);
                }
            }
        }
        catch (Exception ex)
        {
            MelonLoader.MelonLogger.Warning("Star-Cab-Master slot scan failed: " + ex.Message);
        }

        try
        {
            var contents = GrabbableTracker.GetTruckContents();
            if (contents == null)
                return;
            for (int i = 0; i < contents.Count; i++)
                ConsiderLoose(contents[i], added);
        }
        catch (Exception ex)
        {
            MelonLoader.MelonLogger.Warning("Star-Cab-Master truck contents scan failed: " + ex.Message);
        }
    }

    private static void ConsiderLoose(GrabbableObject item, HashSet<IntPtr> added)
    {
        if (item == null)
            return;

        if (IsHardCase(item))
        {
            AddCaseContents(item, added);
            return;
        }

        if (IsFilter(item) || IsUcc(item))
            Add(item, added);
        else if (ModConfig.HardCaseCharging.Value && IsPowerCell(item) && InsideHardCase(item))
            Add(item, added);
    }

    private static void AddCaseContents(GrabbableObject crate, HashSet<IntPtr> added)
    {
        if (!ModConfig.HardCaseCharging.Value && !ModConfig.FilterRecovery.Value && !ModConfig.UccRecovery.Value)
            return;

        try
        {
            var openable = crate.TryCast<GrabbableOpenableObject>();
            if (openable == null)
                openable = crate as GrabbableOpenableObject;
            if (openable == null)
                return;
            var contents = openable.GetContents();
            if (contents == null)
                return;
            for (int i = 0; i < contents.Count; i++)
            {
                var item = contents[i];
                if (item == null)
                    continue;
                if (ModConfig.HardCaseCharging.Value && IsPowerCell(item))
                    Add(item, added);
                else if (IsFilter(item) || IsUcc(item))
                    Add(item, added);
            }
        }
        catch
        {
            // Case may be mid-open or despawning.
        }
    }

    private static void Add(GrabbableObject item, HashSet<IntPtr> added)
    {
        if (item != null && added.Add(item.Pointer))
            Work.Add(item);
    }

    private static void Recover(GrabbableObject item, float dt)
    {
        bool cell = IsPowerCell(item);
        bool filter = IsFilter(item);
        bool ucc = IsUcc(item);

        bool slotted = false;
        try { slotted = item.containingTruckSystemSlot != null; }
        catch { slotted = false; }

        bool chargeCell = (slotted && ModConfig.DockRecovery.Value && item.isChargeable)
            || (!slotted && cell && ModConfig.HardCaseCharging.Value && InsideHardCase(item));
        if (chargeCell)
            Charge(item, dt);

        if (item.isDamageable)
        {
            if (chargeCell)
                Repair(item, dt);
            else if (filter && ModConfig.FilterRecovery.Value)
                Repair(item, dt);
            else if (ucc && ModConfig.UccRecovery.Value)
                Repair(item, dt);
        }
    }

    private static bool AnyRecoveryEnabled()
    {
        return ModConfig.DockRecovery.Value
            || ModConfig.HardCaseCharging.Value
            || ModConfig.FilterRecovery.Value
            || ModConfig.UccRecovery.Value;
    }

    private static void Charge(GrabbableObject item, float dt)
    {
        int max = item.MaxPowerPoints;
        if (max <= 0)
            return;
        if (item.chargeablePowerPoints >= max)
        {
            ChargeAcc[item.Pointer] = max;
            return;
        }

        float health = WearScale(item);
        float rate = Mathf.Max(0f, ModConfig.ChargePointsPerMinute.Value) * health;
        float acc = GetAcc(ChargeAcc, item.Pointer, item.chargeablePowerPoints);
        acc = Mathf.Min(max, acc + rate / 60f * dt);
        ChargeAcc[item.Pointer] = acc;
        int next = Mathf.FloorToInt(acc);
        if (next > item.chargeablePowerPoints)
        {
            item.chargeablePowerPoints = next;
            item.chargeableAccumulatedTime = 0f;
            var slot = item.containingTruckSystemSlot;
            if (slot != null)
                _ = slot.functioning;
            item.RefreshMaterial();
        }
    }

    private static void Repair(GrabbableObject item, float dt)
    {
        int max = item.MaxHitPoints;
        if (max <= 0)
            return;
        if (item.damageableHitPoints >= max)
        {
            HpAcc[item.Pointer] = max;
            return;
        }

        float health = WearScale(item);
        float percent = Mathf.Max(0f, ModConfig.HpRecoverPercentPerMinute.Value) / 100f;
        float rate = max * percent * health;
        float acc = GetAcc(HpAcc, item.Pointer, item.damageableHitPoints);
        acc = Mathf.Min(max, acc + rate / 60f * dt);
        HpAcc[item.Pointer] = acc;
        int next = Mathf.FloorToInt(acc);
        if (next > item.damageableHitPoints)
        {
            item.damageableHitPoints = next;
            item.damageableAccumulatedTime = 0f;
            item.RefreshMaterial();
        }
    }

    private static float WearScale(GrabbableObject item)
    {
        float health = 1f;
        try { health = Mathf.Clamp01(item.HealthPercent); }
        catch { health = 1f; }
        return Mathf.Max(health, 0.15f);
    }

    private static float GetAcc(Dictionary<IntPtr, float> map, IntPtr key, float fallback)
    {
        if (!map.TryGetValue(key, out var value))
        {
            value = fallback;
            map[key] = value;
        }
        return value;
    }

    private static void Cleanup(Dictionary<IntPtr, float> map)
    {
        if (map.Count == 0)
            return;
        var drop = new List<IntPtr>();
        foreach (var key in map.Keys)
        {
            if (!Seen.Contains(key))
                drop.Add(key);
        }
        for (int i = 0; i < drop.Count; i++)
            map.Remove(drop[i]);
    }

    public static bool IsPowerCell(GrabbableObject item)
    {
        try
        {
            return item != null && item.isChargeable && GameAccess.HasTag(item, InventoryItemTags.PowerCell);
        }
        catch
        {
            return false;
        }
    }

    public static bool IsFilter(GrabbableObject item)
    {
        if (item == null)
            return false;
        string id = GameAccess.ItemId(item);
        return string.Equals(id, "Scrubber_01", StringComparison.OrdinalIgnoreCase)
            || GameAccess.HasTag(item, InventoryItemTags.CarbonScrubber);
    }

    public static bool IsUcc(GrabbableObject item)
    {
        return GameAccess.HasTag(item, InventoryItemTags.UCC);
    }

    public static bool IsHardCase(GrabbableObject item)
    {
        return HardCaseIds.Contains(GameAccess.ItemId(item));
    }

    private static bool InsideHardCase(GrabbableObject item)
    {
        try
        {
            var t = item.transform;
            while (t != null)
            {
                var g = t.GetComponent<GrabbableObject>();
                if (g != null && !GameAccess.Same(g, item) && IsHardCase(g))
                    return true;
                t = t.parent;
            }
        }
        catch
        {
        }
        return false;
    }
}
