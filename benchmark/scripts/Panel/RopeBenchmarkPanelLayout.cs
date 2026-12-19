using Godot;
using VerletRope4.Benchmark.Report.Styling;
using VerletRope4.Benchmark.Report.View;

namespace VerletRope4.Benchmark.Panel;

/// <summary> Fits the settings panel to the viewport, including the measured control minimum that can force a smaller font. </summary>
internal sealed class RopeBenchmarkPanelLayout(
    RopeBenchmarkWindow panel,
    GridContainer grid,
    RopeBenchmarkRows rows,
    ProgressBar progressBar
)
{
    /// <summary>
    /// The controls' own minimum width can exceed the text budget, especially under fallback fonts, so after each candidate
    /// is applied that measured width is reserved and the font is reduced until both windows and their gaps fit.
    /// </summary>
    public RopeBenchmarkTheme.WindowLayout Fit(int requestedFontSize, int referenceWidth, Vector2 viewportSize)
    {
        var candidate = RopeBenchmarkTheme.RequestedFontSize(requestedFontSize, referenceWidth, viewportSize);
        while (true)
        {
            var spacing = RopeBenchmarkTheme.LayoutForFont(candidate, requestedFontSize, viewportSize);
            ApplyTypography(spacing);
            panel.Panel.CustomMinimumSize = new Vector2(0.0f, RopeBenchmarkTheme.WindowHeight(viewportSize, spacing.LayoutMargin));
            RefreshMinimumSizes(panel.Panel);
            var layout = RopeBenchmarkTheme.LayoutForFont(
                candidate, requestedFontSize, viewportSize, panel.Panel.GetCombinedMinimumSize().X
            );

            if (candidate > 1 && layout.ReportLeft + layout.LayoutReportWidth > viewportSize.X)
            {
                candidate--;
                continue;
            }

            ApplyTypography(layout);
            panel.Panel.CustomMinimumSize = new Vector2(layout.LayoutSettingsWidth, RopeBenchmarkTheme.WindowHeight(viewportSize, layout.LayoutMargin));
            panel.Place(layout.SettingsLeft, layout.LayoutMargin);
            return layout;
        }
    }

    private void ApplyTypography(RopeBenchmarkTheme.WindowLayout layout)
    {
        panel.Theme.DefaultFontSize = layout.FontSize;
        panel.Style.SetContentMarginAll(layout.Padding);
        progressBar.CustomMinimumSize = new Vector2(0.0f, RopeBenchmarkTheme.ControlHeight(layout.FontSize, layout.Padding));
        grid.AddThemeConstantOverride("h_separation", layout.Padding);
        grid.AddThemeConstantOverride("v_separation", RopeBenchmarkTheme.RowGap(layout.Padding));
        rows.Fit(layout.FontSize, layout.Padding);
    }

    /// <summary> Invalidates the controls' minimum-size caches bottom-up after their font and padding changed.</summary>
    private static void RefreshMinimumSizes(Node node)
    {
        foreach (var child in node.GetChildren())
        {
            RefreshMinimumSizes(child);
        }

        if (node is Control control)
        {
            control.UpdateMinimumSize();
        }
    }
}
