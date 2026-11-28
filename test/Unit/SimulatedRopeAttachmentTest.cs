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
/// What a simulated rope is tied to: the pin that holds its start at the rope node, the attachment points it can be given
/// by hand or through a joint, and the refusal that keeps a manual assignment from fighting the joint that owns them.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class SimulatedRopeAttachmentTest
{
    /// <summary> A rope that starts and ends on the same point is jittered apart on creation, so the pin is judged after the first step. </summary>
    [TestCase]
    public async Task StartParticleStaysPinnedToTheRopeNodePosition()
    {
        var rope = UnitHarness.CreateSimulatedRope(simulationParticles: 8, ropeLength: 2.0f);
        rope.Position = new Vector3(0.0f, 5.0f, 0.0f);

        await UnitHarness.LoadAsync(rope);
        UnitHarness.StepFrames(rope, 10);

        var pinnedPosition = rope.GetParticlePosition(0);
        UnitHarness.StepFrames(rope, 30);

        AssertThat(rope.GetParticle(0).HasValue).IsTrue();
        AssertThat(rope.GetParticle(0)!.Value.IsAttached).IsTrue();
        AssertThat(pinnedPosition.DistanceTo(rope.GlobalPosition)).IsLess(0.001f);
        AssertThat(rope.GetParticlePosition(0).DistanceTo(pinnedPosition)).IsLess(0.001f);
    }

    /// <summary> A rope is laid out between its markers, so a new end marker has to move the end particle without a forced reset. </summary>
    [TestCase]
    public async Task ManualAttachmentPointsLayTheRopeBetweenTheNodes()
    {
        var rope = UnitHarness.CreateSimulatedRope(simulationParticles: 6, ropeLength: 2.0f);
        // Both markers sit away from the rope node, so a particle that fell back to the node position cannot pass as attached.
        var startMarker = new Node3D { Name = "StartMarker", Position = new Vector3(0.0f, 1.0f, 0.0f) };
        var endMarker = new Node3D { Name = "EndMarker", Position = new Vector3(0.0f, 1.0f, 2.0f) };
        var otherEndMarker = new Node3D { Name = "OtherEndMarker", Position = new Vector3(0.0f, 1.0f, 4.0f) };
        rope.AddChild(startMarker);
        rope.AddChild(endMarker);
        rope.AddChild(otherEndMarker);

        await UnitHarness.LoadAsync(rope);

        rope.SetAttachmentPoints(null, startMarker, null, endMarker);
        rope.CreateRope();

        AssertThat(rope.GetParticlePosition(0).DistanceTo(startMarker.GlobalPosition)).IsLess(0.05f);
        AssertThat(rope.GetParticlePosition(-1).DistanceTo(endMarker.GlobalPosition)).IsLess(0.05f);
        AssertThat(rope.GetParticle(-1)!.Value.IsAttached).IsTrue();

        rope.SetAttachmentPoints(null, startMarker, null, otherEndMarker);
        rope.CreateRope(false);

        AssertThat(rope.GetParticlePosition(0).DistanceTo(startMarker.GlobalPosition)).IsLess(0.05f);
        AssertThat(rope.GetParticlePosition(-1).DistanceTo(otherEndMarker.GlobalPosition)).IsLess(0.05f);
    }

    /// <summary> A joint owns the attachment points of its rope, so a manual assignment next to it would leave the two fighting over where the rope ends. </summary>
    [TestCase]
    public void SetAttachmentPointsIsRefusedWhileAJointIsConnected()
    {
        var rope = AutoFree(new VerletRopeSimulated());
        var joint = AutoFree(new VerletJointSimulated());
        rope.SetJoint(joint, false);

        var thrown = UnitHarness.CatchException(() => rope.SetAttachmentPoints(null, null, null, null));
        var thrownWithoutJoint = UnitHarness.CatchException(() => AutoFree(new VerletRopeSimulated()).SetAttachmentPoints(null, null, null, null));

        AssertThat(thrown is ApplicationException).IsTrue();
        AssertThat(thrown!.Message.Contains("while joint is connected")).IsTrue();
        AssertThat(thrownWithoutJoint == null).IsTrue();
    }

    /// <summary>
    /// A body handed to a joint is the node the rope end is written from on every step, so a body that moves takes the end
    /// particle with it - a static body never moves on its own, which leaves the attachment as the only thing that can.
    /// </summary>
    [TestCase]
    public async Task RopeEndFollowsTheAttachmentBody()
    {
        var rope = UnitHarness.CreateSimulatedRope(simulationParticles: 6, ropeLength: 1.5f);
        var endBody = new StaticBody3D { Name = "EndBody", Position = new Vector3(0.0f, 0.0f, 1.5f) };
        var joint = new VerletJointSimulated { Name = "JointSimulated", EndBody = endBody };
        rope.AddChild(endBody);
        rope.AddChild(joint);

        await UnitHarness.LoadAsync(rope);

        AssertThat(rope.GetParticle(-1)!.Value.IsAttached).IsTrue();
        AssertThat(rope.GetParticlePosition(-1).DistanceTo(endBody.GlobalPosition)).IsLess(0.001f);

        endBody.Position = new Vector3(0.0f, 1.0f, 1.5f);
        rope._PhysicsProcess(UnitHarness.PhysicsFrameDelta);

        AssertThat(rope.GetParticlePosition(-1).DistanceTo(endBody.GlobalPosition)).IsLess(0.001f);
    }
}
