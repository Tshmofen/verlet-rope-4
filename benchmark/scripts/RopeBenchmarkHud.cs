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
#if TOOLS
    private const string BuildFlavor = "Editor Build";
#else
    private const string BuildFlavor = "Release Build";
#endif

    private static readonly RopePhase[] ConstraintPhases =
    [
        RopePhase.Collision,
        RopePhase.DynamicTracking,
        RopePhase.Stiff,
        RopePhase.SelfCollision
    ];

    private readonly List<double> _frameSamples = [];

    private RichTextLabel _label;
    private PanelContainer _panel;
    private StyleBoxFlat _panelStyle;
    private Viewport _viewport;
    private RopeBenchmarkRig _rig;
    private long _allocatedAtWindowStart;
    private ulong _lastPhysicsFrames;
    private int _ticksInWindow;
    private int _reportCount;
    private int _skippedWindows;
    private int _generation;
    private bool _isProfiling = true;
    private bool _wasProfilingEnabled;

    [Export] public NodePath RigPath { get; set; } = new("../Ropes");

    [Export(PropertyHint.Range, "10,1200")] public int SampleFrames { get; set; } = 120;

    /// <summary> Windows discarded before the first report, which is what building the field and warming up cost. </summary>
    [Export(PropertyHint.Range, "0,20")] public int WarmupWindows { get; set; } = 3;

    [Export]
    public bool IsProfiling
    {
        get => _isProfiling;
        set
        {
            _isProfiling = value;

            if (IsInsideTree())
            {
                RopeProfiler.IsEnabled = value;
            }
        }
    }

    /// <summary> Prints every report as well, which is the only way to read a headless run. </summary>
    [Export] public bool IsPrinting { get; set; } = true;

    /// <summary> Tick time a report compares the field against, where 16.666 ms is one 60 fps tick. </summary>
    [Export(PropertyHint.Range, "1,100,0.1")] public float TargetFrameMilliseconds { get; set; } = 16.666f;

    /// <summary> Font size at <see cref="ReferenceWidth"/>, which the rest of the report scales from. </summary>
    [Export(PropertyHint.Range, "8,48")] public int FontSize { get; set; } = 20;

    /// <summary> Window width the report is sized for, since a wider window is read from further away. </summary>
    [Export(PropertyHint.Range, "640,3840")] public int ReferenceWidth { get; set; } = 1536;

    /// <summary> Reports after which the scene quits, so a headless run ends by itself. Zero keeps it running, and a headless run defaults to two. </summary>
    [Export(PropertyHint.Range, "0,100")] public int QuitAfterReports { get; set; }

    public override void _Ready()
    {
        _viewport = GetViewport();
        _rig = GetNodeOrNull<RopeBenchmarkRig>(RigPath);
        CreateReport();
        ApplyScale();
        _viewport.SizeChanged += ApplyScale;
        _panel.Resized += CenterReport;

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
        var physicsFrames = Engine.GetPhysicsFrames();

        if (_rig != null && _rig.Generation != _generation)
        {
            _generation = _rig.Generation;
            _lastPhysicsFrames = physicsFrames;
            _skippedWindows = 0;
            ClearWindow();
        }

        var tickDelta = physicsFrames > _lastPhysicsFrames ? physicsFrames - _lastPhysicsFrames : 0;

        _lastPhysicsFrames = physicsFrames;
        _frameSamples.Add(delta * 1000.0);

        if (tickDelta > 0)
        {
            _ticksInWindow += (int)tickDelta;
        }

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

    public override void _ExitTree()
    {
        _viewport.SizeChanged -= ApplyScale;
        _panel.Resized -= CenterReport;
        RopeProfiler.IsEnabled = _wasProfilingEnabled;
    }

    #region Report

    private void Report()
    {
        // Read before the snapshot, so the arrays it allocates are not counted as a cost of the window.
        var allocatedPerFrame = (GC.GetTotalAllocatedBytes() - _allocatedAtWindowStart) / (double)SampleFrames;
        var profile = RopeProfiler.TakeSnapshot();
        var stepsPerTick = _ticksInWindow > 0 ? profile.Steps / (double)_ticksInWindow : 0.0;
        var fieldPerTick = profile.GetMicroseconds(RopePhase.Total) * stepsPerTick / 1000.0;
        var mean = Mean(_frameSamples);
        var lines = new List<(string Plain, string Rich)>();

        AddHeader(lines);
        RopeBenchmarkFormat.AddText(lines, string.Empty);
        RopeBenchmarkFormat.AddRow(lines, "Frame", $"{RopeBenchmarkFormat.Value(mean, "F2")} ms mean | p95 {RopeBenchmarkFormat.Value(Percentile(_frameSamples, 0.95), "F2")} ms | " +
                                                   $"{RopeBenchmarkFormat.Value(mean > 0.0 ? 1000.0 / mean : 0.0, "F0")} fps | {RopeBenchmarkFormat.Value(allocatedPerFrame / 1024.0, "F1")} kB/frame");
        RopeBenchmarkFormat.AddText(lines, string.Empty);

        if (_rig == null)
        {
            RopeBenchmarkFormat.AddText(lines, "No rig connected, set `RigPath` to the node holding the ropes.");
        }
        else
        {
            RopeBenchmarkFormat.AddRow(lines, "Ropes", _rig.DescribeField());
            RopeBenchmarkFormat.AddRow(lines, "Setup", DescribeSetup());
        }

        RopeBenchmarkFormat.AddText(lines, string.Empty);
        RopeBenchmarkFormat.AddRow(lines, "Field", RopeProfiler.IsEnabled && profile.Steps > 0
            ? $"{RopeBenchmarkFormat.Value(fieldPerTick, "F2")} ms of a {TargetFrameMilliseconds:F2} ms tick ({RopeBenchmarkFormat.Share(fieldPerTick, TargetFrameMilliseconds)}) | " +
              $"{RopeBenchmarkFormat.Count(_ticksInWindow)} ticks per {SampleFrames} frames"
            : $"Nothing measured in this window | {RopeBenchmarkFormat.Count(_ticksInWindow)} ticks per {SampleFrames} frames");
        AddRopeStep(lines, profile, stepsPerTick);

        if (IsPrinting)
        {
            GD.Print(string.Join("\n", lines.Select(line => line.Plain)));
        }

        _label.Text = string.Join("\n", lines.Select(line => line.Rich));
        _panel.CallDeferred(Control.MethodName.ResetSize);

        _reportCount++;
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

        _label.Text = string.Join("\n", lines.Select(line => line.Rich));
        _panel.CallDeferred(Control.MethodName.ResetSize);
    }

    private static void AddHeader(List<(string Plain, string Rich)> lines)
    {
        RopeBenchmarkFormat.AddText(lines, RopeBenchmarkFormat.Header(
            $"VerletRope benchmark | Godot {Engine.GetVersionInfo()["string"].AsString()} | {OS.GetName()}"
            + (NodeUtility.IsHeadless ? " | headless" : string.Empty))
        );
        RopeBenchmarkFormat.AddText(lines, RopeBenchmarkFormat.Header($"{OS.GetProcessorName()} | {BuildFlavor}"));
    }

    private void AddRopeStep(List<(string Plain, string Rich)> lines, RopeProfile profile, double stepsPerTick)
    {
        if (!RopeProfiler.IsEnabled)
        {
            RopeBenchmarkFormat.AddRow(lines, "Step", "Profiling is off, set `IsProfiling` on this node to measure a rope step");

            return;
        }

        if (profile.Steps == 0)
        {
            RopeBenchmarkFormat.AddRow(lines, "Step", "No rope step ran in this window");

            return;
        }

        var total = profile.GetMicroseconds(RopePhase.Total);
        var constraints = profile.GetMicroseconds(RopePhase.Constraints);
        var forces = profile.GetMicroseconds(RopePhase.Forces);
        var verlet = profile.GetMicroseconds(RopePhase.Verlet);
        var meshRebuild = profile.GetMicroseconds(RopePhase.Draw);
        var simulation = constraints + forces + verlet;

        // Whatever the phases leave unattributed:
        // the attachment writes, the step signal, the surrounding loop and the bookkeeping that measured the step.
        var other = total - simulation - meshRebuild;

        if (other < 0.0)
        {
            GD.PushWarning($"The rope phases add up to {-other:F1} us more than the step they are measured in.");
            other = 0.0;
        }

        var ropes = Mathf.Max(1, _rig?.BuiltRopeCount ?? 1);
        var tick = (double)TargetFrameMilliseconds;
        var simulationPerTick = simulation * stepsPerTick / 1000.0;
        var rebuildPerTick = meshRebuild * stepsPerTick / 1000.0;
        var remainder = ConstraintPhases.Aggregate(constraints, (current, phase) => current - profile.GetMicroseconds(phase));
        var spread = profile.SpreadSteps < profile.Steps ? $"The p50 and p95 cover the last {profile.SpreadSteps} steps" : null;

        RopeBenchmarkFormat.AddRow(lines, "Step", $"mean {RopeBenchmarkFormat.Value(total, "F1")} us | p50 {RopeBenchmarkFormat.Value(Percentile(profile.StepMicroseconds, 0.50), "F1")} us | " +
                                                  $"p95 {RopeBenchmarkFormat.Value(Percentile(profile.StepMicroseconds, 0.95), "F1")} us | {RopeBenchmarkFormat.Count(profile.Steps)} steps", spread);
        RopeBenchmarkFormat.AddRow(lines, "Split", $"{RopeBenchmarkFormat.Title("Simulation")} {RopeBenchmarkFormat.Value(simulation, "F1")} us {RopeBenchmarkFormat.Share(simulation, total)} | " +
                                                   $"{RopeBenchmarkFormat.Title("Mesh rebuild")} {RopeBenchmarkFormat.Value(meshRebuild, "F1")} us {RopeBenchmarkFormat.Share(meshRebuild, total)} | " +
                                                   $"{RopeBenchmarkFormat.Title("Other")} {RopeBenchmarkFormat.Value(other, "F1")} us {RopeBenchmarkFormat.Share(other, total)}");
        RopeBenchmarkFormat.AddRow(lines, "Budget", $"{RopeBenchmarkFormat.Count(ropes)} ropes at {RopeBenchmarkFormat.Value(stepsPerTick, "F1")} steps per tick: " +
                                                    $"{RopeBenchmarkFormat.Value(simulationPerTick, "F2")} ms simulation + {RopeBenchmarkFormat.Value(rebuildPerTick, "F2")} ms rebuild");

        if (simulationPerTick > 0.0)
        {
            // Rope simulation alone, so it bounds the field rather than counting what the rest of a tick already costs.
            RopeBenchmarkFormat.AddRow(lines, "Limit", $"Simulation alone would fill a {tick:F2} ms tick " +
                                                       $"with {RopeBenchmarkFormat.Count((long)(ropes * tick / simulationPerTick))} ropes");
        }

        RopeBenchmarkFormat.AddText(lines, string.Empty);
        RopeBenchmarkFormat.AddColumnHeader(lines, "us  of step");
        RopeBenchmarkFormat.AddTreeRow(lines, 1, "Mesh rebuild", meshRebuild, total, DescribeRebuild());
        RopeBenchmarkFormat.AddTreeRow(lines, 1, "Constraints", constraints, total, "The four passes below and the checks around them");

        foreach (var phase in ConstraintPhases.OrderByDescending(profile.GetMicroseconds))
        {
            var idleReason = DescribeIdleReason(phase);
            var microseconds = profile.GetMicroseconds(phase);

            if (idleReason != null)
            {
                RopeBenchmarkFormat.AddIdleRow(lines, 2, DescribePhase(phase), idleReason);
            }
            else
            {
                RopeBenchmarkFormat.AddTreeRow(lines, 2, DescribePhase(phase), microseconds, total);
            }
        }

        RopeBenchmarkFormat.AddTreeRow(lines, 2, "Remainder", remainder, total, "Guards, timestamps and loops around the passes");
        RopeBenchmarkFormat.AddTreeRow(lines, 1, "Forces", forces, total);
        RopeBenchmarkFormat.AddTreeRow(lines, 1, "Verlet", verlet, total);
        RopeBenchmarkFormat.AddTreeRow(lines, 1, "Other", other, total, "Attachments, the step signal, loops and the profiler");
    }

    private string DescribeSetup()
    {
        return $"{RopeBenchmarkFormat.Choice(_rig.MeshType.ToString())} mesh | {RopeBenchmarkFormat.Choice(_rig.RenderMode.ToString())} | " +
               $"{RopeBenchmarkFormat.Choice($"{_rig.CollisionBehavior}/{_rig.CollisionType}")} | " +
               $"self {(_rig.IsSelfColliding ? "on" : "off")} | stiffness x{_rig.StiffnessIterations}";
    }

    private string DescribeRebuild()
    {
        if (_rig == null)
        {
            return "rebuilt only inside a rope step";
        }

        return _rig.RenderMode switch
        {
            RopeRenderMode.Process => "Not measured, this render mode draws outside the rope step",
            RopeRenderMode.PhysicsAndMovement => "In-step rebuilds only, per-frame sync draws are not measured",
            _ => "Rebuilt per step"
        };
    }

    private string DescribeIdleReason(RopePhase phase)
    {
        if (_rig == null)
        {
            return null;
        }

        return phase switch
        {
            RopePhase.Collision when _rig.CollisionBehavior == RopeCollisionBehavior.None => "Rope collisions are off",
            RopePhase.DynamicTracking when _rig.CollisionType == RopeCollisionType.StaticOnly => "Collision type is static only",
            RopePhase.DynamicTracking when _rig.DynamicBodyCount == 0 => "No dynamic bodies to find",
            RopePhase.SelfCollision when !_rig.IsSelfColliding => "Self-collision is off",
            _ => null
        };
    }

    private static string DescribePhase(RopePhase phase)
    {
        return phase switch
        {
            RopePhase.Collision => "Collision",
            RopePhase.DynamicTracking => "Tracking",
            RopePhase.Stiff => "Stiffness",
            RopePhase.SelfCollision => "Self-collision",
            _ => phase.ToString()
        };
    }

    #endregion

    #region Utility

    private void CreateReport()
    {
        _panelStyle = RopeBenchmarkFormat.CreatePanelStyle();
        _panel = new PanelContainer { Name = "Report" };
        _panel.AddThemeStyleboxOverride("panel", _panelStyle);

        _label = RopeBenchmarkFormat.CreateLabel();

        _panel.AddChild(_label);
        AddChild(_panel);
    }

    private void ApplyScale()
    {
        var margin = RopeBenchmarkFormat.FitToWindow(_label, _panelStyle, FontSize, ReferenceWidth, _viewport.GetVisibleRect().Size.X);

        _panel.Position = new Vector2(_panel.Position.X, margin);
        CenterReport();
    }

    private void CenterReport()
    {
        var width = _viewport.GetVisibleRect().Size.X;

        _panel.Position = new Vector2(Mathf.Max(0.0f, Mathf.Round((width - _panel.Size.X) * 0.5f)), _panel.Position.Y);
    }

    private void ClearWindow()
    {
        _frameSamples.Clear();
        _ticksInWindow = 0;
        _allocatedAtWindowStart = GC.GetTotalAllocatedBytes();
        RopeProfiler.Reset();
    }

    private static double Mean(List<double> samples)
    {
        var total = samples.Sum();
        return samples.Count > 0 ? total / samples.Count : 0.0;
    }

    private static double Percentile(List<double> samples, double percentile)
    {
        if (samples.Count == 0)
        {
            return 0.0;
        }

        var sorted = samples.ToList();
        sorted.Sort();

        return sorted[Mathf.Clamp((int)(sorted.Count * percentile), 0, sorted.Count - 1)];
    }

    private static double Percentile(double[] samples, double percentile)
    {
        if (samples.Length == 0)
        {
            return 0.0;
        }

        var sorted = (double[])samples.Clone();
        Array.Sort(sorted);

        return sorted[Mathf.Clamp((int)(sorted.Length * percentile), 0, sorted.Length - 1)];
    }

    #endregion
}
