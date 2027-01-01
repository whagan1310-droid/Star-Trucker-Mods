using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Il2Cpp;
using Il2CppStarTruckSaveData;
using UnityEngine;
using Key = UnityEngine.InputSystem.Key;

namespace TripCruseControl;

// Reads the player's real bindings for conflict checks and manual takeover.
internal static class Controls
{
    public static string Conflict = "";
    private static bool _checked;
    private static float _held;

    public static void Tick()
    {
        if (_checked) return;
        try
        {
            if (!ControlBindings.ready || ControlBindings.instance == null) return;
            _checked = true;
            Conflict = FindConflict(ModConfig.ActivateKeyCode);
            if (Conflict.Length > 0)
            {
                Log.Warn($"Hotkey {ModConfig.ActivateKeyCode} is also bound to {Conflict} in the game. Change ActivateKey in UserData/TripCruseControl.cfg.");
                Hud.Toast($"Trip key {ModConfig.ActivateKeyCode} conflicts with {Conflict}. Change ActivateKey in TripCruseControl.cfg.", 10f);
            }
            else Log.Info($"Hotkey {ModConfig.ActivateKeyCode} has no conflict with game bindings.");
            string dbg = FindConflict(ModConfig.DebugKey.Value);
            if (dbg.Length > 0) Log.Warn($"Debug key {ModConfig.DebugKey.Value} is also bound to {dbg} in the game.");
            string hud = FindConflict(ModConfig.HudOptionsKey.Value);
            if (hud.Length > 0) Log.Warn($"HUD options key {ModConfig.HudOptionsKey.Value} is also bound to {hud} in the game.");
        }
        catch (Exception ex) { _checked = true; Log.Error("Binding check", ex); }
    }

    public static string FindConflict(KeyCode code)
    {
        if (!TryMap(code, out Key key)) return "";
        var hits = new List<string>();
        foreach (var p in typeof(ControlBindings).GetProperties(BindingFlags.Public | BindingFlags.Static))
        {
            if (p.PropertyType != typeof(ControlBindingState)) continue;
            try
            {
                var b = (p.GetValue(null) as ControlBindingState)?.keyBinding;
                if (b != null && b.type == ControlBindingType.KEY && b.id == (int)key) hits.Add(Pretty(p.Name));
            }
            catch { }
        }
        return string.Join(", ", hits);
    }

    private static bool TryMap(KeyCode code, out Key key)
    {
        string n = code.ToString();
        if (n.StartsWith("Alpha")) n = "Digit" + n.Substring(5);
        else if (n.StartsWith("Keypad")) n = "Numpad" + n.Substring(6);
        switch (code)
        {
            case KeyCode.Return: n = "Enter"; break;
            case KeyCode.BackQuote: n = "Backquote"; break;
            case KeyCode.LeftControl: n = "LeftCtrl"; break;
            case KeyCode.RightControl: n = "RightCtrl"; break;
            case KeyCode.KeypadEnter: n = "NumpadEnter"; break;
            case KeyCode.KeypadPeriod: n = "NumpadPeriod"; break;
        }
        return Enum.TryParse(n, out key) && key != Key.None;
    }

    private static string Pretty(string n)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < n.Length; i++)
        {
            if (i == 0) sb.Append(char.ToUpper(n[i]));
            else { if (char.IsUpper(n[i])) sb.Append(' '); sb.Append(n[i]); }
        }
        return sb.ToString();
    }

    public static void ResetTakeover() => _held = 0f;

    // True once a driving control has been held briefly. Works with remapped keys, pads, and joysticks.
    public static bool Takeover(float dt)
    {
        _held = AnyHeld() ? _held + dt : 0f;
        return _held > 0.35f;
    }

    public static bool AnyHeld()
    {
        bool any = false;
        try
        {
            if (ControlBindings.ready)
            {
                any = On(ControlBindings.truckAcceleration) || On(ControlBindings.truckBrake)
                    || On(ControlBindings.truckPitchUp) || On(ControlBindings.truckPitchDown)
                    || On(ControlBindings.truckYawLeft) || On(ControlBindings.truckYawRight)
                    || On(ControlBindings.truckRollLeft) || On(ControlBindings.truckRollRight)
                    || On(ControlBindings.truckAirBrake);
                var stick = ControlBindings.truckSteer;
                if (!any && stick != null) any = stick.StickVector(1f, 1f).magnitude > 0.6f;
            }
        }
        catch (Exception ex) { Log.Error("Takeover check", ex); }
        return any;
    }

    private static bool On(ControlBindingState b)
    {
        if (b == null) return false;
        if (b.keyBinding != null && b.keyBinding.type == ControlBindingType.MOUSE_AXIS) return false;
        return Mathf.Abs(b.Axis()) > 0.6f;
    }
}
