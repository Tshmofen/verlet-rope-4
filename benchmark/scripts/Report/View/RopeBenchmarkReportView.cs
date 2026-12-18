using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using VerletRope4.Benchmark.Report.Styling;

namespace VerletRope4.Benchmark.Report.View;

/// <summary> Draws the report window, its copy button and the feedback that button gives after a copy.</summary>
internal sealed class RopeBenchmarkReportView
{
    private const double CopiedFeedbackSeconds = 1.0;
    private const string CopyText = "Copy";
    private const string CopiedText = "Copied";

    private readonly Viewport _viewport;
    private readonly RopeBenchmarkWindow _panel;
    private readonly RichTextLabel _label;
    private readonly Button _copyButton;
    private RopeBenchmarkTheme.WindowLayout _layout;
    private double _copiedSeconds;
    private bool _isShown = true;
    private bool _isSuppressed;

    public RopeBenchmarkReportView(Node owner)
    {
        _viewport = owner.GetViewport();
        _panel = new RopeBenchmarkWindow("Report");
        _label = RopeBenchmarkTheme.CreateLabel();
        _copyButton = new Button
        {
            Name = "Copy",
            Text = CopyText,
            Disabled = true,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            TooltipText = "Copy the last report to the clipboard."
        };

        _copyButton.Pressed += CopyReport;
        _panel.Box.AddChild(_label);
        _panel.Box.AddChild(_copyButton);
        owner.AddChild(_panel.Panel);
    }

    /// <summary> Text of the last report, which is what the copy button hands to the clipboard.</summary>
    public string LastReport { get; private set; }

    public void Toggle()
    {
        _isShown = !_isShown;
        ApplyVisibility();
    }

    public void SetSuppressed(bool suppressed)
    {
        _isSuppressed = suppressed;
        ApplyVisibility();
    }

    public void Show(List<(string Plain, string Rich)> lines)
    {
        LastReport = string.Join("\n", lines.Select(line => line.Plain));
        _copyButton.Disabled = false;
        _label.Text = string.Join("\n", lines.Select(line => line.Rich));
        RefreshLayout();
    }

    public void ShowPlaceholder(List<(string Plain, string Rich)> lines)
    {
        _copyButton.Disabled = true;
        _label.Text = string.Join("\n", lines.Select(line => line.Rich));
        RefreshLayout();
    }

    public void Fit(int fontSize, int referenceWidth)
    {
        _layout = RopeBenchmarkTheme.MeasureLayout(fontSize, referenceWidth, _viewport.GetVisibleRect().Size);
        Fit();
    }

    public void ApplyLayout(RopeBenchmarkTheme.WindowLayout layout)
    {
        _layout = layout;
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

    private void Fit()
    {
        var viewportSize = _viewport.GetVisibleRect().Size;
        RopeBenchmarkTheme.FitReport(_label, _panel.Style, _layout, viewportSize);

        _panel.Theme.DefaultFontSize = _layout.FontSize;
        _panel.Box.AddThemeConstantOverride("separation", RopeBenchmarkTheme.RowGap(_layout.Padding));
        _copyButton.CustomMinimumSize = new Vector2(0.0f, RopeBenchmarkTheme.ControlHeight(_layout.FontSize, _layout.Padding));
        _panel.Place(_layout.ReportLeft, _layout.Margin);
    }

    private void CopyReport()
    {
        if (string.IsNullOrEmpty(LastReport))
        {
            return;
        }

        DisplayServer.ClipboardSet(LastReport);
        _copyButton.Text = CopiedText;
        _copiedSeconds = CopiedFeedbackSeconds;
    }

    private void ApplyVisibility()
    {
        _panel.Panel.Visible = _isShown && !_isSuppressed;
    }
}
