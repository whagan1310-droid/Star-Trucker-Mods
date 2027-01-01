using MelonLoader;
using UnityEngine;

namespace AutoDock;

internal static class ModConfig
{
    public static MelonPreferences_Category Category;
    public static MelonPreferences_Entry<bool> UseVanillaRules;
    public static MelonPreferences_Entry<float> PromptRange;
    public static MelonPreferences_Entry<KeyCode> ActivateKey;

    public static KeyCode ActivateKeyCode => ActivateKey != null ? ActivateKey.Value : KeyCode.K;

    public static bool VanillaRules => UseVanillaRules != null && UseVanillaRules.Value;

    public static float PromptRangeMeters
    {
        get
        {
            float range = PromptRange != null ? PromptRange.Value : 120f;
            return range < 25f ? 25f : range;
        }
    }

    public static void Init()
    {
        Category = MelonPreferences.CreateCategory("AutoDock", "Auto-Dock");
        Category.SetFilePath("UserData/AutoDock.cfg");
        UseVanillaRules = Category.CreateEntry(
            "UseVanillaRules",
            false,
            "Use Vanilla Rules",
            "false = free Auto-Dock popup for any open available dock. true = keep CB fee, Atlas Prime unlock, and Rank 10 Docking Computer rules.");
        PromptRange = Category.CreateEntry(
            "PromptRangeMeters",
            120f,
            "Prompt Range Meters",
            "How close the truck must be to a dock before the Auto-Dock popup appears. Reverse alignment is not required.");
        ActivateKey = Category.CreateEntry(
            "ActivateKey",
            KeyCode.K,
            "Activate Key",
            "Backup key that starts Auto-Dock when a dock is in range. Default K.");
        var version = Category.CreateEntry("ConfigVersion", 1, "Config Version", "Used to migrate older settings.", true);
        if (version.Value < 2)
        {
            // F was the old default and conflicts with the game's controls.
            if (ActivateKey.Value == KeyCode.F) ActivateKey.Value = KeyCode.K;
            version.Value = 2;
        }
        Category.SaveToFile(false);
        MasterReset.Init(Category, "ConfigVersion");
    }

    public static void Save()
    {
        Category?.SaveToFile(false);
    }
}
