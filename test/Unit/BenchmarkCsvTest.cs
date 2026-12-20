using GdUnit4;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using VerletRope4.Benchmark.Report.Csv;
using VerletRope4.Benchmark.Report.Output;
using VerletRope4.Tests.Unit.Harness;
using static GdUnit4.Assertions;

namespace VerletRope4.Tests.Unit;

/// <summary> CSV schemas, rows and configuration sidecar paths. </summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class BenchmarkCsvTest
{
    [TestCase]
    public void TheHeadersAreTheColumnsTheyName()
    {
        AssertThat(RopeBenchmarkCsv.Columns.Count).IsEqual(21);
        AssertThat(RopeBenchmarkCsv.Header).IsEqual(string.Join(",", RopeBenchmarkCsv.Columns));
        AssertThat(RopeBenchmarkCsv.Header.Split(',').Length).IsEqual(RopeBenchmarkCsv.Columns.Count);
        AssertThat(new HashSet<string>(RopeBenchmarkCsv.Columns).Count).IsEqual(RopeBenchmarkCsv.Columns.Count);
        AssertThat(RopeBenchmarkCsv.ConfigColumns.Count).IsEqual(51);
        AssertThat(RopeBenchmarkCsv.ConfigHeader).IsEqual(string.Join(",", RopeBenchmarkCsv.ConfigColumns));
        AssertThat(RopeBenchmarkCsv.ConfigHeader.Split(',').Length).IsEqual(RopeBenchmarkCsv.ConfigColumns.Count);
        AssertThat(new HashSet<string>(RopeBenchmarkCsv.ConfigColumns).Count).IsEqual(RopeBenchmarkCsv.ConfigColumns.Count);
        AssertThat(RopeBenchmarkCsv.ConfigColumns.Contains("run_headless")).IsTrue();
        AssertThat(RopeBenchmarkCsv.ConfigColumns.Contains("run_is_profiling")).IsTrue();
        AssertThat(RopeBenchmarkCsv.CompactHeader.Split(',').Length).IsEqual(8);
        AssertThat(RopeBenchmarkCsv.Header.Contains(' ')).IsFalse();
        AssertThat(RopeBenchmarkCsv.ConfigHeader.Contains(' ')).IsFalse();
    }

    [TestCase]
    public void ACaseRowCarriesItsIdentityAndMetrics()
    {
        var row = RopeBenchmarkCsv.Row(BenchmarkFixtures.CreateSummary());

        AssertThat(CsvCell(row, RopeBenchmarkCsv.Columns, "sweep_case")).IsEqual("1");
        AssertThat(CsvCell(row, RopeBenchmarkCsv.Columns, "rig_ropes")).IsEqual("2");
        AssertThat(CsvCell(row, RopeBenchmarkCsv.Columns, "rig_particles")).IsEqual("4");
        AssertThat(CsvCell(row, RopeBenchmarkCsv.Columns, "case_reports")).IsEqual("3");
        AssertThat(CsvCell(row, RopeBenchmarkCsv.Columns, "case_frames")).IsEqual("240");
        AssertThat(CsvCell(row, RopeBenchmarkCsv.Columns, "case_ticks")).IsEqual("242");
        AssertThat(CsvCell(row, RopeBenchmarkCsv.Columns, "case_seconds")).IsEqual("4.125");
        AssertThat(CsvCell(row, RopeBenchmarkCsv.Columns, "case_steps")).IsEqual("14400");
        AssertThat(CsvCell(row, RopeBenchmarkCsv.Columns, "case_step_median_us")).IsEqual("123.456");
        AssertThat(CsvCell(row, RopeBenchmarkCsv.Columns, "case_step_min_us")).IsEqual("101.111");
        AssertThat(CsvCell(row, RopeBenchmarkCsv.Columns, "case_step_max_us")).IsEqual("151.222");
        AssertThat(CsvCell(row, RopeBenchmarkCsv.Columns, "case_step_p95_us")).IsEqual("141.333");
        AssertThat(CsvCell(row, RopeBenchmarkCsv.Columns, "case_step_p99_us")).IsEqual("146.444");
        AssertThat(CsvCell(row, RopeBenchmarkCsv.Columns, "case_field_median_ms")).IsEqual("0.750");
        AssertThat(CsvCell(row, RopeBenchmarkCsv.Columns, "case_field_min_ms")).IsEqual("0.511");
        AssertThat(CsvCell(row, RopeBenchmarkCsv.Columns, "case_field_max_ms")).IsEqual("1.011");
        AssertThat(CsvCell(row, RopeBenchmarkCsv.Columns, "case_tick_median_ms")).IsEqual("1.500");
        AssertThat(CsvCell(row, RopeBenchmarkCsv.Columns, "case_tick_min_ms")).IsEqual("0.501");
        AssertThat(CsvCell(row, RopeBenchmarkCsv.Columns, "case_tick_max_ms")).IsEqual("2.502");
        AssertThat(CsvCell(row, RopeBenchmarkCsv.Columns, "case_tick_p95_ms")).IsEqual("1.601");
        AssertThat(CsvCell(row, RopeBenchmarkCsv.Columns, "case_tick_p99_ms")).IsEqual("1.702");
    }

    [TestCase]
    public void AConfigurationRowCarriesEveryRunSweepAndRigColumn()
    {
        var rig = AutoFree(BenchmarkFixtures.CreateRig());
        var row = RopeBenchmarkCsv.ConfigRow(BenchmarkFixtures.CreateSummary(), BenchmarkFixtures.CreateRun(), rig);
        var columns = RopeBenchmarkCsv.ConfigColumns;

        AssertThat(CsvCell(row, columns, "run_addon_version")).IsEqual("1.2.3");
        AssertThat(CsvCell(row, columns, "run_commit")).IsEqual("0123456789abcdef");
        AssertThat(CsvCell(row, columns, "run_engine_version")).IsEqual(RopeBenchmarkEnvironment.Version);
        AssertThat(CsvCell(row, columns, "run_os")).IsEqual(RopeBenchmarkEnvironment.Os);
        AssertThat(CsvCell(row, columns, "run_cpu")).IsEqual(RopeBenchmarkEnvironment.Cpu);
        AssertThat(CsvCell(row, columns, "run_build")).IsEqual(RopeBenchmarkEnvironment.Build);
        AssertThat(CsvCell(row, columns, "run_headless")).IsEqual("True");
        AssertThat(CsvCell(row, columns, "run_is_profiling")).IsEqual("False");
        AssertThat(CsvCell(row, columns, "run_output")).IsEqual("Sweep");
        AssertThat(CsvCell(row, columns, "run_timestamp_utc")).IsEqual("2026-01-01T00:00:00.0000000Z");
        AssertThat(CsvCell(row, columns, "run_sample_frames")).IsEqual("10");
        AssertThat(CsvCell(row, columns, "run_warmup_windows")).IsEqual("0");
        AssertThat(CsvCell(row, columns, "run_repeats")).IsEqual("1");
        AssertThat(CsvCell(row, columns, "run_target_tick_ms")).IsEqual("16.667");
        AssertThat(CsvCell(row, columns, "run_physics_ticks")).IsEqual("60");
        AssertThat(CsvCell(row, columns, "run_frame_pacing")).IsEqual("Uncapped");
        AssertThat(CsvCell(row, columns, "run_vsync")).IsEqual("headless");
        AssertThat(CsvCell(row, columns, "run_max_fps")).IsEqual("0");
        AssertThat(CsvCell(row, columns, "run_renderer")).IsEqual("forward_plus");
        AssertThat(CsvCell(row, columns, "run_gpu")).IsEqual("GPU, Inc.");
        AssertThat(CsvCell(row, columns, "run_window_width")).IsEqual("1152");
        AssertThat(CsvCell(row, columns, "run_window_height")).IsEqual("648");
        AssertThat(CsvCell(row, columns, "sweep_cases")).IsEqual("2");
        AssertThat(CsvCell(row, columns, "sweep_reports_per_case")).IsEqual("3");
        AssertThat(CsvCell(row, columns, "sweep_rope_counts")).IsEqual("2");
        AssertThat(CsvCell(row, columns, "sweep_particle_counts")).IsEqual("4");
        AssertThat(CsvCell(row, columns, "rig_width")).IsEqual("12.500");
        AssertThat(CsvCell(row, columns, "rig_depth")).IsEqual("13.500");
        AssertThat(CsvCell(row, columns, "rig_padding")).IsEqual("0.500");
        AssertThat(CsvCell(row, columns, "rig_anchor")).IsEqual("2.500");
        AssertThat(CsvCell(row, columns, "rig_gap")).IsEqual("0.800");
        AssertThat(CsvCell(row, columns, "rig_rope_width")).IsEqual("0.120");
        AssertThat(CsvCell(row, columns, "rig_subdivision_lod_distance")).IsEqual("9.500");
        AssertThat(CsvCell(row, columns, "rig_rope_texture")).IsEqual("True");
        AssertThat(CsvCell(row, columns, "rig_mesh")).IsEqual("Tube");
        AssertThat(CsvCell(row, columns, "rig_render")).IsEqual("Process");
        AssertThat(CsvCell(row, columns, "rig_collision")).IsEqual("None");
        AssertThat(CsvCell(row, columns, "rig_collision_type")).IsEqual("All");
        AssertThat(CsvCell(row, columns, "rig_self_collision")).IsEqual("True");
        AssertThat(CsvCell(row, columns, "rig_radius")).IsEqual("0.200");
        AssertThat(CsvCell(row, columns, "rig_stiffness")).IsEqual("0.600");
        AssertThat(CsvCell(row, columns, "rig_passes")).IsEqual("3");
        AssertThat(CsvCell(row, columns, "rig_damping")).IsEqual("1.500");
        AssertThat(CsvCell(row, columns, "rig_length")).IsEqual("4.500");
        AssertThat(CsvCell(row, columns, "rig_box_size")).IsEqual("0.700");
        AssertThat(CsvCell(row, columns, "rig_preprocess")).IsEqual("25");
        AssertThat(CsvCell(row, columns, "rig_dynamic_bodies")).IsEqual("3");
        AssertThat(CsvCell(row, columns, "rig_max_hits")).IsEqual("5");
        AssertThat(CsvCell(row, columns, "rig_simulation_behavior")).IsEqual("Editor");
        AssertThat(CsvCell(row, columns, "rig_visible_on_screen_notifier")).IsEqual("False");
        AssertThat(CsvCell(row, columns, "rig_disabled_when_invisible")).IsEqual("False");
    }

    [TestCase]
    public void TheConfigurationRowWritesTheProfilingFlagBothWays()
    {
        var rig = AutoFree(BenchmarkFixtures.CreateRig());
        var summary = BenchmarkFixtures.CreateSummary();

        foreach (var isProfiling in new[] { false, true })
        {
            var row = RopeBenchmarkCsv.ConfigRow(summary, BenchmarkFixtures.CreateRun(isProfiling), rig);

            AssertThat(CsvCell(row, RopeBenchmarkCsv.ConfigColumns, "run_is_profiling")).IsEqual(isProfiling ? "True" : "False");
            AssertThat(CsvCell(row, RopeBenchmarkCsv.ConfigColumns, "run_headless")).IsEqual("True");
        }
    }

    [TestCase]
    public void AConfigurationCellWithASeparatorIsQuoted()
    {
        var rig = AutoFree(BenchmarkFixtures.CreateRig());
        var gpu = "GPU, \"Pro\"\nLine";
        var row = RopeBenchmarkCsv.ConfigRow(BenchmarkFixtures.CreateSummary(), BenchmarkFixtures.CreateRun(gpu: gpu), rig);

        AssertThat(CsvCell(row, RopeBenchmarkCsv.ConfigColumns, "run_gpu")).IsEqual(gpu);
        AssertThat(CsvCell(row, RopeBenchmarkCsv.ConfigColumns, "rig_mesh")).IsEqual("Tube");
    }

    [TestCase]
    public void TheCompactRowHoldsOneCellPerConsoleColumn()
    {
        var row = RopeBenchmarkCsv.CompactRow(BenchmarkFixtures.CreateSummary());
        var columns = RopeBenchmarkCsv.CompactHeader.Split(',');

        AssertThat(row.Split(',').Length).IsEqual(8);
        AssertThat(CsvCell(row, columns, "ropes")).IsEqual("2");
        AssertThat(CsvCell(row, columns, "particles")).IsEqual("4");
        AssertThat(CsvCell(row, columns, "reports")).IsEqual("3");
        AssertThat(CsvCell(row, columns, "step_median_us")).IsEqual("123.456");
        AssertThat(CsvCell(row, columns, "step_p95_us")).IsEqual("141.333");
        AssertThat(CsvCell(row, columns, "field_median_ms")).IsEqual("0.750");
        AssertThat(CsvCell(row, columns, "tick_p95_ms")).IsEqual("1.601");
        AssertThat(CsvCell(row, columns, "steps")).IsEqual("14400");
    }

    [TestCase]
    public void AConfigurationSidecarSitsBesideTheCaseCsv()
    {
        AssertThat(RopeBenchmarkCsv.ConfigPath("res://.temp/x.csv")).IsEqual("res://.temp/x-config.csv");
        AssertThat(RopeBenchmarkCsv.ConfigPath("user://.temp/x.csv")).IsEqual("user://.temp/x-config.csv");
        AssertThat(RopeBenchmarkCsv.ConfigPath(string.Empty)).IsEmpty();
    }

    #region Utility

    /// <summary> The cell under <paramref name="column"/> in a CSV row, which handles the quoting the GPU cell needs.</summary>
    private static string CsvCell(string row, IReadOnlyList<string> columns, string column)
    {
        var cells = CsvCells(row);
        var index = -1;

        for (var i = 0; i < columns.Count; i++)
        {
            if (columns[i] == column)
            {
                index = i;
                break;
            }
        }

        AssertThat(index >= 0).IsTrue();
        AssertThat(cells.Count).IsEqual(columns.Count);

        return cells[index];
    }

    private static List<string> CsvCells(string row)
    {
        var cells = new List<string>();
        var cell = new StringBuilder();
        var quoted = false;

        for (var i = 0; i < row.Length; i++)
        {
            var character = row[i];

            if (quoted)
            {
                if (character == '"' && i + 1 < row.Length && row[i + 1] == '"')
                {
                    cell.Append('"');
                    i++;
                }
                else if (character == '"')
                {
                    quoted = false;
                }
                else
                {
                    cell.Append(character);
                }
            }
            else if (character == '"')
            {
                quoted = true;
            }
            else if (character == ',')
            {
                cells.Add(cell.ToString());
                cell.Clear();
            }
            else
            {
                cell.Append(character);
            }
        }

        cells.Add(cell.ToString());

        return cells;
    }

    #endregion
}
