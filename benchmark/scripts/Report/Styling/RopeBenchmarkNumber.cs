using System.Globalization;

namespace VerletRope4.Benchmark.Report.Styling;

/// <summary> The one three-decimal form every benchmark number is rounded and written with, so a verdict, a CSV cell, a JSON number and a text cell cannot disagree at a rounding tie. </summary>
public static class RopeBenchmarkNumber
{
    private const string TextFormat = "F3";
    private const string Zero = "0.000";
    private const string NegativeZero = "-0.000";

    /// <summary> <paramref name="value"/> as the invariant three-decimal text the reports print, with negative zero written as <c>0.000</c>. </summary>
    public static string Format(double value)
    {
        var text = value.ToString(TextFormat, CultureInfo.InvariantCulture);

        return text == NegativeZero ? Zero : text;
    }

    /// <summary> The number <see cref="Format"/> writes for <paramref name="value"/>, parsed back invariantly, so arithmetic and display share one three-decimal representation. </summary>
    public static double Round(double value)
    {
        return double.Parse(Format(value), CultureInfo.InvariantCulture);
    }
}
