using VerletRope4.Benchmark.Nodes;
using VerletRope4.Data;

namespace VerletRope4.Benchmark.Measurement;

/// <summary> The rig configuration a window was measured with, read once for the rows and the JSON line of its report. </summary>
public readonly struct RopeBenchmarkRigSnapshot
{
    public float FieldWidth { get; init; }

    public float FieldDepth { get; init; }

    public float FieldPadding { get; init; }

    public float AnchorHeight { get; init; }

    public float AnchorGap { get; init; }

    public RopeMeshType Mesh { get; init; }

    public RopeRenderMode Render { get; init; }

    public RopeCollisionBehavior Collision { get; init; }

    public RopeCollisionType CollisionType { get; init; }

    public bool IsSelfColliding { get; init; }

    public float SelfCollisionRadius { get; init; }

    public float Stiffness { get; init; }

    public int StiffnessIterations { get; init; }

    public float DampingFactor { get; init; }

    public int Preprocess { get; init; }

    public float Length { get; init; }

    public float BoxSize { get; init; }

    public int DynamicBodies { get; init; }

    public int MaxDynamicCollisions { get; init; }

    public static RopeBenchmarkRigSnapshot Capture(RopeBenchmarkRig rig)
    {
        return new RopeBenchmarkRigSnapshot
        {
            FieldWidth = rig.FieldWidth,
            FieldDepth = rig.FieldDepth,
            FieldPadding = rig.FieldPadding,
            AnchorHeight = rig.AnchorHeight,
            AnchorGap = rig.AnchorGap,
            Mesh = rig.MeshType,
            Render = rig.RenderMode,
            Collision = rig.CollisionBehavior,
            CollisionType = rig.CollisionType,
            IsSelfColliding = rig.IsSelfColliding,
            SelfCollisionRadius = rig.SelfCollisionRadius,
            Stiffness = rig.Stiffness,
            StiffnessIterations = rig.StiffnessIterations,
            DampingFactor = rig.DampingFactor,
            Preprocess = rig.PreprocessIterations,
            Length = rig.RopeLength,
            BoxSize = rig.DynamicBodySize,
            DynamicBodies = rig.DynamicBodyCount,
            MaxDynamicCollisions = rig.MaxDynamicCollisions
        };
    }
}
