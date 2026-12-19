using GdUnit4;
using Godot;
using System;
using System.Text.Json.Nodes;
using VerletRope4.Benchmark.Report.Json;
using static GdUnit4.Assertions;

namespace VerletRope4.Tests.Unit;

/// <summary> The JSON array file: appending, pausing, content-checked resume and the user fallback it resumes at. </summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class BenchmarkJsonFileTest
{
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
            RemoveFile(path);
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
                AssertThat(file.IsOpen).IsTrue();
                file.Append(new JsonObject { ["case"] = 2 }.ToJsonString());
            }

            var array = JsonNode.Parse(FileAccess.GetFileAsString(path)).AsArray();

            AssertThat(array.Count).IsEqual(2);
            AssertThat(array[0]["case"].GetValue<int>()).IsEqual(1);
            AssertThat(array[1]["case"].GetValue<int>()).IsEqual(2);
        }
        finally
        {
            RemoveFile(path);
        }
    }

    [TestCase]
    public void APausedJsonFileRefusesToResumeAfterAnInPlacePrefixEdit()
    {
        var path = $"user://.temp/verlet-rope-benchmark-{Guid.NewGuid():N}.json";

        try
        {
            using (var file = new RopeBenchmarkJsonFile())
            {
                AssertThat(file.Open(path)).IsTrue();
                file.Append(new JsonObject { ["case"] = 1 }.ToJsonString());
                file.Pause();
                var before = FileAccess.GetFileAsString(path);
                var tampered = before.Replace("1", "2", StringComparison.Ordinal);

                AssertThat(tampered.Length).IsEqual(before.Length);
                AssertThat(tampered).IsNotEqual(before);

                using (var handle = FileAccess.Open(path, FileAccess.ModeFlags.ReadWrite))
                {
                    AssertThat(handle != null).IsTrue();
                    handle.Seek(0);
                    handle.StoreString(tampered);
                }

                AssertThat(FileAccess.GetFileAsString(path)).IsEqual(tampered);
                AssertThat(file.Resume()).IsFalse();
                AssertThat(file.IsOpen).IsFalse();
                AssertThat(file.IsPaused).IsTrue();
                AssertThat(FileAccess.GetFileAsString(path)).IsEqual(tampered);
            }
        }
        finally
        {
            RemoveFile(path);
        }
    }

    [TestCase]
    public void AJsonFileResumesAtTheUserFallbackItOpened()
    {
        var name = $"verlet-rope-benchmark-{Guid.NewGuid():N}.json";
        var requestedPath = $"res://.temp/{name}";
        var fallbackPath = $"user://.temp/{name}";

        try
        {
            DirAccess.MakeDirRecursiveAbsolute(requestedPath);
            AssertThat(DirAccess.DirExistsAbsolute(requestedPath)).IsTrue();

            using (var file = new RopeBenchmarkJsonFile())
            {
                AssertThat(file.Open(requestedPath)).IsTrue();
                AssertThat(DirAccess.DirExistsAbsolute(requestedPath)).IsTrue();
                AssertThat(FileAccess.FileExists(fallbackPath)).IsTrue();
                file.Append(new JsonObject { ["case"] = 1 }.ToJsonString());
                file.Pause();
                AssertThat(file.Resume()).IsTrue();
                file.Append(new JsonObject { ["case"] = 2 }.ToJsonString());
            }

            var array = JsonNode.Parse(FileAccess.GetFileAsString(fallbackPath)).AsArray();

            AssertThat(array.Count).IsEqual(2);
            AssertThat(array[0]["case"].GetValue<int>()).IsEqual(1);
            AssertThat(array[1]["case"].GetValue<int>()).IsEqual(2);
        }
        finally
        {
            RemoveFile(fallbackPath);
            if (DirAccess.DirExistsAbsolute(requestedPath))
            {
                DirAccess.RemoveAbsolute(requestedPath);
            }
        }
    }

    #region Utility

    private static void RemoveFile(string path)
    {
        if (FileAccess.FileExists(path))
        {
            DirAccess.RemoveAbsolute(path);
        }
    }

    #endregion
}
