# Performance

**This page covers how to measure what ropes cost, and what each setting of the bundled benchmark changes about that cost.**
The demo project ships a benchmark scene (`benchmark/benchmark.tscn`) that hangs a field of ropes and reports its per-step cost, and a runtime profiler (`RopeProfiler`) that the report is built from, so a shipped game can take the same measurements without the scene.

The reference runs at the end were taken on a single machine and are there to show what the numbers look like, not to be copied as budgets: every project, build and CPU produces its own.

> [!TIP]
> The benchmark and the profiler are part of this repository, not of the addon archive - only `addons/verlet_rope_4` ships in the release, so the scene is a demo-side tool that lives next to the demo scenes.

---

## Contents

1. [What Is Being Measured](#1-what-is-being-measured)
2. [Running the Benchmark](#2-running-the-benchmark)
3. [Reading the Report](#3-reading-the-report)
4. [What Each Setting Changes](#4-what-each-setting-changes)
5. [Reference Runs](#5-reference-runs)
6. [Turning a Number Into a Budget](#6-turning-a-number-into-a-budget)

---

## 1. What Is Being Measured

The benchmark hangs a field of `VerletRopeSimulated` ropes between two anchors each and steps all of them every physics tick.

**The scene reports means over a window of `Frames` frames**, and skips the first `Warmup` windows since a run is slower before it settles - the field is still hanging into its sag, the shaders are still compiling and the JIT is still busy.

Every mean is taken over the window, the percentiles (`p50` and `p95`) come from the same samples, and both are worth measuring to make sure no stutters are present.

**The profiler is not free**: every phase costs a pair of `Stopwatch.GetTimestamp()` calls, a couple of percent of a step spread through the tree and inside the `Other` row.

---

## 2. Running the Benchmark

The scene is a regular scene of this project: it can be opened at `benchmark/benchmark.tscn` and run on its own like any other, and it exposes the default settings.

<img width="880" alt="The benchmark scene running with the settings panel on the left and the report on the right" src="https://github.com/Tshmofen/verlet-rope-4/blob/master/images/benchmark_layout.png"/>

### From the editor

1. Build the C# assembly first (`MSBuild` panel or `dotnet build`).
2. Open `benchmark/benchmark.tscn` and press **Run Current Scene** (or `F6`).
3. Wait for the first report, the warmup will take a few seconds before results appear.

### From a shell

```bash
godot --path <path-to-repo> res://benchmark/benchmark.tscn
godot --path <path-to-repo> --resolution 1920x1080 res://benchmark/benchmark.tscn
godot --headless --path <path-to-repo> res://benchmark/benchmark.tscn
```

The windowed forms keep running until you quit them as they do from the editor; the `--headless` one sets `QuitAfterReports` to `2`, so it prints two reports and ends by itself.

### In different project

The report is built from `RopeProfiler`, which is global and runtime switchable, so a game can measure the same phases without the benchmark scene:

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
        GD.Print($"{profile.GetMicroseconds(RopePhase.Total):F1} us a step over {profile.Steps} steps");
    }
}
```

`TakeSnapshot()` returns the mean of every phase since the previous snapshot and clears what it counted, so the node above reports a window of about ten seconds.

The switch is off by default, costs almost nothing while it is off, and is global: it measures every rope that steps, including the ones the benchmark scene would not have built.

### Controls

| Control   | What it does                                                                                                         |
| --------- | -------------------------------------------------------------------------------------------------------------------- |
| `F1`      | Shows or hides the settings panel.                                                                                   |
| `F2`      | Shows or hides the report. The window keeps measuring while it is hidden.                                            |
| `Apply`   | Writes the staged rows as one batch and starts the warm-up over.                                                     |
| `Rebuild` | Rebuilds the field from the values the nodes already carry.                                                          |
| `Default` | Returns every row to the value it opened at, and rebuilds only if one of them differs.                               |
| `Quit`    | Ends the run.                                                                                                        |
| `Copy`    | Copies the last report to the clipboard - the report is also printed to the console, so a run can be logged instead. |

A row is only staged when it changes and nothing is written until `Apply` since a rebuild is `Ropes × Preprocess` rope steps and not a free update.

Applying a change starts the warm-up over as well, so the first report after it does not measure the rebuild.

---

## 3. Reading the Report

<img width="880" alt="The report window of the benchmark scene" src="https://github.com/Tshmofen/verlet-rope-4/blob/master/images/benchmark_report.png"/>

The first two lines are the header: engine version, OS, CPU and build flavour. The rest is grouped into what the window produced, what was measured, and how the step splits up.

| Row        | What it reports                                                                                                                                           |
| ---------- | --------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `Frame`    | Mean, `p50` and `p95` of the process frame time, and the frame rate the mean implies. With VSync on it sits at the display's rate.                        |
| `Alloc`    | Managed heap allocated per frame and per tick, measured with `GC.GetTotalAllocatedBytes` - the garbage a step creates.                                    |
| `Ropes`    | The field: rope count \* particle count, the rectangle it is spread over and its padding, the anchor height and gap, and the amount of dynamic bodies.    |
| `Setup`    | The mesh type, the render mode, the collision behavior and type, and whether self-collision is on.                                                        |
| `Tuning`   | The remaining rope knobs the numbers were measured with: stiffness and its pass count, damping, the dynamic body cap and the self-collision radius.       |
| `Field`    | What the whole field costs per tick against the tick it has to fit in, and how many ticks the window contained.                                           |
| `Step`     | A single rope step: mean, `p50`, `p95` and how many steps the window counted. A grey note appears once the window holds more steps than the spread keeps. |
| `Split`    | The step split into simulation, mesh rebuild and the rest.                                                                                                |
| `Budget`   | The split scaled by the steps per tick, which is what the field costs one tick in milliseconds.                                                           |
| `Limit`    | How many ropes of the measured step would fill a whole tick, which is the same budget read as a rope count.                                               |
| Phase tree | The microseconds of every phase and its share of the step.                                                                                                |

### The phase tree

| Phase            | What it includes                                                                         |
| ---------------- | ---------------------------------------------------------------------------------------- |
| `Mesh rebuild`   | The mesh rebuild and its visibility update, measured only where the step itself draws.   |
| `Constraints`    | Every constraint solve of the step: the four passes below, plus the checks between them. |
| `Collision`      | The raycasts against the static objects and the tracked dynamic bodies.                  |
| `Stiffness`      | The solver that pulls every segment back to its target length.                           |
| `Tracking`       | The query that finds the dynamic bodies around a rope.                                   |
| `Self-collision` | The pass that keeps a rope from folding into itself.                                     |
| `Forces`         | Gravity, wind and damping, accumulated into the particle accelerations.                  |
| `Verlet`         | The pass that moves every particle by its velocity.                                      |
| `Other`          | Attachments, the step signal and the profiler itself.                                    |
| `Remainder`      | The timestamps and guards between the constraint passes.                                 |

A pass that the setup leaves idle reads `n/a` instead of `0.0 us`, e.g. a rope with `Collision` set to `None` has no `Collision` phase to report, etc.

---

## 4. What Each Setting Changes

The settings panel is built from the benchmark rig exposed properties, so every row below is a property of `RopeBenchmarkRig` or `RopeBenchmarkHud`.

<img width="440" alt="The Field and Rope sections of the settings panel" src="https://github.com/Tshmofen/verlet-rope-4/blob/master/images/benchmark_settings.png"/>
<img width="440" alt="The Collision and Measure sections of the settings panel" src="https://github.com/Tshmofen/verlet-rope-4/blob/master/images/benchmark_settings_more.png"/>

### Field

| Row       | How it works                                                                                                                                                                              | Where it shows                                                                           |
| --------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------- |
| `Ropes`   | Amount of ropes in the field. The rectangle is shared, so more ropes pack the same area more densely.                                                                                     | `Ropes`, and every number that follows. `Limit` is the same budget read as a rope count. |
| `Width`   | Width of the rectangle the field is spread over, along `X`.                                                                                                                               | `Ropes` only - the layout costs nothing.                                                 |
| `Depth`   | Depth of the same rectangle, along `Z`.                                                                                                                                                   | `Ropes` only.                                                                            |
| `Padding` | Inset the field keeps from the edges of that rectangle.                                                                                                                                   | `Ropes` only.                                                                            |
| `Anchors` | Height both anchors of every rope sit at. The default `3 m` rope sags about `1.45 m` below them, so `1.5` rests the loops on the ground and anything from `3` lifts them clear.           | `Ropes`, and how much of a rope collides with the ground or the boxes.                   |
| `Gap`     | Horizontal distance between the two anchors of one rope, which sets how much slack the hanging length has.                                                                                | `Ropes`, and the contacts a rope finds.                                                  |

### Rope

| Row          | How it works                                                                                                        | Where it shows                                                                                                           |
| ------------ | ------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------ |
| `Particles`  | Particles per rope, one segment less.                                                                               | Everything per step: `Verlet`, `Forces`, `Stiffness`, `Collision`, `Self-collision` and `Mesh rebuild` all grow with it. |
| `Preprocess` | Steps every rope is pre-processed with when the field is built, so it starts hanging instead of stretched straight. | How long a rebuild takes, not the measured step.                                                                         |
| `Length`     | Length of the rope laid between the two anchors.                                                                    | The shape: a shorter rope hangs tighter and touches less.                                                                |
| `Passes`     | How many times the stiffness solver runs per step.                                                                  | `Stiffness`, and `Constraints` with it.                                                                                  |
| `Stiffness`  | Share of the correction the stiffness pass applies, where a lower value gives a softer rope.                        | It changes how the rope moves, no affect on costs.                                                                       |
| `Damping`    | Velocity damping of the whole rope.                                                                                 | `Forces`, where the damping is applied.                                                                                  |
| `Mesh`       | Ribbon or tube mesh.                                                                                                | `Mesh rebuild`, which is most of the step at the default field.                                                          |
| `Render`     | When the mesh is rebuilt: on the physics tick, on the physics tick plus movement, or every process frame.           | `Mesh rebuild` and `Frame` - `Process` moves the rebuild out of the step, see the run below.                             |

### Collision

| Row            | How it works                                                                                               | Where it shows                                                                                 |
| -------------- | ---------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------- |
| `Self collide` | Whether the self-collision pass runs at all.                                                               | `Self-collision`, which reads `n/a` while it is off.                                           |
| `Radius`       | Particle radius the self-collision pass keeps apart, which decides how many pairs it has to push.          | `Self-collision`.                                                                              |
| `Collision`    | Whether rope collisions are solved at all, where `None` is the physics-only measurement.                   | `Collision`, and `Tracking` with it, since a rope that collides with nothing tracks nothing.   |
| `Type`         | Which bodies the rope collisions look for: static only, dynamic only, or both.                             | `Tracking` reads `n/a` for `StaticOnly`, and `Collision` grows with the bodies a rope can hit. |
| `Max hits`     | Boxes one rope sorts out of the dynamic overlap query, which caps what a crowded field costs per particle. | `Collision`.                                                                                   |
| `Box count`    | Amount of boxes dropped on the ground under the ropes, several to a cell once they outnumber the ropes.    | `Ropes`, and `Tracking` once the collision type looks for dynamic bodies.                      |
| `Box size`     | Size of those boxes.                                                                                       | How much of a rope the boxes reach.                                                            |

### Measure

| Row      | How it works                               | Where it shows                                                                          |
| -------- | ------------------------------------------ | --------------------------------------------------------------------------------------- |
| `Warmup` | Windows discarded before the first report. | Nothing - it decides when the first report lands, and applying a change starts it over. |
| `Frames` | Frames per window.                         | How many samples every mean covers.                                                     |

---

## 5. Reference Runs

The runs below were taken on one machine, so they say how the settings move a number rather than what a rope costs in general:

* **Machine**: Intel Core i5-14600KF, Windows, Godot `4.8-stable` (.NET), `1080p`, `160 Hz`.
* **Method**: Every run starts from `Default` with the described change on top.

The field itself is `24` ropes of `20` particles hanging between two anchors `0.6 m` apart at `1.5 m` height, laid out on a `20 × 20 m` rectangle: the loops rest on the ground.

### Baseline

<img width="880" alt="Twenty-four ropes of the default field hanging as loops on the ground" src="https://github.com/Tshmofen/verlet-rope-4/blob/master/images/benchmark_baseline.png"/>

```text
VerletRope benchmark | Godot 4.8-stable (official) | Windows
Intel(R) Core(TM) i5-14600KF | Editor Build

Frame   Mean 6.24 ms | p50 6.25 ms | p95 6.40 ms | 160 fps
Alloc   5.9 kB/frame | 15.7 kB/tick   Managed heap allocations only

Ropes   24 x 20 particles | field 20x20 pad 1 | anchor 1.5 gap 0.6 | 0 dynamic bodies
Setup   Ribbon mesh | PhysicsAndMovement | SlideStretch/StaticOnly | self off
Tuning  Stiffness 0.90 x2 | Damping 1.0 | Bodies 4 | Radius 0.12

Field   1.60 ms of a 16.67 ms tick (9.6%) | 45 ticks per 120 frames
Step    Mean 66.8 us | p50 61.0 us | p95 82.5 us | 1080 steps
Split   Simulation 12.4 us 18.5% | Mesh rebuild 52.9 us 79.1% | Other 1.6 us 2.3%
Budget  24 ropes at 24.0 steps per tick: 0.30 ms simulation + 1.27 ms rebuild
Limit   The whole step would fill a 16.67 ms tick with 249 ropes

                       us  of step
  Mesh rebuild       52.9  79.1%
  Constraints        10.7  16.1%
    Collision           7.4  11.1%
    Stiffness           3.0   4.6%
    Tracking            n/a
    Self-collision      n/a
    Remainder           0.3   0.4%   Timestamps and guards between the passes
  Forces              1.1   1.6%
  Verlet              0.6   0.8%
  Other               1.6   2.3%   Attachments, the step signal and the profiler
```

The first thing the baseline says is that this field is **not** simulation-bound: `79%` of a step is the mesh rebuild, and the constraint solve that makes the rope a rope is `16%` of it.

`Frame` sits at the display rate because a whole tick of this field is `1.60 ms` of a `16.67 ms` budget, and the `45 ticks per 120 frames` beside it is the same fact seen from the other side: the window counted `120` frames at `160 fps`, which is `0.75 s` and therefore `45` physics ticks.

### A denser field

<img width="880" alt="One hundred ropes filling the same twenty by twenty field" src="https://github.com/Tshmofen/verlet-rope-4/blob/master/images/benchmark_dense_field.png"/>

`Ropes` `100` packs the same rectangle four times as densely, and the cost follows the count: `Field` goes from `1.60 ms` to `6.45 ms` of the tick (`38.7%`).

### Dynamic bodies

<img width="880" alt="The same field with red boxes dropped under the ropes" src="https://github.com/Tshmofen/verlet-rope-4/blob/master/images/benchmark_dynamic_bodies.png"/>

`Box count` `40` drops boxes under the ropes, and `Type` `All` makes each rope track them: `Tracking` appears at `10.7 us` a step, `Collision` goes from `7.4 us` to `29.8 us`, and the simulation part of the step goes from `12.4 us` to `45.7 us` - close to four times the simulation cost for the same field.

The phase tree says where the extra went and `Field` says how much: the rebuild barely moves (`52.9 us` to `59.3 us`), so the tick grows from `1.60 ms` to `2.56 ms`.

### Self-collision

<img width="880" alt="The field with self-collision on, where every loop is pushed open into a wide U" src="https://github.com/Tshmofen/verlet-rope-4/blob/master/images/benchmark_self_collision.png"/>

`Self collide` `On` with a `Radius` of `0.3` costs `2.9 us` a step here (`Self-collision`), one of the smaller rows in the tree and the one that changes the rope the most: the loops that hung as narrow V shapes are pushed open into wide U shapes, and their bottoms lift off the ground.

That pass compares the particles of one rope with each other, so its cost grows with the square of the particle count: barely visible at `20` particles, but this is the row to watch at really smooth ropes, where many more pairs find each other.

### The runs whose picture does not change

The remaining four runs look like the baseline in the viewport, and all of their difference is in the numbers:

| Run             | What changed                   | What the report says                                                                                                                                                                                                                                                                                                                                                                                               |
| --------------- | ------------------------------ | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| Process drawing | `Render` `Process`             | `Mesh rebuild` reads `0.0 us` and `Step` drops from `66.8 us` to `14.4 us`, but the rebuild did not disappear: it moved to the process frame, which runs faster than the physics tick, so it now happens about `2.7` times as often. `Alloc` goes from `5.9 kB/frame` to `8.1 kB/frame`, since every rebuild allocates its arrays, and `Frame` stays at `6.25 ms` only because the frame still has room for them.  |
| More particles  | `Particles` `60`               | `Step` `176.3 us` against `66.8 us`, of which `Mesh rebuild` is `137.6 us`, the rebuild expectedly scales with the particle count.                                                                                                                                                                                                                                                                                 |
| Collisions off  | `Collision` `None`             | `Collision` and `Tracking` read `n/a`, the simulation part of the step drops from `12.4 us` to `4.8 us`, and the rebuild is untouched at `53.5 us`.                                                                                                                                                                                                                                                                |
| Tube mesh       | `Mesh` `Tube` and `Passes` `4` | `Mesh rebuild` `108.6 us` against `52.9 us`, and `Stiffness` `6.0 us` against `3.0 us`: a tube costs about twice a ribbon, and four stiffness passes cost about twice.                                                                                                                                                                                                                                             |

### All runs at a glance

| Run                            | Step       | Rebuild    | Simulation | `Field`               | `Alloc`         | `Limit`         |
| ------------------------------ | ---------- | ---------- | ---------- | --------------------- | --------------- | --------------- |
| Baseline                       | `66.8 us`  | `52.9 us`  | `12.4 us`  | `1.60 ms` (`9.6%`)    | `5.9 kB/frame`  | `249` ropes     |
| `Render` `Process`             | `14.4 us`  | `0.0 us`   | `12.9 us`  | `0.35 ms` (`2.1%`)    | `8.1 kB/frame`  | `1156` ropes    |
| `Ropes` `100`                  | `63.1 us`  | `49.8 us`  | `12.1 us`  | `6.45 ms` (`38.7%`)   | `24.9 kB/frame` | `258` ropes     |
| `Particles` `60`               | `176.3 us` | `137.6 us` | `37.2 us`  | `4.23 ms` (`25.4%`)   | `14.3 kB/frame` | `94` ropes      |
| `Collision` `None`             | `59.8 us`  | `53.5 us`  | `4.8 us`   | `1.47 ms` (`8.8%`)    | `5.7 kB/frame`  | `272` ropes     |
| `Box count` `40`, `All`        | `106.6 us` | `59.3 us`  | `45.7 us`  | `2.56 ms` (`15.3%`)   | `16.3 kB/frame` | `156` ropes     |
| `Self collide`, `Radius` `0.3` | `71.0 us`  | `54.0 us`  | `15.4 us`  | `1.74 ms` (`10.5%`)   | `6.0 kB/frame`  | `229` ropes     |
| `Mesh` `Tube`, `Passes` `4`    | `125.9 us` | `108.6 us` | `15.6 us`  | `3.02 ms` (`18.1%`)   | `10.3 kB/frame` | `132` ropes     |

---

## 6. Turning a Number Into a Budget

A run answers one question: how much of a tick does this field cost. Read it in this order.

1. **`Field`** - is the field run inside the tick at all? The row already compares it against `Engine.PhysicsTicksPerSecond`, so `16.67 ms` is one tick at `60 Hz`. Past it, the game is losing physics ticks (and lags a lot).
2. **`Limit`** - how much room is left. It is the same budget read as a rope count, so the default field of `24` ropes has room for about ten times as many before the tick is full.
3. **`Split`** - where the tick goes. If `Mesh rebuild` dominates, the cheap wins are the mesh and not the physics: `Mesh` `Ribbon` before `Tube`, `Render` `Physics` before `Process`, and fewer `Particles` before anything on the collision side. If `Simulation` dominates, the pass that grew is in the phase tree, and the setting that owns it is in [What Each Setting Changes](#4-what-each-setting-changes).
4. **`Step`** - what one rope costs, which is the number to carry into a real scene: the per-rope step times the ropes per tick, plus whatever the rest of the game costs.

A field that is short on room is usually fixed in this order, cheapest change first:

* `Simulation Rate` and `Is Disabled When Invisible` on the rope, so a rope that is not moving or not visible does not step at all.
* `Simulation Particles` down, which scales the whole step before the mesh is even considered.
* `Render` back to `Physics` unless the rope is tied to something that moves between ticks.
* `Rope Collision Type` back to `StaticOnly`, or `Rope Collision Behavior` to `None` for ropes that only have to look right.
* `Mesh Type` back to `Ribbon` for ropes that are far away or thin on screen.

> [!TIP]
> Measure the thing you ship. A field of identical ropes measured with the profiler off, a Release build and the same render mode as the game is a number you can plan with; an editor build with a debugger is less reliable.

---

## Need More Help?

If a setting does not move the number you expected, or a run of your own disagrees with the ones here, please open an [issue](https://github.com/Tshmofen/verlet-rope-4/issues) and attach the report the scene printed - it already carries everything needed to reproduce the run.

## See Also

- [FAQ](https://github.com/Tshmofen/verlet-rope-4/wiki/Guide-%E2%80%90-FAQ)
- [VerletRopeSimulated](https://github.com/Tshmofen/verlet-rope-4/wiki/Documentation-%E2%80%90-VerletRopeSimulated)
- [VerletRopeMesh](https://github.com/Tshmofen/verlet-rope-4/wiki/Documentation-%E2%80%90-VerletRopeMesh)
