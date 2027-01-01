using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace WhatLogBook;

internal static class PlateApplier
{
    private static bool _capturedVanilla;
    private static string _vanillaPlate = "";
    private static string _lastApplied = "";
    private static float _nextApplyTime;

    public static string VanillaPlate => _vanillaPlate;

    public static string CurrentPlate
    {
        get
        {
            try
            {
                var state = GameAccess.Customization?.CurrentCustomizationState;
                return state != null ? (state.licensePlateLabel ?? "") : "";
            }
            catch
            {
                return "";
            }
        }
    }

    public static void ResetSession()
    {
        _capturedVanilla = false;
        _vanillaPlate = "";
        _lastApplied = "";
        _nextApplyTime = 0f;
    }

    public static void Tick()
    {
        if (!GameAccess.InSave)
        {
            ResetSession();
            return;
        }

        CaptureVanillaIfNeeded();

        string wanted = ModConfig.VehiclePlateValue;
        if (string.IsNullOrEmpty(wanted))
            return;

        if (CurrentPlate == wanted)
        {
            if (_lastApplied != wanted)
            {
                ApplyPhysicalLabels(wanted);
                _lastApplied = wanted;
            }
            return;
        }

        if (Time.unscaledTime < _nextApplyTime)
            return;

        _nextApplyTime = Time.unscaledTime + 1f;
        Apply(wanted);
    }

    public static bool Apply(string plate)
    {
        plate = ModConfig.Clean(plate, ModConfig.VehiclePlateMaxLength);
        if (string.IsNullOrEmpty(plate))
            return false;

        CaptureVanillaIfNeeded();

        try
        {
            var customization = GameAccess.Customization;
            var state = customization?.CurrentCustomizationState;
            if (customization == null || state == null)
                return false;

            if (state.licensePlateLabel != plate)
                state.licensePlateLabel = plate;

            customization.ApplyCustomization();
            ApplyPhysicalLabels(plate);
            _lastApplied = plate;
            return true;
        }
        catch (System.Exception ex)
        {
            MelonLogger.Warning("What-LogBook plate apply failed: " + ex.Message);
            return false;
        }
    }

    public static bool RestoreVanilla()
    {
        CaptureVanillaIfNeeded();
        string restore = string.IsNullOrEmpty(_vanillaPlate) ? CurrentPlate : _vanillaPlate;
        if (string.IsNullOrEmpty(restore))
            return false;

        try
        {
            var customization = GameAccess.Customization;
            var state = customization?.CurrentCustomizationState;
            if (customization == null || state == null)
                return false;

            state.licensePlateLabel = restore;
            customization.ApplyCustomization();
            ApplyPhysicalLabels(restore);
            _lastApplied = "";
            return true;
        }
        catch (System.Exception ex)
        {
            MelonLogger.Warning("What-LogBook plate restore failed: " + ex.Message);
            return false;
        }
    }

    public static void RefreshWorkLog()
    {
        var stats = GameAccess.FindAll<LogBookWorkLogStat>();
        for (int i = 0; i < stats.Length; i++)
        {
            try
            {
                HarmonyPatches.ApplyOverride(stats[i]);
            }
            catch
            {
            }
        }
    }

    private static void CaptureVanillaIfNeeded()
    {
        if (_capturedVanilla)
            return;

        string current = CurrentPlate;
        if (string.IsNullOrEmpty(current))
            return;

        _vanillaPlate = current;
        _capturedVanilla = true;
    }

    private static void ApplyPhysicalLabels(string plate)
    {
        var appliers = GameAccess.FindAll<LicensePlateApplier>();
        for (int i = 0; i < appliers.Length; i++)
        {
            try
            {
                appliers[i]?.ApplyLabel(plate);
            }
            catch
            {
            }
        }
    }
}
