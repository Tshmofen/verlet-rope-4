using System;
using System.Globalization;
using System.Linq;

namespace VerletRope4.Benchmark.Panel;

/// <summary> The lists of rope and particle counts a sweep runs, which the panel edits as one line of text. </summary>
public static class RopeBenchmarkCounts
{
    public static string Describe(int[] counts)
    {
        return string.Join(", ", counts);
    }

    public static bool TryParse(string text, out int[] counts)
    {
        var values = text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var parsed = new int[values.Length];

        if (values.Where((t, i) => !int.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed[i])).Any())
        {
            counts = [];
            return false;
        }

        counts = IsUsable(parsed) ? parsed : [];
        return counts.Length > 0;
    }

    public static bool IsUsable(int[] counts)
    {
        return counts.Length > 0 && Array.TrueForAll(counts, count => count > 0);
    }
}
