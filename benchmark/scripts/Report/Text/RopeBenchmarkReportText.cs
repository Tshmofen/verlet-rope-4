using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using VerletRope4.Benchmark.Measurement.Rig;
using VerletRope4.Benchmark.Measurement.Sampling;
using VerletRope4.Benchmark.Measurement.Statistics;
using VerletRope4.Benchmark.Nodes;
using VerletRope4.Benchmark.Report.Output;
using VerletRope4.Benchmark.Report.Styling;
using VerletRope4.Profiling;

namespace VerletRope4.Benchmark.Report.Text;

public static class RopeBenchmarkReportText
{
    private const double Kilobyte = 1024.0;
    private const int MinRepeatWindows = 2;
    private const int ShortCommitLength = 7;

    public static List<(string Plain, string Rich)> Compose(RopeBenchmarkReport report, RopeBenchmarkRig rig, double tickMilliseconds, bool hasSteps, bool isProfiling)
    {
        var lines = new List<(string Plain, string Rich)>();
        var hasCost = hasSteps || report.OffStepDraws > 0;

        AddEnvironment(lines);
        AddBlank(lines);
        RopeBenchmarkFormat.AddSpreadRow(
            lines,
            "Frame",
            report.Frame,
            "F2",
            "ms",
            $"{RopeBenchmarkFormat.Value(report.Frame.Mean > 0.0 ? 1000.0 / report.Frame.Mean : 0.0, "F0")} fps"
        );
        RopeBenchmarkFormat.AddRow(
            lines,
            "Alloc", $"{RopeBenchmarkFormat.Value(report.AllocatedBytesPerFrame / Kilobyte, "F1")} kB/frame | "
            + $"{RopeBenchmarkFormat.Value(report.AllocatedBytesPerTick / Kilobyte, "F1")} kB/tick", "Managed heap allocations only"
        );
        AddBlank(lines);

        if (rig == null)
        {
            RopeBenchmarkFormat.AddText(lines, "No rig connected, set `RigPath` to the node holding the ropes.");
        }
        else
        {
            var snapshot = RopeBenchmarkRigSnapshot.Capture(rig);
            RopeBenchmarkFormat.AddRow(lines, "Ropes", DescribeField(report, snapshot));
            RopeBenchmarkFormat.AddRow(lines, "Setup", DescribeSetup(snapshot));
            RopeBenchmarkFormat.AddRow(lines, "Tuning", DescribeTuning(snapshot));
            RopeBenchmarkFormat.AddRow(lines, "Build", DescribeBuild(snapshot));
        }

        AddBlank(lines);
        RopeBenchmarkFormat.AddRow(
            lines,
            "Field",
            hasCost
                ? $"{RopeBenchmarkFormat.Value(report.FieldMillisecondsPerTick, "F2")} ms of a {Milliseconds(tickMilliseconds)} ms tick ({RopeBenchmarkFormat.Share(report.FieldMillisecondsPerTick, tickMilliseconds)}) | "
                  + $"{RopeBenchmarkFormat.Count(report.Ticks)} ticks in {RopeBenchmarkFormat.Value(report.Seconds, "F2")} s ({RopeBenchmarkFormat.Count(report.Frames)} frames)"
                : $"Nothing measured in this window | {RopeBenchmarkFormat.Count(report.Ticks)} ticks in {RopeBenchmarkFormat.Value(report.Seconds, "F2")} s ({RopeBenchmarkFormat.Count(report.Frames)} frames)"
        );
        AddRopeStep(lines, report, rig, tickMilliseconds, hasSteps, isProfiling);

        return lines;
    }

    /// <summary> Placeholder lines shown while the first report is pending. </summary>
    public static List<(string Plain, string Rich)> ComposePlaceholder(long pendingFrames)
    {
        var lines = new List<(string Plain, string Rich)>();
        AddEnvironment(lines);
        AddBlank(lines);
        RopeBenchmarkFormat.AddRow(lines, "Status", $"Measuring, the first report lands after {pendingFrames.ToString(CultureInfo.InvariantCulture)} frames");
        return lines;
    }

    private static void AddEnvironment(List<(string Plain, string Rich)> lines)
    {
        var commit = RopeBenchmarkEnvironment.Commit;
        var shortCommit = commit.Length > ShortCommitLength ? commit[..ShortCommitLength] : commit;

        RopeBenchmarkFormat.AddText(lines, RopeBenchmarkFormat.Header(
            $"VerletRope {RopeBenchmarkEnvironment.AddonVersion} ({shortCommit}) benchmark | "
            + $"Godot {RopeBenchmarkEnvironment.Version} | {RopeBenchmarkEnvironment.Os}"
            + (RopeBenchmarkEnvironment.IsHeadless ? " | headless" : string.Empty)
        ));
        RopeBenchmarkFormat.AddText(lines, RopeBenchmarkFormat.Header($"{RopeBenchmarkEnvironment.Cpu} | {RopeBenchmarkEnvironment.Build}"));
    }

    private static void AddBlank(List<(string Plain, string Rich)> lines)
    {
        RopeBenchmarkFormat.AddText(lines, string.Empty);
    }

    private static string DescribeField(RopeBenchmarkReport report, RopeBenchmarkRigSnapshot rig)
    {
        return $"{RopeBenchmarkFormat.Count(report.Ropes)} x {RopeBenchmarkFormat.Count(report.Particles)} particles | field "
               + FormattableString.Invariant($"{rig.FieldWidth:0.##}x{rig.FieldDepth:0.##} pad {rig.FieldPadding:0.##} | anchor {rig.AnchorHeight:0.##} gap {rig.AnchorGap:0.##} | ")
               + $"{RopeBenchmarkFormat.Count(rig.DynamicBodies)} dynamic bodies";
    }

    private static string DescribeSetup(RopeBenchmarkRigSnapshot rig)
    {
        var subdivision = rig.SubdivisionLodDistance.ToString("0.##", CultureInfo.InvariantCulture);
        return $"{RopeBenchmarkFormat.Choice(rig.Mesh.ToString())} mesh | {RopeBenchmarkFormat.Choice(rig.Render.ToString())} | "
               + $"{RopeBenchmarkFormat.Choice($"{rig.Collision}/{rig.CollisionType}")} | "
               + $"self {(rig.IsSelfColliding ? "on" : "off")} | subdivision {subdivision} | "
               + $"texture {(rig.UseRopeTexture ? "on" : "off")}";
    }

    private static string DescribeTuning(RopeBenchmarkRigSnapshot rig)
    {
        return FormattableString.Invariant(
            $"Stiffness {rig.Stiffness:0.00} x{rig.StiffnessIterations} | Damping {rig.DampingFactor:0.0#} | Max hits {rig.MaxDynamicCollisions} | Radius {rig.SelfCollisionRadius:0.##}"
        );
    }

    private static string DescribeBuild(RopeBenchmarkRigSnapshot rig)
    {
        return FormattableString.Invariant($"length {rig.Length:0.0#} | box {rig.BoxSize:0.0#} | preprocess {rig.Preprocess}");
    }

    private static void AddRopeStep(List<(string Plain, string Rich)> lines, RopeBenchmarkReport report, RopeBenchmarkRig rig, double tickMilliseconds, bool hasSteps, bool isProfiling)
    {
        if (!isProfiling)
        {
            RopeBenchmarkFormat.AddRow(lines, "Step", "Profiling is off, set `IsProfiling` on this node to measure a rope step");
            return;
        }

        if (!hasSteps && report.OffStepDraws == 0)
        {
            RopeBenchmarkFormat.AddRow(lines, "Step", "No rope step ran in this window");
            return;
        }

        var total = report.Step.Mean;
        var simulation = report.SimulationMicroseconds;
        var meshRebuild = report.RebuildMicroseconds;
        var other = report.OtherMicroseconds;

        if (hasSteps)
        {
            RopeBenchmarkFormat.AddSpreadRow(
                lines,
                "Tick",
                report.Tick,
                "F2",
                "ms",
                $"{RopeBenchmarkFormat.Count(report.Tick.Samples)} ticks"
            );

            if (report.Tick.Samples < report.Ticks)
            {
                var tickNote = "Ticks without a rope step are not sampled";

                if (report.Tick.Samples == RopeProfiler.TickCapacity)
                {
                    var capacity = RopeProfiler.TickCapacity.ToString(CultureInfo.InvariantCulture);
                    tickNote = $"The profiler keeps at most {capacity} tick samples; ticks without a rope step are not sampled";
                }

                RopeBenchmarkFormat.AddText(lines, string.Empty, tickNote);
            }

            RopeBenchmarkFormat.AddSpreadRow(
                lines,
                "Step",
                report.Step,
                "F1",
                "us",
                $"{RopeBenchmarkFormat.Count(report.Steps)} steps"
            );

            if (report.Step.Samples < report.Steps)
            {
                RopeBenchmarkFormat.AddText(
                    lines,
                    string.Empty,
                    $"The p50, p95 and p99 cover the last {report.Step.Samples.ToString(CultureInfo.InvariantCulture)} steps"
                );
            }

            RopeBenchmarkFormat.AddRow(
                lines,
                "Per step", $"{RopeBenchmarkFormat.Title("Simulation")} {RopeBenchmarkFormat.Value(simulation, "F1")} us {RopeBenchmarkFormat.Share(simulation, total)} | "
                + $"{RopeBenchmarkFormat.Title(RopeBenchmarkPhaseInfo.Describe(RopePhase.Draw))} {RopeBenchmarkFormat.Value(meshRebuild, "F1")} us {RopeBenchmarkFormat.Share(meshRebuild, total)} | "
                + $"{RopeBenchmarkFormat.Title("Other")} {RopeBenchmarkFormat.Value(other, "F1")} us {RopeBenchmarkFormat.Share(other, total)}"
            );
        }

        if (report.OffStepDraws > 0)
        {
            RopeBenchmarkFormat.AddRow(
                lines,
                "Off-step", $"{RopeBenchmarkFormat.Value(report.OffStepMicroseconds / report.OffStepDraws, "F1")} us a draw | "
                + $"{RopeBenchmarkFormat.Value(report.OffStepMillisecondsPerTick, "F2")} ms a tick ({RopeBenchmarkFormat.Share(report.OffStepMillisecondsPerTick, tickMilliseconds)}) | "
                + $"{RopeBenchmarkFormat.Count(report.OffStepDraws)} draws"
            );
        }

        if (hasSteps)
        {
            RopeBenchmarkFormat.AddRow(
                lines,
                "Per tick", $"{RopeBenchmarkFormat.Count(report.Ropes)} ropes: "
                + $"{RopeBenchmarkFormat.Value(report.SimulationMillisecondsPerTick, "F2")} ms simulation | "
                + $"{RopeBenchmarkFormat.Value(report.RebuildMillisecondsPerTick, "F2")} ms rebuild | "
                + $"{RopeBenchmarkFormat.Value(report.OffStepMillisecondsPerTick, "F2")} ms off-step a tick"
            );
        }

        if (report.LimitRopes > 0.0)
        {
            var limitSubject = hasSteps ? "whole step" : "field";
            RopeBenchmarkFormat.AddRow(
                lines,
                "Limit", $"The {limitSubject} would fill a {Milliseconds(tickMilliseconds)} ms tick "
                + $"with {RopeBenchmarkFormat.Count((long)report.LimitRopes)} ropes"
            );
        }

        if (!hasSteps)
        {
            return;
        }

        if (report.RepeatWindows >= MinRepeatWindows)
        {
            RopeBenchmarkFormat.AddRow(
                lines,
                "Repeat", $"Window means ({RopeBenchmarkFormat.Count(report.RepeatWindows)}): median "
                + $"{RopeBenchmarkFormat.Value(report.RepeatStepMedianMicroseconds, "F1")} us step | "
                + $"{RopeBenchmarkFormat.Value(report.RepeatFieldMedianMilliseconds, "F2")} ms field | "
                + $"extents {RopeBenchmarkFormat.Value(report.RepeatStepMinMicroseconds, "F1")}-{RopeBenchmarkFormat.Value(report.RepeatStepMaxMicroseconds, "F1")} us"
            );
        }

        var remainder = RopeBenchmarkStatistics.Unattributed(
            report.PhaseMicroseconds.GetValueOrDefault(RopePhase.Constraints),
            RopeBenchmarkPhaseInfo.Constraints.Sum(phase => report.PhaseMicroseconds.GetValueOrDefault(phase)),
            "constraints phase"
        );

        AddBlank(lines);
        RopeBenchmarkFormat.AddColumnHeader(lines, "us", "of step");
        AddPhaseTree(lines, report, rig, total, other, remainder);
    }

    private static void AddPhaseTree(List<(string Plain, string Rich)> lines, RopeBenchmarkReport report, RopeBenchmarkRig rig, double total, double other, double remainder)
    {
        var rebuildNote = report.RebuildMicroseconds <= 0.0 && report.OffStepDraws > 0 ? "Drawn off the step, counted in `Off-step`" : null;
        var rows = new List<(string Name, double Microseconds, string Note, bool HasConstraints)>
        {
            (RopeBenchmarkPhaseInfo.Describe(RopePhase.Draw), report.RebuildMicroseconds, rebuildNote, false),
            (RopeBenchmarkPhaseInfo.Describe(RopePhase.Constraints), report.PhaseMicroseconds.GetValueOrDefault(RopePhase.Constraints), null, true),
            (RopeBenchmarkPhaseInfo.Describe(RopePhase.Forces), report.PhaseMicroseconds.GetValueOrDefault(RopePhase.Forces), null, false),
            (RopeBenchmarkPhaseInfo.Describe(RopePhase.Verlet), report.PhaseMicroseconds.GetValueOrDefault(RopePhase.Verlet), null, false),
            ("Other", other, "Attachments, the step signal and the profiler", false)
        };

        foreach (var row in rows.OrderByDescending(row => row.Microseconds))
        {
            RopeBenchmarkFormat.AddTreeRow(lines, 1, row.Name, row.Microseconds, total, row.Note);

            if (row.HasConstraints)
            {
                AddConstraintRows(lines, report, rig, total, remainder);
            }
        }
    }

    private static void AddConstraintRows(List<(string Plain, string Rich)> lines, RopeBenchmarkReport report, RopeBenchmarkRig rig, double total, double remainder)
    {
        foreach (var phase in RopeBenchmarkPhaseInfo.Constraints
                     .Where(phase => !RopeBenchmarkPhaseInfo.IsIdle(phase, rig))
                     .OrderByDescending(phase => report.PhaseMicroseconds.GetValueOrDefault(phase)))
        {
            RopeBenchmarkFormat.AddTreeRow(lines, 2, RopeBenchmarkPhaseInfo.Describe(phase), report.PhaseMicroseconds.GetValueOrDefault(phase), total);
        }

        foreach (var phase in RopeBenchmarkPhaseInfo.Constraints.Where(phase => RopeBenchmarkPhaseInfo.IsIdle(phase, rig)))
        {
            RopeBenchmarkFormat.AddIdleRow(lines, 2, RopeBenchmarkPhaseInfo.Describe(phase));
        }

        RopeBenchmarkFormat.AddTreeRow(lines, 2, "Remainder", remainder, total, "Timestamps and guards between the passes");
    }

    private static string Milliseconds(double value)
    {
        return value.ToString("F2", CultureInfo.InvariantCulture);
    }
}
