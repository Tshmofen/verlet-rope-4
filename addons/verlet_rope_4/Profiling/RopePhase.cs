namespace VerletRope4.Profiling;

/// <summary> Part of a rope step the profiler attributes time to. </summary>
public enum RopePhase
{
    /// <summary> The whole step the phases below are measured in. </summary>
    Total,

    /// <summary> Every constraint solve of the step, which the four phases below add up to. </summary>
    Constraints,

    /// <summary> Gravity, wind and damping, accumulated into the particle accelerations. </summary>
    Forces,

    /// <summary> The pass that moves every particle by its velocity. </summary>
    Verlet,

    /// <summary> The solver that pulls every segment to its target length. </summary>
    Stiff,

    /// <summary> The pass that keeps a rope from folding into itself. </summary>
    SelfCollision,

    /// <summary> The query that finds the dynamic bodies around the rope. </summary>
    DynamicTracking,

    /// <summary> The raycasts against the static and the tracked dynamic bodies. </summary>
    Collision,

    /// <summary> The mesh rebuild and its visibility update, including a rebuild a `_Process` sync draws. </summary>
    Draw,

    /// <summary> Amount of phases, which is not a phase itself. </summary>
    Count
}
