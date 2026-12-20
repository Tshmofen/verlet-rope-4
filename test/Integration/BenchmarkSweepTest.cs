using GdUnit4;
using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using VerletRope4.Benchmark.Measurement.Cases;
using VerletRope4.Benchmark.Measurement.Comparisons;
using VerletRope4.Benchmark.Measurement.Progress;
using VerletRope4.Benchmark.Measurement.Sampling;
using VerletRope4.Benchmark.Nodes;
using VerletRope4.Benchmark.Report.Csv;
using VerletRope4.Benchmark.Report.Output;
using VerletRope4.Tests.Integration.Harness;
// ReSharper disable PossibleNullReferenceException

namespace VerletRope4.Tests.Integration;

/// <summary> Exercises benchmark file output, cancellation, staged settings and cleanup when owned nodes are removed. </summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "integration")]
public class BenchmarkSweepTest
{
    /// <summary> Cells the case CSV header carries. </summary>
    private const int HeaderCells = 21;

    /// <summary> Cells the one-row configuration sidecar carries. </summary>
    private const int ConfigCells = 51;

    [TestCase]
    public async Task TheSceneWritesItsSweepAndComparison()
    {
        await SceneHarness.RunAsync("res://benchmark/benchmark.tscn", RunSceneAsync);
    }

    [TestCase]
    public async Task AFailedCaseCsvStillWritesTheConfigurationSidecar()
    {
        await SceneHarness.RunAsync("res://benchmark/benchmark.tscn", async (root, checks) =>
        {
            var hud = root.GetNode<RopeBenchmarkHud>("Hud");
            var sweep = root.GetNode<RopeBenchmarkSweep>("Sweep");
            var blockedPath = $"user://.temp/verlet-rope-benchmark-blocked-{Guid.NewGuid():N}.csv";
            var configPath = RopeBenchmarkCsv.ConfigPath(blockedPath);

            try
            {
                checks.Check(
                    DirAccess.MakeDirRecursiveAbsolute(blockedPath) == Error.Ok && DirAccess.DirExistsAbsolute(blockedPath),
                    $"the case CSV path can be occupied by a directory at `{blockedPath}`"
                );
                hud.SampleFrames = 10;
                hud.WarmupWindows = 0;
                hud.QuitAfterReports = 0;
                hud.IsPrinting = false;
                hud.Output = RopeBenchmarkOutput.Sweep;
                hud.JsonPath = string.Empty;
                sweep.IsQuittingWhenDone = false;
                sweep.ReportsPerCase = 1;
                sweep.RopeCounts = [2];
                sweep.ParticleCounts = [4];
                sweep.CsvPath = blockedPath;
                sweep.StartSweep();

                var budget = SweepBudgetFrames(hud, 1, 1);
                var frames = 0;
                while (sweep.IsRunning && frames < budget)
                {
                    await SceneHarness.WaitPhysicsFrames(root, 1);
                    frames++;
                }

                checks.Check(!sweep.IsRunning, $"the sweep finishes within {budget} physics frames");
                checks.Check(FileAccess.FileExists(configPath), $"the writable configuration sidecar is still written to `{configPath}`");
            }
            finally
            {
                Remove(configPath);
                if (DirAccess.DirExistsAbsolute(blockedPath))
                {
                    DirAccess.RemoveAbsolute(blockedPath);
                }
            }
        });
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
        var startingRopeCounts = settings.GetNode<LineEdit>("Panel/Window/Scroll/Rows/RopeCounts").Text;
        var startingParticleCounts = settings.GetNode<LineEdit>("Panel/Window/Scroll/Rows/ParticleCounts").Text;
        var eligibleReports = 0;
        Action<RopeBenchmarkReport> countEligibleReport = _ =>
        {
            if (hud.QuitAfterReports > 0 && !hud.IsSweeping && !hud.IsComparing)
            {
                eligibleReports++;
            }
        };
        hud.Reported += countEligibleReport;

        try
        {
            CheckPublicSurface(checks);
            checks.Check(hud.IsPrinting, "a headless run prints the reports it measures");
            checks.Check(hud.IsProfiling, "the benchmark HUD opens with the profiler on");
            checks.Check(Mathf.IsEqualApprox(comparisonRuns.Value, 3), "a comparison opens at three runs per arm");
            checks.Check(Mathf.IsEqualApprox(comparisonWindows.Value, 3), "a comparison opens at three windows per case");
            await CheckDefaultWithoutChangesAsync(checks, root, hud, settings);
            ConfigureInitialRun(checks, hud, sweep, settings, jsonPath, csvPath);

            var plannedRopes = sweep.RopeCounts;
            var plannedParticles = sweep.ParticleCounts;
            var plannedReports = sweep.ReportsPerCase;
            var plannedCases = sweep.TotalCases;
            var progressBlock = settings.GetNode<Control>("Panel/Window/Footer/Progress");
            var progressBar = settings.GetNode<ProgressBar>("Panel/Window/Footer/Progress/Bar");
            var progressNumbers = settings.GetNode<Label>("Panel/Window/Footer/Progress/Numbers");
            var progressStatus = settings.GetNode<Label>("Panel/Window/Footer/Status");
            hud.QuitAfterReports = plannedReports;

            var probe = new SweepProgressProbe(sweep, progressBar, progressNumbers, progressStatus);
            sweep.StartSweep();

            var budget = SweepBudgetFrames(hud, plannedCases, plannedReports);
            var frames = 0;
            while (sweep.IsRunning && frames < budget)
            {
                await SceneHarness.WaitPhysicsFrames(root, 1);
                frames++;
            }
            probe.Detach();

            checks.Check(
                !sweep.IsRunning,
                $"the sweep finishes its {plannedCases} case(s), it was still running after {frames} of {budget} physics frames"
            );
            CheckSweepProgress(checks, probe.Samples, plannedReports, progressBar.MaxValue);
            checks.Check(!progressBlock.Visible, "the completed sweep removes its progress bar");
            checks.Check(
                progressStatus.Text.Contains($"Sweep {plannedRopes[0]} x {plannedParticles[0]}", StringComparison.Ordinal),
                $"the completed sweep status returns to the configured sweep plan, it reads `{progressStatus.Text}`"
            );

            CheckSweepResults(checks, hud, settings);
            CheckCaseObject(checks, jsonPath, plannedRopes, plannedParticles, plannedReports, plannedCases);
            CheckCsv(checks, csvPath, configPath, plannedRopes, plannedParticles, plannedReports, plannedCases);
            await CheckHudQuitCountingAfterSweepAsync(checks, root, hud, plannedReports);
            await CheckMeasurementRestartAsync(checks, root, rig, hud, runner, settings);
            await CheckComparisonAsync(
                checks, rig, hud, sweep, runner, settings, csvPath, comparisonPath, windowPath, () => eligibleReports
            );
            await CheckCancellationAsync(checks, rig, hud, sweep, runner, settings, csvPath, windowPath);
            await CheckStagedActionsAsync(checks, rig, hud, sweep, runner, settings, startingRopeCounts, startingParticleCounts);
            await CheckExternalRigChangeAsync(checks, rig, hud, sweep);
            await CheckFieldExitAsync(checks, root, rig, hud, sweep, runner, settings);
            await CheckNodeExitAsync(checks, root, rig, hud, sweep, runner, settings);
        }
        finally
        {
            hud.Reported -= countEligibleReport;
            Remove(jsonPath);
            Remove(csvPath);
            Remove(configPath);
            Remove(comparisonPath);
            Remove(windowPath);
        }
    }

    private static async Task CheckDefaultWithoutChangesAsync(
        SceneChecks checks, Node node, RopeBenchmarkHud hud, RopeBenchmarkSettings settings)
    {
        var apply = settings.GetNode<Button>("Panel/Window/Footer/Apply");
        var defaults = settings.GetNode<Button>("Panel/Window/Footer/Actions/Default");
        var report = hud.GetNode<RichTextLabel>("Report/Window/Text");
        var repeatWindows = Math.Min(2, hud.Repeats);
        var budget = HudReportBudgetFrames(hud, repeatWindows + 1);
        hud.QuitAfterReports = 0;
        hud.IsPrinting = false;
        var measured = await WaitForReportAsync(node, hud, candidate => candidate.RepeatWindows >= repeatWindows, budget);

        checks.Check(measured != null, $"the HUD publishes {repeatWindows} measured windows within {budget} physics frames");
        checks.Check(apply.Disabled, "Apply is unavailable before any row is staged");

        var before = report.GetParsedText();
        checks.Check(
            before.Contains($"Window means ({repeatWindows}): median ", StringComparison.Ordinal) && before.Contains(" extents ", StringComparison.Ordinal),
            "the live report words its Repeat row with the window means and extents it summarizes"
        );
        defaults.EmitSignal(BaseButton.SignalName.Pressed);

        checks.Check(report.GetParsedText() == before, "a Default that changes no row keeps the live report and its sampling history");
        checks.Check(apply.Disabled, "a Default that changes no row leaves Apply unavailable");
        await SceneHarness.WaitPhysicsFrames(node, 1);
    }

    private static void ConfigureInitialRun(
        SceneChecks checks,
        RopeBenchmarkHud hud,
        RopeBenchmarkSweep sweep,
        RopeBenchmarkSettings settings,
        string jsonPath,
        string csvPath)
    {
        var frames = settings.GetNode<SpinBox>("Panel/Window/Scroll/Rows/Frames");
        var warmup = settings.GetNode<SpinBox>("Panel/Window/Scroll/Rows/Warmup");
        var repeats = settings.GetNode<SpinBox>("Panel/Window/Scroll/Rows/Repeats");
        var printing = settings.GetNode<Button>("Panel/Window/Scroll/Rows/Printing");
        var output = settings.GetNode<OptionButton>("Panel/Window/Scroll/Rows/Output");
        var json = settings.GetNode<LineEdit>("Panel/Window/Scroll/Rows/JsonPath");
        var csv = settings.GetNode<LineEdit>("Panel/Window/Scroll/Rows/CsvPath");
        var ropeCounts = settings.GetNode<LineEdit>("Panel/Window/Scroll/Rows/RopeCounts");
        var particleCounts = settings.GetNode<LineEdit>("Panel/Window/Scroll/Rows/ParticleCounts");
        var reports = settings.GetNode<SpinBox>("Panel/Window/Scroll/Rows/Reports");
        var apply = settings.GetNode<Button>("Panel/Window/Footer/Apply");

        frames.Value = 10;
        warmup.Value = 0;
        repeats.Value = 2;
        SetFlag(printing, false);
        output.Select((int)RopeBenchmarkOutput.Sweep);
        output.EmitSignal(OptionButton.SignalName.ItemSelected, (long)(int)RopeBenchmarkOutput.Sweep);
        SetText(json, jsonPath);
        SetText(csv, csvPath);
        SetText(ropeCounts, "2");
        SetText(particleCounts, "4");
        reports.Value = 3;
        sweep.IsQuittingWhenDone = false;

        checks.Check(!apply.Disabled, "the staged benchmark setup can be applied");
        apply.EmitSignal(BaseButton.SignalName.Pressed);

        checks.Check(
            hud.SampleFrames == 10 && hud.WarmupWindows == 0 && hud.Repeats == 2,
            "the panel applies the configured sampling window"
        );
        checks.Check(
            !hud.IsPrinting && hud.Output == RopeBenchmarkOutput.Sweep
            && string.Equals(hud.JsonPath, jsonPath, StringComparison.Ordinal)
            && string.Equals(sweep.CsvPath, csvPath, StringComparison.Ordinal),
            "the panel applies the configured output and its paths"
        );
        checks.Check(
            sweep.ReportsPerCase == 3 && sweep.RopeCounts.Length == 1 && sweep.RopeCounts[0] == 2
            && sweep.ParticleCounts.Length == 1 && sweep.ParticleCounts[0] == 4,
            "the panel applies the configured sweep plan"
        );
    }

    private static void CheckSweepResults(SceneChecks checks, RopeBenchmarkHud hud, RopeBenchmarkSettings settings)
    {
        var results = settings.GetNode<Control>("Results");
        var report = hud.GetNode<Control>("Report");
        var caption = settings.GetNode<Label>("Results/Window/Header/Caption");
        var text = settings.GetNode<RichTextLabel>("Results/Window/Text");
        var summary = settings.GetNode<Label>("Panel/Window/Footer/Result/Summary");
        var resultsButton = settings.GetNode<Button>("Panel/Window/Footer/Result/Results");
        var copy = settings.GetNode<Button>("Results/Window/Actions/Copy");
        var close = settings.GetNode<Button>("Results/Window/Actions/Close");

        checks.Check(results.Visible, "the completed sweep opens the results window");
        checks.Check(caption.Text == "Sweep results", "the sweep result identifies its table");
        checks.Check(text.Text.Contains("Sweep complete | 1 case"), "the sweep table reports the completed case");
        checks.Check(text.Text.Contains("Step med") && text.Text.Contains("Field med"), "the sweep table carries its metric headings");
        checks.Check(summary.Text == "Sweep complete | 1 case", "the settings panel keeps the completed sweep's summary");
        checks.Check(!resultsButton.Disabled, "Results becomes available after the sweep completes");
        checks.Check(!copy.Disabled, "the sweep results offer their copy action");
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

        resultsButton.EmitSignal(BaseButton.SignalName.Pressed);
        checks.Check(results.Visible && !report.Visible, "Results reopens the retained sweep table");
        hud._Input(new InputEventKey { Keycode = Key.F2, Pressed = true });
        checks.Check(results.Visible && !report.Visible, "F2 leaves the open results in the report slot");
        close.EmitSignal(BaseButton.SignalName.Pressed);
        checks.Check(!results.Visible && report.Visible, "an F2 pressed while the results owned the slot does not hide the remembered live report");

        hud._Input(new InputEventKey { Keycode = Key.F2, Pressed = true });
        checks.Check(!results.Visible && !report.Visible, "F2 hides the live report while no results are open");

        resultsButton.EmitSignal(BaseButton.SignalName.Pressed);
        checks.Check(results.Visible && !report.Visible, "Results keeps the hidden live report out of its slot");
        hud._Input(new InputEventKey { Keycode = Key.F2, Pressed = true });
        checks.Check(results.Visible && !report.Visible, "F2 leaves the results in the report slot while the live report is remembered hidden");
        close.EmitSignal(BaseButton.SignalName.Pressed);
        checks.Check(!results.Visible && !report.Visible, "closing the results keeps the report hidden when F2 had hidden it");

        hud._Input(new InputEventKey { Keycode = Key.F2, Pressed = true });
        checks.Check(report.Visible, "F2 shows the live report again after the results close");
    }

    private static void CheckComparisonResults(
        SceneChecks checks,
        RopeBenchmarkHud hud,
        RopeBenchmarkSettings settings,
        int plannedCases,
        int runsPerArm,
        int windowsPerCase)
    {
        var results = settings.GetNode<Control>("Results");
        var report = hud.GetNode<Control>("Report");
        var caption = settings.GetNode<Label>("Results/Window/Header/Caption");
        var text = settings.GetNode<RichTextLabel>("Results/Window/Text");
        var summary = settings.GetNode<Label>("Panel/Window/Footer/Result/Summary");
        var close = settings.GetNode<Button>("Results/Window/Actions/Close");
        var verdicts = plannedCases * 3;

        checks.Check(results.Visible && !report.Visible, "the completed comparison opens its results in the report slot");
        checks.Check(caption.Text == "Compare results", "the comparison result identifies its table");
        checks.Check(
            text.Text.Contains($"Compare complete | {verdicts} verdicts"),
            "the comparison table reports every metric's verdict for every case"
        );
        checks.Check(text.Text.Contains("Step (us)") && text.Text.Contains("Verdict"), "the comparison table carries its columns");
        checks.Check(
            text.Text.Contains($"{runsPerArm} runs per arm | {windowsPerCase} windows per case"),
            "the comparison table names its configured runs and windows"
        );
        checks.Check(
            summary.Text == $"Compare complete | {verdicts} verdicts",
            "the settings panel keeps the completed comparison's summary"
        );

        close.EmitSignal(BaseButton.SignalName.Pressed);
        checks.Check(!results.Visible && report.Visible, "closing the comparison results returns to the live report");
    }

    private static async Task CheckHudQuitCountingAfterSweepAsync(
        SceneChecks checks, Node node, RopeBenchmarkHud hud, int sweepReports)
    {
        var threshold = hud.QuitAfterReports;
        var budget = HudReportBudgetFrames(hud, 2);
        var report = await WaitForReportAsync(node, hud, _ => true, budget);
        checks.Check(report != null, $"the HUD publishes an eligible window after the sweep within {budget} physics frames");
        checks.Check(
            hud.IsInsideTree() && node.IsInsideTree(),
            $"the {sweepReports} windows the sweep measured must not advance its quit threshold of {threshold}"
        );
        hud.QuitAfterReports = 0;
    }

    private static async Task CheckMeasurementRestartAsync(
        SceneChecks checks,
        Node node,
        RopeBenchmarkRig rig,
        RopeBenchmarkHud hud,
        RopeBenchmarkRunner runner,
        RopeBenchmarkSettings settings)
    {
        var runs = settings.GetNode<SpinBox>("Panel/Window/Scroll/Rows/Runs");
        var ropeWidth = settings.GetNode<SpinBox>("Panel/Window/Scroll/Rows/Rope width");
        var apply = settings.GetNode<Button>("Panel/Window/Footer/Apply");
        var reportWindows = Math.Max(2, hud.Repeats);
        var budget = HudReportBudgetFrames(hud, reportWindows + 1);
        var report = await WaitForReportAsync(node, hud, candidate => candidate.RepeatWindows >= reportWindows, budget);
        var reportText = hud.GetNode<RichTextLabel>("Report/Window/Text");

        checks.Check(report != null, $"the HUD keeps {reportWindows} measured windows within {budget} physics frames");
        if (report == null)
        {
            return;
        }

        var before = reportText.GetParsedText();
        var lastReport = hud.LastReport;
        var repeatWindows = report.RepeatWindows;
        checks.Check(
            before.Contains($"Window means ({repeatWindows}): median ", StringComparison.Ordinal) && before.Contains(" extents ", StringComparison.Ordinal),
            "the live Repeat row names the window means and extents it summarizes"
        );

        var stagedRuns = runner.RunsPerArm > 1 ? runner.RunsPerArm - 1 : runner.RunsPerArm + 1;
        runs.Value = stagedRuns;
        checks.Check(!apply.Disabled, "staging a runner-only row makes Apply available");
        apply.EmitSignal(BaseButton.SignalName.Pressed);

        checks.Check(runner.RunsPerArm == stagedRuns, $"Apply writes the runner-only Runs setting, the runner has {runner.RunsPerArm}");
        checks.Check(
            reportText.GetParsedText() == before && hud.LastReport == lastReport,
            "applying a runner-only setting keeps the report and the sampling history it summarizes"
        );

        var stagedWidth = (float)ropeWidth.Value < 0.08f ? 0.08f : 0.07f;
        ropeWidth.Value = stagedWidth;
        apply.EmitSignal(BaseButton.SignalName.Pressed);

        checks.Check(
            Mathf.IsEqualApprox(rig.RopeWidth, stagedWidth),
            $"the staged measurement setting reaches the rig, it is {rig.RopeWidth} where it should be {stagedWidth}"
        );
        checks.Check(
            reportText.GetParsedText().Contains("Measuring, the first report lands after", StringComparison.Ordinal),
            "a measurement-affecting Apply restarts the HUD measurement and shows its placeholder"
        );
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
        string windowPath,
        Func<int> eligibleReportCount)
    {
        var alternatePath = $"user://.temp/verlet-rope-benchmark-redirect-{Guid.NewGuid():N}.json";

        try
        {
            await CheckComparisonFlowAsync(
                checks, rig, hud, sweep, runner, settings, csvPath, comparisonPath, windowPath, alternatePath, eligibleReportCount
            );
        }
        finally
        {
            Remove(comparisonPath);
            Remove(alternatePath);
        }
    }

    private static async Task CheckComparisonFlowAsync(
        SceneChecks checks,
        RopeBenchmarkRig rig,
        RopeBenchmarkHud hud,
        RopeBenchmarkSweep sweep,
        RopeBenchmarkRunner runner,
        RopeBenchmarkSettings settings,
        string csvPath,
        string comparisonPath,
        string windowPath,
        string alternatePath,
        Func<int> eligibleReportCount)
    {
        var plannedRunsPerArm = 2;
        var plannedWindowsPerCase = 2;
        var plannedThreshold = 100.0f;
        var plannedRopeCounts = new[] { 2, 3 };
        var plannedParticleCounts = new[] { 4, 5 };
        var plannedCases = plannedRopeCounts.Length * plannedParticleCounts.Length;
        var plannedTotalRuns = plannedRunsPerArm * 2;
        runner.RunsPerArm = plannedRunsPerArm;
        runner.WindowsPerCase = plannedWindowsPerCase;
        runner.ThresholdPercent = plannedThreshold;
        sweep.RopeCounts = plannedRopeCounts;
        sweep.ParticleCounts = plannedParticleCounts;
        var savedReportsPerCase = sweep.ReportsPerCase;

        hud.JsonPath = windowPath;
        hud.Output = RopeBenchmarkOutput.Run;
        hud.RestartMeasurement();

        var windowBudget = HudReportBudgetFrames(hud, 2);
        var waitFrames = 0;
        while (!FileAccess.FileExists(windowPath) && waitFrames < windowBudget)
        {
            await SceneHarness.WaitPhysicsFrames(rig, 1);
            waitFrames++;
        }

        checks.Check(FileAccess.FileExists(windowPath), $"the HUD writes a window within {windowBudget} physics frames");
        var windowsBefore = WindowCount(windowPath);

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

        var progressBlock = settings.GetNode<Control>("Panel/Window/Footer/Progress");
        var progressBar = settings.GetNode<ProgressBar>("Panel/Window/Footer/Progress/Bar");
        var progressNumbers = settings.GetNode<Label>("Panel/Window/Footer/Progress/Numbers");
        var status = settings.GetNode<Label>("Panel/Window/Footer/Status");
        var probe = new ComparisonProgressProbe(sweep, runner, progressBlock, progressBar, progressNumbers, status);
        var quitThreshold = eligibleReportCount() + 2;
        hud.QuitAfterReports = quitThreshold;
        sweep.IsQuittingWhenDone = false;
        runner.StartComparison();

        checks.Check(
            runner.IsRunning && runner.TotalRuns == plannedTotalRuns && sweep.IsRunning,
            "the comparison starts its planned baseline and candidate runs"
        );
        checks.Check(sweep.TotalCases == plannedCases, "the comparison starts its planned case grid");

        runner.RunsPerArm = plannedRunsPerArm + 1;
        runner.WindowsPerCase = plannedWindowsPerCase + 2;
        runner.ThresholdPercent = 0.0f;
        sweep.RopeCounts = [7];
        sweep.ParticleCounts = [6];
        sweep.ReportsPerCase = plannedWindowsPerCase + 3;
        runner.ResultPath = alternatePath;
        sweep.IsQuittingWhenDone = true;

        checks.Check(
            runner.TotalRuns == plannedTotalRuns,
            "the running comparison keeps its planned run count after the exported runs setting changes"
        );
        checks.Check(
            sweep.TotalCases == plannedCases,
            "the running comparison keeps its planned case grid after the exported sweep lists change"
        );

        var budget = ComparisonBudgetFrames(hud, plannedTotalRuns, plannedCases, plannedWindowsPerCase);
        var frames = 0;
        while (runner.IsRunning && frames < budget)
        {
            await SceneHarness.WaitPhysicsFrames(rig, 1);
            frames++;
        }
        probe.Detach();
        runner.RunsPerArm = plannedRunsPerArm;
        runner.WindowsPerCase = plannedWindowsPerCase;
        runner.ThresholdPercent = plannedThreshold;

        checks.Check(
            !runner.IsRunning,
            $"the comparison finishes its {plannedTotalRuns} planned runs over {plannedCases} cases, it was still running after {frames} of {budget} physics frames"
        );
        CheckComparisonProgress(
            checks, probe.Samples, plannedRunsPerArm, plannedTotalRuns, plannedRopeCounts, plannedParticleCounts, progressBar.MaxValue
        );
        checks.Check(!progressBlock.Visible, "the completed comparison removes its progress bar");
        checks.Check(!runner.HasBaseline, "the completed comparison clears its baseline");
        checks.Check(!sweep.IsQuittingWhenDone, "the completed comparison restores the sweep's saved quit flag after it was raised mid-run");
        checks.Check(Mathf.IsEqualApprox(rig.RopeWidth, 0.08f), "the comparison puts the candidate configuration back");
        checks.Check(sweep.ReportsPerCase == savedReportsPerCase, "the comparison restores the standalone sweep's reports per case");
        checks.Check(
            SameCounts(sweep.RopeCounts, plannedRopeCounts) && SameCounts(sweep.ParticleCounts, plannedParticleCounts),
            "the comparison restores the sweep count lists it started with after their exported values changed mid-run"
        );
        checks.Check(hud.Output == RopeBenchmarkOutput.Run, "the comparison leaves the HUD output mode alone");
        checks.Check(string.Equals(hud.JsonPath, windowPath, StringComparison.Ordinal), "the comparison restores the HUD JSON path");
        checks.Check(string.Equals(sweep.CsvPath, csvPath, StringComparison.Ordinal), "the comparison restores the sweep CSV path");
        checks.Check(!hud.IsComparing, "the comparison releases the HUD window reports when it ends");
        checks.Check(WindowCount(windowPath) == windowsBefore, "the comparison keeps its window reports out of the HUD JSON file");
        checks.Check(FileAccess.FileExists(comparisonPath), "the comparison writes its result to the ResultPath it snapshot at start");
        checks.Check(!FileAccess.FileExists(alternatePath), "changing ResultPath after the comparison starts does not redirect its result");
        CheckComparison(
            checks, comparisonPath, plannedRunsPerArm, plannedWindowsPerCase, plannedRopeCounts, plannedParticleCounts, plannedThreshold
        );
        CheckComparisonResults(checks, hud, settings, plannedCases, plannedRunsPerArm, plannedWindowsPerCase);

        waitFrames = 0;
        var resumeBudget = HudReportBudgetFrames(hud, 2);
        while (WindowCount(windowPath) <= windowsBefore && waitFrames < resumeBudget)
        {
            await SceneHarness.WaitPhysicsFrames(rig, 1);
            waitFrames++;
        }

        checks.Check(
            WindowCount(windowPath) > windowsBefore,
            $"the HUD resumes its window array after the comparison within {resumeBudget} physics frames"
        );
        checks.Check(
            hud.IsInsideTree() && rig.IsInsideTree(),
            $"the windows the comparison measured must not advance the HUD quit threshold of {quitThreshold}"
        );
        hud.QuitAfterReports = 0;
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
        var applyButton = settings.GetNode<Button>("Panel/Window/Footer/Apply");
        var widthRow = settings.GetNode<SpinBox>("Panel/Window/Scroll/Rows/Width");
        var rigRopesRow = settings.GetNode<SpinBox>("Panel/Window/Scroll/Rows/Ropes");
        var rigParticlesRow = settings.GetNode<SpinBox>("Panel/Window/Scroll/Rows/Particles");
        var status = settings.GetNode<Label>("Panel/Window/Footer/Status");
        var cancelPath = $"user://.temp/verlet-rope-benchmark-cancel-{Guid.NewGuid():N}.json";
        var savedRopes = rig.RopeCount;
        var savedParticles = rig.SimulationParticles;
        Action<RopeBenchmarkCaseSummary> measured = null;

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
            var plannedSweepCases = sweep.RopeCounts.Length * sweep.ParticleCounts.Length;
            var completedCases = 0;
            measured = _ => completedCases++;
            sweep.CaseMeasured += measured;

            sweepButton.EmitSignal(BaseButton.SignalName.Pressed);

            checks.Check(sweep.IsRunning, "the cancellation sweep starts");
            checks.Check(sweepButton.Text == "Cancel" && !sweepButton.Disabled, "Sweep turns into an enabled Cancel button while sweeping");
            checks.Check(compareButton.Text == "Compare" && compareButton.Disabled, "Compare stays off while a standalone sweep runs");
            CheckRowEditing(checks, settings, false, "while a standalone sweep runs");

            sweepButton.EmitSignal(BaseButton.SignalName.Pressed);
            sweep.CaseMeasured -= measured;
            measured = null;

            checks.Check(!sweep.IsRunning, "the cancelled sweep stops");
            checks.Check(sweepButton.Text == "Sweep" && !sweepButton.Disabled, "Sweep returns after its sweep is cancelled");
            checks.Check(compareButton.Text == "Compare" && !compareButton.Disabled, "the retained baseline keeps Compare available after a sweep is cancelled");
            checks.Check(hud.IsPrinting, "the cancelled sweep restores the HUD printing");
            checks.Check(hud.QuitAfterReports == 1000, "the cancelled sweep restores the HUD quit-after setting");
            checks.Check(
                rig.RopeCount == savedRopes && rig.SimulationParticles == savedParticles,
                "the cancelled sweep restores the field's rope and particle counts"
            );
            checks.Check(
                Mathf.IsEqualApprox(rigRopesRow.Value, savedRopes)
                && Mathf.IsEqualApprox(rigParticlesRow.Value, savedParticles),
                "the Ropes and Particles rows show the rig counts a cancelled sweep restored"
            );
            CheckRowEditing(checks, settings, true, "after the standalone sweep is cancelled");

            var results = settings.GetNode<Control>("Results");
            var caption = settings.GetNode<Label>("Results/Window/Header/Caption");
            var text = settings.GetNode<RichTextLabel>("Results/Window/Text");
            var summary = settings.GetNode<Label>("Panel/Window/Footer/Result/Summary");
            checks.Check(results.Visible && caption.Text == "Sweep results", "the cancelled sweep opens its partial results");

            var cancelled = $"Sweep cancelled after {completedCases} of {plannedSweepCases} cases";
            checks.Check(summary.Text == cancelled, $"the cancelled sweep summary reports its case progress, it reads `{summary.Text}`");
            checks.Check(
                text.Text.Contains(cancelled, StringComparison.Ordinal),
                $"the cancelled sweep table carries the same outcome as its summary, `{cancelled}`"
            );
            var partialText = text.Text;
            var partialSummary = summary.Text;

            await WaitForRebuildAsync(rig, Math.Max(1, hud.SampleFrames));
            hud.Output = RopeBenchmarkOutput.Run;
            hud.JsonPath = windowPath;
            sweep.CsvPath = csvPath;
            hud.IsPrinting = false;
            hud.QuitAfterReports = 0;
            sweep.IsQuittingWhenDone = false;
            runner.ResultPath = cancelPath;
            var plannedComparisonCases = sweep.RopeCounts.Length * sweep.ParticleCounts.Length;
            var plannedRunsPerArm = runner.RunsPerArm;
            var plannedTotalRuns = plannedRunsPerArm * 2;
            CheckRowEditing(checks, settings, true, "after the cancelled sweep and its rebuild");

            compareButton.EmitSignal(BaseButton.SignalName.Pressed);

            checks.Check(runner.IsRunning, "the cancellation comparison starts");
            checks.Check(compareButton.Text == "Cancel" && !compareButton.Disabled, "Compare turns into an enabled Cancel button while comparing");
            checks.Check(sweepButton.Text == "Sweep" && sweepButton.Disabled, "Sweep stays off while Compare owns the field");
            CheckRowEditing(checks, settings, false, "while a comparison runs");

            var armBudget = SweepBudgetFrames(hud, plannedComparisonCases, Math.Max(1, runner.WindowsPerCase));
            var frames = 0;
            while (runner.IsRunning && sweep.ProgressPercent == 0 && frames < armBudget)
            {
                await SceneHarness.WaitPhysicsFrames(rig, 1);
                frames++;
            }

            checks.Check(
                runner.IsRunning && sweep.IsRunning,
                $"the comparison is still measuring its first arm after {frames} of {armBudget} physics frames"
            );
            var percent = sweep.ProgressPercent;
            checks.Check(percent is > 0 and < 100, $"the current arm reports progress in percent, it reports {percent}%");
            checks.Check(
                Mathf.IsEqualApprox(rigRopesRow.Value, rig.RopeCount)
                && Mathf.IsEqualApprox(rigParticlesRow.Value, rig.SimulationParticles),
                "the Ropes and Particles rows mirror the case counts while a comparison runs"
            );
            checks.Check(
                rig.RopeCount == sweep.CaseRopes && rig.SimulationParticles == sweep.CaseParticles,
                "the comparison builds the counts of its current sweep case"
            );
            var expectedStatusPrefix = $"Compare {runner.RunNumber}/{plannedTotalRuns} runs | "
                                       + $"{(runner.IsCandidate ? "candidate" : "baseline")} run {runner.ArmRunNumber}/{plannedRunsPerArm} | "
                                       + $"case {sweep.CaseNumber}/{sweep.TotalCases} | {sweep.CaseRopes}x{sweep.CaseParticles} | ";
            checks.Check(
                status.Text.StartsWith(expectedStatusPrefix, StringComparison.Ordinal),
                $"the status names the comparison's current run and sweep case, it reads `{status.Text}`"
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
            checks.Check(
                results.Visible && caption.Text == "Sweep results" && text.Text == partialText && summary.Text == partialSummary,
                "the cancelled comparison keeps the cancelled sweep's partial results on screen"
            );
            CheckRowEditing(checks, settings, true, "after the comparison is cancelled");
            checks.Check(
                rig.RopeCount == savedRopes && rig.SimulationParticles == savedParticles,
                "the cancelled comparison restores the field's rope and particle counts"
            );
            checks.Check(
                Mathf.IsEqualApprox(rigRopesRow.Value, savedRopes)
                && Mathf.IsEqualApprox(rigParticlesRow.Value, savedParticles),
                "the Ropes and Particles rows show the restored rig counts after a cancelled comparison"
            );

            var savedWidth = rig.FieldWidth;
            widthRow.Value = savedWidth + 1.0;
            checks.Check(!applyButton.Disabled, "an unrelated staged setting can be applied after a cancelled comparison");
            applyButton.EmitSignal(BaseButton.SignalName.Pressed);

            checks.Check(
                Mathf.IsEqualApprox(rig.FieldWidth, (float)widthRow.Value),
                "the unrelated staged Field width reaches the rig"
            );
            checks.Check(
                rig.RopeCount == savedRopes && rig.SimulationParticles == savedParticles,
                "applying an unrelated staged setting after a cancelled comparison does not write the last case counts back to the rig"
            );
            checks.Check(
                Mathf.IsEqualApprox(rigRopesRow.Value, savedRopes)
                && Mathf.IsEqualApprox(rigParticlesRow.Value, savedParticles),
                "the Ropes and Particles rows still show the restored rig counts after the unrelated Apply"
            );
            await WaitForRebuildAsync(rig, Math.Max(1, hud.SampleFrames));
        }
        finally
        {
            if (measured != null)
            {
                sweep.CaseMeasured -= measured;
            }

            Remove(cancelPath);
        }
    }

    private static async Task CheckStagedActionsAsync(
        SceneChecks checks,
        RopeBenchmarkRig rig,
        RopeBenchmarkHud hud,
        RopeBenchmarkSweep sweep,
        RopeBenchmarkRunner runner,
        RopeBenchmarkSettings settings,
        string startingRopeCounts,
        string startingParticleCounts)
    {
        var sweepButton = settings.GetNode<Button>("Panel/Window/Footer/Actions/Sweep");
        var defaultButton = settings.GetNode<Button>("Panel/Window/Footer/Actions/Default");
        var applyButton = settings.GetNode<Button>("Panel/Window/Footer/Apply");
        var baselineButton = settings.GetNode<Button>("Panel/Window/Footer/Compare/Set base");
        var compareButton = settings.GetNode<Button>("Panel/Window/Footer/Compare/Compare");
        var status = settings.GetNode<Label>("Panel/Window/Footer/Status");
        var counts = settings.GetNode<LineEdit>("Panel/Window/Scroll/Rows/RopeCounts");
        var particleCounts = settings.GetNode<LineEdit>("Panel/Window/Scroll/Rows/ParticleCounts");
        var runs = settings.GetNode<SpinBox>("Panel/Window/Scroll/Rows/Runs");
        var windows = settings.GetNode<SpinBox>("Panel/Window/Scroll/Rows/Windows");
        var appliedRuns = runner.RunsPerArm;
        var appliedWindows = runner.WindowsPerCase;

        checks.Check(!sweepButton.Disabled && !baselineButton.Disabled && !compareButton.Disabled, "the run actions are available before a row is staged");
        SetText(counts, counts.Text + ", 4");
        runs.Value = 1;
        windows.Value = 1;

        checks.Check(sweepButton.Disabled && baselineButton.Disabled && compareButton.Disabled, "the run actions turn off while rows are staged");
        checks.Check(!applyButton.Disabled, "Apply stays available for staged rows");
        checks.Check(status.Text.StartsWith("Apply first | ", StringComparison.Ordinal), $"the status asks for the staged rows to be applied, it reads `{status.Text}`");
        checks.Check(
            runner.RunsPerArm == appliedRuns && runner.WindowsPerCase == appliedWindows,
            "staged runs and windows settings do not change the comparison until Apply"
        );

        sweepButton.EmitSignal(BaseButton.SignalName.Pressed);
        compareButton.EmitSignal(BaseButton.SignalName.Pressed);
        baselineButton.EmitSignal(BaseButton.SignalName.Pressed);

        checks.Check(!sweep.IsRunning && !runner.IsRunning, "a disabled run action cannot start while rows are staged");
        checks.Check(runner.HasBaseline, "a staged row cannot replace the captured baseline");

        defaultButton.EmitSignal(BaseButton.SignalName.Pressed);

        checks.Check(counts.Text == startingRopeCounts, "Default restores the scene's starting rope count row");
        checks.Check(particleCounts.Text == startingParticleCounts, "Default restores the scene's starting particle count row");
        checks.Check(
            Mathf.IsEqualApprox(runs.Value, 3) && runner.RunsPerArm == 3,
            "Default restores the comparison's three runs per arm"
        );
        checks.Check(
            Mathf.IsEqualApprox(windows.Value, 3) && runner.WindowsPerCase == 3,
            "Default restores the comparison's three windows per case"
        );
        checks.Check(applyButton.Disabled, "Apply turns off once the staged row is discarded");
        checks.Check(!status.Text.StartsWith("Apply first | ", StringComparison.Ordinal), "the apply-first status clears with the staged row");
        checks.Check(!sweepButton.Disabled && !baselineButton.Disabled && !compareButton.Disabled, "the run actions return after the staged row is discarded");
        await WaitForRebuildAsync(rig, Math.Max(1, hud.SampleFrames));
    }

    private static async Task CheckExternalRigChangeAsync(
        SceneChecks checks, RopeBenchmarkRig rig, RopeBenchmarkHud hud, RopeBenchmarkSweep sweep)
    {
        var savedRopes = rig.RopeCount;
        var savedParticles = rig.SimulationParticles;
        var savedAnchor = rig.AnchorHeight;
        var plannedRopes = savedRopes == 2 ? 3 : 2;
        var plannedParticles = savedParticles == 4 ? 5 : 4;
        var changedAnchor = savedAnchor < 5.0f ? savedAnchor + 1.0f : savedAnchor - 1.0f;
        RopeBenchmarkSweepResult finished = null;
        Action<RopeBenchmarkSweepResult> onFinished = result => finished = result;
        sweep.Finished += onFinished;

        try
        {
            hud.SampleFrames = 10;
            hud.WarmupWindows = 0;
            hud.Repeats = 1;
            hud.IsPrinting = false;
            hud.QuitAfterReports = 0;
            hud.Output = RopeBenchmarkOutput.Sweep;
            hud.JsonPath = string.Empty;
            sweep.CsvPath = string.Empty;
            sweep.RopeCounts = [plannedRopes];
            sweep.ParticleCounts = [plannedParticles];
            sweep.ReportsPerCase = 1;
            sweep.IsQuittingWhenDone = false;
            sweep.StartSweep();

            checks.Check(sweep.IsRunning, "the external-change sweep starts");
            checks.Check(rig.IsRebuildPending, "the sweep's case assignment leaves a rebuild pending");
            rig.AnchorHeight = changedAnchor;
            checks.Check(
                Mathf.IsEqualApprox(rig.AnchorHeight, changedAnchor),
                "the external rig setting is written while the sweep's rebuild is pending"
            );

            var budget = SweepBudgetFrames(hud, 1, 1);
            var frames = 0;
            while (sweep.IsRunning && frames < budget)
            {
                await SceneHarness.WaitPhysicsFrames(rig, 1);
                frames++;
            }

            checks.Check(!sweep.IsRunning, $"the externally changed rig aborts its sweep within {budget} physics frames");
            checks.Check(finished != null, "the aborted sweep reports its result");
            checks.Check(
                finished is { IsComplete: false },
                "the externally changed rig produces a cancelled result instead of a completed sweep"
            );
            checks.Check(
                finished != null && finished.Cases.Count < finished.TotalCases,
                "the aborted sweep keeps only the cases it completed"
            );
            checks.Check(
                rig.RopeCount == savedRopes && rig.SimulationParticles == savedParticles,
                "the aborted sweep restores the rig counts"
            );
            checks.Check(
                Mathf.IsEqualApprox(rig.AnchorHeight, changedAnchor),
                "the sweep leaves the externally changed rig setting alone"
            );
        }
        finally
        {
            sweep.Finished -= onFinished;
            rig.AnchorHeight = savedAnchor;
            await WaitForRebuildAsync(rig, Math.Max(1, hud.SampleFrames));
        }
    }

    private static async Task CheckFieldExitAsync(
        SceneChecks checks,
        Node root,
        RopeBenchmarkRig rig,
        RopeBenchmarkHud hud,
        RopeBenchmarkSweep sweep,
        RopeBenchmarkRunner runner,
        RopeBenchmarkSettings settings)
    {
        var sweepButton = settings.GetNode<Button>("Panel/Window/Footer/Actions/Sweep");
        var compareButton = settings.GetNode<Button>("Panel/Window/Footer/Compare/Compare");
        var status = settings.GetNode<Label>("Panel/Window/Footer/Status");
        var progressBlock = settings.GetNode<Control>("Panel/Window/Footer/Progress");
        var sweepJsonPath = $"user://.temp/verlet-rope-benchmark-exit-field-{Guid.NewGuid():N}.json";
        var sweepCsvPath = $"user://.temp/verlet-rope-benchmark-exit-field-{Guid.NewGuid():N}.csv";
        var resultPath = $"user://.temp/verlet-rope-benchmark-exit-rig-{Guid.NewGuid():N}.json";
        var savedRopes = rig.RopeCount;
        var savedParticles = rig.SimulationParticles;
        var reportsAfterRigRemoval = 0;
        Action<RopeBenchmarkReport> countReportsAfterRigRemoval = _ =>
        {
            if (!rig.IsInsideTree())
            {
                reportsAfterRigRemoval++;
            }
        };
        hud.Reported += countReportsAfterRigRemoval;

        try
        {
            hud.SampleFrames = 10;
            hud.WarmupWindows = 0;
            hud.Repeats = 1;
            hud.IsPrinting = true;
            hud.QuitAfterReports = 55;
            hud.Output = RopeBenchmarkOutput.Sweep;
            hud.JsonPath = sweepJsonPath;
            sweep.CsvPath = sweepCsvPath;
            sweep.RopeCounts = [2];
            sweep.ParticleCounts = [4];
            sweep.ReportsPerCase = 2;
            sweep.IsQuittingWhenDone = false;
            CheckRowEditing(checks, settings, true, "before the HUD is removed from a running sweep");

            sweep.StartSweep();

            checks.Check(sweep.IsRunning, "the standalone sweep starts before its HUD is removed");
            CheckRowEditing(checks, settings, false, "while the sweep runs before its HUD is removed");
            await SceneHarness.WaitPhysicsFrames(root, 1);
            checks.Check(sweep.IsRunning, "the sweep is active when its HUD is removed");

            root.RemoveChild(hud);

            var budget = SweepBudgetFrames(hud, 1, sweep.ReportsPerCase);
            var frames = 0;
            while (sweep.IsRunning && frames < budget)
            {
                await SceneHarness.WaitPhysicsFrames(root, 1);
                frames++;
            }

            checks.Check(!sweep.IsRunning, $"the sweep stops when its HUD is removed, within {budget} physics frames");
            checks.Check(!hud.IsSweeping, "the stopped sweep releases the HUD it lost");
            checks.Check(hud.IsPrinting && hud.QuitAfterReports == 55, "the stopped sweep restores the settings of the HUD it lost");
            checks.Check(
                rig.RopeCount == savedRopes && rig.SimulationParticles == savedParticles,
                "the stopped sweep restores the rig counts after its HUD is removed"
            );
            checks.Check(sweepButton.Text == "Sweep" && !sweepButton.Disabled, "Sweep returns enabled after its HUD is removed");
            checks.Check(compareButton.Text == "Compare", "the comparison action keeps its label after the sweep stops");
            checks.Check(
                !progressBlock.Visible && !status.Text.StartsWith("Compare ", StringComparison.Ordinal),
                "the footer leaves its busy state when the sweep loses its HUD"
            );
            checks.Check(
                status.Text.Contains("Sweep 2 x 4", StringComparison.Ordinal),
                $"the footer returns to the configured sweep plan, it reads `{status.Text}`"
            );
            CheckRowEditing(checks, settings, true, "after the sweep loses its HUD");
            checks.Check(
                FileAccess.FileExists(sweepJsonPath) && DirAccess.RemoveAbsolute(sweepJsonPath) == Error.Ok,
                "the sweep without its HUD closes its JSON file"
            );
            checks.Check(
                FileAccess.FileExists(sweepCsvPath) && DirAccess.RemoveAbsolute(sweepCsvPath) == Error.Ok,
                "the sweep without its HUD closes its CSV file"
            );
            Remove(RopeBenchmarkCsv.ConfigPath(sweepCsvPath));

            hud.RequestReady();
            root.AddChild(hud);
            await SceneHarness.WaitPhysicsFrames(root, 1);
            checks.Check(hud.IsInsideTree(), "the removed HUD returns to the scene for the next flow");

            hud.JsonPath = string.Empty;
            sweep.CsvPath = string.Empty;
            hud.QuitAfterReports = 66;
            hud.IsPrinting = true;
            sweep.IsQuittingWhenDone = false;
            runner.RunsPerArm = 2;
            runner.WindowsPerCase = 1;
            runner.ResultPath = resultPath;
            rig.RopeWidth = 0.07f;
            runner.CaptureBaseline();
            rig.RopeWidth = 0.08f;
            sweep.RopeCounts = [2];
            sweep.ParticleCounts = [4];
            checks.Check(runner.HasBaseline, "the comparison captures a baseline before its rig is removed");

            runner.StartComparison();

            checks.Check(runner.IsRunning && sweep.IsRunning, "the comparison starts before its rig is removed");
            await SceneHarness.WaitPhysicsFrames(root, 1);
            checks.Check(runner.IsRunning, "the comparison is active when its rig is removed");

            root.RemoveChild(rig);

            var comparisonBudget = ComparisonBudgetFrames(hud, runner.TotalRuns, 1, runner.WindowsPerCase);
            frames = 0;
            while ((runner.IsRunning || sweep.IsRunning) && frames < comparisonBudget)
            {
                await SceneHarness.WaitPhysicsFrames(root, 1);
                frames++;
            }

            checks.Check(
                !runner.IsRunning && !sweep.IsRunning,
                $"removing the rig stops its comparison and active sweep within {comparisonBudget} physics frames"
            );
            checks.Check(runner.HasBaseline, "the aborted comparison keeps its baseline");
            checks.Check(
                !hud.IsComparing && hud.IsPrinting && hud.QuitAfterReports == 66,
                "the aborted comparison releases the HUD and restores its settings"
            );
            checks.Check(
                rig.RopeCount == savedRopes && rig.SimulationParticles == savedParticles,
                "the lost rig no longer carries the case counts"
            );
            checks.Check(
                compareButton.Text == "Compare" && !compareButton.Disabled,
                "Compare returns enabled with the retained baseline after the rig is removed"
            );
            checks.Check(sweepButton.Text == "Sweep" && !sweepButton.Disabled, "Sweep returns after the rig is removed");
            checks.Check(
                !progressBlock.Visible && !status.Text.StartsWith("Compare ", StringComparison.Ordinal),
                "the footer leaves its busy state when the rig is removed"
            );
            checks.Check(
                status.Text.Contains("Sweep 2 x 4", StringComparison.Ordinal),
                $"the footer returns to the configured sweep plan after the rig is removed, it reads `{status.Text}`"
            );
            CheckRowEditing(checks, settings, true, "after the rig is removed");
            checks.Check(!FileAccess.FileExists(resultPath), "the aborted comparison writes no result");

            await SceneHarness.WaitPhysicsFrames(root, HudReportBudgetFrames(hud, 2));
            checks.Check(
                reportsAfterRigRemoval == 0,
                $"the HUD publishes no reports while its rig is outside the tree, it published {reportsAfterRigRemoval}"
            );

            rig.RequestReady();
            root.AddChild(rig);
            await SceneHarness.WaitPhysicsFrames(root, 1);
            checks.Check(rig.IsInsideTree(), "the removed rig returns to the scene for the next flow");
        }
        finally
        {
            hud.Reported -= countReportsAfterRigRemoval;
            Remove(sweepJsonPath);
            Remove(sweepCsvPath);
            Remove(RopeBenchmarkCsv.ConfigPath(sweepCsvPath));
            Remove(resultPath);
        }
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

    private static async Task WaitForRebuildAsync(RopeBenchmarkRig rig, int budgetFrames)
    {
        var frames = 0;
        while (rig.IsRebuildPending && frames < budgetFrames)
        {
            await SceneHarness.WaitPhysicsFrames(rig, 1);
            frames++;
        }
    }

    private static async Task<RopeBenchmarkReport> WaitForReportAsync(
        Node node, RopeBenchmarkHud hud, Func<RopeBenchmarkReport, bool> predicate, int budgetFrames)
    {
        RopeBenchmarkReport matched = null;
        Action<RopeBenchmarkReport> handler = report =>
        {
            if (predicate(report))
            {
                matched = report;
            }
        };
        hud.Reported += handler;

        try
        {
            var frames = 0;
            while (matched == null && frames < budgetFrames)
            {
                await SceneHarness.WaitPhysicsFrames(node, 1);
                frames++;
            }

            return matched;
        }
        finally
        {
            hud.Reported -= handler;
        }
    }

    /// <summary> Physics frames one sweep case is given: its configured warm-up and report windows plus two windows for rebuild and case close. </summary>
    private static int SweepBudgetFrames(RopeBenchmarkHud hud, int cases, int reportsPerCase)
    {
        var perCase = (Math.Max(0, hud.WarmupWindows) + Math.Max(1, reportsPerCase) + 2) * Math.Max(1, hud.SampleFrames);

        return Math.Max(1, cases) * perCase;
    }

    /// <summary> Physics frames every planned comparison run is given, each run measuring the whole case grid. </summary>
    private static int ComparisonBudgetFrames(RopeBenchmarkHud hud, int totalRuns, int cases, int reportsPerCase)
    {
        return Math.Max(1, totalRuns) * SweepBudgetFrames(hud, cases, reportsPerCase);
    }

    /// <summary> Physics frames a HUD window wait is given: the configured warm-up and windows plus one window for a rebuild. </summary>
    private static int HudReportBudgetFrames(RopeBenchmarkHud hud, int windows)
    {
        return (Math.Max(0, hud.WarmupWindows) + Math.Max(1, windows) + 1) * Math.Max(1, hud.SampleFrames);
    }

    private static void CheckSweepProgress(
        SceneChecks checks, IReadOnlyList<ProgressSnapshot> samples, int reportsPerCase, double progressMax)
    {
        var isMonotonic = true;
        var numbersMatch = true;
        var sawWindow = false;
        var sawPartial = false;
        var lastPercent = -1.0;

        foreach (var sample in samples)
        {
            isMonotonic &= sample.Value >= lastPercent;
            lastPercent = sample.Value;
            numbersMatch &= sample.Numbers.StartsWith($"{(int)sample.Value}% | elapsed ", StringComparison.Ordinal);
            sawPartial |= sample.Value > 0.0 && sample.Value < progressMax;

            if (sample.Phase == RopeBenchmarkRunPhase.Measuring)
            {
                sawWindow |= sample.SnapshotWindowCount == reportsPerCase
                             && sample.Status.Contains($"window {sample.SnapshotWindowNumber}/{sample.SnapshotWindowCount}", StringComparison.Ordinal);
            }
        }

        checks.Check(samples.Count > 0, "the sweep raises state changes while its case is measured");
        checks.Check(isMonotonic, "standalone sweep progress never moves backwards at its own state changes");
        checks.Check(numbersMatch, "the footer's percent matches the progress bar at every sweep state change");
        checks.Check(sawPartial, "a running sweep shows a percent between empty and complete");
        checks.Check(sawWindow, $"the sweep status reports the configured {reportsPerCase} windows per case");
    }

    private static void CheckComparisonProgress(
        SceneChecks checks,
        IReadOnlyList<ComparisonProgressSnapshot> samples,
        int runsPerArm,
        int totalRuns,
        int[] ropeCounts,
        int[] particleCounts,
        double progressMax)
    {
        var isMonotonic = true;
        var labelsMatchPlan = true;
        var numbersMatch = true;
        var casesMatchPlan = true;
        var sawCase = false;
        var sawPartial = false;
        var lastPercent = -1.0;

        foreach (var sample in samples)
        {
            isMonotonic &= sample.Value >= lastPercent;
            lastPercent = sample.Value;
            labelsMatchPlan &= sample.Visible && sample.TotalRuns == totalRuns
                               && sample.Status.StartsWith($"Compare {sample.RunNumber}/{totalRuns} runs | ", StringComparison.Ordinal);
            numbersMatch &= sample.Numbers.StartsWith($"{(int)sample.Value}% | elapsed ", StringComparison.Ordinal);
            sawPartial |= sample.Value > 0.0 && sample.Value < progressMax;

            if (!sample.IsFinishing)
            {
                var arm = sample.IsCandidate ? "candidate" : "baseline";
                labelsMatchPlan &= sample.Status.Contains($"{arm} run {sample.ArmRunNumber}/{runsPerArm} | ", StringComparison.Ordinal);
            }

            if (sample.SweepRunning)
            {
                var index = sample.CaseNumber - 1;
                var expectedRopes = ropeCounts[index % ropeCounts.Length];
                var expectedParticles = particleCounts[index / ropeCounts.Length];
                casesMatchPlan &= sample.TotalCases == ropeCounts.Length * particleCounts.Length
                                  && sample.CaseRopes == expectedRopes && sample.CaseParticles == expectedParticles
                                  && sample.Status.Contains(
                                      $"case {sample.CaseNumber}/{sample.TotalCases} | {sample.CaseRopes}x{sample.CaseParticles} | ",
                                      StringComparison.Ordinal
                                  );
                sawCase = true;
            }
        }

        checks.Check(samples.Count > 0, "the comparison raises state changes while its runs are measured");
        checks.Check(isMonotonic, "comparison progress never moves backwards at its own state changes");
        checks.Check(numbersMatch, "the footer's percent matches the progress bar at every comparison state change");
        checks.Check(labelsMatchPlan, "the comparison keeps its planned runs, arms and labels while its exported settings change");
        checks.Check(casesMatchPlan && sawCase, "the comparison labels every sweep case with the counts its plan maps to it");
        checks.Check(sawPartial, "a running comparison shows a percent between empty and complete");
    }

    private static void CheckRowEditing(SceneChecks checks, RopeBenchmarkSettings settings, bool editable, string context)
    {
        var rigRopes = settings.GetNode<SpinBox>("Panel/Window/Scroll/Rows/Ropes");
        var rigParticles = settings.GetNode<SpinBox>("Panel/Window/Scroll/Rows/Particles");
        var sweepRopes = settings.GetNode<LineEdit>("Panel/Window/Scroll/Rows/RopeCounts");
        var sweepParticles = settings.GetNode<LineEdit>("Panel/Window/Scroll/Rows/ParticleCounts");
        var runs = settings.GetNode<SpinBox>("Panel/Window/Scroll/Rows/Runs");
        var profiling = settings.GetNode<Button>("Panel/Window/Scroll/Rows/Profiling");
        var output = settings.GetNode<OptionButton>("Panel/Window/Scroll/Rows/Output");
        var state = editable ? "editable" : "locked";

        checks.Check(rigRopes.Editable == editable && rigParticles.Editable == editable, $"the rig count rows are {state} {context}");
        checks.Check(sweepRopes.Editable == editable && sweepParticles.Editable == editable, $"the sweep count rows are {state} {context}");
        checks.Check(runs.Editable == editable, $"the comparison count rows are {state} {context}");
        checks.Check(profiling.Disabled == !editable && output.Disabled == !editable, $"the flag and choice rows are {state} {context}");
    }

    private static void CheckPublicSurface(SceneChecks checks)
    {
        checks.Check(RopeBenchmarkCsv.Columns.Count == HeaderCells, $"the case CSV schema names {HeaderCells} columns, it names {RopeBenchmarkCsv.Columns.Count}");
        checks.Check(RopeBenchmarkCsv.ConfigColumns.Count == ConfigCells, $"the configuration CSV schema names {ConfigCells} columns, it names {RopeBenchmarkCsv.ConfigColumns.Count}");
        checks.Check(RopeBenchmarkCsv.Columns is IList<string> { IsReadOnly: true }, "the case CSV schema cannot be changed by a consumer");
        checks.Check(RopeBenchmarkCsv.ConfigColumns is IList<string> { IsReadOnly: true }, "the configuration CSV schema cannot be changed by a consumer");
        checks.Check(RopeBenchmarkCsv.Columns.Contains("case_step_median_us"), "the case CSV schema names the step metric columns");
        checks.Check(
            RopeBenchmarkCsv.ConfigColumns.Contains("run_is_profiling") && !RopeBenchmarkCsv.Columns.Contains("run_is_profiling"),
            "the configuration CSV schema carries the profiling flag and no case column does"
        );
        checks.Check(
            RopeBenchmarkMetricComparison.WireName(RopeBenchmarkMetricVerdict.Faster) == "faster"
            && RopeBenchmarkMetricComparison.WireName(RopeBenchmarkMetricVerdict.Slower) == "slower"
            && RopeBenchmarkMetricComparison.WireName(RopeBenchmarkMetricVerdict.NoDetectableChange) == "no detectable change"
            && RopeBenchmarkMetricComparison.WireName(RopeBenchmarkMetricVerdict.Unavailable) == "unavailable",
            "the verdict enum writes its lowercase wire names"
        );
    }

    private static bool SameCounts(int[] first, int[] second)
    {
        if (first == null || second == null || first.Length != second.Length)
        {
            return false;
        }

        for (var i = 0; i < first.Length; i++)
        {
            if (first[i] != second[i])
            {
                return false;
            }
        }

        return true;
    }

    private static void SetFlag(Button field, bool value)
    {
        if (field.ButtonPressed == value)
        {
            return;
        }

        field.ButtonPressed = value;
        field.EmitSignal(BaseButton.SignalName.Toggled, value);
    }

    private static void SetText(LineEdit field, string text)
    {
        field.Text = text;
        field.EmitSignal(LineEdit.SignalName.TextChanged, text);
    }

    private static int WindowCount(string path)
    {
        return FileAccess.FileExists(path) ? JsonNode.Parse(FileAccess.GetFileAsString(path)).AsArray().Count : 0;
    }

    /// <summary> Reads the JSON array a sweep leaves, which holds the one case object its single case produced. </summary>
    private static void CheckCaseObject(
        SceneChecks checks, string path, int[] plannedRopes, int[] plannedParticles, int plannedReports, int plannedCases)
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
        checks.Check(run["is_profiling"].GetValue<bool>(), "the run records that profiling was on for its measured steps");

        var addonVersion = run["addon_version"].GetValue<string>();
        checks.Check(addonVersion.Length > 0 && addonVersion != "unknown", $"the run records the addon version, it records `{addonVersion}`");

        var commit = run["commit"].GetValue<string>();
        checks.Check(commit.Length >= 7 && commit != "unknown", $"the run records the build commit, it records `{commit}`");

        var framePacing = run["frame_pacing"].GetValue<string>();
        checks.Check(framePacing == "Project", $"the run records its frame pacing setting, it records `{framePacing}`");

        var vsync = run["vsync"].GetValue<string>();
        checks.Check(vsync == "headless", $"the run records the vertical sync of a headless run, it records `{vsync}`");

        var ropes = rig["ropes"].GetValue<int>();
        checks.Check(ropes == plannedRopes[0], $"the case was measured at the two ropes of its grid, it records {ropes}");

        var particles = rig["particles"].GetValue<int>();
        checks.Check(particles == plannedParticles[0], $"the case was measured at the four particles of its grid, it records {particles}");

        var ropeWidth = rig["rope_width"].GetValue<double>();
        checks.Check(ropeWidth > 0.0, $"the rig records the rope width it built, it records {ropeWidth}");

        var reports = caseJson["reports"].GetValue<int>();
        checks.Check(reports == plannedReports, $"the case folded the configured reports it measures, it folded {reports}");

        var reportsPerCase = sweepJson["reports_per_case"].GetValue<int>();
        checks.Check(reportsPerCase == plannedReports, $"the case records the reports it is configured for, it records {reportsPerCase}");
        checks.Check(sweepJson["case"].GetValue<int>() == 1, "the one sweep case records its one-based number");
        checks.Check(sweepJson["cases"].GetValue<int>() == plannedCases, $"the sweep records its {plannedCases} planned case(s)");

        var ropeCounts = sweepJson["rope_counts"].AsArray();
        var particleCounts = sweepJson["particle_counts"].AsArray();
        checks.Check(
            ropeCounts.Count == plannedRopes.Length && ropeCounts[0].GetValue<int>() == plannedRopes[0]
            && particleCounts.Count == plannedParticles.Length && particleCounts[0].GetValue<int>() == plannedParticles[0],
            "the sweep records the rope and particle plans its case came from"
        );

        var stepMedian = caseJson["step"]["median_us"].GetValue<double>();
        checks.Check(stepMedian > 0.0, $"the case measured a step cost over its window, its median is {stepMedian} us");
    }

    /// <summary> Reads the case CSV and its one-row configuration sidecar, whose one row is not split because a GPU name may carry a comma. </summary>
    private static void CheckCsv(
        SceneChecks checks,
        string path,
        string configPath,
        int[] plannedRopes,
        int[] plannedParticles,
        int plannedReports,
        int plannedCases)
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
            var header = CsvCells(lines[0]);
            var cells = CsvCells(lines[1]);
            checks.Check(header.Length == HeaderCells, $"the case header names {HeaderCells} columns, it names {header.Length}");
            checks.Check(header.Length == RopeBenchmarkCsv.Columns.Count, "the case header names every column of the public case schema");
            checks.Check(!lines[0].Contains(' '), "no case column name carries a space");
            checks.Check(cells.Length == header.Length, $"the case row fills every one of its {header.Length} columns, it fills {cells.Length}");
            CheckCell(checks, header, cells, "sweep_case", "1");
            CheckCell(checks, header, cells, "rig_ropes", plannedRopes[0].ToString(CultureInfo.InvariantCulture));
            CheckCell(checks, header, cells, "rig_particles", plannedParticles[0].ToString(CultureInfo.InvariantCulture));
            CheckCell(checks, header, cells, "case_reports", plannedReports.ToString(CultureInfo.InvariantCulture));
        }

        var configLines = FileAccess.GetFileAsString(configPath).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        checks.Check(configLines.Length == 2, $"`{configPath}` holds the header and the one configuration row, it holds {configLines.Length} line(s)");

        if (configLines.Length >= 2)
        {
            var header = CsvCells(configLines[0]);
            var cells = CsvCells(configLines[1]);
            checks.Check(header.Length == ConfigCells, $"the configuration header names {ConfigCells} columns, it names {header.Length}");
            checks.Check(header.Length == RopeBenchmarkCsv.ConfigColumns.Count, "the configuration header names every column of the public configuration schema");
            checks.Check(header.Contains("run_commit"), "the configuration header names the build commit");
            checks.Check(cells.Length == header.Length, $"the configuration row fills every one of its {header.Length} columns, it fills {cells.Length}");
            CheckCell(checks, header, cells, "run_headless", "True");
            CheckCell(checks, header, cells, "run_is_profiling", "True");
            CheckCell(checks, header, cells, "run_output", "Sweep");
            CheckCell(checks, header, cells, "sweep_cases", plannedCases.ToString(CultureInfo.InvariantCulture));
            CheckCell(checks, header, cells, "sweep_reports_per_case", plannedReports.ToString(CultureInfo.InvariantCulture));
            CheckCell(checks, header, cells, "sweep_rope_counts", string.Join(";", plannedRopes.Select(value => value.ToString(CultureInfo.InvariantCulture))));
            CheckCell(checks, header, cells, "sweep_particle_counts", string.Join(";", plannedParticles.Select(value => value.ToString(CultureInfo.InvariantCulture))));
        }
    }

    private static void CheckCell(SceneChecks checks, string[] header, string[] cells, string column, string expected)
    {
        var index = Array.IndexOf(header, column);
        var actual = index >= 0 && index < cells.Length ? cells[index] : "<missing>";
        checks.Check(actual == expected, $"the `{column}` column reads `{actual}` where it should read `{expected}`");
    }

    /// <summary> Splits one CSV line, including quoted cells, which a GPU or CPU name may need. </summary>
    private static string[] CsvCells(string line)
    {
        var cells = new List<string>();
        var cell = new StringBuilder();
        var quoted = false;

        for (var i = 0; i < line.Length; i++)
        {
            var character = line[i];

            if (quoted)
            {
                if (character == '"' && i + 1 < line.Length && line[i + 1] == '"')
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
        return cells.ToArray();
    }

    /// <summary> Reads the comparison document, which holds both rigs, every run and a verdict for every case. </summary>
    private static void CheckComparison(
        SceneChecks checks,
        string path,
        int runsPerArm,
        int windowsPerCase,
        int[] ropeCounts,
        int[] particleCounts,
        double thresholdPercent)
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
        var plannedCases = ropeCounts.Length * particleCounts.Length;
        var plannedRuns = runsPerArm * 2;

        var schema = json["schema"].GetValue<int>();
        checks.Check(schema == 2, $"the comparison carries schema 2, it carries {schema}");
        checks.Check(json["run"]["output"].GetValue<string>() == "Compare", "the comparison records its own output");
        checks.Check(settings["runs_per_arm"].GetValue<int>() == runsPerArm, "the comparison records its configured runs per arm");
        checks.Check(settings["windows_per_case"].GetValue<int>() == windowsPerCase, "the comparison records its configured windows per case");
        checks.Check(
            Math.Abs(settings["threshold_percent"].GetValue<double>() - thresholdPercent) < 0.0005,
            $"the comparison records the threshold it planned to use, it records {settings["threshold_percent"]}"
        );
        var baselineWidth = json["configurations"]["baseline"]["rig"]["rope_width"].GetValue<double>();
        var candidateWidth = json["configurations"]["candidate"]["rig"]["rope_width"].GetValue<double>();
        checks.Check(Mathf.IsEqualApprox((float)baselineWidth, 0.07f), $"the baseline keeps its rope width, it records {baselineWidth}");
        checks.Check(Mathf.IsEqualApprox((float)candidateWidth, 0.08f), $"the candidate keeps its rope width, it records {candidateWidth}");

        checks.Check(runs.Count == plannedRuns, $"the comparison holds its {plannedRuns} planned runs, it holds {runs.Count}");

        for (var i = 0; i < runs.Count; i++)
        {
            var expectedArm = i < runsPerArm ? "baseline" : "candidate";
            var expectedRun = (i % runsPerArm) + 1;
            var arm = runs[i]["arm"].GetValue<string>();
            var run = runs[i]["run"].GetValue<int>();
            var runCases = runs[i]["cases"].AsArray();

            checks.Check(arm == expectedArm, $"comparison run {i + 1} measures the {expectedArm}, it records `{arm}`");
            checks.Check(run == expectedRun, $"comparison run {i + 1} is run {expectedRun} of its arm, it records {run}");
            checks.Check(runCases.Count == plannedCases, $"comparison run {i + 1} carries its {plannedCases} planned case(s), it carries {runCases.Count}");

            for (var caseIndex = 0; caseIndex < runCases.Count; caseIndex++)
            {
                CheckCaseMapping(
                    checks, runCases[caseIndex], caseIndex + 1, ropeCounts, particleCounts,
                    $"comparison run {i + 1} entry {caseIndex + 1}"
                );
            }
        }

        checks.Check(cases.Count == plannedCases, $"the comparison judges its {plannedCases} planned case(s), it judges {cases.Count}");

        for (var caseIndex = 0; caseIndex < cases.Count; caseIndex++)
        {
            CheckCaseMapping(checks, cases[caseIndex], caseIndex + 1, ropeCounts, particleCounts, $"comparison case entry {caseIndex + 1}");
            checks.Check(
                cases[caseIndex]["step"]["baseline_average_us"].GetValue<double>() > 0.0
                && cases[caseIndex]["step"]["candidate_average_us"].GetValue<double>() > 0.0,
                $"comparison case {caseIndex + 1} records the average of each arm's step runs"
            );
            CheckVerdict(checks, cases[caseIndex], "step");
            CheckVerdict(checks, cases[caseIndex], "field");
            CheckVerdict(checks, cases[caseIndex], "tick");
        }
    }

    private static void CheckCaseMapping(
        SceneChecks checks, JsonNode element, int caseNumber, int[] ropeCounts, int[] particleCounts, string context)
    {
        var expectedRopes = ropeCounts[(caseNumber - 1) % ropeCounts.Length];
        var expectedParticles = particleCounts[(caseNumber - 1) / ropeCounts.Length];
        var mappedCase = element["case"].GetValue<int>();
        var ropes = element["ropes"].GetValue<int>();
        var particles = element["particles"].GetValue<int>();

        checks.Check(
            mappedCase == caseNumber && ropes == expectedRopes && particles == expectedParticles,
            $"{context} maps to case {caseNumber} with {expectedRopes} ropes and {expectedParticles} particles, "
            + $"it records case {mappedCase} with {ropes} ropes and {particles} particles"
        );
    }

    private static void CheckVerdict(SceneChecks checks, JsonNode comparisonCase, string metric)
    {
        var verdict = comparisonCase[metric]["verdict"].GetValue<string>();

        checks.Check(
            verdict is "faster" or "slower" or "no detectable change" or "unavailable",
            $"the {metric} metric carries a known verdict, it carries `{verdict}`"
        );
    }

    /// <summary> Removes the file a sweep wrote, so a run that failed leaves nothing behind either. </summary>
    private static void Remove(string path)
    {
        if (FileAccess.FileExists(path))
        {
            DirAccess.RemoveAbsolute(path);
        }
    }

    private readonly record struct ProgressSnapshot(
        RopeBenchmarkRunPhase Phase,
        int SnapshotWindowNumber,
        int SnapshotWindowCount,
        double Value,
        string Numbers,
        string Status
    );

    private readonly record struct ComparisonProgressSnapshot(
        int RunNumber,
        int TotalRuns,
        bool IsCandidate,
        int ArmRunNumber,
        bool IsFinishing,
        bool SweepRunning,
        int CaseNumber,
        int TotalCases,
        int CaseRopes,
        int CaseParticles,
        bool Visible,
        double Value,
        string Numbers,
        string Status
    );

    /// <summary> Captures the footer at every state change of a running standalone sweep, where the panel has already refreshed it. </summary>
    private sealed class SweepProgressProbe
    {
        private readonly RopeBenchmarkSweep _sweep;
        private readonly ProgressBar _bar;
        private readonly Label _numbers;
        private readonly Label _status;

        public SweepProgressProbe(RopeBenchmarkSweep sweep, ProgressBar bar, Label numbers, Label status)
        {
            _sweep = sweep;
            _bar = bar;
            _numbers = numbers;
            _status = status;
            _sweep.Changed += Record;
        }

        public List<ProgressSnapshot> Samples { get; } = [];

        public void Detach()
        {
            _sweep.Changed -= Record;
        }

        private void Record()
        {
            if (_sweep.IsRunning)
            {
                Samples.Add(
                    new ProgressSnapshot(
                        _sweep.Phase, _sweep.ProgressWindowNumber, _sweep.ProgressWindowCount, _bar.Value, _numbers.Text, _status.Text
                    )
                );
            }
        }
    }

    /// <summary> Captures the footer at every state change of a sweep or runner while a comparison is running. </summary>
    private sealed class ComparisonProgressProbe
    {
        private readonly RopeBenchmarkSweep _sweep;
        private readonly RopeBenchmarkRunner _runner;
        private readonly Control _block;
        private readonly ProgressBar _bar;
        private readonly Label _numbers;
        private readonly Label _status;

        public ComparisonProgressProbe(
            RopeBenchmarkSweep sweep, RopeBenchmarkRunner runner, Control block, ProgressBar bar, Label numbers, Label status)
        {
            _sweep = sweep;
            _runner = runner;
            _block = block;
            _bar = bar;
            _numbers = numbers;
            _status = status;
            _sweep.Changed += Record;
            _runner.Changed += Record;
        }

        public List<ComparisonProgressSnapshot> Samples { get; } = [];

        public void Detach()
        {
            _sweep.Changed -= Record;
            _runner.Changed -= Record;
        }

        private void Record()
        {
            if (_runner.IsRunning)
            {
                var sweepRunning = _sweep.IsRunning;
                Samples.Add(
                    new ComparisonProgressSnapshot(
                        _runner.RunNumber, _runner.TotalRuns, _runner.IsCandidate, _runner.ArmRunNumber, _runner.IsFinishing,
                        sweepRunning, sweepRunning ? _sweep.CaseNumber : 0, sweepRunning ? _sweep.TotalCases : 0,
                        sweepRunning ? _sweep.CaseRopes : 0, sweepRunning ? _sweep.CaseParticles : 0,
                        _block.Visible, _bar.Value, _numbers.Text, _status.Text
                    )
                );
            }
        }
    }

    #endregion
}
