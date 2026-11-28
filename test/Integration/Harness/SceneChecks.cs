using Godot;
using System.Collections.Generic;
using VerletRope4.Physics;

namespace VerletRope4.Tests.Integration.Harness;

/// <summary>
/// Collects the goals of one scenario run instead of throwing on the first miss, so a failing scene reports everything
/// that went wrong in it and the run still finishes with a single exit code.
/// </summary>
public sealed class SceneChecks
{
    /// <summary>
    /// Largest ratio between a segment and the rest length it was built for before the rope counts as torn. A rope
    /// settles near its rest length, so a segment several times too long is not a stretched rope but a constraint solve
    /// that stopped pulling.
    /// </summary>
    private const float IntegrityLimit = 5.0f;

    private readonly List<string> _failures = [];
    private int _goalCount;

    public int FailureCount => _failures.Count;

    /// <summary> Amount of goals the run evaluated, met or not, so a body that recorded none at all cannot pass. </summary>
    public int GoalCount => _goalCount;

    public IReadOnlyList<string> Failures => _failures;

    public void Check(bool condition, string description)
    {
        _goalCount++;

        if (!condition)
        {
            _failures.Add(description);
        }
    }

    public void CheckRange(float value, float min, float max, string description)
    {
        Check(value >= min && value <= max, $"{description} (got {value:F2}, expected {min:F2}..{max:F2})");
    }

    public void CheckAtMost(float value, float max, string description)
    {
        Check(value <= max, $"{description} (got {value:F2}, expected at most {max:F2})");
    }

    /// <summary> Every axis of every particle has to stay a real number - an exploded constraint shows up as a NaN first. </summary>
    public void CheckParticlesAreFinite(BaseVerletRopePhysical rope, string description)
    {
        if (rope.GetParticleCount() == 0)
        {
            Check(false, $"{description} (the rope has no particles)");
            return;
        }

        for (var i = 0; i < rope.GetParticleCount(); i++)
        {
            var position = rope.GetParticlePosition(i);

            if (!position.IsFinite())
            {
                Check(false, $"{description} (particle {i} is {position})");
                return;
            }
        }

        Check(true, description);
    }

    /// <summary>
    /// Records whether a rope that stays in one piece keeps every segment within a few rest lengths of its neighbours. The
    /// rest length is taken from the rope as it is configured now, so this belongs after the rope has settled at the length
    /// its scene keeps it at.
    /// </summary>
    public void CheckRopeIntegrity(BaseVerletRopePhysical rope, string description)
    {
        var particleCount = rope.GetParticleCount();

        if (particleCount < 2)
        {
            Check(false, $"{description} (the rope has {particleCount} particle(s))");
            return;
        }

        var segmentCount = particleCount - 1;
        var limit = IntegrityLimit * (rope.RopeLength / segmentCount);
        var longestSegment = 0.0f;

        for (var i = 0; i < segmentCount; i++)
        {
            longestSegment = Mathf.Max(longestSegment, rope.GetParticlePosition(i).DistanceTo(rope.GetParticlePosition(i + 1)));
        }

        Check(longestSegment <= limit, $"{description} (longest segment {longestSegment:F2}, limit {limit:F2})");
    }
}
