using HarmonyLib;
using Il2Cpp;

namespace AutoDock;

internal static class HarmonyPatches
{
    private static bool FreeMode => !ModConfig.VanillaRules;

    [HarmonyPatch(typeof(QuestFlag), nameof(QuestFlag.Get))]
    private static class AutodockUnlockPatch
    {
        private static void Postfix(QuestFlag __instance, ref bool __result)
        {
            if (!FreeMode || __result)
                return;

            var computer = GameAccess.Computer;
            if (computer == null)
                return;

            if (GameAccess.Same(__instance, computer.m_autodockFeatureUnlocked))
                __result = true;
        }
    }

    [HarmonyPatch(typeof(EquipmentDef), nameof(EquipmentDef.Installed), MethodType.Getter)]
    private static class DockingComputerInstalledPatch
    {
        private static void Postfix(EquipmentDef __instance, ref bool __result)
        {
            if (!FreeMode || __result)
                return;

            var computer = GameAccess.Computer;
            if (computer == null)
                return;

            if (GameAccess.Same(__instance, computer.m_dockingComputerEquipmentItem) ||
                GameAccess.Same(__instance, computer.m_equipmentDef))
            {
                __result = true;
            }
        }
    }

    [HarmonyPatch(typeof(DockingComputerModule), nameof(DockingComputerModule.IsInstalled), MethodType.Getter)]
    private static class DockingComputerModulePatch
    {
        private static void Postfix(ref bool __result)
        {
            if (FreeMode)
                __result = true;
        }
    }

    [HarmonyPatch(typeof(DockingComputer), "RefreshBindingState")]
    private static class RefreshBindingStatePatch
    {
        private static void Postfix(DockingComputer __instance)
        {
            if (!FreeMode || __instance == null)
                return;

            try
            {
                var state = __instance.m_bindingState;
                if (state == null && __instance.m_stateBinding != null)
                    state = __instance.m_stateBinding.Get();
                if (state == null)
                    return;

                state.isComputerInstalled = true;
                state.blockingDockingFlags &= ~DockDetector.OverridableFlags;

                if (state.targetBay != null &&
                    !DockDetector.IsHardBlock(state.blockingDockingFlags) &&
                    (DockActivator.FreeBypass || state.canActivate || state.inRangeButUnavailable || state.canRequestDocking || state.isComputerInstalled))
                {
                    state.canActivate = true;
                    state.canRequestDocking = true;
                }

                if (__instance.m_stateBinding != null)
                    __instance.m_stateBinding.Set(state);
            }
            catch (System.Exception ex)
            {
                MelonLoader.MelonLogger.Warning("Auto-Dock binding patch failed: " + ex.Message);
            }
        }
    }

    [HarmonyPatch(typeof(DockingComputer), "FindNearbyBays")]
    private static class FindNearbyBaysPatch
    {
        private static void Postfix(DockingComputer __instance)
        {
            if (!FreeMode || !RangeAssist.Active)
                return;

            RangeAssist.InjectBay(__instance);
        }
    }

    [HarmonyPatch(typeof(DockingComputerDestination), nameof(DockingComputerDestination.PointInFrustumTest))]
    private static class PointInFrustumTestPatch
    {
        private static void Postfix(DockingComputerDestination __instance, ref float __result)
        {
            if (!FreeMode || __result >= 0f)
                return;

            if (RangeAssist.IsAssistedDestination(__instance) || DockActivator.FreeBypass)
                __result = 0f;
        }
    }

    [HarmonyPatch(typeof(BankManager), nameof(BankManager.RemoveCredits))]
    private static class AutodockFeePatch
    {
        private static bool Prefix(long amount)
        {
            if (!FreeMode || AutoDockApi.FeeExempt)
                return true;

            try
            {
                if (amount == AutodockConversationState.AutodockFeeAmount)
                    return false;
            }
            catch
            {
                // If the fee amount cannot be read, leave vanilla charging alone.
            }

            return true;
        }
    }
}
