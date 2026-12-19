using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using VerletRope4.Benchmark.Measurement.Cases;
using VerletRope4.Benchmark.Measurement.Comparisons;
using VerletRope4.Benchmark.Measurement.Rig;
using VerletRope4.Benchmark.Measurement.Sampling;
using VerletRope4.Benchmark.Measurement.Statistics;
using VerletRope4.Benchmark.Nodes;
using VerletRope4.Benchmark.Report.Output;
using VerletRope4.Benchmark.Report.Styling;
using VerletRope4.Benchmark.Report.Text;
using VerletRope4.Profiling;

namespace VerletRope4.Benchmark.Report.Json;

/// <summary> Renders one window, or one completed sweep case, as one element of the JSON array a sweep, a spreadsheet or a diff of two runs reads. </summary>
public static class RopeBenchmarkJson
{
    private const int SchemaVersion = 2;
    private const int ComparisonSchemaVersion = 2;

    public static string Describe(RopeBenchmarkReport report, RopeBenchmarkRig rig, RopeBenchmarkRunInfo run)
    {
        var phases = new JsonObject();

        foreach (var (phase, microseconds) in report.PhaseMicroseconds)
        {
            if (phase is RopePhase.DrawOutsideStep)
            {
                continue;
            }

            phases[RopeBenchmarkPhaseInfo.WireName(phase)] = Round(microseconds);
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
            ["schema"] = SchemaVersion,
            ["engine"] = DescribeEngine(),
            ["run"] = DescribeRun(run),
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
            ["phases_us"] = phases,
            ["phase_parents"] = DescribePhaseParents()
        };

        return json.ToJsonString();
    }

    /// <summary> Renders one completed sweep case as one element of the array, beside the CSV row that holds the same medians. </summary>
    public static string DescribeCase(RopeBenchmarkCaseSummary summary, RopeBenchmarkRig rig, RopeBenchmarkRunInfo run)
    {
        var json = new JsonObject
        {
            ["schema"] = SchemaVersion,
            ["engine"] = DescribeEngine(),
            ["run"] = DescribeRun(run),
            ["rig"] = DescribeRig(summary.Ropes, summary.Particles, rig),
            ["sweep"] = new JsonObject
            {
                ["case"] = summary.CaseNumber,
                ["cases"] = summary.TotalCases,
                ["reports_per_case"] = summary.ReportsPerCase,
                ["rope_counts"] = DescribeCounts(summary.RopeCounts),
                ["particle_counts"] = DescribeCounts(summary.ParticleCounts)
            },
            ["case"] = new JsonObject
            {
                ["reports"] = summary.Reports,
                ["frames"] = summary.Frames,
                ["ticks"] = summary.Ticks,
                ["seconds"] = Round(summary.Seconds),
                ["steps"] = summary.Steps,
                ["step"] = DescribeStep(summary.Step),
                ["field"] = DescribeField(summary.Field),
                ["tick"] = DescribeTick(summary.Tick)
            }
        };

        return json.ToJsonString();
    }

    /// <summary> Renders the comparison of two rig configurations, with every run it averaged and one verdict per case.</summary>
    public static string DescribeComparison(RopeBenchmarkComparison comparison, RopeBenchmarkRunInfo run)
    {
        var json = new JsonObject
        {
            ["schema"] = ComparisonSchemaVersion,
            ["engine"] = DescribeEngine(),
            ["run"] = DescribeRun(run),
            ["comparison"] = new JsonObject
            {
                ["runs_per_arm"] = comparison.RunsPerArm,
                ["windows_per_case"] = comparison.WindowsPerCase,
                ["threshold_percent"] = Round(comparison.ThresholdPercent)
            },
            ["configurations"] = new JsonObject
            {
                ["baseline"] = new JsonObject { ["rig"] = DescribeRigSettings(comparison.Baseline) },
                ["candidate"] = new JsonObject { ["rig"] = DescribeRigSettings(comparison.Candidate) }
            },
            ["runs"] = DescribeComparisonRuns(comparison),
            ["cases"] = DescribeComparisonCases(comparison)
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

    private static JsonObject DescribeRun(RopeBenchmarkRunInfo run)
    {
        return new JsonObject
        {
            ["addon_version"] = run.AddonVersion,
            ["commit"] = run.Commit,
            ["timestamp_utc"] = run.TimestampUtc,
            ["output"] = run.Output,
            ["headless"] = run.IsHeadless,
            ["is_profiling"] = run.IsProfiling,
            ["sample_frames"] = run.SampleFrames,
            ["warmup_windows"] = run.WarmupWindows,
            ["repeats"] = run.Repeats,
            ["target_tick_ms"] = Round(run.TargetTickMilliseconds),
            ["physics_ticks_per_second"] = run.PhysicsTicksPerSecond,
            ["frame_pacing"] = run.FramePacing,
            ["vsync"] = run.Vsync,
            ["max_fps"] = run.MaxFps,
            ["renderer"] = run.Renderer,
            ["gpu"] = run.Gpu,
            ["window_width"] = run.WindowWidth,
            ["window_height"] = run.WindowHeight
        };
    }

    private static JsonObject DescribeRig(int ropes, int particles, RopeBenchmarkRig rig)
    {
        if (rig == null)
        {
            return new JsonObject();
        }

        var json = new JsonObject { ["ropes"] = ropes, ["particles"] = particles };
        AddRigSettings(json, RopeBenchmarkRigSnapshot.Capture(rig));

        return json;
    }

    private static JsonObject DescribeRigSettings(RopeBenchmarkRigSnapshot snapshot)
    {
        var json = new JsonObject();
        AddRigSettings(json, snapshot);

        return json;
    }

    private static void AddRigSettings(JsonObject json, RopeBenchmarkRigSnapshot snapshot)
    {
        json["width"] = Round(snapshot.FieldWidth);
        json["depth"] = Round(snapshot.FieldDepth);
        json["padding"] = Round(snapshot.FieldPadding);
        json["anchor"] = Round(snapshot.AnchorHeight);
        json["gap"] = Round(snapshot.AnchorGap);
        json["rope_width"] = Round(snapshot.RopeWidth);
        json["mesh"] = snapshot.Mesh.ToString();
        json["render"] = snapshot.Render.ToString();
        json["collision"] = snapshot.Collision.ToString();
        json["collision_type"] = snapshot.CollisionType.ToString();
        json["self_collision"] = snapshot.IsSelfColliding;
        json["radius"] = Round(snapshot.SelfCollisionRadius);
        json["stiffness"] = Round(snapshot.Stiffness);
        json["passes"] = snapshot.StiffnessIterations;
        json["damping"] = Round(snapshot.DampingFactor);
        json["length"] = Round(snapshot.Length);
        json["box_size"] = Round(snapshot.BoxSize);
        json["preprocess"] = snapshot.Preprocess;
        json["dynamic_bodies"] = snapshot.DynamicBodies;
        json["max_hits"] = snapshot.MaxDynamicCollisions;
        json["simulation_behavior"] = snapshot.SimulationBehavior.ToString();
        json["visible_on_screen_notifier"] = snapshot.UseVisibleOnScreenNotifier;
        json["disabled_when_invisible"] = snapshot.IsDisabledWhenInvisible;
    }

    private static JsonArray DescribeComparisonRuns(RopeBenchmarkComparison comparison)
    {
        var runs = new JsonArray();

        AddComparisonRuns(runs, comparison.BaselineRuns, "baseline");
        AddComparisonRuns(runs, comparison.CandidateRuns, "candidate");

        return runs;
    }

    private static void AddComparisonRuns(JsonArray runs, IReadOnlyList<RopeBenchmarkComparisonRun> armRuns, string arm)
    {
        for (var runNumber = 1; runNumber <= armRuns.Count; runNumber++)
        {
            var run = armRuns[runNumber - 1];
            var cases = new JsonArray();

            foreach (var summary in run.Cases)
            {
                cases.Add(
                    new JsonObject
                    {
                        ["case"] = summary.CaseNumber,
                        ["ropes"] = summary.Ropes,
                        ["particles"] = summary.Particles,
                        ["step_median_us"] = Round(summary.Step.Median),
                        ["field_median_ms"] = Round(summary.Field.Median),
                        ["tick_median_ms"] = Round(summary.Tick.Median)
                    }
                );
            }

            runs.Add(
                new JsonObject
                {
                    ["arm"] = arm,
                    ["run"] = runNumber,
                    ["cases"] = cases
                }
            );
        }
    }

    private static JsonArray DescribeComparisonCases(RopeBenchmarkComparison comparison)
    {
        var cases = new JsonArray();

        foreach (var comparisonCase in comparison.Cases)
        {
            cases.Add(
                new JsonObject
                {
                    ["case"] = comparisonCase.CaseNumber,
                    ["ropes"] = comparisonCase.Ropes,
                    ["particles"] = comparisonCase.Particles,
                    ["step"] = DescribeComparisonMetric(comparisonCase.Step, "us"),
                    ["field"] = DescribeComparisonMetric(comparisonCase.Field, "ms"),
                    ["tick"] = DescribeComparisonMetric(comparisonCase.Tick, "ms")
                }
            );
        }

        return cases;
    }

    private static JsonObject DescribeComparisonMetric(RopeBenchmarkMetricComparison metric, string suffix)
    {
        return new JsonObject
        {
            [$"baseline_average_{suffix}"] = Round(metric.BaselineAverage),
            [$"candidate_average_{suffix}"] = Round(metric.CandidateAverage),
            ["change_percent"] = Round(metric.ChangePercent),
            ["verdict"] = RopeBenchmarkMetricComparison.WireName(metric.Verdict)
        };
    }

    /// <summary> The grouping each phase that has one is listed under, keyed by the name `phases_us` gives it. </summary>
    private static JsonObject DescribePhaseParents()
    {
        var parents = new JsonObject();

        foreach (var phase in RopeBenchmarkPhaseInfo.All)
        {
            var parent = RopeBenchmarkPhaseInfo.ParentName(phase);

            if (parent.Length > 0)
            {
                parents[RopeBenchmarkPhaseInfo.WireName(phase)] = parent;
            }
        }

        return parents;
    }

    private static JsonArray DescribeCounts(int[] counts)
    {
        var array = new JsonArray();

        foreach (var count in counts)
        {
            array.Add(count);
        }

        return array;
    }

    private static JsonObject DescribeStep(RopeBenchmarkCaseMetric metric)
    {
        return new JsonObject
        {
            ["median_us"] = Round(metric.Median),
            ["min_us"] = Round(metric.Min),
            ["max_us"] = Round(metric.Max),
            ["p95_us"] = Round(metric.P95),
            ["p99_us"] = Round(metric.P99)
        };
    }

    private static JsonObject DescribeField(RopeBenchmarkCaseMetric metric)
    {
        return new JsonObject
        {
            ["median_ms"] = Round(metric.Median),
            ["min_ms"] = Round(metric.Min),
            ["max_ms"] = Round(metric.Max)
        };
    }

    private static JsonObject DescribeTick(RopeBenchmarkCaseMetric metric)
    {
        return new JsonObject
        {
            ["median_ms"] = Round(metric.Median),
            ["min_ms"] = Round(metric.Min),
            ["max_ms"] = Round(metric.Max),
            ["p95_ms"] = Round(metric.P95),
            ["p99_ms"] = Round(metric.P99)
        };
    }

    private static double Round(double value)
    {
        return RopeBenchmarkNumber.Round(value);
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
