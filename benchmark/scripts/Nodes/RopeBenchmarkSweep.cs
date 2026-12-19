using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using VerletRope4.Benchmark.Measurement.Cases;
using VerletRope4.Benchmark.Measurement.Progress;
using VerletRope4.Benchmark.Measurement.Sampling;
using VerletRope4.Benchmark.Panel;
using VerletRope4.Benchmark.Report.Csv;
using VerletRope4.Benchmark.Report.Json;
using VerletRope4.Benchmark.Report.Output;
using VerletRope4.Utility;

namespace VerletRope4.Benchmark.Nodes;

/// <summary>
/// Measures every rope count against every particle count and folds each case's windows into one console line under
/// <see cref="RopeBenchmarkCsv.CompactHeader"/> and, when the HUD's output is `Sweep`, one row under
/// <see cref="RopeBenchmarkCsv.Header"/> to <see cref="CsvPath"/> beside one configuration row and one object a case.
/// </summary>
public partial class RopeBenchmarkSweep : Node
{
    private const int MaxReportsPerCase = 10;

    private readonly RopeBenchmarkJsonFile _json = new();
    private readonly List<RopeBenchmarkReport> _reports = [];
    private readonly List<RopeBenchmarkCaseSummary> _cases = [];

    private FileAccess _csv;
    private FileAccess _csvConfig;
    private RopeBenchmarkRig _rig;
    private RopeBenchmarkHud _hud;
    private int _caseIndex;
    private int _expectedGeneration;
    private int _savedParticles;
    private int _savedQuitAfterReports;
    private int _savedRopeCount;
    private bool _savedIsPrinting;
    private bool _isCollecting;
    private bool _hasWrittenConfig;
    private int[] _plannedRopeCounts = [];
    private int[] _plannedParticleCounts = [];
    private int _plannedReportsPerCase;
    private int _plannedTotalCases;
    private int _plannedConfigurationVersion;
    private bool _plannedQuitWhenDone;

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
    /// <summary> File a sweep adds its case rows to, beside its `[name]-config.csv` configuration sidecar, which is only opened when the HUD's output is `Sweep`; blank leaves both unwritten. </summary>
    [Export] public string CsvPath { get; set; } = "res://.temp/verlet-rope-benchmark-sweep.csv";

    /// <summary> Raised when what the settings panel shows changes: a case began, a report was collected, or the sweep ended. </summary>
    public event Action Changed;

    /// <summary> Raised once for every completed case, which is what the comparison runner collects its runs from. </summary>
    public event Action<RopeBenchmarkCaseSummary> CaseMeasured;

    /// <summary> Raised when a sweep stops, with the cases it completed and whether it finished its grid. </summary>
    public event Action<RopeBenchmarkSweepResult> Finished;

    public bool IsRunning { get; private set; }
    public int TotalCases => IsRunning
        ? _plannedTotalCases
        : (RopeCounts?.Length ?? 0) * (ParticleCounts?.Length ?? 0);
    /// <summary> One-based case the sweep is measuring, which stays on the last one once a sweep ends. </summary>
    public int CaseNumber => Mathf.Min(_caseIndex + 1, TotalCases);
    public int CaseRopes { get; private set; }
    public int CaseParticles { get; private set; }
    public int CaseReports => _reports.Count;
    private int PlannedReportsPerCase => Math.Max(1, _plannedReportsPerCase);

    /// <summary> What the sweep is doing now: rebuilding, warming up, collecting a window or closing the current case. </summary>
    public RopeBenchmarkRunPhase Phase
    {
        get
        {
            if (!IsRunning)
            {
                return RopeBenchmarkRunPhase.Idle;
            }

            if (_rig == null || _rig.IsRebuildPending || _rig.Generation != _expectedGeneration || !_isCollecting)
            {
                return RopeBenchmarkRunPhase.Rebuilding;
            }

            if (_reports.Count >= PlannedReportsPerCase)
            {
                return RopeBenchmarkRunPhase.Finishing;
            }

            return (_hud?.SkippedWarmupWindows ?? 0) < WarmupWindowCount
                ? RopeBenchmarkRunPhase.WarmingUp
                : RopeBenchmarkRunPhase.Measuring;
        }
    }

    /// <summary> Completed warm-up and measured windows, with the current window's frames, over every planned window. </summary>
    public double ProgressFraction
    {
        get
        {
            if (!IsRunning || TotalCases <= 0)
            {
                return 0.0;
            }

            var warmups = WarmupWindowCount;
            var reports = PlannedReportsPerCase;
            var perCase = warmups + reports;
            var total = (double)TotalCases * perCase;
            var completed = (double)Math.Clamp(_caseIndex, 0, TotalCases) * perCase;

            switch (Phase)
            {
                case RopeBenchmarkRunPhase.WarmingUp:
                    completed += Math.Clamp(_hud?.SkippedWarmupWindows ?? 0, 0, warmups) + CurrentWindowFraction;
                    break;
                case RopeBenchmarkRunPhase.Measuring:
                    completed += warmups + Math.Clamp(_reports.Count, 0, reports) + CurrentWindowFraction;
                    break;
                case RopeBenchmarkRunPhase.Finishing:
                    completed += perCase;
                    break;
                case RopeBenchmarkRunPhase.Idle:
                case RopeBenchmarkRunPhase.Rebuilding:
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(Phase));
            }

            return Math.Clamp(completed / total, 0.0, 1.0);
        }
    }

    /// <summary> Whole-percent progress, where 100 is the end of the sweep's planned windows rather than the UI hiding its progress.</summary>
    public int ProgressPercent => (int)Math.Floor(ProgressFraction * 100.0);

    /// <summary> Current warm-up or measurement window, one-based, or zero while rebuilding or finishing.</summary>
    public int ProgressWindowNumber => Phase switch
    {
        RopeBenchmarkRunPhase.WarmingUp => Math.Clamp((_hud?.SkippedWarmupWindows ?? 0) + 1, 1, Math.Max(1, WarmupWindowCount)),
        RopeBenchmarkRunPhase.Measuring => Math.Clamp(_reports.Count + 1, 1, PlannedReportsPerCase),
        _ => 0
    };

    /// <summary> Windows in the current stage, or zero while rebuilding or finishing.</summary>
    public int ProgressWindowCount => Phase switch
    {
        RopeBenchmarkRunPhase.WarmingUp => WarmupWindowCount,
        RopeBenchmarkRunPhase.Measuring => PlannedReportsPerCase,
        _ => 0
    };

    private int WarmupWindowCount => Math.Max(0, _hud?.WarmupWindows ?? 0);

    private double CurrentWindowFraction
    {
        get
        {
            if (_hud == null)
            {
                return 0.0;
            }

            var frames = _hud.SampledWindowFrames;
            var sampleFrames = Math.Max(1, _hud.SampleFrames);

            // The report event fires before the sampler closes the completed window, so a full window is not added twice.
            return frames >= sampleFrames ? 0.0 : Math.Clamp(frames / (double)sampleFrames, 0.0, 1.0);
        }
    }

    /// <summary> Whether both lists hold counts a sweep can measure, which keeps the panel's button off while one is empty. </summary>
    public bool HasCounts => RopeBenchmarkCounts.IsUsable(RopeCounts, RopeBenchmarkRig.MinRopeCount, RopeBenchmarkRig.MaxRopeCount)
                             && RopeBenchmarkCounts.IsUsable(ParticleCounts, RopeBenchmarkRig.MinParticles, RopeBenchmarkRig.MaxParticles);

    public override void _Ready()
    {
        if (IsStartingOnReady)
        {
            StartSweep();
        }
    }

    public override void _Process(double delta)
    {
        if (!IsRunning)
        {
            return;
        }

        if (TryAbortOnLostNodes())
        {
            return;
        }

        if (AbortOnExternalConfigurationChange())
        {
            return;
        }

        if (_rig.IsRebuildPending)
        {
            return;
        }

        if (_rig.Generation != _expectedGeneration)
        {
            if (_rig.Generation > _expectedGeneration)
            {
                Abort($"`{Name}` saw its `RopeBenchmarkRig` rebuilt outside the sweep while case {CaseNumber} of {TotalCases} "
                      + $"was running (generation {_rig.Generation}, expected {_expectedGeneration}), so the rig no longer "
                      + "matches the planned case and the sweep stops.");
            }

            return;
        }

        if (!_isCollecting)
        {
            _isCollecting = true;
            return;
        }

        if (_reports.Count < PlannedReportsPerCase)
        {
            return;
        }

        PrintCase();

        if (!IsRunning || TryAbortOnLostNodes() || AbortOnExternalConfigurationChange())
        {
            return;
        }

        _caseIndex++;
        BeginCase();
    }

    public override void _ExitTree()
    {
        if (IsRunning)
        {
            Stop(isCompleted: false, notify: true, announce: false);
        }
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

        _cases.Clear();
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

        _plannedRopeCounts = RopeCounts.ToArray();
        _plannedParticleCounts = ParticleCounts.ToArray();
        _plannedTotalCases = _plannedRopeCounts.Length * _plannedParticleCounts.Length;
        _plannedReportsPerCase = Mathf.Clamp(ReportsPerCase, 1, MaxReportsPerCase);
        _plannedQuitWhenDone = IsQuittingWhenDone;
        ReportsPerCase = _plannedReportsPerCase;
        _savedRopeCount = _rig.RopeCount;
        _savedParticles = _rig.SimulationParticles;
        _savedIsPrinting = _hud.IsPrinting;
        _savedQuitAfterReports = _hud.QuitAfterReports;
        _hud.QuitAfterReports = 0;
        _hud.IsPrinting = false;
        _hud.Reported += Collect;
        _hud.IsSweeping = true;

        if (_hud.Output == RopeBenchmarkOutput.Sweep)
        {
            var configPath = RopeBenchmarkCsv.ConfigPath(CsvPath);

            if (RopeBenchmarkFile.IsCollides(CsvPath, configPath)
                || RopeBenchmarkFile.IsCollides(CsvPath, _hud.JsonPath)
                || RopeBenchmarkFile.IsCollides(configPath, _hud.JsonPath))
            {
                GD.PushWarning($"`{Name}` uses the same path for more than one of its CSV case rows, CSV configuration row "
                               + "and JSON case objects, which one file cannot hold both of, so this sweep writes none of them.");
            }
            else
            {
                OpenCsv();
                OpenJson();
            }
        }
        else if (!_hud.IsComparing)
        {
            GD.PushWarning($"`{Name}` writes its files only when the HUD's `Output` is `Sweep`, "
                           + $"and it is `{_hud.Output}`, so this sweep writes none.");
        }

        IsRunning = true;
        _caseIndex = 0;
        _hasWrittenConfig = false;
        GD.Print(RopeBenchmarkCsv.CompactHeader);
        BeginCase();
    }

    /// <summary> Stops the sweep without finishing its current case, keeping its completed cases and restoring the field and HUD settings. </summary>
    public void CancelSweep()
    {
        if (!IsRunning)
        {
            GD.PushWarning($"`{Name}` is not sweeping, so there is nothing to cancel.");
            return;
        }

        Stop(false);
    }

    /// <summary> Stops the sweep when its comparison owner is leaving the tree, without notifying the settings panel. </summary>
    internal void ReleaseSweep()
    {
        if (IsRunning)
        {
            Stop(isCompleted: false, notify: false, announce: false);
        }
    }

    private void OpenCsv()
    {
        if (CsvPath.Length == 0)
        {
            return;
        }

        _csv = RopeBenchmarkFile.OpenForWrite(CsvPath);

        if (_csv == null)
        {
            GD.PushWarning($"`{Name}` could not open `{CsvPath}` for the sweep: {FileAccess.GetOpenError()}.");
            return;
        }

        _csv.StoreString(RopeBenchmarkCsv.Header + "\n");
        _csv.Flush();
        OpenCsvConfig();
    }

    private void OpenCsvConfig()
    {
        var path = RopeBenchmarkCsv.ConfigPath(CsvPath);

        if (path.Length == 0)
        {
            return;
        }

        _csvConfig = RopeBenchmarkFile.OpenForWrite(path);

        if (_csvConfig == null)
        {
            GD.PushWarning($"`{Name}` could not open `{path}` for the sweep configuration: {FileAccess.GetOpenError()}.");
            return;
        }

        _csvConfig.StoreString(RopeBenchmarkCsv.ConfigHeader + "\n");
        _csvConfig.Flush();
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
        if (_caseIndex >= _plannedTotalCases)
        {
            Finish();
            return;
        }

        (CaseRopes, CaseParticles) = CaseAt(_caseIndex);
        _reports.Clear();
        _isCollecting = false;
        _rig.SimulationParticles = CaseParticles;
        _rig.RopeCount = CaseRopes;
        _plannedConfigurationVersion = _rig.ConfigurationVersion;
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
        return (_plannedRopeCounts[index % _plannedRopeCounts.Length], _plannedParticleCounts[index / _plannedRopeCounts.Length]);
    }

    private void Collect(RopeBenchmarkReport report)
    {
        if (!IsRunning || !_isCollecting || _reports.Count >= PlannedReportsPerCase)
        {
            return;
        }

        _reports.Add(report);
        Changed?.Invoke();
    }

    private void PrintCase()
    {
        var summary = RopeBenchmarkCaseSummary.Create(
            _reports,
            CaseRopes,
            CaseParticles,
            _caseIndex + 1,
            _plannedTotalCases,
            _plannedRopeCounts,
            _plannedParticleCounts,
            _plannedReportsPerCase);
        var run = RopeBenchmarkRunInfo.Capture(_hud);

        GD.Print(RopeBenchmarkCsv.CompactRow(summary));
        _cases.Add(summary);
        CaseMeasured?.Invoke(summary);

        if (_hud.Output != RopeBenchmarkOutput.Sweep)
        {
            return;
        }

        var row = RopeBenchmarkCsv.Row(summary);

        if (_json.IsOpen)
        {
            _json.Append(RopeBenchmarkJson.DescribeCase(summary, _rig, run));
        }

        if (_csv != null)
        {
            _csv.StoreString(row + "\n");
            _csv.Flush();
        }

        if (_csvConfig != null && !_hasWrittenConfig)
        {
            _csvConfig.StoreString(RopeBenchmarkCsv.ConfigRow(summary, run, _rig) + "\n");
            _csvConfig.Flush();
            _hasWrittenConfig = true;
        }
    }

    private void Finish()
    {
        Stop(true);
    }

    private void Abort(string reason)
    {
        GD.PushWarning(reason);
        Stop(isCompleted: false, notify: true, announce: false);
    }

    private bool TryAbortOnLostNodes()
    {
        if (_rig == null || !IsInstanceValid(_rig) || !_rig.IsInsideTree())
        {
            Abort($"`{Name}` lost its `RopeBenchmarkRig`, so the sweep stops.");
            return true;
        }

        if (_hud == null || !IsInstanceValid(_hud) || !_hud.IsInsideTree())
        {
            Abort($"`{Name}` lost its `RopeBenchmarkHud`, so the sweep stops.");
            return true;
        }

        return false;
    }

    private bool AbortOnExternalConfigurationChange()
    {
        if (_rig.ConfigurationVersion == _plannedConfigurationVersion)
        {
            return false;
        }

        Abort($"`{Name}` saw its `RopeBenchmarkRig` configuration changed outside the sweep "
              + $"(configuration {_rig.ConfigurationVersion}, expected {_plannedConfigurationVersion}), so the rig no longer "
              + "matches the planned sweep and the sweep stops.");
        return true;
    }

    private void Stop(bool isCompleted, bool notify = true, bool announce = true)
    {
        var result = notify
            ? new RopeBenchmarkSweepResult
            {
                Cases = _cases.ToArray(),
                TotalCases = _plannedTotalCases,
                IsComplete = isCompleted,
                ReportsPerCase = _plannedReportsPerCase,
                RopeCounts = _plannedRopeCounts.ToArray(),
                ParticleCounts = _plannedParticleCounts.ToArray()
            }
            : null;

        if (_hud != null && IsInstanceValid(_hud))
        {
            _hud.IsSweeping = false;
            _hud.Reported -= Collect;
            _hud.IsPrinting = _savedIsPrinting;
            _hud.QuitAfterReports = _savedQuitAfterReports;
        }

        if (_rig != null && IsInstanceValid(_rig))
        {
            _rig.SimulationParticles = _savedParticles;
            _rig.RopeCount = _savedRopeCount;
        }

        IsRunning = false;
        _isCollecting = false;
        _json.Dispose();
        _csv?.Dispose();
        _csv = null;
        _csvConfig?.Dispose();
        _csvConfig = null;

        if (notify)
        {
            Finished?.Invoke(result);
            Changed?.Invoke();
        }

        if (!isCompleted)
        {
            if (announce)
            {
                GD.Print("sweep cancelled");
            }

            return;
        }

        GD.Print("sweep done");

        if (_plannedQuitWhenDone && NodeUtility.IsHeadless)
        {
            GetTree().Quit();
        }
    }
}
