using System;
using MelonLoader;
using UnityEngine;

namespace TripCruseControl;

public class TripCruseControlMod : MelonMod
{
    private float _outOfGame, _ready;

    public override void OnInitializeMelon()
    {
        ModConfig.Init();
        LoggerInstance.Msg("Trip-Cruse-Control 2.4.7 loaded. Press " + ModConfig.ActivateKeyCode + " to plan, pause, or resume a trip. " + ModConfig.HudOptionsKey.Value + " opens HUD options. " + ModConfig.DebugKey.Value + " toggles the debug panel.");
        LoggerInstance.Msg("Fee: " + ModConfig.FeeLabel + ". Edit UserData/TripCruseControl.cfg to change it.");
    }

    public override void OnUpdate()
    {
        try
        {
            Controls.Tick();
            bool popupOpen = PopupGui.Visible;
            PopupGui.Tick();
            float udt = Time.unscaledDeltaTime;

            if (!GameAccess.InSave)
            {
                _ready = 0f;
                if (TripController.State != TripState.Warping) ControlHelp.Restore();
                if (GameAccess.Warping || TripController.State == TripState.Warping) { TripController.Tick(); return; }
                _outOfGame += udt;
                if (_outOfGame > 10f) { PopupGui.Close(); if (TripController.Active) TripController.End(); JobTrip.Reset(); Destinations.Clear(); }
                return;
            }
            _outOfGame = 0f;
            _ready += udt;
            Hud.Tick();
            if (_ready > 5f && !GameAccess.Warping) JobTrip.Tick(udt);
            TripController.Tick();
            if (_ready > 5f) { StoryJobs.TickOffer(udt); Destinations.Tick(udt); }

            if (popupOpen || PopupGui.Visible) return;
            if (Input.GetKeyDown(ModConfig.HudOptionsKey.Value) && !GameAccess.GamePaused)
            {
                PopupGui.OpenHudOptions();
                return;
            }
            if (Input.GetKeyDown(ModConfig.ActivateKeyCode) && !GameAccess.GamePaused)
            {
                bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                if (shift && TripController.State == TripState.Paused) PopupGui.OpenPaused();
                else if (!GameAccess.Warping || TripController.Active) TripController.Hotkey();
                return;
            }

            if (JobTrip.PendingOffer != null && !TripController.Active && !GameAccess.GamePaused && !GameAccess.Warping)
            {
                var t = GameAccess.Truck;
                if (t != null && !t.IsDocked && GameAccess.Seated && !Pilot.DockingActive)
                {
                    string id = JobTrip.PendingOffer;
                    JobTrip.PendingOffer = null;
                    PopupGui.Open(id);
                }
            }
        }
        catch (Exception ex) { Log.Error("Update", ex); }
    }

    public override void OnLateUpdate()
    {
        PopupSession.Hold();
        Pilot.Apply();
    }

    public override void OnGUI()
    {
        Hud.Draw();
        PopupGui.Draw();
    }

    // Scenes unload during jumps, so the trip itself is kept.
    public override void OnSceneWasUnloaded(int buildIndex, string sceneName)
    {
        if (PopupGui.Visible) PopupGui.Close();
        PathBuilder.Invalidate();
        SpeedLimits.Invalidate();
        GameAccess.ClearCache();
    }

    public override void OnApplicationQuit() { PopupGui.Close(); ModConfig.Save(); }
    public override void OnDeinitializeMelon() { ControlHelp.Restore(); PopupGui.Close(); ModConfig.Save(); }
}
