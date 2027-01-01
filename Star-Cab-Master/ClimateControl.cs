using System;
using Il2Cpp;
using UnityEngine;

namespace StarCabMaster;

internal static class ClimateControl
{
    private static float _nextAdjust;
    private const float ComfortBandC = 1.25f;

    public static void Reset()
    {
        _nextAdjust = 0f;
    }

    public static void Tick()
    {
        if (!ModConfig.AutoClimate.Value || !GameAccess.InSave)
            return;
        if (Time.unscaledTime < _nextAdjust)
            return;
        _nextAdjust = Time.unscaledTime + 0.75f;

        try
        {
            var climate = GameAccess.Climate;
            if (climate == null || !ClimateReady(climate))
                return;

            var dash = GameAccess.Dash;
            if (dash == null || dash.temperatureDialSwitch == null)
                return;

            float cab = GameAccess.ReadBinding(climate.truckTemperatureBinding, climate.currentTruckTemperatureC);
            float comfort = TemperatureControlUnit.COMFORTABLE_TEMPERATURE_C;
            float error = cab - comfort;

            int tempDial = ChooseTempDial(climate, dash.temperatureDialSwitch, cab, comfort);
            SetDial(dash.temperatureDialSwitch, tempDial);

            if (dash.blowerDialSwitch != null)
            {
                int blower = ChooseBlowerDial(dash.blowerDialSwitch, Mathf.Abs(error));
                SetDial(dash.blowerDialSwitch, blower);
            }
        }
        catch (Exception ex)
        {
            MelonLoader.MelonLogger.Warning("Star-Cab-Master climate tick failed: " + ex.Message);
        }
    }

    public static bool ClimateReady(TemperatureControlUnit climate)
    {
        try
        {
            if (climate == null)
                return false;
            var slot = climate.UccSlot;
            if (slot == null || slot.containedObject == null)
                return false;
            if (!DockRecovery.IsUcc(slot.containedObject))
                return false;
            if (slot.containedObject.isDamageable && slot.containedObject.HealthPercent <= 0f)
                return false;
            if (!climate.Functioning())
                return false;
            if (!GameAccess.ReadBinding(climate.circuitBreakerBinding, true))
                return false;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static int ChooseTempDial(TemperatureControlUnit climate, DialSwitch dial, float cab, float comfort)
    {
        int count = DialCount(dial);
        if (count <= 1)
            return 0;

        var targets = Targets();
        if (targets == null || targets.Length == 0)
        {
            if (cab < comfort - ComfortBandC)
                return count - 1;
            if (cab > comfort + ComfortBandC)
                return 0;
            return Mathf.Clamp(dial.dialPosition, 0, count - 1);
        }

        int n = Math.Min(count, targets.Length);
        if (cab < comfort - ComfortBandC)
            return IndexOfExtreme(targets, n, true);
        if (cab > comfort + ComfortBandC)
            return IndexOfExtreme(targets, n, false);

        int best = 0;
        float bestDelta = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            float delta = Mathf.Abs(targets[i] - comfort);
            if (delta < bestDelta)
            {
                bestDelta = delta;
                best = i;
            }
        }
        return best;
    }

    private static int ChooseBlowerDial(DialSwitch dial, float absError)
    {
        int count = DialCount(dial);
        if (count <= 1)
            return 0;
        if (absError > 4f)
            return count - 1;
        if (absError > ComfortBandC)
            return Mathf.Clamp(count / 2, 0, count - 1);
        return Mathf.Clamp(count > 2 ? 1 : 0, 0, count - 1);
    }

    private static Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<float> Targets()
    {
        try
        {
            var tweakers = GameAccess.Tweakers;
            if (tweakers == null)
                return null;
            return tweakers.temperatureControlTempTargetsFromDialSetting;
        }
        catch
        {
            return null;
        }
    }

    private static int IndexOfExtreme(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<float> targets, int n, bool highest)
    {
        int best = 0;
        float value = targets[0];
        for (int i = 1; i < n; i++)
        {
            if (highest ? targets[i] > value : targets[i] < value)
            {
                value = targets[i];
                best = i;
            }
        }
        return best;
    }

    private static int DialCount(DialSwitch dial)
    {
        try
        {
            if (dial.dialPositions != null && dial.dialPositions.Count > 0)
                return dial.dialPositions.Count;
        }
        catch
        {
        }
        return 1;
    }

    private static void SetDial(DialSwitch dial, int position)
    {
        int count = DialCount(dial);
        position = Mathf.Clamp(position, 0, Math.Max(0, count - 1));
        if (dial.dialPosition != position)
            dial.dialPosition = position;
    }
}
