<p align="center"><img height="165" alt="Verlet Rope Logo" src="/icon.svg"/></p>
<h3 align="center">Verlet Rope</h3>
<p align="center">
  A versatile addon for implementing performant and realistic physics-based ropes in 3D scenes for Godot 4 .NET projects.
  <br>
  <a href="https://github.com/Tshmofen/verlet-rope-4/wiki"><strong>Explore Wiki Docs »</strong></a>
  <br>
  <br>
  <a href="https://github.com/Tshmofen/verlet-rope-4/releases">Releases</a>
  ·
  <a href="https://github.com/Tshmofen/verlet-rope-4/wiki/Guide-%E2%80%90-Installation">Installation</a>
  ·
  <a href="https://github.com/Tshmofen/verlet-rope-4/wiki/Guide-%E2%80%90-FAQ">FAQ</a>
</p>

# Godot 4 Verlet Rope (.NET)

It is an implementation of [Verlet Integration](https://en.wikipedia.org/wiki/Verlet_integration) for physics ropes on Godot 4.4 .NET similar to the ones seen in `Half-Life 2` or generally in `Source` engine.

This addon allows creation of dynamic and physics-based ropes, specifically offering following specialized nodes to fit different needs:

* **`VerletRopeSimulated`**: Customizable and performant node for visual ropes that react to wind, gravity, and collisions with smooth, realistic behavior.
* **`VerletRopeRigid`**: Node elevating internal rigid bodies for simulation, useful for cases that need ropes to physically interact with and push other objects in the game world.
* And corresponding utility **`Joint`** nodes allowing you to connect ropes to custom locations or physical objects limiting their movement.

> [!TIP]
> Don't forget to check out [GitHub Wiki](https://github.com/Tshmofen/verlet-rope-4/wiki) for additional details about addon, nodes properties, FAQs and guides! 

## Examples

<p align="center">
 <img height=260 src="/images/example_physics_01.gif"/>
 <img height=260 src="/images/example_physics_02.gif"/>
 <img height=260 src="/images/example_physics_03.gif"/>
 <img height=260 src="/images/example_game_01.gif"/>
</p>

## Features

1. **Generation of rope meshes** - either 2D ribbons or 3D tube meshes - using tessellation with Catmull-Rom splines.
2. **Two variants of rope simulation**: fully verlet-based (optionally affected by other bodies) and built-in physics-based (both affects and is affected by other bodies).
3. **Integrated joint nodes** allowing to connect ropes to other nodes and physical bodies, constraining their movement.
4. **Many adjustable parameters**: particle & segment counts; lengths & widths; custom simulation rates; wind & gravity forces; customizable damping; customizable visuals; and other fine-tuning settings specific to each rope variant.
5. **`VisibleOnScreenNotifier3D` optional support** (integrated and automatic) for performance improvements when required.
6. **Simulated advanced performance-friendly slide collisions** for `VerletRopeSimulated` with static mode `O(n)` and dynamic mode `O(n*m)` raycasts complexity (`n` - rope particles, `m` - affected dynamic bodies).
7. **Editor-specific tooling** to make ropes configuration easier.
   * Different `[Tool]` buttons for quick joint creation, rope resets, structure copying and quick configuration presets;
   * Internal meta-stamping for ropes duplication/copy-paste support;
   * Custom editor-collisions for precise rope click-selectors.
8. **Profiling Tools (+ UI)** - runtime `RopeProfiler` for measuring rope phase, step and tick costs from code, and a bundled UI benchmark scene with a configurable field of simulated ropes, live reports, sweeps, baseline comparisons and JSON/CSV result output.

## Installation

Ensure you have **Godot 4.8+ .NET** and the **.NET 10 SDK** installed.

1. **Download the addon** using latest link from the `Releases` section.
2. **Extract archive** by putting `addons/verlet_rope_4` folder into your project's `addons/` directory.
3. **Build the binaries** by running .NET build in open Godot project.
4. **Enable the plugin** in the project settings.

> [!NOTE]  
> Checkout full installation guide if you need additional details or demo steps at [this wiki page](https://github.com/Tshmofen/verlet-rope-4/wiki/Guide-%E2%80%90-Installation).

## Quick Start

The following nodes are being added to the `Create Child Node` menu, try them out yourself and see their corresponding wiki pages by the following links, you can find specific properties descriptions and recommendations there:

* **[`VerletRopeSimulated`](https://github.com/Tshmofen/verlet-rope-4/wiki/Documentation-%E2%80%90-VerletRopeSimulated)** -> `Node3D` - First of the two rope nodes, provides access to fully verlet-simulated rope with the most settings available.
  * **[`VerletJointSimulated`](https://github.com/Tshmofen/verlet-rope-4/wiki/Documentation-%E2%80%90-VerletJointSimulated)** -> `Node` - Corresponding simulated joint utility node.
* **[`VerletRopeRigid`](https://github.com/Tshmofen/verlet-rope-4/wiki/Documentation-%E2%80%90-VerletRopeRigid)** -> `Node3D` - Second rope node, provides access to rigid-bodies-based rope, that allows it to properly interact with physics. 
  * **[`VerletJointRigid`](https://github.com/Tshmofen/verlet-rope-4/wiki/Documentation-%E2%80%90-VerletJointRigid)** -> `Node` - Corresponding rigid joint utility node.
* **[`DistanceForceJoint`](https://github.com/Tshmofen/verlet-rope-4/wiki/Documentation-%E2%80%90-DistanceForceJoint)** -> `Node` - Utility node providing access to internal distance joint, can be used without ropes in case you just need to join two bodies based on distance. 
* **[`VerletRopeMesh`](https://github.com/Tshmofen/verlet-rope-4/wiki/Documentation-%E2%80%90-VerletRopeMesh)** -> `MeshInstance3D` - Utility node providing access to custom rope mesh generation, only works when particle positions are provided programmatically.

> [!WARNING]  
> Unfortunately C# XML documentation is currently not supported by Godot, please refer to the wiki pages until [corresponding issue](https://github.com/godotengine/godot-proposals/issues/8269) gets resolved.

For measuring rope costs, see the [Performance guide](https://github.com/Tshmofen/verlet-rope-4/wiki/Guide-%E2%80%90-Performance) and the [`RopeProfiler` documentation](https://github.com/Tshmofen/verlet-rope-4/wiki/Documentation-%E2%80%90-RopeProfiler) - the first covers the benchmark and reading its report, the second covers using the profiler in your own project.

## Tests

The repository ships an automated test suite that drives the rope simulation in a headless mode to test against real physics engine.

It can be run in the full demo project using `dotnet test`, see details at corresponding [test/README.md](/test/README.md).

### Performance Benchmark

The demo project includes a bundled UI performance benchmark tool at `benchmark/benchmark.tscn`. It uses [`RopeProfiler`](https://github.com/Tshmofen/verlet-rope-4/wiki/Documentation-%E2%80%90-RopeProfiler) to measure a configurable field of simulated ropes, report frame, step and tick costs, run sweeps and baseline comparisons, and export JSON/CSV results. See the [Performance guide](https://github.com/Tshmofen/verlet-rope-4/wiki/Guide-%E2%80%90-Performance) for usage, settings and reference runs.

<p align="center">
 <img height=260 src="/images/example_benchmark_live.png"/>
 <img height=260 src="/images/example_benchmark_compare.png"/>
</p>

## License & Thanks

Code and documentation are released under the [MIT License](/LICENSE).  
Big thanks to the creator of the [addon base for Godot 3](https://github.com/2nafish117/godot-verlet-rope) - [@2nafish117](https://github.com/2nafish117)!

<sub>That's it, enjoy cool ropes! - Timofey Ivanov / tshmofen</sub>
