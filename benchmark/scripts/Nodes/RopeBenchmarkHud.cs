using Godot;
using System;
using VerletRope4.Benchmark.Measurement.Sampling;
using VerletRope4.Benchmark.Report.Json;
using VerletRope4.Benchmark.Report.Output;
using VerletRope4.Benchmark.Report.Styling;
using VerletRope4.Benchmark.Report.Text;
using VerletRope4.Benchmark.Report.View;
using VerletRope4.Profiling;
using VerletRope4.Utility;

namespace VerletRope4.Benchmark.Nodes;

/// <summary>
/// Measures the benchmark scene over windows of <see cref="SampleFrames"/> frames and reports each window on screen and,
/// when <see cref="IsPrinting"/> is on, through <see cref="GD.Print(string)"/>, adding it to <see cref="JsonPath"/> when
/// <see cref="Output"/> is `Run`. Printing is on by default and forced on in a headless run, and `Sweep` writes case
/// files only while a sweep is running. The per-phase part of a report comes from <see cref="RopeProfiler"/>, which this
/// node enables for as long as it is in the tree.
/// </summary>
public partial class RopeBenchmarkHud : CanvasLayer
{
    private const int HeadlessReportCount = 2;
    private const double MillisecondsPerSecond = 1000.0;

    private readonly RopeBenchmarkSampler _sampler = new();

    private RopeBenchmarkJsonRun _jsonRun;
    private RopeBenchmarkReportView _reportView;
    private RopeBenchmarkRig _rig;
    private Viewport _viewport;
    private bool _hasWarnedSweepWithoutSweep;
    private bool _hasFittedLayout;
    private int _generation;
    private int _reportCount;
    private bool _isComparing;
    private bool _isProfiling = true;
    private RopeBenchmarkFramePacing _framePacing = RopeBenchmarkFramePacing.Project;
    private RopeBenchmarkOutput _output;
    private bool _wasProfilingEnabled;
    private DisplayServer.VSyncMode _savedVsyncMode;
    private int _savedMaxFps;
    private bool _hasSavedFramePacing;

    [Export] public NodePath RigPath { get; set; } = new("../Ropes");
    [Export(PropertyHint.Range, "10,1200")] public int SampleFrames { get; set; } = 120;
    /// <summary> Windows discarded before the first report, which is what building the field and warming up cost. </summary>
    [Export(PropertyHint.Range, "0,20")] public int WarmupWindows { get; set; } = 3;
    /// <summary> Recent windows the `Repeat` row keeps, each contributing its mean step and field cost. </summary>
    [Export(PropertyHint.Range, "1,10")] public int Repeats { get; set; } = 3;

    [Export]
    public bool IsProfiling
    {
        get => _isProfiling;
        set
        {
            if (_isProfiling == value)
            {
                return;
            }

            _isProfiling = value;

            if (!IsInsideTree())
            {
                return;
            }

            RopeProfiler.IsEnabled = value;
            _sampler.Restart();
        }
    }

    /// <summary> Prints every report as well as drawing it, which is on by default so a run can be logged without changing a row. </summary>
    [Export] public bool IsPrinting { get; set; } = true;

    /// <summary> Whether the run leaves frame pacing to the project or removes the vsync and frame cap for its reports. </summary>
    [Export]
    public RopeBenchmarkFramePacing FramePacing
    {
        get => _framePacing;
        set
        {
            if (_framePacing == value)
            {
                return;
            }

            _framePacing = value;

            if (!IsInsideTree())
            {
                return;
            }

            ApplyFramePacing();
            _sampler.Restart();
        }
    }

    /// <summary> What a run writes to files: nothing, the full report of every window, or one object per completed sweep case. </summary>
    [Export]
    public RopeBenchmarkOutput Output
    {
        get => _output;
        set
        {
            if (_output == value)
            {
                return;
            }

            _output = value;

            if (value != RopeBenchmarkOutput.Run)
            {
                _jsonRun?.Close();
            }
        }
    }

    /// <summary> Whether a sweep currently owns the window reports of this HUD, which suppresses the `Sweep` warning and is set by `RopeBenchmarkSweep`. </summary>
    public bool IsSweeping { get; set; }

    /// <summary> Whether a comparison currently owns the window reports, which keeps them out of its file until the comparison ends. </summary>
    public bool IsComparing
    {
        get => _isComparing;
        set
        {
            if (_isComparing == value)
            {
                return;
            }

            _isComparing = value;

            if (value)
            {
                _jsonRun?.Pause();
            }
        }
    }

    /// <summary> File every report is added to as one element of a JSON array, which a sweep or a spreadsheet reads; blank leaves it unwritten. </summary>
    [Export] public string JsonPath { get; set; } = "res://.temp/verlet-rope-benchmark.json";

    /// <summary> Tick time a report compares the field against. Zero follows the physics rate of the engine, which is one 60 fps tick. </summary>
    [Export(PropertyHint.Range, "0,100,0.1")] public float TargetFrameMilliseconds { get; set; }
    /// <summary> Requested font size at <see cref="ReferenceWidth"/>; fitting scales it to the viewport and can reduce the effective size further when the pair or its controls do not fit. </summary>
    [Export(PropertyHint.Range, "10,20")] public int FontSize { get; set; } = RopeBenchmarkTheme.DefaultFontSize;
    /// <summary> Viewport width at which <see cref="FontSize"/> is used; other widths scale the font by their ratio. </summary>
    [Export(PropertyHint.Range, "1536,3840")] public int ReferenceWidth { get; set; } = 1536;
    /// <summary> Eligible reports after which the scene quits; sweep and comparison windows do not advance it, zero keeps it running, and a headless run defaults to two. </summary>
    [Export(PropertyHint.Range, "0,100")] public int QuitAfterReports { get; set; }
    /// <summary> Raised once per report, which is what a sweep or an external logger collects windows from. </summary>
    public event Action<RopeBenchmarkReport> Reported;

    private double TickMilliseconds => TargetFrameMilliseconds > 0.0f ? TargetFrameMilliseconds : MillisecondsPerSecond / Mathf.Max(1, Engine.PhysicsTicksPerSecond);

    /// <summary> Text of the last report, which is what a copy button hands to the clipboard. </summary>
    public string LastReport => _reportView != null ? _reportView.LastReport : string.Empty;

    /// <summary> Frames the sampler holds in its current window, which the settings panel reads for progress without changing the sampler.</summary>
    internal int SampledWindowFrames => _sampler.WindowFrames;

    internal int SkippedWarmupWindows => _sampler.WarmupWindowsSkipped;

    public override void _Ready()
    {
        SampleFrames = Mathf.Max(1, SampleFrames);
        FontSize = Mathf.Max(1, FontSize);
        Repeats = Mathf.Max(1, Repeats);

        _rig = GetNodeOrNull<RopeBenchmarkRig>(RigPath);
        _viewport = GetViewport();
        _jsonRun = new RopeBenchmarkJsonRun(Name);
        _reportView = new RopeBenchmarkReportView(this);
        _reportView.Fit(FontSize, ReferenceWidth);
        _viewport.SizeChanged += RefreshLayout;

        if (_rig != null)
        {
            _generation = _rig.Generation;
        }

        _wasProfilingEnabled = RopeProfiler.IsEnabled;
        RopeProfiler.IsEnabled = _isProfiling;
        SaveFramePacing();
        ApplyFramePacing();

        if (NodeUtility.IsHeadless && QuitAfterReports <= 0)
        {
            QuitAfterReports = HeadlessReportCount;
        }

        if (NodeUtility.IsHeadless && !IsPrinting)
        {
            IsPrinting = true;
            GD.Print($"`{Name}` runs headless and prints its reports to the console.");
        }

        ShowPlaceholder();
        _sampler.Close();
    }

    public override void _Process(double delta)
    {
        _reportView.UpdateCopyFeedback(delta);

        if (_rig != null && _rig.Generation != _generation)
        {
            _generation = _rig.Generation;
            _sampler.Restart();
            ShowPlaceholder();
        }

        if (_rig is { IsRebuildPending: true })
        {
            _sampler.Close();

            return;
        }

        var physicsFrames = Engine.GetPhysicsFrames();
        if (_sampler.IsStarting)
        {
            _sampler.Begin(physicsFrames);

            return;
        }

        if (!_sampler.Collect(physicsFrames, delta * 1000.0, SampleFrames, WarmupWindows))
        {
            return;
        }

        Report();
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.F2 })
        {
            return;
        }

        // Results owns the slot while open, so F2 must not flip the suppressed live report's remembered visibility.
        if (_reportView.IsSuppressed)
        {
            return;
        }

        // Only the drawing is hidden, so the window keeps measuring and the next report is already on the label.
        _reportView.Toggle();
        GetViewport().SetInputAsHandled();
    }

    public override void _ExitTree()
    {
        _viewport.SizeChanged -= RefreshLayout;
        RopeProfiler.IsEnabled = _wasProfilingEnabled;
        RestoreFramePacing();
        _jsonRun.Close();
    }

    #region Report

    private void Report()
    {
        // Read before the snapshot, so the arrays it allocates are not counted as a cost of the window.
        var allocated = _sampler.AllocatedBytes;
        var quitAfterReports = QuitAfterReports;
        // Capture eligibility before Reported, where a sweep can finish and restore its saved threshold.
        var advancesQuit = quitAfterReports > 0 && !IsSweeping && !IsComparing;
        var profile = RopeProfiler.TakeSnapshot();
        var tick = TickMilliseconds;
        var hasSteps = _isProfiling && profile.Steps > 0;
        var report = RopeBenchmarkReportBuilder.Create(
            profile,
            _sampler.Frames,
            _sampler.Ticks,
            allocated,
            _rig?.BuiltRopeCount ?? 0,
            _rig?.SimulationParticles ?? 0,
            tick,
            _isProfiling,
            _sampler,
            Repeats
        );

        var lines = RopeBenchmarkReportText.Compose(report, _rig, tick, hasSteps, _isProfiling);

        _reportView.Show(lines);
        if (IsPrinting)
        {
            GD.Print(_reportView.LastReport);
        }

        WriteJson(report);

        var shouldQuit = false;
        if (advancesQuit)
        {
            _reportCount++;
            shouldQuit = _reportCount >= quitAfterReports;
        }

        Reported?.Invoke(report);
        _sampler.Close();

        if (shouldQuit)
        {
            GetTree().Quit();
        }
    }

    private void ShowPlaceholder()
    {
        var lines = RopeBenchmarkReportText.ComposePlaceholder((long)(WarmupWindows + 1) * SampleFrames);
        _reportView.ShowPlaceholder(lines);
    }

    private void WriteJson(RopeBenchmarkReport report)
    {
        if (IsComparing)
        {
            return;
        }

        if (Output == RopeBenchmarkOutput.Sweep)
        {
            WarnSweepWithoutSweep();
            return;
        }

        if (Output != RopeBenchmarkOutput.Run)
        {
            return;
        }

        _jsonRun.Write(JsonPath, () => RopeBenchmarkJson.Describe(report, _rig, RopeBenchmarkRunInfo.Capture(this)));
    }

    /// <summary> Warns once that `Sweep` writes case files rather than the window reports this HUD would add to <see cref="JsonPath"/>. </summary>
    private void WarnSweepWithoutSweep()
    {
        if (IsSweeping || _hasWarnedSweepWithoutSweep)
        {
            return;
        }

        _hasWarnedSweepWithoutSweep = true;
        GD.PushWarning($"`{Name}` has `Output` set to `Sweep`, which writes one JSON object and one CSV row per completed "
                       + "sweep case, so this window report is not written: set `Output` to `Run` for window objects, "
                       + "or start a sweep.");
    }

    #endregion

    #region Measurement

    private void SaveFramePacing()
    {
        _savedVsyncMode = DisplayServer.WindowGetVsyncMode();
        _savedMaxFps = Engine.MaxFps;
        _hasSavedFramePacing = true;
    }

    private void ApplyFramePacing()
    {
        if (!_hasSavedFramePacing)
        {
            return;
        }

        var isUncapped = _framePacing == RopeBenchmarkFramePacing.Uncapped;

        if (!NodeUtility.IsHeadless)
        {
            DisplayServer.WindowSetVsyncMode(isUncapped ? DisplayServer.VSyncMode.Disabled : _savedVsyncMode);
        }

        Engine.MaxFps = isUncapped ? 0 : _savedMaxFps;
    }

    private void RestoreFramePacing()
    {
        if (!_hasSavedFramePacing)
        {
            return;
        }

        if (!NodeUtility.IsHeadless)
        {
            DisplayServer.WindowSetVsyncMode(_savedVsyncMode);
        }

        Engine.MaxFps = _savedMaxFps;
        _hasSavedFramePacing = false;
    }

    public void RestartMeasurement()
    {
        _sampler.Restart();
        ShowPlaceholder();
    }

    public void RefreshLayout()
    {
        if (_hasFittedLayout)
        {
            return;
        }

        _reportView.Fit(FontSize, ReferenceWidth);
    }

    /// <summary> Uses the layout the settings panel fitted against the measured controls, for as long as the panel owns the scene.</summary>
    public void ApplyLayout(RopeBenchmarkTheme.WindowLayout layout)
    {
        _hasFittedLayout = true;
        _reportView.ApplyLayout(layout);
    }

    /// <summary> Returns the report to sizing itself from its exported display properties.</summary>
    public void ReleaseLayout()
    {
        _hasFittedLayout = false;
        RefreshLayout();
    }

    /// <summary> Hides the live report while another view owns its window slot, keeping the F2 visibility state for when it returns.</summary>
    internal void SuppressReport(bool suppressed)
    {
        _reportView?.SetSuppressed(suppressed);
    }

    #endregion
}
