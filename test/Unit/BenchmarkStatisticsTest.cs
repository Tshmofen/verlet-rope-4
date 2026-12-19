using GdUnit4;
using System.Linq;
using VerletRope4.Benchmark.Measurement.Statistics;
using static GdUnit4.Assertions;

namespace VerletRope4.Tests.Unit;

/// <summary> The median and the percentiles a window, a case and a sweep summary all read from one implementation. </summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class BenchmarkStatisticsTest
{
    [TestCase]
    public void TheMedianOfAnOddListIsItsMiddleValue()
    {
        AssertThat(RopeBenchmarkStatistics.Median([3.0, 1.0, 2.0])).IsEqual(2.0);
    }

    [TestCase]
    public void TheMedianOfAnEvenListAveragesItsTwoMiddleValues()
    {
        AssertThat(RopeBenchmarkStatistics.Median([4.0, 1.0, 3.0, 2.0])).IsEqual(2.5);
    }

    [TestCase]
    public void AnEmptyListHasNoMedian()
    {
        AssertThat(RopeBenchmarkStatistics.Median([])).IsEqual(0.0);
    }

    [TestCase]
    public void TheSpreadMedianIsTheMedianOfTheSameSamples()
    {
        var samples = Enumerable.Range(1, 20).Select(value => (double)value).ToList();
        var spread = RopeBenchmarkStatistics.Spread(samples);

        AssertThat(spread.P50).IsEqual(RopeBenchmarkStatistics.Median(samples));
        AssertThat(spread.Mean).IsEqual(10.5);
    }

    [TestCase]
    public void ThePercentilesOfTwentySamplesAreTheirNearestRankValues()
    {
        var spread = RopeBenchmarkStatistics.Spread(Enumerable.Range(1, 20).Select(value => (double)value));

        AssertThat(spread.P95).IsEqual(19.0);
        AssertThat(spread.P99).IsEqual(20.0);
    }
}
