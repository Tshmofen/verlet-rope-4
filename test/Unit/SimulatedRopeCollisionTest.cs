using GdUnit4;
using Godot;
using System.Threading.Tasks;
using VerletRope4.Data;
using VerletRope4.Physics;
using VerletRope4.Tests.Unit.Harness;
using static GdUnit4.Assertions;

namespace VerletRope4.Tests.Unit;

/// <summary>
/// Collision inside one rope: the self collision pass, which keeps a folded rope from passing through itself. Collision
/// with other bodies is not covered yet - it needs a body the physics space has to see first.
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

    #region Utility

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
