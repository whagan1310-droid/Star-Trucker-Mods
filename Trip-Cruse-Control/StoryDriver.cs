using System.Collections.Generic;
using UnityEngine;

namespace TripCruseControl;

// Drives close to a story objective, stops, and hands control back.
internal sealed class StoryDriver : Driver
{
    private const int Find = 0, Drive = 1, Halt = 2;
    private readonly JobTripInfo _job;
    private readonly bool _highwayOnly;
    private StoryJobs.Target _t;
    private Vector3 _goal;
    private float _poll;
    public string Message = "";
    public bool Missing;

    public StoryDriver(JobTripInfo job, bool highwayOnly)
    {
        _job = job; _highwayOnly = highwayOnly;
        Status = "Looking for the objective";
    }

    private string Here => GameAccess.SectorLabel(_job.DropSector);
    private string What => _job.Story.Meet ? "the meeting point" : _job.Story.End == StoryEnd.Dock ? "the station" : "the objective";

    public void Stop(string msg)
    {
        Message = msg;
        HighwayDriver.Reset();
        if (!Pilot.Engaged) Pilot.Engage();
        Next(Halt, "Stopping");
    }

    public bool Stopping => Phase == Halt;

    protected override StepResult Run(float dt)
    {
        switch (Phase)
        {
            case Find:
            {
                if (_job.Story.End == StoryEnd.Sector) { Message = "Arrived in " + Here + "."; return StepResult.Done; }
                _poll -= dt;
                if (_poll > 0f) break;
                _poll = 1f;
                _t = StoryJobs.Locate(_job);
                if (_t == null)
                {
                    // Objectives can take a moment to appear after a jump.
                    if (Timer < 8f) break;
                    Missing = _job.Story.End == StoryEnd.Point;
                    Message = "Arrived in " + Here + ". Find the objective yourself.";
                    return StepResult.Done;
                }
                if (Vector3.Distance(_t.Pos, GameAccess.TruckWorld) <= _t.Near + 20f) { Stop("Arrived near " + What + "."); break; }
                _goal = Approach(_t);
                Log.Info($"Story target {_t.Pos} radius={_t.Radius:0} stop={_goal}");
                HighwayDriver.Go(_goal, _t.Up, null, 15f, 0f);
                Next(Drive, "Driving to " + What);
                break;
            }
            case Drive:
            {
                float d = Vector3.Distance(_t.Pos, GameAccess.TruckWorld);
                if (_highwayOnly && HighwayDriver.Remaining < 250f && !_t.Enter) { Stop("Near " + What + "."); break; }
                if (HighwayDriver.Tick(dt, 25f) || (_t.Enter && d < _t.Near * 0.7f)) Stop("Arrived near " + What + ".");
                break;
            }
            case Halt:
                if (Maneuver.Stop(dt) || Timer > 12f) return StepResult.Done;
                break;
        }
        return StepResult.Running;
    }

    // A clear stopping point on the near side of the objective.
    private static Vector3 Approach(StoryJobs.Target t)
    {
        Vector3 me = GameAccess.TruckWorld;
        Vector3 back = (me - t.Pos).normalized;
        bool tow = Destinations.Towing;
        float room = tow ? 25f : 15f;

        if (t.Bay != null) return DockApproach.ApproachPoint(t.Bay, t.Near);
        if (t.Zone != null)
        {
            GameAccess.ZoneBox(t.Zone.m_collider, t.Zone.transform, out _, out Quaternion rot, out _);
            Vector3 open = ZoneApproach.OpenSide(t.Pos, rot);
            float free = Maneuver.FreeRun(t.Pos + open * 30f, open, t.Near, 10f, null, true);
            return t.Pos + open * Mathf.Max(60f, Mathf.Min(t.Near, free + 10f));
        }

        Vector3 up = t.Up.sqrMagnitude > 0.1f ? t.Up.normalized : Vector3.up;
        var dirs = new List<Vector3> { back };
        foreach (float a in new[] { 35f, -35f, 70f, -70f, 110f, -110f, 150f, 180f }) dirs.Add(Quaternion.AngleAxis(a, up) * back);
        dirs.Add(up); dirs.Add(-up);

        float[] rings = t.Enter ? new[] { t.Near * 0.8f, t.Near * 0.5f, t.Near * 0.2f } : new[] { t.Near, t.Near * 1.4f, t.Near * 0.7f };
        Vector3 best = t.Pos + back * rings[0]; float bestScore = float.MinValue;
        foreach (float r in rings)
        {
            for (int i = 0; i < dirs.Count; i++)
            {
                Vector3 p = t.Pos + dirs[i] * r;
                if (Blocked(p, room)) continue;
                Vector3 from = p + (me - p).normalized * 250f;
                float score = -i * 10f - Mathf.Abs(r - rings[0]) * 0.5f;
                if (PathBuilder.Clear(from, p, 10f)) score += 200f;
                if (score > bestScore) { bestScore = score; best = p; }
                if (score >= 200f) return p;
            }
        }
        return best;
    }

    private static bool Blocked(Vector3 world, float radius)
    {
        foreach (var c in Physics.OverlapSphere(GameAccess.ToScene(world), radius, ~0, QueryTriggerInteraction.Ignore))
        {
            if (c == null || PathBuilder.IsOwn(c) || PathBuilder.Ignorable(c, 1f)) continue;
            var rb = c.attachedRigidbody;
            if (rb != null && !rb.isKinematic && (rb.mass < 2000f || PathBuilder.IsTraffic(rb))) continue;
            return true;
        }
        return false;
    }
}
