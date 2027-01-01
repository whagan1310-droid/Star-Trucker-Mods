using Il2Cpp;
using MelonLoader;

namespace AutoDock;

internal static class DockActivator
{
    public static bool FreeBypass { get; private set; }

    public static bool Confirm(DockOffer offer)
    {
        if (offer == null || offer.Bay == null)
            return false;

        if (!offer.CanConfirm)
        {
            MelonLogger.Warning("Auto-Dock refused: " + (offer.BlockReason ?? "docking is blocked."));
            return false;
        }

        try
        {
            if (ModConfig.VanillaRules)
                return StartVanilla(offer);
            return StartFree(offer);
        }
        catch (System.Exception ex)
        {
            FreeBypass = false;
            RangeAssist.End();
            MelonLogger.Error("Auto-Dock activation failed: " + ex);
            return false;
        }
    }

    public static void Tick()
    {
        if (!FreeBypass)
            return;

        try
        {
            var computer = GameAccess.Computer;
            var truck = GameAccess.Truck;
            bool docking = computer != null && computer.IsActive;
            bool docked = truck != null && truck.IsDocked;
            if (!docking && !docked)
            {
                if (_bypassHold > 0f)
                {
                    _bypassHold -= UnityEngine.Time.unscaledDeltaTime;
                    return;
                }

                FreeBypass = false;
            }
        }
        catch
        {
            FreeBypass = false;
        }
    }

    public static void Reset()
    {
        FreeBypass = false;
        _bypassHold = 0f;
        RangeAssist.End();
    }

    private static float _bypassHold;

    private static bool StartVanilla(DockOffer offer)
    {
        var computer = GameAccess.Computer;
        var state = DockDetector.ReadComputerState(computer);
        if (state == null || !state.canRequestDocking)
        {
            MelonLogger.Warning("Vanilla Auto-Dock is not available for " + offer.BayName + ".");
            return false;
        }

        var conversation = AutodockConversationState.Get();
        if (conversation != null)
        {
            conversation.InitiateAutodockSequence();
            MelonLogger.Msg("Vanilla Auto-Dock started for " + offer.BayName + ".");
            return true;
        }

        if (computer == null)
        {
            MelonLogger.Warning("Docking computer is not available.");
            return false;
        }

        computer.FindNearbyBays();
        computer.Activate();
        MelonLogger.Msg("Docking computer activated for " + offer.BayName + ".");
        return true;
    }

    private static bool StartFree(DockOffer offer)
    {
        var computer = GameAccess.Computer;
        if (computer == null)
        {
            MelonLogger.Warning("Docking computer is not available.");
            return false;
        }

        FreeBypass = true;
        _bypassHold = 4f;
        RangeAssist.Begin(offer.Bay);

        MelonLogger.Msg("Auto-Dock step: settle truck.");
        TruckPrep.PrepareForTakeover();

        MelonLogger.Msg("Auto-Dock step: select bay.");
        try
        {
            computer.m_ticksUntilRecheckState = 1;
            computer.FindNearbyBays();
            RangeAssist.InjectBay(computer);
            computer.OnSimulationTick(0.05f);
            RangeAssist.InjectBay(computer);
            computer.RefreshBindingState();
        }
        catch (System.Exception ex)
        {
            MelonLogger.Warning("Auto-Dock bay select failed: " + ex.Message);
        }

        MelonLogger.Msg("Auto-Dock step: read computer state.");
        var state = DockDetector.ReadComputerState(computer);
        if (state != null && DockDetector.IsHardBlock(state.blockingDockingFlags))
        {
            FreeBypass = false;
            RangeAssist.End();
            MelonLogger.Warning("Auto-Dock refused: " + DockDetector.DescribeSafetyBlock(state.blockingDockingFlags));
            return false;
        }

        if (state == null || state.targetBay == null)
        {
            FreeBypass = false;
            RangeAssist.End();
            MelonLogger.Warning("Auto-Dock could not lock onto " + offer.BayName + ".");
            return false;
        }

        MelonLogger.Msg("Auto-Dock step: activate computer.");
        computer.Activate();
        MelonLogger.Msg("Free Auto-Dock started for " + offer.BayName + ".");
        return true;
    }
}
