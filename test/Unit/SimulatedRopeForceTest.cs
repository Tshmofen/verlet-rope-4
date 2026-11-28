using GdUnit4;
using Godot;
using System.Threading.Tasks;
using VerletRope4.Physics;
using VerletRope4.Tests.Unit.Harness;
using static GdUnit4.Assertions;

namespace VerletRope4.Tests.Unit;

/// <summary>
/// The forces a simulated rope steps under: gravity, wind and damping. A case lays its rope between anchors, so what it
/// measures is the sag or the bow the force is responsible for rather than the clump the particles start in.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class SimulatedRopeForceTest
{
    /// <summary>
    /// <see cref="VerletRopeSimulated.Gravity"/> is applied to every particle on every step, and a slack rope between two
    /// anchors sags along it - so the vector decides which way the sag points, not the world's down.
    /// </summary>
    [TestCase]
    public async Task GravityPullsTheParticlesAlongTheConfiguredVector()
    {
        var sideways = CreateSaggingRope(new Vector3(0.0f, 0.0f, 30.0f));
        var down = CreateSaggingRope(new Vector3(0.0f, -30.0f, 0.0f));

        await UnitHarness.LoadAsync(sideways, down);
        UnitHarness.StepFrames(sideways, 120);
        UnitHarness.StepFrames(down, 120);

        var sidewaysPosition = GetMeanParticlePosition(sideways);
        var downPosition = GetMeanParticlePosition(down);

        // Measured (1.0176, 0, 0.5470) against (1.0176, -0.5470, 0): the ropes differ only in the axis their own vector
        // sags along, and the midpoint is the same for both because the anchors are.

        AssertThat(sidewaysPosition.Z).OverrideFailureMessage($"the rope with gravity along Z sags to {sidewaysPosition}").IsGreater(0.2f);
        AssertThat(Mathf.Abs(sidewaysPosition.Y)).OverrideFailureMessage($"the rope with gravity along Z drifted {sidewaysPosition.Y:F3} m along Y").IsLess(0.2f);
        AssertThat(downPosition.Y).OverrideFailureMessage($"the rope with gravity along -Y sags to {downPosition}").IsLess(-0.2f);
        AssertThat(Mathf.Abs(downPosition.Z)).OverrideFailureMessage($"the rope with gravity along -Y drifted {downPosition.Z:F3} m along Z").IsLess(0.2f);
    }

    /// <summary>
    /// With no gravity there is no force left to move a rope that was laid out straight between its anchors, so it stays
    /// exactly where it was created instead of sagging.
    /// </summary>
    [TestCase]
    public async Task ApplyGravityOffLeavesTheRopeInPlace()
    {
        var rope = CreateAnchoredRope(startAnchor: Vector3.Zero, endAnchor: new Vector3(0.0f, 0.0f, 2.5f), ropeLength: 2.5f);
        rope.ApplyGravity = false;
        rope.PreprocessIterations = 0;

        await UnitHarness.LoadAsync(rope);

        var before = GetParticlePositions(rope);

        UnitHarness.StepFrames(rope, 30);

        var largestMovement = 0.0f;

        for (var i = 0; i < rope.GetParticleCount(); i++)
        {
            largestMovement = Mathf.Max(largestMovement, before[i].DistanceTo(rope.GetParticlePosition(i)));
        }

        // A rope that was never created reports an empty particle list, which this case would read as "nothing moved".
        AssertThat(rope.GetParticleCount()).IsEqual(12);
        // Measured 0 m over the 30 steps: nothing pulls the straight rope off the line between its anchors.
        AssertThat(largestMovement).OverrideFailureMessage($"the rope without gravity moved {largestMovement:F4} m").IsLess(0.0001f);
    }

    /// <summary>
    /// Wind is applied along <see cref="VerletRopeSimulated.WindDirection"/> on every particle, so a taut rope bows the way
    /// the wind pushes it - the rope with no wind is the control that shows the measured bow is not the layout's own sag.
    /// </summary>
    [TestCase]
    public async Task WindPushesAPinnedRopeAlongItsDirection()
    {
        var calm = CreateWindRope(applyWind: false, dampingFactor: 1.0f);
        var wind = CreateWindRope(applyWind: true, dampingFactor: 1.0f);

        await UnitHarness.LoadAsync(calm, wind);
        UnitHarness.StepFrames(calm, 60);
        UnitHarness.StepFrames(wind, 60);

        var calmPosition = GetMeanParticlePosition(calm);
        var windPosition = GetMeanParticlePosition(wind);

        // Measured 0.0000 m against 0.5353 m of mean offset after 60 steps: the rope with no wind never leaves X = 0, and
        // it still sags under gravity, which is what shows it simulated at all.
        AssertThat(calmPosition.Y).OverrideFailureMessage($"the rope with no wind sagged to {calmPosition.Y:F4} m").IsLess(-0.01f);
        AssertThat(windPosition.X).OverrideFailureMessage($"the wind pushed the rope to {windPosition.X:F4} m").IsGreater(0.02f);
    }

    /// <summary>
    /// The noise field only decides the strength of the wind through the clamp it is held in: a ceiling at zero leaves
    /// nothing to push with, while a ceiling twice as high pushes the same rope about twice as far. The case measures a
    /// slack rope after a few frames, while the bow still fits in the slack, so it reads the force and not the length the
    /// rope is allowed to stretch to.
    /// </summary>
    [TestCase]
    public async Task WindNoiseClampScalesTheWindForce()
    {
        var still = CreateWindRope(applyWind: true, dampingFactor: 1.0f, noiseClamp: 0.0f, ropeLength: 3.0f);
        var gentle = CreateWindRope(applyWind: true, dampingFactor: 1.0f, noiseClamp: 0.25f, ropeLength: 3.0f);
        var strong = CreateWindRope(applyWind: true, dampingFactor: 1.0f, noiseClamp: 0.5f, ropeLength: 3.0f);

        await UnitHarness.LoadAsync(still, gentle, strong);
        UnitHarness.StepFrames(still, 10);
        UnitHarness.StepFrames(gentle, 10);
        UnitHarness.StepFrames(strong, 10);

        var stillX = GetMeanParticlePosition(still).X;
        var gentleX = GetMeanParticlePosition(gentle).X;
        var strongX = GetMeanParticlePosition(strong).X;

        // Measured 0.0000 m with the clamp at zero, 0.1645 m at 0.25 and 0.3176 m at 0.5 after 10 steps - a ratio of 1.93
        // for the doubled clamp: the ceiling scales the force the particles are pushed with, and a ceiling at zero leaves
        // nothing to push with at all.
        AssertThat(Mathf.Abs(stillX)).OverrideFailureMessage($"the rope with the noise clamped to zero drifted to {stillX:F4} m").IsLess(0.01f);
        AssertThat(gentleX).OverrideFailureMessage($"the rope with the clamp at 0.25 reached {gentleX:F4} m").IsGreater(0.02f);
        AssertThat(strongX).OverrideFailureMessage($"the rope with the clamp at 0.5 reached {strongX:F4} m against the {gentleX:F4} m of 0.25").IsGreater(gentleX * 1.7f);
    }

    /// <summary>
    /// <see cref="VerletRopeSimulated.DampingFactor"/> is applied against the velocity of the particle it damps, so a high
    /// enough factor brings the movement the wind keeps feeding to rest.
    /// </summary>
    [TestCase]
    public async Task DampingBringsTheWindMovementToRest()
    {
        var wind = CreateWindRope(applyWind: true, dampingFactor: 1.0f);
        var dampedWind = CreateWindRope(applyWind: true, dampingFactor: 500.0f);

        await UnitHarness.LoadAsync(wind, dampedWind);
        UnitHarness.StepFrames(wind, 60);
        UnitHarness.StepFrames(dampedWind, 60);

        var windMovement = 0.0f;
        var dampedMovement = 0.0f;

        for (var frame = 0; frame < 5; frame++)
        {
            windMovement = Mathf.Max(windMovement, UnitHarness.StepAndMeasureMovement(wind, 1));
            dampedMovement = Mathf.Max(dampedMovement, UnitHarness.StepAndMeasureMovement(dampedWind, 1));
        }

        // Measured 0.02309 m against 0.00038 m of the largest movement one step makes after those 60 frames.
        AssertThat(windMovement).OverrideFailureMessage($"the undamped rope moves {windMovement:F5} m per step").IsGreater(0.005f);
        AssertThat(dampedMovement).OverrideFailureMessage($"the damped rope moves {dampedMovement:F5} m per step against {windMovement:F5}").IsLess(windMovement / 10.0f);
    }

    /// <summary>
    /// <see cref="VerletRopeSimulated.ApplyDamping"/> is the switch in front of the damping term: turned off, the wind-blown
    /// rope is never slowed down, whatever <see cref="VerletRopeSimulated.DampingFactor"/> is set to.
    /// </summary>
    [TestCase]
    public async Task ApplyDampingOffKeepsTheRopeMoving()
    {
        var undamped = CreateWindRope(applyWind: true, dampingFactor: 500.0f);
        undamped.ApplyDamping = false;

        await UnitHarness.LoadAsync(undamped);
        UnitHarness.StepFrames(undamped, 60);

        var movement = 0.0f;

        for (var frame = 0; frame < 5; frame++)
        {
            movement = Mathf.Max(movement, UnitHarness.StepAndMeasureMovement(undamped, 1));
        }

        // Measured 0.0265 m per step against the 0.00038 m the same 500 factor reaches with ApplyDamping on.
        AssertThat(movement).OverrideFailureMessage($"the rope with damping off moves {movement:F5} m per step").IsGreater(0.005f);
    }

    #region Utility

    /// <summary> Distance between the anchors of a wind rope, which is also the rest length of one that should start taut. </summary>
    private const float WindSpan = 2.5f;

    /// <summary> A slack rope between two anchors, so a force can bow it either way instead of only stretching it. </summary>
    private static VerletRopeSimulated CreateSaggingRope(Vector3 gravity)
    {
        var rope = CreateAnchoredRope(startAnchor: Vector3.Zero, endAnchor: new Vector3(2.0f, 0.0f, 0.0f), ropeLength: 2.5f);
        rope.Gravity = gravity;
        rope.PreprocessIterations = 0;

        return rope;
    }

    /// <summary> Laid between two anchors, so every particle starts on the same line and only the forces move it off. </summary>
    private static VerletRopeSimulated CreateWindRope(bool applyWind, float dampingFactor, float noiseClamp = 1.0f, float ropeLength = WindSpan)
    {
        var span = new Vector3(0.0f, 0.0f, WindSpan);
        var rope = CreateAnchoredRope(startAnchor: Vector3.Zero, endAnchor: span, ropeLength: ropeLength);
        rope.ApplyWind = applyWind;
        rope.WindDirection = new Vector3(40.0f, 0.0f, 0.0f);
        // A noise floor at its ceiling makes the wind the constant force of WindDirection, so a case measures the
        // direction or the clamp the wind is applied with instead of the noise field it is scaled by.
        rope.WindNoise = new FastNoiseLite();
        rope.WindNoiseMin = noiseClamp;
        rope.WindNoiseMax = noiseClamp;
        rope.DampingFactor = dampingFactor;

        return rope;
    }

    /// <summary> A rope spanning <paramref name="endAnchor"/>, laid straight between the two markers it is tied to. </summary>
    private static VerletRopeSimulated CreateAnchoredRope(Vector3 startAnchor, Vector3 endAnchor, float ropeLength)
    {
        var rope = UnitHarness.CreateSimulatedRope(simulationParticles: 12, ropeLength: ropeLength);
        rope.IsDisabledWhenInvisible = false;
        var startMarker = new Node3D { Name = "StartAnchor", Position = startAnchor };
        var endMarker = new Node3D { Name = "EndAnchor", Position = endAnchor };
        rope.AddChild(startMarker);
        rope.AddChild(endMarker);
        rope.SetAttachmentPoints(null, startMarker, null, endMarker);

        return rope;
    }

    private static Vector3[] GetParticlePositions(VerletRopeSimulated rope)
    {
        var positions = new Vector3[rope.GetParticleCount()];

        for (var i = 0; i < positions.Length; i++)
        {
            positions[i] = rope.GetParticlePosition(i);
        }

        return positions;
    }

    /// <summary> Mean position of the particles between the two pinned ends, which is what a force shows up in. </summary>
    private static Vector3 GetMeanParticlePosition(VerletRopeSimulated rope)
    {
        var total = Vector3.Zero;

        for (var i = 1; i < rope.GetParticleCount() - 1; i++)
        {
            total += rope.GetParticlePosition(i);
        }

        return total / (rope.GetParticleCount() - 2);
    }

    #endregion
}
