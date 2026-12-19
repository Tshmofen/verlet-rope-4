namespace VerletRope4.Profiling;

public enum RopePhase
{
    /// <summary> The whole rope step, which the in-step phases are measured inside. </summary>
    Total,

    /// <summary> Every constraint solve of the step, which wraps the four passes that follow. </summary>
    Constraints,

    Forces,

    Verlet,

    /// <summary> The solver that pulls every segment to its target length. </summary>
    Stiff,

    SelfCollision,

    /// <summary> The query that finds the dynamic bodies around the rope. </summary>
    DynamicTracking,

    /// <summary> The raycasts against the static and the tracked dynamic bodies. </summary>
    Collision,

    /// <summary> The mesh rebuild and its visibility update of a rope that draws inside the step. </summary>
    Draw,

    /// <summary> That rebuild for a rope drawing in the process frame, so it is timed outside a step. </summary>
    DrawOutsideStep
}
