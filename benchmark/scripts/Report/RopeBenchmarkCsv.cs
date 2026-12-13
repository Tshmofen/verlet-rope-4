using System;
using System.Collections.Generic;
using System.Globalization;
using VerletRope4.Benchmark.Measurement;
using VerletRope4.Benchmark.Nodes;

namespace VerletRope4.Benchmark.Report;

/// <summary> Renders one completed sweep case as one CSV line under one fixed header, which a spreadsheet reads beside the JSON object of the same case. </summary>
public static class RopeBenchmarkCsv
{
    /// <summary> The cell of every column `Row` writes, in the order it writes them. </summary>
    public static readonly string[] Columns =
    [
        "run_addon_version",
        "run_engine_version",
        "run_os",
        "run_cpu",
        "run_build",
        "run_headless",
        "run_output",
        "run_timestamp_utc",
        "run_sample_frames",
        "run_warmup_windows",
        "run_repeats",
        "run_target_tick_ms",
        "run_physics_ticks",
        "run_vsync",
        "run_max_fps",
        "run_renderer",
        "run_gpu",
        "run_window_width",
        "run_window_height",
        "sweep_case",
        "sweep_cases",
        "sweep_reports_per_case",
        "sweep_rope_counts",
        "sweep_particle_counts",
        "rig_ropes",
        "rig_particles",
        "rig_width",
        "rig_depth",
        "rig_padding",
        "rig_anchor",
        "rig_gap",
        "rig_rope_width",
        "rig_mesh",
        "rig_render",
        "rig_collision",
        "rig_collision_type",
        "rig_self_collision",
        "rig_radius",
        "rig_stiffness",
        "rig_passes",
        "rig_damping",
        "rig_length",
        "rig_box_size",
        "rig_preprocess",
        "rig_dynamic_bodies",
        "rig_max_hits",
        "rig_simulation_behavior",
        "rig_visible_on_screen_notifier",
        "rig_disabled_when_invisible",
        "case_reports",
        "case_frames",
        "case_ticks",
        "case_seconds",
        "case_steps",
        "case_step_median_us",
        "case_step_min_us",
        "case_step_max_us",
        "case_step_p95_us",
        "case_step_p99_us",
        "case_field_median_ms",
        "case_field_min_ms",
        "case_field_max_ms",
        "case_tick_median_ms",
        "case_tick_min_ms",
        "case_tick_max_ms",
        "case_tick_p95_ms",
        "case_tick_p99_ms"
    ];

    /// <summary> Header of the console line, which names only the numbers a sweep prints per case. </summary>
    public const string CompactHeader = "ropes,particles,reports,step_median_us,step_p95_us,field_median_ms,tick_p95_ms,steps";

    private static readonly char[] SpecialChars = [',', '"', '\r', '\n'];

    /// <summary> Header line of a full CSV, whose cells are <see cref="Columns"/> joined by commas. </summary>
    public static string Header => string.Join(",", Columns);

    /// <summary> One full row: the run, the sweep, the rig and the case of <paramref name="summary"/>, in <see cref="Columns"/> order. </summary>
    public static string Row(RopeBenchmarkCaseSummary summary, RopeBenchmarkRunInfo run, RopeBenchmarkRig rig)
    {
        var snapshot = default(RopeBenchmarkRigSnapshot);

        if (rig != null)
        {
            snapshot = RopeBenchmarkRigSnapshot.Capture(rig);
        }

        var cells = new List<string>(Columns.Length)
        {
            Escape(run.AddonVersion),
            Escape(RopeBenchmarkEnvironment.Version),
            Escape(RopeBenchmarkEnvironment.Os),
            Escape(RopeBenchmarkEnvironment.Cpu),
            Escape(RopeBenchmarkEnvironment.Build),
            Number(run.IsHeadless),
            Escape(run.Output),
            Escape(run.TimestampUtc),
            Number(run.SampleFrames),
            Number(run.WarmupWindows),
            Number(run.Repeats),
            Number(run.TargetTickMilliseconds),
            Number(run.PhysicsTicksPerSecond),
            Escape(run.Vsync),
            Number(run.MaxFps),
            Escape(run.Renderer),
            Escape(run.Gpu),
            Number(run.WindowWidth),
            Number(run.WindowHeight),
            Number(summary.CaseNumber),
            Number(summary.TotalCases),
            Number(summary.ReportsPerCase),
            Escape(string.Join(";", summary.RopeCounts)),
            Escape(string.Join(";", summary.ParticleCounts)),
            Number(summary.Ropes),
            Number(summary.Particles),
            Number(snapshot.FieldWidth),
            Number(snapshot.FieldDepth),
            Number(snapshot.FieldPadding),
            Number(snapshot.AnchorHeight),
            Number(snapshot.AnchorGap),
            Number(snapshot.RopeWidth),
            Escape(snapshot.Mesh.ToString()),
            Escape(snapshot.Render.ToString()),
            Escape(snapshot.Collision.ToString()),
            Escape(snapshot.CollisionType.ToString()),
            Number(snapshot.IsSelfColliding),
            Number(snapshot.SelfCollisionRadius),
            Number(snapshot.Stiffness),
            Number(snapshot.StiffnessIterations),
            Number(snapshot.DampingFactor),
            Number(snapshot.Length),
            Number(snapshot.BoxSize),
            Number(snapshot.Preprocess),
            Number(snapshot.DynamicBodies),
            Number(snapshot.MaxDynamicCollisions),
            Escape(snapshot.SimulationBehavior.ToString()),
            Number(snapshot.UseVisibleOnScreenNotifier),
            Number(snapshot.IsDisabledWhenInvisible),
            Number(summary.Reports),
            Number(summary.Frames),
            Number(summary.Ticks),
            Number(summary.Seconds),
            Number(summary.Steps),
            Number(summary.Step.Median),
            Number(summary.Step.Min),
            Number(summary.Step.Max),
            Number(summary.Step.P95),
            Number(summary.Step.P99),
            Number(summary.Field.Median),
            Number(summary.Field.Min),
            Number(summary.Field.Max),
            Number(summary.Tick.Median),
            Number(summary.Tick.Min),
            Number(summary.Tick.Max),
            Number(summary.Tick.P95),
            Number(summary.Tick.P99)
        };

        return string.Join(",", cells);
    }

    /// <summary> The console line of one case, which is <see cref="CompactHeader"/> and no configuration column. </summary>
    public static string CompactRow(RopeBenchmarkCaseSummary summary)
    {
        return string.Join(
            ",",
            Number(summary.Ropes),
            Number(summary.Particles),
            Number(summary.Reports),
            Number(summary.Step.Median),
            Number(summary.Step.P95),
            Number(summary.Field.Median),
            Number(summary.Tick.P95),
            Number(summary.Steps));
    }

    #region Utility

    /// <summary> Quotes a cell that holds a comma, a quote or a line break, and renders an empty cell for null. </summary>
    private static string Escape(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        if (value.IndexOfAny(SpecialChars) < 0)
        {
            return value;
        }

        return "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }

    private static string Number(double value)
    {
        return value.ToString("F3", CultureInfo.InvariantCulture);
    }

    private static string Number(int value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }

    private static string Number(long value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }

    private static string Number(bool value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }

    #endregion
}
