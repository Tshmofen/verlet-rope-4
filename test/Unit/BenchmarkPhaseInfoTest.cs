using GdUnit4;
using System;
using System.Collections.Generic;
using VerletRope4.Benchmark.Report.Text;
using VerletRope4.Profiling;
using VerletRope4.Tests.Unit.Harness;
using static GdUnit4.Assertions;

namespace VerletRope4.Tests.Unit;

/// <summary> The phase names, grouping and read-only lists the report tree and the JSON parent map share. </summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class BenchmarkPhaseInfoTest
{
    [TestCase]
    public void TheFourConstraintPhasesShareOneGroup()
    {
        AssertThat(RopeBenchmarkPhaseInfo.Constraints.Count).IsEqual(4);

        foreach (var phase in RopeBenchmarkPhaseInfo.Constraints)
        {
            AssertThat(RopeBenchmarkPhaseInfo.ParentName(phase)).IsEqual("Constraints");
        }
    }

    [TestCase]
    public void APhaseThatIsItsOwnRowHasNoGroup()
    {
        AssertThat(RopeBenchmarkPhaseInfo.ParentName(RopePhase.Total)).IsEmpty();
        AssertThat(RopeBenchmarkPhaseInfo.ParentName(RopePhase.Constraints)).IsEmpty();
        AssertThat(RopeBenchmarkPhaseInfo.ParentName(RopePhase.Forces)).IsEmpty();
        AssertThat(RopeBenchmarkPhaseInfo.ParentName(RopePhase.Verlet)).IsEmpty();
        AssertThat(RopeBenchmarkPhaseInfo.ParentName(RopePhase.Draw)).IsEmpty();
    }

    [TestCase]
    public void ThePhaseListsCannotBeChangedByTheirConsumers()
    {
        var constraintsAdd = UnitHarness.CatchException(() => ((IList<RopePhase>)RopeBenchmarkPhaseInfo.Constraints).Add(RopePhase.Total));
        var allAdd = UnitHarness.CatchException(() => ((IList<RopePhase>)RopeBenchmarkPhaseInfo.All).Add(RopePhase.Total));

        AssertThat(constraintsAdd is NotSupportedException).IsTrue();
        AssertThat(allAdd is NotSupportedException).IsTrue();
        AssertThat(RopeBenchmarkPhaseInfo.Constraints.Count).IsEqual(4);
        AssertThat(RopeBenchmarkPhaseInfo.All.Count).IsEqual(Enum.GetValues<RopePhase>().Length);
    }
}
