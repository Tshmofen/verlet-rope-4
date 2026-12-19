using Godot;
using System;
using System.Globalization;
using VerletRope4.Benchmark.Nodes;

namespace VerletRope4.Benchmark.Report.Output;

/// <summary> The run and the machine one report was measured on, which every JSON element and the one-row configuration sidecar carry so two runs can be compared. </summary>
public sealed class RopeBenchmarkRunInfo
{
    /// <summary> Version the installed addon declares in its plugin.cfg, or <c>unknown</c> when that file cannot be read. </summary>
    public string AddonVersion { get; init; }

    /// <summary> Commit the benchmark assembly was built from, or <c>unknown</c> when the build carries no source revision. </summary>
    public string Commit { get; init; }

    /// <summary> When the run was captured, as the round-trip UTC form of <see cref="DateTime"/> carries. </summary>
    public string TimestampUtc { get; init; }

    /// <summary> What the run writes, which decides whether the result is a JSON array or a CSV row; a comparison records `Compare`. </summary>
    public string Output { get; init; }

    /// <summary> Whether the run has no window, which is what the renderer, the GPU and the vertical sync report. </summary>
    public bool IsHeadless { get; init; }

    /// <summary> Whether the profiler was on for the measured steps, without which every step column reads zero. </summary>
    public bool IsProfiling { get; init; }

    public int SampleFrames { get; init; }

    /// <summary> Windows measured and discarded before the first one that counts. </summary>
    public int WarmupWindows { get; init; }

    /// <summary> Windows the `Repeat` row of a report looks back over, the recent-history length of its median and spread. </summary>
    public int Repeats { get; init; }

    /// <summary> Tick time a report compares the field against, in milliseconds, which follows the physics rate when the HUD sets none. </summary>
    public double TargetTickMilliseconds { get; init; }

    public int PhysicsTicksPerSecond { get; init; }

    /// <summary> Vertical sync mode of the window, or <c>headless</c> when the run has no window. </summary>
    public string Vsync { get; init; }

    /// <summary> Frame pacing the run asked the engine for. </summary>
    public string FramePacing { get; init; }

    /// <summary> Frame rate cap the run was measured under, where zero is uncapped. </summary>
    public int MaxFps { get; init; }

    /// <summary> Rendering method the engine ran with, such as <c>forward_plus</c>. </summary>
    public string Renderer { get; init; }

    /// <summary> Video adapter the engine ran on, or <c>unavailable</c> when a headless run reports none. </summary>
    public string Gpu { get; init; }

    /// <summary> Window width in pixels. </summary>
    public int WindowWidth { get; init; }

    /// <summary> Window height in pixels. </summary>
    public int WindowHeight { get; init; }

    /// <summary> Reads the run settings off <paramref name="hud"/> and the machine off <see cref="RopeBenchmarkEnvironment"/>. </summary>
    public static RopeBenchmarkRunInfo Capture(RopeBenchmarkHud hud)
    {
        return Capture(hud, hud.Output.ToString());
    }

    /// <summary> Reads the run settings off <paramref name="hud"/> and records <paramref name="output"/> as what the run writes. </summary>
    public static RopeBenchmarkRunInfo Capture(RopeBenchmarkHud hud, string output)
    {
        var window = RopeBenchmarkEnvironment.WindowSize;

        return new RopeBenchmarkRunInfo
        {
            AddonVersion = RopeBenchmarkEnvironment.AddonVersion,
            Commit = RopeBenchmarkEnvironment.Commit,
            TimestampUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
            Output = output,
            IsHeadless = RopeBenchmarkEnvironment.IsHeadless,
            IsProfiling = hud.IsProfiling,
            SampleFrames = hud.SampleFrames,
            WarmupWindows = hud.WarmupWindows,
            Repeats = hud.Repeats,
            TargetTickMilliseconds = hud.TargetFrameMilliseconds > 0.0f ? hud.TargetFrameMilliseconds : 1000.0 / Math.Max(1, Engine.PhysicsTicksPerSecond),
            PhysicsTicksPerSecond = Engine.PhysicsTicksPerSecond,
            Vsync = RopeBenchmarkEnvironment.Vsync,
            FramePacing = hud.FramePacing.ToString(),
            MaxFps = RopeBenchmarkEnvironment.MaxFps,
            Renderer = RopeBenchmarkEnvironment.Renderer,
            Gpu = RopeBenchmarkEnvironment.Gpu,
            WindowWidth = window.X,
            WindowHeight = window.Y
        };
    }
}
