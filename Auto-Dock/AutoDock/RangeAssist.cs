using Il2Cpp;
using UnityEngine;

namespace AutoDock;

internal static class RangeAssist
{
    private static bool _active;
    private static float _holdSeconds;
    private static DockingBay _bay;

    public static bool Active => _active;
    public static DockingBay Bay => _bay;

    public static void Begin(DockingBay bay)
    {
        End();
        _bay = bay;
        _active = bay != null;
        _holdSeconds = 8f;
    }

    public static void InjectBay(DockingComputer computer)
    {
        if (!_active || computer == null || _bay == null)
            return;

        try
        {
            var nearby = computer.m_nearbyBays;
            if (nearby == null)
                return;

            nearby.Clear();
            nearby.Add(_bay);

            var truck = GameAccess.Truck;
            if (truck != null)
                computer.m_distToClosestBay = Vector3.Distance(truck.transform.position, DockDetector.BayPosition(_bay));

            var destination = _bay.DockingComputerDestination;
            if (destination != null)
                computer.m_highlightedDestination = destination;
        }
        catch (System.Exception ex)
        {
            MelonLoader.MelonLogger.Warning("Auto-Dock bay inject failed: " + ex.Message);
        }
    }

    public static bool IsAssistedDestination(DockingComputerDestination destination)
    {
        if (!_active || destination == null || _bay == null)
            return false;

        try
        {
            var assisted = _bay.DockingComputerDestination;
            return assisted != null && GameAccess.Same(assisted, destination);
        }
        catch
        {
            return false;
        }
    }

    public static void Tick()
    {
        if (!_active)
            return;

        try
        {
            var truck = GameAccess.Truck;
            if (truck != null && truck.IsDocked)
            {
                End();
                return;
            }

            if (DockDetector.IsDockingInProgress() || DockActivator.FreeBypass)
                return;

            if (_holdSeconds > 0f)
            {
                _holdSeconds -= Time.unscaledDeltaTime;
                return;
            }

            End();
        }
        catch
        {
            End();
        }
    }

    public static void End()
    {
        _active = false;
        _holdSeconds = 0f;
        _bay = null;
    }
}
