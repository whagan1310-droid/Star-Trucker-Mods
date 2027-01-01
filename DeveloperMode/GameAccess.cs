using System;
using Il2Cpp;
using UnityEngine;

namespace DeveloperMode;

internal static class GameAccess
{
    public static T Find<T>() where T : UnityEngine.Object
    {
        try
        {
            return UnityEngine.Object.FindObjectOfType<T>();
        }
        catch
        {
            return null;
        }
    }

    public static T[] FindAll<T>() where T : UnityEngine.Object
    {
        try
        {
            return UnityEngine.Object.FindObjectsOfType<T>();
        }
        catch
        {
            return Array.Empty<T>();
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

    public static TruckPersistence Truck
    {
        get { return Find<TruckPersistence>(); }
    }

    public static FuelTank Fuel
    {
        get
        {
            var truck = Truck;
            if (truck != null && truck.fuelTank != null)
                return truck.fuelTank;
            return Find<FuelTank>();
        }
    }

    public static LifeSupport LifeSupport
    {
        get
        {
            var truck = Truck;
            if (truck != null && truck.lifeSupport != null)
                return truck.lifeSupport;
            return Find<LifeSupport>();
        }
    }

    public static HullState Hull
    {
        get { return Find<HullState>(); }
    }

    public static SuitStation Suit
    {
        get
        {
            if (SuitStation.s_instance != null)
                return SuitStation.s_instance;
            var truck = Truck;
            if (truck != null && truck.suitStation != null)
                return truck.suitStation;
            return Find<SuitStation>();
        }
    }

    public static GameplayTweakers Tweakers
    {
        get
        {
            if (GameplayTweakers.instance != null)
                return GameplayTweakers.instance;
            var truck = Truck;
            return truck?.tweakers;
        }
    }

    public static PlayerProperties Player
    {
        get
        {
            try { return PlayerProperties.Get(); }
            catch { return PlayerProperties.instance; }
        }
    }

    public static GameStatePersistence GameState
    {
        get
        {
            try { return GameStatePersistence.Get(); }
            catch { return GameStatePersistence.instance; }
        }
    }

    public static void NotifySettingsChanged()
    {
        var settings = Settings;
        if (settings == null)
            return;

        try
        {
            settings.NotifyGameSettingsChanged();
        }
        catch (Exception ex)
        {
            MelonLoader.MelonLogger.Warning($"NotifyGameSettingsChanged failed: {ex.Message}");
        }
    }

    public static void RefreshDebtState()
    {
        var bank = BankManager.instance;
        if (bank == null)
            return;

        try
        {
            bank.RefreshDebtState();
        }
        catch (Exception ex)
        {
            MelonLoader.MelonLogger.Warning($"RefreshDebtState failed: {ex.Message}");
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
}
