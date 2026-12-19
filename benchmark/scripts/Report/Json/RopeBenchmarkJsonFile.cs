using Godot;
using System;
using System.Security.Cryptography;
using System.Text;
using VerletRope4.Benchmark.Report.Output;

namespace VerletRope4.Benchmark.Report.Json;

/// <summary> One JSON array on disk, kept open so an element can be added and the file stays a parseable array after every write. </summary>
public sealed class RopeBenchmarkJsonFile : IDisposable
{
    private const string Closing = "\n]\n";
    private const int HashChunkBytes = 4096;

    private FileAccess _file;
    private IncrementalHash _prefixHash;
    private string _path = string.Empty;
    private ulong _tail;
    private bool _hasEntries;

    public bool IsOpen => _file != null;
    public bool IsPaused => _file == null && _path.Length > 0;

    /// <summary> Opens <paramref name="path"/> as an empty array, replacing what the file held. </summary>
    public bool Open(string path)
    {
        var file = RopeBenchmarkFile.OpenForWrite(path, out var openedPath);

        if (file == null)
        {
            return false;
        }

        _prefixHash?.Dispose();
        _prefixHash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        file.StoreString("[");
        _prefixHash.AppendData(Encoding.UTF8.GetBytes("["));
        _tail = file.GetPosition();
        file.StoreString(Closing);
        file.Flush();
        _file = file;
        _path = openedPath;
        _hasEntries = false;
        return true;
    }

    public void Append(string element)
    {
        var separator = _hasEntries ? ",\n" : "\n";

        _file.Seek(_tail);
        _file.StoreString(separator);
        _prefixHash.AppendData(Encoding.UTF8.GetBytes(separator));
        _file.StoreString(element);
        _prefixHash.AppendData(Encoding.UTF8.GetBytes(element));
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

    /// <summary> Reopens the paused array at its old tail only while the whole file still holds the bytes this writer left there. </summary>
    public bool Resume()
    {
        if (_file != null)
        {
            return true;
        }

        if (_path.Length == 0 || _prefixHash == null)
        {
            return false;
        }

        var file = FileAccess.Open(_path, FileAccess.ModeFlags.ReadWrite);

        if (file == null)
        {
            return false;
        }

        if (file.GetLength() != _tail + (ulong)Closing.Length || !HasClosingAtTail(file) || !HasExpectedContent(file))
        {
            file.Dispose();
            return false;
        }

        file.Seek(_tail);
        _file = file;
        return true;
    }

    public void Dispose()
    {
        _prefixHash?.Dispose();
        _prefixHash = null;

        _file?.Dispose();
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

    private bool HasExpectedContent(FileAccess file)
    {
        using var expected = _prefixHash.Clone();
        expected.AppendData(Encoding.UTF8.GetBytes(Closing));
        file.Seek(0);
        var actual = Hash(file, _tail + (ulong)Closing.Length);

        return SameBytes(expected.GetHashAndReset(), actual);
    }

    private static byte[] Hash(FileAccess file, ulong length)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var remaining = length;

        while (remaining > 0)
        {
            var chunk = file.GetBuffer((long)Math.Min(remaining, (ulong)HashChunkBytes));

            if (chunk.Length == 0)
            {
                return [];
            }

            hash.AppendData(chunk);
            remaining -= (ulong)chunk.Length;
        }

        return hash.GetHashAndReset();
    }

    private static bool SameBytes(byte[] first, byte[] second)
    {
        if (first.Length != second.Length)
        {
            return false;
        }

        for (var i = 0; i < first.Length; i++)
        {
            if (first[i] != second[i])
            {
                return false;
            }
        }

        return true;
    }
}
