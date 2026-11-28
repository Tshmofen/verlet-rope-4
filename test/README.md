# Tests

**The project ships with an automated test suite that runs its rope simulation.** The tests are written with [gdUnit4](https://github.com/godot-gdunit-labs/gdUnit4) and executed the usual .NET way - through `dotnet test` (or the IDE action):

```powershell
dotnet test VerletRope.csproj                                    # all tests
dotnet test VerletRope.csproj --filter 'Trait.lane=unit'         # unit tests only
dotnet test VerletRope.csproj --filter 'Trait.lane=integration'  # scene tests only
```

A `dotnet test` run executes the selected tests inside one headless Godot session, against the real 3D physics server. A single suite can be selected while iterating on it, either by name or by its fully qualified class:

```powershell
dotnet test VerletRope.csproj --filter 'FullyQualifiedName~SimulatedRopeTest'
dotnet test VerletRope.csproj --filter 'Class=VerletRope4.Tests.Unit.SimulatedRopeTest'
```

> [!NOTE]
> The engine prints leaked resource messages while the test host shuts down - they belong to the host, not to a failed test, so judge a run by its test results. An orphan count reported *during* a test (`Detected <N> orphan nodes during test execution!`) is the opposite: a node a test leaked, and a case to fix.

## Prerequisites

* **Godot .NET** - the engine executes the tests, so the version the project targets is required.
* **`godot.path`** - a gitignored file in the repository root naming that engine binary. Create it and write the absolute path of the `_console.exe` on a single line, for example:

```
E:\Apps\Godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe
```

The path is read during the build, which stays silent when the file is missing, while the test run fails and names the file it expects.

The gdUnit4 toolchain is restored for the `Debug` configuration alone, which is the one `dotnet test` picks by default. Otherwise the run fails with a message naming the configuration issue.

## Unit Tests

`test/Unit/` covers the addon code on its own: rope nodes, joints, particle data, mesh generation and the logic behind them.

A test creates the node it needs, writes the properties under test, steps the simulation by hand where the step matters and asserts on the result - the structure, states, configuration warnings, etc..

## Scene Integration Tests

`test/Integration/` drives the real scenes of `demo/examples/` and asserts on the physics invariants of each one.

For example, if the rope stays connected, keeps its length, its segments hold together, the body it pulls travels where it should and collisions stop it where they should.

Every suite loads its scene headless, applies what that scene needs to simulate without a camera and waits a fixed number of physics frames, then reports every goal it missed:

```
`5_fishing_rod` did not meet 1 goal(s):
  the demo cycle casts the line, phase is Casting
```

The waits are counted in physics frames and the host advances simulated time as fast as the machine can step it rather than in real time (`--fixed-fps` in `test/test.runsettings.template`), which is why the scene lane finishes in seconds instead of the ~40 s its frame counts add up to.

## Not Covered

Anything visual, any input and editor-only code. 

How a rope really looks is still checked by opening `demo/demo.tscn`. The engine output is not scanned for errors either, so whatever has to be guarded has to be written as an assertion.
