namespace VerletRope4.Benchmark.Report.Output;

/// <summary> File output mode for a benchmark run. </summary>
public enum RopeBenchmarkOutput
{
    /// <summary> Writes no files. </summary>
    Off,

    /// <summary> Writes one full JSON object per measured window. </summary>
    Run,

    /// <summary> Writes one JSON object and one CSV row per completed sweep case, with a one-row configuration CSV. </summary>
    Sweep
}
