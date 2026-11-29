using System.Diagnostics;

namespace VerletRope4.Profiling;

public readonly ref struct RopePhaseScope(RopePhase phase, bool isMeasuring)
{
    private readonly long _startedAt = isMeasuring ? Stopwatch.GetTimestamp() : 0;

    /// <summary> Adds the elapsed time of this scope to its phase. </summary>
    public void Dispose()
    {
        if (isMeasuring)
        {
            RopeProfiler.End(phase, _startedAt);
        }
    }
}
