using System;
using System.IO;
using MelonLoader;
using MelonLoader.Utils;

namespace G3GModManager;

public class G3GModManagerMod : MelonMod
{
    private string _lastError;

    public override void OnInitializeMelon()
    {
        ModConfig.Init();
        LoggerInstance.Msg("G3G-Mod-Manager 1.0.2 by GAM3RGOON loaded. Choose Mods on the main menu or pause menu to open it.");
    }

    public override void OnUpdate()
    {
        try
        {
            MenuButtonHook.Tick();
            ManagerGui.Tick();
        }
        catch (Exception ex)
        {
            if (_lastError != ex.Message) { _lastError = ex.Message; LoggerInstance.Error("G3G-Mod-Manager update failed: " + ex); }
        }
    }

    public override void OnGUI() => ManagerGui.Draw();

    public override void OnApplicationQuit() => Restarter.OnQuit();
}

internal static class ModConfig
{
    public const string CategoryId = "G3GModManager";
    public static MelonPreferences_Category Category;
    public static MelonPreferences_Entry<bool> LogViewer;

    public static string Dir => Path.Combine(MelonEnvironment.UserDataDirectory, "G3GModManager");

    public static void Init()
    {
        Directory.CreateDirectory(Dir);
        Category = MelonPreferences.CreateCategory(CategoryId, "G3G-Mod-Manager");
        Category.SetFilePath("UserData/G3GModManager.cfg");
        LogViewer = Category.CreateEntry("LogViewer", false, "Log Viewer", "Shows the Log tab and warning and error counts next to each mod. MelonLoader's own log file is not affected.");
        Category.SaveToFile(false);
        MasterReset.Init(Category);
    }
}

internal static class Log
{
    public static void Info(string s) => Melon<G3GModManagerMod>.Logger.Msg(s);
    public static void Warn(string s) => Melon<G3GModManagerMod>.Logger.Warning(s);
    public static void Error(string s, Exception ex) => Melon<G3GModManagerMod>.Logger.Error(s + ": " + ex);
}
