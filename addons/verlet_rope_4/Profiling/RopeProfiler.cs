using System;
using System.Diagnostics;

namespace VerletRope4.Profiling;

public static class RopeProfiler
{
    /// <summary> Amount of step totals kept for a spread, which bounds what a snapshot carries. </summary>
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

        // Newest steps overwrite the oldest once the capacity is reached, so the spread covers the last steps only.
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
