using System;
using System.Collections.Generic;
using System.Linq;
using VerletRope4.Benchmark.Measurement.Sampling;
using VerletRope4.Benchmark.Measurement.Statistics;

namespace VerletRope4.Benchmark.Measurement.Cases;

/// <summary>
/// The reports of one completed sweep case folded into the statistics its JSON object and its CSV row carry. Median, Min and
/// Max are the median and extents of the per-window means, not aggregates of individual frames, steps or ticks; P95 and P99
/// are the medians of the per-window percentiles.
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

    /// <summary> The median and extents of the per-window mean step cost in microseconds, with the medians of the per-window tails. </summary>
    public RopeBenchmarkCaseMetric Step { get; init; }

    /// <summary> The median and extents of the per-window field cost per tick in milliseconds; the field carries no tails. </summary>
    public RopeBenchmarkCaseMetric Field { get; init; }

    /// <summary> The median and extents of the per-window mean tick cost in milliseconds, with the medians of the per-window tails. </summary>
    public RopeBenchmarkCaseMetric Tick { get; init; }

    /// <summary> One-based case this summary was measured as, out of <see cref="TotalCases"/>. </summary>
    public int CaseNumber { get; init; }

    public int TotalCases { get; init; }
    public int ReportsPerCase { get; init; }
    public int[] RopeCounts { get; init; }
    public int[] ParticleCounts { get; init; }

    /// <summary>
    /// Folds a case's reports into the median and extents of their per-window means, the medians of their per-window tails,
    /// and their totals.
    /// </summary>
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
        var fieldMeans = reports.Select(report => report.FieldMillisecondsPerTick).ToArray();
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
            Field = Metric(fieldMeans, [], []),
            Tick = Metric(tickMeans, tickP95s, tickP99s),
            CaseNumber = caseNumber,
            TotalCases = totalCases,
            ReportsPerCase = Math.Max(1, reportsPerCase),
            RopeCounts = ropeCounts?.ToArray() ?? [],
            ParticleCounts = particleCounts?.ToArray() ?? []
        };
    }

    #region Utility

    /// <summary> The median and extents of the per-window <paramref name="means"/>, with the medians of the per-window tails as their P95 and P99. </summary>
    private static RopeBenchmarkCaseMetric Metric(double[] means, double[] p95s, double[] p99s)
    {
        return new RopeBenchmarkCaseMetric
        {
            Median = RopeBenchmarkStatistics.Median(means),
            Min = means.Length > 0 ? means.Min() : 0.0,
            Max = means.Length > 0 ? means.Max() : 0.0,
            P95 = RopeBenchmarkStatistics.Median(p95s),
            P99 = RopeBenchmarkStatistics.Median(p99s)
        };
    }

    #endregion
}
