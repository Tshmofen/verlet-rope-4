using System;
using System.Collections.Generic;

namespace VerletRope4.Benchmark.Measurement.Comparisons;

/// <summary> One arm of an ABBA round: which round and pair it belongs to and which configuration it measures.</summary>
internal readonly struct RopeBenchmarkScheduleSlot
{
    public int Round { get; init; }
    public int Pair { get; init; }
    public RopeBenchmarkArm Arm { get; init; }
}

/// <summary> The order every ABBA comparison measures and accepts: baseline, candidate, candidate, baseline in every round.</summary>
internal static class RopeBenchmarkSchedule
{
    public const int PairsPerRound = 2;

    private static readonly RopeBenchmarkArm[] RoundArms =
    [
        RopeBenchmarkArm.Baseline,
        RopeBenchmarkArm.Candidate,
        RopeBenchmarkArm.Candidate,
        RopeBenchmarkArm.Baseline
    ];

    /// <summary> Amount of arm runs <paramref name="rounds"/> ABBA rounds measure.</summary>
    public static int RunCount(int rounds)
    {
        return Math.Max(0, rounds) * RoundArms.Length;
    }

    /// <summary> The round, pair and arm of the zero-based <paramref name="runIndex"/> of a comparison.</summary>
    public static RopeBenchmarkScheduleSlot At(int runIndex)
    {
        if (runIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(runIndex), runIndex, "An ABBA run index cannot be negative.");
        }

        var slot = runIndex % RoundArms.Length;

        return new RopeBenchmarkScheduleSlot
        {
            Round = (runIndex / RoundArms.Length) + 1,
            Pair = slot < PairsPerRound ? 1 : 2,
            Arm = RoundArms[slot]
        };
    }

    /// <summary> Refuses a run set that is not exactly the ABBA schedule of <paramref name="rounds"/> rounds.</summary>
    public static void Validate(IReadOnlyList<RopeBenchmarkComparisonRun> runs, int rounds)
    {
        if (rounds < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(rounds), rounds, "A comparison needs at least one ABBA round.");
        }

        if (runs == null)
        {
            throw new ArgumentNullException(nameof(runs));
        }

        var expected = RunCount(rounds);
        if (runs.Count != expected)
        {
            throw new ArgumentException($"An ABBA comparison of {rounds} round(s) needs {expected} runs, but {runs.Count} were given.", nameof(runs));
        }

        for (var i = 0; i < runs.Count; i++)
        {
            var run = runs[i];
            var slot = At(i);

            if (run == null)
            {
                throw new ArgumentException($"ABBA run {i + 1} is missing.", nameof(runs));
            }

            if (run.Round != slot.Round || run.Pair != slot.Pair || run.Arm != slot.Arm)
            {
                throw new ArgumentException(
                    $"ABBA run {i + 1} is {run.Arm} in round {run.Round} pair {run.Pair}, "
                    + $"but the schedule expects {slot.Arm} in round {slot.Round} pair {slot.Pair}.",
                    nameof(runs)
                );
            }
        }
    }
}
