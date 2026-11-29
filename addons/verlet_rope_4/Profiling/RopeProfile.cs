using System.Collections.Generic;

namespace VerletRope4.Profiling;

/// <summary>
/// Mean cost of every <see cref="RopePhase"/> over the rope steps measured since the previous snapshot, with the cost of the last of those steps.
/// </summary>
public readonly struct RopeProfile
{
    public static RopeProfile Empty { get; } = new(0, [], []);

    private readonly Dictionary<RopePhase, double> _microsecondsPerStep;
    
    internal RopeProfile(long steps, Dictionary<RopePhase, double> microsecondsPerStep, double[] stepMicroseconds)
    {
        Steps = steps;
        StepMicroseconds = stepMicroseconds;
        _microsecondsPerStep = microsecondsPerStep;
    }

    /// <summary> Amount of rope steps every mean is divided by, which is more than <see cref="SpreadSteps"/> past the ring's length. </summary>
    public long Steps { get; }

    /// <summary>
    /// Microseconds of each of the last steps, which is where a spread of the step cost comes from. It is in ring order once
    /// the ring has wrapped, so it is a distribution rather than a time series.
    /// </summary>
    public double[] StepMicroseconds { get; }

    /// <summary>
    /// Amount of steps <see cref="StepMicroseconds"/> covers, which stops at <see cref="RopeProfiler.StepCapacity"/>
    /// while the means keep covering every step of the window.
    /// </summary>
    public int SpreadSteps => StepMicroseconds.Length;

    /// <summary> Returns the microseconds the phase takes per step, which is a mean over <see cref="Steps"/>. </summary>
    public double GetMicroseconds(RopePhase phase)
    {
        return _microsecondsPerStep.GetValueOrDefault(phase);
    }
}
