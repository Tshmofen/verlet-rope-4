using Godot;
using System.Collections.Generic;
using System.Linq;
using VerletRope4.Benchmark.Nodes;
using VerletRope4.Data;
using VerletRope4.Physics;

namespace VerletRope4.Benchmark.Field;

/// <summary> Builds the ropes and obstacle boxes for a benchmark field. </summary>
public static class RopeBenchmarkFieldBuilder
{
    private static readonly Color DynamicBodyColor = new(0.65f, 0.28f, 0.2f);
    private const string RopeTexturePath = "res://demo/textures/rope-seamless.png";

    /// <summary> Simulation behavior every benchmark rope is built with, so a measured rope never pauses. </summary>
    public const RopeSimulationBehavior SimulationBehavior = RopeSimulationBehavior.Editor;

    /// <summary> The field never culls a rope off-screen, so every rope of it is drawn and simulated in every window. </summary>
    public const bool UseVisibleOnScreenNotifier = false;

    /// <summary> The field keeps simulating a rope while it is invisible, so a window never measures a paused rope. </summary>
    public const bool IsDisabledWhenInvisible = false;

    public static (List<Node3D> Nodes, int Ropes) Build(RopeBenchmarkRig owner)
    {
        var grid = RopeBenchmarkField.Measure(owner.RopeCount, owner.FieldWidth, owner.FieldDepth, owner.FieldPadding);
        var nodes = new List<Node3D>();
        var ropes = 0;
        var ropeMaterial = owner.UseRopeTexture
            ? new StandardMaterial3D { AlbedoTexture = GD.Load<Texture2D>(RopeTexturePath) }
            : null;

        for (var i = 0; i < owner.RopeCount; i++)
        {
            var center = RopeBenchmarkField.Center(i, owner.RopeCount, grid, owner.AnchorHeight);
            var start = Add(owner, nodes, new Marker3D { Name = $"Start{i}", Position = center + (Vector3.Left * (owner.AnchorGap * 0.5f)) });
            var end = Add(owner, nodes, new Marker3D { Name = $"End{i}", Position = center + (Vector3.Right * (owner.AnchorGap * 0.5f)) });
            var rope = new VerletRopeSimulated
            {
                Name = $"Rope{i}",
                SimulationParticles = owner.SimulationParticles,
                PreprocessIterations = owner.PreprocessIterations,
                RopeLength = owner.RopeLength,
                RopeWidth = owner.RopeWidth,
                SubdivisionLodDistance = owner.SubdivisionLodDistance,
                MaterialOverride = ropeMaterial,
                MeshType = owner.MeshType,
                StiffnessIterations = owner.StiffnessIterations,
                Stiffness = owner.Stiffness,
                DampingFactor = owner.DampingFactor,
                RenderMode = owner.RenderMode,
                IsSelfColliding = owner.IsSelfColliding,
                SelfCollisionRadius = owner.SelfCollisionRadius,
                RopeCollisionBehavior = owner.CollisionBehavior,
                RopeCollisionType = owner.CollisionType,
                MaxDynamicCollisions = owner.MaxDynamicCollisions,
                SimulationBehavior = SimulationBehavior,
                UseVisibleOnScreenNotifier = UseVisibleOnScreenNotifier,
                IsDisabledWhenInvisible = IsDisabledWhenInvisible
            };

            rope.SetAttachmentPoints(null, start, null, end);
            Add(owner, nodes, rope);
            ropes++;
        }

        AddDynamicBodies(owner, grid, nodes);
        return (nodes, ropes);
    }

    private static void AddDynamicBodies(RopeBenchmarkRig owner, RopeBenchmarkField.Grid grid, List<Node3D> nodes)
    {
        var requested = owner.DynamicBodyCount;
        if (requested <= 0)
        {
            return;
        }

        var size = owner.DynamicBodySize;
        var material = new StandardMaterial3D { AlbedoColor = DynamicBodyColor };
        var box = new BoxMesh { Size = Vector3.One * size };
        var shape = new BoxShape3D { Size = Vector3.One * size };
        var placed = new List<Vector3>();
        var cellCount = Mathf.Max(1, owner.RopeCount);
        var duplicateSkips = 0;
        var overlapSkips = 0;

        for (var i = 0; i < requested; i++)
        {
            if (i >= cellCount)
            {
                duplicateSkips++;
                continue;
            }

            // Each rope cell takes at most one body and is the only candidate, so a box that spawns starts under a rope.
            // A candidate whose box would intersect an already placed one is skipped instead of stacked on it.
            var center = RopeBenchmarkField.Center(i, owner.RopeCount, grid, owner.AnchorHeight);
            var position = new Vector3(center.X, size * 0.5f, center.Z);
            if (placed.Any(other => Mathf.Abs(position.X - other.X) < size && Mathf.Abs(position.Z - other.Z) < size))
            {
                overlapSkips++;
                continue;
            }

            placed.Add(position);
            var body = new RigidBody3D
            {
                Name = $"DynamicBody{i}",
                Position = position,
                CanSleep = false
            };

            body.AddChild(new MeshInstance3D { Mesh = box, MaterialOverride = material });
            body.AddChild(new CollisionShape3D { Shape = shape });
            Add(owner, nodes, body);
        }

        var skipped = requested - placed.Count;
        if (skipped <= 0)
        {
            return;
        }

        var reused = duplicateSkips > 0
            ? $"{duplicateSkips} reused a rope cell already requested (only one body fits per cell, so lower `DynamicBodyCount` to at most `RopeCount` ({owner.RopeCount}))"
            : string.Empty;
        var overlapped = overlapSkips > 0
            ? $"{overlapSkips} overlapped a body already placed in another rope cell (use a wider field or a smaller `DynamicBodySize`)"
            : string.Empty;
        var reasons = duplicateSkips > 0 && overlapSkips > 0 ? $"{reused}, and {overlapped}." : $"{reused}{overlapped}.";

        GD.PushWarning($"Spawned {placed.Count} of {requested} dynamic bodies; skipped {skipped}: {reasons}");
    }

    private static TNode Add<TNode>(Node3D owner, List<Node3D> nodes, TNode node) where TNode : Node3D
    {
        owner.AddChild(node);
        nodes.Add(node);
        return node;
    }
}
