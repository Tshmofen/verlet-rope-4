using Godot;
using Godot.Collections;
using System.Collections.Generic;
using System.Threading;

namespace VerletRope4.Rendering.Tools;

internal sealed class RopeMeshBuffer
{
    public long Key { get; }
    public long Bytes { get; }
    public Vector3[] Vertices { get; }
    public Vector3[] Normals { get; }
    public Vector2[] Uvs { get; }
    public float[] Tangents { get; }
    public int[] Indices { get; }
    public LinkedListNode<RopeMeshBuffer> PoolNode { get; }

    public RopeMeshBuffer(int vertexCount, int indexCount)
    {
        Key = ((long)vertexCount << 32) | (uint)indexCount;
        Bytes = ((long)vertexCount * 48) + ((long)indexCount * 4);
        Vertices = new Vector3[vertexCount];
        Normals = new Vector3[vertexCount];
        Uvs = new Vector2[vertexCount];
        Tangents = new float[vertexCount * 4];
        Indices = new int[indexCount];
        PoolNode = new LinkedListNode<RopeMeshBuffer>(this);
    }

    public void Submit(ArrayMesh mesh, Array arrays)
    {
        if (arrays == null)
        {
            using var fallback = new Array();
            fallback.Resize((int)Mesh.ArrayType.Max);
            Submit(mesh, fallback);
            return;
        }

        arrays[(int)Mesh.ArrayType.Vertex] = Vertices;
        arrays[(int)Mesh.ArrayType.Normal] = Normals;
        arrays[(int)Mesh.ArrayType.TexUV] = Uvs;
        arrays[(int)Mesh.ArrayType.Tangent] = Tangents;
        arrays[(int)Mesh.ArrayType.Index] = Indices;

        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
    }
}

internal static class RopeMeshBufferPool
{
    // High-water marks change with LOD, so a bounded cache keeps common layouts reusable without retaining every size seen.
    private const long RetainedByteLimit = 8 * 1024 * 1024;

    private static readonly Lock PoolLock = new();
    private static readonly System.Collections.Generic.Dictionary<long, LinkedListNode<RopeMeshBuffer>> Available = new();
    private static readonly LinkedList<RopeMeshBuffer> Order = [];
    private static long _retainedBytes;

    public static RopeMeshBuffer Rent(int vertexCount, int indexCount)
    {
        var key = ((long)vertexCount << 32) | (uint)indexCount;

        lock (PoolLock)
        {
            if (Available.Remove(key, out var node))
            {
                Order.Remove(node);
                _retainedBytes -= node.Value.Bytes;
                return node.Value;
            }
        }

        return new RopeMeshBuffer(vertexCount, indexCount);
    }

    public static void Return(RopeMeshBuffer buffer)
    {
        lock (PoolLock)
        {
            if (buffer.Bytes > RetainedByteLimit || Available.ContainsKey(buffer.Key))
            {
                return;
            }

            while (Order.First != null && _retainedBytes + buffer.Bytes > RetainedByteLimit)
            {
                var oldest = Order.First.Value;
                Order.RemoveFirst();
                Available.Remove(oldest.Key);
                _retainedBytes -= oldest.Bytes;
            }

            Order.AddLast(buffer.PoolNode);
            Available.Add(buffer.Key, buffer.PoolNode);
            _retainedBytes += buffer.Bytes;
        }
    }
}
