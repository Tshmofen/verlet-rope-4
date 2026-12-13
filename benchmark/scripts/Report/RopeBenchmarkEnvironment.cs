using Godot;
using VerletRope4.Utility;

namespace VerletRope4.Benchmark.Report;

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

    public static string Build => BuildFlavor + EditorFlavor;

    public static string Version => Engine.GetVersionInfo()["string"].AsString();

    public static string Os => OS.GetName();

    public static string Cpu => OS.GetProcessorName();

    public static bool IsHeadless => NodeUtility.IsHeadless;
}
