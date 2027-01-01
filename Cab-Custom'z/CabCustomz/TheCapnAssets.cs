using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using UnityEngine;

namespace CabCustomz;

internal static class TheCapnAssets
{
    private static readonly Dictionary<string, Texture2D> Atlases = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, Sprite> Thumbnails = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
    private static bool _loggedLoad;

    public static bool Ready => FolderManifest.Strips.Count > 0 && Atlases.Count == FolderManifest.Strips.Count && Thumbnails.Count == FolderManifest.Strips.Count;

    public static Texture2D AtlasFor(string itemId)
    {
        Texture2D atlas;
        return !string.IsNullOrEmpty(itemId) && Atlases.TryGetValue(itemId, out atlas) ? atlas : null;
    }

    public static Sprite ThumbnailFor(string itemId)
    {
        Sprite sprite;
        return !string.IsNullOrEmpty(itemId) && Thumbnails.TryGetValue(itemId, out sprite) ? sprite : null;
    }

    public static bool Load()
    {
        if (!FolderManifest.Load())
            return false;
        if (Ready)
            return true;

        try
        {
            for (int i = 0; i < FolderManifest.Strips.Count; i++)
            {
                var def = FolderManifest.Strips[i];
                if (!Atlases.ContainsKey(def.Id))
                {
                    Texture2D atlas = LoadTexture(def.Atlas, def.Id + "_Atlas.png");
                    if (atlas == null)
                        return false;
                    Prepare(atlas);
                    Atlases[def.Id] = atlas;
                }

                if (!Thumbnails.ContainsKey(def.Id))
                {
                    Texture2D thumb = LoadTexture(def.Thumbnail, def.Id + "_Thumbnail.png");
                    if (thumb == null)
                        return false;
                    Prepare(thumb);
                    Thumbnails[def.Id] = MakeSprite(thumb);
                }
            }

            if (!_loggedLoad)
            {
                MelonLogger.Msg("Loaded " + Atlases.Count + " Cab Custom'z Star Strip atlas set(s).");
                _loggedLoad = true;
            }
            return Ready;
        }
        catch (Exception ex)
        {
            MelonLogger.Error("Failed to load Cab Custom'z textures: " + ex);
            return false;
        }
    }

    public static Texture2D LoadTexture(string relativePath, string fallbackFileName)
    {
        byte[] bytes = ReadBytes(relativePath, fallbackFileName);
        if (bytes == null || bytes.Length == 0)
        {
            MelonLogger.Error("Missing texture " + relativePath);
            return null;
        }

        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        var il2cppBytes = new Il2CppStructArray<byte>(bytes.Length);
        for (int i = 0; i < bytes.Length; i++)
            il2cppBytes[i] = bytes[i];

        if (!ImageConversion.LoadImage(tex, il2cppBytes, false))
        {
            MelonLogger.Error("Could not decode " + relativePath);
            return null;
        }

        tex.name = Path.GetFileNameWithoutExtension(relativePath ?? fallbackFileName);
        tex.hideFlags = HideFlags.HideAndDontSave;
        return tex;
    }

    public static Sprite MakeSprite(Texture2D tex)
    {
        return Sprite.Create(
            tex,
            new Rect(0f, 0f, tex.width, tex.height),
            new Vector2(0.5f, 0.5f),
            100f);
    }

    public static void Prepare(Texture2D tex)
    {
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
    }

    private static byte[] ReadBytes(string relativePath, string fallbackFileName)
    {
        foreach (string path in CandidatePaths(relativePath, fallbackFileName))
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                    return File.ReadAllBytes(path);
            }
            catch
            {
            }
        }

        return ReadEmbedded(fallbackFileName ?? Path.GetFileName(relativePath));
    }

    private static string[] CandidatePaths(string relativePath, string fallbackFileName)
    {
        string gameDir = MelonLoader.Utils.MelonEnvironment.GameRootDirectory;
        string modsDir = MelonLoader.Utils.MelonEnvironment.ModsDirectory;
        string userData = MelonLoader.Utils.MelonEnvironment.UserDataDirectory;
        string asmDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? modsDir;
        string resolved = FolderManifest.Resolve(relativePath);
        string fileName = Path.GetFileName(relativePath ?? fallbackFileName ?? "");
        return new[]
        {
            resolved,
            Path.Combine(modsDir, "CabCustomz", relativePath ?? ""),
            Path.Combine(modsDir, "CabCustomz", fileName),
            Path.Combine(modsDir, "CabCustomz", fallbackFileName ?? ""),
            Path.Combine(userData, "CabCustomz", relativePath ?? ""),
            Path.Combine(asmDir, "CabCustomz", relativePath ?? ""),
            Path.Combine(gameDir, "Mods", "CabCustomz", relativePath ?? ""),
            Path.Combine(gameDir, "Mods", "CabCustomz", fileName),
            Path.Combine(modsDir, "CabCuztumz", fileName),
            Path.Combine(gameDir, "Mods", "CabCuztumz", fileName)
        };
    }

    private static byte[] ReadEmbedded(string fileName)
    {
        if (string.IsNullOrEmpty(fileName))
            return null;

        var asm = Assembly.GetExecutingAssembly();
        foreach (string name in asm.GetManifestResourceNames())
        {
            if (!name.EndsWith(fileName, StringComparison.OrdinalIgnoreCase))
                continue;

            using (Stream stream = asm.GetManifestResourceStream(name))
            {
                if (stream == null)
                    continue;
                using (var ms = new MemoryStream())
                {
                    stream.CopyTo(ms);
                    return ms.ToArray();
                }
            }
        }

        return null;
    }
}
