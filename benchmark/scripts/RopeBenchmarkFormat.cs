using Godot;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace VerletRope4.Benchmark;

public static partial class RopeBenchmarkFormat
{
    private const int LabelWidth = 8;
    public const int Margin = 16;
    private const int MinFontSize = 10;
    private const int NameWidth = 15;
    private const int ShareWidth = 7;
    private const int ValueWidth = 8;
    private const float MaxScale = 3.0f;

    // Column budgets rather than content widths, so a window keeps its size when the numbers in it gain a digit.
    private const int SettingsLabelColumns = 12;
    private const int ReportColumns = 90;
    private const int SettingsColumns = 38;

    // The scroll container draws the vertical scrollbar beside its child, so the settings budget carries that width as well;
    // without it the panel's own minimum wins the layout with a width the pair of windows knows nothing about.
    private const int ScrollBarWidth = 8;

    private static readonly SystemFont ConsoleFont = new() { FontNames = ["Consolas", "DejaVu Sans Mono", "Menlo"] };

    private const string CountColor = "#8ce99a";
    private const string EnumColor = "#ffa9c9";
    private const string HeaderColor = "#7d8792";
    private const string IdleColor = "#78828c";
    private const string IdleValue = "n/a";
    private const string NoteColor = "#a9b2bb";
    private const string ShareColor = "#ffc861";
    private const string TitleColor = "#c4b0ff";
    private const string ValueColor = "#7cd0ff";

    [GeneratedRegex(@"\[/?color[^]]*\]", RegexOptions.CultureInvariant)]
    private static partial Regex ColorTag();

    #region Window

    public static StyleBoxFlat CreatePanelStyle()
    {
        return new StyleBoxFlat { BgColor = new Color(0.0f, 0.0f, 0.0f, 0.75f) };
    }

    /// <summary> Theme both windows draw with, which is what keeps their captions, titles and controls in step. </summary>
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

    /// <summary> Caption above a window, in the colour the report paints its own headline in. </summary>
    public static Label CreateCaption(string text)
    {
        var label = new Label { Text = text };
        label.AddThemeColorOverride("font_color", new Color(HeaderColor));

        return label;
    }

    /// <summary> Title above a group of rows, in the colour the report paints its row titles in. </summary>
    public static Label CreateSectionTitle(string text)
    {
        var label = new Label { Text = text };
        label.AddThemeColorOverride("font_color", new Color(TitleColor));

        return label;
    }

    /// <summary> Line the report writes its notes in, used for whatever a window has to say outside its rows. </summary>
    public static Label CreateHint(string text)
    {
        var label = new Label { Text = text, VerticalAlignment = VerticalAlignment.Center, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        label.AddThemeColorOverride("font_color", new Color(NoteColor));

        return label;
    }

    /// <summary> Input box of a window, dark enough to sit on its background; the window insets it so a value is not on its edge. </summary>
    public static StyleBoxFlat CreateInputStyle()
    {
        return new StyleBoxFlat { BgColor = new Color(0.0f, 0.0f, 0.0f, 0.35f) };
    }

    public static int ScaleFontSize(int fontSize, int referenceWidth, Vector2 viewportSize)
    {
        return Mathf.Max(MinFontSize, Mathf.RoundToInt(fontSize * Mathf.Min(viewportSize.X / Mathf.Max(1, referenceWidth), MaxScale)));
    }

    /// <summary>
    /// Font size, margin and padding every window draws with. Both windows measure themselves here, so their tops, bottoms
    /// and text sizes stay in step whatever the viewport is resized to.
    /// </summary>
    public static (int FontSize, int Margin, int Padding) MeasureWindow(int fontSize, int referenceWidth, Vector2 viewportSize)
    {
        var scaledFontSize = ScaleFontSize(fontSize, referenceWidth, viewportSize);
        var margin = Mathf.RoundToInt(Margin * scaledFontSize / (float)fontSize);

        return (scaledFontSize, margin, margin / 2);
    }

    /// <summary> Height of a window between the margins, which both windows fill so neither ends where the other does not. </summary>
    public static float WindowHeight(Vector2 viewportSize, int margin)
    {
        return Mathf.Max(0.0f, viewportSize.Y - (2 * margin));
    }

    /// <summary> Outer width of the settings window, its padding included, which is what its container sizes itself to. </summary>
    public static float SettingsWidth(int fontSize, int padding)
    {
        return TextWidth(SettingsColumns, fontSize) + (2 * padding) + ScrollBarWidth;
    }

    /// <summary> Outer width of the report window, its padding included, which is what its container sizes itself to. </summary>
    public static float ReportWidth(int fontSize, int padding)
    {
        return TextWidth(ReportColumns, fontSize) + (2 * padding);
    }

    /// <summary>
    /// Left edge of each window, which are centred together as one pair with a single margin between them. Both come out of the
    /// viewport and the two widths alone, so hiding either window leaves the other where it is.
    /// </summary>
    public static (float Settings, float Report) WindowLefts(float settingsWidth, float reportWidth, int margin, Vector2 viewportSize)
    {
        var left = Mathf.Max(margin, Mathf.Round((viewportSize.X - (settingsWidth + margin + reportWidth)) * 0.5f));

        return (left, left + settingsWidth + margin);
    }

    /// <summary> Width of the settings label column, which is the same in every row so the controls line up. </summary>
    public static float RowLabelWidth(int fontSize)
    {
        return TextWidth(SettingsLabelColumns, fontSize);
    }

    /// <summary> Sizes the report window from the shared metrics and returns the top margin and left edge it sits at. </summary>
    public static (int Margin, float Left) FitReport(RichTextLabel label, StyleBoxFlat style, int fontSize, int referenceWidth, Vector2 viewportSize)
    {
        var (scaledFontSize, margin, padding) = MeasureWindow(fontSize, referenceWidth, viewportSize);
        var innerHeight = Mathf.Max(0.0f, WindowHeight(viewportSize, margin) - (2 * padding));

        label.AddThemeFontSizeOverride("normal_font_size", scaledFontSize);
        label.CustomMinimumSize = new Vector2(TextWidth(ReportColumns, scaledFontSize), innerHeight);
        label.ScrollActive = label.GetContentHeight() > innerHeight;
        style.SetContentMarginAll(padding);

        var (_, left) = WindowLefts(SettingsWidth(scaledFontSize, padding), ReportWidth(scaledFontSize, padding), margin, viewportSize);

        return (margin, left);
    }

    /// <summary> Width of a fixed column count in the shared font, which is how a window gets a width of its own. </summary>
    private static float TextWidth(int columns, int fontSize)
    {
        return ConsoleFont.GetStringSize(new string('0', Mathf.Max(1, columns)), HorizontalAlignment.Left, -1, fontSize).X;
    }

    #endregion

    #region Lines

    public static void AddText(List<(string Plain, string Rich)> lines, string line, string note = null)
    {
        var rich = note == null ? line : $"{line}   {Mark(note, NoteColor)}";

        lines.Add((Unmark(rich).TrimEnd(), rich.TrimEnd()));
    }

    public static void AddRow(List<(string Plain, string Rich)> lines, string label, string values, string note = null)
    {
        AddText(lines, $"{Title(label, LabelWidth)}{values}", note);
    }

    public static void AddTreeRow(List<(string Plain, string Rich)> lines, int depth, string name, double microseconds, double total, string note = null)
    {
        AddText(lines, Row(depth, name, Cell(microseconds.ToString("F1"), ValueWidth, ValueColor), Cell(FormatShare(microseconds, total), ShareWidth, ShareColor)), note);
    }

    public static void AddIdleRow(List<(string Plain, string Rich)> lines, int depth, string name)
    {
        AddText(lines, Row(depth, name, Cell(IdleValue, ValueWidth, IdleColor), Cell(string.Empty, ShareWidth, ShareColor)));
    }

    public static void AddColumnHeader(List<(string Plain, string Rich)> lines, string valueUnit, string shareUnit)
    {
        AddText(lines, Row(1, string.Empty, Cell($"{valueUnit}  {shareUnit}", ValueWidth + ShareWidth + 2, TitleColor), string.Empty));
    }

    #endregion

    #region Marks

    public static string Header(string text)
    {
        return Mark(text, HeaderColor);
    }

    public static string Title(string text)
    {
        return Mark(text, TitleColor);
    }

    public static string Choice(string text)
    {
        return Mark(text, EnumColor);
    }

    public static string Value(double value, string format)
    {
        return Mark(value.ToString(format));
    }

    public static string Count(long value)
    {
        return Mark(value.ToString(), CountColor);
    }

    public static string Share(double value, double total)
    {
        return Mark(FormatShare(value, total), ShareColor);
    }

    #endregion

    #region Utility

    private static string Row(int depth, string name, string value, string share)
    {
        return $"{new string(' ', depth * 2)}{Title(name, NameWidth)}{value}{share}";
    }

    private static string Cell(string text, int width, string color)
    {
        return Mark(text.PadLeft(width), color);
    }

    private static string Title(string text, int width)
    {
        return Mark(text.PadRight(width), TitleColor);
    }

    private static string Mark(string text, string color = ValueColor)
    {
        return $"[color={color}]{text}[/color]";
    }

    private static string FormatShare(double value, double total)
    {
        var share = total > 0.0 ? value / total * 100.0 : 0.0;
        return $"{share:F1}%";
    }

    private static string Unmark(string line)
    {
        return ColorTag().Replace(line, string.Empty);
    }

    #endregion
}
