namespace VerletRope4.Benchmark.Measurement.Comparisons;

/// <summary> The three median metrics of one sweep case compared across all ABBA pairs. </summary>
public sealed class RopeBenchmarkCaseComparison
{
    public int CaseNumber { get; init; }
    public int Ropes { get; init; }
    public int Particles { get; init; }

    /// <summary> Per-step cost of the case, in microseconds. </summary>
    public RopeBenchmarkMetricComparison Step { get; init; }

    /// <summary> Field cost per tick of the case, in milliseconds. </summary>
    public RopeBenchmarkMetricComparison Field { get; init; }

    /// <summary> Per-tick cost of the case, in milliseconds. </summary>
    public RopeBenchmarkMetricComparison Tick { get; init; }
}
