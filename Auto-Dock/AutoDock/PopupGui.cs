using System;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace AutoDock;

internal static class PopupGui
{
    private static readonly Color Panel = new Color(0.07f, 0.05f, 0.03f, 0.94f);
    private static readonly Color PanelEdge = new Color(0.86f, 0.48f, 0.10f, 1f);
    private static readonly Color TitleOrange = new Color(0.96f, 0.58f, 0.16f, 1f);
    private static readonly Color BodyText = new Color(0.93f, 0.90f, 0.84f, 1f);
    private static readonly Color MutedText = new Color(0.72f, 0.66f, 0.56f, 1f);
    private static readonly Color ConfirmFill = new Color(0.95f, 0.78f, 0.16f, 1f);
    private static readonly Color ConfirmText = new Color(0.12f, 0.08f, 0.04f, 1f);
    private static readonly Color CancelFill = new Color(0.16f, 0.13f, 0.10f, 1f);
    private static readonly Color WarnText = new Color(0.96f, 0.62f, 0.22f, 1f);

    private static bool _visible;
    private static DockOffer _offer;
    private static DockOffer _pendingStart;
    private static System.IntPtr _dismissedBay;
    private static bool _holdClosed;
    private static System.IntPtr _holdBay;
    private static string _lastDrawError;

    public static bool Visible => _visible;

    public static void Tick()
    {
        if (AutoDockApi.PopupSuppressed)
        {
            _pendingStart = null;
            ForceClose();
            return;
        }

        if (_pendingStart != null)
        {
            var pending = _pendingStart;
            _pendingStart = null;
            StartOffer(pending);
            return;
        }

        if (!GameAccess.InSave)
        {
            _pendingStart = null;
            ForceClose();
            ClearHold();
            _dismissedBay = System.IntPtr.Zero;
            return;
        }

        var truck = GameAccess.Truck;
        try
        {
            if (truck != null && truck.IsDocked)
            {
                ForceClose();
                ClearHold();
                _dismissedBay = System.IntPtr.Zero;
                return;
            }
        }
        catch
        {
            ForceClose();
            return;
        }

        if (DockDetector.IsDockingInProgress() || DockActivator.FreeBypass)
        {
            ForceClose();
            return;
        }

        if (_holdClosed)
        {
            if (ShouldReleaseHold())
                ClearHold();
            else
                return;
        }

        if (Input.GetKeyDown(ModConfig.ActivateKeyCode))
        {
            TryHotkeyActivate();
            return;
        }

        if (_visible)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Cancel();
                return;
            }

            var refreshed = DockDetector.FindOffer();
            if (refreshed == null || _offer == null || !GameAccess.Same(refreshed.Bay, _offer.Bay))
            {
                ForceClose();
                return;
            }

            _offer = refreshed;
            return;
        }

        if (IsForeignPause())
            return;

        var offer = DockDetector.FindOffer();
        if (offer == null)
        {
            _dismissedBay = System.IntPtr.Zero;
            return;
        }

        if (_dismissedBay != System.IntPtr.Zero && offer.Bay != null && offer.Bay.Pointer == _dismissedBay)
            return;

        if (!offer.CanConfirm && IsSilentBlock(offer.BlockReason))
            return;

        if (ModConfig.VanillaRules && !offer.CanConfirm)
            return;

        Open(offer);
    }

    public static void HoldSession()
    {
        if (_visible)
            PopupSession.Hold();
    }

    public static void Draw()
    {
        if (!_visible || _offer == null)
            return;

        PopupSession.Hold();

        try
        {
            DrawInternal();
            _lastDrawError = null;
        }
        catch (Exception ex)
        {
            string message = ex.GetType().Name + ": " + ex.Message;
            if (_lastDrawError != message)
            {
                _lastDrawError = message;
                MelonLogger.Error("Auto-Dock popup draw failed: " + ex);
            }
        }
    }

    public static void ClearPending()
    {
        _pendingStart = null;
    }

    public static void ForceClose()
    {
        if (!_visible)
            return;

        _visible = false;
        _offer = null;
        PopupSession.End();
    }

    private static void Open(DockOffer offer)
    {
        _offer = offer;
        _visible = true;
        PopupSession.Begin();
        MelonLogger.Msg("Auto-Dock popup shown for " + offer.BayName + ".");
    }

    private static void Cancel()
    {
        if (_offer != null && _offer.Bay != null)
            _dismissedBay = _offer.Bay.Pointer;

        MelonLogger.Msg("Auto-Dock cancelled.");
        ForceClose();
    }

    private static void Confirm()
    {
        _pendingStart = _offer;
        ForceClose();
    }

    private static void TryHotkeyActivate()
    {
        if (!GameAccess.InSave || DockDetector.IsDockingInProgress() || DockActivator.FreeBypass)
            return;

        var offer = _visible && _offer != null ? _offer : DockDetector.FindOffer();
        if (offer == null)
        {
            MelonLogger.Msg("Auto-Dock hotkey pressed, but no dock is in range.");
            return;
        }

        if (!offer.CanConfirm)
        {
            MelonLogger.Warning("Auto-Dock hotkey refused: " + (offer.BlockReason ?? "docking is blocked."));
            return;
        }

        MelonLogger.Msg("Auto-Dock started from " + ModConfig.ActivateKeyCode + " for " + offer.BayName + ".");
        StartOffer(offer);
    }

    private static void StartOffer(DockOffer offer)
    {
        ForceClose();
        if (offer == null)
            return;

        if (!DockActivator.Confirm(offer))
            return;

        _holdClosed = true;
        _holdBay = offer.Bay != null ? offer.Bay.Pointer : System.IntPtr.Zero;
        _dismissedBay = _holdBay;
    }

    private static bool ShouldReleaseHold()
    {
        if (DockDetector.IsDockingInProgress() || DockActivator.FreeBypass)
            return false;

        var offer = DockDetector.FindOffer();
        if (offer == null || offer.Bay == null)
            return true;

        return _holdBay == System.IntPtr.Zero || offer.Bay.Pointer != _holdBay;
    }

    private static void ClearHold()
    {
        _holdClosed = false;
        _holdBay = System.IntPtr.Zero;
    }

    private static bool IsSilentBlock(string reason)
    {
        return reason == "Auto-Dock is already running." || reason == "The truck is already docked.";
    }

    private static bool IsForeignPause()
    {
        try
        {
            var pause = GameAccess.Find<PauseController>();
            return pause != null && pause.GameIsPaused();
        }
        catch
        {
            return false;
        }
    }

    private static void DrawInternal()
    {
        float width = Math.Min(460f, Screen.width - 48f);
        float height = _offer.CanConfirm ? 220f : 252f;
        var window = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);

        Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0.02f, 0.01f, 0.00f, 0.45f));
        Fill(new Rect(window.x - 2f, window.y - 2f, window.width + 4f, window.height + 4f), PanelEdge);
        Fill(window, Panel);

        GUI.contentColor = TitleOrange;
        GUI.Label(new Rect(window.x + 22f, window.y + 16f, window.width - 44f, 24f), "AUTO-DOCK");
        Fill(new Rect(window.x + 22f, window.y + 44f, window.width - 44f, 2f), PanelEdge);

        GUI.contentColor = BodyText;
        GUI.Label(new Rect(window.x + 22f, window.y + 56f, window.width - 44f, 22f), _offer.BayName);
        GUI.contentColor = MutedText;
        GUI.Label(new Rect(window.x + 22f, window.y + 80f, window.width - 44f, 22f), "Distance: " + _offer.Distance.ToString("0") + " m");

        string prompt = ModConfig.VanillaRules
            ? "Start Auto-Dock with the current CB and Docking Computer rules?"
            : "Start Auto-Dock from here? Reverse alignment is not required.";
        GUI.contentColor = BodyText;
        GUI.Label(new Rect(window.x + 22f, window.y + 106f, window.width - 44f, 22f), prompt);
        GUI.contentColor = MutedText;
        GUI.Label(new Rect(window.x + 22f, window.y + 128f, window.width - 44f, 22f), "Press " + ModConfig.ActivateKeyCode + " to Auto-Dock, or Escape to cancel.");

        if (!_offer.CanConfirm && !string.IsNullOrEmpty(_offer.BlockReason))
        {
            GUI.contentColor = WarnText;
            GUI.Label(new Rect(window.x + 22f, window.y + 152f, window.width - 44f, 36f), _offer.BlockReason);
        }

        float buttonY = window.y + window.height - 50f;
        float buttonWidth = (window.width - 56f) * 0.5f;
        var confirmRect = new Rect(window.x + 22f, buttonY, buttonWidth, 32f);
        var cancelRect = new Rect(window.x + 34f + buttonWidth, buttonY, buttonWidth, 32f);

        DrawButton(confirmRect, "Confirm", ConfirmFill, ConfirmText, _offer.CanConfirm, Confirm);
        DrawButton(cancelRect, "Cancel", CancelFill, BodyText, true, Cancel);

        GUI.backgroundColor = Color.white;
        GUI.contentColor = Color.white;
        GUI.enabled = true;
    }

    private static void DrawButton(Rect rect, string text, Color fill, Color textColor, bool enabled, Action onClick)
    {
        Color drawFill = enabled ? fill : new Color(fill.r * 0.45f, fill.g * 0.45f, fill.b * 0.45f, 1f);
        Color drawText = enabled ? textColor : BodyText;
        Fill(rect, drawFill);
        GUI.backgroundColor = drawFill;
        GUI.contentColor = drawText;
        GUI.enabled = enabled;
        if (GUI.Button(rect, text) && enabled)
            onClick();
        GUI.enabled = true;
        GUI.contentColor = drawText;
        TextAnchor previousAlign = GUI.skin.label.alignment;
        GUI.skin.label.alignment = TextAnchor.MiddleCenter;
        GUI.Label(rect, text);
        GUI.skin.label.alignment = previousAlign;
    }

    private static void Fill(Rect rect, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
    }
}
