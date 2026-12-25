# Architecture and reuse

The author selected Godot 4 .NET and C#. The suggested desktop baseline is Godot 4.8 .NET and .NET SDK 10. Check installed versions before pinning the project. The directories below are M1 deliverables.

## Dependency boundaries

| Path from repository root | Responsibility | Dependencies |
| --- | --- | --- |
| `src/Prlx.Simulation/` | Clock, double-precision math, rigid motion, ports, events and snapshots. | Standard .NET library in M1. |
| `src/Prlx.Game/` | `project.godot`, compatible C# project, text scenes, controls, cameras, HUD, shaders. | Godot .NET plus a project reference to Simulation. |
| `tests/Prlx.Simulation.Tests/` | Physics, thresholds, failure cases, release, repeatability and render cadence. | Simulation and test tooling. |
| `tools/Prlx.Replay/` | Console program that reads a scenario, runs the actual core and exports JSON. | Simulation, no graphics. |
| `examples/Coast/` | Small console example showing the core in a separate consumer. | Simulation, no game project. |
| `reference/` | Inputs and independent numerical expectations. | Fixtures and verification. Only necessary input data is shipped to the game. |
| `artifacts/` | Local traces, test reports, screenshots and measurements. | Ignored by Git. |

The core and example should build without the editor, Godot SDK packages or a running display. Keep the game in its own project. Use a core-only solution or explicit project paths for headless work. An ECS, accounts, a server and a plugin framework are unnecessary for M1.

### One rendered frame

1. An input adapter maps Godot actions to force and torque requests in body axes, indexed by tick. A different camera does not remap controls.
2. The clock calls `Step(command)` zero or more times. Manual control, tests and replay all enter through the same simulation boundary.
3. The simulation publishes a snapshot and discrete events. A capture event fires once. HUD, cameras and future telemetry sample the same time.
4. Subtract the view origin in double precision, rotate into the view frame and only then convert to Godot types. The scene displays these transforms. Do not feed renderer positions back into orbital state. Avoid double integration by `RigidBody3D`.
5. The HUD uses core port measurements. Use localized strings for the player and invariant decimal formatting in machine-readable files.

`reference/m1.json` is the canonical scenario. Add a repeatable build step that copies the required scenario to `res://data/` or an equivalent exportable resource. Ensure the export includes it and verify launch from another working directory. Keep test expectations, developer docs and story notes outside the exported project. Never let replay inputs steer a manual flight.

## Rendering at multiple scales

- **Distant objects.** Use a separate pass for star directions, the Sun and distant bodies. For a spherical body viewed from outside, angular radius is `asin(R/d)`. Preserve phase, occlusion and angular size when changing representations.
- **Nearby objects.** Use metres, a local depth range and actual models of the vehicle and docking geometry. Render extra feeds from their own poses at a configurable resolution. Reuse a single physical snapshot.
- **Surface.** Adopt a local tangent frame whose up direction follows the ground. Validate the [terrain trial](../tasks/T1.md) before extending it across the sphere. A cube sphere with six quadtrees is one option if borders stitch continuously.
- **Illumination.** Separate light input from observer exposure. Dark adaptation reveals faint stars. Store exposure, direction, time and field of view with scientific images.

Try Forward+ for desktop first. Profile the actual GPU, driver, CPU time, draw calls, uploads and memory. Build immutable arrays for terrain off the main thread where appropriate. Apply scene-tree changes on the main thread. A C# client can use the same Godot renderer and GPU shaders as a GDScript client. High visual quality depends on the data, materials, lighting, precision and streaming strategy.

## Persistence from M2

Version the save format. Preserve epoch, tick, frame and object IDs, positions and velocities in full precision, orientations, angular rates, active vehicle, connection state, assistance mode, maneuvers and data versions. Later include generator seeds, catalog versions, observations and transit state with a single persistent ship identity. Compare save → reload → 600 ticks to uninterrupted flight. A failed load must leave the last successful save intact.

## Developer references

- [Godot C# basics](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/c_sharp_basics.html) and [external editors](https://docs.godotengine.org/en/stable/tutorials/editor/external_editor.html)
- [Command line](https://docs.godotengine.org/en/stable/tutorials/editor/command_line_tutorial.html), [large-world precision](https://docs.godotengine.org/en/stable/tutorials/physics/large_world_coordinates.html) and [renderers](https://docs.godotengine.org/en/stable/tutorials/rendering/renderers.html)
