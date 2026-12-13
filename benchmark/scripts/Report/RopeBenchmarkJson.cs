using System;
using System.Text.Json.Nodes;
using VerletRope4.Benchmark.Measurement;
using VerletRope4.Benchmark.Nodes;
using VerletRope4.Profiling;

namespace VerletRope4.Benchmark.Report;

/// <summary> Renders one window, or one completed sweep case, as one element of the JSON array a sweep, a spreadsheet or a diff of two runs reads. </summary>
public static class RopeBenchmarkJson
{
    public static string Describe(RopeBenchmarkReport report, RopeBenchmarkRig rig)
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

        var frame = SpreadJson("ms", report.Frame);
        var step = SpreadJson("us", report.Step);
        var tick = SpreadJson("ms", report.Tick);

        step["steps"] = report.Steps;
        step["samples"] = report.Step.Samples;
        step["simulation_us"] = Round(report.SimulationMicroseconds);
        step["rebuild_us"] = Round(report.RebuildMicroseconds);
        step["other_us"] = Round(report.OtherMicroseconds);
        step["off_step_us"] = Round(report.OffStepMicroseconds);
        step["off_step_draws"] = report.OffStepDraws;

        tick["samples"] = report.Tick.Samples;

        var json = new JsonObject
        {
            ["schema"] = 1,
            ["engine"] = DescribeEngine(),
            ["rig"] = DescribeRig(report.Ropes, report.Particles, rig),
            ["window"] = new JsonObject
            {
                ["frames"] = report.Frames,
                ["ticks"] = report.Ticks,
                ["seconds"] = Round(report.Seconds),
                ["repeat_windows"] = report.RepeatWindows
            },
            ["frame"] = frame,
            ["alloc"] = new JsonObject
            {
                ["frame_bytes"] = Round(report.AllocatedBytesPerFrame),
                ["tick_bytes"] = Round(report.AllocatedBytesPerTick)
            },
            ["step"] = step,
            ["tick"] = tick,
            ["field"] = new JsonObject
            {
                ["field_ms"] = Round(report.FieldMillisecondsPerTick),
                ["simulation_ms"] = Round(report.SimulationMillisecondsPerTick),
                ["rebuild_ms"] = Round(report.RebuildMillisecondsPerTick),
                ["off_step_ms"] = Round(report.OffStepMillisecondsPerTick),
                ["limit_ropes"] = (long)Math.Floor(report.LimitRopes)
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

    /// <summary> Renders one completed sweep case as one element of the array, beside the CSV row that holds the same medians. </summary>
    public static string DescribeCase(
        (int Ropes, int Particles, int Reports, double StepUs, double StepP95Us, double FieldMs, double TickP95Ms, long Steps) summary,
        RopeBenchmarkRig rig)
    {
        var json = new JsonObject
        {
            ["schema"] = 1,
            ["engine"] = DescribeEngine(),
            ["rig"] = DescribeRig(summary.Ropes, summary.Particles, rig),
            ["case"] = new JsonObject
            {
                ["reports"] = summary.Reports,
                ["step_us"] = Round(summary.StepUs),
                ["step_p95_us"] = Round(summary.StepP95Us),
                ["field_ms"] = Round(summary.FieldMs),
                ["tick_p95_ms"] = Round(summary.TickP95Ms),
                ["steps"] = summary.Steps
            }
        };

        return json.ToJsonString();
    }

    #region Utility

    private static JsonObject DescribeEngine()
    {
        return new JsonObject
        {
            ["version"] = RopeBenchmarkEnvironment.Version,
            ["os"] = RopeBenchmarkEnvironment.Os,
            ["cpu"] = RopeBenchmarkEnvironment.Cpu,
            ["build"] = RopeBenchmarkEnvironment.Build,
            ["headless"] = RopeBenchmarkEnvironment.IsHeadless
        };
    }

    private static JsonObject DescribeRig(int ropes, int particles, RopeBenchmarkRig rig)
    {
        if (rig == null)
        {
            return new JsonObject();
        }

        var snapshot = RopeBenchmarkRigSnapshot.Capture(rig);

        return new JsonObject
        {
            ["ropes"] = ropes,
            ["particles"] = particles,
            ["width"] = Round(snapshot.FieldWidth),
            ["depth"] = Round(snapshot.FieldDepth),
            ["padding"] = Round(snapshot.FieldPadding),
            ["anchor"] = Round(snapshot.AnchorHeight),
            ["gap"] = Round(snapshot.AnchorGap),
            ["mesh"] = snapshot.Mesh.ToString(),
            ["render"] = snapshot.Render.ToString(),
            ["collision"] = snapshot.Collision.ToString(),
            ["collision_type"] = snapshot.CollisionType.ToString(),
            ["self_collision"] = snapshot.IsSelfColliding,
            ["radius"] = Round(snapshot.SelfCollisionRadius),
            ["stiffness"] = Round(snapshot.Stiffness),
            ["passes"] = snapshot.StiffnessIterations,
            ["damping"] = Round(snapshot.DampingFactor),
            ["length"] = Round(snapshot.Length),
            ["box_size"] = Round(snapshot.BoxSize),
            ["preprocess"] = snapshot.Preprocess,
            ["dynamic_bodies"] = snapshot.DynamicBodies,
            ["max_hits"] = snapshot.MaxDynamicCollisions
        };
    }

    private static double Round(double value)
    {
        return Math.Round(value, 3);
    }

    private static JsonObject SpreadJson(string suffix, RopeBenchmarkSpread spread)
    {
        return new JsonObject
        {
            [$"mean_{suffix}"] = Round(spread.Mean),
            [$"p50_{suffix}"] = Round(spread.P50),
            [$"p95_{suffix}"] = Round(spread.P95),
            [$"p99_{suffix}"] = Round(spread.P99)
        };
    }

    #endregion
}
