using System;
using System.Reflection;
using Il2Cpp;

namespace TripCruseControl;

// Optional connection to Auto-Dock 1.0.8 or later. Falls back to the game's docking rules.
internal static class AutoDockLink
{
    private static Type _api;
    private static bool _looked;

    public static bool Available
    {
        get
        {
            if (!_looked)
            {
                _looked = true;
                foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (a.GetName().Name != "AutoDock") continue;
                    _api = a.GetType("AutoDock.AutoDockApi");
                    if (_api == null) Log.Warn("Auto-Dock is older than 1.0.8; its popup may interrupt trips.");
                    else Log.Info("Linked to Auto-Dock.");
                }
            }
            return _api != null;
        }
    }

    private static object Call(string name, params object[] args)
    {
        try { return _api.GetMethod(name, BindingFlags.Public | BindingFlags.Static).Invoke(null, args); }
        catch (Exception ex) { Log.Error("Auto-Dock " + name, ex.InnerException ?? ex); return null; }
    }

    private static bool _trip, _hold, _sent;
    public static void SuppressPopup(bool on) { _trip = on; Sync(); }
    // Keeps the popup away while parked at a drive-in stop or choosing a destination.
    public static void HoldPopup(bool on) { _hold = on; Sync(); }
    private static void Sync()
    {
        bool on = _trip || _hold;
        if (on == _sent) return;
        _sent = on;
        if (Available) Call("SetPopupSuppressed", on);
    }
    public static void SetFeeExempt(bool on) { if (Available) Call("SetFeeExempt", on); }

    public static long Fee
    {
        get
        {
            try
            {
                if (Available) return Call("GetFee") is long f ? f : 0;
                var dc = GameAccess.Truck?.dockingComputer;
                var st = dc != null && dc.m_stateBinding != null ? dc.m_stateBinding.Get() : null;
                return st != null && st.isComputerInstalled ? 0 : AutodockConversationState.AutodockFeeAmount;
            }
            catch { return 0; }
        }
    }

    // Returns null when docking started, otherwise the reason it could not.
    public static string Request(DockingBay bay)
    {
        try
        {
            if (Available)
            {
                string r;
                // Bay ids repeat across stations and Auto-Dock 1.0.8 takes the first match,
                // so put the wanted bay first while it looks.
                var bays = DockingBay.AllActiveBays;
                int at = -1;
                for (int i = 0; bays != null && i < bays.Count; i++) if (bays[i] != null && bays[i].Pointer == bay.Pointer) { at = i; break; }
                var first = at > 0 ? bays[0] : null;
                try
                {
                    if (at > 0) { bays[0] = bay; bays[at] = first; }
                    r = Call("RequestDock", bay.DockingBayId) as string;
                }
                finally { if (at > 0 && bays.Count > at) { bays[0] = first; bays[at] = bay; } }
                return r == null ? "Auto-Dock did not respond" : r.Length == 0 ? null : r;
            }
            var dc = GameAccess.Truck.dockingComputer;
            if (dc == null) return "No docking computer";
            dc.FindNearbyBays();
            dc.RefreshBindingState();
            var st = dc.m_stateBinding != null ? dc.m_stateBinding.Get() : null;
            if (st == null) return "Docking is unavailable";
            if (st.targetBay == null || st.targetBay.Pointer != bay.Pointer) return "The docking computer has not picked this bay";
            if (st.isComputerInstalled && st.canActivate) { dc.Activate(); return null; }
            var conv = AutodockConversationState.Get();
            if (st.canRequestDocking && conv != null) { conv.InitiateAutodockSequence(); return null; }
            return "Auto docking is not available (" + st.blockingDockingFlags + ")";
        }
        catch (Exception ex) { Log.Error("Dock request", ex); return "Docking failed"; }
    }
}
