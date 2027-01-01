using System;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace CabCustomz;

internal sealed class CapnStripDef
{
    public string ItemId;
    public string NameKey;
    public string DescKey;
    public string DisplayName;
    public string DisplayDesc;
    public int SortOrder;
}

internal static class TheCapnStrip
{
    public const string ItemId = "THE_CAPN";
    public const string MyCapnItemId = "THE_CAPN_MY_CAPN";
    public const string G3GItemId = "G_3_G";
    public const string CarrierId = "Windscreen_Decal_05";
    public const string NameKey = "CABCUZ_THE_CAPN";
    public const string DescKey = "CABCUZ_THE_CAPN_DESC";
    public const string MyCapnNameKey = "CABCUZ_THE_CAPN_MY_CAPN";
    public const string MyCapnDescKey = "CABCUZ_THE_CAPN_MY_CAPN_DESC";
    public const string DisplayName = "THE CAPN";
    public const string DisplayDesc = "Cab Custom'z windscreen strip with the Capn skull and wordmark.";
    public const string MyCapnDisplayName = "THE-CAPN-MY-CAPN";
    public const string MyCapnDisplayDesc = "Cab Custom'z windscreen strip with the Capn skull, wordmark, and capn4 icon in the center.";
    public const string G3GNameKey = "CABCUZ_G_3_G";
    public const string G3GDescKey = "CABCUZ_G_3_G_DESC";
    public const string G3GDisplayName = "G-3-G";
    public const string G3GDisplayDesc = "Cab Custom'z windscreen strip with G-3-G art in the center and Monster & Monster plus Gam3rGoon on the side windows.";

    private static CapnStripDef[] Strips = new CapnStripDef[0];

    private static MelonPreferences_Category _category;
    private static MelonPreferences_Entry<bool> _equippedEntry;
    private static MelonPreferences_Entry<string> _equippedIdEntry;
    private static string _previewId;
    private static bool _previewingOther;
    private static bool _needApply;
    private static float _nextApplyTime;
    private static float _nextSaveSyncTime;
    private static int _applyAttempts;
    private static bool _loggedApply;
    private static Material _capnMaterial;
    private static CustomizationState _cachedState;
    private static bool _stripApplied;
    private static string _appliedId;

    public static bool Equipped => !string.IsNullOrEmpty(EquippedId);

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
            if (_equippedEntry != null)
                _equippedEntry.Value = IsCapnId(next);
            _category.SaveToFile(false);
        }
    }

    public static void Init()
    {
        MigrateOldConfig();
        _category = MelonPreferences.CreateCategory("CabCustomz", "Cab Custom'z");
        _category.SetFilePath("UserData/CabCustomz.cfg");
        _equippedEntry = _category.CreateEntry(
            "EquippedTheCapn",
            false,
            "Equipped THE CAPN",
            "True when a Cab Custom'z Star Strip is equipped on the current truck.");
        _equippedIdEntry = _category.CreateEntry(
            "EquippedStripId",
            "",
            "Equipped Cab Custom'z Star Strip",
            "Custom Star Strip id currently equipped, or empty for a vanilla strip.");
        if (string.IsNullOrEmpty(_equippedIdEntry.Value) && _equippedEntry.Value)
            _equippedIdEntry.Value = ItemId;
        ReloadManifest();
        InjectStrings();
    }

    public static void ReloadManifest()
    {
        FolderManifest.Load();
        var list = new CapnStripDef[FolderManifest.Strips.Count];
        for (int i = 0; i < FolderManifest.Strips.Count; i++)
        {
            var src = FolderManifest.Strips[i];
            list[i] = new CapnStripDef
            {
                ItemId = src.Id,
                NameKey = src.NameKey,
                DescKey = src.DescKey,
                DisplayName = src.DisplayName,
                DisplayDesc = src.Description,
                SortOrder = src.SortOrder
            };
        }
        Strips = list;
    }

    private static void MigrateOldConfig()
    {
        try
        {
            string userData = MelonLoader.Utils.MelonEnvironment.UserDataDirectory;
            string newPath = System.IO.Path.Combine(userData, "CabCustomz.cfg");
            string oldPath = System.IO.Path.Combine(userData, "CabCuztumz.cfg");
            if (System.IO.File.Exists(newPath) || !System.IO.File.Exists(oldPath))
                return;

            string text = System.IO.File.ReadAllText(oldPath);
            text = text.Replace("[CabCuztumz]", "[CabCustomz]");
            text = text.Replace("Cab Cuztum'z", "Cab Custom'z");
            System.IO.File.WriteAllText(newPath, text);
            MelonLogger.Msg("Migrated UserData/CabCuztumz.cfg to UserData/CabCustomz.cfg.");
        }
        catch (Exception ex)
        {
            MelonLogger.Warning("Could not migrate old Cab Cuztum'z config: " + ex.Message);
        }
    }

    public static void Tick()
    {
        if (!TheCapnAssets.Ready)
            TheCapnAssets.Load();

        SyncEquippedFromSave();
        if (!_needApply || !ShouldApplyNow() || !InSave())
            return;
        if (Time.unscaledTime < _nextApplyTime)
            return;

        ApplyToLoadedStrips();
    }

    public static void InvalidateApply()
    {
        _stripApplied = false;
        _appliedId = null;
        _loggedApply = false;
    }

    public static void RequestApply()
    {
        if (_stripApplied && ShouldApplyNow() &&
            string.Equals(_appliedId, ActiveId(), StringComparison.OrdinalIgnoreCase))
        {
            _needApply = false;
            return;
        }

        _needApply = true;
        _applyAttempts = 0;
        _nextApplyTime = 0f;
    }

    public static void EnsureListItem(CustomizationListScreenLogic logic)
    {
        if (logic == null || logic.m_listType != UICustomizationListType.WindscreenDecal)
            return;
        if (!TheCapnAssets.Load())
            return;

        InjectStrings();
        var items = logic.m_items ?? logic.Items;
        if (items == null)
            return;

        for (int s = 0; s < Strips.Length; s++)
        {
            var def = Strips[s];
            UICustomizationItem existing = FindItem(items, def.ItemId);
            if (existing == null)
            {
                existing = CreateItem(def, items.Count);
                items.Add(existing);
                MelonLogger.Msg("Added " + def.DisplayName + " to the Star Strips list.");
            }

            RefreshItemFlags(existing, def);
        }

        UnlockOnState(logic);
    }

    public static void RefreshListFlags(CustomizationListScreenLogic logic)
    {
        if (logic == null || logic.m_listType != UICustomizationListType.WindscreenDecal)
            return;

        var items = logic.m_items ?? logic.Items;
        if (items == null)
            return;

        string equippedId = EquippedId;
        string savedId = CurrentWindowDecal(logic);
        if (IsCapnId(savedId))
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
                item.isEquipped = string.Equals(def.ItemId, equippedId, StringComparison.OrdinalIgnoreCase);
            }
            else if (!string.IsNullOrEmpty(equippedId))
            {
                item.isEquipped = false;
            }
        }
    }

    public static void OnShowPrefix(CustomizationListScreenLogic logic, ref string itemId)
    {
        if (logic == null || logic.m_listType != UICustomizationListType.WindscreenDecal)
            return;

        if (IsCapnId(itemId))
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
        if (logic == null || logic.m_listType != UICustomizationListType.WindscreenDecal)
            return;

        if (IsCapnId(itemId))
        {
            if (!string.Equals(EquippedId, itemId, StringComparison.OrdinalIgnoreCase))
                InvalidateApply();
            EquippedId = itemId;
            _previewId = itemId;
            _previewingOther = false;
            itemId = CarrierId;
            RequestApply();
            MelonLogger.Msg("Equipping " + DisplayNameFor(EquippedId) + " Star Strip.");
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
            MelonLogger.Warning("Could not write " + DisplayNameFor(EquippedId) + " into customization state: " + ex.Message);
        }

        RequestApply();
    }

    public static void RewriteLoadId(ref string customizationId)
    {
        if (!IsCapnId(customizationId))
            return;
        if (!string.Equals(EquippedId, customizationId, StringComparison.OrdinalIgnoreCase) &&
            string.IsNullOrEmpty(_previewId))
            EquippedId = customizationId;
        customizationId = CarrierId;
        RequestApply();
    }

    public static bool ShouldKeepSavedId(string itemId)
    {
        return IsCapnId(itemId);
    }

    public static bool IsCapnId(string itemId)
    {
        return FindDef(itemId) != null;
    }

    public static bool IsMyCapnId(string itemId)
    {
        return string.Equals(itemId, MyCapnItemId, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsG3GId(string itemId)
    {
        return string.Equals(itemId, G3GItemId, StringComparison.OrdinalIgnoreCase);
    }

    public static bool WantsCapnTexture => ShouldApplyNow();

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
                panel.m_itemDescription.text = def.DisplayDesc;
        }
        catch
        {
        }
    }

    public static bool TryGetDisplayText(string stringId, out string text)
    {
        for (int i = 0; i < Strips.Length; i++)
        {
            if (stringId == Strips[i].NameKey)
            {
                text = Strips[i].DisplayName;
                return true;
            }
            if (stringId == Strips[i].DescKey)
            {
                text = Strips[i].DisplayDesc;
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
            for (int i = 0; i < Strips.Length; i++)
            {
                table[Strips[i].NameKey] = Strips[i].DisplayName;
                table[Strips[i].DescKey] = Strips[i].DisplayDesc;
            }
        }
        catch
        {
        }
    }

    private static void WriteEquippedId(CustomizationState state, string itemId)
    {
        if (state == null)
            return;
        state.EquipWindowDecal(itemId);
        if (state.CurrentCustomizationState != null)
            state.CurrentCustomizationState.equippedWindowDecal = itemId;
    }

    private static UICustomizationItem CreateItem(CapnStripDef def, int index)
    {
        var item = new UICustomizationItem();
        item.id = def.ItemId;
        item.isUnlocked = true;
        item.isNewlyUnlocked = false;
        item.isEquipped = string.Equals(EquippedId, def.ItemId, StringComparison.OrdinalIgnoreCase);
        item.manifestIdx = index;
        item.nameStringId = def.NameKey;
        item.descriptionStringId = def.DescKey;
        item.thumbnail = TheCapnAssets.ThumbnailFor(def.ItemId);
        item.unlockCriteria = null;
        item.manifestEntry = CreateManifestEntry(def);
        return item;
    }

    private static Il2CppSystem.Object CreateManifestEntry(CapnStripDef def)
    {
        try
        {
            var entry = new CustomizationManifest.CustomizationAsset();
            entry.m_customizationId = def.ItemId;
            entry.m_nameStringId = def.NameKey;
            entry.m_descriptionStringId = def.DescKey;
            entry.m_thumbnailImage = TheCapnAssets.ThumbnailFor(def.ItemId);
            entry.m_customizationType = CustomizationDef.Type.WindscreenDecal;
            entry.m_sortOrder = def.SortOrder;
            entry.m_isDefault = false;
            entry.m_isWorkInProgress = false;
            entry.m_customizationAssetName = "CustomizationDef_WindscreenDecal_05";
            return entry;
        }
        catch (Exception ex)
        {
            MelonLogger.Warning("Manifest entry fallback: " + ex.Message);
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

    private static CapnStripDef FindDef(string itemId)
    {
        if (string.IsNullOrEmpty(itemId))
            return null;
        for (int i = 0; i < Strips.Length; i++)
        {
            if (string.Equals(Strips[i].ItemId, itemId, StringComparison.OrdinalIgnoreCase))
                return Strips[i];
        }
        return null;
    }

    private static string DisplayNameFor(string itemId)
    {
        var def = FindDef(itemId);
        return def != null ? def.DisplayName : itemId;
    }

    private static void RefreshItemFlags(UICustomizationItem item, CapnStripDef def)
    {
        item.isUnlocked = true;
        item.isNewlyUnlocked = false;
        item.nameStringId = def.NameKey;
        item.descriptionStringId = def.DescKey;
        item.thumbnail = TheCapnAssets.ThumbnailFor(def.ItemId);
        item.isEquipped = string.Equals(EquippedId, def.ItemId, StringComparison.OrdinalIgnoreCase);
    }

    private static void UnlockOnState(CustomizationListScreenLogic logic)
    {
        try
        {
            for (int i = 0; i < Strips.Length; i++)
            {
                logic.m_truckCustomizationState?.SetCustomizationUnlocked(Strips[i].ItemId, false);
                logic.GameplayTruckCustomizationState?.SetCustomizationUnlocked(Strips[i].ItemId, false);
            }
        }
        catch
        {
        }
    }

    private static string CurrentWindowDecal(CustomizationListScreenLogic logic)
    {
        try
        {
            var state = logic.GameplayTruckCustomizationState ?? logic.m_truckCustomizationState;
            return state?.CurrentCustomizationState?.equippedWindowDecal;
        }
        catch
        {
            return null;
        }
    }

    private static void SyncEquippedFromSave()
    {
        if (!InSave())
            return;
        if (Time.unscaledTime < _nextSaveSyncTime)
            return;
        _nextSaveSyncTime = Time.unscaledTime + 1f;

        try
        {
            if (_cachedState == null)
                _cachedState = UnityEngine.Object.FindObjectOfType<CustomizationState>();
            string id = _cachedState?.CurrentCustomizationState?.equippedWindowDecal;
            if (IsCapnId(id) && !string.Equals(EquippedId, id, StringComparison.OrdinalIgnoreCase))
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

    public static bool InSavePublic()
    {
        return InSave();
    }

    private static bool InSave()
    {
        try
        {
            if (!StarTruck.ready || !PlayerProperties.ready || !GameSettings.ready || GameSettings.ActiveConfig == null)
                return false;
            var save = SaveState.instance;
            return save == null || save.saveSlotIdx != SaveState.SLOT_ID_UNSET;
        }
        catch
        {
            return false;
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

    private static void ApplyToLoadedStrips()
    {
        if (!TheCapnAssets.Load())
            return;

        int applied = 0;
        int alreadyApplied = 0;
        try
        {
            var renderers = UnityEngine.Object.FindObjectsOfType<Renderer>(true);
            if (renderers == null)
                return;

            for (int i = 0; i < renderers.Length; i++)
            {
                var renderer = renderers[i];
                if (renderer == null || !LooksLikeStrip(renderer))
                    continue;
                int result = ApplyToRenderer(renderer);
                if (result > 0)
                    applied++;
                else if (result < 0)
                    alreadyApplied++;
            }
        }
        catch (Exception ex)
        {
            MelonLogger.Warning("Strip apply failed: " + ex.Message);
            return;
        }

        if (applied > 0 || alreadyApplied > 0)
        {
            _needApply = false;
            _applyAttempts = 0;
            _stripApplied = true;
            _appliedId = ActiveId();
            if (applied > 0 && !_loggedApply)
            {
                MelonLogger.Msg("Applied " + DisplayNameFor(_appliedId) + " texture to " + applied + " windscreen strip renderer(s).");
                _loggedApply = true;
            }
            return;
        }

        _applyAttempts++;
        if (_applyAttempts >= 12)
        {
            _needApply = false;
            MelonLogger.Warning(DisplayNameFor(ActiveId()) + " strip renderer was not ready after equip.");
            return;
        }

        _nextApplyTime = Time.unscaledTime + 0.25f;
    }

    private static bool LooksLikeStrip(Renderer renderer)
    {
        try
        {
            string objectName = renderer.gameObject != null ? renderer.gameObject.name : "";
            if (!string.IsNullOrEmpty(objectName) &&
                objectName.IndexOf("Windows_Strip", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

            var materials = renderer.sharedMaterials;
            if (materials == null)
                return false;
            for (int i = 0; i < materials.Length; i++)
            {
                var material = materials[i];
                if (material != null && IsStripMaterial(material, objectName))
                    return true;
            }
        }
        catch
        {
        }
        return false;
    }

    private static int ApplyToRenderer(Renderer renderer)
    {
        string objectName = renderer.gameObject != null ? renderer.gameObject.name : "";
        var materials = renderer.materials;
        if (materials == null)
            return 0;

        bool changed = false;
        bool alreadyApplied = false;
        for (int i = 0; i < materials.Length; i++)
        {
            var material = materials[i];
            if (material == null)
                continue;
            if (!IsStripMaterial(material, objectName))
                continue;
            if (IsCapnMaterial(material))
            {
                alreadyApplied = true;
                continue;
            }

            var capn = GetCapnMaterial(material);
            if (capn == null)
                continue;
            materials[i] = capn;
            changed = true;
        }

        if (changed)
        {
            renderer.materials = materials;
            return 1;
        }

        return alreadyApplied ? -1 : 0;
    }

    private static bool IsCapnMaterial(Material material)
    {
        string matName = material.name ?? "";
        if (matName.IndexOf("THE_CAPN", StringComparison.OrdinalIgnoreCase) < 0 &&
            matName.IndexOf("CABCUZ", StringComparison.OrdinalIgnoreCase) < 0)
            return false;
        var atlas = TheCapnAssets.AtlasFor(ActiveId());
        if (!material.HasProperty("_DecalBaseMap") || atlas == null)
            return false;
        var tex = material.GetTexture("_DecalBaseMap");
        return tex != null && tex.Pointer == atlas.Pointer;
    }

    private static bool IsStripMaterial(Material material, string objectName)
    {
        string matName = material.name ?? "";
        if (matName.IndexOf("WindscreenDecal", StringComparison.OrdinalIgnoreCase) >= 0 ||
            matName.IndexOf("WIndscreenDecal", StringComparison.OrdinalIgnoreCase) >= 0 ||
            matName.IndexOf("THE_CAPN", StringComparison.OrdinalIgnoreCase) >= 0 ||
            matName.IndexOf("CABCUZ", StringComparison.OrdinalIgnoreCase) >= 0)
            return true;

        if (!string.IsNullOrEmpty(objectName) &&
            objectName.IndexOf("Windows_Strip", StringComparison.OrdinalIgnoreCase) >= 0)
            return material.HasProperty("_DecalBaseMap");

        return false;
    }

    private static Material GetCapnMaterial(Material source)
    {
        if (_capnMaterial == null)
        {
            _capnMaterial = new Material(source);
            _capnMaterial.name = "StarTruck_WindscreenDecal_CABCUZ";
            _capnMaterial.hideFlags = HideFlags.HideAndDontSave;
        }

        var atlas = TheCapnAssets.AtlasFor(ActiveId());
        if (_capnMaterial.HasProperty("_DecalBaseMap") && atlas != null)
            _capnMaterial.SetTexture("_DecalBaseMap", atlas);
        if (_capnMaterial.HasProperty("_DecalSDF"))
            _capnMaterial.SetFloat("_DecalSDF", 0f);
        return _capnMaterial;
    }
}
