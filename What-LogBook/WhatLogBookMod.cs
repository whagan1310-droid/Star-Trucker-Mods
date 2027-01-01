using MelonLoader;

namespace WhatLogBook;

public class WhatLogBookMod : MelonMod
{
    public override void OnInitializeMelon()
    {
        ModConfig.Init();
        LoggerInstance.Msg("What-LogBook 1.0.4 loaded. Open the Log Book to change Driver Handle and Vehicle Plate.");
        LoggerInstance.Msg("Press " + ModConfig.ToggleKeyCode + " to hide or show the overlay. Edit UserData/WhatLogBook.cfg to change saved names.");
    }

    public override void OnUpdate()
    {
        try
        {
            PlateApplier.Tick();
            OverlayGui.Tick();
            OverlayGui.HoldSession();
        }
        catch (System.Exception ex)
        {
            LoggerInstance.Warning("What-LogBook update failed: " + ex.Message);
        }
    }

    public override void OnLateUpdate()
    {
        OverlayGui.HoldSession();
    }

    public override void OnGUI()
    {
        OverlayGui.Draw();
    }

    public override void OnSceneWasUnloaded(int buildIndex, string sceneName)
    {
        OverlayGui.ForceClose();
        PlateApplier.ResetSession();
    }

    public override void OnApplicationQuit()
    {
        OverlayGui.ForceClose();
        ModConfig.Save();
    }

    public override void OnDeinitializeMelon()
    {
        OverlayGui.ForceClose();
        ModConfig.Save();
    }
}
