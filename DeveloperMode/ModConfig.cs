using MelonLoader;
using UnityEngine;

namespace DeveloperMode;

internal static class ModConfig
{
    public static MelonPreferences_Category Category;

    public static MelonPreferences_Entry<KeyCode> ToggleKey;
    public static MelonPreferences_Entry<KeyCode> QuicksaveKey;

    public static bool TogglePressed()
    {
        if (ToggleKey == null)
            return Input.GetKeyDown(KeyCode.BackQuote) || Input.GetKeyDown(KeyCode.Tilde);

        KeyCode key = ToggleKey.Value;
        if (Input.GetKeyDown(key))
            return true;

        if (key == KeyCode.BackQuote && Input.GetKeyDown(KeyCode.Tilde))
            return true;
        if (key == KeyCode.Tilde && Input.GetKeyDown(KeyCode.BackQuote))
            return true;

        return false;
    }

    public static MelonPreferences_Entry<bool> UnlimitedFuel;
    public static MelonPreferences_Entry<bool> UnlimitedBatteries;
    public static MelonPreferences_Entry<bool> UnlimitedLifeSupportOxygen;
    public static MelonPreferences_Entry<bool> UnlimitedSuitOxygen;
    public static MelonPreferences_Entry<bool> UnlimitedSuitEnergy;
    public static MelonPreferences_Entry<bool> NoHullDamage;
    public static MelonPreferences_Entry<bool> NoHullBreaches;
    public static MelonPreferences_Entry<bool> NoCargoDamage;
    public static MelonPreferences_Entry<bool> InstantRepairs;
    public static MelonPreferences_Entry<bool> UnlimitedCredits;
    public static MelonPreferences_Entry<bool> UnlimitedSkillPoints;
    public static MelonPreferences_Entry<bool> UnlimitedObjectsHealth;
    public static MelonPreferences_Entry<bool> UnlimitedObjectsEnergy;
    public static MelonPreferences_Entry<bool> NoJumpGateTimePassing;
    public static MelonPreferences_Entry<float> FuelConsumptionMultiplier;
    public static MelonPreferences_Entry<float> PowerDrainMultiplier;
    public static MelonPreferences_Entry<float> HullDamageMultiplier;
    public static MelonPreferences_Entry<float> JobRewardsMultiplier;
    public static MelonPreferences_Entry<float> ShopPricesMultiplier;
    public static MelonPreferences_Entry<float> RepairCostsMultiplier;
    public static MelonPreferences_Entry<float> ThrustMultiplier;
    public static MelonPreferences_Entry<float> BrakeMultiplier;
    public static MelonPreferences_Entry<float> MaxSpeedMultiplier;
    public static MelonPreferences_Entry<float> CreditsMultiplier;
    public static MelonPreferences_Entry<float> ExperienceMultiplier;
    public static MelonPreferences_Entry<float> TimeScale;
    public static MelonPreferences_Entry<float> SlowdownPercent;
    public static MelonPreferences_Entry<bool> CustomSplashEnabled;
    public static MelonPreferences_Entry<SplashPosition> CustomSplashPosition;
    public static MelonPreferences_Entry<string> CustomSplashImage;

    public static void Init()
    {
        Category = MelonPreferences.CreateCategory("DeveloperMode", "Developer Mode");
        Category.SetFilePath("UserData/DeveloperMode.cfg");

        ToggleKey = Category.CreateEntry("ToggleKey", KeyCode.BackQuote, "Toggle Key", "Opens and closes the Developer Mode overlay. BackQuote is the ` / ~ key.");
        QuicksaveKey = Category.CreateEntry("QuicksaveKey", KeyCode.F5, "Quicksave Key", "Saves the current slot when the game allows a manual save.");
        if (ToggleKey.Value == KeyCode.F8)
        {
            ToggleKey.Value = KeyCode.BackQuote;
            Category.SaveToFile(false);
        }
        UnlimitedFuel = Category.CreateEntry("UnlimitedFuel", false);
        UnlimitedBatteries = Category.CreateEntry("UnlimitedBatteries", false, "Unlimited Batteries", "Keeps every battery in the truck fully charged, including spares in cases and the smuggling compartment.");
        UnlimitedLifeSupportOxygen = Category.CreateEntry("UnlimitedLifeSupportOxygen", false);
        UnlimitedSuitOxygen = Category.CreateEntry("UnlimitedSuitOxygen", false);
        UnlimitedSuitEnergy = Category.CreateEntry("UnlimitedSuitEnergy", false);
        NoHullDamage = Category.CreateEntry("NoHullDamage", false);
        NoHullBreaches = Category.CreateEntry("NoHullBreaches", false);
        NoCargoDamage = Category.CreateEntry("NoCargoDamage", false);
        InstantRepairs = Category.CreateEntry("InstantRepairs", false);
        UnlimitedCredits = Category.CreateEntry("UnlimitedCredits", false);
        UnlimitedSkillPoints = Category.CreateEntry("UnlimitedSkillPoints", false);
        UnlimitedObjectsHealth = Category.CreateEntry("UnlimitedObjectsHealth", false);
        UnlimitedObjectsEnergy = Category.CreateEntry("UnlimitedObjectsEnergy", false);
        NoJumpGateTimePassing = Category.CreateEntry("NoJumpGateTimePassing", false);
        FuelConsumptionMultiplier = Category.CreateEntry("FuelConsumptionMultiplier", 1f);
        PowerDrainMultiplier = Category.CreateEntry("PowerDrainMultiplier", 1f);
        HullDamageMultiplier = Category.CreateEntry("HullDamageMultiplier", 1f);
        JobRewardsMultiplier = Category.CreateEntry("JobRewardsMultiplier", 1f);
        ShopPricesMultiplier = Category.CreateEntry("ShopPricesMultiplier", 1f);
        RepairCostsMultiplier = Category.CreateEntry("RepairCostsMultiplier", 1f);
        ThrustMultiplier = Category.CreateEntry("ThrustMultiplier", 1f);
        BrakeMultiplier = Category.CreateEntry("BrakeMultiplier", 1f);
        MaxSpeedMultiplier = Category.CreateEntry("MaxSpeedMultiplier", 1f);
        CreditsMultiplier = Category.CreateEntry("CreditsMultiplier", 1f);
        ExperienceMultiplier = Category.CreateEntry("ExperienceMultiplier", 1f);
        TimeScale = Category.CreateEntry("TimeScale", 1f);
        SlowdownPercent = Category.CreateEntry("SlowdownPercent", 100f);
        CustomSplashEnabled = Category.CreateEntry("CustomSplashEnabled", true, "Custom Splash Screen", "Shows a custom splash screen when the game starts.");
        CustomSplashPosition = Category.CreateEntry("CustomSplashPosition", SplashPosition.After, "Custom Splash Position", "After or Before the studio logos.");
        CustomSplashImage = Category.CreateEntry("CustomSplashImage", "", "Custom Splash Image", "Optional path to a JPG or PNG, absolute or relative to UserData. Leave empty to use the built-in image.");
        MasterReset.Init(Category);
    }

    public static void Save()
    {
        Category?.SaveToFile(false);
    }
}
