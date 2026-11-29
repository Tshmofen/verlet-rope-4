using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace VerletRope4.Profiling;

/// <summary>
/// Times the phases of a rope step. Every scope, a snapshot and the <see cref="IsEnabled"/> switch belong to the thread that
/// steps the ropes: a snapshot clears what the steps are still accumulating into, so a second thread races it rather than
/// reading a stale number, and a mean it returns carries the cost of the bookkeeping that measured the step.
/// </summary>
public static class RopeProfiler
{
    /// <summary> Amount of step totals kept for a spread, which bounds what a snapshot carries. </summary>
    public const int StepCapacity = 4096;

    private static readonly RopePhase[] Phases = Enum.GetValues<RopePhase>();
    private static readonly Dictionary<RopePhase, long> ElapsedTicks = new(Phases.Length);
    private static readonly long[] StepTicks = new long[StepCapacity];

    private static long _steps;
    private static int _sampleIndex;
    private static int _openSteps;
    private static bool _isEnabled;

    /// <summary> Whether phases are measured. Changing it drops whatever was accumulated and not yet taken. </summary>
    public static bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (_isEnabled == value)
            {
                return;
            }

            _isEnabled = value;
            Reset();
        }
    }

    /// <summary>
    /// Starts measuring the phase, which is accumulated once the returned scope is disposed. A phase other than
    /// <see cref="RopePhase.Total"/> is only measured inside one, so a scope closes before the step it runs in does.
    /// </summary>
    public static RopePhaseScope Measure(RopePhase phase)
    {
        var isStep = phase is RopePhase.Total;
        var isMeasuring = _isEnabled && (isStep || _openSteps > 0);

        if (isStep && isMeasuring)
        {
            _openSteps++;
        }

        return new RopePhaseScope(phase, isMeasuring);
    }

    /// <summary> Returns the mean per-step cost of every phase and clears the counters, or an empty profile while disabled. </summary>
    public static RopeProfile TakeSnapshot()
    {
        if (!_isEnabled || _steps == 0)
        {
            Reset();
            return RopeProfile.Empty;
        }

        var microsecondsPerStep = new Dictionary<RopePhase, double>(Phases.Length);
        var stepMicroseconds = new double[(int)Math.Min(_steps, StepCapacity)];
        var ticksToMicroseconds = 1_000_000.0 / Stopwatch.Frequency;

        foreach (var phase in Phases)
        {
            microsecondsPerStep[phase] = ElapsedTicks.GetValueOrDefault(phase) * ticksToMicroseconds / _steps;
        }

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
        ElapsedTicks[phase] = ElapsedTicks.GetValueOrDefault(phase) + elapsed;

        if (phase is not RopePhase.Total)
        {
            return;
        }

        _openSteps = Math.Max(0, _openSteps - 1);
        _steps++;

        // The ring wraps, so the spread of a long enough window covers its newest steps rather than all of them.
        StepTicks[_sampleIndex] = elapsed;
        _sampleIndex = (_sampleIndex + 1) % StepCapacity;
    }

    /// <summary> Drops whatever was accumulated and not yet taken. </summary>
    internal static void Reset()
    {
        ElapsedTicks.Clear();
        _steps = 0;
        _sampleIndex = 0;
        _openSteps = 0;
    }
}
