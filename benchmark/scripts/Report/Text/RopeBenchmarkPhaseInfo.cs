using System;
using System.Collections.Generic;
using VerletRope4.Benchmark.Nodes;
using VerletRope4.Data;
using VerletRope4.Profiling;

namespace VerletRope4.Benchmark.Report.Text;

/// <summary> What a report calls each phase, where it sits under the step, and when it is reported idle instead of measured. </summary>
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

    /// <summary> The grouping a report lists <paramref name="phase"/> under, or an empty name when the phase is its own row. </summary>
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

    /// <summary> The name <paramref name="phase"/> is keyed by in the JSON report, which is its schema `2` wire name.</summary>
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
