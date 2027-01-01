using System;
using HarmonyLib;
using Il2Cpp;

namespace CabCustomz;

internal static class HarmonyPatches
{
    private static bool IsTruckExterior(LiveryAndDamageApplierBase applier)
    {
        if (applier == null)
            return false;
        try
        {
            return applier.TryCast<LiveryAndDamageApplierTruckExterior>() != null;
        }
        catch
        {
            return false;
        }
    }

    [HarmonyPatch(typeof(CustomizationListScreenLogic), nameof(CustomizationListScreenLogic.PopulateList))]
    private static class PopulateListPatch
    {
        private static void Postfix(CustomizationListScreenLogic __instance)
        {
            TheCapnStrip.EnsureListItem(__instance);
            TruckLivery.EnsureListItem(__instance);
        }
    }

    [HarmonyPatch(typeof(CabCustomizationListScreen), "PopulateList")]
    private static class ScreenPopulateListPatch
    {
        private static void Prefix(CabCustomizationListScreen __instance)
        {
            if (__instance != null)
            {
                TheCapnStrip.EnsureListItem(__instance.m_screenLogic);
                TruckLivery.EnsureListItem(__instance.m_screenLogic);
            }
        }
    }

    [HarmonyPatch(typeof(CustomizationListScreenLogic), "RefreshItemStates")]
    private static class RefreshItemStatesPatch
    {
        private static void Postfix(CustomizationListScreenLogic __instance)
        {
            TheCapnStrip.RefreshListFlags(__instance);
            TruckLivery.RefreshListFlags(__instance);
        }
    }

    [HarmonyPatch(typeof(CustomizationListScreenLogic), nameof(CustomizationListScreenLogic.ShowItemOnTruck))]
    private static class ShowItemOnTruckPatch
    {
        private static void Prefix(CustomizationListScreenLogic __instance, ref string itemId)
        {
            TheCapnStrip.OnShowPrefix(__instance, ref itemId);
            TruckLivery.OnShowPrefix(__instance, ref itemId);
        }

        private static void Postfix(CustomizationListScreenLogic __instance, string itemId)
        {
            if (__instance != null && __instance.m_listType == UICustomizationListType.WindscreenDecal &&
                (TheCapnStrip.IsCapnId(itemId) || TheCapnStrip.Equipped))
                TheCapnStrip.RequestApply();
            if (__instance != null && __instance.m_listType == UICustomizationListType.Livery &&
                (TruckLivery.IsCustomId(itemId) || TruckLivery.Equipped))
                TruckLivery.RequestApply();
        }
    }

    [HarmonyPatch(typeof(CustomizationListScreenLogic), nameof(CustomizationListScreenLogic.EquipItem))]
    private static class EquipItemPatch
    {
        private static void Prefix(CustomizationListScreenLogic __instance, ref string itemId)
        {
            TheCapnStrip.OnEquipPrefix(__instance, ref itemId);
            TruckLivery.OnEquipPrefix(__instance, ref itemId);
        }

        private static void Postfix(CustomizationListScreenLogic __instance)
        {
            TheCapnStrip.OnEquipPostfix(__instance);
            TruckLivery.OnEquipPostfix(__instance);
        }
    }

    [HarmonyPatch(typeof(CustomizationListScreenLogic), nameof(CustomizationListScreenLogic.RevertTruckItems))]
    private static class RevertTruckItemsPatch
    {
        private static void Postfix()
        {
            TheCapnStrip.OnRevert();
            TruckLivery.OnRevert();
        }
    }

    [HarmonyPatch(typeof(CustomizationApplier), nameof(CustomizationApplier.LoadAndApplyCustomization), typeof(CustomizationSlotKey), typeof(string), typeof(string))]
    private static class LoadAndApplyPatch
    {
        private static void Prefix(ref string customizationId)
        {
            TheCapnStrip.RewriteLoadId(ref customizationId);
        }

        private static void Postfix(string customizationId)
        {
            if (TheCapnStrip.WantsCapnTexture &&
                (TheCapnStrip.IsCapnId(customizationId) ||
                 string.Equals(customizationId, TheCapnStrip.CarrierId, StringComparison.OrdinalIgnoreCase)))
                TheCapnStrip.RequestApply();
        }
    }

    [HarmonyPatch(typeof(CustomizationApplier), "CustomizationWasApplied")]
    private static class CustomizationWasAppliedPatch
    {
        private static void Postfix(CustomizationApplier.Slot appliedSlot)
        {
            if (appliedSlot != null && appliedSlot.SlotType == CustomizationDef.Type.WindscreenDecal &&
                TheCapnStrip.Equipped)
            {
                TheCapnStrip.InvalidateApply();
                TheCapnStrip.RequestApply();
            }
        }
    }

    [HarmonyPatch(typeof(CustomizationState), "ValidateAndRefreshItem")]
    private static class ValidateAndRefreshItemPatch
    {
        private static bool Prefix(string itemId)
        {
            return !TheCapnStrip.ShouldKeepSavedId(itemId) && !TruckLivery.ShouldKeepSavedId(itemId);
        }
    }

    [HarmonyPatch(typeof(CustomizationState), nameof(CustomizationState.IsCustomizationUnlocked))]
    private static class IsCustomizationUnlockedPatch
    {
        private static void Postfix(string customizationId, ref bool __result)
        {
            if (TheCapnStrip.IsCapnId(customizationId))
                __result = true;
        }
    }

    [HarmonyPatch(typeof(CustomizationState), nameof(CustomizationState.ApplyCustomization), typeof(CustomizationState.CustomizationStateData), typeof(CustomizationApplier), typeof(LiveryAndDamageApplierBase), typeof(InteriorColoursApplier), typeof(InteriorTrimApplier))]
    private static class ApplyCustomizationPatch
    {
        private static void Postfix()
        {
            if (TheCapnStrip.Equipped)
                TheCapnStrip.RequestApply();
            if (TruckLivery.Equipped)
                TruckLivery.RequestApply();
        }
    }

    [HarmonyPatch(typeof(CustomizationItemInfoPanel), nameof(CustomizationItemInfoPanel.SetItem))]
    private static class InfoPanelPatch
    {
        private static void Postfix(CustomizationItemInfoPanel __instance, UICustomizationItem item)
        {
            TheCapnStrip.ApplyInfoPanel(__instance, item);
            TruckLivery.ApplyInfoPanel(__instance, item);
        }
    }

    [HarmonyPatch(typeof(LiveryAndDamageApplierBase), nameof(LiveryAndDamageApplierBase.LoadAndApplyLiveryById))]
    private static class LoadAndApplyLiveryPatch
    {
        private static void Prefix(LiveryAndDamageApplierBase __instance, ref string liveryId)
        {
            if (IsTruckExterior(__instance))
                TruckLivery.RewriteLoadId(ref liveryId);
        }

        private static void Postfix(LiveryAndDamageApplierBase __instance)
        {
            if (IsTruckExterior(__instance) && TruckLivery.Equipped)
                TruckLivery.RequestApply();
        }
    }

    [HarmonyPatch(typeof(LiveryAndDamageApplierBase), nameof(LiveryAndDamageApplierBase.ApplyLivery))]
    private static class ApplyLiveryPatch
    {
        private static void Postfix(LiveryAndDamageApplierBase __instance)
        {
            if (IsTruckExterior(__instance) &&
                (TruckLivery.Equipped || TruckLivery.IsCustomId(__instance.CurrentLiveryId)))
            {
                TruckLivery.InvalidateApply();
                TruckLivery.RequestApply();
            }
        }
    }

    [HarmonyPatch(typeof(CustomizationState), nameof(CustomizationState.IsLiveryUnlocked))]
    private static class IsLiveryUnlockedPatch
    {
        private static void Postfix(string liveryId, ref bool __result)
        {
            if (TruckLivery.IsCustomId(liveryId))
                __result = true;
        }
    }

    [HarmonyPatch(typeof(StringTable), nameof(StringTable.Get))]
    private static class StringTablePatch
    {
        private static void Postfix(string stringId, ref string __result)
        {
            if (TheCapnStrip.TryGetDisplayText(stringId, out string text))
                __result = text;
            else if (TruckLivery.TryGetDisplayText(stringId, out text))
                __result = text;
        }
    }
}
