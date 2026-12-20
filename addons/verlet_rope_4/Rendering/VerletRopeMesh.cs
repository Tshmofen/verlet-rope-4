using Godot;
using System.Collections.Generic;
using VerletRope4.Data;
using VerletRope4.Rendering.Tools;
using VerletRope4.Utility;

namespace VerletRope4.Rendering;

[Tool]
public partial class VerletRopeMesh : MeshInstance3D, IVerletExported
{
    public static string ScriptPath => "res://addons/verlet_rope_4/Rendering/VerletRopeMesh.cs";
    public static string IconPath => "res://addons/verlet_rope_4/Icons/icon_rope_mesh.svg";
    public static string ExportedBase => nameof(MeshInstance3D);
    public static string ExportedType => nameof(VerletRopeMesh);

    private const string DefaultMaterialPath = "res://addons/verlet_rope_4/Materials/rope_default.material";
    private const string CreationStampMeta = "verlet_rope_internal_stamp";
    private const float MinimumContactNormalLengthSquared = 0.0001f;

    private static readonly RopeMeshDebugTool MeshDebugTool = new();
    private static readonly Dictionary<RopeMeshType, IRopeMeshTool> MeshTools = new()
    {
        { RopeMeshType.Ribbon, new RopeMeshRibbonTool() },
        { RopeMeshType.Tube, new RopeMeshTubeTool() }
    };

    private bool _useVisibleOnScreenNotifier = true;
    private VisibleOnScreenNotifier3D _visibleNotifier;
    private double _simulationDelta;
    private readonly MeshRenderContext _renderContext = new();

    private SurfaceTool _surfaceTool;
    private ArrayMesh _arrayMesh;
    private Godot.Collections.Array _surfaceArrays;

    #region Exported Properties

    /// <inheritdoc cref="RopeMeshType"/>
    [ExportGroup("Visuals")]
    [Export] public RopeMeshType MeshType { get; set; } = RopeMeshType.Ribbon;
    /// <summary> Determines total target length of the rope, it is just a base value and actual length might be different depending on physics and configured behavior. </summary>
    [Export] public float RopeLength { get; set; } = 3.0f;
    /// <summary> Determines visual width of the rope, does not affect rope behavior. </summary>
    [Export] public float RopeWidth { get; set; } = 0.07f;
    /// <summary>
    /// The amount of rope smoothing, bigger values make rope more gentle, but also less responsive.
    /// For ribbons, it also smooths collision contact strength and support normal changes.
    /// When set to 0, the smoothing is completely disabled and might lead to jitter.
    /// </summary>
    [Export(PropertyHint.Range, "0,0.99,0.01")] public float RopeSmoothing { get; set; } = 0.7f;
    /// <summary> Determines whether start of the rope should be smoothed. Might be disabled when it should be attached to a moving point very rigidly. </summary>
    [Export] public bool IsSmoothRopeStart { get; set; } = true;
    /// <summary> Determines whether end of the rope should be smoothed. Might be disabled when it should be attached to a moving point very rigidly. </summary>
    [Export] public bool IsSmoothRopeEnd { get; set; } = true;
    /// <summary> Detail distance for rendering. Tubes stop subdividing beyond it; ribbons draw every second particle beyond it and every fourth beyond twice it. For ribbons, zero or negative disables these reductions. </summary>
    [Export] public float SubdivisionLodDistance { get; set; } = 15.0f;
    /// <summary> Creates a child <see cref="VisibleOnScreenNotifier3D"/> when enabled. Is only triggered on <see cref="_Ready"/> calls. </summary>
    [Export]
    public bool UseVisibleOnScreenNotifier
    {
        get => _useVisibleOnScreenNotifier;
        set
        {
            _useVisibleOnScreenNotifier = value;
            UpdateConfigurationWarnings();
        }
    }
    /// <summary> Draws orientation axis from every actual particle position when enabled. </summary>
    [Export] public bool UseDebugParticles { get; set; } = false;
    /// <summary> Determines amount of segments of each cylinder when <see cref="RopeMeshType.Tube"/> is used, does not affect rope behavior. </summary>
    [Export(PropertyHint.Range, "3,32")] public int TubeSegments { get; set; } = 6;

    /// <summary> If <see cref="VisibleOnScreenNotifier3D"/> is being used, returns if rope is actually visible - otherwise always returns <b>true</b>. </summary>
    public bool IsRopeVisible => _visibleNotifier?.IsOnScreen() ?? true;

    #endregion

    #region Util

    private float GetAverageSegmentLength(int particleCount)
    {
        return RopeLength / (particleCount - 1);
    }

    private void ResetRopeRotation()
    {
        // NOTE: rope doesn't draw from origin to attach_end_to correctly if rotated
        // calling to_local() in the drawing code is too slow
        if (GlobalBasis == Basis.Identity)
        {
            return;
        }

        GlobalTransform = new Transform3D(Basis.Identity, GlobalPosition);
    }

    private MeshRenderContext GetMeshRenderContext(RopeParticleData particles)
    {
        _renderContext.Particles = particles;
        _renderContext.RopeWidth = RopeWidth;
        _renderContext.RopeSmoothing = RopeSmoothing;
        _renderContext.ArrayMesh = _arrayMesh;
        _renderContext.SurfaceTool = _surfaceTool;
        _renderContext.TubeSegments = TubeSegments;
        _renderContext.GlobalPosition = GlobalPosition;
        _renderContext.CurrentCamera = GetCurrentCamera();
        _renderContext.SubdivisionLodDistance = SubdivisionLodDistance;
        _renderContext.AverageSegmentLength = GetAverageSegmentLength(particles.Count);
        _renderContext.SurfaceArrays = GetSurfaceArrays();
        return _renderContext;
    }

    private Godot.Collections.Array GetSurfaceArrays()
    {
        if (_surfaceArrays == null)
        {
            _surfaceArrays = new Godot.Collections.Array();
            _surfaceArrays.Resize((int)Mesh.ArrayType.Max);
        }

        return _surfaceArrays;
    }

    private Camera3D GetCurrentCamera()
    {
#if TOOLS
        return Engine.IsEditorHint()
            ? EditorInterface.Singleton.GetEditorViewport3D().GetCamera3D()
            : GetViewport().GetCamera3D();
#else
        return GetViewport().GetCamera3D();
#endif
    }

    private static void CalculateRopeCameraOrientation(MeshRenderContext context, bool includeDebugFrame)
    {
        var particles = context.Particles;
        var cameraPosition = includeDebugFrame ? context.CurrentCamera?.GlobalPosition ?? Vector3.Zero : Vector3.Zero;

        ref var start = ref particles[0];
        start.Tangent = (particles[1].PositionRender - start.PositionRender).Normalized();
        if (includeDebugFrame)
        {
            start.Normal = (start.PositionRender - cameraPosition).Normalized();
            start.Binormal = start.Normal.Cross(start.Tangent).Normalized();
        }

        ref var end = ref particles[particles.Count - 1];
        end.Tangent = (end.PositionRender - particles[particles.Count - 2].PositionRender).Normalized();
        if (includeDebugFrame)
        {
            end.Normal = (end.PositionRender - cameraPosition).Normalized();
            end.Binormal = end.Normal.Cross(end.Tangent).Normalized();
        }

        for (var i = 1; i < particles.Count - 1; i++)
        {
            ref var particle = ref particles[i];
            particle.Tangent = (particles[i + 1].PositionRender - particles[i - 1].PositionRender).Normalized();
            if (includeDebugFrame)
            {
                particle.Normal = (particles[i].PositionRender - cameraPosition).Normalized();
                particle.Binormal = particles[i].Normal.Cross(particles[i].Tangent).Normalized();
            }
        }
    }

    private void CalculateRopeParticlesRenderPositions(MeshRenderContext context)
    {
        var particles = context.Particles;
        var smoothFactor = 1.0f - RopeSmoothing;

        for (var i = 0; i < particles.Count; i++)
        {
            ref var particle = ref particles[i];

            if (RopeSmoothing == 0 || (i == 0 && !IsSmoothRopeStart) || (i == particles.Count - 1 && !IsSmoothRopeEnd))
            {
                particle.PositionRender = particle.PositionCurrent;
                continue;
            }

            particle.PositionRender = MathUtility.Lerp(particle.PositionRender, particle.PositionCurrent, smoothFactor);
        }
    }

    private static void CalculateRopeContactSmoothing(MeshRenderContext context)
    {
        var particles = context.Particles;
        var smoothFactor = context.ContactSmoothingFactor;

        for (var i = 0; i < particles.Count; i++)
        {
            ref var particle = ref particles[i];
            var isContacting = particle.ContactNormal.LengthSquared() > MinimumContactNormalLengthSquared;

            if (isContacting)
            {
                var contactNormal = particle.ContactNormal.Normalized();
                if (particle.ContactNormalRender.LengthSquared() > MinimumContactNormalLengthSquared)
                {
                    if (contactNormal.Dot(particle.ContactNormalRender) < 0.0f)
                    {
                        contactNormal = -contactNormal;
                    }

                    particle.ContactNormalRender = particle.ContactNormalRender.Lerp(contactNormal, smoothFactor).Normalized();
                }
                else
                {
                    particle.ContactNormalRender = contactNormal;
                }
            }

            particle.ContactWeightRender = Mathf.Lerp(particle.ContactWeightRender, isContacting ? 1.0f : 0.0f, smoothFactor);
        }
    }

    #endregion

    public void DrawRopeParticles(RopeParticleData particles)
    {
        if (!IsRopeVisible || !IsInsideTree() || particles == null || particles.Count < 2)
        {
            return;
        }

        var renderContext = GetMeshRenderContext(particles);
        CalculateRopeParticlesRenderPositions(renderContext);
        CalculateRopeContactSmoothing(renderContext);
        CalculateRopeCameraOrientation(renderContext, UseDebugParticles);
        ResetRopeRotation();

        _arrayMesh.ClearSurfaces();
        MeshTools[MeshType].DrawParticles(renderContext);

        if (UseDebugParticles)
        {
            MeshDebugTool.DrawParticles(renderContext);
        }
    }

    public void UpdateRopeVisibility(RopeParticleData particles)
    {
        if (_visibleNotifier == null || particles == null || particles.Count == 0)
        {
            return;
        }

        var minPosition = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        var maxPosition = new Vector3(float.MinValue, float.MinValue, float.MinValue);

        for (var i = 0; i < particles.Count; i++)
        {
            ref var particle = ref particles[i];
            minPosition = minPosition.Min(particle.PositionRender);
            maxPosition = maxPosition.Max(particle.PositionRender);
        }

        _visibleNotifier.Aabb = new Aabb(_visibleNotifier.ToLocal(minPosition), _visibleNotifier.ToLocal(maxPosition - minPosition)).Abs();
    }

    public override string[] _GetConfigurationWarnings()
    {
        return !UseVisibleOnScreenNotifier
            ? [$"Consider checking '{nameof(UseVisibleOnScreenNotifier)}' to disable rope visuals when it's not on screen for increased performance."]
            : [];
    }

    public override void _ExitTree()
    {
        _surfaceArrays?.Dispose();
        _surfaceArrays = null;
    }

    public override void _Ready()
    {
        _surfaceTool = new SurfaceTool();
        _arrayMesh = Mesh as ArrayMesh;

        if (_arrayMesh == null || _arrayMesh.GetMeta(CreationStampMeta, 0ul).AsUInt64() != GetInstanceId())
        {
            Mesh = _arrayMesh = new ArrayMesh();
            _arrayMesh.ResourceLocalToScene = true;
            _arrayMesh.SetMeta(CreationStampMeta, GetInstanceId());
        }

        if (UseVisibleOnScreenNotifier && !Engine.IsEditorHint())
        {
            AddChild(_visibleNotifier = new VisibleOnScreenNotifier3D());
        }

        MaterialOverride ??= GD.Load<StandardMaterial3D>(DefaultMaterialPath);
        Callable.From(() => this.PrintHeadlessWarnings(_GetConfigurationWarnings())).CallDeferred();
    }
}
