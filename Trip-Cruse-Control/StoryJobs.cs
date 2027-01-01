using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Il2Cpp;
using UnityEngine;
using Props = Il2CppSystem.Collections.Generic.Dictionary<string, Il2CppSystem.Object>;
using DestType = Il2Cpp.ActiveQuestState.QuestDestinationType;

namespace TripCruseControl;

internal enum StoryKind { Haul, Pickup, Travel }
internal enum StoryEnd { Bay, Trailer, Sector, Point, Dock }

// One drivable stretch of a story job.
internal sealed class StoryStep
{
    public StoryKind Kind;
    public StoryEnd End;
    public string Asset = "", Task = "", Goal = "", Text = "";
    public long Cargo;
    public Identifier Point;
    public float Radius;
    public bool Meet, Towing, BayHidden, Redirected;
    public string SeenDest = "";
    public DestType SeenType;

    public string Key => Asset + "/" + Goal + "/" + Kind;
    public string Summary = "";
    public string Label = "";

    public string Target(JobTripInfo j) => $"{Kind}|{End}|{j.DropSector}|{(BayHidden ? "" : j.DropBay)}|{Cargo}|{(Point != null ? Point.name : "")}";
}

// Reads the current step of a story job and turns it into a trip.
internal static class StoryJobs
{
    private enum T { Other, Pickup, Drop, Sector, Point, Dock }

    private sealed class Task
    {
        public int Index;
        public string Id, Logic, Text;
        public T Kind;
        public bool Optional, Done, Hidden, Deferred, Jit;
        public QuestLogic.RequiredTaskRule Rule;
        public readonly List<string> Req = new List<string>();
        public string Sector = "", Bay = "";
        public long Cargo, WindowBegin;
        public Identifier Point;
        public float Radius;
        public bool Meet;
    }

    private sealed class Quest
    {
        public QuestInstance Job;
        public QuestLogicRunner Runner;
        public string Asset, Here, Dest;
        public DestType DestType;
        public readonly List<Task> Tasks = new List<Task>();
        public Task Current;
    }

    public static bool Enabled => ModConfig.StoryJobs != null && ModConfig.StoryJobs.Value;

    // ---------- Property access ----------

    private static Il2CppSystem.Object Get(Props p, string k)
    {
        if (p == null) return null;
        try { return p.ContainsKey(k) ? p[k] : null; } catch { return null; }
    }

    private static string TypeOf(Il2CppSystem.Object o) { try { return o != null ? o.GetIl2CppType().Name : ""; } catch { return ""; } }

    private static long Long(Props p, string k)
    {
        var o = Get(p, k);
        switch (TypeOf(o))
        {
            case "Int64": return Marshal.ReadInt64(o.Pointer + 16);
            case "DateTime": return Marshal.ReadInt64(o.Pointer + 16) & 0x3FFFFFFFFFFFFFFFL;
            case "Int32": return Marshal.ReadInt32(o.Pointer + 16);
            default: return 0;
        }
    }

    private static float Float(Props p, string k)
    {
        var o = Get(p, k);
        return TypeOf(o) == "Single" ? BitConverter.Int32BitsToSingle(Marshal.ReadInt32(o.Pointer + 16)) : 0f;
    }

    private static string Str(Props p, string k)
    {
        var o = Get(p, k);
        return TypeOf(o) == "String" ? Il2CppInterop.Runtime.IL2CPP.Il2CppStringToManaged(o.Pointer) ?? "" : "";
    }

    private static U Obj<U>(Props p, string k) where U : Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase
    {
        var o = Get(p, k);
        return o != null ? o.TryCast<U>() : null;
    }

    private static string Sec(Props p, string k) => GameAccess.SectorId(Obj<SectorIdentifier>(p, k));

    private static string Clean(string s) => string.IsNullOrEmpty(s) ? "" : Regex.Replace(s, "<[^>]+>", "").Trim();

    // ---------- Quest lookup ----------

    public static QuestLogicRunner Runner(string id)
    {
        try { var a = QuestTracker.ActiveQuestById(id); return a != null ? a.runner : null; } catch { return null; }
    }

    // Authored quests, plus the scripted deliveries the story puts on the job board.
    public static bool IsStory(QuestInstance q)
    {
        try
        {
            if (q == null) return false;
            var type = QuestTracker.GetQuestType(q);
            if (type == QuestCatalogue.QuestType.Authored) return true;
            if (type != QuestCatalogue.QuestType.Procedural || !Enabled) return false;
            var logic = q.questParameters != null ? q.questParameters.questLogic : null;
            if (logic == null) return false;
            string n = logic.name ?? "";
            return !n.StartsWith("Standard") && !n.StartsWith("JustInTime");
        }
        catch { return false; }
    }

    public static bool Visible(QuestInstance q)
    {
        try { return q != null && q.questParameters != null && !q.questParameters.hidden && !string.IsNullOrEmpty(q.displayName); } catch { return false; }
    }

    private static T Classify(string n, Props p)
    {
        if (n.StartsWith("PickUpTrailerTask")) return T.Pickup;
        if (n.StartsWith("DropOffTrailerTask") || n.StartsWith("DeferredDropOffTrailerTask")) return T.Drop;
        if (n.StartsWith("GoToSector") || n.StartsWith("DeferredGoToSector") || n.StartsWith("ArriveDuringDeliveryWindow")) return T.Sector;
        if (n.StartsWith("GoToWaypoint") || n.StartsWith("GoToNavigationPoint") || n.StartsWith("MeetNPC") || Get(p, "navigationPoint") != null) return T.Point;
        if (n.StartsWith("DockAtStation") || n.StartsWith("CheckDockedAt")) return T.Dock;
        return T.Other;
    }

    private static long LinkedCargo(Props p)
    {
        var other = Obj<QuestParameters>(p, "quest");
        if (other == null) return 0;
        var a = QuestTracker.ActiveQuestByAsset(other);
        if (a != null && a.instance != null) { long id = Long(a.instance.generatedProperties, "trackingId"); if (id > 0) return id; }
        return 0;
    }

    private static Quest Load(QuestInstance q)
    {
        var r = Runner(q.questId);
        if (r == null || r.restoring) return null;
        var def = q.questParameters;
        var logic = def != null ? def.questLogic : null;
        if (logic == null || logic.tasks == null) return null;
        var s = new Quest { Job = q, Runner = r, Asset = def.name ?? "", Here = GameAccess.CurrentSectorId(), Dest = GameAccess.SectorId(r.currentDestinationSector), DestType = r.currentDestinationType };
        string cur = r.GetCurrentTaskId();
        var tasks = logic.tasks;
        for (int i = 0; i < tasks.Count; i++)
        {
            var d = tasks[i];
            if (d == null) continue;
            var p = q.GetTaskProperties(d.id);
            var t = new Task { Index = s.Tasks.Count, Id = d.id, Logic = d.taskLogic != null ? d.taskLogic.name : "", Rule = d.requiredRule, Optional = d.completionType == QuestLogic.TaskCompletionType.Optional };
            t.Text = Clean(q.GetTaskDisplayName(d.id));
            t.Kind = Classify(t.Logic, p);
            t.Done = r.CheckTaskCompleted(d.id);
            t.Hidden = t.Logic.Contains("Hidden") || t.Text.Length == 0;
            t.Deferred = t.Logic.StartsWith("Deferred");
            t.Jit = t.Logic.StartsWith("ArriveDuringDeliveryWindow");
            t.Meet = t.Logic.StartsWith("MeetNPC");
            for (int k = 0; d.requiredTasks != null && k < d.requiredTasks.Count; k++) t.Req.Add(d.requiredTasks[k]);
            switch (t.Kind)
            {
                case T.Pickup:
                    t.Cargo = Long(p, "trackingId");
                    if (t.Cargo <= 0) t.Cargo = LinkedCargo(p);
                    break;
                case T.Drop:
                    t.Cargo = Long(p, "trackingId");
                    if (t.Cargo <= 0) t.Cargo = LinkedCargo(p);
                    if (t.Cargo <= 0) t.Cargo = Long(q.generatedProperties, "trackingId");
                    t.Sector = Sec(p, "dropOffSector"); t.Bay = Str(p, "dropOffBay");
                    break;
                case T.Sector:
                    t.Sector = Sec(p, "sector"); t.Cargo = Long(p, "trackingId"); t.WindowBegin = Long(p, "deliveryWindowBegin");
                    break;
                case T.Point:
                    t.Sector = Sec(p, "sector");
                    t.Point = Obj<Identifier>(p, "navigationPoint");
                    if (t.Point == null) t.Point = Obj<Identifier>(p, "identifier");
                    t.Radius = Float(p, "radius");
                    break;
            }
            s.Tasks.Add(t);
            if (t.Id == cur) s.Current = t;
        }
        if (s.Current == null || s.Current.Done) s.Current = s.Tasks.Find(t => !t.Done && Ready(s, t));
        // Optional side tasks should not hide a drivable one that is open at the same time.
        if (s.Current != null && s.Current.Kind == T.Other && s.Current.Optional)
        {
            var alt = s.Tasks.Find(t => !t.Done && t.Kind != T.Other && Ready(s, t) && !t.Hidden);
            if (alt != null) s.Current = alt;
        }
        return s;
    }

    private static Task Find(Quest s, string id) => s.Tasks.Find(t => t.Id == id);

    private static bool Ready(Quest s, Task t)
    {
        if (t.Req.Count == 0) return true;
        int n = 0;
        foreach (var id in t.Req) { var o = Find(s, id); if (o != null && o.Done) n++; }
        switch (t.Rule)
        {
            case QuestLogic.RequiredTaskRule.AnyTrue: return n > 0;
            case QuestLogic.RequiredTaskRule.NoneTrue: return n == 0;
            default: return n == t.Req.Count;
        }
    }

    // The next open task after `t`, when it follows on directly and the player can already see it.
    private static Task Next(Quest s, Task t, HashSet<string> chain)
    {
        for (int i = t.Index + 1; i < s.Tasks.Count; i++)
        {
            var n = s.Tasks[i];
            if (n.Done) continue;
            if (n.Hidden) return null;
            foreach (var id in n.Req) { var o = Find(s, id); if (o != null && !o.Done && !chain.Contains(id)) return null; }
            return n;
        }
        return null;
    }

    private static CargoTracker.CargoRecord Record(long id)
    {
        if (id <= 0) return null;
        try { return CargoTracker.GetCargoRecordByTrackingId(id); } catch { return null; }
    }

    private static bool Hitched(long id)
    {
        if (id <= 0) return false;
        try
        {
            if (CargoTracker.CheckHitched(id)) return true;
            var linked = CargoTracker.GetCargoInSameMultiTrailer(id);
            for (int i = 0; linked != null && i < linked.Count; i++) if (linked[i] != null && CargoTracker.CheckHitched(linked[i].trackingId)) return true;
        }
        catch { }
        return false;
    }

    // ---------- Building the trip ----------

    private static void Manual(JobTripInfo j, Task t)
    {
        j.Story = null;
        j.Unsupported = (t != null && t.Text.Length > 0 ? "Current step: " + t.Text + "\n" : "") + "This step needs you to play it yourself.";
    }

    private static void Stop(JobTripInfo j, Task t, string why)
    {
        j.Story = null;
        j.Unsupported = (t != null && t.Text.Length > 0 ? "Current step: " + t.Text + "\n" : "") + why;
    }

    public static void Read(JobTripInfo j)
    {
        var q = j.Job;
        if (!Enabled) { j.StoryOff = true; j.Unsupported = "Story jobs are turned off. Turn them on to let Trip Cruse Control drive this job."; return; }
        var s = Load(q);
        if (s == null) { j.Unsupported = Runner(q.questId) == null ? "This story job has finished." : "This story job is still loading. Try again in a moment."; return; }
        var cur = s.Current;
        if (cur == null) { j.Unsupported = "This story job has no step to drive right now."; return; }
        var st = new StoryStep { Asset = s.Asset, Task = cur.Id, Goal = cur.Id, Text = cur.Text, SeenDest = s.Dest, SeenType = s.DestType };
        j.Story = st;
        var chain = new HashSet<string> { cur.Id };

        switch (cur.Kind)
        {
            case T.Pickup: Haul(j, s, cur, chain); return;
            case T.Drop: Haul(j, s, cur, chain); return;
            case T.Sector:
            {
                // A scripted delivery whose real destination has not been revealed yet.
                if (cur.Hidden && s.Tasks.Exists(x => x.Logic.StartsWith("DeferredGoToSector") && !x.Done && !Ready(s, x)))
                {
                    long cargo = Long(q.generatedProperties, "trackingId");
                    var rec = Record(cargo);
                    if (rec != null && Hitched(cargo))
                    {
                        st.Cargo = cargo; j.RefreshIds();
                        j.PickupSector = Sec(q.generatedProperties, "pickUpSector"); j.PickupBay = Str(q.generatedProperties, "pickUpBay");
                        st.Kind = StoryKind.Haul;
                        Fill(j, s, rec, null);
                        bool moved = s.Dest.Length > 0 && s.Dest != j.PickupSector && s.DestType != DestType.TrailerPickUp;
                        Redirect(j, moved ? s.Dest : cur.Sector);
                        if (st.Text.Length == 0) st.Text = "Deliver to " + st.Label;
                        return;
                    }
                }
                var n = Next(s, cur, chain);
                if (n != null && n.Kind == T.Pickup && n.Cargo > 0)
                {
                    string at = GameAccess.SectorId(Record(n.Cargo)?.sectorId);
                    if (at.Length == 0 || at == cur.Sector) { chain.Add(n.Id); Haul(j, s, n, chain); return; }
                }
                if (n != null && (n.Kind == T.Drop || (n.Kind == T.Sector && n.Sector == cur.Sector)))
                {
                    var drop = n;
                    var c2 = new HashSet<string>(chain) { n.Id };
                    if (n.Kind == T.Sector) { drop = Next(s, n, c2); if (drop != null) c2.Add(drop.Id); }
                    if (drop != null && drop.Kind == T.Drop && drop.Sector == cur.Sector && Hitched(drop.Cargo))
                    { Haul(j, s, drop, c2, cur.Jit ? cur : n.Jit ? n : null); return; }
                }
                if (n != null && n.Kind == T.Point && n.Sector == cur.Sector) { Travel(j, s, n); return; }
                Travel(j, s, cur); return;
            }
            case T.Point:
            {
                // An optional waypoint on the way to a delivery that is already open.
                if (cur.Optional)
                {
                    var drop = s.Tasks.Find(t => t.Index > cur.Index && !t.Done && t.Kind == T.Drop && !t.Hidden && Ready(s, t) && Hitched(t.Cargo));
                    if (drop != null) { Haul(j, s, drop, chain); return; }
                }
                Travel(j, s, cur); return;
            }
            case T.Dock: Travel(j, s, cur); return;
            default:
                if (cur.Logic == "WaitQuestInterrupted" && s.Dest.Length > 0) { Travel(j, s, cur); return; }
                Manual(j, cur); return;
        }
    }

    private static void Haul(JobTripInfo j, Quest s, Task t, HashSet<string> chain, Task window = null)
    {
        var st = j.Story; var q = s.Job; var gen = q.generatedProperties;
        var rec = Record(t.Cargo);
        if (rec == null) { Stop(j, t, "The trailer for this step is not available yet."); return; }
        st.Cargo = t.Cargo;
        j.RefreshIds();
        j.PickupSector = GameAccess.SectorId(rec.sectorId);
        j.PickupBay = rec.cargoBayId ?? "";
        if (j.PickupSector.Length == 0) j.PickupSector = s.Here;

        Task drop = t.Kind == T.Drop ? t : null;
        string via = "";
        if (drop == null)
        {
            var at = t;
            for (int guard = 0; guard < 4; guard++)
            {
                var n = Next(s, at, chain);
                if (n == null) break;
                chain.Add(n.Id);
                if (n.Kind == T.Drop) { if (n.Cargo == t.Cargo) drop = n; break; }
                if (n.Kind != T.Sector || (n.Cargo > 0 && n.Cargo != t.Cargo)) break;
                if (n.Text.Length > 0 && via.Length == 0) via = n.Sector;
                if (n.Jit) window = n;
                at = n;
            }
        }

        // A scripted job board delivery can advertise one sector and reveal another later.
        string shown = Sec(gen, "dropOffSector");
        if (t.Kind == T.Pickup && shown.Length > 0 && shown != via && s.Tasks.Exists(x => x.Logic.StartsWith("DeferredGoToSector") && !x.Done))
        {
            st.Kind = StoryKind.Haul; st.End = StoryEnd.Sector; st.Goal = t.Id; st.Redirected = true;
            j.DropSector = shown; j.DropBay = "";
            Fill(j, s, rec, null);
            st.Label = GameAccess.SectorLabel(shown);
            return;
        }

        if (drop == null)
        {
            if (j.Hitched) { Stop(j, t, "The trailer is hitched. Waiting for the next step."); return; }
            st.Kind = StoryKind.Pickup; st.End = StoryEnd.Trailer; st.Goal = t.Id;
            j.DropSector = j.PickupSector; j.DropBay = "";
            Fill(j, s, rec, null);
            st.Label = "Trailer pickup in " + GameAccess.SectorLabel(j.PickupSector);
            return;
        }

        st.Kind = StoryKind.Haul; st.End = StoryEnd.Bay; st.Goal = drop.Id;
        j.DropSector = drop.Sector.Length > 0 ? drop.Sector : shown.Length > 0 ? shown : s.Dest;
        j.DropBay = drop.Bay;
        if (j.DropSector.Length == 0) { Stop(j, drop, "The destination for this delivery is not known yet."); return; }
        if (drop.Deferred && !Ready(s, drop)) { st.BayHidden = true; j.DropBay = ""; }
        if (window == null) window = s.Tasks.Find(x => x.Jit && !x.Done && drop.Req.Contains(x.Id));
        Fill(j, s, rec, window);
        st.Label = (j.DropBay.Length > 0 ? "Bay " + j.DropBay : "Delivery") + " in " + GameAccess.SectorLabel(j.DropSector);

        // The story has sent this delivery somewhere else.
        if (j.Hitched && s.Dest.Length > 0 && s.Dest != j.DropSector && s.Dest != j.PickupSector && s.Dest != via && s.DestType != DestType.TrailerPickUp)
            Redirect(j, s.Dest);
    }

    public static void Redirect(JobTripInfo j, string sector)
    {
        var st = j.Story;
        st.End = StoryEnd.Sector; st.Redirected = true; st.Point = null; st.BayHidden = false;
        j.DropSector = sector; j.DropBay = ""; j.Jit = false;
        st.Label = GameAccess.SectorLabel(sector);
    }

    private static void Fill(JobTripInfo j, Quest s, CargoTracker.CargoRecord rec, Task window)
    {
        var q = s.Job; var gen = q.generatedProperties;
        j.Trailers = Mathf.Max(1, j.CargoIds.Count);
        JobTrip.AddCargo(j, rec.cargoType);
        foreach (long id in j.CargoIds) if (id != rec.trackingId) JobTrip.AddCargo(j, Record(id)?.cargoType);
        if (j.CargoName.Length == 0) j.CargoName = "Trailer";
        if (j.Story.Kind != StoryKind.Haul) return;

        int pay = Log.Try("Story payout", () => q.Credits(), 0);
        if (pay <= 0) pay = (int)Long(q.overviewProperties, "baseCredits");
        // Jobs with several deliveries share one payout between them.
        int drops = s.Tasks.FindAll(x => x.Kind == T.Drop).Count;
        j.Payout = pay > 0 && drops > 1 ? Mathf.Max(1, pay / drops) : Mathf.Max(0, pay);

        long now = GameAccess.NowTicks;
        j.WindowBegin = window != null && window.WindowBegin > 0 ? window.WindowBegin : Long(gen, "deliveryWindowBegin");
        j.WindowEnd = Long(gen, "deliveryWindowEnd");
        float left = GameAccess.MinutesBetween(now, j.WindowEnd);
        j.HasDeadline = j.WindowEnd > 0 && Mathf.Abs(left) < 60f * 24f * 60f;
        j.Jit = window != null && j.WindowBegin > 0 && Mathf.Abs(GameAccess.MinutesBetween(now, j.WindowBegin)) < 60f * 24f * 60f;
        if (j.Jit && (!j.HasDeadline || j.WindowEnd <= j.WindowBegin)) { j.WindowEnd = GameAccess.AddMinutes(j.WindowBegin, 120f); j.HasDeadline = true; }
    }

    private static void Travel(JobTripInfo j, Quest s, Task t)
    {
        var st = j.Story;
        st.Kind = StoryKind.Travel; st.Goal = t.Id;
        if (t.Text.Length > 0) st.Text = t.Text;
        st.Towing = Destinations.Towing;
        if (t.Cargo > 0 && !Hitched(t.Cargo)) { Stop(j, t, "Hitch the trailer for this step first."); return; }
        string sector = t.Sector.Length > 0 ? t.Sector : s.Dest;
        switch (t.Kind)
        {
            case T.Point:
                st.End = StoryEnd.Point; st.Point = t.Point; st.Radius = t.Radius; st.Meet = t.Meet;
                if (sector.Length == 0 && t.Point != null && Tracked(t.Point) != null) sector = s.Here;
                break;
            case T.Dock:
                st.End = StoryEnd.Dock;
                if (sector.Length == 0) sector = Sec(s.Job.generatedProperties, "sector");
                if (sector.Length == 0) sector = Sec(s.Job.generatedProperties, "homeSector");
                if (sector.Length == 0)
                    for (int i = t.Index - 1; i >= 0 && sector.Length == 0; i--) sector = s.Tasks[i].Sector;
                if (sector.Length == 0) sector = s.Here;
                break;
            default:
                st.End = StoryEnd.Sector;
                break;
        }
        if (sector.Length == 0) { Manual(j, t); return; }
        j.DropSector = j.PickupSector = sector;
        string name = GameAccess.SectorLabel(sector);
        if (st.End == StoryEnd.Sector && sector == s.Here) { Stop(j, t, "You are already in " + name + "."); return; }

        var truck = GameAccess.Truck;
        j.Trailers = st.Towing ? truck.HitchedTrailersCount : 0;
        if (st.Towing)
            for (int i = 0; i < truck.HitchedTrailersCount; i++)
            {
                var c = truck.GetHitchedContainer(i);
                if (c != null) JobTrip.AddCargo(j, Record(c.trackingId)?.cargoType);
            }
        j.CargoName = st.Text;

        if (sector == s.Here)
        {
            var target = Locate(j);
            if (target == null && st.End == StoryEnd.Dock) { Manual(j, t); return; }
            if (target != null && Vector3.Distance(target.Pos, GameAccess.TruckWorld) < target.Near + 60f)
            { Stop(j, t, "You are already there. Finish this step yourself."); return; }
        }
        st.Label = st.End == StoryEnd.Sector ? name : (st.Meet ? "Meeting point" : st.End == StoryEnd.Dock ? "Station" : "Objective") + " in " + name;
        st.Summary = (st.Text.Length > 0 ? st.Text + "    " : "") + "Destination: " + name;
    }

    // ---------- Live state ----------

    public static bool Done(JobTripInfo j)
    {
        try
        {
            var r = Runner(j.Id);
            if (r == null) return false;
            return !j.Story.Redirected && r.CheckTaskCompleted(j.Story.Goal);
        }
        catch { return false; }
    }

    public static bool Live(JobTripInfo j) { try { return QuestTracker.QuestActive(j.Job); } catch { return false; } }

    public static string Dest(JobTripInfo j, out DestType type)
    {
        type = DestType.None;
        var r = Runner(j.Id);
        if (r == null) return "";
        type = r.currentDestinationType;
        return GameAccess.SectorId(r.currentDestinationSector);
    }

    public static string CurrentTask(JobTripInfo j)
    {
        try { var r = Runner(j.Id); return r != null ? r.GetCurrentTaskId() ?? "" : ""; } catch { return ""; }
    }

    public static string DropBay(JobTripInfo j)
    {
        var p = j.Job.GetTaskProperties(j.Story.Goal);
        return Str(p, "dropOffBay");
    }

    public static bool DropReady(JobTripInfo j)
    {
        var s = Load(j.Job);
        var t = s != null ? Find(s, j.Story.Goal) : null;
        return t == null || Ready(s, t);
    }

    public static bool CanTow(long id)
    {
        var r = Record(id);
        return r == null || r.towingPermission;
    }

    // Trailers the autopilot should leave for the player to hitch.
    public static bool Unusual(CargoContainer c)
    {
        try
        {
            var r = Record(c.trackingId);
            var d = r != null && r.cargoType != null ? r.cargoType.container : null;
            if (d == null) return false;
            string n = (d.name ?? "").ToLowerInvariant();
            // Disabled trucks, loads with a single hitch, and extra long or wide loads.
            return n.Contains("recovery") || d.rearMaglockPos.sqrMagnitude < 0.01f || d.lengthFromMaglockToMaglock > 80f || d.widthScale >= 2f;
        }
        catch { return false; }
    }

    // Another story job that has taken over the same trailer, or replaced the one being driven.
    public static JobTripInfo Successor(JobTripInfo j, HashSet<string> before)
    {
        long cargo = j.Story.Cargo;
        if (cargo <= 0 && Destinations.Towing) cargo = CargoTracker.HitchedCargoId();
        var all = QuestTracker.ActiveQuestInstances();
        JobTripInfo fresh = null;
        for (int i = 0; all != null && i < all.Count; i++)
        {
            var q = all[i];
            if (q == null || q.questId == j.Id || !Visible(q) || !IsStory(q)) continue;
            bool isNew = before != null && !before.Contains(q.questId);
            bool linked = false;
            if (cargo > 0)
            {
                var s = Load(q);
                if (s != null && s.Current != null && s.Current.Kind != T.Other)
                    linked = s.Tasks.Exists(t => t.Cargo == cargo || (t.Kind == T.Pickup && LinkedCargo(q.GetTaskProperties(t.Id)) == cargo));
            }
            if (!linked && !isNew) continue;
            var n = JobTrip.Read(q);
            if (!n.Supported || n.Story == null) continue;
            if (linked) return n;
            if (fresh == null) fresh = n;
        }
        return fresh;
    }

    public static HashSet<string> ActiveIds()
    {
        var set = new HashSet<string>();
        try
        {
            var all = QuestTracker.ActiveQuestInstances();
            for (int i = 0; all != null && i < all.Count; i++) if (all[i] != null) set.Add(all[i].questId);
        }
        catch { }
        return set;
    }

    // ---------- Finding the objective in the loaded sector ----------

    internal sealed class Target
    {
        public Vector3 Pos, Up = Vector3.up;
        public float Near = 150f, Radius;
        public DockingBay Bay;
        public AmenityTriggerZone Zone;
        public bool Enter;   // the truck has to fly inside the zone
    }

    // The tracker is missing while a save unloads.
    private static GameObject Tracked(Identifier id)
    {
        try { return IdentifierTracker.instance != null ? IdentifierTracker.GetGameObject(id) : null; } catch { return null; }
    }

    public static Target Locate(JobTripInfo j)
    {
        try
        {
            var st = j.Story;
            if (st.End == StoryEnd.Sector || st.End == StoryEnd.Trailer || st.End == StoryEnd.Bay) return null;
            GameObject go = st.Point != null ? Tracked(st.Point) : null;
            if (go == null && st.Point != null)
                foreach (var np in GameAccess.FindAll<NavigationPoint>())
                    if (np != null && np.id != null && np.id.name == st.Point.name) { go = np.gameObject; break; }
            if (go == null && (st.End == StoryEnd.Dock || st.Point == null)) go = Marker(j.Job);
            if (go == null) return null;

            var t = new Target { Pos = GameAccess.ToWorld(go.transform.position), Up = go.transform.up };
            t.Zone = go.GetComponentInParent<AmenityTriggerZone>();
            if (t.Zone == null) t.Zone = go.GetComponentInChildren<AmenityTriggerZone>();
            t.Bay = go.GetComponentInParent<DockingBay>();
            if (t.Bay == null) t.Bay = go.GetComponentInChildren<DockingBay>();
            if (t.Zone != null)
            {
                GameAccess.ZoneBox(t.Zone.m_collider, t.Zone.transform, out Vector3 c, out Quaternion rot, out _);
                t.Pos = GameAccess.ToWorld(c); t.Up = rot * Vector3.up; t.Near = 160f;
                return t;
            }
            if (t.Bay != null) { t.Near = 180f; return t; }
            if (st.End == StoryEnd.Dock) { t.Near = 350f; return t; }

            float r = st.Radius;
            if (r <= 0f)
            {
                foreach (var c in go.GetComponentsInChildren<Collider>(true))
                {
                    if (c == null || !c.isTrigger) continue;
                    GameAccess.ZoneBox(c, c.transform, out Vector3 cc, out _, out Vector3 half);
                    var sp = c.TryCast<SphereCollider>();
                    float rad = sp != null ? sp.radius * Mathf.Abs(c.transform.lossyScale.x) : Mathf.Min(half.x, Mathf.Min(half.y, half.z));
                    if (sp != null) cc = c.transform.TransformPoint(sp.center);
                    if (rad > r) { r = rad; t.Pos = GameAccess.ToWorld(cc); }
                }
            }
            if (r <= 0f) r = 150f;
            t.Radius = r; t.Enter = true;
            t.Near = Mathf.Max(20f, r * 0.6f);
            return t;
        }
        catch (Exception ex) { Log.Error("Story target", ex); return null; }
    }

    private static GameObject Marker(QuestInstance q)
    {
        GameObject best = null; float bd = float.MaxValue;
        string asset = q.questParameters.name;
        var pois = PointsOfInterest.Get();
        foreach (var p in GameAccess.FindAll<RegisterPointOfInterest>())
        {
            if (p == null) continue;
            bool mine = false;
            var defs = p.relatedQuestDefs;
            for (int i = 0; defs != null && i < defs.Length; i++) if (defs[i] != null && defs[i].name == asset) { mine = true; break; }
            if (!mine && p.m_relatedQuestInstances != null)
                foreach (var o in p.m_relatedQuestInstances) if (o != null && o.questId == q.questId) { mine = true; break; }
            if (!mine) continue;
            if (p.transform.IsChildOf(GameAccess.Truck.transform)) continue;
            var e = pois != null ? pois.FindEntry(p.gameObject) : null;
            float d = Vector3.Distance(GameAccess.WorldOf(p), GameAccess.TruckWorld) + (e == null || !e.active ? 100000f : 0f) + (p.usingCurrentObjectiveSettings ? 0f : 20000f);
            if (d < bd) { bd = d; best = p.gameObject; }
        }
        return best;
    }

    // ---------- Cutscenes and conversations ----------

    public static bool InCutscene
    {
        get
        {
            try
            {
                var c = QuestCutscene.Instance;
                if (c != null && c.m_cutsceneState != QuestCutscene.CutsceneState.Inactive) return true;
                return QuestCutscene.ShouldHideHUD;
            }
            catch { return false; }
        }
    }

    public static bool Talking
    {
        get
        {
            try
            {
                if (!ConversationState.ready || !ConversationState.ConversationInProgress()) return false;
                var queue = ConversationState.Get()?.conversationsInProgress;
                var cur = queue != null ? queue.current : null;
                if (cur == null) return ConversationState.Get().currentConversation != null;
                // Ambient chatter does not hold up the offer.
                return (cur.type & (ConversationType.Banter | ConversationType.WeatherReport | ConversationType.Holler)) == 0 || (cur.type & ConversationType.Story) != 0;
            }
            catch { return false; }
        }
    }

    // ---------- Offering the next step ----------

    private static readonly Dictionary<string, string> Seen = new Dictionary<string, string>();
    private static readonly Dictionary<string, string> SeenTask = new Dictionary<string, string>();
    private static bool _seeded;
    private static string _offer;
    private static float _quiet, _age, _recheck, _settle, _held;
    private static IntPtr _tracker;

    public static bool OfferPending => _offer != null;

    public static void Reset() { Seen.Clear(); SeenTask.Clear(); _seeded = false; _offer = null; _quiet = _age = _settle = 0f; }

    // Remembers the step being driven so it is not offered again.
    public static void Started(JobTripInfo j)
    {
        _offer = null;
        if (j.Story == null) return;
        Seen[j.Id] = j.Story.Key;
        SeenTask[j.Id] = CurrentTask(j);
    }

    public static void Tick()
    {
        if (!Enabled) { if (_seeded) Reset(); return; }
        try
        {
            // Steps that were already open when the save loaded are not offered.
            var tracker = QuestTracker.Get();
            if (tracker == null) return;
            if (tracker.Pointer != _tracker) { Reset(); _tracker = tracker.Pointer; }
            _recheck -= 1f;
            bool all = _recheck <= 0f || !_seeded;
            if (all) _recheck = 5f;
            bool restoring = false;
            var live = new HashSet<string>();
            var list = QuestTracker.ActiveQuestInstances();
            for (int i = 0; list != null && i < list.Count; i++)
            {
                var q = list[i];
                if (!Visible(q) || !IsStory(q)) continue;
                string id = q.questId;
                live.Add(id);
                var r = Runner(id);
                if (r == null || r.restoring) { restoring = true; continue; }
                string task = r.GetCurrentTaskId() ?? "";
                bool known = SeenTask.TryGetValue(id, out string old);
                if (known && old == task && !all) continue;
                SeenTask[id] = task;
                var j = JobTrip.Read(q);
                string key = j.Supported && j.Story != null ? j.Story.Key : "";
                Seen.TryGetValue(id, out string prev);
                if (key.Length == 0)
                {
                    if (_offer == id) _offer = null;
                    // Keep the last step so driving away from it and back does not offer it again.
                    if (known && old != task) Seen.Remove(id);
                    continue;
                }
                Seen[id] = key;
                if (!_seeded || key == prev || !ModConfig.AutoOffer.Value) continue;
                if (TripController.Active && TripController.Job != null && TripController.Job.Id == id) continue;
                _offer = id; _quiet = _age = _held = 0f;
                Log.Info($"Story step ready: {j.Name} - {j.Story.Text}");
            }
            if (SeenTask.Count > live.Count)
                foreach (var id in new List<string>(SeenTask.Keys)) if (!live.Contains(id)) { SeenTask.Remove(id); Seen.Remove(id); }
            if (_offer != null && !live.Contains(_offer)) _offer = null;
            if (!_seeded && tracker.sectorReady && (_settle += 1f) >= (restoring ? 30f : 8f)) _seeded = true;
        }
        catch (Exception ex) { Log.Error("Story watch", ex); }
    }

    public static void TickOffer(float dt)
    {
        if (_offer == null) return;
        if (PopupGui.Visible) { _offer = null; return; }
        if (TripController.Active) { _quiet = 0f; return; }
        _age += dt;
        if (_age > 900f) { _offer = null; return; }
        var t = GameAccess.Truck;
        if (t == null || t.IsDocked || !GameAccess.Seated || Pilot.DockingActive || GameAccess.Warping || t.IsInBrakeGateSequence()
            || !Destinations.ScreenClear() || InCutscene) { _quiet = 0f; return; }
        // A call left unanswered should not hold the offer back forever.
        if (Talking && (_held += dt) < 180f) { _quiet = 0f; return; }
        _quiet += dt;
        if (_quiet < 3f) return;
        string id = _offer; _offer = null;
        var j = JobTrip.Find(id);
        if (j == null || !j.Supported) return;
        Destinations.Clear();
        JobTrip.PendingOffer = null;
        PopupGui.Open(id);
    }
}
