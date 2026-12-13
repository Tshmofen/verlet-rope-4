using Godot;
using System;
using System.Text.Json.Nodes;
using VerletRope4.Profiling;
using VerletRope4.Utility;

namespace VerletRope4.Benchmark;

/// <summary> Renders one window as a single JSON line, which is what a sweep, a spreadsheet or a diff of two runs reads. </summary>
public static class RopeBenchmarkJson
{
    public static string Describe(RopeBenchmarkReport report, RopeBenchmarkRig rig, string build)
    {
        var phases = new JsonObject();

        foreach (var (phase, microseconds) in report.PhaseMicroseconds)
        {
            if (phase is RopePhase.DrawOutsideStep)
            {
                continue;
            }

            phases[phase.ToString()] = Round(microseconds);
        }

        var json = new JsonObject
        {
            ["engine"] = new JsonObject
            {
                ["version"] = Engine.GetVersionInfo()["string"].AsString(),
                ["os"] = OS.GetName(),
                ["cpu"] = OS.GetProcessorName(),
                ["build"] = build,
                ["headless"] = NodeUtility.IsHeadless
            },
            ["rig"] = DescribeRig(report, rig),
            ["window"] = new JsonObject
            {
                ["frames"] = report.Frames,
                ["ticks"] = report.Ticks,
                ["seconds"] = Round(report.Seconds),
                ["repeat_windows"] = report.RepeatWindows
            },
            ["frame"] = new JsonObject
            {
                ["mean_ms"] = Round(report.FrameMeanMilliseconds),
                ["p50_ms"] = Round(report.FrameP50Milliseconds),
                ["p95_ms"] = Round(report.FrameP95Milliseconds),
                ["p99_ms"] = Round(report.FrameP99Milliseconds)
            },
            ["alloc"] = new JsonObject
            {
                ["frame_bytes"] = Round(report.AllocatedBytesPerFrame),
                ["tick_bytes"] = Round(report.AllocatedBytesPerTick)
            },
            ["step"] = new JsonObject
            {
                ["mean_us"] = Round(report.StepMeanMicroseconds),
                ["p50_us"] = Round(report.StepP50Microseconds),
                ["p95_us"] = Round(report.StepP95Microseconds),
                ["p99_us"] = Round(report.StepP99Microseconds),
                ["steps"] = report.Steps,
                ["samples"] = report.StepSamples,
                ["simulation_us"] = Round(report.SimulationMicroseconds),
                ["rebuild_us"] = Round(report.RebuildMicroseconds),
                ["other_us"] = Round(report.OtherMicroseconds),
                ["off_step_us"] = Round(report.OffStepMicroseconds),
                ["off_step_draws"] = report.OffStepDraws
            },
            ["tick"] = new JsonObject
            {
                ["mean_ms"] = Round(report.TickMeanMilliseconds),
                ["p50_ms"] = Round(report.TickP50Milliseconds),
                ["p95_ms"] = Round(report.TickP95Milliseconds),
                ["p99_ms"] = Round(report.TickP99Milliseconds),
                ["samples"] = report.TickSamples
            },
            ["field"] = new JsonObject
            {
                ["field_ms"] = Round(report.FieldMillisecondsPerTick),
                ["simulation_ms"] = Round(report.SimulationMillisecondsPerTick),
                ["rebuild_ms"] = Round(report.RebuildMillisecondsPerTick),
                ["off_step_ms"] = Round(report.OffStepMillisecondsPerTick),
                ["limit_ropes"] = Round(report.LimitRopes)
            },
            ["repeat"] = new JsonObject
            {
                ["windows"] = report.RepeatWindows,
                ["step_median_us"] = Round(report.RepeatStepMedianMicroseconds),
                ["step_min_us"] = Round(report.RepeatStepMinMicroseconds),
                ["step_max_us"] = Round(report.RepeatStepMaxMicroseconds),
                ["field_median_ms"] = Round(report.RepeatFieldMedianMilliseconds)
            },
            ["phases_us"] = phases
        };

        return json.ToJsonString();
    }

    private static JsonObject DescribeRig(RopeBenchmarkReport report, RopeBenchmarkRig rig)
    {
        if (rig == null)
        {
            return new JsonObject();
        }

        return new JsonObject
        {
            ["ropes"] = report.Ropes,
            ["particles"] = report.Particles,
            ["width"] = Round(rig.FieldWidth),
            ["depth"] = Round(rig.FieldDepth),
            ["padding"] = Round(rig.FieldPadding),
            ["anchor"] = Round(rig.AnchorHeight),
            ["gap"] = Round(rig.AnchorGap),
            ["mesh"] = rig.MeshType.ToString(),
            ["render"] = rig.RenderMode.ToString(),
            ["collision"] = rig.CollisionBehavior.ToString(),
            ["collision_type"] = rig.CollisionType.ToString(),
            ["self_collision"] = rig.IsSelfColliding,
            ["radius"] = Round(rig.SelfCollisionRadius),
            ["stiffness"] = Round(rig.Stiffness),
            ["passes"] = rig.StiffnessIterations,
            ["damping"] = Round(rig.DampingFactor),
            ["dynamic_bodies"] = rig.DynamicBodyCount,
            ["max_hits"] = rig.MaxDynamicCollisions
        };
    }

    private static double Round(double value)
    {
        return Math.Round(value, 3);
    }
}
