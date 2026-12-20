using Godot;
using System.Buffers;

namespace VerletRope4.Rendering.Tools;

public class RopeMeshRibbonTool : IRopeMeshTool
{
    private static readonly float Cos5Deg = Mathf.Cos(Mathf.DegToRad(5.0f));
    private static readonly float Cos15Deg = Mathf.Cos(Mathf.DegToRad(15.0f));
    private static readonly float Cos30Deg = Mathf.Cos(Mathf.DegToRad(30.0f));

    #region Utils

    private static float GetDrawSubdivisionStep(MeshRenderContext context, Vector3 cameraPosition, int particleIndex)
    {
        var particles = context.Particles;
        var camDistParticle = cameraPosition - particles[particleIndex].PositionRender;
        if (camDistParticle.LengthSquared() > context.SubdivisionLodDistance * context.SubdivisionLodDistance)
        {
            return 1.0f;
        }

        var tangentDots = particles[particleIndex].Tangent.Dot(particles[particleIndex + 1].Tangent);
        return
            tangentDots >= Cos5Deg ? 1.0f :
            tangentDots >= Cos15Deg ? 0.5f :
            tangentDots >= Cos30Deg ? 0.33333f :
            0.25f;
    }

    private static void CatmullInterpolate(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t, out Vector3 point, out Vector3 tangent)
    {
        var tSqr = t * t;
        var tCube = tSqr * t;

        var m1 = 0.5f * (p2 - p0);
        var m2 = 0.5f * (p3 - p1);

        var a = (2f * (p1 - p2)) + m1 + m2;
        var b = (-3f * (p1 - p2)) - (2f * m1) - m2;

        point = (a * tCube) + (b * tSqr) + (m1 * t) + p1;
        tangent = ((3f * a * tSqr) + (2f * b * t) + m1).Normalized();
    }

    private static void GetSimulationParticles(MeshRenderContext context, int index, out Vector3 p0, out Vector3 p1, out Vector3 p2, out Vector3 p3)
    {
        var particles = context.Particles;

        p0 = (index == 0)
            ? particles[index].PositionRender - (particles[index].Tangent * context.AverageSegmentLength)
            : particles[index - 1].PositionRender;

        p1 = particles[index].PositionRender;
        p2 = particles[index + 1].PositionRender;
        p3 = index == particles.Count - 2
            ? particles[index + 1].PositionRender + (particles[index + 1].Tangent * context.AverageSegmentLength)
            : particles[index + 2].PositionRender;
    }

    private static void GetDrawCounts(MeshRenderContext context, Vector3 cameraPosition, float[] steps, out int vertexCount, out int indexCount)
    {
        vertexCount = 0;
        indexCount = 0;

        for (var i = 0; i < context.Particles.Count - 1; i++)
        {
            var step = GetDrawSubdivisionStep(context, cameraPosition, i);
            steps[i] = step;
            var t = 0.0f;
            var stations = 0;

            while (true)
            {
                stations++;
                if (t >= 1.0f)
                {
                    break;
                }

                t = Mathf.Min(t + step, 1.0f);
            }

            vertexCount += stations * 2;
            indexCount += (stations - 1) * 6;
        }
    }

    private static void AddVertex(RopeMeshBuffer buffer, ref int vertex, Vector3 position, Vector3 normal, Vector3 tangent, Vector2 uv)
    {
        buffer.Vertices[vertex] = position;
        buffer.Normals[vertex] = normal;
        buffer.Uvs[vertex] = uv;
        buffer.Tangents[vertex * 4] = tangent.X;
        buffer.Tangents[(vertex * 4) + 1] = tangent.Y;
        buffer.Tangents[(vertex * 4) + 2] = tangent.Z;
        buffer.Tangents[(vertex * 4) + 3] = 1.0f;
        vertex++;
    }

    private static void AddQuadIndices(RopeMeshBuffer buffer, ref int index, int previousBase, int currentBase)
    {
        buffer.Indices[index++] = previousBase;
        buffer.Indices[index++] = currentBase;
        buffer.Indices[index++] = currentBase + 1;
        buffer.Indices[index++] = previousBase;
        buffer.Indices[index++] = currentBase + 1;
        buffer.Indices[index++] = previousBase + 1;
    }

    #endregion

    public void DrawParticles(MeshRenderContext context)
    {
        var particles = context.Particles;
        var cameraPosition = context.CurrentCamera?.GlobalPosition ?? Vector3.Zero;
        var globalPosition = context.GlobalPosition;
        var ropeWidth = context.RopeWidth;

        var segmentCount = Mathf.Max(particles.Count - 1, 0);
        var steps = ArrayPool<float>.Shared.Rent(segmentCount);

        try
        {
            GetDrawCounts(context, cameraPosition, steps, out var vertexCount, out var indexCount);
            if (vertexCount == 0 || indexCount == 0)
            {
                return;
            }

            var buffer = RopeMeshBufferPool.Rent(vertexCount, indexCount);

            try
            {
                var vertex = 0;
                var index = 0;
                var endPosition = Vector3.Zero;
                var endNormal = Vector3.Zero;
                var endTangent = Vector3.Zero;
                var endBinormal = Vector3.Zero;

                for (var i = 0; i < particles.Count - 1; i++)
                {
                    GetSimulationParticles(context, i, out var p0, out var p1, out var p2, out var p3);
                    var step = steps[i];
                    var previousBase = -1;
                    var t = 0.0f;

                    while (true)
                    {
                        Vector3 position;
                        Vector3 normal;
                        Vector3 tangent;
                        Vector3 binormal;

                        // The previous segment's endpoint is this segment's start; reuse its frame across the UV seam.
                        if (i > 0 && t == 0.0f)
                        {
                            position = endPosition;
                            normal = endNormal;
                            tangent = endTangent;
                            binormal = endBinormal;
                        }
                        else
                        {
                            CatmullInterpolate(p0, p1, p2, p3, t, out position, out tangent);

                            // Project the view-facing direction off the rope so the normal stays perpendicular to the strip.
                            normal = cameraPosition - position;
                            normal -= tangent * normal.Dot(tangent);
                            normal = normal.Normalized();
                            binormal = tangent.Cross(normal).Normalized();
                            position -= globalPosition;
                        }

                        var currentBase = vertex;
                        AddVertex(buffer, ref vertex, position - (binormal * ropeWidth), normal, tangent, new Vector2(t, 0.0f));
                        AddVertex(buffer, ref vertex, position + (binormal * ropeWidth), normal, tangent, new Vector2(t, 1.0f));

                        if (previousBase >= 0)
                        {
                            AddQuadIndices(buffer, ref index, previousBase, currentBase);
                        }

                        if (t >= 1.0f)
                        {
                            endPosition = position;
                            endNormal = normal;
                            endTangent = tangent;
                            endBinormal = binormal;
                            break;
                        }

                        previousBase = currentBase;
                        t = Mathf.Min(t + step, 1.0f);
                    }
                }

                buffer.Submit(context.ArrayMesh);
            }
            finally
            {
                RopeMeshBufferPool.Return(buffer);
            }
        }
        finally
        {
            ArrayPool<float>.Shared.Return(steps);
        }
    }
}
