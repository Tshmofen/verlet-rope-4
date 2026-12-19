using GdUnit4;
using System;
using System.Linq;
using System.Text.Json.Nodes;
using VerletRope4.Benchmark.Measurement.Cases;
using VerletRope4.Benchmark.Measurement.Comparisons;
using VerletRope4.Benchmark.Report.Csv;
using VerletRope4.Benchmark.Report.Json;
using VerletRope4.Benchmark.Report.Styling;
using VerletRope4.Benchmark.Report.Text;
using VerletRope4.Tests.Unit.Harness;
using static GdUnit4.Assertions;
// ReSharper disable PossibleNullReferenceException

namespace VerletRope4.Tests.Unit;

/// <summary> The one three-decimal representation the CSV, JSON and result tables share at rounding ties and negative zero.</summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class BenchmarkNumberTest
{
    [TestCase]
    public void CsvJsonAndSweepTableWriteTheSameCanonicalNumbers()
    {
        // Both values are rounding ties where Math.Round and F3 text have disagreed.
        const double low = 0.0125;
        const double high = 12.3455;
        const double belowZero = -0.0004;
        var summary = new RopeBenchmarkCaseSummary
        {
            CaseNumber = 1,
            TotalCases = 1,
            Ropes = 2,
            Particles = 4,
            Reports = 1,
            ReportsPerCase = 1,
            Steps = 100,
            RopeCounts = [2],
            ParticleCounts = [4],
            Step = new RopeBenchmarkCaseMetric { Median = low, P95 = high },
            Field = new RopeBenchmarkCaseMetric { Median = belowZero },
            Tick = new RopeBenchmarkCaseMetric { P95 = -0.0 }
        };
        var rig = AutoFree(BenchmarkFixtures.CreateRig());
        var csv = RopeBenchmarkCsv.Row(summary);
        var json = JsonNode.Parse(RopeBenchmarkJson.DescribeCase(summary, rig, BenchmarkFixtures.CreateRun()));
        var results = RopeBenchmarkResultsText.ComposeSweep(
            new RopeBenchmarkSweepResult
            {
                Cases = [summary],
                TotalCases = 1,
                IsComplete = true,
                ReportsPerCase = 1,
                RopeCounts = [2],
                ParticleCounts = [4]
            }
        );
        var row = results.Single(line => line.Plain.StartsWith("1 ", StringComparison.Ordinal)).Plain;

        AssertThat(RopeBenchmarkNumber.Format(low)).IsEqual("0.013");
        AssertThat(RopeBenchmarkNumber.Round(low)).IsEqual(0.013);
        AssertThat(RopeBenchmarkNumber.Format(high)).IsEqual("12.345");
        AssertThat(RopeBenchmarkNumber.Round(high)).IsEqual(12.345);
        AssertThat(RopeBenchmarkNumber.Format(belowZero)).IsEqual("0.000");
        AssertThat(double.IsNegative(RopeBenchmarkNumber.Round(belowZero))).IsFalse();
        AssertThat(RopeBenchmarkNumber.Format(-0.0)).IsEqual("0.000");

        AssertThat(CsvCell(csv, "case_step_median_us")).IsEqual("0.013");
        AssertThat(CsvCell(csv, "case_step_p95_us")).IsEqual("12.345");
        AssertThat(CsvCell(csv, "case_field_median_ms")).IsEqual("0.000");
        AssertThat(CsvCell(csv, "case_tick_p95_ms")).IsEqual("0.000");

        AssertThat(RopeBenchmarkNumber.Format(json["case"]["step"]["median_us"].GetValue<double>())).IsEqual("0.013");
        AssertThat(RopeBenchmarkNumber.Format(json["case"]["step"]["p95_us"].GetValue<double>())).IsEqual("12.345");
        var fieldMedian = json["case"]["field"]["median_ms"].GetValue<double>();
        var tickP95 = json["case"]["tick"]["p95_ms"].GetValue<double>();

        AssertThat(double.IsNegative(fieldMedian)).IsFalse();
        AssertThat(double.IsNegative(tickP95)).IsFalse();
        AssertThat(RopeBenchmarkNumber.Format(fieldMedian)).IsEqual(CsvCell(csv, "case_field_median_ms"));
        AssertThat(RopeBenchmarkNumber.Format(tickP95)).IsEqual(CsvCell(csv, "case_tick_p95_ms"));

        AssertThat(row).Contains(" 0.013");
        AssertThat(row).Contains(" 12.345");
        AssertThat(row).Contains(" 0.000");
        AssertThat(row.Contains("0.012", StringComparison.Ordinal)).IsFalse();
        AssertThat(row.Contains("12.346", StringComparison.Ordinal)).IsFalse();
        AssertThat(row.Contains("-0.000", StringComparison.Ordinal)).IsFalse();
    }

    [TestCase]
    public void TheComparisonTableWritesTheSameCanonicalNumbersAndSignedChange()
    {
        var comparison = new RopeBenchmarkComparison
        {
            RunsPerArm = 1,
            WindowsPerCase = 1,
            ThresholdPercent = 0.0125,
            Cases =
            [
                new RopeBenchmarkCaseComparison
                {
                    CaseNumber = 1,
                    Ropes = 2,
                    Particles = 4,
                    Step = Metric(0.0125, 12.3455, 0.0125, RopeBenchmarkMetricVerdict.Slower),
                    Field = Metric(1.0, 1.0, -0.0004, RopeBenchmarkMetricVerdict.NoDetectableChange),
                    Tick = Metric(0.0, 1.0, 0.0, RopeBenchmarkMetricVerdict.Unavailable)
                }
            ]
        };
        var lines = RopeBenchmarkResultsText.ComposeComparison(comparison);
        var step = lines.Single(line => line.Plain.Contains("Step (us)", StringComparison.Ordinal)).Plain;
        var field = lines.Single(line => line.Plain.Contains("Field (ms)", StringComparison.Ordinal)).Plain;

        AssertThat(lines[1].Plain).IsEqual("1 runs per arm | 1 windows per case | threshold 0.013%");
        AssertThat(step).Contains("0.013");
        AssertThat(step).Contains("12.345");
        AssertThat(step).Contains("+0.013%");
        AssertThat(step.Contains("12.346", StringComparison.Ordinal)).IsFalse();
        AssertThat(field).Contains("0.000%");
        AssertThat(field.Contains("-0.000%", StringComparison.Ordinal)).IsFalse();
    }

    #region Utility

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

    private static string CsvCell(string row, string column)
    {
        var cells = row.Split(',');

        for (var i = 0; i < RopeBenchmarkCsv.Columns.Count; i++)
        {
            if (RopeBenchmarkCsv.Columns[i] == column)
            {
                return cells[i];
            }
        }

        return string.Empty;
    }

    #endregion
}
