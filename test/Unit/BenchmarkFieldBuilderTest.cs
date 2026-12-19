using GdUnit4;
using Godot;
using System.Collections.Generic;
using System.Linq;
using VerletRope4.Benchmark.Field;
using VerletRope4.Tests.Unit.Harness;
using static GdUnit4.Assertions;

namespace VerletRope4.Tests.Unit;

/// <summary> Where the generated field drops its dynamic boxes and which overlapping requests it skips.</summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class BenchmarkFieldBuilderTest
{
    [TestCase]
    public void RequestedDynamicBodiesThatFitTheRopeCellsAllSpawn()
    {
        var rig = AutoFree(BenchmarkFixtures.CreateRig());
        rig.RopeCount = 24;
        rig.FieldWidth = 20.0f;
        rig.FieldDepth = 20.0f;
        rig.FieldPadding = 1.0f;
        rig.DynamicBodyCount = 24;
        rig.DynamicBodySize = 0.5f;
        rig.Regenerate();

        var grid = RopeBenchmarkField.Measure(rig.RopeCount, rig.FieldWidth, rig.FieldDepth, rig.FieldPadding);
        var cells = Centers(rig.RopeCount, grid, rig.AnchorHeight);
        var bodies = rig.GetChildren().OfType<RigidBody3D>().ToList();
        var placed = new HashSet<Vector2>();

        AssertThat(bodies.Count).IsEqual(24);

        foreach (var body in bodies)
        {
            var cell = new Vector2(body.Position.X, body.Position.Z);

            AssertThat(cells.Contains(cell)).IsTrue();
            AssertThat(placed.Add(cell)).IsTrue();
            AssertThat(body.Position.Y).IsEqualApprox(rig.DynamicBodySize * 0.5f, 0.0001f);
        }

        AssertThat(placed.Count).IsEqual(24);
    }

    [TestCase]
    public void OverlappingDynamicBodiesAreSkippedInsteadOfStacked()
    {
        var rig = AutoFree(BenchmarkFixtures.CreateRig());
        rig.RopeCount = 24;
        rig.FieldWidth = 6.0f;
        rig.FieldDepth = 6.0f;
        rig.FieldPadding = 0.0f;
        rig.DynamicBodyCount = 40;
        rig.DynamicBodySize = 3.0f;
        rig.Regenerate();

        var grid = RopeBenchmarkField.Measure(rig.RopeCount, rig.FieldWidth, rig.FieldDepth, rig.FieldPadding);
        var cells = Centers(rig.RopeCount, grid, rig.AnchorHeight);
        var expected = new List<Vector2>();

        for (var i = 0; i < rig.DynamicBodyCount; i++)
        {
            var candidate = cells[i % rig.RopeCount];
            var overlaps = expected.Any(
                other => Mathf.Abs(candidate.X - other.X) < rig.DynamicBodySize && Mathf.Abs(candidate.Y - other.Y) < rig.DynamicBodySize
            );

            if (!overlaps)
            {
                expected.Add(candidate);
            }
        }

        var bodies = rig.GetChildren().OfType<RigidBody3D>().ToList();
        var placed = bodies.Select(body => new Vector2(body.Position.X, body.Position.Z)).ToList();

        AssertThat(placed.Count).IsLess(rig.DynamicBodyCount);
        AssertThat(placed.Count).IsEqual(expected.Count);
        AssertBodiesStayApart(placed, rig.DynamicBodySize);

        foreach (var position in placed)
        {
            AssertThat(cells.Contains(position)).IsTrue();
        }

        foreach (var body in bodies)
        {
            AssertThat(body.Position.Y).IsEqualApprox(rig.DynamicBodySize * 0.5f, 0.0001f);
        }
    }

    [TestCase]
    public void DynamicBodiesWhoseFacesTouchAllSpawn()
    {
        var rig = AutoFree(BenchmarkFixtures.CreateRig());
        rig.RopeCount = 24;
        rig.FieldWidth = 6.0f;
        rig.FieldDepth = 6.0f;
        rig.FieldPadding = 0.0f;
        rig.DynamicBodyCount = 24;
        rig.DynamicBodySize = 1.5f;
        rig.Regenerate();

        var grid = RopeBenchmarkField.Measure(rig.RopeCount, rig.FieldWidth, rig.FieldDepth, rig.FieldPadding);
        var cells = Centers(rig.RopeCount, grid, rig.AnchorHeight);
        var bodies = rig.GetChildren().OfType<RigidBody3D>().ToList();
        var placed = bodies.Select(body => new Vector2(body.Position.X, body.Position.Z)).ToList();

        AssertThat(grid.SpacingX).IsEqualApprox(rig.DynamicBodySize, 0.0001f);
        AssertThat(grid.SpacingZ).IsEqualApprox(rig.DynamicBodySize, 0.0001f);
        AssertThat(placed.Count).IsEqual(rig.DynamicBodyCount);
        AssertThat(new HashSet<Vector2>(placed).Count).IsEqual(rig.DynamicBodyCount);
        AssertBodiesStayApart(placed, rig.DynamicBodySize);

        foreach (var position in placed)
        {
            AssertThat(cells.Contains(position)).IsTrue();
        }
    }

    #region Utility

    private static List<Vector2> Centers(int count, RopeBenchmarkField.Grid grid, float height)
    {
        var centers = new List<Vector2>(count);

        for (var i = 0; i < count; i++)
        {
            var center = RopeBenchmarkField.Center(i, count, grid, height);
            centers.Add(new Vector2(center.X, center.Z));
        }

        return centers;
    }

    private static void AssertBodiesStayApart(List<Vector2> placed, float size)
    {
        for (var i = 0; i < placed.Count; i++)
        {
            for (var j = i + 1; j < placed.Count; j++)
            {
                var apart = Mathf.Abs(placed[i].X - placed[j].X) >= size || Mathf.Abs(placed[i].Y - placed[j].Y) >= size;

                AssertThat(apart).AppendFailureMessage($"boxes {i} and {j} of size {size} intersect at {placed[i]} and {placed[j]}").IsTrue();
            }
        }
    }

    #endregion
}
