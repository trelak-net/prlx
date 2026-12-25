# prlx status

**Current handoff** — [M1.1](tasks/M1.1.md) supports manual and automatic docking in Polish and English. [T1](tasks/T1.md) has a playable Atlas crater trial. Run `tools/check.sh --game` and `tools/play.sh` from the repository root. For the optional terrain scene, [prepare the lunar data](README.md#atlas-terrain-trial) and press **F3** on the Ready screen.

## What exists

`Prlx.Simulation` integrates inertial flight at 120 Hz. The Godot client and `Prlx.Replay` use the same commands, station orbit, port measurements and capture logic. `examples/Coast` uses the library independently. The [numerical reference](reference/README.md) retains its own Python calculation and fixtures.

## Decision record

| Status | Decision |
| --- | --- |
| Author confirmed | Lowercase `prlx`. Godot 4 .NET with C#. English documentation. MIT open source. Reuse in independent games and simulators is encouraged. |
| Author confirmed | Realistic orbits and handling, unlimited fuel, time acceleration, familiar constellations, multiple cameras, powered suit, future surface operations, interstellar gates and an undiscovered local gate. |
| Working defaults | Godot 4.8 .NET, .NET SDK 10, Forward+, single player, keyboard and mouse, Polish on first use with English available, 400 km practice orbit, early terrain trial at Atlas crater. |
| Open | Final vehicle design and ratings, hardware targets, location of the first gate, network topology, builders and the meaning of Gate Zero. |

## 2026-12-25 — T1 scene setup

The loader reads each raster directly into its typed array and checks its length and digest. Worker threads sample independent rows. The main thread reuses the upload buffers and sends only the vertices each mesh uses.

One [benchmark](docs/atlas.md#frame-times) before and after the change on the Intel system below gave these results. The driver cache stayed in place.

| Measurement | Before | After |
| --- | ---: | ---: |
| Elevation loading | 116.74 ms | 99.42 ms |
| Mesh construction | 419.39 ms | 247.69 ms |
| Scene entry to second frame callback | 611.18 ms | 418.86 ms |
| Managed allocations during loading and mesh construction | 244.1 MiB | 94.5 MiB |
| Peak process RSS | 662 MiB | 501 MiB |
| Warm p95, high / low Sun | 14.64 / 14.41 ms | 12.97 / 12.91 ms |

`tools/check.sh --atlas` passed 53 tests, including two new checks for truncated and corrupt tiles. At 1280 × 720 the globe, crater, ridge and docking screenshots matched the previous build byte for byte. The next terrain check is a longer path across both sides of the local crop.

## 2026-12-25 — T1 first playable pass

The [Atlas scene](docs/atlas.md) contains a curved lunar surface and a fixed camera path with five inspection heights. Use **1** to **5** for the presets, **Space** to fly, **L** to change the sunlight, **F2** to change language and **F3** to return to docking.

### Measurements

- A fresh `python3 tools/prepare_atlas.py` run and an offline rebuild produced identical manifests and output hashes. Local heights range from −2,607.935 to −2,001.426 m. The five direct NAC comparisons had zero conversion error, including the center sample of −2,061.89599609375 m at column 2,496 and row 20,480.
- `tools/check.sh --atlas` passed 51 tests, the example, the independent M1 comparison and both headless launches. The measured-data test checks an independent point in each elevation layer, continuity across the grid and blend boundaries, and radial camera clearance at 4,801 positions. The default suite skips the data test. Both catalogs now have 77 messages.
- Used xdotool on Xvfb with Vulkan llvmpipe at 1280 × 720. Inspected the five presets with both Sun elevations, the generated rocks, low pass, language switch and return to docking. The software renderer served for image inspection only.

### Hardware run

Intel Iris Xe (RPL-P), Mesa 26.3.2, Vulkan 1.4.363, Godot 4.8 .NET Forward+, 1920 × 1080, V-Sync disabled. Gamescope used a separate headless display with Xwayland at 120 Hz. Godot rendered through the Intel GPU. The [benchmark](docs/atlas.md#frame-times) used 240 frames per pass.

| Pass | Sun | p50 (ms) | p95 (ms) | p99 (ms) | Worst (ms) | Peak RSS (MiB) |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| First | High | 12.39 | 15.32 | 16.20 | 40.93 | 656 |
| First | Low | 11.64 | 14.55 | 15.61 | 16.17 | 659 |
| Repeat | High | 12.57 | 15.53 | 16.82 | 18.17 | 660 |
| Repeat | Low | 12.03 | 15.51 | 16.17 | 16.40 | 661 |

Replacing per-fragment noise calculations with a seeded texture and mipmaps reduced warm p95 from 17.24 and 17.21 ms to below the 16.7 ms target on this machine. A separate first run with the new shader had a worst interval of 835.79 ms. The figures exclude scene construction.

### Limits and next step

All levels stay resident around the fixed track. The local 2 m grid covers a small part of Atlas. The first frame can stall, especially after shader changes. Some shadows show steps in low sunlight. Before extending the track, profile scene construction, check transitions on a wider route and reduce memory use. [M2](tasks/M2.md) covers free-flight navigation.

## 2026-12-25 — M1.1 interface language

Press **F2** or click **PL** or **EN**. The language changes immediately, including in help and on the contact screen. The client remembers the selection across exercise resets and restarts. The [README](README.md) shows the English chase view.

- `tools/check.sh --game` passed 44 tests, the example, the independent trace comparison and the headless client launch. The [catalog checks](tasks/M1.1.md) passed for 68 messages per language. The format placeholders matched.
- Checked both languages with xdotool on Xvfb and Vulkan llvmpipe at 1280 × 720 and 1920 × 1080. Switched during automatic flight, pause, help and rejection. The time and gap stayed fixed during pause. The Ready screenshots matched after restarting in each language.
- Used an isolated profile. An unknown language selected Polish. Switching to English preserved an unrelated setting. The desktop checks used software rendering. The next task is the separate T1 terrain scene.

## 2026-12-25 — Docking autopilot and thruster display

Press **4**, then **P** to watch the approach. The autopilot calculates force and torque from the current port geometry and relative motion at 120 Hz. It uses the same limits and contact checks as manual flight. Press **P** again or use a flight control to take over. After docking, press **U**, then **P** to clear the station and return.

### Checks

- `tools/check.sh --game` passed all 44 tests, the standalone example, the independent M1 trace comparison and the headless client launch. The autopilot tests cover manual takeover, drift, spin, large attitude errors, braking, release, pause and capture at 30, 60 and 144 Hz. The trace comparison covers the original manual cases.
- `dotnet build src/Prlx.Game/Prlx.Game.csproj --no-restore -warnaserror` and `msgfmt -o /dev/null src/Prlx.Game/pl.po` passed.
- Used xdotool on Xvfb with Vulkan llvmpipe and `--fixed-fps 10`. The client displayed contact at 100.00 s with a closing speed of 0.200 m/s and a lateral offset of 0.000 m. After release it displayed a second contact at 124.40 s. Checked pause, a brief manual input and reactivation in flight.
- Inspected all four cameras at 1280 × 720 and the chase view and F1 help at 1920 × 1080. The chase camera showed the right jets during the initial correction and the left jets during braking. Checked main thrust, reverse thrust in the station view, vertical thrust and all three rotations. The six command bars remain visible in the cockpit and ship port views during approach.

### Limits and next step

Guidance assumes the fixed station attitude in M1. If the remaining distance is too short to brake, contact can still fail. The exhaust shows the commanded forces and torques. The simulation applies these to the rigid body and does not model individual nozzle performance. Full-flight performance on a hardware GPU remains unverified. Run these checks again before [T1](tasks/T1.md).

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
