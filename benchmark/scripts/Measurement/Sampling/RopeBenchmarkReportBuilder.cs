using System;
using System.Collections.Generic;
using System.Linq;
using VerletRope4.Benchmark.Measurement.Statistics;
using VerletRope4.Benchmark.Report.Text;
using VerletRope4.Profiling;

namespace VerletRope4.Benchmark.Measurement.Sampling;

/// <summary> Turns one sampled window and its profiler snapshot into the report its text and files read.</summary>
internal static class RopeBenchmarkReportBuilder
{
    private const double MillisecondsPerSecond = 1000.0;
    private const double MicrosecondsPerMillisecond = 1000.0;

    public static RopeBenchmarkReport Create(
        RopeProfile profile,
        IReadOnlyList<double> frameMilliseconds,
        int ticks,
        long allocatedBytes,
        int ropes,
        int particles,
        double tickMilliseconds,
        bool isProfiling,
        IReadOnlyList<(double StepMicroseconds, double FieldMilliseconds)> previousWindows,
        int repeats)
    {
        var frames = frameMilliseconds.Count;
        var seconds = frameMilliseconds.Sum() / MillisecondsPerSecond;
        var builtRopes = Math.Max(1, ropes);
        var hasSteps = isProfiling && profile.Steps > 0;
        var total = profile.GetMicroseconds(RopePhase.Total);
        var constraints = profile.GetMicroseconds(RopePhase.Constraints);
        var forces = profile.GetMicroseconds(RopePhase.Forces);
        var verlet = profile.GetMicroseconds(RopePhase.Verlet);
        var meshRebuild = profile.GetMicroseconds(RopePhase.Draw);
        var simulation = constraints + forces + verlet;
        var other = RopeBenchmarkStatistics.Unattributed(total, simulation + meshRebuild, "step");
        var offStepDraws = profile.GetOutsideScopes(RopePhase.DrawOutsideStep);
        var offStep = profile.GetOutsideMicroseconds(RopePhase.DrawOutsideStep);
        var hasCost = hasSteps || offStepDraws > 0;
        var field = hasCost && ticks > 0 ? PerTick(total * profile.Steps + offStep, ticks) : 0.0;
        var simulationPerTick = hasSteps && ticks > 0 ? PerTick(simulation * profile.Steps, ticks) : 0.0;
        var rebuildPerTick = hasSteps && ticks > 0 ? PerTick(meshRebuild * profile.Steps, ticks) : 0.0;
        var offStepPerTick = hasCost && ticks > 0 ? PerTick(offStep, ticks) : 0.0;
        var tickSamples = new double[profile.TickMicroseconds.Length];

        for (var i = 0; i < tickSamples.Length; i++)
        {
            tickSamples[i] = (profile.TickMicroseconds[i] / MicrosecondsPerMillisecond) + offStepPerTick;
        }

        var windows = new List<(double StepMicroseconds, double FieldMilliseconds)>(previousWindows);

        if (hasSteps)
        {
            windows.Add((total, field));
            while (windows.Count > Math.Max(1, repeats))
            {
                windows.RemoveAt(0);
            }
        }

        return new RopeBenchmarkReport
        {
            Frames = frames,
            Ticks = ticks,
            Seconds = seconds,
            Frame = RopeBenchmarkStatistics.Spread(frameMilliseconds),
            AllocatedBytesPerFrame = frames > 0 ? allocatedBytes / (double)frames : 0.0,
            AllocatedBytesPerTick = ticks > 0 ? allocatedBytes / (double)ticks : 0.0,
            Steps = profile.Steps,
            Step = RopeBenchmarkStatistics.Spread(profile.StepMicroseconds, total),
            Tick = RopeBenchmarkStatistics.Spread(tickSamples),
            SimulationMicroseconds = simulation,
            RebuildMicroseconds = meshRebuild,
            OtherMicroseconds = other,
            OffStepMicroseconds = offStep,
            OffStepDraws = offStepDraws,
            SimulationMillisecondsPerTick = simulationPerTick,
            RebuildMillisecondsPerTick = rebuildPerTick,
            OffStepMillisecondsPerTick = offStepPerTick,
            FieldMillisecondsPerTick = field,
            LimitRopes = field > 0.0 ? builtRopes * tickMilliseconds / field : 0.0,
            Ropes = ropes,
            Particles = particles,
            PhaseMicroseconds = RopeBenchmarkPhaseInfo.All.ToDictionary(phase => phase, profile.GetMicroseconds),
            RepeatWindows = windows.Count,
            RepeatStepMedianMicroseconds = RopeBenchmarkStatistics.Median(windows.Select(window => window.StepMicroseconds)),
            RepeatStepMinMicroseconds = windows.Count > 0 ? windows.Min(window => window.StepMicroseconds) : 0.0,
            RepeatStepMaxMicroseconds = windows.Count > 0 ? windows.Max(window => window.StepMicroseconds) : 0.0,
            RepeatFieldMedianMilliseconds = RopeBenchmarkStatistics.Median(windows.Select(window => window.FieldMilliseconds))
        };
    }

    private static double PerTick(double microseconds, int ticks)
    {
        return microseconds / ticks / MicrosecondsPerMillisecond;
    }
}
