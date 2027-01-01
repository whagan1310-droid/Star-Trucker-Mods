using MelonLoader;

namespace StarCabMaster;

internal static class ModConfig
{
    public static MelonPreferences_Category Category;
    public static MelonPreferences_Entry<bool> DockRecovery;
    public static MelonPreferences_Entry<bool> HardCaseCharging;
    public static MelonPreferences_Entry<bool> FilterRecovery;
    public static MelonPreferences_Entry<bool> UccRecovery;
    public static MelonPreferences_Entry<bool> AutoClimate;
    public static MelonPreferences_Entry<bool> FlareSunscreen;
    public static MelonPreferences_Entry<bool> UccHalfWear;
    public static MelonPreferences_Entry<bool> Velcro;
    public static MelonPreferences_Entry<float> ChargePointsPerMinute;
    public static MelonPreferences_Entry<float> HpRecoverPercentPerMinute;

    public static void Init()
    {
        Category = MelonPreferences.CreateCategory("StarCabMaster", "Star-Cab-Master");
        Category.SetFilePath("UserData/StarCabMaster.cfg");

        DockRecovery = Category.CreateEntry("DockRecovery", true, "Dock Recovery",
            "While docked, recharge and repair installed power cells, plus recovered filters and UCCs.");
        HardCaseCharging = Category.CreateEntry("HardCaseCharging", true, "Hard Case Charging",
            "While docked, recharge and repair batteries stored in the four large hard cases.");
        FilterRecovery = Category.CreateEntry("FilterRecovery", true, "Filter Recovery",
            "While docked, restore Scrubber_01 air filters to 100% health.");
        UccRecovery = Category.CreateEntry("UccRecovery", true, "UCC Recovery",
            "While docked, restore gravity, suit station, and climate UCCs to 100% health.");
        AutoClimate = Category.CreateEntry("AutoClimate", true, "Auto Climate",
            "When the climate UCC is working, move the cab heater and blower dials to hold a comfortable temperature.");
        FlareSunscreen = Category.CreateEntry("FlareSunscreen", true, "Flare Sunscreen",
            "Warn when a solar flare starts and close the sunscreen if it is unlocked.");
        UccHalfWear = Category.CreateEntry("UccHalfWear", true, "UCC Half Wear",
            "UCCs lose health at half the vanilla rate.");
        Velcro = Category.CreateEntry("Velcro", true, "Velcro",
            "Keep cab items from sliding while the gravity generator is on.");
        ChargePointsPerMinute = Category.CreateEntry("ChargePointsPerMinute", 30f, "Charge Points Per Minute",
            "Healthy power cells recharge this many points per real-time minute while docked. Damaged cells charge slower.");
        HpRecoverPercentPerMinute = Category.CreateEntry("HpRecoverPercentPerMinute", 20f, "HP Recover Percent Per Minute",
            "Healthy items recover this percent of max hit points per real-time minute while docked. Worn items recover slower.");

        MasterReset.Init(Category);
    }

    public static void Save()
    {
        Category?.SaveToFile(false);
    }
}
