using System;
using System.Collections.Generic;
using VerletRope4.Profiling;

namespace VerletRope4.Benchmark.Measurement.Sampling;

/// <summary> The frames and physics ticks one window is measured over. </summary>
public sealed class RopeBenchmarkSampler
{
    private readonly List<double> _frames = [];
    private readonly List<(double StepMicroseconds, double FieldMilliseconds)> _windows = [];

    private long _allocatedAtStart;
    private ulong _physicsFrames;
    private int _skippedWindows;

    public IReadOnlyList<double> Frames => _frames;
    public IReadOnlyList<(double StepMicroseconds, double FieldMilliseconds)> Windows => _windows;

    /// <summary> Frames the current measurement or warm-up window already holds. </summary>
    public int WindowFrames => _frames.Count;

    /// <summary> Warm-up windows already skipped since the sampler last restarted. </summary>
    public int WarmupWindowsSkipped => _skippedWindows;

    public int Ticks { get; private set; }

    /// <summary> Bytes allocated since the window started, which a report reads before it takes a snapshot. </summary>
    public long AllocatedBytes => GC.GetTotalAllocatedBytes(true) - _allocatedAtStart;

    /// <summary> Whether the next frame starts a window instead of being counted into one. </summary>
    public bool IsStarting { get; private set; }

    /// <summary> Ends the window and drops the frames and ticks it held. </summary>
    public void Close()
    {
        _frames.Clear();
        Ticks = 0;
        IsStarting = true;
    }

    /// <summary> Ends the window and forgets the spread. </summary>
    public void Restart()
    {
        _skippedWindows = 0;
        _windows.Clear();
        Close();
    }

    /// <summary> Starts the window on this frame. </summary>
    public void Begin(ulong physicsFrames)
    {
        _physicsFrames = physicsFrames;
        _allocatedAtStart = GC.GetTotalAllocatedBytes(true);
        _frames.Clear();
        Ticks = 0;
        IsStarting = false;
        RopeProfiler.Reset();
    }

    /// <summary> Counts a frame and the ticks it spanned, returns whether a warmed-up window is complete. </summary>
    public bool Collect(ulong physicsFrames, double milliseconds, int sampleFrames, int warmupWindows)
    {
        var ticks = physicsFrames > _physicsFrames ? (int)(physicsFrames - _physicsFrames) : 0;

        _physicsFrames = physicsFrames;
        Ticks += ticks;
        _frames.Add(milliseconds);

        if (_frames.Count < sampleFrames)
        {
            return false;
        }

        if (_skippedWindows < warmupWindows)
        {
            _skippedWindows++;
            Close();
            return false;
        }

        return true;
    }

    /// <summary> Keeps the last <c>repeats</c> windows, which is the spread a single window cannot show. </summary>
    public void RememberWindow(double stepMicroseconds, double fieldMilliseconds, int repeats)
    {
        _windows.Add((stepMicroseconds, fieldMilliseconds));
        while (_windows.Count > Math.Max(1, repeats))
        {
            _windows.RemoveAt(0);
        }
    }
}
