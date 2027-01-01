using System;
using Il2Cpp;
using UnityEngine;

namespace AutoDock;

internal sealed class DockOffer
{
    public DockingBay Bay;
    public string BayName;
    public float Distance;
    public bool CanConfirm;
    public string BlockReason;
}

internal static class DockDetector
{
    public static float PromptRange => ModConfig.PromptRangeMeters;

    public static DockOffer FindOffer()
    {
        if (!GameAccess.InSave)
            return null;

        var truck = GameAccess.Truck;
        if (truck == null)
            return null;

        try
        {
            if (truck.IsDocked)
                return null;
        }
        catch
        {
            return null;
        }

        if (IsDockingInProgress())
            return null;

        var computer = GameAccess.Computer;

        DockingBay nearest = null;
        float nearestDistance = float.MaxValue;
        Vector3 truckPos = truck.transform.position;
        float range = PromptRange;

        try
        {
            var bays = DockingBay.AllActiveBays;
            if (bays == null)
                return null;

            int count = bays.Count;
            for (int i = 0; i < count; i++)
            {
                DockingBay bay = bays[i];
                if (!IsEligible(bay))
                    continue;

                float distance = Vector3.Distance(truckPos, BayPosition(bay));
                if (distance > range || distance >= nearestDistance)
                    continue;

                nearest = bay;
                nearestDistance = distance;
            }
        }
        catch (Exception ex)
        {
            MelonLoader.MelonLogger.Warning("Auto-Dock bay scan failed: " + ex.Message);
            return null;
        }

        if (nearest == null)
            return null;

        var offer = new DockOffer
        {
            Bay = nearest,
            BayName = DescribeBay(nearest),
            Distance = nearestDistance,
            CanConfirm = true,
            BlockReason = null
        };

        ApplyComputerRules(offer, computer);
        return offer;
    }

    public static bool IsDockingInProgress()
    {
        try
        {
            var truck = GameAccess.Truck;
            if (truck != null && truck.IsDocked)
                return true;
        }
        catch
        {
            // Keep checking the docking computer and nearby bays.
        }

        var computer = GameAccess.Computer;
        if (computer != null)
        {
            try
            {
                if (computer.IsActive)
                    return true;
            }
            catch
            {
                // Fall through to the published docking state.
            }

            try
            {
                if (computer.m_state != DockingComputer.DockingState.Inactive)
                    return true;
            }
            catch
            {
                // Fall through to the binding flags.
            }

            var state = ReadComputerState(computer);
            if (state != null)
            {
                if (state.active)
                    return true;
                if ((state.blockingDockingFlags & DockingComputer.BlockingDockingFlags.AlreadyDocking) != 0)
                    return true;
                if ((state.blockingDockingFlags & DockingComputer.BlockingDockingFlags.AlreadyDocked) != 0)
                    return true;
            }
        }

        try
        {
            var bays = DockingBay.AllActiveBays;
            if (bays == null)
                return false;

            int count = bays.Count;
            for (int i = 0; i < count; i++)
            {
                DockingBay bay = bays[i];
                if (bay == null)
                    continue;
                if (bay.m_autoDocking || bay.m_awaitingDockingCinematic)
                    return true;
            }
        }
        catch
        {
            // If bay state cannot be read, the popup can still use the computer flags.
        }

        return false;
    }

    public static bool IsEligible(DockingBay bay)
    {
        if (bay == null)
            return false;

        try
        {
            if (bay.m_state == DockingBay.State.Docked)
                return false;

            if (bay.m_state != DockingBay.State.Open && bay.m_state != DockingBay.State.Closed)
                return false;

            switch (bay.BayAvailability)
            {
                case DockingBay.Availability.NotAvailable:
                case DockingBay.Availability.OccupiedByFakeNPC:
                case DockingBay.Availability.Uninitialised:
                case DockingBay.Availability.OccupiedByPlayer:
                case DockingBay.Availability.AvailableToNPC:
                case DockingBay.Availability.OccupiedByNPC:
                case DockingBay.Availability.DeactivatingQuestBay:
                    return false;
            }

            if (bay.HasPermissionToDock() || bay.PermissionToDock)
                return true;

            switch (bay.BayAvailability)
            {
                case DockingBay.Availability.Available:
                case DockingBay.Availability.ManagedByStation:
                case DockingBay.Availability.QuestBay:
                case DockingBay.Availability.AvailableVenturePickUp:
                case DockingBay.Availability.AvailableVentureDropOff:
                    return true;
            }

            return false;
        }
        catch
        {
            return false;
        }
    }

    public static Vector3 BayPosition(DockingBay bay)
    {
        try
        {
            var hitch = bay.HitchPoint;
            if (hitch != null)
                return hitch.transform.position;
        }
        catch
        {
            // Fall back to the bay transform.
        }

        return bay.transform.position;
    }

    public static string DescribeBay(DockingBay bay)
    {
        try
        {
            string amenity = bay.AmenityDisplayName;
            string station = null;
            var parent = bay.ParentStation;
            if (parent != null)
                station = parent.StationNameDisplayString;

            if (!string.IsNullOrWhiteSpace(station) && !string.IsNullOrWhiteSpace(amenity))
                return station + "  ·  " + amenity;
            if (!string.IsNullOrWhiteSpace(amenity))
                return amenity;
            if (!string.IsNullOrWhiteSpace(station))
                return station;
            if (!string.IsNullOrWhiteSpace(bay.DockingBayId))
                return bay.DockingBayId;
        }
        catch
        {
            // Use a generic label if the bay name cannot be read.
        }

        return "Nearby docking bay";
    }

    public static DockingComputerState ReadComputerState(DockingComputer computer)
    {
        if (computer == null)
            return null;

        try
        {
            computer.RefreshBindingState();
        }
        catch
        {
            // Binding refresh is private in the original game; the last published state is still usable.
        }

        try
        {
            if (computer.m_stateBinding != null)
                return computer.m_stateBinding.Get();
        }
        catch
        {
            // Fall through to the cached binding state.
        }

        try
        {
            return computer.m_bindingState;
        }
        catch
        {
            return null;
        }
    }

    internal static void ApplyComputerRules(DockOffer offer, DockingComputer computer)
    {
        var state = ReadComputerState(computer);
        var flags = state != null ? state.blockingDockingFlags : 0;
        string safety = DescribeSafetyBlock(flags);

        if (ModConfig.VanillaRules)
        {
            bool unlocked = false;
            try
            {
                unlocked = computer != null && computer.m_autodockFeatureUnlocked != null && computer.m_autodockFeatureUnlocked.Get();
            }
            catch
            {
                unlocked = false;
            }

            bool computerReady = state != null && state.isComputerInstalled;
            bool allowed = (state != null && state.canRequestDocking) || ((unlocked || computerReady) && string.IsNullOrEmpty(safety));
            offer.CanConfirm = allowed;
            if (!allowed)
            {
                offer.BlockReason = safety ?? "Vanilla Auto-Dock is not available yet. Unlock CB Auto-Dock or install the Rank 10 Docking Computer.";
            }
            return;
        }

        if (!string.IsNullOrEmpty(safety) && IsHardBlock(flags))
        {
            offer.CanConfirm = false;
            offer.BlockReason = safety;
        }
    }

    public static bool IsHardBlock(DockingComputer.BlockingDockingFlags flags)
    {
        return (flags & DockingComputer.BlockingDockingFlags.AlreadyDocking) != 0
            || (flags & DockingComputer.BlockingDockingFlags.AlreadyDocked) != 0
            || (flags & DockingComputer.BlockingDockingFlags.TrailerHitched) != 0;
    }

    public static DockingComputer.BlockingDockingFlags OverridableFlags =>
        DockingComputer.BlockingDockingFlags.NoBayInRange
        | DockingComputer.BlockingDockingFlags.NoCorePower
        | DockingComputer.BlockingDockingFlags.NoFuel
        | DockingComputer.BlockingDockingFlags.NoMaglockPower
        | DockingComputer.BlockingDockingFlags.TooFast
        | DockingComputer.BlockingDockingFlags.CruiseControlOn
        | DockingComputer.BlockingDockingFlags.ThrusterState
        | DockingComputer.BlockingDockingFlags.PrevDockedTimer
        | DockingComputer.BlockingDockingFlags.AbortCooldown
        | DockingComputer.BlockingDockingFlags.UnavailableHere;

    public static string DescribeSafetyBlock(DockingComputer.BlockingDockingFlags flags)
    {
        if ((flags & DockingComputer.BlockingDockingFlags.AlreadyDocking) != 0)
            return "Auto-Dock is already running.";
        if ((flags & DockingComputer.BlockingDockingFlags.AlreadyDocked) != 0)
            return "The truck is already docked.";
        if ((flags & DockingComputer.BlockingDockingFlags.TrailerHitched) != 0)
            return "A trailer is hitched. Auto-Dock cannot complete this dock.";
        if ((flags & DockingComputer.BlockingDockingFlags.NoCorePower) != 0)
            return "Core power is offline.";
        if ((flags & DockingComputer.BlockingDockingFlags.NoFuel) != 0)
            return "The truck is out of fuel.";
        if ((flags & DockingComputer.BlockingDockingFlags.NoMaglockPower) != 0)
            return "Maglock power is offline.";
        if ((flags & DockingComputer.BlockingDockingFlags.TooFast) != 0)
            return "Slow down before Auto-Dock can take over.";
        if ((flags & DockingComputer.BlockingDockingFlags.CruiseControlOn) != 0)
            return "Turn cruise control off before Auto-Dock.";
        if ((flags & DockingComputer.BlockingDockingFlags.ThrusterState) != 0)
            return "Thrusters are not ready for Auto-Dock.";
        if ((flags & DockingComputer.BlockingDockingFlags.PrevDockedTimer) != 0)
            return "Wait a moment after undocking before Auto-Dock can start.";
        if ((flags & DockingComputer.BlockingDockingFlags.AbortCooldown) != 0)
            return "Auto-Dock is cooling down after an abort.";
        return null;
    }
}
