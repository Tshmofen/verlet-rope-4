using Godot;
using System;

namespace VerletRope4.Benchmark.Report;

/// <summary> One JSON array on disk, kept open so an element can be added and the file stays a parseable array after every write. </summary>
public sealed class RopeBenchmarkJsonFile : IDisposable
{
    private FileAccess _file;
    private ulong _tail;
    private bool _hasEntries;

    public bool IsOpen => _file != null;

    /// <summary> Opens <paramref name="path"/> as an empty array, replacing what the file held. </summary>
    public bool Open(string path)
    {
        var directory = path.GetBaseDir();

        if (directory.Length > 0)
        {
            DirAccess.MakeDirRecursiveAbsolute(directory);
        }

        var file = FileAccess.Open(path, FileAccess.ModeFlags.Write);

        if (file == null)
        {
            return false;
        }

        file.StoreString("[");
        _tail = file.GetPosition();
        file.StoreString("\n]\n");
        file.Flush();
        _file = file;
        _hasEntries = false;
        return true;
    }

    public void Append(string element)
    {
        _file.Seek(_tail);
        _file.StoreString(_hasEntries ? ",\n" : "\n");
        _file.StoreString(element);
        _tail = _file.GetPosition();
        _file.StoreString("\n]\n");
        _file.Flush();
        _hasEntries = true;
    }

    public void Dispose()
    {
        if (_file == null)
        {
            return;
        }

        _file.Dispose();
        _file = null;
    }
}
