using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace VerletRope4.Benchmark.Measurement.Statistics;

/// <summary> The mean, the median and the percentiles the report and a sweep summarise a window with. </summary>
public static class RopeBenchmarkStatistics
{
    private const double P95 = 0.95;
    private const double P99 = 0.99;

    public static double Median(IEnumerable<double> samples)
    {
        return MedianOfSorted(Sorted(samples));
    }

    public static RopeBenchmarkSpread Spread(IEnumerable<double> samples)
    {
        var sorted = Sorted(samples);
        return Summarize(sorted, Mean(sorted));
    }

    /// <summary> Summarises the window by a mean already known. </summary>
    public static RopeBenchmarkSpread Spread(IEnumerable<double> samples, double mean)
    {
        return Summarize(Sorted(samples), mean);
    }

    /// <summary> Cost a phase leaves unattributed, floored at zero so a row never reports a negative cost.</summary>
    internal static double Unattributed(double whole, double parts, string container)
    {
        var rest = whole - parts;
        if (rest >= 0.0)
        {
            return rest;
        }

        GD.PushWarning($"The phases add up to {(-rest).ToString("F1", CultureInfo.InvariantCulture)} us more than the {container} they sit in.");
        return 0.0;
    }

    #region Utils

    private static double Mean(double[] samples)
    {
        return samples.Length > 0 ? samples.Sum() / samples.Length : 0.0;
    }

    /// <summary> The middle of <paramref name="sorted"/>, which is the average of the two middle values when it holds an even count. </summary>
    private static double MedianOfSorted(double[] sorted)
    {
        if (sorted.Length == 0)
        {
            return 0.0;
        }

        var middle = sorted.Length / 2;
        return sorted.Length % 2 == 0 ? (sorted[middle - 1] + sorted[middle]) / 2.0 : sorted[middle];
    }

    private static double[] Sorted(IEnumerable<double> samples)
    {
        var sorted = samples.ToArray();
        Array.Sort(sorted);

        return sorted;
    }

    private static double Percentile(double[] sortedSamples, double percentile)
    {
        if (sortedSamples.Length == 0)
        {
            return 0.0;
        }

        var index = Math.Clamp((int)Math.Ceiling(sortedSamples.Length * percentile) - 1, 0, sortedSamples.Length - 1);

        return sortedSamples[index];
    }

    private static RopeBenchmarkSpread Summarize(double[] sorted, double mean)
    {
        return new RopeBenchmarkSpread
        {
            Mean = mean,
            P50 = MedianOfSorted(sorted),
            P95 = Percentile(sorted, P95),
            P99 = Percentile(sorted, P99),
            Samples = sorted.Length
        };
    }

    #endregion
}
