using System;
using MelonLoader;
using UnityEngine;

namespace WhatLogBook;

internal static class OverlayGui
{
    private static readonly Color Panel = new Color(0.07f, 0.05f, 0.03f, 0.94f);
    private static readonly Color PanelEdge = new Color(0.86f, 0.48f, 0.10f, 1f);
    private static readonly Color TitleOrange = new Color(0.96f, 0.58f, 0.16f, 1f);
    private static readonly Color BodyText = new Color(0.93f, 0.90f, 0.84f, 1f);
    private static readonly Color MutedText = new Color(0.72f, 0.66f, 0.56f, 1f);
    private static readonly Color ConfirmFill = new Color(0.95f, 0.78f, 0.16f, 1f);
    private static readonly Color ConfirmText = new Color(0.12f, 0.08f, 0.04f, 1f);
    private static readonly Color CancelFill = new Color(0.16f, 0.13f, 0.10f, 1f);
    private static readonly Color FieldFill = new Color(0.12f, 0.09f, 0.06f, 1f);
    private static readonly Color FieldFocus = new Color(0.95f, 0.78f, 0.16f, 1f);

    private const int FieldNone = 0;
    private const int FieldDriver = 1;
    private const int FieldPlate = 2;

    private static bool _visible;
    private static bool _hiddenByUser;
    private static bool _logBookWasOpen;
    private static int _focusedField = FieldDriver;
    private static int _editFrame = -1;
    private static string _driverField = "";
    private static string _plateField = "";
    private static string _status = "";
    private static string _lastDrawError;
    private static Rect _window = new Rect(40f, 40f, 420f, 280f);
    private static Rect _driverRect;
    private static Rect _plateRect;

    public static bool Visible => _visible;

    public static void Tick()
    {
        bool logBookOpen = GameAccess.InSave && GameAccess.LogBookOpen;
        if (!logBookOpen)
        {
            _hiddenByUser = false;
            _logBookWasOpen = false;
            Close();
            return;
        }

        if (!_logBookWasOpen)
        {
            _logBookWasOpen = true;
            if (!_hiddenByUser)
                Open();
        }

        GameAccess.SetLogBookInputBlocked(true);

        if (Input.GetKeyDown(ModConfig.ToggleKeyCode) && !(_visible && _focusedField != FieldNone))
            Toggle();

        if (_visible && Input.GetKeyDown(KeyCode.Escape))
        {
            _hiddenByUser = true;
            Close();
            return;
        }

        if (_visible)
            HandleTyping();
    }

    public static void Toggle()
    {
        if (!GameAccess.InSave || !GameAccess.LogBookOpen)
            return;

        if (_visible)
        {
            _hiddenByUser = true;
            Close();
        }
        else
        {
            _hiddenByUser = false;
            Open();
        }
    }

    public static void HoldSession()
    {
        if (!GameAccess.InSave || !GameAccess.LogBookOpen)
            return;

        GameAccess.SetLogBookInputBlocked(true);
        if (_visible)
            OverlaySession.Hold();
    }

    public static void ForceClose()
    {
        _hiddenByUser = false;
        _logBookWasOpen = false;
        Close();
    }

    public static void Draw()
    {
        if (!_visible)
            return;

        OverlaySession.Hold();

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
                MelonLogger.Error("What-LogBook overlay draw failed: " + ex);
            }
        }
    }

    private static void Open()
    {
        _visible = true;
        _focusedField = FieldNone;
        _driverField = string.IsNullOrEmpty(ModConfig.DriverHandleValue)
            ? CurrentDriverDisplay()
            : ModConfig.DriverHandleValue;
        _plateField = string.IsNullOrEmpty(ModConfig.VehiclePlateValue)
            ? PlateApplier.CurrentPlate
            : ModConfig.VehiclePlateValue;
        _status = "Click a field, type, then Apply. Backspace deletes. Esc, Hide, or L closes this panel.";
        OverlaySession.Begin();
        GameAccess.SetLogBookInputBlocked(true);
    }

    private static void Close()
    {
        GameAccess.SetLogBookInputBlocked(false);
        if (!_visible)
            return;

        _visible = false;
        _focusedField = FieldNone;
        OverlaySession.End();
    }

    private static void DrawInternal()
    {
        float width = Math.Min(440f, Screen.width - 48f);
        float height = 292f;
        _window.width = width;
        _window.height = height;
        _window.x = Screen.width - width - 36f;
        _window.y = 88f;

        Fill(new Rect(_window.x - 3f, _window.y - 3f, _window.width + 6f, _window.height + 6f), PanelEdge);
        Fill(_window, Panel);
        HandleFieldClicks();
        SwallowEditEvents();

        GUI.contentColor = TitleOrange;
        GUI.Label(new Rect(_window.x + 16f, _window.y + 12f, _window.width - 32f, 24f), "WHAT-LOGBOOK");
        GUI.contentColor = MutedText;
        GUI.Label(new Rect(_window.x + 16f, _window.y + 36f, _window.width - 32f, 20f), "Work Log names   ·   L hide");

        GUI.contentColor = BodyText;
        GUI.Label(new Rect(_window.x + 16f, _window.y + 68f, _window.width - 32f, 20f), "Driver Handle");
        _driverRect = new Rect(_window.x + 16f, _window.y + 90f, _window.width - 32f, 26f);
        DrawField(_driverRect, _driverField, _focusedField == FieldDriver);

        GUI.Label(new Rect(_window.x + 16f, _window.y + 126f, _window.width - 32f, 20f), "Vehicle Plate");
        _plateRect = new Rect(_window.x + 16f, _window.y + 148f, _window.width - 32f, 26f);
        DrawField(_plateRect, _plateField, _focusedField == FieldPlate);

        GUI.contentColor = MutedText;
        GUI.Label(new Rect(_window.x + 16f, _window.y + 180f, _window.width - 32f, 36f), _status);

        var applyRect = new Rect(_window.x + 16f, _window.y + 226f, 120f, 30f);
        var resetRect = new Rect(_window.x + 146f, _window.y + 226f, 150f, 30f);
        var hideRect = new Rect(_window.x + 306f, _window.y + 226f, 100f, 30f);

        Fill(applyRect, ConfirmFill);
        Fill(resetRect, CancelFill);
        Fill(hideRect, CancelFill);

        GUI.contentColor = ConfirmText;
        if (GUI.Button(applyRect, "Apply"))
            ApplyFields();

        GUI.contentColor = BodyText;
        if (GUI.Button(resetRect, "Reset to vanilla"))
            ResetFields();
        if (GUI.Button(hideRect, "Hide"))
        {
            _hiddenByUser = true;
            Close();
        }

        GUI.contentColor = Color.white;
        GUI.backgroundColor = Color.white;
    }

    private static void DrawField(Rect rect, string value, bool focused)
    {
        Fill(rect, FieldFill);
        Fill(new Rect(rect.x, rect.y, rect.width, 1f), focused ? FieldFocus : PanelEdge);
        Fill(new Rect(rect.x, rect.yMax - 1f, rect.width, 1f), focused ? FieldFocus : PanelEdge);
        Fill(new Rect(rect.x, rect.y, 1f, rect.height), focused ? FieldFocus : PanelEdge);
        Fill(new Rect(rect.xMax - 1f, rect.y, 1f, rect.height), focused ? FieldFocus : PanelEdge);

        string shown = value ?? "";
        if (focused && (Time.frameCount / 30) % 2 == 0)
            shown += "|";

        GUI.contentColor = BodyText;
        GUI.Label(new Rect(rect.x + 6f, rect.y + 3f, rect.width - 12f, rect.height - 4f), shown);
    }

    private static void HandleFieldClicks()
    {
        var e = Event.current;
        if (e == null || e.type != EventType.MouseDown || e.button != 0)
            return;

        if (_driverRect.Contains(e.mousePosition))
        {
            _focusedField = FieldDriver;
            e.Use();
        }
        else if (_plateRect.Contains(e.mousePosition))
        {
            _focusedField = FieldPlate;
            e.Use();
        }
        else if (_window.Contains(e.mousePosition))
        {
            _focusedField = FieldNone;
        }
    }

    private static void SwallowEditEvents()
    {
        var e = Event.current;
        if (e == null || _focusedField == FieldNone)
            return;

        if (e.type != EventType.KeyDown && e.type != EventType.KeyUp)
            return;

        if (e.keyCode == KeyCode.Backspace || e.keyCode == KeyCode.Delete || e.character == '\b')
        {
            if (e.type == EventType.KeyDown)
                DeleteFocusedChar();
            e.Use();
        }
    }

    private static void HandleTyping()
    {
        if (_focusedField == FieldNone)
            return;

        if (Input.GetKeyDown(KeyCode.Backspace) || Input.GetKeyDown(KeyCode.Delete))
            DeleteFocusedChar();

        string typed = Input.inputString;
        if (string.IsNullOrEmpty(typed))
            return;

        for (int i = 0; i < typed.Length; i++)
        {
            char c = typed[i];
            if (c == '\b' || c == (char)127)
            {
                DeleteFocusedChar();
                continue;
            }

            if (c == '\n' || c == '\r' || c == '\t')
                continue;

            if (char.IsControl(c))
                continue;

            AppendFocusedChar(c);
        }
    }

    private static void DeleteFocusedChar()
    {
        if (_editFrame == Time.frameCount)
            return;

        _editFrame = Time.frameCount;
        if (_focusedField == FieldPlate)
            _plateField = TrimLast(_plateField);
        else if (_focusedField == FieldDriver)
            _driverField = TrimLast(_driverField);
    }

    private static void AppendFocusedChar(char c)
    {
        if (_focusedField == FieldPlate)
        {
            if ((_plateField ?? "").Length >= ModConfig.VehiclePlateMaxLength)
                return;
            _plateField = (_plateField ?? "") + c;
            return;
        }

        if (_focusedField == FieldDriver)
        {
            if ((_driverField ?? "").Length >= ModConfig.DriverHandleMaxLength)
                return;
            _driverField = (_driverField ?? "") + c;
        }
    }

    private static string TrimLast(string value)
    {
        if (string.IsNullOrEmpty(value))
            return "";
        return value.Substring(0, value.Length - 1);
    }

    private static void ApplyFields()
    {
        string driver = ModConfig.Clean(_driverField, ModConfig.DriverHandleMaxLength);
        string plate = ModConfig.Clean(_plateField, ModConfig.VehiclePlateMaxLength);

        ModConfig.SetDriverHandle(driver);
        ModConfig.SetVehiclePlate(plate);
        ModConfig.Save();

        if (!string.IsNullOrEmpty(plate))
            PlateApplier.Apply(plate);

        PlateApplier.RefreshWorkLog();
        _driverField = driver;
        _plateField = string.IsNullOrEmpty(plate) ? PlateApplier.CurrentPlate : plate;
        _status = "Saved. Driver Handle is Work Log only. Vehicle Plate also updates the truck.";
        MelonLogger.Msg("What-LogBook applied Driver Handle='" + driver + "' Vehicle Plate='" + plate + "'.");
    }

    private static void ResetFields()
    {
        ModConfig.SetDriverHandle("");
        ModConfig.SetVehiclePlate("");
        ModConfig.Save();
        PlateApplier.RestoreVanilla();
        PlateApplier.RefreshWorkLog();
        _driverField = CurrentDriverDisplay();
        _plateField = PlateApplier.CurrentPlate;
        _status = "Overrides cleared. Driver Handle uses the Steam name again.";
        MelonLogger.Msg("What-LogBook reset to vanilla names.");
    }

    private static string CurrentDriverDisplay()
    {
        var stats = GameAccess.FindAll<Il2Cpp.LogBookWorkLogStat>();
        for (int i = 0; i < stats.Length; i++)
        {
            try
            {
                if (stats[i] != null &&
                    stats[i].m_statToShow == Il2Cpp.LogBookWorkLogStat.Stat.DriverName &&
                    stats[i].m_valueText != null)
                    return stats[i].m_valueText.text ?? "";
            }
            catch
            {
            }
        }

        return "";
    }

    private static void Fill(Rect rect, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
    }
}
