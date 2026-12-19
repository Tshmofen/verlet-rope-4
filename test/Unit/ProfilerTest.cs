using GdUnit4;
using Godot;
using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using VerletRope4.Data;
using VerletRope4.Profiling;
using VerletRope4.Tests.Unit.Harness;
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
            AssertThat(RopeProfile.Empty.GetOutsideMicroseconds(phase)).IsEqual(0.0);
            AssertThat(RopeProfile.Empty.GetOutsideScopes(phase)).IsEqual(0);
        }
    }

    [TestCase]
    public void AWindowWithoutAStepReportsNothing()
    {
        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = true;

        var profile = RopeProfiler.TakeSnapshot();

        AssertThat(profile.Steps).IsEqual(0);
        AssertThat(profile.SpreadSteps).IsEqual(0);
        AssertThat(profile.GetMicroseconds(RopePhase.Total)).IsEqual(0.0);
    }

    [TestCase]
    public void TakeSnapshotLeavesNothingForTheNextOne()
    {
        var profile = RunSteps(2);

        AssertThat(profile.Steps).IsEqual(2);
        AssertThat(RopeProfiler.TakeSnapshot().Steps).IsEqual(0);
    }

    [TestCase]
    public void ASnapshotInsideAStepLeavesThatStepForTheNextSnapshot()
    {
        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = true;

        RopeProfile inside;
        using (RopeProfiler.Measure(RopePhase.Total))
        {
            using (RopeProfiler.Measure(RopePhase.Constraints))
            {
                BusyWait();
            }

            inside = RopeProfiler.TakeSnapshot();
        }

        var profile = RopeProfiler.TakeSnapshot();

        AssertThat(inside.Steps).IsEqual(0);
        AssertThat(profile.Steps).IsEqual(1);
        AssertThat(profile.SpreadSteps).IsEqual(1);
        AssertThat(profile.GetMicroseconds(RopePhase.Total)).IsGreater(BusyMicroseconds / 2.0);
        AssertThat(profile.GetMicroseconds(RopePhase.Constraints)).IsGreater(BusyMicroseconds / 2.0);
    }

    [TestCase]
    public void ChangingTheProfilerInsideAStepKeepsItsPreviousSwitch()
    {
        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = true;

        using (RopeProfiler.Measure(RopePhase.Total))
        {
            RopeProfiler.IsEnabled = false;
            AssertThat(RopeProfiler.IsEnabled).IsTrue();
        }

        RopeProfiler.IsEnabled = false;
        AssertThat(RopeProfiler.IsEnabled).IsFalse();
    }

    [TestCase]
    public void SwitchingTheProfilerOffDropsWhatWasAccumulated()
    {
        RunSteps(2);
        RopeProfiler.IsEnabled = false;
        RopeProfiler.IsEnabled = true;

        AssertThat(RopeProfiler.TakeSnapshot().Steps).IsEqual(0);
    }

    [TestCase]
    public void RingWrapKeepsTheNewestSteps()
    {
        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = true;

        for (var i = 0; i < RopeProfiler.StepCapacity - 1; i++)
        {
            RopeProfiler.EndElapsed(RopePhase.Total, 1, i);
        }

        RopeProfiler.EndElapsed(RopePhase.Total, Stopwatch.Frequency, RopeProfiler.StepCapacity);

        var profile = RopeProfiler.TakeSnapshot();
        var step = profile.StepMicroseconds.Count(microseconds => microseconds > BusyMicroseconds / 2.0);

        AssertThat(profile.SpreadSteps).IsEqual(RopeProfiler.StepCapacity);
        AssertThat(step).IsEqual(1);
    }

    [TestCase]
    public void RingWrapKeepsTheNewestTicksAndTheCountOfThem()
    {
        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = true;

        for (var i = 0; i < RopeProfiler.TickCapacity; i++)
        {
            RopeProfiler.EndElapsed(RopePhase.Total, 1, i);
        }

        RopeProfiler.EndElapsed(RopePhase.Total, Stopwatch.Frequency, RopeProfiler.TickCapacity);

        var profile = RopeProfiler.TakeSnapshot();
        var tick = profile.TickMicroseconds.Count(microseconds => microseconds > BusyMicroseconds / 2.0);

        AssertThat(profile.Ticks).IsEqual(RopeProfiler.TickCapacity);
        AssertThat(profile.TickMicroseconds.Length).IsEqual(RopeProfiler.TickCapacity);
        AssertThat(tick).IsEqual(1);
    }

    [TestCase]
    public void APhaseNeverExceedsTheStepItRunsIn()
    {
        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = true;

        using (RopeProfiler.Measure(RopePhase.Total))
        {
            using (RopeProfiler.Measure(RopePhase.Constraints))
            {
                BusyWait();
            }
        }

        var profile = RopeProfiler.TakeSnapshot();

        AssertThat(profile.GetMicroseconds(RopePhase.Constraints)).IsGreater(BusyMicroseconds / 2.0);
        AssertThat(profile.GetMicroseconds(RopePhase.Total)).IsGreaterEqual(profile.GetMicroseconds(RopePhase.Constraints));
    }

    [TestCase]
    public void TheMeanOfAPhaseIsPerStepAndNotPerWindow()
    {
        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = true;

        for (var i = 0; i < 3; i++)
        {
            using (RopeProfiler.Measure(RopePhase.Total))
            {
                using (RopeProfiler.Measure(RopePhase.Forces))
                {
                    BusyWait();
                }
            }
        }

        var profile = RopeProfiler.TakeSnapshot();

        AssertThat(profile.Steps).IsEqual(3);
        AssertThat(profile.GetMicroseconds(RopePhase.Forces)).IsGreater(BusyMicroseconds / 2.0);
        AssertThat(profile.GetMicroseconds(RopePhase.Forces)).IsLess(BusyMicroseconds * 1.5);
        AssertThat(profile.GetMicroseconds(RopePhase.Total)).IsGreater(BusyMicroseconds / 2.0);
        AssertThat(profile.GetMicroseconds(RopePhase.Total)).IsLess(BusyMicroseconds * 1.5);
    }

    [TestCase]
    public void EveryScopeOfAPhaseAddsUp()
    {
        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = true;

        using (RopeProfiler.Measure(RopePhase.Total))
        {
            for (var i = 0; i < 2; i++)
            {
                using (RopeProfiler.Measure(RopePhase.Forces))
                {
                    BusyWait();
                }
            }
        }

        var profile = RopeProfiler.TakeSnapshot();

        AssertThat(profile.GetMicroseconds(RopePhase.Forces)).IsGreater(BusyMicroseconds * 1.5);
        AssertThat(profile.GetMicroseconds(RopePhase.Forces)).IsLess(profile.GetMicroseconds(RopePhase.Total));
    }

    [TestCase]
    public void StepsAreGroupedIntoTheTickTheyRanIn()
    {
        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = true;

        RopeProfiler.End(RopePhase.Total, StartedMicrosecondsAgo(BusyMicroseconds), 10);
        RopeProfiler.End(RopePhase.Total, StartedMicrosecondsAgo(BusyMicroseconds), 10);
        RopeProfiler.End(RopePhase.Total, StartedMicrosecondsAgo(BusyMicroseconds), 11);

        var profile = RopeProfiler.TakeSnapshot();

        AssertThat(profile.Steps).IsEqual(3);
        AssertThat(profile.Ticks).IsEqual(2);
        AssertThat(profile.TickMicroseconds.Length).IsEqual(2);
        AssertThat(profile.TickMicroseconds.Sum()).IsGreater(3.0 * BusyMicroseconds * 0.5);
    }

    [TestCase]
    public void AWindowStoresTheTickItEndsIn()
    {
        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = true;

        RopeProfiler.End(RopePhase.Total, StartedMicrosecondsAgo(BusyMicroseconds), 7);

        var profile = RopeProfiler.TakeSnapshot();

        AssertThat(profile.Ticks).IsEqual(1);
        AssertThat(profile.TickMicroseconds.Length).IsEqual(1);
        AssertThat(profile.TickMicroseconds[0]).IsGreater(BusyMicroseconds * 0.5);
    }

    [TestCase]
    public void APhaseOutsideAStepIsMeasuredOnItsOwn()
    {
        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = true;

        using (RopeProfiler.Measure(RopePhase.DrawOutsideStep))
        {
            BusyWait();
        }

        using (RopeProfiler.Measure(RopePhase.Total))
        {
            BusyWait();
        }

        var profile = RopeProfiler.TakeSnapshot();

        AssertThat(profile.Steps).IsEqual(1);
        AssertThat(profile.GetOutsideScopes(RopePhase.DrawOutsideStep)).IsEqual(1);
        AssertThat(profile.GetOutsideMicroseconds(RopePhase.DrawOutsideStep)).IsGreater(BusyMicroseconds / 2.0);
        AssertThat(profile.GetMicroseconds(RopePhase.DrawOutsideStep)).IsEqual(0.0);
    }

    [TestCase]
    public void OutsideStepScopesAddUpAcrossTheWindow()
    {
        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = true;

        for (var i = 0; i < 2; i++)
        {
            using (RopeProfiler.Measure(RopePhase.DrawOutsideStep))
            {
                BusyWait();
            }
        }

        using (RopeProfiler.Measure(RopePhase.Total))
        {
            BusyWait();
        }

        var profile = RopeProfiler.TakeSnapshot();

        AssertThat(profile.GetOutsideScopes(RopePhase.DrawOutsideStep)).IsEqual(2);
        AssertThat(profile.GetOutsideMicroseconds(RopePhase.DrawOutsideStep)).IsGreater(BusyMicroseconds * 1.5);
    }

    [TestCase]
    public void ADisabledProfilerDropsOutsideStepScopes()
    {
        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = false;

        using (RopeProfiler.Measure(RopePhase.DrawOutsideStep))
        {
            BusyWait();
        }

        var profile = RopeProfiler.TakeSnapshot();

        AssertThat(profile.GetOutsideScopes(RopePhase.DrawOutsideStep)).IsEqual(0);
        AssertThat(profile.GetOutsideMicroseconds(RopePhase.DrawOutsideStep)).IsEqual(0.0);
    }

    [TestCase]
    public void AWindowWithoutAStepKeepsItsOutsideScopes()
    {
        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = true;

        using (RopeProfiler.Measure(RopePhase.DrawOutsideStep))
        {
            BusyWait();
        }

        var profile = RopeProfiler.TakeSnapshot();

        AssertThat(profile.Steps).IsEqual(0);
        AssertThat(profile.Ticks).IsEqual(0);
        AssertThat(profile.GetOutsideScopes(RopePhase.DrawOutsideStep)).IsEqual(1);
        AssertThat(profile.GetOutsideMicroseconds(RopePhase.DrawOutsideStep)).IsGreater(BusyMicroseconds / 2.0);
    }

    [TestCase]
    public void ASnapshotDropsAnOutsideStepScopeThatHasNotFinished()
    {
        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = true;

        var scope = RopeProfiler.Measure(RopePhase.DrawOutsideStep);
        BusyWait();
        RopeProfiler.TakeSnapshot();
        scope.Dispose();

        var profile = RopeProfiler.TakeSnapshot();

        AssertThat(profile.GetOutsideScopes(RopePhase.DrawOutsideStep)).IsEqual(0);
        AssertThat(profile.GetOutsideMicroseconds(RopePhase.DrawOutsideStep)).IsEqual(0.0);
    }

    [TestCase]
    public void ReenablingTheProfilerDropsAnOutsideStepScopeThatIsStillOpen()
    {
        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = true;

        var scope = RopeProfiler.Measure(RopePhase.DrawOutsideStep);
        BusyWait();
        RopeProfiler.IsEnabled = false;
        RopeProfiler.IsEnabled = true;
        scope.Dispose();

        var profile = RopeProfiler.TakeSnapshot();

        AssertThat(profile.GetOutsideScopes(RopePhase.DrawOutsideStep)).IsEqual(0);
        AssertThat(profile.GetOutsideMicroseconds(RopePhase.DrawOutsideStep)).IsEqual(0.0);
    }

    [TestCase]
    public async Task ARealRopeReportsItsStepPhasesAndTheFrameItDrawsIn()
    {
        var rope = UnitHarness.CreateSimulatedRope(simulationParticles: 8, ropeLength: 2.0f);
        rope.RenderMode = RopeRenderMode.Physics;
        await UnitHarness.LoadAsync(rope);

        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = true;

        rope._PhysicsProcess(UnitHarness.PhysicsFrameDelta);
        var physics = RopeProfiler.TakeSnapshot();

        AssertThat(physics.Steps).IsEqual(1);
        AssertThat(physics.GetMicroseconds(RopePhase.Total)).IsGreater(0.0);
        AssertThat(physics.GetMicroseconds(RopePhase.Forces)).IsGreater(0.0);
        AssertThat(physics.GetMicroseconds(RopePhase.Constraints)).IsGreater(0.0);
        AssertThat(physics.GetMicroseconds(RopePhase.Draw)).IsGreater(0.0);
        AssertThat(physics.GetOutsideScopes(RopePhase.DrawOutsideStep)).IsEqual(0);

        rope.RenderMode = RopeRenderMode.Process;
        rope._PhysicsProcess(UnitHarness.PhysicsFrameDelta);
        var processStep = RopeProfiler.TakeSnapshot();

        AssertThat(processStep.Steps).IsEqual(1);
        AssertThat(processStep.GetMicroseconds(RopePhase.Total)).IsGreater(0.0);
        AssertThat(processStep.GetMicroseconds(RopePhase.Draw)).IsEqual(0.0);
        AssertThat(processStep.GetOutsideScopes(RopePhase.DrawOutsideStep)).IsEqual(0);

        rope._Process(UnitHarness.PhysicsFrameDelta);
        var processDraw = RopeProfiler.TakeSnapshot();

        AssertThat(processDraw.Steps).IsEqual(0);
        AssertThat(processDraw.GetMicroseconds(RopePhase.Draw)).IsEqual(0.0);
        AssertThat(processDraw.GetOutsideScopes(RopePhase.DrawOutsideStep)).IsEqual(1);
        AssertThat(processDraw.GetOutsideMicroseconds(RopePhase.DrawOutsideStep)).IsGreater(0.0);
    }

    [TestCase]
    public void TrackingARopeLeavesUntrackedPhasesOut()
    {
        var tracked = AutoFree(new Node3D());
        var other = AutoFree(new Node3D());
        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = true;
        RopeProfiler.Track(tracked);

        using (RopeProfiler.Measure(tracked, RopePhase.Total))
        {
            using (RopeProfiler.Measure(tracked, RopePhase.Forces))
            {
                BusyWait();
            }
        }

        using (RopeProfiler.Measure(other, RopePhase.Total))
        {
            using (RopeProfiler.Measure(other, RopePhase.Verlet))
            {
                BusyWait();
            }
        }

        var profile = RopeProfiler.TakeSnapshot();

        AssertThat(profile.Steps).IsEqual(1);
        AssertThat(profile.GetMicroseconds(RopePhase.Total)).IsGreater(BusyMicroseconds / 2.0);
        AssertThat(profile.GetMicroseconds(RopePhase.Forces)).IsGreater(BusyMicroseconds / 2.0);
        AssertThat(profile.GetMicroseconds(RopePhase.Verlet)).IsEqual(0.0);
    }

    [TestCase]
    public void TrackedRopesShareOneMeanAndOneTickSample()
    {
        var first = AutoFree(new Node3D());
        var second = AutoFree(new Node3D());
        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = true;
        RopeProfiler.Track(first);
        RopeProfiler.Track(second);

        using (RopeProfiler.Measure(first, RopePhase.Total))
        {
            BusyWait();
        }

        using (RopeProfiler.Measure(second, RopePhase.Total))
        {
            BusyWait();
        }

        var profile = RopeProfiler.TakeSnapshot();

        AssertThat(profile.Steps).IsEqual(2);
        AssertThat(profile.SpreadSteps).IsEqual(2);
        AssertThat(profile.Ticks).IsEqual(1);
        AssertThat(profile.TickMicroseconds.Length).IsEqual(1);
        AssertThat(profile.TickMicroseconds[0]).IsGreater(BusyMicroseconds * 1.5);
        AssertThat(profile.GetMicroseconds(RopePhase.Total)).IsGreater(BusyMicroseconds / 2.0);
        AssertThat(profile.GetMicroseconds(RopePhase.Total)).IsLess(BusyMicroseconds * 1.5);
    }

    [TestCase]
    public void UntrackingTheLastRopeMeasuresEveryRopeAgain()
    {
        var first = AutoFree(new Node3D());
        var second = AutoFree(new Node3D());
        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = true;

        using (RopeProfiler.Measure(first, RopePhase.Total))
        {
        }

        RopeProfiler.Track(first);

        using (RopeProfiler.Measure(first, RopePhase.Total))
        {
        }

        RopeProfiler.Untrack(first);

        using (RopeProfiler.Measure(first, RopePhase.Total))
        {
        }

        using (RopeProfiler.Measure(second, RopePhase.Total))
        {
        }

        var profile = RopeProfiler.TakeSnapshot();

        AssertThat(profile.Steps).IsEqual(2);
    }

    [TestCase]
    public void ClearingTheTrackedRopesDropsTheEarlierWindow()
    {
        var first = AutoFree(new Node3D());
        var second = AutoFree(new Node3D());
        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = true;
        RopeProfiler.Track(first);
        RopeProfiler.Track(second);

        using (RopeProfiler.Measure(first, RopePhase.Total))
        {
        }

        RopeProfiler.ClearTrackedRopes();
        var cleared = RopeProfiler.TakeSnapshot();

        using (RopeProfiler.Measure(second, RopePhase.Total))
        {
        }

        var profile = RopeProfiler.TakeSnapshot();

        AssertThat(cleared.Steps).IsEqual(0);
        AssertThat(profile.Steps).IsEqual(1);
    }

    [TestCase]
    public void TheTrackedSelectionSurvivesSnapshotsAndReenabling()
    {
        var tracked = AutoFree(new Node3D());
        var other = AutoFree(new Node3D());
        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = true;
        RopeProfiler.Track(tracked);

        using (RopeProfiler.Measure(tracked, RopePhase.Total))
        {
        }

        var first = RopeProfiler.TakeSnapshot();

        using (RopeProfiler.Measure(tracked, RopePhase.Total))
        {
        }

        using (RopeProfiler.Measure(other, RopePhase.Total))
        {
        }

        var afterSnapshot = RopeProfiler.TakeSnapshot();
        RopeProfiler.IsEnabled = false;
        RopeProfiler.IsEnabled = true;

        using (RopeProfiler.Measure(tracked, RopePhase.Total))
        {
        }

        using (RopeProfiler.Measure(other, RopePhase.Total))
        {
        }

        var afterReenabling = RopeProfiler.TakeSnapshot();

        AssertThat(first.Steps).IsEqual(1);
        AssertThat(afterSnapshot.Steps).IsEqual(1);
        AssertThat(afterReenabling.Steps).IsEqual(1);
    }

    [TestCase]
    public void ChangingTheTrackedSelectionDropsTheEarlierWindow()
    {
        var first = AutoFree(new Node3D());
        var second = AutoFree(new Node3D());
        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = true;
        RopeProfiler.Track(first);

        using (RopeProfiler.Measure(first, RopePhase.Total))
        {
        }

        RopeProfiler.Track(second);
        var changed = RopeProfiler.TakeSnapshot();

        using (RopeProfiler.Measure(first, RopePhase.Total))
        {
        }

        using (RopeProfiler.Measure(second, RopePhase.Total))
        {
        }

        var profile = RopeProfiler.TakeSnapshot();

        AssertThat(changed.Steps).IsEqual(0);
        AssertThat(profile.Steps).IsEqual(2);
    }

    [TestCase]
    public void UntrackingOneOfSeveralRopesDropsTheEarlierWindowAndKeepsTheOtherTracked()
    {
        var first = AutoFree(new Node3D());
        var second = AutoFree(new Node3D());
        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = true;
        RopeProfiler.Track(first);
        RopeProfiler.Track(second);

        using (RopeProfiler.Measure(first, RopePhase.Total))
        {
        }

        RopeProfiler.Untrack(first);
        var changed = RopeProfiler.TakeSnapshot();

        using (RopeProfiler.Measure(first, RopePhase.Total))
        {
            using (RopeProfiler.Measure(first, RopePhase.Forces))
            {
                BusyWait();
            }
        }

        using (RopeProfiler.Measure(second, RopePhase.Total))
        {
            using (RopeProfiler.Measure(second, RopePhase.Verlet))
            {
                BusyWait();
            }
        }

        var profile = RopeProfiler.TakeSnapshot();

        AssertThat(changed.Steps).IsEqual(0);
        AssertThat(profile.Steps).IsEqual(1);
        AssertThat(profile.GetMicroseconds(RopePhase.Forces)).IsEqual(0.0);
        AssertThat(profile.GetMicroseconds(RopePhase.Verlet)).IsGreater(BusyMicroseconds / 2.0);
    }

    [TestCase]
    public void NoOpSelectionChangesKeepTheAccumulatedWindow()
    {
        var tracked = AutoFree(new Node3D());
        var other = AutoFree(new Node3D());
        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = true;
        RopeProfiler.Track(tracked);

        using (RopeProfiler.Measure(tracked, RopePhase.Total))
        {
        }

        RopeProfiler.Track(tracked);
        var afterDuplicateTrack = RopeProfiler.TakeSnapshot();

        using (RopeProfiler.Measure(tracked, RopePhase.Total))
        {
        }

        RopeProfiler.Untrack(other);
        var afterUnknownUntrack = RopeProfiler.TakeSnapshot();

        RopeProfiler.ClearTrackedRopes();

        using (RopeProfiler.Measure(tracked, RopePhase.Total))
        {
        }

        RopeProfiler.ClearTrackedRopes();
        var afterEmptyClear = RopeProfiler.TakeSnapshot();

        AssertThat(afterDuplicateTrack.Steps).IsEqual(1);
        AssertThat(afterUnknownUntrack.Steps).IsEqual(1);
        AssertThat(afterEmptyClear.Steps).IsEqual(1);
    }

    [TestCase]
    public void ChangingTheTrackedSelectionInsideAMeasuredStepIsRefused()
    {
        var tracked = AutoFree(new Node3D());
        var other = AutoFree(new Node3D());
        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = true;
        RopeProfiler.Track(tracked);

        using (RopeProfiler.Measure(tracked, RopePhase.Total))
        {
            RopeProfiler.Untrack(tracked);
            RopeProfiler.Track(other);
            RopeProfiler.ClearTrackedRopes();

            using (RopeProfiler.Measure(tracked, RopePhase.Forces))
            {
                BusyWait();
            }

            using (RopeProfiler.Measure(other, RopePhase.Forces))
            {
                BusyWait();
            }
        }

        var profile = RopeProfiler.TakeSnapshot();

        AssertThat(profile.Steps).IsEqual(1);
        AssertThat(profile.GetMicroseconds(RopePhase.Forces)).IsGreater(BusyMicroseconds / 2.0);
        AssertThat(profile.GetMicroseconds(RopePhase.Forces)).IsLess(BusyMicroseconds * 1.5);
    }

    [TestCase]
    public void ChangingTheTrackedSelectionDropsAnOutsideStepScopeThatIsStillOpen()
    {
        var tracked = AutoFree(new Node3D());
        var other = AutoFree(new Node3D());
        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = true;
        RopeProfiler.Track(tracked);

        var scope = RopeProfiler.Measure(tracked, RopePhase.DrawOutsideStep);
        BusyWait();
        RopeProfiler.Track(other);
        scope.Dispose();

        var profile = RopeProfiler.TakeSnapshot();

        AssertThat(profile.GetOutsideScopes(RopePhase.DrawOutsideStep)).IsEqual(0);
        AssertThat(profile.GetOutsideMicroseconds(RopePhase.DrawOutsideStep)).IsEqual(0.0);
    }

    [TestCase]
    public void UnattributedScopesAreLeftOutWhileRopesAreTracked()
    {
        var tracked = AutoFree(new Node3D());
        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = true;
        RopeProfiler.Track(tracked);

        using (RopeProfiler.Measure(RopePhase.Total))
        {
            using (RopeProfiler.Measure(RopePhase.Forces))
            {
                BusyWait();
            }
        }

        var profile = RopeProfiler.TakeSnapshot();

        AssertThat(profile.Steps).IsEqual(0);
        AssertThat(profile.GetMicroseconds(RopePhase.Total)).IsEqual(0.0);
        AssertThat(profile.GetMicroseconds(RopePhase.Forces)).IsEqual(0.0);
    }

    [TestCase]
    public void AFreedTrackedRopeStaysRegisteredUntilTheSelectionIsCleared()
    {
        var freed = new Node3D();
        var other = AutoFree(new Node3D());
        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = true;
        RopeProfiler.Track(freed);
        freed.Free();

        using (RopeProfiler.Measure(other, RopePhase.Total))
        {
        }

        var filtered = RopeProfiler.TakeSnapshot();
        RopeProfiler.ClearTrackedRopes();

        using (RopeProfiler.Measure(other, RopePhase.Total))
        {
        }

        var unfiltered = RopeProfiler.TakeSnapshot();

        AssertThat(filtered.Steps).IsEqual(0);
        AssertThat(unfiltered.Steps).IsEqual(1);
    }

    [TestCase]
    public async Task TrackingOneSimulatedRopeLeavesTheOtherOutOfItsStepAndDraws()
    {
        var tracked = UnitHarness.CreateSimulatedRope(simulationParticles: 8, ropeLength: 2.0f);
        var other = UnitHarness.CreateSimulatedRope(simulationParticles: 8, ropeLength: 2.0f);
        tracked.RenderMode = RopeRenderMode.Physics;
        other.RenderMode = RopeRenderMode.Physics;
        await UnitHarness.LoadAsync(tracked, other);

        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = true;
        RopeProfiler.Track(tracked);

        tracked._PhysicsProcess(UnitHarness.PhysicsFrameDelta);
        other._PhysicsProcess(UnitHarness.PhysicsFrameDelta);
        var physics = RopeProfiler.TakeSnapshot();

        tracked.RenderMode = RopeRenderMode.Process;
        other.RenderMode = RopeRenderMode.Process;
        tracked._Process(UnitHarness.PhysicsFrameDelta);
        other._Process(UnitHarness.PhysicsFrameDelta);
        var processDraw = RopeProfiler.TakeSnapshot();

        AssertThat(physics.Steps).IsEqual(1);
        AssertThat(physics.GetMicroseconds(RopePhase.Total)).IsGreater(0.0);
        AssertThat(physics.GetMicroseconds(RopePhase.Constraints)).IsGreater(0.0);
        AssertThat(physics.GetMicroseconds(RopePhase.Draw)).IsGreater(0.0);
        AssertThat(physics.GetOutsideScopes(RopePhase.DrawOutsideStep)).IsEqual(0);
        AssertThat(processDraw.Steps).IsEqual(0);
        AssertThat(processDraw.GetMicroseconds(RopePhase.Draw)).IsEqual(0.0);
        AssertThat(processDraw.GetOutsideScopes(RopePhase.DrawOutsideStep)).IsEqual(1);
        AssertThat(processDraw.GetOutsideMicroseconds(RopePhase.DrawOutsideStep)).IsGreater(0.0);
    }

    [TestCase]
    public async Task RigidRopesCountTheirStepAndParticipateInTheTrackedSelection()
    {
        var tracked = UnitHarness.CreateRigidRope(simulationSegments: 4, ropeLength: 1.0f);
        var other = UnitHarness.CreateRigidRope(simulationSegments: 4, ropeLength: 1.0f);
        tracked.RenderMode = RopeRenderMode.Physics;
        other.RenderMode = RopeRenderMode.Physics;
        await UnitHarness.LoadAsync(tracked, other);

        RopeProfiler.Reset();
        RopeProfiler.IsEnabled = true;
        tracked._PhysicsProcess(UnitHarness.PhysicsFrameDelta);
        other._PhysicsProcess(UnitHarness.PhysicsFrameDelta);
        var unfiltered = RopeProfiler.TakeSnapshot();

        RopeProfiler.Track(tracked);
        tracked._PhysicsProcess(UnitHarness.PhysicsFrameDelta);
        other._PhysicsProcess(UnitHarness.PhysicsFrameDelta);
        var physics = RopeProfiler.TakeSnapshot();

        tracked.RenderMode = RopeRenderMode.Process;
        other.RenderMode = RopeRenderMode.Process;
        tracked._Process(UnitHarness.PhysicsFrameDelta);
        other._Process(UnitHarness.PhysicsFrameDelta);
        var processDraw = RopeProfiler.TakeSnapshot();

        AssertThat(unfiltered.Steps).IsEqual(2);
        AssertThat(unfiltered.GetMicroseconds(RopePhase.Total)).IsGreater(0.0);
        AssertThat(unfiltered.GetMicroseconds(RopePhase.Draw)).IsGreater(0.0);
        AssertThat(physics.Steps).IsEqual(1);
        AssertThat(physics.GetMicroseconds(RopePhase.Total)).IsGreater(0.0);
        AssertThat(physics.GetMicroseconds(RopePhase.Draw)).IsGreater(0.0);
        AssertThat(processDraw.Steps).IsEqual(0);
        AssertThat(processDraw.GetOutsideScopes(RopePhase.DrawOutsideStep)).IsEqual(1);
        AssertThat(processDraw.GetOutsideMicroseconds(RopePhase.DrawOutsideStep)).IsGreater(0.0);
    }

    // The profiler is process-wide, so every case hands back a disabled profiler with no tracked selection for whatever runs next.
    [AfterTest]
    public void DisableProfiler()
    {
        RopeProfiler.IsEnabled = false;
        RopeProfiler.ClearTrackedRopes();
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

    private static long StartedMicrosecondsAgo(int microseconds)
    {
        return Stopwatch.GetTimestamp() - (Stopwatch.Frequency * microseconds / 1_000_000);
    }

    #endregion
}
