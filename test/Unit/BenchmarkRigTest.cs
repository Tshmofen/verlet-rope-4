using GdUnit4;
using Godot;
using System.Linq;
using System.Threading.Tasks;
using VerletRope4.Benchmark.Measurement.Rig;
using VerletRope4.Benchmark.Nodes;
using VerletRope4.Data;
using VerletRope4.Physics;
using VerletRope4.Tests.Unit.Harness;
using static GdUnit4.Assertions;

namespace VerletRope4.Tests.Unit;

/// <summary> Rig bounds, snapshots, regeneration and configuration revision tracking. </summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class BenchmarkRigTest
{
    [TestCase]
    public void TheRigClampsTheCountsItIsGiven()
    {
        var rig = AutoFree(new RopeBenchmarkRig());

        rig.RopeCount = 0;
        AssertThat(rig.RopeCount).IsEqual(1);

        rig.RopeCount = 999;
        AssertThat(rig.RopeCount).IsEqual(200);

        rig.SimulationParticles = 1;
        AssertThat(rig.SimulationParticles).IsEqual(3);

        rig.SimulationParticles = 999;
        AssertThat(rig.SimulationParticles).IsEqual(100);
    }

    [TestCase]
    public void ARigSnapshotWritesBackEverySettingItCaptured()
    {
        var rig = AutoFree(BenchmarkFixtures.CreateRig());
        var expected = RopeBenchmarkRigSnapshot.Capture(rig);

        AssertThat(expected.FieldWidth).IsEqual(12.5f);
        AssertThat(expected.FieldDepth).IsEqual(13.5f);
        AssertThat(expected.FieldPadding).IsEqual(0.5f);
        AssertThat(expected.AnchorHeight).IsEqual(2.5f);
        AssertThat(expected.AnchorGap).IsEqual(0.8f);
        AssertThat(expected.Mesh).IsEqual(RopeMeshType.Tube);
        AssertThat(expected.Render).IsEqual(RopeRenderMode.Process);
        AssertThat(expected.Collision).IsEqual(RopeCollisionBehavior.None);
        AssertThat(expected.CollisionType).IsEqual(RopeCollisionType.All);
        AssertThat(expected.IsSelfColliding).IsTrue();
        AssertThat(expected.SelfCollisionRadius).IsEqual(0.2f);
        AssertThat(expected.Stiffness).IsEqual(0.6f);
        AssertThat(expected.StiffnessIterations).IsEqual(3);
        AssertThat(expected.DampingFactor).IsEqual(1.5f);
        AssertThat(expected.Preprocess).IsEqual(25);
        AssertThat(expected.Length).IsEqual(4.5f);
        AssertThat(expected.RopeWidth).IsEqual(0.12f);
        AssertThat(expected.SubdivisionLodDistance).IsEqual(9.5f);
        AssertThat(expected.UseRopeTexture).IsTrue();
        AssertThat(expected.BoxSize).IsEqual(0.7f);
        AssertThat(expected.DynamicBodies).IsEqual(3);
        AssertThat(expected.MaxDynamicCollisions).IsEqual(5);
        AssertThat(expected.SimulationBehavior).IsEqual(RopeSimulationBehavior.Editor);
        AssertThat(expected.UseVisibleOnScreenNotifier).IsFalse();
        AssertThat(expected.IsDisabledWhenInvisible).IsFalse();

        rig.FieldWidth = 20.0f;
        rig.MeshType = RopeMeshType.Ribbon;
        rig.RopeWidth = 0.07f;
        rig.DynamicBodyCount = 0;
        rig.RopeCount = 5;
        rig.SimulationParticles = 8;
        expected.Apply(rig);

        AssertThat(rig.RopeCount).IsEqual(5);
        AssertThat(rig.SimulationParticles).IsEqual(8);
        var actual = RopeBenchmarkRigSnapshot.Capture(rig);

        AssertThat(actual.FieldWidth).IsEqual(expected.FieldWidth);
        AssertThat(actual.FieldDepth).IsEqual(expected.FieldDepth);
        AssertThat(actual.FieldPadding).IsEqual(expected.FieldPadding);
        AssertThat(actual.AnchorHeight).IsEqual(expected.AnchorHeight);
        AssertThat(actual.AnchorGap).IsEqual(expected.AnchorGap);
        AssertThat(actual.Mesh).IsEqual(expected.Mesh);
        AssertThat(actual.Render).IsEqual(expected.Render);
        AssertThat(actual.Collision).IsEqual(expected.Collision);
        AssertThat(actual.CollisionType).IsEqual(expected.CollisionType);
        AssertThat(actual.IsSelfColliding).IsEqual(expected.IsSelfColliding);
        AssertThat(actual.SelfCollisionRadius).IsEqual(expected.SelfCollisionRadius);
        AssertThat(actual.Stiffness).IsEqual(expected.Stiffness);
        AssertThat(actual.StiffnessIterations).IsEqual(expected.StiffnessIterations);
        AssertThat(actual.DampingFactor).IsEqual(expected.DampingFactor);
        AssertThat(actual.Preprocess).IsEqual(expected.Preprocess);
        AssertThat(actual.Length).IsEqual(expected.Length);
        AssertThat(actual.RopeWidth).IsEqual(expected.RopeWidth);
        AssertThat(actual.SubdivisionLodDistance).IsEqual(expected.SubdivisionLodDistance);
        AssertThat(actual.UseRopeTexture).IsEqual(expected.UseRopeTexture);
        AssertThat(actual.BoxSize).IsEqual(expected.BoxSize);
        AssertThat(actual.DynamicBodies).IsEqual(expected.DynamicBodies);
        AssertThat(actual.MaxDynamicCollisions).IsEqual(expected.MaxDynamicCollisions);
        AssertThat(actual.SimulationBehavior).IsEqual(expected.SimulationBehavior);
        AssertThat(actual.UseVisibleOnScreenNotifier).IsEqual(expected.UseVisibleOnScreenNotifier);
        AssertThat(actual.IsDisabledWhenInvisible).IsEqual(expected.IsDisabledWhenInvisible);
    }

    [TestCase]
    public void RegenerateBuildsTheConfiguredNodesForInspection()
    {
        var rig = AutoFree(BenchmarkFixtures.CreateRig());
        rig.RopeCount = 4;
        rig.SimulationParticles = 7;
        rig.DynamicBodyCount = 4;
        rig.Regenerate();

        AssertThat(rig.Generation).IsEqual(1);
        AssertThat(rig.BuiltRopeCount).IsEqual(4);
        var ropes = rig.GetChildren().OfType<VerletRopeSimulated>().ToList();

        AssertThat(ropes.Count).IsEqual(4);

        foreach (var rope in ropes)
        {
            AssertThat(rope.SimulationParticles).IsEqual(7);
            AssertThat(rope.PreprocessIterations).IsEqual(25);
            AssertThat(rope.RopeLength).IsEqual(4.5f);
            AssertThat(rope.RopeWidth).IsEqual(0.12f);
            AssertThat(rope.SubdivisionLodDistance).IsEqual(9.5f);
            AssertThat(rope.MaterialOverride is StandardMaterial3D { AlbedoTexture: not null }).IsTrue();
            AssertThat(rope.MeshType).IsEqual(RopeMeshType.Tube);
            AssertThat(rope.StiffnessIterations).IsEqual(3);
            AssertThat(rope.Stiffness).IsEqual(0.6f);
            AssertThat(rope.DampingFactor).IsEqual(1.5f);
            AssertThat(rope.RenderMode).IsEqual(RopeRenderMode.Process);
            AssertThat(rope.IsSelfColliding).IsTrue();
            AssertThat(rope.SelfCollisionRadius).IsEqual(0.2f);
            AssertThat(rope.RopeCollisionBehavior).IsEqual(RopeCollisionBehavior.None);
            AssertThat(rope.RopeCollisionType).IsEqual(RopeCollisionType.All);
            AssertThat(rope.MaxDynamicCollisions).IsEqual(5);
            AssertThat(rope.SimulationBehavior).IsEqual(RopeSimulationBehavior.Editor);
            AssertThat(rope.UseVisibleOnScreenNotifier).IsFalse();
            AssertThat(rope.IsDisabledWhenInvisible).IsFalse();
        }

        AssertThat(rig.GetChildren().OfType<Marker3D>().Count()).IsEqual(8);
        AssertThat(rig.GetChildren().OfType<RigidBody3D>().Count()).IsEqual(4);
    }

    [TestCase]
    public async Task ConfigurationVersionCountsEveryAppliedSettingChange()
    {
        var rig = new RopeBenchmarkRig { Name = "Ropes" };

        ISceneRunner.Load(rig);
        await rig.ToSignal(rig.GetTree(), SceneTree.SignalName.ProcessFrame);

        AssertThat(rig.Generation).IsEqual(1);
        AssertThat(rig.ConfigurationVersion).IsEqual(0);
        AssertThat(rig.IsRebuildPending).IsFalse();

        rig.Regenerate();

        AssertThat(rig.Generation).IsEqual(2);
        AssertThat(rig.ConfigurationVersion).IsEqual(0);

        rig.FieldWidth = rig.FieldWidth;

        AssertThat(rig.ConfigurationVersion).IsEqual(0);
        AssertThat(rig.IsRebuildPending).IsFalse();

        rig.FieldWidth += 1.0f;

        AssertThat(rig.ConfigurationVersion).IsEqual(1);
        AssertThat(rig.IsRebuildPending).IsTrue();

        rig.AnchorGap += 0.1f;

        AssertThat(rig.ConfigurationVersion).IsEqual(2);
        AssertThat(rig.IsRebuildPending).IsTrue();

        rig.FieldPadding = rig.FieldPadding;

        AssertThat(rig.ConfigurationVersion).IsEqual(2);
        AssertThat(rig.IsRebuildPending).IsTrue();

        await WaitFramesAsync(rig, 2);

        AssertThat(rig.IsRebuildPending).IsFalse();
        AssertThat(rig.Generation).IsEqual(3);
        AssertThat(rig.ConfigurationVersion).IsEqual(2);
        AssertThat(rig.GetChildren().OfType<VerletRopeSimulated>().Count()).IsEqual(24);

        rig.RopeCount = rig.RopeCount;

        AssertThat(rig.ConfigurationVersion).IsEqual(2);

        rig.RopeCount++;

        AssertThat(rig.ConfigurationVersion).IsEqual(3);
        AssertThat(rig.IsRebuildPending).IsTrue();

        await WaitFramesAsync(rig, 2);

        AssertThat(rig.IsRebuildPending).IsFalse();
        AssertThat(rig.Generation).IsEqual(4);
        AssertThat(rig.ConfigurationVersion).IsEqual(3);
        AssertThat(rig.GetChildren().OfType<VerletRopeSimulated>().Count()).IsEqual(25);
    }

    #region Utility

    private static async Task WaitFramesAsync(Node node, int frames)
    {
        for (var frame = 0; frame < frames; frame++)
        {
            await node.ToSignal(node.GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    #endregion
}
