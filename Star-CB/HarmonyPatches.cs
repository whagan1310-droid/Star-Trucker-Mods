using HarmonyLib;
using Il2Cpp;

namespace StarCB;

internal static class HarmonyPatches
{
    [HarmonyPatch(typeof(StarTruckerInput), "get_talk")]
    private static class TalkPatch
    {
        private static void Postfix(ref bool __result)
        {
            if (__result)
                return;
            try
            {
                if (ModConfig.Enabled == null || !ModConfig.Enabled.Value)
                    return;
                if (ModConfig.AutoShowReplies == null || !ModConfig.AutoShowReplies.Value)
                    return;
                if (CbMic.MicHeld)
                    __result = true;
            }
            catch
            {
            }
        }
    }
}
