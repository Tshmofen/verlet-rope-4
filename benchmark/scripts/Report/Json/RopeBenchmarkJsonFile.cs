using Godot;
using System;
using VerletRope4.Benchmark.Report.Output;

namespace VerletRope4.Benchmark.Report.Json;

/// <summary> One JSON array on disk, kept open so an element can be added and the file stays a parseable array after every write. </summary>
public sealed class RopeBenchmarkJsonFile : IDisposable
{
    private const string Closing = "\n]\n";

    private FileAccess _file;
    private string _path = string.Empty;
    private ulong _tail;
    private bool _hasEntries;

    public bool IsOpen => _file != null;
    public bool IsPaused => _file == null && _path.Length > 0;

    /// <summary> Opens <paramref name="path"/> as an empty array, replacing what the file held. </summary>
    public bool Open(string path)
    {
        var file = RopeBenchmarkFile.OpenForWrite(path);

        if (file == null)
        {
            return false;
        }

        file.StoreString("[");
        _tail = file.GetPosition();
        file.StoreString(Closing);
        file.Flush();
        _file = file;
        _path = path;
        _hasEntries = false;
        return true;
    }

    public void Append(string element)
    {
        _file.Seek(_tail);
        _file.StoreString(_hasEntries ? ",\n" : "\n");
        _file.StoreString(element);
        _tail = _file.GetPosition();
        _file.StoreString(Closing);
        _file.Flush();
        _hasEntries = true;
    }

    /// <summary> Releases the handle without forgetting the array, so <see cref="Resume"/> can append to the same file. </summary>
    public void Pause()
    {
        if (_file == null)
        {
            return;
        }

        _file.Dispose();
        _file = null;
    }

    /// <summary> Reopens a paused array at its old tail when the file still ends where this writer left it. </summary>
    public bool Resume()
    {
        if (_file != null)
        {
            return true;
        }

        if (_path.Length == 0)
        {
            return false;
        }

        var file = FileAccess.Open(_path, FileAccess.ModeFlags.ReadWrite);

        if (file == null || file.GetLength() != _tail + (ulong)Closing.Length || !HasClosingAtTail(file))
        {
            file?.Dispose();
            return false;
        }

        file.Seek(_tail);
        _file = file;
        return true;
    }

    public void Dispose()
    {
        if (_file == null)
        {
            _path = string.Empty;
            return;
        }

        _file.Dispose();
        _file = null;
        _path = string.Empty;
    }

    private bool HasClosingAtTail(FileAccess file)
    {
        file.Seek(_tail);
        var suffix = file.GetBuffer(Closing.Length);

        if (suffix.Length != Closing.Length)
        {
            return false;
        }

        for (var i = 0; i < Closing.Length; i++)
        {
            if (suffix[i] != (byte)Closing[i])
            {
                return false;
            }
        }

        return true;
    }
}
