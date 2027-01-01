using System;
using Il2Cpp;
using UnityEngine;

namespace StarCB;

internal static class GameAccess
{
    private static CBRadioController _radio;
    private static PauseController _pause;
    private static float _nextRadioFind;
    private static float _nextPauseFind;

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

    public static bool PlayerInSeat
    {
        get
        {
            try
            {
                var truck = Truck;
                if (truck == null)
                    return false;
                if (truck.playerInSeatBinding != null)
                    return truck.playerInSeatBinding.Get();
                var seat = TruckSeat.instance;
                return seat != null && seat.interactMode == TruckSeat.InteractMode.EXIT;
            }
            catch
            {
                return false;
            }
        }
    }

    public static StarTruckerInput Input
    {
        get
        {
            try
            {
                if (StarTruckerInput.instance != null)
                    return StarTruckerInput.instance;
                return StarTruckerInput.Get();
            }
            catch
            {
                return null;
            }
        }
    }

    public static bool InputAvailable
    {
        get
        {
            try
            {
                var input = Input;
                return input != null && input.available;
            }
            catch
            {
                return false;
            }
        }
    }

    public static bool GamePaused
    {
        get
        {
            try
            {
                if (Time.timeScale == 0f)
                    return true;
                var pause = Pause;
                return pause != null && pause.GameIsPaused();
            }
            catch
            {
                return Time.timeScale == 0f;
            }
        }
    }

    public static CBRadioController Radio
    {
        get
        {
            if (_radio != null)
                return _radio;
            float now = Time.realtimeSinceStartup;
            if (now < _nextRadioFind)
                return null;
            _nextRadioFind = now + 2f;
            try { _radio = UnityEngine.Object.FindObjectOfType<CBRadioController>(); }
            catch { _radio = null; }
            return _radio;
        }
    }

    public static bool MicHeld
    {
        get
        {
            try
            {
                var radio = Radio;
                if (radio != null)
                {
                    if (radio.active)
                        return true;
                    if (radio.cbHeldBinding != null && radio.cbHeldBinding.Get())
                        return true;
                }
                var seat = TruckSeat.instance;
                if (seat != null && seat.micHeld)
                    return true;
                var input = Input;
                return input != null && input.usingCBRadio;
            }
            catch
            {
                return false;
            }
        }
    }

    public static InteractTarget HandsetTarget
    {
        get
        {
            try
            {
                var truck = Truck;
                return truck != null ? truck.grabReplaceCBHandsetInteractTarget : null;
            }
            catch
            {
                return null;
            }
        }
    }

    public static bool TextFieldFocused
    {
        get
        {
            try { return GUIUtility.keyboardControl != 0; }
            catch { return false; }
        }
    }

    public static void Reset()
    {
        _radio = null;
        _pause = null;
        _nextRadioFind = 0f;
        _nextPauseFind = 0f;
    }

    private static PauseController Pause
    {
        get
        {
            if (_pause != null)
                return _pause;
            float now = Time.realtimeSinceStartup;
            if (now < _nextPauseFind)
                return null;
            _nextPauseFind = now + 2f;
            try { _pause = UnityEngine.Object.FindObjectOfType<PauseController>(); }
            catch { _pause = null; }
            return _pause;
        }
    }
}
