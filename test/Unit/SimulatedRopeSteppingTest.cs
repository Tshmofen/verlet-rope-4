using GdUnit4;
using Godot;
using System.Collections.Generic;
using System.Threading.Tasks;
using VerletRope4.Data;
using VerletRope4.Physics;
using VerletRope4.Tests.Unit.Harness;
using static GdUnit4.Assertions;

namespace VerletRope4.Tests.Unit;

/// <summary>
/// When a simulated rope steps at all: a frame long enough to be a freeze, the gate
/// <see cref="VerletRopeSimulated.SimulationRate"/> puts in front of the step, the <see cref="RopeSimulationBehavior"/> the
/// node is configured with, and the screen notifier that disables an invisible rope. Every gate is paired with a rope that
/// has to keep moving, so a rope that never simulated cannot pass as one that was skipped.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class SimulatedRopeSteppingTest
{
    /// <summary> A frame that took longer than <see cref="VerletRopeSimulated.DeltaSkipMs"/> is a freeze or a stall, so the rope is not stepped with it. </summary>
    [TestCase]
    public async Task FrameLongerThanDeltaSkipDoesNotStepTheRope()
    {
        var rope = UnitHarness.CreateSimulatedRope();

        await UnitHarness.LoadAsync(rope);

        var before = rope.GetParticlePosition(-1);
        rope._PhysicsProcess(0.5);
        var afterSkipped = rope.GetParticlePosition(-1);

        rope._PhysicsProcess(UnitHarness.PhysicsFrameDelta);
        var afterStep = rope.GetParticlePosition(-1);

        AssertThat(afterSkipped.DistanceTo(before)).IsLess(0.0001f);
        AssertThat(afterStep.DistanceTo(afterSkipped)).IsGreater(0.0001f);
    }

    /// <summary>
    /// At the default rate of 0 the rope steps once per frame, which is the control the gated rope is measured against.
    /// </summary>
    [TestCase]
    public async Task SimulationRateAtZeroStepsEveryFrame()
    {
        var rope = CreateCountedRope(simulationRate: 0, out var steps);

        await UnitHarness.LoadAsync(rope);

        var baseline = steps.Count;
        UnitHarness.StepFrames(rope, 60);

        AssertThat(steps.Count - baseline).OverrideFailureMessage($"the rope stepped {steps.Count - baseline} times over 60 frames at rate 0").IsEqual(60);
    }

    /// <summary>
    /// <see cref="VerletRopeSimulated.SimulationRate"/> gates the step on the delta a rope has accumulated and never runs
    /// more than once in a physics frame.
    /// </summary>
    [TestCase]
    public async Task SimulationRateAtThirtyStepsOncePerThreeFrames()
    {
        var rope = CreateCountedRope(simulationRate: 30, out var steps);

        await UnitHarness.LoadAsync(rope);

        var baseline = steps.Count;
        UnitHarness.StepFrames(rope, 60);

        var stepCount = steps.Count - baseline;

        // Measured 20 steps for 60 frames at a configured 30: the loop accumulates the frame delta as a double while the
        // gate is the float `1f / SimulationRate`, so two frames of 1/60 still fall a hair under 1/30 and every third frame
        // fires. The bound leaves room for that margin without accepting a gate that fires every second frame, which is 30.
        AssertThat(stepCount).OverrideFailureMessage($"the rope stepped {stepCount} times over 60 frames at rate 30").IsBetween(19, 21);
    }

    /// <summary>
    /// <see cref="RopeSimulationBehavior.None"/> turns the step off even for a rope that is stepped by hand. The preprocess
    /// frames have to be off, because they outrank the behavior and step the rope once more after it was created.
    /// </summary>
    [TestCase]
    public async Task SimulationBehaviorNoneFreezesTheRope()
    {
        var frozen = UnitHarness.CreateSimulatedRope();
        frozen.SimulationBehavior = RopeSimulationBehavior.None;
        frozen.PreprocessIterations = 0;

        var stepping = UnitHarness.CreateSimulatedRope();

        await UnitHarness.LoadAsync(frozen, stepping);

        var frozenMovement = UnitHarness.StepAndMeasureMovement(frozen, 10);
        var steppingMovement = UnitHarness.StepAndMeasureMovement(stepping, 10);

        // Measured 0 m against 0.2427 m of the control rope over the same 10 steps.
        AssertThat(frozen.GetParticleCount()).IsEqual(10);
        AssertThat(frozenMovement).OverrideFailureMessage($"the frozen rope moved {frozenMovement:F4} m").IsLess(0.0001f);
        AssertThat(steppingMovement).OverrideFailureMessage($"the control rope moved {steppingMovement:F4} m").IsGreater(0.01f);
    }

    /// <summary>
    /// Headless a mesh is never on screen, so <see cref="VerletRopeSimulated.IsDisabledWhenInvisible"/> - on by default -
    /// skips the step entirely until the flag is turned off.
    /// </summary>
    [TestCase]
    public async Task RopeWithAnInvisibleMeshDoesNotSimulate()
    {
        var notified = UnitHarness.CreateSimulatedRope();
        notified.UseVisibleOnScreenNotifier = true;

        var notifiedButAlwaysSimulated = UnitHarness.CreateSimulatedRope();
        notifiedButAlwaysSimulated.UseVisibleOnScreenNotifier = true;
        notifiedButAlwaysSimulated.IsDisabledWhenInvisible = false;

        await UnitHarness.LoadAsync(notified, notifiedButAlwaysSimulated);

        var notifiedMovement = UnitHarness.StepAndMeasureMovement(notified, 10);
        var notifiedButAlwaysSimulatedMovement = UnitHarness.StepAndMeasureMovement(notifiedButAlwaysSimulated, 10);

        // Measured 0 m against 0.3817 m of the rope that is not disabled off screen.
        AssertThat(UnitHarness.GetMesh(notified).IsRopeVisible).IsFalse();
        AssertThat(notifiedMovement).OverrideFailureMessage($"the rope off screen moved {notifiedMovement:F4} m").IsLess(0.0001f);
        AssertThat(notifiedButAlwaysSimulatedMovement).OverrideFailureMessage($"the rope that is not disabled off screen moved {notifiedButAlwaysSimulatedMovement:F4} m").IsGreater(0.01f);
    }

    #region Utility

    private static VerletRopeSimulated CreateCountedRope(int simulationRate, out List<double> steps)
    {
        var rope = UnitHarness.CreateSimulatedRope();
        rope.SimulationRate = simulationRate;
        steps = [];
        rope.SimulationStep += steps.Add;

        return rope;
    }

    #endregion
}
