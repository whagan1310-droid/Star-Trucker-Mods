using System;
using MelonLoader;
using UnityEngine;

namespace StarBoards;

public class StarBoardsMod : MelonMod
{
    private string _lastError;

    public override void OnInitializeMelon()
    {
        ModConfig.Init();
        ImageLibrary.Init();
        BoardStore.Load();
        LoggerInstance.Msg($"StarBoards 1.0.1 by GAM3RGOON loaded. Mode: {ModConfig.Mode.Value}. Press {ModConfig.MenuKey.Value} in a loaded game to open the menu.");
    }

    public override void OnUpdate()
    {
        try
        {
            BoardRenderer.Tick();
            MenuGui.Tick();
        }
        catch (Exception ex)
        {
            if (_lastError != ex.Message) { _lastError = ex.Message; LoggerInstance.Error("StarBoards update failed: " + ex); }
        }
    }

    public override void OnLateUpdate() => MenuGui.Hold();

    public override void OnGUI() => MenuGui.Draw();

    public override void OnApplicationQuit() => ModConfig.Save();
}

internal static class Log
{
    public static void Info(string s) => Melon<StarBoardsMod>.Logger.Msg(s);
    public static void Warn(string s) => Melon<StarBoardsMod>.Logger.Warning(s);
    public static void Error(string s, Exception ex) => Melon<StarBoardsMod>.Logger.Error(s + ": " + ex);
}
