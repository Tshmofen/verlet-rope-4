using System.Diagnostics;

namespace VerletRope4.Profiling;

public readonly ref struct RopePhaseScope
{
    private readonly RopePhase _phase;
    private readonly long _startedAt;
    private readonly long _generation;
    private readonly bool _isMeasuring;

    internal RopePhaseScope(RopePhase phase, bool isMeasuring, long generation)
    {
        _phase = phase;
        _generation = generation;
        _isMeasuring = isMeasuring;
        _startedAt = isMeasuring ? Stopwatch.GetTimestamp() : 0;
    }

    public void Dispose()
    {
        if (_isMeasuring)
        {
            RopeProfiler.EndScope(_phase, _startedAt, _generation);
        }
    }
}
