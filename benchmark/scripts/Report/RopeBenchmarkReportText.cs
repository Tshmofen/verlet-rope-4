using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using VerletRope4.Benchmark.Measurement;
using VerletRope4.Benchmark.Nodes;
using VerletRope4.Profiling;

namespace VerletRope4.Benchmark.Report;

/// <summary> The text one window is reported as, which the label draws, the console prints and the copy button hands over. </summary>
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

    /// <summary> The lines a window shows before its first report, which says how long that takes. </summary>
    public static List<(string Plain, string Rich)> ComposePlaceholder(long pendingFrames)
    {
        var lines = new List<(string Plain, string Rich)>();
        AddEnvironment(lines);
        AddBlank(lines);
        RopeBenchmarkFormat.AddRow(lines, "Status", $"Measuring, the first report lands after {pendingFrames} frames");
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
        return FormattableString.Invariant(
            $"{report.Ropes} x {report.Particles} particles | field {rig.FieldWidth:0.##}x{rig.FieldDepth:0.##} pad {rig.FieldPadding:0.##} | anchor {rig.AnchorHeight:0.##} gap {rig.AnchorGap:0.##} | {rig.DynamicBodies} dynamic bodies"
        );
    }

    private static string DescribeSetup(RopeBenchmarkRigSnapshot rig)
    {
        return $"{RopeBenchmarkFormat.Choice(rig.Mesh.ToString())} mesh | {RopeBenchmarkFormat.Choice(rig.Render.ToString())} | "
               + $"{RopeBenchmarkFormat.Choice($"{rig.Collision}/{rig.CollisionType}")} | "
               + $"self {(rig.IsSelfColliding ? "on" : "off")}";
    }

    private static string DescribeTuning(RopeBenchmarkRigSnapshot rig)
    {
        return FormattableString.Invariant(
            $"Stiffness {rig.Stiffness:0.00} x{rig.StiffnessIterations} | Damping {rig.DampingFactor:0.0#} | Bodies {rig.MaxDynamicCollisions} | Radius {rig.SelfCollisionRadius:0.##}"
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
                RopeBenchmarkFormat.AddText(lines, string.Empty, "Ticks without a rope step are not sampled");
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
                RopeBenchmarkFormat.AddText(lines, string.Empty, $"The p50, p95 and p99 cover the last {report.Step.Samples} steps");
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

        if (!hasSteps)
        {
            return;
        }

        RopeBenchmarkFormat.AddRow(
            lines,
            "Per tick", $"{RopeBenchmarkFormat.Count(report.Ropes)} ropes: "
            + $"{RopeBenchmarkFormat.Value(report.SimulationMillisecondsPerTick, "F2")} ms simulation | "
            + $"{RopeBenchmarkFormat.Value(report.RebuildMillisecondsPerTick, "F2")} ms rebuild | "
            + $"{RopeBenchmarkFormat.Value(report.OffStepMillisecondsPerTick, "F2")} ms off-step a tick"
        );

        if (report.LimitRopes > 0.0)
        {
            RopeBenchmarkFormat.AddRow(
                lines,
                "Limit", $"The whole step would fill a {Milliseconds(tickMilliseconds)} ms tick "
                + $"with {RopeBenchmarkFormat.Count((long)report.LimitRopes)} ropes"
            );
        }

        if (report.RepeatWindows >= MinRepeatWindows)
        {
            RopeBenchmarkFormat.AddRow(
                lines,
                "Repeat", $"median of {RopeBenchmarkFormat.Count(report.RepeatWindows)}: "
                + $"{RopeBenchmarkFormat.Value(report.RepeatStepMedianMicroseconds, "F1")} us step | "
                + $"{RopeBenchmarkFormat.Value(report.RepeatFieldMedianMilliseconds, "F2")} ms field | "
                + $"spread {RopeBenchmarkFormat.Value(report.RepeatStepMinMicroseconds, "F1")}-{RopeBenchmarkFormat.Value(report.RepeatStepMaxMicroseconds, "F1")} us"
            );
        }

        var remainder = Unattributed(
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

        RopeBenchmarkFormat.AddTreeRow(lines, 1, RopeBenchmarkPhaseInfo.Describe(RopePhase.Draw), report.RebuildMicroseconds, total, rebuildNote);
        RopeBenchmarkFormat.AddTreeRow(lines, 1, RopeBenchmarkPhaseInfo.Describe(RopePhase.Constraints), report.PhaseMicroseconds.GetValueOrDefault(RopePhase.Constraints), total);

        foreach (var phase in RopeBenchmarkPhaseInfo.Constraints.OrderByDescending(phase => report.PhaseMicroseconds.GetValueOrDefault(phase)))
        {
            if (RopeBenchmarkPhaseInfo.IsIdle(phase, rig))
            {
                RopeBenchmarkFormat.AddIdleRow(lines, 2, RopeBenchmarkPhaseInfo.Describe(phase));
            }
            else
            {
                RopeBenchmarkFormat.AddTreeRow(lines, 2, RopeBenchmarkPhaseInfo.Describe(phase), report.PhaseMicroseconds.GetValueOrDefault(phase), total);
            }
        }

        RopeBenchmarkFormat.AddTreeRow(lines, 2, "Remainder", remainder, total, "Timestamps and guards between the passes");
        RopeBenchmarkFormat.AddTreeRow(lines, 1, RopeBenchmarkPhaseInfo.Describe(RopePhase.Forces), report.PhaseMicroseconds.GetValueOrDefault(RopePhase.Forces), total);
        RopeBenchmarkFormat.AddTreeRow(lines, 1, RopeBenchmarkPhaseInfo.Describe(RopePhase.Verlet), report.PhaseMicroseconds.GetValueOrDefault(RopePhase.Verlet), total);
        RopeBenchmarkFormat.AddTreeRow(lines, 1, "Other", other, total, "Attachments, the step signal and the profiler");
    }

    private static string Milliseconds(double value)
    {
        return value.ToString("F2", CultureInfo.InvariantCulture);
    }

    /// <summary> Cost a phase leaves unattributed, floored at zero so a row never reports a negative cost. </summary>
    public static double Unattributed(double whole, double parts, string container)
    {
        var rest = whole - parts;
        if (rest >= 0.0)
        {
            return rest;
        }

        GD.PushWarning($"The phases add up to {(-rest).ToString("F1", CultureInfo.InvariantCulture)} us more than the {container} they sit in.");
        return 0.0;
    }
}
