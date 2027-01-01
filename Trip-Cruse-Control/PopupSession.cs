using Il2Cpp;
using UnityEngine;

namespace TripCruseControl;

internal static class PopupSession
{
    private static bool _active;
    private static bool _savedCursorVisible;
    private static CursorLockMode _savedLockState;
    private static float _savedTimeScale = 1f;
    private static PauseController _pauseController;
    private static Il2CppSystem.Object _pauser;

    public static bool Active => _active;

    public static void Begin()
    {
        if (_active)
            return;

        _savedCursorVisible = Cursor.visible;
        _savedLockState = Cursor.lockState;
        _savedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        _active = true;
        Hold();
        PauseGame();
    }

    public static void Hold()
    {
        if (!_active)
            return;

        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
        if (Time.timeScale != 0f)
            Time.timeScale = 0f;
    }

    public static void End()
    {
        if (!_active)
            return;

        ResumeGame();
        Time.timeScale = _savedTimeScale > 0f ? _savedTimeScale : 1f;
        Cursor.visible = _savedCursorVisible;
        Cursor.lockState = _savedLockState;
        _active = false;
    }

    private static void PauseGame()
    {
        try
        {
            _pauseController = GameAccess.Find<PauseController>();
            _pauser = GameAccess.Settings;
            if (_pauseController != null && _pauser != null)
                _pauseController.AddPauser(_pauser);
        }
        catch (System.Exception ex)
        {
            MelonLoader.MelonLogger.Warning("Trip-Cruse-Control pause failed: " + ex.Message);
        }

        Time.timeScale = 0f;
    }

    private static void ResumeGame()
    {
        try
        {
            if (_pauseController != null && _pauser != null)
                _pauseController.RemovePauser(_pauser);
        }
        catch (System.Exception ex)
        {
            MelonLoader.MelonLogger.Warning("Trip-Cruse-Control resume failed: " + ex.Message);
        }

        _pauseController = null;
        _pauser = null;
    }
}
