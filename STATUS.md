# prlx status

**Current handoff** — [M1](tasks/M1.md) is playable. Run `tools/check.sh --game` and `tools/play.sh` from the repository root. See the [Fedora setup and controls](README.md). The next recommended task is [T1, the Atlas crater terrain trial](tasks/T1.md).

## What exists

`Prlx.Simulation` integrates inertial flight at 120 Hz. The Godot client and `Prlx.Replay` use the same commands, station orbit, port measurements and capture logic. `examples/Coast` uses the library independently. The [numerical reference](reference/README.md) retains its own Python calculation and fixtures.

## Decision record

| Status | Decision |
| --- | --- |
| Author confirmed | Lowercase `prlx`. Godot 4 .NET with C#. English documentation. MIT open source. Reuse in independent games and simulators is encouraged. |
| Author confirmed | Realistic orbits and handling, unlimited fuel, time acceleration, familiar constellations, multiple cameras, powered suit, future surface operations, interstellar gates and an undiscovered local gate. |
| Working defaults | Godot 4.8 .NET, .NET SDK 10, Forward+, single player, keyboard and mouse, Polish pilot UI with localization keys, 400 km practice orbit, early terrain trial at Atlas crater. |
| Open | Final vehicle design and ratings, hardware targets, location of the first gate, network topology, builders and the meaning of Gate Zero. |

## 2026-12-25 — First approach

Built on Fedora 45 x86-64 with .NET SDK 10.0.115, Godot 4.8.stable.mono.official.6b1d9928d, Forward+ and Python 3.15.3. The pilot interface uses a Polish translation file. The station follows the analytic circle with a fixed inertial attitude. The client embeds the scenario without the replay scripts.

### Automated checks

- `python3 tools/verify.py` passed the reference check before implementation.
- `tools/check.sh --game` passed in the working tree and in a new GitHub clone with an empty NuGet package directory. The script built the simulation solution and the client, ran 31 tests and the example, checked the trace and loaded the client from `/tmp`. The clone stayed clean.
- `dotnet run --project examples/Coast` reported a radius of 6,778,136.600000 m and a speed of 7,668.558341 m/s after 60 s.
- `dotnet run --project tools/Prlx.Replay -- reference/m1.json artifacts/m1.actual.json` generated the trace. `python3 tools/verify.py --trace artifacts/m1.actual.json` passed. After 432,000 free steps, the largest component errors were 0.000997 m and 0.000000855 m/s.
- `dotnet build src/Prlx.Game/Prlx.Game.csproj -c ExportRelease` succeeded. `dotnet pack src/Prlx.Simulation -o artifacts` produced a local package with the MIT notice.

| Approach | Result | Contact (s) | Lateral miss (m) | Closing speed (m/s) |
| --- | --- | ---: | ---: | ---: |
| align | Captured | 99.201484 | 0.000128 | 0.202796 |
| drift | Offset | 99.201484 | 0.506292 | 0.202796 |
| too_fast | TooFast | 30.335211 | 0.000038 | 0.700877 |

The tests cover inertia, torque, free spin, validation, pause, reset, rigid capture, release and contact between ticks. Identical commands at 30, 60 and 144 Hz produced the same capture. Tests with actual port rotations exposed rounding at 3° and 5°. Comparing the cosines now accepts both limits and rejects a 0.000000001° excess. A separate test starts the two lateral pulses at a gap of 0.60 m, as shown in the cockpit.

### Desktop checks

- Launched from `/tmp`. Inspected all four cameras and F1 help at 1280 × 720 and 1920 × 1080 on Xvfb with Vulkan llvmpipe. Checked Polish text, the Earth limb, the docking marker, dark surfaces and instrument contrast. Adjusted the station camera, fill light and chase framing after the first run.
- Sent keyboard events with xdotool and used the on-screen readings to choose the pulses. Switched views while paused and checked the unchanged time and gap. Docked with A, D and Shift+A. The joined ports had zero gap and drift. U gave a closing speed of −0.400 m/s. Capture armed again above 1 m.
- Held W to force a rejection. The contact screen showed both 4.477 m/s closing speed and 0.500 m lateral miss against their limits. The contact readings stayed fixed. Backspace restored the original Ready image. Also checked vertical thrust, pitch, yaw and roll in chase view.
- A separate 200-frame Ready run on Intel Iris Xe (RPL-P), Vulkan 1.4.363, 1280 × 720 with V-Sync reported 60 FPS in three samples. Use `tools/play.sh --resolution 1280x720 --print-fps --quit-after 200` to repeat it.

### Limits and next step

Software rendering sometimes triggered the slow simulation indicator. The clock caps catch-up at 100 ms per rendered frame and keeps each physics step at 1/120 s. The keyboard flight used a virtual X11 display, with a smaller window for the final corrections. The hardware run measured the Ready scene only. Sustained hardware performance during a full flight and a packaged desktop export remain unverified.

For T1, run the M1 checks first. Keep this scene available and start a separate terrain scene with a small, documented Atlas elevation crop. [M2](tasks/M2.md) covers navigation.
