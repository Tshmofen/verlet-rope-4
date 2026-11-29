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
    private const int LabelWidth = 8;
    private const int Margin = 16;
    private const int MinFontSize = 14;
    private const int NameWidth = 15;
    private const int ShareWidth = 7;
    private const int ValueWidth = 8;
    private const float MaxScale = 3.0f;
    private const float OutlineShare = 0.4f;

    // Colour is where the numbers are, since they are the only part of a report that changes from one window to the next:
    // costs in blue, shares of the step in amber, counts in green, and a phase the configuration never runs in grey.
    private const string CountColor = "#8ce99a";
    private const string IdleColor = "#78828c";
    private const string IdleValue = "n/a";
    private const string NoteColor = "#a9b2bb";
    private const string ShareColor = "#ffc861";
    private const string ValueColor = "#7cd0ff";
#if TOOLS
    private const string BuildFlavor = "tools build, costs carry the debug and editor-only code";
#else
    private const string BuildFlavor = "release build";
#endif

    private static readonly RopePhase[] ConstraintPhases =
    [
        RopePhase.Collision,
        RopePhase.DynamicTracking,
        RopePhase.Stiff,
        RopePhase.SelfCollision
    ];

    // Every colour the report marks up, which is what lets `Unmark` recover the printable line from the drawn one.
    private static readonly string[] MarkedColors = [CountColor, IdleColor, NoteColor, ShareColor, ValueColor];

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

    public override void _ExitTree()
    {
        _viewport.SizeChanged -= ApplyScale;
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
        AddText(lines, string.Empty);
        AddRow(lines, "frame", $"{Mark(mean, "F2")} ms mean | p95 {Mark(Percentile(_frameSamples, 0.95), "F2")} ms | " +
                                $"{Mark(mean > 0.0 ? 1000.0 / mean : 0.0, "F0")} fps | {Mark(allocatedPerFrame / 1024.0, "F1")} kB/frame");
        AddText(lines, string.Empty);

        if (_rig == null)
        {
            AddText(lines, "No rig connected, set `RigPath` to the node holding the ropes.");
        }
        else
        {
            AddRow(lines, "ropes", _rig.DescribeField());
            AddRow(lines, "setup", _rig.DescribeSimulation());
        }

        AddText(lines, string.Empty);
        AddRow(lines, "field", RopeProfiler.IsEnabled && profile.Steps > 0
            ? $"{Mark(fieldPerTick, "F2")} ms of a {TargetFrameMilliseconds:F2} ms tick " +
              $"({Mark(Share(fieldPerTick, TargetFrameMilliseconds), ShareColor)}) | {Mark(_ticksInWindow)} ticks per {SampleFrames} frames"
            : $"nothing measured in this window | {Mark(_ticksInWindow)} ticks per {SampleFrames} frames");
        AddRopeStep(lines, profile, stepsPerTick);

        if (IsPrinting)
        {
            GD.Print(string.Join("\n", lines.Select(line => line.Plain)));
        }

        // The drawn line only differs from the printed one where a note is greyed out.
        _label.Text = string.Join("\n", lines.Select(line => line.Rich));

        // A panel grows to fit its content but never shrinks back, and a report gets shorter when profiles are switched off.
        _panel.CallDeferred(Control.MethodName.ResetSize);

        _reportCount++;
        ClearWindow();

        if (QuitAfterReports > 0 && _reportCount >= QuitAfterReports)
        {
            GetTree().Quit();
        }
    }

    // The first report only lands after the warm-up windows, which is long enough for an empty panel to read as a bug.
    private void ShowPlaceholder()
    {
        var windows = WarmupWindows + 1;
        var lines = new List<(string Plain, string Rich)>();

        AddHeader(lines);
        AddText(lines, string.Empty);
        AddRow(lines, "status", $"measuring, the first report lands after {(long)windows * SampleFrames} frames");

        _label.Text = string.Join("\n", lines.Select(line => line.Rich));
        _panel.CallDeferred(Control.MethodName.ResetSize);
    }

    private static void AddHeader(List<(string Plain, string Rich)> lines)
    {
        AddText(lines, $"VerletRope benchmark | Godot {Engine.GetVersionInfo()["string"].AsString()} | {OS.GetName()}" +
                       (NodeUtility.IsHeadless ? " | headless" : string.Empty));
        AddText(lines, $"{OS.GetProcessorName()} | {BuildFlavor}");
    }

    private void AddRopeStep(List<(string Plain, string Rich)> lines, RopeProfile profile, double stepsPerTick)
    {
        if (!RopeProfiler.IsEnabled)
        {
            AddRow(lines, "step", "profiling is off, set `IsProfiling` on this node to measure a rope step");

            return;
        }

        if (profile.Steps == 0)
        {
            AddRow(lines, "step", "no rope step ran in this window");

            return;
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
        var rebuildPerTick = meshRebuild * stepsPerTick / 1000.0;
        var remainder = ConstraintPhases.Aggregate(constraints, (current, phase) => current - profile.GetMicroseconds(phase));
        var spread = profile.SpreadSteps < profile.Steps ? $"p50 and p95 are the last {profile.SpreadSteps} steps" : null;

        AddRow(lines, "step", $"mean {Mark(total, "F1")} us | p50 {Mark(Percentile(profile.StepMicroseconds, 0.50), "F1")} us | " +
                              $"p95 {Mark(Percentile(profile.StepMicroseconds, 0.95), "F1")} us | {Mark(profile.Steps)} steps", spread);
        AddRow(lines, "split", $"simulation {Mark(simulation, "F1")} us {Mark(Share(simulation, total), ShareColor)} | " +
                               $"mesh rebuild {Mark(meshRebuild, "F1")} us {Mark(Share(meshRebuild, total), ShareColor)} | " +
                               $"other {Mark(other, "F1")} us {Mark(Share(other, total), ShareColor)}");
        AddRow(lines, "budget", $"{Mark(ropes)} ropes at {Mark(stepsPerTick, "F1")} steps per tick: " +
                                $"{Mark(simulationPerTick, "F2")} ms simulation + {Mark(rebuildPerTick, "F2")} ms rebuild");

        if (simulationPerTick > 0.0)
        {
            // Rope simulation alone, so it bounds the field rather than counting what the rest of a tick already costs.
            AddRow(lines, "limit", $"simulation alone would fill a {tick:F2} ms tick " +
                                   $"with {Mark((long)(ropes * tick / simulationPerTick))} ropes");
        }

        AddText(lines, string.Empty);
        AddText(lines, $"{new string(' ', 2 + NameWidth + ValueWidth - 2)}us  of step");
        AddTreeRow(lines, 1, "mesh rebuild", $"{meshRebuild:F1}", Share(meshRebuild, total), DescribeRebuild());
        AddTreeRow(lines, 1, "constraints", $"{constraints:F1}", Share(constraints, total), "the four passes below and the checks around them");

        foreach (var phase in ConstraintPhases.OrderByDescending(profile.GetMicroseconds))
        {
            var idleReason = DescribeIdleReason(phase);
            var microseconds = profile.GetMicroseconds(phase);

            if (idleReason != null)
            {
                AddTreeRow(lines, 2, DescribePhase(phase), IdleValue, string.Empty, idleReason);
            }
            else
            {
                AddTreeRow(lines, 2, DescribePhase(phase), $"{microseconds:F1}", Share(microseconds, total));
            }
        }

        AddTreeRow(lines, 2, "remainder", $"{remainder:F1}", Share(remainder, total), "guards, timestamps and loops around the passes");
        AddTreeRow(lines, 1, "forces", $"{forces:F1}", Share(forces, total));
        AddTreeRow(lines, 1, "verlet", $"{verlet:F1}", Share(verlet, total));
        AddTreeRow(lines, 1, "other", $"{other:F1}", Share(other, total), "attachments, the step signal, loops and the profiler");
    }

    // A render mode that draws outside the step leaves the rebuild out of the measured time entirely.
    private string DescribeRebuild()
    {
        if (_rig == null)
        {
            return "rebuilt only inside a rope step";
        }

        return _rig.RenderMode switch
        {
            RopeRenderMode.Process => "not measured, this render mode draws outside the rope step",
            RopeRenderMode.PhysicsAndMovement => "in-step rebuilds only, per-frame sync draws are not measured",
            _ => "rebuilt per step"
        };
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

    // Drawn over the scene, so it sits on its own panel instead of relying on an outline to stay readable.
    private void CreateReport()
    {
        _panelStyle = new StyleBoxFlat { BgColor = new Color(0.0f, 0.0f, 0.0f, 0.55f) };
        _panel = new PanelContainer { Name = "Report" };
        _panel.AddThemeStyleboxOverride("panel", _panelStyle);

        _label = new RichTextLabel
        {
            Name = "Text",
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            AutowrapMode = TextServer.AutowrapMode.Off,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };

        _label.AddThemeFontOverride("normal_font", new SystemFont { FontNames = ["Consolas", "DejaVu Sans Mono", "Menlo"] });
        _label.AddThemeColorOverride("default_color", Colors.White);
        _label.AddThemeColorOverride("font_outline_color", Colors.Black);

        _panel.AddChild(_label);
        AddChild(_panel);
    }

    // The report is read at arm's length as often as up close, so its size follows the window instead of a fixed pixel
    // count. Width bounds the block, and the font never drops below what a small window already showed.
    private void ApplyScale()
    {
        var scale = Mathf.Min(_viewport.GetVisibleRect().Size.X / ReferenceWidth, MaxScale);
        var fontSize = Mathf.Max(MinFontSize, Mathf.RoundToInt(FontSize * scale));
        var margin = Mathf.RoundToInt(Margin * fontSize / (float)FontSize);
        var padding = margin / 2;

        _label.AddThemeFontSizeOverride("normal_font_size", fontSize);
        _label.AddThemeConstantOverride("outline_size", Mathf.RoundToInt(fontSize * OutlineShare));
        _panelStyle.ContentMarginLeft = padding;
        _panelStyle.ContentMarginRight = padding;
        _panelStyle.ContentMarginTop = padding;
        _panelStyle.ContentMarginBottom = padding;
        _panel.Position = new Vector2(margin, margin);
    }

    // A line is built once, marked up for the label, and the printable text is recovered by dropping the tags, so the
    // drawn report and the printed one can never drift apart.
    private static void AddText(List<(string Plain, string Rich)> lines, string line, string note = null)
    {
        var rich = note == null ? line : $"{line}   [color={NoteColor}]{note}[/color]";

        lines.Add((Unmark(rich).TrimEnd(), rich.TrimEnd()));
    }

    private static void AddRow(List<(string Plain, string Rich)> lines, string label, string values, string note = null)
    {
        AddText(lines, $"{label,-LabelWidth}{values}", note);
    }

    private static void AddTreeRow(List<(string Plain, string Rich)> lines, int depth, string name, string value, string share, string note = null)
    {
        var color = value == IdleValue ? IdleColor : ValueColor;

        AddText(lines, $"{new string(' ', depth * 2)}{name,-NameWidth}{Cell(value, ValueWidth, color)}{Cell(share, ShareWidth, ShareColor)}", note);
    }

    private static string Mark(double value, string format)
    {
        return Mark(value.ToString(format));
    }

    private static string Mark(long value)
    {
        return Mark(value.ToString());
    }

    private static string Mark(string text, string color = ValueColor)
    {
        return $"[color={color}]{text}[/color]";
    }

    // A column cell is padded before it is tagged, because the tags would otherwise be counted as column width.
    private static string Cell(string text, int width, string color)
    {
        return Mark(text.PadLeft(width), color);
    }

    // Recovers what a headless run prints from the line the label draws, which is why every colour is in `MarkedColors`.
    private static string Unmark(string line)
    {
        foreach (var color in MarkedColors)
        {
            line = line.Replace($"[color={color}]", string.Empty);
        }

        return line.Replace("[/color]", string.Empty);
    }

    private void ClearWindow()
    {
        _frameSamples.Clear();
        _ticksInWindow = 0;
        _allocatedAtWindowStart = GC.GetTotalAllocatedBytes();
        // A window that is not reported drops its steps with it, so one report covers one window of every number it prints.
        RopeProfiler.Reset();
    }

    // Unmarked, so a tree row can pad it into its column before the colour goes on.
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
