using HarmonyLib;
using Il2Cpp;
using Il2CppNodeCanvas.Tasks.Actions;
using UnityEngine;

namespace DeveloperMode;

internal static class HarmonyPatches
{
    [HarmonyPatch(typeof(HullState), nameof(HullState.ApplyDamage))]
    private static class HullDamagePatch
    {
        private static bool Prefix()
        {
            return !ModConfig.NoHullDamage.Value;
        }
    }

    [HarmonyPatch(typeof(HullState), nameof(HullState.ApplyHullBreachDamage))]
    private static class HullBreachDamagePatch
    {
        private static bool Prefix()
        {
            return !ModConfig.NoHullBreaches.Value && !ModConfig.NoHullDamage.Value;
        }
    }

    [HarmonyPatch(typeof(HullBreach), nameof(HullBreach.ApplyDamage))]
    private static class BreachApplyDamagePatch
    {
        private static bool Prefix()
        {
            return !ModConfig.NoHullBreaches.Value;
        }
    }

    [HarmonyPatch(typeof(HullBreach), nameof(HullBreach.Rupture))]
    private static class BreachRupturePatch
    {
        private static bool Prefix()
        {
            return !ModConfig.NoHullBreaches.Value;
        }
    }

    [HarmonyPatch(typeof(GrabbableObject), nameof(GrabbableObject.ApplyDamage))]
    private static class ObjectDamagePatch
    {
        private static bool Prefix()
        {
            return !ModConfig.NoCargoDamage.Value && !ModConfig.UnlimitedObjectsHealth.Value;
        }
    }

    [HarmonyPatch(typeof(GrabbableObject), nameof(GrabbableObject.ApplyDamageOverTime))]
    private static class ObjectDamageOverTimePatch
    {
        private static bool Prefix()
        {
            return !ModConfig.NoCargoDamage.Value && !ModConfig.UnlimitedObjectsHealth.Value;
        }
    }

    [HarmonyPatch(typeof(GrabbableObject), nameof(GrabbableObject.DepleteCharge))]
    private static class ObjectChargePatch
    {
        private static bool Prefix(GrabbableObject __instance)
        {
            if (ModConfig.UnlimitedObjectsEnergy.Value)
                return false;
            return !(ModConfig.UnlimitedBatteries.Value && Batteries.IsBattery(__instance));
        }
    }

    [HarmonyPatch(typeof(GrabbableObject), nameof(GrabbableObject.DepleteChargeOverTime))]
    private static class ObjectChargeOverTimePatch
    {
        private static bool Prefix(GrabbableObject __instance)
        {
            if (ModConfig.UnlimitedObjectsEnergy.Value)
                return false;
            return !(ModConfig.UnlimitedBatteries.Value && Batteries.IsBattery(__instance));
        }
    }

    [HarmonyPatch(typeof(CargoContainer), "ApplyDamage")]
    private static class CargoDamagePatch
    {
        private static bool Prefix()
        {
            return !ModConfig.NoCargoDamage.Value;
        }
    }

    [HarmonyPatch(typeof(CargoContainer), "OnContentsDamage")]
    private static class CargoContentsDamagePatch
    {
        private static bool Prefix()
        {
            return !ModConfig.NoCargoDamage.Value;
        }
    }

    [HarmonyPatch(typeof(FuelTank), nameof(FuelTank.CalcFuelUsage))]
    private static class FuelUsagePatch
    {
        private static void Postfix(ref float __result)
        {
            if (ModConfig.UnlimitedFuel.Value)
            {
                __result = 0f;
                return;
            }

            __result *= ModConfig.FuelConsumptionMultiplier.Value;
        }
    }

    [HarmonyPatch(typeof(NewGameSettings), "get_PowerConsumptionMultiplier")]
    private static class PowerDrainPatch
    {
        private static void Postfix(ref float __result)
        {
            __result *= ModConfig.PowerDrainMultiplier.Value;
        }
    }

    [HarmonyPatch(typeof(NewGameSettings), "get_CollisionDamageScale")]
    private static class HullScalePatch
    {
        private static void Postfix(ref float __result)
        {
            if (ModConfig.NoHullDamage.Value)
            {
                __result = 0f;
                return;
            }

            __result *= ModConfig.HullDamageMultiplier.Value;
        }
    }

    [HarmonyPatch(typeof(NewGameSettings), "get_ItemDamageScale")]
    private static class ItemDamageScalePatch
    {
        private static void Postfix(ref float __result)
        {
            if (ModConfig.NoCargoDamage.Value || ModConfig.UnlimitedObjectsHealth.Value)
                __result = 0f;
        }
    }

    [HarmonyPatch(typeof(NewGameSettings), "get_JobRewardsMultiplier")]
    private static class JobRewardsPatch
    {
        private static void Postfix(ref float __result)
        {
            __result *= ModConfig.JobRewardsMultiplier.Value;
        }
    }

    [HarmonyPatch(typeof(NewGameSettings), "get_ShopPricesMultiplier")]
    private static class ShopPricesPatch
    {
        private static void Postfix(ref float __result)
        {
            __result *= ModConfig.ShopPricesMultiplier.Value;
        }
    }

    [HarmonyPatch(typeof(NewGameSettings), "get_RepairCostMultiplier")]
    private static class RepairCostPatch
    {
        private static void Postfix(ref float __result)
        {
            __result *= ModConfig.RepairCostsMultiplier.Value;
        }
    }

    [HarmonyPatch(typeof(PlayerProperties), nameof(PlayerProperties.AddXp))]
    private static class XpMultiplierPatch
    {
        private static void Prefix(ref int amount)
        {
            if (amount > 0)
                amount = Mathf.RoundToInt(amount * ModConfig.ExperienceMultiplier.Value);
        }
    }

    [HarmonyPatch(typeof(BankManager), nameof(BankManager.AddCredits))]
    private static class CreditsMultiplierPatch
    {
        private static bool _applying;

        private static void Prefix(ref long amount, BankManager.TransactionCategory category)
        {
            if (_applying || amount <= 0 || category == BankManager.TransactionCategory.Cheat)
                return;
            amount = (long)(amount * ModConfig.CreditsMultiplier.Value);
        }

        public static void BeginInternal() => _applying = true;
        public static void EndInternal() => _applying = false;
    }

    [HarmonyPatch(typeof(BankManager), nameof(BankManager.RemoveCredits))]
    private static class UnlimitedCreditsPatch
    {
        private static bool Prefix()
        {
            return !ModConfig.UnlimitedCredits.Value;
        }
    }

    [HarmonyPatch(typeof(GalacticTime), nameof(GalacticTime.AdvanceDueToTimeDilation))]
    private static class JumpGateTimePatch
    {
        private static bool Prefix()
        {
            return !ModConfig.NoJumpGateTimePassing.Value;
        }
    }

    [HarmonyPatch(typeof(PollPauseInput), "OnUpdate")]
    private static class PollPauseInputPatch
    {
        private static bool Prefix()
        {
            return !OverlayGui.SuppressPauseInput;
        }
    }
}
