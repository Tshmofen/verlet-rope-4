using GdUnit4;
using Godot;
using System.Threading.Tasks;
using VerletRope4.Data;
using VerletRope4.Physics;
using VerletRope4.Tests.Unit.Harness;
using static GdUnit4.Assertions;

namespace VerletRope4.Tests.Unit;

/// <summary>
/// Collision in a simulated rope: the self collision pass, and the raycast pass that stops a falling rope on the surrounding bodies.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class SimulatedRopeCollisionTest
{
    /// <summary>
    /// The pass pushes overlapping particles apart by a share per step while the constraints pull them back, so the folded legs
    /// only have to end further apart than with the pass off.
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

        // Measured 0.1096 m with self collision on against 0.0756 m off, for a 0.12 m radius:
        // the pass only removes a smoothing share of an overlap per step.
        AssertThat(foldedDistance).OverrideFailureMessage($"the folded legs are {foldedDistance:F4} m apart for a {radius:F4} m radius").IsGreater(radius * 0.85f);
        AssertThat(crossingDistance).OverrideFailureMessage($"the folded legs are {crossingDistance:F4} m apart with self collision off").IsLess(radius * 0.8f);
    }

    /// <summary> A slack rope sags below the body under it, so no particle may go under the body's top face at any frame. </summary>
    [TestCase]
    public async Task RopeStopsOnAStaticBodyInsteadOfFallingThroughIt()
    {
        var rope = CreateSaggingRope(RopeCollisionBehavior.SlideStretch);
        var body = CreateBody<StaticBody3D>(layer: 1);
        await UnitHarness.LoadAsync(body, rope);

        var lowest = StepAndGetLowestParticleY(rope, 120);
        // Measured -0.4991 m as the lowest any particle got across the 120 frames:
        // the ray checks 5 mm ahead, so anything further under the face went through it.
        AssertThat(lowest).OverrideFailureMessage($"the rope went to y = {lowest:F4} m under a body whose top is at {BodyTop:F4} m").IsGreater(BodyTop - 0.005f);
        AssertThat(lowest).OverrideFailureMessage($"the rope never got closer than y = {lowest:F4} m to a body whose top is at {BodyTop:F4} m").IsLess(BodyTop + 0.05f);
    }

    /// <summary>
    /// <see cref="VerletRopeSimulated.RopeCollisionBehavior"/> is the switch in front of the whole pass, so the same rope and
    /// body let the rope through at <see cref="RopeCollisionBehavior.None"/>.
    /// </summary>
    [TestCase]
    public async Task RopeWithCollisionsDisabledFallsThroughTheBody()
    {
        var rope = CreateSaggingRope(RopeCollisionBehavior.None);
        var body = CreateBody<StaticBody3D>(layer: 1);
        await UnitHarness.LoadAsync(body, rope);

        var lowest = StepAndGetLowestParticleY(rope, 120);
        // Measured -1.1493 m against the -0.4991m the same rope reaches with collisions on.
        AssertThat(lowest).OverrideFailureMessage($"the rope without collisions stopped at y = {lowest:F4} m over a body whose top is at {BodyTop:F4} m").IsLess(BodyTop - 0.2f);
    }

    /// <summary>
    /// The raycast is cast against <see cref="VerletRopeSimulated.StaticCollisionMask"/> alone, so a body on a layer the mask
    /// does not name is invisible to the rope.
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
    /// <see cref="RopeCollisionType.DynamicOnly"/> with no static mask leaves the tracking pass as the only thing that can hold the rope.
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
        // Measured -0.4417 m: the dynamic pass checks 10 cm ahead of a particle where the static pass checks 5 mm.
        AssertThat(lowest).OverrideFailureMessage($"the rope went to y = {lowest:F4} m under a frozen rigid body whose top is at {BodyTop:F4} m").IsGreater(BodyTop - 0.005f);
        AssertThat(lowest).OverrideFailureMessage($"the rope never reached the frozen rigid body at y = {lowest:F4} m").IsLess(BodyTop + 0.1f);
    }

    /// <summary>
    /// <see cref="RopeCollisionType.All"/> keeps the dynamic pass on where the static mask misses the body, so the same body
    /// stops the rope at <see cref="RopeCollisionType.All"/> and is invisible to it at <see cref="RopeCollisionType.StaticOnly"/>.
    /// </summary>
    [TestCase]
    public async Task CollisionTypeAllTracksBodiesAStaticMaskMisses()
    {
        var all = CreateSaggingRope(RopeCollisionBehavior.SlideStretch, zOffset: 0.0f);
        var staticOnly = CreateSaggingRope(RopeCollisionBehavior.SlideStretch, zOffset: 3.0f);

        foreach (var rope in new[] { all, staticOnly })
        {
            // The static pass masks layer 1, the body sits on layer 2, so only the dynamic pass can see it.
            rope.DynamicCollisionMask = 2;
        }

        all.RopeCollisionType = RopeCollisionType.All;
        staticOnly.RopeCollisionType = RopeCollisionType.StaticOnly;
        var body = CreateBody<RigidBody3D>(layer: 2, centerZ: 2.5f, depth: 8.0f);
        body.Freeze = true;
        await UnitHarness.LoadAsync(body, all, staticOnly);

        var allLowest = StepAndGetLowestParticleY(all, 120);
        var staticOnlyLowest = StepAndGetLowestParticleY(staticOnly, 120);

        // Measured -0.4417 m for the rope with both passes on, against -1.1493 m for the one the dynamic pass let through:
        // the dynamic pass checks 10 cm ahead of a particle, the static one 5 mm.
        AssertThat(allLowest).OverrideFailureMessage($"the rope with both passes stopped at y = {allLowest:F4} m").IsGreater(BodyTop - 0.005f);
        AssertThat(staticOnlyLowest).OverrideFailureMessage($"the rope with the static pass alone went to y = {staticOnlyLowest:F4} m").IsLess(BodyTop - 0.2f);
    }

    /// <summary>
    /// The dynamic pass tracks the bodies <see cref="VerletRopeSimulated.DynamicCollisionMask"/> names alone, so a frozen body
    /// on a layer the mask leaves out is invisible to it.
    /// </summary>
    [TestCase]
    public async Task DynamicCollisionMaskDecidesWhichBodiesTheDynamicPassTracks()
    {
        var blind = CreateSaggingRope(RopeCollisionBehavior.SlideStretch, zOffset: 0.0f);
        var seeing = CreateSaggingRope(RopeCollisionBehavior.SlideStretch, zOffset: 3.0f);

        foreach (var rope in new[] { blind, seeing })
        {
            rope.RopeCollisionType = RopeCollisionType.DynamicOnly;
            rope.StaticCollisionMask = 0;
        }

        seeing.DynamicCollisionMask = 2;
        var body = CreateBody<RigidBody3D>(layer: 2, centerZ: 2.5f, depth: 8.0f);
        body.Freeze = true;
        await UnitHarness.LoadAsync(body, blind, seeing);

        var blindLowest = StepAndGetLowestParticleY(blind, 120);
        var seeingLowest = StepAndGetLowestParticleY(seeing, 120);

        // Measured -1.1493 m for the rope whose mask leaves the layer out, against -0.4417 m for the one that names it.
        AssertThat(blindLowest).OverrideFailureMessage($"the rope whose dynamic mask leaves the layer out stopped at y = {blindLowest:F4} m").IsLess(BodyTop - 0.2f);
        AssertThat(seeingLowest).OverrideFailureMessage($"the rope whose dynamic mask names the layer went to y = {seeingLowest:F4} m").IsGreater(BodyTop - 0.005f);
    }

    #region Utility

    /// <summary> Top face of the box every body in this suite carries, above the anchors so only a sagging rope reaches it. </summary>
    private const float BodyTop = -0.5f;

    /// <summary> Thickness of that box, so its centre sits half a thickness under the top face. </summary>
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
        var rope = UnitHarness.CreateAnchoredRope(Vector3.Zero, new Vector3(0.0f, 0.0f, -0.05f), ropeLength: 2.0f);
        rope.IsSelfColliding = isSelfColliding;
        // Pinned here so a default change cannot move the goal silently: 0.12 m and 0.4 are the node's own defaults.
        rope.SelfCollisionRadius = 0.12f;
        rope.SelfCollisionSmoothing = 0.4f;
        return rope;
    }

    /// <summary> A slack rope between two anchors two metres apart, so it sags well below the top face of a body under it. </summary>
    private static VerletRopeSimulated CreateSaggingRope(RopeCollisionBehavior behavior, float zOffset = 0.0f)
    {
        var rope = UnitHarness.CreateAnchoredRope(new Vector3(0.0f, 0.0f, zOffset), new Vector3(0.0f, 0.0f, zOffset + 2.0f), ropeLength: 3.0f);
        rope.PreprocessIterations = 0;
        rope.RopeCollisionBehavior = behavior;
        // Pinned so a default change cannot turn a pass off silently: `1` and `StaticOnly` are the node's own defaults.
        rope.RopeCollisionType = RopeCollisionType.StaticOnly;
        rope.StaticCollisionMask = 1;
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
    /// Closest two particles that are neither neighbours nor pinned: a self collision with a pinned particle moves only the free one.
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
