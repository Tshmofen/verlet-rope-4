using System;
using System.Diagnostics;

namespace VerletRope4.Utility;

/// <summary> Part of a rope step the profiler attributes time to. </summary>
public enum RopePhase
{
    /// <summary> The whole step, from the last frame guard to the simulation signal. </summary>
    Total,

    /// <summary> Every constraint solve of the step, which is what the four phases below add up to. </summary>
    Constraints,

    /// <summary> Gravity, wind and damping accumulation. </summary>
    Forces,

    /// <summary> The Verlet integration pass. </summary>
    Verlet,

    /// <summary> The segment length solver. </summary>
    Stiff,

    /// <summary> The self-collision pass. </summary>
    SelfCollision,

    /// <summary> The query that finds the dynamic bodies around the rope. </summary>
    DynamicTracking,

    /// <summary> The static and dynamic collision raycasts. </summary>
    Collision,

    /// <summary> The mesh rebuild and the visibility update that follow it, including a rebuild a `_Process` sync draws. </summary>
    Draw,

    /// <summary> Amount of phases, which is not a phase itself. </summary>
    Count
}

/// <summary> Mean cost of every <see cref="RopePhase"/> over the rope steps measured since the previous snapshot. </summary>
public readonly struct RopeProfile(long steps, double[] microsecondsPerStep, double[] stepMicroseconds)
{
    /// <summary> What a snapshot answers while the profiler is disabled: no steps measured, every phase at zero. </summary>
    public static RopeProfile Empty { get; } = new(0, new double[(int)RopePhase.Count], []);

    /// <summary> Amount of rope steps the means were calculated over. </summary>
    public long Steps { get; } = steps;

    /// <summary> Total microseconds of the measured steps, which is what a spread of the step cost is read off. </summary>
    public double[] StepMicroseconds { get; } = stepMicroseconds;

    /// <summary> Returns the microseconds the phase takes per step, which is a mean over <see cref="Steps"/>. </summary>
    public double Microseconds(RopePhase phase)
    {
        return phase is RopePhase.Count ? 0.0 : microsecondsPerStep[(int)phase];
    }
}

/// <summary> Accumulates one <see cref="RopePhase"/>, so that a `using` declaration is what declares the phase a call measures. </summary>
public readonly ref struct RopePhaseScope(RopePhase phase, bool isMeasuring)
{
    private readonly long _startedAt = isMeasuring ? Stopwatch.GetTimestamp() : 0;

    /// <summary> Adds the elapsed time of this scope to its phase, and does nothing at all when the profiler is disabled. </summary>
    public void Dispose()
    {
        if (isMeasuring)
        {
            RopeProfiler.End(phase, _startedAt);
        }
    }
}

/// <summary>
/// Per-phase timers for rope steps: the rope nodes always report, and the class does nothing but read a static flag until
/// it is enabled, so a game can leave the calls in place and measure only when asked to. The counters are global - every
/// rope that steps adds to the same means, which is why a snapshot is divided by the amount of steps it counted.
/// </summary>
public static class RopeProfiler
{
    /// <summary> Steps whose total is kept for a spread, which is what bounds the memory a snapshot can carry. </summary>
    public const int StepCapacity = 4096;

    private static readonly long[] ElapsedTicks = new long[(int)RopePhase.Count];
    private static readonly long[] StepTicks = new long[StepCapacity];

    private static long _steps;
    private static int _sampleCount;
    private static int _sampleIndex;
    private static bool _isEnabled;

    /// <summary> Whether phases are measured. Disabling it drops whatever was accumulated and not yet taken. </summary>
    public static bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            _isEnabled = value;
            Reset();
        }
    }

    /// <summary> Starts measuring the phase, which is accumulated once the returned scope is disposed. </summary>
    public static RopePhaseScope Measure(RopePhase phase)
    {
        return new RopePhaseScope(phase, _isEnabled);
    }

    /// <summary> Counts one finished rope step, which is what the next snapshot divides the accumulated time by. </summary>
    public static void StepCompleted()
    {
        if (_isEnabled)
        {
            _steps++;
        }
    }

    /// <summary> Returns the mean per-step cost of every phase and clears the counters, or an empty profile while disabled. </summary>
    public static RopeProfile TakeSnapshot()
    {
        if (!_isEnabled || _steps == 0)
        {
            Reset();
            return RopeProfile.Empty;
        }

        var microsecondsPerStep = new double[(int)RopePhase.Count];
        var stepMicroseconds = new double[_sampleCount];
        var ticksToMicroseconds = 1_000_000.0 / Stopwatch.Frequency;

        for (var i = 0; i < microsecondsPerStep.Length; i++)
        {
            microsecondsPerStep[i] = ElapsedTicks[i] * ticksToMicroseconds / _steps;
        }

        // Newest steps overwrite the oldest once the capacity is reached, which leaves the spread of the last steps only.
        for (var i = 0; i < stepMicroseconds.Length; i++)
        {
            stepMicroseconds[i] = StepTicks[i] * ticksToMicroseconds;
        }

        var profile = new RopeProfile(_steps, microsecondsPerStep, stepMicroseconds);
        Reset();

        return profile;
    }

    internal static void End(RopePhase phase, long startedAt)
    {
        var elapsed = Stopwatch.GetTimestamp() - startedAt;
        ElapsedTicks[(int)phase] += elapsed;

        if (phase is not RopePhase.Total)
        {
            return;
        }

        StepTicks[_sampleIndex] = elapsed;
        _sampleIndex = (_sampleIndex + 1) % StepCapacity;

        if (_sampleCount < StepCapacity)
        {
            _sampleCount++;
        }
    }

    private static void Reset()
    {
        Array.Clear(ElapsedTicks);
        _steps = 0;
        _sampleCount = 0;
        _sampleIndex = 0;
    }
}
