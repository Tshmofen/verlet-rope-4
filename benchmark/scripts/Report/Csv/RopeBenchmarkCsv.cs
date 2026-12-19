using Godot;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using VerletRope4.Benchmark.Measurement.Cases;
using VerletRope4.Benchmark.Measurement.Rig;
using VerletRope4.Benchmark.Nodes;
using VerletRope4.Benchmark.Report.Output;
using VerletRope4.Benchmark.Report.Styling;

namespace VerletRope4.Benchmark.Report.Csv;

/// <summary> Renders one completed sweep case as one CSV line under one fixed header, beside the one-row configuration CSV of its sweep. </summary>
public static class RopeBenchmarkCsv
{
    private static readonly (string Name, Func<RopeBenchmarkCaseSummary, string> Cell)[] CaseSchema =
    [
        ("sweep_case", summary => Number(summary.CaseNumber)),
        ("rig_ropes", summary => Number(summary.Ropes)),
        ("rig_particles", summary => Number(summary.Particles)),
        ("case_reports", summary => Number(summary.Reports)),
        ("case_frames", summary => Number(summary.Frames)),
        ("case_ticks", summary => Number(summary.Ticks)),
        ("case_seconds", summary => Number(summary.Seconds)),
        ("case_steps", summary => Number(summary.Steps)),
        ("case_step_median_us", summary => Number(summary.Step.Median)),
        ("case_step_min_us", summary => Number(summary.Step.Min)),
        ("case_step_max_us", summary => Number(summary.Step.Max)),
        ("case_step_p95_us", summary => Number(summary.Step.P95)),
        ("case_step_p99_us", summary => Number(summary.Step.P99)),
        ("case_field_median_ms", summary => Number(summary.Field.Median)),
        ("case_field_min_ms", summary => Number(summary.Field.Min)),
        ("case_field_max_ms", summary => Number(summary.Field.Max)),
        ("case_tick_median_ms", summary => Number(summary.Tick.Median)),
        ("case_tick_min_ms", summary => Number(summary.Tick.Min)),
        ("case_tick_max_ms", summary => Number(summary.Tick.Max)),
        ("case_tick_p95_ms", summary => Number(summary.Tick.P95)),
        ("case_tick_p99_ms", summary => Number(summary.Tick.P99))
    ];

    private static readonly (string Name, Func<RopeBenchmarkCaseSummary, string> Cell)[] CompactSchema =
    [
        ("ropes", summary => Number(summary.Ropes)),
        ("particles", summary => Number(summary.Particles)),
        ("reports", summary => Number(summary.Reports)),
        ("step_median_us", summary => Number(summary.Step.Median)),
        ("step_p95_us", summary => Number(summary.Step.P95)),
        ("field_median_ms", summary => Number(summary.Field.Median)),
        ("tick_p95_ms", summary => Number(summary.Tick.P95)),
        ("steps", summary => Number(summary.Steps))
    ];

    private static readonly (string Name, Func<ConfigSource, string> Cell)[] ConfigSchema =
    [
        ("run_addon_version", source => Escape(source.Run.AddonVersion)),
        ("run_commit", source => Escape(source.Run.Commit)),
        ("run_engine_version", _ => Escape(RopeBenchmarkEnvironment.Version)),
        ("run_os", _ => Escape(RopeBenchmarkEnvironment.Os)),
        ("run_cpu", _ => Escape(RopeBenchmarkEnvironment.Cpu)),
        ("run_build", _ => Escape(RopeBenchmarkEnvironment.Build)),
        ("run_headless", source => Number(source.Run.IsHeadless)),
        ("run_is_profiling", source => Number(source.Run.IsProfiling)),
        ("run_output", source => Escape(source.Run.Output)),
        ("run_timestamp_utc", source => Escape(source.Run.TimestampUtc)),
        ("run_sample_frames", source => Number(source.Run.SampleFrames)),
        ("run_warmup_windows", source => Number(source.Run.WarmupWindows)),
        ("run_repeats", source => Number(source.Run.Repeats)),
        ("run_target_tick_ms", source => Number(source.Run.TargetTickMilliseconds)),
        ("run_physics_ticks", source => Number(source.Run.PhysicsTicksPerSecond)),
        ("run_frame_pacing", source => Escape(source.Run.FramePacing)),
        ("run_vsync", source => Escape(source.Run.Vsync)),
        ("run_max_fps", source => Number(source.Run.MaxFps)),
        ("run_renderer", source => Escape(source.Run.Renderer)),
        ("run_gpu", source => Escape(source.Run.Gpu)),
        ("run_window_width", source => Number(source.Run.WindowWidth)),
        ("run_window_height", source => Number(source.Run.WindowHeight)),
        ("sweep_cases", source => Number(source.Summary.TotalCases)),
        ("sweep_reports_per_case", source => Number(source.Summary.ReportsPerCase)),
        ("sweep_rope_counts", source => Escape(string.Join(";", source.Summary.RopeCounts))),
        ("sweep_particle_counts", source => Escape(string.Join(";", source.Summary.ParticleCounts))),
        ("rig_width", source => Number(source.Snapshot.FieldWidth)),
        ("rig_depth", source => Number(source.Snapshot.FieldDepth)),
        ("rig_padding", source => Number(source.Snapshot.FieldPadding)),
        ("rig_anchor", source => Number(source.Snapshot.AnchorHeight)),
        ("rig_gap", source => Number(source.Snapshot.AnchorGap)),
        ("rig_rope_width", source => Number(source.Snapshot.RopeWidth)),
        ("rig_mesh", source => Escape(source.Snapshot.Mesh.ToString())),
        ("rig_render", source => Escape(source.Snapshot.Render.ToString())),
        ("rig_collision", source => Escape(source.Snapshot.Collision.ToString())),
        ("rig_collision_type", source => Escape(source.Snapshot.CollisionType.ToString())),
        ("rig_self_collision", source => Number(source.Snapshot.IsSelfColliding)),
        ("rig_radius", source => Number(source.Snapshot.SelfCollisionRadius)),
        ("rig_stiffness", source => Number(source.Snapshot.Stiffness)),
        ("rig_passes", source => Number(source.Snapshot.StiffnessIterations)),
        ("rig_damping", source => Number(source.Snapshot.DampingFactor)),
        ("rig_length", source => Number(source.Snapshot.Length)),
        ("rig_box_size", source => Number(source.Snapshot.BoxSize)),
        ("rig_preprocess", source => Number(source.Snapshot.Preprocess)),
        ("rig_dynamic_bodies", source => Number(source.Snapshot.DynamicBodies)),
        ("rig_max_hits", source => Number(source.Snapshot.MaxDynamicCollisions)),
        ("rig_simulation_behavior", source => Escape(source.Snapshot.SimulationBehavior.ToString())),
        ("rig_visible_on_screen_notifier", source => Number(source.Snapshot.UseVisibleOnScreenNotifier)),
        ("rig_disabled_when_invisible", source => Number(source.Snapshot.IsDisabledWhenInvisible))
    ];

    /// <summary> The name of every case column, in the order `Row` writes them. </summary>
    public static IReadOnlyList<string> Columns { get; } = Names(CaseSchema);

    /// <summary> The name of every configuration column, in the order `ConfigRow` writes them. </summary>
    public static IReadOnlyList<string> ConfigColumns { get; } = Names(ConfigSchema);

    /// <summary> Header of the console line, which names only the numbers a sweep prints per case. </summary>
    public static string CompactHeader => string.Join(",", Names(CompactSchema));

    private static readonly char[] SpecialChars = [',', '"', '\r', '\n'];

    /// <summary> Header line of a case CSV, whose cells are <see cref="Columns"/> joined by commas. </summary>
    public static string Header => string.Join(",", Columns);

    /// <summary> Header line of the one-row configuration sidecar, whose cells are <see cref="ConfigColumns"/> joined by commas. </summary>
    public static string ConfigHeader => string.Join(",", ConfigColumns);

    /// <summary> One case row: the case, its counts and its metrics, in <see cref="Columns"/> order. </summary>
    public static string Row(RopeBenchmarkCaseSummary summary)
    {
        return Join(CaseSchema, summary);
    }

    /// <summary> One configuration row: the run, the sweep and the rig, in <see cref="ConfigColumns"/> order. </summary>
    public static string ConfigRow(RopeBenchmarkCaseSummary summary, RopeBenchmarkRunInfo run, RopeBenchmarkRig rig)
    {
        var snapshot = default(RopeBenchmarkRigSnapshot);

        if (rig != null)
        {
            snapshot = RopeBenchmarkRigSnapshot.Capture(rig);
        }

        return Join(ConfigSchema, new ConfigSource(summary, run, snapshot));
    }

    /// <summary> The console line of one case, which is <see cref="CompactHeader"/> and no configuration column. </summary>
    public static string CompactRow(RopeBenchmarkCaseSummary summary)
    {
        return Join(CompactSchema, summary);
    }

    /// <summary> The one-row configuration sidecar of <paramref name="path"/>, or an empty path when the CSV path is blank. </summary>
    public static string ConfigPath(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return string.Empty;
        }

        var directory = path.GetBaseDir();
        var file = path.GetFile().GetBaseName();
        var config = (file.Length > 0 ? file : path.GetFile()) + "-config.csv";

        return directory.Length > 0 ? directory.PathJoin(config) : config;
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

    private static ReadOnlyCollection<string> Names<T>((string Name, Func<T, string> Cell)[] schema)
    {
        var names = new string[schema.Length];

        for (var i = 0; i < schema.Length; i++)
        {
            names[i] = schema[i].Name;
        }

        return Array.AsReadOnly(names);
    }

    private static string Join<T>((string Name, Func<T, string> Cell)[] schema, T source)
    {
        var cells = new string[schema.Length];

        for (var i = 0; i < schema.Length; i++)
        {
            cells[i] = schema[i].Cell(source);
        }

        return string.Join(",", cells);
    }

    private static string Number(double value)
    {
        return RopeBenchmarkNumber.Format(value);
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

    private readonly struct ConfigSource(RopeBenchmarkCaseSummary summary, RopeBenchmarkRunInfo run, RopeBenchmarkRigSnapshot snapshot)
    {
        public RopeBenchmarkCaseSummary Summary { get; } = summary;
        public RopeBenchmarkRunInfo Run { get; } = run;
        public RopeBenchmarkRigSnapshot Snapshot { get; } = snapshot;
    }
}
