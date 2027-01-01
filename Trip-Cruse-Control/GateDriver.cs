using Il2Cpp;
using UnityEngine;

namespace TripCruseControl;

// Flies into a warp gate's trigger and pulls the jump lever, so tolls and gate rules apply.
internal sealed class GateDriver : Driver
{
    private readonly string _dest;
    private WarpTriggerZone _gate;
    private Vector3 _center, _dir, _up, _hold;
    private int _tries, _pulls;
    private float _wait, _out;

    private readonly System.Func<long> _notBefore;
    private readonly float _maxHold;
    private long _release;
    private float _poll;
    public bool TooEarly;
    public override SeatNeed Needs => Phase == 1 || Phase == 2 || Phase == 3 ? SeatNeed.Jump : SeatNeed.None;

    // notBefore holds the truck short of the gate until then, for timed deliveries.
    // A wait longer than maxHold minutes ends the driver with TooEarly set.
    public GateDriver(string dest, System.Func<long> notBefore = null, float maxHold = 0f)
    {
        _dest = dest; _notBefore = notBefore; _maxHold = maxHold;
        if (notBefore != null) _release = notBefore();
    }

    private float Early => _notBefore != null ? GameAccess.MinutesBetween(GameAccess.NowTicks, _release) : 0f;

    private StepResult HoldShort()
    {
        Learning.Interrupt();
        if (Early > _maxHold) { TooEarly = true; return StepResult.Done; }
        Next(5, "Waiting for the delivery window");
        Log.Info($"Holding {Early:0.0} min before the jump to {_dest}.");
        return StepResult.Running;
    }

    public static WarpTriggerZone Find(string dest)
    {
        WarpTriggerZone best = null; float bd = float.MaxValue;
        Vector3 pos = GameAccess.TruckWorld;
        foreach (var z in GameAccess.FindAll<WarpTriggerZone>())
        {
            if (z == null || GameAccess.SectorId(z.DestinationSectorId) != dest || !z.PlayerCanUseGate) continue;
            float d = Vector3.Distance(pos, GameAccess.WorldOf(z));
            if (z.CurrentGateUserType == WarpTriggerZone.WarpGateUser.NPCTruck || z.gateCooldown > 0f) d += 300f;
            if (d < bd) { bd = d; best = z; }
        }
        return best;
    }

    private static NavGraph.Node GateNode(Vector3 near)
    {
        var g = GameAccess.Graph;
        if (g == null) return null;
        var nodes = g.GetNodes(NavLayer.LargeVehicle);
        NavGraph.Node best = null; float bd = 80f;
        for (int i = 0; nodes != null && i < nodes.Count; i++)
        {
            var wp = nodes[i].Waypoint;
            if (wp.Type != Waypoint.WaypointType.GateIn) continue;
            float d = Vector3.Distance(wp.WorldPosition, near);
            if (d < bd) { bd = d; best = nodes[i]; }
        }
        return best;
    }

    protected override StepResult Run(float dt)
    {
        var truck = GameAccess.Truck;
        if (Phase > 0 && _gate == null) return Fail("The jump gate disappeared");
        if (_notBefore != null && (_poll -= dt) <= 0f) { _poll = 1f; _release = _notBefore(); }
        switch (Phase)
        {
            case 0:
            {
                _gate = Find(_dest);
                if (_gate == null) return Fail("No usable jump gate to " + GameAccess.SectorLabel(_dest));
                _center = GameAccess.WorldOf(_gate);
                _dir = -_gate.transform.forward;   // gate forward points out into the sector
                _up = _gate.transform.up;
                var node = GateNode(_center - _dir * 100f);
                if (node != null) _dir = (_center - node.Waypoint.WorldPosition).normalized;
                _hold = _center - _dir * 10f;
                Vector3 rel = GameAccess.TruckWorld - _center;
                if (Early > 0f && rel.magnitude < 350f) return HoldShort();
                if (rel.magnitude < 160f && Vector3.Dot(rel, _dir) < 20f) { Next(2, "Entering jump gate"); break; }
                Vector3 goal = node != null ? node.Waypoint.WorldPosition : _center - _dir * 150f;
                HighwayDriver.Go(goal, _up, node, 20f, truck.HitchedTrailersCount > 1 ? 10f : 14f);
                Next(1, "Driving to the " + GameAccess.SectorLabel(_dest) + " gate");
                break;
            }
            case 1:
                if (Early > 0f && HighwayDriver.Remaining < 250f) return HoldShort();
                if (HighwayDriver.Tick(dt, 30f)) { HighwayDriver.Reset(); Next(2, "Entering jump gate"); }
                break;
            case 5:
                Pilot.Hold(dt);
                if (Early > _maxHold) { TooEarly = true; return StepResult.Done; }
                if (Early <= 0f)
                {
                    if (HighwayDriver.Active) { HighwayDriver.Carry(); Next(1, "Driving to the " + GameAccess.SectorLabel(_dest) + " gate"); }
                    else Next(0, "Heading for the jump gate");
                    break;
                }
                Status = "Waiting " + GameAccess.Duration(Early + 0.5f) + " for the delivery window";
                break;
            case 2:
            {
                if (_gate.CurrentGateUserType == WarpTriggerZone.WarpGateUser.NPCTruck && _wait < 40f)
                {
                    _wait += dt; Timer = 0f; Status = "Waiting for traffic at the gate";
                    Pilot.Command(_dir, _up, 0f, dt);
                    break;
                }
                Status = "Entering jump gate";
                bool there = Maneuver.Follow(_hold, _dir, _up, false, 16f, dt, 6f);
                if (_gate.CurrentGateUserType == WarpTriggerZone.WarpGateUser.PlayerTruck || there) { _out = 0f; Next(3, "Aligning with the gate"); }
                else if (Timer > 60f) return Retry();
                break;
            }
            case 3:
            {
                bool inZone = _gate.CurrentGateUserType == WarpTriggerZone.WarpGateUser.PlayerTruck;
                if (!inZone)
                {
                    // Gates ignore new users for a few seconds after traffic jumps.
                    bool busy = _gate.gateCooldown > 0f || _gate.CurrentGateUserType == WarpTriggerZone.WarpGateUser.NPCTruck;
                    if (busy && _wait < 40f) { _wait += dt; Timer = 0f; Status = "Waiting for the gate to clear"; }
                    else _out += dt;
                    if (_out > 10f) { Log.Warn($"Gate did not accept the truck (user {_gate.CurrentGateUserType}, cooldown {_gate.gateCooldown:0.0})."); return Retry(); }
                    if (Vector3.Dot(_center - GameAccess.TruckWorld, _dir) > 3f) Maneuver.Follow(_center, _dir, _up, false, 6f, dt, 2f);
                    else Pilot.Command(_dir, _up, 0f, dt, 1.2f);
                    break;
                }
                _out = 0f; Status = "Aligning with the gate";
                Pilot.Command(_dir, _up, 0f, dt, 1.2f);
                if (Pilot.Speed < 1f && Pilot.AngleError < 6f) { Pilot.Settle(); Status = "Gate charging"; }
                if (Early > 0f) { Timer = 0f; Status = "Waiting for the delivery window"; break; }
                if (_gate.warpAvailable) { _pulls = 0; Pull(truck); Next(4, "Jumping to " + GameAccess.SectorLabel(_dest)); }
                else if (Timer > (truck.HitchedTrailersCount > 1 ? 40f : 25f))
                {
                    Log.Warn($"Gate not ready: vel={_gate.VelocityConditionMet()} align={_gate.AlignmentConditionMet()} along={Maneuver.Along:0} lat={Maneuver.Lateral:0}");
                    return Retry();
                }
                break;
            }
            case 4:
                Pilot.Hold(dt);
                if (_gate.playerEnteringWarp || GameAccess.Warping) return StepResult.Done;
                if (Timer > 6f)
                {
                    if (++_pulls > 1 && SeatWatch.Learn(SeatNeed.Jump)) { _pulls = 0; Next(3, "Aligning with the gate"); break; }
                    if (_pulls > 3) return Fail("The jump lever did not respond");
                    Pull(truck); Timer = 0f;
                }
                break;
        }
        return StepResult.Running;
    }

    private void Pull(StarTruck truck)
    {
        var lever = GameAccess.Find<WarpLever>();
        Log.Info($"Pulling jump lever (try {_pulls + 1}, toll {_gate.m_toll}).");
        if (_pulls % 2 == 0 && lever != null) lever.OnInteract();
        else GameAccess.Press(truck.activateJumpInteractTarget);
    }

    private StepResult Retry()
    {
        if (SeatWatch.Learn(SeatNeed.Jump)) { _out = 0f; _wait = 0f; Next(2, "Entering jump gate"); return StepResult.Running; }
        if (++_tries > 2) return Fail("Could not line up with the jump gate");
        // A loaded rig cannot turn on the spot, so try a neighbouring gate first.
        var truck = GameAccess.Truck;
        if (truck.HitchedTrailersCount > 0)
        {
            WarpTriggerZone other = null; float bd = 800f;
            foreach (var z in GameAccess.FindAll<WarpTriggerZone>())
            {
                if (z == null || z.Pointer == _gate.Pointer || GameAccess.SectorId(z.DestinationSectorId) != _dest || !z.PlayerCanUseGate) continue;
                float d = Vector3.Distance(GameAccess.TruckWorld, GameAccess.WorldOf(z));
                if (d < bd) { bd = d; other = z; }
            }
            if (other != null)
            {
                _gate = other; _center = GameAccess.WorldOf(other); _dir = -other.transform.forward; _up = other.transform.up; _hold = _center - _dir * 10f;
            }
        }
        HighwayDriver.Go(_center - _dir * (160f + Maneuver.RigLength()), _up, null, 20f, truck.HitchedTrailersCount > 0 ? 10f : 5f, _dir);
        Next(1, "Lining up with the gate again");
        return StepResult.Running;
    }
}
