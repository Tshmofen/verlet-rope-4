using System.Collections.Generic;
using VerletRope4.Profiling;

namespace VerletRope4.Benchmark;

/// <summary> One measured window, which the report text, the JSON line and a sweep read the same numbers from. </summary>
public sealed class RopeBenchmarkReport
{
    public int Frames { get; init; }

    public int Ticks { get; init; }

    public double Seconds { get; init; }

    public double FrameMeanMilliseconds { get; init; }

    public double FrameP50Milliseconds { get; init; }

    public double FrameP95Milliseconds { get; init; }

    public double FrameP99Milliseconds { get; init; }

    public double AllocatedBytesPerFrame { get; init; }

    public double AllocatedBytesPerTick { get; init; }

    public long Steps { get; init; }

    public double StepMeanMicroseconds { get; init; }

    public double StepP50Microseconds { get; init; }

    public double StepP95Microseconds { get; init; }

    public double StepP99Microseconds { get; init; }

    public int StepSamples { get; init; }

    public double TickMeanMilliseconds { get; init; }

    public double TickP50Milliseconds { get; init; }

    public double TickP95Milliseconds { get; init; }

    public double TickP99Milliseconds { get; init; }

    public int TickSamples { get; init; }

    public double SimulationMicroseconds { get; init; }

    public double RebuildMicroseconds { get; init; }

    public double OtherMicroseconds { get; init; }

    public double OffStepMicroseconds { get; init; }

    public long OffStepDraws { get; init; }

    public double SimulationMillisecondsPerTick { get; init; }

    public double RebuildMillisecondsPerTick { get; init; }

    public double OffStepMillisecondsPerTick { get; init; }

    public double FieldMillisecondsPerTick { get; init; }

    public double LimitRopes { get; init; }

    public int Ropes { get; init; }

    public int Particles { get; init; }

    public IReadOnlyDictionary<RopePhase, double> PhaseMicroseconds { get; init; }

    public int RepeatWindows { get; init; }

    public double RepeatStepMedianMicroseconds { get; init; }

    public double RepeatStepMinMicroseconds { get; init; }

    public double RepeatStepMaxMicroseconds { get; init; }

    public double RepeatFieldMedianMilliseconds { get; init; }
}
