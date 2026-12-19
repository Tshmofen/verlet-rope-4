using System.Collections.Generic;
using System.Globalization;
using VerletRope4.Benchmark.Measurement.Cases;
using VerletRope4.Benchmark.Measurement.Comparisons;
using VerletRope4.Benchmark.Report.Styling;

namespace VerletRope4.Benchmark.Report.Text;

/// <summary> A complete or cancelled sweep, or a comparison, as fixed-width table rows and the plain text the copy button hands over.</summary>
public static class RopeBenchmarkResultsText
{
    private const int CellGap = 2;

    private const int SweepCaseWidth = 4;
    private const int SweepRopesWidth = 5;
    private const int SweepParticlesWidth = 9;
    private const int SweepReportsWidth = 7;
    private const int SweepStepMedianWidth = 8;
    private const int SweepStepP95Width = 8;
    private const int SweepFieldMedianWidth = 9;
    private const int SweepTickP95Width = 8;
    private const int SweepStepsWidth = 7;

    private const int ComparisonCaseWidth = 4;
    private const int ComparisonMetricWidth = 10;
    private const int ComparisonBaselineWidth = 12;
    private const int ComparisonCandidateWidth = 13;
    private const int ComparisonChangeWidth = 10;
    private const int ComparisonVerdictWidth = 20;

    public static string SweepSummary(RopeBenchmarkSweepResult result)
    {
        return result.IsComplete
            ? $"Sweep complete | {Cases(result.Cases.Count)}"
            : $"Sweep cancelled after {result.Cases.Count} of {result.TotalCases} cases";
    }

    public static string ComparisonSummary(RopeBenchmarkComparison comparison)
    {
        return $"Compare complete | {comparison.Cases.Count * 3} verdicts";
    }

    public static List<(string Plain, string Rich)> ComposeSweep(RopeBenchmarkSweepResult result)
    {
        var lines = new List<(string Plain, string Rich)>();
        RopeBenchmarkFormat.AddText(lines, RopeBenchmarkFormat.Title(SweepSummary(result)));
        RopeBenchmarkFormat.AddText(
            lines, RopeBenchmarkFormat.Header(DescribeGrid(result.RopeCounts, result.ParticleCounts, result.ReportsPerCase))
        );
        RopeBenchmarkFormat.AddText(lines, string.Empty);
        AddSweepHeader(lines);

        if (result.Cases.Count == 0)
        {
            RopeBenchmarkFormat.AddText(lines, Mark("No cases completed.", RopeBenchmarkTheme.NoteColor));
            return lines;
        }

        foreach (var summary in result.Cases)
        {
            AddSweepRow(lines, summary);
        }

        return lines;
    }

    public static List<(string Plain, string Rich)> ComposeComparison(RopeBenchmarkComparison comparison)
    {
        var lines = new List<(string Plain, string Rich)>();
        RopeBenchmarkFormat.AddText(lines, RopeBenchmarkFormat.Title(ComparisonSummary(comparison)));
        RopeBenchmarkFormat.AddText(
            lines,
            RopeBenchmarkFormat.Header(
                $"{comparison.RunsPerArm} runs per arm | {comparison.WindowsPerCase} windows per case | "
                + $"threshold {Number(comparison.ThresholdPercent)}%"
            )
        );
        RopeBenchmarkFormat.AddText(lines, string.Empty);
        AddComparisonHeader(lines);

        if (comparison.Cases.Count == 0)
        {
            RopeBenchmarkFormat.AddText(lines, Mark("No cases were compared.", RopeBenchmarkTheme.NoteColor));
            return lines;
        }

        foreach (var comparisonCase in comparison.Cases)
        {
            AddMetricRow(lines, comparisonCase.CaseNumber, "Step (us)", comparisonCase.Step);
            AddMetricRow(lines, comparisonCase.CaseNumber, "Field (ms)", comparisonCase.Field);
            AddMetricRow(lines, comparisonCase.CaseNumber, "Tick (ms)", comparisonCase.Tick);
        }

        return lines;
    }

    private static void AddSweepHeader(List<(string Plain, string Rich)> lines)
    {
        RopeBenchmarkFormat.AddText(
            lines,
            Row(
                Cell("Case", SweepCaseWidth, RopeBenchmarkTheme.TitleColor, true),
                Cell("Ropes", SweepRopesWidth, RopeBenchmarkTheme.TitleColor),
                Cell("Particles", SweepParticlesWidth, RopeBenchmarkTheme.TitleColor),
                Cell("Reports", SweepReportsWidth, RopeBenchmarkTheme.TitleColor),
                Cell("Step med", SweepStepMedianWidth, RopeBenchmarkTheme.TitleColor),
                Cell("Step p95", SweepStepP95Width, RopeBenchmarkTheme.TitleColor),
                Cell("Field med", SweepFieldMedianWidth, RopeBenchmarkTheme.TitleColor),
                Cell("Tick p95", SweepTickP95Width, RopeBenchmarkTheme.TitleColor),
                Cell("Steps", SweepStepsWidth, RopeBenchmarkTheme.TitleColor)
            )
        );
        RopeBenchmarkFormat.AddText(
            lines,
            Row(
                Cell(string.Empty, SweepCaseWidth, RopeBenchmarkTheme.HeaderColor, true),
                Cell(string.Empty, SweepRopesWidth, RopeBenchmarkTheme.HeaderColor),
                Cell(string.Empty, SweepParticlesWidth, RopeBenchmarkTheme.HeaderColor),
                Cell(string.Empty, SweepReportsWidth, RopeBenchmarkTheme.HeaderColor),
                Cell("us", SweepStepMedianWidth, RopeBenchmarkTheme.HeaderColor),
                Cell("us", SweepStepP95Width, RopeBenchmarkTheme.HeaderColor),
                Cell("ms", SweepFieldMedianWidth, RopeBenchmarkTheme.HeaderColor),
                Cell("ms", SweepTickP95Width, RopeBenchmarkTheme.HeaderColor),
                Cell(string.Empty, SweepStepsWidth, RopeBenchmarkTheme.HeaderColor)
            )
        );
    }

    private static void AddSweepRow(List<(string Plain, string Rich)> lines, RopeBenchmarkCaseSummary summary)
    {
        RopeBenchmarkFormat.AddText(
            lines,
            Row(
                Cell(summary.CaseNumber.ToString(CultureInfo.InvariantCulture), SweepCaseWidth, RopeBenchmarkTheme.ValueColor, true),
                Cell(summary.Ropes.ToString(CultureInfo.InvariantCulture), SweepRopesWidth, RopeBenchmarkTheme.CountColor),
                Cell(summary.Particles.ToString(CultureInfo.InvariantCulture), SweepParticlesWidth, RopeBenchmarkTheme.CountColor),
                Cell(summary.Reports.ToString(CultureInfo.InvariantCulture), SweepReportsWidth, RopeBenchmarkTheme.CountColor),
                Cell(Number(summary.Step.Median), SweepStepMedianWidth, RopeBenchmarkTheme.ValueColor),
                Cell(Number(summary.Step.P95), SweepStepP95Width, RopeBenchmarkTheme.ValueColor),
                Cell(Number(summary.Field.Median), SweepFieldMedianWidth, RopeBenchmarkTheme.ValueColor),
                Cell(Number(summary.Tick.P95), SweepTickP95Width, RopeBenchmarkTheme.ValueColor),
                Cell(summary.Steps.ToString(CultureInfo.InvariantCulture), SweepStepsWidth, RopeBenchmarkTheme.CountColor)
            )
        );
    }

    private static void AddComparisonHeader(List<(string Plain, string Rich)> lines)
    {
        RopeBenchmarkFormat.AddText(
            lines,
            Row(
                Cell("Case", ComparisonCaseWidth, RopeBenchmarkTheme.TitleColor, true),
                Cell("Metric", ComparisonMetricWidth, RopeBenchmarkTheme.TitleColor, true),
                Cell("Baseline avg", ComparisonBaselineWidth, RopeBenchmarkTheme.TitleColor),
                Cell("Candidate avg", ComparisonCandidateWidth, RopeBenchmarkTheme.TitleColor),
                Cell("Change", ComparisonChangeWidth, RopeBenchmarkTheme.TitleColor),
                Cell("Verdict", ComparisonVerdictWidth, RopeBenchmarkTheme.TitleColor, true)
            )
        );
    }

    private static void AddMetricRow(
        List<(string Plain, string Rich)> lines,
        int caseNumber,
        string metric,
        RopeBenchmarkMetricComparison comparison
    )
    {
        var verdictColor = comparison.Verdict switch
        {
            RopeBenchmarkMetricVerdict.Faster => RopeBenchmarkTheme.CountColor,
            RopeBenchmarkMetricVerdict.Slower => RopeBenchmarkTheme.ShareColor,
            _ => RopeBenchmarkTheme.NoteColor
        };
        var change = comparison.Verdict == RopeBenchmarkMetricVerdict.Unavailable
            ? Mark("n/a".PadLeft(ComparisonChangeWidth), RopeBenchmarkTheme.IdleColor)
            : Cell(SignedPercent(comparison.ChangePercent), ComparisonChangeWidth, RopeBenchmarkTheme.ValueColor);

        RopeBenchmarkFormat.AddText(
            lines,
            Row(
                Cell(caseNumber.ToString(CultureInfo.InvariantCulture), ComparisonCaseWidth, RopeBenchmarkTheme.ValueColor, true),
                Cell(metric, ComparisonMetricWidth, RopeBenchmarkTheme.ValueColor, true),
                Cell(Number(comparison.BaselineAverage), ComparisonBaselineWidth, RopeBenchmarkTheme.ValueColor),
                Cell(Number(comparison.CandidateAverage), ComparisonCandidateWidth, RopeBenchmarkTheme.ValueColor),
                change,
                Cell(RopeBenchmarkMetricComparison.WireName(comparison.Verdict), ComparisonVerdictWidth, verdictColor, true)
            )
        );
    }

    private static string DescribeGrid(int[] ropeCounts, int[] particleCounts, int reportsPerCase)
    {
        var ropes = ropeCounts == null ? string.Empty : string.Join(", ", ropeCounts);
        var particles = particleCounts == null ? string.Empty : string.Join(", ", particleCounts);
        var reports = reportsPerCase == 1 ? "1 report per case" : $"{reportsPerCase} reports per case";

        return $"{ropes} x {particles} | {reports}";
    }

    private static string Row(params string[] cells)
    {
        return string.Join(new string(' ', CellGap), cells);
    }

    private static string Cell(string text, int width, string color, bool alignLeft = false)
    {
        return Mark(alignLeft ? text.PadRight(width) : text.PadLeft(width), color);
    }

    private static string Mark(string text, string color)
    {
        return $"[color={color}]{text}[/color]";
    }

    private static string Number(double value)
    {
        return RopeBenchmarkNumber.Format(value);
    }

    private static string SignedPercent(double value)
    {
        var text = RopeBenchmarkNumber.Format(value);

        return (text[0] == '-' || text == "0.000" ? string.Empty : "+") + text + "%";
    }

    private static string Cases(int count)
    {
        return count == 1 ? "1 case" : $"{count} cases";
    }
}
