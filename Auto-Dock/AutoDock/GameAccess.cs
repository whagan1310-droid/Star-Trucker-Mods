using Il2Cpp;
using UnityEngine;

namespace AutoDock;

internal static class GameAccess
{
    public static T Find<T>() where T : Object
    {
        try
        {
            return Object.FindObjectOfType<T>();
        }
        catch
        {
            return null;
        }
    }

    public static GameSettings Settings
    {
        get
        {
            try { return GameSettings.Get(); }
            catch { return GameSettings.instance; }
        }
    }

    public static NewGameSettings ActiveConfig
    {
        get
        {
            try { return GameSettings.ActiveConfig; }
            catch { return Settings?.activeGameSettings; }
        }
    }

    public static StarTruck Truck
    {
        get
        {
            try { return StarTruck.Get(); }
            catch { return StarTruck.instance; }
        }
    }

    public static DockingComputer Computer
    {
        get
        {
            try
            {
                var truck = Truck;
                return truck != null ? truck.dockingComputer : null;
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
                if (!StarTruck.ready || !PlayerProperties.ready || !GameSettings.ready || ActiveConfig == null)
                    return false;

                var save = SaveState.instance;
                if (save != null && save.saveSlotIdx == SaveState.SLOT_ID_UNSET)
                    return false;

                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    public static bool Same(Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase a, Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase b)
    {
        if (a == null || b == null)
            return false;
        return a.Pointer == b.Pointer;
    }
}
