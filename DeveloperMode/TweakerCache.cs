using Il2Cpp;

namespace DeveloperMode;

internal static class TweakerCache
{
    private static bool _captured;
    private static float _thrust;
    private static float _brake;
    private static float _maxSpeed;
    private static float _brakePower;

    public static void CaptureIfNeeded()
    {
        var tweakers = GameAccess.Tweakers;
        if (tweakers == null || _captured)
            return;

        _thrust = tweakers._thrusterThrustScale;
        _brake = tweakers._thrusterBrakingScale;
        _maxSpeed = tweakers._thrusterMaxForwardSpeed;
        _brakePower = tweakers._brakingPowerMultiplier;
        _captured = true;
    }

    public static void Apply()
    {
        var tweakers = GameAccess.Tweakers;
        if (tweakers == null)
            return;

        CaptureIfNeeded();
        if (!_captured)
            return;

        tweakers._thrusterThrustScale = _thrust * ModConfig.ThrustMultiplier.Value;
        tweakers._thrusterBrakingScale = _brake * ModConfig.BrakeMultiplier.Value;
        tweakers._thrusterMaxForwardSpeed = _maxSpeed * ModConfig.MaxSpeedMultiplier.Value;
        tweakers._brakingPowerMultiplier = _brakePower * ModConfig.BrakeMultiplier.Value;
    }

    public static void Restore()
    {
        var tweakers = GameAccess.Tweakers;
        if (tweakers == null || !_captured)
            return;

        tweakers._thrusterThrustScale = _thrust;
        tweakers._thrusterBrakingScale = _brake;
        tweakers._thrusterMaxForwardSpeed = _maxSpeed;
        tweakers._brakingPowerMultiplier = _brakePower;
    }
}
