using MelonLoader;
using UnityEngine;

namespace DeveloperMode;

public class DeveloperModeMod : MelonMod
{
    public override void OnInitializeMelon()
    {
        ModConfig.Init();
        LoggerInstance.Msg("Developer Mode 1.2.4 by GAM3RGOON loaded. Press ~ after a new game or saved game is loaded. Press F5 to quicksave. Esc closes the overlay.");
    }

    public override void OnUpdate()
    {
        CustomSplash.Tick();
        OverlayGui.CloseIfUnavailable();

        if (OverlayGui.Visible && Input.GetKeyDown(KeyCode.Escape))
            OverlayGui.CloseFromEscape();
        else if (ModConfig.TogglePressed())
            OverlayGui.Toggle();

        OverlayGui.HoldSession();
        QuickSave.Tick();

        if (GameAccess.InSave)
            TrainerController.Tick(Time.unscaledDeltaTime);
        NavDebug.Tick(Time.unscaledDeltaTime);
    }

    public override void OnLateUpdate()
    {
        OverlayGui.HoldSession();
    }

    public override void OnGUI()
    {
        NavDebug.Draw();
        OverlayGui.Draw();
        QuickSave.DrawToast();
    }

    public override void OnSceneWasUnloaded(int buildIndex, string sceneName)
    {
        TweakerCache.Restore();
        ItemSpawner.Reset();
        NavDebug.Reset();
    }

    public override void OnApplicationQuit()
    {
        NavDebug.StopRecording();
        TrainerController.RestoreOnUnload();
        ModConfig.Save();
    }

    public override void OnDeinitializeMelon()
    {
        NavDebug.StopRecording();
        TrainerController.RestoreOnUnload();
        ModConfig.Save();
    }
}
