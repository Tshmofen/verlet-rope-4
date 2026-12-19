using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using VerletRope4.Benchmark.Measurement.Statistics;

namespace VerletRope4.Benchmark.Report.Styling;

/// <summary> The report as text: fixed-width cells, the rows they are grouped into, and the colour that says what a span is. </summary>
public static partial class RopeBenchmarkFormat
{
    private const int LabelWidth = 9;
    private const int NameWidth = 15;
    private const int ShareWidth = 7;
    private const int ValueWidth = 8;

    private const int TreeIndent = 2;
    private const int NoteGap = 3;
    private const int CellGap = 2;
    private const string IdleValue = "n/a";

    [GeneratedRegex(@"\[/?color[^]]*\]", RegexOptions.CultureInvariant)]
    private static partial Regex ColorTag();

    #region Lines

    public static void AddText(List<(string Plain, string Rich)> lines, string line, string note = null)
    {
        var rich = note == null ? line : $"{line}{new string(' ', NoteGap)}{Mark(note, RopeBenchmarkTheme.NoteColor)}";

        lines.Add((Unmark(rich).TrimEnd(), rich.TrimEnd()));
    }

    public static void AddRow(List<(string Plain, string Rich)> lines, string label, string values, string note = null)
    {
        AddText(lines, $"{NameCell(label, LabelWidth)}{values}", note);
    }

    public static void AddSpreadRow(List<(string Plain, string Rich)> lines, string label, RopeBenchmarkSpread spread, string format, string unit, string tail)
    {
        AddRow(
            lines,
            label,
            $"Mean {Value(spread.Mean, format)} {unit} | p50 {Value(spread.P50, format)} {unit} | "
            + $"p95 {Value(spread.P95, format)} {unit} | p99 {Value(spread.P99, format)} {unit} | {tail}"
        );
    }

    public static void AddTreeRow(List<(string Plain, string Rich)> lines, int depth, string name, double microseconds, double total, string note = null)
    {
        AddText(lines, Row(depth, name, Cell(microseconds.ToString("F1", CultureInfo.InvariantCulture), ValueWidth, RopeBenchmarkTheme.ValueColor), Cell(FormatShare(microseconds, total), ShareWidth, RopeBenchmarkTheme.ShareColor)), note);
    }

    public static void AddIdleRow(List<(string Plain, string Rich)> lines, int depth, string name)
    {
        AddText(lines, Row(depth, name, Cell(IdleValue, ValueWidth, RopeBenchmarkTheme.IdleColor), Cell(string.Empty, ShareWidth, RopeBenchmarkTheme.ShareColor)));
    }

    public static void AddColumnHeader(List<(string Plain, string Rich)> lines, string valueUnit, string shareUnit)
    {
        AddText(lines, Row(1, string.Empty, Cell($"{valueUnit}  {shareUnit}", ValueWidth + ShareWidth + CellGap, RopeBenchmarkTheme.TitleColor), string.Empty));
    }

    #endregion

    #region Marks

    public static string Header(string text)
    {
        return Mark(text, RopeBenchmarkTheme.HeaderColor);
    }

    public static string Title(string text)
    {
        return Mark(text, RopeBenchmarkTheme.TitleColor);
    }

    public static string Choice(string text)
    {
        return Mark(text, RopeBenchmarkTheme.EnumColor);
    }

    public static string Value(double value, string format)
    {
        return Mark(value.ToString(format, CultureInfo.InvariantCulture));
    }

    public static string Count(long value)
    {
        return Mark(value.ToString(CultureInfo.InvariantCulture), RopeBenchmarkTheme.CountColor);
    }

    public static string Share(double value, double total)
    {
        return Mark(FormatShare(value, total), RopeBenchmarkTheme.ShareColor);
    }

    #endregion

    #region Utility

    private static string Row(int depth, string name, string value, string share)
    {
        return $"{new string(' ', depth * TreeIndent)}{NameCell(name, NameWidth)}{value}{share}";
    }

    private static string Cell(string text, int width, string color)
    {
        return Mark(text.PadLeft(width), color);
    }

    private static string NameCell(string text, int width)
    {
        return Mark(text.PadRight(width), RopeBenchmarkTheme.TitleColor);
    }

    private static string Mark(string text, string color = RopeBenchmarkTheme.ValueColor)
    {
        return $"[color={color}]{text}[/color]";
    }

    private static string FormatShare(double value, double total)
    {
        var share = total > 0.0 ? value / total * 100.0 : 0.0;

        return $"{share.ToString("F1", CultureInfo.InvariantCulture)}%";
    }

    private static string Unmark(string line)
    {
        return ColorTag().Replace(line, string.Empty);
    }

    #endregion
}
