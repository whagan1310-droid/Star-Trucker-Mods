using System;
using System.Collections.Generic;
using UnityEngine;

namespace TripCruseControl;

internal static class PopupGui
{
    public static bool Visible;
    private static bool _paused, _travel, _scale, _hudOnly, _auto, _highway, _hitched;
    public static bool ScaleOpen => Visible && _scale;
    private static List<JobTripInfo> _jobs = new List<JobTripInfo>();
    private static int _job, _route;
    private static List<RoutePlan> _plans = new List<RoutePlan>();
    private static Action _pending;
    private static float _opened;

    public static JobTripInfo Job => _job < _jobs.Count ? _jobs[_job] : null;
    public static List<RoutePlan> Plans => _plans;

    public static void Open(string jobId)
    {
        _jobs = new List<JobTripInfo>();
        _job = 0;
        foreach (var q in JobTrip.ActiveJobs())
        {
            if (q.questId == jobId) _job = _jobs.Count;
            _jobs.Add(JobTrip.Read(q));
        }
        if (_jobs.Count == 0) { Hud.Toast("Accept a freight job, or unhitch the trailer to pick a destination.", 5f); return; }
        _auto = ModConfig.AutoPickup.Value; _highway = ModConfig.HighwayOnly.Value;
        _paused = false; _travel = false; _scale = false; _hudOnly = false;
        Replan();
        Show();
    }

    public static void OpenPaused() { _paused = true; _travel = false; _scale = false; _hudOnly = false; Show(); }

    public static void OpenScale() { _paused = false; _travel = false; _scale = true; _hudOnly = false; Show(); }

    public static void OpenTravel(bool fromPlanner)
    {
        if (!DestinationGui.Prepare(fromPlanner)) { Hud.Toast("No destinations could be found from here.", 4f); return; }
        _paused = false; _travel = true; _scale = false; _hudOnly = false;
        Show();
    }

    public static void OpenHudOptions()
    {
        _paused = false; _travel = false; _scale = false; _hudOnly = true;
        Show();
        HudOptions.Show();
    }

    public static void BackToPlanner() { _travel = false; Replan(); }

    private static void Show() { Visible = true; AutoDockLink.HoldPopup(true); _opened = Time.realtimeSinceStartup; _pending = null; PopupSession.Begin(); }

    public static void Close()
    {
        if (!Visible) return;
        HudOptions.Close();
        Visible = false;
        _scale = false;
        _hudOnly = false;
        PopupSession.End();
        AutoDockLink.HoldPopup(Destinations.Holding);
    }

    private static void Replan()
    {
        _plans = new List<RoutePlan>(); _route = 0;
        var j = Job;
        if (j == null || !j.Supported) return;
        _hitched = j.Hitched;
        _plans = RoutePlanner.Plan(j, _auto);
    }

    public static void SetStoryJobs(bool on)
    {
        ModConfig.StoryJobs.Value = on;
        ModConfig.Save();
        Log.Info("Story jobs turned " + (on ? "on." : "off."));
        string keep = Job?.Id;
        var jobs = new List<JobTripInfo>();
        int pick = 0;
        foreach (var q in JobTrip.ActiveJobs())
        {
            if (q.questId == keep) pick = jobs.Count;
            jobs.Add(JobTrip.Read(q));
        }
        if (jobs.Count == 0) { Close(); return; }
        _jobs = jobs; _job = pick;
        Replan();
    }

    public static void Tick()
    {
        if (_pending != null) { var p = _pending; _pending = null; p(); }
        DestinationGui.Tick();
        if (!Visible) return;
        PopupSession.Hold();
        if (HudOptions.Open)
        {
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(ModConfig.ActivateKeyCode) || Input.GetKeyDown(ModConfig.HudOptionsKey.Value)) HudOptions.Close();
            if (_hudOnly && !HudOptions.Open) Close();
            return;
        }
        if (_hudOnly) { Close(); return; }
        if (!_scale && Input.GetKeyDown(ModConfig.HudOptionsKey.Value)) { HudOptions.Show(); return; }
        if (_scale)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) AnswerScale(false);
            return;
        }
        if (Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
        if (Time.realtimeSinceStartup - _opened > 0.3f && Input.GetKeyDown(ModConfig.ActivateKeyCode))
        {
            if (_paused) { Close(); TripController.Resume(); } else Close();
        }
    }

    public static bool Approve(int route, bool auto, bool highway)
    {
        if (Job == null || route >= _plans.Count) return false;
        var plan = _plans[route]; var job = Job;
        if (!GameAccess.CanAfford(plan.Total)) return false;
        if (!_hitched && !job.StoryTravel) ModConfig.AutoPickup.Value = auto;
        ModConfig.HighwayOnly.Value = highway;
        ModConfig.Save();
        Close();
        return TripController.Start(job, plan, auto, highway);
    }

    public static void Draw()
    {
        if (!Visible) return;
        PopupSession.Hold();
        Ui.Begin();
        try { if (HudOptions.Open) HudOptions.Draw(); else if (_scale) DrawScale(); else if (_paused) DrawPaused(); else if (_travel) DestinationGui.Draw(); else DrawPlanner(); }
        catch (Exception ex) { Log.Error("Popup", ex); }
        finally { Ui.End(); }
    }

    private static void AnswerScale(bool go)
    {
        Close();
        TripController.AnswerScale(go);
    }

    private static void DrawScale()
    {
        var r = new Rect(Ui.W / 2f - 240f, Ui.H / 2f - 110f, 480f, 220f);
        Ui.Box(r);
        float x = r.x + 20f, y = r.y + 16f, w = r.width - 40f;
        Ui.Label(new Rect(x, y, w, 28f), "GO TO SCALE", Ui.Title, 22); y += 40f;
        Ui.Label(new Rect(x, y, w, 48f), "The scale is requesting a weigh-in. Divert cruise to the scale, then continue the trip?", Ui.Text, 16);
        float by = r.yMax - 56f;
        if (Ui.Button(new Rect(x, by, 210f, 38f), "Yes", true)) _pending = () => AnswerScale(true);
        if (Ui.Button(new Rect(x + 230f, by, 210f, 38f), "No")) _pending = () => AnswerScale(false);
    }

    private static void DrawPaused()
    {
        var r = new Rect(Ui.W / 2f - 260f, Ui.H / 2f - 120f, 520f, 240f);
        Ui.Box(r);
        float x = r.x + 20f, y = r.y + 16f, w = r.width - 40f;
        bool gave = TripController.State == TripState.GaveUp;
        Ui.Label(new Rect(x, y, w, 26f), gave ? "AUTOPILOT STOPPED" : "TRIP PAUSED", Ui.Title, 20);
        if (Ui.Button(new Rect(x + w - 130f, y, 130f, 28f), "HUD options")) HudOptions.Show();
        y += 36f;
        Ui.Label(new Rect(x, y, w, 44f), TripController.Reason, Ui.Text, 16); y += 48f;
        string note = gave ? (TripController.Refunded > 0 ? $"Refunded {GameAccess.Money(TripController.Refunded)} for the part not driven." : "No refund was due.")
            : TripController.Plan != null && TripController.Plan.Fee > 0 ? "Cancelling the trip does not refund the fee." : "";
        Ui.Label(new Rect(x, y, w, 40f), note, Ui.Muted);
        float by = r.yMax - 56f;
        if (Ui.Button(new Rect(x, by, 230f, 38f), (gave ? "Try again" : "Resume") + " (" + ModConfig.ActivateKeyCode + ")", true)) _pending = () => { Close(); TripController.Resume(); };
        if (Ui.Button(new Rect(x + 250f, by, 230f, 38f), gave ? "End trip" : "Cancel trip")) _pending = () => { Close(); TripController.Cancel(); };
    }

    private static void DrawPlanner()
    {
        var j = Job;
        var r = new Rect(Ui.W / 2f - 450f, Ui.H / 2f - 360f, 900f, 720f);
        Ui.Box(r);
        float x = r.x + 22f, y = r.y + 14f, w = r.width - 44f;
        Ui.Label(new Rect(x, y, w, 28f), "TRIP CRUSE CONTROL", Ui.Title, 22);
        if (_jobs.Count > 1 && Ui.Button(new Rect(r.xMax - 182f, y, 160f, 28f), $"Next job ({_job + 1}/{_jobs.Count})"))
            _pending = () => { _job = (_job + 1) % _jobs.Count; Replan(); };
        if (!Destinations.Towing && Ui.Button(new Rect(r.xMax - (_jobs.Count > 1 ? 312f : 142f), y, 120f, 28f), "Travel"))
            _pending = () => OpenTravel(true);
        float hx = r.xMax - 22f - (_jobs.Count > 1 ? 170f : 0f) - (!Destinations.Towing ? 130f : 0f) - 130f;
        if (Ui.Button(new Rect(hx, y, 130f, 28f), "HUD options")) HudOptions.Show();
        y += 38f;
        bool profit = j.Story == null || j.Payout > 0;
        Ui.Label(new Rect(x, y, w - 180f, 24f), j.Name + (j.Supported && profit ? "    " + GameAccess.Money(j.Payout) : ""), Ui.Text, 18);
        bool story = ModConfig.StoryJobs.Value;
        if (Ui.Button(new Rect(r.xMax - 182f, y - 2f, 160f, 26f), story ? "Story jobs: On" : "Story jobs: Off", story)) _pending = () => SetStoryJobs(!story);
        y += 28f;

        float by = r.yMax - 58f;
        if (!j.Supported || _plans.Count == 0)
        {
            Ui.Label(new Rect(x, y + 10f, w, 80f), !j.Supported ? j.Unsupported : "No open route to " + GameAccess.SectorLabel(j.DropSector) + " was found.", Ui.Warn, 16);
            if (j.StoryOff && !story)
            {
                if (Ui.Button(new Rect(x, by, 240f, 40f), "Turn on story jobs", true)) _pending = () => SetStoryJobs(true);
                if (Ui.Button(new Rect(x + 255f, by, 200f, 40f), "Close")) _pending = Close;
            }
            else if (Ui.Button(new Rect(x, by, 200f, 40f), "Close")) _pending = Close;
            return;
        }

        string due = !j.HasDeadline ? "No deadline" : j.Jit ? $"Just in Time {GameAccess.Clock(j.WindowBegin)}-{GameAccess.Clock(j.WindowEnd)}" : "Due " + GameAccess.Clock(j.WindowEnd);
        string where = GameAccess.SectorLabel(j.DropSector) + (j.DropBay.Length > 0 ? " bay " + j.DropBay : "");
        if (j.StoryTravel) Ui.Label(new Rect(x, y, w, 22f), j.Story.Summary, Ui.Muted, 14);
        else if (j.Story != null && j.Story.Kind == StoryKind.Pickup) Ui.Label(new Rect(x, y, w, 22f), $"{j.CargoName} pickup in {where}    {j.CargoNote}", Ui.Muted, 14);
        else Ui.Label(new Rect(x, y, w, 22f), $"{j.CargoName} to {where}    {due}    {j.CargoNote}", Ui.Muted, 14);
        y += 32f;

        // Per-job choices.
        Ui.Label(new Rect(x, y + 5f, 70f, 22f), j.StoryTravel ? "Trip" : "Pickup", Ui.Muted);
        if (j.StoryTravel) Ui.Label(new Rect(x + 70f, y + 5f, 280f, 22f), "Hands back control on arrival", Ui.Good);
        else if (_hitched) Ui.Label(new Rect(x + 70f, y + 5f, 250f, 22f), "Trailer hitched", Ui.Good);
        else
        {
            if (Ui.Button(new Rect(x + 70f, y, 120f, 30f), "Auto", _auto)) _auto = true;
            if (Ui.Button(new Rect(x + 195f, y, 120f, 30f), "Manual", !_auto)) _auto = false;
        }
        Ui.Label(new Rect(x + 360f, y + 5f, 70f, 22f), "Driving", Ui.Muted);
        if (Ui.Button(new Rect(x + 430f, y, 130f, 30f), "Full auto", !_highway)) _highway = false;
        if (Ui.Button(new Rect(x + 565f, y, 150f, 30f), "Highway only", _highway)) _highway = true;
        y += 44f;

        // Route cards.
        float cw = (w - 20f) / 3f;
        for (int i = 0; i < _plans.Count; i++)
        {
            var p = _plans[i];
            var c = new Rect(x + i * (cw + 10f), y, cw, 128f);
            if (Ui.Button(c, "", i == _route)) _route = i;
            float cx = c.x + 10f, cy = c.y + 8f, iw = cw - 20f;
            Ui.Label(new Rect(cx, cy, iw, 22f), p.Title, i == _route ? Color.white : Ui.Title, 16); cy += 26f;
            Ui.Label(new Rect(cx, cy, iw, 20f), $"Arrive {GameAccess.Clock(p.Arrival)} ({GameAccess.Duration(p.TotalMin)})", p.Late ? Ui.Bad : Ui.Text, 14); cy += 22f;
            Ui.Label(new Rect(cx, cy, iw, 20f), $"{p.Jumps} jumps, {p.Dist / 1000f:0.0} km", Ui.Text, 14); cy += 22f;
            Ui.Label(new Rect(cx, cy, iw, 20f), "Cost " + GameAccess.Money(p.Total), Ui.Text, 14); cy += 22f;
            long net = p.Net(j.Payout);
            if (profit) Ui.Label(new Rect(cx, cy, iw, 20f), "Net profit " + GameAccess.Money(net), net >= 0 ? Ui.Good : Ui.Bad, 14);
        }
        y += 142f;

        var s = _plans[Mathf.Clamp(_route, 0, _plans.Count - 1)];
        float lw = 500f, ly = y;
        Ui.Label(new Rect(x, ly, lw, 22f), "ROUTE", Ui.Title); ly += 24f;
        Ui.Label(new Rect(x, ly, lw, 60f), s.PathText, Ui.Text); ly += s.PathText.Length > 120 ? 62f : s.PathText.Length > 60 ? 44f : 26f;
        Ui.Label(new Rect(x, ly, lw, 22f), $"Driving {GameAccess.Duration(s.DriveMin)}, jumps {GameAccess.Duration(s.WarpMin)}" + (s.WaitMin > 0.5f ? $", waiting {GameAccess.Duration(s.WaitMin)}" : ""), Ui.Muted, 14); ly += 22f;
        Ui.Label(new Rect(x, ly, lw, 22f), $"Fuel use about {s.FuelUsed:0} L" + (s.SpeedScale < 0.99f ? $", cruising at {s.SpeedScale:P0} speed" : ""), Ui.Muted, 14); ly += 30f;
        Ui.Label(new Rect(x, ly, lw, 22f), "STOPS", Ui.Title); ly += 24f;
        if (s.Stops.Count == 0) { Ui.Label(new Rect(x, ly, lw, 22f), "None needed", Ui.Muted, 14); ly += 22f; }
        foreach (var st in s.Stops) { Ui.Label(new Rect(x, ly, lw, 22f), st.Label + (st.BeforePickup && !j.StoryTravel ? " (before pickup)" : ""), Ui.Text, 14); ly += 22f; }
        ly += 8f;
        var seen = new HashSet<string>();
        foreach (var wn in s.Warnings)
        {
            if (!seen.Add(wn) || ly > by - 50f) continue;
            Ui.Label(new Rect(x, ly, lw, 38f), "! " + wn, s.Late && seen.Count == 1 ? Ui.Bad : Ui.Warn, 14); ly += wn.Length > 62 ? 38f : 22f;
        }

        // Itemized bill.
        float bx = x + lw + 30f, bw = w - lw - 30f, ry = y;
        Ui.Label(new Rect(bx, ry, bw, 22f), "BILL", Ui.Title); ry += 26f;
        void Row(string n, long v, Color c) { Ui.Label(new Rect(bx, ry, bw, 22f), n, c, 14); Ui.Label(new Rect(bx, ry, bw, 22f), GameAccess.Money(v), c, 14, TextAnchor.UpperRight); ry += 22f; }
        Row("Service fee (" + (j.UsesTravelFee ? ModConfig.TravelFeeLabel : ModConfig.FeeLabel) + ")", s.Fee, Ui.Text);
        Row("Gate tolls", s.Tolls, Ui.Text);
        Row("Fuel", s.FuelCost, Ui.Text);
        Row("Supplies", s.SupplyCost, Ui.Text);
        if (s.DockCost > 0) Row("Auto docking", s.DockCost, Ui.Text);
        Ui.Fill(new Rect(bx, ry + 2f, bw, 1f), Ui.Muted); ry += 6f;
        Row("Total", s.Total, Ui.Title); ry += 8f;
        if (profit)
        {
            Row("Job payout", j.Payout, Ui.Muted);
            if (s.Penalty > 0) Row("Late penalty", -s.Penalty, Ui.Bad);
            Row("Net profit", s.Net(j.Payout), s.Net(j.Payout) >= 0 ? Ui.Good : Ui.Bad);
        }
        ry += 8f;
        Ui.Label(new Rect(bx, ry, bw, 80f), "The fee is charged now. The game charges tolls, fuel, and supplies when used. If the autopilot gives up, the undriven share of the fee is refunded.", Ui.Muted, 12);

        bool afford = GameAccess.CanAfford(s.Total);
        var truck = GameAccess.Truck;
        bool docked = truck != null && truck.IsDocked;
        string block = !afford ? $"You need {GameAccess.Money(s.Total)} available to approve this trip." : docked ? "Undock before starting the trip." : !GameAccess.Seated ? "Sit in the driver's seat to start." : "";
        if (block.Length > 0) Ui.Label(new Rect(x, by - 28f, w, 22f), block, Ui.Bad, 14);
        else if (Controls.Conflict.Length > 0) Ui.Label(new Rect(x, by - 28f, w, 22f), $"Key {ModConfig.ActivateKeyCode} conflicts with {Controls.Conflict}.", Ui.Warn, 14);
        else if (Learning.Samples > 0) Ui.Label(new Rect(x, by - 28f, w, 22f), $"Estimates include {Learning.Samples} completed " + (Learning.Samples == 1 ? "trip." : "trips."), Ui.Muted, 13);

        if (Ui.Button(new Rect(x, by, 300f, 40f), "Approve and pay " + GameAccess.Money(s.Fee), true, block.Length == 0)) _pending = () => Approve(_route, _auto, _highway);
        if (Ui.Button(new Rect(x + 315f, by, 180f, 40f), "Not now")) _pending = Close;
    }
}
