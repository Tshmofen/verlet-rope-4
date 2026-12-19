using GdUnit4;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using VerletRope4.Benchmark.Measurement.Cases;
using VerletRope4.Benchmark.Measurement.Comparisons;
using VerletRope4.Benchmark.Measurement.Rig;
using VerletRope4.Benchmark.Report.Json;
using VerletRope4.Benchmark.Report.Output;
using VerletRope4.Benchmark.Report.Styling;
using VerletRope4.Benchmark.Report.Text;
using VerletRope4.Tests.Unit.Harness;
using static GdUnit4.Assertions;
// ReSharper disable PossibleNullReferenceException
// ReSharper disable ArrangeObjectCreationWhenTypeNotEvident

namespace VerletRope4.Tests.Unit;

/// <summary> Averaged per-arm verdicts and the comparison document. </summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class BenchmarkComparisonTest
{
    [TestCase]
    public void AComparisonAveragesEveryRunOfEachArm()
    {
        var comparison = RopeBenchmarkComparison.Create(
            Runs(97.0, 99.0, 101.0, 103.0),
            Runs(78.0, 86.0, 94.0, 102.0),
            new(),
            new(),
            3,
            2.0);
        var step = comparison.Cases[0].Step;

        AssertThat(comparison.RunsPerArm).IsEqual(4);
        AssertThat(comparison.BaselineRuns.Count).IsEqual(4);
        AssertThat(comparison.CandidateRuns.Count).IsEqual(4);
        AssertThat(step.BaselineAverage).IsEqualApprox(100.0, 0.0001);
        AssertThat(step.CandidateAverage).IsEqualApprox(90.0, 0.0001);
        AssertThat(step.ChangePercent).IsEqualApprox(-10.0, 0.0001);
        AssertThat(step.Verdict).IsEqual(RopeBenchmarkMetricVerdict.Faster);
        AssertThat(comparison.Cases[0].Field.Verdict).IsEqual(RopeBenchmarkMetricVerdict.NoDetectableChange);
        AssertThat(comparison.Cases[0].Tick.Verdict).IsEqual(RopeBenchmarkMetricVerdict.NoDetectableChange);
    }

    [TestCase]
    public void AComparisonNeedsTheSamePositiveNumberOfRunsPerArm()
    {
        var baseline = Runs(100.0, 100.0, 100.0);
        var fewerCandidates = Runs(90.0, 90.0);
        var fewerBaseline = Runs(100.0, 100.0);
        var moreCandidates = Runs(90.0, 90.0, 90.0, 90.0);
        // ReSharper disable once CollectionNeverUpdated.Local
        var noRuns = new List<RopeBenchmarkComparisonRun>();

        var fewerCandidatesThrown = UnitHarness.CatchException(() => RopeBenchmarkComparison.Create(baseline, fewerCandidates, new(), new(), 3, 2.0));
        var fewerBaselineThrown = UnitHarness.CatchException(() => RopeBenchmarkComparison.Create(fewerBaseline, Runs(90.0, 90.0, 90.0), new(), new(), 3, 2.0));
        var moreCandidatesThrown = UnitHarness.CatchException(() => RopeBenchmarkComparison.Create(baseline, moreCandidates, new(), new(), 3, 2.0));
        var noRunsThrown = UnitHarness.CatchException(() => RopeBenchmarkComparison.Create(noRuns, noRuns, new(), new(), 3, 2.0));

        AssertThat(fewerCandidatesThrown is ArgumentException).IsTrue();
        AssertThat(fewerBaselineThrown is ArgumentException).IsTrue();
        AssertThat(moreCandidatesThrown is ArgumentException).IsTrue();
        AssertThat(noRunsThrown is ArgumentException).IsTrue();
        AssertThat(fewerCandidatesThrown.Message.Contains("same number", StringComparison.Ordinal)).IsTrue();
        AssertThat(noRunsThrown.Message.Contains("at least one", StringComparison.Ordinal)).IsTrue();
    }

    [TestCase]
    public void AComparisonNeedsAtLeastOneWindowPerCase()
    {
        var thrown = UnitHarness.CatchException(() => RopeBenchmarkComparison.Create(Runs(100.0), Runs(90.0), new(), new(), 0, 2.0));

        AssertThat(thrown is ArgumentOutOfRangeException).IsTrue();
        AssertThat(thrown.Message.Contains("at least one window", StringComparison.Ordinal)).IsTrue();
    }

    [TestCase]
    public void AComparisonRejectsNegativeOrNonFiniteThresholds()
    {
        var negative = UnitHarness.CatchException(() => RopeBenchmarkComparison.Create(Runs(100.0), Runs(90.0), new(), new(), 1, -1.0));
        var nan = UnitHarness.CatchException(() => RopeBenchmarkComparison.Create(Runs(100.0), Runs(90.0), new(), new(), 1, double.NaN));
        var infinite = UnitHarness.CatchException(() => RopeBenchmarkComparison.Create(Runs(100.0), Runs(90.0), new(), new(), 1, double.PositiveInfinity));

        AssertThat(negative is ArgumentOutOfRangeException).IsTrue();
        AssertThat(nan is ArgumentOutOfRangeException).IsTrue();
        AssertThat(infinite is ArgumentOutOfRangeException).IsTrue();
    }

    [TestCase]
    public void AComparisonRejectsMissingDuplicateOrDifferentCaseSets()
    {
        var baseline = RunWith(CreateCase(100.0), CreateCase(110.0, 2));
        var validCandidate = RunWith(CreateCase(90.0), CreateCase(95.0, 2));

        var fewerCases = UnitHarness.CatchException(() => CompareOneRun(baseline, RunWith(CreateCase(90.0))));
        var missingCase = UnitHarness.CatchException(() => CompareOneRun(baseline, RunWith(CreateCase(90.0), CreateCase(95.0, 3))));
        var changedShape = UnitHarness.CatchException(() => CompareOneRun(baseline, RunWith(CreateCase(90.0), CreateCase(95.0, 2, ropes: 3))));
        var duplicateCase = UnitHarness.CatchException(() => CompareOneRun(RunWith(CreateCase(100.0), CreateCase(110.0)), validCandidate));
        var emptyRun = UnitHarness.CatchException(() => CompareOneRun(RunWith(), validCandidate));

        AssertThat(fewerCases is ArgumentException).IsTrue();
        AssertThat(missingCase is ArgumentException).IsTrue();
        AssertThat(changedShape is ArgumentException).IsTrue();
        AssertThat(duplicateCase is ArgumentException).IsTrue();
        AssertThat(emptyRun is ArgumentException).IsTrue();
        AssertThat(fewerCases.Message.Contains("where the first baseline run has", StringComparison.Ordinal)).IsTrue();
        AssertThat(missingCase.Message.Contains("missing case 2", StringComparison.Ordinal)).IsTrue();
        AssertThat(changedShape.Message.Contains("measures 3 ropes and 4 particles", StringComparison.Ordinal)).IsTrue();
        AssertThat(duplicateCase.Message.Contains("repeats case 1", StringComparison.Ordinal)).IsTrue();
        AssertThat(emptyRun.Message.Contains("has no cases", StringComparison.Ordinal)).IsTrue();
    }

    [TestCase]
    public void AChangeInsideTheThresholdIsNoDetectableChange()
    {
        var comparison = RopeBenchmarkComparison.Create(Runs(100.0, 100.0, 100.0), Runs(101.0, 101.0, 101.0), new(), new(), 3, 2.0);

        AssertThat(comparison.Cases[0].Step.ChangePercent).IsEqualApprox(1.0, 0.0001);
        AssertThat(comparison.Cases[0].Step.Verdict).IsEqual(RopeBenchmarkMetricVerdict.NoDetectableChange);
    }

    [TestCase]
    public void AChangeBeyondTheThresholdIsFasterOrSlower()
    {
        var slower = RopeBenchmarkComparison.Create(Runs(100.0, 100.0, 100.0), Runs(102.5, 102.5, 102.5), new(), new(), 3, 2.0);
        var faster = RopeBenchmarkComparison.Create(Runs(100.0, 100.0, 100.0), Runs(97.5, 97.5, 97.5), new(), new(), 3, 2.0);

        AssertThat(slower.Cases[0].Step.ChangePercent).IsEqualApprox(2.5, 0.0001);
        AssertThat(slower.Cases[0].Step.Verdict).IsEqual(RopeBenchmarkMetricVerdict.Slower);
        AssertThat(faster.Cases[0].Step.ChangePercent).IsEqualApprox(-2.5, 0.0001);
        AssertThat(faster.Cases[0].Step.Verdict).IsEqual(RopeBenchmarkMetricVerdict.Faster);
    }

    [TestCase]
    public void AChangeIsRoundedToTheReportedDecimalsBeforeTheThresholdVerdict()
    {
        var aboveRounded = RopeBenchmarkComparison.Create(Runs(100.0), Runs(102.0004), new(), new(), 1, 2.0004);
        var belowRounded = RopeBenchmarkComparison.Create(Runs(100.0), Runs(97.9996), new(), new(), 1, 2.0);
        var justSlower = RopeBenchmarkComparison.Create(Runs(100.0), Runs(102.0006), new(), new(), 1, 2.0);
        var justFaster = RopeBenchmarkComparison.Create(Runs(100.0), Runs(97.9994), new(), new(), 1, 2.0);

        AssertThat(aboveRounded.ThresholdPercent).IsEqual(2.0);
        AssertThat(aboveRounded.Cases[0].Step.ChangePercent).IsEqual(2.0);
        AssertThat(aboveRounded.Cases[0].Step.Verdict).IsEqual(RopeBenchmarkMetricVerdict.NoDetectableChange);
        AssertThat(belowRounded.Cases[0].Step.ChangePercent).IsEqual(-2.0);
        AssertThat(belowRounded.Cases[0].Step.Verdict).IsEqual(RopeBenchmarkMetricVerdict.NoDetectableChange);
        AssertThat(justSlower.Cases[0].Step.ChangePercent).IsEqual(2.001);
        AssertThat(justSlower.Cases[0].Step.Verdict).IsEqual(RopeBenchmarkMetricVerdict.Slower);
        AssertThat(justFaster.Cases[0].Step.ChangePercent).IsEqual(-2.001);
        AssertThat(justFaster.Cases[0].Step.Verdict).IsEqual(RopeBenchmarkMetricVerdict.Faster);
    }

    [TestCase]
    public void AVerdictThresholdUsesTheSameCanonicalRoundingAsTheOutputs()
    {
        // Both thresholds and both changes sit on rounding ties where Math.Round and F3 text disagree.
        var threshold = RopeBenchmarkComparison.Create(Runs(100.0), Runs(100.0126), new(), new(), 1, 0.0125);
        var change = RopeBenchmarkComparison.Create(Runs(7.0), Runs(7.864115), new(), new(), 1, 12.344);

        AssertThat(threshold.ThresholdPercent).IsEqual(RopeBenchmarkNumber.Round(0.0125));
        AssertThat(threshold.ThresholdPercent).IsEqual(0.013);
        AssertThat(threshold.Cases[0].Step.ChangePercent).IsEqual(0.013);
        AssertThat(threshold.Cases[0].Step.Verdict).IsEqual(RopeBenchmarkMetricVerdict.NoDetectableChange);

        AssertThat(change.ThresholdPercent).IsEqual(12.344);
        AssertThat(change.Cases[0].Step.ChangePercent).IsEqual(12.345);
        AssertThat(change.Cases[0].Step.Verdict).IsEqual(RopeBenchmarkMetricVerdict.Slower);
    }

    [TestCase]
    public void ANegativeZeroChangeIsWrittenWithoutASign()
    {
        var comparison = RopeBenchmarkComparison.Create(Runs(100.0), Runs(99.9999), new(), new(), 1, 2.0);
        var step = comparison.Cases[0].Step;

        AssertThat(step.ChangePercent).IsEqual(0.0);
        AssertThat(double.IsNegative(step.ChangePercent)).IsFalse();
        AssertThat(step.Verdict).IsEqual(RopeBenchmarkMetricVerdict.NoDetectableChange);

        var row = RopeBenchmarkResultsText.ComposeComparison(comparison)
            .Single(line => line.Plain.Contains("Step (us)", StringComparison.Ordinal)).Plain;

        AssertThat(row).Contains("0.000%");
        AssertThat(row.Contains("-0.000%", StringComparison.Ordinal)).IsFalse();

        var json = JsonNode.Parse(RopeBenchmarkJson.DescribeComparison(comparison, CreateRun()));

        AssertThat(json["cases"][0]["step"]["change_percent"].GetValue<double>()).IsEqual(0.0);
    }

    [TestCase]
    public void AnUnusableBaselineIsUnavailableAndKeepsBothAverages()
    {
        var comparison = RopeBenchmarkComparison.Create(Runs(0.0, 0.0, 0.0), Runs(90.0, 90.0, 90.0), new(), new(), 3, 2.0);
        var step = comparison.Cases[0].Step;

        AssertThat(step.Verdict).IsEqual(RopeBenchmarkMetricVerdict.Unavailable);
        AssertThat(step.ChangePercent).IsEqual(0.0);
        AssertThat(step.BaselineAverage).IsEqual(0.0);
        AssertThat(step.CandidateAverage).IsEqual(90.0);
    }

    [TestCase]
    public void ANegativeRunIsUnavailableAndKeepsBothAverages()
    {
        var comparison = RopeBenchmarkComparison.Create(Runs(4.0, 8.0), Runs(10.0, -2.0), new(), new(), 2, 2.0);
        var step = comparison.Cases[0].Step;

        AssertThat(step.Verdict).IsEqual(RopeBenchmarkMetricVerdict.Unavailable);
        AssertThat(step.ChangePercent).IsEqual(0.0);
        AssertThat(step.BaselineAverage).IsEqual(6.0);
        AssertThat(step.CandidateAverage).IsEqual(4.0);
    }

    [TestCase]
    public void ANonFiniteRunIsUnavailableAndKeepsFiniteAverages()
    {
        var comparison = RopeBenchmarkComparison.Create(Runs(100.0, double.NaN), Runs(90.0, 80.0), new(), new(), 2, 2.0);
        var step = comparison.Cases[0].Step;

        AssertThat(step.Verdict).IsEqual(RopeBenchmarkMetricVerdict.Unavailable);
        AssertThat(step.ChangePercent).IsEqual(0.0);
        AssertThat(step.BaselineAverage).IsEqual(100.0);
        AssertThat(step.CandidateAverage).IsEqual(85.0);
    }

    [TestCase]
    public void EveryVerdictHasItsLowercaseWireName()
    {
        AssertThat(RopeBenchmarkMetricComparison.WireName(RopeBenchmarkMetricVerdict.Faster)).IsEqual("faster");
        AssertThat(RopeBenchmarkMetricComparison.WireName(RopeBenchmarkMetricVerdict.Slower)).IsEqual("slower");
        AssertThat(RopeBenchmarkMetricComparison.WireName(RopeBenchmarkMetricVerdict.NoDetectableChange)).IsEqual("no detectable change");
        AssertThat(RopeBenchmarkMetricComparison.WireName(RopeBenchmarkMetricVerdict.Unavailable)).IsEqual("unavailable");
    }

    [TestCase]
    public void TheComparisonDocumentCarriesBothRigsEveryRunAndTheVerdicts()
    {
        var comparison = RopeBenchmarkComparison.Create(
            Runs(100.0, 100.0, 100.0),
            Runs(90.0, 90.0, 90.0),
            new RopeBenchmarkRigSnapshot { FieldWidth = 20.0f },
            new RopeBenchmarkRigSnapshot { FieldWidth = 22.0f },
            3,
            2.0);
        var json = JsonNode.Parse(RopeBenchmarkJson.DescribeComparison(comparison, CreateRun()));

        AssertThat(json["schema"].GetValue<int>()).IsEqual(2);
        AssertThat(json["run"]["output"].GetValue<string>()).IsEqual("Compare");
        AssertThat(json["run"]["commit"].GetValue<string>()).IsEqual("0123456789abcdef");
        AssertThat(json["comparison"]["runs_per_arm"].GetValue<int>()).IsEqual(3);
        AssertThat(json["comparison"]["windows_per_case"].GetValue<int>()).IsEqual(3);
        AssertThat(json["comparison"]["threshold_percent"].GetValue<double>()).IsEqual(2.0);
        AssertThat(json["configurations"]["baseline"]["rig"]["width"].GetValue<double>()).IsEqual(20.0);
        AssertThat(json["configurations"]["candidate"]["rig"]["width"].GetValue<double>()).IsEqual(22.0);
        AssertThat(json["runs"].AsArray().Count).IsEqual(6);

        for (var i = 0; i < 6; i++)
        {
            AssertThat(json["runs"][i]["arm"].GetValue<string>()).IsEqual(i < 3 ? "baseline" : "candidate");
            AssertThat(json["runs"][i]["run"].GetValue<int>()).IsEqual((i % 3) + 1);
        }

        AssertThat(json["cases"][0]["step"]["baseline_average_us"].GetValue<double>()).IsEqual(100.0);
        AssertThat(json["cases"][0]["step"]["candidate_average_us"].GetValue<double>()).IsEqual(90.0);
        AssertThat(json["cases"][0]["step"]["change_percent"].GetValue<double>()).IsEqual(-10.0);
        AssertThat(json["cases"][0]["step"]["verdict"].GetValue<string>()).IsEqual(
            RopeBenchmarkMetricComparison.WireName(RopeBenchmarkMetricVerdict.Faster)
        );
    }

    #region Utility

    private static List<RopeBenchmarkComparisonRun> Runs(params double[] steps)
    {
        var runs = new List<RopeBenchmarkComparisonRun>(steps.Length);

        foreach (var step in steps)
        {
            runs.Add(Run(step));
        }

        return runs;
    }

    private static RopeBenchmarkComparisonRun Run(double step)
    {
        return RunWith(CreateCase(step));
    }

    private static RopeBenchmarkComparisonRun RunWith(params RopeBenchmarkCaseSummary[] cases)
    {
        return new RopeBenchmarkComparisonRun { Cases = cases };
    }

    private static void CompareOneRun(RopeBenchmarkComparisonRun baseline, RopeBenchmarkComparisonRun candidate)
    {
        RopeBenchmarkComparison.Create([baseline], [candidate], new(), new(), 1, 2.0);
    }

    private static RopeBenchmarkCaseSummary CreateCase(double step, int caseNumber = 1, int ropes = 2, int particles = 4)
    {
        return new RopeBenchmarkCaseSummary
        {
            CaseNumber = caseNumber,
            Ropes = ropes,
            Particles = particles,
            Reports = 1,
            Frames = 10,
            Ticks = 10,
            Seconds = 0.5,
            Steps = 100,
            Step = new RopeBenchmarkCaseMetric { Median = step, Min = step, Max = step, P95 = step, P99 = step },
            Field = new RopeBenchmarkCaseMetric { Median = 1.0, Min = 1.0, Max = 1.0 },
            Tick = new RopeBenchmarkCaseMetric { Median = 1.0, Min = 1.0, Max = 1.0, P95 = 1.0, P99 = 1.0 },
            TotalCases = 1,
            ReportsPerCase = 1,
            RopeCounts = [2],
            ParticleCounts = [4]
        };
    }

    private static RopeBenchmarkRunInfo CreateRun()
    {
        return new RopeBenchmarkRunInfo
        {
            AddonVersion = "1.2.3",
            Commit = "0123456789abcdef",
            TimestampUtc = "2026-01-01T00:00:00.0000000Z",
            Output = "Compare",
            IsHeadless = true,
            IsProfiling = false,
            SampleFrames = 10,
            WarmupWindows = 0,
            Repeats = 1,
            TargetTickMilliseconds = 16.667,
            PhysicsTicksPerSecond = 60,
            Vsync = "headless",
            FramePacing = "Project",
            MaxFps = 0,
            Renderer = "forward_plus",
            Gpu = "unavailable",
            WindowWidth = 1152,
            WindowHeight = 648
        };
    }

    #endregion
}
