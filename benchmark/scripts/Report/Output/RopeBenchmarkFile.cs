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
        // Windows and the default macOS filesystems ignore case, so two names that differ only in case can be one file there.
        // A case-sensitive macOS volume is treated the same way, which can only over-report a collision and keep both writers off one file.
        var comparison = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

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
        return OpenForWrite(path, out _);
    }

    /// <summary> Opens the first candidate of <paramref name="path"/> that can be written, creating its directory first, and warns once when that is not the path asked for. </summary>
    /// <param name="path"> The path asked for, whose candidates are tried in order. </param>
    /// <param name="openedPath"> The candidate that was opened, which a resume has to reopen, or an empty path when nothing could be opened. </param>
    public static FileAccess OpenForWrite(string path, out string openedPath)
    {
        openedPath = string.Empty;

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

            openedPath = candidate;

            if (candidate != path)
            {
                GD.PushWarning($"`{path}` is not writable, so the benchmark writes `{candidate}` instead.");
            }

            return file;
        }

        return null;
    }
}
