namespace VerletRope4.Benchmark.Report.Output;

/// <summary> How the benchmark scene paces its frames, which is what it leaves to the project or forces for a measurement. </summary>
public enum RopeBenchmarkFramePacing
{
    /// <summary> Leaves vertical sync and the frame cap as the project and the command line set them. </summary>
    Project,

    /// <summary> Disables vertical sync and removes the frame cap, then puts both back when the HUD leaves the tree. </summary>
    Uncapped
}
