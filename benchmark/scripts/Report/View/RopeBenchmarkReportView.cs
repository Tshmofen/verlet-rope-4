using Godot;
using System.Collections.Generic;
using VerletRope4.Benchmark.Report.Styling;

namespace VerletRope4.Benchmark.Report.View;

/// <summary> The live report window, which F2 toggles and a results table can temporarily suppress. </summary>
internal sealed class RopeBenchmarkReportView
{
    private readonly RopeBenchmarkTextWindow _text;
    private bool _isShown = true;
    private bool _isSuppressed;

    public RopeBenchmarkReportView(Node owner)
    {
        _text = new RopeBenchmarkTextWindow(owner, "Report", null, "Copy the last report to the clipboard.");
    }

    /// <summary> Text of the last report, which is what the copy button hands to the clipboard.</summary>
    public string LastReport => _text.LastReport;

    /// <summary> Whether a results table owns the report slot and F2 must leave the remembered live-report state alone. </summary>
    public bool IsSuppressed => _isSuppressed;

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
        _text.Visible = _isShown && !_isSuppressed;
    }
}
