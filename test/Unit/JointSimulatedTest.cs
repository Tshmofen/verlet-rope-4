using GdUnit4;
using Godot;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using VerletRope4.Data;
using VerletRope4.Physics;
using VerletRope4.Physics.Joints;
using VerletRope4.Tests.Unit.Harness;
using static GdUnit4.Assertions;

namespace VerletRope4.Tests.Unit;

/// <summary> Configuration, collision exceptions and deferred applies of <see cref="VerletJointSimulated"/>. </summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class JointSimulatedTest
{
    [TestCase]
    public void UnconfiguredJointWarnsAboutItsMissingConnectionPoints()
    {
        var joint = AutoFree(new VerletJointSimulated());
        var warnings = joint._GetConfigurationWarnings();

        AssertThat(warnings.Length).IsEqual(2);
        AssertThat(warnings.Any(warning => warning.Contains("No custom connection points"))).IsTrue();
        AssertThat(warnings.Any(warning => warning.Contains("without an associated rope"))).IsTrue();
    }

    [TestCase]
    public void ConfiguredJointReportsNoWarnings()
    {
        var rope = AutoFree(new VerletRopeSimulated());
        var body = AutoFree(new RigidBody3D());
        var joint = AutoFree(new VerletJointSimulated { VerletRope = rope, StartBody = body });

        AssertThat(joint._GetConfigurationWarnings().Length).IsEqual(0);
    }

    /// <summary>
    /// A distance joint without bodies cannot pull anything, and a joint on a rope that stops while invisible can lose the
    /// rope off screen.
    /// </summary>
    [TestCase]
    public void DistanceJointWarnsAboutMissingBodiesAndAVisibilityGatedRope()
    {
        var rope = AutoFree(new VerletRopeSimulated { IsDisabledWhenInvisible = true });
        var joint = AutoFree(new VerletJointSimulated { VerletRope = rope, JointMaxDistance = 2.0f });
        var warnings = joint._GetConfigurationWarnings();

        AssertThat(warnings.Any(warning => warning.Contains(nameof(VerletJointSimulated.JointMaxDistance)))).IsTrue();
        AssertThat(warnings.Any(warning => warning.Contains(nameof(VerletRopeSimulated.IsDisabledWhenInvisible)))).IsTrue();
    }

    [TestCase]
    public void JointFindsItsRopeAsTheParentNode()
    {
        var rope = AutoFree(new VerletRopeSimulated());
        var joint = AutoFree(new VerletJointSimulated());
        rope.AddChild(joint);
        joint.ResetJoint(false);

        AssertThat(joint.VerletRope).IsSame(rope);
    }

    /// <summary> The ignore flags are pushed into the rope's collision exceptions, which is where the case reads them. </summary>
    [TestCase]
    public async Task CollisionIgnoreFlagsReachTheRopeAsBodyRids()
    {
        var startBody = new RigidBody3D { Name = "StartBody" };
        var endBody = new RigidBody3D { Name = "EndBody" };
        var rope = CreateHeadlessRope();
        var joint = new VerletJointSimulated { Name = "JointSimulated", VerletRope = rope, StartBody = startBody, EndBody = endBody };
        rope.AddChild(startBody);
        rope.AddChild(endBody);
        rope.AddChild(joint);

        ISceneRunner.Load(rope);
        await UnitHarness.AfterDeferredApply(rope);

        // Both bodies are ignored out of the box, which is the default of both ignore flags.
        var exceptions = GetCollisionExceptions(rope);

        AssertThat(exceptions.Count).IsEqual(2);
        AssertThat(exceptions.Contains(startBody.GetRid())).IsTrue();
        AssertThat(exceptions.Contains(endBody.GetRid())).IsTrue();

        joint.IgnoreStartBodyCollision = false;
        await UnitHarness.AfterDeferredApply(rope);

        exceptions = GetCollisionExceptions(rope);

        AssertThat(exceptions.Count).IsEqual(1);
        AssertThat(exceptions.Contains(endBody.GetRid())).IsTrue();

        joint.IgnoreEndBodyCollision = false;
        await UnitHarness.AfterDeferredApply(rope);

        AssertThat(GetCollisionExceptions(rope).Count).IsEqual(0);

        joint.IgnoreStartBodyCollision = true;
        await UnitHarness.AfterDeferredApply(rope);

        exceptions = GetCollisionExceptions(rope);

        AssertThat(exceptions.Count).IsEqual(1);
        AssertThat(exceptions[0] == startBody.GetRid()).IsTrue();
    }

    /// <summary>
    /// The distance joint values are read on every frame, so a write of one has to reach the child joint that reads them.
    /// </summary>
    [TestCase]
    public async Task ConfigurationWritesReachTheDistanceJoint()
    {
        var startBody = new RigidBody3D { Name = "StartBody" };
        var simulatedRope = CreateHeadlessRope();
        var simulatedJoint = new VerletJointSimulated { Name = "JointSimulated", StartBody = startBody };
        simulatedRope.AddChild(startBody);
        simulatedRope.AddChild(simulatedJoint);
        ISceneRunner.Load(simulatedRope);
        await UnitHarness.AfterDeferredApply(simulatedRope);

        simulatedJoint.JointMaxDistance = 1.0f;
        simulatedJoint.JointMaxForce = 25.0f;
        simulatedJoint.JointForceEasing = 0.5f;
        await UnitHarness.AfterDeferredApply(simulatedRope);
        var distanceJoint = simulatedJoint.GetChildren().OfType<DistanceForceJoint>().FirstOrDefault();

        AssertThat(distanceJoint == null).OverrideFailureMessage("the distance joint values were written but no distance joint was configured for them").IsFalse();
        AssertThat(distanceJoint!.MaxDistance).IsEqualApprox(1.0f, 0.0001f);
        AssertThat(distanceJoint.MaxForce).IsEqualApprox(25.0f, 0.0001f);
        AssertThat(distanceJoint.ForceEasing).IsEqualApprox(0.5f, 0.0001f);
    }

    /// <summary> Only an attachment or a rope change may re-lay the rope, so a configuration write has to leave it where it hangs. </summary>
    [TestCase]
    public async Task ConfigurationWritesLeaveTheRopeWhereItIs()
    {
        var startBody = new RigidBody3D { Name = "StartBody" };
        var simulatedRope = CreateHeadlessRope();
        var simulatedJoint = new VerletJointSimulated { Name = "JointSimulated", StartBody = startBody };
        simulatedRope.AddChild(startBody);
        simulatedRope.AddChild(simulatedJoint);
        ISceneRunner.Load(simulatedRope);
        await UnitHarness.AfterDeferredApply(simulatedRope);

        for (var frame = 0; frame < 60; frame++)
        {
            simulatedRope._PhysicsProcess(UnitHarness.PhysicsFrameDelta);
        }

        var hangingDistance = UnitHarness.GetFarthestParticleDistance(simulatedRope, simulatedRope.GlobalPosition);
        // The rope unwraps out of the 5 mm clump it starts as at whatever pace the initial jitter decides, so only that it
        // left the clump is asserted: measured between 1.22 m and 1.52 m of a 1.5 m rope over 60 draws.
        AssertThat(hangingDistance).OverrideFailureMessage($"the rope still hangs in its start clump, {hangingDistance:F2} m from it").IsGreater(0.1f);

        simulatedJoint.JointMaxDistance = 1.0f;
        simulatedJoint.JointMaxForce = 25.0f;
        simulatedJoint.JointForceEasing = 0.5f;

        await UnitHarness.AfterDeferredApply(simulatedRope);
        // A re-laid rope is back in that clump, within a centimetre of its start; this one still hangs where it did.
        var distanceAfterWrites = UnitHarness.GetFarthestParticleDistance(simulatedRope, simulatedRope.GlobalPosition);

        AssertThat(distanceAfterWrites).OverrideFailureMessage($"the rope was re-laid: hanging {hangingDistance:F2}, now {distanceAfterWrites:F2}").IsGreater(hangingDistance * 0.5f);
    }

    /// <summary> A reload re-applies the joint, so the rope is laid out again to where its attachment point moved. </summary>
    [TestCase]
    public async Task ScriptReloadOnTheJointLaysTheRopeOutToTheMovedAttachmentPoint()
    {
        var rope = CreateHeadlessRope();
        var endAnchor = new Node3D { Name = "EndAnchor", Position = new Vector3(0.0f, 0.0f, 1.0f) };
        var joint = new VerletJointSimulated { Name = "JointSimulated", EndCustomLocation = endAnchor };
        rope.AddChild(endAnchor);
        rope.AddChild(joint);
        ISceneRunner.Load(rope);
        await UnitHarness.AfterDeferredApply(rope);

        AssertThat(rope.GetParticlePosition(-1).DistanceTo(endAnchor.GlobalPosition)).IsLess(0.05f);
        endAnchor.Position = new Vector3(0.0f, 0.0f, 2.0f);
        joint.OnAfterDeserialize();
        await UnitHarness.AfterDeferredApply(rope);

        AssertThat(rope.GetParticle(-1)!.Value.IsAttached).IsTrue();
        AssertThat(rope.GetParticlePosition(-1).DistanceTo(endAnchor.GlobalPosition)).IsLess(0.05f);
        AssertThat(rope.GetParticleCount()).IsEqual(6);
    }

    #region Utility

    /// <summary> Created on ready and not gated by a screen notifier, which never reports on screen headless. </summary>
    private static VerletRopeSimulated CreateHeadlessRope()
    {
        return new VerletRopeSimulated
        {
            SimulationParticles = 6,
            RopeLength = 1.5f,
            UseVisibleOnScreenNotifier = false,
            IsDisabledWhenInvisible = false,
            SimulationBehavior = RopeSimulationBehavior.Editor
        };
    }

    /// <summary> The bodies the rope leaves out of its collision rays. </summary>
    private static List<Rid> GetCollisionExceptions(VerletRopeSimulated rope)
    {
        var field = typeof(VerletRopeSimulated).GetField("_collisionExceptions", BindingFlags.Instance | BindingFlags.NonPublic);
        var exceptions = field?.GetValue(rope) as List<Rid>;

        AssertThat(exceptions == null)
            .OverrideFailureMessage($"`{nameof(VerletRopeSimulated)}` no longer keeps its collision exceptions in `_collisionExceptions`.")
            .IsFalse();

        return exceptions;
    }

    #endregion
}
