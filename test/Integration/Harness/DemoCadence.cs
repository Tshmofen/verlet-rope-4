namespace VerletRope4.Tests.Integration.Harness;

/// <summary> The clock a demo driver counts its phases in, so a wait can be derived from the scene's own durations. </summary>
public static class DemoCadence
{
    /// <summary> Physics ticks per second the demo counts its exported durations in. </summary>
    public const int PhysicsTicksPerSecond = 60;

    /// <summary> Frames kept clear of the phase boundary a wait is aimed at, since seconds and frames do not line up exactly. </summary>
    public const int PhaseMarginTicks = 12;
}
