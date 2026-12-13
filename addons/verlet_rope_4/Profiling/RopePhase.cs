namespace VerletRope4.Profiling;

/// <summary> Part of a rope step the profiler attributes time to, which reports a value for every member of it. </summary>
public enum RopePhase
{
    /// <summary> The whole rope step, which every other phase is measured inside. </summary>
    Total = 0,

    /// <summary> Every constraint solve of the step, which wraps the four passes below and the surrounding checks. </summary>
    Constraints = 1,

    /// <summary> Gravity, wind and damping, accumulated into the particle accelerations. </summary>
    Forces = 2,

    /// <summary> The pass that moves every particle by its velocity. </summary>
    Verlet = 3,

    /// <summary> The solver that pulls every segment to its target length. </summary>
    Stiff = 4,

    /// <summary> The pass that keeps a rope from folding into itself. </summary>
    SelfCollision = 5,

    /// <summary> The query that finds the dynamic bodies around the rope. </summary>
    DynamicTracking = 6,

    /// <summary> The raycasts against the static and the tracked dynamic bodies. </summary>
    Collision = 7,

    /// <summary> The mesh rebuild and its visibility update, measured only where the step itself draws. </summary>
    Draw = 8,

    /// <summary> The mesh rebuild and its visibility update of a rope that draws in the process frame instead of the physics tick. </summary>
    DrawOutsideStep = 9
}
