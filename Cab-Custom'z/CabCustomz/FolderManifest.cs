using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using MelonLoader;

namespace CabCustomz;

internal sealed class StripManifestEntry
{
    public string Id;
    public string DisplayName;
    public string Description;
    public string Atlas;
    public string Thumbnail;
    public int SortOrder;
    public string NameKey;
    public string DescKey;
}

internal sealed class LiveryManifestEntry
{
    public string Id;
    public string DisplayName;
    public string Description;
    public string Texture;
    public string Thumbnail;
    public int SortOrder;
    public bool IsSDF;
    public string NameKey;
    public string DescKey;
}

internal static class FolderManifest
{
    public static string RootDir { get; private set; }
    public static string LiveryCarrierId { get; private set; } = "StarTruck_Basic_10";
    public static readonly List<StripManifestEntry> Strips = new List<StripManifestEntry>();
    public static readonly List<LiveryManifestEntry> Liveries = new List<LiveryManifestEntry>();

    private static bool _loaded;

    public static bool Load()
    {
        if (_loaded)
            return Strips.Count > 0;

        RootDir = FindRoot();
        Strips.Clear();
        Liveries.Clear();

        LoadStrips();
        LoadLiveries();
        if (Strips.Count == 0)
            AddBuiltInStrips();

        _loaded = true;
        MelonLogger.Msg("Cab Custom'z manifest loaded " + Strips.Count + " strip(s) and " + Liveries.Count + " truck liverie(s) from " + RootDir);
        return Strips.Count > 0;
    }

    public static string Resolve(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
            return null;
        if (Path.IsPathRooted(relativePath))
            return relativePath;
        return Path.Combine(RootDir ?? FindRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
    }

    private static void LoadStrips()
    {
        string path = FindFile("strips.json");
        if (path == null)
            return;

        try
        {
            using (JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path)))
            {
                if (!doc.RootElement.TryGetProperty("strips", out JsonElement arr) || arr.ValueKind != JsonValueKind.Array)
                    return;

                int index = 0;
                foreach (JsonElement item in arr.EnumerateArray())
                {
                    string id = ReadString(item, "id");
                    string atlas = ReadString(item, "atlas");
                    string thumb = ReadString(item, "thumbnail");
                    if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(atlas) || string.IsNullOrWhiteSpace(thumb))
                    {
                        MelonLogger.Warning("Skipping strip manifest row " + index + " because id, atlas, or thumbnail is missing.");
                        index++;
                        continue;
                    }

                    var entry = new StripManifestEntry
                    {
                        Id = id.Trim(),
                        DisplayName = ReadString(item, "displayName") ?? id,
                        Description = ReadString(item, "description") ?? "",
                        Atlas = atlas,
                        Thumbnail = thumb,
                        SortOrder = ReadInt(item, "sortOrder", 399 + index),
                        NameKey = "CABCUZ_" + id.Trim(),
                        DescKey = "CABCUZ_" + id.Trim() + "_DESC"
                    };
                    Strips.Add(entry);
                    index++;
                }
            }
        }
        catch (Exception ex)
        {
            MelonLogger.Error("Could not read strips.json: " + ex.Message);
        }
    }

    private static void LoadLiveries()
    {
        string path = FindFile("liveries.json");
        if (path == null)
            return;

        try
        {
            using (JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path)))
            {
                string carrier = ReadString(doc.RootElement, "carrierId");
                if (!string.IsNullOrWhiteSpace(carrier))
                    LiveryCarrierId = carrier.Trim();

                if (!doc.RootElement.TryGetProperty("liveries", out JsonElement arr) || arr.ValueKind != JsonValueKind.Array)
                    return;

                int index = 0;
                foreach (JsonElement item in arr.EnumerateArray())
                {
                    string id = ReadString(item, "id");
                    string texture = ReadString(item, "texture");
                    string thumb = ReadString(item, "thumbnail");
                    if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(texture) || string.IsNullOrWhiteSpace(thumb))
                    {
                        MelonLogger.Warning("Skipping livery manifest row " + index + " because id, texture, or thumbnail is missing.");
                        index++;
                        continue;
                    }

                    Liveries.Add(new LiveryManifestEntry
                    {
                        Id = id.Trim(),
                        DisplayName = ReadString(item, "displayName") ?? id,
                        Description = ReadString(item, "description") ?? "",
                        Texture = texture,
                        Thumbnail = thumb,
                        SortOrder = ReadInt(item, "sortOrder", 900 + index),
                        IsSDF = ReadBool(item, "isSDF", false),
                        NameKey = "CABCUZ_LIV_" + id.Trim(),
                        DescKey = "CABCUZ_LIV_" + id.Trim() + "_DESC"
                    });
                    index++;
                }
            }
        }
        catch (Exception ex)
        {
            MelonLogger.Error("Could not read liveries.json: " + ex.Message);
        }
    }

    private static void AddBuiltInStrips()
    {
        Strips.Add(MakeBuiltIn("THE_CAPN", "THE CAPN", "Cab Custom'z windscreen strip with the Capn skull and wordmark.", 399));
        Strips.Add(MakeBuiltIn("THE_CAPN_MY_CAPN", "THE-CAPN-MY-CAPN", "Cab Custom'z windscreen strip with the Capn skull, wordmark, and capn4 icon in the center.", 400));
        Strips.Add(MakeBuiltIn("G_3_G", "G-3-G", "Cab Custom'z windscreen strip with G-3-G art in the center and Monster & Monster plus Gam3rGoon on the side windows.", 401));
        MelonLogger.Warning("strips.json was missing, so Cab Custom'z fell back to the three built-in Star Strips.");
    }

    private static StripManifestEntry MakeBuiltIn(string id, string name, string desc, int sort)
    {
        return new StripManifestEntry
        {
            Id = id,
            DisplayName = name,
            Description = desc,
            Atlas = id + "_Atlas.png",
            Thumbnail = id + "_Thumbnail.png",
            SortOrder = sort,
            NameKey = "CABCUZ_" + id,
            DescKey = "CABCUZ_" + id + "_DESC"
        };
    }

    private static string FindRoot()
    {
        string modsDir = MelonLoader.Utils.MelonEnvironment.ModsDirectory;
        string gameDir = MelonLoader.Utils.MelonEnvironment.GameRootDirectory;
        string[] roots =
        {
            Path.Combine(modsDir, "CabCustomz"),
            Path.Combine(gameDir, "Mods", "CabCustomz"),
            Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "CabCustomz")
        };
        foreach (string root in roots)
        {
            if (Directory.Exists(root))
                return root;
        }
        return roots[0];
    }

    private static string FindFile(string fileName)
    {
        string[] roots =
        {
            RootDir,
            Path.Combine(MelonLoader.Utils.MelonEnvironment.ModsDirectory, "CabCustomz"),
            Path.Combine(MelonLoader.Utils.MelonEnvironment.GameRootDirectory, "Mods", "CabCustomz")
        };
        foreach (string root in roots)
        {
            if (string.IsNullOrEmpty(root))
                continue;
            string path = Path.Combine(root, fileName);
            if (File.Exists(path))
                return path;
        }
        return null;
    }

    private static string ReadString(JsonElement item, string name)
    {
        if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty(name, out JsonElement value))
            return null;
        return value.ValueKind == JsonValueKind.String ? value.GetString() : value.ToString();
    }

    private static int ReadInt(JsonElement item, string name, int fallback)
    {
        if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty(name, out JsonElement value))
            return fallback;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int n))
            return n;
        int parsed;
        return int.TryParse(value.ToString(), out parsed) ? parsed : fallback;
    }

    private static bool ReadBool(JsonElement item, string name, bool fallback)
    {
        if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty(name, out JsonElement value))
            return fallback;
        if (value.ValueKind == JsonValueKind.True)
            return true;
        if (value.ValueKind == JsonValueKind.False)
            return false;
        bool parsed;
        return bool.TryParse(value.ToString(), out parsed) ? parsed : fallback;
    }
}
