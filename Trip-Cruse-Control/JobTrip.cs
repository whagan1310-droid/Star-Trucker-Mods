using System;
using System.Collections.Generic;
using Il2Cpp;
using UnityEngine;

namespace TripCruseControl;

internal sealed class JobTripInfo
{
    public QuestInstance Job;
    public string Id, Name, CargoName = "", PickupSector = "", PickupBay = "", DropSector = "", DropBay = "";
    public string Unsupported = "";
    public int Payout, Trailers = 1;
    public bool Jit, HasDeadline;
    public Destination Dest;   // set for trips without a job
    public long WindowBegin, WindowEnd;
    public int Fragile, Hazard, Heavy, Oversize, Perishable, Valuable, Heat, Cold, Shock;
    public float MaxTemp = 10000f, MinTemp = -273f, MaxShock = 1000f;
    public readonly List<long> CargoIds = new List<long>();

    public StoryStep Story;
    public bool StoryOff;

    public bool Supported => Unsupported.Length == 0;
    public bool StoryTravel => Story != null && Story.Kind == StoryKind.Travel;
    public bool UsesTravelFee => Story != null && (Story.Kind != StoryKind.Haul || Payout <= 0);

    public bool Owns(long id) => CargoIds.Contains(id) || (Story == null && Job.HasCargoTrackingId(id));
    public float SpeedScale
    {
        get
        {
            float s = 1f;
            if (Fragile > 0) s *= 0.85f - 0.04f * Fragile;
            if (Hazard > 0) s *= 0.92f;
            if (Heavy > 0) s *= 0.9f;
            if (Oversize > 0) s *= 0.9f;
            if (Trailers > 1) s *= 1f - 0.08f * (Trailers - 1);
            return Mathf.Clamp(s, 0.6f, 1f);
        }
    }
    public float Care => 1f + 0.15f * Mathf.Min(Fragile, 3) + 0.1f * Mathf.Min(Hazard, 2) + 0.15f * (Trailers - 1);

    public string CargoNote
    {
        get
        {
            var n = new List<string>();
            if (Trailers > 1) n.Add(Trailers + " trailers");
            if (Fragile > 0) n.Add("fragile");
            if (Hazard > 0) n.Add("hazardous");
            if (Heavy > 0) n.Add("heavy");
            if (Oversize > 0) n.Add("oversized");
            if (Perishable > 0) n.Add("perishable");
            if (Heat > 0) n.Add(MaxTemp < 1000f ? $"keep below {MaxTemp:0}C" : "heat sensitive");
            if (Cold > 0) n.Add($"keep above {MinTemp:0}C");
            if (Shock > 0) n.Add("shock sensitive");
            return n.Count == 0 ? "Standard load" : string.Join(", ", n);
        }
    }

    public void RefreshIds()
    {
        if (Dest != null) return;
        try
        {
            CargoIds.Clear();
            if (Story != null) { if (Story.Cargo > 0) CargoIds.Add(Story.Cargo); }
            else
            {
                long one = Job.CargoTrackingId();
                if (one > 0) CargoIds.Add(one);
                var many = Job.CargoTrackingIds();
                for (int i = 0; many != null && i < many.Count; i++) if (many[i] > 0 && !CargoIds.Contains(many[i])) CargoIds.Add(many[i]);
            }
            // Multi-trailer jobs only list the lead trailer.
            if (CargoIds.Count > 0)
            {
                var linked = CargoTracker.GetCargoInSameMultiTrailer(CargoIds[0]);
                for (int i = 0; linked != null && i < linked.Count; i++)
                    if (linked[i] != null && !CargoIds.Contains(linked[i].trackingId)) CargoIds.Add(linked[i].trackingId);
            }
        }
        catch (Exception ex) { Log.Error("Cargo ids", ex); }
    }

    public bool Hitched
    {
        get
        {
            try
            {
                var truck = GameAccess.Truck;
                if (Dest != null || truck == null || truck.HitchedTrailersCount == 0) return false;
                if (StoryTravel) return Story.Towing;
                if (CargoIds.Count == 0) RefreshIds();
                for (int i = 0; i < truck.HitchedTrailersCount; i++)
                {
                    var c = truck.GetHitchedContainer(i);
                    if (c != null && Owns(c.trackingId)) return true;
                }
                foreach (long id in CargoIds) if (CargoTracker.CheckHitched(id)) return true;
                return false;
            }
            catch (Exception ex) { Log.Error("Hitch check", ex); return false; }
        }
    }

    // Where the trailer is now, which may differ from the pickup sector.
    public string CargoSector
    {
        get
        {
            try
            {
                if (CargoIds.Count == 0) RefreshIds();
                if (CargoIds.Count > 0)
                {
                    string s = GameAccess.SectorId(CargoTracker.GetCurrentSectorByTrackingId(CargoIds[0]));
                    if (s.Length > 0) return s;
                }
            }
            catch (Exception ex) { Log.Error("Cargo sector", ex); }
            return PickupSector;
        }
    }

    public CargoContainer FindCargo()
    {
        RefreshIds();
        CargoContainer any = null;
        foreach (long id in CargoIds)
        {
            var c = CargoTracker.GetCargoInstanceByTrackingId(id);
            if (c == null) continue;
            if (MultiTrailerHelper.TrailerIsSingleOrFront(id)) return c;
            any = c;
        }
        if (any != null)
        {
            var linked = MultiTrailerHelper.GetLinkedTrailers(any.trackingId);
            for (int i = 0; linked != null && i < linked.Count; i++)
                if (linked[i] != null && MultiTrailerHelper.TrailerIsSingleOrFront(linked[i].trackingId)) return linked[i];
            return any;
        }
        return null;
    }

    // Some jobs reveal or change the drop bay on arrival.
    public void RefreshDropBay()
    {
        try
        {
            if (Job == null || GameAccess.CurrentSectorId() != DropSector) return;
            if (Story != null)
            {
                if (Story.End != StoryEnd.Bay) return;
                if (Story.BayHidden)
                {
                    if (!StoryJobs.DropReady(this)) return;
                    Story.BayHidden = false;
                }
                string sb = StoryJobs.DropBay(this);
                if (sb.Length > 0) DropBay = sb;
                if (DropBay.Length > 0 && DropoffDriver.FindBay(DropBay) != null) return;
                foreach (var c in GameAccess.FindAll<CargoBay>())
                {
                    var exp = c != null ? c.GetExpectedTrailers() : null;
                    for (int i = 0; exp != null && i < exp.Count; i++)
                        if (exp[i] != null && Owns(exp[i].trackingId)) { Log.Info("Found story drop bay " + c.bayId + "."); DropBay = c.bayId; return; }
                }
                return;
            }
            string b = Job.DropOffBay();
            if (!string.IsNullOrEmpty(b)) DropBay = b;
            var cur = DropoffDriver.FindBay(DropBay);
            if (cur != null && cur.activated) return;
            foreach (var c in GameAccess.FindAll<CargoBay>())
            {
                if (c == null || !c.activated) continue;
                var exp = c.GetExpectedTrailers();
                for (int i = 0; exp != null && i < exp.Count; i++)
                    if (exp[i] != null && Owns(exp[i].trackingId))
                    { Log.Info($"Drop bay changed from {DropBay} to {c.bayId}."); DropBay = c.bayId; return; }
            }
        }
        catch (Exception ex) { Log.Error("Drop bay", ex); }
    }

    public bool Active
    {
        get { if (Dest != null) return true; if (Story != null) return StoryJobs.Live(this) && !StoryJobs.Done(this); try { return QuestTracker.QuestActive(Job); } catch { return false; } }
    }
}

internal static class JobTrip
{
    private static readonly HashSet<string> Known = new HashSet<string>();
    private static bool _seeded;
    private static float _poll;
    public static string PendingOffer;

    public static void Reset() { Known.Clear(); _seeded = false; PendingOffer = null; StoryJobs.Reset(); }

    public static List<QuestInstance> ActiveJobs()
    {
        var list = new List<QuestInstance>();
        try
        {
            if (!QuestTracker.ready) return list;
            var cur = ActiveQuestState.Get()?.currentJob;
            bool story = StoryJobs.Enabled;
            bool curFreight = cur != null && (QuestTracker.GetQuestType(cur) == QuestCatalogue.QuestType.Procedural || (story && StoryJobs.IsStory(cur)));
            if (curFreight) list.Add(cur);
            var other = new List<QuestInstance>();
            if (cur != null && !curFreight) other.Add(cur);
            var all = QuestTracker.ActiveQuestInstances();
            for (int i = 0; all != null && i < all.Count; i++)
            {
                var q = all[i];
                if (q == null || string.IsNullOrEmpty(q.displayName)) continue;
                if (cur != null && q.questId == cur.questId) continue;
                var type = QuestTracker.GetQuestType(q);
                if (type == QuestCatalogue.QuestType.Authored)
                {
                    if (story && StoryJobs.Visible(q) && StoryJobs.Runner(q.questId) != null) { if (q.questParameters.pinned) other.Add(q); else list.Add(q); }
                    continue;
                }
                if (type == QuestCatalogue.QuestType.Procedural) list.Add(q); else other.Add(q);
            }
            list.AddRange(other);
        }
        catch (Exception ex) { Log.Error("Active jobs", ex); }
        return list;
    }

    // Watches for newly accepted jobs.
    public static void Tick(float dt)
    {
        _poll -= dt;
        if (_poll > 0f) return;
        _poll = 1f;
        if (!QuestTracker.ready) return;
        var jobs = ActiveJobs();
        foreach (var q in jobs)
            if (Known.Add(q.questId) && _seeded && ModConfig.AutoOffer.Value && QuestTracker.GetQuestType(q) != QuestCatalogue.QuestType.Authored && !StoryJobs.IsStory(q))
            {
                PendingOffer = q.questId;
                Log.Info("New job accepted: " + q.displayName);
            }
        _seeded = true;
        StoryJobs.Tick();
    }

    public static JobTripInfo Travel(Destination d) => new JobTripInfo { Dest = d, Id = "", Name = d.Label, DropSector = d.Sector, CargoName = d.Label, Trailers = 0 };

    public static JobTripInfo Find(string id)
    {
        foreach (var q in ActiveJobs()) if (q.questId == id) return Read(q);
        return null;
    }

    public static JobTripInfo Read(QuestInstance q)
    {
        var j = new JobTripInfo { Job = q, Id = q.questId ?? "", Name = string.IsNullOrEmpty(q.displayName) ? "Active job" : q.displayName };
        try
        {
            var type = QuestTracker.GetQuestType(q);
            string contract = Log.Try("Contract type", () => q.ContractType(), "") ?? "";
            if (StoryJobs.IsStory(q)) { StoryJobs.Read(j); return j; }
            if (type != QuestCatalogue.QuestType.Procedural) { j.Unsupported = $"{type} jobs are not supported yet. Trip Cruse Control handles standard freight jobs."; return j; }
            if (!string.IsNullOrEmpty(contract) && contract.IndexOf("freight", StringComparison.OrdinalIgnoreCase) < 0 && !string.IsNullOrEmpty(Log.Try("Dock pickup", () => q.PickUpDockingBayId(), "")))
            { j.Unsupported = $"{contract} jobs are not supported yet. Trip Cruse Control handles standard freight jobs."; return j; }

            j.PickupSector = GameAccess.SectorId(q.PickUpSector());
            j.DropSector = GameAccess.SectorId(q.DropOffSector());
            j.PickupBay = q.PickUpBay() ?? "";
            j.DropBay = q.DropOffBay() ?? "";
            if (j.DropBay.Length == 0) { var b = q.DropOffBays(); if (b != null && b.Count > 0) j.DropBay = b[0]; }
            if (j.DropSector.Length == 0 || j.DropBay.Length == 0) { j.Unsupported = "This job has no cargo bay to deliver to, so it is not supported."; return j; }

            j.Payout = q.Credits();
            j.Trailers = Mathf.Max(1, q.CargoCount());
            j.Jit = q.JustInTimeTier() > 0;
            j.Fragile = q.FragileTier(); j.Hazard = q.HazardousTier(); j.Heavy = q.MassTier();
            j.Oversize = q.SizeTier(); j.Perishable = q.PerishableTier(); j.Valuable = q.ValuableTier();
            j.WindowBegin = q.DeliveryWindowBegin().Ticks;
            j.WindowEnd = q.DeliveryWindowEnd().Ticks;
            float left = GameAccess.MinutesBetween(GameAccess.NowTicks, j.WindowEnd);
            j.HasDeadline = j.WindowEnd > 0 && Mathf.Abs(left) < 60f * 24f * 60f;
            if (!j.HasDeadline || j.WindowBegin <= 0) j.Jit = false;
            j.RefreshIds();
            int mt = q.MultiTrailerTier();
            if (mt > 0) j.Trailers = Mathf.Max(j.Trailers, mt + 1);
            if (j.CargoIds.Count > j.Trailers) j.Trailers = j.CargoIds.Count;
            j.Heat = q.HeatTier(); j.Cold = q.ColdTier(); j.Shock = q.ShockTier();

            AddCargo(j, Log.Try("Cargo type", () => q.CargoType()));
            foreach (long id in j.CargoIds) AddCargo(j, Log.Try("Cargo record", () => CargoTracker.GetCargoRecordByTrackingId(id)?.cargoType));
        }
        catch (Exception ex) { Log.Error("Read job", ex); j.Unsupported = "This job could not be read."; }
        return j;
    }

    internal static void AddCargo(JobTripInfo j, CargoType c)
    {
        if (c == null) return;
        if (j.CargoName.Length == 0) j.CargoName = c.displayName;
        // CargoContentState only applies damage when the matching tier is set.
        if (c.heatTier > 0) { j.Heat = Mathf.Max(j.Heat, c.heatTier); j.MaxTemp = Mathf.Min(j.MaxTemp, c.maxSafeTemperature); }
        if (c.coldTier > 0) { j.Cold = Mathf.Max(j.Cold, c.coldTier); j.MinTemp = Mathf.Max(j.MinTemp, c.minSafeTemperature); }
        if (c.shockTier > 0) { j.Shock = Mathf.Max(j.Shock, c.shockTier); j.MaxShock = Mathf.Min(j.MaxShock, c.maxSafeElectrical); }
        j.Fragile = Mathf.Max(j.Fragile, c.fragileTier);
        j.Hazard = Mathf.Max(j.Hazard, c.hazardousTier);
        j.Heavy = Mathf.Max(j.Heavy, c.massTier);
        j.Oversize = Mathf.Max(j.Oversize, c.sizeTier);
        j.Perishable = Mathf.Max(j.Perishable, c.perishableTier);
    }
}
