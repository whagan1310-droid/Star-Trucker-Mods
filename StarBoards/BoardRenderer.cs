using System;
using System.Collections.Generic;
using System.IO;
using Il2Cpp;
using Il2CppStarTruckSaveData;
using UnityEngine;
using UnityEngine.Rendering;
using VentureLocation = Il2Cpp.VentureLocation;

namespace StarBoards;

internal sealed class Board
{
    public string Key;
    public int Index;
    public SectorBillboard Game;
    public VentureLocation Location;
    public float Aspect;
    public GameObject Copy;
    public readonly List<Renderer> CopyParts = new List<Renderer>();
    public Material Shown;
    public Material Original;
    public string JobImage;
    public bool GameHidden;
}

// Keeps every billboard in the current sector showing the right image.
internal static class BoardRenderer
{
    public static readonly List<Board> Boards = new List<Board>();
    public static string SectorId = "", SectorName = "", ZoneName = "";
    public static int ShownCount;

    private static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();
    private static IntPtr _sector;
    private static float _next;

    public static bool InGame
    {
        get
        {
            try { return StarTruck.ready && GalacticMapState.ready && Il2Cpp.GalacticTime.ready && Sector.Instance != null; }
            catch { return false; }
        }
    }

    public static void Tick()
    {
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + 0.5f;
        if (!InGame)
        {
            if (_sector != IntPtr.Zero) Reset();
            return;
        }
        if (!EnsureSector()) return;
        Refresh();
    }

    private static bool EnsureSector()
    {
        var sector = Sector.Instance;
        if (sector == null) return false;
        if (sector.Pointer == _sector) return true;
        var meta = sector.Metadata();
        if (meta == null) meta = GalacticMapState.currentSector;
        if (meta == null || meta.sectorId == null) return false;

        Reset();
        _sector = sector.Pointer;
        ImageLibrary.MakeFolders();
        SectorId = meta.sectorId.name;
        SectorName = ImageLibrary.SectorName(meta);
        var zone = ImageLibrary.ZoneOf(meta);
        ZoneName = zone != null ? ImageLibrary.ZoneName(zone) : "";
        ImageLibrary.Select(meta);

        var locs = sector.VentureLocations;
        for (int i = 0; locs != null && i < locs.Count; i++)
        {
            var loc = locs[i];
            if (loc == null || loc.jobType != VentureJobType.BILLBOARD_PASTE || loc.dynamicFeatures == null) continue;
            for (int j = 0; j < loc.dynamicFeatures.Count; j++)
            {
                var f = loc.dynamicFeatures[j];
                var b = f != null ? f.TryCast<SectorBillboard>() : null;
                if (b == null || b.posterGroupPrefab == null) continue;
                Boards.Add(new Board { Key = loc.id() + "/" + b.id, Game = b, Location = loc, Aspect = MeasureAspect(b.posterGroupPrefab) });
            }
        }
        Boards.Sort((x, y) => string.CompareOrdinal(x.Key, y.Key));
        int longs = 0, shorts = 0;
        foreach (var b in Boards) b.Index = ImageLibrary.IsLong(b.Aspect) ? longs++ : shorts++;
        if (Boards.Count > 0)
            Log.Info($"{SectorName}: {Boards.Count} billboard(s), " + (ImageLibrary.Files.Count > 0 ? $"{ImageLibrary.Files.Count} image(s) from {ImageLibrary.SourceLabel}." : "no custom images."));
        return true;
    }

    private static void Reset()
    {
        foreach (var b in Boards) Release(b);
        Boards.Clear();
        DropMaterials();
        ImageLibrary.Release();
        _sector = IntPtr.Zero;
        SectorId = SectorName = ZoneName = "";
        ShownCount = 0;
    }

    public static void Reload()
    {
        if (_sector == IntPtr.Zero) return;
        var meta = GalacticMapState.GetSectorById(SectorId);
        foreach (var b in Boards) { Release(b); b.JobImage = null; }
        DropMaterials();
        if (meta != null) ImageLibrary.Select(meta);
        Refresh();
    }

    private static void DropMaterials()
    {
        foreach (var m in Materials.Values) if (m != null) UnityEngine.Object.Destroy(m);
        Materials.Clear();
    }

    private static void Release(Board b)
    {
        if (b.Copy != null) UnityEngine.Object.Destroy(b.Copy);
        b.Copy = null;
        b.CopyParts.Clear();
        b.Shown = null;
        SetGameParts(b, b.Original, false);
    }

    public static void Refresh()
    {
        ShownCount = 0;
        bool budget = true;
        foreach (var b in Boards)
        {
            if (b.Game == null) continue;
            var state = b.Game.billboardState;
            bool live = state != null && b.Game.gameObject.activeInHierarchy && b.Game.active;
            bool job = live && JobRunning(b.Game);

            if (job)
            {
                // The game's own poster is in use, so the player can paste it section by section.
                if (b.Copy != null) b.Copy.SetActive(false);
                var mat = MaterialFor(b, JobImage(b), BaseMaterial(b));
                SetGameParts(b, mat ?? b.Original, false);
                if (mat != null) ShownCount++;
                continue;
            }
            b.JobImage = null;

            var rec = BoardStore.Get(b.Key);
            string file = null;
            if (rec != null) file = ImageLibrary.Find(rec.Image) ?? ImageLibrary.Pick(SectorId, b.Index, b.Aspect);
            else if (ModConfig.Mode.Value == BoardMode.Always) file = ImageLibrary.Pick(SectorId, b.Index, b.Aspect);

            Material show = null;
            if (file != null)
            {
                string ck = CacheKey(b, file);
                if (!Materials.ContainsKey(ck))
                {
                    // Build at most one new poster per tick to avoid a long stall.
                    if (!budget && !MenuGui.Visible) continue;
                    budget = false;
                }
                show = MaterialFor(b, file, BaseMaterial(b));
            }

            if (show != null)
            {
                if (b.Copy == null) BuildCopy(b);
                if (b.Shown != show) { foreach (var r in b.CopyParts) r.sharedMaterial = show; b.Shown = show; }
                b.Copy.SetActive(true);
                ShownCount++;
            }
            else if (b.Copy != null) b.Copy.SetActive(false);

            // Outside a job StarBoards decides what this board shows, when it has images for the sector.
            bool own = show != null || (live && ImageLibrary.Files.Count > 0 && state.allSegmentsCompleted);
            SetGameParts(b, b.Original, own);
        }
    }

    private static bool JobRunning(SectorBillboard g)
    {
        try { var q = g.relatedQuest; return q != null && QuestTracker.QuestActive(q); }
        catch { return false; }
    }

    private static string JobImage(Board b)
    {
        if (b.JobImage == null || ImageLibrary.Find(Path.GetFileName(b.JobImage)) == null)
            b.JobImage = ImageLibrary.Pick(SectorId, b.Index, b.Aspect);
        return b.JobImage;
    }

    private static Material BaseMaterial(Board b)
    {
        if (b.Original != null) return b.Original;
        var list = b.Game.availablePosterMaterials;
        if (list == null || list.Count == 0) return null;
        int i = b.Game.posterIdx;
        return list[i >= 0 && i < list.Count ? i : 0];
    }

    private static string CacheKey(Board b, string file) => $"{file}|{b.Aspect:0.00}";

    private static Material MaterialFor(Board b, string file, Material template)
    {
        if (file == null || template == null) return null;
        string key = CacheKey(b, file);
        if (Materials.TryGetValue(key, out var m) && m != null) return m;
        var tex = ImageLibrary.ForBoard(file, b.Aspect);
        if (tex == null) return null;
        m = new Material(template) { name = "StarBoards_" + Path.GetFileNameWithoutExtension(file), hideFlags = HideFlags.HideAndDontSave };
        m.SetTexture("_BaseMap", tex);
        m.SetTextureScale("_BaseMap", Vector2.one);
        m.SetTextureOffset("_BaseMap", Vector2.zero);
        Materials[key] = m;
        return m;
    }

    private static void SetGameParts(Board b, Material mat, bool hide)
    {
        if (b.Game == null) return;
        var state = b.Game.billboardState;
        if (state == null || state.segments == null) { b.GameHidden = false; return; }
        if (mat == null && !hide && !b.GameHidden) return;
        if (mat == null && b.Game.posterIdx >= 0 && b.Game.availablePosterMaterials != null && b.Game.posterIdx < b.Game.availablePosterMaterials.Count)
            mat = b.Game.availablePosterMaterials[b.Game.posterIdx];
        for (int i = 0; i < state.segments.Count; i++)
        {
            var seg = state.segments[i];
            var r = seg != null ? seg.posterMaterialSlot : null;
            if (r == null) continue;
            if (mat != null && r.sharedMaterial != mat) r.sharedMaterial = mat;
            if (hide) r.forceRenderingOff = true;
            else if (b.GameHidden) r.forceRenderingOff = false;
        }
        b.GameHidden = hide;
    }

    private static Board Find(SectorBillboard g)
    {
        if (g == null || !EnsureSector()) return null;
        foreach (var b in Boards) if (b.Game != null && b.Game.Pointer == g.Pointer) return b;
        return null;
    }

    public static Material MaterialForGamePoster(SectorBillboardSegmentState state, Material original)
    {
        var parent = state.transform.parent;
        var b = Find(parent != null ? parent.GetComponent<SectorBillboard>() : null);
        if (b == null) return null;
        b.Original = original;
        b.JobImage = null;
        _next = 0f;
        return MaterialFor(b, JobImage(b), original);
    }

    public static void OnSegmentComplete(SectorBillboard g)
    {
        var state = g.billboardState;
        if (state == null || !state.allSegmentsCompleted) return;
        var b = Find(g);
        if (b == null) return;
        string file = JobImage(b);
        BoardStore.Put(b.Key, file != null ? Path.GetFileName(file) : "", SectorName);
        Log.Info($"Billboard finished in {SectorName}" + (file != null ? ": " + Path.GetFileName(file) : "."));
        _next = 0f;
    }

    // Transform of a prefab child relative to the prefab root.
    private static Matrix4x4 LocalTo(Transform t, Transform root)
    {
        var m = Matrix4x4.identity;
        while (t != null && t != root)
        {
            m = Matrix4x4.TRS(t.localPosition, t.localRotation, t.localScale) * m;
            t = t.parent;
        }
        return m;
    }

    private static float MeasureAspect(SectorBillboardSegmentState prefab)
    {
        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
        for (int i = 0; i < prefab.segments.Count; i++)
        {
            var r = prefab.segments[i]?.posterMaterialSlot;
            var mf = r != null ? r.GetComponent<MeshFilter>() : null;
            if (mf == null || mf.sharedMesh == null) continue;
            var m = LocalTo(r.transform, prefab.transform);
            var bb = mf.sharedMesh.bounds;
            for (int c = 0; c < 4; c++)
            {
                var p = m.MultiplyPoint3x4(new Vector3((c & 1) == 0 ? bb.min.x : bb.max.x, (c & 2) == 0 ? bb.min.y : bb.max.y, bb.center.z));
                minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
            }
        }
        return maxY > minY ? (maxX - minX) / (maxY - minY) : 2f;
    }

    // A display-only copy of the poster sections, with no interaction or markers.
    private static void BuildCopy(Board b)
    {
        var prefab = b.Game.posterGroupPrefab;
        var gt = b.Game.transform;
        var root = new GameObject("StarBoards_Poster");
        // The game can switch its own object off, so attach beside it.
        root.transform.SetParent(gt.parent, false);
        root.transform.localPosition = gt.localPosition;
        root.transform.localRotation = gt.localRotation;
        root.transform.localScale = gt.localScale;
        for (int i = 0; i < prefab.segments.Count; i++)
        {
            var src = prefab.segments[i]?.posterMaterialSlot;
            var mf = src != null ? src.GetComponent<MeshFilter>() : null;
            if (mf == null || mf.sharedMesh == null) continue;
            var m = LocalTo(src.transform, prefab.transform);
            var part = new GameObject("Section" + i) { layer = src.gameObject.layer };
            part.transform.SetParent(root.transform, false);
            part.transform.localPosition = m.GetColumn(3);
            part.transform.localRotation = m.rotation;
            part.transform.localScale = m.lossyScale;
            part.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            var r = part.AddComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = src.receiveShadows;
            r.lightProbeUsage = src.lightProbeUsage;
            r.reflectionProbeUsage = src.reflectionProbeUsage;
            r.renderingLayerMask = src.renderingLayerMask;
            b.CopyParts.Add(r);
        }
        b.Copy = root;
        b.Shown = null;
    }
}
