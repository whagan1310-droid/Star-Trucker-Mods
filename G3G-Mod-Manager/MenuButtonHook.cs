using System;
using HarmonyLib;
using Il2Cpp;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ScreenController = Il2Cppcom.monsterandmonster.Menu.ScreenController;

namespace G3GModManager;

// Adds a "Mods" button under New Game on the main menu and on the pause menu.
internal static class MenuButtonHook
{
    private const string ButtonName = "G3G_ModsButton";
    private const string PauseButtonName = "G3G_ModsPauseButton";
    public static MainMenuScreen Menu;
    public static MenuButton Button;
    public static PauseScreen PauseMenu;
    public static MenuButton PauseButton;
    private static MenuButton _above;
    private static MenuButton _pauseAbove;
    private static bool _failed, _pauseFailed, _blocked;
    private static float _unblockAt;
    private static CanvasGroup _group;
    private static bool _groupWas = true;
    private static ScreenController _focusScreen;

    public static bool MenuVisible => (Menu != null && Menu.isActiveAndEnabled) || PauseVisible;
    public static bool PauseVisible => PauseMenu != null && PauseMenu.isActiveAndEnabled;

    [HarmonyPatch(typeof(MainMenuScreen), "Start")]
    private static class StartPatch
    {
        private static void Postfix(MainMenuScreen __instance) => Add(__instance);
    }

    [HarmonyPatch(typeof(MainMenuScreen), "SetButtonNavigation")]
    private static class NavPatch
    {
        private static void Postfix() { try { Link(); } catch (Exception ex) { Log.Warn("Could not link menu navigation: " + ex.Message); } }
    }

    [HarmonyPatch(typeof(MenuButton), nameof(MenuButton.OnPointerClick))]
    private static class ClickPatch
    {
        private static void Postfix(MenuButton __instance) { if (IsOurs(__instance)) ManagerGui.Open(); }
    }

    [HarmonyPatch(typeof(MenuButton), nameof(MenuButton.OnSubmit))]
    private static class SubmitPatch
    {
        private static void Postfix(MenuButton __instance) { if (IsOurs(__instance)) ManagerGui.Open(); }
    }

    // The main menu opens extra popups from these while it has focus.
    [HarmonyPatch(typeof(MainMenuScreen), nameof(MainMenuScreen.OnSecondaryActionButton))]
    private static class SecondaryPatch { private static bool Prefix() => !_blocked; }

    [HarmonyPatch(typeof(MainMenuScreen), nameof(MainMenuScreen.OnResetButton))]
    private static class ResetPatch { private static bool Prefix() => !_blocked; }

    [HarmonyPatch(typeof(PauseScreen), "Awake")]
    private static class PauseAwakePatch { private static void Postfix(PauseScreen __instance) => AddPause(__instance); }

    [HarmonyPatch(typeof(PauseScreen), "OnSecondaryActionButton")]
    private static class PauseSecondaryPatch { private static bool Prefix() => !_blocked; }

    [HarmonyPatch(typeof(PauseScreen), "OnPauseButton")]
    private static class PauseButtonPatch { private static bool Prefix() => !_blocked; }

    private static bool IsOurs(MenuButton b)
    {
        if (b == null) return false;
        if (Button != null && b.Pointer == Button.Pointer) return true;
        return PauseButton != null && b.Pointer == PauseButton.Pointer;
    }

    public static void Tick()
    {
        if (_blocked && !ManagerGui.Visible && Time.realtimeSinceStartup >= _unblockAt) Unblock();
        if (Time.frameCount % 20 != 0) return;
        try
        {
            TickMainMenu();
            TickPauseMenu();
        }
        catch (Exception ex) { if (!_failed) Log.Warn("Menu check failed: " + ex.Message); _failed = true; }
    }

    private static void TickMainMenu()
    {
        var menu = MainMenuScreen.s_Instance;
        if (menu == null) { Menu = null; Button = null; _above = null; return; }
        if (Button == null || Menu == null || Menu.Pointer != menu.Pointer) { if (!_failed) Add(menu); return; }
        if (menu.isActiveAndEnabled) Link();
    }

    private static void TickPauseMenu()
    {
        PauseScreen menu = null;
        try { menu = UnityEngine.Object.FindObjectOfType<PauseScreen>(); }
        catch { menu = PauseMenu; }
        if (menu == null || !menu.isActiveAndEnabled)
        {
            PauseMenu = menu;
            if (menu == null) PauseButton = null;
            return;
        }
        if (PauseButton == null || PauseMenu == null || PauseMenu.Pointer != menu.Pointer) { if (!_pauseFailed) AddPause(menu); return; }
        LinkPause();
    }

    private static void Add(MainMenuScreen menu)
    {
        try
        {
            if (menu == null || menu.newGameButton == null) return;
            if (Button != null && Menu != null && Menu.Pointer == menu.Pointer) return;
            Menu = menu;
            _above = menu.newGameButton;
            var parent = _above.transform.parent;
            var go = UnityEngine.Object.Instantiate(_above.gameObject, parent);
            go.name = ButtonName;
            go.transform.SetSiblingIndex(_above.transform.GetSiblingIndex() + 1);
            go.SetActive(true);
            foreach (var l in go.GetComponentsInChildren<StringTableLookup>(true)) UnityEngine.Object.DestroyImmediate(l);
            foreach (var t in go.GetComponentsInChildren<TMP_Text>(true)) t.text = "Mods";
            Button = go.GetComponent<MenuButton>();
            Button.m_OnClick = new Button.ButtonClickedEvent();
            Button.isSelected = false; Button.isHoverHighlighted = false; Button.isPressed = false;
            Button.disableOnEnable = false;
            Button.SetEnabled(true);
            Button.ForceRefresh();
            if (parent.GetComponent<LayoutGroup>() == null) Spread(parent);
            Link();
            Log.Info("Added the Mods button to the main menu.");
        }
        catch (Exception ex) { _failed = true; Log.Error("Could not add the Mods button", ex); }
    }

    private static void AddPause(PauseScreen menu)
    {
        try
        {
            if (menu == null) return;
            if (PauseButton != null && PauseMenu != null && PauseMenu.Pointer == menu.Pointer) return;
            var anchor = PauseAnchor(menu);
            if (anchor == null) return;
            PauseMenu = menu;
            _pauseAbove = anchor;
            var parent = _pauseAbove.transform.parent;
            var go = UnityEngine.Object.Instantiate(_pauseAbove.gameObject, parent);
            go.name = PauseButtonName;
            go.transform.SetSiblingIndex(_pauseAbove.transform.GetSiblingIndex() + 1);
            go.SetActive(true);
            foreach (var l in go.GetComponentsInChildren<StringTableLookup>(true)) UnityEngine.Object.DestroyImmediate(l);
            foreach (var t in go.GetComponentsInChildren<TMP_Text>(true)) t.text = "Mods";
            PauseButton = go.GetComponent<MenuButton>();
            PauseButton.m_OnClick = new Button.ButtonClickedEvent();
            PauseButton.isSelected = false; PauseButton.isHoverHighlighted = false; PauseButton.isPressed = false;
            PauseButton.disableOnEnable = false;
            PauseButton.SetEnabled(true);
            PauseButton.ForceRefresh();
            if (parent.GetComponent<LayoutGroup>() == null) SpreadPause(parent);
            LinkPause();
            Log.Info("Added the Mods button to the pause menu.");
        }
        catch (Exception ex) { _pauseFailed = true; Log.Error("Could not add the pause-menu Mods button", ex); }
    }

    private static MenuButton PauseAnchor(PauseScreen menu)
    {
        if (menu.m_saveOption != null)
        {
            var save = menu.m_saveOption.GetComponent<MenuButton>();
            if (save == null) save = menu.m_saveOption.GetComponentInParent<MenuButton>();
            if (save != null) return save;
        }
        var buttons = menu.GetComponentsInChildren<MenuButton>(true);
        return buttons != null && buttons.Length > 0 ? buttons[0] : null;
    }

    // Hand-placed menus need the lower buttons moved down one row.
    private static void Spread(Transform parent)
    {
        var mine = Button.transform.Cast<RectTransform>();
        float top = _above.transform.Cast<RectTransform>().anchoredPosition.y, step = 0f;
        for (int i = 0; i < parent.childCount; i++)
        {
            var c = parent.GetChild(i);
            if (c.Pointer == mine.Pointer || !c.gameObject.activeSelf) continue;
            float d = top - c.Cast<RectTransform>().anchoredPosition.y;
            if (d > 1f && (step == 0f || d < step)) step = d;
        }
        if (step == 0f) step = mine.rect.height;
        for (int i = 0; i < parent.childCount; i++)
        {
            var c = parent.GetChild(i).Cast<RectTransform>();
            var p = c.anchoredPosition;
            if (c.Pointer == mine.Pointer || p.y < top - 1f) c.anchoredPosition = new Vector2(p.x, p.y - step);
        }
    }

    private static void SpreadPause(Transform parent)
    {
        var mine = PauseButton.transform.Cast<RectTransform>();
        float top = _pauseAbove.transform.Cast<RectTransform>().anchoredPosition.y, step = 0f;
        for (int i = 0; i < parent.childCount; i++)
        {
            var c = parent.GetChild(i);
            if (c.Pointer == mine.Pointer || !c.gameObject.activeSelf) continue;
            float d = top - c.Cast<RectTransform>().anchoredPosition.y;
            if (d > 1f && (step == 0f || d < step)) step = d;
        }
        if (step == 0f) step = mine.rect.height;
        for (int i = 0; i < parent.childCount; i++)
        {
            var c = parent.GetChild(i).Cast<RectTransform>();
            var p = c.anchoredPosition;
            if (c.Pointer == mine.Pointer || p.y < top - 1f) c.anchoredPosition = new Vector2(p.x, p.y - step);
        }
    }

    // Splices the button into the up/down order the game built.
    private static void Link()
    {
        if (Button == null || _above == null) return;
        var above = _above;
        if (!above.gameObject.activeSelf)
        {
            above = null;
            var parent = Button.transform.parent;
            for (int i = Button.transform.GetSiblingIndex() - 1; i >= 0 && above == null; i--)
            {
                var b = parent.GetChild(i).GetComponent<MenuButton>();
                if (b != null && b.gameObject.activeSelf) above = b;
            }
            if (above == null) return;
        }
        var nav = above.navigation;
        if (nav.mode != Navigation.Mode.Explicit) { var n0 = Button.navigation; if (n0.mode != nav.mode) { n0.mode = nav.mode; Button.navigation = n0; } return; }
        var below = nav.selectOnDown;
        if (below != null && below.Pointer == Button.Pointer) return;

        var mine = Button.navigation;
        mine.mode = Navigation.Mode.Explicit;
        mine.selectOnUp = above;
        mine.selectOnDown = below;
        mine.selectOnLeft = nav.selectOnLeft;
        mine.selectOnRight = nav.selectOnRight;
        Button.navigation = mine;

        nav.selectOnDown = Button;
        above.navigation = nav;
        if (below != null)
        {
            var n = below.navigation;
            if (n.selectOnUp != null && n.selectOnUp.Pointer == above.Pointer) { n.selectOnUp = Button; below.navigation = n; }
        }
    }

    private static void LinkPause()
    {
        if (PauseButton == null || _pauseAbove == null) return;
        var above = _pauseAbove;
        if (!above.gameObject.activeSelf)
        {
            above = null;
            var parent = PauseButton.transform.parent;
            for (int i = PauseButton.transform.GetSiblingIndex() - 1; i >= 0 && above == null; i--)
            {
                var b = parent.GetChild(i).GetComponent<MenuButton>();
                if (b != null && b.gameObject.activeSelf) above = b;
            }
            if (above == null) return;
        }
        var nav = above.navigation;
        if (nav.mode != Navigation.Mode.Explicit) { var n0 = PauseButton.navigation; if (n0.mode != nav.mode) { n0.mode = nav.mode; PauseButton.navigation = n0; } return; }
        var below = nav.selectOnDown;
        if (below != null && below.Pointer == PauseButton.Pointer) return;

        var mine = PauseButton.navigation;
        mine.mode = Navigation.Mode.Explicit;
        mine.selectOnUp = above;
        mine.selectOnDown = below;
        mine.selectOnLeft = nav.selectOnLeft;
        mine.selectOnRight = nav.selectOnRight;
        PauseButton.navigation = mine;

        nav.selectOnDown = PauseButton;
        above.navigation = nav;
        if (below != null)
        {
            var n = below.navigation;
            if (n.selectOnUp != null && n.selectOnUp.Pointer == above.Pointer) { n.selectOnUp = PauseButton; below.navigation = n; }
        }
    }

    public static void Block()
    {
        if (_blocked) return;
        _focusScreen = PauseVisible ? PauseMenu : Menu;
        if (_focusScreen == null) return;
        _blocked = true;
        try
        {
            _focusScreen.SetInputFocusBlocked(ScreenController.InputFocusBlockingFlags.PopupActive, true);
            _group = _focusScreen.GetComponent<CanvasGroup>();
            if (_group == null) _group = _focusScreen.gameObject.AddComponent<CanvasGroup>();
            _groupWas = _group.blocksRaycasts;
            _group.blocksRaycasts = false;
            var es = EventSystem.current;
            if (es != null) { es.SetSelectedGameObject(null); es.sendNavigationEvents = false; }
        }
        catch (Exception ex) { Log.Warn("Could not block menu input: " + ex.Message); }
    }

    // Released a moment later so the key that closed the manager does not reach the menu.
    public static void Release() => _unblockAt = Time.realtimeSinceStartup + 0.25f;

    private static void Unblock()
    {
        _blocked = false;
        try
        {
            var es = EventSystem.current;
            if (es != null) es.sendNavigationEvents = true;
            if (_group != null) _group.blocksRaycasts = _groupWas;
            if (_focusScreen != null)
            {
                _focusScreen.SetInputFocusBlocked(ScreenController.InputFocusBlockingFlags.PopupActive, false);
                var focusButton = PauseVisible ? PauseButton : Button;
                if (focusButton != null && MenuVisible)
                {
                    if (PauseVisible) PauseMenu.ReapplyFocus(focusButton.gameObject);
                    else if (Menu != null) Menu.ReapplyFocus(focusButton.gameObject);
                }
            }
        }
        catch (Exception ex) { Log.Warn("Could not restore menu input: " + ex.Message); }
        _group = null;
        _focusScreen = null;
    }
}
