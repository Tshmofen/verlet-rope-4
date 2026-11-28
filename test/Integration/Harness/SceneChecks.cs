using Godot;
using System.Collections.Generic;
using VerletRope4.Physics;

namespace VerletRope4.Tests.Integration.Harness;

/// <summary>
/// Collects the goals of one scenario run instead of throwing on the first miss, so a failing scene reports everything that went wrong.
/// </summary>
public sealed class SceneChecks
{
    /// <summary> Largest ratio between a segment and the rest length it was built for before the rope counts as torn. </summary>
    private const float IntegrityLimit = 5.0f;

    private readonly List<string> _failures = [];
    public IReadOnlyList<string> Failures => _failures;

    /// <summary> Amount of goals the run evaluated, met or not. </summary>
    public int GoalCount { get; private set; }

    public void Check(bool condition, string description)
    {
        GoalCount++;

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
            if (position.IsFinite())
            {
                continue;
            }

            Check(false, $"{description} (particle {i} is {position})");
            return;
        }

        Check(true, description);
    }

    /// <summary> Records whether a rope that stays in one piece keeps every segment within a few rest lengths of its neighbours. </summary>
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
