using GdUnit4;
using Godot;
using System;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using VerletRope4.Benchmark.Nodes;
using VerletRope4.Benchmark.Report.Csv;
using VerletRope4.Benchmark.Report.Output;
using VerletRope4.Tests.Integration.Harness;

namespace VerletRope4.Tests.Integration;

/// <summary> Drives `benchmark` through one sweep, one comparison of two rig configurations and a cancelled run of each. </summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "integration")]
public class BenchmarkSweepTest
{
    /// <summary> Physics frames a sweep is given for its one case, which is a couple of ten-frame windows. </summary>
    private const int SweepFrames = 600;

    /// <summary> Physics frames the comparison sweeps are given. </summary>
    private const int ComparisonFrames = 1800;

    /// <summary> Physics frames a HUD window is given to appear or resume after a run action. </summary>
    private const int WindowWaitFrames = 300;

    /// <summary> Cells the case CSV header carries. </summary>
    private const int HeaderCells = 21;

    /// <summary> Cells the one-row configuration sidecar carries. </summary>
    private const int ConfigCells = 48;

    [TestCase]
    public async Task TheSceneWritesItsSweepAndComparison()
    {
        await SceneHarness.RunAsync("res://benchmark/benchmark.tscn", RunSceneAsync);
    }

    #region Utility

    private static async Task RunSceneAsync(Node root, SceneChecks checks)
    {
        var hud = root.GetNode<RopeBenchmarkHud>("Hud");
        var rig = root.GetNode<RopeBenchmarkRig>("Ropes");
        var sweep = root.GetNode<RopeBenchmarkSweep>("Sweep");
        var runner = root.GetNode<RopeBenchmarkRunner>("Runner");
        var settings = root.GetNode<RopeBenchmarkSettings>("Settings");
        var jsonPath = $"user://.temp/verlet-rope-benchmark-sweep-{Guid.NewGuid():N}.json";
        var csvPath = $"user://.temp/verlet-rope-benchmark-sweep-{Guid.NewGuid():N}.csv";
        var configPath = RopeBenchmarkCsv.ConfigPath(csvPath);
        var comparisonPath = $"user://.temp/verlet-rope-benchmark-compare-{Guid.NewGuid():N}.json";
        var windowPath = $"user://.temp/verlet-rope-benchmark-window-{Guid.NewGuid():N}.json";
        var comparisonRuns = settings.GetNode<SpinBox>("Panel/Window/Scroll/Rows/Runs");
        var comparisonWindows = settings.GetNode<SpinBox>("Panel/Window/Scroll/Rows/Windows");

        try
        {
            checks.Check(hud.IsPrinting, "a headless run prints the reports it measures");
            checks.Check(comparisonRuns.Value == 3, "a comparison opens at three runs per arm");
            checks.Check(comparisonWindows.Value == 3, "a comparison opens at three windows per case");
            checks.Check(
                settings.GetNodeOrNull<SpinBox>("Panel/Window/Scroll/Rows/Rounds") == null
                && settings.GetNodeOrNull<Label>("Panel/Window/Scroll/Rows/Plan") == null,
                "the comparison has no rounds setting or plan row"
            );

            hud.QuitAfterReports = 0;
            hud.IsPrinting = false;
            hud.Output = RopeBenchmarkOutput.Sweep;
            hud.SampleFrames = 10;
            hud.WarmupWindows = 0;
            hud.Repeats = 1;
            hud.JsonPath = jsonPath;
            sweep.CsvPath = csvPath;
            sweep.RopeCounts = [2];
            sweep.ParticleCounts = [4];
            sweep.ReportsPerCase = 1;
            sweep.IsQuittingWhenDone = false;
            var progressBlock = settings.GetNode<Control>("Panel/Window/Footer/Progress");
            var progressBar = settings.GetNode<ProgressBar>("Panel/Window/Footer/Progress/Bar");
            var progressNumbers = settings.GetNode<Label>("Panel/Window/Footer/Progress/Numbers");
            var progressStatus = settings.GetNode<Label>("Panel/Window/Footer/Status");

            sweep.StartSweep();

            var frames = 0;
            var lastPercent = -1.0;
            var isMonotonic = true;
            var sawPartialProgress = false;
            var sawMeasuringPhase = false;
            while (sweep.IsRunning && frames < SweepFrames)
            {
                await SceneHarness.WaitPhysicsFrames(root, 1);
                frames++;

                if (sweep.IsRunning)
                {
                    isMonotonic &= progressBar.Value >= lastPercent;
                    lastPercent = progressBar.Value;
                    sawPartialProgress |= progressBlock.Visible && progressBar.Value > 0.0 && progressBar.Value < 100.0;
                    sawMeasuringPhase |= progressStatus.Text.Contains(" | window ", StringComparison.Ordinal);
                }
            }

            checks.Check(!sweep.IsRunning, $"the sweep finishes its one case, it was still running after {frames} physics frames");
            checks.Check(sawPartialProgress, "a running sweep shows progress before it completes");
            checks.Check(isMonotonic, "standalone sweep progress never moves backwards");
            checks.Check(sawMeasuringPhase, "the sweep status names the measurement window instead of the rebuild phase");
            checks.Check(progressNumbers.Text.Contains("% | elapsed "), "the sweep progress shows its percent and elapsed time");
            checks.Check(!progressBlock.Visible, "the completed sweep removes its progress bar");

            await CheckSweepResults(checks, hud, settings);
            CheckCaseObject(checks, jsonPath);
            CheckCsv(checks, csvPath, configPath);
            await CheckComparisonAsync(checks, rig, hud, sweep, runner, settings, csvPath, comparisonPath, windowPath);
            await CheckCancellationAsync(checks, rig, hud, sweep, runner, settings, csvPath, windowPath);
            await CheckStagedActionsAsync(checks, rig, sweep, runner, settings);
            await CheckNodeExitAsync(checks, root, rig, hud, sweep, runner, settings);
        }
        finally
        {
            Remove(jsonPath);
            Remove(csvPath);
            Remove(configPath);
            Remove(comparisonPath);
            Remove(windowPath);
        }
    }

    private static async Task CheckSweepResults(SceneChecks checks, RopeBenchmarkHud hud, RopeBenchmarkSettings settings)
    {
        await settings.ToSignal(settings.GetTree(), SceneTree.SignalName.ProcessFrame);
        var results = settings.GetNode<Control>("Results");
        var report = hud.GetNode<Control>("Report");
        var caption = settings.GetNode<Label>("Results/Window/Header/Caption");
        var text = settings.GetNode<RichTextLabel>("Results/Window/Text");
        var summary = settings.GetNode<Label>("Panel/Window/Footer/Result/Summary");
        var resultsButton = settings.GetNode<Button>("Panel/Window/Footer/Result/Results");
        var close = settings.GetNode<Button>("Results/Window/Actions/Close");

        checks.Check(results.Visible, "the completed sweep opens the results window");
        checks.Check(caption.Text == "Sweep results", "the sweep result identifies its table");
        checks.Check(text.Text.Contains("Sweep complete | 1 case"), "the sweep table reports the completed case");
        checks.Check(text.Text.Contains("Step med") && text.Text.Contains("Field med"), "the sweep table carries its metric headings");
        checks.Check(summary.Text == "Sweep complete | 1 case", "the settings panel keeps the completed sweep's summary");
        checks.Check(!resultsButton.Disabled, "Results becomes available after the sweep completes");
        checks.Check(!report.Visible, "the results take the live report's window slot");
        checks.Check(
            results.Position.IsEqualApprox(report.Position),
            $"the results are placed where the live report sits: results {results.Position}, report {report.Position}"
        );
        checks.Check(
            results.Size.IsEqualApprox(report.Size),
            $"the results occupy the same window size as the live report: results {results.Size}, report {report.Size}"
        );

        close.EmitSignal(BaseButton.SignalName.Pressed);

        checks.Check(!results.Visible && report.Visible, "closing the results returns to the live report");

        hud._Input(new InputEventKey { Keycode = Key.F2, Pressed = true });
        checks.Check(!report.Visible, "F2 still hides the live report while no results are open");

        resultsButton.EmitSignal(BaseButton.SignalName.Pressed);

        checks.Check(results.Visible && !report.Visible, "Results reopens the retained sweep table");

        close.EmitSignal(BaseButton.SignalName.Pressed);

        checks.Check(!results.Visible && !report.Visible, "closing the results keeps the report hidden when F2 hid it");

        hud._Input(new InputEventKey { Keycode = Key.F2, Pressed = true });
        checks.Check(report.Visible, "F2 shows the live report again after the results close");
    }

    private static void CheckComparisonResults(SceneChecks checks, RopeBenchmarkHud hud, RopeBenchmarkSettings settings)
    {
        var results = settings.GetNode<Control>("Results");
        var report = hud.GetNode<Control>("Report");
        var caption = settings.GetNode<Label>("Results/Window/Header/Caption");
        var text = settings.GetNode<RichTextLabel>("Results/Window/Text");
        var summary = settings.GetNode<Label>("Panel/Window/Footer/Result/Summary");
        var close = settings.GetNode<Button>("Results/Window/Actions/Close");

        checks.Check(results.Visible && !report.Visible, "the completed comparison opens its results in the report slot");
        checks.Check(caption.Text == "Compare results", "the comparison result identifies its table");
        checks.Check(text.Text.Contains("Compare complete | 3 verdicts"), "the comparison table reports every metric's verdict");
        checks.Check(text.Text.Contains("Step (us)") && text.Text.Contains("Verdict"), "the comparison table carries its columns");
        checks.Check(
            text.Text.Contains("2 runs per arm | 2 windows per case") && !text.Text.Contains("ABBA"),
            "the comparison table names its configured runs and windows"
        );
        checks.Check(summary.Text == "Compare complete | 3 verdicts", "the settings panel keeps the completed comparison's summary");

        close.EmitSignal(BaseButton.SignalName.Pressed);
        checks.Check(!results.Visible && report.Visible, "closing the comparison results returns to the live report");
    }

    private static async Task CheckComparisonAsync(
        SceneChecks checks,
        RopeBenchmarkRig rig,
        RopeBenchmarkHud hud,
        RopeBenchmarkSweep sweep,
        RopeBenchmarkRunner runner,
        RopeBenchmarkSettings settings,
        string csvPath,
        string comparisonPath,
        string windowPath)
    {
        runner.RunsPerArm = 2;
        runner.WindowsPerCase = 2;
        var savedReportsPerCase = sweep.ReportsPerCase;

        hud.JsonPath = windowPath;
        hud.Output = RopeBenchmarkOutput.Run;
        hud.RestartMeasurement();

        var waitFrames = 0;
        while (!FileAccess.FileExists(windowPath) && waitFrames < WindowWaitFrames)
        {
            await SceneHarness.WaitPhysicsFrames(rig, 1);
            waitFrames++;
        }

        checks.Check(FileAccess.FileExists(windowPath), "the HUD writes a window before the comparison starts");
        var windowsBefore = WindowCount(windowPath);

        runner.ThresholdPercent = 100.0f;
        runner.ResultPath = comparisonPath;
        rig.RopeWidth = 0.07f;
        runner.CaptureBaseline();

        checks.Check(runner.HasBaseline, "the runner captures the baseline configuration");
        rig.RopeWidth = 0.08f;

        var savedJsonPath = hud.JsonPath;
        var savedResultPath = runner.ResultPath;
        hud.JsonPath = "res://.temp/verlet-rope-benchmark-collision.json";
        runner.ResultPath = "user://.temp/verlet-rope-benchmark-collision.json";
        runner.StartComparison();
        checks.Check(!runner.IsRunning, "the comparison refuses a result path that aliases the HUD fallback destination");
        hud.JsonPath = savedJsonPath;
        runner.ResultPath = savedResultPath;

        runner.StartComparison();

        checks.Check(runner.IsRunning && runner.TotalRuns == 4, "the comparison starts its four baseline and candidate runs");

        var progressBlock = settings.GetNode<Control>("Panel/Window/Footer/Progress");
        var progressBar = settings.GetNode<ProgressBar>("Panel/Window/Footer/Progress/Bar");
        var status = settings.GetNode<Label>("Panel/Window/Footer/Status");
        var frames = 0;
        var lastPercent = -1.0;
        var isMonotonic = true;
        var sawRunLabel = false;
        var sawProgressBar = false;
        while (runner.IsRunning && frames < ComparisonFrames)
        {
            await SceneHarness.WaitPhysicsFrames(rig, 1);
            frames++;

            if (runner.IsRunning)
            {
                isMonotonic &= progressBar.Value >= lastPercent;
                lastPercent = progressBar.Value;
                sawRunLabel |= status.Text.Contains("/4 runs", StringComparison.Ordinal);
                sawProgressBar |= progressBlock.Visible;
            }
        }

        checks.Check(!runner.IsRunning, $"the comparison finishes, it was still running after {frames} physics frames");
        checks.Check(sawProgressBar && lastPercent > 50.0, "the comparison reports progress across all of its runs");
        checks.Check(isMonotonic, "comparison progress does not restart when it starts another run");
        checks.Check(sawRunLabel, "the comparison reports its position out of every run");
        checks.Check(!progressBlock.Visible, "the completed comparison removes its progress bar");
        checks.Check(!runner.HasBaseline, "the completed comparison clears its baseline");
        checks.Check(Mathf.IsEqualApprox(rig.RopeWidth, 0.08f), "the comparison puts the candidate configuration back");
        checks.Check(sweep.ReportsPerCase == savedReportsPerCase, "the comparison restores the standalone sweep's reports per case");
        checks.Check(hud.Output == RopeBenchmarkOutput.Run, "the comparison leaves the HUD output mode alone");
        checks.Check(string.Equals(hud.JsonPath, windowPath, StringComparison.Ordinal), "the comparison restores the HUD JSON path");
        checks.Check(string.Equals(sweep.CsvPath, csvPath, StringComparison.Ordinal), "the comparison restores the sweep CSV path");
        checks.Check(!hud.IsComparing, "the comparison releases the HUD window reports when it ends");
        checks.Check(WindowCount(windowPath) == windowsBefore, "the comparison keeps its window reports out of the HUD JSON file");
        CheckComparison(checks, comparisonPath);
        CheckComparisonResults(checks, hud, settings);

        waitFrames = 0;
        while (WindowCount(windowPath) <= windowsBefore && waitFrames < WindowWaitFrames)
        {
            await SceneHarness.WaitPhysicsFrames(rig, 1);
            waitFrames++;
        }

        checks.Check(WindowCount(windowPath) > windowsBefore, "the HUD resumes its window array after the comparison");
    }

    private static async Task CheckCancellationAsync(
        SceneChecks checks,
        RopeBenchmarkRig rig,
        RopeBenchmarkHud hud,
        RopeBenchmarkSweep sweep,
        RopeBenchmarkRunner runner,
        RopeBenchmarkSettings settings,
        string csvPath,
        string windowPath)
    {
        var sweepButton = settings.GetNode<Button>("Panel/Window/Footer/Actions/Sweep");
        var compareButton = settings.GetNode<Button>("Panel/Window/Footer/Compare/Compare");
        var status = settings.GetNode<Label>("Panel/Window/Footer/Status");
        var cancelPath = $"user://.temp/verlet-rope-benchmark-cancel-{Guid.NewGuid():N}.json";
        var savedRopes = rig.RopeCount;
        var savedParticles = rig.SimulationParticles;

        try
        {
            rig.RopeWidth = 0.07f;
            runner.CaptureBaseline();
            rig.RopeWidth = 0.08f;
            hud.Output = RopeBenchmarkOutput.Sweep;
            hud.JsonPath = string.Empty;
            sweep.CsvPath = string.Empty;
            hud.IsPrinting = true;
            hud.QuitAfterReports = 1000;
            sweep.ReportsPerCase = 3;
            sweep.RopeCounts = [3];
            sweep.ParticleCounts = [5];
            sweep.IsQuittingWhenDone = false;
            runner.ResultPath = cancelPath;

            sweepButton.EmitSignal(BaseButton.SignalName.Pressed);

            checks.Check(sweep.IsRunning, "the cancellation sweep starts");
            checks.Check(sweepButton.Text == "Cancel" && !sweepButton.Disabled, "Sweep turns into an enabled Cancel button while sweeping");
            checks.Check(compareButton.Text == "Compare" && compareButton.Disabled, "Compare stays off while a standalone sweep runs");

            sweepButton.EmitSignal(BaseButton.SignalName.Pressed);

            checks.Check(!sweep.IsRunning, "the cancelled sweep stops");
            checks.Check(sweepButton.Text == "Sweep" && !sweepButton.Disabled, "Sweep returns after its sweep is cancelled");
            checks.Check(compareButton.Text == "Compare" && !compareButton.Disabled, "the retained baseline keeps Compare available after a sweep is cancelled");
            checks.Check(hud.IsPrinting, "the cancelled sweep restores the HUD printing");
            checks.Check(hud.QuitAfterReports == 1000, "the cancelled sweep restores the HUD quit-after setting");
            checks.Check(rig.RopeCount == savedRopes && rig.SimulationParticles == savedParticles, "the cancelled sweep restores the field's rope and particle counts");
            var results = settings.GetNode<Control>("Results");
            var caption = settings.GetNode<Label>("Results/Window/Header/Caption");
            var text = settings.GetNode<RichTextLabel>("Results/Window/Text");
            var summary = settings.GetNode<Label>("Panel/Window/Footer/Result/Summary");
            checks.Check(results.Visible && caption.Text == "Sweep results", "the cancelled sweep opens its partial results");
            checks.Check(text.Text.Contains("Sweep cancelled after"), "the results table marks the sweep as cancelled");
            var partialText = text.Text;
            var partialSummary = summary.Text;

            await WaitForRebuildAsync(rig);
            hud.Output = RopeBenchmarkOutput.Run;
            hud.JsonPath = windowPath;
            sweep.CsvPath = csvPath;
            hud.IsPrinting = false;
            hud.QuitAfterReports = 0;
            sweep.IsQuittingWhenDone = false;
            runner.ResultPath = cancelPath;

            compareButton.EmitSignal(BaseButton.SignalName.Pressed);

            checks.Check(runner.IsRunning, "the cancellation comparison starts");
            checks.Check(compareButton.Text == "Cancel" && !compareButton.Disabled, "Compare turns into an enabled Cancel button while comparing");
            checks.Check(sweepButton.Text == "Sweep" && sweepButton.Disabled, "Sweep stays off while Compare owns the field");

            var frames = 0;
            while (runner.IsRunning && sweep.ProgressPercent == 0 && frames < 600)
            {
                await SceneHarness.WaitPhysicsFrames(rig, 1);
                frames++;
            }

            var percent = sweep.ProgressPercent;
            checks.Check(percent > 0 && percent < 100, $"the current arm reports progress in percent, it reports {percent}%");
            checks.Check(
                status.Text.StartsWith("Compare 1/4 runs | baseline run 1/2 | case 1/1 | 3x5 | ", StringComparison.Ordinal),
                $"the status names the comparison's current run and the current sweep, it reads `{status.Text}`"
            );

            compareButton.EmitSignal(BaseButton.SignalName.Pressed);

            checks.Check(!runner.IsRunning, "the cancelled comparison stops");
            checks.Check(!sweep.IsRunning, "the cancelled comparison stops its active sweep");
            checks.Check(runner.HasBaseline, "the cancelled comparison keeps its baseline");
            checks.Check(sweep.ReportsPerCase == 3, "the cancelled comparison restores the standalone sweep's reports per case");
            checks.Check(!hud.IsComparing, "the cancelled comparison releases the HUD window reports");
            checks.Check(!FileAccess.FileExists(cancelPath), "the cancelled comparison writes no result");
            checks.Check(Mathf.IsEqualApprox(rig.RopeWidth, 0.08f), "the cancelled comparison puts the candidate rig back");
            checks.Check(string.Equals(hud.JsonPath, windowPath, StringComparison.Ordinal), "the cancelled comparison restores the HUD JSON path");
            checks.Check(string.Equals(sweep.CsvPath, csvPath, StringComparison.Ordinal), "the cancelled comparison restores the sweep CSV path");
            checks.Check(compareButton.Text == "Compare" && !compareButton.Disabled, "Compare returns with the retained baseline");
            checks.Check(sweepButton.Text == "Sweep" && !sweepButton.Disabled, "Sweep returns after the comparison is cancelled");
            checks.Check(results.Visible && caption.Text == "Sweep results" && text.Text == partialText && summary.Text == partialSummary,
                "the cancelled comparison keeps the cancelled sweep's partial results on screen");
        }
        finally
        {
            Remove(cancelPath);
        }
    }

    private static async Task CheckStagedActionsAsync(
        SceneChecks checks,
        RopeBenchmarkRig rig,
        RopeBenchmarkSweep sweep,
        RopeBenchmarkRunner runner,
        RopeBenchmarkSettings settings)
    {
        var sweepButton = settings.GetNode<Button>("Panel/Window/Footer/Actions/Sweep");
        var defaultButton = settings.GetNode<Button>("Panel/Window/Footer/Actions/Default");
        var applyButton = settings.GetNode<Button>("Panel/Window/Footer/Apply");
        var baselineButton = settings.GetNode<Button>("Panel/Window/Footer/Compare/Set base");
        var compareButton = settings.GetNode<Button>("Panel/Window/Footer/Compare/Compare");
        var status = settings.GetNode<Label>("Panel/Window/Footer/Status");
        var counts = settings.GetNode<LineEdit>("Panel/Window/Scroll/Rows/RopeCounts");
        var runs = settings.GetNode<SpinBox>("Panel/Window/Scroll/Rows/Runs");
        var windows = settings.GetNode<SpinBox>("Panel/Window/Scroll/Rows/Windows");
        var initial = counts.Text;

        checks.Check(!sweepButton.Disabled && !baselineButton.Disabled && !compareButton.Disabled, "the run actions are available before a row is staged");
        counts.Text = initial + ", 4";
        counts.EmitSignal(LineEdit.SignalName.TextChanged, counts.Text);
        runs.Value = 1;
        windows.Value = 1;

        checks.Check(sweepButton.Disabled && baselineButton.Disabled && compareButton.Disabled, "the run actions turn off while rows are staged");
        checks.Check(!applyButton.Disabled, "Apply stays available for staged rows");
        checks.Check(status.Text.StartsWith("Apply first | ", StringComparison.Ordinal), $"the status asks for the staged rows to be applied, it reads `{status.Text}`");
        checks.Check(
            runner.RunsPerArm == 2 && runner.WindowsPerCase == 2,
            "staged runs and windows settings do not change the comparison until Apply"
        );

        sweepButton.EmitSignal(BaseButton.SignalName.Pressed);
        compareButton.EmitSignal(BaseButton.SignalName.Pressed);
        baselineButton.EmitSignal(BaseButton.SignalName.Pressed);

        checks.Check(!sweep.IsRunning && !runner.IsRunning, "a disabled run action cannot start while rows are staged");
        checks.Check(runner.HasBaseline, "a staged row cannot replace the captured baseline");

        defaultButton.EmitSignal(BaseButton.SignalName.Pressed);

        checks.Check(counts.Text == initial, "Default discards the staged row");
        checks.Check(runs.Value == 3 && runner.RunsPerArm == 3, "Default restores the comparison's three runs per arm");
        checks.Check(
            windows.Value == 3 && runner.WindowsPerCase == 3,
            "Default restores the comparison's three windows per case"
        );
        checks.Check(applyButton.Disabled, "Apply turns off once the staged row is discarded");
        checks.Check(!status.Text.StartsWith("Apply first | ", StringComparison.Ordinal), "the apply-first status clears with the staged row");
        checks.Check(!sweepButton.Disabled && !baselineButton.Disabled && !compareButton.Disabled, "the run actions return after the staged row is discarded");
        await WaitForRebuildAsync(rig);
    }

    private static async Task CheckNodeExitAsync(
        SceneChecks checks,
        Node root,
        RopeBenchmarkRig rig,
        RopeBenchmarkHud hud,
        RopeBenchmarkSweep sweep,
        RopeBenchmarkRunner runner,
        RopeBenchmarkSettings settings)
    {
        var resultPath = $"user://.temp/verlet-rope-benchmark-exit-{Guid.NewGuid():N}.json";
        var runPath = $"user://.temp/verlet-rope-benchmark-exit-run-{Guid.NewGuid():N}.json";
        var sweepJsonPath = $"user://.temp/verlet-rope-benchmark-exit-sweep-{Guid.NewGuid():N}.json";
        var sweepCsvPath = $"user://.temp/verlet-rope-benchmark-exit-sweep-{Guid.NewGuid():N}.csv";
        var savedRopes = rig.RopeCount;
        var savedParticles = rig.SimulationParticles;

        try
        {
            root.RemoveChild(settings);
            settings.Free();

            rig.RopeWidth = 0.07f;
            runner.CaptureBaseline();
            rig.RopeWidth = 0.08f;
            hud.Output = RopeBenchmarkOutput.Run;
            hud.JsonPath = runPath;
            hud.IsPrinting = true;
            hud.QuitAfterReports = 77;
            sweep.CsvPath = sweepCsvPath;
            sweep.IsQuittingWhenDone = false;
            runner.ResultPath = resultPath;
            runner.StartComparison();

            checks.Check(runner.IsRunning, "the comparison starts before the runner is removed");
            await SceneHarness.WaitPhysicsFrames(rig, 3);
            root.RemoveChild(runner);

            checks.Check(!runner.IsRunning, "removing the runner stops its comparison");
            checks.Check(runner.HasBaseline, "the removed runner leaves its baseline for a retry");
            checks.Check(!sweep.IsRunning, "the removed runner stops its active sweep");
            checks.Check(!hud.IsComparing, "the removed runner releases the HUD report output");
            checks.Check(string.Equals(hud.JsonPath, runPath, StringComparison.Ordinal), "the removed runner restores the HUD JSON path");
            checks.Check(string.Equals(sweep.CsvPath, sweepCsvPath, StringComparison.Ordinal), "the removed runner restores the sweep CSV path");
            checks.Check(hud.IsPrinting && hud.QuitAfterReports == 77, "the removed runner lets its sweep restore the HUD settings");
            checks.Check(Mathf.IsEqualApprox(rig.RopeWidth, 0.08f), "the removed runner puts the candidate rig back");
            checks.Check(!FileAccess.FileExists(resultPath), "the removed runner writes no comparison result");
            runner.Free();

            hud.Output = RopeBenchmarkOutput.Sweep;
            hud.JsonPath = sweepJsonPath;
            hud.IsPrinting = true;
            hud.QuitAfterReports = 500;
            sweep.CsvPath = sweepCsvPath;
            sweep.RopeCounts = [2];
            sweep.ParticleCounts = [4];
            sweep.ReportsPerCase = 1;
            sweep.StartSweep();

            checks.Check(sweep.IsRunning, "the standalone sweep starts before the sweep node is removed");
            await SceneHarness.WaitPhysicsFrames(rig, 3);
            root.RemoveChild(sweep);

            checks.Check(!sweep.IsRunning, "removing the sweep stops it");
            checks.Check(!hud.IsSweeping, "the removed sweep releases the HUD's sweep ownership");
            checks.Check(hud.IsPrinting && hud.QuitAfterReports == 500, "the removed sweep restores the HUD settings");
            checks.Check(rig.RopeCount == savedRopes && rig.SimulationParticles == savedParticles, "the removed sweep restores the rig counts");
            checks.Check(FileAccess.FileExists(sweepJsonPath) && DirAccess.RemoveAbsolute(sweepJsonPath) == Error.Ok, "the removed sweep closes its JSON file");
            checks.Check(FileAccess.FileExists(sweepCsvPath) && DirAccess.RemoveAbsolute(sweepCsvPath) == Error.Ok, "the removed sweep closes its CSV file");
            sweep.Free();
        }
        finally
        {
            Remove(resultPath);
            Remove(runPath);
            Remove(sweepJsonPath);
            Remove(sweepCsvPath);
            Remove(RopeBenchmarkCsv.ConfigPath(sweepCsvPath));
        }
    }

    private static async Task WaitForRebuildAsync(RopeBenchmarkRig rig)
    {
        var frames = 0;
        while (rig.IsRebuildPending && frames < 120)
        {
            await SceneHarness.WaitPhysicsFrames(rig, 1);
            frames++;
        }
    }

    private static int WindowCount(string path)
    {
        return FileAccess.FileExists(path) ? JsonNode.Parse(FileAccess.GetFileAsString(path)).AsArray().Count : 0;
    }

    /// <summary> Reads the JSON array a sweep leaves, which holds the one case object its single case produced. </summary>
    private static void CheckCaseObject(SceneChecks checks, string path)
    {
        checks.Check(FileAccess.FileExists(path), $"the sweep writes its case object to `{path}`");

        if (!FileAccess.FileExists(path))
        {
            return;
        }

        var array = JsonNode.Parse(FileAccess.GetFileAsString(path)).AsArray();

        if (array.Count != 1)
        {
            checks.Check(false, $"`{path}` holds the one case object the sweep measured, it holds {array.Count}");
            return;
        }

        var element = array[0];
        var run = element["run"];
        var rig = element["rig"];
        var caseJson = element["case"];
        var sweepJson = element["sweep"];

        var schema = element["schema"].GetValue<int>();
        checks.Check(schema == 2, $"the case object carries schema 2, it carries {schema}");

        var output = run["output"].GetValue<string>();
        checks.Check(output == "Sweep", $"the run records the output it was configured with, it records `{output}`");
        checks.Check(run["headless"].GetValue<bool>(), "the run records that it measured headless");

        var addonVersion = run["addon_version"].GetValue<string>();
        checks.Check(addonVersion.Length > 0 && addonVersion != "unknown", $"the run records the addon version, it records `{addonVersion}`");

        var commit = run["commit"].GetValue<string>();
        checks.Check(commit.Length >= 7 && commit != "unknown", $"the run records the build commit, it records `{commit}`");

        var framePacing = run["frame_pacing"].GetValue<string>();
        checks.Check(framePacing == "Project", $"the run records its frame pacing setting, it records `{framePacing}`");

        var vsync = run["vsync"].GetValue<string>();
        checks.Check(vsync == "headless", $"the run records the vertical sync of a headless run, it records `{vsync}`");

        var ropes = rig["ropes"].GetValue<int>();
        checks.Check(ropes == 2, $"the case was measured at the two ropes of its grid, it records {ropes}");

        var particles = rig["particles"].GetValue<int>();
        checks.Check(particles == 4, $"the case was measured at the four particles of its grid, it records {particles}");

        var ropeWidth = rig["rope_width"].GetValue<double>();
        checks.Check(ropeWidth > 0.0, $"the rig records the rope width it built, it records {ropeWidth}");

        var reports = caseJson["reports"].GetValue<int>();
        checks.Check(reports == 1, $"the case folded the one report it measures, it folded {reports}");

        var reportsPerCase = sweepJson["reports_per_case"].GetValue<int>();
        checks.Check(reportsPerCase == 1, $"the case records the one report it measures per case, it records {reportsPerCase}");

        var stepMedian = caseJson["step"]["median_us"].GetValue<double>();
        checks.Check(stepMedian > 0.0, $"the case measured a step cost over its window, its median is {stepMedian} us");
    }

    /// <summary> Reads the case CSV and its one-row configuration sidecar, whose one row is not split because a GPU name may carry a comma. </summary>
    private static void CheckCsv(SceneChecks checks, string path, string configPath)
    {
        checks.Check(FileAccess.FileExists(path), $"the sweep writes its case CSV rows to `{path}`");
        checks.Check(FileAccess.FileExists(configPath), $"the sweep writes its configuration sidecar to `{configPath}`");

        if (!FileAccess.FileExists(path) || !FileAccess.FileExists(configPath))
        {
            return;
        }

        var lines = FileAccess.GetFileAsString(path).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        checks.Check(lines.Length == 2, $"`{path}` holds the header and the one case row, it holds {lines.Length} line(s)");

        if (lines.Length >= 2)
        {
            var header = lines[0].Split(',').Length;
            checks.Check(header == HeaderCells, $"the case header names {HeaderCells} columns, it names {header}");
            checks.Check(!lines[0].Contains(' '), "no case column name carries a space");
            checks.Check(lines[1].Length > 0, "the case row is not empty");
        }

        var configLines = FileAccess.GetFileAsString(configPath).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        checks.Check(configLines.Length == 2, $"`{configPath}` holds the header and the one configuration row, it holds {configLines.Length} line(s)");

        if (configLines.Length >= 2)
        {
            var header = configLines[0].Split(',').Length;
            checks.Check(header == ConfigCells, $"the configuration header names {ConfigCells} columns, it names {header}");
            checks.Check(configLines[0].Contains("run_commit"), "the configuration header names the build commit");
            checks.Check(configLines[1].Length > 0, "the configuration row is not empty");
        }
    }

    /// <summary> Reads the comparison document, which holds both rigs, every run and a verdict for every case. </summary>
    private static void CheckComparison(SceneChecks checks, string path)
    {
        checks.Check(FileAccess.FileExists(path), $"the runner writes its comparison to `{path}`");

        if (!FileAccess.FileExists(path))
        {
            return;
        }

        var json = JsonNode.Parse(FileAccess.GetFileAsString(path));
        var settings = json["comparison"];
        var runs = json["runs"].AsArray();
        var cases = json["cases"].AsArray();

        var schema = json["schema"].GetValue<int>();
        checks.Check(schema == 2, $"the comparison carries schema 2, it carries {schema}");
        checks.Check(json["run"]["output"].GetValue<string>() == "Compare", "the comparison records its own output");
        checks.Check(settings["runs_per_arm"].GetValue<int>() == 2, "the comparison records its configured runs per arm");
        checks.Check(settings["windows_per_case"].GetValue<int>() == 2, "the comparison records its configured windows per case");
        checks.Check(settings["rounds"] is null && settings["pair_count"] is null && settings["required_agreement"] is null,
            "the comparison records no rounds, pairs or required agreement");

        var baselineWidth = json["configurations"]["baseline"]["rig"]["rope_width"].GetValue<double>();
        var candidateWidth = json["configurations"]["candidate"]["rig"]["rope_width"].GetValue<double>();
        checks.Check(Mathf.IsEqualApprox((float)baselineWidth, 0.07f), $"the baseline keeps its rope width, it records {baselineWidth}");
        checks.Check(Mathf.IsEqualApprox((float)candidateWidth, 0.08f), $"the candidate keeps its rope width, it records {candidateWidth}");

        checks.Check(runs.Count == 4, $"the comparison holds the four runs, it holds {runs.Count}");

        if (runs.Count == 4)
        {
            for (var i = 0; i < runs.Count; i++)
            {
                var expectedArm = i < 2 ? "baseline" : "candidate";
                var expectedRun = (i % 2) + 1;
                var arm = runs[i]["arm"].GetValue<string>();
                var run = runs[i]["run"].GetValue<int>();

                checks.Check(arm == expectedArm, $"comparison run {i + 1} measures the {expectedArm}, it records `{arm}`");
                checks.Check(run == expectedRun, $"comparison run {i + 1} is run {expectedRun} of its arm, it records {run}");
                checks.Check(runs[i]["round"] is null && runs[i]["pair"] is null, $"comparison run {i + 1} records no round or pair");
                checks.Check(runs[i]["cases"].AsArray().Count == 1, $"comparison run {i + 1} carries its one sweep case");
            }
        }

        checks.Check(cases.Count == 1, $"the comparison judges the one case, it judges {cases.Count}");

        if (cases.Count == 1)
        {
            checks.Check(
                cases[0]["step"]["baseline_average_us"].GetValue<double>() > 0.0
                && cases[0]["step"]["candidate_average_us"].GetValue<double>() > 0.0,
                "the comparison records the average of each arm's step runs"
            );
            checks.Check(cases[0]["step"]["agreement"] is null, "the comparison records no agreement");
            CheckVerdict(checks, cases[0], "step");
            CheckVerdict(checks, cases[0], "field");
            CheckVerdict(checks, cases[0], "tick");
        }
    }

    private static void CheckVerdict(SceneChecks checks, JsonNode comparisonCase, string metric)
    {
        var verdict = comparisonCase[metric]["verdict"].GetValue<string>();

        checks.Check(
            verdict is "faster" or "slower" or "no detectable change" or "unavailable",
            $"the {metric} metric carries a known verdict, it carries `{verdict}`");
    }

    /// <summary> Removes the file a sweep wrote, so a run that failed leaves nothing behind either. </summary>
    private static void Remove(string path)
    {
        if (FileAccess.FileExists(path))
        {
            DirAccess.RemoveAbsolute(path);
        }
    }

    #endregion
}
