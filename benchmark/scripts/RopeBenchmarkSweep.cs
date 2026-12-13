using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using VerletRope4.Utility;

namespace VerletRope4.Benchmark;

/// <summary> Measures every rope count against every particle count and prints one line per case, the median of the
/// reports it collected for that field. </summary>
public partial class RopeBenchmarkSweep : Node
{
    private readonly List<RopeBenchmarkReport> _reports = [];

    private RopeBenchmarkRig _rig;
    private RopeBenchmarkHud _hud;
    private int _caseIndex;
    private int _expectedGeneration;
    private int _particleCount;
    private int _ropeCount;
    private int _savedParticles;
    private int _savedQuitAfterReports;
    private int _savedRopeCount;
    private bool _savedIsPrinting;
    private bool _isCollecting;
    private bool _isRunning;

    [Export] public NodePath RigPath { get; set; } = new("../Ropes");
    [Export] public NodePath HudPath { get; set; } = new("../Hud");

    [Export] public int[] RopeCounts { get; set; } = [];
    [Export] public int[] ParticleCounts { get; set; } = [];

    [Export(PropertyHint.Range, "1,10")] public int ReportsPerCase { get; set; } = 3;

    /// <summary> Ends a headless run after the last case, since there is nothing drawn there to follow the next one from. </summary>
    [Export] public bool IsQuittingWhenDone { get; set; } = true;

    /// <summary> Starts the sweep when the scene loads, which is what a headless run needs since it has no settings panel. </summary>
    [Export] public bool IsStartingOnReady { get; set; }

    public override void _Ready()
    {
        if (IsStartingOnReady)
        {
            StartSweep();
        }
    }

    public override void _Process(double delta)
    {
        if (!_isRunning || _rig == null || _rig.IsRebuildPending)
        {
            return;
        }

        if (_rig.Generation != _expectedGeneration)
        {
            if (_rig.Generation > _expectedGeneration)
            {
                // A rebuild the sweep did not ask for replaced the field, so its collected windows are not comparable.
                _expectedGeneration = _rig.Generation;
                _isCollecting = false;
                _reports.Clear();
            }

            return;
        }

        if (!_isCollecting)
        {
            // The HUD restarts its own warm-up on the generation change, so the first report after it is a measured one.
            _isCollecting = true;

            return;
        }

        if (_reports.Count < ReportsPerCase)
        {
            return;
        }

        PrintCase();
        _caseIndex++;
        BeginCase();
    }

    public void StartSweep()
    {
        if (_isRunning)
        {
            GD.PushWarning($"`{Name}` is already sweeping.");

            return;
        }

        if (RopeCounts.Length == 0 || ParticleCounts.Length == 0)
        {
            GD.PushWarning($"`{Name}` has no rope or particle count to sweep, so nothing was measured.");

            return;
        }

        _rig = GetNodeOrNull<RopeBenchmarkRig>(RigPath);
        _hud = GetNodeOrNull<RopeBenchmarkHud>(HudPath);

        if (_rig == null)
        {
            GD.PushWarning($"`{Name}` found no `RopeBenchmarkRig` at `{RigPath}`, so there is nothing to sweep.");

            return;
        }

        if (_hud == null)
        {
            GD.PushWarning($"`{Name}` found no `RopeBenchmarkHud` at `{HudPath}`, so there is nothing to sweep.");

            return;
        }

        _savedRopeCount = _rig.RopeCount;
        _savedParticles = _rig.SimulationParticles;
        _savedIsPrinting = _hud.IsPrinting;
        _savedQuitAfterReports = _hud.QuitAfterReports;
        _hud.QuitAfterReports = 0;
        _hud.IsPrinting = false;
        _hud.Reported += Collect;

        _isRunning = true;
        _caseIndex = 0;
        GD.Print("sweep ropes, particles, step us, step p95 us, field ms, tick p95 ms, steps");
        BeginCase();
    }

    private void BeginCase()
    {
        if (_caseIndex >= RopeCounts.Length * ParticleCounts.Length)
        {
            Finish();

            return;
        }

        _ropeCount = RopeCounts[_caseIndex % RopeCounts.Length];
        _particleCount = ParticleCounts[_caseIndex / RopeCounts.Length];
        _reports.Clear();
        _isCollecting = false;
        _rig.SimulationParticles = _particleCount;
        _rig.RopeCount = _ropeCount;
        _expectedGeneration = _rig.Generation + 1;

        if (!_rig.IsRebuildPending)
        {
            // Both values already built this field, so no rebuild is queued and the generation waited for never arrives.
            _rig.Regenerate();
        }
    }

    private void Collect(RopeBenchmarkReport report)
    {
        if (!_isCollecting || _reports.Count >= ReportsPerCase)
        {
            return;
        }

        _reports.Add(report);
    }

    private void PrintCase()
    {
        var step = Median(_reports.Select(report => report.StepMeanMicroseconds));
        var stepP95 = Median(_reports.Select(report => report.StepP95Microseconds));
        var field = Median(_reports.Select(report => report.FieldMillisecondsPerTick));
        var tickP95 = Median(_reports.Select(report => report.TickP95Milliseconds));
        var steps = _reports.Sum(report => report.Steps);

        GD.Print(string.Create(
            CultureInfo.InvariantCulture,
            $"sweep {_ropeCount}, {_particleCount}, {step:F1}, {stepP95:F1}, {field:F2}, {tickP95:F2}, {steps}"
        ));
    }

    private void Finish()
    {
        _hud.Reported -= Collect;
        _isRunning = false;
        _isCollecting = false;
        _rig.SimulationParticles = _savedParticles;
        _rig.RopeCount = _savedRopeCount;
        _hud.IsPrinting = _savedIsPrinting;
        _hud.QuitAfterReports = _savedQuitAfterReports;
        GD.Print("sweep done");

        if (IsQuittingWhenDone && NodeUtility.IsHeadless)
        {
            GetTree().Quit();
        }
    }

    private static double Median(IEnumerable<double> samples)
    {
        var sorted = samples.Order().ToArray();

        if (sorted.Length == 0)
        {
            return 0.0;
        }

        var middle = sorted.Length / 2;

        return sorted.Length % 2 == 0 ? (sorted[middle - 1] + sorted[middle]) / 2.0 : sorted[middle];
    }
}
