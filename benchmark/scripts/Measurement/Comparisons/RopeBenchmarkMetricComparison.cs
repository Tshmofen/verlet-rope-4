namespace VerletRope4.Benchmark.Measurement.Comparisons;

/// <summary> One median metric compared across the pairs of an ABBA run. </summary>
public sealed class RopeBenchmarkMetricComparison
{
    /// <summary> The candidate costs less than the baseline by more than the threshold, in enough rounds to agree. </summary>
    public const string Faster = "faster";

    /// <summary> The candidate costs more than the baseline by more than the threshold, in enough rounds to agree. </summary>
    public const string Slower = "slower";

    /// <summary> The median change is no larger than the threshold. </summary>
    public const string NoDetectableChange = "no detectable change";

    /// <summary> The median change exceeds the threshold, but too few rounds move the same way. </summary>
    public const string NotSettled = "not settled";

    /// <summary> A baseline value was zero, so the change cannot be expressed as a percentage. </summary>
    public const string Unavailable = "unavailable";

    /// <summary> Median of the baseline statistics the pairs compared. </summary>
    public double BaselineMedian { get; init; }

    /// <summary> Median of the candidate statistics the pairs compared. </summary>
    public double CandidateMedian { get; init; }

    /// <summary> Median of the per-pair percentage changes, where a negative value is a candidate that costs less. </summary>
    public double ChangePercent { get; init; }

    /// <summary> The percentage change of each round, which is the median of that round's two pair changes. </summary>
    public double[] RoundChangesPercent { get; init; }

    /// <summary> Rounds whose change moves in the same direction as <see cref="ChangePercent"/>. </summary>
    public int Agreement { get; init; }

    /// <summary> One of <see cref="Faster"/>, <see cref="Slower"/>, <see cref="NoDetectableChange"/>, <see cref="NotSettled"/> or <see cref="Unavailable"/>. </summary>
    public string Verdict { get; init; }
}
