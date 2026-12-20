using Godot;

namespace VerletRope4.Rendering.Tools;

public class RopeMeshRibbonTool : IRopeMeshTool
{
    private static readonly float Cos5Deg = Mathf.Cos(Mathf.DegToRad(5.0f));
    private const float FlatSurfaceAlignment = 0.2f;
    private const float SteepSurfaceAlignment = 0.6f;
    private const float MinimumNormalLengthSquared = 0.0001f;

    #region Utils

    private static int GetDrawSpan(MeshRenderContext context, Vector3 cameraPosition, int particleIndex, int remainingSegments, out bool canSubdivide)
    {
        canSubdivide = false;

        if (context.SubdivisionLodDistance <= 0.0f)
        {
            return 1;
        }

        var particles = context.Particles;
        var camDistParticle = cameraPosition - particles[particleIndex].PositionRender;
        var camDistSquared = camDistParticle.LengthSquared();
        var lodDistSquared = context.SubdivisionLodDistance * context.SubdivisionLodDistance;
        if (camDistSquared > lodDistSquared * 4.0f)
        {
            return Mathf.Min(4, remainingSegments);
        }

        if (camDistSquared > lodDistSquared)
        {
            return Mathf.Min(2, remainingSegments);
        }

        canSubdivide = true;
        return 1;
    }

    private static bool ShouldInsertMidpoint(MeshRenderContext context, int particleIndex)
    {
        var particles = context.Particles;
        return particles[particleIndex].Tangent.Dot(particles[particleIndex + 1].Tangent) < Cos5Deg;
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

    private static float GetSurfaceWeight(Vector3 tangent, Vector3 supportNormal, float contactWeight)
    {
        if (contactWeight <= 0.0f || supportNormal.LengthSquared() < MinimumNormalLengthSquared || tangent.LengthSquared() < MinimumNormalLengthSquared)
        {
            return 0.0f;
        }

        var alignment = Mathf.Abs(tangent.Dot(supportNormal));
        var weight = Mathf.Clamp((SteepSurfaceAlignment - alignment) / (SteepSurfaceAlignment - FlatSurfaceAlignment), 0.0f, 1.0f);
        return contactWeight * weight * weight * (3.0f - (2.0f * weight));
    }

    private static void GetFrame(MeshRenderContext context, Vector3 cameraPosition, Vector3 position, Vector3 tangent, Vector3 supportNormal, float contactWeight, out Vector3 localPosition, out Vector3 normal, out Vector3 binormal)
    {
        // Project the view-facing direction off the rope so the normal stays perpendicular to the strip.
        normal = cameraPosition - position;
        normal -= tangent * normal.Dot(tangent);
        normal = normal.Normalized();

        var surfaceWeight = GetSurfaceWeight(tangent, supportNormal, contactWeight);
        if (surfaceWeight > 0.0f)
        {
            var surfaceNormal = (supportNormal - (tangent * tangent.Dot(supportNormal))).Normalized();
            if (normal.LengthSquared() < 0.5f)
            {
                normal = surfaceNormal;
            }

            if (surfaceNormal.Dot(normal) < 0.0f)
            {
                surfaceNormal = -surfaceNormal;
            }

            normal = normal.Lerp(surfaceNormal, surfaceWeight).Normalized();
        }

        var projectedNormal = normal - (tangent * normal.Dot(tangent));
        if (projectedNormal.LengthSquared() > MinimumNormalLengthSquared)
        {
            normal = projectedNormal.Normalized();
        }

        binormal = tangent.Cross(normal).Normalized();
        localPosition = position - context.GlobalPosition + (normal * (context.RopeWidth * surfaceWeight));
    }

    private static void GetParticleFrame(MeshRenderContext context, Vector3 cameraPosition, int particleIndex, out Vector3 position, out Vector3 normal, out Vector3 tangent, out Vector3 binormal)
    {
        var particle = context.Particles[particleIndex];
        tangent = particle.Tangent;
        var supportNormal = particle.ContactNormalRender;
        var contactWeight = particle.ContactWeightRender;
        GetFrame(context, cameraPosition, particle.PositionRender, tangent, supportNormal, contactWeight, out position, out normal, out binormal);
    }

    private static void GetMidpointFrame(MeshRenderContext context, Vector3 cameraPosition, int particleIndex, out Vector3 position, out Vector3 normal, out Vector3 tangent, out Vector3 binormal)
    {
        GetSimulationParticles(context, particleIndex, out var p0, out var p1, out var p2, out var p3);
        CatmullInterpolate(p0, p1, p2, p3, 0.5f, out var point, out tangent);
        ref var startParticle = ref context.Particles[particleIndex];
        ref var endParticle = ref context.Particles[particleIndex + 1];
        var startContact = startParticle.ContactNormalRender;
        var endContact = endParticle.ContactNormalRender;
        var startWeight = startParticle.ContactWeightRender;
        var endWeight = endParticle.ContactWeightRender;
        var contactWeight = (startWeight + endWeight) * 0.5f;
        var supportSum = (startContact * startWeight) + (endContact * endWeight);
        var supportNormal = supportSum.LengthSquared() > MinimumNormalLengthSquared ? supportSum.Normalized() : Vector3.Zero;
        GetFrame(context, cameraPosition, point, tangent, supportNormal, contactWeight, out position, out normal, out binormal);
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
        var ropeWidth = context.RopeWidth;

        var segmentCount = Mathf.Max(particles.Count - 1, 0);
        if (segmentCount == 0)
        {
            return;
        }

        var vertexCount = 0;
        var indexCount = 0;
        for (var i = 0; i < segmentCount;)
        {
            var span = GetDrawSpan(context, cameraPosition, i, segmentCount - i, out var canSubdivide);
            var subdivide = canSubdivide && ShouldInsertMidpoint(context, i);
            vertexCount += subdivide ? 6 : 4;
            indexCount += subdivide ? 12 : 6;
            i += span;
        }

        var buffer = RopeMeshBufferPool.Rent(vertexCount, indexCount);

        try
        {
            var vertex = 0;
            var index = 0;
            GetParticleFrame(context, cameraPosition, 0, out var startPosition, out var startNormal, out var startTangent, out var startBinormal);

            for (var i = 0; i < segmentCount;)
            {
                var span = GetDrawSpan(context, cameraPosition, i, segmentCount - i, out var canSubdivide);
                var endIndex = i + span;
                GetParticleFrame(context, cameraPosition, endIndex, out var endPosition, out var endNormal, out var endTangent, out var endBinormal);

                var startBase = vertex;
                AddVertex(buffer, ref vertex, startPosition - (startBinormal * ropeWidth), startNormal, startTangent, new Vector2(0.0f, 0.0f));
                AddVertex(buffer, ref vertex, startPosition + (startBinormal * ropeWidth), startNormal, startTangent, new Vector2(0.0f, 1.0f));

                if (canSubdivide && ShouldInsertMidpoint(context, i))
                {
                    GetMidpointFrame(context, cameraPosition, i, out var midPosition, out var midNormal, out var midTangent, out var midBinormal);
                    var midBase = vertex;
                    AddVertex(buffer, ref vertex, midPosition - (midBinormal * ropeWidth), midNormal, midTangent, new Vector2(0.5f, 0.0f));
                    AddVertex(buffer, ref vertex, midPosition + (midBinormal * ropeWidth), midNormal, midTangent, new Vector2(0.5f, 1.0f));
                    AddQuadIndices(buffer, ref index, startBase, midBase);
                    startBase = midBase;
                }

                var endBase = vertex;
                // A far span covers that many simulation segments, so its end U keeps the material from stretching.
                AddVertex(buffer, ref vertex, endPosition - (endBinormal * ropeWidth), endNormal, endTangent, new Vector2(span, 0.0f));
                AddVertex(buffer, ref vertex, endPosition + (endBinormal * ropeWidth), endNormal, endTangent, new Vector2(span, 1.0f));

                AddQuadIndices(buffer, ref index, startBase, endBase);

                startPosition = endPosition;
                startNormal = endNormal;
                startTangent = endTangent;
                startBinormal = endBinormal;
                i = endIndex;
            }

            buffer.Submit(context.ArrayMesh);
        }
        finally
        {
            RopeMeshBufferPool.Return(buffer);
        }
    }
}
