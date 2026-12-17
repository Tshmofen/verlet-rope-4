namespace VerletRope4.Benchmark.Measurement.Progress;

/// <summary> The stage a running sweep is in, which says why its measured-window progress is not advancing.</summary>
public enum RopeBenchmarkRunPhase
{
    Idle,
    Rebuilding,
    WarmingUp,
    Measuring,
    Finishing
}
