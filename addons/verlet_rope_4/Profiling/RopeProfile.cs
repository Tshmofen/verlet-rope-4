namespace VerletRope4.Profiling;

/// <summary>
/// Mean cost of every <see cref="RopePhase"/> over the rope steps measured since the previous snapshot,
/// with the cost of the last of those steps.
/// </summary>
public readonly struct RopeProfile(long steps, double[] microsecondsPerStep, double[] stepMicroseconds)
{
    public static RopeProfile Empty { get; } = new(0, [], []);

    /// <summary> Amount of rope steps every mean is divided by, which is more than <see cref="SpreadSteps"/> past the ring's length. </summary>
    public long Steps { get; } = steps;

    /// <summary>
    /// Microseconds of each of the last steps, which is where a spread of the step cost comes from. It is in ring order once
    /// the ring has wrapped, so it is a distribution rather than a time series, and it belongs to this snapshot.
    /// </summary>
    public double[] StepMicroseconds { get; } = stepMicroseconds;

    /// <summary>
    /// Amount of steps <see cref="StepMicroseconds"/> covers, which stops at <see cref="RopeProfiler.StepCapacity"/>
    /// while the means keep covering every step of the window.
    /// </summary>
    public int SpreadSteps => StepMicroseconds.Length;

    /// <summary> Returns the microseconds the phase takes per step, which is a mean over <see cref="Steps"/>. </summary>
    public double GetMicroseconds(RopePhase phase)
    {
        var index = (int)phase;

        return (uint)index < (uint)microsecondsPerStep.Length ? microsecondsPerStep[index] : 0d;
    }
}
