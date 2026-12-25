# prlx status

**Current handoff** — ready for [M1](tasks/M1.md). Start with [CODEX_START.md](CODEX_START.md).

## What exists

The repository contains the English design and engineering brief, milestone cards, a maneuver fixture and a Python reference checker. A separate absolute-coordinate velocity Verlet calculation reproduced all three contact outcomes and stayed within approximately 1.1 mm of the analytic orbit after one hour. A deliberately incorrect capture result failed the checker. Those checks concern the numerical specification.

The C# library, Godot client, game tests and terrain import have yet to be implemented. No desktop frame rate has been measured.

## Decision record

| Status | Decision |
| --- | --- |
| Author confirmed | Lowercase `prlx`. Godot 4 .NET with C#. English documentation. MIT open source. Reuse in independent games and simulators is encouraged. |
| Author confirmed | Realistic orbits and handling, unlimited fuel, time acceleration, familiar constellations, multiple cameras, powered suit, future surface operations, interstellar gates and an undiscovered local gate. |
| Working defaults | Godot 4.8 .NET, .NET SDK 10, Forward+, single player, keyboard and mouse, Polish pilot UI with localization keys, 400 km practice orbit, early terrain trial at Atlas crater. |
| Open | Final vehicle design and ratings, hardware targets, location of the first gate, network topology, builders and the meaning of Gate Zero. |

## Next sessions

Finish outstanding acceptance items before declaring M1 complete. After M1 the recommended technical trial is [T1](tasks/T1.md), followed by [M2](tasks/M2.md). The author can change that order.

Append a dated entry after each session with tool versions, implemented behavior, test commands and results, unverified items, design changes and the next reproducible step. Keep personal paths and credentials out of this log.
