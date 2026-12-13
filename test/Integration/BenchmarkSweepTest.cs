using GdUnit4;
using Godot;
using System;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using VerletRope4.Benchmark.Nodes;
using VerletRope4.Benchmark.Report;
using VerletRope4.Tests.Integration.Harness;

namespace VerletRope4.Tests.Integration;

/// <summary> Drives `benchmark`, whose sweep measures one case and writes it as one JSON object and one CSV row. </summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "integration")]
public class BenchmarkSweepTest
{
    /// <summary> Physics frames the sweep is given for its one case, which is a couple of ten-frame windows. </summary>
    private const int SweepFrames = 600;

    /// <summary> Cells the full CSV header carries, which is one per exported setting and one per case metric. </summary>
    private const int HeaderCells = 67;

    [TestCase]
    public async Task TheSweepWritesOneCaseObjectAndOneCsvRow()
    {
        await SceneHarness.RunAsync("res://benchmark/benchmark.tscn", RunSceneAsync);
    }

    #region Utility

    private static async Task RunSceneAsync(Node root, SceneChecks checks)
    {
        var hud = root.GetNode<RopeBenchmarkHud>("Hud");
        var sweep = root.GetNode<RopeBenchmarkSweep>("Sweep");
        var jsonPath = $"user://.temp/verlet-rope-benchmark-sweep-{Guid.NewGuid():N}.json";
        var csvPath = $"user://.temp/verlet-rope-benchmark-sweep-{Guid.NewGuid():N}.csv";

        try
        {
            checks.Check(hud.IsPrinting, "a headless run prints the reports it measures");

            hud.QuitAfterReports = 0;
            hud.IsPrinting = false;
            hud.Output = RopeBenchmarkOutput.Sweep;
            hud.SampleFrames = 10;
            hud.WarmupWindows = 0;
            hud.Repeats = 1;
            hud.JsonPath = jsonPath;
            sweep.CsvPath = csvPath;
            sweep.RopeCounts = [2];
            sweep.ParticleCounts = [4];
            sweep.ReportsPerCase = 1;
            sweep.IsQuittingWhenDone = false;

            sweep.StartSweep();

            var frames = 0;
            while (sweep.IsRunning && frames < SweepFrames)
            {
                await SceneHarness.WaitPhysicsFrames(root, 1);
                frames++;
            }

            checks.Check(!sweep.IsRunning, $"the sweep finishes its one case, it was still running after {frames} physics frames");

            CheckCaseObject(checks, jsonPath);
            CheckCsv(checks, csvPath);
        }
        finally
        {
            Remove(jsonPath);
            Remove(csvPath);
        }
    }

    /// <summary> Reads the JSON array a sweep leaves, which holds the one case object its single case produced. </summary>
    private static void CheckCaseObject(SceneChecks checks, string path)
    {
        checks.Check(FileAccess.FileExists(path), $"the sweep writes its case object to `{path}`");

        var array = JsonNode.Parse(FileAccess.GetFileAsString(path)).AsArray();

        if (array.Count != 1)
        {
            checks.Check(false, $"`{path}` holds the one case object the sweep measured, it holds {array.Count}");
            return;
        }

        var element = array[0];
        var run = element["run"];
        var rig = element["rig"];
        var caseJson = element["case"];
        var sweepJson = element["sweep"];

        var schema = element["schema"].GetValue<int>();
        checks.Check(schema == 2, $"the case object carries schema 2, it carries {schema}");

        var output = run["output"].GetValue<string>();
        checks.Check(output == "Sweep", $"the run records the output it was configured with, it records `{output}`");
        checks.Check(run["headless"].GetValue<bool>(), "the run records that it measured headless");

        var addonVersion = run["addon_version"].GetValue<string>();
        checks.Check(addonVersion.Length > 0 && addonVersion != "unknown", $"the run records the addon version, it records `{addonVersion}`");

        var vsync = run["vsync"].GetValue<string>();
        checks.Check(vsync == "headless", $"the run records the vertical sync of a headless run, it records `{vsync}`");

        var ropes = rig["ropes"].GetValue<int>();
        checks.Check(ropes == 2, $"the case was measured at the two ropes of its grid, it records {ropes}");

        var particles = rig["particles"].GetValue<int>();
        checks.Check(particles == 4, $"the case was measured at the four particles of its grid, it records {particles}");

        var ropeWidth = rig["rope_width"].GetValue<double>();
        checks.Check(ropeWidth > 0.0, $"the rig records the rope width it built, it records {ropeWidth}");

        var reports = caseJson["reports"].GetValue<int>();
        checks.Check(reports == 1, $"the case folded the one report it measures, it folded {reports}");

        var reportsPerCase = sweepJson["reports_per_case"].GetValue<int>();
        checks.Check(reportsPerCase == 1, $"the case records the one report it measures per case, it records {reportsPerCase}");

        var stepMedian = caseJson["step"]["median_us"].GetValue<double>();
        checks.Check(stepMedian > 0.0, $"the case measured a step cost over its window, its median is {stepMedian} us");
    }

    /// <summary> Reads the CSV a sweep leaves, whose one row is not split on commas because a GPU name may carry one. </summary>
    private static void CheckCsv(SceneChecks checks, string path)
    {
        checks.Check(FileAccess.FileExists(path), $"the sweep writes its CSV rows to `{path}`");

        var lines = FileAccess.GetFileAsString(path).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        checks.Check(lines.Length == 2, $"`{path}` holds the header and the one case row, it holds {lines.Length} line(s)");

        if (lines.Length < 2)
        {
            return;
        }

        var header = lines[0].Split(',').Length;
        checks.Check(header == HeaderCells, $"the header names {HeaderCells} columns, it names {header}");
        checks.Check(!lines[0].Contains(' '), "no column name carries a space");
        checks.Check(lines[1].Length > 0, "the case row is not empty");
    }

    /// <summary> Removes the file a sweep wrote, so a run that failed leaves nothing behind either. </summary>
    private static void Remove(string path)
    {
        if (FileAccess.FileExists(path))
        {
            DirAccess.RemoveAbsolute(path);
        }
    }

    #endregion
}
