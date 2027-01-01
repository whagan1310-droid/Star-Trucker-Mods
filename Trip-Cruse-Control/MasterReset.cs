using MelonLoader;

namespace TripCruseControl;

// MasterDefaultReset in the config file puts every setting of this mod back to its default.
internal static class MasterReset
{
    public static MelonPreferences_Entry<bool> Entry;

    // Call after all other entries have been created.
    public static void Init(MelonPreferences_Category category, params string[] keep)
    {
        Entry = category.CreateEntry("MasterDefaultReset", false, "Master Default Reset",
            "Set to true and start the game to put every setting in this file back to its default. It then switches back to false.");
        if (Entry.Value) Apply(category, keep);
        else category.SaveToFile(false);
        Entry.OnEntryValueChanged.Subscribe((old, now) => { if (now) Apply(category, keep); });
    }

    private static void Apply(MelonPreferences_Category category, string[] keep)
    {
        foreach (var e in category.Entries)
            if (System.Array.IndexOf(keep, e.Identifier) < 0) e.ResetToDefault();
        category.SaveToFile(false);
        MelonLogger.Msg(category.DisplayName + ": Master Default Reset restored every setting to its default.");
    }
}