using GdUnit4;
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using VerletRope4.Data;
using VerletRope4.Physics;
using VerletRope4.Rendering;

namespace VerletRope4.Tests.Unit.Harness;

/// <summary>
/// The waits, lookups and rope factories every unit suite needs. A suite steps <see cref="VerletRopeSimulated._PhysicsProcess"/>
/// by hand rather than waiting for ticks: physics does tick in the gdUnit4 host with every await, but by an uncontrolled
/// amount (measured on 4.7.2: 20 idle-frame awaits advanced it by 9), so only the hand-stepped callback gives a case the
/// exact number of steps it asserts on.
/// </summary>
public static class UnitHarness
{
    /// <summary> Delta of one physics frame at the 60 Hz the host steps the engine with. </summary>
    public const double PhysicsFrameDelta = 1.0 / 60.0;

    /// <summary>
    /// Waits out a deferred apply: `CallDeferred` flushes after the process signal of the frame it was queued in, so the
    /// write is only visible from the frame after that one - two waits, never a spare.
    /// </summary>
    public static async Task AfterDeferredApply(Node node)
    {
        await NextFrame(node);
        await NextFrame(node);
    }

    /// <summary> What <paramref name="action"/> threw, or `null`, so a case can assert a refusal without a try block. </summary>
    public static Exception CatchException(Action action)
    {
        try
        {
            action();
            return null;
        }
        catch (Exception exception)
        {
            return exception;
        }
    }

    /// <summary>
    /// The segment bodies of a rigid rope, without the ones a rebuild replaced: they are queued for free but stay children
    /// until the frame ends.
    /// </summary>
    public static List<RigidBody3D> CollectBodies(VerletRopeRigid rope)
    {
        return rope.GetChildren()
            .OfType<RigidBody3D>()
            .Where(body => !body.IsQueuedForDeletion())
            .ToList();
    }

    /// <summary>
    /// A rope tied to two markers, so it is laid out on the line between them instead of the jittered clump a rope without an
    /// end attachment starts as.
    /// </summary>
    public static VerletRopeSimulated CreateAnchoredRope(Vector3 start, Vector3 end, float ropeLength, int simulationParticles = 12)
    {
        var rope = CreateSimulatedRope(simulationParticles, ropeLength);
        rope.IsDisabledWhenInvisible = false;
        var startMarker = new Node3D { Name = "StartAnchor", Position = start };
        var endMarker = new Node3D { Name = "EndAnchor", Position = end };
        rope.AddChild(startMarker);
        rope.AddChild(endMarker);
        rope.SetAttachmentPoints(null, startMarker, null, endMarker);

        return rope;
    }

    /// <summary> A rigid rope that builds on ready with no screen notifier, which never reports on screen headless. </summary>
    public static VerletRopeRigid CreateRigidRope(int simulationSegments, float ropeLength)
    {
        return new VerletRopeRigid
        {
            SimulationSegments = simulationSegments,
            RopeLength = ropeLength,
            UseVisibleOnScreenNotifier = false
        };
    }

    /// <summary> A rope for a headless run: created on ready and simulated regardless of the host's editor hint. </summary>
    public static VerletRopeSimulated CreateSimulatedRope(int simulationParticles = 10, float ropeLength = 3.0f)
    {
        return new VerletRopeSimulated
        {
            SimulationParticles = simulationParticles,
            RopeLength = ropeLength,
            UseVisibleOnScreenNotifier = false,
            SimulationBehavior = RopeSimulationBehavior.Editor
        };
    }

    /// <summary> How far the farthest particle is from <paramref name="point"/>. </summary>
    public static float GetFarthestParticleDistance(VerletRopeSimulated rope, Vector3 point)
    {
        var farthestDistance = 0.0f;

        for (var i = 0; i < rope.GetParticleCount(); i++)
        {
            farthestDistance = Mathf.Max(farthestDistance, rope.GetParticlePosition(i).DistanceTo(point));
        }

        return farthestDistance;
    }

    /// <summary> The mesh child the rope creates on demand. </summary>
    public static VerletRopeMesh GetMesh(VerletRopeSimulated rope)
    {
        return rope.GetChildren().OfType<VerletRopeMesh>().First();
    }

    /// <summary>
    /// Loads the nodes under one root and waits one frame for the rope to build its children. A second
    /// <c>ISceneRunner.Load</c> call would replace the scene the runner holds instead of adding to it.
    /// </summary>
    public static async Task LoadAsync(params Node3D[] nodes)
    {
        var rig = new Node3D { Name = "Rig" };

        foreach (var node in nodes)
        {
            rig.AddChild(node);
        }

        ISceneRunner.Load(rig);
        await NextFrame(rig);
    }

    public static async Task NextFrame(Node node)
    {
        await node.ToSignal(node.GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    /// <summary>
    /// The largest distance any particle travelled over the frames stepped, which one frame reads as how fast it still moves.
    /// </summary>
    public static float StepAndMeasureMovement(VerletRopeSimulated rope, int frames)
    {
        var positions = new Vector3[rope.GetParticleCount()];

        for (var i = 0; i < positions.Length; i++)
        {
            positions[i] = rope.GetParticlePosition(i);
        }

        StepFrames(rope, frames);

        var largestMovement = 0.0f;

        for (var i = 0; i < positions.Length; i++)
        {
            largestMovement = Mathf.Max(largestMovement, positions[i].DistanceTo(rope.GetParticlePosition(i)));
        }

        return largestMovement;
    }

    /// <summary> Steps the rope by hand at <see cref="PhysicsFrameDelta"/>, so <paramref name="frames"/> is exactly the number of steps taken. </summary>
    public static void StepFrames(VerletRopeSimulated rope, int frames)
    {
        for (var i = 0; i < frames; i++)
        {
            rope._PhysicsProcess(PhysicsFrameDelta);
        }
    }
}
