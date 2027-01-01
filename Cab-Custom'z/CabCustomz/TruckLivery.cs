using System;
using System.Collections.Generic;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace CabCustomz;

internal static class TruckLivery
{
    private static readonly Dictionary<string, Texture2D> Textures = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, Sprite> Thumbnails = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);

    private static MelonPreferences_Category _category;
    private static MelonPreferences_Entry<string> _equippedIdEntry;
    private static string _previewId;
    private static bool _previewingOther;
    private static bool _needApply;
    private static float _nextApplyTime;
    private static int _applyAttempts;
    private static bool _loggedApply;
    private static bool _applied;
    private static string _appliedId;
    private static CustomizationState _cachedState;
    private static float _nextSaveSyncTime;

    public static string CarrierId => FolderManifest.LiveryCarrierId;

    public static string EquippedId
    {
        get => _equippedIdEntry != null ? _equippedIdEntry.Value : "";
        private set
        {
            if (_equippedIdEntry == null)
                return;
            string next = value ?? "";
            if (string.Equals(_equippedIdEntry.Value, next, StringComparison.OrdinalIgnoreCase))
                return;
            _equippedIdEntry.Value = next;
            _category.SaveToFile(false);
        }
    }

    public static bool Equipped => !string.IsNullOrEmpty(EquippedId);

    public static void Init()
    {
        FolderManifest.Load();
        _category = MelonPreferences.CreateCategory("CabCustomz", "Cab Custom'z");
        _category.SetFilePath("UserData/CabCustomz.cfg");
        _equippedIdEntry = _category.CreateEntry(
            "EquippedLiveryId",
            "",
            "Equipped Cab Custom'z truck livery",
            "Custom truck livery id currently equipped, or empty for a vanilla livery.");
        InjectStrings();
    }

    public static void Tick()
    {
        LoadAssets();
        SyncEquippedFromSave();
        if (!_needApply || !ShouldApplyNow() || !TheCapnStrip.InSavePublic())
            return;
        if (Time.unscaledTime < _nextApplyTime)
            return;
        ApplyToTruck();
    }

    public static void InvalidateApply()
    {
        _applied = false;
        _appliedId = null;
        _loggedApply = false;
    }

    public static void RequestApply()
    {
        if (_applied && ShouldApplyNow() &&
            string.Equals(_appliedId, ActiveId(), StringComparison.OrdinalIgnoreCase))
        {
            _needApply = false;
            return;
        }

        _needApply = true;
        _applyAttempts = 0;
        _nextApplyTime = 0f;
    }

    public static bool IsCustomId(string itemId)
    {
        return FindDef(itemId) != null;
    }

    public static bool ShouldKeepSavedId(string itemId)
    {
        return IsCustomId(itemId);
    }

    public static void EnsureListItem(CustomizationListScreenLogic logic)
    {
        if (logic == null || logic.m_listType != UICustomizationListType.Livery)
            return;
        if (FolderManifest.Liveries.Count == 0)
            return;
        if (!LoadAssets())
            return;

        InjectStrings();
        var items = logic.m_items ?? logic.Items;
        if (items == null)
            return;

        for (int i = 0; i < FolderManifest.Liveries.Count; i++)
        {
            var def = FolderManifest.Liveries[i];
            UICustomizationItem existing = FindItem(items, def.Id);
            if (existing == null)
            {
                existing = CreateItem(def, items.Count);
                items.Add(existing);
                MelonLogger.Msg("Added " + def.DisplayName + " to the truck livery list.");
            }
            RefreshItemFlags(existing, def);
        }

        UnlockOnState(logic);
    }

    public static void RefreshListFlags(CustomizationListScreenLogic logic)
    {
        if (logic == null || logic.m_listType != UICustomizationListType.Livery)
            return;

        var items = logic.m_items ?? logic.Items;
        if (items == null)
            return;

        string equippedId = EquippedId;
        string savedId = CurrentLivery(logic);
        if (IsCustomId(savedId))
            equippedId = savedId;

        for (int i = 0; i < items.Count; i++)
        {
            var item = items[i];
            if (item == null)
                continue;
            var def = FindDef(item.id);
            if (def != null)
            {
                RefreshItemFlags(item, def);
                item.isEquipped = string.Equals(def.Id, equippedId, StringComparison.OrdinalIgnoreCase);
            }
            else if (!string.IsNullOrEmpty(equippedId))
            {
                item.isEquipped = false;
            }
        }
    }

    public static void OnShowPrefix(CustomizationListScreenLogic logic, ref string itemId)
    {
        if (logic == null || logic.m_listType != UICustomizationListType.Livery)
            return;

        if (IsCustomId(itemId))
        {
            if (!string.Equals(_previewId, itemId, StringComparison.OrdinalIgnoreCase))
                InvalidateApply();
            _previewId = itemId;
            _previewingOther = false;
            itemId = CarrierId;
            RequestApply();
            return;
        }

        _previewId = null;
        _previewingOther = true;
        InvalidateApply();
    }

    public static void OnEquipPrefix(CustomizationListScreenLogic logic, ref string itemId)
    {
        if (logic == null || logic.m_listType != UICustomizationListType.Livery)
            return;

        if (IsCustomId(itemId))
        {
            if (!string.Equals(EquippedId, itemId, StringComparison.OrdinalIgnoreCase))
                InvalidateApply();
            EquippedId = itemId;
            _previewId = itemId;
            _previewingOther = false;
            itemId = CarrierId;
            RequestApply();
            MelonLogger.Msg("Equipping " + DisplayNameFor(EquippedId) + " truck livery.");
            return;
        }

        EquippedId = "";
        _previewId = null;
        _previewingOther = true;
        InvalidateApply();
    }

    public static void OnEquipPostfix(CustomizationListScreenLogic logic)
    {
        if (!Equipped || logic == null)
            return;

        try
        {
            WriteEquippedId(logic.m_truckCustomizationState, EquippedId);
            WriteEquippedId(logic.GameplayTruckCustomizationState, EquippedId);
        }
        catch (Exception ex)
        {
            MelonLogger.Warning("Could not write " + DisplayNameFor(EquippedId) + " into livery state: " + ex.Message);
        }

        RequestApply();
    }

    public static void RewriteLoadId(ref string liveryId)
    {
        if (!IsCustomId(liveryId))
            return;
        if (!string.Equals(EquippedId, liveryId, StringComparison.OrdinalIgnoreCase) &&
            string.IsNullOrEmpty(_previewId))
            EquippedId = liveryId;
        liveryId = CarrierId;
        RequestApply();
    }

    public static void ApplyInfoPanel(CustomizationItemInfoPanel panel, UICustomizationItem item)
    {
        if (panel == null || item == null)
            return;
        var def = FindDef(item.id);
        if (def == null)
            return;
        try
        {
            if (panel.m_itemName != null)
                panel.m_itemName.text = def.DisplayName;
            if (panel.m_itemDescription != null)
                panel.m_itemDescription.text = def.Description;
        }
        catch
        {
        }
    }

    public static bool TryGetDisplayText(string stringId, out string text)
    {
        for (int i = 0; i < FolderManifest.Liveries.Count; i++)
        {
            var def = FolderManifest.Liveries[i];
            if (stringId == def.NameKey)
            {
                text = def.DisplayName;
                return true;
            }
            if (stringId == def.DescKey)
            {
                text = def.Description;
                return true;
            }
        }

        text = null;
        return false;
    }

    public static void InjectStrings()
    {
        try
        {
            var table = StringTable.stringTable;
            if (table == null)
                return;
            for (int i = 0; i < FolderManifest.Liveries.Count; i++)
            {
                table[FolderManifest.Liveries[i].NameKey] = FolderManifest.Liveries[i].DisplayName;
                table[FolderManifest.Liveries[i].DescKey] = FolderManifest.Liveries[i].Description;
            }
        }
        catch
        {
        }
    }

    public static void OnRevert()
    {
        _previewId = null;
        _previewingOther = false;
        if (Equipped)
        {
            InvalidateApply();
            RequestApply();
        }
    }

    private static bool LoadAssets()
    {
        FolderManifest.Load();
        if (FolderManifest.Liveries.Count == 0)
            return true;

        try
        {
            for (int i = 0; i < FolderManifest.Liveries.Count; i++)
            {
                var def = FolderManifest.Liveries[i];
                if (!Textures.ContainsKey(def.Id))
                {
                    Texture2D tex = TheCapnAssets.LoadTexture(def.Texture, PathFile(def.Texture));
                    if (tex == null)
                        return false;
                    TheCapnAssets.Prepare(tex);
                    Textures[def.Id] = tex;
                }
                if (!Thumbnails.ContainsKey(def.Id))
                {
                    Texture2D thumb = TheCapnAssets.LoadTexture(def.Thumbnail, PathFile(def.Thumbnail));
                    if (thumb == null)
                        return false;
                    TheCapnAssets.Prepare(thumb);
                    Thumbnails[def.Id] = TheCapnAssets.MakeSprite(thumb);
                }
            }
            return true;
        }
        catch (Exception ex)
        {
            MelonLogger.Error("Failed to load Cab Custom'z liveries: " + ex);
            return false;
        }
    }

    private static string PathFile(string path)
    {
        return string.IsNullOrEmpty(path) ? path : System.IO.Path.GetFileName(path);
    }

    private static void WriteEquippedId(CustomizationState state, string itemId)
    {
        if (state == null)
            return;
        state.EquipLivery(itemId);
        if (state.CurrentCustomizationState != null)
            state.CurrentCustomizationState.equippedLivery = itemId;
    }

    private static UICustomizationItem CreateItem(LiveryManifestEntry def, int index)
    {
        var item = new UICustomizationItem();
        item.id = def.Id;
        item.isUnlocked = true;
        item.isNewlyUnlocked = false;
        item.isEquipped = string.Equals(EquippedId, def.Id, StringComparison.OrdinalIgnoreCase);
        item.manifestIdx = index;
        item.nameStringId = def.NameKey;
        item.descriptionStringId = def.DescKey;
        item.thumbnail = Thumbnails.ContainsKey(def.Id) ? Thumbnails[def.Id] : null;
        item.unlockCriteria = null;
        item.manifestEntry = CreateManifestEntry(def);
        return item;
    }

    private static Il2CppSystem.Object CreateManifestEntry(LiveryManifestEntry def)
    {
        try
        {
            var entry = new LiveryManifest.LiveryAsset();
            entry.m_liveryId = def.Id;
            entry.m_nameStringId = def.NameKey;
            entry.m_descriptionStringId = def.DescKey;
            entry.m_thumbnailImage = Thumbnails.ContainsKey(def.Id) ? Thumbnails[def.Id] : null;
            entry.m_liveryType = LiveryDef.Type.Truck;
            entry.m_validForPlayer = true;
            entry.m_validForNPC = false;
            entry.m_sortOrder = def.SortOrder;
            entry.m_isWorkInProgress = false;
            entry.m_liveryAssetName = CarrierId;
            return entry;
        }
        catch (Exception ex)
        {
            MelonLogger.Warning("Livery manifest entry fallback: " + ex.Message);
            return null;
        }
    }

    private static UICustomizationItem FindItem(Il2CppSystem.Collections.Generic.List<UICustomizationItem> items, string itemId)
    {
        for (int i = 0; i < items.Count; i++)
        {
            var item = items[i];
            if (item != null && string.Equals(item.id, itemId, StringComparison.OrdinalIgnoreCase))
                return item;
        }
        return null;
    }

    private static LiveryManifestEntry FindDef(string itemId)
    {
        if (string.IsNullOrEmpty(itemId))
            return null;
        for (int i = 0; i < FolderManifest.Liveries.Count; i++)
        {
            if (string.Equals(FolderManifest.Liveries[i].Id, itemId, StringComparison.OrdinalIgnoreCase))
                return FolderManifest.Liveries[i];
        }
        return null;
    }

    private static string DisplayNameFor(string itemId)
    {
        var def = FindDef(itemId);
        return def != null ? def.DisplayName : itemId;
    }

    private static void RefreshItemFlags(UICustomizationItem item, LiveryManifestEntry def)
    {
        item.isUnlocked = true;
        item.isNewlyUnlocked = false;
        item.nameStringId = def.NameKey;
        item.descriptionStringId = def.DescKey;
        if (Thumbnails.ContainsKey(def.Id))
            item.thumbnail = Thumbnails[def.Id];
        item.isEquipped = string.Equals(EquippedId, def.Id, StringComparison.OrdinalIgnoreCase);
    }

    private static void UnlockOnState(CustomizationListScreenLogic logic)
    {
        try
        {
            for (int i = 0; i < FolderManifest.Liveries.Count; i++)
            {
                logic.m_truckCustomizationState?.SetLiveryUnlocked(FolderManifest.Liveries[i].Id, false);
                logic.GameplayTruckCustomizationState?.SetLiveryUnlocked(FolderManifest.Liveries[i].Id, false);
            }
        }
        catch
        {
        }
    }

    private static string CurrentLivery(CustomizationListScreenLogic logic)
    {
        try
        {
            var state = logic.GameplayTruckCustomizationState ?? logic.m_truckCustomizationState;
            return state?.CurrentCustomizationState?.equippedLivery;
        }
        catch
        {
            return null;
        }
    }

    private static void SyncEquippedFromSave()
    {
        if (!TheCapnStrip.InSavePublic())
            return;
        if (Time.unscaledTime < _nextSaveSyncTime)
            return;
        _nextSaveSyncTime = Time.unscaledTime + 1f;

        try
        {
            if (_cachedState == null)
                _cachedState = UnityEngine.Object.FindObjectOfType<CustomizationState>();
            string id = _cachedState?.CurrentCustomizationState?.equippedLivery;
            if (IsCustomId(id) && !string.Equals(EquippedId, id, StringComparison.OrdinalIgnoreCase))
            {
                EquippedId = id;
                InvalidateApply();
                RequestApply();
            }
        }
        catch
        {
            _cachedState = null;
        }
    }

    private static string ActiveId()
    {
        if (!string.IsNullOrEmpty(_previewId))
            return _previewId;
        return EquippedId;
    }

    private static bool ShouldApplyNow()
    {
        if (_previewingOther)
            return false;
        return !string.IsNullOrEmpty(_previewId) || Equipped;
    }

    private static void ApplyToTruck()
    {
        if (!LoadAssets())
            return;

        var def = FindDef(ActiveId());
        Texture2D texture = null;
        if (def != null)
            Textures.TryGetValue(def.Id, out texture);
        if (def == null || texture == null)
            return;

        int applied = 0;
        try
        {
            var appliers = UnityEngine.Object.FindObjectsOfType<LiveryAndDamageApplierTruckExterior>(true);
            if (appliers == null)
                return;

            for (int i = 0; i < appliers.Length; i++)
            {
                var applier = appliers[i];
                if (applier == null)
                    continue;
                applied += ApplyToApplier(applier, texture, def.IsSDF);
            }
        }
        catch (Exception ex)
        {
            MelonLogger.Warning("Truck livery apply failed: " + ex.Message);
            return;
        }

        if (applied > 0)
        {
            _needApply = false;
            _applyAttempts = 0;
            _applied = true;
            _appliedId = ActiveId();
            if (!_loggedApply)
            {
                MelonLogger.Msg("Applied " + DisplayNameFor(_appliedId) + " texture to " + applied + " truck livery material(s).");
                _loggedApply = true;
            }
            return;
        }

        _applyAttempts++;
        if (_applyAttempts >= 12)
        {
            _needApply = false;
            MelonLogger.Warning(DisplayNameFor(ActiveId()) + " truck livery renderer was not ready after equip.");
            return;
        }

        _nextApplyTime = Time.unscaledTime + 0.25f;
    }

    private static int ApplyToApplier(LiveryAndDamageApplierTruckExterior applier, Texture2D texture, bool isSDF)
    {
        int changed = 0;
        var renderers = applier.AllRenderers;
        if (renderers == null)
            return 0;

        for (int i = 0; i < renderers.Length; i++)
        {
            var renderer = renderers[i];
            if (renderer == null)
                continue;
            var materials = renderer.materials;
            if (materials == null)
                continue;

            bool dirty = false;
            for (int m = 0; m < materials.Length; m++)
            {
                var material = materials[m];
                if (material == null || !material.HasProperty("_DecalBaseMap"))
                    continue;

                material.SetTexture("_DecalBaseMap", texture);
                if (material.HasProperty("_DecalSDF"))
                    material.SetFloat("_DecalSDF", isSDF ? 1f : 0f);
                if (isSDF)
                {
                    material.EnableKeyword("_DECAL_SDF");
                    material.DisableKeyword("_DECAL_ALBEDOMAP");
                }
                else
                {
                    material.DisableKeyword("_DECAL_SDF");
                    material.EnableKeyword("_DECAL_ALBEDOMAP");
                }
                dirty = true;
                changed++;
            }

            if (dirty)
                renderer.materials = materials;
        }

        return changed;
    }
}
