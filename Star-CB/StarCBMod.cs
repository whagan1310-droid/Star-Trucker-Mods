using MelonLoader;

namespace StarCB;

public class StarCBMod : MelonMod
{
    public override void OnInitializeMelon()
    {
        ModConfig.Init();
        LoggerInstance.Msg("Star-CB 1.0.0 by GAM3RGOON loaded.");
        LoggerInstance.Msg("Press " + ModConfig.MicKeyCode + " in the seat to grab or hang up the CB mic. Reply choices stay on screen while the mic is held.");
    }

    public override void OnUpdate()
    {
        CbMic.Tick();
    }

    public override void OnSceneWasUnloaded(int buildIndex, string sceneName)
    {
        CbMic.Reset();
    }

    public override void OnApplicationQuit()
    {
        CbMic.Reset();
        ModConfig.Save();
    }

    public override void OnDeinitializeMelon()
    {
        CbMic.Reset();
        ModConfig.Save();
    }
}
