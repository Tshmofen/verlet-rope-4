using System;

namespace VerletRope4.Profiling;

/// <summary> Mean cost of every <see cref="RopePhase"/> over the rope steps measured since the previous snapshot. </summary>
public readonly struct RopeProfile(long steps, double[] microsecondsPerStep, double[] stepMicroseconds)
{
    public static RopeProfile Empty { get; } = new(0, new double[(int)RopePhase.Count], []);

    public long Steps { get; } = steps;

    /// <summary> Microseconds of each of the last steps, which is where a spread of the step cost comes from. </summary>
    public double[] StepMicroseconds { get; } = stepMicroseconds;

    /// <summary>
    /// Amount of steps <see cref="StepMicroseconds"/> covers, which stops at <see cref="RopeProfiler.StepCapacity"/> while the
    /// means keep covering every step of the window.
    /// </summary>
    public int SpreadSteps => StepMicroseconds.Length;

    /// <summary> Returns the microseconds the phase takes per step, which is a mean over <see cref="Steps"/>. </summary>
    public double GetMicroseconds(RopePhase phase)
    {
        if ((uint)phase >= (uint)RopePhase.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(phase), phase, "Not a phase, use one below RopePhase.Count.");
        }

        return microsecondsPerStep[(int)phase];
    }
}
