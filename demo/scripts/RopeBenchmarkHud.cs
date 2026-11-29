using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using VerletRope4.Data;
using VerletRope4.Profiling;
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

    private static readonly RopePhase[] ConstraintPhases =
    [
        RopePhase.Collision,
        RopePhase.DynamicTracking,
        RopePhase.Stiff,
        RopePhase.SelfCollision
    ];

    private readonly List<double> _frameSamples = [];

    private Label _label;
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

    /// <summary> Turning it off while the scene runs shows what the profiler itself costs. </summary>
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

    /// <summary> Reports after which the scene quits, so a headless run ends by itself. Zero keeps it running, and a headless run defaults to two. </summary>
    [Export(PropertyHint.Range, "0,100")] public int QuitAfterReports { get; set; }

    public override void _Ready()
    {
        _rig = GetNodeOrNull<RopeBenchmarkRig>(RigPath);
        _label = CreateLabel();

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

        ClearWindow();
    }

    public override void _Process(double delta)
    {
        var physicsFrames = Engine.GetPhysicsFrames();

        // A window that straddles a rebuild would average a field that no longer exists into the one the report names.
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

    // Puts back what the profiler was before this node touched it, so leaving the scene does not leave it switched on.
    public override void _ExitTree()
    {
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

        var lines = new List<string>
        {
            $"Benchmark - Godot {Engine.GetVersionInfo()["string"].AsString()} - {OS.GetProcessorName()} - {OS.GetName()}" +
            (NodeUtility.IsHeadless ? " - headless" : string.Empty) + BuildFlavor,
            $"frame   mean {Mean(_frameSamples):F2} ms   p95 {Percentile(_frameSamples, 0.95):F2} ms   |   " +
            $"fps {Engine.GetFramesPerSecond():F0}   |   allocated {allocatedPerFrame:F0} B/frame",
            RopeProfiler.IsEnabled && profile.Steps > 0
                ? $"field   {fieldPerTick:F2} ms per tick of a {TargetFrameMilliseconds:F2} ms tick ({Share(fieldPerTick, TargetFrameMilliseconds)})   |   " +
                  $"{_ticksInWindow} ticks per {SampleFrames} frames   |   the rope field on its own"
                : $"field   nothing measured in this window   |   {_ticksInWindow} ticks per {SampleFrames} frames"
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

        lines.AddRange(DescribeRopeStep(profile, stepsPerTick));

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

    private IEnumerable<string> DescribeRopeStep(RopeProfile profile, double stepsPerTick)
    {
        if (!RopeProfiler.IsEnabled)
        {
            yield return "step    profiling is off, set `IsProfiling` on this node to measure the phases of a rope step";
            yield break;
        }

        if (profile.Steps == 0)
        {
            yield return "step    no rope step ran in this window, so there is nothing to measure";
            yield break;
        }

        var total = profile.GetMicroseconds(RopePhase.Total);
        var constraints = profile.GetMicroseconds(RopePhase.Constraints);
        var forces = profile.GetMicroseconds(RopePhase.Forces);
        var verlet = profile.GetMicroseconds(RopePhase.Verlet);
        var meshRebuild = profile.GetMicroseconds(RopePhase.Draw);
        var simulation = constraints + forces + verlet;

        // Whatever the phases leave unattributed: the attachment writes, the step signal, the surrounding loop and the
        // bookkeeping that measured the step.
        var other = total - simulation - meshRebuild;

        if (other < 0.0)
        {
            GD.PushWarning($"The rope phases add up to {-other:F1} us more than the step they are measured in.");
            other = 0.0;
        }

        var ropes = Mathf.Max(1, _rig != null ? _rig.BuiltRopeCount : 1);
        var tick = (double)TargetFrameMilliseconds;
        var simulationPerTick = simulation * stepsPerTick / 1000.0;
        var remainder = ConstraintPhases.Aggregate(constraints, (current, phase) => current - profile.GetMicroseconds(phase));

        var spread = profile.SpreadSteps < profile.Steps
            ? $"{profile.Steps} rope steps measured, p50 and p95 over the last {profile.SpreadSteps}"
            : $"{profile.Steps} rope steps measured";

        yield return $"step    mean {total:F1} us   |   p50 {Percentile(profile.StepMicroseconds, 0.50):F1}   " +
                     $"p95 {Percentile(profile.StepMicroseconds, 0.95):F1}   |   {spread}";
        yield return $"split   simulation {simulation:F1} us {Share(simulation, total)}   |   " +
                     $"mesh rebuild {meshRebuild:F1} us {Share(meshRebuild, total)}   |   other {other:F1} us {Share(other, total)}";
        yield return $"budget  {ropes} ropes at {stepsPerTick:F1} steps per tick: simulation {simulationPerTick:F2} ms of a {tick:F2} ms tick " +
                     $"({Share(simulationPerTick, tick)})   |   mesh rebuild {meshRebuild * stepsPerTick / 1000.0:F2} ms per tick";

        if (simulationPerTick > 0.0)
        {
            // Rope simulation alone, so it bounds the field rather than counting what the rest of a tick already costs.
            yield return $"        simulation alone would fill a {tick:F2} ms tick with {(long)(ropes * tick / simulationPerTick)} ropes";
        }

        var rebuildNote = _rig == null
            ? "rebuilt only inside a rope step"
            : _rig.RenderMode switch
            {
                RopeRenderMode.Process => "not measured, this render mode draws outside the rope step",
                RopeRenderMode.PhysicsAndMovement => "in-step rebuilds only, the per-frame sync draws are not measured",
                _ => "rebuilt per step"
            };

        yield return $"  {"mesh rebuild",-15}{meshRebuild,8:F1} us {Share(meshRebuild, total),6}   {rebuildNote}";
        yield return $"  {"constraints",-15}{constraints,8:F1} us {Share(constraints, total),6}   the four passes below and the checks around them";

        foreach (var phase in ConstraintPhases.OrderByDescending(profile.GetMicroseconds))
        {
            var idleReason = DescribeIdleReason(phase);
            var microseconds = profile.GetMicroseconds(phase);

            yield return idleReason == null
                ? $"    {DescribePhase(phase),-15}{microseconds,8:F1} us {Share(microseconds, total),6}"
                : $"    {DescribePhase(phase),-15}{"n/a",8}          {idleReason}";
        }

        yield return $"    {"remainder",-15}{remainder,8:F1} us {Share(remainder, total),6}   guards, timestamps and loops around the passes";
        yield return $"  {"forces",-15}{forces,8:F1} us {Share(forces, total),6}";
        yield return $"  {"verlet",-15}{verlet,8:F1} us {Share(verlet, total),6}";
        yield return $"  {"other",-15}{other,8:F1} us {Share(other, total),6}   attachments, the step signal, loop overhead and the profiler itself";
    }

    // A phase the configuration never runs costs nothing because nothing called it, which is not the same as being free.
    private string DescribeIdleReason(RopePhase phase)
    {
        if (_rig == null)
        {
            return null;
        }

        return phase switch
        {
            RopePhase.Collision when _rig.CollisionBehavior == RopeCollisionBehavior.None => "rope collisions are off",
            RopePhase.DynamicTracking when _rig.CollisionType == RopeCollisionType.StaticOnly => "collision type is static only",
            RopePhase.DynamicTracking when _rig.DynamicBodyCount == 0 => "no dynamic bodies to find",
            RopePhase.SelfCollision when !_rig.IsSelfColliding => "self-collision is off",
            _ => null
        };
    }

    private static string DescribePhase(RopePhase phase)
    {
        return phase switch
        {
            RopePhase.Collision => "collision",
            RopePhase.DynamicTracking => "tracking",
            RopePhase.Stiff => "stiffness",
            RopePhase.SelfCollision => "self-collision",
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
        _ticksInWindow = 0;
        _allocatedAtWindowStart = GC.GetTotalAllocatedBytes();
        // A window that is not reported drops its steps with it, so one report covers one window of every number it prints.
        RopeProfiler.Reset();
    }

    private static string Share(double value, double total)
    {
        var share = total > 0.0 ? value / total * 100.0 : 0.0;
        return $"{share:F1}%";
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
