using System;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace StarCB;

internal static class CbMic
{
    private static string _lastError;

    public static bool MicHeld => GameAccess.MicHeld;

    public static void Tick()
    {
        if (ModConfig.Enabled == null || !ModConfig.Enabled.Value)
            return;

        try
        {
            if (!Input.GetKeyDown(ModConfig.MicKeyCode))
                return;
            if (!CanToggle())
                return;
            Toggle();
        }
        catch (Exception ex)
        {
            if (_lastError != ex.Message)
            {
                _lastError = ex.Message;
                MelonLogger.Error("Star-CB mic toggle failed: " + ex);
            }
        }
    }

    public static void Reset()
    {
        _lastError = null;
        GameAccess.Reset();
    }

    private static bool CanToggle()
    {
        if (!GameAccess.InSave)
            return false;
        if (!GameAccess.PlayerInSeat)
            return false;
        if (GameAccess.GamePaused)
            return false;
        if (!GameAccess.InputAvailable)
            return false;
        if (GameAccess.TextFieldFocused)
            return false;
        return true;
    }

    private static void Toggle()
    {
        var target = GameAccess.HandsetTarget;
        if (target != null)
        {
            if (!InteractRaycaster.IsInteractAllowed(target))
                return;
            target.OnPrimaryInteract(true);
            return;
        }

        var radio = GameAccess.Radio;
        if (radio == null)
            return;
        if (!radio.available && !radio.interactable && !GameAccess.MicHeld)
            return;
        radio.OnInteract();
    }
}
