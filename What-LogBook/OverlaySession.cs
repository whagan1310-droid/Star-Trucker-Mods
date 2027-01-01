using UnityEngine;

namespace WhatLogBook;

internal static class OverlaySession
{
    private static bool _active;
    private static bool _savedCursorVisible;
    private static CursorLockMode _savedLockState;

    public static bool Active => _active;

    public static void Begin()
    {
        if (_active)
            return;

        _savedCursorVisible = Cursor.visible;
        _savedLockState = Cursor.lockState;
        _active = true;
        Hold();
    }

    public static void Hold()
    {
        if (!_active)
            return;

        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
    }

    public static void End()
    {
        if (!_active)
            return;

        Cursor.visible = _savedCursorVisible;
        Cursor.lockState = _savedLockState;
        _active = false;
    }
}
