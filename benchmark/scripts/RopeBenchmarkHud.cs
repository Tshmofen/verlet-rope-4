using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using VerletRope4.Data;
using VerletRope4.Profiling;
using VerletRope4.Utility;

namespace VerletRope4.Benchmark;

/// <summary>
/// Measures the benchmark scene over windows of <see cref="SampleFrames"/> frames and reports each window on screen and
/// through <see cref="GD.Print(string)"/>, so a headless run reads the same numbers an editor run shows. The per-phase part
/// of a report comes from <see cref="RopeProfiler"/>, which this node enables for as long as it is in the tree.
/// </summary>
public partial class RopeBenchmarkHud : CanvasLayer
{
    private const int HeadlessReportCount = 2;
    private const double CopiedFeedbackSeconds = 1.0;
    private const string CopyText = "Copy";
    private const string CopiedText = "Copied";
#if DEBUG
    private const string BuildFlavor = "Debug Build";
#else
    private const string BuildFlavor = "Release Build";
#endif
#if TOOLS
    private const string EditorFlavor = " | editor code";
#else
    private const string EditorFlavor = string.Empty;
#endif

    private static readonly RopePhase[] ConstraintPhases =
    [
        RopePhase.Collision,
        RopePhase.DynamicTracking,
        RopePhase.Stiff,
        RopePhase.SelfCollision
    ];

    private readonly List<double> _frameSamples = [];
    private readonly List<(double StepUs, double FieldMs)> _recentWindows = [];

    private Button _copyButton;
    private RichTextLabel _label;
    private PanelContainer _panel;
    private StyleBoxFlat _panelStyle;
    private Theme _theme;
    private Viewport _viewport;
    private RopeBenchmarkRig _rig;
    private VBoxContainer _window;
    private long _allocatedAtWindowStart;
    private double _copiedSeconds;
    private ulong _lastPhysicsFrames;
    private int _ticksInWindow;
    private int _reportCount;
    private int _skippedWindows;
    private int _generation;
    private bool _isProfiling = true;
    private bool _isSampleSkipped;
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
            _recentWindows.Clear();
            ClearWindow();
        }
    }

    /// <summary> Prints every report as well, which is the only way to read a headless run. </summary>
    [Export] public bool IsPrinting { get; set; } = true;

    /// <summary> Appends one JSON line per report to <see cref="JsonPath"/>, which is what a sweep or a spreadsheet reads. </summary>
    [Export] public bool IsWritingJson { get; set; } = true;

    [Export] public string JsonPath { get; set; } = "user://verlet-rope-benchmark.jsonl";

    /// <summary> Tick time a report compares the field against. Zero follows the physics rate of the engine, which is one 60 fps tick. </summary>
    [Export(PropertyHint.Range, "0,100,0.1")] public float TargetFrameMilliseconds { get; set; }

    /// <summary> Font size at <see cref="ReferenceWidth"/>, which the rest of the report scales from. </summary>
    [Export(PropertyHint.Range, "8,48")] public int FontSize { get; set; } = RopeBenchmarkFormat.DefaultFontSize;

    /// <summary> Window width the report is sized for, since a wider window is read from further away. </summary>
    [Export(PropertyHint.Range, "640,3840")] public int ReferenceWidth { get; set; } = 1536;

    /// <summary> Reports after which the scene quits, so a headless run ends by itself. Zero keeps it running, and a headless run defaults to two. </summary>
    [Export(PropertyHint.Range, "0,100")] public int QuitAfterReports { get; set; }

    /// <summary> Raised once per report, which is what a sweep or an external logger collects windows from. </summary>
    public event Action<RopeBenchmarkReport> Reported;

    private double TickMilliseconds => TargetFrameMilliseconds > 0.0f ? TargetFrameMilliseconds : 1000.0 / Mathf.Max(1, Engine.PhysicsTicksPerSecond);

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

        _lastPhysicsFrames = Engine.GetPhysicsFrames();
        _wasProfilingEnabled = RopeProfiler.IsEnabled;
        RopeProfiler.IsEnabled = _isProfiling;

        if (NodeUtility.IsHeadless && QuitAfterReports <= 0)
        {
            QuitAfterReports = HeadlessReportCount;
        }

        ShowPlaceholder();
        ClearWindow();
    }

    public override void _Process(double delta)
    {
        UpdateCopyFeedback(delta);
        var physicsFrames = Engine.GetPhysicsFrames();

        if (_rig != null && _rig.Generation != _generation)
        {
            _generation = _rig.Generation;
            _lastPhysicsFrames = physicsFrames;
            _skippedWindows = 0;
            _recentWindows.Clear();
            ClearWindow();
            ShowPlaceholder();
        }

        if (_rig is { IsRebuildPending: true })
        {
            _lastPhysicsFrames = physicsFrames;
            ClearWindow();
            return;
        }

        if (_isSampleSkipped)
        {
            _isSampleSkipped = false;
            _lastPhysicsFrames = physicsFrames;

            // The window starts after the frame that followed the last report, so the steps it counts and the ticks it
            // divides by cover the same span instead of the steps running one tick ahead of the count.
            _allocatedAtWindowStart = GC.GetTotalAllocatedBytes(true);
            RopeProfiler.Reset();

            return;
        }

        var tickDelta = physicsFrames > _lastPhysicsFrames ? physicsFrames - _lastPhysicsFrames : 0;

        _lastPhysicsFrames = physicsFrames;

        if (tickDelta > 0)
        {
            _ticksInWindow += (int)tickDelta;
        }

        _frameSamples.Add(delta * 1000.0);

        if (_frameSamples.Count < SampleFrames)
        {
            return;
        }

        if (_skippedWindows < WarmupWindows)
        {
            _skippedWindows++;
            ClearWindow();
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
        _panel.Visible = !_panel.Visible;
        GetViewport().SetInputAsHandled();
    }

    public override void _ExitTree()
    {
        _viewport.SizeChanged -= ApplyScale;
        RopeProfiler.IsEnabled = _wasProfilingEnabled;
    }

    #region Report

    private void Report()
    {
        // Read before the snapshot, so the arrays it allocates are not counted as a cost of the window.
        var allocated = GC.GetTotalAllocatedBytes(true) - _allocatedAtWindowStart;
        var profile = RopeProfiler.TakeSnapshot();
        var frames = _frameSamples.Count;
        var ticks = _ticksInWindow;
        var seconds = _frameSamples.Sum() / 1000.0;
        var ropes = Mathf.Max(1, _rig?.BuiltRopeCount ?? 1);
        var tick = TickMilliseconds;
        var hasSteps = RopeProfiler.IsEnabled && profile.Steps > 0;

        var total = profile.GetMicroseconds(RopePhase.Total);
        var constraints = profile.GetMicroseconds(RopePhase.Constraints);
        var forces = profile.GetMicroseconds(RopePhase.Forces);
        var verlet = profile.GetMicroseconds(RopePhase.Verlet);
        var meshRebuild = profile.GetMicroseconds(RopePhase.Draw);
        var simulation = constraints + forces + verlet;
        var other = Unattributed(total, simulation + meshRebuild, "step");
        var offStepDraws = profile.GetOutsideScopes(RopePhase.DrawOutsideStep);
        var offStep = profile.GetOutsideMicroseconds(RopePhase.DrawOutsideStep);
        var hasCost = hasSteps || offStepDraws > 0;
        var field = hasCost && ticks > 0 ? ((total * profile.Steps) + offStep) / ticks / 1000.0 : 0.0;
        var simulationPerTick = hasSteps && ticks > 0 ? simulation * profile.Steps / ticks / 1000.0 : 0.0;
        var rebuildPerTick = hasSteps && ticks > 0 ? meshRebuild * profile.Steps / ticks / 1000.0 : 0.0;
        var offStepPerTick = hasCost && ticks > 0 ? offStep / ticks / 1000.0 : 0.0;
        var limit = field > 0.0 ? ropes * tick / field : 0.0;
        var frameSamples = SortedSamples(_frameSamples);
        var stepSamples = SortedSamples(profile.StepMicroseconds);
        var tickMilliseconds = new double[profile.TickMicroseconds.Length];

        for (var i = 0; i < tickMilliseconds.Length; i++)
        {
            tickMilliseconds[i] = (profile.TickMicroseconds[i] / 1000.0) + offStepPerTick;
        }

        var tickSamples = SortedSamples(tickMilliseconds);

        if (hasSteps)
        {
            PushRecentWindow(total, field);
        }

        var report = new RopeBenchmarkReport
        {
            Frames = frames,
            Ticks = ticks,
            Seconds = seconds,
            FrameMeanMilliseconds = Mean(frameSamples),
            FrameP50Milliseconds = Percentile(frameSamples, 0.50),
            FrameP95Milliseconds = Percentile(frameSamples, 0.95),
            FrameP99Milliseconds = Percentile(frameSamples, 0.99),
            AllocatedBytesPerFrame = frames > 0 ? allocated / (double)frames : 0.0,
            AllocatedBytesPerTick = ticks > 0 ? allocated / (double)ticks : 0.0,
            Steps = profile.Steps,
            StepMeanMicroseconds = total,
            StepP50Microseconds = Percentile(stepSamples, 0.50),
            StepP95Microseconds = Percentile(stepSamples, 0.95),
            StepP99Microseconds = Percentile(stepSamples, 0.99),
            StepSamples = profile.SpreadSteps,
            TickMeanMilliseconds = Mean(tickSamples),
            TickP50Milliseconds = Percentile(tickSamples, 0.50),
            TickP95Milliseconds = Percentile(tickSamples, 0.95),
            TickP99Milliseconds = Percentile(tickSamples, 0.99),
            TickSamples = profile.TickMicroseconds.Length,
            SimulationMicroseconds = simulation,
            RebuildMicroseconds = meshRebuild,
            OtherMicroseconds = other,
            OffStepMicroseconds = offStep,
            OffStepDraws = offStepDraws,
            SimulationMillisecondsPerTick = simulationPerTick,
            RebuildMillisecondsPerTick = rebuildPerTick,
            OffStepMillisecondsPerTick = offStepPerTick,
            FieldMillisecondsPerTick = field,
            LimitRopes = limit,
            Ropes = _rig?.BuiltRopeCount ?? 0,
            Particles = _rig?.SimulationParticles ?? 0,
            PhaseMicroseconds = Enum.GetValues<RopePhase>().ToDictionary(phase => phase, profile.GetMicroseconds),
            RepeatWindows = _recentWindows.Count,
            RepeatStepMedianMicroseconds = Median(_recentWindows.Select(window => window.StepUs)),
            RepeatStepMinMicroseconds = _recentWindows.Count > 0 ? _recentWindows.Min(window => window.StepUs) : 0.0,
            RepeatStepMaxMicroseconds = _recentWindows.Count > 0 ? _recentWindows.Max(window => window.StepUs) : 0.0,
            RepeatFieldMedianMilliseconds = Median(_recentWindows.Select(window => window.FieldMs))
        };

        var lines = new List<(string Plain, string Rich)>();

        AddHeader(lines);
        RopeBenchmarkFormat.AddText(lines, string.Empty);
        RopeBenchmarkFormat.AddRow(
            lines,
            "Frame",
            $"Mean {RopeBenchmarkFormat.Value(report.FrameMeanMilliseconds, "F2")} ms | p50 {RopeBenchmarkFormat.Value(report.FrameP50Milliseconds, "F2")} ms | "
            + $"p95 {RopeBenchmarkFormat.Value(report.FrameP95Milliseconds, "F2")} ms | p99 {RopeBenchmarkFormat.Value(report.FrameP99Milliseconds, "F2")} ms | "
            + $"{RopeBenchmarkFormat.Value(report.FrameMeanMilliseconds > 0.0 ? 1000.0 / report.FrameMeanMilliseconds : 0.0, "F0")} fps"
        );
        RopeBenchmarkFormat.AddRow(
            lines,
            "Alloc", $"{RopeBenchmarkFormat.Value(report.AllocatedBytesPerFrame / 1024.0, "F1")} kB/frame | "
            + $"{RopeBenchmarkFormat.Value(report.AllocatedBytesPerTick / 1024.0, "F1")} kB/tick", "Managed heap allocations only"
        );
        RopeBenchmarkFormat.AddText(lines, string.Empty);

        if (_rig == null)
        {
            RopeBenchmarkFormat.AddText(lines, "No rig connected, set `RigPath` to the node holding the ropes.");
        }
        else
        {
            RopeBenchmarkFormat.AddRow(lines, "Ropes", DescribeField());
            RopeBenchmarkFormat.AddRow(lines, "Setup", DescribeSetup());
            RopeBenchmarkFormat.AddRow(lines, "Tuning", DescribeTuning());
        }

        RopeBenchmarkFormat.AddText(lines, string.Empty);
        RopeBenchmarkFormat.AddRow(
            lines,
            "Field",
            hasCost
                ? $"{RopeBenchmarkFormat.Value(field, "F2")} ms of a {tick:F2} ms tick ({RopeBenchmarkFormat.Share(field, tick)}) | "
                  + $"{RopeBenchmarkFormat.Count(ticks)} ticks in {RopeBenchmarkFormat.Value(seconds, "F2")} s ({RopeBenchmarkFormat.Count(frames)} frames)"
                : $"Nothing measured in this window | {RopeBenchmarkFormat.Count(ticks)} ticks in {RopeBenchmarkFormat.Value(seconds, "F2")} s ({RopeBenchmarkFormat.Count(frames)} frames)"
        );
        AddRopeStep(lines, report, hasSteps);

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
        ClearWindow();

        if (QuitAfterReports > 0 && _reportCount >= QuitAfterReports)
        {
            GetTree().Quit();
        }
    }

    private void ShowPlaceholder()
    {
        var windows = WarmupWindows + 1;
        var lines = new List<(string Plain, string Rich)>();

        AddHeader(lines);
        RopeBenchmarkFormat.AddText(lines, string.Empty);
        RopeBenchmarkFormat.AddRow(lines, "Status", $"Measuring, the first report lands after {(long)windows * SampleFrames} frames");

        _copyButton.Disabled = true;
        _label.Text = string.Join("\n", lines.Select(line => line.Rich));
        Callable.From(ApplyScale).CallDeferred();
    }

    private static void AddHeader(List<(string Plain, string Rich)> lines)
    {
        RopeBenchmarkFormat.AddText(lines, RopeBenchmarkFormat.Header(
            $"VerletRope benchmark | Godot {Engine.GetVersionInfo()["string"].AsString()} | {OS.GetName()}"
            + (NodeUtility.IsHeadless ? " | headless" : string.Empty)
        ));
        RopeBenchmarkFormat.AddText(lines, RopeBenchmarkFormat.Header($"{OS.GetProcessorName()} | {BuildFlavor}{EditorFlavor}"));
    }

    private void AddRopeStep(List<(string Plain, string Rich)> lines, RopeBenchmarkReport report, bool hasSteps)
    {
        if (!RopeProfiler.IsEnabled)
        {
            RopeBenchmarkFormat.AddRow(lines, "Step", "Profiling is off, set `IsProfiling` on this node to measure a rope step");

            return;
        }

        if (!hasSteps && report.OffStepDraws == 0)
        {
            RopeBenchmarkFormat.AddRow(lines, "Step", "No rope step ran in this window");

            return;
        }

        var total = report.StepMeanMicroseconds;
        var simulation = report.SimulationMicroseconds;
        var meshRebuild = report.RebuildMicroseconds;
        var other = report.OtherMicroseconds;
        var tick = TickMilliseconds;

        if (hasSteps)
        {
            RopeBenchmarkFormat.AddRow(
                lines,
                "Tick", $"Mean {RopeBenchmarkFormat.Value(report.TickMeanMilliseconds, "F2")} ms | p50 {RopeBenchmarkFormat.Value(report.TickP50Milliseconds, "F2")} ms | "
                + $"p95 {RopeBenchmarkFormat.Value(report.TickP95Milliseconds, "F2")} ms | p99 {RopeBenchmarkFormat.Value(report.TickP99Milliseconds, "F2")} ms | "
                + $"{RopeBenchmarkFormat.Count(report.TickSamples)} ticks"
            );

            if (report.TickSamples < report.Ticks)
            {
                RopeBenchmarkFormat.AddText(lines, string.Empty, "Ticks without a rope step are not sampled");
            }

            RopeBenchmarkFormat.AddRow(
                lines,
                "Step", $"Mean {RopeBenchmarkFormat.Value(total, "F1")} us | p50 {RopeBenchmarkFormat.Value(report.StepP50Microseconds, "F1")} us | "
                + $"p95 {RopeBenchmarkFormat.Value(report.StepP95Microseconds, "F1")} us | p99 {RopeBenchmarkFormat.Value(report.StepP99Microseconds, "F1")} us | "
                + $"{RopeBenchmarkFormat.Count(report.Steps)} steps"
            );

            if (report.StepSamples < report.Steps)
            {
                RopeBenchmarkFormat.AddText(lines, string.Empty, $"The p50, p95 and p99 cover the last {report.StepSamples} steps");
            }

            RopeBenchmarkFormat.AddRow(
                lines,
                "Split", $"{RopeBenchmarkFormat.Title("Simulation")} {RopeBenchmarkFormat.Value(simulation, "F1")} us {RopeBenchmarkFormat.Share(simulation, total)} | "
                + $"{RopeBenchmarkFormat.Title(DescribePhase(RopePhase.Draw))} {RopeBenchmarkFormat.Value(meshRebuild, "F1")} us {RopeBenchmarkFormat.Share(meshRebuild, total)} | "
                + $"{RopeBenchmarkFormat.Title("Other")} {RopeBenchmarkFormat.Value(other, "F1")} us {RopeBenchmarkFormat.Share(other, total)}"
            );
        }

        if (report.OffStepDraws > 0)
        {
            RopeBenchmarkFormat.AddRow(
                lines,
                "Off-step", $"{RopeBenchmarkFormat.Value(report.OffStepMicroseconds / report.OffStepDraws, "F1")} us a draw | "
                + $"{RopeBenchmarkFormat.Value(report.OffStepMillisecondsPerTick, "F2")} ms a tick ({RopeBenchmarkFormat.Share(report.OffStepMillisecondsPerTick, tick)}) | "
                + $"{RopeBenchmarkFormat.Count(report.OffStepDraws)} draws"
            );
        }

        if (!hasSteps)
        {
            return;
        }

        RopeBenchmarkFormat.AddRow(
            lines,
            "Budget", $"{RopeBenchmarkFormat.Count(report.Ropes)} ropes: "
            + $"{RopeBenchmarkFormat.Value(report.SimulationMillisecondsPerTick, "F2")} ms simulation | "
            + $"{RopeBenchmarkFormat.Value(report.RebuildMillisecondsPerTick, "F2")} ms rebuild | "
            + $"{RopeBenchmarkFormat.Value(report.OffStepMillisecondsPerTick, "F2")} ms off-step a tick"
        );

        if (report.LimitRopes > 0.0)
        {
            RopeBenchmarkFormat.AddRow(
                lines,
                "Limit", $"The whole step would fill a {tick:F2} ms tick "
                + $"with {RopeBenchmarkFormat.Count((long)report.LimitRopes)} ropes"
            );
        }

        if (report.RepeatWindows >= 2)
        {
            RopeBenchmarkFormat.AddRow(
                lines,
                "Repeat", $"median of {RopeBenchmarkFormat.Count(report.RepeatWindows)}: "
                + $"{RopeBenchmarkFormat.Value(report.RepeatStepMedianMicroseconds, "F1")} us step | "
                + $"{RopeBenchmarkFormat.Value(report.RepeatFieldMedianMilliseconds, "F2")} ms field | "
                + $"spread {RopeBenchmarkFormat.Value(report.RepeatStepMinMicroseconds, "F1")}-{RopeBenchmarkFormat.Value(report.RepeatStepMaxMicroseconds, "F1")} us"
            );
        }

        var remainder = Unattributed(report.PhaseMicroseconds[RopePhase.Constraints], ConstraintPhases.Sum(phase => report.PhaseMicroseconds[phase]), "constraints phase");

        RopeBenchmarkFormat.AddText(lines, string.Empty);
        RopeBenchmarkFormat.AddColumnHeader(lines, "us", "of step");
        AddPhaseTree(lines, report, total, other, remainder);
    }

    private void AddPhaseTree(List<(string Plain, string Rich)> lines, RopeBenchmarkReport report, double total, double other, double remainder)
    {
        var rebuildNote = report.RebuildMicroseconds <= 0.0 && report.OffStepDraws > 0 ? "Drawn off the step, counted in `Off-step`" : null;

        RopeBenchmarkFormat.AddTreeRow(lines, 1, DescribePhase(RopePhase.Draw), report.RebuildMicroseconds, total, rebuildNote);
        RopeBenchmarkFormat.AddTreeRow(lines, 1, DescribePhase(RopePhase.Constraints), report.PhaseMicroseconds[RopePhase.Constraints], total);

        foreach (var phase in ConstraintPhases.OrderByDescending(phase => report.PhaseMicroseconds[phase]))
        {
            if (IsIdle(phase))
            {
                RopeBenchmarkFormat.AddIdleRow(lines, 2, DescribePhase(phase));
            }
            else
            {
                RopeBenchmarkFormat.AddTreeRow(lines, 2, DescribePhase(phase), report.PhaseMicroseconds[phase], total);
            }
        }

        RopeBenchmarkFormat.AddTreeRow(lines, 2, "Remainder", remainder, total, "Timestamps and guards between the passes");
        RopeBenchmarkFormat.AddTreeRow(lines, 1, DescribePhase(RopePhase.Forces), report.PhaseMicroseconds[RopePhase.Forces], total);
        RopeBenchmarkFormat.AddTreeRow(lines, 1, DescribePhase(RopePhase.Verlet), report.PhaseMicroseconds[RopePhase.Verlet], total);
        RopeBenchmarkFormat.AddTreeRow(lines, 1, "Other", other, total, "Attachments, the step signal and the profiler");
    }

    private void WriteJson(RopeBenchmarkReport report)
    {
        if (!IsWritingJson)
        {
            return;
        }

        var file = FileAccess.FileExists(JsonPath)
            ? FileAccess.Open(JsonPath, FileAccess.ModeFlags.ReadWrite)
            : FileAccess.Open(JsonPath, FileAccess.ModeFlags.Write);

        if (file == null)
        {
            GD.PushWarning($"`{Name}` could not open `{JsonPath}` for the report: {FileAccess.GetOpenError()}.");
            IsWritingJson = false;

            return;
        }

        using (file)
        {
            file.SeekEnd();
            file.StoreString(RopeBenchmarkJson.Describe(report, _rig, BuildFlavor + EditorFlavor) + "\n");
        }
    }

    /// <summary> Cost a phase leaves unattributed, floored at zero so a row never reports a negative cost. </summary>
    private static double Unattributed(double whole, double parts, string container)
    {
        var rest = whole - parts;

        if (rest >= 0.0)
        {
            return rest;
        }

        GD.PushWarning($"The phases add up to {-rest:F1} us more than the {container} they sit in.");

        return 0.0;
    }

    private string DescribeField()
    {
        return $"{_rig.BuiltRopeCount} x {_rig.SimulationParticles} particles | field {_rig.FieldWidth:0.##}x{_rig.FieldDepth:0.##} pad {_rig.FieldPadding:0.##} | "
               + $"anchor {_rig.AnchorHeight:0.##} gap {_rig.AnchorGap:0.##} | {_rig.DynamicBodyCount} dynamic bodies";
    }

    private string DescribeSetup()
    {
        return $"{RopeBenchmarkFormat.Choice(_rig.MeshType.ToString())} mesh | {RopeBenchmarkFormat.Choice(_rig.RenderMode.ToString())} | "
               + $"{RopeBenchmarkFormat.Choice($"{_rig.CollisionBehavior}/{_rig.CollisionType}")} | "
               + $"self {(_rig.IsSelfColliding ? "on" : "off")}";
    }

    private string DescribeTuning()
    {
        return $"Stiffness {_rig.Stiffness:0.00} x{_rig.StiffnessIterations} | Damping {_rig.DampingFactor:0.0#} | "
               + $"Bodies {_rig.MaxDynamicCollisions} | Radius {_rig.SelfCollisionRadius:0.##}";
    }

    private bool IsIdle(RopePhase phase)
    {
        if (_rig == null)
        {
            return false;
        }

        return phase switch
        {
            RopePhase.Collision => _rig.CollisionBehavior == RopeCollisionBehavior.None,
            RopePhase.DynamicTracking => _rig.CollisionBehavior == RopeCollisionBehavior.None
                                         || _rig.CollisionType == RopeCollisionType.StaticOnly
                                         || _rig.DynamicBodyCount == 0,
            RopePhase.SelfCollision => !_rig.IsSelfColliding,
            _ => false
        };
    }

    private static string DescribePhase(RopePhase phase)
    {
        return phase switch
        {
            RopePhase.Collision => "Collision",
            RopePhase.Constraints => "Constraints",
            RopePhase.Draw => "Mesh rebuild",
            RopePhase.DynamicTracking => "Tracking",
            RopePhase.Forces => "Forces",
            RopePhase.SelfCollision => "Self-collision",
            RopePhase.Stiff => "Stiffness",
            RopePhase.Verlet => "Verlet",
            _ => phase.ToString()
        };
    }

    #endregion

    #region Utility

    private void CreateReport()
    {
        _panelStyle = RopeBenchmarkFormat.CreatePanelStyle();
        _theme = RopeBenchmarkFormat.CreateTheme(FontSize);
        _window = new VBoxContainer { Name = "Window" };
        _panel = new PanelContainer { Name = "Report", Theme = _theme };
        _label = RopeBenchmarkFormat.CreateLabel();
        _copyButton = new Button
        {
            Name = "Copy",
            Text = CopyText,
            Disabled = true,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };

        _copyButton.Pressed += CopyReport;
        _window.AddChild(_label);
        _window.AddChild(_copyButton);
        _panel.AddThemeStyleboxOverride("panel", _panelStyle);
        _panel.AddChild(_window);
        AddChild(_panel);
    }

    private void ApplyScale()
    {
        var viewportSize = _viewport.GetVisibleRect().Size;
        var (fontSize, _, padding) = RopeBenchmarkFormat.MeasureWindow(FontSize, ReferenceWidth, viewportSize);
        var (margin, left) = RopeBenchmarkFormat.FitReport(_label, _panelStyle, FontSize, ReferenceWidth, viewportSize);

        _theme.DefaultFontSize = fontSize;
        _window.AddThemeConstantOverride("separation", RopeBenchmarkFormat.FooterGap(padding));
        _copyButton.CustomMinimumSize = new Vector2(0.0f, RopeBenchmarkFormat.ControlHeight(fontSize, padding));

        _panel.Position = new Vector2(left, margin);
        _panel.CallDeferred(Control.MethodName.ResetSize);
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

    public void RestartMeasurement()
    {
        _skippedWindows = 0;
        _recentWindows.Clear();
        ClearWindow();
        ShowPlaceholder();
    }

    /// <summary> Re-fits the report after a row that sizes it changed, since it otherwise only refits on a resize or a report. </summary>
    public void RefreshLayout()
    {
        Callable.From(ApplyScale).CallDeferred();
    }

    private void ClearWindow()
    {
        _frameSamples.Clear();
        _ticksInWindow = 0;
        _isSampleSkipped = true;
    }

    private void PushRecentWindow(double stepUs, double fieldMs)
    {
        _recentWindows.Add((stepUs, fieldMs));

        while (_recentWindows.Count > Mathf.Max(1, Repeats))
        {
            _recentWindows.RemoveAt(0);
        }
    }

    private static double Mean(double[] samples)
    {
        return samples.Length > 0 ? samples.Sum() / samples.Length : 0.0;
    }

    private static double Median(IEnumerable<double> samples)
    {
        var sorted = SortedSamples(samples);

        if (sorted.Length == 0)
        {
            return 0.0;
        }

        var middle = sorted.Length / 2;

        return sorted.Length % 2 == 0 ? (sorted[middle - 1] + sorted[middle]) / 2.0 : sorted[middle];
    }

    private static double[] SortedSamples(IEnumerable<double> samples)
    {
        var sorted = samples.ToArray();
        Array.Sort(sorted);
        return sorted;
    }

    private static double Percentile(double[] sortedSamples, double percentile)
    {
        if (sortedSamples.Length == 0)
        {
            return 0.0;
        }

        var index = Math.Clamp((int)Math.Ceiling(sortedSamples.Length * percentile) - 1, 0, sortedSamples.Length - 1);
        return sortedSamples[index];
    }

    #endregion
}
