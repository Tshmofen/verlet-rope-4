namespace VerletRope4.Benchmark.Measurement.Comparisons;

/// <summary> Outcome of comparing one benchmark metric. </summary>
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

    /// <summary> Percentage change from baseline to candidate, where a negative value costs less, rounded to three decimals. </summary>
    public double ChangePercent { get; init; }

    /// <summary> Outcome of comparing the rounded change against the rounded threshold. </summary>
    public RopeBenchmarkMetricVerdict Verdict { get; init; }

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
