using System;
using System.Collections.Generic;
using Il2Cpp;
using Il2Cppcom.monsterandmonster.Menu;
using UnityEngine;

namespace TripCruseControl;

internal enum Service { Sector, JobBoard, Fuel, Shop, BlackMarket, Repairs, BodyShop, PaintShop, Upgrades, Parking }

internal sealed class Destination
{
    public Service Kind;
    public string Sector = "", SectorName = "", Place = "";
    public Vector3? Pos, Avoid;
    public string AvoidGroup = "";
    public bool Dock, Visited;
    public float FuelPrice;
    public RoutePlan Plan;

    public string Label => Kind == Service.Sector ? GameAccess.SectorLabel(Sector) : Destinations.Name(Kind) + " in " + GameAccess.SectorLabel(Sector);

    // True for spots that belong to the place just visited.
    public bool Avoids(Spot s) => Avoid.HasValue && Destinations.SamePlace(s, Avoid.Value, AvoidGroup);
}

internal sealed class SectorChoice
{
    public string Id, Name, Zone;
    public bool Here;
    public int Jumps;
    public float Minutes;
    public Destination Itself;
    public readonly List<Destination> Services = new List<Destination>();
}

internal sealed class DestinationList
{
    public string Here;
    public bool LowFuel;
    public readonly List<Destination> Closest = new List<Destination>();
    public readonly List<SectorChoice> Sectors = new List<SectorChoice>();
}

// A dock or drive-in zone in the loaded sector.
internal sealed class Spot
{
    public Service Kind;
    public Vector3 Pos;
    public DockingBay Bay;
    public AmenityTriggerZone Zone;
    public bool Free = true;
    public string Place = "", Group = "";

    // Parts shops at upgrade garages stock little, so general shops come first.
    public float Rank(Vector3 from) => Vector3.Distance(Pos, from) + (Bay != null && Bay.IsRecoveryBay ? 50000f : 0f);
}

internal static class Destinations
{
    private static readonly Service[] Order = { Service.JobBoard, Service.Fuel, Service.Shop, Service.BlackMarket, Service.Repairs, Service.BodyShop, Service.PaintShop, Service.Upgrades, Service.Parking };

    public static string Name(Service s)
    {
        switch (s)
        {
            case Service.JobBoard: return "Job board";
            case Service.Fuel: return "Fuel";
            case Service.Shop: return "Shop";
            case Service.BlackMarket: return "Black market";
            case Service.Repairs: return "Repairs";
            case Service.BodyShop: return "Body shop";
            case Service.PaintShop: return "Paint shop";
            case Service.Upgrades: return "Upgrades";
            case Service.Parking: return "Parking";
            default: return "Sector";
        }
    }

    // Wording for "driving to the ...".
    public static string Spot(Service s)
    {
        switch (s)
        {
            case Service.Fuel: return "fuel pump";
            case Service.Repairs: return "repair shop";
            case Service.Upgrades: return "upgrade shop";
            case Service.Parking: return "parking bay";
            default: return Name(s).ToLowerInvariant();
        }
    }

    public static bool Towing { get { var t = GameAccess.Truck; return t != null && t.HitchedTrailersCount > 0; } }

    // ---------- Live spots ----------

    private static bool IsBlackMarket(ShopDescription d)
    {
        if (d == null) return false;
        return d.contrabandTraded == ContrabandTraded.UseContrabandOverride || (d.name ?? "").IndexOf("BlackMarket", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static Service KindOf(StationAmenity a, ShopDescription d)
    {
        switch (a)
        {
            case StationAmenity.JobsBoard: return Service.JobBoard;
            case StationAmenity.FuelPump: return Service.Fuel;
            case StationAmenity.Shop: return IsBlackMarket(d) ? Service.BlackMarket : Service.Shop;
            case StationAmenity.Repairs: return Service.Repairs;
            case StationAmenity.BodyShop: return Service.BodyShop;
            case StationAmenity.PaintShop: return Service.PaintShop;
            case StationAmenity.UpgradeShop: return Service.Upgrades;
            case StationAmenity.ParkingBay: return Service.Parking;
            default: return Service.Sector;
        }
    }

    private static Spot FromBay(DockingBay b)
    {
        var shop = b.ShopDescription;
        var k = KindOf(b.AmenityType, shop);
        if (k == Service.Sector) return null;
        var st = b.ParentStation;
        string station = st != null ? st.StationNameDisplayString ?? "" : "";
        string what = shop != null ? b.AmenityDisplayName ?? shop.shopDisplayName ?? "" : "";
        if (what == station || what == "Shop") what = "";
        return new Spot
        {
            Kind = k, Bay = b, Pos = GameAccess.WorldOf(b), Free = DockApproach.Free(b),
            Group = st != null ? st.Pointer.ToString() : "",
            Place = what.Length > 0 && station.Length > 0 ? what + ", " + station : what + station
        };
    }

    public static List<Spot> Spots()
    {
        var list = new List<Spot>();
        try
        {
            foreach (var z in GameAccess.FindAll<AmenityTriggerZone>())
            {
                if (z == null || !z.enabled || (z.unlockFlag != null && !z.unlockFlag.Get())) continue;
                var shop = z.shopDescription;
                var k = KindOf(z.amenityType, shop);
                if (k == Service.Sector) continue;
                GameAccess.ZoneBox(z.m_collider, z.transform, out Vector3 c, out _, out _);
                list.Add(new Spot { Kind = k, Zone = z, Pos = GameAccess.ToWorld(c), Place = shop != null ? shop.shopDisplayName ?? "" : "" });
            }
            var bays = DockingBay.AllActiveBays;
            for (int i = 0; bays != null && i < bays.Count; i++)
            {
                var b = bays[i];
                if (b == null || b.IsQuestBay) continue;
                var av = b.BayAvailability;
                if (av == DockingBay.Availability.NotAvailable || av == DockingBay.Availability.Uninitialised || av == DockingBay.Availability.QuestBay) continue;
                var s = FromBay(b);
                if (s != null) list.Add(s);
            }
        }
        catch (Exception ex) { Log.Error("Find destinations", ex); }
        return list;
    }

    public static Spot CurrentDock()
    {
        var bays = DockingBay.AllActiveBays;
        Spot best = null; float bd = 80f;
        for (int i = 0; bays != null && i < bays.Count; i++)
        {
            var b = bays[i];
            if (b == null) continue;
            if (b.BayAvailability == DockingBay.Availability.OccupiedByPlayer) return FromBay(b);
            float d = Vector3.Distance(GameAccess.WorldOf(b), GameAccess.TruckWorld);
            if (d < bd) { bd = d; best = FromBay(b); }
        }
        return best;
    }

    public static bool DockedAt(Service k)
    {
        var t = GameAccess.Truck;
        if (t == null || !t.IsDocked || k == Service.Sector) return false;
        var s = CurrentDock();
        return s != null && s.Kind == k;
    }

    // Pumps and bays come in clusters, so the whole cluster counts as one place.
    public static bool SamePlace(Spot s, Vector3 at, string group) =>
        Vector3.Distance(s.Pos, at) < 500f || (group.Length > 0 && s.Group == group);

    // ---------- Sector data ----------

    private static QuestFlag _customFlag;

    // Body and paint shops open once the truck's warranty has expired.
    private static bool CustomisingOpen()
    {
        try
        {
            if (_customFlag == null)
            {
                var t = GameAccess.Find<QuestFlagTracker>();
                var all = t != null && t.m_allQuestFlags != null ? t.m_allQuestFlags.AllFlags : null;
                for (int i = 0; all != null && i < all.Count; i++)
                    if (all[i] != null && all[i].name == "QF_Unlock_WarrantyExpired") { _customFlag = all[i]; break; }
            }
            return _customFlag == null || _customFlag.Get();
        }
        catch (Exception ex) { Log.Error("Customisation unlock", ex); return true; }
    }

    private static bool Offers(SectorFeature f, Service k, bool custom)
    {
        switch (k)
        {
            case Service.Fuel: return (f & SectorFeature.Fuel) != 0;
            case Service.JobBoard: return (f & SectorFeature.JobBoard) != 0;
            // Black market hideouts with no job board have no regular shop.
            case Service.Shop: return (f & SectorFeature.Shop) != 0 && ((f & SectorFeature.BlackMarket) == 0 || (f & SectorFeature.JobBoard) != 0);
            case Service.BlackMarket: return (f & SectorFeature.BlackMarket) != 0;
            // The game's flags are named after older services.
            case Service.BodyShop: return custom && (f & SectorFeature.Customization) != 0;
            case Service.PaintShop: return custom && (f & SectorFeature.Spray) != 0;
            case Service.Upgrades: return (f & (SectorFeature.Repair | SectorFeature.Tuning)) != 0;
            default: return false;
        }
    }

    private static bool Docked(Service k) => k == Service.JobBoard || k == Service.Shop || k == Service.BlackMarket;

    public static DestinationList Build()
    {
        var list = new DestinationList();
        var travel = new RoutePlanner.Travel();
        list.Here = travel.Here;
        list.LowFuel = GameAccess.FuelFraction < Mathf.Max(0.3f, ModConfig.FuelReserve.Value + 0.1f);
        Vector3 me = GameAccess.TruckWorld;
        var spots = Spots();
        spots.Sort((a, b) => a.Rank(me).CompareTo(b.Rank(me)));

        // The place just used, or wherever the truck is parked now.
        Service lastKind = Service.Sector; Vector3 lastPos = me; string lastGroup = "";
        if (_last != null && _last.Sector == list.Here && _hasSpot) { lastKind = _last.Kind; lastPos = _lastPos; lastGroup = _lastGroup; }
        else
        {
            var t = GameAccess.Truck;
            var now = t != null && t.IsDocked ? CurrentDock() : spots.Find(s => s.Zone != null && s.Zone.m_truckInTrigger);
            if (now != null) { lastKind = now.Kind; lastPos = now.Pos; lastGroup = now.Group; }
        }

        var best = new Dictionary<Service, Destination>();
        var bestScore = new Dictionary<Service, float>();
        void Offer(Destination d)
        {
            // Prefer somewhere legal to carry current contraband.
            float score = d.Plan.TotalMin + (travel.Bans(d.Sector) ? 100000f : 0f);
            if (!bestScore.TryGetValue(d.Kind, out float old) || score < old) { bestScore[d.Kind] = score; best[d.Kind] = d; }
        }

        bool custom = CustomisingOpen();
        var zoneRank = new Dictionary<string, float>();
        var zones = GalacticMapState.zones;
        var seen = new HashSet<string>();
        for (int zi = 0; zones != null && zi < zones.Count; zi++)
        {
            var z = zones[zi];
            if (z == null || z.zoneId == null || GalacticMapState.ZoneLocked(z.zoneId)) continue;
            string zname = string.IsNullOrEmpty(z.displayName) ? "Zone " + z.displayZoneNumber : z.displayName;
            var secs = z.sectors;
            for (int i = 0; secs != null && i < secs.Count; i++)
            {
                string id = GameAccess.SectorId(secs[i]);
                if (id.Length == 0 || !seen.Add(id) || !travel.Reachable(id)) continue;
                var m = GameAccess.Meta(id);
                if (m == null || (id != list.Here && GalacticMapState.SectorLocked(m.sectorId))) continue;
                var sc = new SectorChoice { Id = id, Name = GameAccess.SectorLabel(id), Zone = zname, Here = id == list.Here };

                Destination Make(Service k, Spot s)
                {
                    var d = new Destination { Kind = k, Sector = id, SectorName = sc.Name };
                    if (s != null) { d.Pos = s.Pos; d.Dock = s.Bay != null; d.Place = s.Place; }
                    else if (k != Service.Sector)
                    {
                        var docks = m.dockingBays;
                        bool any = docks != null && docks.Count > 0;
                        d.Dock = any && Docked(k);
                        if (d.Dock) d.Pos = docks[0].position;
                    }
                    if (k == Service.Fuel) d.FuelPrice = travel.FuelPrice(id);
                    d.Plan = travel.Plan(d);
                    return d;
                }

                if (sc.Here)
                {
                    foreach (var k in Order)
                    {
                        var mine = spots.FindAll(s => s.Kind == k);
                        if (mine.Count == 0) continue;
                        var pick = mine.Find(s => s.Free) ?? mine[0];
                        var d = Make(k, pick);
                        if (d == null) continue;
                        sc.Services.Add(d);
                        if (k != lastKind) { Offer(d); continue; }
                        d.Visited = true;
                        var others = mine.FindAll(s => !SamePlace(s, lastPos, lastGroup));
                        if (others.Count == 0) continue;
                        var o = Make(k, others.Find(s => s.Free) ?? others[0]);
                        if (o == null) continue;
                        o.Avoid = lastPos; o.AvoidGroup = lastGroup;
                        Offer(o);
                    }
                }
                else
                {
                    sc.Itself = Make(Service.Sector, null);
                    if (sc.Itself == null) continue;
                    sc.Jumps = sc.Itself.Plan.Jumps; sc.Minutes = sc.Itself.Plan.TotalMin;
                    var f = m.SectorFeatures;
                    foreach (var k in Order)
                    {
                        if (!Offers(f, k, custom)) continue;
                        var d = Make(k, null);
                        if (d == null) continue;
                        sc.Services.Add(d);
                        Offer(d);
                    }
                }
                list.Sectors.Add(sc);
                if (!zoneRank.TryGetValue(zname, out float zr) || sc.Minutes < zr) zoneRank[zname] = sc.Minutes;
            }
        }
        list.Sectors.Sort((a, b) =>
        {
            if (a.Zone != b.Zone) { int c = zoneRank[a.Zone].CompareTo(zoneRank[b.Zone]); return c != 0 ? c : string.CompareOrdinal(a.Zone, b.Zone); }
            return a.Here != b.Here ? (a.Here ? -1 : 1) : a.Minutes.CompareTo(b.Minutes);
        });
        if (list.LowFuel && best.TryGetValue(Service.Fuel, out var fuel)) list.Closest.Add(fuel);
        foreach (var k in Order) if (best.TryGetValue(k, out var d) && !list.Closest.Contains(d)) list.Closest.Add(d);
        return list;
    }

    // ---------- Watcher ----------

    private enum Watch { None, Delivery, AtStop, Offer }
    private static Watch _watch;
    private static Destination _last;
    private static Vector3 _lastPos;
    private static string _lastGroup = "", _delivered = "";
    private static bool _hasSpot, _used, _wasDocked;
    private static float _poll, _quiet, _age;
    private static readonly HashSet<string> JobsBefore = new HashSet<string>();

    public static bool Holding;

    private static void Hold(bool on) { Holding = on; AutoDockLink.HoldPopup(on || PopupGui.Visible); }

    public static void Clear()
    {
        Hold(false);
        _watch = Watch.None; _last = null; _hasSpot = _used = _wasDocked = false;
        _delivered = ""; _quiet = _age = 0f; JobsBefore.Clear();
    }

    public static void Delivered(string jobId)
    {
        Clear();
        _delivered = jobId ?? "";
        _watch = Watch.Delivery;
    }

    public static void Arrived(Destination d, Vector3 pos, bool hasSpot, bool parked)
    {
        Clear();
        if (d.Kind == Service.Sector) return;
        _last = d; _lastPos = pos; _hasSpot = hasSpot;
        if (hasSpot)
        {
            var s = Spots().Find(x => x.Kind == d.Kind && Vector3.Distance(x.Pos, pos) < 5f);
            if (s != null) _lastGroup = s.Group;
        }
        var t = GameAccess.Truck;
        _wasDocked = t != null && t.IsDocked;
        if (hasSpot && !_wasDocked && parked) Hold(true);
        foreach (var q in JobTrip.ActiveJobs()) JobsBefore.Add(q.questId);
        _watch = Watch.AtStop;
    }


    // True when no game menu or popup is showing.
    public static bool ScreenClear()
    {
        try
        {
            if (GameAccess.GamePaused || Time.timeScale <= 0f) return false;
            var p = PopupState.instance;
            if (p != null && (p.IsPopupActive() || p.isPopupLoading)) return false;
            var m = MenuState.instance;
            return m == null || m.RootScreen;
        }
        catch (Exception ex) { Log.Error("Screen check", ex); return !GameAccess.GamePaused; }
    }

    private static bool ServiceScreenOpen()
    {
        var m = MenuState.instance;
        if (m == null || m.RootScreen || m.currentInstance == null) return false;
        var s = m.currentInstance.GetComponentInChildren<ScreenController>();
        if (s == null) return false;
        string n = s.GetIl2CppType().Name;
        return n == "RefuelScreen" || n == "ShopScreen" || n == "JobBoardScreen" || n == "SleepScreen" || n.StartsWith("Docked");
    }

    public static void Tick(float dt)
    {
        if (_watch == Watch.None && _last == null) return;
        if (TripController.Active) { Clear(); return; }
        if (GameAccess.Warping) { if (_last != null) Clear(); return; }
        _poll -= dt;
        if (_poll > 0f) return;
        const float step = 0.25f;
        _poll = step;
        try { WatchStep(step); }
        catch (Exception ex) { Log.Error("Destination watcher", ex); Clear(); }
    }

    private static void WatchStep(float dt)
    {
        var truck = GameAccess.Truck;
        if (truck == null) return;
        _age += dt;
        if (_last != null && GameAccess.CurrentSectorId() != _last.Sector) { Clear(); return; }
        if (Holding && (truck.IsDocked || Vector3.Distance(GameAccess.TruckWorld, _lastPos) > 150f)) Hold(false);
        if (PopupGui.Visible)
        {
            // The player opened it themselves.
            if (_watch == Watch.Delivery) Clear(); else _watch = Watch.None;
            return;
        }
        bool clear = ScreenClear();

        switch (_watch)
        {
            case Watch.None:
                if (_hasSpot && Vector3.Distance(GameAccess.TruckWorld, _lastPos) > 1500f) Clear();
                return;
            case Watch.Delivery:
                if (_age > 600f) { Clear(); return; }
                if (!clear || !GameAccess.Seated || Towing || truck.IsDocked || StoryJobs.OfferPending) { _quiet = 0f; return; }
                _quiet += dt;
                if (_quiet < 2.5f) return;
                bool paid = !JobTrip.ActiveJobs().Exists(q => q.questId == _delivered);
                if (!paid && _age < 120f) return;
                Clear();
                if (paid && ModConfig.OfferNextDestination.Value && JobTrip.PendingOffer == null) PopupGui.OpenTravel(false);
                return;
            case Watch.AtStop:
            {
                bool docked = truck.IsDocked;
                if (docked) _wasDocked = true;
                if (!_used && !clear && ServiceScreenOpen()) { _used = true; Log.Info("Service opened at " + _last.Label); }
                bool done = (_used && clear) || (_wasDocked && !docked);
                if (done) { _watch = Watch.Offer; _quiet = 0f; _age = 0f; return; }
                if (_hasSpot && !docked && Vector3.Distance(GameAccess.TruckWorld, _lastPos) > 1000f) Clear();
                return;
            }
            case Watch.Offer:
                if (_age > 600f || Towing) { _watch = Watch.None; return; }
                if (StoryJobs.OfferPending) { _watch = Watch.None; return; }
                if (!clear || !GameAccess.Seated || Pilot.DockingActive) { _quiet = 0f; return; }
                _quiet += dt;
                if (_quiet < 2f) return;
                _watch = Watch.None;
                var job = JobTrip.ActiveJobs().Find(q => !JobsBefore.Contains(q.questId));
                if (job != null)
                {
                    Log.Info("Job accepted at the stop; offering the job planner.");
                    if (ModConfig.AutoOffer.Value || ModConfig.OfferNextDestination.Value) JobTrip.PendingOffer = job.questId;
                    return;
                }
                if (ModConfig.OfferNextDestination.Value) PopupGui.OpenTravel(false);
                return;
        }
    }
}
