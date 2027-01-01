using MelonLoader;

namespace StarCabMaster;

public class StarCabMasterMod : MelonMod
{
    public override void OnInitializeMelon()
    {
        ModConfig.Init();
        LoggerInstance.Msg("Star-Cab-Master 1.0.0 by GAM3RGOON loaded.");
        LoggerInstance.Msg("Dock recovery, auto climate, flare sunscreen, UCC half wear, and Velcro are on by default.");
    }

    public override void OnUpdate()
    {
        DockRecovery.Tick();
        ClimateControl.Tick();
        FlareSunscreen.Tick();
        VelcroHold.Tick();
    }

    public override void OnGUI()
    {
        ToastGui.Draw();
    }

    public override void OnSceneWasUnloaded(int buildIndex, string sceneName)
    {
        DockRecovery.Reset();
        ClimateControl.Reset();
        FlareSunscreen.Reset();
        VelcroHold.Reset();
    }

    public override void OnApplicationQuit()
    {
        VelcroHold.Reset();
        ModConfig.Save();
    }

    public override void OnDeinitializeMelon()
    {
        VelcroHold.Reset();
        ModConfig.Save();
    }
}
