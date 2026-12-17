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
    private int _fontSize = RopeBenchmarkTheme.DefaultFontSize;
    private int _referenceWidth = 1536;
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
        _viewport.SizeChanged += Fit;
    }

    /// <summary> Text of the last report, which is what the copy button hands to the clipboard.</summary>
    public string LastReport { get; private set; }

    public void Close()
    {
        _viewport.SizeChanged -= Fit;
    }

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

    private void Fit()
    {
        var viewportSize = _viewport.GetVisibleRect().Size;
        var (fontSize, margin, padding, left) = RopeBenchmarkTheme.FitReport(_label, _panel.Style, _fontSize, _referenceWidth, viewportSize);

        _panel.Theme.DefaultFontSize = fontSize;
        _panel.Box.AddThemeConstantOverride("separation", RopeBenchmarkTheme.RowGap(padding));
        _copyButton.CustomMinimumSize = new Vector2(0.0f, RopeBenchmarkTheme.ControlHeight(fontSize, padding));
        _panel.Place(left, margin);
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
