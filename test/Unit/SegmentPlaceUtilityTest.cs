using GdUnit4;
using Godot;
using VerletRope4.Utility;
using static GdUnit4.Assertions;

namespace VerletRope4.Tests.Unit;

/// <summary>
/// Where <see cref="SegmentPlaceUtility"/> lays the particles of a rope: a rope whose straight segments would overrun both
/// ends is spaced at the target length, one with slack alternates either side of the line between its ends, and a single
/// segment is one step of the target length that need not reach the end.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class SegmentPlaceUtilityTest
{
    [TestCase]
    public void ConnectPointsSpacesEverySegmentAtTheTargetLengthWhenTheRopeIsStretched()
    {
        var start = new Vector3(0.0f, 0.0f, 0.0f);
        var end = new Vector3(0.0f, 0.0f, 3.0f);

        var points = SegmentPlaceUtility.ConnectPoints(start, end, Vector3.Up, 0.3f, 10);

        AssertThat(points.Length).IsEqual(11);
        AssertThat(points[0]).IsEqual(start);
        AssertThat(points[^1]).IsEqual(end);

        for (var i = 1; i < points.Length; i++)
        {
            AssertThat(points[i].DistanceTo(points[i - 1])).IsEqualApprox(0.3f, 0.0001f);
        }
    }

    [TestCase]
    public void ConnectPointsZigZagsAwayFromTheLineWhenTheRopeIsSlack()
    {
        var start = Vector3.Zero;
        var end = new Vector3(1.0f, 0.0f, 0.0f);

        var points = SegmentPlaceUtility.ConnectPoints(start, end, Vector3.Up, 0.3f, 10);

        AssertThat(points.Length).IsEqual(11);
        AssertThat(points[0]).IsEqual(start);
        AssertThat(points[^1]).IsEqual(end);

        var previousOffset = 0.0f;
        var offset = 0.0f;

        for (var i = 1; i < points.Length; i++)
        {
            var step = points[i] - points[i - 1];
            previousOffset = offset;
            offset = step.Z;

            AssertThat(step.Length()).IsEqualApprox(0.3f, 0.0001f);
            AssertThat(Mathf.Abs(offset)).IsGreater(0.1f);

            if (i > 1)
            {
                AssertThat(offset * previousOffset).OverrideFailureMessage($"segments {i - 1} and {i} both deviate to Z = {offset:F3}").IsLess(0.0f);
            }
        }
    }

    /// <summary> A single segment is laid as a straight step of the target length, so it does not reach an end point further away. </summary>
    [TestCase]
    public void ConnectPointsTreatsASingleSegmentAsOneStraightStep()
    {
        var start = Vector3.Zero;
        var end = new Vector3(0.0f, 0.0f, 3.0f);

        var points = SegmentPlaceUtility.ConnectPoints(start, end, Vector3.Up, 0.5f, 1);

        AssertThat(points.Length).IsEqual(2);
        AssertThat(points[0]).IsEqual(start);
        AssertThat(points[1].DistanceTo(start)).IsEqualApprox(0.5f, 0.0001f);
        AssertThat(points[1].DistanceTo(end)).IsGreater(2.0f);
    }
}
