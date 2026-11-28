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
/// The waits, lookups and the rope factory every unit suite needs, so the frame contract and the headless rope
/// configuration are declared once instead of once per suite. A suite steps <see cref="VerletRopeSimulated._PhysicsProcess"/>
/// by hand rather than waiting for ticks: physics does tick in the gdUnit4 host with every await, but by an uncontrolled
/// amount (measured on 4.7.2: 20 idle-frame awaits advanced the counter by 9), so only the hand-stepped callback gives a
/// case the exact amount of steps it asserts on.
/// </summary>
public static class UnitHarness
{
    /// <summary> The 60 Hz the host steps the engine with, so a hand-stepped frame is a physics frame and not an approximation. </summary>
    public const double PhysicsFrameDelta = 1.0 / 60.0;

    /// <summary>
    /// Waits out a deferred apply: `CallDeferred` flushes after the process signal of the frame it was queued in, so the
    /// write is only visible from the frame after that one - two frame waits are the contract here, never a spare.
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

    /// <summary> A simulated rope configured for a headless run: created on ready and simulated regardless of the host's editor hint. </summary>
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

    /// <summary> The mesh child the rope creates on demand. </summary>
    public static VerletRopeMesh GetMesh(VerletRopeSimulated rope)
    {
        return rope.GetChildren().OfType<VerletRopeMesh>().First();
    }

    /// <summary>
    /// Loads the nodes under one root and waits one frame for the rope to build its children. A runner holds the scene it
    /// was given, so a second <c>ISceneRunner.Load</c> call would replace the first instead of adding to it.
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

    /// <summary> How far the fastest particle travelled over the frames stepped, which one frame reads as how fast it still moves. </summary>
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

    /// <summary> Steps the rope by hand, which is the only way a case knows exactly how many steps it took. </summary>
    public static void StepFrames(VerletRopeSimulated rope, int frames)
    {
        for (var i = 0; i < frames; i++)
        {
            rope._PhysicsProcess(PhysicsFrameDelta);
        }
    }
}
