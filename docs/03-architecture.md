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

## Science events and saves

**Proposed design for M18–M25.** Keep motion, commands, access decisions, measurements and event order in `Prlx.Simulation`. Godot renders the sky, frames and instruments from the same results. Camera, language, display rate and audio settings cannot change a reading. Keep SI units, double precision, explicit frames and the existing 120 Hz contact step.

Schedule the next relevant event for each instrument. During a long coast, process the events in order and solve [moving intersections](02-flight-model.md#radio-propagation) within the interval. An idle telescope requires no per-tick update. Bound advances by flight safety events and reviews. Keep precise physical times and specify the mapping to simulation ticks. The first visible tick must be at or after reception.

**Proposed boundary cases.** Order by physical time before using a stable sequence number to break ties. Process a prerequisite before its consequence. Test a cancellation just before, at and after acquisition starts. For the first trial require arrival strictly before the start. Treat validity and retention intervals as half-open. At expiry, reject a late command or report that a segment has expired. Use packet IDs to suppress duplicate deliveries. Confirm these tie rules before fixing a save schema.

| Future record | Data required for replay and recovery |
| --- | --- |
| Instrument | Stable ID, name, owner, permissions, capabilities, calibration, deployment mode, attachment or trajectory, pointing, schedule and storage policy |
| Command and packet | IDs, sender, recipient, time and position of emission, frame, payload, requested time, validity and links to requests, replies and cancellations |
| Observation | Device and observer, exposure interval, observer state, frame, field, pointing, calibration, data or reproducible inputs, uncertainty, source and retention status |
| Investigation | Candidate, linked observations, alternative fits, assumptions, residuals, confidence, predicted tests and revision history |
| Report | Author, contributors, evidence, access and publication policy, event, publication and receipt times, language resources and superseded claims |

Keep the world state separate from what each participant knows. Run previews on a copy of both. Editing or discarding a preview must preserve live clocks, devices, messages, bookings and claims. Store pending commands, packets in flight, scheduled work, replies, retention deadlines, publication history, delivery IDs and the versions needed to reproduce results. Keep manual slots separate from checkpoints. Specify migration defaults for older saves before changing the format.

The current [world](../src/Prlx.Simulation/World.cs) covers 730 days. Check the entire interval, including target emission, observation, campaign end and final reply. Show the data limit or explicitly identify an approximation. Never wrap dates. Use physical dates only inside verified coverage. Test geometry against independent cases. Sampled routes alone cannot establish continuous clearance or orbital stability.

## Developer references

- [Godot C# basics](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/c_sharp_basics.html) and [external editors](https://docs.godotengine.org/en/stable/tutorials/editor/external_editor.html)
- [Command line](https://docs.godotengine.org/en/stable/tutorials/editor/command_line_tutorial.html), [large-world precision](https://docs.godotengine.org/en/stable/tutorials/physics/large_world_coordinates.html) and [renderers](https://docs.godotengine.org/en/stable/tutorials/rendering/renderers.html)
