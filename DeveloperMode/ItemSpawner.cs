using System;
using System.Collections.Generic;
using Il2Cpp;
using Il2CppStarTruckSaveData;
using MelonLoader;
using UnityEngine;

namespace DeveloperMode;

internal sealed class SpawnableItem
{
    public InventoryItemDescription Description;
    public string Id;
    public string DisplayName;
    public bool QuestItem;
    public Sprite Thumbnail;
}

internal static class ItemSpawner
{
    private static readonly List<SpawnableItem> Items = new List<SpawnableItem>();
    private static InventoryCatalogue _catalogue;
    private static string _status = "Open this tab after a save is loaded.";

    public static string Status => _status;
    public static IReadOnlyList<SpawnableItem> CachedItems => Items;

    public static void Reset()
    {
        Items.Clear();
        _catalogue = null;
        _status = "Open this tab after a save is loaded.";
    }

    public static bool Refresh()
    {
        Items.Clear();

        if (!GameAccess.InSave)
        {
            _catalogue = null;
            _status = "Catalogue is not ready. Load a save first.";
            return false;
        }

        try
        {
            var tracker = GrabbableTracker.instance;
            var catalogue = tracker != null ? tracker.catalogue : null;
            if (catalogue == null)
            {
                _catalogue = null;
                _status = "Catalogue is not ready.";
                return false;
            }

            _catalogue = catalogue;
            int count = catalogue.itemCount;
            for (int i = 0; i < count; i++)
            {
                InventoryItemDescription desc = catalogue.GetByIndex(i);
                if (desc == null)
                    continue;

                string id = desc.id ?? "";
                string name = desc.displayName;
                if (string.IsNullOrEmpty(name))
                    name = string.IsNullOrEmpty(id) ? ("Item " + i) : id;

                Items.Add(new SpawnableItem
                {
                    Description = desc,
                    Id = id,
                    DisplayName = name,
                    QuestItem = desc.IsQuestItem(),
                    Thumbnail = ReadThumbnail(desc)
                });
            }

            Items.Sort(CompareItems);
            int thumbnailCount = 0;
            for (int i = 0; i < Items.Count; i++)
            {
                if (Items[i].Thumbnail != null)
                    thumbnailCount++;
            }

            _status = Items.Count + " items loaded. Click an item to spawn it in the truck / airlock.";
            MelonLogger.Msg("Item catalogue: " + Items.Count + " items, " + thumbnailCount + " thumbnails.");
            return Items.Count > 0;
        }
        catch (Exception ex)
        {
            _catalogue = null;
            _status = "Catalogue is not ready.";
            MelonLogger.Warning("Item catalogue refresh failed: " + ex.Message);
            return false;
        }
    }

    public static bool EnsureLoaded()
    {
        try
        {
            var tracker = GrabbableTracker.instance;
            var catalogue = tracker != null ? tracker.catalogue : null;
            if (catalogue == null || _catalogue == null || Items.Count == 0)
                return Refresh();

            return true;
        }
        catch
        {
            return Refresh();
        }
    }

    public static bool Matches(SpawnableItem item, string search)
    {
        if (item == null)
            return false;
        if (string.IsNullOrWhiteSpace(search))
            return true;

        string needle = search.Trim();
        return Contains(item.DisplayName, needle) || Contains(item.Id, needle);
    }

    public static bool Spawn(SpawnableItem item)
    {
        if (!GameAccess.InSave)
        {
            _status = "Load a save before spawning items.";
            return false;
        }

        if (item == null || item.Description == null)
        {
            _status = "That item is not available.";
            return false;
        }

        try
        {
            ShopSpawner spawner = ShopSpawner.Get();
            if (spawner == null)
                spawner = ShopSpawner.instance;
            if (spawner == null)
                spawner = GameAccess.Find<ShopSpawner>();
            if (spawner == null)
            {
                _status = "ShopSpawner is missing, so the item cannot be placed in the truck / airlock.";
                MelonLogger.Warning("Item spawn failed: ShopSpawner missing.");
                return false;
            }

            spawner.Spawn(item.Description, SpawnReasonCode.PURCHASE);
            _status = "Spawned " + item.DisplayName + " in the truck / airlock.";
            MelonLogger.Msg("Spawned item '" + item.Id + "' (" + item.DisplayName + ").");
            return true;
        }
        catch (Exception ex)
        {
            _status = "Spawn failed.";
            MelonLogger.Warning("Item spawn failed: " + ex.Message);
            return false;
        }
    }

    private static Sprite ReadThumbnail(InventoryItemDescription desc)
    {
        if (desc == null)
            return null;

        try
        {
            Sprite sprite = desc.inventoryThumbnail;
            if (sprite != null)
                return sprite;
            return desc.inventoryThumbnailOpen;
        }
        catch (Exception ex)
        {
            MelonLogger.Warning("Item thumbnail read failed: " + ex.Message);
            return null;
        }
    }

    private static int CompareItems(SpawnableItem a, SpawnableItem b)
    {
        int name = string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
        if (name != 0)
            return name;
        return string.Compare(a.Id, b.Id, StringComparison.OrdinalIgnoreCase);
    }

    private static bool Contains(string value, string needle)
    {
        return !string.IsNullOrEmpty(value) &&
               value.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
