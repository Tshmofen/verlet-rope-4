using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using VerletRope4.Utility;

namespace VerletRope4.Demo;

/// <summary>
/// Measures the benchmark scene over windows of <see cref="SampleFrames"/> frames and reports each window on screen and
/// through <see cref="GD.Print(string)"/>, so a headless run reads the same numbers an editor run shows. The per-phase part
/// of a report comes from <see cref="RopeProfiler"/>, which this node enables for as long as it is in the tree.
/// </summary>
public partial class RopeBenchmarkHud : CanvasLayer
{
    private const int HeadlessReportCount = 2;
#if TOOLS
    private const string BuildFlavor = " - tools build, costs carry the debug and editor-only code";
#else
    private const string BuildFlavor = " - release build";
#endif

    private static readonly RopePhase[] ReportedPhases =
    [
        RopePhase.Draw,
        RopePhase.Collision,
        RopePhase.DynamicTracking,
        RopePhase.Stiff,
        RopePhase.SelfCollision,
        RopePhase.Verlet,
        RopePhase.Forces
    ];

    private readonly List<double> _frameSamples = [];
    private readonly List<double> _physicsSamples = [];

    private Label _label;
    private RopeBenchmarkRig _rig;
    private long _allocatedAtWindowStart;
    private ulong _lastPhysicsFrames;
    private int _ticksInWindow;
    private int _reportCount;
    private int _skippedWindows;
    private bool _isProfiling = true;

    /// <summary> Rig whose field is measured. </summary>
    [Export] public NodePath RigPath { get; set; } = new("../Ropes");

    /// <summary> Amount of frames one report averages over. </summary>
    [Export(PropertyHint.Range, "10,1200")] public int SampleFrames { get; set; } = 120;

    /// <summary> Windows discarded before the first report, which is what the field being built and the runtime warming up cost. </summary>
    [Export(PropertyHint.Range, "0,20")] public int WarmupWindows { get; set; } = 3;

    /// <summary> Whether a rope step is measured in phases. Turning it off while the scene runs shows what the profiler itself costs. </summary>
    [Export]
    public bool IsProfiling
    {
        get => _isProfiling;
        set
        {
            _isProfiling = value;
            RopeProfiler.IsEnabled = value;
        }
    }

    /// <summary> Whether every report also goes through <see cref="GD.Print(string)"/>, which is the only way to read a headless run. </summary>
    [Export] public bool IsPrinting { get; set; } = true;

    /// <summary> Tick time a report compares the field against, where 16.666 ms is one 60 fps tick. </summary>
    [Export(PropertyHint.Range, "1,100,0.1")] public float TargetFrameMilliseconds { get; set; } = 16.666f;

    /// <summary> Reports after which the scene quits, so a headless run ends by itself. Zero keeps it running, and a headless run defaults to two. </summary>
    [Export(PropertyHint.Range, "0,100")] public int QuitAfterReports { get; set; }

    public override void _Ready()
    {
        _rig = GetNodeOrNull<RopeBenchmarkRig>(RigPath);
        _label = CreateLabel();
        RopeProfiler.IsEnabled = IsProfiling;

        if (NodeUtility.IsHeadless && QuitAfterReports <= 0)
        {
            QuitAfterReports = HeadlessReportCount;
        }

        ClearWindow();
    }

    public override void _Process(double delta)
    {
        var physicsFrames = Engine.GetPhysicsFrames();
        var didTick = physicsFrames != _lastPhysicsFrames;

        _lastPhysicsFrames = physicsFrames;
        _frameSamples.Add(delta * 1000.0);

        if (didTick)
        {
            // Sampled only where the engine really stepped, so the mean is the cost of one physics tick rather than of a frame.
            _physicsSamples.Add(Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000.0);
            _ticksInWindow++;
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
        RopeProfiler.IsEnabled = false;
    }

    #region Report

    private void Report()
    {
        var profile = RopeProfiler.TakeSnapshot();
        var allocatedPerFrame = (GC.GetTotalAllocatedBytes(false) - _allocatedAtWindowStart) / (double)SampleFrames;
        var physicsPerTick = Mean(_physicsSamples);
        var physicsShare = TargetFrameMilliseconds > 0 ? physicsPerTick / TargetFrameMilliseconds * 100.0 : 0.0;

        var lines = new List<string>
        {
            $"Benchmark - Godot {Engine.GetVersionInfo()["string"].AsString()} - {OS.GetProcessorName()} - {OS.GetName()}" +
            (NodeUtility.IsHeadless ? " - headless" : string.Empty) + BuildFlavor,
            $"frame   mean {Mean(_frameSamples):F2} ms   p95 {Percentile(_frameSamples, 0.95):F2} ms   |   " +
            $"fps {Engine.GetFramesPerSecond():F0}   |   allocated {allocatedPerFrame:F0} B/frame",
            $"physics {physicsPerTick:F2} ms per tick   p95 {Percentile(_physicsSamples, 0.95):F2} ms   |   " +
            $"{_ticksInWindow} ticks per {SampleFrames} frames   |   {physicsShare:F1}% of a {TargetFrameMilliseconds:F2} ms tick"
        };

        if (_rig == null)
        {
            lines.Add("No rig connected, set `RigPath` to the node holding the ropes.");
        }
        else
        {
            lines.Add(_rig.DescribeField());
            lines.Add(_rig.DescribeSimulation());
        }

        lines.AddRange(DescribeRopeStep(profile));

        var text = string.Join("\n", lines);
        _label.Text = text;

        if (IsPrinting)
        {
            GD.Print(text);
        }

        _reportCount++;
        ClearWindow();

        if (QuitAfterReports > 0 && _reportCount >= QuitAfterReports)
        {
            GetTree().Quit();
        }
    }

    private IEnumerable<string> DescribeRopeStep(RopeProfile profile)
    {
        if (profile.Steps == 0)
        {
            yield return "step    profiling is off, set `IsProfiling` on this node to measure the phases of a rope step";

            yield break;
        }

        var total = profile.Microseconds(RopePhase.Total);
        var ropes = Mathf.Max(1, _rig?.BuiltRopeCount ?? 1);
        var stepMilliseconds = total * ropes / 1000.0;
        var stepShare = TargetFrameMilliseconds > 0 ? stepMilliseconds / TargetFrameMilliseconds * 100.0 : 0.0;
        var headroom = total > 0 ? (int)(TargetFrameMilliseconds * 1000.0 / total) : 0;

        yield return $"step    {total:F1} us per rope step   |   p50 {Percentile(profile.StepMicroseconds, 0.50):F1}   " +
                     $"p95 {Percentile(profile.StepMicroseconds, 0.95):F1}   |   {profile.Steps} steps measured";

        yield return $"budget  {ropes} ropes = {stepMilliseconds:F2} ms of a {TargetFrameMilliseconds:F2} ms tick " +
                     $"({stepShare:F1}%)   |   {headroom} ropes fit one tick";

        yield return $"  {"constraints",-14}{profile.Microseconds(RopePhase.Constraints),8:F1} us  stiffness, self-collision, tracking and collision together";

        foreach (var phase in ReportedPhases.OrderByDescending(phase => profile.Microseconds(phase)))
        {
            var microseconds = profile.Microseconds(phase);
            var share = total > 0 ? microseconds / total * 100.0 : 0.0;
            yield return $"  {DescribePhase(phase),-14}{microseconds,8:F1} us  {share,5:F1}%";
        }
    }

    private static string DescribePhase(RopePhase phase)
    {
        return phase switch
        {
            RopePhase.Draw => "mesh draw",
            RopePhase.Collision => "collision",
            RopePhase.DynamicTracking => "tracking",
            RopePhase.Stiff => "stiffness",
            RopePhase.SelfCollision => "self-collision",
            RopePhase.Verlet => "verlet",
            RopePhase.Forces => "forces",
            _ => phase.ToString()
        };
    }

    #endregion

    #region Utility

    private Label CreateLabel()
    {
        var label = new Label
        {
            Name = "Report",
            Position = new Vector2(16, 16)
        };

        label.AddThemeFontOverride("font", new SystemFont { FontNames = ["Consolas", "DejaVu Sans Mono", "Menlo"] });
        label.AddThemeFontSizeOverride("font_size", 14);
        label.AddThemeColorOverride("font_color", Colors.White);
        label.AddThemeColorOverride("font_outline_color", Colors.Black);
        label.AddThemeConstantOverride("outline_size", 6);
        AddChild(label);

        return label;
    }

    private void ClearWindow()
    {
        _frameSamples.Clear();
        _physicsSamples.Clear();
        _ticksInWindow = 0;
        _allocatedAtWindowStart = GC.GetTotalAllocatedBytes(false);

        // A window that is not reported drops its steps with it, so one report covers one window of every number it prints.
        RopeProfiler.TakeSnapshot();
    }

    private static double Mean(List<double> samples)
    {
        var total = 0.0;

        foreach (var sample in samples)
        {
            total += sample;
        }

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
