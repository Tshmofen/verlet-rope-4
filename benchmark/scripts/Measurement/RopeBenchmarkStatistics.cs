using System;
using System.Collections.Generic;
using System.Linq;

namespace VerletRope4.Benchmark.Measurement;

/// <summary> The mean, the median and the percentiles the report and a sweep summarise a window with. </summary>
public static class RopeBenchmarkStatistics
{
    private const double P50 = 0.50;
    private const double P95 = 0.95;
    private const double P99 = 0.99;

    public static double Median(IEnumerable<double> samples)
    {
        var sorted = Sorted(samples);

        if (sorted.Length == 0)
        {
            return 0.0;
        }

        var middle = sorted.Length / 2;

        return sorted.Length % 2 == 0 ? (sorted[middle - 1] + sorted[middle]) / 2.0 : sorted[middle];
    }

    public static RopeBenchmarkSpread Spread(IEnumerable<double> samples)
    {
        var sorted = Sorted(samples);

        return Summarize(sorted, Mean(sorted));
    }

    /// <summary> Summarises the window by a mean already known - the step row reports the profiler's, which covers every step. </summary>
    public static RopeBenchmarkSpread Spread(IEnumerable<double> samples, double mean)
    {
        return Summarize(Sorted(samples), mean);
    }

    private static double Mean(double[] samples)
    {
        return samples.Length > 0 ? samples.Sum() / samples.Length : 0.0;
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
            P50 = Percentile(sorted, P50),
            P95 = Percentile(sorted, P95),
            P99 = Percentile(sorted, P99),
            Samples = sorted.Length
        };
    }
}
