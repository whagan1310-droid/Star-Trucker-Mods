using System;
using Il2Cpp;
using UnityEngine;

namespace StarCabMaster;

internal static class VelcroHold
{
    private static bool _applied;
    private static IntPtr _truckPtr;
    private static Vector2 _original;
    private static bool _haveOriginal;

    public static void Reset()
    {
        Restore();
        _applied = false;
        _truckPtr = IntPtr.Zero;
    }

    public static void Tick()
    {
        var truck = GameAccess.Truck;
        if (truck == null || truck.tweakers == null)
        {
            if (_applied)
                Reset();
            return;
        }

        if (!ModConfig.Velcro.Value)
        {
            Restore();
            return;
        }

        try
        {
            if (_applied && _truckPtr == truck.Pointer && truck.tweakers._grabbableAccelerationGravityOn == Vector2.zero)
                return;

            if (!_haveOriginal || _truckPtr != truck.Pointer)
            {
                _original = truck.tweakers._grabbableAccelerationGravityOn;
                _haveOriginal = true;
            }

            truck.tweakers._grabbableAccelerationGravityOn = Vector2.zero;
            _truckPtr = truck.Pointer;
            if (!_applied)
                MelonLoader.MelonLogger.Msg("Star-Cab-Master: Velcro applied.");
            _applied = true;
        }
        catch (System.Exception ex)
        {
            MelonLoader.MelonLogger.Warning("Star-Cab-Master Velcro failed: " + ex.Message);
        }
    }

    private static void Restore()
    {
        if (!_applied || !_haveOriginal)
        {
            _applied = false;
            return;
        }

        try
        {
            var tweakers = GameAccess.Tweakers;
            if (tweakers != null)
                tweakers._grabbableAccelerationGravityOn = _original;
        }
        catch
        {
        }
        _applied = false;
    }
}
