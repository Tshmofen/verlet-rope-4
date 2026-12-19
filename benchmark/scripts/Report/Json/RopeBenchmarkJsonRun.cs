using Godot;
using System;

namespace VerletRope4.Benchmark.Report.Json;

/// <summary> Tracks one append-only JSON array across open, paused and failed paths. </summary>
internal sealed class RopeBenchmarkJsonRun(string name)
{
    private readonly RopeBenchmarkJsonFile _file = new();
    private string _failurePath = string.Empty;
    private string _path = string.Empty;

    public void Pause()
    {
        _file.Pause();
    }

    public void Close()
    {
        _file.Dispose();
        _path = string.Empty;
    }

    /// <summary> Adds one JSON element, opening or resuming the array for <paramref name="path"/> first. </summary>
    public bool Write(string path, Func<string> json)
    {
        if (!string.Equals(path, _path, StringComparison.Ordinal))
        {
            Close();
        }

        if (path.Length == 0 || (_failurePath.Length > 0 && string.Equals(path, _failurePath, StringComparison.Ordinal)))
        {
            return false;
        }

        if (!_file.IsOpen && _file.IsPaused && !_file.Resume())
        {
            GD.PushWarning($"`{name}` could not resume `{path}` after the comparison, so the remaining window reports are not written.");
            _failurePath = path;
            return false;
        }

        if (!_file.IsOpen)
        {
            if (!_file.Open(path))
            {
                GD.PushWarning($"`{name}` could not open `{path}` for the report: {FileAccess.GetOpenError()}.");
                _failurePath = path;
                return false;
            }

            _path = path;
        }

        _file.Append(json());
        return true;
    }
}
