using System;
using Il2Cpp;
using UnityEngine;

namespace StarCabMaster;

internal static class GameAccess
{
    public static StarTruck Truck
    {
        get
        {
            try
            {
                if (StarTruck.instance != null)
                    return StarTruck.instance;
                return StarTruck.Get();
            }
            catch
            {
                return null;
            }
        }
    }

    public static bool InSave
    {
        get
        {
            try
            {
                return Truck != null && GrabbableTracker.instance != null && !GrabbableTracker.restoringFromSaveData;
            }
            catch
            {
                return false;
            }
        }
    }

    public static bool IsDocked
    {
        get
        {
            try
            {
                var truck = Truck;
                return truck != null && truck.IsDocked;
            }
            catch
            {
                return false;
            }
        }
    }

    public static TruckPersistence Persistence
    {
        get
        {
            try { return UnityEngine.Object.FindObjectOfType<TruckPersistence>(); }
            catch { return null; }
        }
    }

    public static TemperatureControlUnit Climate
    {
        get
        {
            try
            {
                var persist = Persistence;
                if (persist != null && persist.temperatureControlUnit != null)
                    return persist.temperatureControlUnit;
                return UnityEngine.Object.FindObjectOfType<TemperatureControlUnit>();
            }
            catch
            {
                return null;
            }
        }
    }

    public static DashboardControls Dash
    {
        get
        {
            try
            {
                var persist = Persistence;
                if (persist != null && persist.dashboardControls != null)
                    return persist.dashboardControls;
                return UnityEngine.Object.FindObjectOfType<DashboardControls>();
            }
            catch
            {
                return null;
            }
        }
    }

    public static ShutterController Shutters
    {
        get
        {
            try { return UnityEngine.Object.FindObjectOfType<ShutterController>(); }
            catch { return null; }
        }
    }

    public static GameplayTweakers Tweakers
    {
        get
        {
            try
            {
                var truck = Truck;
                if (truck != null && truck.tweakers != null)
                    return truck.tweakers;
                return GameplayTweakers.instance;
            }
            catch
            {
                return null;
            }
        }
    }

    public static string ItemId(GrabbableObject item)
    {
        try
        {
            if (item == null)
                return "";
            if (!string.IsNullOrEmpty(item.catalogueId))
                return item.catalogueId;
            var desc = item.description;
            return desc != null ? desc.id ?? "" : "";
        }
        catch
        {
            return "";
        }
    }

    public static bool HasTag(GrabbableObject item, InventoryItemTags tag)
    {
        try { return item != null && (item.tags & tag) != 0; }
        catch { return false; }
    }

    public static bool Same(UnityEngine.Object a, UnityEngine.Object b)
    {
        try { return a != null && b != null && a.Pointer == b.Pointer; }
        catch { return false; }
    }

    public static T ReadBinding<T>(TruckSystemsBinding<T> binding, T fallback)
    {
        try
        {
            if (binding == null)
                return fallback;
            return binding.Get();
        }
        catch
        {
            try { return binding.value; }
            catch { return fallback; }
        }
    }
}
