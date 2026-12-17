using System.Diagnostics;

namespace VerletRope4.Profiling;

public readonly ref struct RopePhaseScope
{
    private readonly RopePhase _phase;
    private readonly long _startedAt;
    private readonly bool _isMeasuring;

    internal RopePhaseScope(RopePhase phase, bool isMeasuring)
    {
        _phase = phase;
        _isMeasuring = isMeasuring;
        _startedAt = isMeasuring ? Stopwatch.GetTimestamp() : 0;
    }

    public void Dispose()
    {
        if (_isMeasuring)
        {
            RopeProfiler.End(_phase, _startedAt);
        }
    }
}
