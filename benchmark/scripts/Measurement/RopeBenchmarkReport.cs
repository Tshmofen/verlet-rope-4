using System.Collections.Generic;
using VerletRope4.Profiling;

namespace VerletRope4.Benchmark.Measurement;

/// <summary> One measured window, which the report text, the JSON line and a sweep read the same numbers from. </summary>
public sealed class RopeBenchmarkReport
{
    public int Frames { get; init; }

    public int Ticks { get; init; }

    public double Seconds { get; init; }

    public RopeBenchmarkSpread Frame { get; init; }

    public double AllocatedBytesPerFrame { get; init; }

    public double AllocatedBytesPerTick { get; init; }

    public long Steps { get; init; }

    public RopeBenchmarkSpread Step { get; init; }

    public RopeBenchmarkSpread Tick { get; init; }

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
