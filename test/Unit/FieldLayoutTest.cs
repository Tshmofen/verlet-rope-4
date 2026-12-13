using GdUnit4;
using Godot;
using System.Collections.Generic;
using VerletRope4.Benchmark.Field;
using static GdUnit4.Assertions;

namespace VerletRope4.Tests.Unit;

/// <summary> The cells <see cref="RopeBenchmarkField"/> spreads a field over, and the rectangle it keeps them inside. </summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class FieldLayoutTest
{
    [TestCase]
    public void EveryRopeOfTheDefaultFieldStaysInsideThePaddedRectangle()
    {
        var grid = RopeBenchmarkField.Measure(24, 20.0f, 20.0f, 1.0f);
        var centers = new HashSet<Vector2>();

        AssertThat(grid.Columns).IsEqual(5);
        AssertThat(grid.Rows).IsEqual(5);
        AssertThat(grid.SpacingX).IsEqualApprox(4.5f, 0.0001f);

        for (var index = 0; index < 24; index++)
        {
            var center = RopeBenchmarkField.Center(index, 24, grid, 0.0f);

            AssertThat(Mathf.Abs(center.X) <= 9.0f).IsTrue();
            AssertThat(Mathf.Abs(center.Z) <= 9.0f).IsTrue();
            centers.Add(new Vector2(center.X, center.Z));
        }

        AssertThat(centers.Count).IsEqual(24);
    }

    [TestCase]
    public void ARowThatComesUpShortIsCentredUnderTheRowsAbove()
    {
        var grid = RopeBenchmarkField.Measure(7, 20.0f, 20.0f, 0.0f);
        var lone = RopeBenchmarkField.Center(6, 7, grid, 0.0f);

        AssertThat(grid.Columns).IsEqual(3);
        AssertThat(grid.Rows).IsEqual(3);
        AssertThat(lone.X).IsEqual(0.0f);
    }

    [TestCase]
    public void ARectangleWithNoSideLeftStaysFinite()
    {
        var grid = RopeBenchmarkField.Measure(3, 0.0f, 0.0f, 0.0f);
        var center = RopeBenchmarkField.Center(2, 3, grid, 0.0f);

        AssertThat(grid.Columns).IsEqual(1);
        AssertThat(float.IsFinite(center.X)).IsTrue();
        AssertThat(float.IsFinite(center.Z)).IsTrue();
    }

    [TestCase]
    public void OneRopeSitsAtTheCentreOfTheField()
    {
        var grid = RopeBenchmarkField.Measure(1, 20.0f, 20.0f, 1.0f);
        var center = RopeBenchmarkField.Center(0, 1, grid, 1.5f);

        AssertThat(center.X).IsEqual(0.0f);
        AssertThat(center.Y).IsEqual(1.5f);
        AssertThat(center.Z).IsEqual(0.0f);
    }
}
