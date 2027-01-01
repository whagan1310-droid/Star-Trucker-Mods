using MelonLoader;

namespace AutoDock;

public class AutoDockMod : MelonMod
{
    public override void OnInitializeMelon()
    {
        ModConfig.Init();
        LoggerInstance.Msg("Auto-Dock 1.0.10 loaded. Get close to an open dock, then Confirm or press " + ModConfig.ActivateKeyCode + ".");
        LoggerInstance.Msg(ModConfig.VanillaRules
            ? "Auto-Dock is using vanilla CB / Docking Computer rules."
            : "Auto-Dock is in free mode. Set UseVanillaRules = true in UserData/AutoDock.cfg to keep vanilla unlocks and fees.");
    }

    public override void OnUpdate()
    {
        PopupGui.Tick();
        PopupGui.HoldSession();
        DockActivator.Tick();
        RangeAssist.Tick();
    }

    public override void OnLateUpdate()
    {
        PopupGui.HoldSession();
    }

    public override void OnGUI()
    {
        PopupGui.Draw();
    }

    public override void OnSceneWasUnloaded(int buildIndex, string sceneName)
    {
        PopupGui.ForceClose();
        DockActivator.Reset();
        PopupGui.ClearPending();
    }

    public override void OnApplicationQuit()
    {
        PopupGui.ForceClose();
        ModConfig.Save();
    }

    public override void OnDeinitializeMelon()
    {
        PopupGui.ForceClose();
        ModConfig.Save();
    }
}
