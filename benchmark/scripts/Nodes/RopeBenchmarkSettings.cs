using Godot;
using System;
using System.Diagnostics;
using VerletRope4.Benchmark.Measurement.Cases;
using VerletRope4.Benchmark.Measurement.Comparisons;
using VerletRope4.Benchmark.Measurement.Progress;
using VerletRope4.Benchmark.Panel;
using VerletRope4.Benchmark.Report.Styling;
using VerletRope4.Benchmark.Report.View;
using VerletRope4.Utility;

namespace VerletRope4.Benchmark.Nodes;

/// <summary> Runtime settings for the rig, the report and the sweep, so a run never needs the inspector. </summary>
public partial class RopeBenchmarkSettings : CanvasLayer
{
    private const int RowColumns = 2;
    private const string PerformanceGuideUrl = "https://github.com/Tshmofen/verlet-rope-4/wiki/Guide-%E2%80%90-Performance";

    private RopeBenchmarkWindow _panel;
    private RopeBenchmarkRows _rows;
    private GridContainer _grid;
    private Button _applyButton;
    private Button _defaultButton;
    private Button _rebuildButton;
    private Button _sweepButton;
    private Button _baselineButton;
    private Button _compareButton;
    private Button _resultsButton;
    private Label _sweepStatus;
    private Label _resultStatus;
    private VBoxContainer _progressBlock;
    private ProgressBar _progressBar;
    private Label _progressNumbers;
    private SpinBox _particlesField;
    private SpinBox _ropesField;
    private Viewport _viewport;
    private RopeBenchmarkRig _rig;
    private RopeBenchmarkHud _hud;
    private RopeBenchmarkSweep _sweep;
    private RopeBenchmarkRunner _runner;
    private RopeBenchmarkResultsView _resultsView;
    private Window _window;
    private Vector2I _savedWindowMinSize;
    private readonly Stopwatch _runWatch = new();
    private bool _isStaged;
    private bool _wasSweeping;
    private bool _wasBusy;
    private bool _hasSavedWindowMinSize;
    private bool _isFitPending;
    private int _shownPercent = -1;
    private int _shownElapsedSeconds = -1;
    private ProgressState _shownProgressState;

    [Export] public NodePath RigPath { get; set; } = new("../Ropes");
    [Export] public NodePath HudPath { get; set; } = new("../Hud");
    [Export] public NodePath SweepPath { get; set; } = new("../Sweep");
    [Export] public NodePath RunnerPath { get; set; } = new("../Runner");

    public override void _Ready()
    {
        _rig = GetNodeOrNull<RopeBenchmarkRig>(RigPath);
        _hud = GetNodeOrNull<RopeBenchmarkHud>(HudPath);
        _sweep = GetNodeOrNull<RopeBenchmarkSweep>(SweepPath);
        _runner = GetNodeOrNull<RopeBenchmarkRunner>(RunnerPath);

        if (_rig == null)
        {
            GD.PushWarning($"`{Name}` found no `RopeBenchmarkRig` at `{RigPath}`, so there is nothing to configure.");
            return;
        }

        CreatePanel();
        _rows = new RopeBenchmarkRows(_grid, Stage);
        BuildRows();
        CreateActions();
        _resultsView = new RopeBenchmarkResultsView(this, SuppressReport);

        _viewport = GetViewport();

        if (NodeUtility.IsHeadless)
        {
            _panel.Panel.Visible = false;
        }
        else
        {
            _window = GetWindow();
            _savedWindowMinSize = _window.MinSize;
            _hasSavedWindowMinSize = true;
        }

        _viewport.SizeChanged += FitPanel;
        FitPanel();
        if (_hasSavedWindowMinSize)
        {
            GrantWindowMinimumWidth();
        }

        _sweep?.Changed += UpdateSweep;
        _runner?.Changed += UpdateRunner;
        _sweep?.Finished += ShowSweepResult;
        _runner?.Completed += ShowComparisonResult;
        UpdateSweep();
    }

    public override void _Process(double delta)
    {
        _resultsView?.UpdateCopyFeedback(delta);
        UpdateProgress();
    }

    public override void _Input(InputEvent @event)
    {
        if (_panel == null || @event is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.F1 })
        {
            return;
        }

        _panel.Toggle();
        GetViewport().SetInputAsHandled();
    }

    public override void _ExitTree()
    {
        _sweep?.Changed -= UpdateSweep;
        _runner?.Changed -= UpdateRunner;
        _sweep?.Finished -= ShowSweepResult;
        _runner?.Completed -= ShowComparisonResult;
        _hud?.SuppressReport(false);
        _hud?.ReleaseLayout();
        if (_hasSavedWindowMinSize)
        {
            _window.MinSize = _savedWindowMinSize;
            _hasSavedWindowMinSize = false;
        }

        if (_panel == null)
        {
            return;
        }

        _viewport.SizeChanged -= FitPanel;
    }

    #region Rows

    private void BuildRows()
    {
        _rows.AddSection("Field");
        _ropesField = _rows.AddInt(
            _rig, "Ropes", nameof(RopeBenchmarkRig.RopeCount), () => _rig.RopeCount, value => _rig.RopeCount = value,
            "Amount of ropes in the field; the rectangle is shared, so more ropes pack the same area more densely."
        );
        _rows.AddFloat(
            _rig, "Width", nameof(RopeBenchmarkRig.FieldWidth), () => _rig.FieldWidth, value => _rig.FieldWidth = value,
            "Width of the rectangle the field is spread over, along X."
        );
        _rows.AddFloat(
            _rig, "Depth", nameof(RopeBenchmarkRig.FieldDepth), () => _rig.FieldDepth, value => _rig.FieldDepth = value,
            "Depth of the same rectangle, along Z."
        );
        _rows.AddFloat(
            _rig, "Padding", nameof(RopeBenchmarkRig.FieldPadding), () => _rig.FieldPadding, value => _rig.FieldPadding = value,
            "Inset the field keeps from the edges of that rectangle."
        );
        _rows.AddFloat(
            _rig, "Anchors", nameof(RopeBenchmarkRig.AnchorHeight), () => _rig.AnchorHeight, value => _rig.AnchorHeight = value,
            "Height both anchors of every rope sit at; the default 3 m rope sags about 1.45 m below them."
        );
        _rows.AddFloat(
            _rig, "Gap", nameof(RopeBenchmarkRig.AnchorGap), () => _rig.AnchorGap, value => _rig.AnchorGap = value,
            "Horizontal distance between the two anchors of one rope; it sets how much slack the hanging length has."
        );

        _rows.AddSection("Rope");
        _particlesField = _rows.AddInt(
            _rig, "Particles", nameof(RopeBenchmarkRig.SimulationParticles), () => _rig.SimulationParticles, value => _rig.SimulationParticles = value,
            "Particles per rope, one segment less."
        );
        _rows.AddInt(
            _rig, "Preprocess", nameof(RopeBenchmarkRig.PreprocessIterations), () => _rig.PreprocessIterations, value => _rig.PreprocessIterations = value,
            "Steps every rope is pre-processed with when the field is built, so it starts hanging instead of stretched straight."
        );
        _rows.AddFloat(
            _rig, "Length", nameof(RopeBenchmarkRig.RopeLength), () => _rig.RopeLength, value => _rig.RopeLength = value,
            "Length of the rope laid between the two anchors."
        );
        _rows.AddFloat(
            _rig, "Rope width", nameof(RopeBenchmarkRig.RopeWidth), () => _rig.RopeWidth, value => _rig.RopeWidth = value,
            "Visual width of the rope mesh; the simulation never reads it."
        );
        _rows.AddInt(
            _rig, "Passes", nameof(RopeBenchmarkRig.StiffnessIterations), () => _rig.StiffnessIterations, value => _rig.StiffnessIterations = value,
            "How many times the stiffness solver runs per step."
        );
        _rows.AddFloat(
            _rig, "Stiffness", nameof(RopeBenchmarkRig.Stiffness), () => _rig.Stiffness, value => _rig.Stiffness = value,
            "Share of the correction the stiffness pass applies; a lower value gives a softer rope."
        );
        _rows.AddFloat(
            _rig, "Damping", nameof(RopeBenchmarkRig.DampingFactor), () => _rig.DampingFactor, value => _rig.DampingFactor = value,
            "Velocity damping of the whole rope."
        );
        _rows.AddChoice("Mesh", () => _rig.MeshType, value => _rig.MeshType = value, "Ribbon or tube mesh for the rope.");
        _rows.AddChoice(
            "Render", () => _rig.RenderMode, value => _rig.RenderMode = value,
            "When the mesh is rebuilt: on the physics tick, on the physics tick plus movement, or every process frame."
        );

        _rows.AddSection("Collision");
        _rows.AddFlag(
            "Self collide", () => _rig.IsSelfColliding, value => _rig.IsSelfColliding = value,
            "Whether the self-collision pass runs at all."
        );
        _rows.AddFloat(
            _rig, "Radius", nameof(RopeBenchmarkRig.SelfCollisionRadius), () => _rig.SelfCollisionRadius, value => _rig.SelfCollisionRadius = value,
            "Particle radius the self-collision pass keeps apart; it decides how many pairs it has to push."
        );
        _rows.AddChoice(
            "Collision", () => _rig.CollisionBehavior, value => _rig.CollisionBehavior = value,
            "Whether rope collisions are solved at all; None is the physics-only measurement."
        );
        _rows.AddChoice(
            "Type", () => _rig.CollisionType, value => _rig.CollisionType = value,
            "Which bodies rope collisions look for: static only, dynamic only, or both."
        );
        _rows.AddInt(
            _rig, "Max hits", nameof(RopeBenchmarkRig.MaxDynamicCollisions), () => _rig.MaxDynamicCollisions, value => _rig.MaxDynamicCollisions = value,
            "Boxes one rope sorts out of the dynamic overlap query, which caps what a crowded field costs per particle."
        );
        _rows.AddInt(
            _rig, "Box count", nameof(RopeBenchmarkRig.DynamicBodyCount), () => _rig.DynamicBodyCount, value => _rig.DynamicBodyCount = value,
            "Amount of boxes dropped on the ground under the ropes; several share a cell once they outnumber the ropes."
        );
        _rows.AddFloat(
            _rig, "Box size", nameof(RopeBenchmarkRig.DynamicBodySize), () => _rig.DynamicBodySize, value => _rig.DynamicBodySize = value,
            "Size of each box dropped under the ropes."
        );

        if (_hud != null)
        {
            _rows.AddSection("Measure");
            _rows.AddInt(
                _hud, "Warmup", nameof(RopeBenchmarkHud.WarmupWindows), () => _hud.WarmupWindows, value => _hud.WarmupWindows = value,
                "Number of measurement windows skipped before the first report."
            );
            _rows.AddInt(
                _hud, "Frames", nameof(RopeBenchmarkHud.SampleFrames), () => _hud.SampleFrames, value => _hud.SampleFrames = value,
                "Frames in each measurement window."
            );
            _rows.AddInt(
                _hud, "Repeats", nameof(RopeBenchmarkHud.Repeats), () => _hud.Repeats, value => _hud.Repeats = value,
                "Windows the Repeat row looks back over; it needs at least two windows to show."
            );
            _rows.AddFlag(
                "Profiling", () => _hud.IsProfiling, value => _hud.IsProfiling = value,
                "Whether the phases are measured at all."
            );
            _rows.AddChoice(
                "Pacing", () => _hud.FramePacing, value => _hud.FramePacing = value,
                "Project leaves VSync and the frame cap to the project; Uncapped disables both while the benchmark is open."
            );
            _rows.AddFloat(
                _hud, "Target tick", nameof(RopeBenchmarkHud.TargetFrameMilliseconds), () => _hud.TargetFrameMilliseconds,
                value => _hud.TargetFrameMilliseconds = value,
                "Budget in milliseconds used by Field and Limit; 0 follows the physics rate."
            );
            _rows.AddSection("Output");
            _rows.AddFlag(
                "Printing", () => _hud.IsPrinting, value => _hud.IsPrinting = value,
                "Also print each report to the output console."
            );
            _rows.AddChoice(
                "Output", () => _hud.Output, value => _hud.Output = value,
                "Files written: Off writes nothing; Run writes one JSON object per window; Sweep writes JSON and CSV per case when a sweep runs."
            );
            _rows.AddPath(
                "JSON path", nameof(RopeBenchmarkHud.JsonPath), () => _hud.JsonPath, value => _hud.JsonPath = value,
                "Where the report JSON array is written; blank leaves it unwritten."
            );

            if (_sweep != null)
            {
                _rows.AddPath(
                    "CSV path", nameof(RopeBenchmarkSweep.CsvPath), () => _sweep.CsvPath, value => _sweep.CsvPath = value,
                    "Where the sweep case CSV is written; blank leaves it and its configuration sidecar unwritten."
                );
            }
        }

        if (_sweep != null)
        {
            _rows.AddSection("Sweep");
            _rows.AddCounts(
                "Ropes", nameof(RopeBenchmarkSweep.RopeCounts), () => _sweep.RopeCounts, value => _sweep.RopeCounts = value,
                RopeBenchmarkRig.MinRopeCount, RopeBenchmarkRig.MaxRopeCount, "Comma-separated rope counts to measure, from 1 to 200."
            );
            _rows.AddCounts(
                "Particles", nameof(RopeBenchmarkSweep.ParticleCounts), () => _sweep.ParticleCounts, value => _sweep.ParticleCounts = value,
                RopeBenchmarkRig.MinParticles, RopeBenchmarkRig.MaxParticles, "Comma-separated particle counts to measure, from 3 to 100."
            );
            _rows.AddInt(
                _sweep, "Reports", nameof(RopeBenchmarkSweep.ReportsPerCase), () => _sweep.ReportsPerCase, value => _sweep.ReportsPerCase = value,
                "Windows collected for each sweep case; their median is the case's reported result."
            );
        }

        if (_runner != null)
        {
            _rows.AddSection("Compare");
            _rows.AddInt(
                _runner, "Runs", nameof(RopeBenchmarkRunner.RunsPerArm), () => _runner.RunsPerArm, value => _runner.RunsPerArm = value,
                "Complete sweeps each arm measures; their per-case values are averaged."
            );
            _rows.AddInt(
                _runner, "Windows", nameof(RopeBenchmarkRunner.WindowsPerCase), () => _runner.WindowsPerCase, value => _runner.WindowsPerCase = value,
                "Measurement windows collected for each comparison case; their median is the case's reported result."
            );
            _rows.AddFloat(
                _runner, "Threshold", nameof(RopeBenchmarkRunner.ThresholdPercent), () => _runner.ThresholdPercent, value => _runner.ThresholdPercent = value,
                "Percentage change a comparison must exceed to call it faster or slower."
            );
            _rows.AddPath(
                "Compare path", nameof(RopeBenchmarkRunner.ResultPath), () => _runner.ResultPath, value => _runner.ResultPath = value,
                "Where the comparison JSON is written; blank leaves it unwritten."
            );
        }

        if (_hud != null)
        {
            _rows.AddSection("Display");
            _rows.AddInt(
                _hud, "Font size", nameof(RopeBenchmarkHud.FontSize), () => _hud.FontSize, value => _hud.FontSize = value,
                "Font size at Ref width, which both windows scale from."
            );
            _rows.AddInt(
                _hud, "Ref width", nameof(RopeBenchmarkHud.ReferenceWidth), () => _hud.ReferenceWidth, value => _hud.ReferenceWidth = value,
                "Viewport width in pixels that Font size is designed for."
            );
        }
    }

    #endregion

    #region Actions

    private void CreateActions()
    {
        var footer = new VBoxContainer { Name = "Footer" };
        var actions = new HBoxContainer { Name = "Actions" };
        var compareActions = new HBoxContainer { Name = "Compare" };
        var result = new HBoxContainer { Name = "Result" };
        var keys = new HBoxContainer { Name = "Keys" };

        _applyButton = new Button
        {
            Name = "Apply",
            Text = "Apply",
            Disabled = true,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            TooltipText = "Apply the staged rows and restart the warm-up."
        };
        _applyButton.Pressed += ApplySettings;

        _rebuildButton = CreateAction("Rebuild", () => _rig.Regenerate());
        _rebuildButton.TooltipText = "Rebuild the field from the values the nodes already carry.";
        _defaultButton = CreateAction("Default", RestoreDefaults);
        _defaultButton.TooltipText = "Restore the scene's starting values and apply them immediately.";
        _sweepButton = CreateAction("Sweep", ToggleSweep);
        _sweepButton.TooltipText = "Run the rope and particle sweep; while it runs, Cancel stops it.";
        _baselineButton = CreateAction("Set base", CaptureBaseline);
        _baselineButton.TooltipText = "Save the applied rig as the baseline for Compare; measurement settings are shared.";
        _compareButton = CreateAction("Compare", ToggleComparison);
        _compareButton.TooltipText = "Compare the applied rig with the saved baseline; set a baseline first.";
        _resultsButton = CreateAction("Results", ShowResults, false);
        _resultsButton.Disabled = true;
        _resultsButton.TooltipText = "Show the latest sweep or comparison results in the report slot.";
        _resultStatus = RopeBenchmarkTheme.CreateHint("No results yet");
        _resultStatus.Name = "Summary";
        _resultStatus.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _sweepStatus = RopeBenchmarkTheme.CreateHint(string.Empty);
        _sweepStatus.Name = "Status";
        _sweepStatus.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _progressBlock = new VBoxContainer { Name = "Progress", Visible = false };
        _progressBar = new ProgressBar
        {
            Name = "Bar",
            MinValue = 0.0,
            MaxValue = 100.0,
            ShowPercentage = false,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        _progressBar.AddThemeStyleboxOverride("background", RopeBenchmarkTheme.CreateInputStyle());
        _progressBar.AddThemeStyleboxOverride("fill", RopeBenchmarkTheme.CreateProgressStyle());
        _progressNumbers = RopeBenchmarkTheme.CreateHint("0% | elapsed 00:00");
        _progressNumbers.Name = "Numbers";
        _progressNumbers.HorizontalAlignment = HorizontalAlignment.Right;
        _progressBlock.AddChild(_progressBar);
        _progressBlock.AddChild(_progressNumbers);

        actions.AddChild(_rebuildButton);
        actions.AddChild(_defaultButton);
        actions.AddChild(_sweepButton);
        compareActions.AddChild(_baselineButton);
        compareActions.AddChild(_compareButton);
        result.AddChild(_resultStatus);
        result.AddChild(_resultsButton);

        keys.AddChild(RopeBenchmarkTheme.CreateHint("F1 settings | F2 report"));
        var quitButton = CreateAction("Quit", () => GetTree().Quit(), false);
        quitButton.TooltipText = "End the benchmark run.";
        keys.AddChild(quitButton);

        footer.AddChild(new HSeparator());
        footer.AddChild(_progressBlock);
        footer.AddChild(_sweepStatus);
        footer.AddChild(result);
        footer.AddChild(_applyButton);
        footer.AddChild(actions);
        footer.AddChild(compareActions);
        footer.AddChild(keys);
        _panel.Box.AddChild(footer);
    }

    private void Stage()
    {
        _isStaged = true;
        UpdateStatus();
        UpdateActions();
    }

    private void ApplySettings()
    {
        _rows.Apply();
        _isStaged = false;
        UpdateActions();
        _hud?.RestartMeasurement();
        _hud?.RefreshLayout();
        FitPanel();
        QueueSettledFit();
        UpdateSweep();
    }

    private void RestoreDefaults()
    {
        _rows.Restore();
        ApplySettings();
    }

    private void ToggleSweep()
    {
        if (_sweep == null)
        {
            GD.PushWarning($"`{Name}` found no `RopeBenchmarkSweep` at `{SweepPath}`, so there is nothing to sweep.");

            return;
        }

        if (_sweep.IsRunning)
        {
            _sweep.CancelSweep();
            return;
        }

        if (!RequireAppliedRows())
        {
            return;
        }

        _sweep.StartSweep();
    }

    private void UpdateSweep()
    {
        if (_sweep != null && (_sweep.IsRunning || _wasSweeping))
        {
            // The sweep writes the field's own counts, so the two rows above it follow it until it puts them back.
            _ropesField.SetValueNoSignal(_rig.RopeCount);
            _particlesField.SetValueNoSignal(_rig.SimulationParticles);
        }

        _wasSweeping = _sweep is { IsRunning: true };
        UpdateStatus();
        UpdateActions();
    }

    private void UpdateRunner()
    {
        UpdateStatus();
        UpdateActions();
    }

    private void UpdateStatus()
    {
        var isBusy = IsBusy();

        if (isBusy && !_wasBusy)
        {
            _runWatch.Restart();
            _shownPercent = -1;
            _shownElapsedSeconds = -1;
        }
        else if (!isBusy && _wasBusy)
        {
            _runWatch.Stop();
        }

        _wasBusy = isBusy;
        _progressBlock.Visible = isBusy;
        _sweepStatus.Text = DescribeStatus();
        _shownProgressState = CaptureProgressState();

        if (isBusy)
        {
            UpdateProgress();
        }
    }

    private string DescribeStatus()
    {
        if (_runner is { IsRunning: true })
        {
            var progress = $"Compare {_runner.RunNumber}/{_runner.TotalRuns} runs";

            if (_runner.IsFinishing)
            {
                return $"{progress} | finishing comparison";
            }

            var run = $"{(_runner.IsCandidate ? "candidate" : "baseline")} run {_runner.ArmRunNumber}/{_runner.RunsPerArm}";

            return _sweep is { IsRunning: true }
                ? $"{progress} | {run} | {DescribeSweepProgress()}"
                : $"{progress} | {run} | finishing run";
        }

        var sweep = DescribeSweep();
        var status = _runner is { HasBaseline: true } ? $"Baseline set | {sweep}" : sweep;

        return _isStaged ? $"Apply first | {status}" : status;
    }

    private void UpdateProgress()
    {
        if (!_wasBusy)
        {
            return;
        }

        var fraction = _runner is { IsRunning: true } ? _runner.ProgressFraction : _sweep?.ProgressFraction ?? 0.0;
        var percent = Math.Clamp((int)Math.Floor(Math.Clamp(fraction, 0.0, 1.0) * 100.0), 0, 99);
        var elapsedSeconds = (int)_runWatch.Elapsed.TotalSeconds;
        var hasChanged = false;
        var progressState = CaptureProgressState();

        if (percent != _shownPercent)
        {
            _shownPercent = percent;
            _progressBar.Value = percent;
            hasChanged = true;
        }

        if (elapsedSeconds != _shownElapsedSeconds)
        {
            _shownElapsedSeconds = elapsedSeconds;
            hasChanged = true;
        }

        if (progressState != _shownProgressState)
        {
            _shownProgressState = progressState;
            _sweepStatus.Text = DescribeStatus();
        }

        if (hasChanged)
        {
            _progressNumbers.Text = $"{percent}% | elapsed {Elapsed(elapsedSeconds)}";
        }
    }

    private bool IsBusy()
    {
        return _sweep is { IsRunning: true } || _runner is { IsRunning: true };
    }

    private static string Elapsed(int seconds)
    {
        var time = TimeSpan.FromSeconds(seconds);

        return time.TotalHours >= 1.0
            ? $"{(int)time.TotalHours:00}:{time.Minutes:00}:{time.Seconds:00}"
            : $"{time.Minutes:00}:{time.Seconds:00}";
    }

    private ProgressState CaptureProgressState()
    {
        if (_runner is { IsRunning: true })
        {
            return new ProgressState(
                true,
                _sweep is { IsRunning: true } ? _sweep.Phase : RopeBenchmarkRunPhase.Finishing,
                _runner.RunNumber,
                _runner.IsCandidate,
                _runner.ArmRunNumber,
                _runner.IsFinishing,
                _sweep?.CaseNumber ?? 0,
                _sweep?.TotalCases ?? 0,
                _sweep is { IsRunning: true } ? _sweep.CaseRopes : 0,
                _sweep is { IsRunning: true } ? _sweep.CaseParticles : 0,
                _sweep is { IsRunning: true } ? _sweep.ProgressWindowNumber : 0,
                _sweep is { IsRunning: true } ? _sweep.ProgressWindowCount : 0
            );
        }

        if (_sweep is { IsRunning: true })
        {
            return new ProgressState(
                false,
                _sweep.Phase,
                0,
                false,
                0,
                false,
                _sweep.CaseNumber,
                _sweep.TotalCases,
                _sweep.CaseRopes,
                _sweep.CaseParticles,
                _sweep.ProgressWindowNumber,
                _sweep.ProgressWindowCount
            );
        }

        return default;
    }

    private void UpdateActions()
    {
        var isSweeping = _sweep is { IsRunning: true };
        var isComparing = _runner is { IsRunning: true };
        var isStandaloneSweep = isSweeping && !isComparing;
        var isBusy = isSweeping || isComparing;

        _sweepButton.Text = isStandaloneSweep ? "Cancel" : "Sweep";
        _compareButton.Text = isComparing ? "Cancel" : "Compare";
        _applyButton.Disabled = isBusy || !_isStaged;
        _rebuildButton.Disabled = isBusy;
        _defaultButton.Disabled = isBusy;
        _sweepButton.Disabled = isComparing || (!isStandaloneSweep && (_isStaged || _sweep is not { HasCounts: true }));
        _baselineButton.Disabled = isBusy || _isStaged || _runner == null;
        _compareButton.Disabled = !isComparing && (isBusy || _isStaged || _runner is not { HasBaseline: true });
    }

    private void CaptureBaseline()
    {
        if (_runner == null)
        {
            GD.PushWarning($"`{Name}` found no `RopeBenchmarkRunner` at `{RunnerPath}`, so it has no baseline to capture.");
            return;
        }

        if (!RequireAppliedRows())
        {
            return;
        }

        _runner.CaptureBaseline();
    }

    private void ToggleComparison()
    {
        if (_runner == null)
        {
            GD.PushWarning($"`{Name}` found no `RopeBenchmarkRunner` at `{RunnerPath}`, so it has nothing to compare.");
            return;
        }

        if (_runner.IsRunning)
        {
            _runner.CancelComparison();
            return;
        }

        if (!RequireAppliedRows())
        {
            return;
        }

        _runner.StartComparison();
    }

    private void ShowResults()
    {
        _resultsView.Open();
    }

    private void ShowSweepResult(RopeBenchmarkSweepResult result)
    {
        if (_runner is { IsRunning: true })
        {
            return;
        }

        _resultsView.ShowSweep(result);
        _resultsButton.Disabled = false;
        SetResultSummary(
            result.IsComplete
                ? $"Sweep complete | {(result.Cases.Count == 1 ? "1 case" : $"{result.Cases.Count} cases")}"
                : $"Sweep cancelled | {result.Cases.Count} of {result.TotalCases} cases",
            result.IsComplete ? RopeBenchmarkTheme.CountColor : RopeBenchmarkTheme.ShareColor
        );
    }

    private void ShowComparisonResult(RopeBenchmarkComparison comparison)
    {
        _resultsView.ShowComparison(comparison);
        _resultsButton.Disabled = false;
        SetResultSummary($"Compare complete | {comparison.Cases.Count * 3} verdicts", RopeBenchmarkTheme.CountColor);
    }

    private void SetResultSummary(string text, string color)
    {
        _resultStatus.Text = text;
        _resultStatus.AddThemeColorOverride("font_color", new Color(color));
    }

    private void SuppressReport(bool suppressed)
    {
        _hud?.SuppressReport(suppressed);
    }

    private string DescribeSweep()
    {
        if (_sweep == null)
        {
            return "Sweep node not connected";
        }

        if (_sweep.IsRunning)
        {
            return $"Sweep {DescribeSweepProgress()}";
        }

        if (!_sweep.HasCounts)
        {
            return "Sweep needs rope and particle counts";
        }

        return $"Sweep {RopeBenchmarkCounts.Describe(_sweep.RopeCounts)} x {RopeBenchmarkCounts.Describe(_sweep.ParticleCounts)}";
    }

    private string DescribeSweepProgress()
    {
        var position = $"case {_sweep.CaseNumber}/{_sweep.TotalCases} | {_sweep.CaseRopes}x{_sweep.CaseParticles}";
        var stage = _sweep.Phase switch
        {
            RopeBenchmarkRunPhase.Rebuilding => "rebuilding field",
            RopeBenchmarkRunPhase.WarmingUp => $"warming up {_sweep.ProgressWindowNumber}/{_sweep.ProgressWindowCount}",
            RopeBenchmarkRunPhase.Measuring => $"window {_sweep.ProgressWindowNumber}/{_sweep.ProgressWindowCount}",
            RopeBenchmarkRunPhase.Finishing => _sweep.CaseNumber >= _sweep.TotalCases ? "finishing sweep" : "finishing case",
            _ => "finishing arm"
        };

        return $"{position} | {stage}";
    }

    private bool RequireAppliedRows()
    {
        if (!_isStaged)
        {
            return true;
        }

        GD.PushWarning($"`{Name}` has unapplied rows, so press Apply or Default before starting a run.");
        return false;
    }

    private static Button CreateAction(string text, Action action, bool isExpanding = true)
    {
        var button = new Button { Name = text, Text = text };
        if (isExpanding)
        {
            button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        }

        button.Pressed += action;
        return button;
    }

    #endregion

    #region Panel

    private readonly record struct ProgressState(
        bool Comparing,
        RopeBenchmarkRunPhase Phase,
        int RunNumber,
        bool IsCandidate,
        int ArmRunNumber,
        bool IsFinishing,
        int CaseNumber,
        int TotalCases,
        int Ropes,
        int Particles,
        int WindowNumber,
        int WindowCount
    );

    private void CreatePanel()
    {
        var scroll = new ScrollContainer
        {
            Name = "Scroll",
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };

        var guide = new LinkButton
        {
            Name = "Guide",
            Text = "Performance guide",
            Uri = PerformanceGuideUrl,
            Underline = LinkButton.UnderlineMode.Always,
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd,
            TooltipText = "Open the performance guide in the default browser."
        };
        _panel = new RopeBenchmarkWindow("Panel", "Settings", guide);
        _grid = new GridContainer { Name = "Rows", Columns = RowColumns, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };

        scroll.AddChild(_grid);
        _panel.Box.AddChild(scroll);
        _panel.Panel.MinimumSizeChanged += _panel.Panel.ResetSize;
        AddChild(_panel.Panel);
    }

    private void FitPanel()
    {
        var viewportSize = _viewport.GetVisibleRect().Size;
        var requestedFontSize = Mathf.Max(1, _hud?.FontSize ?? RopeBenchmarkTheme.DefaultFontSize);
        var referenceWidth = Mathf.Max(1, _hud?.ReferenceWidth ?? (int)viewportSize.X);
        var layout = FitSettingsLayout(requestedFontSize, referenceWidth, viewportSize);

        ApplySettingsTypography(layout);
        _panel.Panel.CustomMinimumSize = new Vector2(layout.SettingsWidth, RopeBenchmarkTheme.WindowHeight(viewportSize, layout.Margin));
        _panel.Place(layout.SettingsLeft, layout.Margin);
        _hud?.ApplyLayout(layout);
        _resultsView?.Fit(layout);
    }

    /// <summary>
    /// The controls' own minimum width can exceed the text budget, especially under fallback fonts, so after each candidate
    /// is applied that measured width is reserved and the font is reduced until both windows and their gaps fit.
    /// </summary>
    private RopeBenchmarkTheme.WindowLayout FitSettingsLayout(int requestedFontSize, int referenceWidth, Vector2 viewportSize)
    {
        var candidate = RopeBenchmarkTheme.RequestedFontSize(requestedFontSize, referenceWidth, viewportSize);

        while (true)
        {
            var spacing = RopeBenchmarkTheme.LayoutForFont(candidate, requestedFontSize, viewportSize);
            ApplySettingsTypography(spacing);
            _panel.Panel.CustomMinimumSize = new Vector2(0.0f, RopeBenchmarkTheme.WindowHeight(viewportSize, spacing.Margin));
            RefreshMinimumSizes(_panel.Panel);
            var layout = RopeBenchmarkTheme.LayoutForFont(
                candidate, requestedFontSize, viewportSize, _panel.Panel.GetCombinedMinimumSize().X
            );

            if (candidate <= 1 || layout.ReportLeft + layout.ReportWidth <= viewportSize.X)
            {
                return layout;
            }

            candidate--;
        }
    }

    private void ApplySettingsTypography(RopeBenchmarkTheme.WindowLayout layout)
    {
        _panel.Theme.DefaultFontSize = layout.FontSize;
        _panel.Style.SetContentMarginAll(layout.Padding);
        _progressBar.CustomMinimumSize = new Vector2(0.0f, RopeBenchmarkTheme.ControlHeight(layout.FontSize, layout.Padding));
        _grid.AddThemeConstantOverride("h_separation", layout.Padding);
        _grid.AddThemeConstantOverride("v_separation", RopeBenchmarkTheme.RowGap(layout.Padding));
        _rows.Fit(layout.FontSize, layout.Padding);
    }

    private void GrantWindowMinimumWidth()
    {
        _window.MinSize = new Vector2I(
            Mathf.Max(_savedWindowMinSize.X, RopeBenchmarkTheme.MinimumViewportWidth()), _savedWindowMinSize.Y
        );
    }

    /// <summary> Invalidates the controls' minimum-size caches bottom-up after their font and padding changed.</summary>
    private static void RefreshMinimumSizes(Node node)
    {
        foreach (var child in node.GetChildren())
        {
            RefreshMinimumSizes(child);
        }

        if (node is Control control)
        {
            control.UpdateMinimumSize();
        }
    }

    /// <summary> Refits once the controls have adopted the new theme, so a shrink can release the previous font's width.</summary>
    private void QueueSettledFit()
    {
        if (_isFitPending)
        {
            return;
        }

        _isFitPending = true;
        GetTree().CreateTimer(0.0).Timeout += SettledFit;
    }

    private void SettledFit()
    {
        _isFitPending = false;
        if (!IsInsideTree())
        {
            return;
        }

        FitPanel();
    }

    #endregion
}
