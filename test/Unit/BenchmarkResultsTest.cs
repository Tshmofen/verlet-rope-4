using GdUnit4;
using System;
using System.Linq;
using VerletRope4.Benchmark.Measurement.Cases;
using VerletRope4.Benchmark.Measurement.Comparisons;
using VerletRope4.Benchmark.Report.Styling;
using VerletRope4.Benchmark.Report.Text;
using static GdUnit4.Assertions;

namespace VerletRope4.Tests.Unit;

/// <summary> The sweep and comparison tables a UI reads, including their plain clipboard text. </summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class BenchmarkResultsTest
{
    [TestCase]
    public void ASweepResultTablesTheCasesItCompleted()
    {
        var result = new RopeBenchmarkSweepResult
        {
            Cases = [Summary(1, 2, 4, 100.0, 110.0, 2.0, 3.0, 500),
                Summary(2, 3, 5, 200.0, 220.0, 4.0, 5.0, 700)],
            TotalCases = 2,
            IsComplete = true,
            ReportsPerCase = 2,
            RopeCounts = [2, 3],
            ParticleCounts = [4, 5]
        };

        var lines = RopeBenchmarkResultsText.ComposeSweep(result);

        AssertThat(lines[0].Plain).IsEqual("Sweep complete | 2 cases");
        AssertThat(lines[1].Plain).IsEqual("2, 3 x 4, 5 | 2 reports per case");
        AssertThat(lines[3].Plain).Contains("Ropes");
        AssertThat(lines[3].Plain).Contains("Step med");
        AssertThat(lines[3].Plain).Contains("Field med");
        AssertThat(lines[4].Plain).Contains("us");
        AssertThat(lines[4].Plain).Contains("ms");
        AssertThat(lines.Count).IsEqual(7);
        AssertThat(lines[5].Plain).Contains(" 100.000");
        AssertThat(lines[5].Plain).Contains(" 110.000");
        AssertThat(lines[5].Plain).Contains(" 500");
        AssertThat(lines[6].Plain).Contains(" 200.000");
        AssertThat(lines[6].Plain).Contains(" 220.000");
        AssertThat(lines[6].Plain).Contains(" 700");
        AssertThat(lines[5].Rich).Contains($"[color={RopeBenchmarkTheme.CountColor}]");
        AssertThat(lines[5].Rich).Contains($"[color={RopeBenchmarkTheme.ValueColor}]");
        AssertThat(string.Join("\n", lines.Select(line => line.Plain)).Contains("[color=")).IsFalse();
    }

    [TestCase]
    public void ACancelledSweepResultKeepsItsPartialCasesAndSaysSo()
    {
        var result = new RopeBenchmarkSweepResult
        {
            Cases = [Summary(1, 2, 4, 100.0, 110.0, 2.0, 3.0, 500)],
            TotalCases = 3,
            IsComplete = false,
            ReportsPerCase = 1,
            RopeCounts = [2],
            ParticleCounts = [4]
        };

        var lines = RopeBenchmarkResultsText.ComposeSweep(result);
        var empty = RopeBenchmarkResultsText.ComposeSweep(
            new RopeBenchmarkSweepResult
            {
                Cases = [],
                TotalCases = 1,
                IsComplete = false,
                ReportsPerCase = 1,
                RopeCounts = [2],
                ParticleCounts = [4]
            }
        );

        AssertThat(lines[0].Plain).IsEqual("Sweep cancelled after 1 of 3 cases");
        AssertThat(lines[1].Plain).IsEqual("2 x 4 | 1 report per case");
        AssertThat(lines[5].Plain).Contains(" 100.000");
        AssertThat(empty[0].Plain).IsEqual("Sweep cancelled after 0 of 1 cases");
        AssertThat(empty[5].Plain).IsEqual("No cases completed.");
    }

    [TestCase]
    public void AComparisonResultTablesEveryMetricAndVerdict()
    {
        var comparison = new RopeBenchmarkComparison
        {
            RunsPerArm = 3,
            WindowsPerCase = 3,
            ThresholdPercent = 2.0,
            Cases = [ComparisonCase(1), ComparisonCase(2)]
        };

        var lines = RopeBenchmarkResultsText.ComposeComparison(comparison);
        var plain = string.Join("\n", lines.Select(line => line.Plain));
        var rich = string.Join("\n", lines.Select(line => line.Rich));

        AssertThat(lines[0].Plain).IsEqual("Compare complete | 6 verdicts");
        AssertThat(lines[1].Plain).IsEqual("3 runs per arm | 3 windows per case | threshold 2.000%");
        AssertThat(lines[3].Plain).Contains("Baseline avg");
        AssertThat(lines[3].Plain).Contains("Candidate avg");
        AssertThat(lines[3].Plain).Contains("Verdict");
        AssertThat(lines.Count).IsEqual(10);
        AssertThat(plain.Contains("Step (us)")).IsTrue();
        AssertThat(plain.Contains("Field (ms)")).IsTrue();
        AssertThat(plain.Contains("Tick (ms)")).IsTrue();
        AssertThat(plain.Contains("-10.000%")).IsTrue();
        AssertThat(plain.Contains("+20.000%")).IsTrue();
        AssertThat(plain.Contains("faster")).IsTrue();
        AssertThat(plain.Contains("slower")).IsTrue();
        AssertThat(plain.Contains("no detectable change")).IsTrue();
        AssertThat(plain.Contains("unavailable")).IsTrue();
        AssertThat(plain.Contains("not settled")).IsFalse();
        AssertThat(plain.Contains("ABBA")).IsFalse();
        AssertThat(plain.Contains("n/a")).IsTrue();
        AssertThat(plain.Contains("[color=")).IsFalse();
        AssertThat(rich.Contains($"[color={RopeBenchmarkTheme.CountColor}]faster")).IsTrue();
        AssertThat(rich.Contains($"[color={RopeBenchmarkTheme.ShareColor}]slower")).IsTrue();
    }

    [TestCase]
    public void AnUnavailableMetricKeepsBothAveragesAndPrintsNoChange()
    {
        var comparison = new RopeBenchmarkComparison
        {
            RunsPerArm = 1,
            WindowsPerCase = 1,
            ThresholdPercent = 2.0,
            Cases =
            [
                new RopeBenchmarkCaseComparison
                {
                    CaseNumber = 1,
                    Ropes = 2,
                    Particles = 4,
                    Step = Metric(100.0, 90.0, -10.0, RopeBenchmarkMetricVerdict.Faster),
                    Field = Metric(10.0, 10.0, 0.0, RopeBenchmarkMetricVerdict.NoDetectableChange),
                    Tick = Metric(0.0, 1.5, 0.0, RopeBenchmarkMetricVerdict.Unavailable)
                }
            ]
        };

        var row = RopeBenchmarkResultsText.ComposeComparison(comparison)
            .Single(line => line.Plain.Contains("Tick (ms)", StringComparison.Ordinal)).Plain;

        AssertThat(row).Contains("0.000");
        AssertThat(row).Contains("1.500");
        AssertThat(row).Contains("n/a");
        AssertThat(row).Contains("unavailable");
        AssertThat(row.Contains("-0.000%", StringComparison.Ordinal)).IsFalse();
    }

    [TestCase]
    public void AnEmptyComparisonSaysNoCasesWereCompared()
    {
        var lines = RopeBenchmarkResultsText.ComposeComparison(
            new RopeBenchmarkComparison { ThresholdPercent = 2.0, Cases = [] }
        );

        AssertThat(lines[0].Plain).IsEqual("Compare complete | 0 verdicts");
        AssertThat(lines[4].Plain).IsEqual("No cases were compared.");
    }

    #region Utility

    private static RopeBenchmarkCaseSummary Summary(
        int caseNumber,
        int ropes,
        int particles,
        double stepMedian,
        double stepP95,
        double fieldMedian,
        double tickP95,
        int steps
    )
    {
        return new RopeBenchmarkCaseSummary
        {
            CaseNumber = caseNumber,
            Ropes = ropes,
            Particles = particles,
            Reports = 2,
            Steps = steps,
            Step = new RopeBenchmarkCaseMetric { Median = stepMedian, P95 = stepP95 },
            Field = new RopeBenchmarkCaseMetric { Median = fieldMedian },
            Tick = new RopeBenchmarkCaseMetric { P95 = tickP95 }
        };
    }

    private static RopeBenchmarkCaseComparison ComparisonCase(int caseNumber)
    {
        return new RopeBenchmarkCaseComparison
        {
            CaseNumber = caseNumber,
            Ropes = 2,
            Particles = 4,
            Step = caseNumber == 1
                ? Metric(100.0, 90.0, -10.0, RopeBenchmarkMetricVerdict.Faster)
                : Metric(100.0, 100.5, 0.5, RopeBenchmarkMetricVerdict.NoDetectableChange),
            Field = Metric(10.0, 12.0, 20.0, RopeBenchmarkMetricVerdict.Slower),
            Tick = caseNumber == 1
                ? Metric(0.0, 1.0, 0.0, RopeBenchmarkMetricVerdict.Unavailable)
                : Metric(1.0, 1.1, 10.0, RopeBenchmarkMetricVerdict.Slower)
        };
    }

    private static RopeBenchmarkMetricComparison Metric(double baseline, double candidate, double change, RopeBenchmarkMetricVerdict verdict)
    {
        return new RopeBenchmarkMetricComparison
        {
            BaselineAverage = baseline,
            CandidateAverage = candidate,
            ChangePercent = change,
            Verdict = verdict
        };
    }

    #endregion
}
