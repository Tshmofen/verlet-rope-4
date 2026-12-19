using GdUnit4;
using VerletRope4.Benchmark.Panel;
using static GdUnit4.Assertions;

namespace VerletRope4.Tests.Unit;

/// <summary> The comma-separated rope and particle count lists a sweep reads from its settings rows. </summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class BenchmarkCountsTest
{
    [TestCase]
    public void ACountListIsParsedWithinItsRange()
    {
        AssertThat(RopeBenchmarkCounts.TryParse("8, 16, 32", 1, 200, out var counts)).IsTrue();

        AssertThat(counts.Length).IsEqual(3);
        AssertThat(counts[0]).IsEqual(8);
        AssertThat(counts[1]).IsEqual(16);
        AssertThat(counts[2]).IsEqual(32);
        AssertThat(RopeBenchmarkCounts.Describe(counts)).IsEqual("8, 16, 32");
        AssertThat(RopeBenchmarkCounts.IsUsable([200], 1, 200)).IsTrue();
    }

    [TestCase]
    public void ACountListIsRejectedUnlessEveryEntryIsInRange()
    {
        AssertThat(RopeBenchmarkCounts.TryParse("0", 1, 200, out var rejected)).IsFalse();
        AssertThat(rejected.Length).IsEqual(0);
        AssertThat(RopeBenchmarkCounts.TryParse("201", 1, 200, out _)).IsFalse();
        AssertThat(RopeBenchmarkCounts.TryParse("8, a", 1, 200, out _)).IsFalse();
        AssertThat(RopeBenchmarkCounts.TryParse(null, 1, 200, out _)).IsFalse();
        AssertThat(RopeBenchmarkCounts.IsUsable(null, 1, 200)).IsFalse();
        AssertThat(RopeBenchmarkCounts.Describe(null)).IsEmpty();
    }
}
