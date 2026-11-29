using Godot;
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
        return new StyleBoxFlat { BgColor = new Color(0.0f, 0.0f, 0.0f, 0.55f) };
    }

    public static RichTextLabel CreateLabel()
    {
        var label = new RichTextLabel
        {
            Name = "Text",
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            AutowrapMode = TextServer.AutowrapMode.Off,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };

        label.AddThemeFontOverride("normal_font", new SystemFont { FontNames = ["Consolas", "DejaVu Sans Mono", "Menlo"] });
        label.AddThemeColorOverride("default_color", Colors.White);

        return label;
    }

    public static int ScaleFontSize(int fontSize, int referenceWidth, Vector2 viewportSize)
    {
        return Mathf.Max(MinFontSize, Mathf.RoundToInt(fontSize * Mathf.Min(viewportSize.X / Mathf.Max(1, referenceWidth), MaxScale)));
    }

    /// <summary> Sizes the font and the panel padding from the window and returns the margin the panel sits at. </summary>
    public static int FitToWindow(RichTextLabel label, StyleBoxFlat style, int fontSize, int referenceWidth, Vector2 viewportSize)
    {
        var scaledFontSize = ScaleFontSize(fontSize, referenceWidth, viewportSize);
        var margin = Mathf.RoundToInt(Margin * scaledFontSize / (float)fontSize);
        var padding = margin / 2;

        label.AddThemeFontSizeOverride("normal_font_size", scaledFontSize);
        style.ContentMarginLeft = padding;
        style.ContentMarginRight = padding;
        style.ContentMarginTop = padding;
        style.ContentMarginBottom = padding;
        FitHeight(label, viewportSize.Y - (2 * margin) - (2 * padding));

        return margin;
    }

    /// <summary>
    /// Takes the height of the text, or the height it is given once that is taller, which is when the label scrolls rather
    /// than drawing its last rows past the edge of the window.
    /// </summary>
    private static void FitHeight(RichTextLabel label, float height)
    {
        var contentSize = new Vector2(label.GetContentWidth(), label.GetContentHeight());
        label.CustomMinimumSize = Vector2.Zero;
        label.FitContent = true;
        label.ScrollActive = false;

        if (contentSize.Y <= height)
        {
            return;
        }

        label.CustomMinimumSize = new Vector2(contentSize.X, height);
        label.FitContent = false;
        label.ScrollActive = true;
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
