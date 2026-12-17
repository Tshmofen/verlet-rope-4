using GdUnit4;
using System;
using System.Collections.Generic;
using System.Linq;
using VerletRope4.Benchmark.Measurement.Sampling;
using VerletRope4.Benchmark.Measurement.Statistics;
using VerletRope4.Benchmark.Nodes;
using VerletRope4.Benchmark.Report.Styling;
using VerletRope4.Benchmark.Report.Text;
using VerletRope4.Profiling;
using static GdUnit4.Assertions;

namespace VerletRope4.Tests.Unit;

/// <summary> The arithmetic one sampled window becomes a report with and the report rows that describe the rig.</summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class BenchmarkReportTest
{
    [TestCase]
    public void AWindowReportDerivesItsCostsFromTheProfileAndSampler()
    {
        var profile = Profile(
            steps: 10,
            total: 100.0,
            constraints: 30.0,
            forces: 10.0,
            verlet: 10.0,
            draw: 20.0,
            outsideDraw: 500.0,
            outsideDraws: 2,
            stepSamples: [90.0, 110.0],
            tickSamples: [1000.0, 2000.0]);

        var report = RopeBenchmarkReportBuilder.Create(
            profile,
            [10.0, 20.0, 30.0],
            ticks: 5,
            allocatedBytes: 4096,
            ropes: 4,
            particles: 7,
            tickMilliseconds: 10.0,
            isProfiling: true,
            previousWindows: [(50.0, 0.05)],
            repeats: 2);

        AssertThat(report.Frames).IsEqual(3);
        AssertThat(report.Ticks).IsEqual(5);
        AssertThat(report.Seconds).IsEqualApprox(0.06, 0.000001);
        AssertThat(report.Frame.Mean).IsEqualApprox(20.0, 0.0001);
        AssertThat(report.AllocatedBytesPerFrame).IsEqualApprox(4096.0 / 3.0, 0.0001);
        AssertThat(report.AllocatedBytesPerTick).IsEqualApprox(819.2, 0.0001);
        AssertThat(report.Steps).IsEqual(10L);
        AssertThat(report.Step.Mean).IsEqualApprox(100.0, 0.0001);
        AssertThat(report.Step.Samples).IsEqual(2);
        AssertThat(report.SimulationMicroseconds).IsEqualApprox(50.0, 0.0001);
        AssertThat(report.RebuildMicroseconds).IsEqualApprox(20.0, 0.0001);
        AssertThat(report.OtherMicroseconds).IsEqualApprox(30.0, 0.0001);
        AssertThat(report.OffStepMicroseconds).IsEqualApprox(500.0, 0.0001);
        AssertThat(report.OffStepDraws).IsEqual(2L);
        AssertThat(report.SimulationMillisecondsPerTick).IsEqualApprox(0.1, 0.0001);
        AssertThat(report.RebuildMillisecondsPerTick).IsEqualApprox(0.04, 0.0001);
        AssertThat(report.OffStepMillisecondsPerTick).IsEqualApprox(0.1, 0.0001);
        AssertThat(report.FieldMillisecondsPerTick).IsEqualApprox(0.3, 0.0001);
        AssertThat(report.LimitRopes).IsEqualApprox(4.0 * 10.0 / 0.3, 0.0001);
        AssertThat(report.Ropes).IsEqual(4);
        AssertThat(report.Particles).IsEqual(7);
        AssertThat(report.Tick.Samples).IsEqual(2);
        AssertThat(report.Tick.Mean).IsEqualApprox(1.6, 0.0001);
        AssertThat(report.Tick.P50).IsEqualApprox(1.6, 0.0001);
        AssertThat(report.Tick.P95).IsEqualApprox(2.1, 0.0001);
        AssertThat(report.Tick.P99).IsEqualApprox(2.1, 0.0001);
        AssertThat(report.PhaseMicroseconds[RopePhase.Stiff]).IsEqualApprox(7.0, 0.0001);
        AssertThat(report.RepeatWindows).IsEqual(2);
        AssertThat(report.RepeatStepMedianMicroseconds).IsEqualApprox(75.0, 0.0001);
        AssertThat(report.RepeatStepMinMicroseconds).IsEqualApprox(50.0, 0.0001);
        AssertThat(report.RepeatStepMaxMicroseconds).IsEqualApprox(100.0, 0.0001);
        AssertThat(report.RepeatFieldMedianMilliseconds).IsEqualApprox(0.175, 0.0001);
    }

    [TestCase]
    public void AWindowWithoutStepsKeepsItsEarlierRepeatWindows()
    {
        var profile = Profile(
            steps: 0,
            total: 0.0,
            constraints: 0.0,
            forces: 0.0,
            verlet: 0.0,
            draw: 0.0,
            outsideDraw: 250.0,
            outsideDraws: 1,
            stepSamples: [],
            tickSamples: [1000.0, 3000.0]);

        var report = RopeBenchmarkReportBuilder.Create(
            profile,
            [10.0],
            ticks: 2,
            allocatedBytes: 0,
            ropes: 3,
            particles: 5,
            tickMilliseconds: 10.0,
            isProfiling: true,
            previousWindows: [(50.0, 0.05)],
            repeats: 2);

        AssertThat(report.Steps).IsEqual(0L);
        AssertThat(report.OffStepMillisecondsPerTick).IsEqualApprox(0.125, 0.0001);
        AssertThat(report.FieldMillisecondsPerTick).IsEqualApprox(0.125, 0.0001);
        AssertThat(report.Tick.Mean).IsEqualApprox(2.125, 0.0001);
        AssertThat(report.LimitRopes).IsEqualApprox(3.0 * 10.0 / 0.125, 0.0001);
        AssertThat(report.RepeatWindows).IsEqual(1);
        AssertThat(report.RepeatStepMedianMicroseconds).IsEqualApprox(50.0, 0.0001);
        AssertThat(report.RepeatFieldMedianMilliseconds).IsEqualApprox(0.05, 0.0001);
    }

    [TestCase]
    public void TheTuningRowNamesTheMaxHitsCap()
    {
        var rig = AutoFree(new RopeBenchmarkRig());
        rig.Stiffness = 0.75f;
        rig.StiffnessIterations = 3;
        rig.DampingFactor = 1.5f;
        rig.MaxDynamicCollisions = 6;
        rig.SelfCollisionRadius = 0.25f;
        var lines = RopeBenchmarkReportText.Compose(new RopeBenchmarkReport(), rig, 16.0, false, false);
        var tuning = lines.Single(line => line.Plain.StartsWith("Tuning", System.StringComparison.Ordinal)).Plain;

        AssertThat(tuning).IsEqual("Tuning   Stiffness 0.75 x3 | Damping 1.5 | Max hits 6 | Radius 0.25");
    }

    [TestCase]
    public void ThePhaseTreeListsTheCostliestRowsFirst()
    {
        var rig = AutoFree(new RopeBenchmarkRig());
        var report = new RopeBenchmarkReport
        {
            Steps = 10,
            Step = new RopeBenchmarkSpread { Mean = 100.0, Samples = 2 },
            SimulationMicroseconds = 65.0,
            RebuildMicroseconds = 10.0,
            OtherMicroseconds = 30.0,
            PhaseMicroseconds = new Dictionary<RopePhase, double>
            {
                [RopePhase.Draw] = 10.0,
                [RopePhase.Constraints] = 40.0,
                [RopePhase.Forces] = 20.0,
                [RopePhase.Verlet] = 5.0,
                [RopePhase.Collision] = 15.0,
                [RopePhase.Stiff] = 14.0,
                [RopePhase.DynamicTracking] = 20.0,
                [RopePhase.SelfCollision] = 18.0
            }
        };
        var lines = RopeBenchmarkReportText.Compose(report, rig, 16.0, true, true);
        var constraints = TreeLine(lines, "  Constraints");
        var other = TreeLine(lines, "  Other");
        var forces = TreeLine(lines, "  Forces");
        var rebuild = TreeLine(lines, "  Mesh rebuild");
        var verlet = TreeLine(lines, "  Verlet");
        var collision = TreeLine(lines, "    Collision");
        var stiffness = TreeLine(lines, "    Stiffness");
        var tracking = TreeLine(lines, "    Tracking");
        var selfCollision = TreeLine(lines, "    Self-collision");
        var remainder = TreeLine(lines, "    Remainder");

        AssertThat(constraints >= 0 && constraints < other && other < forces && forces < rebuild && rebuild < verlet).IsTrue();
        AssertThat(collision >= 0 && collision < stiffness && stiffness < tracking && tracking < selfCollision && selfCollision < remainder).IsTrue();
    }

    [TestCase]
    public void TheRopesRowMarksItsCounts()
    {
        var rig = AutoFree(new RopeBenchmarkRig());
        rig.FieldWidth = 20.0f;
        rig.FieldDepth = 30.0f;
        rig.FieldPadding = 2.0f;
        rig.AnchorHeight = 3.0f;
        rig.AnchorGap = 0.6f;
        rig.DynamicBodyCount = 2;
        var report = new RopeBenchmarkReport { Ropes = 4, Particles = 7 };
        var lines = RopeBenchmarkReportText.Compose(report, rig, 16.0, false, false);
        var row = lines.Single(line => line.Plain.StartsWith("Ropes", StringComparison.Ordinal));

        AssertThat(row.Plain).IsEqual("Ropes    4 x 7 particles | field 20x30 pad 2 | anchor 3 gap 0.6 | 2 dynamic bodies");
        AssertThat(row.Rich.Contains($"[color={RopeBenchmarkTheme.CountColor}]{report.Ropes}[/color] x [color={RopeBenchmarkTheme.CountColor}]{report.Particles}[/color] particles")).IsTrue();
        AssertThat(row.Rich.Contains($"[color={RopeBenchmarkTheme.CountColor}]{rig.DynamicBodyCount}[/color] dynamic bodies")).IsTrue();
    }

    [TestCase]
    public void TheHudPrintsItsReportsByDefault()
    {
        var hud = AutoFree(new RopeBenchmarkHud());

        AssertThat(hud.IsPrinting).IsTrue();
    }

    #region Utility

    /// <summary> One profiler snapshot with distinct values for every cost the report derives from it.</summary>
    private static RopeProfile Profile(
        long steps,
        double total,
        double constraints,
        double forces,
        double verlet,
        double draw,
        double outsideDraw,
        long outsideDraws,
        double[] stepSamples,
        double[] tickSamples)
    {
        var means = RopeBenchmarkPhaseInfo.All.ToDictionary(phase => phase, _ => 0.0);
        means[RopePhase.Total] = total;
        means[RopePhase.Constraints] = constraints;
        means[RopePhase.Forces] = forces;
        means[RopePhase.Verlet] = verlet;
        means[RopePhase.Draw] = draw;
        means[RopePhase.Stiff] = 7.0;

        return new RopeProfile(
            steps,
            means,
            stepSamples,
            tickSamples,
            tickSamples.Length,
            new Dictionary<RopePhase, double> { [RopePhase.DrawOutsideStep] = outsideDraw },
            new Dictionary<RopePhase, long> { [RopePhase.DrawOutsideStep] = outsideDraws });
    }

    private static int TreeLine(List<(string Plain, string Rich)> lines, string name)
    {
        return lines.FindIndex(line => line.Plain.StartsWith(name, StringComparison.Ordinal));
    }

    #endregion
}
