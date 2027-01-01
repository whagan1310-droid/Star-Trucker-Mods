using System;
using Il2Cpp;
using Il2Cppcom.monsterandmonster.Menu;
using UnityEngine;

namespace WhatLogBook;

internal static class GameAccess
{
    private static bool _blockedLogBookInput;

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
            var found = UnityEngine.Object.FindObjectsOfType<T>();
            return found ?? Array.Empty<T>();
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

    public static StarTruck Truck
    {
        get
        {
            try { return StarTruck.Get(); }
            catch { return StarTruck.instance; }
        }
    }

    public static CustomizationState Customization
    {
        get
        {
            try
            {
                var truck = Truck;
                if (truck != null)
                {
                    var fromTruck = truck.GetComponent<CustomizationState>();
                    if (fromTruck != null)
                        return fromTruck;
                }
            }
            catch
            {
            }

            return Find<CustomizationState>();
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

    public static bool LogBookOpen
    {
        get
        {
            try
            {
                var screen = FindLogBook();
                return screen != null && screen.isActiveAndEnabled;
            }
            catch
            {
                return false;
            }
        }
    }

    public static LogBookTabsScreen FindLogBook()
    {
        try
        {
            var screen = Find<LogBookTabsScreen>();
            if (screen == null)
                return null;
            return screen;
        }
        catch
        {
            return null;
        }
    }

    public static void SetLogBookInputBlocked(bool blocked)
    {
        try
        {
            ScreenController screen = FindLogBook();
            if (screen == null)
            {
                _blockedLogBookInput = false;
                return;
            }

            var flags = screen.inputFocusBlockingFlags;
            if (blocked)
            {
                screen.inputFocusBlockingFlags = flags | ScreenController.InputFocusBlockingFlags.PopupActive;
                _blockedLogBookInput = true;
            }
            else if (_blockedLogBookInput)
            {
                screen.inputFocusBlockingFlags = flags & ~ScreenController.InputFocusBlockingFlags.PopupActive;
                _blockedLogBookInput = false;
            }
        }
        catch
        {
            _blockedLogBookInput = false;
        }
    }
}
