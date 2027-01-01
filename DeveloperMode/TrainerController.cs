using System;
using Il2Cpp;
using UnityEngine;

namespace DeveloperMode;

internal static class TrainerController
{
    private const long UnlimitedCreditFloor = 9_000_000;
    private static float _repairTimer;
    private static float _objectTimer;

    public static void Tick(float deltaTime)
    {
        try
        {
            ApplyTruckCheats();
            ApplyPlayerCheats();
            ApplyTimeCheats();
            TweakerCache.Apply();

            _repairTimer += deltaTime;
            if (ModConfig.InstantRepairs.Value && _repairTimer >= 0.5f)
            {
                _repairTimer = 0f;
                RepairTruck();
            }

            _objectTimer += deltaTime;
            if (_objectTimer >= 0.75f)
            {
                _objectTimer = 0f;
                if (ModConfig.UnlimitedBatteries.Value)
                    Batteries.RefillAll(out _);
                MaintainObjects();
            }
        }
        catch (Exception ex)
        {
            MelonLoader.MelonLogger.Warning($"Trainer tick failed: {ex.Message}");
        }
    }

    public static void RepairTruck()
    {
        var hull = GameAccess.Hull;
        if (hull == null)
            return;

        hull.FullyRepairHull();
        hull.AutoRepairBreaches();
        if (hull.breaches == null)
            return;

        foreach (var breach in hull.breaches)
            breach?.FullyRepair();
    }

    public static void AddCredits(long amount)
    {
        if (amount == 0)
            return;
        if (amount > 0)
            BankManager.AddCredits(amount, BankManager.TransactionCategory.Cheat);
        else
            BankManager.RemoveCredits(-amount, BankManager.TransactionCategory.Cheat);
    }

    public static void SetCredits(long amount)
    {
        AddCredits(amount - BankManager.credits);
    }

    public static void AddXp(int amount)
    {
        if (amount == 0)
            return;
        PlayerProperties.AddXp(amount);
        GameAccess.Player?.RefreshPlayerXPLevelAndSkillPoints(false);
    }

    public static void SetXp(long amount)
    {
        var player = GameAccess.Player;
        if (player == null)
            return;
        player.xp = Math.Max(0, amount);
        player.RefreshPlayerXPLevelAndSkillPoints(false);
        var state = GameAccess.GameState;
        if (state != null)
            state.xp = player.xp;
    }

    public static void SetSkillPointsSpent(int spent)
    {
        var player = GameAccess.Player;
        if (player == null)
            return;
        player.skillPointsSpent = Math.Max(0, spent);
        var state = GameAccess.GameState;
        if (state != null)
            state.skillPointsSpent = player.skillPointsSpent;
        player.RefreshPlayerXPLevelAndSkillPoints(false);
    }

    public static void SetSkillPointsEarned(int earned)
    {
        var player = GameAccess.Player;
        if (player?.levelAndRankData == null)
            return;

        earned = Math.Max(0, earned);
        long xp = player.xp;
        int guard = 0;
        while (player.levelAndRankData.CalcNumSkillPointsEarned(xp) < earned && guard++ < 500)
            xp += Math.Max(50, player.levelAndRankData.firstLevelXp);

        SetXp(xp);
    }

    public static void RefillUnusedSkillPoints(int unused)
    {
        var player = GameAccess.Player;
        if (player == null)
            return;

        unused = Math.Max(0, unused);
        SetSkillPointsEarned(player.skillPointsSpent + unused);
    }

    public static void SkipMinutes(float minutes)
    {
        try
        {
            GalacticTime.SkipMinutes(minutes);
        }
        catch
        {
            var state = GameAccess.GameState;
            if (state == null)
                return;
            long ticks = (long)(minutes * TimeSpan.TicksPerMinute);
            state.galacticTime = Math.Max(0, state.galacticTime + ticks);
        }
    }

    private static void ApplyTruckCheats()
    {
        var tweakers = GameAccess.Tweakers;
        var fuel = GameAccess.Fuel;
        if (ModConfig.UnlimitedFuel.Value && fuel != null && tweakers != null)
        {
            fuel._fuelAmount_k__BackingField = tweakers.maxFuelCapacity;
            fuel.fuelAmountBinding?.Set(tweakers.maxFuelCapacity);
        }

        var life = GameAccess.LifeSupport;
        if (ModConfig.UnlimitedLifeSupportOxygen.Value && life != null)
        {
            double maxLitres = StarTruck.TRUCK_CABIN_VOLUME_LITRES;
            if (maxLitres <= 0)
                maxLitres = 10000;
            life.oxygenLitres = maxLitres;
        }

        var suit = GameAccess.Suit;
        if (suit != null)
        {
            if (ModConfig.UnlimitedSuitOxygen.Value)
            {
                suit.airAmount = 1f;
                suit.airPercentageBinding?.Set(1f);
            }
            if (ModConfig.UnlimitedSuitEnergy.Value)
            {
                suit.chargeAmount = 1f;
                suit.chargePercentageBinding?.Set(1f);
            }
        }

        if (ModConfig.NoHullDamage.Value)
        {
            var hull = GameAccess.Hull;
            if (hull != null && hull.IntegrityPercentage < 0.999f)
                hull.FullyRepairHull();
        }

        if (ModConfig.NoHullBreaches.Value)
        {
            var hull = GameAccess.Hull;
            if (hull?.breaches != null)
            {
                foreach (var breach in hull.breaches)
                {
                    if (breach != null && (breach.ruptured || breach.Hitpoints < breach.hitPoints))
                        breach.FullyRepair();
                }
                hull.AutoRepairBreaches();
            }
        }
    }

    private static void ApplyPlayerCheats()
    {
        if (ModConfig.UnlimitedCredits.Value && BankManager.credits < UnlimitedCreditFloor)
            AddCredits(UnlimitedCreditFloor - BankManager.credits);

        var player = GameAccess.Player;
        if (ModConfig.UnlimitedSkillPoints.Value && player != null && player.skillPointsAvailable < 99)
            RefillUnusedSkillPoints(99);
    }

    private static void ApplyTimeCheats()
    {
        if (OverlayGui.Visible)
            return;

        float targetScale = ModConfig.TimeScale.Value;
        if (ModConfig.SlowdownPercent.Value < 99.9f)
            targetScale *= Math.Max(0.05f, ModConfig.SlowdownPercent.Value / 100f);

        if (Time.timeScale > 0f && Math.Abs(Time.timeScale - targetScale) > 0.001f)
            Time.timeScale = targetScale;
    }

    private static void MaintainObjects()
    {
        if (!ModConfig.UnlimitedObjectsHealth.Value && !ModConfig.UnlimitedObjectsEnergy.Value && !ModConfig.NoCargoDamage.Value)
            return;

        foreach (var item in GameAccess.FindAll<GrabbableObject>())
        {
            if (item == null)
                continue;

            try
            {
                if ((ModConfig.UnlimitedObjectsHealth.Value || ModConfig.NoCargoDamage.Value) && item.isDamageable)
                {
                    item.damageablePermitDamage = !(ModConfig.NoCargoDamage.Value || ModConfig.UnlimitedObjectsHealth.Value);
                    if (item.MaxHitPoints > 0)
                        item.damageableHitPoints = item.MaxHitPoints;
                }

                if (ModConfig.UnlimitedObjectsEnergy.Value && item.isChargeable)
                    Batteries.Charge(item);
            }
            catch
            {
                // Ignore objects that are mid-despawn.
            }
        }

        // Batteries stored in cases can be inactive, so the search above misses them.
        if (ModConfig.UnlimitedObjectsEnergy.Value && !ModConfig.UnlimitedBatteries.Value)
            Batteries.RefillAll(out _);
    }

    public static void RestoreOnUnload()
    {
        OverlaySession.End();
        TweakerCache.Restore();
        if (Time.timeScale != 1f)
            Time.timeScale = 1f;
    }
}
