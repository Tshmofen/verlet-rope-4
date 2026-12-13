using System;
using VerletRope4.Benchmark.Nodes;
using VerletRope4.Data;
using VerletRope4.Profiling;

namespace VerletRope4.Benchmark.Report;

/// <summary> What a report calls each phase, where it sits under the step, and when it is reported idle instead of measured. </summary>
public static class RopeBenchmarkPhaseInfo
{
    /// <summary> The passes the constraint solve wraps, which a report lists under `Constraints` from the costliest down. </summary>
    public static readonly RopePhase[] Constraints =
    [
        RopePhase.Collision,
        RopePhase.DynamicTracking,
        RopePhase.Stiff,
        RopePhase.SelfCollision
    ];

    public static readonly RopePhase[] All = Enum.GetValues<RopePhase>();

    public static string Describe(RopePhase phase)
    {
        return phase switch
        {
            RopePhase.Collision => "Collision",
            RopePhase.Constraints => "Constraints",
            RopePhase.Draw => "Mesh rebuild",
            RopePhase.DynamicTracking => "Tracking",
            RopePhase.Forces => "Forces",
            RopePhase.SelfCollision => "Self-collision",
            RopePhase.Stiff => "Stiffness",
            RopePhase.Verlet => "Verlet",
            _ => phase.ToString()
        };
    }

    public static bool IsIdle(RopePhase phase, RopeBenchmarkRig rig)
    {
        if (rig == null)
        {
            return false;
        }

        return phase switch
        {
            RopePhase.Collision => rig.CollisionBehavior == RopeCollisionBehavior.None,
            RopePhase.DynamicTracking => rig.CollisionBehavior == RopeCollisionBehavior.None
                                         || rig.CollisionType == RopeCollisionType.StaticOnly
                                         || rig.DynamicBodyCount == 0,
            RopePhase.SelfCollision => !rig.IsSelfColliding,
            _ => false
        };
    }
}
