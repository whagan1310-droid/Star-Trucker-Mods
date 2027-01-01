using HarmonyLib;
using Il2Cpp;

namespace StarCabMaster;

internal static class HarmonyPatches
{
    [HarmonyPatch(typeof(GrabbableObject), nameof(GrabbableObject.ApplyDamageOverTime))]
    private static class UccWearPatch
    {
        private static void Prefix(GrabbableObject __instance, ref float damageRatePerMinute)
        {
            if (!ModConfig.UccHalfWear.Value)
                return;
            try
            {
                if (__instance != null && DockRecovery.IsUcc(__instance))
                    damageRatePerMinute *= 0.5f;
            }
            catch
            {
            }
        }
    }
}
