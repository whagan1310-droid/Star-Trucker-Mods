using MelonLoader;
using UnityEngine;

namespace TripCruseControl;

internal static class ModConfig
{
    public static MelonPreferences_Category Category;
    public static MelonPreferences_Entry<string> FeePreset;
    public static MelonPreferences_Entry<float> CustomFeePercent;
    public static MelonPreferences_Entry<KeyCode> ActivateKey;
    public static MelonPreferences_Entry<KeyCode> DebugKey;
    public static MelonPreferences_Entry<KeyCode> HudOptionsKey;
    public static MelonPreferences_Entry<bool> AutoPickup;
    public static MelonPreferences_Entry<bool> HighwayOnly;
    public static MelonPreferences_Entry<bool> AutoOffer;
    public static MelonPreferences_Entry<bool> StoryJobs;
    public static MelonPreferences_Entry<bool> ShowHud;
    public static MelonPreferences_Entry<bool> ShowDebug;
    public static MelonPreferences_Entry<bool> UseCreditLimit;
    public static MelonPreferences_Entry<float> CruiseSpeed;
    public static MelonPreferences_Entry<float> SteerGain;
    public static MelonPreferences_Entry<float> LookAhead;
    public static MelonPreferences_Entry<float> TurnSlowdown;
    public static MelonPreferences_Entry<float> FollowDistance;
    public static MelonPreferences_Entry<bool> PassTraffic, PassInOpenSpace, YieldToTraffic;
    public static MelonPreferences_Entry<float> FuelReserve;
    public static MelonPreferences_Entry<bool> OfferNextDestination;
    public static MelonPreferences_Entry<int> TravelFeePerJump;
    public static MelonPreferences_Entry<float> FreeTravelMiles;
    public static MelonPreferences_Entry<int> ConfigVersion;
    public static MelonPreferences_Entry<bool> FollowSpeedLimit;
    public static MelonPreferences_Entry<float> SpeedLimitPercent;
    public static MelonPreferences_Entry<bool> AllowLeavingSeat;
    public static MelonPreferences_Entry<string> HudPosition;
    public static MelonPreferences_Entry<float> HudSize, HudOpacity;
    public static MelonPreferences_Entry<bool> HudSpeedometer, HudSpeedLimit, HudDistance, HudFuel, HudProgress, HudKeyHints;
    public static MelonPreferences_Entry<bool> HudInOutsideCamera, HudInSeat, HudWhileWalking, SpeedometerWithoutTrip;
    public static MelonPreferences_Entry<bool> HudFollowMonitorColours;

    public static readonly string[] HudPositions = { "TopRight", "BottomCenter", "BottomRight", "TopCenter", "LeftMiddle", "RightMiddle" };
    public static int HudSpot
    {
        get
        {
            for (int i = 0; i < HudPositions.Length; i++) if (HudPositions[i].Equals(HudPosition.Value, System.StringComparison.OrdinalIgnoreCase)) return i;
            return 5;
        }
    }

    public static KeyCode ActivateKeyCode => ActivateKey != null ? ActivateKey.Value : KeyCode.T;

    public static void Init()
    {
        Category = MelonPreferences.CreateCategory("TripCruseControl", "Trip-Cruse-Control");
        Category.SetFilePath("UserData/TripCruseControl.cfg");
        ConfigVersion = Category.CreateEntry("ConfigVersion", 1, "Config Version", "Used to migrate older settings.");
        FeePreset = Category.CreateEntry("FeePreset", "Default", "Fee Preset", "Free, Five, Default, or Custom. Default charges 10% of the job payout.");
        CustomFeePercent = Category.CreateEntry("CustomFeePercent", 10f, "Custom Fee Percent", "Used when FeePreset is Custom. Percent of the job payout.");
        ActivateKey = Category.CreateEntry("ActivateKey", KeyCode.T, "Action Key", "Opens the planner, pauses, and resumes Trip Cruse Control. Default T.");
        DebugKey = Category.CreateEntry("DebugKey", KeyCode.F9, "Debug Key", "Toggles the live debug panel. Default F9.");
        HudOptionsKey = Category.CreateEntry("HudOptionsKey", KeyCode.F8, "HUD Options Key", "Opens and closes HUD options. Default F8.");
        AutoPickup = Category.CreateEntry("AutoPickup", true, "Auto Pickup", "Last choice: drive to the trailer and hitch it.");
        HighwayOnly = Category.CreateEntry("HighwayOnly", false, "Highway Only", "Last choice: hand control back near bays and stops.");
        AutoOffer = Category.CreateEntry("AutoOffer", true, "Auto Offer", "Open the planner when a new job is accepted.");
        StoryJobs = Category.CreateEntry("StoryJobs", false, "Story Jobs", "Let the autopilot drive story jobs. Can also be switched in the trip planner.");
        ShowHud = Category.CreateEntry("ShowHud", true, "Show Progress", "Show the trip progress readout.");
        ShowDebug = Category.CreateEntry("ShowDebug", false, "Show Debug", "Show the live debug panel.");
        UseCreditLimit = Category.CreateEntry("UseCreditLimit", true, "Use Credit Limit", "Allow approval when the bank credit limit covers the cost.");
        FollowSpeedLimit = Category.CreateEntry("FollowSpeedLimit", true, "Follow Speed Limit", "Cruise just under the posted speed limit. Sectors without speed cameras are driven at about 120 mph. Turn off to use the fixed CruiseSpeed.");
        SpeedLimitPercent = Category.CreateEntry("SpeedLimitPercent", 95f, "Speed Limit Percent", "Percent of the posted speed limit to cruise at. Range 50 to 100.");
        CruiseSpeed = Category.CreateEntry("CruiseSpeed", 45f, "Cruise Speed", "Fixed cruise speed in m/s when FollowSpeedLimit is off, limited by the truck's top speed. NPC trucks cruise near 40.");
        AllowLeavingSeat = Category.CreateEntry("AllowLeavingSeat", true, "Allow Leaving Seat", "Keep driving while you walk around the cab.");
        SteerGain = Category.CreateEntry("SteerGain", 1f, "Steer Gain", "Steering responsiveness multiplier.");
        LookAhead = Category.CreateEntry("LookAhead", 1f, "Look Ahead", "Look-ahead distance multiplier.");
        TurnSlowdown = Category.CreateEntry("TurnSlowdown", 1f, "Turn Slowdown", "How strongly the autopilot slows for turns.");
        FollowDistance = Category.CreateEntry("FollowDistance", 1f, "Follow Distance", "Multiplier for the gap kept behind traffic. 1.0 is about 180 m at 40 m/s. Range 0.5 to 3.");
        PassTraffic = Category.CreateEntry("PassTraffic", true, "Pass Traffic", "Pass slower traffic on roads with two or more lanes in each direction.");
        PassInOpenSpace = Category.CreateEntry("PassInOpenSpace", true, "Pass In Open Space", "Also pass slower traffic on open routes between roads when there is plenty of clear space.");
        YieldToTraffic = Category.CreateEntry("YieldToTraffic", true, "Yield To Traffic", "Slow down or wait for traffic crossing the route, especially at busy junctions.");
        FuelReserve = Category.CreateEntry("FuelReserve", 0.2f, "Fuel Reserve", "Fraction of the tank kept in reserve when planning.");
        OfferNextDestination = Category.CreateEntry("OfferNextDestination", true, "Offer Next Destination", "Open the next destination popup after a delivery and after finishing at a stop.");
        TravelFeePerJump = Category.CreateEntry("TravelFeePerJump", 100, "Travel Fee Per Jump", "Credits charged per jump for trips without a job. Ignored when FeePreset is Free.");
        FreeTravelMiles = Category.CreateEntry("FreeTravelMiles", 10f, "Free Travel Miles", "Trips without a job inside the current sector are free below this distance.");

        HudPosition = Category.CreateEntry("HudPosition", "RightMiddle", "HUD Position", "TopRight, BottomCenter, BottomRight, TopCenter, LeftMiddle, or RightMiddle. Right middle stays clear of the game's top-right popups.");
        HudSize = Category.CreateEntry("HudSize", 1f, "HUD Size", "Size of the trip panel. Range 0.6 to 1.6.");
        HudOpacity = Category.CreateEntry("HudOpacity", 0.7f, "HUD Opacity", "Background opacity of the trip panel. Range 0 to 1.");
        HudSpeedometer = Category.CreateEntry("HudSpeedometer", true, "HUD Speedometer", "Show the speedometer.");
        HudSpeedLimit = Category.CreateEntry("HudSpeedLimit", true, "HUD Speed Limit", "Show the posted speed limit.");
        HudDistance = Category.CreateEntry("HudDistance", true, "HUD Distance", "Show the distance to the next stop.");
        HudFuel = Category.CreateEntry("HudFuel", true, "HUD Fuel", "Show the fuel level.");
        HudProgress = Category.CreateEntry("HudProgress", true, "HUD Progress Bar", "Show the trip progress bar.");
        HudKeyHints = Category.CreateEntry("HudKeyHints", true, "HUD Key Hints", "Show key hints.");
        HudInOutsideCamera = Category.CreateEntry("HudInOutsideCamera", true, "HUD In Outside Camera", "Show the trip panel in the outside camera.");
        HudInSeat = Category.CreateEntry("HudInSeat", true, "HUD In Seat", "Show the trip panel from the driver's seat.");
        HudWhileWalking = Category.CreateEntry("HudWhileWalking", true, "HUD While Walking", "Show the trip panel while walking in the cab.");
        SpeedometerWithoutTrip = Category.CreateEntry("SpeedometerWithoutTrip", false, "Speedometer Without Trip", "Show the speedometer in the outside camera when no trip is running.");
        HudFollowMonitorColours = Category.CreateEntry("HudFollowMonitorColours", true, "HUD Follow Monitor Colours", "On follows the truck Monitor Colours. Off uses the darker burnt gold.");

        if (ConfigVersion.Value < 2)
        {
            if (ActivateKey.Value == KeyCode.Z || ActivateKey.Value == KeyCode.G || ActivateKey.Value == KeyCode.F7)
                ActivateKey.Value = KeyCode.T;
            ConfigVersion.Value = 2;
        }
        if (ConfigVersion.Value < 3)
        {
            if (string.IsNullOrEmpty(HudPosition.Value) || HudPosition.Value.Equals("TopRight", System.StringComparison.OrdinalIgnoreCase))
                HudPosition.Value = "BottomCenter";
            ConfigVersion.Value = 3;
        }
        if (ConfigVersion.Value < 4)
        {
            if (string.IsNullOrEmpty(HudPosition.Value) || HudPosition.Value.Equals("BottomCenter", System.StringComparison.OrdinalIgnoreCase))
                HudPosition.Value = "RightMiddle";
            ConfigVersion.Value = 4;
        }
        if (CruiseSpeed.Value < 5f) CruiseSpeed.Value = 45f;
        Save();
        MasterReset.Init(Category, "ConfigVersion");
    }

    public static void Save() => Category?.SaveToFile(false);

    public static float FeePercent
    {
        get
        {
            string preset = FeePreset != null ? (FeePreset.Value ?? "Default") : "Default";
            if (preset.Equals("Free", System.StringComparison.OrdinalIgnoreCase)) return 0f;
            if (preset.Equals("Five", System.StringComparison.OrdinalIgnoreCase) || preset == "5") return 5f;
            if (preset.Equals("Custom", System.StringComparison.OrdinalIgnoreCase))
                return Mathf.Clamp(CustomFeePercent != null ? CustomFeePercent.Value : 10f, 0f, 100f);
            return 10f;
        }
    }

    public static bool FreePreset => FeePreset != null && "Free".Equals(FeePreset.Value, System.StringComparison.OrdinalIgnoreCase);
    public static long JumpFee => FreePreset ? 0 : System.Math.Max(0, TravelFeePerJump.Value);
    public static float FreeMiles => Mathf.Max(0f, FreeTravelMiles.Value);

    public static long TravelFee(int jumps, float miles)
    {
        if (jumps == 0) return miles < FreeMiles ? 0 : JumpFee;
        return jumps * JumpFee;
    }

    public static string TravelFeeLabel => JumpFee <= 0 ? "Free" : GameAccess.Money(JumpFee) + " per jump";

    public static string FeeLabel => FeePercent <= 0f ? "Free" : FeePercent.ToString("0.##") + "% of job payout";
}
