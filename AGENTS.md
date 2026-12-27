# Working on prlx

## Start each session

1. Read [STATUS.md](STATUS.md) and check the actual files and existing user changes. Follow the user's current task. For the initial build, read [CODEX_START.md](CODEX_START.md) and [M1](tasks/M1.md).
2. Read [the vision](docs/01-vision.md) and the technical pages linked by the task. The writer's notebook is optional for engineering work. It contains alternative story ideas.
3. Give a short plan and proceed with implementation in the same session. Work from this repository root. Do not create another nested `prlx` directory.
4. Use **English** for all repository documentation, source comments, examples, developer messages and identifiers. Converse with the author in Polish unless requested otherwise. Keep player-facing text localizable.

## Engineering commitments

- Use Godot 4 .NET with C# for the desktop client. Keep `Prlx.Simulation` a standalone .NET library, usable without Godot, a window, or a graphics driver. Use `Prlx.Game` for the client. The project name is lowercase `prlx`.
- SI units and explicit frames, double precision, a single authoritative simulation clock and a fixed step near contact. Convert to renderer coordinates after subtracting the local origin in double precision.
- Unlimited propellant, finite forces and torques. Preserve inertia. Stations move on orbits. A change of camera or reference frame cannot change physical motion.
- For each new or revised playable ship, run the [cockpit checks](tasks/M17.md#cockpit-visibility). Inspect the bow and the forward view at the berth and after release. Check the docking axis on camera **2** and the return to camera **1**.
- Use the same core for the client, replay tool and tests. Preserve the independence of the reference. Do not turn expected output into simulation input or weaken tolerances to make a regression pass.
- Player control transfers between the vehicle and a powered suit in a later milestone. Walking through interiors is deferred. Do not reveal the Solar System gate on a new save or resolve open story questions in engine code.
- Track measured, derived and generated values separately. Keep large external data out of the default checkout. See [THIRD_PARTY.md](THIRD_PARTY.md).
- Original code uses MIT. Preserve the root license, add `SPDX-License-Identifier: MIT` to new original source files where supported, and package the license with reusable builds. Avoid engine dependencies in the core. Preserve unrelated work and keep publication separate from local development.

## Finish each session

Run the applicable tests and try the playable path where graphics are available. Fix failures within scope. When a tool is unavailable, complete independent work and report which checks remain unverified. A reference-only pass cannot certify the implementation.

Update README with reproducible commands and STATUS with results, outstanding risks and the next task. Report exact commands, controls and observed limitations. Do not mark visual or interactive checks as passed based on headless logs.
