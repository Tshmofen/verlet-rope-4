using Godot;
using System;
using System.Reflection;
using VerletRope4.Utility;

namespace VerletRope4.Benchmark.Report.Output;

/// <summary> The engine, machine and build a report was measured on, which both the text report and its JSON line name. </summary>
public static class RopeBenchmarkEnvironment
{
#if DEBUG
    private const string BuildFlavor = "Debug Build";
#else
    private const string BuildFlavor = "Release Build";
#endif
#if TOOLS
    private const string EditorFlavor = " | editor code";
#else
    private const string EditorFlavor = string.Empty;
#endif

    private const string AddonPath = "res://addons/verlet_rope_4/plugin.cfg";

    private static readonly string AddonVersionValue = ReadAddonVersion();
    private static readonly string CommitValue = ReadCommit();

    public static string Build => BuildFlavor + EditorFlavor;

    public static string Version => Engine.GetVersionInfo()["string"].AsString();

    public static string Os => OS.GetName();

    public static string Cpu => OS.GetProcessorName();

    public static bool IsHeadless => NodeUtility.IsHeadless;

    /// <summary> Version the installed addon declares in its plugin.cfg, or <c>unknown</c> when that file cannot be read. </summary>
    public static string AddonVersion => AddonVersionValue;

    /// <summary> Commit the assembly was built from, or <c>unknown</c> when the build carries no source revision. </summary>
    public static string Commit => CommitValue;

    /// <summary> Rendering method the engine runs with, such as <c>forward_plus</c> or <c>gl_compatibility</c>. </summary>
    public static string Renderer => RenderingServer.GetCurrentRenderingMethod();

    /// <summary> Video adapter the engine runs on, or <c>unavailable</c> when a headless run reports none. </summary>
    public static string Gpu
    {
        get
        {
            var adapter = RenderingServer.GetVideoAdapterName();

            return string.IsNullOrEmpty(adapter) ? "unavailable" : adapter;
        }
    }

    /// <summary> Vertical sync mode of the window, or <c>headless</c> when the run has no window. </summary>
    public static string Vsync => NodeUtility.IsHeadless ? "headless" : DisplayServer.WindowGetVsyncMode().ToString();

    /// <summary> Frame rate cap the run was measured under, where zero is uncapped. </summary>
    public static int MaxFps => Engine.MaxFps;

    /// <summary> Size of the window in pixels. </summary>
    public static Vector2I WindowSize => DisplayServer.WindowGetSize();

    private static string ReadAddonVersion()
    {
        var config = new ConfigFile();

        if (config.Load(AddonPath) != Error.Ok)
        {
            return "unknown";
        }

        return config.GetValue("plugin", "version", "unknown").AsString();
    }

    private static string ReadCommit()
    {
        var version = typeof(RopeBenchmarkEnvironment).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        if (string.IsNullOrEmpty(version))
        {
            return "unknown";
        }

        var separator = version.IndexOf('+', StringComparison.Ordinal);

        if (separator < 0 || separator == version.Length - 1)
        {
            return "unknown";
        }

        return version[(separator + 1)..];
    }
}
