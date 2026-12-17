using System;
using System.Collections.Generic;
using System.Linq;
using VerletRope4.Benchmark.Measurement.Sampling;
using VerletRope4.Benchmark.Measurement.Statistics;

namespace VerletRope4.Benchmark.Measurement.Cases;

/// <summary>
/// The reports of one completed sweep case folded into the statistics its JSON object and its CSV row carry. Every median
/// and tail is the median of the per-window statistics, not the median of one merged sample of frames or steps.
/// </summary>
public sealed class RopeBenchmarkCaseSummary
{
    public int Ropes { get; init; }
    public int Particles { get; init; }
    public int Reports { get; init; }
    public int Frames { get; init; }
    public int Ticks { get; init; }
    public double Seconds { get; init; }
    public long Steps { get; init; }

    /// <summary> The per-step cost of the case, in microseconds, with the per-window tails folded the same way. </summary>
    public RopeBenchmarkCaseMetric Step { get; init; }

    /// <summary> The field cost per tick of the case, in milliseconds, which carries no tail per window. </summary>
    public RopeBenchmarkCaseMetric Field { get; init; }

    /// <summary> The per-tick cost of the case, in milliseconds, with the per-window tails folded the same way. </summary>
    public RopeBenchmarkCaseMetric Tick { get; init; }

    /// <summary> One-based case this summary was measured as, out of <see cref="TotalCases"/>. </summary>
    public int CaseNumber { get; init; }

    public int TotalCases { get; init; }
    public int ReportsPerCase { get; init; }
    public int[] RopeCounts { get; init; }
    public int[] ParticleCounts { get; init; }

    /// <summary> Folds the reports a case collected into its medians, its extents and its totals. </summary>
    public static RopeBenchmarkCaseSummary Create(
        IReadOnlyList<RopeBenchmarkReport> reports,
        int ropes,
        int particles,
        int caseNumber,
        int totalCases,
        int[] ropeCounts,
        int[] particleCounts,
        int reportsPerCase)
    {
        var stepMeans = reports.Select(report => report.Step.Mean).ToArray();
        var stepP95s = reports.Select(report => report.Step.P95).ToArray();
        var stepP99s = reports.Select(report => report.Step.P99).ToArray();
        var fields = reports.Select(report => report.FieldMillisecondsPerTick).ToArray();
        var tickMeans = reports.Select(report => report.Tick.Mean).ToArray();
        var tickP95s = reports.Select(report => report.Tick.P95).ToArray();
        var tickP99s = reports.Select(report => report.Tick.P99).ToArray();

        return new RopeBenchmarkCaseSummary
        {
            Ropes = ropes,
            Particles = particles,
            Reports = reports.Count,
            Frames = reports.Sum(report => report.Frames),
            Ticks = reports.Sum(report => report.Ticks),
            Seconds = reports.Sum(report => report.Seconds),
            Steps = reports.Sum(report => report.Steps),
            Step = Metric(stepMeans, stepP95s, stepP99s),
            Field = Metric(fields, [], []),
            Tick = Metric(tickMeans, tickP95s, tickP99s),
            CaseNumber = caseNumber,
            TotalCases = totalCases,
            ReportsPerCase = Math.Max(1, reportsPerCase),
            RopeCounts = ropeCounts?.ToArray() ?? [],
            ParticleCounts = particleCounts?.ToArray() ?? []
        };
    }

    #region Utility

    /// <summary> The median and the extents of <paramref name="samples"/>, with the medians of the per-window tails as its tail. </summary>
    private static RopeBenchmarkCaseMetric Metric(double[] samples, double[] p95s, double[] p99s)
    {
        return new RopeBenchmarkCaseMetric
        {
            Median = RopeBenchmarkStatistics.Median(samples),
            Min = samples.Length > 0 ? samples.Min() : 0.0,
            Max = samples.Length > 0 ? samples.Max() : 0.0,
            P95 = RopeBenchmarkStatistics.Median(p95s),
            P99 = RopeBenchmarkStatistics.Median(p99s)
        };
    }

    #endregion
}
