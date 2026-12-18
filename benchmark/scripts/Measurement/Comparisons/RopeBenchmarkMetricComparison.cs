namespace VerletRope4.Benchmark.Measurement.Comparisons;

/// <summary> One metric compared between the averaged baseline and candidate runs. </summary>
public sealed class RopeBenchmarkMetricComparison
{
    /// <summary> The candidate's average is lower than the baseline's by more than the threshold. </summary>
    public const string Faster = "faster";

    /// <summary> The candidate's average is higher than the baseline's by more than the threshold. </summary>
    public const string Slower = "slower";

    /// <summary> The change between the averages is no larger than the threshold. </summary>
    public const string NoDetectableChange = "no detectable change";

    /// <summary> A baseline value was zero, so the change cannot be expressed as a percentage. </summary>
    public const string Unavailable = "unavailable";

    /// <summary> Mean of the baseline runs' reported case values. </summary>
    public double BaselineAverage { get; init; }

    /// <summary> Mean of the candidate runs' reported case values. </summary>
    public double CandidateAverage { get; init; }

    /// <summary> Percentage change from the baseline average to the candidate average, where a negative value costs less. </summary>
    public double ChangePercent { get; init; }

    /// <summary> One of <see cref="Faster"/>, <see cref="Slower"/>, <see cref="NoDetectableChange"/> or <see cref="Unavailable"/>. </summary>
    public string Verdict { get; init; }
}
