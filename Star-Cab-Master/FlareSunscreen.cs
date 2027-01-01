using System;
using Il2Cpp;
using UnityEngine;

namespace StarCabMaster;

internal static class FlareSunscreen
{
    private static bool _flareActive;
    private static bool _closedByMod;
    private static bool _warnedLocked;
    private static bool _warnedFail;
    private static float _closeIssuedAt;

    public static void Reset()
    {
        _flareActive = false;
        _closedByMod = false;
        _warnedLocked = false;
        _warnedFail = false;
        _closeIssuedAt = 0f;
    }

    public static void Tick()
    {
        if (!ModConfig.FlareSunscreen.Value || !GameAccess.InSave)
        {
            if (_flareActive)
                Reset();
            return;
        }

        bool flare = FlareNow();
        if (flare && !_flareActive)
            BeginFlare();
        else if (flare)
            HoldClosed();
        else if (_flareActive)
            EndFlare();
    }

    private static bool FlareNow()
    {
        try
        {
            var flare = SolarFlareController.ActiveInstance;
            if (flare == null)
                return false;
            var state = flare.m_flareState;
            if (state == SolarFlareController.FlareState.FadeIn || state == SolarFlareController.FlareState.Active)
                return true;
            return SolarFlareController.CurrentIntensityPercent > 0.05f
                && state != SolarFlareController.FlareState.None
                && state != SolarFlareController.FlareState.FadeOut;
        }
        catch
        {
            return false;
        }
    }

    private static void BeginFlare()
    {
        _flareActive = true;
        _warnedLocked = false;
        _warnedFail = false;
        _closedByMod = false;

        if (!ClimateControl.ClimateReady(GameAccess.Climate))
        {
            ToastGui.Show("Solar flare detected.", 5f);
            return;
        }

        if (!ShuttersUnlocked())
        {
            ToastGui.Show("Solar flare: sunscreen is still locked.", 6f);
            _warnedLocked = true;
            return;
        }

        if (ShuttersOpen())
        {
            ToastGui.Show("Solar flare: sunscreen closing.", 5f);
            CloseShutters();
        }
        else
        {
            ToastGui.Show("Solar flare: sunscreen already closed.", 4f);
        }
    }

    private static void HoldClosed()
    {
        if (!ShuttersUnlocked())
        {
            if (!_warnedLocked)
            {
                ToastGui.Show("Solar flare: sunscreen is still locked.", 6f);
                _warnedLocked = true;
            }
            return;
        }

        if (!ShuttersOpen())
        {
            _warnedFail = false;
            return;
        }

        if (_closeIssuedAt > 0f && Time.unscaledTime - _closeIssuedAt > 2.5f && !_warnedFail)
        {
            ToastGui.Show("Solar flare: sunscreen failed to close.", 6f);
            _warnedFail = true;
        }

        CloseShutters();
    }

    private static void EndFlare()
    {
        _flareActive = false;
        if (_closedByMod && ShuttersUnlocked() && !ShuttersOpen())
        {
            try
            {
                var shutters = GameAccess.Shutters;
                if (shutters != null && !Animating(shutters))
                    shutters.OnInteract();
                ToastGui.Show("Solar flare ended: sunscreen opening.", 4f);
            }
            catch (Exception ex)
            {
                MelonLoader.MelonLogger.Warning("Star-Cab-Master sunscreen reopen failed: " + ex.Message);
            }
        }
        _closedByMod = false;
        _closeIssuedAt = 0f;
        _warnedLocked = false;
        _warnedFail = false;
    }

    private static void CloseShutters()
    {
        try
        {
            var shutters = GameAccess.Shutters;
            if (shutters == null || Animating(shutters) || !ShuttersOpen())
                return;
            shutters.OnInteract();
            _closedByMod = true;
            _closeIssuedAt = Time.unscaledTime;
        }
        catch (Exception ex)
        {
            if (!_warnedFail)
            {
                ToastGui.Show("Solar flare: sunscreen failed to close.", 6f);
                _warnedFail = true;
            }
            MelonLoader.MelonLogger.Warning("Star-Cab-Master sunscreen close failed: " + ex.Message);
        }
    }

    private static bool ShuttersOpen()
    {
        try
        {
            var shutters = GameAccess.Shutters;
            if (shutters != null && shutters.shuttersOpenBinding != null)
                return GameAccess.ReadBinding(shutters.shuttersOpenBinding, true);
            var climate = GameAccess.Climate;
            if (climate != null)
                return GameAccess.ReadBinding(climate.shuttersOpenBinding, true);
        }
        catch
        {
        }
        return true;
    }

    private static bool ShuttersUnlocked()
    {
        try
        {
            var shutters = GameAccess.Shutters;
            if (shutters != null && shutters.shuttersUnlockedBinding != null)
                return shutters.shuttersUnlockedBinding.Get();
            var query = ConversationGameStateQuery.instance;
            if (query != null && query.solarShuttersUnlocked != null)
                return query.solarShuttersUnlocked.Get();
        }
        catch
        {
        }
        return false;
    }

    private static bool Animating(ShutterController shutters)
    {
        try
        {
            return shutters.animator != null && shutters.animator.animating;
        }
        catch
        {
            return false;
        }
    }
}
