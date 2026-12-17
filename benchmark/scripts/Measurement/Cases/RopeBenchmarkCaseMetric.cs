namespace VerletRope4.Benchmark.Measurement.Cases;

/// <summary> The median and the spread of one case's per-window statistics, which its JSON object and its CSV row both read. </summary>
public readonly struct RopeBenchmarkCaseMetric
{
    /// <summary> Median of the statistics the windows of the case reported. </summary>
    public double Median { get; init; }

    /// <summary> Smallest statistic a window of the case reported. </summary>
    public double Min { get; init; }

    /// <summary> Largest statistic a window of the case reported. </summary>
    public double Max { get; init; }

    /// <summary> Median of the per-window 95th percentiles, which stays 0 for a metric that carries no tail. </summary>
    public double P95 { get; init; }

    /// <summary> Median of the per-window 99th percentiles, which stays 0 for a metric that carries no tail. </summary>
    public double P99 { get; init; }
}
