using GdUnit4;
using Godot;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using VerletRope4.Data;
using VerletRope4.Physics;
using VerletRope4.Rendering;
using VerletRope4.Tests.Unit.Harness;
using static GdUnit4.Assertions;

namespace VerletRope4.Tests.Unit;

/// <summary>
/// What the presentation child draws and what it is configured with: the surfaces both mesh types commit, the geometry a
/// degenerate particle list produces, the screen notifier that decides whether the mesh draws at all, the render mode that
/// decides which callback draws it, and the rope that mirrors its visual properties onto it.
/// </summary>
/// <remarks>
/// The screen notifier is off on every mesh here, because headless it is never on screen and a mesh that is not visible
/// draws nothing.
/// </remarks>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class RopeMeshTest
{
    [TestCase]
    public void RibbonMeshDrawsASurfaceForTheParticles()
    {
        var mesh = CreateMesh(RopeMeshType.Ribbon);

        ISceneRunner.Load(mesh);
        mesh.DrawRopeParticles(CreateParticles());

        AssertDrawn(mesh);
    }

    [TestCase]
    public void TubeMeshDrawsASurfaceForTheParticles()
    {
        var mesh = CreateMesh(RopeMeshType.Tube);

        ISceneRunner.Load(mesh);
        mesh.DrawRopeParticles(CreateParticles());

        AssertDrawn(mesh);
    }

    /// <summary> Off the tree the draw has nowhere to commit to, and a mesh that keeps its last surface would show a frozen rope wherever it was left. </summary>
    [TestCase]
    public void MeshSkipsDrawingWhileItIsNotInTheTree()
    {
        var mesh = CreateMesh(RopeMeshType.Ribbon);

        ISceneRunner.Load(mesh);
        mesh.DrawRopeParticles(CreateParticles());

        AssertThat(mesh.Mesh.GetSurfaceCount()).IsGreater(0);

        mesh.GetParent().RemoveChild(mesh);
        ClearSurface(mesh);
        mesh.DrawRopeParticles(CreateParticles());

        AssertThat(mesh.Mesh.GetSurfaceCount()).IsEqual(0);
        AutoFree(mesh);
    }

    /// <summary>
    /// A tube is framed from the direction between two particles, and two particles that sit on the same point have none -
    /// which is what the builder guards against.
    /// </summary>
    [TestCase]
    public void TubeMeshDrawsNoExtentForAParticleListWithoutDirection()
    {
        var mesh = CreateMesh(RopeMeshType.Tube);

        ISceneRunner.Load(mesh);

        var thrown = UnitHarness.CatchException(() => mesh.DrawRopeParticles(CreateParticlesAtSamePoint(6)));

        AssertThat(thrown == null).OverrideFailureMessage($"the zero tangent threw: {thrown}").IsTrue();
        AssertThat(mesh.Mesh.GetSurfaceCount()).IsEqual(1);
        // Every ring of a tube that has no direction to be framed by collapses onto the same point, so the committed
        // surface spans nothing at all: measured 0.000017 m, which is the float error of the interpolation itself.
        AssertThat(mesh.GetAabb().Size.Length()).IsLess(0.0001f);

        mesh.DrawRopeParticles(CreateParticles());

        // Measured 1.277693 m of extent for the same particle count once a real direction is there, so the collapsed
        // surface is the one without geometry and not a surface this tool never commits.
        AssertThat(mesh.GetAabb().Size.Length()).IsGreater(0.5f);
    }

    /// <summary> A cap is built from a ring of three segments, so a tube configured below that draws its rings alone. </summary>
    [TestCase]
    public void TubeMeshSkipsItsCapsBelowThreeSegments()
    {
        var mesh = CreateMesh(RopeMeshType.Tube);
        mesh.TubeSegments = 2;

        ISceneRunner.Load(mesh);
        mesh.DrawRopeParticles(CreateParticles());

        // Measured 108 vertices against the 360 a capped tube of the same particles commits, which is 360/3 = 120
        // triangles with the caps against 108/3 = 36 without them.
        AssertThat(GetVertexCount(mesh)).IsEqual(108);
    }

    /// <summary>
    /// The committed tube of a fixed particle list, pinned as counts and as the box it spans, so a change that only keeps
    /// "a surface exists" fails here.
    /// </summary>
    [TestCase]
    public void TubeMeshCommitsTheRingsAndCapsOfAConfiguredParticleList()
    {
        var mesh = CreateMesh(RopeMeshType.Tube);

        ISceneRunner.Load(mesh);
        mesh.DrawRopeParticles(CreateParticles());

        var bounds = mesh.GetAabb();

        AssertThat(GetVertexCount(mesh)).IsEqual(360);
        // Measured (0.2, 1.25, 0.173205) from the box's own minimum (-0.1, -1.25, -0.086603): two rope widths across, the
        // 1.25 m the particle list spans, and the 0.1732 m a hexagon with a 0.1 m radius spans across its flats.
        AssertThat(bounds.Size.X).IsEqualApprox(0.2f, 0.0001f);
        AssertThat(bounds.Size.Y).IsEqualApprox(1.25f, 0.0001f);
        AssertThat(bounds.Size.Z).IsEqualApprox(0.173205f, 0.0001f);
        AssertThat(bounds.Position.X).IsEqualApprox(-0.1f, 0.0001f);
        AssertThat(bounds.Position.Y).IsEqualApprox(-1.25f, 0.0001f);
        AssertThat(bounds.Position.Z).IsEqualApprox(-0.086603f, 0.0001f);
    }

    /// <summary>
    /// Headless a mesh is never on screen, so one that was readied with a notifier draws nothing, and the notifier is fed the
    /// box the rope spans so it has something to test against.
    /// </summary>
    [TestCase]
    public void MeshWithAScreenNotifierDrawsNothingHeadless()
    {
        var notifiedMesh = new VerletRopeMesh { MeshType = RopeMeshType.Tube, RopeWidth = 0.1f, RopeSmoothing = 0.0f, UseVisibleOnScreenNotifier = true };

        ISceneRunner.Load(notifiedMesh);

        var notifier = notifiedMesh.GetChildren().OfType<VisibleOnScreenNotifier3D>().First();

        AssertThat(notifiedMesh.IsRopeVisible).IsFalse();

        notifiedMesh.DrawRopeParticles(CreateParticles());
        AssertThat(notifiedMesh.Mesh.GetSurfaceCount()).IsEqual(0);

        notifiedMesh.UpdateRopeVisibility(CreateParticles());
        AssertThat(notifier.Aabb.Size).IsNotEqual(Vector3.Zero);

        var unnotifiedMesh = CreateMesh(RopeMeshType.Tube);

        ISceneRunner.Load(unnotifiedMesh);

        AssertThat(unnotifiedMesh.IsRopeVisible).IsTrue();
        unnotifiedMesh.DrawRopeParticles(CreateParticles());
        AssertThat(unnotifiedMesh.Mesh.GetSurfaceCount()).IsGreater(0);
    }

    /// <summary> A mesh that draws while it cannot see whether it is on screen is the case the configuration warning recommends against. </summary>
    [TestCase]
    public void ScreenNotifierWarningFollowsTheFlag()
    {
        var mesh = CreateMesh(RopeMeshType.Tube);

        ISceneRunner.Load(mesh);

        var warnings = mesh._GetConfigurationWarnings();

        AssertThat(warnings.Length).IsEqual(1);
        AssertThat(warnings[0].Contains(nameof(VerletRopeMesh.UseVisibleOnScreenNotifier))).IsTrue();

        mesh.UseVisibleOnScreenNotifier = true;
        AssertThat(mesh._GetConfigurationWarnings().Length).IsEqual(0);
    }

    /// <summary>
    /// <see cref="RopeRenderMode"/> decides which callback draws the mesh, which is the difference between a rope that
    /// flickers while its node moves and one that redraws every frame. The surface is cleared from the outside so only the
    /// path under test can put one back.
    /// </summary>
    [TestCase]
    public async Task RenderModeDecidesWhetherTheMeshIsDrawnInProcessOrPhysics()
    {
        var physicsRope = UnitHarness.CreateSimulatedRope(simulationParticles: 8, ropeLength: 2.0f);
        var processRope = UnitHarness.CreateSimulatedRope(simulationParticles: 8, ropeLength: 2.0f);
        physicsRope.RenderMode = RopeRenderMode.Physics;
        processRope.RenderMode = RopeRenderMode.Process;

        // Added before the ropes enter the tree, so the case never races the rope's own deferred child.
        var physicsMesh = AddMesh(physicsRope);
        var processMesh = AddMesh(processRope);

        await UnitHarness.LoadAsync(physicsRope, processRope);

        ClearSurface(physicsMesh);
        physicsRope._Process(UnitHarness.PhysicsFrameDelta);
        AssertThat(physicsMesh.Mesh.GetSurfaceCount()).OverrideFailureMessage("the physics mode drew in the process frame").IsEqual(0);
        physicsRope._PhysicsProcess(UnitHarness.PhysicsFrameDelta);
        AssertThat(physicsMesh.Mesh.GetSurfaceCount()).IsEqual(1);

        ClearSurface(processMesh);
        processRope._PhysicsProcess(UnitHarness.PhysicsFrameDelta);
        AssertThat(processMesh.Mesh.GetSurfaceCount()).OverrideFailureMessage("the process mode drew in the physics frame").IsEqual(0);
        processRope._Process(UnitHarness.PhysicsFrameDelta);
        AssertThat(processMesh.Mesh.GetSurfaceCount()).IsEqual(1);
    }

    /// <summary>
    /// The child is created on demand, so a mirror that is skipped while it does not exist yet drops the rope's whole
    /// visual configuration and the child is then created with its own defaults.
    /// </summary>
    [TestCase]
    public async Task RopeMirrorsItsVisualPropertiesOntoItsMesh()
    {
        var material = new StandardMaterial3D();
        var rope = UnitHarness.CreateSimulatedRope(simulationParticles: 8, ropeLength: 2.0f);
        rope.MeshType = RopeMeshType.Tube;
        rope.RopeWidth = 0.25f;
        rope.RopeSmoothing = 0.1f;
        rope.IsSmoothRopeStart = false;
        rope.IsSmoothRopeEnd = false;
        rope.SubdivisionLodDistance = 7.0f;
        rope.TubeSegments = 12;
        rope.UseDebugParticles = true;
        rope.MaterialOverride = material;

        ISceneRunner.Load(rope);
        await UnitHarness.AfterDeferredApply(rope);

        var mesh = UnitHarness.GetMesh(rope);

        AssertThat(mesh.MeshType).IsEqual(RopeMeshType.Tube);
        AssertThat(mesh.RopeLength).IsEqualApprox(2.0f, 0.0001f);
        AssertThat(mesh.RopeWidth).IsEqualApprox(0.25f, 0.0001f);
        AssertThat(mesh.RopeSmoothing).IsEqualApprox(0.1f, 0.0001f);
        AssertThat(mesh.IsSmoothRopeStart).IsFalse();
        AssertThat(mesh.IsSmoothRopeEnd).IsFalse();
        AssertThat(mesh.SubdivisionLodDistance).IsEqualApprox(7.0f, 0.0001f);
        AssertThat(mesh.TubeSegments).IsEqual(12);
        AssertThat(mesh.UseDebugParticles).IsTrue();
        AssertThat(mesh.MaterialOverride).IsSame(material);

        rope.RopeWidth = 0.3f;

        AssertThat(mesh.RopeWidth).IsEqualApprox(0.3f, 0.0001f);
    }

    #region Utility

    /// <summary>
    /// A rope builds its own child on demand through a deferred `AddChild`, so the case adds one before the rope enters the
    /// tree instead of racing that call. The mesh creates its notifier from its own flag in `_Ready`, which runs before the
    /// rope mirrors its value onto it, so the flag is set here for a mesh that has to draw headless.
    /// </summary>
    private static VerletRopeMesh AddMesh(VerletRopeSimulated rope)
    {
        var mesh = new VerletRopeMesh { UseVisibleOnScreenNotifier = false };
        rope.AddChild(mesh);

        return mesh;
    }

    private static void ClearSurface(VerletRopeMesh mesh)
    {
        ((ArrayMesh)mesh.Mesh).ClearSurfaces();
    }

    private static int GetVertexCount(VerletRopeMesh mesh)
    {
        var surfaceArrays = ((ArrayMesh)mesh.Mesh).SurfaceGetArrays(0);
        return surfaceArrays[(int)Mesh.ArrayType.Vertex].AsVector3Array().Length;
    }

    private static void AssertDrawn(VerletRopeMesh mesh)
    {
        AssertThat(mesh.Mesh).IsNotNull();
        AssertThat(mesh.Mesh.GetSurfaceCount()).IsGreater(0);
        AssertThat(mesh.GetAabb().Size).IsNotEqual(Vector3.Zero);
    }

    private static VerletRopeMesh CreateMesh(RopeMeshType meshType)
    {
        return new VerletRopeMesh
        {
            MeshType = meshType,
            RopeWidth = 0.1f,
            RopeSmoothing = 0.0f,
            UseVisibleOnScreenNotifier = false
        };
    }

    private static RopeParticleData CreateParticles()
    {
        var positions = new List<Vector3>();

        for (var i = 0; i < 6; i++)
        {
            positions.Add(new Vector3(0.0f, -0.25f * i, 0.0f));
        }

        return RopeParticleData.GenerateParticleData(positions);
    }

    /// <summary> Particles that all sit on the same point, which is what a rope reeled in to nothing hands the mesh. </summary>
    private static RopeParticleData CreateParticlesAtSamePoint(int count)
    {
        return RopeParticleData.GenerateParticleData(Enumerable.Repeat(Vector3.Zero, count).ToList());
    }

    #endregion
}
