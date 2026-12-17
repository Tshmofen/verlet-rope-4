using System.Collections.Generic;
using VerletRope4.Benchmark.Measurement.Cases;

namespace VerletRope4.Benchmark.Measurement.Comparisons;

/// <summary> One arm of one ABBA pair, measured as a complete sweep of its configuration. </summary>
public sealed class RopeBenchmarkComparisonRun
{
    /// <summary> One-based round this run belongs to. Each round measures both arms twice, in ABBA order. </summary>
    public int Round { get; init; }

    /// <summary> One-based pair of the round; each pair measures the baseline and the candidate once. </summary>
    public int Pair { get; init; }

    /// <summary> Which configuration this run measured. </summary>
    public RopeBenchmarkArm Arm { get; init; }

    /// <summary> The cases this run measured, one summary per completed sweep case. </summary>
    public IReadOnlyList<RopeBenchmarkCaseSummary> Cases { get; init; }
}
