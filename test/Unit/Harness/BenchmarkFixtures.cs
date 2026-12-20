using GdUnit4;
using Godot;
using System.Linq;
using System.Threading.Tasks;
using VerletRope4.Benchmark.Measurement.Cases;
using VerletRope4.Benchmark.Measurement.Sampling;
using VerletRope4.Benchmark.Measurement.Statistics;
using VerletRope4.Benchmark.Nodes;
using VerletRope4.Benchmark.Report.Output;
using VerletRope4.Benchmark.Report.Text;
using VerletRope4.Data;
using VerletRope4.Profiling;

namespace VerletRope4.Tests.Unit.Harness;

/// <summary> Non-default benchmark fixtures with distinct values in every field. </summary>
public static class BenchmarkFixtures
{
    /// <summary> A rig whose every setting differs from its export default, so a lost field cannot pass unnoticed. </summary>
    public static RopeBenchmarkRig CreateRig()
    {
        return new RopeBenchmarkRig
        {
            RopeCount = 6,
            SimulationParticles = 9,
            FieldWidth = 12.5f,
            FieldDepth = 13.5f,
            FieldPadding = 0.5f,
            AnchorHeight = 2.5f,
            AnchorGap = 0.8f,
            PreprocessIterations = 25,
            RopeLength = 4.5f,
            RopeWidth = 0.12f,
            SubdivisionLodDistance = 9.5f,
            UseRopeTexture = true,
            MeshType = RopeMeshType.Tube,
            StiffnessIterations = 3,
            Stiffness = 0.6f,
            DampingFactor = 1.5f,
            RenderMode = RopeRenderMode.Process,
            IsSelfColliding = true,
            SelfCollisionRadius = 0.2f,
            CollisionBehavior = RopeCollisionBehavior.None,
            CollisionType = RopeCollisionType.All,
            MaxDynamicCollisions = 5,
            DynamicBodyCount = 3,
            DynamicBodySize = 0.7f
        };
    }

    /// <summary> A run with a GPU name that needs CSV quoting and a parameterized profiling flag. </summary>
    public static RopeBenchmarkRunInfo CreateRun(bool isProfiling = false, string gpu = "GPU, Inc.", string output = "Sweep")
    {
        return new RopeBenchmarkRunInfo
        {
            AddonVersion = "1.2.3",
            Commit = "0123456789abcdef",
            TimestampUtc = "2026-01-01T00:00:00.0000000Z",
            Output = output,
            IsHeadless = true,
            IsProfiling = isProfiling,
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

    /// <summary> A report with the supplied statistics and one microsecond for every phase. </summary>
    public static RopeBenchmarkReport CreateReport(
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
        double tickP99,
        int ropes = 4,
        int particles = 7)
    {
        return new RopeBenchmarkReport
        {
            Frames = frames,
            Ticks = ticks,
            Seconds = seconds,
            Steps = steps,
            FieldMillisecondsPerTick = fieldMilliseconds,
            Ropes = ropes,
            Particles = particles,
            Frame = new RopeBenchmarkSpread { Mean = 16.0, P50 = 16.0, P95 = 17.0, P99 = 18.0, Samples = frames },
            Step = new RopeBenchmarkSpread { Mean = stepMean, P50 = stepMean, P95 = stepP95, P99 = stepP99, Samples = (int)steps },
            Tick = new RopeBenchmarkSpread { Mean = tickMean, P50 = tickMean, P95 = tickP95, P99 = tickP99, Samples = ticks },
            PhaseMicroseconds = RopeBenchmarkPhaseInfo.All.ToDictionary(phase => phase, _ => 1.0)
        };
    }

    /// <summary> A folded case with a distinct value in every metric. </summary>
    public static RopeBenchmarkCaseSummary CreateSummary()
    {
        return new RopeBenchmarkCaseSummary
        {
            Ropes = 2,
            Particles = 4,
            Reports = 3,
            Frames = 240,
            Ticks = 242,
            Seconds = 4.125,
            Steps = 14400,
            Step = new RopeBenchmarkCaseMetric { Median = 123.456, Min = 101.111, Max = 151.222, P95 = 141.333, P99 = 146.444 },
            Field = new RopeBenchmarkCaseMetric { Median = 0.75, Min = 0.511, Max = 1.011 },
            Tick = new RopeBenchmarkCaseMetric { Median = 1.5, Min = 0.501, Max = 2.502, P95 = 1.601, P99 = 1.702 },
            CaseNumber = 1,
            TotalCases = 2,
            ReportsPerCase = 3,
            RopeCounts = [2],
            ParticleCounts = [4]
        };
    }

    /// <summary> Loads the five benchmark nodes under one root and waits for their ready callbacks to finish. </summary>
    public static async Task<Node> LoadBenchmarkAsync(bool withSweep = true, bool withRunner = true)
    {
        var root = new Node { Name = "Benchmark" };

        root.AddChild(new RopeBenchmarkRig { Name = "Ropes" });
        root.AddChild(new RopeBenchmarkHud { Name = "Hud" });
        if (withSweep)
        {
            root.AddChild(new RopeBenchmarkSweep { Name = "Sweep" });
        }

        if (withRunner)
        {
            root.AddChild(new RopeBenchmarkRunner { Name = "Runner" });
        }

        root.AddChild(new RopeBenchmarkSettings { Name = "Settings" });

        ISceneRunner.Load(root);
        await root.ToSignal(root.GetTree(), SceneTree.SignalName.ProcessFrame);

        return root;
    }
}
