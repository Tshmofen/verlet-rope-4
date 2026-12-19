using Godot;
using System;
using System.Collections.Generic;
using VerletRope4.Benchmark.Measurement.Cases;
using VerletRope4.Benchmark.Measurement.Comparisons;
using VerletRope4.Benchmark.Report.Styling;
using VerletRope4.Benchmark.Report.Text;

namespace VerletRope4.Benchmark.Report.View;

/// <summary> A window for the latest sweep or comparison results. </summary>
internal sealed class RopeBenchmarkResultsView
{
    private readonly RopeBenchmarkTextWindow _text;
    private readonly Action<bool> _visibilityChanged;

    public RopeBenchmarkResultsView(Node owner, Action<bool> visibilityChanged)
    {
        _visibilityChanged = visibilityChanged;
        _text = new RopeBenchmarkTextWindow(owner, "Results", "Sweep results", "Copy these results to the clipboard.");
        var closeButton = new Button
        {
            Name = "Close",
            Text = "Close",
            TooltipText = "Close the results and return to the live report."
        };

        closeButton.Pressed += Close;
        _text.AddAction(closeButton);
        _text.Visible = false;
    }

    /// <summary> Plain text of the displayed result. </summary>
    public string LastReport => _text.LastReport;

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
        if (string.IsNullOrEmpty(_text.LastReport))
        {
            return;
        }

        SetVisible(true);
    }

    public void Close()
    {
        SetVisible(false);
    }

    public void Fit(RopeBenchmarkTheme.WindowLayout layout)
    {
        _text.ApplyLayout(layout);
    }

    public void UpdateCopyFeedback(double delta)
    {
        _text.UpdateCopyFeedback(delta);
    }

    private void Show(List<(string Plain, string Rich)> lines, string caption)
    {
        _text.SetCaption(caption);
        _text.Show(lines);
        SetVisible(true);
    }

    private void SetVisible(bool visible)
    {
        if (_text.Visible == visible)
        {
            return;
        }

        _text.Visible = visible;
        _visibilityChanged?.Invoke(visible);
    }
}
