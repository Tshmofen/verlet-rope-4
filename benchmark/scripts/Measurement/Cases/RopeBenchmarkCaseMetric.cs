namespace VerletRope4.Benchmark.Measurement.Cases;

/// <summary> The median and spread of one case's per-window values, which its JSON object and its CSV row both read. </summary>
public readonly struct RopeBenchmarkCaseMetric
{
    /// <summary> Median of the per-window values, which are the window means for Step, Field and Tick. </summary>
    public double Median { get; init; }

    /// <summary> Smallest per-window value the case folded. </summary>
    public double Min { get; init; }

    /// <summary> Largest per-window value the case folded. </summary>
    public double Max { get; init; }

    /// <summary> Median of the per-window 95th percentiles, which stays 0 for a metric that carries no tail. </summary>
    public double P95 { get; init; }

    /// <summary> Median of the per-window 99th percentiles, which stays 0 for a metric that carries no tail. </summary>
    public double P99 { get; init; }
}
