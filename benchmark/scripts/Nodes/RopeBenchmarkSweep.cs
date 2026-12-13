using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using VerletRope4.Benchmark.Measurement;
using VerletRope4.Benchmark.Panel;
using VerletRope4.Benchmark.Report;
using VerletRope4.Utility;

namespace VerletRope4.Benchmark.Nodes;

/// <summary>
/// Measures every rope count against every particle count, and prints the median of the reports it collected for each field
/// as one CSV line under <see cref="HeaderLine"/> to the console and, when the HUD's output is `Sweep`, to <see cref="CsvPath"/>
/// beside one object a case in <see cref="RopeBenchmarkHud.JsonPath"/>.
/// </summary>
public partial class RopeBenchmarkSweep : Node
{
    private const string HeaderLine = "ropes, particles, step us, step p95 us, field ms, tick p95 ms, steps";
    private const string RowFormat = "{0}, {1}, {2:F1}, {3:F1}, {4:F2}, {5:F2}, {6}";

    private readonly RopeBenchmarkJsonFile _json = new();
    private readonly List<RopeBenchmarkReport> _reports = [];

    private FileAccess _csv;
    private RopeBenchmarkRig _rig;
    private RopeBenchmarkHud _hud;
    private int _caseIndex;
    private int _expectedGeneration;
    private int _savedParticles;
    private int _savedQuitAfterReports;
    private int _savedRopeCount;
    private bool _savedIsPrinting;
    private bool _isCollecting;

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
    /// <summary> File a sweep adds its header and case rows to, which is only opened when the HUD's output is `Sweep`; blank leaves it unwritten. </summary>
    [Export] public string CsvPath { get; set; } = "res://.temp/verlet-rope-benchmark-sweep.csv";

    /// <summary> Raised when what the settings panel shows changes: a case began, a report was collected, or the sweep ended. </summary>
    public event Action Changed;

    public bool IsRunning { get; private set; }
    public int TotalCases => RopeCounts.Length * ParticleCounts.Length;
    /// <summary> One-based case the sweep is measuring, which stays on the last one once a sweep ends. </summary>
    public int CaseNumber => Mathf.Min(_caseIndex + 1, TotalCases);
    public int CaseRopes { get; private set; }
    public int CaseParticles { get; private set; }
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
        if (!IsRunning || _rig == null || _rig.IsRebuildPending)
        {
            return;
        }

        if (_rig.Generation != _expectedGeneration)
        {
            if (_rig.Generation > _expectedGeneration)
            {
                _expectedGeneration = _rig.Generation;
                _isCollecting = false;
                _reports.Clear();
            }
            return;
        }

        if (!_isCollecting)
        {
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
        if (IsRunning)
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

        if (_hud.Output == RopeBenchmarkOutput.Sweep)
        {
            OpenCsv();
            OpenJson();
        }
        else
        {
            GD.PushWarning($"`{Name}` writes its files only when the HUD's `Output` is `Sweep`, "
                           + $"and it is `{_hud.Output}`, so this sweep writes none.");
        }

        IsRunning = true;
        _caseIndex = 0;
        GD.Print(HeaderLine);
        BeginCase();
    }

    private void OpenCsv()
    {
        if (CsvPath.Length == 0)
        {
            return;
        }

        var directory = CsvPath.GetBaseDir();

        if (directory.Length > 0)
        {
            DirAccess.MakeDirRecursiveAbsolute(directory);
        }

        _csv = FileAccess.Open(CsvPath, FileAccess.ModeFlags.Write);

        if (_csv == null)
        {
            GD.PushWarning($"`{Name}` could not open `{CsvPath}` for the sweep: {FileAccess.GetOpenError()}.");
            return;
        }

        _csv.StoreString(HeaderLine + "\n");
        _csv.Flush();
    }

    private void OpenJson()
    {
        if (_hud.JsonPath.Length == 0)
        {
            return;
        }

        if (!_json.Open(_hud.JsonPath))
        {
            GD.PushWarning($"`{Name}` could not open `{_hud.JsonPath}` for the sweep: {FileAccess.GetOpenError()}.");
        }
    }

    private void BeginCase()
    {
        if (_caseIndex >= TotalCases)
        {
            Finish();
            return;
        }

        (CaseRopes, CaseParticles) = CaseAt(_caseIndex);
        _reports.Clear();
        _isCollecting = false;
        _rig.SimulationParticles = CaseParticles;
        _rig.RopeCount = CaseRopes;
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
        var row = string.Format(CultureInfo.InvariantCulture, RowFormat, CaseRopes, CaseParticles, step, stepP95, field, tickP95, steps);

        GD.Print(row);

        if (_hud.Output != RopeBenchmarkOutput.Sweep)
        {
            return;
        }

        if (_json.IsOpen)
        {
            var summary = (CaseRopes, CaseParticles, _reports.Count, step, stepP95, field, tickP95, steps);
            _json.Append(RopeBenchmarkJson.DescribeCase(summary, _rig));
        }

        if (_csv != null)
        {
            _csv.StoreString(row + "\n");
            _csv.Flush();
        }
    }

    private void Finish()
    {
        _hud.Reported -= Collect;
        IsRunning = false;
        _isCollecting = false;
        _rig.SimulationParticles = _savedParticles;
        _rig.RopeCount = _savedRopeCount;
        _hud.IsPrinting = _savedIsPrinting;
        _hud.QuitAfterReports = _savedQuitAfterReports;
        _json.Dispose();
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
