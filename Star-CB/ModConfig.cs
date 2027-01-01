using MelonLoader;
using UnityEngine;

namespace StarCB;

internal static class ModConfig
{
    public static MelonPreferences_Category Category;
    public static MelonPreferences_Entry<bool> Enabled;
    public static MelonPreferences_Entry<KeyCode> MicKey;
    public static MelonPreferences_Entry<bool> AutoShowReplies;

    public static KeyCode MicKeyCode => MicKey != null ? MicKey.Value : KeyCode.V;

    public static void Init()
    {
        Category = MelonPreferences.CreateCategory("StarCB", "Star-CB");
        Category.SetFilePath("UserData/StarCB.cfg");

        Enabled = Category.CreateEntry("Enabled", true, "Enabled",
            "Turn Star-CB on or off.");
        MicKey = Category.CreateEntry("MicKey", KeyCode.V, "Mic Key",
            "Grabs or hangs up the CB mic without looking at the radio. Default V.");
        AutoShowReplies = Category.CreateEntry("AutoShowReplies", true, "Auto Show Replies",
            "While the mic is held, keep the CB reply choices on screen so 1, 2, and 3 work without holding talk.");

        MasterReset.Init(Category);
    }

    public static void Save()
    {
        Category?.SaveToFile(false);
    }
}
