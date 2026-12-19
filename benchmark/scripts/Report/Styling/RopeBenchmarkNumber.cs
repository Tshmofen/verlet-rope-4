using System.Globalization;

namespace VerletRope4.Benchmark.Report.Styling;

/// <summary> Canonical invariant three-decimal rounding and formatting for benchmark values. </summary>
public static class RopeBenchmarkNumber
{
    private const string TextFormat = "F3";
    private const string Zero = "0.000";
    private const string NegativeZero = "-0.000";

    /// <summary> Formats <paramref name="value"/> invariantly to three decimals, with negative zero written as <c>0.000</c>. </summary>
    public static string Format(double value)
    {
        var text = value.ToString(TextFormat, CultureInfo.InvariantCulture);

        return text == NegativeZero ? Zero : text;
    }

    /// <summary> Parses the invariant three-decimal text <see cref="Format"/> produces for <paramref name="value"/>. </summary>
    public static double Round(double value)
    {
        return double.Parse(Format(value), CultureInfo.InvariantCulture);
    }
}
