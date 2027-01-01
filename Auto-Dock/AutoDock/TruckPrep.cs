using Il2Cpp;
using UnityEngine;

namespace AutoDock;

internal static class TruckPrep
{
    public static void PrepareForTakeover()
    {
        var truck = GameAccess.Truck;
        var computer = GameAccess.Computer;

        try
        {
            var cruise = truck != null ? truck.CruiseControl : null;
            if (cruise == null && truck != null)
                cruise = truck.cruiseControl;
            cruise?.RequestState(false);
        }
        catch (System.Exception ex)
        {
            MelonLoader.MelonLogger.Warning("Auto-Dock cruise cancel failed: " + ex.Message);
        }

        try
        {
            if (truck != null)
            {
                truck.ForceVelocity(Vector3.zero);
                truck.ForceAngularVelocity(Vector3.zero);
            }
        }
        catch (System.Exception ex)
        {
            MelonLoader.MelonLogger.Warning("Auto-Dock speed settle failed: " + ex.Message);
        }

        try
        {
            if (computer != null)
            {
                computer.m_timeSinceLastDocked = 999f;
                computer.m_abortCooldown = 0f;
            }
        }
        catch (System.Exception ex)
        {
            MelonLoader.MelonLogger.Warning("Auto-Dock timer clear failed: " + ex.Message);
        }
    }
}
