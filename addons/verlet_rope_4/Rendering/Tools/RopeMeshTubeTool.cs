using Godot;
using System.Buffers;
using System.Collections.Generic;

namespace VerletRope4.Rendering.Tools;

public class RopeMeshTubeTool : IRopeMeshTool
{
    private static readonly float Cos5Deg = Mathf.Cos(Mathf.DegToRad(5.0f));
    private static readonly float Cos15Deg = Mathf.Cos(Mathf.DegToRad(15.0f));
    private static readonly float Cos30Deg = Mathf.Cos(Mathf.DegToRad(30.0f));

    private static readonly Dictionary<int, (float[] Cos, float[] Sin)> RingTrigCache = new();
    private static readonly object CacheLock = new();

    #region Utility Methods

    private static (float[] Cos, float[] Sin) GetRingTrig(int segments)
    {
        if (RingTrigCache.TryGetValue(segments, out var trig))
        {
            return trig;
        }

        lock (CacheLock)
        {
            if (RingTrigCache.TryGetValue(segments, out trig))
            {
                return trig;
            }

            var cos = new float[segments];
            var sin = new float[segments];

            for (var j = 0; j < segments; j++)
            {
                var angle = j * Mathf.Tau / segments;
                cos[j] = Mathf.Cos(angle);
                sin[j] = Mathf.Sin(angle);
            }

            RingTrigCache[segments] = trig = (cos, sin);
            return trig;
        }
    }

    private static float GetDrawSubdivisionStep(MeshRenderContext context, Vector3 cameraPosition, int particleIndex)
    {
        var particles = context.Particles;
        var camDistParticle = cameraPosition - particles[particleIndex].PositionRender;
        if (camDistParticle.LengthSquared() > context.SubdivisionLodDistance * context.SubdivisionLodDistance)
        {
            return 1.0f;
        }

        var tangentDots = particles[particleIndex].Tangent.Dot(particles[particleIndex + 1].Tangent);
        return tangentDots >= Cos5Deg ? 1.0f :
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
        p0 = index == 0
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
        if (context.Particles.Count < 2)
        {
            vertexCount = 0;
            indexCount = 0;
            return;
        }

        var tubeSegments = context.TubeSegments;
        var stationCount = 0;

        for (var i = 0; i < context.Particles.Count - 1; i++)
        {
            var step = GetDrawSubdivisionStep(context, cameraPosition, i);
            steps[i] = step;
            var t = 0.0f;

            while (true)
            {
                stationCount++;
                if (t >= 1.0f)
                {
                    break;
                }

                t = Mathf.Min(t + step, 1.0f);
            }
        }

        var hasCaps = tubeSegments >= 3;
        vertexCount = (stationCount * (tubeSegments + 1)) + (hasCaps ? 2 * (tubeSegments + 1) : 0);
        indexCount = ((stationCount - (context.Particles.Count - 1)) * tubeSegments * 6) + (hasCaps ? tubeSegments * 6 : 0);
    }

    private static void SetVertex(RopeMeshBuffer buffer, int vertex, Vector3 position, Vector3 normal, Vector3 tangent, Vector2 uv)
    {
        buffer.Vertices[vertex] = position;
        buffer.Normals[vertex] = normal;
        buffer.Uvs[vertex] = uv;
        buffer.Tangents[vertex * 4] = tangent.X;
        buffer.Tangents[(vertex * 4) + 1] = tangent.Y;
        buffer.Tangents[(vertex * 4) + 2] = tangent.Z;
        buffer.Tangents[(vertex * 4) + 3] = 1.0f;
    }

    private static void AddVertex(RopeMeshBuffer buffer, ref int vertex, Vector3 position, Vector3 normal, Vector3 tangent, Vector2 uv)
    {
        SetVertex(buffer, vertex, position, normal, tangent, uv);
        vertex++;
    }

    private static void AddTubeIndices(RopeMeshBuffer buffer, ref int index, int previousRingBase, int ringBase, int tubeSegments)
    {
        for (var j = 0; j < tubeSegments; j++)
        {
            var next = j + 1;
            buffer.Indices[index++] = previousRingBase + j;
            buffer.Indices[index++] = ringBase + j;
            buffer.Indices[index++] = ringBase + next;
            buffer.Indices[index++] = previousRingBase + j;
            buffer.Indices[index++] = ringBase + next;
            buffer.Indices[index++] = previousRingBase + next;
        }
    }

    private static int AddRing(RopeMeshBuffer buffer, ref int vertex, Vector3 center, Vector3 normal, Vector3 binormal, Vector3 tangent, float u, int tubeSegments, float ropeWidth, float[] ringCos, float[] ringSin)
    {
        var ringBase = vertex;

        for (var j = 0; j < tubeSegments; j++)
        {
            var radial = (ringCos[j] * normal) + (ringSin[j] * binormal);
            AddVertex(buffer, ref vertex, center + (ropeWidth * radial), radial, tangent, new Vector2(u, j / (float)tubeSegments));
        }

        // The closing strip needs a V=1 vertex; sharing V=0 would interpolate backwards across the ring.
        AddVertex(buffer, ref vertex, center + (ropeWidth * normal), normal, tangent, new Vector2(u, 1.0f));

        return ringBase;
    }

    private static (int FirstBase, int SecondBase) AddRingPair(
        RopeMeshBuffer buffer,
        ref int vertex,
        Vector3 center,
        Vector3 normal,
        Vector3 binormal,
        Vector3 tangent,
        float firstU,
        float secondU,
        int tubeSegments,
        float ropeWidth,
        float[] ringCos,
        float[] ringSin)
    {
        var ringVertexCount = tubeSegments + 1;
        var firstBase = vertex;
        var secondBase = vertex + ringVertexCount;

        for (var j = 0; j < tubeSegments; j++)
        {
            var radial = (ringCos[j] * normal) + (ringSin[j] * binormal);
            var ringPosition = center + (ropeWidth * radial);
            var v = j / (float)tubeSegments;
            SetVertex(buffer, firstBase + j, ringPosition, radial, tangent, new Vector2(firstU, v));
            SetVertex(buffer, secondBase + j, ringPosition, radial, tangent, new Vector2(secondU, v));
        }

        var seamPosition = center + (ropeWidth * normal);
        SetVertex(buffer, firstBase + tubeSegments, seamPosition, normal, tangent, new Vector2(firstU, 1.0f));
        SetVertex(buffer, secondBase + tubeSegments, seamPosition, normal, tangent, new Vector2(secondU, 1.0f));
        vertex += ringVertexCount * 2;
        return (firstBase, secondBase);
    }

    private static void AddCap(RopeMeshBuffer buffer, ref int vertex, ref int index, int ringBase, Vector3 center, Vector3 normal, int tubeSegments, float[] ringCos, float[] ringSin, bool isStart)
    {
        var capBase = vertex;
        AddVertex(buffer, ref vertex, center, normal, buffer.Normals[ringBase], new Vector2(0.5f, 0.5f));

        for (var j = 0; j < tubeSegments; j++)
        {
            AddVertex(
                buffer,
                ref vertex,
                buffer.Vertices[ringBase + j],
                normal,
                buffer.Normals[ringBase + j],
                new Vector2(0.5f + (0.5f * ringCos[j]), 0.5f + (0.5f * ringSin[j])));
        }

        for (var j = 0; j < tubeSegments; j++)
        {
            var next = (j + 1) % tubeSegments;
            buffer.Indices[index++] = capBase;

            if (isStart)
            {
                buffer.Indices[index++] = capBase + 1 + j;
                buffer.Indices[index++] = capBase + 1 + next;
            }
            else
            {
                buffer.Indices[index++] = capBase + 1 + next;
                buffer.Indices[index++] = capBase + 1 + j;
            }
        }
    }

    #endregion

    public void DrawParticles(MeshRenderContext context)
    {
        var particles = context.Particles;
        var cameraPosition = context.CurrentCamera?.GlobalPosition ?? Vector3.Zero;
        var globalPosition = context.GlobalPosition;
        var tubeSegments = context.TubeSegments;
        var segmentCount = Mathf.Max(particles.Count - 1, 0);
        var steps = ArrayPool<float>.Shared.Rent(segmentCount);

        try
        {
            GetDrawCounts(context, cameraPosition, steps, out var vertexCount, out var indexCount);
            if (vertexCount == 0 || indexCount == 0)
            {
                return;
            }

            var (ringCos, ringSin) = GetRingTrig(tubeSegments);
            var buffer = RopeMeshBufferPool.Rent(vertexCount, indexCount);

            try
            {
                var vertex = 0;
                var index = 0;
                var firstRingBase = -1;
                var lastRingBase = -1;
                var startCenter = Vector3.Zero;
                var startTangent = Vector3.Zero;
                var endCenter = Vector3.Zero;
                var endTangent = Vector3.Zero;
                var previousTangent = Vector3.Zero;
                var frameNormal = Vector3.Zero;
                var hasFrame = false;
                var previousRingBase = -1;

                for (var i = 0; i < particles.Count - 1; i++)
                {
                    GetSimulationParticles(context, i, out var p0, out var p1, out var p2, out var p3);
                    var step = steps[i];
                    var isSegmentStart = true;
                    var t = 0.0f;

                    while (true)
                    {
                        CatmullInterpolate(p0, p1, p2, p3, t, out var center, out var tangent);
                        var localCenter = center - globalPosition;

                        // Collapsed particles have zero tangents, and Godot's quaternion construction throws on those; keep the last frame.
                        if (tangent.IsZeroApprox())
                        {
                            if (!hasFrame)
                            {
                                frameNormal = Vector3.Zero;
                                previousTangent = Vector3.Zero;
                            }
                        }
                        else if (hasFrame)
                        {
                            var rotation = previousTangent.IsZeroApprox() ? Quaternion.Identity : new Quaternion(previousTangent, tangent);
                            var newNormal = rotation * frameNormal;
                            newNormal = (newNormal - (tangent * tangent.Dot(newNormal))).Normalized();
                            previousTangent = tangent;
                            frameNormal = newNormal;
                        }
                        else
                        {
                            var up = Mathf.Abs(tangent.Dot(Vector3.Up)) > 0.99f ? Vector3.Right : Vector3.Up;
                            frameNormal = (up - (tangent * tangent.Dot(up))).Normalized();
                            previousTangent = tangent;
                            hasFrame = true;
                        }

                        var ringBinormal = hasFrame ? previousTangent.Cross(frameNormal).Normalized() : Vector3.Zero;
                        int ringBase;

                        // A boundary ring needs V=1 to close the incoming strip and U=0 to start the outgoing one.
                        if (isSegmentStart && i > 0)
                        {
                            var (seamBase, boundaryBase) = AddRingPair(buffer, ref vertex, localCenter, frameNormal, ringBinormal, tangent, 1.0f, 0.0f, tubeSegments, context.RopeWidth, ringCos, ringSin);
                            AddTubeIndices(buffer, ref index, previousRingBase, seamBase, tubeSegments);
                            ringBase = boundaryBase;
                        }
                        else
                        {
                            ringBase = AddRing(buffer, ref vertex, localCenter, frameNormal, ringBinormal, tangent, t, tubeSegments, context.RopeWidth, ringCos, ringSin);
                        }

                        if (isSegmentStart)
                        {
                            if (i == 0)
                            {
                                firstRingBase = ringBase;
                                startCenter = localCenter;
                                startTangent = tangent;
                            }

                            isSegmentStart = false;
                        }
                        else
                        {
                            AddTubeIndices(buffer, ref index, previousRingBase, ringBase, tubeSegments);
                        }

                        previousRingBase = ringBase;
                        lastRingBase = ringBase;
                        endCenter = localCenter;
                        endTangent = tangent;

                        if (t >= 1.0f)
                        {
                            break;
                        }

                        var nextT = Mathf.Min(t + step, 1.0f);
                        if (nextT >= 1.0f && i < particles.Count - 2)
                        {
                            break;
                        }

                        t = nextT;
                    }
                }

                if (tubeSegments >= 3)
                {
                    AddCap(buffer, ref vertex, ref index, firstRingBase, startCenter, -startTangent, tubeSegments, ringCos, ringSin, true);
                    AddCap(buffer, ref vertex, ref index, lastRingBase, endCenter, endTangent, tubeSegments, ringCos, ringSin, false);
                }

                buffer.Submit(context.ArrayMesh, context.SurfaceArrays);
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
