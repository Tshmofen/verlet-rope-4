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

/// <summary> The surface a rope mesh commits for a particle list, and what decides whether it draws one. </summary>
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

    [TestCase]
    public void RibbonMeshCommitsAnIndexedStripWithoutADegenerateTail()
    {
        var mesh = CreateMesh(RopeMeshType.Ribbon);
        ISceneRunner.Load(mesh);
        mesh.DrawRopeParticles(CreateOffsetParticles(6));

        AssertThat(GetVertexCount(mesh)).IsEqual(20);
        AssertThat(GetIndexCount(mesh)).IsEqual(30);
        AssertThat(CountDegenerateTriangles(mesh)).IsEqual(0);
    }

    [TestCase]
    public void RedrawnRibbonUsesTheNewParticleCount()
    {
        var mesh = CreateMesh(RopeMeshType.Ribbon);
        ISceneRunner.Load(mesh);
        mesh.DrawRopeParticles(CreateOffsetParticles(6));
        mesh.DrawRopeParticles(CreateOffsetParticles(3));

        AssertThat(GetVertexCount(mesh)).IsEqual(8);
        AssertThat(GetIndexCount(mesh)).IsEqual(12);
    }

    [TestCase]
    public void RibbonAddsAtMostOneMidpointPerBentSegment()
    {
        var mesh = CreateMesh(RopeMeshType.Ribbon);
        ISceneRunner.Load(mesh);
        mesh.DrawRopeParticles(CreateBentParticles());

        AssertThat(GetVertexCount(mesh)).IsEqual(42);
        AssertThat(GetIndexCount(mesh)).IsEqual(84);
        AssertThat(CountDegenerateTriangles(mesh)).IsEqual(0);
    }

    [TestCase]
    public void RibbonDisablesSubdivisionAndDecimationAtNonPositiveLodDistance()
    {
        var mesh = CreateMesh(RopeMeshType.Ribbon);
        mesh.SubdivisionLodDistance = 0.0f;
        ISceneRunner.Load(mesh);
        mesh.DrawRopeParticles(CreateBentParticles());

        AssertThat(GetVertexCount(mesh)).IsEqual(28);
        AssertThat(GetIndexCount(mesh)).IsEqual(42);
        AssertThat(CountDegenerateTriangles(mesh)).IsEqual(0);
    }

    [TestCase]
    public void RibbonCoalescesFarSegmentsInPairs()
    {
        var mesh = CreateMesh(RopeMeshType.Ribbon);
        mesh.SubdivisionLodDistance = 6.0f;
        ISceneRunner.Load(mesh);
        mesh.DrawRopeParticles(CreateFarStraightParticles(8));

        AssertThat(GetVertexCount(mesh)).IsEqual(16);
        AssertThat(GetIndexCount(mesh)).IsEqual(24);
        AssertThat(CountDegenerateTriangles(mesh)).IsEqual(0);
        var uvs = ((ArrayMesh)mesh.Mesh).SurfaceGetArrays(0)[(int)Mesh.ArrayType.TexUV].AsVector2Array();
        AssertThat(uvs.Max(uv => uv.X)).IsEqualApprox(2.0f, 0.0001f);
    }

    [TestCase]
    public void RibbonCoalescesVeryFarSegmentsInFours()
    {
        var mesh = CreateMesh(RopeMeshType.Ribbon);
        mesh.SubdivisionLodDistance = 4.0f;
        ISceneRunner.Load(mesh);
        mesh.DrawRopeParticles(CreateFarStraightParticles(9));

        AssertThat(GetVertexCount(mesh)).IsEqual(8);
        AssertThat(GetIndexCount(mesh)).IsEqual(12);
        AssertThat(CountDegenerateTriangles(mesh)).IsEqual(0);
        var uvs = ((ArrayMesh)mesh.Mesh).SurfaceGetArrays(0)[(int)Mesh.ArrayType.TexUV].AsVector2Array();
        AssertThat(uvs.Max(uv => uv.X)).IsEqualApprox(4.0f, 0.0001f);
    }

    [TestCase]
    public void BothMeshTypesCommitNormalsTangentsAndUvsWithIndices()
    {
        var ribbon = CreateMesh(RopeMeshType.Ribbon);
        ISceneRunner.Load(ribbon);
        ribbon.DrawRopeParticles(CreateCurvedParticles());
        AssertMaterialAttributes(ribbon);

        var tube = CreateMesh(RopeMeshType.Tube);
        ISceneRunner.Load(tube);
        tube.DrawRopeParticles(CreateCurvedParticles());
        AssertMaterialAttributes(tube);
    }

    [TestCase]
    public void DebugParticlesDrawAllThreeAxes()
    {
        var mesh = CreateMesh(RopeMeshType.Ribbon);
        mesh.UseDebugParticles = true;
        ISceneRunner.Load(mesh);
        mesh.DrawRopeParticles(CreateOffsetParticles(6));

        var arrayMesh = (ArrayMesh)mesh.Mesh;
        AssertThat(arrayMesh.GetSurfaceCount()).IsEqual(2);
        var vertices = arrayMesh.SurfaceGetArrays(1)[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        AssertThat(vertices.Length).IsEqual(36);

        for (var i = 0; i < vertices.Length; i += 2)
        {
            AssertThat((vertices[i + 1] - vertices[i]).LengthSquared()).AppendFailureMessage($"debug axis {i / 2} is empty").IsGreater(0.0f);
        }
    }

    [TestCase]
    public void RibbonNormalsFaceTheCameraAndMatchFrontFaceWinding()
    {
        var mesh = CreateMesh(RopeMeshType.Ribbon);
        ISceneRunner.Load(mesh);
        mesh.DrawRopeParticles(CreateOffsetParticles(6));

        var surfaceArrays = ((ArrayMesh)mesh.Mesh).SurfaceGetArrays(0);
        var vertices = surfaceArrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var normals = surfaceArrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        var tangents = surfaceArrays[(int)Mesh.ArrayType.Tangent].AsFloat32Array();
        var indices = surfaceArrays[(int)Mesh.ArrayType.Index].AsInt32Array();

        for (var i = 0; i < vertices.Length; i++)
        {
            AssertThat(normals[i].Dot(new Vector3(-1.0f, 0.0f, 0.0f))).AppendFailureMessage($"normal {i} does not face the camera").IsEqualApprox(1.0f, 0.0001f);
            AssertThat(new Vector3(tangents[i * 4], tangents[(i * 4) + 1], tangents[(i * 4) + 2]).Dot(new Vector3(0.0f, -1.0f, 0.0f))).AppendFailureMessage($"tangent {i} does not follow the rope").IsEqualApprox(1.0f, 0.0001f);
            AssertThat(tangents[(i * 4) + 3]).IsEqualApprox(1.0f, 0.0001f);
        }

        for (var i = 0; i < indices.Length; i += 3)
        {
            var a = vertices[indices[i]];
            var b = vertices[indices[i + 1]];
            var c = vertices[indices[i + 2]];
            var faceNormal = (b - a).Cross(c - a).Normalized();
            // Godot fronts triangles clockwise, so its face normal is opposite the cross product.
            AssertThat(faceNormal.Dot(normals[indices[i]])).AppendFailureMessage($"triangle {i / 3} is wound against its normal").IsEqualApprox(-1.0f, 0.0001f);
        }
    }

    [TestCase]
    public void RibbonAlignsGroundedHorizontalSectionsWithTheirSupportNormal()
    {
        var mesh = CreateMesh(RopeMeshType.Ribbon);
        ISceneRunner.Load(mesh);
        var particles = CreateGroundedHorizontalParticles(6);
        SetSupportNormal(particles, Vector3.Up);
        mesh.DrawRopeParticles(particles);

        var surfaceArrays = ((ArrayMesh)mesh.Mesh).SurfaceGetArrays(0);
        var vertices = surfaceArrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var normals = surfaceArrays[(int)Mesh.ArrayType.Normal].AsVector3Array();

        for (var i = 0; i < normals.Length; i++)
        {
            AssertThat(normals[i].Dot(Vector3.Up)).AppendFailureMessage($"normal {i} does not follow the support surface").IsEqualApprox(1.0f, 0.0001f);
        }

        for (var i = 0; i < vertices.Length; i += 2)
        {
            var width = vertices[i + 1] - vertices[i];
            AssertThat(vertices[i].Y).AppendFailureMessage($"width {i / 2} is not lifted by the rope width").IsEqualApprox(mesh.RopeWidth, 0.0001f);
            AssertThat(Mathf.Abs(width.Y)).AppendFailureMessage($"width {i / 2} is tilted off the support surface").IsLess(0.0001f);
            AssertThat(Mathf.Abs(width.Z)).AppendFailureMessage($"width {i / 2} does not span the rope across the support surface").IsEqualApprox(mesh.RopeWidth * 2.0f, 0.0001f);
        }
    }

    [TestCase]
    public void RibbonStaysCameraFacingOnGroundedVerticalSections()
    {
        var mesh = CreateMesh(RopeMeshType.Ribbon);
        ISceneRunner.Load(mesh);
        var particles = CreateOffsetParticles(6);
        SetSupportNormal(particles, Vector3.Up);
        mesh.DrawRopeParticles(particles);

        var surfaceArrays = ((ArrayMesh)mesh.Mesh).SurfaceGetArrays(0);
        var vertices = surfaceArrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var normals = surfaceArrays[(int)Mesh.ArrayType.Normal].AsVector3Array();

        for (var i = 0; i < normals.Length; i++)
        {
            AssertThat(normals[i].Dot(new Vector3(-1.0f, 0.0f, 0.0f))).AppendFailureMessage($"normal {i} left the camera-facing frame for a vertical rope").IsEqualApprox(1.0f, 0.0001f);
        }

        for (var i = 0; i < vertices.Length; i += 2)
        {
            var centerY = (vertices[i].Y + vertices[i + 1].Y) * 0.5f;
            var nearestCenterY = 0.25f * Mathf.Round(centerY / 0.25f);
            AssertThat(centerY).AppendFailureMessage($"vertical section {i / 2} was offset from its centerline").IsEqualApprox(nearestCenterY, 0.0001f);
        }
    }

    [TestCase]
    public void RibbonKeepsCameraFacingOnHorizontalSectionsWithoutContact()
    {
        var mesh = CreateMesh(RopeMeshType.Ribbon);
        ISceneRunner.Load(mesh);
        var particles = CreateGroundedHorizontalParticles(6);
        mesh.DrawRopeParticles(particles);

        var surfaceArrays = ((ArrayMesh)mesh.Mesh).SurfaceGetArrays(0);
        var vertices = surfaceArrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var normals = surfaceArrays[(int)Mesh.ArrayType.Normal].AsVector3Array();

        for (var i = 0; i < normals.Length; i++)
        {
            AssertThat(normals[i].Dot(new Vector3(0.0f, 0.0f, -1.0f))).AppendFailureMessage($"normal {i} left the camera-facing frame without a contact").IsEqualApprox(1.0f, 0.0001f);
        }

        for (var i = 0; i < vertices.Length; i += 2)
        {
            var width = vertices[i + 1] - vertices[i];
            AssertThat(Mathf.Abs(width.Y)).AppendFailureMessage($"uncontacted section {i / 2} was flattened onto a support surface").IsEqualApprox(mesh.RopeWidth * 2.0f, 0.0001f);
        }
    }

    [TestCase]
    public void RibbonCameraFacingFramesDoNotDependOnPreviousRedraws()
    {
        var redrawnMesh = CreateMesh(RopeMeshType.Ribbon);
        redrawnMesh.RopeSmoothing = 0.75f;
        ISceneRunner.Load(redrawnMesh);
        redrawnMesh.DrawRopeParticles(CreateOffsetParticles(8));
        redrawnMesh.DrawRopeParticles(CreateCurvedParticles());

        var freshMesh = CreateMesh(RopeMeshType.Ribbon);
        freshMesh.RopeSmoothing = 0.75f;
        ISceneRunner.Load(freshMesh);
        freshMesh.DrawRopeParticles(CreateCurvedParticles());

        var redrawnNormals = ((ArrayMesh)redrawnMesh.Mesh).SurfaceGetArrays(0)[(int)Mesh.ArrayType.Normal].AsVector3Array();
        var freshNormals = ((ArrayMesh)freshMesh.Mesh).SurfaceGetArrays(0)[(int)Mesh.ArrayType.Normal].AsVector3Array();
        AssertThat(redrawnNormals.Length).IsEqual(freshNormals.Length);
        for (var i = 0; i < redrawnNormals.Length; i++)
        {
            AssertThat(redrawnNormals[i].Dot(freshNormals[i])).AppendFailureMessage($"normal {i} retained orientation from the previous rope shape").IsEqualApprox(1.0f, 0.0001f);
        }
    }

    [TestCase]
    public void RibbonSmoothsSupportNormalChangesBetweenRedraws()
    {
        var mesh = CreateMesh(RopeMeshType.Ribbon);
        mesh.RopeSmoothing = 0.75f;
        ISceneRunner.Load(mesh);
        var particles = CreateGroundedHorizontalParticles(6);
        SetSupportNormal(particles, Vector3.Up);
        for (var frame = 0; frame < 200; frame++)
        {
            mesh.DrawRopeParticles(particles);
        }

        SetSupportNormal(particles, new Vector3(0.0f, 0.0f, -1.0f));
        mesh.DrawRopeParticles(particles);

        var surfaceArrays = ((ArrayMesh)mesh.Mesh).SurfaceGetArrays(0);
        var normals = surfaceArrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        for (var i = 0; i < normals.Length; i++)
        {
            AssertThat(normals[i].Dot(Vector3.Up)).AppendFailureMessage($"normal {i} snapped to the new support plane").IsGreater(0.9f);
            AssertThat(normals[i].Dot(new Vector3(0.0f, 0.0f, -1.0f))).AppendFailureMessage($"normal {i} snapped to the new support plane").IsGreater(-0.4f);
        }

        for (var frame = 0; frame < 200; frame++)
        {
            mesh.DrawRopeParticles(particles);
        }

        normals = ((ArrayMesh)mesh.Mesh).SurfaceGetArrays(0)[(int)Mesh.ArrayType.Normal].AsVector3Array();
        for (var i = 0; i < normals.Length; i++)
        {
            AssertThat(normals[i].Dot(new Vector3(0.0f, 0.0f, -1.0f))).AppendFailureMessage($"normal {i} never reached the new support plane").IsEqualApprox(1.0f, 0.0001f);
        }
    }

    [TestCase]
    public void RibbonFadesContactSupportWithoutSnapping()
    {
        var mesh = CreateMesh(RopeMeshType.Ribbon);
        mesh.RopeSmoothing = 0.75f;
        ISceneRunner.Load(mesh);
        var particles = CreateGroundedHorizontalParticles(6);
        SetSupportNormal(particles, Vector3.Up);
        for (var frame = 0; frame < 200; frame++)
        {
            mesh.DrawRopeParticles(particles);
        }

        SetSupportNormal(particles, Vector3.Zero);
        mesh.DrawRopeParticles(particles);

        var surfaceArrays = ((ArrayMesh)mesh.Mesh).SurfaceGetArrays(0);
        var vertices = surfaceArrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var normals = surfaceArrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        var expectedWeight = 1.0f - ((1.0f - mesh.RopeSmoothing) * (1.0f - mesh.RopeSmoothing));
        AssertThat((vertices[0].Y + vertices[1].Y) * 0.5f).AppendFailureMessage("the support lift dropped in one redraw instead of fading").IsEqualApprox(mesh.RopeWidth * expectedWeight * normals[0].Y, 0.0001f);
        AssertThat(normals[0].Dot(Vector3.Up)).AppendFailureMessage("the support orientation dropped in one redraw instead of fading").IsGreater(0.9f);

        for (var frame = 0; frame < 200; frame++)
        {
            mesh.DrawRopeParticles(particles);
        }

        surfaceArrays = ((ArrayMesh)mesh.Mesh).SurfaceGetArrays(0);
        vertices = surfaceArrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        normals = surfaceArrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        AssertThat((vertices[0].Y + vertices[1].Y) * 0.5f).AppendFailureMessage("the faded support lift never returned to the centerline").IsEqualApprox(0.0f, 0.0001f);
        AssertThat(normals[0].Dot(new Vector3(0.0f, 0.0f, -1.0f))).AppendFailureMessage("the faded support never returned to the camera-facing frame").IsEqualApprox(1.0f, 0.0001f);
    }

    [TestCase]
    public void RibbonDampsAlternatingContactNormalsBetweenRedraws()
    {
        var mesh = CreateMesh(RopeMeshType.Ribbon);
        mesh.RopeSmoothing = 0.75f;
        ISceneRunner.Load(mesh);
        var particles = CreateGroundedHorizontalParticles(6);
        SetSupportNormal(particles, Vector3.Up);
        for (var frame = 0; frame < 200; frame++)
        {
            mesh.DrawRopeParticles(particles);
        }

        var previousNormal = ((ArrayMesh)mesh.Mesh).SurfaceGetArrays(0)[(int)Mesh.ArrayType.Normal].AsVector3Array()[0];
        var maxStepDegrees = 0.0f;
        for (var frame = 0; frame < 40; frame++)
        {
            SetSupportNormal(particles, frame % 2 == 0 ? new Vector3(0.0f, 0.0f, -1.0f) : Vector3.Up);
            mesh.DrawRopeParticles(particles);
            var normal = ((ArrayMesh)mesh.Mesh).SurfaceGetArrays(0)[(int)Mesh.ArrayType.Normal].AsVector3Array()[0];
            maxStepDegrees = Mathf.Max(maxStepDegrees, Mathf.RadToDeg(previousNormal.AngleTo(normal)));
            previousNormal = normal;
        }

        AssertThat(maxStepDegrees).AppendFailureMessage("an alternating contact normal reached the ribbon frame in one redraw").IsLess(20.0f);
    }

    [TestCase]
    public void TubeBodyUsesTheFullUvRangeAroundEachRing()
    {
        var mesh = CreateMesh(RopeMeshType.Tube);
        ISceneRunner.Load(mesh);
        mesh.DrawRopeParticles(CreateParticles());

        var surfaceArrays = ((ArrayMesh)mesh.Mesh).SurfaceGetArrays(0);
        var normals = surfaceArrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        var uvs = surfaceArrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
        var indices = surfaceArrays[(int)Mesh.ArrayType.Index].AsInt32Array();
        var vLevels = new bool[mesh.TubeSegments + 1];

        for (var i = 0; i < indices.Length; i += 3)
        {
            var a = indices[i];
            var b = indices[i + 1];
            var c = indices[i + 2];
            // Tube walls have radial normals; caps point along the rope and use their own disc mapping.
            if (Mathf.Abs(normals[a].Y) > 0.0001f || Mathf.Abs(normals[b].Y) > 0.0001f || Mathf.Abs(normals[c].Y) > 0.0001f)
            {
                continue;
            }

            var v0 = uvs[a].Y;
            var v1 = uvs[b].Y;
            var v2 = uvs[c].Y;
            var minV = Mathf.Min(v0, Mathf.Min(v1, v2));
            var maxV = Mathf.Max(v0, Mathf.Max(v1, v2));
            AssertThat(maxV - minV).AppendFailureMessage($"triangle {i / 3} crosses the UV seam").IsLessEqual((1.0f / mesh.TubeSegments) + 0.0001f);

            vLevels[Mathf.RoundToInt(v0 * mesh.TubeSegments)] = true;
            vLevels[Mathf.RoundToInt(v1 * mesh.TubeSegments)] = true;
            vLevels[Mathf.RoundToInt(v2 * mesh.TubeSegments)] = true;
        }

        for (var i = 0; i < vLevels.Length; i++)
        {
            AssertThat(vLevels[i]).AppendFailureMessage($"tube body has no vertex at V={i}/{mesh.TubeSegments}").IsTrue();
        }
    }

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

    [TestCase]
    public void RibbonDrawsAgainAfterLeavingAndReenteringTheTree()
    {
        var mesh = CreateMesh(RopeMeshType.Ribbon);
        ISceneRunner.Load(mesh);
        mesh.DrawRopeParticles(CreateParticles());

        var parent = mesh.GetParent();
        parent.RemoveChild(mesh);
        ClearSurface(mesh);
        parent.AddChild(mesh);
        mesh.DrawRopeParticles(CreateParticles());

        AssertDrawn(mesh);
    }

    [TestCase]
    public void RibbonResetsAParentImposedRotationBeforeDrawing()
    {
        var parent = new Node3D { Rotation = new Vector3(0.0f, Mathf.Pi * 0.5f, 0.0f) };
        var mesh = CreateMesh(RopeMeshType.Ribbon);
        parent.AddChild(mesh);
        ISceneRunner.Load(parent);

        mesh.DrawRopeParticles(CreateParticles());

        AssertThat(mesh.GlobalBasis.IsEqualApprox(Basis.Identity)).AppendFailureMessage("the rope mesh kept its parent rotation").IsTrue();
    }

    /// <summary> A tube is framed from the direction between two particles, so two particles on the same point have none. </summary>
    [TestCase]
    public void TubeMeshDrawsNoExtentForAParticleListWithoutDirection()
    {
        var mesh = CreateMesh(RopeMeshType.Tube);
        ISceneRunner.Load(mesh);

        var thrown = UnitHarness.CatchException(() => mesh.DrawRopeParticles(CreateParticlesAtSamePoint(6)));
        AssertThat(thrown == null).AppendFailureMessage($"the zero tangent threw: {thrown}").IsTrue();
        AssertThat(mesh.Mesh.GetSurfaceCount()).IsEqual(1);
        // Every ring of a tube with no direction collapses onto one point.
        AssertThat(mesh.GetAabb().Size.Length()).IsLess(0.0001f);

        mesh.DrawRopeParticles(CreateParticles());
        // Measured 1.2+ m of extent once a real direction is there, so the collapsed surface is the one without geometry.
        AssertThat(mesh.GetAabb().Size.Length()).IsGreater(0.5f);
    }

    /// <summary> The committed tube of a fixed particle list, pinned as counts and as the box it spans. </summary>
    [TestCase]
    public void TubeMeshCommitsTheRingsAndCapsOfAFixedParticleList()
    {
        var mesh = CreateMesh(RopeMeshType.Tube);
        ISceneRunner.Load(mesh);
        mesh.DrawRopeParticles(CreateParticles());

        var bounds = mesh.GetAabb();
        AssertThat(GetVertexCount(mesh)).IsEqual(84);
        AssertThat(GetIndexCount(mesh)).IsEqual(216);
        AssertThat(CountDegenerateTriangles(mesh)).IsEqual(0);
        // Measured (0.2, 1.25, 0.173205) from the box's own minimum (-0.1, -1.25, -0.086603): two rope widths across, the
        // 1.25 m the particle list spans, and the 0.1732 m a hexagon with a 0.1 m radius spans across its flats.
        AssertThat(bounds.Size.X).IsEqualApprox(0.2f, 0.0001f);
        AssertThat(bounds.Size.Y).IsEqualApprox(1.25f, 0.0001f);
        AssertThat(bounds.Size.Z).IsEqualApprox(0.173205f, 0.0001f);
        AssertThat(bounds.Position.X).IsEqualApprox(-0.1f, 0.0001f);
        AssertThat(bounds.Position.Y).IsEqualApprox(-1.25f, 0.0001f);
        AssertThat(bounds.Position.Z).IsEqualApprox(-0.086603f, 0.0001f);
    }

    /// <summary> A mesh readied with a screen notifier draws nothing while headless, and the notifier is fed the box the rope spans. </summary>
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

    /// <summary> <see cref="RopeRenderMode"/> decides which callback draws the mesh. </summary>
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
        AssertThat(physicsMesh.Mesh.GetSurfaceCount()).AppendFailureMessage("the physics mode drew in the process frame").IsEqual(0);
        physicsRope._PhysicsProcess(UnitHarness.PhysicsFrameDelta);
        AssertThat(physicsMesh.Mesh.GetSurfaceCount()).IsEqual(1);

        ClearSurface(processMesh);
        processRope._PhysicsProcess(UnitHarness.PhysicsFrameDelta);
        AssertThat(processMesh.Mesh.GetSurfaceCount()).AppendFailureMessage("the process mode drew in the physics frame").IsEqual(0);
        processRope._Process(UnitHarness.PhysicsFrameDelta);
        AssertThat(processMesh.Mesh.GetSurfaceCount()).IsEqual(1);
    }

    /// <summary> The default mode redraws between physics ticks only when the rope node moved, which is the one-frame misalignment it exists to avoid. </summary>
    [TestCase]
    public async Task MovementModeRedrawsTheMeshOnlyWhenTheRopeMoved()
    {
        var rope = UnitHarness.CreateSimulatedRope(simulationParticles: 8, ropeLength: 2.0f);
        rope.RenderMode = RopeRenderMode.PhysicsAndMovement;
        await UnitHarness.LoadAsync(rope);
        var mesh = UnitHarness.GetMesh(rope);

        ClearSurface(mesh);
        rope._Process(UnitHarness.PhysicsFrameDelta);
        AssertThat(mesh.Mesh.GetSurfaceCount()).AppendFailureMessage("the mesh was redrawn although the rope had not moved").IsEqual(0);

        rope.Position = new Vector3(1.0f, 0.0f, 0.0f);
        rope._Process(UnitHarness.PhysicsFrameDelta);
        AssertThat(mesh.Mesh.GetSurfaceCount()).AppendFailureMessage("the mesh stayed empty after the rope node moved").IsEqual(1);

        ClearSurface(mesh);
        rope._Process(UnitHarness.PhysicsFrameDelta);
        AssertThat(mesh.Mesh.GetSurfaceCount()).AppendFailureMessage("the mesh was redrawn again although the rope has not moved since").IsEqual(0);
    }

    /// <summary> The child is created on demand, so a mirror skipped while it does not exist yet drops the rope's visual configuration. </summary>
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

    /// <summary> A mesh added before the rope enters the tree, with its notifier flag set ahead of its own `_Ready`. </summary>
    private static VerletRopeMesh AddMesh(VerletRopeSimulated rope)
    {
        var mesh = new VerletRopeMesh { UseVisibleOnScreenNotifier = false };
        rope.AddChild(mesh);
        return mesh;
    }

    private static void ClearSurface(VerletRopeMesh mesh)
    {
        var arrayMesh = (ArrayMesh)mesh.Mesh;
        arrayMesh.ClearSurfaces();
    }

    private static int GetVertexCount(VerletRopeMesh mesh)
    {
        var arrayMesh = (ArrayMesh)mesh.Mesh;
        var surfaceArrays = arrayMesh.SurfaceGetArrays(0);
        return surfaceArrays[(int)Mesh.ArrayType.Vertex].AsVector3Array().Length;
    }

    private static int GetIndexCount(VerletRopeMesh mesh)
    {
        var arrayMesh = (ArrayMesh)mesh.Mesh;
        var surfaceArrays = arrayMesh.SurfaceGetArrays(0);
        return surfaceArrays[(int)Mesh.ArrayType.Index].AsInt32Array().Length;
    }

    private static int CountDegenerateTriangles(VerletRopeMesh mesh)
    {
        var arrayMesh = (ArrayMesh)mesh.Mesh;
        var surfaceArrays = arrayMesh.SurfaceGetArrays(0);
        var vertices = surfaceArrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var indices = surfaceArrays[(int)Mesh.ArrayType.Index].AsInt32Array();
        var degenerateCount = 0;

        for (var i = 0; i < indices.Length; i += 3)
        {
            var a = vertices[indices[i]];
            var b = vertices[indices[i + 1]];
            var c = vertices[indices[i + 2]];
            if ((b - a).Cross(c - a).LengthSquared() < 0.000000000001f)
            {
                degenerateCount++;
            }
        }

        return degenerateCount;
    }

    private static void AssertMaterialAttributes(VerletRopeMesh mesh)
    {
        var arrayMesh = (ArrayMesh)mesh.Mesh;
        var surfaceArrays = arrayMesh.SurfaceGetArrays(0);
        var vertices = surfaceArrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var normals = surfaceArrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        var uvs = surfaceArrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
        var tangents = surfaceArrays[(int)Mesh.ArrayType.Tangent].AsFloat32Array();
        var indices = surfaceArrays[(int)Mesh.ArrayType.Index].AsInt32Array();

        AssertThat(normals.Length).IsEqual(vertices.Length);
        AssertThat(uvs.Length).IsEqual(vertices.Length);
        AssertThat(tangents.Length).IsEqual(vertices.Length * 4);
        AssertThat(indices.Length).IsGreater(0);
        AssertThat(indices.Length % 3).IsEqual(0);

        for (var i = 0; i < vertices.Length; i++)
        {
            AssertThat(normals[i].LengthSquared()).AppendFailureMessage($"normal {i} is not unit length").IsEqualApprox(1.0f, 0.0001f);
            AssertThat(new Vector3(tangents[i * 4], tangents[(i * 4) + 1], tangents[(i * 4) + 2]).LengthSquared()).AppendFailureMessage($"tangent {i} is not unit length").IsEqualApprox(1.0f, 0.0001f);
            AssertThat(Mathf.Abs(tangents[(i * 4) + 3])).IsEqualApprox(1.0f, 0.0001f);
            AssertThat(uvs[i].X is >= 0.0f and <= 1.0f && uvs[i].Y is >= 0.0f and <= 1.0f).AppendFailureMessage($"uv {i} is outside the unit square").IsTrue();
        }

        for (var i = 0; i < indices.Length; i++)
        {
            AssertThat(indices[i] >= 0 && indices[i] < vertices.Length).AppendFailureMessage($"index {i} is outside the vertex array").IsTrue();
        }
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

    private static RopeParticleData CreateOffsetParticles(int count)
    {
        var positions = new List<Vector3>();

        for (var i = 0; i < count; i++)
        {
            positions.Add(new Vector3(1.0f, -0.25f * i, 0.0f));
        }

        return RopeParticleData.GenerateParticleData(positions);
    }

    private static RopeParticleData CreateGroundedHorizontalParticles(int count)
    {
        var positions = new List<Vector3>();

        for (var i = 0; i < count; i++)
        {
            positions.Add(new Vector3(1.0f + (0.25f * i), 0.0f, 1.0f));
        }

        return RopeParticleData.GenerateParticleData(positions);
    }

    private static void SetSupportNormal(RopeParticleData particles, Vector3 normal)
    {
        for (var i = 0; i < particles.Count; i++)
        {
            particles[i].ContactNormal = normal;
        }
    }

    private static RopeParticleData CreateCurvedParticles()
    {
        var positions = new List<Vector3>();

        for (var i = 0; i < 8; i++)
        {
            var angle = 0.6f * i;
            positions.Add(new Vector3(1.0f + (0.15f * Mathf.Cos(angle)), -0.2f * i, 0.15f * Mathf.Sin(angle)));
        }

        return RopeParticleData.GenerateParticleData(positions);
    }

    private static RopeParticleData CreateBentParticles()
    {
        var positions = new List<Vector3>();

        for (var i = 0; i < 8; i++)
        {
            var angle = 1.0f * i;
            positions.Add(new Vector3(1.0f + (0.3f * Mathf.Cos(angle)), 1.0f + (0.3f * Mathf.Sin(angle)), 2.0f));
        }

        return RopeParticleData.GenerateParticleData(positions);
    }

    private static RopeParticleData CreateFarStraightParticles(int count)
    {
        var positions = new List<Vector3>();

        for (var i = 0; i < count; i++)
        {
            positions.Add(new Vector3(1.0f + (0.25f * i), 0.0f, 10.0f));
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
