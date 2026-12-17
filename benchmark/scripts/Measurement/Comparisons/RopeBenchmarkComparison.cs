using System;
using System.Collections.Generic;
using System.Linq;
using VerletRope4.Benchmark.Measurement.Cases;
using VerletRope4.Benchmark.Measurement.Rig;
using VerletRope4.Benchmark.Measurement.Statistics;

namespace VerletRope4.Benchmark.Measurement.Comparisons;

/// <summary> The ABBA result of two rig configurations: the runs that were measured and the per-case verdicts of their medians. </summary>
public sealed class RopeBenchmarkComparison
{
    /// <summary> The configuration captured before the comparison started. </summary>
    public RopeBenchmarkRigSnapshot Baseline { get; init; }

    /// <summary> The configuration the scene had when the comparison started. </summary>
    public RopeBenchmarkRigSnapshot Candidate { get; init; }

    /// <summary> Rounds the comparison measured, each of them ABBA with two pairs. </summary>
    public int Rounds { get; init; }

    /// <summary> Percentage a median change has to exceed before it can decide a verdict. </summary>
    public double ThresholdPercent { get; init; }

    /// <summary> Pairs each round measures; each pair measures each arm once. </summary>
    public int PairsPerRound => RopeBenchmarkSchedule.PairsPerRound;

    /// <summary> Rounds whose change has to move in the same direction for a verdict beyond the threshold. </summary>
    public int RequiredAgreement => Math.Max(0, Rounds - 1);

    /// <summary> Every arm run that was measured, in the order it was measured. </summary>
    public IReadOnlyList<RopeBenchmarkComparisonRun> Runs { get; init; }

    /// <summary> The verdict of every case, ordered by the case number its sweep gives it. </summary>
    public IReadOnlyList<RopeBenchmarkCaseComparison> Cases { get; init; }

    /// <summary> Folds the paired runs into per-case median comparisons.</summary>
    /// <exception cref="ArgumentException">The runs are not the complete ABBA schedule of <paramref name="rounds"/> rounds.</exception>
    public static RopeBenchmarkComparison Create(
        IReadOnlyList<RopeBenchmarkComparisonRun> runs,
        RopeBenchmarkRigSnapshot baseline,
        RopeBenchmarkRigSnapshot candidate,
        int rounds,
        double thresholdPercent)
    {
        RopeBenchmarkSchedule.Validate(runs, rounds);

        var lookup = new Dictionary<(int Round, int Pair, RopeBenchmarkArm Arm), Dictionary<int, RopeBenchmarkCaseSummary>>();
        var cases = new SortedDictionary<int, RopeBenchmarkCaseSummary>();
        var caseNumbers = new SortedSet<int>();

        foreach (var run in runs)
        {
            var byCase = new Dictionary<int, RopeBenchmarkCaseSummary>();
            foreach (var summary in run.Cases)
            {
                byCase[summary.CaseNumber] = summary;
                cases[summary.CaseNumber] = summary;
                caseNumbers.Add(summary.CaseNumber);
            }

            lookup[(run.Round, run.Pair, run.Arm)] = byCase;
        }

        var comparisons = new List<RopeBenchmarkCaseComparison>(caseNumbers.Count);

        foreach (var caseNumber in caseNumbers)
        {
            var summary = cases[caseNumber];
            comparisons.Add(
                new RopeBenchmarkCaseComparison
                {
                    CaseNumber = caseNumber,
                    Ropes = summary.Ropes,
                    Particles = summary.Particles,
                    Step = CompareMetric(lookup, caseNumber, rounds, thresholdPercent, report => report.Step.Median),
                    Field = CompareMetric(lookup, caseNumber, rounds, thresholdPercent, report => report.Field.Median),
                    Tick = CompareMetric(lookup, caseNumber, rounds, thresholdPercent, report => report.Tick.Median)
                }
            );
        }

        return new RopeBenchmarkComparison
        {
            Baseline = baseline,
            Candidate = candidate,
            Rounds = rounds,
            ThresholdPercent = thresholdPercent,
            Runs = runs.ToArray(),
            Cases = comparisons
        };
    }

    #region Utility

    private static RopeBenchmarkMetricComparison CompareMetric(
        IReadOnlyDictionary<(int Round, int Pair, RopeBenchmarkArm Arm), Dictionary<int, RopeBenchmarkCaseSummary>> lookup,
        int caseNumber,
        int rounds,
        double thresholdPercent,
        Func<RopeBenchmarkCaseSummary, double> read)
    {
        var baselineValues = new List<double>(rounds * RopeBenchmarkSchedule.PairsPerRound);
        var candidateValues = new List<double>(rounds * RopeBenchmarkSchedule.PairsPerRound);
        var roundChanges = new double[rounds];

        for (var round = 1; round <= rounds; round++)
        {
            var pairChanges = new double[RopeBenchmarkSchedule.PairsPerRound];

            for (var pair = 1; pair <= RopeBenchmarkSchedule.PairsPerRound; pair++)
            {
                if (!TryRead(lookup, round, pair, RopeBenchmarkArm.Baseline, caseNumber, read, out var baseline)
                    || !TryRead(lookup, round, pair, RopeBenchmarkArm.Candidate, caseNumber, read, out var candidate)
                    || baseline <= 0.0)
                {
                    return Unavailable();
                }

                baselineValues.Add(baseline);
                candidateValues.Add(candidate);
                pairChanges[pair - 1] = (candidate - baseline) / baseline * 100.0;
            }

            roundChanges[round - 1] = RopeBenchmarkStatistics.Median(pairChanges);
        }

        var change = RopeBenchmarkStatistics.Median(roundChanges);
        var agreement = roundChanges.Count(round => Math.Sign(round) == Math.Sign(change));
        var verdict = Verdict(change, thresholdPercent, agreement, Math.Max(0, rounds - 1));

        return new RopeBenchmarkMetricComparison
        {
            BaselineMedian = RopeBenchmarkStatistics.Median(baselineValues),
            CandidateMedian = RopeBenchmarkStatistics.Median(candidateValues),
            ChangePercent = change,
            RoundChangesPercent = roundChanges,
            Agreement = agreement,
            Verdict = verdict
        };
    }

    private static bool TryRead(
        IReadOnlyDictionary<(int Round, int Pair, RopeBenchmarkArm Arm), Dictionary<int, RopeBenchmarkCaseSummary>> lookup,
        int round,
        int pair,
        RopeBenchmarkArm arm,
        int caseNumber,
        Func<RopeBenchmarkCaseSummary, double> read,
        out double value)
    {
        value = 0.0;

        return lookup.TryGetValue((round, pair, arm), out var cases)
               && cases.TryGetValue(caseNumber, out var summary)
               && (value = read(summary)) >= 0.0;
    }

    private static string Verdict(double change, double thresholdPercent, int agreement, int requiredAgreement)
    {
        if (Math.Abs(change) <= thresholdPercent)
        {
            return RopeBenchmarkMetricComparison.NoDetectableChange;
        }

        if (agreement < requiredAgreement)
        {
            return RopeBenchmarkMetricComparison.NotSettled;
        }

        return change < 0.0 ? RopeBenchmarkMetricComparison.Faster : RopeBenchmarkMetricComparison.Slower;
    }

    private static RopeBenchmarkMetricComparison Unavailable()
    {
        return new RopeBenchmarkMetricComparison
        {
            RoundChangesPercent = [],
            Verdict = RopeBenchmarkMetricComparison.Unavailable
        };
    }

    #endregion
}
