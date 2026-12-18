using System;
using System.Collections.Generic;
using System.Linq;
using VerletRope4.Benchmark.Measurement.Cases;
using VerletRope4.Benchmark.Measurement.Rig;

namespace VerletRope4.Benchmark.Measurement.Comparisons;

/// <summary> The result of comparing the averages of the configured baseline and candidate runs. </summary>
public sealed class RopeBenchmarkComparison
{
    /// <summary> The configuration captured before the comparison started. </summary>
    public RopeBenchmarkRigSnapshot Baseline { get; init; }

    /// <summary> The configuration the scene had when the comparison started. </summary>
    public RopeBenchmarkRigSnapshot Candidate { get; init; }

    /// <summary> Percentage an average change has to exceed before a verdict calls it faster or slower. </summary>
    public double ThresholdPercent { get; init; }

    /// <summary> Runs of each configuration whose per-case values the comparison averages. </summary>
    public int RunsPerArm { get; init; }

    /// <summary> Measurement windows collected for each case of a run. </summary>
    public int WindowsPerCase { get; init; }

    /// <summary> The complete baseline sweeps. </summary>
    public IReadOnlyList<RopeBenchmarkComparisonRun> BaselineRuns { get; init; }

    /// <summary> The complete candidate sweeps. </summary>
    public IReadOnlyList<RopeBenchmarkComparisonRun> CandidateRuns { get; init; }

    /// <summary> The verdict of every case, ordered by the case number its sweep gives it. </summary>
    public IReadOnlyList<RopeBenchmarkCaseComparison> Cases { get; init; }

    /// <summary> Averages each arm's runs into per-case metric comparisons. </summary>
    /// <exception cref="ArgumentException">An arm has no runs or a different count from the other, or a run or its cases are missing.</exception>
    public static RopeBenchmarkComparison Create(
        IReadOnlyList<RopeBenchmarkComparisonRun> baselineRuns,
        IReadOnlyList<RopeBenchmarkComparisonRun> candidateRuns,
        RopeBenchmarkRigSnapshot baseline,
        RopeBenchmarkRigSnapshot candidate,
        int windowsPerCase,
        double thresholdPercent)
    {
        Validate(baselineRuns, nameof(baselineRuns));
        Validate(candidateRuns, nameof(candidateRuns));

        if (windowsPerCase < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(windowsPerCase), windowsPerCase, "A comparison needs at least one window per case.");
        }

        if (baselineRuns.Count != candidateRuns.Count)
        {
            throw new ArgumentException(
                $"Both arms need the same number of runs, but {baselineRuns.Count} baseline and {candidateRuns.Count} candidate runs were given.",
                nameof(candidateRuns)
            );
        }

        var baselineLookup = IndexCases(baselineRuns);
        var candidateLookup = IndexCases(candidateRuns);
        var summaries = new SortedDictionary<int, RopeBenchmarkCaseSummary>();

        foreach (var run in baselineRuns.Concat(candidateRuns))
        {
            foreach (var summary in run.Cases)
            {
                summaries[summary.CaseNumber] = summary;
            }
        }

        var comparisons = new List<RopeBenchmarkCaseComparison>(summaries.Count);

        foreach (var (caseNumber, summary) in summaries)
        {
            comparisons.Add(
                new RopeBenchmarkCaseComparison
                {
                    CaseNumber = caseNumber,
                    Ropes = summary.Ropes,
                    Particles = summary.Particles,
                    Step = CompareMetric(baselineLookup, candidateLookup, caseNumber, thresholdPercent, report => report.Step.Median),
                    Field = CompareMetric(baselineLookup, candidateLookup, caseNumber, thresholdPercent, report => report.Field.Median),
                    Tick = CompareMetric(baselineLookup, candidateLookup, caseNumber, thresholdPercent, report => report.Tick.Median)
                }
            );
        }

        return new RopeBenchmarkComparison
        {
            Baseline = baseline,
            Candidate = candidate,
            ThresholdPercent = thresholdPercent,
            RunsPerArm = baselineRuns.Count,
            WindowsPerCase = windowsPerCase,
            BaselineRuns = baselineRuns.ToArray(),
            CandidateRuns = candidateRuns.ToArray(),
            Cases = comparisons
        };
    }

    #region Utility

    private static void Validate(IReadOnlyList<RopeBenchmarkComparisonRun> runs, string parameterName)
    {
        if (runs == null)
        {
            throw new ArgumentNullException(parameterName);
        }

        if (runs.Count == 0)
        {
            throw new ArgumentException("An arm needs at least one run.", parameterName);
        }

        for (var i = 0; i < runs.Count; i++)
        {
            if (runs[i] == null)
            {
                throw new ArgumentException($"Run {i + 1} of an arm is missing.", parameterName);
            }

            if (runs[i].Cases == null)
            {
                throw new ArgumentException($"Run {i + 1} of an arm has no cases.", parameterName);
            }
        }
    }

    private static Dictionary<int, RopeBenchmarkCaseSummary>[] IndexCases(IReadOnlyList<RopeBenchmarkComparisonRun> runs)
    {
        var lookup = new Dictionary<int, RopeBenchmarkCaseSummary>[runs.Count];

        for (var i = 0; i < runs.Count; i++)
        {
            var byCase = new Dictionary<int, RopeBenchmarkCaseSummary>();

            foreach (var summary in runs[i].Cases)
            {
                byCase[summary.CaseNumber] = summary;
            }

            lookup[i] = byCase;
        }

        return lookup;
    }

    private static RopeBenchmarkMetricComparison CompareMetric(
        IReadOnlyList<Dictionary<int, RopeBenchmarkCaseSummary>> baselineLookup,
        IReadOnlyList<Dictionary<int, RopeBenchmarkCaseSummary>> candidateLookup,
        int caseNumber,
        double thresholdPercent,
        Func<RopeBenchmarkCaseSummary, double> read)
    {
        var baselineValues = new double[baselineLookup.Count];
        var candidateValues = new double[candidateLookup.Count];

        for (var i = 0; i < baselineLookup.Count; i++)
        {
            if (!TryRead(baselineLookup[i], caseNumber, read, out baselineValues[i])
                || !TryRead(candidateLookup[i], caseNumber, read, out candidateValues[i]))
            {
                return Unavailable();
            }
        }

        var baselineAverage = baselineValues.Average();
        var candidateAverage = candidateValues.Average();

        if (baselineAverage <= 0.0)
        {
            return Unavailable();
        }

        var change = (candidateAverage - baselineAverage) / baselineAverage * 100.0;

        return new RopeBenchmarkMetricComparison
        {
            BaselineAverage = baselineAverage,
            CandidateAverage = candidateAverage,
            ChangePercent = change,
            Verdict = Verdict(change, thresholdPercent)
        };
    }

    private static bool TryRead(
        IReadOnlyDictionary<int, RopeBenchmarkCaseSummary> cases,
        int caseNumber,
        Func<RopeBenchmarkCaseSummary, double> read,
        out double value)
    {
        value = 0.0;

        return cases.TryGetValue(caseNumber, out var summary) && (value = read(summary)) >= 0.0;
    }

    private static string Verdict(double change, double thresholdPercent)
    {
        if (Math.Abs(change) <= thresholdPercent)
        {
            return RopeBenchmarkMetricComparison.NoDetectableChange;
        }

        return change < 0.0 ? RopeBenchmarkMetricComparison.Faster : RopeBenchmarkMetricComparison.Slower;
    }

    private static RopeBenchmarkMetricComparison Unavailable()
    {
        return new RopeBenchmarkMetricComparison { Verdict = RopeBenchmarkMetricComparison.Unavailable };
    }

    #endregion
}
