# `RopeProfiler` Class
**This class implements the runtime rope profiler** that measures the cost of rope phases without requiring the demo benchmark scene. It ships with the addon as a static class in the `VerletRope4.Profiling` namespace, so any game can enable it and read the same per-step and per-tick measurements the benchmark report is built from.

The profiler instruments the rope step of `VerletRopeSimulated` and `VerletRopeRigid`, grouping every measured step into the physics tick it ran in. Simulated ropes report their individual phases, while rigid ropes contribute only their `Total` step and the shared mesh draw phases. Phases measured inside a step are accumulated per step, and mesh rebuilds that happen outside a step are collected as well, so moving the rebuild to the process frame does not hide its cost.

## Usage
> [!NOTE]
> `RopeProfiler` is not a Godot node or an autoload and is not configured through the inspector. There is nothing to add to a scene - the class is available as soon as the addon assembly is loaded.

The profiler is off by default and costs almost nothing while it is off. Enable it when the measurement should start, and take a snapshot whenever the window should be read. For example, to capture the stats every 600 physics frames:

```csharp
using Godot;
using VerletRope4.Profiling;

public partial class RopeStats : Node
{
    private ulong _lastWindow;

    public override void _Ready()
    {
        _lastWindow = Engine.GetPhysicsFrames();
        RopeProfiler.IsEnabled = true;
    }

    public override void _Process(double delta)
    {
        var frames = Engine.GetPhysicsFrames();
        if (frames - _lastWindow < 600)
        {
            return;
        }

        _lastWindow = frames;
        var profile = RopeProfiler.TakeSnapshot();
        GD.Print($"{profile.GetMicroseconds(RopePhase.Total):F1} us a step, {profile.Ticks} ticks, "
                 + $"{profile.GetOutsideMicroseconds(RopePhase.DrawOutsideStep):F1} us drawn off-step");
    }
}
```

`TakeSnapshot()` returns the mean per step of every phase, the per-tick totals and what the off-step phases took, then clears what it counted. The profile is per step, so the cost of the whole field a tick is `GetMicroseconds(RopePhase.Total) * Steps / Ticks` microseconds - the same number the benchmark reports as `Field`. The off-step phases add their own total on top, which is what `GetOutsideMicroseconds` returns.

> [!WARNING]
> The profiler state is process-wide and belongs to the thread that steps the ropes. The switch, the tracked selection, any measurement scope and a snapshot all have to be used from that thread; a snapshot clears what the steps are still accumulating into, so reading it from a second thread races the thread that is stepping instead of reading a stale number.

### Tracking Ropes

With no tracked selection the profiler measures every rope that steps in the project. To narrow it down, pass the rope nodes to `RopeProfiler.Track(rope)`; `Untrack(rope)` removes a rope, and `ClearTrackedRopes()` returns to measuring every rope. The selection persists across snapshots and across turning `IsEnabled` off and on.

> [!NOTE]
> Changing `IsEnabled` or the tracked selection drops whatever was accumulated but not yet taken, so do it between steps. A change requested while a measured step is open is refused with a warning and leaves the previous state in place. A rope that was freed while tracked stays in the selection, so call `ClearTrackedRopes()` after removing tracked ropes.

### Capturing a Profile

`TakeSnapshot()` returns a `RopeProfile` for the window accumulated since the previous snapshot, or since the profiler was enabled. Taking a snapshot clears the counters, so each profile describes one window. A snapshot requested during an open measured step is refused with a warning and returns an empty profile, leaving the counters untouched; while the profiler is disabled, a snapshot returns an empty profile and clears the counters.

| Member | How it works |
|--|--|
| `long Steps` | Amount of rope steps every mean was divided by; it keeps counting past the spread capacity. |
| `int SpreadSteps` | Amount of steps kept in `StepMicroseconds`; at most `RopeProfiler.StepCapacity` (`4096`). |
| `double[] StepMicroseconds` | Microseconds of the last measured steps, which is where a spread of the single-step cost comes from. It is in ring order once the ring has wrapped, so it is a distribution rather than a time series. |
| `double[] TickMicroseconds` | Microseconds every step of one tick added up, which is what the field costs a tick. Ticks no rope stepped in are left out. |
| `long Ticks` | Amount of ticks `TickMicroseconds` covers; at most `RopeProfiler.TickCapacity` (`4096`) while the means keep covering every step of the window. |
| `double GetMicroseconds(RopePhase phase)` | Mean microseconds the phase took per step over the window. |
| `double GetOutsideMicroseconds(RopePhase phase)` | Total microseconds the phase took outside any step over the window; a total rather than a mean, since there are no steps to divide it by. |
| `long GetOutsideScopes(RopePhase phase)` | Amount of times the phase was measured outside a step over the window. |

## RopePhase
The phases the profiler measures. `Stiff`, `SelfCollision`, `DynamicTracking`, `Draw` and `DrawOutsideStep` are shown in the benchmark report as `Stiffness`, `Self-collision`, `Tracking`, `Mesh rebuild` and `Off-step`.

| Phase | What it includes |
|--|--|
| `Total` | The whole rope step, which the in-step phases are measured inside. |
| `Constraints` | Every constraint solve of the step, which wraps `Stiff`, `SelfCollision`, `DynamicTracking` and `Collision`. |
| `Forces` | Gravity, wind and damping, accumulated into the particle accelerations. |
| `Verlet` | The pass that moves every particle by its velocity. |
| `Stiff` | The solver that pulls every segment back to its target length. |
| `SelfCollision` | The pass that keeps a rope from folding into itself. |
| `DynamicTracking` | The query that finds the dynamic bodies around a rope. |
| `Collision` | The raycasts against the static objects and the tracked dynamic bodies. |
| `Draw` | The mesh rebuild and its visibility update of a rope that draws inside the step. |
| `DrawOutsideStep` | That rebuild for a rope drawing in the process frame, so it is timed outside a step. |

## Programmatic Access
The profiler is static and exposes the following public members.

| Member | How it works |
|--|--|
| `bool IsEnabled { get; set; }` | Whether phases are measured. Changing it between steps drops whatever was accumulated and not yet taken; a change during a step is refused. |
| `const int StepCapacity` / `TickCapacity` | Maximum amounts of step and tick samples a profile's spreads carry, `4096` each. The means still cover every measured step. |
| `void Track(Node3D rope)` | Adds a rope to the measured selection. Duplicate calls are ignored. |
| `void Untrack(Node3D rope)` | Removes a rope from the measured selection. A freed rope stays registered; call `ClearTrackedRopes` instead. |
| `void ClearTrackedRopes()` | Clears the tracked selection, so every rope that steps is measured again. |
| `RopePhaseScope Measure(RopePhase phase)` | Starts measuring a phase; the returned ref struct adds the time when disposed, so use it in a `using` statement. Phases other than `Total` and `DrawOutsideStep` are only measured inside a step, and while a tracked-rope selection exists this unattributed overload measures nothing. |
| `RopeProfile TakeSnapshot()` | Returns the window's profile and clears the counters. |

> [!TIP]
> The profiler's own cost is included in what it reports: every phase costs a pair of `Stopwatch.GetTimestamp()` calls and a dictionary update, and every step one physics tick lookup. That cost sits inside `Other` and `Total`, which is what makes turning `IsEnabled` off a useful comparison for frame time.

## Related Pages
* [Performance](https://github.com/Tshmofen/verlet-rope-4/wiki/Guide-%E2%80%90-Performance) - how the addon measures rope performance and how the benchmark report presents these phases.
* [VerletRopeSimulated](https://github.com/Tshmofen/verlet-rope-4/wiki/Documentation-%E2%80%90-VerletRopeSimulated) - rope node whose step phases are profiled.
* [VerletRopeRigid](https://github.com/Tshmofen/verlet-rope-4/wiki/Documentation-%E2%80%90-VerletRopeRigid) - rigid rope node whose step phases are profiled.
