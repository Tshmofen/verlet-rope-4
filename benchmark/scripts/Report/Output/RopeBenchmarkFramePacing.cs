namespace VerletRope4.Benchmark.Report.Output;

/// <summary> Frame pacing strategy for a benchmark run. </summary>
public enum RopeBenchmarkFramePacing
{
    /// <summary> Leaves vertical sync and the frame cap unchanged. </summary>
    Project,

    /// <summary> Disables vertical sync and removes the frame cap while active. </summary>
    Uncapped
}
