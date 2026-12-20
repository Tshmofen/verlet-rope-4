using Godot;
using System.Collections.Generic;
using System.Linq;
using VerletRope4.Benchmark.Field;
using VerletRope4.Data;

namespace VerletRope4.Benchmark.Nodes;

/// <summary>
/// Builds the configured field of ropes and obstacle boxes. Every setting change queues a rebuild, so the field can be
/// reconfigured at runtime.
/// </summary>
public partial class RopeBenchmarkRig : Node3D
{
    /// <summary> Lowest rope count the rig accepts. </summary>
    public const int MinRopeCount = 1;
    /// <summary> Highest rope count the rig accepts. </summary>
    public const int MaxRopeCount = 200;
    /// <summary> Fewest particles one rope can simulate. </summary>
    public const int MinParticles = 3;
    /// <summary> Most particles one rope can simulate. </summary>
    public const int MaxParticles = 100;

    private readonly List<Node3D> _field = [];

    private int _ropeCount = 24;
    private float _fieldWidth = 20.0f;
    private float _fieldDepth = 20.0f;
    private float _fieldPadding = 1.0f;
    private float _anchorHeight = 1.5f;
    private float _anchorGap = 0.6f;

    private int _simulationParticles = 20;
    private int _preprocessIterations = 60;
    private float _ropeLength = 3.0f;
    private float _ropeWidth = 0.07f;
    private float _subdivisionLodDistance = 15.0f;
    private bool _useRopeTexture;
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
    [Export(PropertyHint.Range, "1,200")] public int RopeCount { get => _ropeCount; set => SetSetting(ref _ropeCount, Mathf.Clamp(value, MinRopeCount, MaxRopeCount)); }
    /// <summary> Width of the rectangle the field is spread over, along `X`. </summary>
    [Export(PropertyHint.Range, "1,200,0.5")] public float FieldWidth { get => _fieldWidth; set => SetSetting(ref _fieldWidth, value); }
    /// <summary> Depth of the same rectangle, along `Z`. </summary>
    [Export(PropertyHint.Range, "1,200,0.5")] public float FieldDepth { get => _fieldDepth; set => SetSetting(ref _fieldDepth, value); }
    /// <summary>
    /// Inset the field keeps from the edges of that rectangle. When it would leave less than
    /// <see cref="RopeBenchmarkField.MinInnerSpan"/> on a side that is long enough, it is reduced to keep that span; a shorter
    /// side keeps its whole length. The effective inset is <see cref="RopeBenchmarkField.Grid.EffectivePadding"/>.
    /// </summary>
    [Export(PropertyHint.Range, "0,10,0.1")] public float FieldPadding { get => _fieldPadding; set => SetSetting(ref _fieldPadding, value); }
    /// <summary>
    /// Height both anchors of every rope sit at. The sag of the default 3 m rope hangs about 1.45 m below its anchors, so the
    /// default 1.5 rests the field on the ground and anything from 3 upwards hangs it clear of it.
    /// </summary>
    [Export(PropertyHint.Range, "0.5,10,0.1")] public float AnchorHeight { get => _anchorHeight; set => SetSetting(ref _anchorHeight, value); }
    /// <summary> Horizontal distance between the two anchors of one rope, which sets how much slack the hanging length has. </summary>
    [Export(PropertyHint.Range, "0.1,5,0.1")] public float AnchorGap { get => _anchorGap; set => SetSetting(ref _anchorGap, value); }

    [ExportCategory("Rope")]
    [Export(PropertyHint.Range, "3,100")] public int SimulationParticles { get => _simulationParticles; set => SetSetting(ref _simulationParticles, Mathf.Clamp(value, MinParticles, MaxParticles)); }
    /// <summary>
    /// Steps every rope is pre-processed with when it is built. A rope laid out between two anchors starts stretched straight,
    /// so it needs a few dozen to begin hanging - without them the first seconds of a run measure the field still falling.
    /// </summary>
    [Export(PropertyHint.Range, "0,500")] public int PreprocessIterations { get => _preprocessIterations; set => SetSetting(ref _preprocessIterations, value); }
    [Export(PropertyHint.Range, "0.5,20,0.1")] public float RopeLength { get => _ropeLength; set => SetSetting(ref _ropeLength, value); }
    /// <summary> Visual width of the rope mesh, which does not affect the simulation. </summary>
    [Export(PropertyHint.Range, "0.01,1,0.01")] public float RopeWidth { get => _ropeWidth; set => SetSetting(ref _ropeWidth, value); }
    /// <summary> Render detail distance forwarded to every rope; zero disables ribbon subdivision and decimation. </summary>
    [Export(PropertyHint.Range, "0,60,0.5")] public float SubdivisionLodDistance { get => _subdivisionLodDistance; set => SetSetting(ref _subdivisionLodDistance, value); }
    /// <summary> Applies the rope texture material to every rope instead of the default material. </summary>
    [Export] public bool UseRopeTexture { get => _useRopeTexture; set => SetSetting(ref _useRopeTexture, value); }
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
    /// <summary> Amount of boxes requested on the ground under the ropes, which is what the dynamic tracking pass has to find.
    /// Only one body fits per rope cell, so requests past <see cref="RopeCount"/> are skipped, as is a box whose rope-cell
    /// position would overlap one already placed in another cell; the build warns once with the counts and both reasons.
    /// A field hanging above the box tops rests clear of them, so an <see cref="AnchorHeight"/> past a couple of metres
    /// leaves the pass with nothing in reach. </summary>
    [Export(PropertyHint.Range, "0,40")] public int DynamicBodyCount { get => _dynamicBodyCount; set => SetSetting(ref _dynamicBodyCount, value); }
    [Export(PropertyHint.Range, "0.1,3,0.1")] public float DynamicBodySize { get => _dynamicBodySize; set => SetSetting(ref _dynamicBodySize, value); }

    public int BuiltRopeCount { get; private set; }

    /// <summary> Amount of times the field was rebuilt. </summary>
    public int Generation { get; private set; }
    /// <summary> Amount of times an exported setting actually changed, including changes coalesced into one pending rebuild;
    /// a manual <see cref="Regenerate"/> does not advance it. </summary>
    public int ConfigurationVersion { get; private set; }
    public bool IsRebuildPending { get; private set; }

    public void Regenerate()
    {
        IsRebuildPending = false;

        foreach (var node in _field.Where(node => !node.IsQueuedForDeletion()))
        {
            // Detached before it is freed, so the field never holds last build's ropes next to this build's own.
            RemoveChild(node);
            node.QueueFree();
        }

        _field.Clear();

        var (nodes, ropes) = RopeBenchmarkFieldBuilder.Build(this);

        _field.AddRange(nodes);
        BuiltRopeCount = ropes;
        Generation++;
    }

    public override void _Ready()
    {
        Regenerate();
    }

    #region Utility

    private void SetSetting<T>(ref T setting, T value)
    {
        if (EqualityComparer<T>.Default.Equals(setting, value))
        {
            return;
        }

        setting = value;
        ConfigurationVersion++;
        QueueRegenerate();
    }

    private void QueueRegenerate()
    {
        if (IsRebuildPending || !IsInsideTree())
        {
            return;
        }

        IsRebuildPending = true;
        Callable.From(RegenerateIfQueued).CallDeferred();
    }

    private void RegenerateIfQueued()
    {
        if (IsRebuildPending)
        {
            Regenerate();
        }
    }

    #endregion
}
