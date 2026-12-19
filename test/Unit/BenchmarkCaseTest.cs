using GdUnit4;
using VerletRope4.Benchmark.Measurement.Cases;
using VerletRope4.Tests.Unit.Harness;
using static GdUnit4.Assertions;

namespace VerletRope4.Tests.Unit;

/// <summary> How the reports of one sweep case are folded into the numbers its row and object carry. </summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class BenchmarkCaseTest
{
    [TestCase]
    public void AFoldedCaseSumsWhatItsReportsCounted()
    {
        var summary = FoldCase();

        AssertThat(summary.Reports).IsEqual(2);
        AssertThat(summary.Frames).IsEqual(30);
        AssertThat(summary.Ticks).IsEqual(24);
        AssertThat(summary.Steps).IsEqual(240L);
        AssertThat(summary.Seconds).IsEqualApprox(1.2, 0.000001);
    }

    [TestCase]
    public void AFoldedCaseTakesTheMedianAndExtentsOfItsWindowMeans()
    {
        var summary = RopeBenchmarkCaseSummary.Create(
            [
                BenchmarkFixtures.CreateReport(
                    frames: 10,
                    ticks: 8,
                    steps: 80,
                    seconds: 0.5,
                    fieldMilliseconds: 1.0,
                    stepMean: 10.0,
                    stepP95: 11.0,
                    stepP99: 12.0,
                    tickMean: 2.0,
                    tickP95: 3.0,
                    tickP99: 4.0),
                BenchmarkFixtures.CreateReport(
                    frames: 20,
                    ticks: 16,
                    steps: 160,
                    seconds: 0.7,
                    fieldMilliseconds: 10.0,
                    stepMean: 100.0,
                    stepP95: 101.0,
                    stepP99: 102.0,
                    tickMean: 20.0,
                    tickP95: 30.0,
                    tickP99: 40.0),
                BenchmarkFixtures.CreateReport(
                    frames: 30,
                    ticks: 24,
                    steps: 240,
                    seconds: 1.2,
                    fieldMilliseconds: 100.0,
                    stepMean: 1000.0,
                    stepP95: 1001.0,
                    stepP99: 1002.0,
                    tickMean: 200.0,
                    tickP95: 300.0,
                    tickP99: 400.0)
            ],
            ropes: 2,
            particles: 4,
            caseNumber: 1,
            totalCases: 2,
            ropeCounts: [2],
            particleCounts: [4],
            reportsPerCase: 3);

        AssertThat(summary.Reports).IsEqual(3);
        AssertThat(summary.Frames).IsEqual(60);
        AssertThat(summary.Ticks).IsEqual(48);
        AssertThat(summary.Steps).IsEqual(480L);
        AssertThat(summary.Seconds).IsEqualApprox(2.4, 0.000001);

        AssertThat(summary.Step.Median).IsEqualApprox(100.0, 0.0001);
        AssertThat(summary.Step.Min).IsEqualApprox(10.0, 0.0001);
        AssertThat(summary.Step.Max).IsEqualApprox(1000.0, 0.0001);
        AssertThat(summary.Step.P95).IsEqualApprox(101.0, 0.0001);
        AssertThat(summary.Step.P99).IsEqualApprox(102.0, 0.0001);

        AssertThat(summary.Field.Median).IsEqualApprox(10.0, 0.0001);
        AssertThat(summary.Field.Min).IsEqualApprox(1.0, 0.0001);
        AssertThat(summary.Field.Max).IsEqualApprox(100.0, 0.0001);
        AssertThat(summary.Field.P95).IsEqual(0.0);
        AssertThat(summary.Field.P99).IsEqual(0.0);

        AssertThat(summary.Tick.Median).IsEqualApprox(20.0, 0.0001);
        AssertThat(summary.Tick.Min).IsEqualApprox(2.0, 0.0001);
        AssertThat(summary.Tick.Max).IsEqualApprox(200.0, 0.0001);
        AssertThat(summary.Tick.P95).IsEqualApprox(30.0, 0.0001);
        AssertThat(summary.Tick.P99).IsEqualApprox(40.0, 0.0001);
    }

    [TestCase]
    public void AFoldedCaseCopiesItsCountsAndClampsTheReportsPerCase()
    {
        var ropes = new[] { 2 };
        var particles = new[] { 4 };
        var summary = RopeBenchmarkCaseSummary.Create(
            [
                BenchmarkFixtures.CreateReport(
                    frames: 10,
                    ticks: 8,
                    steps: 80,
                    seconds: 0.5,
                    fieldMilliseconds: 0.4,
                    stepMean: 100.0,
                    stepP95: 150.0,
                    stepP99: 180.0,
                    tickMean: 1.0,
                    tickP95: 1.5,
                    tickP99: 1.8)
            ],
            ropes: 2,
            particles: 4,
            caseNumber: 1,
            totalCases: 2,
            ropeCounts: ropes,
            particleCounts: particles,
            reportsPerCase: 0);
        ropes[0] = 99;
        particles[0] = 99;

        AssertThat(summary.Ropes).IsEqual(2);
        AssertThat(summary.Particles).IsEqual(4);
        AssertThat(summary.Reports).IsEqual(1);
        AssertThat(summary.ReportsPerCase).IsEqual(1);
        AssertThat(summary.RopeCounts.Length).IsEqual(1);
        AssertThat(summary.RopeCounts[0]).IsEqual(2);
        AssertThat(summary.ParticleCounts.Length).IsEqual(1);
        AssertThat(summary.ParticleCounts[0]).IsEqual(4);
    }

    #region Utility

    /// <summary> Two windows of one case, whose sums every folded total can be read off. </summary>
    private static RopeBenchmarkCaseSummary FoldCase()
    {
        return RopeBenchmarkCaseSummary.Create(
            [
                BenchmarkFixtures.CreateReport(
                    frames: 10,
                    ticks: 8,
                    steps: 80,
                    seconds: 0.5,
                    fieldMilliseconds: 0.4,
                    stepMean: 100.0,
                    stepP95: 150.0,
                    stepP99: 180.0,
                    tickMean: 1.0,
                    tickP95: 1.5,
                    tickP99: 1.8),
                BenchmarkFixtures.CreateReport(
                    frames: 20,
                    ticks: 16,
                    steps: 160,
                    seconds: 0.7,
                    fieldMilliseconds: 0.6,
                    stepMean: 200.0,
                    stepP95: 250.0,
                    stepP99: 280.0,
                    tickMean: 2.0,
                    tickP95: 2.5,
                    tickP99: 2.8)
            ],
            ropes: 2,
            particles: 4,
            caseNumber: 1,
            totalCases: 2,
            ropeCounts: [2],
            particleCounts: [4],
            reportsPerCase: 0);
    }

    #endregion
}
