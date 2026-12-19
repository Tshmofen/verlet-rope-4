using Godot;
using System.Collections.Generic;
using VerletRope4.Benchmark.Report.Styling;

namespace VerletRope4.Benchmark.Report.View;

/// <summary> The live benchmark report window. </summary>
internal sealed class RopeBenchmarkReportView(Node owner)
{
    private readonly RopeBenchmarkTextWindow _text = new(owner, "Report", null, "Copy the last report to the clipboard.");
    private bool _isShown = true;

    /// <summary> Plain text of the last report. </summary>
    public string LastReport => _text.LastReport;

    /// <summary> Whether display is suppressed without changing the remembered visibility. </summary>
    public bool IsSuppressed { get; private set; }

    public void Toggle()
    {
        _isShown = !_isShown;
        ApplyVisibility();
    }

    public void SetSuppressed(bool suppressed)
    {
        IsSuppressed = suppressed;
        ApplyVisibility();
    }

    public void Show(List<(string Plain, string Rich)> lines)
    {
        _text.Show(lines);
    }

    public void ShowPlaceholder(List<(string Plain, string Rich)> lines)
    {
        _text.ShowPlaceholder(lines);
    }

    public void Fit(int fontSize, int referenceWidth)
    {
        _text.Fit(fontSize, referenceWidth);
    }

    public void ApplyLayout(RopeBenchmarkTheme.WindowLayout layout)
    {
        _text.ApplyLayout(layout);
    }

    public void UpdateCopyFeedback(double delta)
    {
        _text.UpdateCopyFeedback(delta);
    }

    private void ApplyVisibility()
    {
        _text.Visible = _isShown && !IsSuppressed;
    }
}
