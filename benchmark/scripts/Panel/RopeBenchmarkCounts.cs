using System;
using System.Globalization;
using System.Linq;

namespace VerletRope4.Benchmark.Panel;

/// <summary> The lists of rope and particle counts a sweep runs, which the panel edits as one line of text. </summary>
public static class RopeBenchmarkCounts
{
    public static string Describe(int[] counts)
    {
        return counts == null ? string.Empty : string.Join(", ", counts);
    }

    public static bool TryParse(string text, out int[] counts)
    {
        return TryParse(text, 1, int.MaxValue, out counts);
    }

    public static bool TryParse(string text, int minimum, int maximum, out int[] counts)
    {
        if (text == null)
        {
            counts = [];
            return false;
        }

        var values = text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var parsed = new int[values.Length];

        if (values.Where((t, i) => !int.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed[i])).Any())
        {
            counts = [];
            return false;
        }

        counts = IsUsable(parsed, minimum, maximum) ? parsed : [];
        return counts.Length > 0;
    }

    public static bool IsUsable(int[] counts)
    {
        return IsUsable(counts, 1, int.MaxValue);
    }

    public static bool IsUsable(int[] counts, int minimum, int maximum)
    {
        return counts != null && counts.Length > 0 && Array.TrueForAll(counts, count => count >= minimum && count <= maximum);
    }
}
