using GdUnit4;
using Godot;
using System;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using VerletRope4.Benchmark.Measurement;
using VerletRope4.Benchmark.Nodes;
using VerletRope4.Benchmark.Panel;
using VerletRope4.Benchmark.Report;
using VerletRope4.Data;
using VerletRope4.Profiling;
using static GdUnit4.Assertions;

namespace VerletRope4.Tests.Unit;

/// <summary> The count lists, the write paths, the CSV row and the JSON object a sweep result is written as. </summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class BenchmarkOutputTest
{
    [TestCase]
    public void CountsParseWithinTheirRange()
    {
        AssertThat(RopeBenchmarkCounts.TryParse("8, 16, 32", 1, 200, out var counts)).IsTrue();

        AssertThat(counts.Length).IsEqual(3);
        AssertThat(counts[0]).IsEqual(8);
        AssertThat(counts[1]).IsEqual(16);
        AssertThat(counts[2]).IsEqual(32);
    }

    [TestCase]
    public void ACountOutsideTheRangeIsRejected()
    {
        AssertThat(RopeBenchmarkCounts.TryParse("0", 1, 200, out _)).IsFalse();
        AssertThat(RopeBenchmarkCounts.TryParse("201", 1, 200, out _)).IsFalse();
        AssertThat(RopeBenchmarkCounts.TryParse("a", 1, 200, out _)).IsFalse();
        AssertThat(RopeBenchmarkCounts.TryParse(null, 1, 200, out _)).IsFalse();
    }

    [TestCase]
    public void NullCountsAreNotUsable()
    {
        AssertThat(RopeBenchmarkCounts.IsUsable(null, 1, 200)).IsFalse();
        AssertThat(RopeBenchmarkCounts.Describe(null)).IsEmpty();
    }

    [TestCase]
    public void TheHighestCountOfTheRangeIsUsable()
    {
        AssertThat(RopeBenchmarkCounts.IsUsable([200], 1, 200)).IsTrue();
    }

    [TestCase]
    public void AResourcePathIsTriedAgainAtItsUserCopy()
    {
        var candidates = RopeBenchmarkFile.Candidates("res://.temp/x.json");

        AssertThat(candidates.Length).IsEqual(2);
        AssertThat(candidates[0]).IsEqual("res://.temp/x.json");
        AssertThat(candidates[1]).IsEqual("user://.temp/x.json");
    }

    [TestCase]
    public void AUserPathIsItsOwnOnlyCandidate()
    {
        AssertThat(RopeBenchmarkFile.Candidates("user://.temp/x.json").Length).IsEqual(1);
    }

    [TestCase]
    public void AnEmptyPathHasNoCandidate()
    {
        AssertThat(RopeBenchmarkFile.Candidates(string.Empty).Length).IsEqual(0);
    }

    [TestCase]
    public void TheFourConstraintPhasesShareOneGroup()
    {
        foreach (var phase in RopeBenchmarkPhaseInfo.Constraints)
        {
            AssertThat(RopeBenchmarkPhaseInfo.ParentName(phase)).IsEqual("Constraints");
        }
    }

    [TestCase]
    public void APhaseThatIsItsOwnRowHasNoGroup()
    {
        AssertThat(RopeBenchmarkPhaseInfo.ParentName(RopePhase.Total)).IsEmpty();
        AssertThat(RopeBenchmarkPhaseInfo.ParentName(RopePhase.Forces)).IsEmpty();
        AssertThat(RopeBenchmarkPhaseInfo.ParentName(RopePhase.Verlet)).IsEmpty();
        AssertThat(RopeBenchmarkPhaseInfo.ParentName(RopePhase.Draw)).IsEmpty();
    }

    [TestCase]
    public void AFoldedCaseSumsWhatItsReportsCounted()
    {
        var summary = FoldCase();

        AssertThat(summary.Reports).IsEqual(2);
        AssertThat(summary.Frames).IsEqual(30);
        AssertThat(summary.Ticks).IsEqual(24);
        AssertThat(summary.Steps).IsEqual(240L);
        AssertThat(summary.Seconds).IsEqualApprox(1.2, 0.000001);
    }

    [TestCase]
    public void AFoldedCaseMediansTheStatisticsOfItsWindows()
    {
        var summary = FoldCase();

        AssertThat(summary.Step.Median).IsEqualApprox(150.0, 0.0001);
        AssertThat(summary.Step.Min).IsEqualApprox(100.0, 0.0001);
        AssertThat(summary.Step.Max).IsEqualApprox(200.0, 0.0001);
        AssertThat(summary.Step.P95).IsEqualApprox(200.0, 0.0001);
        AssertThat(summary.Step.P99).IsEqualApprox(230.0, 0.0001);

        AssertThat(summary.Field.Median).IsEqualApprox(0.5, 0.0001);
        AssertThat(summary.Field.Min).IsEqualApprox(0.4, 0.0001);
        AssertThat(summary.Field.Max).IsEqualApprox(0.6, 0.0001);
        AssertThat(summary.Field.P95).IsEqual(0.0);
        AssertThat(summary.Field.P99).IsEqual(0.0);

        AssertThat(summary.Tick.Median).IsEqualApprox(1.5, 0.0001);
        AssertThat(summary.Tick.Min).IsEqualApprox(1.0, 0.0001);
        AssertThat(summary.Tick.Max).IsEqualApprox(2.0, 0.0001);
        AssertThat(summary.Tick.P95).IsEqualApprox(2.0, 0.0001);
        AssertThat(summary.Tick.P99).IsEqualApprox(2.3, 0.0001);
    }

    [TestCase]
    public void AFoldedCaseCopiesItsCountsAndKeepsOneReport()
    {
        var summary = FoldCase();

        AssertThat(summary.Ropes).IsEqual(2);
        AssertThat(summary.Particles).IsEqual(4);
        AssertThat(summary.RopeCounts.Length).IsEqual(1);
        AssertThat(summary.RopeCounts[0]).IsEqual(2);
        AssertThat(summary.ParticleCounts.Length).IsEqual(1);
        AssertThat(summary.ParticleCounts[0]).IsEqual(4);
        AssertThat(summary.ReportsPerCase).IsEqual(1);
    }

    [TestCase]
    public void TheCsvNamesEveryCellItWrites()
    {
        AssertThat(RopeBenchmarkCsv.Columns.Length).IsEqual(21);
        AssertThat(RopeBenchmarkCsv.Header.Split(',').Length).IsEqual(21);
        AssertThat(RopeBenchmarkCsv.Header.Contains(' ')).IsFalse();
        AssertThat(RopeBenchmarkCsv.ConfigColumns.Length).IsEqual(48);
        AssertThat(RopeBenchmarkCsv.ConfigHeader.Split(',').Length).IsEqual(48);
        AssertThat(RopeBenchmarkCsv.ConfigHeader.Contains(' ')).IsFalse();
        AssertThat(RopeBenchmarkCsv.CompactHeader.Split(',').Length).IsEqual(8);
    }

    [TestCase]
    public void TheReportHeaderLeadsWithTheAddonVersionAndBuildCommit()
    {
        var header = RopeBenchmarkReportText.ComposePlaceholder(1)[0].Plain;
        var commit = RopeBenchmarkEnvironment.Commit;
        var shortCommit = commit.Length > 7 ? commit[..7] : commit;

        AssertThat(header.StartsWith(
            $"VerletRope {RopeBenchmarkEnvironment.AddonVersion} ({shortCommit}) benchmark | "
            + $"Godot {RopeBenchmarkEnvironment.Version} | {RopeBenchmarkEnvironment.Os}",
            StringComparison.Ordinal
        )).IsTrue();
    }

    [TestCase]
    public void ACaseRowCarriesItsIdentityAndMetrics()
    {
        var row = RopeBenchmarkCsv.Row(CreateSummary());

        AssertThat(row.Contains("123.456")).IsTrue();
        AssertThat(row.Contains("Sweep")).IsFalse();
    }

    [TestCase]
    public void AConfigurationRowCarriesTheRunTheSweepAndTheRig()
    {
        var row = RopeBenchmarkCsv.ConfigRow(CreateSummary(), CreateRun(), null);

        AssertThat(row.Contains("Sweep")).IsTrue();
        AssertThat(row.Contains("0123456789abcdef")).IsTrue();
        AssertThat(row.Contains("\"GPU, Inc.\"")).IsTrue();
    }

    [TestCase]
    public void EveryRowNamesEveryColumnItWrites()
    {
        var caseRow = RopeBenchmarkCsv.Row(CreateSummary());
        var configRow = RopeBenchmarkCsv.ConfigRow(CreateSummary(), CreateRun("GPU"), null);

        AssertThat(caseRow.Split(',').Length).IsEqual(RopeBenchmarkCsv.Columns.Length);
        AssertThat(configRow.Split(',').Length).IsEqual(RopeBenchmarkCsv.ConfigColumns.Length);
    }

    [TestCase]
    public void AConfigurationSidecarSitsBesideTheCaseCsv()
    {
        AssertThat(RopeBenchmarkCsv.ConfigPath("res://.temp/x.csv")).IsEqual("res://.temp/x-config.csv");
        AssertThat(RopeBenchmarkCsv.ConfigPath("user://.temp/x.csv")).IsEqual("user://.temp/x-config.csv");
        AssertThat(RopeBenchmarkCsv.ConfigPath(string.Empty)).IsEmpty();
    }

    [TestCase]
    public void TheCompactRowHoldsOneCellPerConsoleColumn()
    {
        AssertThat(RopeBenchmarkCsv.CompactRow(CreateSummary()).Split(',').Length).IsEqual(8);
    }

    [TestCase]
    public void ACaseObjectCarriesTheRunTheSweepAndItsMetrics()
    {
        var json = JsonNode.Parse(RopeBenchmarkJson.DescribeCase(CreateSummary(), null, CreateRun()));

        AssertThat(json["schema"].GetValue<int>()).IsEqual(2);
        AssertThat(json["run"]["addon_version"].GetValue<string>()).IsEqual("1.2.3");
        AssertThat(json["run"]["commit"].GetValue<string>()).IsEqual("0123456789abcdef");
        AssertThat(json["run"]["frame_pacing"].GetValue<string>()).IsEqual("Uncapped");
        AssertThat(json["run"]["sample_frames"].GetValue<int>()).IsEqual(10);
        AssertThat(json["sweep"]["reports_per_case"].GetValue<int>()).IsEqual(2);
        AssertThat(json["case"]["reports"].GetValue<int>()).IsEqual(2);
        AssertThat(json["case"]["step"]["median_us"].GetValue<double>()).IsEqualApprox(123.456, 0.0001);
        AssertThat(json["case"]["field"]["median_ms"].GetValue<double>()).IsEqualApprox(0.75, 0.0001);
        AssertThat(json["case"]["tick"]["p95_ms"].GetValue<double>()).IsEqualApprox(1.25, 0.0001);
        AssertThat(json["rig"].AsObject().Count).IsEqual(0);
    }

    [TestCase]
    public void AWindowObjectCarriesItsWindowAndTheGroupOfEveryPhase()
    {
        var report = CreateReport(
            frames: 120,
            ticks: 120,
            steps: 2400,
            seconds: 2.0,
            fieldMilliseconds: 0.4,
            stepMean: 100.0,
            stepP95: 150.0,
            stepP99: 180.0,
            tickMean: 1.0,
            tickP95: 1.5,
            tickP99: 1.8);
        var json = JsonNode.Parse(RopeBenchmarkJson.Describe(report, null, CreateRun()));

        AssertThat(json["schema"].GetValue<int>()).IsEqual(2);
        AssertThat(json["run"]["output"].GetValue<string>()).IsEqual("Sweep");
        AssertThat(json["window"]["frames"].GetValue<int>()).IsEqual(120);
        AssertThat(json["phase_parents"]["Collision"].GetValue<string>()).IsEqual("Constraints");
    }

    [TestCase]
    public void TheJsonFileKeepsTheArrayItsElementsAreAddedTo()
    {
        var path = $"user://.temp/verlet-rope-benchmark-{Guid.NewGuid():N}.json";

        try
        {
            using (var file = new RopeBenchmarkJsonFile())
            {
                AssertThat(file.Open(path)).IsTrue();
                file.Append(new JsonObject { ["case"] = 1 }.ToJsonString());
                file.Append(new JsonObject { ["case"] = 2 }.ToJsonString());
            }

            var array = JsonNode.Parse(FileAccess.GetFileAsString(path)).AsArray();

            AssertThat(array.Count).IsEqual(2);
            AssertThat(array[0]["case"].GetValue<int>()).IsEqual(1);
            AssertThat(array[1]["case"].GetValue<int>()).IsEqual(2);
        }
        finally
        {
            if (FileAccess.FileExists(path))
            {
                DirAccess.RemoveAbsolute(path);
            }
        }
    }

    [TestCase]
    public void APausedJsonFileResumesAtItsExistingTail()
    {
        var path = $"user://.temp/verlet-rope-benchmark-{Guid.NewGuid():N}.json";

        try
        {
            using (var file = new RopeBenchmarkJsonFile())
            {
                AssertThat(file.Open(path)).IsTrue();
                file.Append(new JsonObject { ["case"] = 1 }.ToJsonString());
                file.Pause();
                AssertThat(file.IsOpen).IsFalse();
                AssertThat(file.IsPaused).IsTrue();
                AssertThat(file.Resume()).IsTrue();
                file.Append(new JsonObject { ["case"] = 2 }.ToJsonString());
            }

            var array = JsonNode.Parse(FileAccess.GetFileAsString(path)).AsArray();

            AssertThat(array.Count).IsEqual(2);
            AssertThat(array[0]["case"].GetValue<int>()).IsEqual(1);
            AssertThat(array[1]["case"].GetValue<int>()).IsEqual(2);
        }
        finally
        {
            if (FileAccess.FileExists(path))
            {
                DirAccess.RemoveAbsolute(path);
            }
        }
    }

    [TestCase]
    public void APausedJsonFileDoesNotTruncateAFileThatChangedBeforeItResumes()
    {
        var path = $"user://.temp/verlet-rope-benchmark-{Guid.NewGuid():N}.json";

        try
        {
            using (var file = new RopeBenchmarkJsonFile())
            {
                AssertThat(file.Open(path)).IsTrue();
                file.Append(new JsonObject { ["case"] = 1 }.ToJsonString());
                file.Pause();
                var changed = new string('x', FileAccess.GetFileAsString(path).Length);

                using (var replacement = FileAccess.Open(path, FileAccess.ModeFlags.Write))
                {
                    replacement.StoreString(changed);
                }

                AssertThat(file.Resume()).IsFalse();
                AssertThat(FileAccess.GetFileAsString(path)).IsEqual(changed);
            }
        }
        finally
        {
            if (FileAccess.FileExists(path))
            {
                DirAccess.RemoveAbsolute(path);
            }
        }
    }

    [TestCase]
    public void PathsThatMayShareAFileCollideWithinTheirFallbacks()
    {
        AssertThat(RopeBenchmarkFile.Collides("res://.temp/result.json", "user://.temp/result.json")).IsTrue();
        AssertThat(RopeBenchmarkFile.Collides("res://.temp/./result.json", "res://.temp/result.json")).IsTrue();
        AssertThat(RopeBenchmarkFile.Collides("res://.temp/result.json", "res://.temp/other.json")).IsFalse();
        AssertThat(RopeBenchmarkFile.Collides(string.Empty, "user://.temp/result.json")).IsFalse();
        AssertThat(RopeBenchmarkFile.Collides("res://.temp/result.json", string.Empty)).IsFalse();

        var sameName = RopeBenchmarkFile.Collides("res://.temp/Result.json", "res://.temp/result.json");
        AssertThat(sameName).IsEqual(OperatingSystem.IsWindows());
    }

    [TestCase]
    public async Task SettingsWithoutASweepKeepsItsStatusAndActionsUsable()
    {
        var root = new Node { Name = "Benchmark" };
        root.AddChild(new RopeBenchmarkRig { Name = "Ropes" });
        root.AddChild(new RopeBenchmarkHud { Name = "Hud" });
        root.AddChild(new RopeBenchmarkRunner { Name = "Runner" });
        root.AddChild(new RopeBenchmarkSettings { Name = "Settings" });
        var runner = root.GetNode<RopeBenchmarkRunner>("Runner");

        ISceneRunner.Load(root);
        await root.ToSignal(root.GetTree(), SceneTree.SignalName.ProcessFrame);

        var status = root.GetNode<Label>("Settings/Panel/Window/Footer/Status");
        var sweepButton = root.GetNode<Button>("Settings/Panel/Window/Footer/Actions/Sweep");
        var compareButton = root.GetNode<Button>("Settings/Panel/Window/Footer/Compare/Compare");

        AssertThat(status.Text).IsEqual("Sweep node not connected");
        AssertThat(sweepButton.Disabled).IsTrue();
        AssertThat(compareButton.Disabled).IsTrue();

        runner.CaptureBaseline();

        AssertThat(status.Text).IsEqual("Baseline set | Sweep node not connected");
        AssertThat(compareButton.Disabled).IsFalse();
    }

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
    public void ARigSnapshotWritesBackTheSettingsItCaptured()
    {
        var rig = AutoFree(new RopeBenchmarkRig());
        rig.FieldWidth = 12.5f;
        rig.FieldDepth = 13.5f;
        rig.FieldPadding = 0.5f;
        rig.AnchorHeight = 2.5f;
        rig.AnchorGap = 0.8f;
        rig.PreprocessIterations = 25;
        rig.RopeLength = 4.5f;
        rig.RopeWidth = 0.12f;
        rig.MeshType = RopeMeshType.Tube;
        rig.StiffnessIterations = 3;
        rig.Stiffness = 0.6f;
        rig.DampingFactor = 1.5f;
        rig.RenderMode = RopeRenderMode.Process;
        rig.IsSelfColliding = true;
        rig.SelfCollisionRadius = 0.2f;
        rig.CollisionBehavior = RopeCollisionBehavior.None;
        rig.CollisionType = RopeCollisionType.All;
        rig.MaxDynamicCollisions = 5;
        rig.DynamicBodyCount = 3;
        rig.DynamicBodySize = 0.7f;

        var expected = RopeBenchmarkRigSnapshot.Capture(rig);
        rig.FieldWidth = 20.0f;
        rig.MeshType = RopeMeshType.Ribbon;
        rig.RopeWidth = 0.07f;
        rig.DynamicBodyCount = 0;
        expected.Apply(rig);

        var actual = RopeBenchmarkRigSnapshot.Capture(rig);

        AssertThat(actual.FieldWidth).IsEqual(expected.FieldWidth);
        AssertThat(actual.FieldDepth).IsEqual(expected.FieldDepth);
        AssertThat(actual.FieldPadding).IsEqual(expected.FieldPadding);
        AssertThat(actual.AnchorHeight).IsEqual(expected.AnchorHeight);
        AssertThat(actual.AnchorGap).IsEqual(expected.AnchorGap);
        AssertThat(actual.FieldWidth).IsEqual(12.5f);
        AssertThat(actual.Mesh).IsEqual(RopeMeshType.Tube);
        AssertThat(actual.Render).IsEqual(RopeRenderMode.Process);
        AssertThat(actual.Collision).IsEqual(RopeCollisionBehavior.None);
        AssertThat(actual.CollisionType).IsEqual(RopeCollisionType.All);
        AssertThat(actual.IsSelfColliding).IsTrue();
        AssertThat(actual.SelfCollisionRadius).IsEqual(0.2f);
        AssertThat(actual.Stiffness).IsEqual(0.6f);
        AssertThat(actual.StiffnessIterations).IsEqual(3);
        AssertThat(actual.DampingFactor).IsEqual(1.5f);
        AssertThat(actual.Preprocess).IsEqual(25);
        AssertThat(actual.Length).IsEqual(4.5f);
        AssertThat(actual.RopeWidth).IsEqual(0.12f);
        AssertThat(actual.BoxSize).IsEqual(0.7f);
        AssertThat(actual.DynamicBodies).IsEqual(3);
        AssertThat(actual.MaxDynamicCollisions).IsEqual(5);
    }

    #region Utility

    /// <summary> Two windows of one case, whose means, tails and counts every folded value can be read off. </summary>
    private static RopeBenchmarkCaseSummary FoldCase()
    {
        return RopeBenchmarkCaseSummary.Create(
            [
                CreateReport(
                    frames: 10,
                    ticks: 8,
                    steps: 80,
                    seconds: 0.5,
                    fieldMilliseconds: 0.4,
                    stepMean: 100.0,
                    stepP95: 150.0,
                    stepP99: 180.0,
                    tickMean: 1.0,
                    tickP95: 1.5,
                    tickP99: 1.8),
                CreateReport(
                    frames: 20,
                    ticks: 16,
                    steps: 160,
                    seconds: 0.7,
                    fieldMilliseconds: 0.6,
                    stepMean: 200.0,
                    stepP95: 250.0,
                    stepP99: 280.0,
                    tickMean: 2.0,
                    tickP95: 2.5,
                    tickP99: 2.8)
            ],
            ropes: 2,
            particles: 4,
            caseNumber: 1,
            totalCases: 2,
            ropeCounts: [2],
            particleCounts: [4],
            reportsPerCase: 0);
    }

    /// <summary> One window's report, with the statistics a case folds and the phase table every report carries. </summary>
    private static RopeBenchmarkReport CreateReport(
        int frames,
        int ticks,
        long steps,
        double seconds,
        double fieldMilliseconds,
        double stepMean,
        double stepP95,
        double stepP99,
        double tickMean,
        double tickP95,
        double tickP99)
    {
        return new RopeBenchmarkReport
        {
            Frames = frames,
            Ticks = ticks,
            Seconds = seconds,
            Steps = steps,
            FieldMillisecondsPerTick = fieldMilliseconds,
            Frame = new RopeBenchmarkSpread { Mean = 16.0, P50 = 16.0, P95 = 17.0, P99 = 18.0, Samples = frames },
            Step = new RopeBenchmarkSpread { Mean = stepMean, P50 = stepMean, P95 = stepP95, P99 = stepP99, Samples = (int)steps },
            Tick = new RopeBenchmarkSpread { Mean = tickMean, P50 = tickMean, P95 = tickP95, P99 = tickP99, Samples = ticks },
            PhaseMicroseconds = RopeBenchmarkPhaseInfo.All.ToDictionary(phase => phase, _ => 1.0)
        };
    }

    /// <summary> One folded case, with a distinct number in every metric the row and the object print. </summary>
    private static RopeBenchmarkCaseSummary CreateSummary()
    {
        return new RopeBenchmarkCaseSummary
        {
            Ropes = 2,
            Particles = 4,
            Reports = 2,
            Frames = 240,
            Ticks = 240,
            Seconds = 4.0,
            Steps = 14400,
            Step = new RopeBenchmarkCaseMetric { Median = 123.456, Min = 100.0, Max = 150.0, P95 = 140.0, P99 = 145.0 },
            Field = new RopeBenchmarkCaseMetric { Median = 0.75, Min = 0.5, Max = 1.0 },
            Tick = new RopeBenchmarkCaseMetric { Median = 1.5, Min = 1.0, Max = 2.0, P95 = 1.25, P99 = 1.75 },
            CaseNumber = 1,
            TotalCases = 2,
            ReportsPerCase = 2,
            RopeCounts = [2],
            ParticleCounts = [4]
        };
    }

    /// <summary> The run both outputs of a case name, with a GPU string that needs a quoted CSV cell. </summary>
    private static RopeBenchmarkRunInfo CreateRun(string gpu = "GPU, Inc.")
    {
        return new RopeBenchmarkRunInfo
        {
            AddonVersion = "1.2.3",
            Commit = "0123456789abcdef",
            TimestampUtc = "2026-01-01T00:00:00.0000000Z",
            Output = "Sweep",
            IsHeadless = true,
            SampleFrames = 10,
            WarmupWindows = 0,
            Repeats = 1,
            TargetTickMilliseconds = 16.667,
            PhysicsTicksPerSecond = 60,
            Vsync = "headless",
            FramePacing = "Uncapped",
            MaxFps = 0,
            Renderer = "forward_plus",
            Gpu = gpu,
            WindowWidth = 1152,
            WindowHeight = 648
        };
    }

    #endregion
}
