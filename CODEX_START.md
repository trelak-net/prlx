# First Codex assignment

Implement **M1 — First approach** in this repository. The intended result is a playable Godot .NET scene in which a pilot docks with a moving space station. The author works on Fedora in VS Code. Use C# for the game and flight model. Keep all project documentation in English.

Read [AGENTS.md](AGENTS.md), [STATUS.md](STATUS.md), [the design brief](docs/01-vision.md), [M1](tasks/M1.md) and its technical links. Check the actual state before editing. Finish any partial M1 work. If the milestone is already accepted, run its regression checks and report the next recorded task.

## Deliver this in one working session where feasible

1. Inspect the available .NET SDK and Godot .NET editor. Run `python3 tools/verify.py`. This establishes that the numerical reference is internally consistent.
2. Build the independent `Prlx.Simulation` library, automated tests and console replay tool. Read `reference/m1.json`. Generate `artifacts/m1.actual.json` from your implementation. Run `python3 tools/verify.py --trace artifacts/m1.actual.json`. Diagnose any difference before changing the implementation.
3. Connect the same core to a runnable Godot project. Implement six-axis flight, four cameras, relative docking instruments, capture, release, rejection, pause and reset. Use original, simple 3D geometry with legible lighting and a clear docking target. A directory skeleton or a design review alone does not complete this task.
4. Add a minimal, tested C# example using the core without Godot. Follow [the reuse guide](CONTRIBUTING.md). Include the license and any applicable notices.
5. Run the tests and try the scene. Write the actual Fedora build, test and launch commands in README. Update STATUS and report how to dock in under two minutes. Separate verified results from anything that still needs a machine with a display.

If the editor is missing, keep working on the library, tests and client files. If the SDK is missing, implement what can be checked locally and identify the remaining verification precisely. Preserve the author's chosen stack.

Scope ends at M1. Terrain, interplanetary flight, gates and story progression have separate tasks. Begin implementing after a short plan.
