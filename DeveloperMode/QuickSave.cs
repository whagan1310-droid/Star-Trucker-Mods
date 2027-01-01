using Il2Cpp;
using Il2CppStarTruckSaveData;
using MelonLoader;
using UnityEngine;

namespace DeveloperMode;

internal static class QuickSave
{
    private static WaitSaveComplete _pendingSave;
    private static bool _waiting;
    private static bool _sawSaving;
    private static float _saveStartedAt;
    private static string _toast = "";
    private static float _toastUntil;

    public static void Tick()
    {
        if (_waiting)
            CheckPendingSave();

        if (ModConfig.QuicksaveKey == null || !Input.GetKeyDown(ModConfig.QuicksaveKey.Value))
            return;

        TrySave();
    }

    public static void DrawToast()
    {
        if (string.IsNullOrEmpty(_toast) || Time.unscaledTime > _toastUntil)
            return;

        float width = Mathf.Min(520f, Screen.width - 48f);
        var rect = new Rect((Screen.width - width) * 0.5f, 28f, width, 32f);
        Color previous = GUI.color;
        GUI.color = new Color(0.05f, 0.08f, 0.12f, 0.88f);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
        GUI.contentColor = new Color(0.75f, 0.95f, 1f, 1f);
        GUI.Label(new Rect(rect.x + 12f, rect.y + 6f, rect.width - 24f, 22f), _toast);
        GUI.contentColor = Color.white;
    }

    private static void TrySave()
    {
        if (!GameAccess.InSave || !SaveState.ready)
        {
            Show("Quicksave needs a loaded game.");
            return;
        }

        try
        {
            if (SaveState.IsSaving() || _waiting)
            {
                Show("Quicksave blocked: a save is already in progress.");
                return;
            }

            if (SaveState.IsSavingProhibited())
            {
                Show("Quicksave blocked: the game does not allow saving right now.");
                MelonLogger.Msg("Quicksave blocked because saving is prohibited.");
                return;
            }

            var save = SaveState.instance ?? SaveState.Get();
            if (save == null)
            {
                Show("Quicksave failed: save state is not ready.");
                return;
            }

            int slot = save.saveSlotIdx;
            if (slot == SaveState.SLOT_ID_UNSET || slot == SaveState.SLOT_ID_SHAREDONLY ||
                slot < 0 || slot > SaveState.MAX_SAVE_SLOT_IDX)
            {
                Show("Quicksave blocked: no current save slot.");
                return;
            }

            _pendingSave = SaveState.Save(SaveReasonData.USER_REQUESTED, slot);
            _waiting = true;
            _sawSaving = false;
            _saveStartedAt = Time.unscaledTime;
            Show("Quicksaving to slot " + slot + "...");
            MelonLogger.Msg("Quicksave started for slot " + slot + ".");
        }
        catch (System.Exception ex)
        {
            _waiting = false;
            _pendingSave = null;
            Show("Quicksave failed.");
            MelonLogger.Warning("Quicksave failed: " + ex.Message);
        }
    }

    private static void CheckPendingSave()
    {
        try
        {
            if (SaveState.IsSaving())
            {
                _sawSaving = true;
                return;
            }

            if (!_sawSaving && Time.unscaledTime - _saveStartedAt < 0.35f)
                return;

            _waiting = false;
            _pendingSave = null;
            Show("Quicksave complete.");
            MelonLogger.Msg("Quicksave complete.");
        }
        catch (System.Exception ex)
        {
            _waiting = false;
            _pendingSave = null;
            MelonLogger.Warning("Quicksave status check failed: " + ex.Message);
        }
    }

    private static void Show(string message)
    {
        _toast = message;
        _toastUntil = Time.unscaledTime + 2.5f;
    }
}
