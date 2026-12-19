using Godot;

namespace VerletRope4.Benchmark.Report.Styling;

/// <summary>
/// Font, colours, styles and the metrics the settings panel and both text windows are laid out with, so their tops, bottoms
/// and text sizes stay in step whatever the viewport is resized to.
/// </summary>
public static class RopeBenchmarkTheme
{
    public const int DefaultFontSize = 20;
    public const int Margin = 16;

    public const string CountColor = "#8ce99a";
    public const string EnumColor = "#ffa9c9";
    public const string HeaderColor = "#7d8792";
    public const string IdleColor = "#78828c";
    public const string NoteColor = "#a9b2bb";
    public const string ShareColor = "#ffc861";
    public const string TitleColor = "#c4b0ff";
    public const string ValueColor = "#7cd0ff";

    // Column budgets
    private const int ReportColumns = 90;
    // One spare column keeps the budget above the minimum widths of the controls at small font sizes.
    private const int SettingsColumns = 39;
    private const int SettingsLabelColumns = 12;

    // The scroll container draws the vertical scrollbar beside its child, so the settings budget carries that width as well;
    // without it the panel's own minimum wins the layout with a width the pair of windows knows nothing about.
    private const int ScrollBarWidth = 8;

    private const int PaddingPerMargin = 2;
    // Normal floor for the display scale; fitting goes lower only when a narrow viewport or measured controls still cannot fit.
    public const int MinFontSize = 10;
    private const float MaxScale = 3.0f;

    private static readonly SystemFont ConsoleFont = new() { FontNames = ["Consolas", "DejaVu Sans Mono", "Menlo"] };
    private static readonly Color PanelBackground = new(0.0f, 0.0f, 0.0f, 0.75f);
    private static readonly Color InputBackground = new(0.0f, 0.0f, 0.0f, 0.35f);

    #region Window

    public static StyleBoxFlat CreatePanelStyle()
    {
        return new StyleBoxFlat { BgColor = PanelBackground };
    }

    public static Theme CreateTheme(int fontSize)
    {
        return new Theme { DefaultFont = ConsoleFont, DefaultFontSize = fontSize };
    }

    public static RichTextLabel CreateLabel()
    {
        var label = new RichTextLabel
        {
            Name = "Text",
            BbcodeEnabled = true,
            FitContent = false,
            ScrollActive = false,
            AutowrapMode = TextServer.AutowrapMode.Off,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };

        label.AddThemeFontOverride("normal_font", ConsoleFont);
        label.AddThemeColorOverride("default_color", Colors.White);

        return label;
    }

    public static Label CreateCaption(string text)
    {
        var label = new Label { Text = text };
        label.AddThemeColorOverride("font_color", new Color(HeaderColor));
        return label;
    }

    public static Label CreateSectionTitle(string text)
    {
        var label = new Label { Text = text };
        label.AddThemeColorOverride("font_color", new Color(TitleColor));
        return label;
    }

    public static Label CreateHint(string text)
    {
        var label = new Label { Text = text, VerticalAlignment = VerticalAlignment.Center, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        label.AddThemeColorOverride("font_color", new Color(NoteColor));
        return label;
    }

    public static StyleBoxFlat CreateInputStyle()
    {
        return new StyleBoxFlat { BgColor = InputBackground };
    }

    public static StyleBoxFlat CreateProgressStyle()
    {
        return new StyleBoxFlat { BgColor = new Color(TitleColor) };
    }

    #endregion

    #region Layout

    /// <summary> The fitted metrics and positions the settings panel and the report share.</summary>
    public readonly record struct WindowLayout(
        int FontSize,
        int Margin,
        int Padding,
        float SettingsWidth,
        float ReportWidth,
        float SettingsLeft,
        float ReportLeft
    );

    /// <summary> Font size the display settings ask for at this viewport, before fitting the pair to the available width.</summary>
    public static int RequestedFontSize(int fontSize, int referenceWidth, Vector2 viewportSize)
    {
        fontSize = Mathf.Max(1, fontSize);

        return DesiredFontSize(fontSize, referenceWidth, viewportSize.X);
    }

    /// <summary>
    /// Computes the settings panel and the text slot from one scale. The requested font is scaled to the viewport and reduced
    /// until the pair fits, normally not below <see cref="MinFontSize"/>; a narrow viewport can still go smaller.
    /// </summary>
    public static WindowLayout MeasureLayout(int fontSize, int referenceWidth, Vector2 viewportSize)
    {
        fontSize = Mathf.Max(1, fontSize);
        var desiredFontSize = DesiredFontSize(fontSize, referenceWidth, viewportSize.X);
        var fittedFontSize = FittedFontSize(desiredFontSize, fontSize, viewportSize.X);

        return LayoutForFont(fittedFontSize, fontSize, viewportSize);
    }

    /// <summary>
    /// Places the pair for a chosen effective font. A settings minimum wider than the text budget is reserved instead, and
    /// the caller uses that to fit against the controls' measured minimum rather than an estimate.
    /// </summary>
    public static WindowLayout LayoutForFont(
        int fittedFontSize, int requestedFontSize, Vector2 viewportSize, float settingsMinimumWidth = 0.0f
    )
    {
        fittedFontSize = Mathf.Max(1, fittedFontSize);
        var margin = MarginForFont(fittedFontSize, requestedFontSize);
        var padding = margin / PaddingPerMargin;
        var settingsWidth = Mathf.Max(SettingsWidth(fittedFontSize, padding), settingsMinimumWidth);
        var reportWidth = ReportWidth(fittedFontSize, padding);
        var (settingsLeft, reportLeft) = WindowLefts(settingsWidth, reportWidth, margin, viewportSize);

        return new WindowLayout(fittedFontSize, margin, padding, settingsWidth, reportWidth, settingsLeft, reportLeft);
    }

    /// <summary> Narrowest viewport the pair fits at the normal minimum font, which a windowed benchmark enforces.</summary>
    public static int MinimumViewportWidth()
    {
        var margin = MarginForFont(MinFontSize, MinFontSize);
        var padding = margin / PaddingPerMargin;
        var width = margin + SettingsWidth(MinFontSize, padding) + margin + ReportWidth(MinFontSize, padding);

        return Mathf.CeilToInt(width);
    }

    public static float WindowHeight(Vector2 viewportSize, int margin)
    {
        return Mathf.Max(0.0f, viewportSize.Y - (2 * margin));
    }

    public static float SettingsWidth(int fontSize, int padding)
    {
        return TextWidth(SettingsColumns, fontSize) + (2 * padding) + ScrollBarWidth;
    }

    public static float ReportWidth(int fontSize, int padding)
    {
        return TextWidth(ReportColumns, fontSize) + (2 * padding);
    }

    public static (float Settings, float Report) WindowLefts(float settingsWidth, float reportWidth, int margin, Vector2 viewportSize)
    {
        var left = Mathf.Max(margin, Mathf.Round((viewportSize.X - (settingsWidth + margin + reportWidth)) * 0.5f));

        return (left, left + settingsWidth + margin);
    }

    public static float RowLabelWidth(int fontSize)
    {
        return TextWidth(SettingsLabelColumns, fontSize);
    }

    public static float ControlHeight(int fontSize, int padding)
    {
        return ConsoleFont.GetHeight(fontSize) + (2 * padding);
    }

    /// <summary> Gap between a row of a window and the one under it, which is the padding halved but never zero. </summary>
    public static int RowGap(int padding)
    {
        return Mathf.Max(1, padding / 2);
    }

    /// <summary>
    /// Sizes the report text from a fitted layout. The label is measured against the box less the footer row the copy
    /// button draws in and, for a captioned table, its caption, so neither pushes the text past the shared height.
    /// </summary>
    public static void FitReport(
        RichTextLabel label, StyleBoxFlat style, WindowLayout layout, Vector2 viewportSize, bool hasCaption = false
    )
    {
        var scaledFontSize = layout.FontSize;
        var margin = layout.Margin;
        var padding = layout.Padding;
        var gap = RowGap(padding);
        var footerHeight = ControlHeight(scaledFontSize, padding) + gap;
        var captionHeight = hasCaption ? ConsoleFont.GetHeight(scaledFontSize) + gap : 0.0f;
        var innerHeight = Mathf.Max(0.0f, WindowHeight(viewportSize, margin) - (2 * padding) - footerHeight - captionHeight);

        label.AddThemeFontSizeOverride("normal_font_size", scaledFontSize);
        label.CustomMinimumSize = new Vector2(TextWidth(ReportColumns, scaledFontSize), innerHeight);
        label.ScrollActive = label.GetContentHeight() > innerHeight;
        style.SetContentMarginAll(padding);
    }

    private static int DesiredFontSize(int fontSize, int referenceWidth, float viewportWidth)
    {
        return Mathf.Max(MinFontSize, Mathf.RoundToInt(fontSize * Mathf.Min(viewportWidth / Mathf.Max(1, referenceWidth), MaxScale)));
    }

    private static int FittedFontSize(int desiredFontSize, int requestedFontSize, float viewportWidth)
    {
        for (var fontSize = desiredFontSize; fontSize > 1; fontSize--)
        {
            var layout = LayoutForFont(fontSize, requestedFontSize, new Vector2(viewportWidth, 0.0f));

            if (layout.ReportLeft + layout.ReportWidth <= viewportWidth)
            {
                return fontSize;
            }
        }

        return 1;
    }

    private static int MarginForFont(int fontSize, int requestedFontSize)
    {
        return Mathf.RoundToInt(Margin * fontSize / (float)Mathf.Max(1, requestedFontSize));
    }

    private static float TextWidth(int columns, int fontSize)
    {
        return ConsoleFont.GetStringSize(new string('0', Mathf.Max(1, columns)), HorizontalAlignment.Left, -1, fontSize).X;
    }

    #endregion
}
