using System;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace TripCruseControl;

// Fades out the game's Truck Controls panel while the trip panel uses its corner.
// Only transparency changes, so the game's own setting is left alone.
internal static class ControlHelp
{
    private static CanvasGroup _group;
    private static IntPtr _owner;
    private static float _alpha = 1f;
    private static Il2CppStructArray<Vector3> _corners;

    public static void Tick(bool hide)
    {
        try
        {
            var h = HUDControlHelpPanel.instance;
            if (h == null) { _group = null; _owner = IntPtr.Zero; _alpha = 1f; return; }
            // Walking and CB radio controls stay visible.
            if (h.controlHelpMode != HUDControlHelpPanel.ControlHelpMode.Truck) hide = false;
            if (!hide && _alpha >= 1f) return;
            if (_group == null || _owner != h.Pointer)
            {
                _owner = h.Pointer; _alpha = 1f;
                _group = h.gameObject.GetComponent<CanvasGroup>();
                if (_group == null) _group = h.gameObject.AddComponent<CanvasGroup>();
            }
            _alpha = Mathf.MoveTowards(_alpha, hide ? 0f : 1f, Time.unscaledDeltaTime * 4f);
            _group.alpha = _alpha;
        }
        catch (Exception ex) { Log.Error("Truck controls panel", ex); }
    }

    public static void Restore()
    {
        try { if (_group != null) _group.alpha = 1f; } catch { }
        _alpha = 1f;
    }

    // Bottom edge of the visible panel as a fraction of the screen height from the top, or 0 when hidden.
    public static float Bottom()
    {
        try
        {
            var h = HUDControlHelpPanel.instance;
            if (h == null || !HUDControlHelpPanel.visible || !h.gameObject.activeInHierarchy) return 0f;
            if (h.controlHelpMode == HUDControlHelpPanel.ControlHelpMode.None) return 0f;
            var c = h.contentMouseKB != null && h.contentMouseKB.gameObject.activeInHierarchy ? h.contentMouseKB : h.contentJoypad;
            if (c == null || !c.gameObject.activeInHierarchy) return 0f;
            var rt = c.transform.TryCast<RectTransform>();
            var canvas = h.GetComponentInParent<Canvas>();
            if (rt == null || canvas == null || !canvas.enabled) return 0f;
            _corners ??= new Il2CppStructArray<Vector3>(4);
            rt.GetWorldCorners(_corners);
            var cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 lo = RectTransformUtility.WorldToScreenPoint(cam, _corners[0]);
            float f = 1f - lo.y / Mathf.Max(1, Screen.height);
            return f > 0.02f && f < 0.8f ? f : 0.3f;
        }
        catch (Exception ex) { Log.Error("Truck controls panel size", ex); return 0f; }
    }
}
