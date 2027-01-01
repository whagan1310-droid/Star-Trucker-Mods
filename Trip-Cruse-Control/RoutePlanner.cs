using System;
using System.Collections.Generic;
using Il2Cpp;
using UnityEngine;

namespace TripCruseControl;

internal enum RouteKind { Safest, Fastest, Cheapest }
internal enum StopKind { Fuel, Supply, Sleep }

internal sealed class PlannedStop
{
    public StopKind Kind;
    public string Sector;
    public bool BeforePickup;
    public float Litres, Minutes;
    public int Cells, Filters;
    public long Cost;
    public bool Done;
    public long Until;      // when to wake up
    public float Slack;     // how far past Until a sleep may run
    public bool Optional;   // skip instead of asking when there is nowhere to park

    public string Label
    {
        get
        {
            string where = GameAccess.SectorLabel(Sector);
            switch (Kind)
            {
                case StopKind.Fuel: return $"Refuel {Litres:0} L in {where}";
                case StopKind.Sleep: return $"Sleep {GameAccess.Duration(Minutes)} in {where}";
                default:
                    var p = new List<string>();
                    if (Cells > 0) p.Add(Cells + (Cells > 1 ? " power cells" : " power cell"));
                    if (Filters > 0) p.Add(Filters + (Filters > 1 ? " air filters" : " air filter"));
                    return $"Buy {string.Join(" and ", p)} in {where}";
            }
        }
    }
}

internal sealed class RouteLeg
{
    public string Sector, From, To;
    public bool Loaded;
    public float Dist, DriveMin, BaseMin, WarpMin;
    public long Toll;
    public bool Unsafe;     // a poor place to wait with this cargo
    public string Key => (From ?? "*") + ">" + Sector + ">" + (To ?? "*");
}

internal sealed class RoutePlan
{
    public string Title;
    public RouteKind Kind;
    public readonly List<RouteLeg> Legs = new List<RouteLeg>();
    public readonly List<PlannedStop> Stops = new List<PlannedStop>();
    public readonly List<string> Warnings = new List<string>();
    public float DriveMin, WarpMin, WaitMin, TotalMin, Dist, FuelUsed, Risk, SpeedScale = 1f;
    public long Arrival;
    public long Fee, Tolls, FuelCost, SupplyCost, DockCost, Penalty;
    public bool Late, Locked;

    public long Total => Fee + Tolls + FuelCost + SupplyCost + DockCost;
    public long Net(int payout) => payout - Total - Penalty;
    // Index of the leg that ends with the jump into the destination sector, or -1.
    public int LastJump
    {
        get { int i = Legs.Count - 2; return i >= 0 && Legs[i].To != null && Legs[i].Loaded ? i : -1; }
    }

    // Time from the start of a leg until the truck is in the destination sector.
    public float ToDestination(int from, float driveShare = 1f)
    {
        float m = 0f;
        for (int i = from; i < Legs.Count - 1; i++) m += Legs[i].DriveMin * driveShare + Legs[i].WarpMin;
        return m;
    }

    public void RefreshJumps()
    {
        WarpMin = 0f;
        foreach (var l in Legs)
        {
            if (l.To != null) l.WarpMin = GameAccess.JumpMinutes(GameAccess.Sector(l.Sector), GameAccess.Sector(l.To));
            WarpMin += l.WarpMin;
        }
    }

    public int Jumps { get { int n = 0; foreach (var l in Legs) if (l.To != null) n++; return n; } }
    public string Signature { get { var s = ""; foreach (var l in Legs) s += l.Sector + (l.Loaded ? "+" : "-"); return s; } }

    public string PathText
    {
        get
        {
            var parts = new List<string>();
            foreach (var l in Legs) { string n = GameAccess.SectorLabel(l.Sector); if (parts.Count == 0 || parts[parts.Count - 1] != n) parts.Add(n); }
            return string.Join(" > ", parts);
        }
    }
}

internal sealed class Supplies
{
    public float CellMin = 9999f, FilterMin = 9999f, CellFull = 400f, FilterFull = 300f;
    public long CellPrice = 400, FilterPrice = 200;
    public ContrabandCategory Contraband;

    public static Supplies Read()
    {
        var s = new Supplies();
        try
        {
            var tw = GameAccess.Tweakers; var cfg = GameAccess.ActiveConfig; var ls = GameAccess.LifeSupport;
            if (tw == null || ls == null) return s;
            float pw = tw.lifeSupportPowerUsagePerMinute * (cfg != null ? cfg.PowerConsumptionMultiplier : 1f);
            float fw = tw.lifeSupportFilterWearPerMinute * (cfg != null ? cfg.ConsumableWearMultiplier : 1f);
            float price = cfg != null ? cfg.ShopPricesMultiplier : 1f;
            float cell = 0f, filt = 0f; int installed = 0;
            var c = ls.powerCellSlot != null ? ls.powerCellSlot.containedObject : null;
            if (c != null) { cell += c.ChargePercent; if (c.description != null) s.CellPrice = (long)(c.description.value * price); }
            foreach (var slot in ls.airFiltersSlots)
            {
                var f = slot != null ? slot.containedObject : null;
                if (f == null) continue;
                filt += f.HealthPercent; installed++;
                if (f.description != null) s.FilterPrice = (long)(f.description.value * price);
            }
            var items = GrabbableTracker.GetTruckContents();
            for (int i = 0; items != null && i < items.Count; i++)
            {
                var g = items[i];
                if (g == null || g.IsDestroyed) continue;
                var d = g.description;
                if (d != null) s.Contraband |= d.contrabandCategory;
                if (g.truckSystemSlot != null || g.containingTruckSystemSlot != null) continue;
                if ((g.tags & InventoryItemTags.PowerCell) != 0) { cell += g.ChargePercent; if (d != null) s.CellPrice = (long)(d.value * price); }
                else if ((g.tags & InventoryItemTags.CarbonScrubber) != 0) { filt += g.HealthPercent; if (d != null) s.FilterPrice = (long)(d.value * price); }
            }
            // Wear rates are percent per minute.
            if (pw > 0.001f) { s.CellFull = 100f / pw; s.CellMin = cell * s.CellFull; }
            if (fw > 0.001f) { s.FilterFull = 100f / fw; s.FilterMin = filt * s.FilterFull; }
        }
        catch (Exception ex) { Log.Error("Read supplies", ex); }
        return s;
    }
}

internal static class RoutePlanner
{
    // Plans many trips without a job from one snapshot of the truck and the map.
    public sealed class Travel
    {
        private readonly Ctx _c;
        private readonly Dictionary<string, string> _prev = new Dictionary<string, string>();
        private readonly HashSet<string> _reach = new HashSet<string>();
        private readonly Dictionary<string, float> _prices = new Dictionary<string, float>();
        private readonly Vector3 _here;
        public readonly string Here;
        public readonly long DockFee;

        public Travel()
        {
            Here = GameAccess.CurrentSectorId();
            _here = GameAccess.TruckWorld;
            DockFee = AutoDockLink.Fee;
            _c = MakeCtx(JobTrip.Travel(new Destination { Kind = Service.Sector, Sector = Here }));
            var dist = new Dictionary<string, float> { [Here] = 0f };
            while (true)
            {
                string u = null; float best = float.MaxValue;
                foreach (var kv in dist) if (!_reach.Contains(kv.Key) && kv.Value < best) { best = kv.Value; u = kv.Key; }
                if (u == null) break;
                _reach.Add(u);
                if (!_c.Adj.TryGetValue(u, out var adj)) continue;
                foreach (var v in adj)
                {
                    if (_reach.Contains(v) || !_c.Meta.ContainsKey(v)) continue;
                    float d = best + Mathf.Max(0.1f, EdgeCost(_c, u, v, RouteKind.Fastest, false));
                    if (!dist.TryGetValue(v, out float old) || d < old) { dist[v] = d; _prev[v] = u; }
                }
            }
        }

        public bool Reachable(string sector) => _reach.Contains(sector);
        public bool Bans(string sector) => _c.Meta.TryGetValue(sector, out var m) && (m.ProhibitedContrabandCategories & _c.Sup.Contraband) != 0;

        public float FuelPrice(string sector)
        {
            if (!_prices.TryGetValue(sector, out float p)) _prices[sector] = p = RoutePlanner.FuelPrice(_c, sector);
            return p;
        }

        public RoutePlan Plan(Destination d)
        {
            if (!_reach.Contains(d.Sector) || !_c.Meta.ContainsKey(d.Sector)) return null;
            var path = new List<string> { d.Sector };
            while (path[0] != Here) path.Insert(0, _prev[path[0]]);
            _c.Job = JobTrip.Travel(d);
            var p = new RoutePlan { Kind = RouteKind.Fastest, Title = "Fastest" };
            AddLegs(_c, p, path, false, _here, d.Pos);
            PlanFuel(_c, p);
            var s = _c.Sup;
            float need = p.DriveMin + p.WarpMin;
            if (s.CellMin < need || s.FilterMin < need)
                p.Warnings.Add("You may run short of " + (s.CellMin < need && s.FilterMin < need ? "power cells and air filters" : s.CellMin < need ? "power cells" : "air filters") + " on the way.");
            if (d.Dock && DockFee > 0) p.DockCost += DockFee;
            p.TotalMin = p.DriveMin + p.WarpMin;
            p.Arrival = GameAccess.AddMinutes(GameAccess.NowTicks, p.TotalMin);
            p.Fee = ModConfig.TravelFee(p.Jumps, GameAccess.Miles(p.Dist));
            return p;
        }
    }

    private sealed class Ctx
    {
        public JobTripInfo Job;
        public Supplies Sup;
        public float Speed, FuelPerM, Cap, Fuel, Reserve, Mult, Final, TimeScale, FineMult, DeductMult;
        public bool Premium;
        public float Ratio;
        public bool Tow;
        public readonly Dictionary<string, float> Speeds = new Dictionary<string, float>();

        // Average driving speed expected in a sector.
        public float SpeedIn(string sector)
        {
            if (!SpeedLimits.Follow || sector == null) return Speed;
            if (!Speeds.TryGetValue(sector, out float v)) Speeds[sector] = v = SpeedLimits.Estimate(sector, Tow) * Job.SpeedScale * Ratio;
            return v;
        }
        public readonly Dictionary<string, List<string>> Adj = new Dictionary<string, List<string>>();
        public readonly Dictionary<string, SectorMetadata> Meta = new Dictionary<string, SectorMetadata>();
    }

    public static List<RoutePlan> Plan(JobTripInfo job, bool autoPickup)
    {
        var result = new List<RoutePlan>();
        try
        {
            var c = MakeCtx(job);
            string here = GameAccess.CurrentSectorId();
            bool hitched = job.Hitched;
            string pick = hitched ? here : job.CargoSector;
            if (string.IsNullOrEmpty(pick)) pick = here;
            if (job.StoryTravel) pick = job.DropSector;
            var kinds = new[] { RouteKind.Safest, RouteKind.Fastest, RouteKind.Cheapest };
            var found = new List<(List<string> a, List<string> b, RoutePlan p)>();
            foreach (RouteKind k in kinds)
            {
                var a = Search(c, here, pick, k, job.StoryTravel && hitched);
                var b = Search(c, pick, job.DropSector, k, true);
                if (a == null || b == null) continue;
                var plan = Build(c, k, a, b, hitched, autoPickup);
                if (!found.Exists(f => f.p.Signature == plan.Signature)) found.Add((a, b, plan));
            }
            if (found.Count == 0) return result;
            // Label each candidate by how it actually scores once built.
            foreach (RouteKind k in kinds)
            {
                var best = found[0];
                foreach (var f in found) if (Score(c, f.p, k) < Score(c, best.p, k) - 0.01f) best = f;
                var same = result.Find(r => r.Signature == best.p.Signature);
                if (same != null) { same.Title += " / " + k; continue; }
                result.Add(best.p.Kind == k ? best.p : Build(c, k, best.a, best.b, hitched, autoPickup));
            }
            if (result.Exists(r => !r.Late))
                foreach (var r in result) if (r.Late) r.Warnings[0] = r.Warnings[0].Replace("No route arrives on time", "This route arrives late");
        }
        catch (Exception ex) { Log.Error("Route planning", ex); }
        return result;
    }

    private static float Score(Ctx c, RoutePlan p, RouteKind k)
    {
        float travel = p.DriveMin + p.WarpMin;
        switch (k)
        {
            case RouteKind.Safest: return p.Risk * 100f + travel * 0.1f;
            case RouteKind.Fastest: return travel;
            default: return p.Tolls + p.Penalty + p.FuelUsed * FuelPrice(c, p.Legs[p.Legs.Count - 1].Sector) + p.Risk * 20f * Mathf.Max(0.5f, c.FineMult) + travel * 0.1f;
        }
    }

    private static Ctx MakeCtx(JobTripInfo job)
    {
        var tw = GameAccess.Tweakers; var cfg = GameAccess.ActiveConfig;
        var c = new Ctx { Job = job, Sup = Supplies.Read() };
        float gameAvg = JourneyTracker.k_averageSpeedInSector > 5f ? JourneyTracker.k_averageSpeedInSector : 42f;
        float cruise = Pilot.Cruise * job.SpeedScale;
        c.Ratio = Learning.Blend("speed", Mathf.Clamp(gameAvg / 50f, 0.6f, 0.95f));
        if (SpeedLimits.Follow)
        {
            // Turns, traffic, and approaches take a larger share of the time at a faster pace.
            c.Tow = job.Dest == null && !job.StoryTravel;
            c.Ratio = Learning.Blend("speed", Mathf.Clamp(Learning.BlendFixed("speed", 0.75f) * 0.92f, 0.55f, 0.9f));
            cruise = SpeedLimits.Estimate(null, c.Tow) * job.SpeedScale;
        }
        c.Speed = cruise * c.Ratio;
        c.Mult = JourneyTracker.k_straightLineRouteDistanceMultiplier > 0.5f ? JourneyTracker.k_straightLineRouteDistanceMultiplier : 1.5f;
        c.Final = JourneyTracker.k_finalSectorDistance > 100f ? JourneyTracker.k_finalSectorDistance : 3500f;
        c.TimeScale = tw.galacticTimeScaler > 0f ? tw.galacticTimeScaler : 1f;
        c.Cap = Mathf.Max(1, tw.maxFuelCapacity);
        var f = GameAccess.Fuel;
        c.Fuel = f != null ? f.fuelAmount : c.Cap;
        c.Reserve = Mathf.Clamp(ModConfig.FuelReserve.Value, 0.05f, 0.5f) * c.Cap;
        c.Premium = cfg != null && cfg.UsesPremiumFuel;
        c.FineMult = cfg != null ? cfg.FinesMultiplier : 1f;
        c.DeductMult = cfg != null ? cfg.JobDeductionsMultiplier : 1f;

        // Fuel per metre: the truck's lifetime average, else the game's range estimate, else a baseline.
        float est = 0.13f * (tw.fuelUsageRate / 1.2f) * (c.Premium ? tw.fuelPremiumConsumptionMultiplier : 1f);
        if (f != null)
        {
            long used = f.totalFuelUsed != null ? f.totalFuelUsed.Get() : 0, driven = f.totalDistanceTravelled != null ? f.totalDistanceTravelled.Get() : 0;
            float radius = GameAccess.GetF(f.fuelRemainingRadius);
            float avg = used > 500 && driven > 10000 ? used / (float)driven : 0f;
            if (avg > 0.005f && avg < 0.5f) est = avg;
            else if (radius > 500f && c.Fuel > 50f) est = Mathf.Clamp(c.Fuel / radius, 0.01f, 0.5f);
        }
        c.FuelPerM = Learning.Blend("fuel", SpeedLimits.Follow ? Learning.BlendFixed("fuel", est) : est);

        var secs = GalacticMapState.sectors;
        for (int i = 0; i < secs.Count; i++)
        {
            var m = secs[i];
            string id = GameAccess.SectorId(m.sectorId);
            c.Meta[id] = m;
            var adj = new List<string>();
            var ex = m.exitSectors;
            for (int k = 0; ex != null && k < ex.Count; k++)
            {
                string n = GameAccess.SectorId(ex[k]);
                if (n.Length == 0 || adj.Contains(n)) continue;
                if (GalacticMapState.LinkTraversable(m.sectorId, ex[k])) adj.Add(n);
            }
            c.Adj[id] = adj;
        }
        return c;
    }

    private static SectorIdentifier S(Ctx c, string id) => c.Meta[id].sectorId;

    private static long Toll(Ctx c, string a, string b, bool loaded)
    {
        var link = GalacticMapState.LinkBetweenSectors(S(c, a), S(c, b));
        if (link == null || link.TollFees == null) return 0;
        return link.TollFees.GetTollValue(loaded ? c.Job.Trailers : 0);
    }

    private static float Warp(Ctx c, string a, string b) => GameAccess.JumpMinutes(S(c, a), S(c, b));

    // Timed deliveries should reach the destination sector just after the window opens.
    public static long EnterAt(JobTripInfo j)
    {
        float window = Mathf.Max(1f, GameAccess.MinutesBetween(j.WindowBegin, j.WindowEnd));
        return GameAccess.AddMinutes(j.WindowBegin, Mathf.Clamp(window * 0.1f, 0.2f, 1f));
    }

    public static float SleepStep => Mathf.Max(1f, GameAccess.Tweakers.minSleepIncrement);

    // How far a sleep may overshoot without crowding the rest of the window.
    public static float SleepSlack(JobTripInfo j, RoutePlan p)
    {
        float window = GameAccess.MinutesBetween(j.WindowBegin, j.WindowEnd);
        float spare = window - p.Legs[p.Legs.Count - 1].DriveMin * 2f;
        return Mathf.Clamp(spare * 0.25f, 0f, SleepStep);
    }

    private static float Risk(Ctx c, string id, bool loaded, List<string> notes)
    {
        var m = c.Meta[id]; var j = c.Job;
        float r = 0f; string n = GameAccess.SectorLabel(id); int before = notes?.Count ?? 0;
        float t = m._temperature;
        var w = GalacticMapState.WeatherWarningInSector(m.sectorId);
        if (loaded)
        {
            var baseW = m.weather != null ? m.weather.type : WeatherType.None;
            bool flare = w == WeatherType.Flare || (m.SectorFeatures & SectorFeature.SunFlare) != 0;
            bool storm = w == WeatherType.Electrical || (m.SectorFeatures & SectorFeature.ElectricalStorm) != 0;
            if (j.Heat > 0)
            {
                if (t > j.MaxTemp) { r += 10f + (t - j.MaxTemp) * 0.1f; notes?.Add($"{n} is too hot for this cargo ({t:0}C)"); }
                else if (flare) { r += 4f + 2f * j.Heat; notes?.Add($"Solar flares in {n} threaten this heat-sensitive cargo"); }
                else if (baseW == WeatherType.Flare) r += j.Heat;
            }
            if (j.Cold > 0 && t < j.MinTemp) { r += 10f + (j.MinTemp - t) * 0.1f; notes?.Add($"{n} is too cold for this cargo ({t:0}C)"); }
            if (j.Shock > 0)
            {
                float e = m._backgroundElectricalCharge;
                if (e > j.MaxShock || storm || m._containsShockRocks) { r += 6f + 2f * j.Shock; notes?.Add($"{n} has electrical hazards for this cargo"); }
                else if (e > 0f || baseW == WeatherType.Electrical) r += j.Shock;
            }
            if (j.Perishable > 0) r += 0.5f * j.Perishable;
            if (j.Fragile > 0) r += m.trafficLevel * 0.3f;
        }
        if (t > 180f || t < -110f) r += 1.5f;
        if (w != WeatherType.None) { r += w == WeatherType.Enigma ? 4f : 3f; if (notes != null && notes.Count == before) notes.Add($"{w} weather in {n}"); }
        else if (m.weather != null && m.weather.type != WeatherType.None) r += 0.5f;
        if (m._containsShockRocks) r += 1f;
        if ((m.ProhibitedContrabandCategories & c.Sup.Contraband) != 0) { r += 8f + m.securityLevel * 2f; notes?.Add($"{n} bans contraband you are carrying"); }
        r += m.trafficLevel * 0.1f;
        return r;
    }

    private static float EdgeCost(Ctx c, string a, string b, RouteKind k, bool loaded)
    {
        float min = Warp(c, a, b) + c.Final / c.SpeedIn(a) / 60f * c.TimeScale;
        if (c.Job.Dest != null) return min + ((c.Meta[b].ProhibitedContrabandCategories & c.Sup.Contraband) != 0 ? 100000f : 0f);
        float risk = Risk(c, b, loaded, null);
        switch (k)
        {
            case RouteKind.Safest: return min * 0.3f + risk * 40f;
            case RouteKind.Fastest: return min + (risk >= 8f ? 60f : 0f);
            default:
                float fuel = c.Final * c.FuelPerM * FuelPrice(c, b);
                return Toll(c, a, b, loaded) + fuel + risk * 60f * Mathf.Max(0.5f, c.FineMult) + min * 0.5f;
        }
    }

    private static List<string> Search(Ctx c, string from, string to, RouteKind k, bool loaded)
    {
        if (!c.Meta.ContainsKey(from) || !c.Meta.ContainsKey(to)) return null;
        var dist = new Dictionary<string, float> { [from] = 0f };
        var prev = new Dictionary<string, string>();
        var done = new HashSet<string>();
        while (true)
        {
            string u = null; float best = float.MaxValue;
            foreach (var kv in dist) if (!done.Contains(kv.Key) && kv.Value < best) { best = kv.Value; u = kv.Key; }
            if (u == null) return null;
            if (u == to) break;
            done.Add(u);
            if (!c.Adj.TryGetValue(u, out var adj)) continue;
            foreach (var v in adj)
            {
                if (done.Contains(v) || !c.Meta.ContainsKey(v)) continue;
                float d = best + Mathf.Max(0.1f, EdgeCost(c, u, v, k, loaded));
                if (!dist.TryGetValue(v, out float old) || d < old) { dist[v] = d; prev[v] = u; }
            }
        }
        var path = new List<string> { to };
        while (path[0] != from) path.Insert(0, prev[path[0]]);
        return path;
    }

    private static float FuelPrice(Ctx c, string id)
    {
        var m = c.Meta[id];
        try
        {
            var e = EconomyTracker.Instance;
            var p = e != null ? e.GetFuelPrice(m) : null;
            if (p != null) { float v = c.Premium ? p.pricePerLitrePremium : p.pricePerLitreRegular; if (v > 0f) return v; }
        }
        catch { }
        return c.Premium ? m.GetRandomizedFuelPricePremium() : m.GetRandomizedFuelPriceRegular();
    }

    private static bool Has(Ctx c, string id, SectorFeature f) => (c.Meta[id].SectorFeatures & f) != 0;

    private static bool BayPos(Ctx c, string sector, string bay, out Vector3 p)
    {
        p = Vector3.zero;
        try { var e = c.Meta[sector].GetCargoBay(bay); if (e != null) { p = e.position; return true; } } catch { }
        return false;
    }

    private static float LegDist(Ctx c, RouteLeg l, Vector3? start, Vector3? end)
    {
        var m = c.Meta[l.Sector];
        try
        {
            if (l.From != null && l.To != null)
            {
                float g = GalacticMapRouteFinding.GetGateToGateDistance(S(c, l.From), m.sectorId, S(c, l.To));
                if (g > 100f) return g * c.Mult;
            }
            if (l.From != null) { var e = m.GetEntryGate(S(c, l.From)); if (e != null) start = e.position; }
            if (l.To != null) { var e = m.GetExitGate(S(c, l.To)); if (e != null) end = e.position; }
        }
        catch (Exception ex) { Log.Error("Leg distance", ex); }
        if (start.HasValue && end.HasValue) return Mathf.Max(300f, Vector3.Distance(start.Value, end.Value) * c.Mult);
        return c.Final;
    }

    private static void AddLegs(Ctx c, RoutePlan p, List<string> path, bool loaded, Vector3? start, Vector3? end)
    {
        for (int i = 0; i < path.Count; i++)
        {
            var l = new RouteLeg { Sector = path[i], From = i > 0 ? path[i - 1] : null, To = i < path.Count - 1 ? path[i + 1] : null, Loaded = loaded };
            l.Dist = LegDist(c, l, i == 0 ? start : null, i == path.Count - 1 ? end : null);
            float min = l.Dist / c.SpeedIn(l.Sector) / 60f * c.TimeScale;
            if (l.To != null)
            {
                min += JourneyTracker.k_additionalDrivingTimeForWarp;
                l.WarpMin = Warp(c, l.Sector, l.To);
                l.Toll = Toll(c, l.Sector, l.To, loaded);
            }
            else if (c.Job.Story != null && (c.Job.Story.End == StoryEnd.Sector || (c.Job.Story.End == StoryEnd.Trailer && loaded))) l.Dist = min = 0f;
            else if (c.Job.StoryTravel) min += 0.5f;
            else if (c.Job.Dest == null) min += Mathf.Max(0.5f, ProceduralJobGenerator.hitchingMins) + 0.5f;
            else if (c.Job.Dest.Kind == Service.Sector) l.Dist = min = 0f;
            else min += 1f;
            l.BaseMin = min;
            min *= Learning.Blend("timeRatio", 1f);
            l.DriveMin = l.From != null && l.To != null ? Learning.Blend("leg:" + l.Key, min) : min;
            float risk = Risk(c, l.Sector, loaded, p.Warnings);
            l.Unsafe = risk >= 6f || GalacticMapState.WeatherWarningInSector(S(c, l.Sector)) != WeatherType.None;
            p.Risk += risk;
            p.Legs.Add(l);
            p.Dist += l.Dist; p.DriveMin += l.DriveMin; p.WarpMin += l.WarpMin; p.Tolls += l.Toll;
        }
    }

    private static RoutePlan Build(Ctx c, RouteKind k, List<string> a, List<string> b, bool hitched, bool autoPickup)
    {
        var j = c.Job; var tw = GameAccess.Tweakers;
        var p = new RoutePlan { Kind = k, Title = k.ToString() };
        Vector3? here = GameAccess.TruckWorld;
        Vector3? drop = j.DropBay.Length > 0 && BayPos(c, j.DropSector, j.DropBay, out var dp) ? dp : (Vector3?)null;
        if (j.StoryTravel)
        {
            var target = j.DropSector == GameAccess.CurrentSectorId() ? StoryJobs.Locate(j) : null;
            AddLegs(c, p, a, hitched, here, target != null ? target.Pos : (Vector3?)null);
        }
        else if (hitched) AddLegs(c, p, b, true, here, drop);
        else
        {
            Vector3? pick = BayPos(c, j.PickupSector, j.PickupBay, out var pp) ? pp : (Vector3?)null;
            try { if (j.CargoIds.Count > 0) pick = CargoTracker.GetWorldPositionByTrackingId(j.CargoIds[0]); } catch { }
            AddLegs(c, p, a, false, here, pick);
            AddLegs(c, p, b, true, pick, drop);
        }

        // Just in Time: wait before the last jump so the truck enters the destination sector
        // once the window is open. Short waits are spent driving slower, long ones asleep.
        float total = p.DriveMin + p.WarpMin;
        long now = GameAccess.NowTicks;
        if (j.Jit)
        {
            int last = p.LastJump;
            float window = Mathf.Max(1f, GameAccess.MinutesBetween(j.WindowBegin, j.WindowEnd));
            float before = last >= 0 ? total - p.Legs[last + 1].DriveMin : total;
            float drive = last >= 0 ? p.DriveMin - p.Legs[last + 1].DriveMin : p.DriveMin;
            float early = last >= 0
                ? GameAccess.MinutesBetween(now, EnterAt(j)) - before
                : GameAccess.MinutesBetween(now, j.WindowBegin) + Mathf.Min(2f, window * 0.2f) - total;
            if (early > 0f)
            {
                p.WaitMin = early;
                if (early <= drive * 0.6f) p.SpeedScale = Mathf.Clamp(drive / (drive + early), 0.6f, 1f);
                else if (last < 0 || early >= SleepStep)
                {
                    // Sectors that restrict parking all have parking bays.
                    string where = j.DropSector;
                    if (last >= 0)
                    {
                        int at = last;
                        for (int i = last; i >= 0 && p.Legs[i].Loaded; i--) if (!p.Legs[i].Unsafe) { at = i; break; }
                        where = p.Legs[at].Sector;
                    }
                    float step = SleepStep;
                    float mins = Mathf.Max(step, Mathf.Floor((early + (last >= 0 ? SleepSlack(j, p) : 0f)) / step) * step);
                    p.Stops.Add(new PlannedStop { Kind = StopKind.Sleep, Sector = where, Minutes = mins });
                    p.WaitMin = Mathf.Max(early, mins);
                }
            }
        }
        total += p.WaitMin;

        PlanFuel(c, p);
        PlanSupplies(c, p, total, hitched);
        if (p.WaitMin > 0f)
        {
            // Stop time comes out of the wait.
            float extra = p.DriveMin + p.WarpMin + p.WaitMin - total;
            p.WaitMin = Mathf.Max(0f, p.WaitMin - extra);
        }
        total = p.DriveMin + p.WarpMin + p.WaitMin;
        p.TotalMin = total;
        p.Arrival = GameAccess.AddMinutes(now, total);
        p.Fee = j.UsesTravelFee ? ModConfig.TravelFee(p.Jumps, GameAccess.Miles(p.Dist)) : (long)Math.Round(j.Payout * ModConfig.FeePercent / 100.0);
        if (j.Story != null)
        {
            if (j.Story.End == StoryEnd.Bay && j.DropBay.Length == 0) p.Warnings.Insert(0, "The drop bay is assigned on arrival in " + GameAccess.SectorLabel(j.DropSector) + ".");
            if (j.Story.Kind == StoryKind.Pickup) p.Warnings.Insert(0, "This trip ends once the trailer is hitched.");
            if (!hitched && !j.StoryTravel && j.Story.Cargo > 0 && !StoryJobs.CanTow(j.Story.Cargo) && j.PickupSector == GameAccess.CurrentSectorId())
                p.Warnings.Insert(0, "The game does not allow towing this trailer yet. You may need to hitch it yourself.");
        }

        if (j.HasDeadline && p.Arrival > j.WindowEnd)
        {
            float late = GameAccess.MinutesBetween(j.WindowEnd, p.Arrival);
            p.Late = true;
            p.Penalty = Math.Min(j.Payout, (long)(late * tw.latePenaltyPerMinute * c.DeductMult));
            p.Warnings.Insert(0, $"No route arrives on time. Expected {GameAccess.Duration(late)} late.");
        }
        return p;
    }

    private static void PlanFuel(Ctx c, RoutePlan p)
    {
        float fuel = c.Fuel;
        float totalUse = 0f;
        foreach (var l in p.Legs) totalUse += l.Dist * c.FuelPerM;
        p.FuelUsed = totalUse;
        float used = 0f;
        int lastStation = -1; float fuelAtStation = 0f, usedAtStation = 0f;
        bool toFuel = c.Job.Dest != null && c.Job.Dest.Kind == Service.Fuel;
        for (int i = 0; i < p.Legs.Count; i++)
        {
            var l = p.Legs[i];
            if (toFuel && i == p.Legs.Count - 1)
            {
                // The player refuels on arrival, so only stop on the way if the tank would run dry.
                if (fuel - l.Dist * c.FuelPerM >= c.Cap * 0.05f) return;
            }
            else if (Has(c, l.Sector, SectorFeature.Fuel)) { lastStation = i; fuelAtStation = fuel; usedAtStation = used; }
            float use = l.Dist * c.FuelPerM;
            if (fuel - use < c.Reserve)
            {
                if (lastStation < 0)
                {
                    if (fuel - use < 0f) { p.Warnings.Add("Not enough fuel to reach a fuel station."); return; }
                }
                else
                {
                    var st = p.Legs[lastStation];
                    float need = totalUse - usedAtStation + c.Reserve;
                    float margin = p.Kind == RouteKind.Cheapest ? 0.05f : p.Kind == RouteKind.Fastest ? 0.1f : 0.2f;
                    float target = Mathf.Min(c.Cap, need + c.Cap * margin);
                    float add = target - fuelAtStation;
                    if (add > 50f)
                    {
                        var s = new PlannedStop { Kind = StopKind.Fuel, Sector = st.Sector, BeforePickup = !st.Loaded, Litres = add, Cost = (long)Math.Ceiling(add * FuelPrice(c, st.Sector)) };
                        p.Stops.Insert(p.Stops.FindAll(x => x.Kind != StopKind.Sleep).Count, s); p.FuelCost += s.Cost; p.DriveMin += 1.5f;
                        fuel += add;
                    }
                    else if (fuel - use < 0f) { p.Warnings.Add("The gap between fuel stations is longer than one tank."); return; }
                    lastStation = -1;
                }
            }
            fuel -= use; used += use;
        }
    }

    private static void PlanSupplies(Ctx c, RoutePlan p, float minutes, bool hitched)
    {
        var s = c.Sup;
        float need = minutes + 30f;
        int cells = s.CellMin < need ? Mathf.Clamp(Mathf.CeilToInt((need - s.CellMin) / s.CellFull), 1, 4) : 0;
        int filters = s.FilterMin < need ? Mathf.Clamp(Mathf.CeilToInt((need - s.FilterMin) / s.FilterFull), 1, 4) : 0;
        if (cells == 0 && filters == 0) return;
        string what = cells > 0 && filters > 0 ? "power cells and air filters" : cells > 0 ? "power cells" : "air filters";
        if (!hitched)
        {
            foreach (var l in p.Legs)
            {
                if (l.Loaded || !Has(c, l.Sector, SectorFeature.Shop)) continue;
                var st = new PlannedStop { Kind = StopKind.Supply, Sector = l.Sector, BeforePickup = true, Cells = cells, Filters = filters, Cost = cells * s.CellPrice + filters * s.FilterPrice };
                p.Stops.Insert(0, st); p.SupplyCost += st.Cost; p.DockCost += AutoDockLink.Fee; p.DriveMin += 3f;
                return;
            }
        }
        p.Warnings.Add($"You may run short of {what} mid-haul, and shops cannot be docked at with a trailer.");
    }
}
