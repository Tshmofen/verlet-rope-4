using Godot;

namespace VerletRope4.Benchmark.Field;

/// <summary> The rectangle a benchmark field is spread over, divided into the cells its ropes are anchored in. </summary>
public static class RopeBenchmarkField
{
    private const float MinDepth = 0.01f;

    /// <summary> Columns and rows the field is spread over, and the distance between two of them. </summary>
    public readonly struct Grid
    {
        public int Columns { get; init; }
        public int Rows { get; init; }
        public float SpacingX { get; init; }
        public float SpacingZ { get; init; }
    }

    public static Grid Measure(int count, float width, float depth, float padding)
    {
        var innerWidth = Mathf.Max(0.0f, width - (2 * padding));
        var innerDepth = Mathf.Max(0.0f, depth - (2 * padding));
        var columns = Mathf.Clamp(
            Mathf.RoundToInt(Mathf.Sqrt(Mathf.Max(1, count) * innerWidth / Mathf.Max(MinDepth, innerDepth))),
            1,
            Mathf.Max(1, count)
        );
        var rows = Mathf.CeilToInt(count / (float)columns);

        return new Grid
        {
            Columns = columns,
            Rows = rows,
            SpacingX = columns > 1 ? innerWidth / (columns - 1) : 0.0f,
            SpacingZ = rows > 1 ? innerDepth / (rows - 1) : 0.0f
        };
    }

    public static Vector3 Center(int index, int count, Grid grid, float height)
    {
        var row = index / grid.Columns;
        var items = Mathf.Min(grid.Columns, count - (row * grid.Columns));

        return new Vector3(
            ((index % grid.Columns) - ((items - 1) * 0.5f)) * grid.SpacingX,
            height,
            (row - ((grid.Rows - 1) * 0.5f)) * grid.SpacingZ
        );
    }
}
