using HarmonyLib;
using Il2Cpp;
using Il2CppTMPro;

namespace WhatLogBook;

internal static class HarmonyPatches
{
    [HarmonyPatch(typeof(LogBookWorkLogStat), "Refresh")]
    private static class RefreshPatch
    {
        private static void Postfix(LogBookWorkLogStat __instance)
        {
            ApplyOverride(__instance);
        }
    }

    [HarmonyPatch(typeof(LogBookWorkLogStat), "Start")]
    private static class StartPatch
    {
        private static void Postfix(LogBookWorkLogStat __instance)
        {
            ApplyOverride(__instance);
        }
    }

    public static void ApplyOverride(LogBookWorkLogStat stat)
    {
        if (stat == null)
            return;

        TMP_Text label = stat.m_valueText;
        if (label == null)
            return;

        if (stat.m_statToShow == LogBookWorkLogStat.Stat.DriverName)
        {
            string handle = ModConfig.DriverHandleValue;
            if (!string.IsNullOrEmpty(handle))
                label.text = handle;
            return;
        }

        if (stat.m_statToShow == LogBookWorkLogStat.Stat.LicensePlate)
        {
            string plate = ModConfig.VehiclePlateValue;
            if (!string.IsNullOrEmpty(plate))
                label.text = plate;
        }
    }
}
