using MelonLoader;
using UnityEngine;

namespace WhatLogBook;

internal static class ModConfig
{
    public const int DriverHandleMaxLength = 32;
    public const int VehiclePlateMaxLength = 12;

    public static MelonPreferences_Category Category;
    public static MelonPreferences_Entry<string> DriverHandle;
    public static MelonPreferences_Entry<string> VehiclePlate;
    public static MelonPreferences_Entry<KeyCode> ToggleKey;

    public static KeyCode ToggleKeyCode => ToggleKey != null ? ToggleKey.Value : KeyCode.L;

    public static string DriverHandleValue => Clean(DriverHandle != null ? DriverHandle.Value : "", DriverHandleMaxLength);
    public static string VehiclePlateValue => Clean(VehiclePlate != null ? VehiclePlate.Value : "", VehiclePlateMaxLength);

    public static void Init()
    {
        Category = MelonPreferences.CreateCategory("WhatLogBook", "What-LogBook");
        Category.SetFilePath("UserData/WhatLogBook.cfg");
        DriverHandle = Category.CreateEntry(
            "DriverHandle",
            "",
            "Driver Handle",
            "Work Log driver handle. Leave empty to keep the Steam / platform name.");
        VehiclePlate = Category.CreateEntry(
            "VehiclePlate",
            "",
            "Vehicle Plate",
            "Truck license plate label. Leave empty to keep the current plate. Default vanilla plate is Lucky-J.");
        ToggleKey = Category.CreateEntry(
            "ToggleKey",
            KeyCode.L,
            "Toggle Key",
            "Shows or hides the What-LogBook overlay while the Log Book is open. Default L.");
        if (ToggleKey.Value == KeyCode.F7)
        {
            ToggleKey.Value = KeyCode.L;
        }
        Category.SaveToFile(false);
        MasterReset.Init(Category);
    }

    public static void Save()
    {
        if (DriverHandle != null)
            DriverHandle.Value = DriverHandleValue;
        if (VehiclePlate != null)
            VehiclePlate.Value = VehiclePlateValue;
        Category?.SaveToFile(false);
    }

    public static void SetDriverHandle(string value)
    {
        if (DriverHandle != null)
            DriverHandle.Value = Clean(value, DriverHandleMaxLength);
    }

    public static void SetVehiclePlate(string value)
    {
        if (VehiclePlate != null)
            VehiclePlate.Value = Clean(value, VehiclePlateMaxLength);
    }

    public static string Clean(string value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "";

        string trimmed = value.Trim();
        if (trimmed.Length > maxLength)
            trimmed = trimmed.Substring(0, maxLength);
        return trimmed;
    }
}
