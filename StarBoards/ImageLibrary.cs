using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppStarTruckSaveData;
using MelonLoader.Utils;
using UnityEngine;

namespace StarBoards;

// Finds the images for the current sector and prepares them for each board shape.
internal static class ImageLibrary
{
    private const int ArrayHeader = 32;
    private const int MaxSource = 2048;
    private const int MaxCanvas = 2048;

    private sealed class Pixels { public int W, H; public byte[] Data; }

    public static string Root, DefaultDir, SectorsDir, ZonesDir;
    public static readonly List<string> Files = new List<string>();
    public static string SourceLabel = "";
    public static string SourceDir = "";
    public static string SectorDir = "", ZoneDir = "";

    private static readonly Dictionary<string, Pixels> Sources = new Dictionary<string, Pixels>();
    private static readonly Dictionary<string, Texture2D> Textures = new Dictionary<string, Texture2D>();
    private static readonly HashSet<string> Broken = new HashSet<string>();
    private static readonly Dictionary<string, float> Shapes = new Dictionary<string, float>();
    private static bool _foldersMade;

    public static void Init()
    {
        Root = Path.Combine(MelonEnvironment.UserDataDirectory, "StarBoards");
        DefaultDir = Path.Combine(Root, "Default");
        SectorsDir = Path.Combine(Root, "Sectors");
        ZonesDir = Path.Combine(Root, "Zones");
        try
        {
            bool first = !Directory.Exists(Root);
            Directory.CreateDirectory(DefaultDir);
            Directory.CreateDirectory(SectorsDir);
            Directory.CreateDirectory(ZonesDir);
            if (first)
            {
                const string prefix = "StarBoards.Sample.";
                var asm = typeof(ImageLibrary).Assembly;
                foreach (var res in asm.GetManifestResourceNames())
                {
                    if (!res.StartsWith(prefix)) continue;
                    using var s = asm.GetManifestResourceStream(res);
                    using var f = File.Create(Path.Combine(DefaultDir, res.Substring(prefix.Length)));
                    s.CopyTo(f);
                }
            }
        }
        catch (Exception ex) { Log.Warn("Could not set up " + Root + ": " + ex.Message); }
    }

    public static string SectorName(SectorMetadata m)
    {
        string n = null;
        try { n = m.displayName; } catch { }
        return string.IsNullOrEmpty(n) ? m.sectorId.name : n;
    }

    public static string ZoneName(ZoneMetadata z)
    {
        string n = null;
        try { n = z.displayName; } catch { }
        return string.IsNullOrEmpty(n) ? "Zone " + z.displayZoneNumber : n;
    }

    public static ZoneMetadata ZoneOf(SectorMetadata m)
    {
        try
        {
            var id = GalacticMapState.SectorInZone(m.sectorId);
            return id != null ? GalacticMapState.GetZoneById(id) : null;
        }
        catch { return null; }
    }

    private static string Clean(string name)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        return name.Trim().TrimEnd('.');
    }

    public static int BoardCount(SectorMetadata m)
    {
        int n = 0;
        var l = m.ventureLocations;
        for (int i = 0; l != null && i < l.Count; i++)
            if (l[i] != null && l[i].ventureJobType == VentureJobType.BILLBOARD_PASTE) n++;
        return n;
    }

    // Creates one folder for each zone and sector that has billboards.
    public static void MakeFolders()
    {
        if (_foldersMade) return;
        _foldersMade = true;
        try
        {
            var zones = GalacticMapState.zones;
            for (int i = 0; zones != null && i < zones.Count; i++)
            {
                var z = zones[i];
                if (z == null) continue;
                var secs = z.sectors;
                for (int j = 0; secs != null && j < secs.Count; j++)
                {
                    var m = secs[j] != null ? GalacticMapState.GetSectorById(secs[j]) : null;
                    if (m == null || BoardCount(m) == 0) continue;
                    Directory.CreateDirectory(Path.Combine(ZonesDir, Clean(ZoneName(z))));
                    Directory.CreateDirectory(Path.Combine(SectorsDir, Clean(SectorName(m))));
                }
            }
        }
        catch (Exception ex) { Log.Warn("Could not create image folders: " + ex.Message); }
    }

    public static void Select(SectorMetadata m)
    {
        Release();
        Files.Clear();
        Shapes.Clear();
        Broken.Clear();
        SourceLabel = "";
        SourceDir = "";
        string sector = SectorName(m);
        var zone = ZoneOf(m);
        string zoneName = zone != null ? ZoneName(zone) : "";
        SectorDir = Path.Combine(SectorsDir, Clean(sector));
        ZoneDir = zone != null ? Path.Combine(ZonesDir, Clean(zoneName)) : "";

        if (Try(SectorDir, "Sector: " + sector)) return;
        if (Try(Path.Combine(SectorsDir, Clean(m.sectorId.name)), "Sector: " + sector)) return;
        if (zone != null)
        {
            if (Try(ZoneDir, "Zone: " + zoneName)) return;
            if (zone.zoneId != null && Try(Path.Combine(ZonesDir, Clean(zone.zoneId.name)), "Zone: " + zoneName)) return;
        }
        Try(DefaultDir, "Default");
    }

    private static bool Try(string dir, string label)
    {
        try
        {
            if (!Directory.Exists(dir)) return false;
            var found = new List<string>();
            foreach (var f in Directory.GetFiles(dir))
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext == ".jpg" || ext == ".jpeg" || ext == ".png") found.Add(f);
            }
            if (found.Count == 0) return false;
            found.Sort(StringComparer.OrdinalIgnoreCase);
            Files.AddRange(found);
            foreach (var f in found) Shapes[f] = ReadAspect(f);
            SourceLabel = label;
            SourceDir = dir;
            return true;
        }
        catch (Exception ex) { Log.Warn("Could not read " + dir + ": " + ex.Message); return false; }
    }

    public static string Find(string fileName)
    {
        if (string.IsNullOrEmpty(fileName)) return null;
        foreach (var f in Files)
            if (!Broken.Contains(f) && string.Equals(Path.GetFileName(f), fileName, StringComparison.OrdinalIgnoreCase)) return f;
        return null;
    }

    public static bool IsLong(float aspect) => aspect >= 2.3f;

    public static float AspectOf(string file) => Shapes.TryGetValue(file, out var s) ? s : 0f;

    // Stable round-robin pick so neighbouring boards differ and each keeps its image.
    // Images shaped for this kind of board are preferred when the folder has any.
    public static string Pick(string sectorId, int index, float aspect)
    {
        var ok = Files.FindAll(f => !Broken.Contains(f));
        bool wantLong = IsLong(aspect);
        var match = ok.FindAll(f => AspectOf(f) > 0f && IsLong(AspectOf(f)) == wantLong);
        if (match.Count > 0) ok = match;
        if (ok.Count == 0) return null;
        uint h = 2166136261;
        foreach (char c in sectorId) h = (h ^ c) * 16777619;
        return ok[(int)((h + (uint)index) % (uint)ok.Count)];
    }

    // Reads width / height from the PNG or JPEG header without decoding the image.
    private static float ReadAspect(string file)
    {
        try
        {
            using var s = File.OpenRead(file);
            var h = new byte[24];
            if (s.Read(h, 0, 24) < 24) return 0f;
            int w = 0, ht = 0;
            if (h[0] == 0x89 && h[1] == 'P')
            {
                w = (h[16] << 24) | (h[17] << 16) | (h[18] << 8) | h[19];
                ht = (h[20] << 24) | (h[21] << 16) | (h[22] << 8) | h[23];
            }
            else if (h[0] == 0xFF && h[1] == 0xD8)
            {
                s.Position = 2;
                while (s.Position < s.Length)
                {
                    if (s.ReadByte() != 0xFF) break;
                    int m = s.ReadByte();
                    while (m == 0xFF) m = s.ReadByte();
                    if (m < 0 || m == 0xD9 || m == 0xDA) break;
                    if (m == 0x01 || (m >= 0xD0 && m <= 0xD7)) continue;
                    int len = (s.ReadByte() << 8) | s.ReadByte();
                    if (len < 2) break;
                    if (m >= 0xC0 && m <= 0xCF && m != 0xC4 && m != 0xC8 && m != 0xCC)
                    {
                        s.ReadByte();
                        ht = (s.ReadByte() << 8) | s.ReadByte();
                        w = (s.ReadByte() << 8) | s.ReadByte();
                        break;
                    }
                    s.Position += len - 2;
                }
            }
            return w > 0 && ht > 0 ? w / (float)ht : 0f;
        }
        catch { return 0f; }
    }

    public static Texture2D Preview(string file, float aspect) => Get(file, aspect, 768);

    public static Texture2D ForBoard(string file, float aspect) => Get(file, aspect, MaxCanvas);

    private static Texture2D Get(string file, float aspect, int maxSide)
    {
        if (file == null || Broken.Contains(file)) return null;
        bool fill = ModConfig.Fit.Value == ImageFit.Fill;
        string key = $"{file}|{aspect:0.00}|{(fill ? 1 : 0)}|{maxSide}";
        if (Textures.TryGetValue(key, out var cached) && cached != null) return cached;
        try
        {
            if (!Sources.TryGetValue(file, out var src))
            {
                src = Decode(file);
                if (src == null) { Broken.Add(file); Log.Warn("Could not read " + file + " as a JPG or PNG."); return null; }
                Sources[file] = src;
            }
            float a = aspect > 0f ? aspect : src.W / (float)src.H;
            int w, h;
            if (a >= 1f) { w = maxSide; h = Mathf.Max(1, Mathf.RoundToInt(maxSide / a)); }
            else { h = maxSide; w = Mathf.Max(1, Mathf.RoundToInt(maxSide * a)); }
            var px = aspect > 0f ? Compose(src, w, h, fill) : Scale(src, w, h, 0, 0, src.W, src.H);
            var tex = Upload(px, w, h, "StarBoards_" + Path.GetFileNameWithoutExtension(file));
            Textures[key] = tex;
            return tex;
        }
        catch (Exception ex) { Broken.Add(file); Log.Warn("Could not load " + file + ": " + ex.Message); return null; }
    }

    private static Pixels Decode(string file)
    {
        var bytes = File.ReadAllBytes(file);
        if (bytes.Length < 8) return null;
        var data = new Il2CppStructArray<byte>(bytes.Length);
        Marshal.Copy(bytes, 0, data.Pointer + ArrayHeader, bytes.Length);
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            if (!ImageConversion.LoadImage(tex, data, false)) return null;
            var p = new Pixels { W = tex.width, H = tex.height, Data = new byte[tex.width * tex.height * 4] };
            var raw = tex.GetPixels32();
            Marshal.Copy(raw.Pointer + ArrayHeader, p.Data, 0, p.Data.Length);
            for (int i = 0; i < p.Data.Length; i += 4)
            {
                int al = p.Data[i + 3];
                if (al == 255) continue;
                p.Data[i] = (byte)(p.Data[i] * al / 255);
                p.Data[i + 1] = (byte)(p.Data[i + 1] * al / 255);
                p.Data[i + 2] = (byte)(p.Data[i + 2] * al / 255);
                p.Data[i + 3] = 255;
            }
            int big = Math.Max(p.W, p.H);
            if (big > MaxSource)
            {
                int w = Math.Max(1, p.W * MaxSource / big), h = Math.Max(1, p.H * MaxSource / big);
                p = new Pixels { W = w, H = h, Data = Scale(p, w, h, 0, 0, p.W, p.H) };
            }
            return p;
        }
        finally { UnityEngine.Object.Destroy(tex); }
    }

    private static byte[] Cover(Pixels s, int w, int h)
    {
        float sa = s.W / (float)s.H, da = w / (float)h;
        float cw = s.W, ch = s.H;
        if (sa > da) cw = s.H * da; else ch = s.W / da;
        return Scale(s, w, h, (s.W - cw) / 2f, (s.H - ch) / 2f, cw, ch);
    }

    private static byte[] Compose(Pixels s, int w, int h, bool fill)
    {
        float sa = s.W / (float)s.H, da = w / (float)h;
        if (fill || Math.Abs(sa / da - 1f) < 0.03f) return Cover(s, w, h);

        // Whole image in the middle, over a soft, dimmed copy of itself.
        int bw = Math.Max(4, w / 64), bh = Math.Max(4, h / 64);
        var small = new Pixels { W = bw, H = bh, Data = Cover(s, bw, bh) };
        Blur(small); Blur(small); Blur(small);
        for (int i = 0; i < small.Data.Length; i++) if ((i & 3) != 3) small.Data[i] = (byte)(small.Data[i] * 0.45f);
        var canvas = Scale(small, w, h, 0, 0, bw, bh);

        int fw = w, fh = h;
        if (sa > da) fh = Math.Max(1, Mathf.RoundToInt(w / sa)); else fw = Math.Max(1, Mathf.RoundToInt(h * sa));
        var fg = Scale(s, fw, fh, 0, 0, s.W, s.H);
        int ox = (w - fw) / 2, oy = (h - fh) / 2;
        for (int y = 0; y < fh; y++) Buffer.BlockCopy(fg, y * fw * 4, canvas, ((y + oy) * w + ox) * 4, fw * 4);
        return canvas;
    }

    private static void Blur(Pixels p)
    {
        var o = new byte[p.Data.Length];
        for (int y = 0; y < p.H; y++)
            for (int x = 0; x < p.W; x++)
            {
                int r = 0, g = 0, b = 0;
                for (int j = -1; j <= 1; j++)
                    for (int i = -1; i <= 1; i++)
                    {
                        int k = (Math.Clamp(y + j, 0, p.H - 1) * p.W + Math.Clamp(x + i, 0, p.W - 1)) * 4;
                        r += p.Data[k]; g += p.Data[k + 1]; b += p.Data[k + 2];
                    }
                int d = (y * p.W + x) * 4;
                o[d] = (byte)(r / 9); o[d + 1] = (byte)(g / 9); o[d + 2] = (byte)(b / 9); o[d + 3] = 255;
            }
        p.Data = o;
    }

    // Resamples a region of the source, averaging several taps when shrinking.
    private static byte[] Scale(Pixels s, int w, int h, float sx, float sy, float sw, float sh)
    {
        var o = new byte[w * h * 4];
        float kx = sw / w, ky = sh / h;
        int taps = Math.Clamp((int)Math.Ceiling(Math.Max(kx, ky) - 0.01f), 1, 6);
        var src = s.Data;
        int W = s.W, H = s.H;
        Parallel.For(0, h, y =>
        {
            for (int x = 0; x < w; x++)
            {
                float r = 0, g = 0, b = 0;
                for (int ty = 0; ty < taps; ty++)
                {
                    float fy = Math.Clamp(sy + (y + (ty + 0.5f) / taps) * ky - 0.5f, 0, H - 1);
                    int y0 = (int)fy, y1 = Math.Min(y0 + 1, H - 1);
                    float vy = fy - y0;
                    for (int tx = 0; tx < taps; tx++)
                    {
                        float fx = Math.Clamp(sx + (x + (tx + 0.5f) / taps) * kx - 0.5f, 0, W - 1);
                        int x0 = (int)fx, x1 = Math.Min(x0 + 1, W - 1);
                        float vx = fx - x0;
                        int a = (y0 * W + x0) * 4, bb = (y0 * W + x1) * 4, c = (y1 * W + x0) * 4, d = (y1 * W + x1) * 4;
                        float wa = (1 - vx) * (1 - vy), wb = vx * (1 - vy), wc = (1 - vx) * vy, wd = vx * vy;
                        r += src[a] * wa + src[bb] * wb + src[c] * wc + src[d] * wd;
                        g += src[a + 1] * wa + src[bb + 1] * wb + src[c + 1] * wc + src[d + 1] * wd;
                        b += src[a + 2] * wa + src[bb + 2] * wb + src[c + 2] * wc + src[d + 2] * wd;
                    }
                }
                float n = taps * taps;
                int i = (y * w + x) * 4;
                o[i] = (byte)(r / n + 0.5f); o[i + 1] = (byte)(g / n + 0.5f); o[i + 2] = (byte)(b / n + 0.5f); o[i + 3] = 255;
            }
        });
        return o;
    }

    private static Texture2D Upload(byte[] px, int w, int h, string name)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
        var arr = new Il2CppStructArray<Color32>(w * h);
        Marshal.Copy(px, 0, arr.Pointer + ArrayHeader, px.Length);
        tex.SetPixels32(arr);
        tex.Apply(true, true);
        tex.name = name;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Trilinear;
        tex.anisoLevel = 8;
        tex.hideFlags = HideFlags.HideAndDontSave;
        return tex;
    }

    public static void Release()
    {
        foreach (var t in Textures.Values) if (t != null) UnityEngine.Object.Destroy(t);
        Textures.Clear();
        Sources.Clear();
    }
}
