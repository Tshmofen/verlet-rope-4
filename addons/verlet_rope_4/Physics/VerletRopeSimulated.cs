using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using VerletRope4.Data;
using VerletRope4.Physics.Joints;
using VerletRope4.Physics.Presets;
using VerletRope4.Profiling;
using VerletRope4.Utility;

namespace VerletRope4.Physics;

[Tool]
public partial class VerletRopeSimulated : BaseVerletRopePhysical, IVerletExported
{
    public static string ScriptPath => "res://addons/verlet_rope_4/Physics/VerletRopeSimulated.cs";
    public static string IconPath => "res://addons/verlet_rope_4/Icons/icon_rope.svg";
    public static string ExportedBase => nameof(Node3D);
    public static string ExportedType => nameof(VerletRopeSimulated);

    [Signal] public delegate void SimulationStepEventHandler(double delta);

    private const float StaticCollisionCheckLength = 0.005f;
    private const float DynamicCollisionCheckLength = 0.1f;
    private const int EngineDeltaSkipMs = 500;

    private int _forcedFrames;
    private double _simulationDelta;
    private List<Rid> _collisionExceptions = [];
    private int _simulationParticles = 10;

    /// <summary> The length a single segment of the rope is expected to have, which is what its constraints solve towards. </summary>
    private float _restSegmentLength;

    private RayCast3D _rayCast;
    private BoxShape3D _collisionShape;
    private PhysicsDirectSpaceState3D _spaceState;
    private PhysicsShapeQueryParameters3D _collisionShapeParameters;
    private readonly Dictionary<RigidBody3D, RopeDynamicCollisionData> _dynamicBodies = [];

#if TOOLS
    [ExportToolButton("Reset Rope")] public Callable ResetRopeButton => Callable.From(() => CreateRope());
    [ExportToolButton("Add Simulated Joint")] public Callable AddJointButton => Callable.From(CreateJointAction);
#endif

    public override bool IsRopeCreated => ParticleData is { Count: > 0 };

    /// <summary> Determines amount of separate particles used is simulations, total segments amount is <see cref="SimulationParticles"/> minus 1. Changing it while the rope exists re-lays the rope on the next frame. </summary>
    [ExportGroup("Simulation")]
    [Export] public override bool IsCreatedOnReady { get; set; } = true;
    [Export(PropertyHint.Range, "3,100")]
    public int SimulationParticles
    {
        get => _simulationParticles;
        set
        {
            _simulationParticles = Mathf.Clamp(value, 3, 100);
            if (IsSimulationSegmentsChanged())
            {
                QueueRopeStructureApply();
            }
        }
    }
    /// <summary> Determines target update rate for calculations (e.g. 30 updates per second) - but never exceeds physics tick rate. when value is set to 0 - the rope is updated every frame. </summary>
    [Export(PropertyHint.Range, "0,1000")] public int SimulationRate { get; set; } = 0;
    /// <summary> Akin to elasticity - it controls how much the verlet constraint corrects the rope to the expected positions. </summary>
    [Export(PropertyHint.Range, "0.2, 1.5")] public float Stiffness { get; set; } = 0.9f;
    /// <summary> Number of stiffing cycles per frame, higher values gives more accurate simulation for lengthy ropes with many simulation particles </summary>
    [Export] public int StiffnessIterations { get; set; } = 2;
    /// <summary> How much frames (at 1/60 delta rate) are precalculated on rope creation to make it begin at more natural state. </summary>
    [Export] public int PreprocessIterations { get; set; } = 3;
    /// <summary>
    /// Milliseconds the physics processing frame took after which the rope simulation will be skipped. Should be used to prevent jarrings on freezes or physics pauses (60 fps ~ 16 ms).
    /// If needed should be set at least 2-3 times higher than the expected physics rate. Usually something like 300-500 ms just to prevent unexpected behavior during freezes.
    /// When set to 0 the option is effectively disabled.
    /// </summary>
    [Export(PropertyHint.Range, "0,1000")] public int DeltaSkipMs { get; set; } = 300;
    /// <summary> Determines if simulation is disabled when the rope is not on the screen. If <see cref="VerletJointSimulated"/> is used to connect bodies, it might be better to disable this option to prevent de-syncs. </summary>
    [Export] public bool IsDisabledWhenInvisible { get; set; } = true;
    /// <inheritdoc cref="RopeSimulationBehavior"/>
    [Export] public RopeSimulationBehavior SimulationBehavior { get; set; } = RopeSimulationBehavior.Selected;

    [ExportGroup("Gravity")]
    [Export] public bool ApplyGravity { get; set; } = true;
    [Export] public Vector3 Gravity { get; set; } = Vector3.Down * 9.8f;
    [Export] public float GravityScale { get; set; } = 1.0f;

    /// <summary> Determines if wind force simulation is enabled, for it to work <see cref="WindNoise"/> must also be assigned. </summary>
    [ExportGroup("Wind")]
    [Export] public bool ApplyWind { get; set; } = false;
    /// <summary> Determines base force and direction of the wind. </summary>
    [Export] public Vector3 WindDirection { get; set; } = new(40.0f, 0.0f, 0.0f);
    [Export] public FastNoiseLite WindNoise { get; set; } = null;
    [Export(PropertyHint.Range, "-1.00,1.00")] public float WindNoiseMax { get; set; } = 1.0f;
    [Export(PropertyHint.Range, "-1.00,1.00")] public float WindNoiseMin { get; set; } = 0.05f;

    [ExportGroup("Damping")]
    [Export] public bool ApplyDamping { get; set; } = true;
    [Export(PropertyHint.Range, "0, 10000")] public float DampingFactor { get; set; } = 1f;

    /// <inheritdoc cref="Data.RopeCollisionType"/>>
    [ExportGroup("Collision")]
    [Export] public RopeCollisionType RopeCollisionType { get; set; } = RopeCollisionType.StaticOnly;
    /// <inheritdoc cref="Data.RopeCollisionBehavior"/>>
    [Export] public RopeCollisionBehavior RopeCollisionBehavior { get; set; } = RopeCollisionBehavior.None;
    [Export(PropertyHint.Range, "1,20")] public float SlideCollisionStretch { get; set; } = 1.05f;
    [Export(PropertyHint.Range, "1,20")] public float IgnoreCollisionStretch { get; set; } = 5f;
    [Export(PropertyHint.Range, "1,256")] public int MaxDynamicCollisions { get; set; } = 4;
    /// <summary> Determines the margin around the rope's <see cref="Aabb"/> to track incoming dynamic bodies. </summary>
    [Export(PropertyHint.Range, "0.1,100")] public float DynamicCollisionTrackingMargin { get; set; } = 1;
    [Export(PropertyHint.Layers3DPhysics)] public uint StaticCollisionMask { get; set; } = 1;
    [Export(PropertyHint.Layers3DPhysics)] public uint DynamicCollisionMask { get; set; } = 1;
    [Export] public bool RayCastHitFromInside { get; set; }
    [Export] public bool RayCastHitBackFaces { get; set; }

    [ExportGroup("Self Collision")]
    [Export] public bool IsSelfColliding { get; set; }
    [Export(PropertyHint.Range, "0.05,5.0")] public float SelfCollisionRadius { get; set; } = 0.12f;
    [Export(PropertyHint.Range, "0.01,1.0")] public float SelfCollisionSmoothing { get; set; } = 0.4f;

#if TOOLS
    [ExportGroup("Quick Presets")]
    [ExportToolButton("Preset - Base Wind")]
    public Callable PresetBaseWindButton => Callable.From(
        () => CommitEditorAction("Verlet Rope Simulated - Base Wind Preset", (undoRedo, actionId) => VerletRopeSimulatedPreset.SetBaseWindValues(this, undoRedo, actionId))
    );
    [ExportToolButton("Preset - Floating Rope")]
    public Callable PresetFloatingRopeButton => Callable.From(
        () => CommitEditorAction("Verlet Rope Simulated - Base Floating Preset", (undoRedo, actionId) => VerletRopeSimulatedPreset.SetFloatingValues(this, undoRedo, actionId))
    );
    [ExportToolButton("Preset - All Collisions")]
    public Callable PresetBaseAllCollisionsButton => Callable.From(
        () => CommitEditorAction("Verlet Rope Simulated - Base All Collisions Preset", (undoRedo, actionId) => VerletRopeSimulatedPreset.SetBaseAllCollisionsValues(this, undoRedo, actionId))
    );
#endif

    #region Util

    private bool IsPhysicsProcessSkip(double delta)
    {
        if (ParticleData == null || ParticleData.Count == 0)
        {
            return true;
        }

        // Delta check prevents jarring jumps on editor scene loads, freezes or longer frames.
        if (Engine.IsEditorHint() && delta > EngineDeltaSkipMs / 1000f)
        {
            return true;
        }

        if (DeltaSkipMs == 0)
        {
            return false;
        }

        return delta > DeltaSkipMs / 1000f;
    }

    /// <summary> Returns the total length of the rope along its current particle positions, which under load is longer than the target <see cref="BaseVerletRopePhysical.RopeLength"/>. </summary>
    public float GetCurrentRopeLength()
    {
        if (ParticleData == null || ParticleData.Count == 0)
        {
            return 0f;
        }

        var length = 0f;

        for (var i = 0; i < ParticleData.Count - 1; i++)
        {
            length += (ParticleData[i + 1].PositionCurrent - ParticleData[i].PositionCurrent).Length();
        }

        return length;
    }

    private bool CollideRayCast(Vector3 from, Vector3 direction, uint collisionMask, out Vector3 collision, out Vector3 normal)
    {
        collision = normal = Vector3.Zero;

        if (_rayCast == null || !_rayCast.IsInsideTree())
        {
            // Return for pre-ready calls from outer scripts on rope pre-initialization and tree exit
            return false;
        }

        _rayCast.CollisionMask = collisionMask;
        _rayCast.GlobalPosition = from;
        _rayCast.TargetPosition = direction;
        _rayCast.HitBackFaces = RayCastHitBackFaces;
        _rayCast.HitFromInside = RayCastHitFromInside;

        _rayCast.ClearExceptions();
        if (_collisionExceptions != null)
        {
            foreach (var rid in _collisionExceptions)
            {
                _rayCast.AddExceptionRid(rid);
            }
        }

        _rayCast.ForceRaycastUpdate();
        if (!_rayCast.IsColliding())
        {
            return false;
        }

        collision = _rayCast.GetCollisionPoint();
        normal = _rayCast.GetCollisionNormal();
        return true;
    }

    #endregion

    #region Internal Logic

    #region Constraints

    private void StiffRope()
    {
        using var phase = RopeProfiler.Measure(this, RopePhase.Stiff);
        for (var iteration = 0; iteration < StiffnessIterations; iteration++)
        {
            for (var i = 0; i < ParticleData.Count - 1; i++)
            {
                var segment = ParticleData[i + 1].PositionCurrent - ParticleData[i].PositionCurrent;
                var stretch = segment.Length() - _restSegmentLength;
                var direction = segment.Normalized();

                if (ParticleData[i].IsAttached)
                {
                    ParticleData[i + 1].PositionCurrent -= direction * stretch * Stiffness;
                }
                else if (ParticleData[i + 1].IsAttached)
                {
                    ParticleData[i].PositionCurrent += direction * stretch * Stiffness;
                }
                else
                {
                    ParticleData[i].PositionCurrent += direction * stretch * 0.5f * Stiffness;
                    ParticleData[i + 1].PositionCurrent -= direction * stretch * 0.5f * Stiffness;
                }
            }
        }
    }

    private void TrackDynamicCollisions(float delta)
    {
        if (_collisionShape == null || !RopeMesh.IsInsideTree())
        {
            // Ignore collisions pre-initialization or on remove
            return;
        }

        if (RopeCollisionType is not RopeCollisionType.All and not RopeCollisionType.DynamicOnly)
        {
            _dynamicBodies.Clear();
            return;
        }

        var visuals = RopeMesh.GetAabb();
        if (visuals.Size == Vector3.Zero)
        {
            _dynamicBodies.Clear();
            return;
        }

        using var phase = RopeProfiler.Measure(this, RopePhase.DynamicTracking);
        _collisionShape.Size = visuals.Size + Vector3.One * DynamicCollisionTrackingMargin;
        _collisionShapeParameters.Transform = new Transform3D(_collisionShapeParameters.Transform.Basis, RopeMesh.GlobalPosition + visuals.GetCenter());
        _collisionShapeParameters.CollisionMask = DynamicCollisionMask;

        var trackingStamp = Time.GetTicksMsec();
        foreach (var result in _spaceState.IntersectShape(_collisionShapeParameters, MaxDynamicCollisions))
        {
            if (result["collider"].As<Node3D>() is not RigidBody3D body)
            {
                continue;
            }

            var previousPosition = !_dynamicBodies.TryGetValue(body, out var data)
                ? body.GlobalPosition - body.LinearVelocity * delta
                : data.PreviousPosition;

            _dynamicBodies[body] = new RopeDynamicCollisionData
            {
                Movement = body.GlobalPosition - previousPosition,
                PreviousPosition = body.GlobalPosition,
                TrackingStamp = trackingStamp,
                Body = body
            };
        }

        foreach (var removeData in _dynamicBodies.Values.Where(data => data.TrackingStamp != trackingStamp).ToList())
        {
            _dynamicBodies.Remove(removeData.Body);
        }
    }

    private static Vector3 GetCollisionUpdatedPosition(Vector3 fromPosition, Vector3 move, Vector3 collisionPosition, Vector3 collisionNormal, float checkLength, bool isSliding)
    {
        var collisionDirection = (collisionPosition - fromPosition).Normalized();
        var newPosition = collisionPosition - collisionDirection * checkLength;
        return isSliding
            ? newPosition + move.Slide(collisionNormal)
            : newPosition;
    }

    private bool TryCollideMovementStatic(Vector3 previous, Vector3 move, bool isSliding, out Vector3 newPosition, out Vector3 collisionNormal)
    {
        newPosition = previous;
        collisionNormal = Vector3.Zero;

        if (move == Vector3.Zero)
        {
            return false;
        }

        var checkDirection = move + (move.Normalized() * StaticCollisionCheckLength);
        if (!CollideRayCast(previous, checkDirection, StaticCollisionMask, out var collision, out var normal))
        {
            return false;
        }

        collisionNormal = normal;
        newPosition = GetCollisionUpdatedPosition(previous, move, collision, normal, StaticCollisionCheckLength, isSliding);
        return true;
    }

    private bool TryCollideMovementDynamic(Vector3 previous, Vector3 move, RopeDynamicCollisionData bodyData, bool isSliding, out Vector3 newPosition, out Vector3 collisionNormal)
    {
        collisionNormal = Vector3.Zero;
        Vector3 adjustedPrevious;
        Vector3 checkDirection;
        float checkLength;

        if (bodyData.Movement != Vector3.Zero)
        {
            // Adjusting ray to be sent relative to interpolated body movement
            checkLength = DynamicCollisionCheckLength;
            adjustedPrevious = previous + bodyData.Movement;
            checkDirection = -bodyData.Movement.Normalized() * checkLength;
        }
        else if (move != Vector3.Zero)
        {
            adjustedPrevious = previous;
            checkLength = DynamicCollisionCheckLength;
            checkDirection = move + (move.Normalized() * checkLength);
        }
        else
        {
            newPosition = previous;
            return false;
        }

        if (!CollideRayCast(adjustedPrevious, checkDirection, DynamicCollisionMask, out var collision, out var normal))
        {
            newPosition = previous;
            return false;
        }

        collisionNormal = normal;
        newPosition = GetCollisionUpdatedPosition(adjustedPrevious, move, collision, normal, checkLength, isSliding);
        return true;
    }

    private void CollideRope()
    {
        using var phase = RopeProfiler.Measure(this, RopePhase.Collision);
        var segmentCollisionSlideLength = _restSegmentLength * SlideCollisionStretch;
        var segmentCollisionIgnoreLength = _restSegmentLength * IgnoreCollisionStretch;

        for (var i = 0; i < ParticleData.Count; i++)
        {
            ref var currentPoint = ref ParticleData[i];
            if (currentPoint.IsAttached)
            {
                continue;
            }

            var currentSegmentLength = 0f;
            if (i > 0)
            {
                ref var previousPoint = ref ParticleData[i - 1];
                currentSegmentLength = (previousPoint.PositionCurrent - currentPoint.PositionCurrent).Length();
            }

            if (currentSegmentLength > segmentCollisionIgnoreLength)
            {
                // We still need to ignore collision targets when it's too stretched
                continue;
            }

            var particleMove = currentPoint.PositionCurrent - currentPoint.PositionPrevious;
            var isSliding = currentSegmentLength > segmentCollisionSlideLength;

            if (RopeCollisionType is RopeCollisionType.All or RopeCollisionType.StaticOnly)
            {
                if (TryCollideMovementStatic(currentPoint.PositionPrevious, particleMove, isSliding, out var updatedPosition, out var collisionNormal))
                {
                    currentPoint.PositionCurrent = updatedPosition;
                    currentPoint.ContactNormal = collisionNormal;
                    continue;
                }
            }

            if (RopeCollisionType is RopeCollisionType.All or RopeCollisionType.DynamicOnly)
            {
                foreach (var bodyData in _dynamicBodies.Values)
                {
                    if (TryCollideMovementDynamic(currentPoint.PositionPrevious, particleMove, bodyData, isSliding, out var updatedPosition, out var collisionNormal))
                    {
                        currentPoint.PositionCurrent = updatedPosition;
                        currentPoint.ContactNormal = collisionNormal;
                        break;
                    }
                }
            }
        }
    }

    private void SelfCollideRope()
    {
        using var phase = RopeProfiler.Measure(this, RopePhase.SelfCollision);
        var collisionRadiusSquared = SelfCollisionRadius * SelfCollisionRadius;
        for (var i = 0; i < ParticleData.Count; i++)
        {
            ref var p1 = ref ParticleData[i];
            if (p1.IsAttached)
            {
                continue;
            }

            for (var j = i + 2; j < ParticleData.Count; j++)
            {
                ref var p2 = ref ParticleData[j];

                var delta = p2.PositionCurrent - p1.PositionCurrent;
                var distanceSquared = delta.LengthSquared();
                if (distanceSquared >= collisionRadiusSquared)
                {
                    continue;
                }

                var distance = Mathf.Sqrt(distanceSquared);
                var direction = delta / distance;
                var overlap = SelfCollisionRadius - distance;
                var correction = overlap * SelfCollisionSmoothing;

                if (p2.IsAttached)
                {
                    p1.PositionCurrent -= direction * correction;
                }
                else
                {
                    var offset = direction * (correction * 0.5f);
                    p1.PositionCurrent -= offset;
                    p2.PositionCurrent += offset;
                }
            }
        }
    }

    #endregion

    private void VerletProcess(float delta)
    {
        using var phase = RopeProfiler.Measure(this, RopePhase.Verlet);
        for (var i = 0; i < ParticleData.Count; i++)
        {
            ref var p = ref ParticleData[i];

            if (p.IsAttached)
            {
                continue;
            }

            var positionCurrentCopy = p.PositionCurrent;
            p.PositionCurrent = (2f * p.PositionCurrent) - p.PositionPrevious + (delta * delta * p.Acceleration);
            p.PositionPrevious = positionCurrentCopy;
        }
    }

    private void ApplyForces()
    {
        using var phase = RopeProfiler.Measure(this, RopePhase.Forces);
        var currentTimeChange = Vector3.One * Time.GetTicksMsec() / 1000f;
        for (var i = 0; i < ParticleData.Count; i++)
        {
            ref var particle = ref ParticleData[i];
            var totalAcceleration = Vector3.Zero;

            if (ApplyGravity)
            {
                totalAcceleration += Gravity * GravityScale;
            }

            if (ApplyWind && WindNoise != null)
            {
                var timedPosition = particle.PositionCurrent + currentTimeChange;
                var windForce = WindNoise.GetNoise3D(timedPosition.X, timedPosition.Y, timedPosition.Z);
                totalAcceleration += WindDirection * Mathf.Clamp(windForce, WindNoiseMin, WindNoiseMax);
            }

            if (ApplyDamping)
            {
                var velocity = ParticleData[i].PositionCurrent - ParticleData[i].PositionPrevious;
                totalAcceleration -= DampingFactor * velocity;
            }

            particle.Acceleration = totalAcceleration;
        }
    }

    private void ApplyConstraints(float delta)
    {
        for (var i = 0; i < ParticleData.Count; i++)
        {
            ParticleData[i].ContactNormal = Vector3.Zero;
        }

        using var phase = RopeProfiler.Measure(this, RopePhase.Constraints);
        StiffRope();

        if (IsSelfColliding)
        {
            SelfCollideRope();
        }

        if (RopeCollisionBehavior == RopeCollisionBehavior.None)
        {
            return;
        }

        if (DynamicCollisionMask == 0 && StaticCollisionMask == 0)
        {
            return;
        }

        if (RopeCollisionType == RopeCollisionType.StaticOnly && StaticCollisionMask == 0)
        {
            return;
        }

        if (RopeCollisionType == RopeCollisionType.DynamicOnly && DynamicCollisionMask == 0)
        {
            return;
        }

        TrackDynamicCollisions(delta);
        CollideRope();
    }

    private bool IsRopeSimulated()
    {
        if (_forcedFrames > 0)
        {
            _forcedFrames--;
            return true;
        }

        return SimulationBehavior switch
        {
            RopeSimulationBehavior.None => false,
            RopeSimulationBehavior.Game => !Engine.IsEditorHint(),
            RopeSimulationBehavior.Editor => true,
            RopeSimulationBehavior.Selected => !Engine.IsEditorHint() || this.IsEditorSelected(),
            _ => false
        };
    }

    #endregion

#if TOOLS
    #region Editor

    private void CreateJointAction()
    {
        CommitEditorAction("Verlet Rope - Create Simulated Joint", (undoRedo, actionId) =>
        {
            undoRedo.AddDoMethod(this, MethodName.CreateJoint, actionId, true);
            undoRedo.AddUndoMethod(this, MethodName.CreateJoint, actionId, false);
        });
    }

    #endregion
#endif

    public override void _Ready()
    {
        _rayCast = RopeMesh.FindOrCreateChild<RayCast3D>();
        _rayCast.Enabled = false;

        _spaceState = GetWorld3D().DirectSpaceState;
        _collisionShape = new BoxShape3D();
        _collisionShapeParameters = new PhysicsShapeQueryParameters3D
        {
            ShapeRid = _collisionShape.GetRid(),
            Margin = 0.1f
        };

        base._Ready();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (IsPhysicsProcessSkip(delta))
        {
            return;
        }

        if (IsDisabledWhenInvisible && !RopeMesh.IsRopeVisible)
        {
            return;
        }

        if (!IsRopeSimulated())
        {
            return;
        }

        _simulationDelta += delta;

        if (SimulationRate != 0)
        {
            var simulationStep = 1f / SimulationRate;
            if (_simulationDelta < simulationStep)
            {
                return;
            }
        }

        using (RopeProfiler.Measure(this, RopePhase.Total))
        {
            ref var start = ref ParticleData![0];
            start.PositionCurrent = StartNode.GetSafeGlobalPosition() ?? GlobalPosition;

            ref var end = ref ParticleData![ParticleData.Count - 1];
            if (end.IsAttached)
            {
                end.PositionCurrent = EndNode.GetSafeGlobalPosition() ?? end.PositionCurrent;
            }

            var simulationDeltaF = (float)_simulationDelta;
            ApplyForces();
            VerletProcess(simulationDeltaF);
            ApplyConstraints(simulationDeltaF);
            TryDrawRope();

            EmitSignalSimulationStep(_simulationDelta);
            _simulationDelta = 0;
        }

#if TOOLS
        UpdateEditorCollision(ParticleData);
        UpdateGizmos();
#endif
    }

    /// <inheritdoc cref="BaseVerletRopePhysical.CreateJoint"/>
    public override void CreateJoint(int actionId = 0, bool toCreate = true)
    {
        var metaName = GetActionMeta("create_simulated_joint");

        if (!toCreate)
        {
            this.RemoveChildByMeta(metaName, actionId);
            return;
        }

        var joint = this.CreateChild<VerletJointSimulated>("JointSimulated");
        joint.SetMeta(metaName, actionId);
    }

    /// <inheritdoc cref="BaseVerletRopePhysical.CreateRope"/>
    public override void CreateRope(bool forceReset = true)
    {
        base.CreateRope(forceReset);

        if (IsRopeStructureOutdated(forceReset))
        {
            ApplyRopeStructure();
        }
    }

    /// <summary>
    /// Recomputes the bodies the rope ignores in collisions, without re-laying it - what a joint applies when only its
    /// collision flags change. The list is re-read on every raycast, so replacing it is all it takes.
    /// </summary>
    public void RefreshCollisionExceptions()
    {
        if (ConnectedJoint is VerletJointSimulated simulatedJoint)
        {
            _collisionExceptions = new List<Rid>(simulatedJoint.GetPhysicsExceptionRids());
        }
        else
        {
            _collisionExceptions = null;
        }
    }

    /// <inheritdoc cref="BaseVerletRopePhysical.DestroyRope"/>
    public override void DestroyRope()
    {
        base.DestroyRope();
        ParticleData = null;
    }

    /// <summary> Re-lays every particle between the attachment points, which is the only way to change the amount of particles the rope is simulated with. </summary>
    protected override void ApplyRopeStructure()
    {
        var acceleration = Gravity * GravityScale;
        var startLocation = StartNode.GetSafeGlobalPosition() ?? GlobalPosition;
        var endLocation = EndNode.GetSafeGlobalPosition() ?? startLocation;
        _restSegmentLength = GetTargetRestSegmentLength();
        ParticleData = RopeParticleData.GenerateParticleData(startLocation, endLocation, acceleration, SimulationParticles, _restSegmentLength);

        if (ConnectedJoint != null && ConnectedJoint is not VerletJointSimulated)
        {
            throw new ApplicationException($"`{nameof(VerletRopeSimulated)}` only accepts joints of `{nameof(VerletJointSimulated)} type.");
        }

        RefreshCollisionExceptions();

        ref var start = ref ParticleData[0];
        ref var end = ref ParticleData[^1];

        start.IsAttached = true;
        end.IsAttached = EndNode != null;
        end.PositionPrevious = endLocation;
        end.PositionCurrent = endLocation;

        for (var i = 0; i < PreprocessIterations; i++)
        {
            VerletProcess(1 / 60f);
            ApplyConstraints(1 / 60f);
        }

        _forcedFrames = PreprocessIterations;
        OnStructureApplied();
    }

    /// <summary> A simulated rope only has to solve towards the new length, so the constraint pull itself reels the rope in or pays it out without any particle being moved. </summary>
    protected override void ApplyRopeLength()
    {
        var targetRestSegmentLength = GetTargetRestSegmentLength();
        if (Mathf.IsEqualApprox(targetRestSegmentLength, _restSegmentLength))
        {
            return;
        }

        _restSegmentLength = targetRestSegmentLength;
    }

    /// <inheritdoc cref="BaseVerletRopePhysical.GetSimulationSegments"/>
    protected override int GetSimulationSegments()
    {
        return SimulationParticles - 1;
    }
}
