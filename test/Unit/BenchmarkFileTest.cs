using GdUnit4;
using System;
using VerletRope4.Benchmark.Report.Output;
using static GdUnit4.Assertions;

namespace VerletRope4.Tests.Unit;

/// <summary> The write candidates of a benchmark path and the host's rule for two paths reaching one file. </summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class BenchmarkFileTest
{
    [TestCase]
    public void OnlyAResourcePathGetsAUserFallback()
    {
        var candidates = RopeBenchmarkFile.FindCandidates("res://.temp/x.json");

        AssertThat(candidates.Length).IsEqual(2);
        AssertThat(candidates[0]).IsEqual("res://.temp/x.json");
        AssertThat(candidates[1]).IsEqual("user://.temp/x.json");

        var user = RopeBenchmarkFile.FindCandidates("user://.temp/x.json");
        AssertThat(user.Length).IsEqual(1);
        AssertThat(user[0]).IsEqual("user://.temp/x.json");
        AssertThat(RopeBenchmarkFile.FindCandidates(string.Empty).Length).IsEqual(0);
    }

    [TestCase]
    public void PathsThatMayShareAFileCollideWithinTheirFallbacks()
    {
        AssertThat(RopeBenchmarkFile.IsCollides("res://.temp/result.json", "user://.temp/result.json")).IsTrue();
        AssertThat(RopeBenchmarkFile.IsCollides("res://.temp/./result.json", "res://.temp/result.json")).IsTrue();
        AssertThat(RopeBenchmarkFile.IsCollides("res://.temp/result.json", "res://.temp/other.json")).IsFalse();
        AssertThat(RopeBenchmarkFile.IsCollides(string.Empty, "user://.temp/result.json")).IsFalse();
        AssertThat(RopeBenchmarkFile.IsCollides("res://.temp/result.json", string.Empty)).IsFalse();

        var ignoresCase = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS();
        AssertThat(RopeBenchmarkFile.IsCollides("res://.temp/Result.json", "res://.temp/result.json")).IsEqual(ignoresCase);
        AssertThat(RopeBenchmarkFile.IsCollides("res://.temp/Result.json", "user://.temp/result.json")).IsEqual(ignoresCase);
    }
}
