using System;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace DeveloperMode;

internal static class OverlayGui
{
    private static readonly string[] Tabs = { "Settings", "Trainer", "Player", "Truck", "Time", "Items", "Nav Debug", "Splash" };
    private const float WindowWidth = 940f;
    private const float WindowHeight = 940f;
    private const float TitleHeight = 42f;
    private const float TabHeight = 32f;
    private const float LabelHeight = 26f;
    private const float ControlHeight = 28f;
    private const float ItemRowHeight = 48f;
    private const float ItemIconSize = 44f;
    private const int OverlayFontSize = 15;
    private static bool _visible;
    private static int _tab;
    private static Rect _window = new Rect(40f, 40f, WindowWidth, WindowHeight);
    private static int _labelFont;
    private static int _buttonFont;
    private static int _toggleFont;
    private static int _textFieldFont;
    private static int _boxFont;
    private static bool _fontsApplied;
    private static bool _placed;
    private static float _scroll;
    private static float _contentHeight;
    private static float _cursorY;
    private static float _viewTop;
    private static float _viewBottom;
    private static float _left;
    private static float _width;
    private static bool _dragging;
    private static Vector2 _dragOffset;
    private static string _creditsField = "";
    private static string _xpField = "";
    private static string _spentField = "";
    private static string _earnedField = "";
    private static string _unusedField = "";
    private static string _itemSearch = "";
    private static string _lastDrawError;
    private static string _lastThumbnailError;
    private static int _escapeCloseFrame = -1;

    public static bool Visible => _visible;
    public static bool SuppressPauseInput => _visible || _escapeCloseFrame == Time.frameCount;

    public static void Toggle()
    {
        if (!_visible && !GameAccess.InSave)
            return;

        if (_visible)
            Close();
        else
            Open();
    }

    public static void CloseIfUnavailable()
    {
        if (_visible && !GameAccess.InSave)
            Close();
    }

    public static void CloseFromEscape()
    {
        if (!_visible)
            return;

        _escapeCloseFrame = Time.frameCount;
        Close();
    }

    private static void Open()
    {
        _visible = true;
        _placed = false;
        _batteryStatus = "";
        OverlaySession.Begin();
        RefreshPlayerFields();
        ItemSpawner.Refresh();
        MelonLogger.Msg("Developer Mode overlay opened.");
    }

    private static void Close()
    {
        if (!_visible)
            return;

        _visible = false;
        OverlaySession.End();
        ModConfig.Save();
        MelonLogger.Msg("Developer Mode overlay closed.");
    }

    public static void HoldSession()
    {
        if (_visible)
            OverlaySession.Hold();
    }

    public static void Draw()
    {
        if (!_visible)
            return;

        if (!GameAccess.InSave)
        {
            Close();
            return;
        }

        OverlaySession.Hold();

        try
        {
            ApplyOverlayFonts();
            DrawInternal();
            _lastDrawError = null;
        }
        catch (Exception ex)
        {
            string message = ex.GetType().Name + ": " + ex.Message;
            if (_lastDrawError != message)
            {
                _lastDrawError = message;
                MelonLogger.Error("Developer Mode overlay draw failed: " + ex);
            }
        }
        finally
        {
            RestoreOverlayFonts();
        }
    }

    private static void DrawInternal()
    {
        PlaceWindow();
        HandleDrag();
        HandleScroll();
        DrawChrome();

        float tabY = _window.y + TitleHeight + 6f;
        float tabWidth = (_window.width - 24f) / Tabs.Length;
        for (int i = 0; i < Tabs.Length; i++)
        {
            var tabRect = new Rect(_window.x + 12f + (tabWidth * i), tabY, tabWidth - 6f, TabHeight);
            bool selected = _tab == i;
            Fill(tabRect, selected ? new Color(0.05f, 0.85f, 1f, 1f) : new Color(0.08f, 0.16f, 0.24f, 1f));
            GUI.contentColor = selected ? Color.black : new Color(0.75f, 0.95f, 1f, 1f);
            if (GUI.Button(tabRect, Tabs[i]))
            {
                _tab = i;
                _scroll = 0f;
            }
            GUI.contentColor = Color.white;
        }

        _left = _window.x + 16f;
        _width = _window.width - 32f;
        _viewTop = tabY + TabHeight + 10f;
        _viewBottom = _window.y + _window.height - 32f;
        _cursorY = _viewTop - _scroll;
        GUI.contentColor = new Color(0.86f, 0.96f, 1f, 1f);
        GUI.backgroundColor = new Color(0.12f, 0.28f, 0.38f, 1f);

        switch (_tab)
        {
            case 0: DrawSettingsTab(); break;
            case 1: DrawTrainerTab(); break;
            case 2: DrawPlayerTab(); break;
            case 3: DrawTruckTab(); break;
            case 4: DrawTimeTab(); break;
            case 5: DrawItemsTab(); break;
            case 7: DrawSplashTab(); break;
            default: DrawNavDebugTab(); break;
        }

        _contentHeight = (_cursorY + _scroll) - _viewTop;
        float maxScroll = Math.Max(0f, _contentHeight - (_viewBottom - _viewTop));
        if (_scroll > maxScroll)
            _scroll = maxScroll;

        GUI.contentColor = Color.white;
        GUI.backgroundColor = Color.white;
        GUI.Label(new Rect(_window.x + 16f, _window.y + _window.height - 28f, _window.width - 32f, 22f), "GAME PAUSED   ·   ~ or Esc close   ·   drag title to move   ·   mouse wheel to scroll");
    }

    private static void PlaceWindow()
    {
        float width = Math.Min(WindowWidth, Screen.width - 48f);
        float height = Math.Min(WindowHeight, Screen.height - 48f);
        if (!_placed)
        {
            _window.width = width;
            _window.height = height;
            _window.x = (Screen.width - width) * 0.5f;
            _window.y = (Screen.height - height) * 0.5f;
            _placed = true;
            return;
        }

        _window.width = width;
        _window.height = height;
        _window.x = Mathf.Clamp(_window.x, 8f, Math.Max(8f, Screen.width - width - 8f));
        _window.y = Mathf.Clamp(_window.y, 8f, Math.Max(8f, Screen.height - height - 8f));
    }

    private static void DrawChrome()
    {
        Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0.02f, 0.05f, 0.78f));
        Fill(new Rect(_window.x - 4f, _window.y - 4f, _window.width + 8f, _window.height + 8f), new Color(0.05f, 0.95f, 1f, 1f));
        Fill(new Rect(_window.x - 2f, _window.y - 2f, _window.width + 4f, _window.height + 4f), new Color(1f, 0.15f, 0.75f, 1f));
        Fill(_window, new Color(0.03f, 0.06f, 0.10f, 0.98f));
        Fill(new Rect(_window.x, _window.y, _window.width, TitleHeight), new Color(0.02f, 0.18f, 0.28f, 1f));
        Fill(new Rect(_window.x, _window.y + TitleHeight, _window.width, 3f), new Color(0.05f, 0.95f, 1f, 1f));
        GUI.contentColor = new Color(0.35f, 1f, 1f, 1f);
        GUI.Label(new Rect(_window.x + 14f, _window.y + 10f, _window.width - 28f, 24f), "DEVELOPER MODE   ·   STAR TRUCKER");
        GUI.contentColor = Color.white;
    }

    private static void Fill(Rect rect, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
    }

    private static void HandleDrag()
    {
        var e = Event.current;
        if (e == null)
            return;

        var title = new Rect(_window.x, _window.y, _window.width, TitleHeight);
        if (e.type == EventType.MouseDown && title.Contains(e.mousePosition))
        {
            _dragging = true;
            _dragOffset = e.mousePosition - new Vector2(_window.x, _window.y);
            e.Use();
        }
        else if (e.type == EventType.MouseUp)
        {
            _dragging = false;
        }
        else if (_dragging && e.type == EventType.MouseDrag)
        {
            _window.x = e.mousePosition.x - _dragOffset.x;
            _window.y = e.mousePosition.y - _dragOffset.y;
            e.Use();
        }
    }

    private static void HandleScroll()
    {
        var e = Event.current;
        if (e == null || e.type != EventType.ScrollWheel || !_window.Contains(e.mousePosition))
            return;

        _scroll = Math.Max(0f, _scroll + (e.delta.y * 18f));
        e.Use();
    }

    private static void DrawSettingsTab()
    {
        var config = SettingsController.Config;
        if (config == null)
        {
            Label("Custom Game Settings are not available yet.");
            return;
        }

        Label("Vanilla presets write the same save fields as Pause > Options > Difficulty.");
        Label("Finance options stay editable here after a new game starts.");

        Section("Truck systems");
        Cycle("Power Consumption", config.m_powerConsumption, v => SettingsController.SetAndNotify(c => c.m_powerConsumption = v));
        Cycle("Consumable Usage", config.m_consumableRate, v => SettingsController.SetAndNotify(c => c.m_consumableRate = v));
        Cycle("Oxygen Usage", config.m_oxygenRate, v => SettingsController.SetAndNotify(c => c.m_oxygenRate = v));
        Cycle("Thruster Efficiency", config.m_thrusterEfficiency, v => SettingsController.SetAndNotify(c => c.m_thrusterEfficiency = v));
        Cycle("Shock Shield", config.m_shockShieldEfficiency, v => SettingsController.SetAndNotify(c => c.m_shockShieldEfficiency = v));
        Cycle("Thermal Insulation", config.m_thermalInsulation, v => SettingsController.SetAndNotify(c => c.m_thermalInsulation = v));
        Cycle("Suit Efficiency", config.m_suitEfficiency, v => SettingsController.SetAndNotify(c => c.m_suitEfficiency = v));

        Section("Damage");
        Cycle("Collision Damage", config.m_collisionDamage, v => SettingsController.SetAndNotify(c => c.m_collisionDamage = v));
        Cycle("Item Damage", config.m_itemDamage, v => SettingsController.SetAndNotify(c => c.m_itemDamage = v));

        Section("Fuel");
        Cycle("Fuel Type", config.m_fuelType, v => SettingsController.SetAndNotify(c => c.m_fuelType = v));
        Cycle("Fuel Cost", config.m_fuelCost, v => SettingsController.SetAndNotify(c => c.m_fuelCost = v));

        Section("Economy");
        Cycle("Job Rewards", config.m_jobRewards, v => SettingsController.SetAndNotify(c => c.m_jobRewards = v));
        Cycle("Job Deductions", config.m_jobDeductions, v => SettingsController.SetAndNotify(c => c.m_jobDeductions = v));
        Cycle("Job Bonuses", config.m_jobBonuses, v => SettingsController.SetAndNotify(c => c.m_jobBonuses = v));
        Cycle("Fines", config.m_fines, v => SettingsController.SetAndNotify(c => c.m_fines = v));
        Cycle("Shop Prices", config.m_shopPrices, v => SettingsController.SetAndNotify(c => c.m_shopPrices = v));
        Cycle("Tolls", config.m_tolls, v => SettingsController.SetAndNotify(c => c.m_tolls = v));
        Cycle("Repair Costs", config.m_repairCosts, v => SettingsController.SetAndNotify(c => c.m_repairCosts = v));

        Section("World");
        Cycle("Docking", config.m_docking, v => SettingsController.SetAndNotify(c => c.m_docking = v));
        Cycle("Salvage Frequency", config.m_salvageFrequency, v => SettingsController.SetAndNotify(c => c.m_salvageFrequency = v));
        Cycle("Traffic", config.m_trafficLevel, v => SettingsController.SetAndNotify(c => c.m_trafficLevel = v));
        Cycle("Speed Cameras", config.m_speedCameras, v => SettingsController.SetAndNotify(c => c.m_speedCameras = v));
        Cycle("Security Checks", config.m_securityChecks, v => SettingsController.SetAndNotify(c => c.m_securityChecks = v));
        Cycle("Weight Checks", config.m_weightChecks, v => SettingsController.SetAndNotify(c => c.m_weightChecks = v));

        Section("Finance (locked by vanilla after new game)");
        Cycle("Starting Balance", config.m_startingBalance, v => SettingsController.SetAndNotify(c => c.m_startingBalance = v, true));
        Label("Starting Balance is stored on the save. Use the Player tab to change current credits.");
        Cycle("Credit Limit", config.m_creditLimit, v => SettingsController.SetAndNotify(c => c.m_creditLimit = v, true));
        Cycle("Repayment Window", config.m_repaymentWindow, v => SettingsController.SetAndNotify(c => c.m_repaymentWindow = v, true));

        Section("Extra numeric rates (saved in MelonPreferences)");
        DrawMultiplier("Fuel consumption", ModConfig.FuelConsumptionMultiplier, 0f, 3f);
        DrawMultiplier("Power cell drain", ModConfig.PowerDrainMultiplier, 0f, 3f);
        DrawMultiplier("Hull / collision damage", ModConfig.HullDamageMultiplier, 0f, 3f);
        DrawMultiplier("Job rewards", ModConfig.JobRewardsMultiplier, 0f, 5f);
        DrawMultiplier("Shop prices", ModConfig.ShopPricesMultiplier, 0f, 5f);
        DrawMultiplier("Repair costs", ModConfig.RepairCostsMultiplier, 0f, 5f);
    }

    private static void DrawTrainerTab()
    {
        Section("Core");
        DrawToggle("Unlimited Fuel", ModConfig.UnlimitedFuel);
        DrawToggle("Unlimited Batteries", ModConfig.UnlimitedBatteries);
        DrawToggle("Unlimited Life Support Oxygen", ModConfig.UnlimitedLifeSupportOxygen);
        DrawToggle("Unlimited Suit Oxygen", ModConfig.UnlimitedSuitOxygen);
        DrawToggle("Unlimited Suit Energy", ModConfig.UnlimitedSuitEnergy);
        DrawToggle("No Hull Damage", ModConfig.NoHullDamage);
        DrawToggle("No Hull Breaches", ModConfig.NoHullBreaches);
        DrawToggle("No Cargo Damage", ModConfig.NoCargoDamage);
        DrawToggle("Instant Repairs", ModConfig.InstantRepairs);
        DrawBatteryRefill();

        Section("Economy and progression");
        DrawToggle("Unlimited Credits", ModConfig.UnlimitedCredits);
        DrawToggle("Unlimited Skill Points", ModConfig.UnlimitedSkillPoints);
        DrawMultiplier("Credits Multiplier", ModConfig.CreditsMultiplier, 0.1f, 10f);
        DrawMultiplier("Experience Multiplier", ModConfig.ExperienceMultiplier, 0.1f, 10f);
        if (Button("Add 1K Credits"))
            TrainerController.AddCredits(1000);
        if (Button("Add 100 Experience"))
            TrainerController.AddXp(100);

        Section("Objects and time");
        DrawToggle("Unlimited Objects Health", ModConfig.UnlimitedObjectsHealth);
        DrawToggle("Unlimited Objects Energy", ModConfig.UnlimitedObjectsEnergy);
        DrawToggle("No Jump Gate Time Passing", ModConfig.NoJumpGateTimePassing);
        DrawMultiplier("Time Scale", ModConfig.TimeScale, 0.1f, 5f);
        DrawMultiplier("Game Speed %", ModConfig.SlowdownPercent, 5f, 100f);
    }

    private static void DrawPlayerTab()
    {
        var player = GameAccess.Player;
        Label($"Credits: {BankManager.credits:N0}");
        Label(player == null
            ? "Player data is not loaded."
            : $"XP: {player.xp:N0}   Level: {player.currentLevel}   Unused skill points: {player.skillPointsAvailable}   Spent: {player.skillPointsSpent}   Earned: {player.totalSkillPointsEarned}");

        Section("Credits");
        _creditsField = TextField(_creditsField);
        if (Button("Set Credits") && long.TryParse(_creditsField, out var credits))
            TrainerController.SetCredits(credits);
        if (Button("Add 1K"))
            TrainerController.AddCredits(1000);
        if (Button("Add 10K"))
            TrainerController.AddCredits(10000);

        Section("Experience");
        _xpField = TextField(_xpField);
        if (Button("Set XP") && long.TryParse(_xpField, out var xp))
            TrainerController.SetXp(xp);
        if (Button("Add 100 XP"))
            TrainerController.AddXp(100);
        if (Button("Add 1000 XP"))
            TrainerController.AddXp(1000);

        Section("Skill points");
        Label("Spent");
        _spentField = TextField(_spentField);
        if (Button("Set Skill Points Spent") && int.TryParse(_spentField, out var spent))
            TrainerController.SetSkillPointsSpent(spent);

        Label("Total earned (raises XP until the earned total matches)");
        _earnedField = TextField(_earnedField);
        if (Button("Set Total Skill Points Earned") && int.TryParse(_earnedField, out var earned))
            TrainerController.SetSkillPointsEarned(earned);

        Label("Unused");
        _unusedField = TextField(_unusedField);
        if (Button("Set Unused Skill Points") && int.TryParse(_unusedField, out var unused))
            TrainerController.RefillUnusedSkillPoints(unused);

        if (Button("Refresh values from game"))
            RefreshPlayerFields();
    }

    private static void DrawTruckTab()
    {
        var fuel = GameAccess.Fuel;
        var life = GameAccess.LifeSupport;
        var hull = GameAccess.Hull;
        var suit = GameAccess.Suit;
        var tweakers = GameAccess.Tweakers;

        Label(fuel == null || tweakers == null ? "Fuel: truck not loaded" : $"Fuel: {fuel.fuelAmount} / {tweakers.maxFuelCapacity}");
        Label(Batteries.Summary);
        Label(life == null ? "Cabin oxygen: truck not loaded" : $"Cabin oxygen: {life.oxygenLitres:0} L");
        Label(hull == null ? "Hull: truck not loaded" : $"Hull integrity: {hull.IntegrityPercentage:P0}   Active breaches: {hull.activeBreaches}");
        Label(suit == null ? "Suit: not loaded" : $"Suit air: {suit.airAmount:P0}   Suit energy: {suit.chargeAmount:P0}");

        Section("Handling multipliers");
        DrawMultiplier("Thrust", ModConfig.ThrustMultiplier, 0.25f, 5f);
        DrawMultiplier("Braking", ModConfig.BrakeMultiplier, 0.25f, 5f);
        DrawMultiplier("Max Speed", ModConfig.MaxSpeedMultiplier, 0.25f, 5f);

        Section("Repairs");
        DrawToggle("Instant Repairs", ModConfig.InstantRepairs);
        if (Button("Repair hull and breaches now"))
            TrainerController.RepairTruck();
        if (Button("Refill fuel, oxygen, and suit"))
        {
            bool fuelWas = ModConfig.UnlimitedFuel.Value;
            bool o2Was = ModConfig.UnlimitedLifeSupportOxygen.Value;
            bool suitO2Was = ModConfig.UnlimitedSuitOxygen.Value;
            bool suitPowerWas = ModConfig.UnlimitedSuitEnergy.Value;
            ModConfig.UnlimitedFuel.Value = true;
            ModConfig.UnlimitedLifeSupportOxygen.Value = true;
            ModConfig.UnlimitedSuitOxygen.Value = true;
            ModConfig.UnlimitedSuitEnergy.Value = true;
            TrainerController.Tick(0f);
            ModConfig.UnlimitedFuel.Value = fuelWas;
            ModConfig.UnlimitedLifeSupportOxygen.Value = o2Was;
            ModConfig.UnlimitedSuitOxygen.Value = suitO2Was;
            ModConfig.UnlimitedSuitEnergy.Value = suitPowerWas;
        }
        DrawBatteryRefill();
    }

    private static string _batteryStatus = "";

    private static void DrawBatteryRefill()
    {
        if (Button("Refill all batteries"))
        {
            int found = Batteries.RefillAll(out int charged);
            _batteryStatus = found == 0 ? "No batteries found in the truck."
                : charged == 0 ? $"All {found} batteries were already full."
                : $"Refilled {charged} of {found} batteries. All are now full.";
            MelonLogger.Msg(_batteryStatus);
        }
        if (_batteryStatus.Length > 0)
            Label(_batteryStatus);
    }

    private static void DrawTimeTab()
    {
        Label(GalacticTime.ready ? $"Galactic time: {GalacticTime.dateAndTime}" : "Galactic time is not ready.");
        DrawMultiplier("Time Scale", ModConfig.TimeScale, 0.1f, 5f);
        DrawMultiplier("Slowdown %", ModConfig.SlowdownPercent, 5f, 100f);
        DrawToggle("No Jump Gate Time Passing", ModConfig.NoJumpGateTimePassing);

        Section("Advance / rewind");
        if (Button("Rewind 10 Minutes"))
            TrainerController.SkipMinutes(-10f);
        if (Button("Advance 10 Minutes"))
            TrainerController.SkipMinutes(10f);
        if (Button("Rewind 1 Hour"))
            TrainerController.SkipMinutes(-60f);
        if (Button("Advance 1 Hour"))
            TrainerController.SkipMinutes(60f);

        if (Button("Reset time scale to 1.0"))
        {
            ModConfig.TimeScale.Value = 1f;
            ModConfig.SlowdownPercent.Value = 100f;
            Time.timeScale = 1f;
            ModConfig.Save();
        }
    }

    private static void DrawItemsTab()
    {
        ItemSpawner.EnsureLoaded();
        Label("Search by item name or id. Click an item to spawn it in the truck / airlock.");
        Label(ItemSpawner.Status);

        string previousSearch = _itemSearch;
        _itemSearch = TextField(_itemSearch);
        if (!string.Equals(previousSearch, _itemSearch, StringComparison.Ordinal))
            _scroll = 0f;

        if (Button("Refresh item list"))
            ItemSpawner.Refresh();

        int shown = 0;
        var items = ItemSpawner.CachedItems;
        for (int i = 0; i < items.Count; i++)
        {
            var item = items[i];
            if (!ItemSpawner.Matches(item, _itemSearch))
                continue;

            shown++;
            string label = item.DisplayName;
            if (!string.IsNullOrEmpty(item.Id) && !string.Equals(item.DisplayName, item.Id, StringComparison.OrdinalIgnoreCase))
                label += "   [" + item.Id + "]";
            if (item.QuestItem)
                label += "   · quest";

            if (ItemButton(item, label))
                ItemSpawner.Spawn(item);
        }

        if (shown == 0)
            Label(items.Count == 0 ? "No items are available yet." : "No items match that search.");
        else
            Label(shown + " matching items");
    }

    private static void DrawNavDebugTab()
    {
        Label("Overlays stay on screen after this menu closes.");
        Label(NavDebug.Status);

        Section("World overlays");
        NavToggle("Road splines (cyan)", ref NavDebug.ShowRoads);
        NavToggle("Nav links and direction (yellow two-way, orange one-way)", ref NavDebug.ShowLinks);
        NavToggle("Include small vehicle and drone roads", ref NavDebug.AllLayers);
        NavToggle("NPC paths and targets (red)", ref NavDebug.ShowNpc);
        NavToggle("Obstacles", ref NavDebug.ShowObstacles);
        NavToggle("Hitboxes for truck, trailer, and bay zones", ref NavDebug.ShowHitboxes);
        NavToggle("Trip-Cruse-Control planned route (green)", ref NavDebug.ShowRoute);
        NavToggle("Trail actually driven (magenta)", ref NavDebug.ShowTrail);
        NavToggle("Live NPC readout", ref NavDebug.ShowReadout);
        Label($"Draw range: {NavDebug.Range:0} m");
        var rect = NextRect(LabelHeight);
        if (IsVisible(rect))
            NavDebug.Range = GUI.HorizontalSlider(rect, NavDebug.Range, 300f, 5000f);

        Section("Tools");
        bool off = NavDebug.TrafficOff;
        bool next = off;
        NavToggle("Disable NPC traffic", ref next);
        if (next != off)
            NavDebug.SetTrafficOff(next);
        if (Button(NavDebug.Recording ? "Stop recording trip log" : "Start recording trip log (CSV)"))
            NavDebug.ToggleRecording();
        if (Button("Clear driven trail"))
            NavDebug.ClearTrail();
        if (Button("Try the game's built-in DevUI"))
            NavDebug.CheckDevUI();

        Section("Nearest NPC");
        foreach (var line in NavDebug.Readout())
            Label(line);
    }

    private static void DrawSplashTab()
    {
        Label("Changes here apply the next time the game starts.");

        Section("Startup splash screen");
        DrawToggle("Show custom splash screen", ModConfig.CustomSplashEnabled);
        Cycle("Position relative to the studio logos", ModConfig.CustomSplashPosition.Value, v =>
        {
            ModConfig.CustomSplashPosition.Value = v;
            ModConfig.Save();
        });
        Label(!ModConfig.CustomSplashEnabled.Value
            ? "Order: studio logos only"
            : ModConfig.CustomSplashPosition.Value == SplashPosition.Before
                ? "Order: custom image, then studio logos"
                : "Order: studio logos, then custom image");

        Section("Image");
        var image = CustomSplash.Image;
        if (CustomSplash.Problem.Length > 0)
            Label(CustomSplash.Problem + (image != null ? " Using the built-in image." : ""));
        if (image != null)
        {
            Label($"{CustomSplash.Source}   ·   {image.width} x {image.height}");
            var rect = NextRect(Math.Min(360f, _width * 9f / 16f));
            rect.width = Math.Min(_width, rect.height * 16f / 9f);
            if (IsVisible(rect))
            {
                Fill(rect, Color.black);
                GUI.DrawTexture(rect, image, ScaleMode.ScaleToFit, true);
            }
        }
        else
            Label("The splash image could not be loaded. See the MelonLoader log for details.");

        Label("To use another picture, set CustomSplashImage in UserData/DeveloperMode.cfg to a JPG or PNG path.");
    }

    private static void NavToggle(string label, ref bool value)
    {
        var rect = NextRect(ControlHeight);
        if (IsVisible(rect))
            value = GUI.Toggle(rect, value, label);
    }

    private static void Section(string title)
    {
        _cursorY += 8f;
        Label(title);
    }

    private static void Label(string text)
    {
        var rect = NextRect(LabelHeight);
        if (IsVisible(rect))
            GUI.Label(rect, text);
    }

    private static bool Button(string text)
    {
        var rect = NextRect(ControlHeight);
        return IsVisible(rect) && GUI.Button(rect, text);
    }

    private static bool ItemButton(SpawnableItem item, string text)
    {
        var rect = NextRect(ItemRowHeight);
        if (!IsVisible(rect))
            return false;

        bool clicked = GUI.Button(rect, "");
        DrawThumbnail(new Rect(rect.x + 3f, rect.y + 2f, ItemIconSize, ItemIconSize), item != null ? item.Thumbnail : null);
        GUI.Label(new Rect(rect.x + ItemIconSize + 10f, rect.y + 11f, rect.width - ItemIconSize - 16f, LabelHeight), text);
        return clicked;
    }

    private static void DrawThumbnail(Rect rect, Sprite sprite)
    {
        Fill(rect, new Color(0.06f, 0.12f, 0.18f, 1f));
        if (sprite == null)
            return;

        bool grouped = false;
        try
        {
            Texture2D texture = sprite.texture;
            if (texture == null || texture.width <= 0 || texture.height <= 0)
                return;

            Rect textureRect;
            try
            {
                textureRect = sprite.textureRect;
            }
            catch
            {
                GUI.DrawTexture(rect, texture, ScaleMode.ScaleToFit, true);
                return;
            }

            if (textureRect.width <= 0f || textureRect.height <= 0f)
            {
                GUI.DrawTexture(rect, texture, ScaleMode.ScaleToFit, true);
                return;
            }

            bool fullTexture =
                textureRect.x <= 0.5f &&
                textureRect.y <= 0.5f &&
                textureRect.width >= texture.width - 0.5f &&
                textureRect.height >= texture.height - 0.5f;
            if (fullTexture)
            {
                GUI.DrawTexture(rect, texture, ScaleMode.ScaleToFit, true);
                return;
            }

            float scaleX = rect.width / textureRect.width;
            float scaleY = rect.height / textureRect.height;
            float drawX = -textureRect.x * scaleX;
            float drawY = -(texture.height - textureRect.y - textureRect.height) * scaleY;
            GUI.BeginGroup(rect, GUIContent.none, GUIStyle.none);
            grouped = true;
            GUI.DrawTexture(
                new Rect(drawX, drawY, texture.width * scaleX, texture.height * scaleY),
                texture);
            GUI.EndGroup();
            grouped = false;
        }
        catch (Exception ex)
        {
            if (grouped)
            {
                try
                {
                    GUI.EndGroup();
                }
                catch
                {
                }
            }

            string message = ex.GetType().Name + ": " + ex.Message;
            if (_lastThumbnailError != message)
            {
                _lastThumbnailError = message;
                MelonLogger.Warning("Item thumbnail draw failed: " + ex);
            }
        }
    }

    private static string TextField(string value)
    {
        var rect = NextRect(ControlHeight);
        return IsVisible(rect) ? GUI.TextField(rect, value ?? "") : value;
    }

    private static void DrawToggle(string label, MelonPreferences_Entry<bool> entry)
    {
        var rect = NextRect(ControlHeight);
        if (!IsVisible(rect))
            return;

        bool next = GUI.Toggle(rect, entry.Value, label);
        if (next == entry.Value)
            return;
        entry.Value = next;
        ModConfig.Save();
        MelonLogger.Msg($"{label}: {(next ? "enabled" : "disabled")}");
    }

    private static void DrawMultiplier(string label, MelonPreferences_Entry<float> entry, float min, float max)
    {
        Label($"{label}: {entry.Value:0.00}");
        var rect = NextRect(LabelHeight);
        if (!IsVisible(rect))
            return;

        float next = GUI.HorizontalSlider(rect, entry.Value, min, max);
        if (Math.Abs(next - entry.Value) < 0.001f)
            return;
        entry.Value = next;
        ModConfig.Save();
    }

    private static void Cycle<T>(string label, T current, Action<T> setter) where T : Enum
    {
        var row = NextRect(ControlHeight);
        if (!IsVisible(row))
            return;

        GUI.Label(new Rect(row.x, row.y, row.width - 78f, row.height), $"{label}: {current}");
        if (GUI.Button(new Rect(row.x + row.width - 74f, row.y, 34f, row.height), "<"))
            setter(Step(current, -1));
        if (GUI.Button(new Rect(row.x + row.width - 36f, row.y, 34f, row.height), ">"))
            setter(Step(current, 1));
    }

    private static void ApplyOverlayFonts()
    {
        var skin = GUI.skin;
        if (skin == null)
            return;

        _labelFont = skin.label.fontSize;
        _buttonFont = skin.button.fontSize;
        _toggleFont = skin.toggle.fontSize;
        _textFieldFont = skin.textField.fontSize;
        _boxFont = skin.box.fontSize;
        skin.label.fontSize = OverlayFontSize;
        skin.button.fontSize = OverlayFontSize;
        skin.toggle.fontSize = OverlayFontSize;
        skin.textField.fontSize = OverlayFontSize;
        skin.box.fontSize = OverlayFontSize;
        _fontsApplied = true;
    }

    private static void RestoreOverlayFonts()
    {
        if (!_fontsApplied)
            return;

        var skin = GUI.skin;
        if (skin != null)
        {
            skin.label.fontSize = _labelFont;
            skin.button.fontSize = _buttonFont;
            skin.toggle.fontSize = _toggleFont;
            skin.textField.fontSize = _textFieldFont;
            skin.box.fontSize = _boxFont;
        }

        _fontsApplied = false;
    }

    private static Rect NextRect(float height)
    {
        var rect = new Rect(_left, _cursorY, _width, height);
        _cursorY += height + 2f;
        return rect;
    }

    private static bool IsVisible(Rect rect)
    {
        return rect.yMax >= _viewTop && rect.y <= _viewBottom;
    }

    private static T Step<T>(T current, int delta) where T : Enum
    {
        var values = (T[])Enum.GetValues(typeof(T));
        int index = Array.IndexOf(values, current);
        if (index < 0)
            index = 0;
        index = (index + delta + values.Length) % values.Length;
        return values[index];
    }

    private static void RefreshPlayerFields()
    {
        try
        {
            _creditsField = BankManager.credits.ToString();
            var player = GameAccess.Player;
            if (player == null)
                return;
            _xpField = player.xp.ToString();
            _spentField = player.skillPointsSpent.ToString();
            _earnedField = player.totalSkillPointsEarned.ToString();
            _unusedField = player.skillPointsAvailable.ToString();
        }
        catch
        {
            // Overlay can open before player data exists.
        }
    }
}
