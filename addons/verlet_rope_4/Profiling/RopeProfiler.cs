using Godot;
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

    /// <summary> Amount of tick totals kept for a spread, which bounds what a snapshot carries. </summary>
    public const int TickCapacity = 4096;

    private static readonly RopePhase[] Phases = Enum.GetValues<RopePhase>();
    private static readonly Dictionary<RopePhase, long> ElapsedTicks = new(Phases.Length);
    private static readonly Dictionary<RopePhase, long> OutsideElapsedTicks = new(Phases.Length);
    private static readonly Dictionary<RopePhase, long> OutsideScopes = new(Phases.Length);
    private static readonly long[] StepTicks = new long[StepCapacity];
    private static readonly long[] TickTicks = new long[TickCapacity];
    private static readonly double MicrosecondsPerTick = 1_000_000.0 / Stopwatch.Frequency;

    private static long _steps;
    private static int _sampleIndex;
    private static long _ticks;
    private static int _tickSampleIndex;
    private static long _tickFrame = -1;
    private static long _tickElapsed;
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
    /// <see cref="RopePhase.Total"/> or <see cref="RopePhase.DrawOutsideStep"/> is only measured inside one, so a scope closes
    /// before the step it runs in does.
    /// </summary>
    public static RopePhaseScope Measure(RopePhase phase)
    {
        var isStep = phase is RopePhase.Total;
        var isOutsideStep = phase is RopePhase.DrawOutsideStep;
        var isMeasuring = _isEnabled && (isStep || (isOutsideStep ? _openSteps == 0 : _openSteps > 0));

        if (isStep && isMeasuring)
        {
            _openSteps++;
        }

        return new RopePhaseScope(phase, isMeasuring);
    }

    /// <summary>
    /// Returns the mean per-step cost of every phase, what the phases measured outside a step took, and the cost of every
    /// tick the steps ran in, then clears the counters. Returns an empty profile while disabled.
    /// </summary>
    public static RopeProfile TakeSnapshot()
    {
        if (!_isEnabled || (_steps == 0 && OutsideScopes.Count == 0))
        {
            Reset();
            return RopeProfile.Empty;
        }

        StoreOpenTick();

        var microsecondsPerStep = new Dictionary<RopePhase, double>(Phases.Length);

        foreach (var phase in Phases)
        {
            microsecondsPerStep[phase] = _steps > 0 ? ElapsedTicks.GetValueOrDefault(phase) * MicrosecondsPerTick / _steps : 0.0;
        }

        var profile = new RopeProfile(
            _steps,
            microsecondsPerStep,
            ToMicroseconds(StepTicks, (int)Math.Min(_steps, StepCapacity)),
            ToMicroseconds(TickTicks, (int)Math.Min(_ticks, TickCapacity)),
            _ticks,
            OutsideMicroseconds(),
            OutsideScopeCounts()
        );

        Reset();

        return profile;
    }

    internal static void End(RopePhase phase, long startedAt)
    {
        End(phase, startedAt, (long)Engine.GetPhysicsFrames());
    }

    /// <summary> Accumulates a finished scope, with the tick spelled out so a test can group the steps it starts itself. </summary>
    internal static void End(RopePhase phase, long startedAt, long tick)
    {
        var elapsed = Stopwatch.GetTimestamp() - startedAt;

        if (phase is RopePhase.DrawOutsideStep)
        {
            OutsideElapsedTicks[phase] = OutsideElapsedTicks.GetValueOrDefault(phase) + elapsed;
            OutsideScopes[phase] = OutsideScopes.GetValueOrDefault(phase) + 1;

            return;
        }

        ElapsedTicks[phase] = ElapsedTicks.GetValueOrDefault(phase) + elapsed;

        if (phase is not RopePhase.Total)
        {
            return;
        }

        _openSteps = Math.Max(0, _openSteps - 1);
        _steps++;
        StepTicks[_sampleIndex] = elapsed;
        _sampleIndex = (_sampleIndex + 1) % StepCapacity;

        if (tick != _tickFrame)
        {
            StoreOpenTick();
            _tickFrame = tick;
            _tickElapsed = 0;
        }

        _tickElapsed += elapsed;
    }

    /// <summary> Drops whatever was accumulated and not yet taken. </summary>
    internal static void Reset()
    {
        ElapsedTicks.Clear();
        OutsideElapsedTicks.Clear();
        OutsideScopes.Clear();
        _steps = 0;
        _sampleIndex = 0;
        _ticks = 0;
        _tickSampleIndex = 0;
        _tickFrame = -1;
        _tickElapsed = 0;
        _openSteps = 0;
    }

    /// <summary>
    /// Stores the tick the last step ran in, which a window ends in the middle of. A tick that measured no cost is left out,
    /// so a raw timestamp no step ever ran inside cannot pad the spread.
    /// </summary>
    private static void StoreOpenTick()
    {
        if (_tickFrame < 0 || _tickElapsed == 0)
        {
            return;
        }

        TickTicks[_tickSampleIndex] = _tickElapsed;
        _tickSampleIndex = (_tickSampleIndex + 1) % TickCapacity;
        _ticks++;
    }

    private static double[] ToMicroseconds(long[] ticks, int count)
    {
        var microseconds = new double[count];

        for (var i = 0; i < count; i++)
        {
            microseconds[i] = ticks[i] * MicrosecondsPerTick;
        }

        return microseconds;
    }

    private static Dictionary<RopePhase, double> OutsideMicroseconds()
    {
        var microseconds = new Dictionary<RopePhase, double>(Phases.Length);

        foreach (var phase in Phases)
        {
            microseconds[phase] = OutsideElapsedTicks.GetValueOrDefault(phase) * MicrosecondsPerTick;
        }

        return microseconds;
    }

    private static Dictionary<RopePhase, long> OutsideScopeCounts()
    {
        var scopes = new Dictionary<RopePhase, long>(Phases.Length);

        foreach (var phase in Phases)
        {
            scopes[phase] = OutsideScopes.GetValueOrDefault(phase);
        }

        return scopes;
    }
}
