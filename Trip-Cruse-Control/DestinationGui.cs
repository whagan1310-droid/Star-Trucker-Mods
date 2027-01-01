using System;
using System.Collections.Generic;
using UnityEngine;

namespace TripCruseControl;

// The next destination popup, hosted by PopupGui.
internal static class DestinationGui
{
    private sealed class Row { public string Header; public SectorChoice Sector; }

    public static DestinationList List;
    public static Destination Selected;
    public static bool Browse;
    private static readonly List<Row> Rows = new List<Row>();
    private static SectorChoice _sector;
    private static bool _highway, _fromPlanner;
    private static int _scroll;
    private static Action _pending;

    public static bool Prepare(bool fromPlanner)
    {
        try
        {
            List = Destinations.Build();
            if (List.Sectors.Count == 0) return false;
        }
        catch (Exception ex) { Log.Error("Build destinations", ex); return false; }
        _fromPlanner = fromPlanner; _pending = null; _scroll = 0;
        _highway = ModConfig.HighwayOnly.Value;
        Rows.Clear();
        string zone = null;
        foreach (var s in List.Sectors)
        {
            if (s.Zone != zone) { zone = s.Zone; Rows.Add(new Row { Header = zone }); }
            Rows.Add(new Row { Sector = s });
        }
        _sector = List.Sectors[0];
        SetTab(List.Closest.Count == 0);
        return true;
    }

    public static void SetTab(bool browse)
    {
        Browse = browse;
        if (browse) PickSector(_sector);
        else Selected = List.Closest.Count > 0 ? List.Closest[0] : null;
    }

    public static void PickSector(SectorChoice s)
    {
        _sector = s;
        Selected = s.Services.Count > 0 ? s.Services[0] : s.Itself;
    }

    public static void Tick()
    {
        if (_pending == null) return;
        var p = _pending; _pending = null; p();
    }

    public static bool Approve(bool highway)
    {
        var d = Selected;
        if (d == null || d.Plan == null || Block(d).Length > 0) return false;
        ModConfig.HighwayOnly.Value = highway;
        ModConfig.Save();
        PopupGui.Close();
        return TripController.Start(JobTrip.Travel(d), d.Plan, true, highway);
    }

    private static string Block(Destination d)
    {
        if (d.Plan == null) return "No open route to " + GameAccess.SectorLabel(d.Sector) + " was found.";
        if (!GameAccess.CanAfford(d.Plan.Total)) return $"You need {GameAccess.Money(d.Plan.Total)} available to approve this trip.";
        if (Destinations.Towing) return "Unhitch the trailer before travelling.";
        if (!GameAccess.Seated) return "Sit in the driver's seat to start.";
        return "";
    }

    private static string Cost(RoutePlan p) => p.Total > 0 ? GameAccess.Money(p.Total) : "Free";
    private static string Jumps(int n) => n == 0 ? "This sector" : n == 1 ? "1 jump" : n + " jumps";
    private static string FuelNote(Destination d) => d.Kind == Service.Fuel && d.FuelPrice > 0f ? $"  ${d.FuelPrice:0.00}/L" : "";

    public static void Draw()
    {
        float W = Mathf.Min(1180f, Ui.W - 40f), H = 700f;
        var r = new Rect(Ui.W / 2f - W / 2f, Mathf.Max(10f, Ui.H / 2f - H / 2f), W, H);
        Ui.Box(r);
        float x = r.x + 22f, y = r.y + 14f, w = r.width - 44f;
        Ui.Label(new Rect(x, y, w, 28f), "WHERE TO NEXT?", Ui.Title, 22);
        Ui.Label(new Rect(x, y + 5f, w, 22f), $"{GameAccess.SectorLabel(List.Here)}    Fuel {GameAccess.FuelFraction:P0}    {GameAccess.Money(GameAccess.Credits)}", Ui.Muted, 14, TextAnchor.UpperRight);
        y += 40f;
        if (Ui.Button(new Rect(x, y, 150f, 32f), "Closest", !Browse)) SetTab(false);
        if (Ui.Button(new Rect(x + 156f, y, 150f, 32f), "Browse by zone", Browse)) SetTab(true);
        if (Ui.Button(new Rect(x + w - 140f, y, 140f, 32f), "HUD options")) HudOptions.Show();
        if (List.LowFuel) Ui.Label(new Rect(x + 320f, y + 6f, 400f, 22f), "Fuel is low.", Ui.Warn, 14);
        y += 46f;

        float by = r.yMax - 58f;
        float listH = by - y - 40f;
        float lw = w * 0.58f;
        if (Browse) DrawBrowse(x, y, lw, listH); else DrawClosest(x, y, lw, listH);
        DrawDetails(x + lw + 26f, y, w - lw - 26f, by - 36f);

        var d = Selected;
        string block = d == null ? "Pick a destination." : Block(d);
        var truck = GameAccess.Truck;
        if (block.Length > 0 && d != null) Ui.Label(new Rect(x, by - 28f, w, 22f), block, Ui.Bad, 14);
        else if (Controls.Conflict.Length > 0) Ui.Label(new Rect(x, by - 28f, w, 22f), $"Key {ModConfig.ActivateKeyCode} conflicts with {Controls.Conflict}.", Ui.Warn, 14);
        else if (truck != null && truck.IsDocked) Ui.Label(new Rect(x, by - 28f, w, 22f), "The autopilot will undock first.", Ui.Muted, 14);

        string go = d != null && d.Plan != null && d.Plan.Fee > 0 ? "Approve and pay " + GameAccess.Money(d.Plan.Fee) : "Go";
        if (Ui.Button(new Rect(x, by, 300f, 40f), go, true, block.Length == 0)) _pending = () => Approve(_highway);
        if (Ui.Button(new Rect(x + 315f, by, 180f, 40f), "Not now")) _pending = PopupGui.Close;
        if (_fromPlanner && Ui.Button(new Rect(x + 510f, by, 200f, 40f), "Back to job planner")) _pending = PopupGui.BackToPlanner;
    }

    private static void Cell(float x, float y, float w, string t, Color c, int size = 14, TextAnchor a = TextAnchor.MiddleLeft)
        => Ui.Label(new Rect(x, y, w, 24f), t, c, size, a);

    private static void DrawClosest(float x, float y, float w, float h)
    {
        float c1 = x + 10f, c2 = x + w * 0.25f, c3 = x + w * 0.56f, c4 = x + w * 0.67f, c5 = x + w * 0.80f, c6 = x + w - 90f;
        Cell(c1, y, 150f, "Service", Ui.Muted, 13); Cell(c2, y, 200f, "Sector", Ui.Muted, 13); Cell(c3, y, 80f, "Distance", Ui.Muted, 13);
        Cell(c4, y, 90f, "Jumps", Ui.Muted, 13); Cell(c5, y, 70f, "Arrive", Ui.Muted, 13); Cell(c6, y, 80f, "Cost", Ui.Muted, 13, TextAnchor.MiddleRight);
        y += 28f;
        float rh = Mathf.Min(54f, (h - 28f) / Mathf.Max(1, List.Closest.Count));
        foreach (var d in List.Closest)
        {
            var p = d.Plan;
            bool sel = d == Selected;
            if (Ui.Button(new Rect(x, y, w, rh - 5f), "", sel)) Selected = d;
            float ty = y + (rh - 5f) / 2f - 12f;
            Color main = sel ? Color.white : Ui.Text, sub = sel ? Ui.Text : Ui.Muted;
            Cell(c1, ty, c2 - c1, Destinations.Name(d.Kind), d.Kind == Service.Fuel && List.LowFuel && !sel ? Ui.Warn : sel ? Color.white : Ui.Title, 15);
            if (d.Kind == Service.Fuel)
            {
                Cell(c2, ty - 9f, c3 - c2, d.SectorName, main);
                Cell(c2, ty + 9f, c3 - c2, FuelNote(d).Trim(), sub, 12);
            }
            else Cell(c2, ty, c3 - c2, d.SectorName, main);
            Cell(c3, ty, 80f, GameAccess.MilesText(p.Dist), main);
            Cell(c4, ty, 90f, Jumps(p.Jumps), main);
            Cell(c5, ty, 70f, GameAccess.Clock(p.Arrival), main);
            Cell(c6, ty, 80f, Cost(p), p.Total > 0 || sel ? main : Ui.Good, 14, TextAnchor.MiddleRight);
            y += rh;
        }
    }

    private static void DrawBrowse(float x, float y, float w, float h)
    {
        float sw = w * 0.46f, rh = 32f;
        int fit = Mathf.Max(3, (int)(h / rh));
        bool scroll = Rows.Count > fit;
        if (scroll) fit -= 1;
        int max = Mathf.Max(0, Rows.Count - fit);
        var e = Event.current;
        if (scroll && e != null && e.type == EventType.ScrollWheel && new Rect(x, y, sw, h).Contains(e.mousePosition))
        { _scroll += e.delta.y > 0 ? 3 : -3; e.Use(); }
        _scroll = Mathf.Clamp(_scroll, 0, max);

        float ry = y;
        for (int i = _scroll; i < Rows.Count && i < _scroll + fit; i++, ry += rh)
        {
            var row = Rows[i];
            if (row.Sector == null) { Cell(x + 4f, ry + 4f, sw, row.Header.ToUpperInvariant(), Ui.Title, 14); continue; }
            var s = row.Sector; bool sel = s == _sector;
            if (Ui.Button(new Rect(x, ry, sw, rh - 3f), "", sel)) PickSector(s);
            Cell(x + 10f, ry + 2f, sw - 90f, s.Name, sel ? Color.white : Ui.Text);
            Cell(x + sw - 110f, ry + 2f, 100f, s.Here ? "You are here" : Jumps(s.Jumps), sel ? Ui.Text : Ui.Muted, 13, TextAnchor.MiddleRight);
        }
        if (scroll)
        {
            float sy = y + fit * rh;
            if (Ui.Button(new Rect(x, sy, sw / 2f - 2f, rh - 3f), "Up", false, _scroll > 0)) _scroll -= fit - 2;
            if (Ui.Button(new Rect(x + sw / 2f + 2f, sy, sw / 2f - 2f, rh - 3f), "Down", false, _scroll < max)) _scroll += fit - 2;
        }

        float vx = x + sw + 14f, vw = w - sw - 14f, vy = y;
        Cell(vx, vy, vw, _sector.Name, Ui.Title, 17); vy += 32f;
        var items = new List<Destination>(_sector.Services);
        if (_sector.Itself != null) items.Add(_sector.Itself);
        if (items.Count == 0) Cell(vx, vy, vw, "No services here.", Ui.Muted);
        foreach (var d in items)
        {
            var p = d.Plan; bool sel = d == Selected;
            if (Ui.Button(new Rect(vx, vy, vw, 50f), "", sel)) Selected = d;
            Cell(vx + 10f, vy + 3f, vw - 90f, d.Kind == Service.Sector ? "Travel to " + d.SectorName : Destinations.Name(d.Kind), sel ? Color.white : Ui.Title, 15);
            Cell(vx + vw - 100f, vy + 3f, 90f, Cost(p), p.Total > 0 || sel ? Ui.Text : Ui.Good, 14, TextAnchor.MiddleRight);
            string sub = (p.Dist > 0f ? GameAccess.MilesText(p.Dist) + ", " : "") + "arrive " + GameAccess.Clock(p.Arrival) + FuelNote(d) + (d.Visited ? "  (just visited)" : "");
            Cell(vx + 10f, vy + 24f, vw - 20f, sub, sel ? Ui.Text : Ui.Muted, 13);
            vy += 55f;
        }
    }

    private static void DrawDetails(float x, float y, float w, float bottom)
    {
        var d = Selected;
        if (d == null || d.Plan == null) return;
        var p = d.Plan;
        Ui.Label(new Rect(x, y, w, 26f), d.Label, Ui.Text, 18); y += 28f;
        if (d.Place.Length > 0) { Ui.Label(new Rect(x, y, w, 22f), d.Place, Ui.Muted, 14); y += 22f; }
        Ui.Label(new Rect(x, y, w, 22f), $"Arrive {GameAccess.Clock(p.Arrival)} ({GameAccess.Duration(p.TotalMin)})" + (p.Dist > 0f ? $", {GameAccess.MilesText(p.Dist)}" : "") + (p.Jumps > 0 ? ", " + Jumps(p.Jumps) : ""), Ui.Muted, 14); y += 32f;

        Ui.Label(new Rect(x, y + 5f, 70f, 22f), "Driving", Ui.Muted);
        if (Ui.Button(new Rect(x + 70f, y, 120f, 30f), "Full auto", !_highway)) _highway = false;
        if (Ui.Button(new Rect(x + 195f, y, 140f, 30f), "Highway only", _highway)) _highway = true;
        y += 44f;

        Ui.Label(new Rect(x, y, w, 22f), "ROUTE", Ui.Title); y += 24f;
        string path = p.PathText;
        float ph = 22f * Mathf.Ceil(path.Length / (w / 8f));
        Ui.Label(new Rect(x, y, w, ph + 4f), path, Ui.Text); y += ph + 4f;
        if (p.FuelUsed >= 1f) { Ui.Label(new Rect(x, y, w, 22f), $"Fuel use about {p.FuelUsed:0} L", Ui.Muted, 14); y += 22f; }
        foreach (var st in p.Stops) { Ui.Label(new Rect(x, y, w, 22f), "Stop: " + st.Label, Ui.Text, 14); y += 22f; }
        y += 12f;

        float ry = y;
        Ui.Label(new Rect(x, ry, w, 22f), "BILL", Ui.Title); ry += 26f;
        void Line(string n, string v, Color c) { Ui.Label(new Rect(x, ry, w, 22f), n, c, 14); Ui.Label(new Rect(x, ry, w, 22f), v, c, 14, TextAnchor.UpperRight); ry += 22f; }
        string fee = p.Fee == 0 ? (ModConfig.JumpFee > 0 ? $"Travel fee (under {ModConfig.FreeMiles:0.#} mi)" : "Travel fee") : $"Travel fee ({Math.Max(1, p.Jumps)} x {GameAccess.Money(ModConfig.JumpFee)})";
        Line(fee, p.Fee > 0 ? GameAccess.Money(p.Fee) : "Free", p.Fee > 0 ? Ui.Text : Ui.Good);
        if (p.Jumps > 0) Line("Gate tolls", GameAccess.Money(p.Tolls), Ui.Text);
        if (p.FuelCost > 0) Line("Fuel on the way", GameAccess.Money(p.FuelCost), Ui.Text);
        if (p.DockCost > 0) Line("Auto docking", GameAccess.Money(p.DockCost), Ui.Text);
        Ui.Fill(new Rect(x, ry + 2f, w, 1f), Ui.Muted); ry += 6f;
        Line("Total", Cost(p), Ui.Title); ry += 6f;
        string note = "The game charges tolls, docking, and anything you buy when used.";
        if (p.Fee > 0) note = "The fee is charged now. " + note + " If the autopilot gives up, the undriven share of the fee is refunded.";
        Ui.Label(new Rect(x, ry, w, 54f), note, Ui.Muted, 12); ry += p.Fee > 0 ? 56f : 40f;

        var seen = new HashSet<string>();
        foreach (var wn in p.Warnings)
        {
            if (!seen.Add(wn) || ry > bottom - 22f) continue;
            Ui.Label(new Rect(x, ry, w, 40f), "! " + wn, Ui.Warn, 14); ry += wn.Length > w / 7.5f ? 40f : 22f;
        }
    }
}
