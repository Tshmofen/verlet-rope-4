# Performance

**This page covers how to measure what ropes cost, and what each setting of the bundled benchmark changes about that cost.**
The demo project ships a benchmark scene (`benchmark/benchmark.tscn`) that hangs a field of ropes and reports its cost per tick, and the runtime profiler (`RopeProfiler`) that the report is built from ships with the addon, so a game can take the same measurements without the scene.

The reference runs at the end were taken on a single machine and are there to show what the numbers look like, not to be copied as budgets: every project, build and CPU produces its own.

> [!TIP]
> The scene, the rig, the report and the settings panel are demo-side tools that live next to the demo scenes; the profiler they use is part of `addons/verlet_rope_4` and ships with the addon.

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

**The scene reports one window at a time**, defaulting to `120` frames, and skips the first `3` windows since a run is slower before it settles - the field is still hanging into its sag, the shaders are still compiling and the JIT is still busy. A report carries how many ticks and seconds its window actually held, because the same number of frames is a different window at 60, 160 or an uncapped headless rate.

Two numbers describe the field together:

* **`Field`** - the whole field's rope cost per physics tick: every measured step added up, divided by the ticks of the window, plus the rebuilds that ran outside a step.
* **`Tick`** - the distribution of that per-tick cost (`p50`, `p95`, `p99`), which a single mean hides. The profiler groups each step into the tick it ran in, so `Tick` is measured rather than extrapolated from one rope.

The three distribution rows (`Frame`, `Step` and `Tick`) report a mean, `p50`, `p95` and `p99` from the same window: frames from the frames it held, steps and ticks from the last `4096` the profiler kept, while the means still cover every step. When the step or tick ring holds fewer samples than the window counted, a line under the row says how many the spread covers: `Step` names the covered step count, and `Tick` says ticks without a rope step are not sampled - and names the `4096`-sample tick cap when that cap was reached.

**The profiler is not free**: every phase costs a pair of `Stopwatch.GetTimestamp()` calls and a dictionary update, and every step one physics tick lookup. That cost sits inside `Other` and is part of every `Field`. The `Profiling` row switches it off, which leaves the frame timing of a run without the profiler to compare against.

**A rope that draws outside the step is still counted.** `Render` `Process`, and a `PhysicsAndMovement` rope whose anchor moved between ticks, rebuild their mesh in the process frame instead of the physics tick. Those rebuilds are timed as `DrawOutsideStep`, summed over the window and divided by the ticks, so `Field` and `Limit` still include the most expensive part of the field. The `Off-step` row prints their cost per draw and per tick, and the in-step `Mesh rebuild` reads `0.0 us` when that is what happened.

**`Repeat`** prints the median step and median field and the range the step moved between, once two windows are remembered, over the last `Repeats` windows that measured rope steps. It is recent history kept across reports, not the set a sweep or comparison case folds, and it is the only row that shows how much a single window is worth.

**Each report is also an element of a JSON file** when the `Output` row is `Run`, and a sweep writes one object a case when it is `Sweep`; `Off` is the default and writes nothing, and the HUD's `Output` export is the same switch in a headless run. `JsonPath` opens at `res://.temp/verlet-rope-benchmark.json`, inside the project folder. A `Run` truncates the file, opens a `[`, writes one object per window separated by commas, and puts the closing `]` back after every write, so the file parses as an array whenever a write has completed, rather than only once the run ends; `Sweep` does the same for the case objects. When the project folder cannot be written at, a `res://` path falls back to the matching `user://` path with one warning, which is what lets an exported build write its files at all.

Every object starts with `schema` `2`. A window object then names the `engine` (version, OS, CPU, build, headless), the `run` it was measured under - addon version, commit, timestamp, `Output`, `is_profiling`, the sample, warmup and repeat settings, the target tick, the physics rate, frame pacing, VSync, the frame cap, the renderer, the GPU and the window size - the `rig` it was built from, the `window`, the `frame`, the `alloc` and the `step`, `tick` and `field` rows above, the `repeat` window, and the per-step phases in `phases_us`. That `rig` is the values the `Ropes`, `Setup`, `Tuning` and `Build` rows print, plus `rope_width` and the three flags the harness fixes so a measured rope never pauses or culls itself: `simulation_behavior` `Editor`, `visible_on_screen_notifier` false and `disabled_when_invisible` false. A `phase_parents` map puts `Collision`, `DynamicTracking`, `Stiff` and `SelfCollision` under `Constraints`, keyed by the same names as `phases_us`, so a consumer that adds the tree up does not count a group and its children twice. A case object carries the same `engine`, `run` and `rig` beside a `sweep` block (`case`, `cases`, `reports_per_case`, `rope_counts`, `particle_counts`) and a `case` block with the reports, frames, ticks, seconds and steps it folded, the `step` median, min, max, `p95` and `p99` in microseconds, the `field` median and extents in milliseconds, and the `tick` median and extents with both tails - each a median or an extent of the per-window means and per-window tails, not one statistic merged over every frame and step of the case. That is what a sweep, a spreadsheet or a diff of two runs reads.

The CSV a sweep writes is a case file beside a configuration sidecar. The case file has `21` trimmed header columns - `sweep_case`, `rig_ropes`, `rig_particles` and the `18` `case_*` metrics - and one row a case. The sidecar replaces the `.csv` extension with `-config.csv`: it carries `49` columns in one row, `run_*` (`22`, the engine, the machine, the build commit and the settings, including `run_is_profiling`), `sweep_*` (`4`, the total cases, the reports per case and the two count lists) and `rig_*` (`23`, the field snapshot with `RopeWidth` and the three fixed flags, without the case's rope and particle counts). The sidecar row is written with the first case, so its timestamp is that of the first case. A rope or particle list is joined with `;`, a cell that holds a comma, a quote or a line break is quoted, and every double uses the same canonical three-decimal text - invariant, with negative zero written `0.000` - while JSON stores the value parsed back from that text, so a spreadsheet row and the case metrics of its JSON object agree even at rounding ties.

The profiler is process-wide and belongs to the thread that steps the ropes: a snapshot clears what the steps are still accumulating into, so a game that steps ropes from a second thread needs the profiler on that thread alone. A snapshot or a change to `IsEnabled` while a measured step is open is refused, with a warning; both belong between steps, which is where the benchmark HUD takes its snapshots.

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

The windowed forms keep running until you quit them as they do from the editor; the `--headless` one sets `QuitAfterReports` to `2`, so it ends after two reports by itself. `Printing` is on by default, so the windowed and headless commands both print each report to the console; turning it off leaves just the drawn report in a window, and a headless run forces it back on with one line saying so. File output stays off, because `Output` still opens at `Off` and nothing is written until a run sets it to `Run`, or to `Sweep` on a node that sweeps - a window report left on `Sweep` warns once and writes no window object. `--path` runs the editor's Debug assembly and never builds it, so build before every measured run.

A headless run prints one `VerletRopeMesh` configuration warning per rope before the first report: the field builds its ropes with `UseVisibleOnScreenNotifier` off so nothing is culled, and the warning asks for that flag. It is expected, and it is why the first report of a log starts well below the top.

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
        GD.Print($"{profile.GetMicroseconds(RopePhase.Total):F1} us a step, {profile.Ticks} ticks, "
                 + $"{profile.GetOutsideMicroseconds(RopePhase.DrawOutsideStep):F1} us drawn off-step");
    }
}
```

`TakeSnapshot()` returns the mean per step of every phase, the per-tick totals and what the off-step phases took, then clears what it counted, so the node above reports a window of about ten seconds.

The profile is per step, so the cost of the whole field a tick is `GetMicroseconds(RopePhase.Total) * Steps / Ticks` microseconds - the same number the scene reports as `Field`, and the off-step phases add their own total on top.

The switch is off by default for the addon, costs almost nothing while it is off, and is global: it measures every rope that steps, including the ones the benchmark scene would not have built. The benchmark HUD is the one place that turns it on: it enables the profiler in `_Ready` and restores the previous state when it leaves the tree, which is why the scene's `Profiling` row opens on `On` and its phases are measured without anyone switching them on.

### The sweep

The `Sweep` node measures every combination of two lists of counts, `RopeCounts` and `ParticleCounts`, which open at `8, 16, 32` and `10, 20`. Both are edited from the panel like every other setting, as a comma-separated list, and the status above the buttons names the grid that will run: `Sweep 8, 16, 32 x 10, 20`. It wraps within the panel when the baseline prefix makes it longer. A sweep:

1. rebuilds the field for a combination and turns the per-window printing off,
2. waits out the same warm-up the report would, then collects `ReportsPerCase` windows,
3. prints one console line a case under a fixed compact header - the ropes, the particles, the reports it folded, the median step and its `p95` in microseconds, the median field in milliseconds, the tick `p95` and the steps - and, when `Output` is `Sweep`, writes the `21`-column CSV row of that case to `res://.temp/verlet-rope-benchmark-sweep.csv`, its one-row configuration sidecar to `verlet-rope-benchmark-sweep-config.csv`, and one object a case in the JSON array.

While a sweep runs, the progress block above its status shows the whole sweep's percentage and elapsed time. Its bar counts every planned window: the discarded warm-up windows and the collected windows, with the frames of the current window moving it before a report lands. The status names the current case, its counts and what the sweep is doing: `Sweep case 3/9 | 16x10 | warming up 1/3`, `window 2/3`, `rebuilding field`, or `finishing sweep`. Progress covers all cases and does not restart for the next one. The bar holds below `100%` while the final case and output are completed, then disappears as the results table opens. There is no remaining-time estimate. The `Ropes` and `Particles` rows follow the counts the sweep set rather than the ones it saved. Every row field is disabled while the sweep runs, and `Apply`, `Rebuild`, `Default`, `Set base` and `Compare` are off until it ends, because the sweep owns the field for as long as it measures. The `Sweep` button reads `Cancel` while it runs; cancelling stops before the current case completes, puts back the field, the printing and the quit-after setting the sweep opened with, and leaves the cases already printed and written. A completed sweep puts back those same settings. Each case snapshots the rig configuration; changing a rig setting outside the sweep, including during the pending rebuild before the case starts, aborts the sweep instead of mixing configurations. The sweep also freezes `IsQuittingWhenDone` for its plan, so editing it during the run does not change whether the headless sweep quits. The console closes a completed run with `sweep done` and a cancelled one with `sweep cancelled`; with `Output` `Sweep`, the case CSV holds its trimmed header and one row a case, its sidecar holds the header and one configuration row, and the JSON array holds one object a case. The array is closed again after every case, so a reader that opens it between cases finds valid JSON, while the case CSV, its configuration sidecar and the JSON array are released when the sweep ends. A sweep in `Off`/`Run` warns that it writes no sweep case files and measures anyway; with `Run`, the HUD can still write window reports. A sweep whose CSV, configuration sidecar or JSON paths collide warns and opens none of them, since no single file holds both a CSV and an array at once. The collision check covers every write candidate, including a `res://` path and its `user://` fallback, and treats case-only differences as equal on Windows.

A sweep that completes opens the results table described under [Results](#results). A cancelled sweep instead opens a partial table labelled `Sweep cancelled after N of M cases`, with the cases it finished before the cancellation.

`Sweep` stays off while either list is empty, and an entry that is not a count in the rig's range (1..200 ropes, 3..100 particles), or an empty field, keeps the list that is already there instead of measuring nothing.

The block below is the console of a small run, `RopeCounts` `2`, `ParticleCounts` `4` and `ReportsPerCase` `1`, so its one line is what a single window folded:

```text
ropes,particles,reports,step_median_us,step_p95_us,field_median_ms,tick_p95_ms,steps
2,4,1,38.960,57.900,0.078,0.276,20
sweep done
```

That console header is the compact one. The case file carries its `21` columns: `sweep_case`, `rig_ropes`, `rig_particles` and `case_*` (`18`, the counts, seconds, medians, extents and tails of the case). The configuration sidecar carries `49` columns: `run_*` (`22`, including the build commit, the frame pacing every row was written under and `run_is_profiling`), `sweep_*` (`4`, the total cases, the reports a case folds and the two count lists) and `rig_*` (`23`, the field snapshot with `RopeWidth` and the three fixed flags, but not the case's `rig_ropes` and `rig_particles`). The column names carry no spaces, every list is joined with `;`, and every double uses that same canonical three-decimal text (negative zero as `0.000`) while JSON stores the parsed-back value, so a case row and the case metrics of the same JSON object read alike.

With `Output` `Run` every window is an element of the JSON file; with `Sweep` each completed case is one object, so a sweep of six cases leaves six objects with their `rig.ropes` and `rig.particles` to group them by. A headless run has no panel to press `Sweep` on, so set `IsStartingOnReady` on the node (and `Output` to `Sweep` for the files), and it quits at the end when `IsQuittingWhenDone` is set.

### The comparison

`RopeBenchmarkRunner` compares two rig configurations under the same measurement settings. Press `Set base` to capture the rig values the field has now, change a setting, press `Apply`, then press `Compare`; the candidate is the rig configuration the scene has when `Compare` starts. Both arms use the same `SampleFrames`, warmup, sweep grid and frame pacing, so only the rig configuration differs between them. While it compares, the progress block counts every complete sweep of both arms, and its status names the overall run, the arm and the run's place within that arm, and the current sweep phase. With the default three runs per arm, an example is `Compare 3/6 runs | baseline run 3/3 | case 3/9 | 16x10 | window 2/3`. The bar continues across run and arm boundaries instead of starting again for each sweep, holds below `100%` through `finishing comparison`, then disappears as the results table opens. It reports elapsed time but no remaining-time estimate. The `Compare` button reads `Cancel`. Cancelling stops the active sweep, abandons the comparison without writing a result, puts back the candidate rig and the HUD and sweep state, and keeps the baseline for a retry; the `Sweep` button stays off while the comparison owns the field.

`Runs` sets how many complete sweeps each arm measures, from `1` to `10`, and opens at `3`; the baseline runs come first, followed by the candidate runs. `Windows` sets how many measurement windows each comparison case collects, from `1` to `10`, and opens at `3`; it is independent of the standalone sweep's `Reports` row, and a case's reported value is the median of its per-window means. `Threshold` opens at `2` percent. For each case and each of its `Step` median in microseconds, `Field` median and `Tick` median in milliseconds, the arm's value is the arithmetic mean of its runs. The change is `(candidate average - baseline average) / baseline average * 100`, and the change and the threshold both go through the same canonical three-decimal representation (invariant, negative zero normalized) before the verdict is decided; the JSON stores that rounded number, while CSV cells, tables and console rows print its canonical text. The change uses the unrounded arm averages, so recomputing it from the rounded averages shown need not match at a rounding boundary. A change whose absolute value is within the threshold is `no detectable change`; beyond it, a negative change is `faster` and a positive one `slower`. The verdict labels are `faster`, `slower`, `no detectable change` and `unavailable`. A metric is `unavailable` when any run reports a negative value for it, or when the baseline average is zero or less; both averages are still printed in either case, with `n/a` in the change column.

The comparison is written to `Compare path`, `res://.temp/verlet-rope-benchmark-compare.json` by default, as `schema` `2`: it records the `run` (with `output` `Compare` and `is_profiling`), the `comparison` settings (`runs_per_arm`, `windows_per_case` and `threshold_percent`), both rig `configurations`, every run with the medians of its cases, and per-case `baseline_average_*` and `candidate_average_*` values with their verdicts. The comparison sweeps write no case files of their own. The runner snapshots `Compare path` after its collision check and writes that path when the comparison completes; changing the export mid-run does not redirect the result. The HUD's window JSON is suspended while the comparison runs, then resumes through the same open array; windows written before and after the comparison remain in the file. The console labels each run and, when the comparison completes, ends with one row per case and metric; a cancelled one ends with `compare cancelled`. The runner puts back the candidate rig, the HUD and sweep paths, the sweep's count lists and reports per case, and the quit-after setting when it ends, leaving the HUD's output mode as it found it; a completed comparison clears the baseline, and an aborted or cancelled one keeps it. Removing the runner or the sweep from the scene tree during a run performs the same cleanup as cancelling it. If the rig leaves the scene tree, the active sweep or comparison aborts and the HUD stops publishing reports until a valid rig returns.

### Results

A completed sweep or comparison opens its results table automatically in the place the live report occupied. A cancelled sweep opens its partial table the same way. The table replaces the live report only while it is open; `Close` returns to the live report. `F2` shows or hides the live report while it is the visible slot, and is ignored while the results table is open, so it leaves the live report's remembered visibility unchanged for when the table closes.

The settings panel keeps a summary of the latest result beside the `Results` button: `Sweep complete | 6 cases`, `Sweep cancelled after 2 of 6 cases` or `Compare complete | 18 verdicts`, matching the first line of the table. Closing the table keeps that summary and the button, so the retained result can be opened again. Starting another run does not clear it; the next finished sweep or comparison replaces it. Only the latest result is kept in memory, and nothing is reloaded when the scene starts again. A cancelled comparison writes no result and leaves the previous table and summary unchanged.

The sweep table has one row per completed case, with its case number, ropes, particles, reports, median step and step `p95` in microseconds, median field and tick `p95` in milliseconds, and steps. Its heading records the count grid and reports per case. The comparison table has Step (us), Field (ms) and Tick (ms) rows for every case, showing the baseline average, candidate average, change and verdict; its heading records the configured runs per arm, windows per case and the threshold. With a zero baseline, both averages are printed even though the verdict is `unavailable`; the change and verdict follow the three-decimal rule above. `faster` and `slower` verdicts are highlighted, the other verdicts stay muted, and an unavailable change reads `n/a`. Both tables scroll when they exceed the window and have a `Copy` button that copies their plain text.

### Controls

| Control   | What it does                                                                                                         |
| --------- | -------------------------------------------------------------------------------------------------------------------- |
| `F1`      | Shows or hides the settings panel.                                                                                   |
| `F2`      | Shows or hides the live report while it is the visible slot. Ignored while the results table is open; the window keeps measuring while hidden. |
| `Performance guide` | Opens this page in the default browser.                                                                     |
| `Apply`   | Writes the staged rows as one batch; restarts the warm-up only when a changed row affects measurement.               |
| `Rebuild` | Rebuilds the field from the values the nodes already carry.                                                          |
| `Default` | Returns every row to the value it opened at, then applies; only changed rows are written, and the warm-up restarts only when one of them affects measurement. |
| `Sweep`   | Runs the rope/particle sweep described above. While it runs the button reads `Cancel` and stops the sweep; it is off while a list is empty, while rows are staged, or while a comparison is running. |
| `Set base` | Captures the current rig configuration as the baseline of the next comparison, and is off while rows are staged or a sweep or comparison runs. |
| `Compare` | Runs the three-runs-per-arm comparison described above. While it runs the button reads `Cancel` and abandons the comparison; it is off until a baseline exists, while rows are staged, while a sweep is running, or without a connected HUD and usable sweep counts. |
| `Results` | Opens the last completed sweep or comparison result in the report's place, and is off until a sweep or comparison produces one. |
| `Quit`    | Ends the run.                                                                                                        |
| `Copy`    | Copies the last live report, or the open results table, to the clipboard - the live report can also be printed to the console with `Printing` on, so a run can be logged instead. |
| `Close`   | Closes the results table and returns to the live report.                                                             |

A row is only staged when it changes and nothing is written until `Apply` since a rebuild is `Ropes × Preprocess` rope steps and not a free update. While rows are staged, `Sweep`, `Set base` and `Compare` are off and the status starts with `Apply first | `; pressing `Apply` or `Default` clears that state. While a sweep or comparison runs, every row field and the action buttons that consume the rig are disabled; the running operation's `Cancel` stays enabled. `Apply` with no changed value writes nothing, and output, sweep, comparison or display changes do not restart the warm-up.

Every setting row and action button shows a short explanation when hovered, matching the tables in [What Each Setting Changes](#4-what-each-setting-changes) and above. Hovering a file-path field also shows its full current value, including when it is too long to fit in the row.

Applying a changed measurement setting starts the warm-up over as well, so the first report after it does not measure the rebuild. A row whose value equals the node's current value writes nothing.

---

## 3. Reading the Report

<img width="880" alt="The report window of the benchmark scene" src="https://github.com/Tshmofen/verlet-rope-4/blob/master/images/benchmark_report.png"/>

The first line is the header: addon version and short build commit, then engine version and OS. The second line adds the CPU and build flavour. The full commit is recorded in the JSON and the CSV sidecar. The rest is grouped into what the window produced, what was measured, and how the step splits up.

| Row        | What it reports                                                                                                                                           |
| ---------- | --------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `Frame`    | Mean, `p50`, `p95` and `p99` of the process frame time, and the frame rate the mean implies. With VSync on it sits at the display's rate.                 |
| `Alloc`    | Managed heap allocated per frame and per tick, measured with `GC.GetTotalAllocatedBytes` - the garbage a step creates.                                    |
| `Ropes`    | The field: rope count \* particle count, the rectangle it is spread over and its padding, the anchor height and gap, and the amount of dynamic bodies. The rope, particle and dynamic-body counts use the report's green count colour; the geometry values stay white. |
| `Setup`    | The mesh type, the render mode, the collision behavior and type, and whether self-collision is on.                                                        |
| `Tuning`   | The rope knobs the numbers were measured with: stiffness and its pass count, damping, the max hits cap and the self-collision radius.                |
| `Build`    | The rope length, box size and preprocess steps the field was built with; preprocess decides how long a rebuild takes, not the measured window.            |
| `Field`    | What the whole field costs a tick against the tick it has to fit in, plus how many ticks and seconds the window held.                                    |
| `Tick`     | The same cost as a distribution: mean, `p50`, `p95` and `p99` of the ticks measured. Ticks no rope stepped in are not sampled.                            |
| `Step`     | A single rope step: mean, `p50`, `p95`, `p99` and how many steps the window counted.                                                                      |
| `Per step` | The step split into simulation, the in-step mesh rebuild and the rest.                                                                                    |
| `Off-step` | The mesh rebuild that ran in the process frame: microseconds a draw, milliseconds a tick, and how many draws it counted. Printed only when it happened.   |
| `Per tick` | The same split scaled to a tick: milliseconds of simulation, of in-step rebuild and of off-step rebuild.                                                  |
| `Limit`    | How many ropes of the measured field would fill the tick, which is the same budget read as a rope count. It is printed only when profiling is on and the field cost is positive; it says `whole step` when the window had rope steps, or `field` for a window with only off-step draws. |
| `Repeat`   | Median step and field of the last `Repeats` windows that had rope steps, plus the range the step moved between. Printed once two windows are remembered; this is recent history, not the current window or a sweep/comparison case's folded set. |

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

The top-level rows and the active `Constraints` passes are ordered by measured cost, highest first. Idle `n/a` passes stay at the bottom of `Constraints`, and `Remainder` closes that group.

A pass that the setup leaves idle reads `n/a` instead of `0.0 us`, e.g. a rope with `Collision` set to `None` has no `Collision` phase to report, etc.

`Mesh rebuild` reads `0.0 us` in `Process` mode, and the row then notes that the rebuild is counted by `Off-step` instead.

---

## 4. What Each Setting Changes

The settings panel is built from the exposed properties of the five benchmark nodes, so every row below is a property of `RopeBenchmarkRig`, `RopeBenchmarkHud`, `RopeBenchmarkSweep` or `RopeBenchmarkRunner`. The node paths, `QuitAfterReports` and the two flags a headless run sets (`IsStartingOnReady`, `IsQuittingWhenDone`) are left out of the panel; a headless run sets `QuitAfterReports` itself. Nothing about a run needs the inspector.

<img width="440" alt="The top of the settings panel, with the Field and Rope rows above the footer" src="https://github.com/Tshmofen/verlet-rope-4/blob/master/images/benchmark_settings.png"/>
<img width="440" alt="The bottom of the settings panel, with the Output, Sweep, Compare and Display rows above the results footer" src="https://github.com/Tshmofen/verlet-rope-4/blob/master/images/benchmark_settings_more.png"/>

### Field

| Row       | How it works                                                                                                                                                                              | Where it shows                                                                           |
| --------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------- |
| `Ropes`   | Amount of ropes in the field. The rectangle is shared, so more ropes pack the same area more densely.                                                                                     | `Ropes`, and every number that follows. `Limit` is the same budget read as a rope count. |
| `Width`   | Width of the rectangle the field is spread over, along `X`.                                                                                                                               | `Ropes` only - the layout costs nothing.                                                 |
| `Depth`   | Depth of the same rectangle, along `Z`.                                                                                                                                                   | `Ropes` only.                                                                            |
| `Padding` | Inset the field keeps from the edges of that rectangle. When it would leave less than `1 m` of span inside a side, the layout uses a smaller effective inset - down to `0` - so a short side keeps its full length; `Ropes` prints the configured value. | `Ropes` only. |
| `Anchors` | Height both anchors of every rope sit at. The default `3 m` rope sags about `1.45 m` below them, so `1.5` rests the loops on the ground and anything from `3` lifts them clear.           | `Ropes`, and how much of a rope collides with the ground or the boxes.                   |
| `Gap`     | Horizontal distance between the two anchors of one rope, which sets how much slack the hanging length has.                                                                                | `Ropes`, and the contacts a rope finds.                                                  |

### Rope

| Row          | How it works                                                                                                        | Where it shows                                                                                                           |
| ------------ | ------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------ |
| `Particles`  | Particles per rope, one segment less.                                                                               | Everything per step: `Verlet`, `Forces`, `Stiffness`, `Collision`, `Self-collision` and `Mesh rebuild` all grow with it. |
| `Preprocess` | Steps every rope is pre-processed with when the field is built, so it starts hanging instead of stretched straight. | `Build`; how long a rebuild takes, not the measured step.                                                                |
| `Length`     | Length of the rope laid between the two anchors.                                                                    | `Build`, and the shape: a shorter rope hangs tighter and touches less.                                                   |
| `Rope width` | Visual width of the rope mesh, which the simulation never reads.                                                    | Nothing - a wider ribbon draws the same particles in the same places.                                                    |
| `Passes`     | How many times the stiffness solver runs per step.                                                                  | `Stiffness`, and `Constraints` with it.                                                                                  |
| `Stiffness`  | Share of the correction the stiffness pass applies, where a lower value gives a softer rope.                        | It changes how the rope moves, no affect on costs.                                                                       |
| `Damping`    | Velocity damping of the whole rope.                                                                                 | `Forces`, where the damping is applied.                                                                                  |
| `Mesh`       | Ribbon or tube mesh.                                                                                                | `Mesh rebuild`, which is most of the step at the default field.                                                          |
| `Render`     | When the mesh is rebuilt: on the physics tick, on the physics tick plus movement, or every process frame.           | `Off-step` and `Field` - `Process` moves the rebuild to the process frame, where `Off-step` counts it.                   |

### Collision

| Row            | How it works                                                                                               | Where it shows                                                                                 |
| -------------- | ---------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------- |
| `Self collide` | Whether the self-collision pass runs at all.                                                               | `Self-collision`, which reads `n/a` while it is off.                                           |
| `Radius`       | Particle radius the self-collision pass keeps apart, which decides how many pairs it has to push.          | `Self-collision`.                                                                              |
| `Collision`    | Whether rope collisions are solved at all, where `None` is the physics-only measurement.                   | `Collision`, and `Tracking` with it, since a rope that collides with nothing tracks nothing.   |
| `Type`         | Which bodies the rope collisions look for: static only, dynamic only, or both.                             | `Tracking` reads `n/a` for `StaticOnly`, and `Collision` grows with the bodies a rope can hit. |
| `Max hits`     | Boxes one rope sorts out of the dynamic overlap query, which caps what a crowded field costs per particle. | `Collision`.                                                                                   |
| `Box count`    | Amount of boxes requested at rope-cell positions, one body per cell. Requests beyond `RopeCount` reuse a cell and are skipped; within the cells, a box whose position would overlap one already placed in a neighbouring cell is skipped. The build warns once with requested, spawned and skipped counts, separating cell reuse (lower `Box count` to `RopeCount`) from neighbour overlap (widen the field or shrink `Box size`). | `Ropes` shows the requested count, and `Tracking` once the collision type looks for dynamic bodies and a box is in reach. |
| `Box size`     | Size of those boxes; larger boxes overlap more neighbour cells and are skipped more often.                  | `Build`, and how much of a rope the boxes reach.                                               |

### Measure

| Row           | How it works                                                                                                  | Where it shows                                                                          |
| ------------- | ------------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------- |
| `Warmup`      | Windows discarded before the first report.                                                                    | Nothing - it decides when the first report lands, and applying a change starts it over. |
| `Frames`      | Frames per window.                                                                                            | How many samples every mean covers, and how many ticks the window holds.                |
| `Repeats`     | How many recent windows with rope steps the `Repeat` row keeps.                                               | `Repeat`, which needs at least two remembered windows to show anything.                 |
| `Profiling`   | Whether the phases are measured at all.                                                                       | `Step`, `Tick`, `Per step`, `Off-step` and the tree; `Field` reads "Nothing measured" off. |
| `Pacing`      | `Project` leaves vertical sync and the frame cap to the project and the command line; `Uncapped` disables vertical sync and the cap while the HUD is in the tree, then puts both back. A headless run records its VSync as `headless`. | `Frame`, and `run.frame_pacing`, `run.vsync` and `run.max_fps` in the JSON and configuration CSV. |
| `Target tick` | Tick a report compares the field against, where `0` follows the physics rate instead of a hardcoded `16.67`.  | `Field` and `Off-step` read against it, and the rope count `Limit` turns it into.       |

### Output

| Row         | How it works                                                                                                                                                                                                                                                              | Where it shows                                                     |
| ----------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------ |
| `Printing`  | Whether every report is printed as well as drawn, on by default; turning it off leaves the drawn report, and a headless run forces it back on with one line saying so.                                                                                                | The console, beside the report the window draws.                   |
| `Output`    | What the run writes to files: `Off` writes nothing, `Run` one report object a window, `Sweep` one object a case and the case CSV with its configuration sidecar; `Off` by default. A report left on `Sweep` warns once and writes no window object, and a sweep outside it warns that it writes no sweep case files; with `Run`, the HUD can still write window reports. | The JSON array, the case CSV and its configuration sidecar. |
| `JSON path` | Where the report file is written, `res://.temp/verlet-rope-benchmark.json` by default; blank leaves it unwritten, and a `res://` path that cannot be written falls back to its `user://` copy with one warning.                                                           | The array a sweep, a spreadsheet or a diff of two runs reads back. |
| `CSV path`  | Where the sweep case file is written, `res://.temp/verlet-rope-benchmark-sweep.csv` by default; blank leaves it and its sidecar unwritten, with the same fallback. The case file has `21` columns; its one-row configuration sidecar puts `-config.csv` in place of the case file's `.csv` and has `49` columns. | The case header and rows, and the configuration header and row, of every sweep. |

### Sweep

| Row         | How it works                                                                   | Where it shows                                                  |
| ----------- | ------------------------------------------------------------------------------ | --------------------------------------------------------------- |
| `Ropes`     | Rope counts a sweep measures, written as a comma-separated list.               | One line a case under the console header, and the status line.  |
| `Particles` | Particle counts the same sweep measures every rope count with.                 | The same lines, one case a pair of them.                        |
| `Reports`   | Windows collected for a case; the case's median is the median of their per-window values (the means for step, field and tick). | The `steps` column, and how long a sweep takes.                 |

### Compare

| Row         | How it works                                                                                   | Where it shows                                                   |
| ----------- | ---------------------------------------------------------------------------------------------- | ---------------------------------------------------------------- |
| `Runs`      | Complete sweeps each arm measures, from `1` to `10`; opens at `3`; their values are averaged. | The status line, results heading and how long a comparison takes. |
| `Windows`   | Measurement windows each comparison case collects, from `1` to `10`; opens at `3`, independent of `Reports`. | The results heading, comparison JSON and how long a comparison takes. |
| `Threshold` | Percentage an average change has to exceed before it can be called faster or slower.           | The verdicts of every case and metric.                           |
| `Compare path` | Where the comparison is written, `res://.temp/verlet-rope-benchmark-compare.json` by default; blank leaves it unwritten. The path is snapshotted after the collision check when `Compare` starts, so later edits do not redirect the running comparison. | The comparison document a later run can read. |

### Display

| Row         | How it works                                                                   | Where it shows                           |
| ----------- | ------------------------------------------------------------------------------ | ---------------------------------------- |
| `Font size` | Requested font size at `Ref width`, from `10` to `20` and opening at `20`; the settings panel and the report/results slot scale it with the viewport width, and fitting can reduce the effective size further when the pair or the panel's controls do not fit. | Every benchmark window - applying refits them. |
| `Ref width` | Reference viewport width for that font size, from `1536` to `3840` and opening at `1536`; narrower viewports scale it down and wider ones up to three times, after which fitting adjusts it to the available width. | Every benchmark window, the same way. |

The defaults are the densest settings: both rows can only make the text smaller at a given viewport width, while a wider viewport still scales the default text up, by at most three times the base. A windowed benchmark raises its minimum window width to the pair's width at the normal minimum font, `10`; a tiny viewport or the controls' own measured minimum can still make fitting go below that floor. The pair is otherwise fitted to the largest text that leaves both the settings panel and the report slot, their gap and their outer margins inside the viewport.

---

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

The first thing the baseline says is that this field is **not** simulation-bound: `79%` of a step is the mesh rebuild, and the constraint solve that makes the rope a rope is `16%` of it.

`Frame` sits at the display rate because a whole tick of this field is `1.67 ms` of a `16.67 ms` budget, and the `45 ticks in 0.75 s` beside `Field` is the same fact seen from the other side: the window counted `120` frames at `160 fps`, which is `0.75 s` and therefore `45` physics ticks. At `60 Hz` the same window would hold `2 s` and `120` ticks, so the tick count, not the frame count, is what makes two windows comparable.

### A denser field

<img width="880" alt="One hundred ropes filling the same twenty by twenty field" src="https://github.com/Tshmofen/verlet-rope-4/blob/master/images/benchmark_dense_field.png"/>

`Ropes` `100` packs the same rectangle four times as densely, and the cost follows the count: `Field` goes from `1.67 ms` to `6.49 ms` of the tick (`39.0%`), and `Limit` reads `256` ropes because `Field` is already two-fifths of the budget.

### Dynamic bodies

<img width="880" alt="The same field with red boxes placed at rope-cell positions under the ropes" src="https://github.com/Tshmofen/verlet-rope-4/blob/master/images/benchmark_dynamic_bodies.png"/>

`Box count` `40` requests more boxes than the default field has rope cells, and `Type` `All` makes each rope track the boxes that spawn. The build places at most one body per rope cell: with the default `24` ropes it spawns `24`, skips the `16` requests that would reuse a cell, and warns once with the requested, spawned and skipped counts instead of stacking boxes. The picture shows the spawned boxes under the ropes; what they add is what `Tracking` and `Collision` report on your own run, and this page quotes no reference numbers for the configuration.

### Self-collision

<img width="880" alt="The field with self-collision on, where every loop is pushed open into a wide U" src="https://github.com/Tshmofen/verlet-rope-4/blob/master/images/benchmark_self_collision.png"/>

`Self collide` `On` with a `Radius` of `0.3` costs `2.8 us` a step here (`Self-collision`), one of the smaller rows in the tree and the one that changes the rope the most: the loops that hung as narrow V shapes are pushed open into wide U shapes, and their bottoms lift off the ground.

That pass compares the particles of one rope with each other, so its cost grows with the square of the particle count: barely visible at `20` particles, but this is the row to watch at really smooth ropes, where many more pairs find each other.

### Process rendering

`Render` `Process` moves the rebuild out of the physics step: `Mesh rebuild` reads `0.0 us`, `Step` reads `18.4 us`, and `Field` **grows** from `1.67 ms` to `3.97 ms` (`23.8%`) because the rebuild now runs every process frame, about `2.7` times a tick, and `Off-step` counts all `3.53 ms` of it. `Alloc` goes from `5.8 kB/frame` to `8.1 kB/frame` and `Limit` drops from `239` to `100` ropes. `Tick` `p99` reads `8.13 ms` because one tick in the window stalled; the off-step cost is the same on every tick, so it moves the whole distribution rather than its tail.

That is the run to remember when a frame looks cheap: moving work out of the step does not remove it from the frame, it only moves it out of `Step`.

### The runs whose picture does not change

The remaining runs look like the baseline in the viewport, and all of their difference is in the numbers:

| Run             | What changed                   | What the report says                                                                                                                                                                                                                                                                                                        |
| --------------- | ------------------------------ | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| More particles  | `Particles` `60`               | `Step` `178.7 us` against `69.6 us`, of which `Mesh rebuild` is `139.4 us`, the rebuild expectedly scales with the particle count. `Field` reads `4.29 ms` (`25.7%`) and `Limit` `93`.                                                                                                                                      |
| Collisions off  | `Collision` `None`             | `Collision` and `Tracking` read `n/a`, the simulation part of the step drops from `12.8 us` to `4.8 us`, and the rebuild is untouched at `54.9 us`. `Field` reads `1.47 ms` (`8.8%`).                                                                                                                                      |
| Tube mesh       | `Mesh` `Tube` and `Passes` `4` | `Mesh rebuild` `108.8 us` against `55.1 us`, and `Stiffness` `6.1 us` against `3.1 us`: a tube costs about twice a ribbon, and four stiffness passes cost about twice. `Field` reads `3.03 ms` (`18.2%`).                                                                                                                    |

### All runs at a glance

| Run                            | Step       | Rebuild    | Simulation | `Field`               | `Alloc`         | `Limit`         |
| ------------------------------ | ---------- | ---------- | ---------- | --------------------- | --------------- | --------------- |
| Baseline                       | `69.6 us`  | `55.1 us`  | `12.8 us`  | `1.67 ms` (`10.0%`)   | `5.8 kB/frame`  | `239` ropes     |
| `Render` `Process`             | `18.4 us`  | `0.0 us`   | `16.7 us`  | `3.97 ms` (`23.8%`)   | `8.1 kB/frame`  | `100` ropes     |
| `Ropes` `100`                  | `64.9 us`  | `51.2 us`  | `12.2 us`  | `6.49 ms` (`39.0%`)   | `24.3 kB/frame` | `256` ropes     |
| `Particles` `60`               | `178.7 us` | `139.4 us` | `37.5 us`  | `4.29 ms` (`25.7%`)   | `14.3 kB/frame` | `93` ropes      |
| `Collision` `None`             | `61.4 us`  | `54.9 us`  | `4.8 us`   | `1.47 ms` (`8.8%`)    | `5.6 kB/frame`  | `271` ropes     |
| `Self collide`, `Radius` `0.3` | `73.8 us`  | `56.2 us`  | `15.8 us`  | `1.77 ms` (`10.6%`)   | `5.8 kB/frame`  | `225` ropes     |
| `Mesh` `Tube`, `Passes` `4`    | `126.4 us` | `108.8 us` | `15.8 us`  | `3.03 ms` (`18.2%`)   | `10.3 kB/frame` | `131` ropes     |

---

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

---

## Need More Help?

If a setting does not move the number you expected, or a run of your own disagrees with the ones here, please open an [issue](https://github.com/Tshmofen/verlet-rope-4/issues) and attach the report the scene printed - it carries the field, the values it was built with and the window it measured, which is everything the scene needs to reproduce the run.

## See Also

- [FAQ](https://github.com/Tshmofen/verlet-rope-4/wiki/Guide-%E2%80%90-FAQ)
- [VerletRopeSimulated](https://github.com/Tshmofen/verlet-rope-4/wiki/Documentation-%E2%80%90-VerletRopeSimulated)
- [VerletRopeMesh](https://github.com/Tshmofen/verlet-rope-4/wiki/Documentation-%E2%80%90-VerletRopeMesh)
