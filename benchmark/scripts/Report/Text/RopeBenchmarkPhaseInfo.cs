using System;
using System.Collections.Generic;
using VerletRope4.Benchmark.Nodes;
using VerletRope4.Data;
using VerletRope4.Profiling;

namespace VerletRope4.Benchmark.Report.Text;

/// <summary> Display names, hierarchy and serialized names for measured phases. </summary>
public static class RopeBenchmarkPhaseInfo
{
    private static readonly RopePhase[] ConstraintPhases =
    [
        RopePhase.Collision,
        RopePhase.DynamicTracking,
        RopePhase.Stiff,
        RopePhase.SelfCollision
    ];

    private static readonly RopePhase[] PhaseValues = Enum.GetValues<RopePhase>();

    public static IReadOnlyList<RopePhase> Constraints { get; } = Array.AsReadOnly(ConstraintPhases);
    public static IReadOnlyList<RopePhase> All { get; } = Array.AsReadOnly(PhaseValues);

    /// <summary> Group <paramref name="phase"/> belongs to, or an empty name when it is top-level. </summary>
    public static string ParentName(RopePhase phase)
    {
        return Array.IndexOf(ConstraintPhases, phase) >= 0 ? WireName(RopePhase.Constraints) : string.Empty;
    }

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

    /// <summary> Schema 2 wire name of <paramref name="phase"/>. </summary>
    public static string WireName(RopePhase phase)
    {
        return phase switch
        {
            RopePhase.Total => "Total",
            RopePhase.Constraints => "Constraints",
            RopePhase.Forces => "Forces",
            RopePhase.Verlet => "Verlet",
            RopePhase.Stiff => "Stiff",
            RopePhase.SelfCollision => "SelfCollision",
            RopePhase.DynamicTracking => "DynamicTracking",
            RopePhase.Collision => "Collision",
            RopePhase.Draw => "Draw",
            RopePhase.DrawOutsideStep => "DrawOutsideStep",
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
