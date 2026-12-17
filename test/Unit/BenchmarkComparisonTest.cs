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

/// <summary> The ABBA verdict of paired rig runs and the comparison document it is written to. </summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class BenchmarkComparisonTest
{
    [TestCase]
    public void TheScheduleRepeatsAbbaInEveryRound()
    {
        var arms = new[]
        {
            RopeBenchmarkArm.Baseline,
            RopeBenchmarkArm.Candidate,
            RopeBenchmarkArm.Candidate,
            RopeBenchmarkArm.Baseline
        };

        AssertThat(RopeBenchmarkSchedule.RunCount(2)).IsEqual(8);

        for (var run = 0; run < RopeBenchmarkSchedule.RunCount(2); run++)
        {
            var slot = RopeBenchmarkSchedule.At(run);
            var position = run % 4;

            AssertThat(slot.Round).IsEqual((run / 4) + 1);
            AssertThat(slot.Pair).IsEqual(position < 2 ? 1 : 2);
            AssertThat(slot.Arm).IsEqual(arms[position]);
        }
    }

    [TestCase]
    public void AComparisonRejectsARunSetThatBreaksTheAbbaOrder()
    {
        var runs = Runs(2, _ => 90.0);
        (runs[1], runs[2]) = (runs[2], runs[1]);

        var thrown = UnitHarness.CatchException(() => RopeBenchmarkComparison.Create(runs, new(), new(), 2, 2.0));

        AssertThat(thrown is ArgumentException).IsTrue();
        AssertThat(thrown.Message.Contains("ABBA", StringComparison.Ordinal)).IsTrue();
    }

    [TestCase]
    public void AComparisonRejectsMissingOrExtraRuns()
    {
        var missing = Runs(2, _ => 90.0);
        missing.RemoveAt(0);
        var extra = Runs(2, _ => 90.0);
        extra.Add(Run(3, 1, RopeBenchmarkArm.Baseline, 100.0));

        var missingThrown = UnitHarness.CatchException(() => RopeBenchmarkComparison.Create(missing, new(), new(), 2, 2.0));
        var extraThrown = UnitHarness.CatchException(() => RopeBenchmarkComparison.Create(extra, new(), new(), 2, 2.0));

        AssertThat(missingThrown is ArgumentException).IsTrue();
        AssertThat(extraThrown is ArgumentException).IsTrue();
    }

    [TestCase]
    public void AFasterCandidateIsDecidedWhenEveryRoundAgrees()
    {
        var comparison = RopeBenchmarkComparison.Create(Runs(2, _ => 90.0), new(), new(), 2, 2.0);
        var step = comparison.Cases[0].Step;

        AssertThat(comparison.RequiredAgreement).IsEqual(1);
        AssertThat(step.BaselineMedian).IsEqualApprox(100.0, 0.0001);
        AssertThat(step.CandidateMedian).IsEqualApprox(90.0, 0.0001);
        AssertThat(step.ChangePercent).IsEqualApprox(-10.0, 0.0001);
        AssertThat(step.Agreement).IsEqual(2);
        AssertThat(step.Verdict).IsEqual(RopeBenchmarkMetricComparison.Faster);
        AssertThat(comparison.Cases[0].Field.Verdict).IsEqual(RopeBenchmarkMetricComparison.NoDetectableChange);
        AssertThat(comparison.Cases[0].Tick.Verdict).IsEqual(RopeBenchmarkMetricComparison.NoDetectableChange);
    }

    [TestCase]
    public void AChangeInsideTheThresholdIsNoDetectableChange()
    {
        var comparison = RopeBenchmarkComparison.Create(Runs(2, _ => 101.0), new(), new(), 2, 2.0);

        AssertThat(comparison.Cases[0].Step.ChangePercent).IsEqualApprox(1.0, 0.0001);
        AssertThat(comparison.Cases[0].Step.Verdict).IsEqual(RopeBenchmarkMetricComparison.NoDetectableChange);
    }

    [TestCase]
    public void AChangeWhoseRoundsDisagreeIsNotSettled()
    {
        var comparison = RopeBenchmarkComparison.Create(Runs(5, round => round <= 3 ? 110.0 : 99.0), new(), new(), 5, 2.0);
        var step = comparison.Cases[0].Step;

        AssertThat(step.RoundChangesPercent.Length).IsEqual(5);
        AssertThat(step.ChangePercent).IsEqualApprox(10.0, 0.0001);
        AssertThat(step.Agreement).IsEqual(3);
        AssertThat(comparison.RequiredAgreement).IsEqual(4);
        AssertThat(step.Verdict).IsEqual(RopeBenchmarkMetricComparison.NotSettled);
    }

    [TestCase]
    public void AnUnusableBaselineMakesTheMetricUnavailable()
    {
        var runs = new List<RopeBenchmarkComparisonRun>
        {
            Run(1, 1, RopeBenchmarkArm.Baseline, 0.0),
            Run(1, 1, RopeBenchmarkArm.Candidate, 90.0),
            Run(1, 2, RopeBenchmarkArm.Candidate, 90.0),
            Run(1, 2, RopeBenchmarkArm.Baseline, 100.0),
            Run(2, 1, RopeBenchmarkArm.Baseline, 100.0),
            Run(2, 1, RopeBenchmarkArm.Candidate, 90.0),
            Run(2, 2, RopeBenchmarkArm.Candidate, 90.0),
            Run(2, 2, RopeBenchmarkArm.Baseline, 100.0)
        };

        var comparison = RopeBenchmarkComparison.Create(runs, new(), new(), 2, 2.0);

        AssertThat(comparison.Cases[0].Step.Verdict).IsEqual(RopeBenchmarkMetricComparison.Unavailable);
        AssertThat(comparison.Cases[0].Step.RoundChangesPercent.Length).IsEqual(0);
    }

    [TestCase]
    public void TheComparisonDocumentCarriesBothRigsEveryRunAndTheVerdicts()
    {
        var comparison = RopeBenchmarkComparison.Create(
            Runs(2, _ => 90.0),
            new RopeBenchmarkRigSnapshot { FieldWidth = 20.0f },
            new RopeBenchmarkRigSnapshot { FieldWidth = 22.0f },
            2,
            2.0);
        var json = JsonNode.Parse(RopeBenchmarkJson.DescribeComparison(comparison, CreateRun()));

        AssertThat(json["schema"].GetValue<int>()).IsEqual(1);
        AssertThat(json["run"]["output"].GetValue<string>()).IsEqual("Compare");
        AssertThat(json["run"]["commit"].GetValue<string>()).IsEqual("0123456789abcdef");
        AssertThat(json["comparison"]["rounds"].GetValue<int>()).IsEqual(2);
        AssertThat(json["comparison"]["pair_count"].GetValue<int>()).IsEqual(4);
        AssertThat(json["comparison"]["required_agreement"].GetValue<int>()).IsEqual(1);
        AssertThat(json["configurations"]["baseline"]["rig"]["width"].GetValue<double>()).IsEqual(20.0);
        AssertThat(json["configurations"]["candidate"]["rig"]["width"].GetValue<double>()).IsEqual(22.0);
        AssertThat(json["runs"].AsArray().Count).IsEqual(8);
        AssertThat(json["runs"][0]["arm"].GetValue<string>()).IsEqual("baseline");
        AssertThat(json["cases"][0]["step"]["verdict"].GetValue<string>()).IsEqual(RopeBenchmarkMetricComparison.Faster);
    }

    #region Utility

    /// <summary> Two pairs of a round for every round, with one case whose step cost <paramref name="baseline"/> or <paramref name="candidate"/>.</summary>
    private static List<RopeBenchmarkComparisonRun> Runs(int rounds, Func<int, double> candidate)
    {
        var runs = new List<RopeBenchmarkComparisonRun>();

        for (var round = 1; round <= rounds; round++)
        {
            runs.Add(Run(round, 1, RopeBenchmarkArm.Baseline, 100.0));
            runs.Add(Run(round, 1, RopeBenchmarkArm.Candidate, candidate(round)));
            runs.Add(Run(round, 2, RopeBenchmarkArm.Candidate, candidate(round)));
            runs.Add(Run(round, 2, RopeBenchmarkArm.Baseline, 100.0));
        }

        return runs;
    }

    private static RopeBenchmarkComparisonRun Run(int round, int pair, RopeBenchmarkArm arm, double step)
    {
        return new RopeBenchmarkComparisonRun
        {
            Round = round,
            Pair = pair,
            Arm = arm,
            Cases = [CreateCase(step)]
        };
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
