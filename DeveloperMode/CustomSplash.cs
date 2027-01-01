using System;
using System.IO;
using System.Runtime.InteropServices;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppPlatformLayer;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;
using UnityEngine.UI;

namespace DeveloperMode;

internal enum SplashPosition { After, Before }

// Adds one extra image to the list of splash screens the game plays at startup.
internal static class CustomSplash
{
    private const string ResourceName = "DeveloperMode.Splash.jpg";
    private const string TextureName = "DeveloperMode_CustomSplash";
    private const int MaxSide = 4096;
    private const int ArrayHeader = 32;

    private static Texture2D _image;
    private static Texture2D _fitted;
    private static bool _loadTried;
    private static bool _done;
    private static float _pollUntil = 60f;

    public static string Source { get; private set; } = "";
    public static string Problem { get; private set; } = "";

    public static Texture2D Image
    {
        get
        {
            if (!_loadTried) Load();
            return _image;
        }
    }

    [HarmonyPatch(typeof(PL_SplashScreenContainer), nameof(PL_SplashScreenContainer.Awake))]
    private static class ContainerAwakePatch
    {
        private static void Postfix(PL_SplashScreenContainer __instance) => Insert(__instance);
    }

    // Covers the case where the container woke up before the patch was in place.
    public static void Tick()
    {
        if (_done) return;
        if (Time.realtimeSinceStartup > _pollUntil) { _done = true; return; }
        if (Time.frameCount % 5 != 0) return;
        try
        {
            var container = UnityEngine.Object.FindObjectOfType<PL_SplashScreenContainer>();
            if (container != null) Insert(container);
        }
        catch (Exception ex)
        {
            _done = true;
            MelonLogger.Warning("Custom splash skipped: " + ex.Message);
        }
    }

    private static void Insert(PL_SplashScreenContainer container)
    {
        if (_done || container == null || ModConfig.CustomSplashEnabled == null) return;
        _done = true;
        if (!ModConfig.CustomSplashEnabled.Value)
        {
            MelonLogger.Msg("Custom splash screen is turned off.");
            return;
        }

        try
        {
            var image = Image;
            if (image == null) return;
            var old = container.m_SplashTextures;
            int count = old != null ? old.Length : 0;
            for (int i = 0; i < count; i++)
                if (old[i] != null && old[i].name == TextureName) return;

            _fitted = Fit(image, SplashAspect(old));
            bool first = ModConfig.CustomSplashPosition.Value == SplashPosition.Before;
            var list = new Il2CppReferenceArray<Texture>(count + 1);
            for (int i = 0; i < count; i++) list[first ? i + 1 : i] = old[i];
            list[first ? 0 : count] = _fitted;
            container.m_SplashTextures = list;
            MelonLogger.Msg($"Custom splash screen added {(first ? "before" : "after")} the studio logos: {Source}");
        }
        catch (Exception ex)
        {
            MelonLogger.Warning("Custom splash skipped: " + ex);
        }
    }

    private static void Load()
    {
        _loadTried = true;
        try
        {
            string custom = (ModConfig.CustomSplashImage?.Value ?? "").Trim().Trim('"');
            if (custom.Length > 0)
            {
                string path = Path.IsPathRooted(custom) ? custom : Path.Combine(MelonEnvironment.UserDataDirectory, custom);
                try
                {
                    if (!File.Exists(path)) Problem = "Image not found: " + path + ".";
                    else
                    {
                        _image = Decode(File.ReadAllBytes(path));
                        if (_image != null) { Source = Path.GetFileName(path); return; }
                        Problem = "Could not read " + path + " as a JPG or PNG.";
                    }
                }
                catch (Exception ex) { Problem = "Could not read " + path + ": " + ex.Message; }
                MelonLogger.Warning("Custom splash: " + Problem + " Using the built-in image.");
            }

            using var stream = typeof(CustomSplash).Assembly.GetManifestResourceStream(ResourceName);
            if (stream == null) { MelonLogger.Warning("Custom splash: built-in image is missing."); return; }
            using var mem = new MemoryStream();
            stream.CopyTo(mem);
            _image = Decode(mem.ToArray());
            if (_image != null) Source = "G3G-Bill1-1980x1080.jpg, built in";
            else MelonLogger.Warning("Custom splash: built-in image could not be decoded.");
        }
        catch (Exception ex)
        {
            Problem = ex.Message;
            MelonLogger.Warning("Custom splash image failed to load: " + ex.Message);
        }
    }

    private static Texture2D Decode(byte[] bytes)
    {
        if (bytes == null || bytes.Length < 8) return null;
        var data = new Il2CppStructArray<byte>(bytes.Length);
        Marshal.Copy(bytes, 0, data.Pointer + ArrayHeader, bytes.Length);
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!ImageConversion.LoadImage(tex, data, false))
        {
            UnityEngine.Object.Destroy(tex);
            return null;
        }
        Prepare(tex, TextureName + "_Source");
        return tex;
    }

    private static void Prepare(Texture2D tex, string name)
    {
        tex.name = name;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.hideFlags = HideFlags.HideAndDontSave;
    }

    // Shape of the area the game stretches each splash image over.
    private static float SplashAspect(Il2CppReferenceArray<Texture> existing)
    {
        try
        {
            var screens = UnityEngine.Object.FindObjectOfType<PL_SplashScreens>();
            var group = screens != null ? screens.m_SplashDisplayerA : null;
            var raw = group != null ? group.GetComponent<RawImage>() : null;
            if (raw != null)
            {
                var fitter = raw.GetComponent<AspectRatioFitter>();
                if (fitter != null && fitter.enabled && fitter.aspectMode != AspectRatioFitter.AspectMode.None && fitter.aspectRatio > 0.1f)
                    return fitter.aspectRatio;
                Canvas.ForceUpdateCanvases();
                var r = raw.rectTransform.rect;
                if (r.width > 1f && r.height > 1f) return r.width / r.height;
            }
        }
        catch (Exception ex) { MelonLogger.Warning("Custom splash: could not measure the splash area: " + ex.Message); }

        if (Screen.width > 0 && Screen.height > 0) return Screen.width / (float)Screen.height;
        if (existing != null && existing.Length > 0 && existing[0] != null && existing[0].height > 0)
            return existing[0].width / (float)existing[0].height;
        return 16f / 9f;
    }

    // Centers the image on a black canvas of the given shape.
    private static Texture2D Fit(Texture2D src, float aspect)
    {
        int w = src.width, h = src.height;
        int cw = w, ch = h;
        if (w / (float)h < aspect) cw = Mathf.RoundToInt(h * aspect);
        else ch = Mathf.RoundToInt(w / aspect);

        float scale = Mathf.Min(1f, MaxSide / (float)Mathf.Max(cw, ch));
        cw = Mathf.Max(1, Mathf.RoundToInt(cw * scale));
        ch = Mathf.Max(1, Mathf.RoundToInt(ch * scale));
        int dw = Mathf.Clamp(Mathf.RoundToInt(w * scale), 1, cw);
        int dh = Mathf.Clamp(Mathf.RoundToInt(h * scale), 1, ch);
        int ox = (cw - dw) / 2, oy = (ch - dh) / 2;

        var pixels = src.GetPixels32();
        var from = new byte[w * h * 4];
        Marshal.Copy(pixels.Pointer + ArrayHeader, from, 0, from.Length);

        var to = new byte[cw * ch * 4];
        for (int i = 3; i < to.Length; i += 4) to[i] = 255;
        for (int y = 0; y < dh; y++)
        {
            int sy = scale < 1f ? Mathf.Min(h - 1, (int)(y / scale)) : y;
            int d = ((y + oy) * cw + ox) * 4;
            for (int x = 0; x < dw; x++, d += 4)
            {
                int sx = scale < 1f ? Mathf.Min(w - 1, (int)(x / scale)) : x;
                int s = (sy * w + sx) * 4;
                int a = from[s + 3];
                // Blend transparent PNG areas onto black.
                to[d] = (byte)(from[s] * a / 255);
                to[d + 1] = (byte)(from[s + 1] * a / 255);
                to[d + 2] = (byte)(from[s + 2] * a / 255);
            }
        }

        var tex = new Texture2D(cw, ch, TextureFormat.RGBA32, false);
        var handle = GCHandle.Alloc(to, GCHandleType.Pinned);
        try { tex.LoadRawTextureData(handle.AddrOfPinnedObject(), to.Length); }
        finally { handle.Free(); }
        tex.Apply(false, true);
        Prepare(tex, TextureName);
        return tex;
    }
}
