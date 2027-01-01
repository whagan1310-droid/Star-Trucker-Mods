using MelonLoader;
using UnityEngine;

namespace StarBoards;

internal enum BoardMode { Handyman, Always }
internal enum ImageFit { Fit, Fill }

internal static class ModConfig
{
    public static MelonPreferences_Category Category;
    public static MelonPreferences_Entry<BoardMode> Mode;
    public static MelonPreferences_Entry<int> KeepDays;
    public static MelonPreferences_Entry<ImageFit> Fit;
    public static MelonPreferences_Entry<KeyCode> MenuKey;

    public static void Init()
    {
        Category = MelonPreferences.CreateCategory("StarBoards", "StarBoards");
        Category.SetFilePath("UserData/StarBoards.cfg");
        Mode = Category.CreateEntry("Mode", BoardMode.Handyman, "Mode", "Handyman shows your images on billboards you fill in Handyman Paste Jobs. Always shows them on every billboard.");
        KeepDays = Category.CreateEntry("KeepDays", 0, "Keep Days", "In-game days a finished billboard keeps your image. 0 keeps it permanently.");
        Fit = Category.CreateEntry("ImageFit", ImageFit.Fit, "Image Fit", "Fit shows the whole image. Fill covers the whole board and trims the edges.");
        MenuKey = Category.CreateEntry("MenuKey", KeyCode.H, "Menu Key", "Opens and closes the StarBoards menu.");
        Save();
        MasterReset.Init(Category);
    }

    public static void Save() => Category?.SaveToFile(false);
}
