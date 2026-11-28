using GdUnit4;
using Godot;
using System.Threading.Tasks;
using VerletRope4.Physics;
using VerletRope4.Tests.Unit.Harness;
using static GdUnit4.Assertions;

namespace VerletRope4.Tests.Unit;

/// <summary>
/// The stiffness constraints that hold a simulated rope together: how much of a segment's stretch each pass removes, and
/// how many passes are run. A case hangs a rope whose rest length is the distance between its anchors, so every metre it
/// sags by has to be paid for with polyline length, and measures how much of that stretch is left.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class SimulatedRopeStiffnessTest
{
    /// <summary>
    /// <see cref="VerletRopeSimulated.Stiffness"/> is the share of a segment's stretch the constraint removes per pass, so
    /// the soft rope pays for its sag with a longer polyline than the stiff one, which can only sag as far as it stretches.
    /// </summary>
    [TestCase]
    public async Task StiffnessDecidesHowFarTheRopeStretches()
    {
        var soft = CreateTautRope(stiffness: 0.2f, stiffnessIterations: 1);
        var stiff = CreateTautRope(stiffness: 1.0f, stiffnessIterations: 1);

        await UnitHarness.LoadAsync(soft, stiff);
        UnitHarness.StepFrames(soft, 240);
        UnitHarness.StepFrames(stiff, 240);

        var softLength = soft.GetCurrentRopeLength();
        var stiffLength = stiff.GetCurrentRopeLength();

        // Measured 4.2051 m against 2.4132 m for a 2 m rest length after 240 steps: the rope solved with a 0.2 share stays
        // stretched deep into its sag, while the one solved fully only stretches as far as the weight makes it.
        AssertThat(stiffLength).OverrideFailureMessage($"the stiff rope stretched to {stiffLength:F4} m for a {soft.RopeLength:F4} m rest length against the soft rope's {softLength:F4} m").IsLess(softLength * 0.9f);
    }

    /// <summary>
    /// <see cref="VerletRopeSimulated.StiffnessIterations"/> is how many passes that share is taken over, so a rope that is
    /// solved more often holds its rest length more closely than the same rope solved once.
    /// </summary>
    [TestCase]
    public async Task StiffnessIterationsDecideHowCloselyTheRopeHoldsItsLength()
    {
        var once = CreateTautRope(stiffness: 0.5f, stiffnessIterations: 1);
        var repeated = CreateTautRope(stiffness: 0.5f, stiffnessIterations: 10);

        await UnitHarness.LoadAsync(once, repeated);
        UnitHarness.StepFrames(once, 240);
        UnitHarness.StepFrames(repeated, 240);

        var onceLength = once.GetCurrentRopeLength();
        var repeatedLength = repeated.GetCurrentRopeLength();

        // Measured 2.9147 m against 2.1798 m for a 2 m rest length after 240 steps: ten passes over the same 0.5 share
        // hold the polyline visibly closer to its rest length than one pass does.
        AssertThat(repeatedLength).OverrideFailureMessage($"the rope solved ten times stretched to {repeatedLength:F4} m against {onceLength:F4} m for one pass").IsLess(onceLength * 0.9f);
    }

    #region Utility

    /// <summary>
    /// A rope whose rest length is exactly the distance between its anchors, so it can only sag by stretching: a rope that
    /// held its length perfectly would stay straight and hang with no sag at all.
    /// </summary>
    private static VerletRopeSimulated CreateTautRope(float stiffness, int stiffnessIterations)
    {
        var span = new Vector3(2.0f, 0.0f, 0.0f);
        var rope = UnitHarness.CreateSimulatedRope(simulationParticles: 12, ropeLength: span.Length());
        rope.IsDisabledWhenInvisible = false;
        rope.PreprocessIterations = 0;
        // A heavy rope over a steep gravity vector, so the stretch the constraints are measured on is worth measuring.
        rope.Gravity = new Vector3(0.0f, -30.0f, 0.0f);
        rope.DampingFactor = 500.0f;
        rope.Stiffness = stiffness;
        rope.StiffnessIterations = stiffnessIterations;
        var startAnchor = new Node3D { Name = "StartAnchor" };
        var endAnchor = new Node3D { Name = "EndAnchor", Position = span };
        rope.AddChild(startAnchor);
        rope.AddChild(endAnchor);
        rope.SetAttachmentPoints(null, startAnchor, null, endAnchor);

        return rope;
    }

    #endregion
}
