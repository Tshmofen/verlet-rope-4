using System;
using System.Collections.Generic;
using System.Linq;
using VerletRope4.Benchmark.Measurement.Cases;
using VerletRope4.Benchmark.Measurement.Rig;
using VerletRope4.Benchmark.Report.Styling;

namespace VerletRope4.Benchmark.Measurement.Comparisons;

/// <summary> The result of comparing the averages of the configured baseline and candidate runs. </summary>
public sealed class RopeBenchmarkComparison
{
    /// <summary> The configuration captured before the comparison started. </summary>
    public RopeBenchmarkRigSnapshot Baseline { get; init; }

    /// <summary> The configuration the scene had when the comparison started. </summary>
    public RopeBenchmarkRigSnapshot Candidate { get; init; }

    /// <summary> Percentage an average change has to exceed, rounded to three decimals, before a verdict calls it faster or slower. </summary>
    public double ThresholdPercent { get; init; }

    /// <summary> Runs of each configuration whose per-case values the comparison averages. </summary>
    public int RunsPerArm { get; init; }

    /// <summary> Measurement windows collected for each case of a run. </summary>
    public int WindowsPerCase { get; init; }

    public IReadOnlyList<RopeBenchmarkComparisonRun> BaselineRuns { get; init; }

    public IReadOnlyList<RopeBenchmarkComparisonRun> CandidateRuns { get; init; }

    /// <summary> The verdict of every case, ordered by the case number its sweep gives it. </summary>
    public IReadOnlyList<RopeBenchmarkCaseComparison> Cases { get; init; }

    /// <summary>
    /// Averages each arm's runs into per-case metric comparisons. Every run has to carry the same case numbers with the same
    /// ropes and particles, and the change and the threshold are rounded to three decimals before the verdict is decided.
    /// A metric is <see cref="RopeBenchmarkMetricVerdict.Unavailable"/> when any run reports a negative value for it or when
    /// its baseline average is zero or negative. Both arm averages are recorded in either case, with a change of zero.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// An arm has no runs or the arms have a different number of runs, a run or one of its cases is missing, a run has no
    /// cases or repeats a case number, a run's case numbers or a case's ropes and particles differ from the first baseline
    /// run, or the threshold is negative or non-finite.
    /// </exception>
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

        if (!double.IsFinite(thresholdPercent) || thresholdPercent < 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(thresholdPercent), thresholdPercent, "A comparison needs a finite, non-negative threshold.");
        }

        if (baselineRuns.Count != candidateRuns.Count)
        {
            throw new ArgumentException(
                $"Both arms need the same number of runs, but {baselineRuns.Count} baseline and {candidateRuns.Count} candidate runs were given.",
                nameof(candidateRuns)
            );
        }

        var shapes = new Dictionary<int, (int Ropes, int Particles)>();
        var baselineLookup = IndexCases(baselineRuns, nameof(baselineRuns), shapes);
        var candidateLookup = IndexCases(candidateRuns, nameof(candidateRuns), shapes);
        var summaries = new SortedDictionary<int, RopeBenchmarkCaseSummary>();

        foreach (var summary in baselineLookup[0].Values)
        {
            summaries.Add(summary.CaseNumber, summary);
        }

        var roundedThreshold = RopeBenchmarkNumber.Round(thresholdPercent);
        var comparisons = new List<RopeBenchmarkCaseComparison>(summaries.Count);

        foreach (var (caseNumber, summary) in summaries)
        {
            comparisons.Add(
                new RopeBenchmarkCaseComparison
                {
                    CaseNumber = caseNumber,
                    Ropes = summary.Ropes,
                    Particles = summary.Particles,
                    Step = CompareMetric(baselineLookup, candidateLookup, caseNumber, roundedThreshold, report => report.Step.Median),
                    Field = CompareMetric(baselineLookup, candidateLookup, caseNumber, roundedThreshold, report => report.Field.Median),
                    Tick = CompareMetric(baselineLookup, candidateLookup, caseNumber, roundedThreshold, report => report.Tick.Median)
                }
            );
        }

        return new RopeBenchmarkComparison
        {
            Baseline = baseline,
            Candidate = candidate,
            ThresholdPercent = roundedThreshold,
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

    private static Dictionary<int, RopeBenchmarkCaseSummary>[] IndexCases(
        IReadOnlyList<RopeBenchmarkComparisonRun> runs,
        string parameterName,
        Dictionary<int, (int Ropes, int Particles)> shapes
    )
    {
        var lookup = new Dictionary<int, RopeBenchmarkCaseSummary>[runs.Count];

        for (var i = 0; i < runs.Count; i++)
        {
            var byCase = new Dictionary<int, RopeBenchmarkCaseSummary>();

            foreach (var summary in runs[i].Cases)
            {
                if (summary == null)
                {
                    throw new ArgumentException($"Run {i + 1} of an arm has a missing case.", parameterName);
                }

                if (!byCase.TryAdd(summary.CaseNumber, summary))
                {
                    throw new ArgumentException($"Run {i + 1} of an arm repeats case {summary.CaseNumber}.", parameterName);
                }
            }

            if (byCase.Count == 0)
            {
                throw new ArgumentException($"Run {i + 1} of an arm has no cases.", parameterName);
            }

            if (shapes.Count == 0)
            {
                foreach (var (caseNumber, summary) in byCase)
                {
                    shapes.Add(caseNumber, (summary.Ropes, summary.Particles));
                }
            }
            else
            {
                if (byCase.Count != shapes.Count)
                {
                    throw new ArgumentException(
                        $"Run {i + 1} of an arm has {byCase.Count} cases where the first baseline run has {shapes.Count}.",
                        parameterName
                    );
                }

                foreach (var (caseNumber, shape) in shapes)
                {
                    if (!byCase.TryGetValue(caseNumber, out var summary))
                    {
                        throw new ArgumentException($"Run {i + 1} of an arm is missing case {caseNumber}.", parameterName);
                    }

                    if (summary.Ropes != shape.Ropes || summary.Particles != shape.Particles)
                    {
                        throw new ArgumentException(
                            $"Case {caseNumber} of run {i + 1} measures {summary.Ropes} ropes and {summary.Particles} particles "
                            + $"where the first baseline run measures {shape.Ropes} ropes and {shape.Particles} particles.",
                            parameterName
                        );
                    }
                }
            }

            lookup[i] = byCase;
        }

        return lookup;
    }

    private static RopeBenchmarkMetricComparison CompareMetric(
        Dictionary<int, RopeBenchmarkCaseSummary>[] baselineLookup,
        Dictionary<int, RopeBenchmarkCaseSummary>[] candidateLookup,
        int caseNumber,
        double roundedThresholdPercent,
        Func<RopeBenchmarkCaseSummary, double> read)
    {
        var baselineValues = new double[baselineLookup.Length];
        var candidateValues = new double[candidateLookup.Length];
        var hasInvalidValue = false;
        for (var i = 0; i < baselineLookup.Length; i++)
        {
            hasInvalidValue |= !TryRead(baselineLookup[i], caseNumber, read, out baselineValues[i]);
            hasInvalidValue |= !TryRead(candidateLookup[i], caseNumber, read, out candidateValues[i]);
        }

        var baselineAverage = FiniteAverage(baselineValues);
        var candidateAverage = FiniteAverage(candidateValues);
        if (hasInvalidValue || baselineAverage <= 0.0)
        {
            return new RopeBenchmarkMetricComparison
            {
                BaselineAverage = baselineAverage,
                CandidateAverage = candidateAverage,
                ChangePercent = 0.0,
                Verdict = RopeBenchmarkMetricVerdict.Unavailable
            };
        }

        var change = RopeBenchmarkNumber.Round((candidateAverage - baselineAverage) / baselineAverage * 100.0);
        return new RopeBenchmarkMetricComparison
        {
            BaselineAverage = baselineAverage,
            CandidateAverage = candidateAverage,
            ChangePercent = change,
            Verdict = Verdict(change, roundedThresholdPercent)
        };
    }

    private static bool TryRead(
        IReadOnlyDictionary<int, RopeBenchmarkCaseSummary> cases,
        int caseNumber,
        Func<RopeBenchmarkCaseSummary, double> read,
        out double value)
    {
        value = 0.0;
        if (!cases.TryGetValue(caseNumber, out var summary))
        {
            return false;
        }

        value = read(summary);
        return double.IsFinite(value) && value >= 0.0;
    }

    private static double FiniteAverage(double[] values)
    {
        var finite = values.Where(double.IsFinite).ToArray();
        return finite.Length > 0 ? finite.Average() : 0.0;
    }

    private static RopeBenchmarkMetricVerdict Verdict(double change, double roundedThresholdPercent)
    {
        if (Math.Abs(change) <= roundedThresholdPercent)
        {
            return RopeBenchmarkMetricVerdict.NoDetectableChange;
        }

        return change < 0.0 ? RopeBenchmarkMetricVerdict.Faster : RopeBenchmarkMetricVerdict.Slower;
    }

    #endregion
}
