using System;
using System.Collections.Generic;
using Il2Cpp;
using UnityEngine;

namespace DeveloperMode;

// Finds and recharges every power cell in the truck, including cells in cases and the smuggling compartment.
internal static class Batteries
{
    private static readonly List<GrabbableObject> Found = new List<GrabbableObject>();
    private static readonly HashSet<IntPtr> Seen = new HashSet<IntPtr>();
    private static string _summary = "";
    private static float _summaryAt;

    public static bool IsBattery(GrabbableObject item)
    {
        try
        {
            return item != null && item.IsInitialised && item.isChargeable && (item.tags & InventoryItemTags.PowerCell) != 0;
        }
        catch
        {
            return false;
        }
    }

    private static List<GrabbableObject> Collect()
    {
        Found.Clear();
        Seen.Clear();
        if (GrabbableTracker.instance == null || GrabbableTracker.restoringFromSaveData)
            return Found;

        try
        {
            var contents = GrabbableTracker.GetTruckContents();
            if (contents != null)
                for (int i = 0; i < contents.Count; i++)
                    Add(contents[i]);
        }
        catch (Exception ex)
        {
            MelonLoader.MelonLogger.Warning("Could not list truck contents: " + ex.Message);
        }
        return Found;
    }

    private static void Add(GrabbableObject item)
    {
        if (item != null && Seen.Add(item.Pointer) && IsBattery(item))
            Found.Add(item);
    }

    public static bool Charge(GrabbableObject item)
    {
        int max = item.MaxPowerPoints;
        if (max <= 0)
            return false;
        item.chargeableAccumulatedTime = 0f;
        if (item.chargeablePowerPoints >= max)
            return false;

        item.chargeablePowerPoints = max;
        // Reading functioning tells the truck system that an empty cell works again.
        var slot = item.containingTruckSystemSlot;
        if (slot != null)
            _ = slot.functioning;
        item.RefreshMaterial();
        return true;
    }

    // Returns how many batteries were found and sets how many needed charging.
    public static int RefillAll(out int charged)
    {
        charged = 0;
        var cells = Collect();
        foreach (var cell in cells)
        {
            try
            {
                if (Charge(cell))
                    charged++;
            }
            catch
            {
                // Ignore objects that are mid-despawn.
            }
        }
        if (charged > 0)
            _summaryAt = 0f;
        return cells.Count;
    }

    public static string Summary
    {
        get
        {
            if (Time.realtimeSinceStartup < _summaryAt)
                return _summary;
            _summaryAt = Time.realtimeSinceStartup + 0.5f;

            var cells = Collect();
            if (cells.Count == 0)
                return _summary = "Batteries: none found in the truck";

            float total = 0f, lowest = 1f;
            int slotted = 0;
            foreach (var cell in cells)
            {
                float c = Mathf.Clamp01(cell.ChargePercent);
                total += c;
                lowest = Mathf.Min(lowest, c);
                if (cell.containingTruckSystemSlot != null)
                    slotted++;
            }
            return _summary = $"Batteries: {cells.Count} ({slotted} installed, {cells.Count - slotted} spare)   Average charge: {total / cells.Count * 100f:0}%   Lowest: {lowest * 100f:0}%";
        }
    }
}
