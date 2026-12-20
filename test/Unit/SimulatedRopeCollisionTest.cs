using GdUnit4;
using Godot;
using System.Threading.Tasks;
using VerletRope4.Data;
using VerletRope4.Physics;
using VerletRope4.Tests.Unit.Harness;
using static GdUnit4.Assertions;

namespace VerletRope4.Tests.Unit;

[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class SimulatedRopeCollisionTest
{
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

        AssertThat(foldedDistance).AppendFailureMessage($"the folded legs stay apart under self collision, at a {radius:F3} m radius").IsGreater(radius * 0.85f);
        AssertThat(crossingDistance).AppendFailureMessage("the folded legs pass through each other with self collision off").IsLess(radius * 0.8f);
    }

    [TestCase]
    public async Task RopeStopsOnAStaticBodyInsteadOfFallingThroughIt()
    {
        var rope = CreateSaggingRope(RopeCollisionBehavior.SlideStretch);
        var body = CreateBody<StaticBody3D>(layer: 1);
        await UnitHarness.LoadAsync(body, rope);

        var lowest = StepAndGetLowestParticleY(rope, 120);
        AssertThat(lowest).AppendFailureMessage("the static pass keeps the rope on the body's top face").IsGreater(BodyTop - 0.005f);
        AssertThat(lowest).AppendFailureMessage("the rope sags down onto the body").IsLess(BodyTop + 0.05f);
    }

    [TestCase]
    public async Task RopeWithCollisionsDisabledFallsThroughTheBody()
    {
        var rope = CreateSaggingRope(RopeCollisionBehavior.None);
        var body = CreateBody<StaticBody3D>(layer: 1);
        await UnitHarness.LoadAsync(body, rope);

        var lowest = StepAndGetLowestParticleY(rope, 120);
        // Measured -1.1493 m against the -0.4991m the same rope reaches with collisions on.
        AssertThat(lowest).AppendFailureMessage("the rope falls through the body with collisions off").IsLess(BodyTop - 0.2f);
    }

    [TestCase]
    public async Task CollisionKeepsTheSupportNormalOfContactingParticles()
    {
        var rope = CreateSaggingRope(RopeCollisionBehavior.SlideStretch);
        var body = CreateBody<StaticBody3D>(layer: 1);
        await UnitHarness.LoadAsync(body, rope);
        UnitHarness.StepFrames(rope, 120);

        var contactCount = 0;
        for (var i = 0; i < rope.GetParticleCount(); i++)
        {
            var particle = rope.GetParticle(i);
            if (particle == null || particle.Value.ContactNormal == Vector3.Zero)
            {
                continue;
            }

            contactCount++;
            AssertThat(particle.Value.ContactNormal.Dot(Vector3.Up)).AppendFailureMessage($"particle {i} lost the top-face normal it contacted").IsEqualApprox(1.0f, 0.0001f);
        }

        AssertThat(contactCount).AppendFailureMessage("the rope rests on the body without recording a contact").IsGreater(0);
    }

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

        AssertThat(blindLowest).AppendFailureMessage("the rope falls through a body whose layer the mask leaves out").IsLess(BodyTop - 0.2f);
        AssertThat(seeingLowest).AppendFailureMessage("the rope stops on a body whose layer the mask names").IsGreater(BodyTop - 0.005f);
    }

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
        AssertThat(lowest).AppendFailureMessage("the dynamic pass keeps the rope on the frozen rigid body's top face").IsGreater(BodyTop - 0.005f);
        AssertThat(lowest).AppendFailureMessage("the rope sags down to the frozen rigid body").IsLess(BodyTop + 0.1f);
    }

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

        AssertThat(allLowest).AppendFailureMessage("the dynamic pass holds the rope on a body the static mask misses").IsGreater(BodyTop - 0.005f);
        AssertThat(staticOnlyLowest).AppendFailureMessage("the static pass alone lets the rope through").IsLess(BodyTop - 0.2f);
    }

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

        AssertThat(blindLowest).AppendFailureMessage("the dynamic pass lets the rope through a layer the mask leaves out").IsLess(BodyTop - 0.2f);
        AssertThat(seeingLowest).AppendFailureMessage("the dynamic pass holds the rope on a layer the mask names").IsGreater(BodyTop - 0.005f);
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
