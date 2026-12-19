using Godot;
using System;
using System.Diagnostics;
using VerletRope4.Benchmark.Measurement.Cases;
using VerletRope4.Benchmark.Measurement.Comparisons;
using VerletRope4.Benchmark.Measurement.Progress;
using VerletRope4.Benchmark.Panel;
using VerletRope4.Benchmark.Report.Styling;
using VerletRope4.Benchmark.Report.Text;
using VerletRope4.Benchmark.Report.View;
using VerletRope4.Utility;

namespace VerletRope4.Benchmark.Nodes;

/// <summary> Runtime settings panel for the benchmark nodes. </summary>
public partial class RopeBenchmarkSettings : CanvasLayer
{
    private const int RowColumns = 2;
    private const string PerformanceGuideUrl = "https://github.com/Tshmofen/verlet-rope-4/wiki/Guide-%E2%80%90-Performance";

    private RopeBenchmarkWindow _panel;
    private RopeBenchmarkRows _rows;
    private GridContainer _grid;
    private RopeBenchmarkSettingsContent _content;
    private RopeBenchmarkSettingsFooter _footer;
    private RopeBenchmarkPanelLayout _panelLayout;
    private Viewport _viewport;
    private RopeBenchmarkRig _rig;
    private RopeBenchmarkHud _hud;
    private RopeBenchmarkSweep _sweep;
    private RopeBenchmarkRunner _runner;
    private RopeBenchmarkResultsView _resultsView;
    private Window _window;
    private Vector2I _savedWindowMinSize;
    private readonly Stopwatch _runWatch = new();
    private bool _isStaged;
    private bool _wasBusy;
    private bool _hasSavedWindowMinSize;
    private bool _isFitPending;
    private int _shownPercent = -1;
    private int _shownElapsedSeconds = -1;
    private ProgressState _shownProgressState;

    [Export] public NodePath RigPath { get; set; } = new("../Ropes");
    [Export] public NodePath HudPath { get; set; } = new("../Hud");
    [Export] public NodePath SweepPath { get; set; } = new("../Sweep");
    [Export] public NodePath RunnerPath { get; set; } = new("../Runner");

    public override void _Ready()
    {
        _rig = GetNodeOrNull<RopeBenchmarkRig>(RigPath);
        _hud = GetNodeOrNull<RopeBenchmarkHud>(HudPath);
        _sweep = GetNodeOrNull<RopeBenchmarkSweep>(SweepPath);
        _runner = GetNodeOrNull<RopeBenchmarkRunner>(RunnerPath);

        if (_rig == null)
        {
            GD.PushWarning($"`{Name}` found no `RopeBenchmarkRig` at `{RigPath}`, so there is nothing to configure.");
            return;
        }

        CreatePanel();
        _rows = new RopeBenchmarkRows(_grid, Stage);
        _content = new RopeBenchmarkSettingsContent(_rows, _rig, _hud, _sweep, _runner);
        _content.Build();
        CreateActions();
        _resultsView = new RopeBenchmarkResultsView(this, SuppressReport);

        _viewport = GetViewport();

        if (NodeUtility.IsHeadless)
        {
            _panel.Panel.Visible = false;
        }
        else
        {
            _window = GetWindow();
            _savedWindowMinSize = _window.MinSize;
            _hasSavedWindowMinSize = true;
        }

        _viewport.SizeChanged += FitPanel;
        FitPanel();
        if (_hasSavedWindowMinSize)
        {
            GrantWindowMinimumWidth();
        }

        _sweep?.Changed += UpdateSweep;
        _runner?.Changed += UpdateRunner;
        _sweep?.Finished += ShowSweepResult;
        _runner?.Completed += ShowComparisonResult;
        UpdateSweep();
    }

    public override void _Process(double delta)
    {
        _resultsView?.UpdateCopyFeedback(delta);
        UpdateProgress();
    }

    public override void _Input(InputEvent @event)
    {
        if (_panel == null || @event is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.F1 })
        {
            return;
        }

        _panel.Toggle();
        GetViewport().SetInputAsHandled();
    }

    public override void _ExitTree()
    {
        _sweep?.Changed -= UpdateSweep;
        _runner?.Changed -= UpdateRunner;
        _sweep?.Finished -= ShowSweepResult;
        _runner?.Completed -= ShowComparisonResult;
        _hud?.SuppressReport(false);
        _hud?.ReleaseLayout();
        if (_hasSavedWindowMinSize)
        {
            _window.MinSize = _savedWindowMinSize;
            _hasSavedWindowMinSize = false;
        }

        if (_panel == null)
        {
            return;
        }

        _viewport.SizeChanged -= FitPanel;
    }

    #region Actions

    private void CreateActions()
    {
        _footer = new RopeBenchmarkSettingsFooter(
            _panel.Box,
            ApplySettings,
            RestoreDefaults,
            _rig.Regenerate,
            ToggleSweep,
            CaptureBaseline,
            ToggleComparison,
            ShowResults,
            () => GetTree().Quit()
        );
        _panelLayout = new RopeBenchmarkPanelLayout(_panel, _grid, _rows, _footer.Progress);
    }

    private void Stage()
    {
        _isStaged = true;
        UpdateStatus();
        UpdateActions();
    }

    private void ApplySettings()
    {
        var changes = _rows.Apply();
        _isStaged = false;
        UpdateActions();
        if (changes.AffectsMeasurement)
        {
            _hud?.RestartMeasurement();
        }

        _hud?.RefreshLayout();
        FitPanel();
        QueueSettledFit();
        UpdateSweep();
    }

    private void RestoreDefaults()
    {
        _rows.Restore();
        ApplySettings();
    }

    private void ToggleSweep()
    {
        if (_sweep == null)
        {
            return;
        }

        if (_sweep.IsRunning)
        {
            _sweep.CancelSweep();
            return;
        }

        if (!RequireAppliedRows())
        {
            return;
        }

        _sweep.StartSweep();
    }

    private void UpdateSweep()
    {
        _content.RefreshOwnedRows();
        UpdateStatus();
        UpdateActions();
    }

    private void UpdateRunner()
    {
        _content.RefreshOwnedRows();
        UpdateStatus();
        UpdateActions();
    }

    private void UpdateStatus()
    {
        var isBusy = IsBusy();

        switch (isBusy)
        {
            case true when !_wasBusy:
                _runWatch.Restart();
                _shownPercent = -1;
                _shownElapsedSeconds = -1;
                break;
            case false when _wasBusy:
                _runWatch.Stop();
                break;
        }

        _wasBusy = isBusy;
        _footer.ProgressBlock.Visible = isBusy;
        _footer.Status.Text = DescribeStatus();
        _shownProgressState = CaptureProgressState();

        if (isBusy)
        {
            UpdateProgress();
        }
    }

    private string DescribeStatus()
    {
        if (_runner is { IsRunning: true })
        {
            var progress = $"Compare {_runner.RunNumber}/{_runner.TotalRuns} runs";

            if (_runner.IsFinishing)
            {
                return $"{progress} | finishing comparison";
            }

            var armRuns = _runner.TotalRuns / 2;
            var run = $"{(_runner.IsCandidate ? "candidate" : "baseline")} run {_runner.ArmRunNumber}/{armRuns}";

            return _sweep is { IsRunning: true }
                ? $"{progress} | {run} | {DescribeSweepProgress()}"
                : $"{progress} | {run} | finishing run";
        }

        var sweep = DescribeSweep();
        var status = _runner is { HasBaseline: true } ? $"Baseline set | {sweep}" : sweep;

        return _isStaged ? $"Apply first | {status}" : status;
    }

    private void UpdateProgress()
    {
        if (!_wasBusy)
        {
            return;
        }

        var fraction = _runner is { IsRunning: true } ? _runner.ProgressFraction : _sweep?.ProgressFraction ?? 0.0;
        var percent = Math.Clamp((int)Math.Floor(Math.Clamp(fraction, 0.0, 1.0) * 100.0), 0, 99);
        var elapsedSeconds = (int)_runWatch.Elapsed.TotalSeconds;
        var hasChanged = false;
        var progressState = CaptureProgressState();

        if (percent != _shownPercent)
        {
            _shownPercent = percent;
            _footer.Progress.Value = percent;
            hasChanged = true;
        }

        if (elapsedSeconds != _shownElapsedSeconds)
        {
            _shownElapsedSeconds = elapsedSeconds;
            hasChanged = true;
        }

        if (progressState != _shownProgressState)
        {
            _shownProgressState = progressState;
            _footer.Status.Text = DescribeStatus();
        }

        if (hasChanged)
        {
            _footer.ProgressNumbers.Text = $"{percent}% | elapsed {Elapsed(elapsedSeconds)}";
        }
    }

    private bool IsBusy()
    {
        return _sweep is { IsRunning: true } || _runner is { IsRunning: true };
    }

    private static string Elapsed(int seconds)
    {
        var time = TimeSpan.FromSeconds(seconds);

        return time.TotalHours >= 1.0
            ? $"{(int)time.TotalHours:00}:{time.Minutes:00}:{time.Seconds:00}"
            : $"{time.Minutes:00}:{time.Seconds:00}";
    }

    private ProgressState CaptureProgressState()
    {
        if (_runner is { IsRunning: true })
        {
            return new ProgressState(
                true,
                _sweep is { IsRunning: true } ? _sweep.Phase : RopeBenchmarkRunPhase.Finishing,
                _runner.RunNumber,
                _runner.IsCandidate,
                _runner.ArmRunNumber,
                _runner.IsFinishing,
                _sweep?.CaseNumber ?? 0,
                _sweep?.TotalCases ?? 0,
                _sweep is { IsRunning: true } ? _sweep.CaseRopes : 0,
                _sweep is { IsRunning: true } ? _sweep.CaseParticles : 0,
                _sweep is { IsRunning: true } ? _sweep.ProgressWindowNumber : 0,
                _sweep is { IsRunning: true } ? _sweep.ProgressWindowCount : 0
            );
        }

        if (_sweep is { IsRunning: true })
        {
            return new ProgressState(
                false,
                _sweep.Phase,
                0,
                false,
                0,
                false,
                _sweep.CaseNumber,
                _sweep.TotalCases,
                _sweep.CaseRopes,
                _sweep.CaseParticles,
                _sweep.ProgressWindowNumber,
                _sweep.ProgressWindowCount
            );
        }

        return default;
    }

    private void UpdateActions()
    {
        var isSweeping = _sweep is { IsRunning: true };
        var isComparing = _runner is { IsRunning: true };
        var isStandaloneSweep = isSweeping && !isComparing;
        var isBusy = isSweeping || isComparing;

        _footer.SweepButton.Text = isStandaloneSweep ? "Cancel" : "Sweep";
        _footer.CompareButton.Text = isComparing ? "Cancel" : "Compare";
        _footer.ApplyButton.Disabled = isBusy || !_isStaged;
        _footer.RebuildButton.Disabled = isBusy;
        _footer.DefaultButton.Disabled = isBusy;
        _footer.SweepButton.Disabled = isComparing || (!isStandaloneSweep && (_isStaged || _sweep is not { HasCounts: true }));
        _footer.BaselineButton.Disabled = isBusy || _isStaged || _runner == null;
        _footer.CompareButton.Disabled = !isComparing && (isBusy || _isStaged || _hud == null || _sweep is not { HasCounts: true }
                                                          || _runner is not { HasBaseline: true });
        _rows.Editable = !isBusy;
    }

    private void CaptureBaseline()
    {
        if (_runner == null)
        {
            return;
        }

        if (!RequireAppliedRows())
        {
            return;
        }

        _runner.CaptureBaseline();
    }

    private void ToggleComparison()
    {
        if (_runner == null)
        {
            return;
        }

        if (_runner.IsRunning)
        {
            _runner.CancelComparison();
            return;
        }

        if (!RequireAppliedRows())
        {
            return;
        }

        _runner.StartComparison();
    }

    private void ShowResults()
    {
        _resultsView.Open();
    }

    private void ShowSweepResult(RopeBenchmarkSweepResult result)
    {
        if (_runner is { IsRunning: true })
        {
            return;
        }

        _resultsView.ShowSweep(result);
        _footer.ResultsButton.Disabled = false;
        SetResultSummary(
            RopeBenchmarkResultsText.SweepSummary(result),
            result.IsComplete ? RopeBenchmarkTheme.CountColor : RopeBenchmarkTheme.ShareColor
        );
    }

    private void ShowComparisonResult(RopeBenchmarkComparison comparison)
    {
        _resultsView.ShowComparison(comparison);
        _footer.ResultsButton.Disabled = false;
        SetResultSummary(RopeBenchmarkResultsText.ComparisonSummary(comparison), RopeBenchmarkTheme.CountColor);
    }

    private void SetResultSummary(string text, string color)
    {
        _footer.Summary.Text = text;
        _footer.Summary.AddThemeColorOverride("font_color", new Color(color));
    }

    private void SuppressReport(bool suppressed)
    {
        _hud?.SuppressReport(suppressed);
    }

    private string DescribeSweep()
    {
        if (_sweep == null)
        {
            return "Sweep node not connected";
        }

        if (_sweep.IsRunning)
        {
            return $"Sweep {DescribeSweepProgress()}";
        }

        return !_sweep.HasCounts
            ? "Sweep needs rope and particle counts"
            : $"Sweep {RopeBenchmarkCounts.Describe(_sweep.RopeCounts)} x {RopeBenchmarkCounts.Describe(_sweep.ParticleCounts)}";
    }

    private string DescribeSweepProgress()
    {
        var position = $"case {_sweep.CaseNumber}/{_sweep.TotalCases} | {_sweep.CaseRopes}x{_sweep.CaseParticles}";
        var stage = _sweep.Phase switch
        {
            RopeBenchmarkRunPhase.Idle => "idle",
            RopeBenchmarkRunPhase.Rebuilding => "rebuilding field",
            RopeBenchmarkRunPhase.WarmingUp => $"warming up {_sweep.ProgressWindowNumber}/{_sweep.ProgressWindowCount}",
            RopeBenchmarkRunPhase.Measuring => $"window {_sweep.ProgressWindowNumber}/{_sweep.ProgressWindowCount}",
            RopeBenchmarkRunPhase.Finishing => _sweep.CaseNumber >= _sweep.TotalCases ? "finishing sweep" : "finishing case",
            _ => "running"
        };

        return $"{position} | {stage}";
    }

    private bool RequireAppliedRows()
    {
        if (!_isStaged)
        {
            return true;
        }

        GD.PushWarning($"`{Name}` has unapplied rows, so press Apply or Default before starting a run.");
        return false;
    }

    #endregion

    #region Panel

    private readonly record struct ProgressState(
        bool Comparing,
        RopeBenchmarkRunPhase Phase,
        int RunNumber,
        bool IsCandidate,
        int ArmRunNumber,
        bool IsFinishing,
        int CaseNumber,
        int TotalCases,
        int Ropes,
        int Particles,
        int WindowNumber,
        int WindowCount
    );

    private void CreatePanel()
    {
        var scroll = new ScrollContainer
        {
            Name = "Scroll",
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };

        var guide = new LinkButton
        {
            Name = "Guide",
            Text = "Performance guide",
            Uri = PerformanceGuideUrl,
            Underline = LinkButton.UnderlineMode.Always,
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd,
            TooltipText = "Open the performance guide in the default browser."
        };
        _panel = new RopeBenchmarkWindow("Panel", "Settings", guide);
        _grid = new GridContainer { Name = "Rows", Columns = RowColumns, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };

        scroll.AddChild(_grid);
        _panel.Box.AddChild(scroll);
        _panel.Panel.MinimumSizeChanged += _panel.Panel.ResetSize;
        AddChild(_panel.Panel);
    }

    private void FitPanel()
    {
        var viewportSize = _viewport.GetVisibleRect().Size;
        var requestedFontSize = Mathf.Max(1, _hud?.FontSize ?? RopeBenchmarkTheme.DefaultFontSize);
        var referenceWidth = Mathf.Max(1, _hud?.ReferenceWidth ?? (int)viewportSize.X);
        var layout = _panelLayout.Fit(requestedFontSize, referenceWidth, viewportSize);

        _hud?.ApplyLayout(layout);
        _resultsView?.Fit(layout);
    }

    private void GrantWindowMinimumWidth()
    {
        _window.MinSize = new Vector2I(
            Mathf.Max(_savedWindowMinSize.X, RopeBenchmarkTheme.MinimumViewportWidth()), _savedWindowMinSize.Y
        );
    }

    /// <summary> Refits once the controls have adopted the new theme, so a shrink can release the previous font's width.</summary>
    private void QueueSettledFit()
    {
        if (_isFitPending)
        {
            return;
        }

        _isFitPending = true;
        GetTree().CreateTimer(0.0).Timeout += SettledFit;
    }

    private void SettledFit()
    {
        _isFitPending = false;
        if (!IsInsideTree())
        {
            return;
        }

        FitPanel();
    }

    #endregion
}
