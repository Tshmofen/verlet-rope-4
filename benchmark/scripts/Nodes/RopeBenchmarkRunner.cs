using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using VerletRope4.Benchmark.Measurement.Cases;
using VerletRope4.Benchmark.Measurement.Comparisons;
using VerletRope4.Benchmark.Measurement.Progress;
using VerletRope4.Benchmark.Measurement.Rig;
using VerletRope4.Benchmark.Report.Csv;
using VerletRope4.Benchmark.Report.Json;
using VerletRope4.Benchmark.Report.Output;
using VerletRope4.Benchmark.Report.Styling;

namespace VerletRope4.Benchmark.Nodes;

/// <summary>
/// Measures the rig configuration captured as the baseline and the one the scene has when the comparison starts.
/// Each arm is a complete sweep repeated the configured number of times, and their per-case averages form the comparison.
/// </summary>
public partial class RopeBenchmarkRunner : Node
{
    private const int MinRunsPerArm = 1;
    private const int MaxRunsPerArm = 10;
    private const int MinWindowsPerCase = 1;
    private const int MaxWindowsPerCase = 10;

    private readonly List<RopeBenchmarkComparisonRun> _baselineRuns = [];
    private readonly List<RopeBenchmarkComparisonRun> _candidateRuns = [];
    private readonly List<RopeBenchmarkCaseSummary> _runCases = [];

    private RopeBenchmarkRig _rig;
    private RopeBenchmarkHud _hud;
    private RopeBenchmarkSweep _sweep;
    private RopeBenchmarkRigSnapshot _baseline;
    private RopeBenchmarkRigSnapshot _candidate;
    private RopeBenchmarkRunInfo _runInfo;
    private string _savedJsonPath;
    private string _savedCsvPath;
    private string _plannedResultPath = string.Empty;
    private int _savedReportsPerCase;
    private bool _savedQuitWhenDone;
    private int[] _plannedRopeCounts;
    private int[] _plannedParticleCounts;
    private int[] _savedRopeCounts;
    private int[] _savedParticleCounts;
    private int _plannedRunsPerArm;
    private int _plannedWindowsPerCase;
    private int _plannedTotalRuns;
    private int _plannedTotalCases;
    private float _plannedThresholdPercent;
    private bool _hasBaseline;
    private bool _isRunRunning;
    private bool _isCandidate;
    private bool _isFinishing;
    private int _runIndex;

    [Export] public NodePath RigPath { get; set; } = new("../Ropes");
    [Export] public NodePath HudPath { get; set; } = new("../Hud");
    [Export] public NodePath SweepPath { get; set; } = new("../Sweep");
    /// <summary> Complete sweeps each arm measures; their per-case values are averaged. </summary>
    [Export(PropertyHint.Range, "1,10")] public int RunsPerArm { get; set; } = 3;
    /// <summary> Measurement windows each comparison case collects, independently of the standalone sweep's reports. </summary>
    [Export(PropertyHint.Range, "1,10")] public int WindowsPerCase { get; set; } = 3;
    /// <summary> Percentage an average change has to exceed, rounded to the three decimals the reports print, before a verdict can call the candidate faster or slower. </summary>
    [Export(PropertyHint.Range, "0,100,0.1")] public float ThresholdPercent { get; set; } = 2.0f;
    /// <summary> File the comparison is written to when it ends; blank leaves it unwritten. </summary>
    [Export] public string ResultPath { get; set; } = "res://.temp/verlet-rope-benchmark-compare.json";

    /// <summary> Raised when the baseline, the running state or the current sweep changes. </summary>
    public event Action Changed;

    /// <summary> Raised after a completed comparison has written its result and restored the benchmark state. </summary>
    public event Action<RopeBenchmarkComparison> Completed;

    public bool IsRunning { get; private set; }
    public bool HasBaseline => _hasBaseline;
    public bool IsFinishing => _isFinishing;
    /// <summary> One-based sweep being measured, clamped to the last sweep while the comparison finishes. </summary>
    public int RunNumber => CurrentRunIndex + 1;
    /// <summary> Every baseline and candidate sweep the comparison will run. </summary>
    public int TotalRuns => IsRunning ? _plannedTotalRuns : RunsPerArm * 2;
    /// <summary> One-based position of the current sweep within its arm. </summary>
    public int ArmRunNumber => (CurrentRunIndex % Math.Max(1, ArmRunCount)) + 1;
    /// <summary> Whether the current sweep measures the candidate instead of the baseline. </summary>
    public bool IsCandidate => CurrentRunIndex >= ArmRunCount;
    /// <summary> Completed sweeps plus the current sweep's window progress, over every sweep the comparison will run. </summary>
    public double ProgressFraction
    {
        get
        {
            var totalRuns = Math.Max(1, TotalRuns);

            if (!IsRunning)
            {
                return 0.0;
            }

            if (_isFinishing)
            {
                return 1.0;
            }

            var runProgress = _sweep is { IsRunning: true } ? _sweep.ProgressFraction : _isRunRunning ? 1.0 : 0.0;

            return Math.Clamp((_runIndex + runProgress) / totalRuns, 0.0, 1.0);
        }
    }

    /// <summary> The current arm's stage, or the comparison's final assembly and write. </summary>
    public RopeBenchmarkRunPhase Phase
    {
        get
        {
            if (!IsRunning)
            {
                return RopeBenchmarkRunPhase.Idle;
            }

            if (_isFinishing)
            {
                return RopeBenchmarkRunPhase.Finishing;
            }

            return _sweep is { IsRunning: true } ? _sweep.Phase : RopeBenchmarkRunPhase.Finishing;
        }
    }

    private int CurrentRunIndex => Math.Clamp(_runIndex, 0, Math.Max(0, TotalRuns - 1));
    private int ArmRunCount => IsRunning ? _plannedRunsPerArm : RunsPerArm;

    public override void _Ready()
    {
        _rig = GetNodeOrNull<RopeBenchmarkRig>(RigPath);
        _hud = GetNodeOrNull<RopeBenchmarkHud>(HudPath);
        _sweep = GetNodeOrNull<RopeBenchmarkSweep>(SweepPath);
    }

    public override void _Process(double delta)
    {
        if (!IsRunning)
        {
            return;
        }

        if (_isFinishing)
        {
            _isFinishing = false;
            Complete();
            return;
        }

        if (!_isRunRunning)
        {
            return;
        }

        if (_sweep == null || !GodotObject.IsInstanceValid(_sweep))
        {
            Abort($"`{Name}` lost its `RopeBenchmarkSweep`, so the comparison stops.");
            return;
        }

        if (_sweep.IsRunning)
        {
            return;
        }

        _isRunRunning = false;

        if (_runCases.Count != _plannedTotalCases)
        {
            Abort($"`{Name}` collected {_runCases.Count} of the {_plannedTotalCases} cases of run {RunNumber}, so the comparison stops.");
            return;
        }

        var run = new RopeBenchmarkComparisonRun { Cases = _runCases.ToArray() };

        if (_isCandidate)
        {
            _candidateRuns.Add(run);
        }
        else
        {
            _baselineRuns.Add(run);
        }

        _runIndex++;
        if (_runIndex >= _plannedTotalRuns)
        {
            _isFinishing = true;
            Changed?.Invoke();
            return;
        }

        StartRun();
    }

    public override void _ExitTree()
    {
        if (IsRunning)
        {
            StopComparison(notify: true, announce: false);
        }
    }

    /// <summary> Captures the rig configuration the next comparison measures as its baseline. </summary>
    public void CaptureBaseline()
    {
        if (IsRunning)
        {
            GD.PushWarning($"`{Name}` is comparing, so it cannot capture a baseline now.");
            return;
        }

        if (_sweep is { IsRunning: true })
        {
            GD.PushWarning($"`{Name}` cannot capture a baseline while a sweep is running.");
            return;
        }

        if (_rig == null)
        {
            GD.PushWarning($"`{Name}` found no `RopeBenchmarkRig` at `{RigPath}`, so it has no baseline to capture.");
            return;
        }

        _baseline = RopeBenchmarkRigSnapshot.Capture(_rig);
        _hasBaseline = true;
        Changed?.Invoke();
    }

    /// <summary> Starts the comparison between the captured baseline and the rig configuration the scene has now. </summary>
    public void StartComparison()
    {
        if (IsRunning)
        {
            GD.PushWarning($"`{Name}` is already comparing.");
            return;
        }

        if (_rig == null || _hud == null || _sweep == null)
        {
            GD.PushWarning($"`{Name}` needs `RopeBenchmarkRig`, `RopeBenchmarkHud` and `RopeBenchmarkSweep` nodes to compare.");
            return;
        }

        if (_sweep.IsRunning)
        {
            GD.PushWarning($"`{Name}` cannot compare while a sweep is running.");
            return;
        }

        if (!_hasBaseline)
        {
            GD.PushWarning($"`{Name}` has no baseline, so there is nothing to compare.");
            return;
        }

        if (!_sweep.HasCounts)
        {
            GD.PushWarning($"`{Name}` has no rope or particle count to sweep, so it cannot compare.");
            return;
        }

        if (RopeBenchmarkFile.Collides(ResultPath, _hud.JsonPath)
            || RopeBenchmarkFile.Collides(ResultPath, _sweep.CsvPath)
            || RopeBenchmarkFile.Collides(ResultPath, RopeBenchmarkCsv.ConfigPath(_sweep.CsvPath)))
        {
            GD.PushWarning($"`{Name}` would overwrite the configured HUD or sweep output with its comparison, "
                           + $"so `{ResultPath}` must differ from those paths.");
            return;
        }

        _plannedResultPath = ResultPath;
        _plannedRunsPerArm = Mathf.Clamp(RunsPerArm, MinRunsPerArm, MaxRunsPerArm);
        _plannedWindowsPerCase = Mathf.Clamp(WindowsPerCase, MinWindowsPerCase, MaxWindowsPerCase);
        _plannedThresholdPercent = Mathf.Clamp(ThresholdPercent, 0.0f, 100.0f);
        RunsPerArm = _plannedRunsPerArm;
        WindowsPerCase = _plannedWindowsPerCase;
        ThresholdPercent = _plannedThresholdPercent;
        _plannedTotalRuns = _plannedRunsPerArm * 2;
        _candidate = RopeBenchmarkRigSnapshot.Capture(_rig);
        _runInfo = RopeBenchmarkRunInfo.Capture(_hud, "Compare");
        _savedJsonPath = _hud.JsonPath;
        _savedCsvPath = _sweep.CsvPath;
        _savedReportsPerCase = _sweep.ReportsPerCase;
        _savedQuitWhenDone = _sweep.IsQuittingWhenDone;
        _savedRopeCounts = _sweep.RopeCounts;
        _savedParticleCounts = _sweep.ParticleCounts;
        _plannedRopeCounts = _savedRopeCounts.ToArray();
        _plannedParticleCounts = _savedParticleCounts.ToArray();
        _plannedTotalCases = _plannedRopeCounts.Length * _plannedParticleCounts.Length;
        _baselineRuns.Clear();
        _candidateRuns.Clear();
        _runCases.Clear();
        _runIndex = 0;
        _isFinishing = false;
        _hud.IsComparing = true;
        _hud.JsonPath = string.Empty;
        _sweep.CsvPath = string.Empty;
        _sweep.ReportsPerCase = _plannedWindowsPerCase;
        _sweep.IsQuittingWhenDone = false;
        _sweep.RopeCounts = _plannedRopeCounts.ToArray();
        _sweep.ParticleCounts = _plannedParticleCounts.ToArray();
        _sweep.CaseMeasured += CollectCase;
        IsRunning = true;
        StartRun();
    }

    /// <summary> Stops the active sweep and abandons the comparison without writing a result, keeping the captured baseline for a retry. </summary>
    public void CancelComparison()
    {
        if (!IsRunning)
        {
            GD.PushWarning($"`{Name}` is not comparing, so there is nothing to cancel.");
            return;
        }

        StopComparison(notify: true, announce: true);
    }

    #region Utility

    private void StartRun()
    {
        if (_runIndex >= _plannedTotalRuns)
        {
            Complete();
            return;
        }

        _isCandidate = _runIndex >= _plannedRunsPerArm;
        _runCases.Clear();
        (_isCandidate ? _candidate : _baseline).Apply(_rig);
        _hud.JsonPath = string.Empty;
        _sweep.CsvPath = string.Empty;
        _sweep.ReportsPerCase = _plannedWindowsPerCase;
        _sweep.IsQuittingWhenDone = false;
        _sweep.RopeCounts = _plannedRopeCounts.ToArray();
        _sweep.ParticleCounts = _plannedParticleCounts.ToArray();
        _sweep.StartSweep();

        if (!_sweep.IsRunning)
        {
            Abort($"`{Name}` could not start run {ArmRunNumber} of {_plannedRunsPerArm} for the {(_isCandidate ? "candidate" : "baseline")}.");
            return;
        }

        _isRunRunning = true;
        GD.Print($"# compare run {RunNumber}/{_plannedTotalRuns} {(_isCandidate ? "candidate" : "baseline")} {ArmRunNumber}/{_plannedRunsPerArm}");
        Changed?.Invoke();
    }

    private void CollectCase(RopeBenchmarkCaseSummary summary)
    {
        if (IsRunning && _isRunRunning)
        {
            _runCases.Add(summary);
        }
    }

    private void Complete()
    {
        var comparison = RopeBenchmarkComparison.Create(_baselineRuns, _candidateRuns, _baseline, _candidate, _plannedWindowsPerCase, _plannedThresholdPercent);

        if (!string.IsNullOrEmpty(_plannedResultPath))
        {
            using var file = RopeBenchmarkFile.OpenForWrite(_plannedResultPath);

            if (file == null)
            {
                GD.PushWarning($"`{Name}` could not open `{_plannedResultPath}` for its comparison: {FileAccess.GetOpenError()}.");
            }
            else
            {
                file.StoreString(RopeBenchmarkJson.DescribeComparison(comparison, _runInfo) + "\n");
                file.Flush();
            }
        }

        PrintComparison(comparison);
        End(true);
        Completed?.Invoke(comparison);
    }

    private void Abort(string reason)
    {
        GD.PushWarning(reason);
        End(false);
    }

    private void StopComparison(bool notify, bool announce)
    {
        if (_sweep != null && GodotObject.IsInstanceValid(_sweep) && _sweep.IsRunning)
        {
            _sweep.ReleaseSweep();
        }

        if (announce)
        {
            GD.Print("compare cancelled");
        }

        End(false, notify);
    }

    private void End(bool hasCompleted, bool notify = true)
    {
        if (_sweep != null && GodotObject.IsInstanceValid(_sweep))
        {
            _sweep.CaseMeasured -= CollectCase;
            _sweep.IsQuittingWhenDone = _savedQuitWhenDone;
            _sweep.CsvPath = _savedCsvPath;
            _sweep.ReportsPerCase = _savedReportsPerCase;

            if (_savedRopeCounts != null)
            {
                Array.Copy(_plannedRopeCounts, _savedRopeCounts, _plannedRopeCounts.Length);
            }

            if (_savedParticleCounts != null)
            {
                Array.Copy(_plannedParticleCounts, _savedParticleCounts, _plannedParticleCounts.Length);
            }

            _sweep.RopeCounts = _savedRopeCounts;
            _sweep.ParticleCounts = _savedParticleCounts;
        }

        if (_rig != null && GodotObject.IsInstanceValid(_rig))
        {
            _candidate.Apply(_rig);
        }

        if (_hud != null && GodotObject.IsInstanceValid(_hud))
        {
            _hud.JsonPath = _savedJsonPath;
            _hud.RestartMeasurement();
            _hud.IsComparing = false;
        }

        IsRunning = false;
        _isRunRunning = false;
        _isFinishing = false;
        _plannedResultPath = string.Empty;
        _baselineRuns.Clear();
        _candidateRuns.Clear();
        _runCases.Clear();

        if (hasCompleted)
        {
            _hasBaseline = false;
        }

        if (notify)
        {
            Changed?.Invoke();
        }
    }

    private void PrintComparison(RopeBenchmarkComparison comparison)
    {
        GD.Print(
            $"Compare | {comparison.RunsPerArm} runs per arm | {comparison.WindowsPerCase} windows per case | "
            + $"threshold {RopeBenchmarkNumber.Format(comparison.ThresholdPercent)}%"
        );
        GD.Print("ropes,particles,metric,baseline,candidate,change_percent,verdict");

        foreach (var comparisonCase in comparison.Cases)
        {
            PrintMetric(comparisonCase, "step_us", comparisonCase.Step);
            PrintMetric(comparisonCase, "field_ms", comparisonCase.Field);
            PrintMetric(comparisonCase, "tick_ms", comparisonCase.Tick);
        }

        GD.Print("compare done");
    }

    private static void PrintMetric(RopeBenchmarkCaseComparison comparisonCase, string metric, RopeBenchmarkMetricComparison comparison)
    {
        GD.Print(
            string.Join(
                ",",
                comparisonCase.Ropes.ToString(CultureInfo.InvariantCulture),
                comparisonCase.Particles.ToString(CultureInfo.InvariantCulture),
                metric,
                RopeBenchmarkNumber.Format(comparison.BaselineAverage),
                RopeBenchmarkNumber.Format(comparison.CandidateAverage),
                RopeBenchmarkNumber.Format(comparison.ChangePercent),
                RopeBenchmarkMetricComparison.WireName(comparison.Verdict)
            )
        );
    }

    #endregion
}
