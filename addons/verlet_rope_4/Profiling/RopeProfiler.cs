using Godot;
using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace VerletRope4.Profiling;

/// <summary>
/// Times the phases of a rope step, optionally only for ropes added with <see cref="Track"/>. A scope, the tracked selection,
/// a snapshot and the <see cref="IsEnabled"/> switch belong to the thread that steps the ropes: a snapshot clears what the
/// steps are still accumulating into, so a second thread would race it instead of reading a stale number, and the mean it
/// returns carries the cost of the bookkeeping that measured the step.
/// </summary>
public static class RopeProfiler
{
    /// <summary> Amount of step totals kept for a spread, which bounds what a snapshot carries. </summary>
    public const int StepCapacity = 4096;

    /// <summary> Amount of tick totals kept for a spread, which bounds what a snapshot carries. </summary>
    public const int TickCapacity = 4096;

    private static readonly RopePhase[] Phases = Enum.GetValues<RopePhase>();
    private static readonly Dictionary<RopePhase, PhaseTotals> Totals = new(Phases.Length);
    private static readonly Ring StepRing = new(StepCapacity);
    private static readonly Ring TickRing = new(TickCapacity);
    private static readonly double MicrosecondsPerTick = 1_000_000.0 / Stopwatch.Frequency;
    private static readonly HashSet<ulong> TrackedRopes = [];

    private static long _offStepScopes;
    private static long _tickElapsed;
    private static long _tickFrame = -1;
    private static long _generation;
    private static int _openSteps;
    private static bool _isEnabled;

    /// <summary> Whether phases are measured. Changing it between steps drops whatever was accumulated and not yet taken; a change during a step is refused. </summary>
    public static bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (_isEnabled == value)
            {
                return;
            }

            if (_openSteps > 0)
            {
                GD.PushWarning("`RopeProfiler` cannot change `IsEnabled` while a measured step is open, so it keeps its previous value.");
                return;
            }

            _isEnabled = value;
            Reset();
        }
    }

    /// <summary>
    /// Adds a rope to the selection that limits measurements to those ropes. The first tracked rope starts a filtered window;
    /// an empty selection measures every rope. Adding a new rope drops the accumulated window, and the change is refused while a
    /// measured step is open.
    /// </summary>
    public static void Track(Node3D rope)
    {
        var ropeId = rope.GetInstanceId();

        if (TrackedRopes.Contains(ropeId) || !CanChangeTrackedRopes())
        {
            return;
        }

        TrackedRopes.Add(ropeId);
        Reset();
    }

    /// <summary>
    /// Removes a rope from the selection. Untracking the last rope returns to measuring every rope; either membership change
    /// drops the accumulated window and is refused while a measured step is open. A freed rope cannot be untracked; call
    /// <see cref="ClearTrackedRopes"/> instead.
    /// </summary>
    public static void Untrack(Node3D rope)
    {
        var ropeId = rope.GetInstanceId();

        if (!TrackedRopes.Contains(ropeId) || !CanChangeTrackedRopes())
        {
            return;
        }

        TrackedRopes.Remove(ropeId);
        Reset();
    }

    /// <summary>
    /// Restores measuring every rope. Clearing a non-empty selection drops the accumulated window, and the change is refused
    /// while a measured step is open.
    /// </summary>
    public static void ClearTrackedRopes()
    {
        if (TrackedRopes.Count == 0 || !CanChangeTrackedRopes())
        {
            return;
        }

        TrackedRopes.Clear();
        Reset();
    }

    /// <summary>
    /// Starts measuring the phase, which is accumulated once the returned scope is disposed. A phase other than
    /// <see cref="RopePhase.Total"/> or <see cref="RopePhase.DrawOutsideStep"/> is only measured inside a step, so its scope
    /// closes before the step's own scope does. While a tracked-rope selection exists, this unattributed overload is left out.
    /// </summary>
    public static RopePhaseScope Measure(RopePhase phase)
    {
        var isMeasuring = _isEnabled && TrackedRopes.Count == 0 && IsPhaseMeasurable(phase);

        return StartScope(phase, isMeasuring);
    }

    /// <summary> Starts an instrumented rope scope, which contributes only when the profile is unfiltered or the rope is tracked. </summary>
    internal static RopePhaseScope Measure(Node3D rope, RopePhase phase)
    {
        var isMeasuring = _isEnabled && IsPhaseMeasurable(phase);

        if (isMeasuring && TrackedRopes.Count > 0)
        {
            isMeasuring = TrackedRopes.Contains(rope.GetInstanceId());
        }

        return StartScope(phase, isMeasuring);
    }

    /// <summary>
    /// Returns the mean per-step cost of every phase, what the phases measured outside a step took, and the cost of every
    /// tick the measured steps ran in, then clears the counters. Returns an empty profile while disabled or during an open step,
    /// in which case the counters are left for the next call.
    /// </summary>
    public static RopeProfile TakeSnapshot()
    {
        if (_openSteps > 0)
        {
            GD.PushWarning("`RopeProfiler` cannot take a snapshot while a measured step is open, so it returns no profile and keeps the step's counters.");
            return RopeProfile.Empty;
        }

        if (!_isEnabled || (StepRing.Count == 0 && _offStepScopes == 0))
        {
            Reset();
            return RopeProfile.Empty;
        }

        StoreOpenTick();

        var steps = StepRing.Count;
        var stepMicroseconds = StepRing.ToMicroseconds(MicrosecondsPerTick);
        var tickMicroseconds = TickRing.ToMicroseconds(MicrosecondsPerTick);

        var profile = new RopeProfile(
            steps,
            Project(totals => steps > 0 ? totals.InStepTicks * MicrosecondsPerTick / steps : 0.0),
            stepMicroseconds,
            tickMicroseconds,
            tickMicroseconds.Length,
            Project(totals => totals.OffStepTicks * MicrosecondsPerTick),
            Project(totals => totals.OffStepScopes)
        );

        Reset();

        return profile;
    }

    /// <summary> Accumulates a finished scope, looking up the tick only for the step it has to be charged to. </summary>
    internal static void End(RopePhase phase, long startedAt)
    {
        End(phase, startedAt, phase is RopePhase.Total ? (long)Engine.GetPhysicsFrames() : 0);
    }

    /// <summary> Accumulates a finished scope only while the window it started in is still open. </summary>
    internal static void EndScope(RopePhase phase, long startedAt, long generation)
    {
        if (generation != _generation)
        {
            return;
        }

        End(phase, startedAt);
    }

    /// <summary> Accumulates a finished scope, with the tick spelled out so a test can group the steps it starts itself. </summary>
    internal static void End(RopePhase phase, long startedAt, long tick)
    {
        var elapsed = Stopwatch.GetTimestamp() - startedAt;
        EndElapsed(phase, elapsed, tick);
    }

    /// <summary> Accumulates a finished scope with an elapsed time in Stopwatch ticks, which lets a test feed exact samples. </summary>
    internal static void EndElapsed(RopePhase phase, long elapsed, long tick)
    {
        if (phase is RopePhase.DrawOutsideStep)
        {
            AddOffStep(phase, elapsed);
            return;
        }

        var totals = Totals.GetValueOrDefault(phase);
        totals.InStepTicks += elapsed;
        Totals[phase] = totals;

        if (phase is RopePhase.Total)
        {
            CloseStep(elapsed, tick);
        }
    }

    /// <summary> Drops whatever was accumulated and not yet taken. </summary>
    internal static void Reset()
    {
        _generation++;
        Totals.Clear();
        StepRing.Clear();
        TickRing.Clear();
        _offStepScopes = 0;
        _tickElapsed = 0;
        _tickFrame = -1;
        _openSteps = 0;
    }

    private static void AddOffStep(RopePhase phase, long elapsed)
    {
        var totals = Totals.GetValueOrDefault(phase);
        totals.OffStepTicks += elapsed;
        totals.OffStepScopes++;
        Totals[phase] = totals;
        _offStepScopes++;
    }

    private static bool CanChangeTrackedRopes()
    {
        if (_openSteps == 0)
        {
            return true;
        }

        GD.PushWarning("`RopeProfiler` cannot change tracked ropes while a measured step is open, so it keeps its selection.");
        return false;
    }

    private static bool IsPhaseMeasurable(RopePhase phase)
    {
        var isStep = phase is RopePhase.Total;
        var isOutsideStep = phase is RopePhase.DrawOutsideStep;
        return isStep || (isOutsideStep ? _openSteps == 0 : _openSteps > 0);
    }

    private static RopePhaseScope StartScope(RopePhase phase, bool isMeasuring)
    {
        if (phase is RopePhase.Total && isMeasuring)
        {
            _openSteps++;
        }

        return new RopePhaseScope(phase, isMeasuring, _generation);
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

        TickRing.Add(_tickElapsed);
        _tickElapsed = 0;
    }

    private static void CloseStep(long elapsed, long tick)
    {
        _openSteps = Math.Max(0, _openSteps - 1);
        StepRing.Add(elapsed);

        if (tick != _tickFrame)
        {
            StoreOpenTick();
            _tickFrame = tick;
        }

        _tickElapsed += elapsed;
    }

    private static Dictionary<RopePhase, T> Project<T>(Func<PhaseTotals, T> select)
    {
        var projected = new Dictionary<RopePhase, T>(Phases.Length);

        foreach (var phase in Phases)
        {
            projected[phase] = select(Totals.GetValueOrDefault(phase));
        }

        return projected;
    }

    /// <summary> What one phase accumulated: time inside a step, and time and scope count outside one. </summary>
    private struct PhaseTotals
    {
        public long InStepTicks { get; set; }

        public long OffStepTicks { get; set; }

        public long OffStepScopes { get; set; }
    }

    /// <summary> The last <c>capacity</c> samples, in arrival order until the ring wraps. </summary>
    private sealed class Ring(int capacity)
    {
        private readonly long[] _slots = new long[capacity];
        private int _index;

        public long Count { get; private set; }

        public void Add(long sample)
        {
            _slots[_index] = sample;
            _index = (_index + 1) % _slots.Length;
            Count++;
        }

        public double[] ToMicroseconds(double microsecondsPerTick)
        {
            var count = (int)Math.Min(Count, _slots.Length);
            var microseconds = new double[count];

            for (var i = 0; i < count; i++)
            {
                microseconds[i] = _slots[i] * microsecondsPerTick;
            }

            return microseconds;
        }

        public void Clear()
        {
            _index = 0;
            Count = 0;
        }
    }
}
