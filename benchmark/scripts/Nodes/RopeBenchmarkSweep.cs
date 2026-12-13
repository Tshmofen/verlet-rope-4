using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using VerletRope4.Benchmark.Measurement;
using VerletRope4.Benchmark.Panel;
using VerletRope4.Utility;

namespace VerletRope4.Benchmark.Nodes;

/// <summary>
/// Measures every rope count against every particle count, and prints the median of the reports it collected for each field
/// as one CSV line under <see cref="HeaderLine"/> to the console and to <see cref="CsvPath"/>.
/// </summary>
public partial class RopeBenchmarkSweep : Node
{
    private const string HeaderLine = "ropes, particles, step us, step p95 us, field ms, tick p95 ms, steps";
    private const string RowFormat = "{0}, {1}, {2:F1}, {3:F1}, {4:F2}, {5:F2}, {6}";
    private const string CsvPath = "user://verlet-rope-benchmark-sweep.csv";

    private readonly List<RopeBenchmarkReport> _reports = [];

    private FileAccess _csv;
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

    /// <summary> Rope counts a sweep measures. Opened at a small grid, so the panel's `Sweep` button measures something. </summary>
    [Export] public int[] RopeCounts { get; set; } = [8, 16, 32];

    [Export] public int[] ParticleCounts { get; set; } = [10, 20];

    [Export(PropertyHint.Range, "1,10")] public int ReportsPerCase { get; set; } = 3;

    /// <summary> Ends a headless run after the last case, since there is nothing drawn there to follow the next one from. </summary>
    [Export] public bool IsQuittingWhenDone { get; set; } = true;

    /// <summary> Starts the sweep when the scene loads, which is what a headless run needs since it has no settings panel. </summary>
    [Export] public bool IsStartingOnReady { get; set; }

    /// <summary> Raised when what the settings panel shows changes: a case began, a report was collected, or the sweep ended. </summary>
    public event Action Changed;

    public bool IsRunning => _isRunning;

    public int TotalCases => RopeCounts.Length * ParticleCounts.Length;

    /// <summary> One-based case the sweep is measuring, which stays on the last one once a sweep ends. </summary>
    public int CaseNumber => Mathf.Min(_caseIndex + 1, TotalCases);

    public int CaseRopes => _ropeCount;

    public int CaseParticles => _particleCount;

    public int CaseReports => _reports.Count;

    /// <summary> Whether both lists hold counts a sweep can measure, which keeps the panel's button off while one is empty. </summary>
    public bool HasCounts => RopeBenchmarkCounts.IsUsable(RopeCounts) && RopeBenchmarkCounts.IsUsable(ParticleCounts);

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

        if (!HasCounts)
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

        if (!_hud.IsProfiling)
        {
            GD.PushWarning($"`{Name}` measures with `IsProfiling` off, so every step column reads zero.");
        }

        _savedRopeCount = _rig.RopeCount;
        _savedParticles = _rig.SimulationParticles;
        _savedIsPrinting = _hud.IsPrinting;
        _savedQuitAfterReports = _hud.QuitAfterReports;
        _hud.QuitAfterReports = 0;
        _hud.IsPrinting = false;
        _hud.Reported += Collect;

        _csv = FileAccess.Open(CsvPath, FileAccess.ModeFlags.Write);
        if (_csv == null)
        {
            GD.PushWarning($"`{Name}` could not open `{CsvPath}` for the sweep: {FileAccess.GetOpenError()}.");
        }
        else
        {
            _csv.StoreString(HeaderLine + "\n");
        }

        _isRunning = true;
        _caseIndex = 0;
        GD.Print(HeaderLine);
        BeginCase();
    }

    private void BeginCase()
    {
        if (_caseIndex >= TotalCases)
        {
            Finish();

            return;
        }

        (_ropeCount, _particleCount) = CaseAt(_caseIndex);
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

        Changed?.Invoke();
    }

    /// <summary> The case a sweep index names, which walks the particle counts once per rope count. </summary>
    private (int Ropes, int Particles) CaseAt(int index)
    {
        return (RopeCounts[index % RopeCounts.Length], ParticleCounts[index / RopeCounts.Length]);
    }

    private void Collect(RopeBenchmarkReport report)
    {
        if (!_isCollecting || _reports.Count >= ReportsPerCase)
        {
            return;
        }

        _reports.Add(report);
        Changed?.Invoke();
    }

    private void PrintCase()
    {
        var step = RopeBenchmarkStatistics.Median(_reports.Select(report => report.Step.Mean));
        var stepP95 = RopeBenchmarkStatistics.Median(_reports.Select(report => report.Step.P95));
        var field = RopeBenchmarkStatistics.Median(_reports.Select(report => report.FieldMillisecondsPerTick));
        var tickP95 = RopeBenchmarkStatistics.Median(_reports.Select(report => report.Tick.P95));
        var steps = _reports.Sum(report => report.Steps);
        var row = string.Format(CultureInfo.InvariantCulture, RowFormat, _ropeCount, _particleCount, step, stepP95, field, tickP95, steps);

        GD.Print(row);
        _csv?.StoreString(row + "\n");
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
        _csv?.Dispose();
        _csv = null;
        Changed?.Invoke();
        GD.Print("sweep done");

        if (IsQuittingWhenDone && NodeUtility.IsHeadless)
        {
            GetTree().Quit();
        }
    }
}
