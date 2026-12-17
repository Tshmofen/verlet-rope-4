namespace VerletRope4.Benchmark.Measurement.Comparisons;

/// <summary> Which of the two configurations an ABBA run measured. </summary>
public enum RopeBenchmarkArm
{
    /// <summary> The configuration captured before the comparison started. </summary>
    Baseline,

    /// <summary> The configuration the scene had when the comparison started. </summary>
    Candidate
}
