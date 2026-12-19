namespace VerletRope4.Benchmark.Measurement.Comparisons;

/// <summary> The verdict of one metric comparison, whose lowercase wire strings <see cref="RopeBenchmarkMetricComparison.WireName"/> gives. </summary>
public enum RopeBenchmarkMetricVerdict
{
    Faster,
    Slower,
    NoDetectableChange,
    Unavailable
}

/// <summary> One metric compared between the averaged baseline and candidate runs. </summary>
public sealed class RopeBenchmarkMetricComparison
{
    /// <summary> Mean of the baseline runs' reported case values. </summary>
    public double BaselineAverage { get; init; }

    /// <summary> Mean of the candidate runs' reported case values. </summary>
    public double CandidateAverage { get; init; }

    /// <summary> Percentage change from the baseline average to the candidate average, where a negative value costs less, at the three decimals the reports print. </summary>
    public double ChangePercent { get; init; }

    /// <summary> The change against the threshold, both at the three decimals the reports print. </summary>
    public RopeBenchmarkMetricVerdict Verdict { get; init; }

    /// <summary> The lowercase verdict the JSON, the console row and the text table write for <paramref name="verdict"/>, such as `no detectable change`. </summary>
    public static string WireName(RopeBenchmarkMetricVerdict verdict)
    {
        return verdict switch
        {
            RopeBenchmarkMetricVerdict.Faster => "faster",
            RopeBenchmarkMetricVerdict.Slower => "slower",
            RopeBenchmarkMetricVerdict.NoDetectableChange => "no detectable change",
            _ => "unavailable"
        };
    }
}
