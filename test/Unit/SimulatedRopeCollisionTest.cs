using GdUnit4;
using Godot;
using System.Threading.Tasks;
using VerletRope4.Data;
using VerletRope4.Physics;
using VerletRope4.Tests.Unit.Harness;
using static GdUnit4.Assertions;

namespace VerletRope4.Tests.Unit;

/// <summary>
/// Collision in a simulated rope: the self collision pass that keeps a folded rope from passing through itself, and the
/// raycast pass that stops a falling rope on the bodies around it. The body cases sample the lowest particle on every
/// frame, so a rope that only ends up on top of a body after having passed through it cannot pass the goal.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class SimulatedRopeCollisionTest
{
    /// <summary>
    /// A rope whose end anchor sits behind its start has to fold back through itself to reach it, and the pass only pushes
    /// the legs apart by a smoothing share per step while the constraints pull them back together - so the goal is that the
    /// legs end further apart than they do with the pass off, not that they reach the radius.
    /// </summary>
    [TestCase]
    public async Task SelfCollisionKeepsTheFoldedLegsFurtherApartThanWithoutIt()
    {
        var folded = CreateFoldedRope(isSelfColliding: true);
        var crossing = CreateFoldedRope(isSelfColliding: false);

        await UnitHarness.LoadAsync(folded, crossing);
        UnitHarness.StepFrames(folded, 120);
        UnitHarness.StepFrames(crossing, 120);

        var foldedDistance = GetSmallestFreeNonNeighborDistance(folded);
        var crossingDistance = GetSmallestFreeNonNeighborDistance(crossing);
        var radius = folded.SelfCollisionRadius;

        // Measured 0.1096 m with self collision on against 0.0756 m off, for a 0.12 m radius: the pass removes only a
        // smoothing share of an overlap per step while the constraints pull the legs back together.
        AssertThat(foldedDistance).OverrideFailureMessage($"the folded legs are {foldedDistance:F4} m apart for a {radius:F4} m radius").IsGreater(radius * 0.85f);
        AssertThat(crossingDistance).OverrideFailureMessage($"the folded legs are {crossingDistance:F4} m apart with self collision off").IsLess(radius * 0.8f);
    }

    /// <summary>
    /// A slack rope between two anchors sags below the body under it, and the raycast pass stops it: the goal is that no
    /// particle goes under the body's top face at any frame, and that the rope does reach the body - so a rope that only
    /// stretched part of the way cannot pass the goal.
    /// </summary>
    [TestCase]
    public async Task RopeStopsOnAStaticBodyInsteadOfFallingThroughIt()
    {
        var rope = CreateSaggingRope(RopeCollisionBehavior.SlideStretch);
        var body = CreateBody<StaticBody3D>(layer: 1);

        await UnitHarness.LoadAsync(body, rope);

        var lowest = StepAndGetLowestParticleY(rope, 120);

        // Measured -0.4991 m as the lowest any particle got across the 120 frames, which is the gap the raycast leaves
        // between the particle and the surface it hit: the ray checks 5 mm ahead, so anything further under the face is a
        // particle that went through it.
        AssertThat(lowest).OverrideFailureMessage($"the rope went to y = {lowest:F4} m under a body whose top is at {BodyTop:F4} m").IsGreater(BodyTop - 0.005f);
        AssertThat(lowest).OverrideFailureMessage($"the rope never got closer than y = {lowest:F4} m to a body whose top is at {BodyTop:F4} m").IsLess(BodyTop + 0.05f);
    }

    /// <summary>
    /// <see cref="VerletRopeSimulated.RopeCollisionBehavior"/> is the switch in front of the whole collision pass: with it at
    /// <see cref="RopeCollisionBehavior.None"/> the same rope and the same body let the rope through, which is what shows
    /// the body above is what stopped it.
    /// </summary>
    [TestCase]
    public async Task RopeWithCollisionsDisabledFallsThroughTheBody()
    {
        var rope = CreateSaggingRope(RopeCollisionBehavior.None);
        var body = CreateBody<StaticBody3D>(layer: 1);

        await UnitHarness.LoadAsync(body, rope);

        var lowest = StepAndGetLowestParticleY(rope, 120);

        // Measured -1.1493 m against the -0.4991 m the same rope reaches with collisions on: the sag carries it more than
        // half a metre under the top face the body would have stopped it at.
        AssertThat(lowest).OverrideFailureMessage($"the rope without collisions stopped at y = {lowest:F4} m over a body whose top is at {BodyTop:F4} m").IsLess(BodyTop - 0.2f);
    }

    /// <summary>
    /// The raycast is cast against <see cref="VerletRopeSimulated.StaticCollisionMask"/> and nothing else, so a body on a
    /// layer the mask does not name is invisible to the rope even though it is right under it - the rope that does name the
    /// body's layer is the control for the body's placement.
    /// </summary>
    [TestCase]
    public async Task StaticCollisionMaskDecidesWhichBodiesTheRopeSees()
    {
        var blind = CreateSaggingRope(RopeCollisionBehavior.SlideStretch, zOffset: 0.0f);
        var seeing = CreateSaggingRope(RopeCollisionBehavior.SlideStretch, zOffset: 3.0f);
        seeing.StaticCollisionMask = 2;
        var body = CreateBody<StaticBody3D>(layer: 2, centerZ: 2.5f, depth: 8.0f);

        await UnitHarness.LoadAsync(body, blind, seeing);

        var blindLowest = StepAndGetLowestParticleY(blind, 120);
        var seeingLowest = StepAndGetLowestParticleY(seeing, 120);

        // Measured -1.1493 m for the rope whose mask leaves the layer out, against -0.4991 m for the one that names it.
        AssertThat(blindLowest).OverrideFailureMessage($"the rope with a mask that does not name the body's layer stopped at y = {blindLowest:F4} m").IsLess(BodyTop - 0.2f);
        AssertThat(seeingLowest).OverrideFailureMessage($"the rope with a mask that names the body's layer went to y = {seeingLowest:F4} m").IsGreater(BodyTop - 0.005f);
    }

    /// <summary>
    /// With <see cref="RopeCollisionType.DynamicOnly"/> and no static mask the only body the rope can collide with is one
    /// the tracking pass found through <see cref="PhysicsDirectSpaceState3D"/>: a frozen <see cref="RigidBody3D"/> is such
    /// a body, standing still, so the rope has to be held above it the way the static body holds it.
    /// </summary>
    [TestCase]
    public async Task RopeRestsOnAFrozenRigidBody()
    {
        var rope = CreateSaggingRope(RopeCollisionBehavior.SlideStretch);
        rope.RopeCollisionType = RopeCollisionType.DynamicOnly;
        rope.StaticCollisionMask = 0;
        var body = CreateBody<RigidBody3D>(layer: 1);
        body.Freeze = true;

        await UnitHarness.LoadAsync(body, rope);

        var lowest = StepAndGetLowestParticleY(rope, 120);

        // Measured -0.4417 m: the dynamic pass checks 10 cm ahead of a particle where the static pass checks 5 mm, so the
        // rope is held further above the top face - but it is held, and nothing in the scene is on the rope's static mask.
        AssertThat(lowest).OverrideFailureMessage($"the rope went to y = {lowest:F4} m under a frozen rigid body whose top is at {BodyTop:F4} m").IsGreater(BodyTop - 0.005f);
        AssertThat(lowest).OverrideFailureMessage($"the rope never reached the frozen rigid body at y = {lowest:F4} m").IsLess(BodyTop + 0.1f);
    }

    #region Utility

    /// <summary> Top face of the box every body in this suite carries, above the anchors so only a sagging rope reaches it. </summary>
    private const float BodyTop = -0.5f;

    /// <summary> Thickness of that box, which is what places its centre a half thickness under the top face. </summary>
    private const float BodyThickness = 0.2f;

    /// <summary> The body every case here is stopped by: a box whose top face is <see cref="BodyTop"/>. </summary>
    private static T CreateBody<T>(uint layer, float centerZ = 1.0f, float depth = 4.0f) where T : PhysicsBody3D, new()
    {
        var body = new T
        {
            Name = typeof(T).Name,
            Position = new Vector3(0.0f, BodyTop - (BodyThickness * 0.5f), centerZ),
            CollisionLayer = layer
        };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(4.0f, BodyThickness, depth) } });

        return body;
    }

    private static VerletRopeSimulated CreateFoldedRope(bool isSelfColliding)
    {
        var rope = UnitHarness.CreateSimulatedRope(simulationParticles: 12, ropeLength: 2.0f);
        rope.IsDisabledWhenInvisible = false;
        var startAnchor = new Node3D { Name = "StartAnchor" };
        var endAnchor = new Node3D { Name = "EndAnchor", Position = new Vector3(0.0f, 0.0f, -0.05f) };
        rope.AddChild(startAnchor);
        rope.AddChild(endAnchor);
        rope.SetAttachmentPoints(null, startAnchor, null, endAnchor);
        rope.IsSelfColliding = isSelfColliding;
        // Pinned here so a default change cannot move the goal silently: 0.12 m and 0.4 are the node's own defaults.
        rope.SelfCollisionRadius = 0.12f;
        rope.SelfCollisionSmoothing = 0.4f;

        return rope;
    }

    /// <summary> A slack rope between two anchors two metres apart, so it sags well below the top face of a body under it. </summary>
    private static VerletRopeSimulated CreateSaggingRope(RopeCollisionBehavior behavior, float zOffset = 0.0f)
    {
        var rope = UnitHarness.CreateSimulatedRope(simulationParticles: 12, ropeLength: 3.0f);
        rope.IsDisabledWhenInvisible = false;
        rope.PreprocessIterations = 0;
        rope.RopeCollisionBehavior = behavior;
        var startAnchor = new Node3D { Name = "StartAnchor", Position = new Vector3(0.0f, 0.0f, zOffset) };
        var endAnchor = new Node3D { Name = "EndAnchor", Position = new Vector3(0.0f, 0.0f, zOffset + 2.0f) };
        rope.AddChild(startAnchor);
        rope.AddChild(endAnchor);
        rope.SetAttachmentPoints(null, startAnchor, null, endAnchor);

        return rope;
    }

    /// <summary> The lowest any particle got over the frames stepped, so a rope that passed through a body on the way cannot settle back above it unnoticed. </summary>
    private static float StepAndGetLowestParticleY(VerletRopeSimulated rope, int frames)
    {
        var lowest = GetLowestParticleY(rope);

        for (var frame = 0; frame < frames; frame++)
        {
            UnitHarness.StepFrames(rope, 1);
            lowest = Mathf.Min(lowest, GetLowestParticleY(rope));
        }

        return lowest;
    }

    /// <summary> The lowest particle of the rope as it stands, which is what a case compares against a body's top face. </summary>
    private static float GetLowestParticleY(VerletRopeSimulated rope)
    {
        var lowest = float.MaxValue;

        for (var i = 0; i < rope.GetParticleCount(); i++)
        {
            lowest = Mathf.Min(lowest, rope.GetParticlePosition(i).Y);
        }

        return lowest;
    }

    /// <summary>
    /// Closest two particles that are neither neighbours nor pinned, measured on the free ones alone: a self collision with
    /// a pinned particle only moves the free one, so a pair it contains would read as a resolved overlap.
    /// </summary>
    private static float GetSmallestFreeNonNeighborDistance(VerletRopeSimulated rope)
    {
        var smallestDistance = float.MaxValue;

        for (var i = 1; i < rope.GetParticleCount() - 1; i++)
        {
            if (rope.GetParticle(i)!.Value.IsAttached)
            {
                continue;
            }

            for (var j = i + 2; j < rope.GetParticleCount() - 1; j++)
            {
                smallestDistance = Mathf.Min(smallestDistance, rope.GetParticlePosition(i).DistanceTo(rope.GetParticlePosition(j)));
            }
        }

        return smallestDistance;
    }

    #endregion
}
