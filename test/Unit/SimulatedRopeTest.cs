using GdUnit4;
using Godot;
using System;
using System.Threading.Tasks;
using VerletRope4.Physics;
using VerletRope4.Physics.Joints;
using VerletRope4.Tests.Unit.Harness;
using static GdUnit4.Assertions;

namespace VerletRope4.Tests.Unit;

/// <summary>
/// Structure and lifecycle of a simulated rope: the shape it is created with, the documented defaults it starts from, the
/// writes that tear it down or lay it out again, and the segment polyline it hands the editor. What moves it, when it steps,
/// what it collides with and what it is attached to are covered by the sibling suites.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class SimulatedRopeTest
{
    [TestCase]
    public async Task RopeIsCreatedOnReadyWithTheConfiguredParticles()
    {
        var rope = UnitHarness.CreateSimulatedRope(simulationParticles: 8, ropeLength: 2.0f);

        AssertThat(rope.IsRopeCreated).IsFalse();

        await UnitHarness.LoadAsync(rope);

        AssertThat(rope.IsRopeCreated).IsTrue();
        AssertThat(rope.GetParticleCount()).IsEqual(8);
    }

    [TestCase]
    public void NewRopeStartsWithTheDocumentedDefaults()
    {
        var rope = AutoFree(new VerletRopeSimulated());

        AssertThat(rope.IsCreatedOnReady).IsTrue();
        AssertThat(rope.SimulationParticles).IsEqual(10);
        AssertThat(rope.RopeLength).IsEqualApprox(3.0f, 0.0001f);
        AssertThat(rope.RopeWidth).IsEqualApprox(0.07f, 0.0001f);
        AssertThat(rope.ApplyGravity).IsTrue();
        // Both are read by the step itself, so a changed default would move the bounds every hand-stepped case uses.
        AssertThat(rope.DeltaSkipMs).IsEqual(300);
        AssertThat(rope.PreprocessIterations).IsEqual(3);
    }

    [TestCase]
    public void SimulationParticlesIsClampedToTheSupportedRange()
    {
        var rope = AutoFree(new VerletRopeSimulated());

        rope.SimulationParticles = 1;
        AssertThat(rope.SimulationParticles).IsEqual(3);

        rope.SimulationParticles = 500;
        AssertThat(rope.SimulationParticles).IsEqual(100);
    }

    [TestCase]
    public async Task ParticleLookupHandlesNegativeAndOutOfRangeIndexes()
    {
        var rope = UnitHarness.CreateSimulatedRope(simulationParticles: 6, ropeLength: 1.5f);

        await UnitHarness.LoadAsync(rope);

        AssertThat(rope.GetParticle(-1)!.Value.PositionCurrent).IsEqual(rope.GetParticle(5)!.Value.PositionCurrent);
        AssertThat(rope.GetParticle(-6).HasValue).IsTrue();
        AssertThat(rope.GetParticle(6) == null).IsTrue();
        AssertThat(rope.GetParticle(-7) == null).IsTrue();
        AssertThat(rope.GetParticlePosition(42)).IsEqual(Vector3.Zero);
    }

    /// <summary> A simulated rope solves towards its new length, so the constraint pull reels it in without any particle being re-laid. </summary>
    [TestCase]
    public async Task RopeLengthWriteReelsTheRopeIn()
    {
        var rope = UnitHarness.CreateSimulatedRope(simulationParticles: 12, ropeLength: 3.0f);

        await UnitHarness.LoadAsync(rope);

        UnitHarness.StepFrames(rope, 30);
        var hangingLength = rope.GetCurrentRopeLength();

        rope.RopeLength = 0.6f;
        UnitHarness.StepFrames(rope, 30);
        var reeledLength = rope.GetCurrentRopeLength();

        AssertThat(hangingLength).IsGreater(2.0f);
        AssertThat(reeledLength).IsLess(1.0f);
        AssertThat(reeledLength).IsGreater(0.3f);
        AssertThat(rope.GetParticleCount()).IsEqual(12);
    }

    [TestCase]
    public async Task DestroyRopeRemovesTheParticleData()
    {
        var rope = UnitHarness.CreateSimulatedRope();

        await UnitHarness.LoadAsync(rope);
        rope.DestroyRope();

        AssertThat(rope.IsRopeCreated).IsFalse();
        AssertThat(rope.GetParticleCount()).IsEqual(0);
        AssertThat(rope.GetParticle(0) == null).IsTrue();
    }

    [TestCase]
    public async Task SimulationParticlesWriteRelaysTheRopeOnTheNextFrame()
    {
        var rope = UnitHarness.CreateSimulatedRope(simulationParticles: 10, ropeLength: 3.0f);

        await UnitHarness.LoadAsync(rope);

        rope.SimulationParticles = 20;

        await UnitHarness.AfterDeferredApply(rope);

        AssertThat(rope.GetParticleCount()).IsEqual(20);
        AssertThat(rope.IsRopeCreated).IsTrue();
    }

    /// <summary>
    /// A script reload throws away everything the rope built in memory, so the node recreates it from a deferred call and
    /// nothing exists in the frame that scheduled it.
    /// </summary>
    [TestCase]
    public async Task ScriptReloadCreatesTheRopeAgainOnADeferredCall()
    {
        var rope = UnitHarness.CreateSimulatedRope(simulationParticles: 8, ropeLength: 2.0f);

        await UnitHarness.LoadAsync(rope);
        rope.DestroyRope();
        rope.OnAfterDeserialize();

        AssertThat(rope.IsRopeCreated).IsFalse();

        await UnitHarness.AfterDeferredApply(rope);

        AssertThat(rope.IsRopeCreated).IsTrue();
        AssertThat(rope.GetParticleCount()).IsEqual(8);
    }

    /// <summary>
    /// `Reset Rope` is the shape reset behind the quick button, and re-laying from the start point is the only way back to
    /// the shape the scene starts with.
    /// </summary>
    [TestCase]
    public async Task CreateRopeLaysALiveRopeOutFromItsStartPoint()
    {
        var rope = UnitHarness.CreateSimulatedRope(simulationParticles: 8, ropeLength: 2.0f);
        // Without preprocessed frames the rope is judged as it was laid out, before the solver starts spreading the jitter.
        rope.PreprocessIterations = 0;

        await UnitHarness.LoadAsync(rope);
        UnitHarness.StepFrames(rope, 90);

        var unwrappedDistance = GetFarthestParticleDistance(rope, rope.GlobalPosition);

        rope.CreateRope();
        var relayedDistance = GetFarthestParticleDistance(rope, rope.GlobalPosition);

        AssertThat(unwrappedDistance).IsGreater(1.0f);
        AssertThat(relayedDistance).IsLess(0.02f);
        AssertThat(rope.GetParticleCount()).IsEqual(8);
    }

    /// <summary> A simulated rope only understands a simulated joint, and names the type it accepts instead. </summary>
    [TestCase]
    public void SimulatedRopeRejectsARigidJoint()
    {
        var rope = AutoFree(new VerletRopeSimulated());
        var joint = AutoFree(new VerletJointRigid());
        rope.SetJoint(joint, false);

        var thrown = UnitHarness.CatchException(() => rope.CreateRope());

        AssertThat(thrown is ApplicationException).IsTrue();
        AssertThat(thrown!.Message.Contains(nameof(VerletRopeSimulated))).IsTrue();
        AssertThat(thrown.Message.Contains(nameof(VerletJointSimulated))).IsTrue();
    }

    /// <summary>
    /// The gizmo draws the rope from this array, which is the editor's only view of where the particles are: every segment
    /// is written as a pair of points in the rope's own space.
    /// </summary>
    [TestCase]
    public async Task EditorSegmentsMirrorTheParticlePolyline()
    {
        var rope = UnitHarness.CreateSimulatedRope(simulationParticles: 5, ropeLength: 1.0f);
        rope.Position = new Vector3(2.0f, 1.0f, 0.0f);

        await UnitHarness.LoadAsync(rope);
        UnitHarness.StepFrames(rope, 5);

        var segments = rope.GetEditorSegments();

        AssertThat(segments.Length).IsEqual((rope.GetParticleCount() * 2) - 2);

        for (var i = 0; i < segments.Length; i++)
        {
            var particle = rope.ToLocal(rope.GetParticlePosition((i + 1) / 2));

            AssertThat(segments[i].DistanceTo(particle)).OverrideFailureMessage($"segment point {i} is {segments[i]}, the particle it draws is {particle}").IsLess(0.0001f);
        }
    }

    #region Utility

    private static float GetFarthestParticleDistance(VerletRopeSimulated rope, Vector3 point)
    {
        var farthestDistance = 0f;

        for (var i = 0; i < rope.GetParticleCount(); i++)
        {
            farthestDistance = Mathf.Max(farthestDistance, rope.GetParticlePosition(i).DistanceTo(point));
        }

        return farthestDistance;
    }

    #endregion
}
