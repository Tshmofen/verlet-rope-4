using System.Collections.Generic;

namespace VerletRope4.Benchmark.Measurement.Cases;

/// <summary> The completed cases of a sweep, retained after it stops so a UI can show its table without reading the console or files.</summary>
public sealed class RopeBenchmarkSweepResult
{
    /// <summary> Cases completed before the sweep stopped, in the order they were measured. </summary>
    public IReadOnlyList<RopeBenchmarkCaseSummary> Cases { get; init; }

    /// <summary> Cases the sweep intended to measure. </summary>
    public int TotalCases { get; init; }

    /// <summary> Whether every case completed, as opposed to the sweep being cancelled. </summary>
    public bool IsComplete { get; init; }

    public int ReportsPerCase { get; init; }
    public int[] RopeCounts { get; init; }
    public int[] ParticleCounts { get; init; }
}
