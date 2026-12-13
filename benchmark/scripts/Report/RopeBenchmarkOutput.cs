namespace VerletRope4.Benchmark.Report;

/// <summary> What a run writes to files: nothing, the full report of every window, or the result of every completed sweep case. </summary>
public enum RopeBenchmarkOutput
{
    /// <summary> Nothing is written; the windows and the console are the whole output. </summary>
    Off,

    /// <summary> Every window is added to the HUD's JSON array as one full report object. </summary>
    Run,

    /// <summary> A sweep writes one JSON object and one CSV row per completed case. </summary>
    Sweep
}
