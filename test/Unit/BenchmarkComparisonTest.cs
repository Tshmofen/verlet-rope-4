using GdUnit4;
using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using VerletRope4.Benchmark.Measurement.Cases;
using VerletRope4.Benchmark.Measurement.Comparisons;
using VerletRope4.Benchmark.Measurement.Rig;
using VerletRope4.Benchmark.Report.Json;
using VerletRope4.Benchmark.Report.Output;
using VerletRope4.Tests.Unit.Harness;
using static GdUnit4.Assertions;

namespace VerletRope4.Tests.Unit;

/// <summary> The verdict of averaged runs per arm and the comparison document it is written to. </summary>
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
        AssertThat(step.Verdict).IsEqual(RopeBenchmarkMetricComparison.Faster);
        AssertThat(comparison.Cases[0].Field.Verdict).IsEqual(RopeBenchmarkMetricComparison.NoDetectableChange);
        AssertThat(comparison.Cases[0].Tick.Verdict).IsEqual(RopeBenchmarkMetricComparison.NoDetectableChange);
    }

    [TestCase]
    public void AComparisonNeedsTheSamePositiveNumberOfRunsPerArm()
    {
        var baseline = Runs(100.0, 100.0, 100.0);
        var fewerCandidates = Runs(90.0, 90.0);
        var fewerBaseline = Runs(100.0, 100.0);
        var moreCandidates = Runs(90.0, 90.0, 90.0, 90.0);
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
    public void AChangeInsideTheThresholdIsNoDetectableChange()
    {
        var comparison = RopeBenchmarkComparison.Create(Runs(100.0, 100.0, 100.0), Runs(101.0, 101.0, 101.0), new(), new(), 3, 2.0);

        AssertThat(comparison.Cases[0].Step.ChangePercent).IsEqualApprox(1.0, 0.0001);
        AssertThat(comparison.Cases[0].Step.Verdict).IsEqual(RopeBenchmarkMetricComparison.NoDetectableChange);
    }

    [TestCase]
    public void AChangeBeyondTheThresholdIsFasterOrSlower()
    {
        var slower = RopeBenchmarkComparison.Create(Runs(100.0, 100.0, 100.0), Runs(102.5, 102.5, 102.5), new(), new(), 3, 2.0);
        var faster = RopeBenchmarkComparison.Create(Runs(100.0, 100.0, 100.0), Runs(97.5, 97.5, 97.5), new(), new(), 3, 2.0);

        AssertThat(slower.Cases[0].Step.ChangePercent).IsEqualApprox(2.5, 0.0001);
        AssertThat(slower.Cases[0].Step.Verdict).IsEqual(RopeBenchmarkMetricComparison.Slower);
        AssertThat(faster.Cases[0].Step.ChangePercent).IsEqualApprox(-2.5, 0.0001);
        AssertThat(faster.Cases[0].Step.Verdict).IsEqual(RopeBenchmarkMetricComparison.Faster);
    }

    [TestCase]
    public void AnUnusableBaselineMakesTheMetricUnavailable()
    {
        var comparison = RopeBenchmarkComparison.Create(Runs(0.0, 0.0, 0.0), Runs(90.0, 90.0, 90.0), new(), new(), 3, 2.0);

        AssertThat(comparison.Cases[0].Step.Verdict).IsEqual(RopeBenchmarkMetricComparison.Unavailable);
        AssertThat(comparison.Cases[0].Step.ChangePercent).IsEqual(0.0);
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
        AssertThat(json["comparison"]["rounds"]).IsNull();
        AssertThat(json["comparison"]["pair_count"]).IsNull();
        AssertThat(json["comparison"]["required_agreement"]).IsNull();
        AssertThat(json["configurations"]["baseline"]["rig"]["width"].GetValue<double>()).IsEqual(20.0);
        AssertThat(json["configurations"]["candidate"]["rig"]["width"].GetValue<double>()).IsEqual(22.0);
        AssertThat(json["runs"].AsArray().Count).IsEqual(6);

        for (var i = 0; i < 6; i++)
        {
            AssertThat(json["runs"][i]["arm"].GetValue<string>()).IsEqual(i < 3 ? "baseline" : "candidate");
            AssertThat(json["runs"][i]["run"].GetValue<int>()).IsEqual((i % 3) + 1);
            AssertThat(json["runs"][i]["round"]).IsNull();
            AssertThat(json["runs"][i]["pair"]).IsNull();
        }

        AssertThat(json["cases"][0]["step"]["baseline_average_us"].GetValue<double>()).IsEqual(100.0);
        AssertThat(json["cases"][0]["step"]["candidate_average_us"].GetValue<double>()).IsEqual(90.0);
        AssertThat(json["cases"][0]["step"]["change_percent"].GetValue<double>()).IsEqual(-10.0);
        AssertThat(json["cases"][0]["step"]["verdict"].GetValue<string>()).IsEqual(RopeBenchmarkMetricComparison.Faster);
        AssertThat(json["cases"][0]["step"]["agreement"]).IsNull();
        AssertThat(json["cases"][0]["step"]["round_changes_percent"]).IsNull();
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
        return new RopeBenchmarkComparisonRun { Cases = [CreateCase(step)] };
    }

    private static RopeBenchmarkCaseSummary CreateCase(double step)
    {
        return new RopeBenchmarkCaseSummary
        {
            CaseNumber = 1,
            Ropes = 2,
            Particles = 4,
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
