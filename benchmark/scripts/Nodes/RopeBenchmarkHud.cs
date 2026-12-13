using Godot;
using System;
using System.Linq;
using VerletRope4.Benchmark.Measurement;
using VerletRope4.Benchmark.Report;
using VerletRope4.Profiling;
using VerletRope4.Utility;

namespace VerletRope4.Benchmark.Nodes;

/// <summary>
/// Measures the benchmark scene over windows of <see cref="SampleFrames"/> frames and reports each window on screen and
/// through <see cref="GD.Print(string)"/>, so a headless run reads the same numbers an editor run shows. The per-phase part
/// of a report comes from <see cref="RopeProfiler"/>, which this node enables for as long as it is in the tree.
/// </summary>
public partial class RopeBenchmarkHud : CanvasLayer
{
    private const int HeadlessReportCount = 2;
    private const double CopiedFeedbackSeconds = 1.0;
    private const double MillisecondsPerSecond = 1000.0;
    private const double MicrosecondsPerMillisecond = 1000.0;
    private const string CopyText = "Copy";
    private const string CopiedText = "Copied";

    private readonly RopeBenchmarkSampler _sampler = new();

    private Button _copyButton;
    private FileAccess _json;
    private RichTextLabel _label;
    private RopeBenchmarkWindow _panel;
    private Viewport _viewport;
    private RopeBenchmarkRig _rig;
    private double _copiedSeconds;
    private int _generation;
    private int _reportCount;
    private ulong _jsonTailOffset;
    private bool _isProfiling = true;
    private bool _isWritingFiles;
    private bool _jsonHasEntries;
    private string _jsonPath;
    private bool _wasProfilingEnabled;

    [Export] public NodePath RigPath { get; set; } = new("../Ropes");
    [Export(PropertyHint.Range, "10,1200")] public int SampleFrames { get; set; } = 120;
    /// <summary> Windows discarded before the first report, which is what building the field and warming up cost. </summary>
    [Export(PropertyHint.Range, "0,20")] public int WarmupWindows { get; set; } = 3;
    /// <summary> Windows the `Repeat` row looks back over, which is the spread a single window cannot show. </summary>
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

    /// <summary> Prints every report as well, which is the only way to read a headless run. </summary>
    [Export] public bool IsPrinting { get; set; } = true;

    /// <summary> Writes the reports, and a sweep's rows, to files as well, which is off by default so an ordinary run leaves none behind. </summary>
    [Export]
    public bool IsWritingFiles
    {
        get => _isWritingFiles;
        set
        {
            if (_isWritingFiles == value)
            {
                return;
            }

            _isWritingFiles = value;

            if (!value)
            {
                CloseJson();
            }
        }
    }

    /// <summary> File every report is added to as one element of a JSON array, which is what a sweep or a spreadsheet reads. </summary>
    [Export] public string JsonPath { get; set; } = "res://.temp/verlet-rope-benchmark.json";

    /// <summary> Tick time a report compares the field against. Zero follows the physics rate of the engine, which is one 60 fps tick. </summary>
    [Export(PropertyHint.Range, "0,100,0.1")] public float TargetFrameMilliseconds { get; set; }
    /// <summary> Font size at <see cref="ReferenceWidth"/>, which the rest of the report scales from. </summary>
    [Export(PropertyHint.Range, "8,48")] public int FontSize { get; set; } = RopeBenchmarkTheme.DefaultFontSize;
    /// <summary> Window width the report is sized for, since a wider window is read from further away. </summary>
    [Export(PropertyHint.Range, "640,3840")] public int ReferenceWidth { get; set; } = 1536;
    /// <summary> Reports after which the scene quits, so a headless run ends by itself. Zero keeps it running, and a headless run defaults to two. </summary>
    [Export(PropertyHint.Range, "0,100")] public int QuitAfterReports { get; set; }
    /// <summary> Raised once per report, which is what a sweep or an external logger collects windows from. </summary>
    public event Action<RopeBenchmarkReport> Reported;

    private double TickMilliseconds => TargetFrameMilliseconds > 0.0f ? TargetFrameMilliseconds : MillisecondsPerSecond / Mathf.Max(1, Engine.PhysicsTicksPerSecond);

    /// <summary> Text of the last report, which is what a copy button hands to the clipboard. </summary>
    public string LastReport { get; private set; }

    public override void _Ready()
    {
        SampleFrames = Mathf.Max(1, SampleFrames);
        FontSize = Mathf.Max(1, FontSize);
        Repeats = Mathf.Max(1, Repeats);

        _viewport = GetViewport();
        _rig = GetNodeOrNull<RopeBenchmarkRig>(RigPath);
        CreateReport();
        ApplyScale();
        _viewport.SizeChanged += ApplyScale;

        if (_rig != null)
        {
            _generation = _rig.Generation;
        }

        _wasProfilingEnabled = RopeProfiler.IsEnabled;
        RopeProfiler.IsEnabled = _isProfiling;

        if (NodeUtility.IsHeadless && QuitAfterReports <= 0)
        {
            QuitAfterReports = HeadlessReportCount;
        }

        ShowPlaceholder();
        _sampler.Close();
    }

    public override void _Process(double delta)
    {
        UpdateCopyFeedback(delta);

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

        // Only the drawing is hidden, so the window keeps measuring and the next report is already on the label.
        _panel.Toggle();
        GetViewport().SetInputAsHandled();
    }

    public override void _ExitTree()
    {
        _viewport.SizeChanged -= ApplyScale;
        RopeProfiler.IsEnabled = _wasProfilingEnabled;
        CloseJson();
    }

    #region Report

    private void Report()
    {
        // Read before the snapshot, so the arrays it allocates are not counted as a cost of the window.
        var allocated = _sampler.AllocatedBytes;
        var profile = RopeProfiler.TakeSnapshot();
        var frames = _sampler.Frames.Count;
        var ticks = _sampler.Ticks;
        var seconds = _sampler.Frames.Sum() / MillisecondsPerSecond;
        var ropes = Mathf.Max(1, _rig?.BuiltRopeCount ?? 1);
        var tick = TickMilliseconds;
        var hasSteps = _isProfiling && profile.Steps > 0;

        var total = profile.GetMicroseconds(RopePhase.Total);
        var constraints = profile.GetMicroseconds(RopePhase.Constraints);
        var forces = profile.GetMicroseconds(RopePhase.Forces);
        var verlet = profile.GetMicroseconds(RopePhase.Verlet);
        var meshRebuild = profile.GetMicroseconds(RopePhase.Draw);
        var simulation = constraints + forces + verlet;
        var other = RopeBenchmarkReportText.Unattributed(total, simulation + meshRebuild, "step");
        var offStepDraws = profile.GetOutsideScopes(RopePhase.DrawOutsideStep);
        var offStep = profile.GetOutsideMicroseconds(RopePhase.DrawOutsideStep);
        var hasCost = hasSteps || offStepDraws > 0;
        var field = hasCost && ticks > 0 ? PerTick(total * profile.Steps + offStep, ticks) : 0.0;
        var simulationPerTick = hasSteps && ticks > 0 ? PerTick(simulation * profile.Steps, ticks) : 0.0;
        var rebuildPerTick = hasSteps && ticks > 0 ? PerTick(meshRebuild * profile.Steps, ticks) : 0.0;
        var offStepPerTick = hasCost && ticks > 0 ? PerTick(offStep, ticks) : 0.0;
        var tickMilliseconds = new double[profile.TickMicroseconds.Length];

        for (var i = 0; i < tickMilliseconds.Length; i++)
        {
            tickMilliseconds[i] = (profile.TickMicroseconds[i] / MicrosecondsPerMillisecond) + offStepPerTick;
        }

        if (hasSteps)
        {
            _sampler.RememberWindow(total, field, Repeats);
        }

        var report = new RopeBenchmarkReport
        {
            Frames = frames,
            Ticks = ticks,
            Seconds = seconds,
            Frame = RopeBenchmarkStatistics.Spread(_sampler.Frames),
            AllocatedBytesPerFrame = frames > 0 ? allocated / (double)frames : 0.0,
            AllocatedBytesPerTick = ticks > 0 ? allocated / (double)ticks : 0.0,
            Steps = profile.Steps,
            Step = RopeBenchmarkStatistics.Spread(profile.StepMicroseconds, total),
            Tick = RopeBenchmarkStatistics.Spread(tickMilliseconds),
            SimulationMicroseconds = simulation,
            RebuildMicroseconds = meshRebuild,
            OtherMicroseconds = other,
            OffStepMicroseconds = offStep,
            OffStepDraws = offStepDraws,
            SimulationMillisecondsPerTick = simulationPerTick,
            RebuildMillisecondsPerTick = rebuildPerTick,
            OffStepMillisecondsPerTick = offStepPerTick,
            FieldMillisecondsPerTick = field,
            LimitRopes = field > 0.0 ? ropes * tick / field : 0.0,
            Ropes = _rig?.BuiltRopeCount ?? 0,
            Particles = _rig?.SimulationParticles ?? 0,
            PhaseMicroseconds = RopeBenchmarkPhaseInfo.All.ToDictionary(phase => phase, profile.GetMicroseconds),
            RepeatWindows = _sampler.Windows.Count,
            RepeatStepMedianMicroseconds = RopeBenchmarkStatistics.Median(_sampler.Windows.Select(window => window.StepMicroseconds)),
            RepeatStepMinMicroseconds = _sampler.Windows.Count > 0 ? _sampler.Windows.Min(window => window.StepMicroseconds) : 0.0,
            RepeatStepMaxMicroseconds = _sampler.Windows.Count > 0 ? _sampler.Windows.Max(window => window.StepMicroseconds) : 0.0,
            RepeatFieldMedianMilliseconds = RopeBenchmarkStatistics.Median(_sampler.Windows.Select(window => window.FieldMilliseconds))
        };

        var lines = RopeBenchmarkReportText.Compose(report, _rig, tick, hasSteps, _isProfiling);

        LastReport = string.Join("\n", lines.Select(line => line.Plain));
        if (IsPrinting)
        {
            GD.Print(LastReport);
        }

        _copyButton.Disabled = false;
        _label.Text = string.Join("\n", lines.Select(line => line.Rich));
        Callable.From(ApplyScale).CallDeferred();

        WriteJson(report);

        _reportCount++;
        Reported?.Invoke(report);
        _sampler.Close();

        if (QuitAfterReports > 0 && _reportCount >= QuitAfterReports)
        {
            GetTree().Quit();
        }
    }

    private void ShowPlaceholder()
    {
        var lines = RopeBenchmarkReportText.ComposePlaceholder((long)(WarmupWindows + 1) * SampleFrames);
        _copyButton.Disabled = true;
        _label.Text = string.Join("\n", lines.Select(line => line.Rich));
        Callable.From(ApplyScale).CallDeferred();
    }

    private static double PerTick(double microseconds, int ticks)
    {
        return microseconds / ticks / MicrosecondsPerMillisecond;
    }

    private void WriteJson(RopeBenchmarkReport report)
    {
        if (!_isWritingFiles)
        {
            return;
        }

        if (_json != null && !string.Equals(JsonPath, _jsonPath, StringComparison.Ordinal))
        {
            CloseJson();
        }

        if (_json == null && !OpenJson())
        {
            IsWritingFiles = false;
            return;
        }

        _json.Seek(_jsonTailOffset);
        _json.StoreString(_jsonHasEntries ? ",\n" : "\n");
        _json.StoreString(RopeBenchmarkJson.Describe(report, _rig));
        _jsonTailOffset = _json.GetPosition();
        _json.StoreString("\n]\n");
        _json.Flush();
        _jsonHasEntries = true;
    }

    /// <summary> Opens <see cref="JsonPath"/> as an empty array, which is what every report of the run is added to. </summary>
    private bool OpenJson()
    {
        var directory = JsonPath.GetBaseDir();

        if (directory.Length > 0)
        {
            DirAccess.MakeDirRecursiveAbsolute(directory);
        }

        var file = FileAccess.Open(JsonPath, FileAccess.ModeFlags.Write);

        if (file == null)
        {
            GD.PushWarning($"`{Name}` could not open `{JsonPath}` for the report: {FileAccess.GetOpenError()}.");
            return false;
        }

        file.StoreString("[");
        _json = file;
        _jsonHasEntries = false;
        _jsonPath = JsonPath;
        _jsonTailOffset = file.GetPosition();
        return true;
    }

    /// <summary> Closes the array, which is already closed after every report; an empty run still leaves a valid one. </summary>
    private void CloseJson()
    {
        if (_json == null)
        {
            return;
        }

        if (!_jsonHasEntries)
        {
            _json.Seek(_jsonTailOffset);
            _json.StoreString("\n]\n");
        }

        _json.Dispose();
        _json = null;
    }

    #endregion

    #region Window

    private void CreateReport()
    {
        _panel = new RopeBenchmarkWindow("Report");
        _label = RopeBenchmarkTheme.CreateLabel();
        _copyButton = new Button
        {
            Name = "Copy",
            Text = CopyText,
            Disabled = true,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };

        _copyButton.Pressed += CopyReport;
        _panel.Box.AddChild(_label);
        _panel.Box.AddChild(_copyButton);
        AddChild(_panel.Panel);
    }

    private void ApplyScale()
    {
        var viewportSize = _viewport.GetVisibleRect().Size;
        var (fontSize, margin, padding, left) = RopeBenchmarkTheme.FitReport(_label, _panel.Style, FontSize, ReferenceWidth, viewportSize);

        _panel.Theme.DefaultFontSize = fontSize;
        _panel.Box.AddThemeConstantOverride("separation", RopeBenchmarkTheme.RowGap(padding));
        _copyButton.CustomMinimumSize = new Vector2(0.0f, RopeBenchmarkTheme.ControlHeight(fontSize, padding));
        _panel.Place(left, margin);
    }

    private void CopyReport()
    {
        if (string.IsNullOrEmpty(LastReport))
        {
            return;
        }

        DisplayServer.ClipboardSet(LastReport);
        _copyButton.Text = CopiedText;
        _copiedSeconds = CopiedFeedbackSeconds;
    }

    private void UpdateCopyFeedback(double delta)
    {
        if (_copiedSeconds <= 0.0)
        {
            return;
        }

        _copiedSeconds -= delta;
        if (_copiedSeconds <= 0.0)
        {
            _copyButton.Text = CopyText;
        }
    }

    #endregion

    #region Measurement

    public void RestartMeasurement()
    {
        _sampler.Restart();
        ShowPlaceholder();
    }

    public void RefreshLayout()
    {
        Callable.From(ApplyScale).CallDeferred();
    }

    #endregion
}
