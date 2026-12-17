using Godot;
using System;

namespace VerletRope4.Benchmark.Report.Output;

/// <summary> Where a result is written: the path asked for, or the user:// copy of it when a res:// path cannot be written. </summary>
public static class RopeBenchmarkFile
{
    private const string ResourcePrefix = "res://";
    private const string UserPrefix = "user://";

    /// <summary> The paths <paramref name="path"/> is tried at, in order: one path, or the res:// path and its user:// copy. </summary>
    public static string[] Candidates(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return [];
        }

        if (!path.StartsWith(ResourcePrefix, StringComparison.Ordinal))
        {
            return [path];
        }

        return [path, UserPrefix + path[ResourcePrefix.Length..]];
    }

    /// <summary> Whether two configured paths may resolve to the same destination, including the `user://` fallback and the platform's case rules. </summary>
    public static bool Collides(string first, string second)
    {
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        foreach (var firstCandidate in Candidates(first))
        {
            foreach (var secondCandidate in Candidates(second))
            {
                if (string.Equals(firstCandidate.SimplifyPath(), secondCandidate.SimplifyPath(), comparison))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary> Opens the first candidate of <paramref name="path"/> that can be written, creating its directory first, and warns once when that is not the path asked for. </summary>
    public static FileAccess OpenForWrite(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        foreach (var candidate in Candidates(path))
        {
            var directory = candidate.GetBaseDir();

            if (directory.Length > 0)
            {
                DirAccess.MakeDirRecursiveAbsolute(directory);
            }

            var file = FileAccess.Open(candidate, FileAccess.ModeFlags.Write);

            if (file == null)
            {
                continue;
            }

            if (candidate != path)
            {
                GD.PushWarning($"`{path}` is not writable, so the benchmark writes `{candidate}` instead.");
            }

            return file;
        }

        return null;
    }
}
