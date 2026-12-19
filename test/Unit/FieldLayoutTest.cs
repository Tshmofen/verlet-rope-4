using GdUnit4;
using Godot;
using System.Collections.Generic;
using VerletRope4.Benchmark.Field;
using static GdUnit4.Assertions;

namespace VerletRope4.Tests.Unit;

/// <summary> The grid <see cref="RopeBenchmarkField"/> spreads a field over and the rectangle it keeps the rope centers inside.</summary>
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
        const float bound = (20.0f * 0.5f) - 1.0f;

        AssertThat(grid.Columns).IsGreater(0);
        AssertThat(grid.Rows).IsGreater(0);
        AssertThat(grid.Columns * grid.Rows).IsGreaterEqual(24);
        AssertThat(grid.SpacingX).IsGreater(0.0f);
        AssertThat(grid.SpacingZ).IsGreater(0.0f);
        AssertThat(grid.EffectivePadding).IsEqualApprox(1.0f, 0.0001f);

        for (var index = 0; index < 24; index++)
        {
            var center = RopeBenchmarkField.Center(index, 24, grid, 0.0f);

            AssertThat(Mathf.Abs(center.X)).IsLessEqual(bound + 0.0001f);
            AssertThat(Mathf.Abs(center.Z)).IsLessEqual(bound + 0.0001f);
            centers.Add(new Vector2(center.X, center.Z));
        }

        AssertThat(centers.Count).IsEqual(24);
    }

    [TestCase]
    public void ARowThatComesUpShortIsCentredUnderTheRowsAbove()
    {
        var grid = RopeBenchmarkField.Measure(7, 20.0f, 20.0f, 0.0f);
        var rowStart = (6 / grid.Columns) * grid.Columns;
        var first = RopeBenchmarkField.Center(rowStart, 7, grid, 0.0f);
        var last = RopeBenchmarkField.Center(6, 7, grid, 0.0f);
        var items = 7 - rowStart;

        AssertThat(grid.Rows).IsEqual(Mathf.CeilToInt(7 / (float)grid.Columns));
        AssertThat(grid.Columns * grid.Rows).IsGreaterEqual(7);
        AssertThat(first.Z).IsEqual(last.Z);
        AssertThat(first.X + last.X).IsEqualApprox(0.0f, 0.0001f);

        if (items == 1)
        {
            AssertThat(first.X).IsEqual(0.0f);
        }
    }

    [TestCase]
    public void ARectangleWithNoSideLeftStaysFinite()
    {
        var grid = RopeBenchmarkField.Measure(3, 0.0f, 0.0f, 0.0f);
        var center = RopeBenchmarkField.Center(2, 3, grid, 0.0f);

        AssertThat(grid.Columns).IsGreater(0);
        AssertThat(grid.Rows).IsGreater(0);
        AssertThat(grid.Columns * grid.Rows).IsGreaterEqual(3);
        AssertThat(float.IsFinite(center.X)).IsTrue();
        AssertThat(float.IsFinite(center.Y)).IsTrue();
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

    [TestCase]
    public void ExtremeValidPaddingLeavesDistinctFiniteCenters()
    {
        const float width = 20.0f;
        const float depth = 20.0f;
        const float padding = 10.0f;
        var grid = RopeBenchmarkField.Measure(24, width, depth, padding);
        var expectedPadding = (Mathf.Min(width, depth) - RopeBenchmarkField.MinInnerSpan) * 0.5f;
        var centerBound = (Mathf.Min(width, depth) * 0.5f) - grid.EffectivePadding;
        var centers = new HashSet<Vector2>();

        AssertThat(grid.EffectivePadding).IsEqualApprox(expectedPadding, 0.0001f);
        AssertThat(grid.EffectivePadding).IsLessEqual(padding);
        AssertThat(centerBound).IsGreaterEqual(RopeBenchmarkField.MinInnerSpan * 0.5f - 0.0001f);
        AssertThat(grid.SpacingX).IsGreater(0.0f);
        AssertThat(grid.SpacingZ).IsGreater(0.0f);

        for (var index = 0; index < 24; index++)
        {
            var center = RopeBenchmarkField.Center(index, 24, grid, 0.0f);

            AssertThat(float.IsFinite(center.X)).IsTrue();
            AssertThat(float.IsFinite(center.Z)).IsTrue();
            AssertThat(Mathf.Abs(center.X)).IsLessEqual(centerBound + 0.0001f);
            AssertThat(Mathf.Abs(center.Z)).IsLessEqual(centerBound + 0.0001f);
            centers.Add(new Vector2(center.X, center.Z));
        }

        AssertThat(centers.Count).IsEqual(24);
    }
}
