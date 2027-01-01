using System;
using HarmonyLib;
using Il2Cpp;
using Il2CppNodeCanvas.Tasks.Actions;
using UnityEngine;

namespace StarBoards;

internal static class HarmonyPatches
{
    [HarmonyPatch(typeof(SectorBillboardSegmentState), nameof(SectorBillboardSegmentState.Init))]
    private static class PosterInitPatch
    {
        private static void Prefix(SectorBillboardSegmentState __instance, ref Material posterMaterial)
        {
            try
            {
                var custom = BoardRenderer.MaterialForGamePoster(__instance, posterMaterial);
                if (custom != null) posterMaterial = custom;
            }
            catch (Exception ex) { Log.Error("Poster swap failed", ex); }
        }
    }

    [HarmonyPatch(typeof(SectorBillboard), nameof(SectorBillboard.OnSegmentComplete))]
    private static class SegmentCompletePatch
    {
        private static void Postfix(SectorBillboard __instance)
        {
            try { BoardRenderer.OnSegmentComplete(__instance); }
            catch (Exception ex) { Log.Error("Recording billboard failed", ex); }
        }
    }

    [HarmonyPatch(typeof(SaveState), nameof(SaveState.ResumeGameFromSaveSlot))]
    private static class LoadSlotPatch
    {
        private static void Prefix(SaveState __instance, int slotIdx)
        {
            try { BoardStore.OnGameLoaded(slotIdx, __instance.IsSlotEmpty(slotIdx)); }
            catch (Exception ex) { Log.Error("Loading billboards failed", ex); }
        }
    }

    [HarmonyPatch(typeof(SaveState), nameof(SaveState.StartGameFromSlotStarter))]
    private static class NewGamePatch
    {
        private static void Prefix() => BoardStore.OnNewGame();
    }

    [HarmonyPatch(typeof(SaveState), nameof(SaveState.StartNewFromEmptySave))]
    private static class EmptyGamePatch
    {
        private static void Prefix() => BoardStore.OnNewGame();
    }

    [HarmonyPatch(typeof(SaveState), nameof(SaveState.CopyLiveSlotToSaveSlot))]
    private static class SaveSlotPatch
    {
        private static void Postfix(int idx)
        {
            try { BoardStore.OnGameSaved(idx); }
            catch (Exception ex) { Log.Error("Saving billboards failed", ex); }
        }
    }

    [HarmonyPatch(typeof(SaveState), nameof(SaveState.RequestClearSlot))]
    private static class ClearSlotPatch
    {
        private static void Postfix(int idx)
        {
            try { BoardStore.OnSlotCleared(idx); }
            catch (Exception ex) { Log.Error("Clearing billboards failed", ex); }
        }
    }

    [HarmonyPatch(typeof(PollPauseInput), "OnUpdate")]
    private static class PollPauseInputPatch
    {
        private static bool Prefix() => !MenuGui.SuppressPauseInput;
    }
}
