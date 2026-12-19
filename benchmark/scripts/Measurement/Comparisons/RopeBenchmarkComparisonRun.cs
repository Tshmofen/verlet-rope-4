using System.Collections.Generic;
using VerletRope4.Benchmark.Measurement.Cases;

namespace VerletRope4.Benchmark.Measurement.Comparisons;

/// <summary> One complete sweep in the runs that make up an arm's average. </summary>
public sealed class RopeBenchmarkComparisonRun
{
    /// <summary> The cases this run measured, one summary per completed sweep case. </summary>
    public IReadOnlyList<RopeBenchmarkCaseSummary> Cases { get; init; }
}
