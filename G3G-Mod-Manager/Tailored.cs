using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using MelonLoader.Utils;

namespace G3GModManager;

// Grouping, limits, and pickers for GAM3RGOON's own mods.
internal static class Tailored
{
    private static SettingsGroup _g;
    private static string _section;
    private static int _order;

    public static void Apply(SettingsGroup g)
    {
        _g = g; _order = 0; _section = "";
        switch (g.Id)
        {
            case "DeveloperMode": Developer(); break;
            case "TripCruseControl": Trip(); break;
            case "CabCustomz": Cab(); break;
            case "WhatLogBook":
                Sec("Identity");
                S("DriverHandle").MaxLength = 32;
                S("VehiclePlate").MaxLength = 12;
                Sec("Controls"); S("ToggleKey");
                break;
            case "AutoDock":
                Sec("Docking");
                S("UseVanillaRules");
                S("PromptRangeMeters", "Prompt range (m)").Range(25, 500, 5);
                Sec("Controls"); S("ActivateKey");
                break;
            case "StarBoards":
                Sec("Billboards");
                S("Mode"); S("ImageFit");
                S("KeepDays", "Keep days").Range(0, 60, 1, false);
                Sec("Controls"); S("MenuKey");
                break;
            case "StarCB":
                Sec("CB Radio");
                S("Enabled");
                S("AutoShowReplies", "Auto show replies");
                Sec("Controls"); S("MicKey", "Mic key");
                break;
            default: return;
        }
        foreach (var s in g.Items) if (s.Order >= 1000 && s.Section.Length == 0) s.Section = "Other";
    }

    private static void Sec(string s) => _section = s;

    private static Setting S(string id, string label = null, string desc = null)
    {
        var s = _g.Find(id) ?? new Setting();
        s.Section = _section; s.Order = _order++;
        if (label != null) s.Label = label;
        if (desc != null) s.Desc = desc;
        return s;
    }

    private static void R(string id, string label, double min, double max, double step, bool hard = true) => S(id, label).Range(min, max, step, hard);
    private static void Hide(string id) => _g.Items.RemoveAll(s => s.Id == id);

    private static void Developer()
    {
        Sec("Cheats");
        S("UnlimitedFuel", "Unlimited fuel");
        S("UnlimitedLifeSupportOxygen", "Unlimited cab oxygen");
        S("UnlimitedSuitOxygen", "Unlimited suit oxygen");
        S("UnlimitedSuitEnergy", "Unlimited suit energy");
        S("NoHullDamage", "No hull damage");
        S("NoHullBreaches", "No hull breaches");
        S("NoCargoDamage", "No cargo damage");
        S("InstantRepairs", "Instant repairs");
        S("UnlimitedCredits", "Unlimited credits");
        S("UnlimitedSkillPoints", "Unlimited skill points");
        S("UnlimitedObjectsHealth", "Unlimited object health");
        S("UnlimitedObjectsEnergy", "Unlimited object energy");
        R("FuelConsumptionMultiplier", "Fuel consumption", 0, 3, 0.05);
        R("PowerDrainMultiplier", "Power cell drain", 0, 3, 0.05);
        R("HullDamageMultiplier", "Hull / collision damage", 0, 3, 0.05);
        Sec("Economy");
        R("JobRewardsMultiplier", "Job rewards", 0, 5, 0.05);
        R("ShopPricesMultiplier", "Shop prices", 0, 5, 0.05);
        R("RepairCostsMultiplier", "Repair costs", 0, 5, 0.05);
        R("CreditsMultiplier", "Credits multiplier", 0.1, 10, 0.1);
        R("ExperienceMultiplier", "Experience multiplier", 0.1, 10, 0.1);
        Sec("Driving");
        R("ThrustMultiplier", "Thrust", 0.25, 5, 0.05);
        R("BrakeMultiplier", "Braking", 0.25, 5, 0.05);
        R("MaxSpeedMultiplier", "Max speed", 0.25, 5, 0.05);
        Sec("Time");
        S("NoJumpGateTimePassing", "No jump gate time passing", "Jumps between sectors take no game time.");
        R("TimeScale", "Time scale", 0.1, 5, 0.1);
        R("SlowdownPercent", "Game speed %", 5, 100, 5);
        Sec("Splash screen");
        S("CustomSplashEnabled"); S("CustomSplashPosition"); S("CustomSplashImage");
        Sec("Controls");
        S("ToggleKey"); S("QuicksaveKey");
    }

    private static void Trip()
    {
        Hide("ConfigVersion");
        Sec("Fees");
        var fp = S("FeePreset", "Fee preset");
        fp.Choose("Free", "Five", "Default", "Custom");
        fp.ChoiceLabels = new[] { "Free", "5%", "Default (10%)", "Custom" };
        R("CustomFeePercent", "Custom fee %", 0, 100, 1);
        R("TravelFeePerJump", "Travel fee per jump", 0, 1000, 10, false);
        R("FreeTravelMiles", "Free travel miles", 0, 50, 1, false);
        S("UseCreditLimit", "Use credit limit");
        Sec("Automation");
        S("StoryJobs", "Story jobs");
        S("AutoOffer", "Auto offer");
        S("AutoPickup", "Auto pickup");
        S("HighwayOnly", "Highway only");
        S("OfferNextDestination", "Offer next destination");
        S("AllowLeavingSeat", "Keep driving out of the seat");
        R("FuelReserve", "Fuel reserve", 0.05, 0.5, 0.01);
        Sec("Driving");
        S("FollowSpeedLimit", "Follow speed limit");
        R("SpeedLimitPercent", "Speed limit %", 50, 100, 1);
        R("CruiseSpeed", "Fixed cruise speed (m/s)", 15, 150, 1);
        R("SteerGain", "Steering gain", 0.2, 3, 0.05);
        R("LookAhead", "Look ahead", 0.4, 2.5, 0.05);
        R("TurnSlowdown", "Turn slowdown", 0.3, 2.5, 0.05);
        Sec("Traffic");
        R("FollowDistance", "Follow distance", 0.5, 3, 0.05);
        S("PassTraffic", "Pass traffic");
        S("PassInOpenSpace", "Pass in open space");
        S("YieldToTraffic", "Yield to traffic");
        Sec("HUD");
        S("ShowHud", "Show trip panel");
        var hp = S("HudPosition", "Position");
        hp.Choose("TopRight", "BottomCenter", "BottomRight", "TopCenter");
        hp.ChoiceLabels = new[] { "Top right", "Bottom center", "Bottom right", "Top center" };
        R("HudSize", "Size", 0.6, 1.6, 0.05);
        R("HudOpacity", "Background opacity", 0, 1, 0.05);
        S("HudSpeedometer", "Speedometer");
        S("HudSpeedLimit", "Speed limit");
        S("HudDistance", "Distance to next stop");
        S("HudFuel", "Fuel level");
        S("HudProgress", "Progress bar");
        S("HudKeyHints", "Key hints");
        S("HudInOutsideCamera", "Show in outside camera");
        S("HudInSeat", "Show in driver's seat");
        S("HudWhileWalking", "Show while walking in the cab");
        S("SpeedometerWithoutTrip", "Speedometer without a trip");
        Sec("Display and controls");
        S("ActivateKey"); S("ShowDebug"); S("DebugKey");
    }

    private static void Cab()
    {
        Sec("Customization");
        const string note = " A save that already has a custom item equipped keeps its own.";
        var strip = S("EquippedStripId", "Star Strip", "Custom windscreen strip on the truck." + note);
        Picker(strip, "strips.json", "strips", true);
        var cat = _g.Category;
        strip.AfterSave = s =>
        {
            var flag = cat.GetEntry("EquippedTheCapn");
            if (flag != null) flag.BoxedValue = !string.IsNullOrEmpty((string)s.Value);
        };
        Hide("EquippedTheCapn");
        var liv = S("EquippedLiveryId", "Truck livery", "Custom truck livery." + note);
        Picker(liv, "liveries.json", "liveries", false);
    }

    private static void Picker(Setting s, string file, string key, bool strips)
    {
        var ids = new List<string> { "" }; var names = new List<string> { "None (game default)" };
        string path = null;
        foreach (var dir in new[] { Path.Combine(MelonEnvironment.ModsDirectory, "CabCustomz"), Path.Combine(MelonEnvironment.UserDataDirectory, "CabCustomz") })
            if (File.Exists(Path.Combine(dir, file))) { path = Path.Combine(dir, file); break; }
        try
        {
            if (path != null)
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(path));
                if (doc.RootElement.TryGetProperty(key, out var arr) && arr.ValueKind == JsonValueKind.Array)
                    foreach (var it in arr.EnumerateArray())
                    {
                        string id = Str(it, "id").Trim();
                        if (id.Length == 0 || Str(it, strips ? "atlas" : "texture").Length == 0 || Str(it, "thumbnail").Length == 0) continue;
                        string n = Str(it, "displayName");
                        ids.Add(id); names.Add(n.Length > 0 ? n : id);
                    }
            }
        }
        catch (Exception ex) { Log.Warn($"Could not read {file}: {ex.Message}"); }
        if (strips && path == null)
        {
            ids.AddRange(new[] { "THE_CAPN", "THE_CAPN_MY_CAPN", "G_3_G" });
            names.AddRange(new[] { "THE CAPN", "THE-CAPN-MY-CAPN", "G-3-G" });
        }
        string cur = s.Value as string ?? "";
        if (cur.Length > 0 && !ids.Exists(i => i.Equals(cur, StringComparison.OrdinalIgnoreCase))) { ids.Add(cur); names.Add(cur); }
        if (ids.Count == 1) s.Desc = $"No custom items are installed. Add them to Mods/CabCustomz/{file}.";
        s.Choose(ids.ToArray());
        s.ChoiceLabels = names.ToArray();
    }

    private static string Str(JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
}
