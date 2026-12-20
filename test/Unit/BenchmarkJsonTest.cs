using GdUnit4;
using Godot;
using System;
using System.Text.Json.Nodes;
using VerletRope4.Benchmark.Nodes;
using VerletRope4.Benchmark.Report.Json;
using VerletRope4.Benchmark.Report.Output;
using VerletRope4.Tests.Unit.Harness;
using static GdUnit4.Assertions;
// ReSharper disable PossibleNullReferenceException

namespace VerletRope4.Tests.Unit;

/// <summary> JSON window and case objects, including rig blocks and run metadata. </summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class BenchmarkJsonTest
{
    [TestCase]
    public void ACaseObjectCarriesTheRunTheSweepItsMetricsAndItsRig()
    {
        var rig = AutoFree(BenchmarkFixtures.CreateRig());
        var run = BenchmarkFixtures.CreateRun();
        var json = JsonNode.Parse(RopeBenchmarkJson.DescribeCase(BenchmarkFixtures.CreateSummary(), rig, run));

        AssertThat(json["schema"].GetValue<int>()).IsEqual(2);
        AssertThat(json["run"]["addon_version"].GetValue<string>()).IsEqual("1.2.3");
        AssertThat(json["run"]["commit"].GetValue<string>()).IsEqual("0123456789abcdef");
        AssertThat(json["run"]["timestamp_utc"].GetValue<string>()).IsEqual(run.TimestampUtc);
        AssertThat(json["run"]["output"].GetValue<string>()).IsEqual("Sweep");
        AssertThat(json["run"]["headless"].GetValue<bool>()).IsTrue();
        AssertThat(json["run"]["is_profiling"].GetValue<bool>()).IsFalse();
        AssertThat(json["run"]["sample_frames"].GetValue<int>()).IsEqual(10);
        AssertThat(json["run"]["warmup_windows"].GetValue<int>()).IsEqual(0);
        AssertThat(json["run"]["repeats"].GetValue<int>()).IsEqual(1);
        AssertThat(json["run"]["target_tick_ms"].GetValue<double>()).IsEqual(16.667);
        AssertThat(json["run"]["physics_ticks_per_second"].GetValue<int>()).IsEqual(60);
        AssertThat(json["run"]["frame_pacing"].GetValue<string>()).IsEqual("Uncapped");
        AssertThat(json["run"]["vsync"].GetValue<string>()).IsEqual("headless");
        AssertThat(json["run"]["max_fps"].GetValue<int>()).IsEqual(0);
        AssertThat(json["run"]["renderer"].GetValue<string>()).IsEqual("forward_plus");
        AssertThat(json["run"]["gpu"].GetValue<string>()).IsEqual("GPU, Inc.");
        AssertThat(json["run"]["window_width"].GetValue<int>()).IsEqual(1152);
        AssertThat(json["run"]["window_height"].GetValue<int>()).IsEqual(648);
        AssertThat(json["sweep"]["case"].GetValue<int>()).IsEqual(1);
        AssertThat(json["sweep"]["cases"].GetValue<int>()).IsEqual(2);
        AssertThat(json["sweep"]["reports_per_case"].GetValue<int>()).IsEqual(3);
        AssertThat(json["sweep"]["rope_counts"].AsArray().Count).IsEqual(1);
        AssertThat(json["sweep"]["rope_counts"][0].GetValue<int>()).IsEqual(2);
        AssertThat(json["sweep"]["particle_counts"].AsArray().Count).IsEqual(1);
        AssertThat(json["sweep"]["particle_counts"][0].GetValue<int>()).IsEqual(4);
        AssertThat(json["case"]["reports"].GetValue<int>()).IsEqual(3);
        AssertThat(json["case"]["frames"].GetValue<int>()).IsEqual(240);
        AssertThat(json["case"]["ticks"].GetValue<int>()).IsEqual(242);
        AssertThat(json["case"]["seconds"].GetValue<double>()).IsEqual(4.125);
        AssertThat(json["case"]["steps"].GetValue<long>()).IsEqual(14400L);
        AssertThat(json["case"]["step"]["median_us"].GetValue<double>()).IsEqual(123.456);
        AssertThat(json["case"]["step"]["min_us"].GetValue<double>()).IsEqual(101.111);
        AssertThat(json["case"]["step"]["max_us"].GetValue<double>()).IsEqual(151.222);
        AssertThat(json["case"]["step"]["p95_us"].GetValue<double>()).IsEqual(141.333);
        AssertThat(json["case"]["step"]["p99_us"].GetValue<double>()).IsEqual(146.444);
        AssertThat(json["case"]["field"]["median_ms"].GetValue<double>()).IsEqual(0.75);
        AssertThat(json["case"]["field"]["min_ms"].GetValue<double>()).IsEqual(0.511);
        AssertThat(json["case"]["field"]["max_ms"].GetValue<double>()).IsEqual(1.011);
        AssertThat(json["case"]["tick"]["median_ms"].GetValue<double>()).IsEqual(1.5);
        AssertThat(json["case"]["tick"]["min_ms"].GetValue<double>()).IsEqual(0.501);
        AssertThat(json["case"]["tick"]["max_ms"].GetValue<double>()).IsEqual(2.502);
        AssertThat(json["case"]["tick"]["p95_ms"].GetValue<double>()).IsEqual(1.601);
        AssertThat(json["case"]["tick"]["p99_ms"].GetValue<double>()).IsEqual(1.702);
        AssertRig(json["rig"], 2, 4);
    }

    [TestCase]
    public void AWindowObjectCarriesItsWindowItsMetricsAndItsRig()
    {
        var rig = AutoFree(BenchmarkFixtures.CreateRig());
        var report = BenchmarkFixtures.CreateReport(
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
        var json = JsonNode.Parse(RopeBenchmarkJson.Describe(report, rig, BenchmarkFixtures.CreateRun(output: "Run")));

        AssertThat(json["schema"].GetValue<int>()).IsEqual(2);
        AssertThat(json["run"]["output"].GetValue<string>()).IsEqual("Run");
        AssertThat(json["window"]["frames"].GetValue<int>()).IsEqual(120);
        AssertThat(json["window"]["ticks"].GetValue<int>()).IsEqual(120);
        AssertThat(json["window"]["seconds"].GetValue<double>()).IsEqual(2.0);
        AssertThat(json["step"]["mean_us"].GetValue<double>()).IsEqual(100.0);
        AssertThat(json["step"]["p95_us"].GetValue<double>()).IsEqual(150.0);
        AssertThat(json["step"]["steps"].GetValue<long>()).IsEqual(2400L);
        AssertThat(json["field"]["field_ms"].GetValue<double>()).IsEqual(0.4);
        AssertThat(json["tick"]["mean_ms"].GetValue<double>()).IsEqual(1.0);
        AssertThat(json["tick"]["p95_ms"].GetValue<double>()).IsEqual(1.5);
        AssertThat(json["phase_parents"]["Collision"].GetValue<string>()).IsEqual("Constraints");
        AssertThat(json["phase_parents"]["DynamicTracking"].GetValue<string>()).IsEqual("Constraints");
        AssertThat(json["phase_parents"]["Stiff"].GetValue<string>()).IsEqual("Constraints");
        AssertThat(json["phase_parents"]["SelfCollision"].GetValue<string>()).IsEqual("Constraints");
        AssertThat(json["phase_parents"].AsObject().Count).IsEqual(4);
        AssertThat(json["phases_us"]["Stiff"].GetValue<double>()).IsEqual(1.0);
        AssertThat(json["phases_us"]["SelfCollision"].GetValue<double>()).IsEqual(1.0);
        AssertThat(json["phases_us"]["DrawOutsideStep"]).IsNull();
        AssertRig(json["rig"], report.Ropes, report.Particles);
    }

    [TestCase]
    public void TheRunBlockWritesTheProfilingFlagBothWays()
    {
        var rig = AutoFree(BenchmarkFixtures.CreateRig());
        var summary = BenchmarkFixtures.CreateSummary();

        foreach (var isProfiling in new[] { false, true })
        {
            var json = JsonNode.Parse(RopeBenchmarkJson.DescribeCase(summary, rig, BenchmarkFixtures.CreateRun(isProfiling)));

            AssertThat(json["run"]["is_profiling"].GetValue<bool>()).IsEqual(isProfiling);
            AssertThat(json["run"]["headless"].GetValue<bool>()).IsTrue();
        }
    }

    [TestCase]
    public void TheRunInfoReadsTheHudAndEnvironmentItWasMeasuredWith()
    {
        var hud = AutoFree(new RopeBenchmarkHud());
        hud.SampleFrames = 33;
        hud.WarmupWindows = 2;
        hud.Repeats = 4;
        hud.IsProfiling = false;
        hud.IsPrinting = false;
        hud.TargetFrameMilliseconds = 12.5f;
        hud.Output = RopeBenchmarkOutput.Run;
        hud.FramePacing = RopeBenchmarkFramePacing.Uncapped;
        var run = RopeBenchmarkRunInfo.Capture(hud);

        AssertThat(run.AddonVersion).IsEqual(RopeBenchmarkEnvironment.AddonVersion);
        AssertThat(run.Commit).IsEqual(RopeBenchmarkEnvironment.Commit);
        AssertThat(DateTime.TryParse(run.TimestampUtc, out _)).IsTrue();
        AssertThat(run.Output).IsEqual("Run");
        AssertThat(run.IsHeadless).IsEqual(RopeBenchmarkEnvironment.IsHeadless);
        AssertThat(run.IsProfiling).IsFalse();
        AssertThat(run.SampleFrames).IsEqual(33);
        AssertThat(run.WarmupWindows).IsEqual(2);
        AssertThat(run.Repeats).IsEqual(4);
        AssertThat(run.TargetTickMilliseconds).IsEqualApprox(12.5, 0.0001);
        AssertThat(run.PhysicsTicksPerSecond).IsEqual(Engine.PhysicsTicksPerSecond);
        AssertThat(run.Vsync).IsEqual(RopeBenchmarkEnvironment.Vsync);
        AssertThat(run.FramePacing).IsEqual("Uncapped");
        AssertThat(run.MaxFps).IsEqual(RopeBenchmarkEnvironment.MaxFps);
        AssertThat(run.Renderer).IsEqual(RopeBenchmarkEnvironment.Renderer);
        AssertThat(run.Gpu).IsEqual(RopeBenchmarkEnvironment.Gpu);
        AssertThat(run.WindowWidth).IsEqual(RopeBenchmarkEnvironment.WindowSize.X);
        AssertThat(run.WindowHeight).IsEqual(RopeBenchmarkEnvironment.WindowSize.Y);

        hud.IsProfiling = true;
        hud.TargetFrameMilliseconds = 0.0f;
        var compare = RopeBenchmarkRunInfo.Capture(hud, "Compare");

        AssertThat(compare.Output).IsEqual("Compare");
        AssertThat(compare.IsProfiling).IsTrue();
        AssertThat(compare.TargetTickMilliseconds).IsEqualApprox(1000.0 / Math.Max(1, Engine.PhysicsTicksPerSecond), 0.0001);
    }

    #region Utility

    /// <summary> Every rig field the JSON block has to carry, read off the non-default fixture rig. </summary>
    private static void AssertRig(JsonNode rig, int ropes, int particles)
    {
        AssertThat(rig["ropes"].GetValue<int>()).IsEqual(ropes);
        AssertThat(rig["particles"].GetValue<int>()).IsEqual(particles);
        AssertThat(rig["width"].GetValue<double>()).IsEqual(12.5);
        AssertThat(rig["depth"].GetValue<double>()).IsEqual(13.5);
        AssertThat(rig["padding"].GetValue<double>()).IsEqual(0.5);
        AssertThat(rig["anchor"].GetValue<double>()).IsEqual(2.5);
        AssertThat(rig["gap"].GetValue<double>()).IsEqual(0.8);
        AssertThat(rig["rope_width"].GetValue<double>()).IsEqual(0.12);
        AssertThat(rig["subdivision_lod_distance"].GetValue<double>()).IsEqual(9.5);
        AssertThat(rig["rope_texture"].GetValue<bool>()).IsTrue();
        AssertThat(rig["mesh"].GetValue<string>()).IsEqual("Tube");
        AssertThat(rig["render"].GetValue<string>()).IsEqual("Process");
        AssertThat(rig["collision"].GetValue<string>()).IsEqual("None");
        AssertThat(rig["collision_type"].GetValue<string>()).IsEqual("All");
        AssertThat(rig["self_collision"].GetValue<bool>()).IsTrue();
        AssertThat(rig["radius"].GetValue<double>()).IsEqual(0.2);
        AssertThat(rig["stiffness"].GetValue<double>()).IsEqual(0.6);
        AssertThat(rig["passes"].GetValue<int>()).IsEqual(3);
        AssertThat(rig["damping"].GetValue<double>()).IsEqual(1.5);
        AssertThat(rig["length"].GetValue<double>()).IsEqual(4.5);
        AssertThat(rig["box_size"].GetValue<double>()).IsEqual(0.7);
        AssertThat(rig["preprocess"].GetValue<int>()).IsEqual(25);
        AssertThat(rig["dynamic_bodies"].GetValue<int>()).IsEqual(3);
        AssertThat(rig["max_hits"].GetValue<int>()).IsEqual(5);
        AssertThat(rig["simulation_behavior"].GetValue<string>()).IsEqual("Editor");
        AssertThat(rig["visible_on_screen_notifier"].GetValue<bool>()).IsFalse();
        AssertThat(rig["disabled_when_invisible"].GetValue<bool>()).IsFalse();
    }

    #endregion
}
