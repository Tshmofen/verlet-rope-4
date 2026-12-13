using System.Collections.Generic;

namespace VerletRope4.Profiling;

/// <summary>
/// Mean cost of every <see cref="RopePhase"/> over the rope steps measured since the previous snapshot, the cost of every
/// tick those steps ran in, and what the phases measured outside a step took.
/// </summary>
public readonly struct RopeProfile
{
    public static RopeProfile Empty { get; } = new(
        steps: 0,
        microsecondsPerStep: [],
        stepMicroseconds: [],
        tickMicroseconds: [],
        ticks: 0,
        microsecondsOutsideStep: [],
        outsideScopes: []
    );

    private readonly Dictionary<RopePhase, double> _microsecondsPerStep;
    private readonly Dictionary<RopePhase, double> _microsecondsOutsideStep;
    private readonly Dictionary<RopePhase, long> _outsideScopes;

    internal RopeProfile(
        long steps,
        Dictionary<RopePhase, double> microsecondsPerStep,
        double[] stepMicroseconds,
        double[] tickMicroseconds,
        long ticks,
        Dictionary<RopePhase, double> microsecondsOutsideStep,
        Dictionary<RopePhase, long> outsideScopes
    )
    {
        Steps = steps;
        StepMicroseconds = stepMicroseconds;
        TickMicroseconds = tickMicroseconds;
        Ticks = ticks;
        _microsecondsPerStep = microsecondsPerStep;
        _microsecondsOutsideStep = microsecondsOutsideStep;
        _outsideScopes = outsideScopes;
    }

    /// <summary> Amount of rope steps every mean is divided by, which is more than <see cref="SpreadSteps"/> past the ring's length. </summary>
    public long Steps { get; }

    /// <summary>
    /// Microseconds of each of the last steps, which is where a spread of the step cost comes from. It is in ring order once
    /// the ring has wrapped, so it is a distribution rather than a time series.
    /// </summary>
    public double[] StepMicroseconds { get; }

    /// <summary>
    /// Microseconds every step of one tick added up, which is what the field costs a tick rather than what one rope costs.
    /// Ticks no rope stepped in are left out, so it is a distribution over the ticks that ran a step.
    /// </summary>
    public double[] TickMicroseconds { get; }

    /// <summary>
    /// Amount of ticks <see cref="TickMicroseconds"/> covers, which stops at <see cref="RopeProfiler.TickCapacity"/>
    /// while the means keep covering every step of the window.
    /// </summary>
    public long Ticks { get; }

    /// <summary>
    /// Amount of steps <see cref="StepMicroseconds"/> covers, which stops at <see cref="RopeProfiler.StepCapacity"/>
    /// while the means keep covering every step of the window.
    /// </summary>
    public int SpreadSteps => StepMicroseconds.Length;

    public double GetMicroseconds(RopePhase phase)
    {
        return _microsecondsPerStep.GetValueOrDefault(phase);
    }

    /// <summary>
    /// Returns the microseconds the phase took outside any step over the whole window, which is a total rather than a mean:
    /// a phase that draws once per frame has no steps to divide it by.
    /// </summary>
    public double GetOutsideMicroseconds(RopePhase phase)
    {
        return _microsecondsOutsideStep.GetValueOrDefault(phase);
    }

    /// <summary> Returns how many times the phase was measured outside a step over the window. </summary>
    public long GetOutsideScopes(RopePhase phase)
    {
        return _outsideScopes.GetValueOrDefault(phase);
    }
}
