using GdUnit4;
using System;
using System.Diagnostics;
using VerletRope4.Profiling;
using static GdUnit4.Assertions;

namespace VerletRope4.Tests.Unit;

/// <summary> What the profiler counts, and how the means and the spread of a window stay in step with each other. </summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class ProfilerTest
{
    /// <summary> A step whose phase costs a full millisecond, so the assertion does not depend on the timer's resolution. </summary>
    private const int BusyMicroseconds = 1000;

    [TestCase]
    public void DisabledProfilerMeasuresNothing()
    {
        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = false;

        using (RopeProfiler.Measure(RopePhase.Total))
        {
            using (RopeProfiler.Measure(RopePhase.Forces))
            {
                BusyWait();
            }
        }

        var profile = RopeProfiler.TakeSnapshot();

        AssertThat(profile.Steps).IsEqual(0);
        AssertThat(profile.SpreadSteps).IsEqual(0);
        AssertThat(profile.GetMicroseconds(RopePhase.Total)).IsEqual(0.0);
    }

    [TestCase]
    public void MeansAndSpreadCountTheSameSteps()
    {
        var profile = RunSteps(3);

        AssertThat(profile.Steps).IsEqual(3);
        AssertThat(profile.SpreadSteps).IsEqual(3);
    }

    [TestCase]
    public void RingWrapKeepsEveryStepInTheMean()
    {
        var profile = RunSteps(RopeProfiler.StepCapacity + 1);

        AssertThat(profile.Steps).IsEqual(RopeProfiler.StepCapacity + 1);
        AssertThat(profile.SpreadSteps).IsEqual(RopeProfiler.StepCapacity);
    }

    [TestCase]
    public void APhaseIsChargedToTheStepItRunsIn()
    {
        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = true;

        using (RopeProfiler.Measure(RopePhase.Total))
        {
            using (RopeProfiler.Measure(RopePhase.Forces))
            {
                BusyWait();
            }
        }

        var profile = RopeProfiler.TakeSnapshot();

        AssertThat(profile.Steps).IsEqual(1);
        AssertThat(profile.GetMicroseconds(RopePhase.Forces)).IsGreater(BusyMicroseconds / 2.0);
        // The subtotal is around the pass, so it carries the same wait.
        AssertThat(profile.GetMicroseconds(RopePhase.Constraints)).IsEqual(0.0);
    }

    [TestCase]
    public void APhaseOutsideAStepIsNotMeasured()
    {
        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = true;

        // Drawing outside a step is what a `_Process` sync does, and it belongs to no step to charge it to.
        using (RopeProfiler.Measure(RopePhase.Draw))
        {
            BusyWait();
        }

        using (RopeProfiler.Measure(RopePhase.Total))
        {
            BusyWait();
        }

        var profile = RopeProfiler.TakeSnapshot();

        AssertThat(profile.Steps).IsEqual(1);
        AssertThat(profile.GetMicroseconds(RopePhase.Draw)).IsEqual(0.0);
        AssertThat(profile.GetMicroseconds(RopePhase.Total)).IsGreater(BusyMicroseconds / 2.0);
    }

    [TestCase]
    public void AnEmptyProfileReadsZeroForEveryPhase()
    {
        foreach (var phase in Enum.GetValues<RopePhase>())
        {
            AssertThat(RopeProfile.Empty.GetMicroseconds(phase)).IsEqual(0.0);
        }
    }

    #region Utility

    /// <summary> Runs empty steps on a cleared profiler, which leaves the count of them as the only number it carries. </summary>
    private static RopeProfile RunSteps(int steps)
    {
        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = true;

        for (var i = 0; i < steps; i++)
        {
            using (RopeProfiler.Measure(RopePhase.Total))
            {
            }
        }

        return RopeProfiler.TakeSnapshot();
    }

    private static void BusyWait()
    {
        var until = Stopwatch.GetTimestamp() + Stopwatch.Frequency * BusyMicroseconds / 1_000_000;

        while (Stopwatch.GetTimestamp() < until)
        {
        }
    }

    #endregion
}
