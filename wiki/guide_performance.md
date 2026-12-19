# Performance

**This page covers how to measure what ropes cost, and what each setting of the bundled benchmark changes about that cost.**
The demo project ships a benchmark scene (`benchmark/benchmark.tscn`) that hangs a field of ropes and reports its cost per tick, and the runtime profiler (`RopeProfiler`) that the report is built from ships with the addon, so a game can take the same measurements without the scene.

The reference runs at the end were taken on a single machine and are there to show what the numbers look like, not to be copied as budgets: every project, build and CPU produces its own, so make sure to do your own measurements.

> [!TIP]
> The scene, the rig, the report and the settings panel are demo-side tools that live next to the demo scenes; the profiler they use is part of `addons/verlet_rope_4` and ships with the addon.

## Contents

1. [What Is Being Measured](#1-what-is-being-measured)
2. [Running the Benchmark](#2-running-the-benchmark)
3. [Reading the Report](#3-reading-the-report)
4. [What Each Setting Changes](#4-what-each-setting-changes)
5. [Reference Runs](#5-reference-runs)
6. [Turning a Number Into a Budget](#6-turning-a-number-into-a-budget)

## 1. What Is Being Measured

The benchmark hangs a field of `VerletRopeSimulated` ropes between two anchors each and steps all of them every physics tick.

**The scene reports one window at a time**, defaulting to `120` frames, and skips the first `3` windows since a run is slower before it settles - the field is still hanging into its sag, the shaders are still compiling and the JIT still might be busy. A report carries how many ticks and seconds its window actually held, because the same number of frames is a different window at 60, 160 or an uncapped headless rate.

Two numbers describe the field together:

* **`Field`** - the whole field's rope cost per physics tick: every measured step added up, divided by the ticks of the window, plus the rebuilds that ran outside a step.
* **`Tick`** - the distribution of that per-tick cost (`p50`, `p95`, `p99`), which a single mean hides. The profiler groups each step into the tick it ran in, so `Tick` is measured against all the actual ropes running together.

**The profiler is not free**: every phase costs a pair of `Stopwatch.GetTimestamp()` calls and a dictionary update, and every step one physics tick lookup. That cost sits inside `Other` and is part of every `Field`. The `Profiling` row switches it off, which leaves the frame timing of a run without the profiler to compare against. Of course in this case specific measurements are not available, only overall frame time.

## 2. Running the Benchmark

The scene is a regular scene of this project: it can be opened at `benchmark/benchmark.tscn` and run on its own like any other.

<img width="880" alt="The benchmark scene running with the settings panel on the left and the report on the right" src="https://github.com/Tshmofen/verlet-rope-4/blob/master/images/benchmark_layout.png"/>

### From the editor

1. Build the C# assembly first (Godot build button or `dotnet build`).
2. Open `benchmark/benchmark.tscn` and press **Run Current Scene** (or `F6`).
3. Wait for the first report, the warmup will take a few seconds before results appear.

### From a shell

```bash
godot --path <path-to-repo> res://benchmark/benchmark.tscn
godot --path <path-to-repo> --resolution 1920x1080 res://benchmark/benchmark.tscn
godot --headless --path <path-to-repo> res://benchmark/benchmark.tscn
```

Note that `--headless` runs set `QuitAfterReports` to `2`, so it ends after two reports by itself, and forces console printing to be enabled to always get some output. Also `--path` runs the editor's Debug assembly, but never builds it, so make sure it was built before any measuring run.

### From raw addon

The report is built from `RopeProfiler`, which is global and runtime switchable, so any game can measure the same phases without the benchmark scene, for example to capture the profiler stats every 600 frames you could do the following:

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

`TakeSnapshot()` returns the mean per step of every phase, the per-tick totals and what the off-step phases took, then clears what it counted. The profile is per step, so the cost of the whole field a tick is `GetMicroseconds(RopePhase.Total) * Steps / Ticks` microseconds - the same number the scene reports as `Field`, and the off-step phases add their own total on top. `StepMicroseconds` and `TickMicroseconds` hold the samples behind the two spreads.

### Profiling setup

`RopeProfiler` is a static class in `VerletRope4.Profiling`, not a node or an autoload, so there is nothing to add to the scene. **It is off by default and costs almost nothing while off**: turn it on with `RopeProfiler.IsEnabled = true` when the measurement should start.

With no selection it measures every rope that steps. To narrow it down, pass rope nodes to `RopeProfiler.Track(rope)`; `Untrack(rope)` removes one, and `ClearTrackedRopes()` goes back to measuring every rope. Changing the switch or the selection drops what was accumulated so far, so do it between steps. Snapshots and selection changes are refused while a measured step is open, and the profiler belongs to the thread that steps the ropes.

The benchmark uses the same setup through its nodes: `RopeBenchmarkHud` enables the profiler while it is in the tree and restores the previous value when it leaves; `RopeBenchmarkRig` builds the field, `RopeBenchmarkSweep` runs the sweeps, `RopeBenchmarkRunner` compares two rigs and `RopeBenchmarkSettings` drives the panel. These are demo-side tools, not part of the addon.

### The sweep

The `Sweep` mode measures every combination of two lists of `RopeCounts` and `ParticleCounts`, which default at `8, 16, 32` and `10, 20`. This run does the following:

1. Rebuilds the field for a combination;
2. Waits out the warm-up the report windows;
3. Collects `ReportsPerCase` windows for each combination;
4. Prints/outputs out all the important measurements that were done.

A sweep that completes opens the results table described under [Results](#results). A cancelled sweep instead opens a partial table labelled `Sweep cancelled after N of M cases`, with the cases it finished before the cancellation.
The block below is the console of a small run, `RopeCounts` `2`, `ParticleCounts` `4` and `ReportsPerCase` `1`, so its one line is what one case reports:

```text
ropes,particles,reports,step_median_us,step_p95_us,field_median_ms,tick_p95_ms,steps
2,4,1,38.960,57.900,0.078,0.276,20
sweep done
```

With `Output` `Run` every window is an element of the JSON file; with `Sweep` each completed case is one object, so a sweep of six cases leaves six objects with their `rig.ropes` and `rig.particles` to group them by. A headless run has no button to press, so set `IsStartingOnReady` on the sweep node - with `Output` set to `Sweep` when the files are wanted - and it quits at the end when `IsQuittingWhenDone` is set.

### The comparison

This mode compares two rig configurations under the same measurement settings.

Press `Set base` to capture the rig values the field has now, change a setting, press `Apply`, then press `Compare` - that's it!

Both arms use the same `SampleFrames`, warmup, sweep grid and frame pacing from the current config, so only the rig configuration differs between them.

`Runs` sets how many complete sweeps each arm measures. `Windows` sets how many measurement windows each comparison case collects. A change whose value is within the `Threshold` is `no detectable change`, beyond it, a negative change is `faster` and a positive one `slower`.

### Results

A completed sweep or comparison opens its results table in the place the live report occupied, and a cancelled sweep opens its partial table the same way. The last result stays available from the `Results` button after the table is closed, and is replaced by the next one; only the latest result is kept and nothing survives a scene restart. `Copy` copies the open table or the last live report.

`Output` decides what is written to files: `Run` writes one JSON object per window, `Sweep` writes a JSON object and a CSV row per sweep case, and the comparison has its own JSON file.

## 3. Reading the Report

<img width="880" alt="The report window of the benchmark scene" src="https://github.com/Tshmofen/verlet-rope-4/blob/master/images/benchmark_report.png"/>

The first two lines identify the addon version and build, engine, OS and CPU. The rest is grouped into what the window produced, what was measured, and how the step splits up.

| Row        | What it reports                                                                                            |
| ---------- | ---------------------------------------------------------------------------------------------------------- |
| `Frame`    | Process frame time: mean, `p50`, `p95` and `p99`, and the frame rate the mean implies.                     |
| `Alloc`    | Managed heap allocated per frame and per tick.                                                             |
| `Ropes`    | The field size, layout and dynamic bodies.                                                                 |
| `Setup`    | Mesh, render mode, collision behavior and self-collision.                                                  |
| `Tuning`   | Stiffness, passes, damping, max hits and self-collision radius.                                            |
| `Build`    | Rope length, box size and preprocess steps.                                                                |
| `Field`    | What the whole field costs a tick against the target tick, and how many ticks and seconds the window held. |
| `Tick`     | The same cost as a distribution over the ticks that stepped a rope.                                        |
| `Step`     | A single rope step: mean, percentiles and the number of steps.                                             |
| `Per step` | The step split into simulation, the in-step mesh rebuild and the rest.                                     |
| `Off-step` | Mesh rebuilds in the process frame, per draw and per tick; printed only when they happened.                |
| `Per tick` | The same split scaled to one tick.                                                                         |
| `Limit`    | How many ropes of this field would fill the tick, when profiling is on.                                    |
| `Repeat`   | Median step and field and the range the step moved between, over the recent windows.                       |

### The phase tree

| Phase            | What it includes                                                                                   |
| ---------------- | -------------------------------------------------------------------------------------------------- |
| `Mesh rebuild`   | The mesh rebuild and its visibility update, measured only where the step itself draws.             |
| `Constraints`    | Every constraint solve of the step: the four passes below, plus the guards between them.           |
| `Collision`      | The raycasts against the static objects and the tracked dynamic bodies.                            |
| `Stiffness`      | The solver that pulls every segment back to its target length.                                     |
| `Tracking`       | The query that finds the dynamic bodies around a rope.                                             |
| `Self-collision` | The pass that keeps a rope from folding into itself.                                               |
| `Forces`         | Gravity, wind and damping, accumulated into the particle accelerations.                            |
| `Verlet`         | The pass that moves every particle by its velocity.                                                |
| `Other`          | Attachments, the step signal and the profiler itself.                                              |
| `Remainder`      | The timestamps and guards between the constraint passes.                                           |

The active rows are ordered by measured cost, highest first. A pass the setup leaves idle reads `n/a` instead of `0.0 us`, and `Mesh rebuild` reads `0.0 us` in `Process` mode, where the rebuild is counted by `Off-step` instead.

## 4. What Each Setting Changes

The settings panel explains each row in its tooltip, so only the rows that move the measured numbers are grouped here.

* **Amount of work** - `Ropes` and `Particles` scale the field. `Preprocess` changes how long a rebuild takes, not the measured step.
* **Mesh rebuild** - `Mesh` `Ribbon` is cheaper than `Tube`, and fewer `Particles` means fewer vertices to rebuild. `Render` `Process` moves the rebuild to the process frame, where `Field` still counts it as `Off-step`; `Step` then only shows the simulation.
* **Simulation** - `Passes` multiplies `Stiffness`. `Collision` `None` removes collision and tracking, and `Type` decides which bodies are looked for. `Self collide` adds its pass, whose cost grows with the square of the particle count. Damping is part of `Forces`.
* **Dynamic bodies** - `Box count`, `Box size` and `Type` decide how much `Tracking` and `Collision` have to do. Boxes are placed at most one per rope cell.
* **Measuring** - `Warmup`, `Frames`, `Repeats`, `Pacing` and `Target tick` decide what a window covers and how it is shown; `Profiling` turns phase measurement off. `Output` and the two file paths decide what is written.
* **Sweep and comparison** - the rope and particle lists and `Reports` decide what a sweep measures; `Runs`, `Windows` and `Threshold` decide how two configurations are compared.

The layout and display rows only change the picture.

## 5. Reference Runs

The runs below were taken on one machine, so they say how the settings move a number rather than what a rope costs in general:

* **Machine**: Intel Core i5-14600KF, Windows, Godot `4.8-stable` (.NET), `1080p`, `160 Hz`.
* **Build**: the editor's `Debug` assembly, which is what `--path` and the editor run. A Release build is leaner, see the tip at the end.
* **Method**: every run starts from `Default` with the described change on top, and every row is a single 120-frame window after the warm-up. The `Repeat` row of a later window is where the run-to-run spread shows.

The field itself is `24` ropes of `20` particles hanging between two anchors `0.6 m` apart at `1.5 m` height, laid out on a `20 × 20 m` rectangle: the loops rest on the ground.

### Baseline

<img width="880" alt="Twenty-four ropes of the default field hanging as loops on the ground" src="https://github.com/Tshmofen/verlet-rope-4/blob/master/images/benchmark_baseline.png"/>

```text
VerletRope 2.3.1 (0daba02) benchmark | Godot 4.8-stable (official) | Windows
Intel(R) Core(TM) i5-14600KF | Debug Build | editor code

Frame    Mean 6.25 ms | p50 6.29 ms | p95 6.86 ms | p99 7.05 ms | 160 fps
Alloc    5.8 kB/frame | 15.6 kB/tick   Managed heap allocations only

Ropes    24 x 20 particles | field 20x20 pad 1 | anchor 1.5 gap 0.6 | 0 dynamic bodies
Setup    Ribbon mesh | PhysicsAndMovement | SlideStretch/StaticOnly | self off
Tuning   Stiffness 0.90 x2 | Damping 1.0 | Max hits 4 | Radius 0.12
Build    length 3.0 | box 0.5 | preprocess 60

Field    1.67 ms of a 16.67 ms tick (10.0%) | 45 ticks in 0.75 s (120 frames)
Tick     Mean 1.67 ms | p50 1.66 ms | p95 1.74 ms | p99 1.78 ms | 45 ticks
Step     Mean 69.6 us | p50 62.9 us | p95 91.0 us | p99 151.0 us | 1080 steps
Per step Simulation 12.8 us 18.3% | Mesh rebuild 55.1 us 79.1% | Other 1.8 us 2.5%
Per tick 24 ropes: 0.31 ms simulation | 1.32 ms rebuild | 0.00 ms off-step a tick
Limit    The whole step would fill a 16.67 ms tick with 239 ropes

                       us  of step
  Mesh rebuild       55.1  79.1%
  Constraints        11.1  16.0%
    Collision           7.7  11.0%
    Stiffness           3.1   4.5%
    Tracking            n/a
    Self-collision      n/a
    Remainder           0.4   0.5%   Timestamps and guards between the passes
  Forces              1.1   1.5%
  Verlet              0.6   0.8%
  Other               1.8   2.5%   Attachments, the step signal and the profiler
```

The baseline says this field is **not** simulation-bound: `79%` of a step is the mesh rebuild, and the constraint solve is `16%` of it. `Frame` sits at the display rate because the whole field is `1.67 ms` of a `16.67 ms` tick, and the `45 ticks in 0.75 s` beside `Field` shows why a window reports its ticks and seconds: `120` frames at `160 fps` is `0.75 s`, which holds `45` physics ticks.

### A denser field

<img width="880" alt="One hundred ropes filling the same twenty by twenty field" src="https://github.com/Tshmofen/verlet-rope-4/blob/master/images/benchmark_dense_field.png"/>

`Ropes` `100` packs the same rectangle four times as densely, and the cost follows the count: `Field` goes from `1.67 ms` to `6.49 ms` of the tick (`39.0%`), and `Limit` reads `256` ropes.

### Dynamic bodies

<img width="880" alt="The same field with red boxes placed at rope-cell positions under the ropes" src="https://github.com/Tshmofen/verlet-rope-4/blob/master/images/benchmark_dynamic_bodies.png"/>

`Box count` `40` asks for more boxes than the default field has rope cells, and `Type` `All` makes each rope track the boxes that spawn. The build places at most one body per rope cell: with the default `24` ropes it spawns `24` and skips the `16` requests that would reuse a cell. The picture shows the spawned boxes under the ropes; what they add is what `Tracking` and `Collision` report on your own run.

### Self-collision

<img width="880" alt="The field with self-collision on, where every loop is pushed open into a wide U" src="https://github.com/Tshmofen/verlet-rope-4/blob/master/images/benchmark_self_collision.png"/>

`Self collide` `On` with a `Radius` of `0.3` costs `2.8 us` a step here (`Self-collision`), one of the smaller rows in the tree and the one that changes the rope the most: the loops that hung as narrow V shapes are pushed open into wide U shapes, and their bottoms lift off the ground.

That pass compares the particles of one rope with each other, so its cost grows with the square of the particle count: barely visible at `20` particles, but this is the row to watch at really smooth ropes, where many more pairs find each other.

### Process rendering

`Render` `Process` moves the rebuild out of the physics step: `Mesh rebuild` reads `0.0 us`, `Step` reads `18.4 us`, and `Field` **grows** from `1.67 ms` to `3.97 ms` (`23.8%`) because the rebuild now runs every process frame, about `2.7` times a tick, and `Off-step` counts all `3.53 ms` of it. `Limit` drops from `239` to `100` ropes. `Tick` `p99` reads `8.13 ms` because one tick in the window stalled; the off-step cost is the same on every tick, so it moves the whole distribution rather than its tail.

That is the run to remember when a frame looks cheap: moving work out of the step does not remove it from the frame, it only moves it out of `Step`.

### The runs whose picture does not change

The remaining runs look like the baseline in the viewport, and all of their difference is in the numbers:

| Run             | What changed                   | What the report says                                                                                                                                                                   |
| --------------- | ------------------------------ | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| More particles  | `Particles` `60`               | `Step` `178.7 us` against `69.6 us`, of which `Mesh rebuild` is `139.4 us`. `Field` reads `4.29 ms` (`25.7%`) and `Limit` `93`.                                                        |
| Collisions off  | `Collision` `None`             | `Collision` and `Tracking` read `n/a`, the simulation part of the step drops from `12.8 us` to `4.8 us`, and the rebuild is untouched at `54.9 us`. `Field` reads `1.47 ms` (`8.8%`). |
| Tube mesh       | `Mesh` `Tube` and `Passes` `4` | `Mesh rebuild` `108.8 us` against `55.1 us`, and `Stiffness` `6.1 us` against `3.1 us`: a tube costs about twice a ribbon, and four stiffness passes cost about twice. `Field` reads `3.03 ms` (`18.2%`). |

## 6. Turning a Number Into a Budget

A run answers one question: how much of a tick does this field cost. Read it in this order.

1. **`Field`** - is the field run inside the tick at all? The row already compares it against `Engine.PhysicsTicksPerSecond`, so `16.67 ms` is one tick at `60 Hz`. Past it, the game is losing physics ticks (and lags a lot). `Field` includes the off-step rebuild, which is what makes the `Process` row bigger than the baseline instead of smaller.
2. **`Limit`** - how much room is left. It is the same budget read as a rope count, so the default field of `24` ropes has room for about ten times as many before the tick is full.
3. **`Per step`** and **`Off-step`** - where the tick goes. If `Mesh rebuild` dominates, the cheap wins are the mesh and not the physics: `Mesh` `Ribbon` before `Tube`, `Render` `Physics` before `Process`, and fewer `Particles` before anything on the collision side. If `Simulation` dominates, the pass that grew is in the phase tree, and the setting that owns it is in [What Each Setting Changes](#4-what-each-setting-changes).
4. **`Step`** - what one rope costs, which is the number to carry into a real scene: the per-rope step times the ropes per tick, plus whatever the rest of the game costs.

A field that is short on room is usually fixed in this order, cheapest change first:

* `Simulation Rate` and `Is Disabled When Invisible` on the rope, so a rope that is not moving or not visible does not step at all.
* `Simulation Particles` down, which scales the whole step before the mesh is even considered.
* `Render` back to `Physics` unless the rope is tied to something that moves between ticks.
* `Rope Collision Type` back to `StaticOnly`, or `Rope Collision Behavior` to `None` for ropes that only have to look right.
* `Mesh Type` back to `Ribbon` for ropes that are far away or thin on screen.

> [!TIP]
> Measure the thing you ship. The runs above are the editor's Debug assembly; a Release build runs the same scene with optimizations and without the editor-only per-tick work, and its numbers are the ones to plan with. To take one, export the project (the `Windows Desktop` preset builds the `ExportRelease` configuration) with `benchmark/benchmark.tscn` as its main scene and run the exported executable with `--headless`. The header of a report says which flavour it measured, and a game measures the same way through `RopeProfiler`, with the `Profiling` row switched off when the profiler's own cost matters. The project folder of an exported build is not writable, so a `res://` path there falls back to its `user://` copy with one warning, and the run still writes its JSON and CSV files, just under the user data folder.

## Need More Help?

If a setting does not move the number you expected, or a run of your own disagrees with the ones here, please open an [issue](https://github.com/Tshmofen/verlet-rope-4/issues) and attach the report the scene printed - it carries the field, the values it was built with and the window it measured, which is everything the scene needs to reproduce the run.

## See Also

- [FAQ](https://github.com/Tshmofen/verlet-rope-4/wiki/Guide-%E2%80%90-FAQ)
- [VerletRopeSimulated](https://github.com/Tshmofen/verlet-rope-4/wiki/Documentation-%E2%80%90-VerletRopeSimulated)
- [VerletRopeMesh](https://github.com/Tshmofen/verlet-rope-4/wiki/Documentation-%E2%80%90-VerletRopeMesh)
