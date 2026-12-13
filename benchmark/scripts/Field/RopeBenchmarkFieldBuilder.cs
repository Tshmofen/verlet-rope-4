using Godot;
using System.Collections.Generic;
using VerletRope4.Benchmark.Nodes;
using VerletRope4.Data;
using VerletRope4.Physics;

namespace VerletRope4.Benchmark.Field;

/// <summary> Builds the ropes and the obstacle boxes one field is measured with, under the rig that owns them. </summary>
public static class RopeBenchmarkFieldBuilder
{
    private static readonly Color DynamicBodyColor = new(0.65f, 0.28f, 0.2f);

    /// <summary> Simulation behavior every benchmark rope is built with, so a measured rope never pauses. </summary>
    public const RopeSimulationBehavior SimulationBehavior = RopeSimulationBehavior.Editor;

    /// <summary> The field never culls a rope off screen, so every rope of it is drawn and simulated in every window. </summary>
    public const bool UseVisibleOnScreenNotifier = false;

    /// <summary> The field keeps simulating a rope while it is invisible, so a window never measures a paused rope. </summary>
    public const bool IsDisabledWhenInvisible = false;

    public static (List<Node3D> Nodes, int Ropes) Build(RopeBenchmarkRig owner)
    {
        var grid = RopeBenchmarkField.Measure(owner.RopeCount, owner.FieldWidth, owner.FieldDepth, owner.FieldPadding);
        var nodes = new List<Node3D>();
        var ropes = 0;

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
        if (owner.DynamicBodyCount <= 0)
        {
            return;
        }

        var material = new StandardMaterial3D { AlbedoColor = DynamicBodyColor };
        var box = new BoxMesh { Size = Vector3.One * owner.DynamicBodySize };
        var shape = new BoxShape3D { Size = Vector3.One * owner.DynamicBodySize };

        for (var i = 0; i < owner.DynamicBodyCount; i++)
        {
            // Laid out in the cells of the ropes, so every box is dropped under a rope;
            var center = RopeBenchmarkField.Center(i % Mathf.Max(1, owner.RopeCount), owner.RopeCount, grid, owner.AnchorHeight);
            var body = new RigidBody3D
            {
                Name = $"DynamicBody{i}",
                Position = new Vector3(center.X, owner.DynamicBodySize * 0.5f, center.Z),
                CanSleep = false
            };

            body.AddChild(new MeshInstance3D { Mesh = box, MaterialOverride = material });
            body.AddChild(new CollisionShape3D { Shape = shape });
            Add(owner, nodes, body);
        }
    }

    private static TNode Add<TNode>(Node3D owner, List<Node3D> nodes, TNode node) where TNode : Node3D
    {
        owner.AddChild(node);
        nodes.Add(node);
        return node;
    }
}
