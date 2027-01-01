using System;
using Il2Cpp;
using UnityEngine;

namespace AutoDock;

// Entry point for other mods, such as Trip-Cruse-Control.
public static class AutoDockApi
{
    public static bool PopupSuppressed { get; private set; }
    public static bool FeeExempt { get; private set; }

    // Hides the Auto-Dock popup and hotkey while another mod is driving.
    public static void SetPopupSuppressed(bool suppressed)
    {
        PopupSuppressed = suppressed;
        if (suppressed) PopupGui.ForceClose();
    }

    // Lets a charge from another mod through even if it equals the autodock fee.
    public static void SetFeeExempt(bool exempt) => FeeExempt = exempt;

    public static long GetFee()
    {
        try { return ModConfig.VanillaRules ? AutodockConversationState.AutodockFeeAmount : 0; }
        catch { return 0; }
    }

    // Starts docking at the given bay. Returns "" on success, otherwise the reason.
    public static string RequestDock(string bayId)
    {
        try
        {
            var truck = GameAccess.Truck;
            if (truck == null) return "The truck is not ready";
            if (truck.HitchedTrailersCount > 0) return "A trailer is hitched. Auto-Dock cannot complete this dock";
            if (DockDetector.IsDockingInProgress()) return "Auto-Dock is already running";

            DockingBay bay = null;
            var bays = DockingBay.AllActiveBays;
            for (int i = 0; bays != null && i < bays.Count; i++)
                if (bays[i] != null && bays[i].DockingBayId == bayId) { bay = bays[i]; break; }
            if (bay == null || !DockDetector.IsEligible(bay)) return "Docking bay " + bayId + " is not available";

            var computer = GameAccess.Computer;
            if (ModConfig.VanillaRules && computer != null)
            {
                computer.FindNearbyBays();
                var st = DockDetector.ReadComputerState(computer);
                if (st != null && st.targetBay != null && !GameAccess.Same(st.targetBay, bay)) return "The docking computer picked a different bay";
            }

            var offer = new DockOffer
            {
                Bay = bay,
                BayName = DockDetector.DescribeBay(bay),
                Distance = Vector3.Distance(truck.transform.position, DockDetector.BayPosition(bay)),
                CanConfirm = true
            };
            DockDetector.ApplyComputerRules(offer, computer);
            if (!offer.CanConfirm) return (offer.BlockReason ?? "Docking is blocked").TrimEnd('.');
            return DockActivator.Confirm(offer) ? "" : "Auto-Dock could not start";
        }
        catch (Exception ex)
        {
            MelonLoader.MelonLogger.Error("Auto-Dock request failed: " + ex);
            return "Auto-Dock failed";
        }
    }
}
