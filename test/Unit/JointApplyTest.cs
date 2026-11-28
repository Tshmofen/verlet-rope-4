using GdUnit4;
using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;
using VerletRope4.Physics;
using VerletRope4.Physics.Joints;
using VerletRope4.Tests.Unit.Harness;
using static GdUnit4.Assertions;

namespace VerletRope4.Tests.Unit;

/// <summary>
/// The attachment snapshot every reactive joint property goes through: a write that changes nothing leaves the chain where
/// it is, a write that moves an attachment re-lays it, and a joint that leaves the tree releases the rope it was connected
/// to. A joint is covered by what it does to its rope instead of one case per joint type.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class JointApplyTest
{
    [TestCase]
    public async Task UnchangedAttachmentWriteLeavesTheChainAlone()
    {
        var rope = CreateRope(out var anchor, out var joint);

        await UnitHarness.LoadAsync(rope);

        var bodies = UnitHarness.CollectBodies(rope);
        joint.StartCustomLocation = anchor;

        await UnitHarness.AfterDeferredApply(rope);

        var bodiesAfterWrite = UnitHarness.CollectBodies(rope);

        AssertThat(bodies.Count).IsEqual(4);
        AssertThat(bodiesAfterWrite.Count).IsEqual(4);
        AssertThat(bodiesAfterWrite.All(body => bodies.Contains(body))).IsTrue();
    }

    [TestCase]
    public async Task ChangedAttachmentWriteRebuildsTheChainAtTheNewAnchor()
    {
        var rope = CreateRope(out _, out var joint);
        var otherAnchor = new Node3D { Name = "OtherAnchor", Position = new Vector3(0.0f, 0.0f, 2.0f) };
        rope.AddChild(otherAnchor);

        await UnitHarness.LoadAsync(rope);

        var bodies = UnitHarness.CollectBodies(rope);
        joint.StartCustomLocation = otherAnchor;

        await UnitHarness.AfterDeferredApply(rope);

        var bodiesAfterWrite = UnitHarness.CollectBodies(rope);

        AssertThat(bodiesAfterWrite.Count).IsEqual(4);
        AssertThat(bodiesAfterWrite.Any(body => bodies.Contains(body))).IsFalse();
        AssertThat(rope.GetParticlePosition(0).DistanceTo(otherAnchor.GlobalPosition)).IsLess(0.1f);
    }

    /// <summary>
    /// While the joint is still there the rope refuses an attachment write, and once it has left the tree the same write
    /// goes through and the chain it built stays where it was.
    /// </summary>
    [TestCase]
    public async Task LeavingTheTreeDetachesTheJointFromTheRope()
    {
        var rope = CreateRope(out _, out var joint);

        await UnitHarness.LoadAsync(rope);

        var bodies = UnitHarness.CollectBodies(rope);
        var thrownWhileConnected = UnitHarness.CatchException(() => rope.SetAttachmentPoints(null, null, null, null));

        rope.RemoveChild(joint);

        var thrownAfterLeaving = UnitHarness.CatchException(() => rope.SetAttachmentPoints(null, null, null, null));
        var bodiesAfterLeaving = UnitHarness.CollectBodies(rope);

        AssertThat(bodies.Count).IsEqual(4);
        AssertThat(thrownWhileConnected is ApplicationException).IsTrue();
        AssertThat(thrownAfterLeaving == null).OverrideFailureMessage($"the rope still holds the joint it left: {thrownAfterLeaving}").IsTrue();
        AssertThat(bodiesAfterLeaving.Count).IsEqual(4);
        AssertThat(bodiesAfterLeaving.All(body => bodies.Contains(body))).IsTrue();
    }

    #region Utility

    /// <summary> A rigid rope with a rigid joint whose start attachment is a marker node. </summary>
    private static VerletRopeRigid CreateRope(out Node3D anchor, out VerletJointRigid joint)
    {
        var rope = new VerletRopeRigid
        {
            SimulationSegments = 4,
            RopeLength = 1.0f,
            UseVisibleOnScreenNotifier = false
        };

        anchor = new Node3D { Name = "Anchor" };
        joint = new VerletJointRigid { Name = "JointRigid", StartCustomLocation = anchor };
        rope.AddChild(anchor);
        rope.AddChild(joint);

        return rope;
    }

    #endregion
}
