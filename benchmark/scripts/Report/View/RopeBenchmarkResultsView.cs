using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using VerletRope4.Benchmark.Measurement.Cases;
using VerletRope4.Benchmark.Measurement.Comparisons;
using VerletRope4.Benchmark.Report.Styling;
using VerletRope4.Benchmark.Report.Text;

namespace VerletRope4.Benchmark.Report.View;

/// <summary> Draws the last sweep or comparison in the right-hand window slot, with copy feedback and a way back to the live report.</summary>
internal sealed class RopeBenchmarkResultsView
{
    private const double CopiedFeedbackSeconds = 1.0;
    private const string CopyText = "Copy";
    private const string CopiedText = "Copied";

    private readonly Viewport _viewport;
    private readonly RopeBenchmarkWindow _panel;
    private readonly RichTextLabel _label;
    private readonly HBoxContainer _actions;
    private readonly Button _copyButton;
    private readonly Button _closeButton;
    private readonly Action<bool> _visibilityChanged;
    private int _fontSize = RopeBenchmarkTheme.DefaultFontSize;
    private int _referenceWidth = 1536;
    private double _copiedSeconds;

    public RopeBenchmarkResultsView(Node owner, Action<bool> visibilityChanged)
    {
        _viewport = owner.GetViewport();
        _visibilityChanged = visibilityChanged;
        _panel = new RopeBenchmarkWindow("Results", "Sweep results");
        _label = RopeBenchmarkTheme.CreateLabel();
        _actions = new HBoxContainer { Name = "Actions" };
        _copyButton = new Button
        {
            Name = "Copy",
            Text = CopyText,
            Disabled = true,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            TooltipText = "Copy these results to the clipboard."
        };
        _closeButton = new Button
        {
            Name = "Close",
            Text = "Close",
            TooltipText = "Close the results and return to the live report."
        };

        _copyButton.Pressed += CopyResults;
        _closeButton.Pressed += Close;
        _actions.AddChild(_copyButton);
        _actions.AddChild(_closeButton);
        _panel.Box.AddChild(_label);
        _panel.Box.AddChild(_actions);
        _panel.Panel.Visible = false;
        owner.AddChild(_panel.Panel);
        _viewport.SizeChanged += Fit;
    }

    public bool IsOpen => _panel.Panel.Visible;

    /// <summary> Text of the displayed result, which is what the copy button hands to the clipboard.</summary>
    public string LastReport { get; private set; }

    public void ShowSweep(RopeBenchmarkSweepResult result)
    {
        Show(RopeBenchmarkResultsText.ComposeSweep(result), "Sweep results");
    }

    public void ShowComparison(RopeBenchmarkComparison comparison)
    {
        Show(RopeBenchmarkResultsText.ComposeComparison(comparison), "Compare results");
    }

    public void Open()
    {
        if (string.IsNullOrEmpty(LastReport))
        {
            return;
        }

        SetVisible(true);
    }

    public void Close()
    {
        SetVisible(false);
    }

    public void Release()
    {
        _viewport.SizeChanged -= Fit;
    }

    public void Fit(int fontSize, int referenceWidth)
    {
        _fontSize = fontSize;
        _referenceWidth = referenceWidth;
        Fit();
    }

    public void UpdateCopyFeedback(double delta)
    {
        if (_copiedSeconds <= 0.0)
        {
            return;
        }

        _copiedSeconds -= delta;
        if (_copiedSeconds <= 0.0)
        {
            _copyButton.Text = CopyText;
        }
    }

    public void RefreshLayout()
    {
        Callable.From(Fit).CallDeferred();
    }

    private void Show(List<(string Plain, string Rich)> lines, string caption)
    {
        LastReport = string.Join("\n", lines.Select(line => line.Plain));
        _copyButton.Disabled = false;
        _panel.Caption.Text = caption;
        _label.Text = string.Join("\n", lines.Select(line => line.Rich));
        SetVisible(true);
        RefreshLayout();
    }

    private void SetVisible(bool visible)
    {
        if (_panel.Panel.Visible == visible)
        {
            return;
        }

        _panel.Panel.Visible = visible;
        _visibilityChanged?.Invoke(visible);
    }

    private void Fit()
    {
        var viewportSize = _viewport.GetVisibleRect().Size;
        var (fontSize, margin, padding, left) = RopeBenchmarkTheme.FitReport(
            _label, _panel.Style, _fontSize, _referenceWidth, viewportSize, true
        );

        _panel.Theme.DefaultFontSize = fontSize;
        _panel.Box.AddThemeConstantOverride("separation", RopeBenchmarkTheme.RowGap(padding));
        _actions.AddThemeConstantOverride("separation", RopeBenchmarkTheme.RowGap(padding));
        var buttonHeight = RopeBenchmarkTheme.ControlHeight(fontSize, padding);
        _copyButton.CustomMinimumSize = new Vector2(0.0f, buttonHeight);
        _closeButton.CustomMinimumSize = new Vector2(0.0f, buttonHeight);
        _panel.Place(left, margin);
    }

    private void CopyResults()
    {
        if (string.IsNullOrEmpty(LastReport))
        {
            return;
        }

        DisplayServer.ClipboardSet(LastReport);
        _copyButton.Text = CopiedText;
        _copiedSeconds = CopiedFeedbackSeconds;
    }
}
