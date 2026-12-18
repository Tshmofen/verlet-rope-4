using GdUnit4;
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using VerletRope4.Benchmark.Measurement.Cases;
using VerletRope4.Benchmark.Measurement.Rig;
using VerletRope4.Benchmark.Measurement.Sampling;
using VerletRope4.Benchmark.Measurement.Statistics;
using VerletRope4.Benchmark.Nodes;
using VerletRope4.Benchmark.Panel;
using VerletRope4.Benchmark.Report.Csv;
using VerletRope4.Benchmark.Report.Json;
using VerletRope4.Benchmark.Report.Output;
using VerletRope4.Benchmark.Report.Styling;
using VerletRope4.Benchmark.Report.Text;
using VerletRope4.Data;
using VerletRope4.Profiling;
using static GdUnit4.Assertions;

namespace VerletRope4.Tests.Unit;

/// <summary> The count lists, the write paths, the CSV row and the JSON object a sweep result is written as. </summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class BenchmarkOutputTest
{
    [TestCase]
    public void CountsParseWithinTheirRange()
    {
        AssertThat(RopeBenchmarkCounts.TryParse("8, 16, 32", 1, 200, out var counts)).IsTrue();

        AssertThat(counts.Length).IsEqual(3);
        AssertThat(counts[0]).IsEqual(8);
        AssertThat(counts[1]).IsEqual(16);
        AssertThat(counts[2]).IsEqual(32);
    }

    [TestCase]
    public void ACountOutsideTheRangeIsRejected()
    {
        AssertThat(RopeBenchmarkCounts.TryParse("0", 1, 200, out _)).IsFalse();
        AssertThat(RopeBenchmarkCounts.TryParse("201", 1, 200, out _)).IsFalse();
        AssertThat(RopeBenchmarkCounts.TryParse("a", 1, 200, out _)).IsFalse();
        AssertThat(RopeBenchmarkCounts.TryParse(null, 1, 200, out _)).IsFalse();
    }

    [TestCase]
    public void NullCountsAreNotUsable()
    {
        AssertThat(RopeBenchmarkCounts.IsUsable(null, 1, 200)).IsFalse();
        AssertThat(RopeBenchmarkCounts.Describe(null)).IsEmpty();
    }

    [TestCase]
    public void TheHighestCountOfTheRangeIsUsable()
    {
        AssertThat(RopeBenchmarkCounts.IsUsable([200], 1, 200)).IsTrue();
    }

    [TestCase]
    public void AResourcePathIsTriedAgainAtItsUserCopy()
    {
        var candidates = RopeBenchmarkFile.Candidates("res://.temp/x.json");

        AssertThat(candidates.Length).IsEqual(2);
        AssertThat(candidates[0]).IsEqual("res://.temp/x.json");
        AssertThat(candidates[1]).IsEqual("user://.temp/x.json");
    }

    [TestCase]
    public void AUserPathIsItsOwnOnlyCandidate()
    {
        AssertThat(RopeBenchmarkFile.Candidates("user://.temp/x.json").Length).IsEqual(1);
    }

    [TestCase]
    public void AnEmptyPathHasNoCandidate()
    {
        AssertThat(RopeBenchmarkFile.Candidates(string.Empty).Length).IsEqual(0);
    }

    [TestCase]
    public void TheFourConstraintPhasesShareOneGroup()
    {
        foreach (var phase in RopeBenchmarkPhaseInfo.Constraints)
        {
            AssertThat(RopeBenchmarkPhaseInfo.ParentName(phase)).IsEqual("Constraints");
        }
    }

    [TestCase]
    public void APhaseThatIsItsOwnRowHasNoGroup()
    {
        AssertThat(RopeBenchmarkPhaseInfo.ParentName(RopePhase.Total)).IsEmpty();
        AssertThat(RopeBenchmarkPhaseInfo.ParentName(RopePhase.Forces)).IsEmpty();
        AssertThat(RopeBenchmarkPhaseInfo.ParentName(RopePhase.Verlet)).IsEmpty();
        AssertThat(RopeBenchmarkPhaseInfo.ParentName(RopePhase.Draw)).IsEmpty();
    }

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
    public void AFoldedCaseMediansTheStatisticsOfItsWindows()
    {
        var summary = FoldCase();

        AssertThat(summary.Step.Median).IsEqualApprox(150.0, 0.0001);
        AssertThat(summary.Step.Min).IsEqualApprox(100.0, 0.0001);
        AssertThat(summary.Step.Max).IsEqualApprox(200.0, 0.0001);
        AssertThat(summary.Step.P95).IsEqualApprox(200.0, 0.0001);
        AssertThat(summary.Step.P99).IsEqualApprox(230.0, 0.0001);

        AssertThat(summary.Field.Median).IsEqualApprox(0.5, 0.0001);
        AssertThat(summary.Field.Min).IsEqualApprox(0.4, 0.0001);
        AssertThat(summary.Field.Max).IsEqualApprox(0.6, 0.0001);
        AssertThat(summary.Field.P95).IsEqual(0.0);
        AssertThat(summary.Field.P99).IsEqual(0.0);

        AssertThat(summary.Tick.Median).IsEqualApprox(1.5, 0.0001);
        AssertThat(summary.Tick.Min).IsEqualApprox(1.0, 0.0001);
        AssertThat(summary.Tick.Max).IsEqualApprox(2.0, 0.0001);
        AssertThat(summary.Tick.P95).IsEqualApprox(2.0, 0.0001);
        AssertThat(summary.Tick.P99).IsEqualApprox(2.3, 0.0001);
    }

    [TestCase]
    public void AFoldedCaseCopiesItsCountsAndKeepsOneReport()
    {
        var summary = FoldCase();

        AssertThat(summary.Ropes).IsEqual(2);
        AssertThat(summary.Particles).IsEqual(4);
        AssertThat(summary.RopeCounts.Length).IsEqual(1);
        AssertThat(summary.RopeCounts[0]).IsEqual(2);
        AssertThat(summary.ParticleCounts.Length).IsEqual(1);
        AssertThat(summary.ParticleCounts[0]).IsEqual(4);
        AssertThat(summary.ReportsPerCase).IsEqual(1);
    }

    [TestCase]
    public void TheCsvNamesEveryCellItWrites()
    {
        AssertThat(RopeBenchmarkCsv.Columns.Length).IsEqual(21);
        AssertThat(RopeBenchmarkCsv.Header.Split(',').Length).IsEqual(21);
        AssertThat(RopeBenchmarkCsv.Header.Contains(' ')).IsFalse();
        AssertThat(RopeBenchmarkCsv.ConfigColumns.Length).IsEqual(48);
        AssertThat(RopeBenchmarkCsv.ConfigHeader.Split(',').Length).IsEqual(48);
        AssertThat(RopeBenchmarkCsv.ConfigHeader.Contains(' ')).IsFalse();
        AssertThat(RopeBenchmarkCsv.CompactHeader.Split(',').Length).IsEqual(8);
    }

    [TestCase]
    public void TheReportHeaderLeadsWithTheAddonVersionAndBuildCommit()
    {
        var header = RopeBenchmarkReportText.ComposePlaceholder(1)[0].Plain;
        var commit = RopeBenchmarkEnvironment.Commit;
        var shortCommit = commit.Length > 7 ? commit[..7] : commit;

        AssertThat(header.StartsWith(
            $"VerletRope {RopeBenchmarkEnvironment.AddonVersion} ({shortCommit}) benchmark | "
            + $"Godot {RopeBenchmarkEnvironment.Version} | {RopeBenchmarkEnvironment.Os}",
            StringComparison.Ordinal
        )).IsTrue();
    }

    [TestCase]
    public void ACaseRowCarriesItsIdentityAndMetrics()
    {
        var row = RopeBenchmarkCsv.Row(CreateSummary());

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
    public void AConfigurationRowCarriesTheRunTheSweepAndTheRig()
    {
        var row = RopeBenchmarkCsv.ConfigRow(CreateSummary(), CreateRun(), null);

        AssertThat(CsvCell(row, RopeBenchmarkCsv.ConfigColumns, "run_output")).IsEqual("Sweep");
        AssertThat(CsvCell(row, RopeBenchmarkCsv.ConfigColumns, "run_commit")).IsEqual("0123456789abcdef");
        AssertThat(CsvCell(row, RopeBenchmarkCsv.ConfigColumns, "run_gpu")).IsEqual("GPU, Inc.");
        AssertThat(CsvCell(row, RopeBenchmarkCsv.ConfigColumns, "sweep_reports_per_case")).IsEqual("3");
    }

    [TestCase]
    public void EveryRowNamesEveryColumnItWrites()
    {
        var caseRow = RopeBenchmarkCsv.Row(CreateSummary());
        var configRow = RopeBenchmarkCsv.ConfigRow(CreateSummary(), CreateRun("GPU"), null);

        AssertThat(caseRow.Split(',').Length).IsEqual(RopeBenchmarkCsv.Columns.Length);
        AssertThat(configRow.Split(',').Length).IsEqual(RopeBenchmarkCsv.ConfigColumns.Length);
    }

    [TestCase]
    public void AConfigurationSidecarSitsBesideTheCaseCsv()
    {
        AssertThat(RopeBenchmarkCsv.ConfigPath("res://.temp/x.csv")).IsEqual("res://.temp/x-config.csv");
        AssertThat(RopeBenchmarkCsv.ConfigPath("user://.temp/x.csv")).IsEqual("user://.temp/x-config.csv");
        AssertThat(RopeBenchmarkCsv.ConfigPath(string.Empty)).IsEmpty();
    }

    [TestCase]
    public void TheCompactRowHoldsOneCellPerConsoleColumn()
    {
        var row = RopeBenchmarkCsv.CompactRow(CreateSummary());
        var columns = RopeBenchmarkCsv.CompactHeader.Split(',');

        AssertThat(row.Split(',').Length).IsEqual(8);
        AssertThat(CsvCell(row, columns, "reports")).IsEqual("3");
        AssertThat(CsvCell(row, columns, "step_median_us")).IsEqual("123.456");
        AssertThat(CsvCell(row, columns, "field_median_ms")).IsEqual("0.750");
        AssertThat(CsvCell(row, columns, "tick_p95_ms")).IsEqual("1.601");
        AssertThat(CsvCell(row, columns, "steps")).IsEqual("14400");
    }

    [TestCase]
    public void ACaseObjectCarriesTheRunTheSweepAndItsMetrics()
    {
        var json = JsonNode.Parse(RopeBenchmarkJson.DescribeCase(CreateSummary(), null, CreateRun()));

        AssertThat(json["schema"].GetValue<int>()).IsEqual(2);
        AssertThat(json["run"]["addon_version"].GetValue<string>()).IsEqual("1.2.3");
        AssertThat(json["run"]["commit"].GetValue<string>()).IsEqual("0123456789abcdef");
        AssertThat(json["run"]["frame_pacing"].GetValue<string>()).IsEqual("Uncapped");
        AssertThat(json["run"]["sample_frames"].GetValue<int>()).IsEqual(10);
        AssertThat(json["sweep"]["reports_per_case"].GetValue<int>()).IsEqual(3);
        AssertThat(json["case"]["reports"].GetValue<int>()).IsEqual(3);
        AssertThat(json["case"]["step"]["median_us"].GetValue<double>()).IsEqualApprox(123.456, 0.0001);
        AssertThat(json["case"]["field"]["median_ms"].GetValue<double>()).IsEqualApprox(0.75, 0.0001);
        AssertThat(json["case"]["tick"]["p95_ms"].GetValue<double>()).IsEqualApprox(1.601, 0.0001);
        AssertThat(json["rig"].AsObject().Count).IsEqual(0);
    }

    [TestCase]
    public void AWindowObjectCarriesItsWindowAndTheGroupOfEveryPhase()
    {
        var report = CreateReport(
            frames: 120,
            ticks: 120,
            steps: 2400,
            seconds: 2.0,
            fieldMilliseconds: 0.4,
            stepMean: 100.0,
            stepP95: 150.0,
            stepP99: 180.0,
            tickMean: 1.0,
            tickP95: 1.5,
            tickP99: 1.8);
        var json = JsonNode.Parse(RopeBenchmarkJson.Describe(report, null, CreateRun()));

        AssertThat(json["schema"].GetValue<int>()).IsEqual(2);
        AssertThat(json["run"]["output"].GetValue<string>()).IsEqual("Sweep");
        AssertThat(json["window"]["frames"].GetValue<int>()).IsEqual(120);
        AssertThat(json["phase_parents"]["Collision"].GetValue<string>()).IsEqual("Constraints");
        AssertThat(json["phase_parents"]["DynamicTracking"].GetValue<string>()).IsEqual("Constraints");
        AssertThat(json["phase_parents"]["Stiff"].GetValue<string>()).IsEqual("Constraints");
        AssertThat(json["phase_parents"]["SelfCollision"].GetValue<string>()).IsEqual("Constraints");
        AssertThat(json["phase_parents"].AsObject().Count).IsEqual(4);
        AssertThat(json["phases_us"]["Stiff"].GetValue<double>()).IsEqualApprox(1.0, 0.0001);
        AssertThat(RopeBenchmarkPhaseInfo.WireName(RopePhase.Stiff)).IsEqual("Stiff");
        AssertThat(RopeBenchmarkPhaseInfo.WireName(RopePhase.SelfCollision)).IsEqual("SelfCollision");
    }

    [TestCase]
    public void TheJsonFileKeepsTheArrayItsElementsAreAddedTo()
    {
        var path = $"user://.temp/verlet-rope-benchmark-{Guid.NewGuid():N}.json";

        try
        {
            using (var file = new RopeBenchmarkJsonFile())
            {
                AssertThat(file.Open(path)).IsTrue();
                file.Append(new JsonObject { ["case"] = 1 }.ToJsonString());
                file.Append(new JsonObject { ["case"] = 2 }.ToJsonString());
            }

            var array = JsonNode.Parse(FileAccess.GetFileAsString(path)).AsArray();

            AssertThat(array.Count).IsEqual(2);
            AssertThat(array[0]["case"].GetValue<int>()).IsEqual(1);
            AssertThat(array[1]["case"].GetValue<int>()).IsEqual(2);
        }
        finally
        {
            if (FileAccess.FileExists(path))
            {
                DirAccess.RemoveAbsolute(path);
            }
        }
    }

    [TestCase]
    public void APausedJsonFileResumesAtItsExistingTail()
    {
        var path = $"user://.temp/verlet-rope-benchmark-{Guid.NewGuid():N}.json";

        try
        {
            using (var file = new RopeBenchmarkJsonFile())
            {
                AssertThat(file.Open(path)).IsTrue();
                file.Append(new JsonObject { ["case"] = 1 }.ToJsonString());
                file.Pause();
                AssertThat(file.IsOpen).IsFalse();
                AssertThat(file.IsPaused).IsTrue();
                AssertThat(file.Resume()).IsTrue();
                file.Append(new JsonObject { ["case"] = 2 }.ToJsonString());
            }

            var array = JsonNode.Parse(FileAccess.GetFileAsString(path)).AsArray();

            AssertThat(array.Count).IsEqual(2);
            AssertThat(array[0]["case"].GetValue<int>()).IsEqual(1);
            AssertThat(array[1]["case"].GetValue<int>()).IsEqual(2);
        }
        finally
        {
            if (FileAccess.FileExists(path))
            {
                DirAccess.RemoveAbsolute(path);
            }
        }
    }

    [TestCase]
    public void APausedJsonFileDoesNotTruncateAFileThatChangedBeforeItResumes()
    {
        var path = $"user://.temp/verlet-rope-benchmark-{Guid.NewGuid():N}.json";

        try
        {
            using (var file = new RopeBenchmarkJsonFile())
            {
                AssertThat(file.Open(path)).IsTrue();
                file.Append(new JsonObject { ["case"] = 1 }.ToJsonString());
                file.Pause();
                var changed = new string('x', FileAccess.GetFileAsString(path).Length);

                using (var replacement = FileAccess.Open(path, FileAccess.ModeFlags.Write))
                {
                    replacement.StoreString(changed);
                }

                AssertThat(file.Resume()).IsFalse();
                AssertThat(FileAccess.GetFileAsString(path)).IsEqual(changed);
            }
        }
        finally
        {
            if (FileAccess.FileExists(path))
            {
                DirAccess.RemoveAbsolute(path);
            }
        }
    }

    [TestCase]
    public void PathsThatMayShareAFileCollideWithinTheirFallbacks()
    {
        AssertThat(RopeBenchmarkFile.Collides("res://.temp/result.json", "user://.temp/result.json")).IsTrue();
        AssertThat(RopeBenchmarkFile.Collides("res://.temp/./result.json", "res://.temp/result.json")).IsTrue();
        AssertThat(RopeBenchmarkFile.Collides("res://.temp/result.json", "res://.temp/other.json")).IsFalse();
        AssertThat(RopeBenchmarkFile.Collides(string.Empty, "user://.temp/result.json")).IsFalse();
        AssertThat(RopeBenchmarkFile.Collides("res://.temp/result.json", string.Empty)).IsFalse();

        var sameName = RopeBenchmarkFile.Collides("res://.temp/Result.json", "res://.temp/result.json");
        AssertThat(sameName).IsEqual(OperatingSystem.IsWindows());
    }

    [TestCase]
    public async Task SettingsWithoutASweepKeepsItsStatusAndActionsUsable()
    {
        var root = new Node { Name = "Benchmark" };
        root.AddChild(new RopeBenchmarkRig { Name = "Ropes" });
        root.AddChild(new RopeBenchmarkHud { Name = "Hud" });
        root.AddChild(new RopeBenchmarkRunner { Name = "Runner" });
        root.AddChild(new RopeBenchmarkSettings { Name = "Settings" });
        var runner = root.GetNode<RopeBenchmarkRunner>("Runner");

        ISceneRunner.Load(root);
        await root.ToSignal(root.GetTree(), SceneTree.SignalName.ProcessFrame);

        var status = root.GetNode<Label>("Settings/Panel/Window/Footer/Status");
        var sweepButton = root.GetNode<Button>("Settings/Panel/Window/Footer/Actions/Sweep");
        var compareButton = root.GetNode<Button>("Settings/Panel/Window/Footer/Compare/Compare");

        AssertThat(status.Text).IsEqual("Sweep node not connected");
        AssertThat(sweepButton.Disabled).IsTrue();
        AssertThat(compareButton.Disabled).IsTrue();

        runner.CaptureBaseline();

        AssertThat(status.Text).IsEqual("Baseline set | Sweep node not connected");
        AssertThat(compareButton.Disabled).IsFalse();
    }

    [TestCase]
    public async Task SettingsLinksThePerformanceGuide()
    {
        var root = new Node { Name = "Benchmark" };
        root.AddChild(new RopeBenchmarkRig { Name = "Ropes" });
        root.AddChild(new RopeBenchmarkHud { Name = "Hud" });
        root.AddChild(new RopeBenchmarkSettings { Name = "Settings" });

        ISceneRunner.Load(root);
        await root.ToSignal(root.GetTree(), SceneTree.SignalName.ProcessFrame);

        var guide = root.GetNode<LinkButton>("Settings/Panel/Window/Header/Guide");

        AssertThat(guide.Text).IsEqual("Performance guide");
        AssertThat(guide.Uri).IsEqual("https://github.com/Tshmofen/verlet-rope-4/wiki/Guide-%E2%80%90-Performance");
    }

    [TestCase]
    public async Task SettingsKeepsItsResultSlotClosedUntilARunCompletes()
    {
        var root = new Node { Name = "Benchmark" };
        root.AddChild(new RopeBenchmarkRig { Name = "Ropes" });
        root.AddChild(new RopeBenchmarkHud { Name = "Hud" });
        root.AddChild(new RopeBenchmarkSweep { Name = "Sweep" });
        root.AddChild(new RopeBenchmarkRunner { Name = "Runner" });
        root.AddChild(new RopeBenchmarkSettings { Name = "Settings" });

        ISceneRunner.Load(root);
        await root.ToSignal(root.GetTree(), SceneTree.SignalName.ProcessFrame);

        var results = root.GetNode<Control>("Settings/Results");
        var resultsButton = root.GetNode<Button>("Settings/Panel/Window/Footer/Result/Results");
        var summary = root.GetNode<Label>("Settings/Panel/Window/Footer/Result/Summary");

        AssertThat(results.Visible).IsFalse();
        AssertThat(resultsButton.Disabled).IsTrue();
        AssertThat(summary.Text).IsEqual("No results yet");
    }

    [TestCase]
    public async Task SettingsTooltipsExplainEveryControl()
    {
        var root = new Node { Name = "Benchmark" };
        root.AddChild(new RopeBenchmarkRig { Name = "Ropes" });
        root.AddChild(new RopeBenchmarkHud { Name = "Hud" });
        root.AddChild(new RopeBenchmarkSweep { Name = "Sweep" });
        root.AddChild(new RopeBenchmarkRunner { Name = "Runner" });
        root.AddChild(new RopeBenchmarkSettings { Name = "Settings" });

        ISceneRunner.Load(root);
        await root.ToSignal(root.GetTree(), SceneTree.SignalName.ProcessFrame);

        var rows = root.GetNode("Settings/Panel/Window/Scroll/Rows");

        AssertThat(rows.GetNodeOrNull<SpinBox>("Quit after")).IsNull();
        AssertThat(rows.GetNode<SpinBox>("Warmup").TooltipText).IsEqual("Number of measurement windows skipped before the first report.");
        AssertThat(rows.GetNode<SpinBox>("Frames").TooltipText).IsEqual("Frames in each measurement window.");
        AssertThat(rows.GetNode<SpinBox>("Target tick").TooltipText).IsEqual("Budget in milliseconds used by Field and Limit; 0 follows the physics rate.");
        AssertThat(rows.GetNode<Button>("Printing").TooltipText).IsEqual("Also print each report to the output console.");
        AssertThat(rows.GetNode<OptionButton>("Output").TooltipText).IsEqual(
            "Files written: Off writes nothing; Run writes one JSON object per window; Sweep writes JSON and CSV per case when a sweep runs."
        );
        AssertThat(rows.GetNode<LineEdit>("RopeCounts").TooltipText).IsEqual("Comma-separated rope counts to measure, from 1 to 200.");
        AssertThat(rows.GetNode<LineEdit>("ParticleCounts").TooltipText).IsEqual("Comma-separated particle counts to measure, from 3 to 100.");
        AssertThat(rows.GetNode<SpinBox>("Threshold").TooltipText).IsEqual("Percentage change a comparison must exceed to call it faster or slower.");
        AssertThat(rows.GetNode<SpinBox>("Ref width").TooltipText).IsEqual("Viewport width in pixels that Font size is designed for.");
        AssertThat(root.GetNode<Button>("Settings/Panel/Window/Footer/Actions/Default").TooltipText).IsEqual("Restore the scene's starting values and apply them immediately.");
        AssertThat(root.GetNode<Button>("Settings/Panel/Window/Footer/Compare/Set base").TooltipText).IsEqual("Save the applied rig as the baseline for Compare; measurement settings are shared.");
        AssertThat(root.GetNode<Button>("Settings/Panel/Window/Footer/Compare/Compare").TooltipText).IsEqual("Compare the applied rig with the saved baseline; set a baseline first.");

        var inputs = rows.GetChildren().OfType<Control>()
            .Where(control => control is SpinBox or OptionButton or LineEdit or Button)
            .ToList();
        AssertThat(inputs.Count).IsEqual(41);

        foreach (var input in inputs)
        {
            AssertThat(string.IsNullOrEmpty(input.TooltipText)).IsFalse();
        }

        var buttons = new[]
        {
            "Settings/Panel/Window/Header/Guide",
            "Settings/Panel/Window/Footer/Apply",
            "Settings/Panel/Window/Footer/Actions/Rebuild",
            "Settings/Panel/Window/Footer/Actions/Default",
            "Settings/Panel/Window/Footer/Actions/Sweep",
            "Settings/Panel/Window/Footer/Compare/Set base",
            "Settings/Panel/Window/Footer/Compare/Compare",
            "Settings/Panel/Window/Footer/Result/Results",
            "Settings/Panel/Window/Footer/Keys/Quit",
            "Hud/Report/Window/Copy",
            "Settings/Results/Window/Actions/Copy",
            "Settings/Results/Window/Actions/Close"
        };

        foreach (var button in buttons)
        {
            AssertThat(string.IsNullOrEmpty(root.GetNode<BaseButton>(button).TooltipText)).IsFalse();
        }

        foreach (var name in new[] { "JsonPath", "CsvPath", "ResultPath" })
        {
            var field = rows.GetNode<LineEdit>(name);
            var path = $"res://.temp/{name}-{new string('x', 64)}.json";
            field.Text = path;
            field.EmitSignal(LineEdit.SignalName.TextChanged, field.Text);

            AssertThat(field.TooltipText.EndsWith(path, StringComparison.Ordinal)).IsTrue();
        }
    }

    [TestCase]
    public void DisplayLayoutsFitAtEverySupportedWidth()
    {
        var settings = new[]
        {
            (FontSize: 10, ReferenceWidth: 1536),
            (FontSize: 10, ReferenceWidth: 3840),
            (FontSize: 20, ReferenceWidth: 1536),
            (FontSize: 20, ReferenceWidth: 3840),
            (FontSize: 20, ReferenceWidth: 1024),
            (FontSize: 48, ReferenceWidth: 640)
        };
        var viewports = new[]
        {
            new Vector2(800.0f, 648.0f),
            new Vector2(1152.0f, 648.0f),
            new Vector2(1920.0f, 1080.0f),
            new Vector2(2560.0f, 1440.0f)
        };

        foreach (var viewport in viewports)
        {
            foreach (var (fontSize, referenceWidth) in settings)
            {
                var layout = RopeBenchmarkTheme.MeasureLayout(fontSize, referenceWidth, viewport);
                var context = $"font {fontSize} at reference width {referenceWidth} in a {viewport.X}x{viewport.Y} viewport";

                AssertThat(layout.FontSize).AppendFailureMessage(context).IsGreaterEqual(1);
                AssertThat(layout.SettingsLeft).AppendFailureMessage(context).IsGreaterEqual(layout.Margin);
                AssertThat(layout.ReportLeft - (layout.SettingsLeft + layout.SettingsWidth)).AppendFailureMessage(context).IsGreaterEqual(layout.Margin);
                AssertThat(layout.ReportLeft + layout.ReportWidth).AppendFailureMessage(context).IsLessEqual(viewport.X);
            }
        }
    }

    [TestCase]
    public void DisplayLayoutCapsDenseValuesToTheDefaultFit()
    {
        var viewport = new Vector2(1152.0f, 648.0f);
        var defaults = RopeBenchmarkTheme.MeasureLayout(20, 1536, viewport);
        var dense = RopeBenchmarkTheme.MeasureLayout(20, 1024, viewport);

        AssertThat(defaults.FontSize).IsEqual(15);
        AssertThat(dense.FontSize).IsEqual(defaults.FontSize);
        AssertThat(dense.Margin).IsEqual(defaults.Margin);
        AssertThat(dense.Padding).IsEqual(defaults.Padding);
        AssertThat(dense.SettingsLeft).IsEqual(defaults.SettingsLeft);
        AssertThat(dense.ReportLeft).IsEqual(defaults.ReportLeft);
        AssertThat(RopeBenchmarkTheme.MeasureLayout(10, 1536, viewport).FontSize).IsEqual(10);
        AssertThat(RopeBenchmarkTheme.MinimumViewportWidth()).IsLessEqual(800);
    }

    [TestCase]
    public async Task ApplyingDisplaySettingsRefitsEveryWindow()
    {
        var root = new Node { Name = "Benchmark" };
        root.AddChild(new RopeBenchmarkRig { Name = "Ropes" });
        root.AddChild(new RopeBenchmarkHud { Name = "Hud" });
        root.AddChild(new RopeBenchmarkSweep { Name = "Sweep" });
        root.AddChild(new RopeBenchmarkRunner { Name = "Runner" });
        root.AddChild(new RopeBenchmarkSettings { Name = "Settings" });

        ISceneRunner.Load(root);
        await root.ToSignal(root.GetTree(), SceneTree.SignalName.ProcessFrame);

        var rows = root.GetNode("Settings/Panel/Window/Scroll/Rows");
        var fontSize = rows.GetNode<SpinBox>("Font size");
        var referenceWidth = rows.GetNode<SpinBox>("Ref width");
        var apply = root.GetNode<BaseButton>("Settings/Panel/Window/Footer/Apply");
        var settings = root.GetNode<Control>("Settings/Panel");
        var report = root.GetNode<Control>("Hud/Report");
        var results = root.GetNode<Control>("Settings/Results");
        var viewport = root.GetViewport().GetVisibleRect().Size;

        AssertThat(fontSize.MinValue).IsEqual(10.0);
        AssertThat(fontSize.MaxValue).IsEqual(20.0);
        AssertThat(referenceWidth.MinValue).IsEqual(1536.0);
        AssertThat(referenceWidth.MaxValue).IsEqual(3840.0);

        fontSize.Value = 10;
        apply.EmitSignal(BaseButton.SignalName.Pressed);
        for (var frame = 0; frame < 2; frame++)
        {
            await root.ToSignal(root.GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        var compact = RopeBenchmarkTheme.MeasureLayout(10, 1536, viewport);
        var settingsRect = settings.GetGlobalRect();
        var reportRect = report.GetGlobalRect();

        AssertThat(settings.GetThemeDefaultFontSize()).IsEqual(compact.FontSize);
        AssertThat(report.GetThemeDefaultFontSize()).IsEqual(compact.FontSize);
        AssertThat(results.GetThemeDefaultFontSize()).IsEqual(compact.FontSize);
        AssertThat(settingsRect.End.X).AppendFailureMessage(
            $"settings {settingsRect}, minimum {settings.GetCombinedMinimumSize()}, rows minimum {((Control)rows).GetCombinedMinimumSize()}; report {reportRect}, minimum {report.GetCombinedMinimumSize()}"
        ).IsLess(reportRect.Position.X);
        AssertThat(reportRect.End.X).IsLessEqual(viewport.X);

        fontSize.Value = 20;
        referenceWidth.Value = 3840;
        apply.EmitSignal(BaseButton.SignalName.Pressed);
        for (var frame = 0; frame < 2; frame++)
        {
            await root.ToSignal(root.GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        var sparse = RopeBenchmarkTheme.MeasureLayout(20, 3840, viewport);
        settingsRect = settings.GetGlobalRect();
        reportRect = report.GetGlobalRect();

        AssertThat(settings.GetThemeDefaultFontSize()).IsEqual(sparse.FontSize);
        AssertThat(report.GetThemeDefaultFontSize()).IsEqual(sparse.FontSize);
        AssertThat(results.GetThemeDefaultFontSize()).IsEqual(sparse.FontSize);
        AssertThat(settingsRect.End.X).AppendFailureMessage(
            $"settings {settingsRect}, minimum {settings.GetCombinedMinimumSize()}, rows minimum {((Control)rows).GetCombinedMinimumSize()}; report {reportRect}, minimum {report.GetCombinedMinimumSize()}"
        ).IsLess(reportRect.Position.X);
        AssertThat(reportRect.End.X).IsLessEqual(viewport.X);
    }

    [TestCase]
    public void TheRigClampsTheCountsItIsGiven()
    {
        var rig = AutoFree(new RopeBenchmarkRig());

        rig.RopeCount = 0;
        AssertThat(rig.RopeCount).IsEqual(1);

        rig.RopeCount = 999;
        AssertThat(rig.RopeCount).IsEqual(200);

        rig.SimulationParticles = 1;
        AssertThat(rig.SimulationParticles).IsEqual(3);

        rig.SimulationParticles = 999;
        AssertThat(rig.SimulationParticles).IsEqual(100);
    }

    [TestCase]
    public void ARigSnapshotWritesBackTheSettingsItCaptured()
    {
        var rig = AutoFree(new RopeBenchmarkRig());
        rig.FieldWidth = 12.5f;
        rig.FieldDepth = 13.5f;
        rig.FieldPadding = 0.5f;
        rig.AnchorHeight = 2.5f;
        rig.AnchorGap = 0.8f;
        rig.PreprocessIterations = 25;
        rig.RopeLength = 4.5f;
        rig.RopeWidth = 0.12f;
        rig.MeshType = RopeMeshType.Tube;
        rig.StiffnessIterations = 3;
        rig.Stiffness = 0.6f;
        rig.DampingFactor = 1.5f;
        rig.RenderMode = RopeRenderMode.Process;
        rig.IsSelfColliding = true;
        rig.SelfCollisionRadius = 0.2f;
        rig.CollisionBehavior = RopeCollisionBehavior.None;
        rig.CollisionType = RopeCollisionType.All;
        rig.MaxDynamicCollisions = 5;
        rig.DynamicBodyCount = 3;
        rig.DynamicBodySize = 0.7f;

        var expected = RopeBenchmarkRigSnapshot.Capture(rig);
        rig.FieldWidth = 20.0f;
        rig.MeshType = RopeMeshType.Ribbon;
        rig.RopeWidth = 0.07f;
        rig.DynamicBodyCount = 0;
        expected.Apply(rig);

        var actual = RopeBenchmarkRigSnapshot.Capture(rig);

        AssertThat(actual.FieldWidth).IsEqual(expected.FieldWidth);
        AssertThat(actual.FieldDepth).IsEqual(expected.FieldDepth);
        AssertThat(actual.FieldPadding).IsEqual(expected.FieldPadding);
        AssertThat(actual.AnchorHeight).IsEqual(expected.AnchorHeight);
        AssertThat(actual.AnchorGap).IsEqual(expected.AnchorGap);
        AssertThat(actual.FieldWidth).IsEqual(12.5f);
        AssertThat(actual.Mesh).IsEqual(RopeMeshType.Tube);
        AssertThat(actual.Render).IsEqual(RopeRenderMode.Process);
        AssertThat(actual.Collision).IsEqual(RopeCollisionBehavior.None);
        AssertThat(actual.CollisionType).IsEqual(RopeCollisionType.All);
        AssertThat(actual.IsSelfColliding).IsTrue();
        AssertThat(actual.SelfCollisionRadius).IsEqual(0.2f);
        AssertThat(actual.Stiffness).IsEqual(0.6f);
        AssertThat(actual.StiffnessIterations).IsEqual(3);
        AssertThat(actual.DampingFactor).IsEqual(1.5f);
        AssertThat(actual.Preprocess).IsEqual(25);
        AssertThat(actual.Length).IsEqual(4.5f);
        AssertThat(actual.RopeWidth).IsEqual(0.12f);
        AssertThat(actual.BoxSize).IsEqual(0.7f);
        AssertThat(actual.DynamicBodies).IsEqual(3);
        AssertThat(actual.MaxDynamicCollisions).IsEqual(5);
    }

    #region Utility

    /// <summary> Two windows of one case, whose means, tails and counts every folded value can be read off. </summary>
    private static RopeBenchmarkCaseSummary FoldCase()
    {
        return RopeBenchmarkCaseSummary.Create(
            [
                CreateReport(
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
                CreateReport(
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

    /// <summary> One window's report, with the statistics a case folds and the phase table every report carries. </summary>
    private static RopeBenchmarkReport CreateReport(
        int frames,
        int ticks,
        long steps,
        double seconds,
        double fieldMilliseconds,
        double stepMean,
        double stepP95,
        double stepP99,
        double tickMean,
        double tickP95,
        double tickP99)
    {
        return new RopeBenchmarkReport
        {
            Frames = frames,
            Ticks = ticks,
            Seconds = seconds,
            Steps = steps,
            FieldMillisecondsPerTick = fieldMilliseconds,
            Frame = new RopeBenchmarkSpread { Mean = 16.0, P50 = 16.0, P95 = 17.0, P99 = 18.0, Samples = frames },
            Step = new RopeBenchmarkSpread { Mean = stepMean, P50 = stepMean, P95 = stepP95, P99 = stepP99, Samples = (int)steps },
            Tick = new RopeBenchmarkSpread { Mean = tickMean, P50 = tickMean, P95 = tickP95, P99 = tickP99, Samples = ticks },
            PhaseMicroseconds = RopeBenchmarkPhaseInfo.All.ToDictionary(phase => phase, _ => 1.0)
        };
    }

    /// <summary> One folded case, with a distinct number in every metric the row and the object print. </summary>
    private static RopeBenchmarkCaseSummary CreateSummary()
    {
        return new RopeBenchmarkCaseSummary
        {
            Ropes = 2,
            Particles = 4,
            Reports = 3,
            Frames = 240,
            Ticks = 242,
            Seconds = 4.125,
            Steps = 14400,
            Step = new RopeBenchmarkCaseMetric { Median = 123.456, Min = 101.111, Max = 151.222, P95 = 141.333, P99 = 146.444 },
            Field = new RopeBenchmarkCaseMetric { Median = 0.75, Min = 0.511, Max = 1.011 },
            Tick = new RopeBenchmarkCaseMetric { Median = 1.5, Min = 0.501, Max = 2.502, P95 = 1.601, P99 = 1.702 },
            CaseNumber = 1,
            TotalCases = 2,
            ReportsPerCase = 3,
            RopeCounts = [2],
            ParticleCounts = [4]
        };
    }

    /// <summary> The run both outputs of a case name, with a GPU string that needs a quoted CSV cell. </summary>
    private static RopeBenchmarkRunInfo CreateRun(string gpu = "GPU, Inc.")
    {
        return new RopeBenchmarkRunInfo
        {
            AddonVersion = "1.2.3",
            Commit = "0123456789abcdef",
            TimestampUtc = "2026-01-01T00:00:00.0000000Z",
            Output = "Sweep",
            IsHeadless = true,
            SampleFrames = 10,
            WarmupWindows = 0,
            Repeats = 1,
            TargetTickMilliseconds = 16.667,
            PhysicsTicksPerSecond = 60,
            Vsync = "headless",
            FramePacing = "Uncapped",
            MaxFps = 0,
            Renderer = "forward_plus",
            Gpu = gpu,
            WindowWidth = 1152,
            WindowHeight = 648
        };
    }

    /// <summary> The cell under <paramref name="column"/> in a CSV row, which handles the quoting the GPU cell needs.</summary>
    private static string CsvCell(string row, string[] columns, string column)
    {
        var index = Array.IndexOf(columns, column);

        AssertThat(index >= 0).IsTrue();
        var cells = CsvCells(row);
        AssertThat(cells.Count).IsEqual(columns.Length);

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
