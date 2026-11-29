using Godot;
using System.Collections.Generic;
using System.Linq;
using VerletRope4.Data;
using VerletRope4.Physics;

namespace VerletRope4.Benchmark;

/// <summary>
/// Builds the field of ropes the benchmark scene measures. Every setting rebuilds the field when it is written, so the
/// whole measurement can be re-configured while the scene runs - what the field costs is read by <see cref="RopeBenchmarkHud"/>.
/// </summary>
public partial class RopeBenchmarkRig : Node3D
{
    private static readonly Color DynamicBodyColor = new(0.65f, 0.28f, 0.2f);

    private readonly List<Node3D> _field = [];

    private bool _isRegenerateQueued;

    private int _ropeCount = 24;
    private int _columns = 6;
    private float _spacing = 1.2f;
    private float _anchorHeight = 1.5f;
    private float _anchorGap = 0.6f;

    private int _simulationParticles = 20;
    private int _preprocessIterations = 60;
    private float _ropeLength = 3.0f;
    private float _ropeWidth = 0.07f;
    private RopeMeshType _meshType = RopeMeshType.Ribbon;
    private int _stiffnessIterations = 2;
    private float _stiffness = 0.9f;
    private float _dampingFactor = 1.0f;
    private RopeRenderMode _renderMode = RopeRenderMode.PhysicsAndMovement;

    private bool _isSelfColliding;
    private float _selfCollisionRadius = 0.12f;
    private RopeCollisionBehavior _collisionBehavior = RopeCollisionBehavior.SlideStretch;
    private RopeCollisionType _collisionType = RopeCollisionType.StaticOnly;
    private int _maxDynamicCollisions = 4;
    private int _dynamicBodyCount;
    private float _dynamicBodySize = 0.5f;

    [ExportCategory("Field")]
    [Export(PropertyHint.Range, "1,200")] public int RopeCount { get => _ropeCount; set => SetSetting(ref _ropeCount, value); }

    /// <summary> Amount of ropes placed side by side before the next row starts. </summary>
    [Export(PropertyHint.Range, "1,40")] public int Columns { get => _columns; set => SetSetting(ref _columns, value); }

    /// <summary> Distance between two neighbouring ropes. </summary>
    [Export(PropertyHint.Range, "0.2,10,0.1")] public float Spacing { get => _spacing; set => SetSetting(ref _spacing, value); }

    /// <summary>
    /// Height both anchors of every rope sit at. The sag of the default 3 m rope hangs about 1.45 m below its anchors, so the
    /// default 1.5 rests the field on the ground and anything from 3 upwards hangs it clear of it.
    /// </summary>
    [Export(PropertyHint.Range, "0.5,10,0.1")] public float AnchorHeight { get => _anchorHeight; set => SetSetting(ref _anchorHeight, value); }

    /// <summary> Horizontal distance between the two anchors of one rope, which sets how much slack the hanging length has. </summary>
    [Export(PropertyHint.Range, "0.1,5,0.1")] public float AnchorGap { get => _anchorGap; set => SetSetting(ref _anchorGap, value); }

    [ExportCategory("Rope")]
    [Export(PropertyHint.Range, "3,100")] public int SimulationParticles { get => _simulationParticles; set => SetSetting(ref _simulationParticles, value); }

    /// <summary>
    /// Steps every rope is pre-processed with when it is built. A rope laid out between two anchors starts stretched straight,
    /// so it needs a few dozen to begin hanging - without them the first seconds of a run measure the field still falling.
    /// </summary>
    [Export(PropertyHint.Range, "0,500")] public int PreprocessIterations { get => _preprocessIterations; set => SetSetting(ref _preprocessIterations, value); }

    [Export(PropertyHint.Range, "0.5,20,0.1")] public float RopeLength { get => _ropeLength; set => SetSetting(ref _ropeLength, value); }

    /// <summary> Visual width of the rope mesh, which does not affect the simulation. </summary>
    [Export(PropertyHint.Range, "0.01,1,0.01")] public float RopeWidth { get => _ropeWidth; set => SetSetting(ref _ropeWidth, value); }

    /// <summary> Ribbon or tube mesh, which is most of what a drawn rope costs. </summary>
    [Export] public RopeMeshType MeshType { get => _meshType; set => SetSetting(ref _meshType, value); }

    [Export(PropertyHint.Range, "1,10")] public int StiffnessIterations { get => _stiffnessIterations; set => SetSetting(ref _stiffnessIterations, value); }

    /// <summary> Share of the correction between two particles the stiffness pass applies, where a lower value gives a softer rope. </summary>
    [Export(PropertyHint.Range, "0.2,1.5")] public float Stiffness { get => _stiffness; set => SetSetting(ref _stiffness, value); }

    /// <summary> Velocity damping of the whole rope, which settles a spinning field but costs a pass over every particle. </summary>
    [Export(PropertyHint.Range, "0,10000")] public float DampingFactor { get => _dampingFactor; set => SetSetting(ref _dampingFactor, value); }

    /// <summary> How the ropes draw, which decides whether the mesh rebuild is part of the measured step at all. </summary>
    [Export] public RopeRenderMode RenderMode { get => _renderMode; set => SetSetting(ref _renderMode, value); }

    [ExportCategory("Collision")]
    [Export] public bool IsSelfColliding { get => _isSelfColliding; set => SetSetting(ref _isSelfColliding, value); }

    /// <summary> Particle radius the self-collision pass keeps apart, which decides how many pairs it has to push. </summary>
    [Export(PropertyHint.Range, "0.05,5.0")] public float SelfCollisionRadius { get => _selfCollisionRadius; set => SetSetting(ref _selfCollisionRadius, value); }

    /// <summary> Whether rope collisions are solved at all, where `None` is the physics-only measurement. </summary>
    [Export] public RopeCollisionBehavior CollisionBehavior { get => _collisionBehavior; set => SetSetting(ref _collisionBehavior, value); }

    /// <summary> Which bodies the rope collisions look for, where the dynamic variants need the boxes below. </summary>
    [Export] public RopeCollisionType CollisionType { get => _collisionType; set => SetSetting(ref _collisionType, value); }

    /// <summary> Boxes one rope sorts out of the dynamic overlap query, which caps what a crowded field costs per particle. </summary>
    [Export(PropertyHint.Range, "1,256")] public int MaxDynamicCollisions { get => _maxDynamicCollisions; set => SetSetting(ref _maxDynamicCollisions, value); }

    /// <summary> Amount of boxes dropped on the ground under the ropes, which is what the dynamic tracking pass has to find. A field
    /// hanging above the box tops rests clear of them, so an <see cref="AnchorHeight"/> past a couple of metres leaves the pass
    /// with nothing in reach. </summary>
    [Export(PropertyHint.Range, "0,40")] public int DynamicBodyCount { get => _dynamicBodyCount; set => SetSetting(ref _dynamicBodyCount, value); }

    [Export(PropertyHint.Range, "0.1,3,0.1")] public float DynamicBodySize { get => _dynamicBodySize; set => SetSetting(ref _dynamicBodySize, value); }

    public int BuiltRopeCount { get; private set; }

    /// <summary> Amount of times the field was rebuilt. </summary>
    public int Generation { get; private set; }

    /// <summary> Whether a rebuild is waiting to run, which means the field the settings describe is not the field in the scene yet. </summary>
    public bool IsRebuildPending => _isRegenerateQueued;

    public string DescribeField()
    {
        return $"{BuiltRopeCount} x {SimulationParticles} particles | anchor {AnchorHeight:0.##} gap {AnchorGap:0.##} | " +
               $"{DynamicBodyCount} dynamic bodies";
    }

    public void Regenerate()
    {
        _isRegenerateQueued = false;

        foreach (var node in _field.Where(node => !node.IsQueuedForDeletion()))
        {
            // Detached before it is freed, so the field never holds last build's ropes next to this build's own.
            RemoveChild(node);
            node.QueueFree();
        }

        _field.Clear();
        BuiltRopeCount = 0;

        BuildField();
        Generation++;
    }

    public override void _Ready()
    {
        Regenerate();
    }

    #region Field Building

    private void BuildField()
    {
        var columns = Mathf.Max(1, Columns);
        var columnOffset = (columns - 1) * 0.5f * Spacing;

        for (var i = 0; i < RopeCount; i++)
        {
            var column = i % columns;
            var row = i / columns;
            var center = new Vector3((column * Spacing) - columnOffset, AnchorHeight, row * Spacing);

            var start = AddFieldNode(new Marker3D { Name = $"Start{i}", Position = center + (Vector3.Left * (AnchorGap * 0.5f)) });
            var end = AddFieldNode(new Marker3D { Name = $"End{i}", Position = center + (Vector3.Right * (AnchorGap * 0.5f)) });

            var rope = new VerletRopeSimulated
            {
                Name = $"Rope{i}",
                SimulationParticles = SimulationParticles,
                PreprocessIterations = PreprocessIterations,
                RopeLength = RopeLength,
                RopeWidth = RopeWidth,
                MeshType = MeshType,
                StiffnessIterations = StiffnessIterations,
                Stiffness = Stiffness,
                DampingFactor = DampingFactor,
                RenderMode = RenderMode,
                IsSelfColliding = IsSelfColliding,
                SelfCollisionRadius = SelfCollisionRadius,
                RopeCollisionBehavior = CollisionBehavior,
                RopeCollisionType = CollisionType,
                MaxDynamicCollisions = MaxDynamicCollisions,
                SimulationBehavior = RopeSimulationBehavior.Editor,
                UseVisibleOnScreenNotifier = false,
                IsDisabledWhenInvisible = false
            };

            // Both ends anchored, so every run of the scene hangs the same field instead of unfolding each rope from its clump.
            rope.SetAttachmentPoints(null, start, null, end);

            AddChild(rope);
            _field.Add(rope);
            BuiltRopeCount++;
        }

        BuildDynamicBodies(columns);
    }

    private void BuildDynamicBodies(int columns)
    {
        if (DynamicBodyCount <= 0)
        {
            return;
        }

        var material = new StandardMaterial3D { AlbedoColor = DynamicBodyColor };
        var box = new BoxMesh { Size = Vector3.One * DynamicBodySize };
        var shape = new BoxShape3D { Size = Vector3.One * DynamicBodySize };
        var columnOffset = (columns - 1) * 0.5f * Spacing;

        for (var i = 0; i < DynamicBodyCount; i++)
        {
            var body = new RigidBody3D
            {
                Name = $"DynamicBody{i}",
                Position = new Vector3(((i % columns) * Spacing) - columnOffset, DynamicBodySize * 0.5f, (int)(i / columns) * Spacing),

                // A sleeping body stops moving, and a rope only collides with what moves through it.
                CanSleep = false
            };

            body.AddChild(new MeshInstance3D { Mesh = box, MaterialOverride = material });
            body.AddChild(new CollisionShape3D { Shape = shape });
            AddFieldNode(body);
        }
    }

    private TNode AddFieldNode<TNode>(TNode node) where TNode : Node3D
    {
        AddChild(node);
        _field.Add(node);

        return node;
    }

    #endregion

    #region Utility

    // ReSharper disable once RedundantAssignment
    private void SetSetting<T>(ref T setting, T value)
    {
        if (EqualityComparer<T>.Default.Equals(setting, value))
        {
            return;
        }

        setting = value;
        QueueRegenerate();
    }

    /// <summary> Rebuilds the field on the next frame, coalescing the writes of one inspector edit into a single rebuild. </summary>
    private void QueueRegenerate()
    {
        if (_isRegenerateQueued || !IsInsideTree())
        {
            return;
        }

        _isRegenerateQueued = true;
        Callable.From(RegenerateIfQueued).CallDeferred();
    }

    // A `Regenerate` that ran before this deferred call already rebuilt the field, so the queued rebuild is only worth doing
    // while the flag is still set.
    private void RegenerateIfQueued()
    {
        if (_isRegenerateQueued)
        {
            Regenerate();
        }
    }

    #endregion
}
