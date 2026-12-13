namespace VerletRope4.Benchmark.Measurement;

/// <summary> A mean and the percentiles of the samples behind it, which one window reports three times. </summary>
public readonly struct RopeBenchmarkSpread
{
    public double Mean { get; init; }

    public double P50 { get; init; }

    public double P95 { get; init; }

    public double P99 { get; init; }

    /// <summary> Amount of the window's samples the percentiles cover, which a ring caps below its count. </summary>
    public int Samples { get; init; }
}
