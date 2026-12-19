using GdUnit4;
using Godot;
using System.Threading.Tasks;
using VerletRope4.Benchmark.Report.Styling;
using VerletRope4.Tests.Unit.Harness;
using static GdUnit4.Assertions;

namespace VerletRope4.Tests.Unit;

/// <summary> The fitted metrics both benchmark windows share and the way display settings move them. </summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class BenchmarkLayoutTest
{
    [TestCase]
    public void EverySupportedDisplayFitsBothWindowsInsideTheViewport()
    {
        var settings = new[]
        {
            (FontSize: 10, ReferenceWidth: 1536),
            (FontSize: 10, ReferenceWidth: 3840),
            (FontSize: 20, ReferenceWidth: 1536),
            (FontSize: 20, ReferenceWidth: 3840),
            (FontSize: 20, ReferenceWidth: 1024),
            (FontSize: 48, ReferenceWidth: 640)
        };
        var viewports = new[]
        {
            new Vector2(800.0f, 648.0f),
            new Vector2(1152.0f, 648.0f),
            new Vector2(1920.0f, 1080.0f),
            new Vector2(2560.0f, 1440.0f)
        };

        foreach (var viewport in viewports)
        {
            foreach (var (fontSize, referenceWidth) in settings)
            {
                var layout = RopeBenchmarkTheme.MeasureLayout(fontSize, referenceWidth, viewport);
                var context = $"font {fontSize} at reference width {referenceWidth} in a {viewport.X}x{viewport.Y} viewport";

                AssertThat(layout.FontSize).AppendFailureMessage(context).IsGreaterEqual(1);
                AssertThat(layout.LayoutMargin).AppendFailureMessage(context).IsGreaterEqual(0);
                AssertThat(layout.LayoutSettingsWidth).AppendFailureMessage(context).IsGreater(0.0f);
                AssertThat(layout.LayoutReportWidth).AppendFailureMessage(context).IsGreater(0.0f);
                AssertThat(layout.SettingsLeft).AppendFailureMessage(context).IsGreaterEqual(layout.LayoutMargin);
                AssertThat(layout.ReportLeft - (layout.SettingsLeft + layout.LayoutSettingsWidth)).AppendFailureMessage(context).IsGreaterEqual(layout.LayoutMargin);
                AssertThat(layout.ReportLeft + layout.LayoutReportWidth).AppendFailureMessage(context).IsLessEqual(viewport.X);
                AssertThat(layout.LayoutMargin + RopeBenchmarkTheme.WindowHeight(viewport, layout.LayoutMargin) + layout.LayoutMargin)
                    .AppendFailureMessage(context).IsEqualApprox(viewport.Y, 0.0001f);
            }
        }
    }

    [TestCase]
    public void ADenseDisplaySettingIsCappedToTheDefaultFit()
    {
        var viewport = new Vector2(1152.0f, 648.0f);
        var defaults = RopeBenchmarkTheme.MeasureLayout(RopeBenchmarkTheme.DefaultFontSize, 1536, viewport);
        var dense = RopeBenchmarkTheme.MeasureLayout(RopeBenchmarkTheme.DefaultFontSize, 1024, viewport);

        AssertThat(dense.FontSize).IsEqual(defaults.FontSize);
        AssertThat(dense.LayoutMargin).IsEqual(defaults.LayoutMargin);
        AssertThat(dense.Padding).IsEqual(defaults.Padding);
        AssertThat(dense.SettingsLeft).IsEqual(defaults.SettingsLeft);
        AssertThat(dense.ReportLeft).IsEqual(defaults.ReportLeft);
        AssertThat(RopeBenchmarkTheme.RequestedFontSize(10, 1536, viewport)).IsEqual(RopeBenchmarkTheme.MinFontSize);
        AssertThat(RopeBenchmarkTheme.RequestedFontSize(20, 1536, viewport)).IsEqual(15);
        AssertThat(RopeBenchmarkTheme.RequestedFontSize(20, 3840, viewport)).IsEqual(RopeBenchmarkTheme.MinFontSize);
    }

    [TestCase]
    public void TheMinimumViewportWidthIsTheFittedPairPlusItsOuterMargins()
    {
        var viewport = new Vector2(1152.0f, 648.0f);
        var layout = RopeBenchmarkTheme.LayoutForFont(RopeBenchmarkTheme.MinFontSize, RopeBenchmarkTheme.MinFontSize, viewport);
        var expectedWidth = Mathf.CeilToInt(layout.LayoutMargin + layout.LayoutSettingsWidth + layout.LayoutMargin + layout.LayoutReportWidth);

        AssertThat(RopeBenchmarkTheme.MinimumViewportWidth()).IsEqual(expectedWidth);

        var narrow = new Vector2(expectedWidth, viewport.Y);
        var fitted = RopeBenchmarkTheme.MeasureLayout(RopeBenchmarkTheme.MinFontSize, RopeBenchmarkTheme.MinFontSize, narrow);

        AssertThat(fitted.SettingsLeft).IsGreaterEqual(fitted.LayoutMargin);
        AssertThat(fitted.ReportLeft - (fitted.SettingsLeft + fitted.LayoutSettingsWidth)).IsGreaterEqual(fitted.LayoutMargin);
        AssertThat(fitted.ReportLeft + fitted.LayoutReportWidth).IsLessEqual(narrow.X);
    }

    [TestCase]
    public async Task ApplyingDisplaySettingsRefitsEveryWindow()
    {
        var root = await BenchmarkFixtures.LoadBenchmarkAsync();
        var rows = root.GetNode("Settings/Panel/Window/Scroll/Rows");
        var fontSize = rows.GetNode<SpinBox>("Font size");
        var referenceWidth = rows.GetNode<SpinBox>("Ref width");
        var apply = root.GetNode<BaseButton>("Settings/Panel/Window/Footer/Apply");
        var settings = root.GetNode<Control>("Settings/Panel");
        var report = root.GetNode<Control>("Hud/Report");
        var results = root.GetNode<Control>("Settings/Results");
        var viewport = root.GetViewport().GetVisibleRect().Size;

        AssertThat(fontSize.MinValue).IsEqual(10.0);
        AssertThat(fontSize.MaxValue).IsEqual(20.0);
        AssertThat(referenceWidth.MinValue).IsEqual(1536.0);
        AssertThat(referenceWidth.MaxValue).IsEqual(3840.0);

        fontSize.Value = 10;
        apply.EmitSignal(BaseButton.SignalName.Pressed);
        await WaitFramesAsync(root, 2);

        var compactFont = settings.GetThemeDefaultFontSize();
        AssertThat(report.GetThemeDefaultFontSize()).IsEqual(compactFont);
        AssertThat(results.GetThemeDefaultFontSize()).IsEqual(compactFont);
        AssertThat(compactFont).IsLessEqual(RopeBenchmarkTheme.RequestedFontSize(10, 1536, viewport));
        AssertRectsFit(settings, report, viewport);

        fontSize.Value = 20;
        referenceWidth.Value = 1536;
        apply.EmitSignal(BaseButton.SignalName.Pressed);
        await WaitFramesAsync(root, 2);

        var sparseFont = settings.GetThemeDefaultFontSize();
        AssertThat(report.GetThemeDefaultFontSize()).IsEqual(sparseFont);
        AssertThat(results.GetThemeDefaultFontSize()).IsEqual(sparseFont);
        AssertThat(sparseFont).IsGreaterEqual(compactFont);
        AssertThat(sparseFont).IsLessEqual(RopeBenchmarkTheme.RequestedFontSize(20, 1536, viewport));
        AssertRectsFit(settings, report, viewport);
    }

    #region Utility

    private static void AssertRectsFit(Control settings, Control report, Vector2 viewport)
    {
        var settingsRect = settings.GetGlobalRect();
        var reportRect = report.GetGlobalRect();

        AssertThat(settingsRect.End.X).AppendFailureMessage(
            $"settings {settingsRect}, minimum {settings.GetCombinedMinimumSize()}; report {reportRect}, minimum {report.GetCombinedMinimumSize()}"
        ).IsLess(reportRect.Position.X);
        AssertThat(reportRect.End.X).IsLessEqual(viewport.X);
        AssertThat(settingsRect.Position.Y).IsEqual(reportRect.Position.Y);
    }

    private static async Task WaitFramesAsync(Node node, int frames)
    {
        for (var frame = 0; frame < frames; frame++)
        {
            await node.ToSignal(node.GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    #endregion
}
