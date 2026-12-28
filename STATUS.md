# prlx status

**Current build** — Run `tools/play.sh` or select **prlx** in the desktop menu. Choose **New game → Kepler → Enter**. Use the [flight and measurement guide](README.md#fly-a-route-and-collect-measurements) and the [keyboard map](docs/keyboard-map.md). See the [roadmap](docs/06-roadmap.md#acceptance-work) for the next checks.

## 2026-12-28 — Flight, field work and observation integration

The three development branches now share one flight session. The pilot can [request a port](tasks/M26.md) after release, edit [station trips](tasks/M10.md), operate the [airlock](tasks/M16.md), install [instruments](tasks/M20.md) and return to a [moving probe](tasks/M21.md). The [measurement archive](tasks/M18.md) keeps the received data when the pilot recovers an instrument. The reference checks include a 95 s departure integrated from engine forces, insertion orbits, moving clearances and [Mars entry loads](docs/02-flight-model.md#mars-entry-loads).

### Checks on the merged build

- `tools/check.sh --atlas` with local data passed 327 simulation tests, the M1 reference replay, 542 headless control assertions, fleet and font checks and scene loads through T1. An earlier short headless menu run logged an ObjectDB cleanup warning on exit. The final run closed cleanly. The control test creates a directory at slot 30 to exercise the save error path.
- `python3 encyclopedia/check.py` checked 137 entries in each language and 283 links. The [itinerary command](README.md#fly-a-route-and-collect-measurements) reproduced 31 events with the final tick at 390795.
- Ran the [graphical check](README.md#check-maps-and-the-interface) with `switcherooctl launch tools/play.sh`, `--disable-vsync`, `--capture-review` and an isolated profile. All 724 assertions passed. The log identified the RTX 4060 Laptop GPU, NVIDIA 620.85.02, OpenGL Compatibility and a 1280 × 720 window on X11 screen 2. This was the built-in 3456 × 2160 panel. Checked the lunar portrait, region selection and observation comparison. The projected Mars limb was 97.78 pixels from center. The image measured 98 pixels.

### Landing timings

The [landing benchmark](tasks/M15.md#landing-benchmark) used the same GPU and screen, a new profile and an empty cache per run. Each row is a separate accelerated flight. The handover test takes control during descent and returns to guidance. The terrain preparation includes the translucent surface and exhaust materials.

| Run | Mean FPS | Minimum frames in one second | Longest frame (ms) |
| --- | ---: | ---: | ---: |
| Moon | 59.7 | 52 | 142.8 |
| Mars | 59.7 | 52 | 141.1 |
| Moon with handover | 59.8 | 52 | 140.5 |
| Mars with handover | 59.8 | 52 | 143.7 |

An earlier Mars handover with concurrent CPU work dropped to 18 frames in one second and a 719.3 ms frame. The isolated trials cleared the 30 FPS threshold. Individual stalls remain at terrain transitions. The tests used the dummy audio driver.

### Next checks

1. Profile the first terrain draw and the near-ground transition. Review both full descents at ×1 with sound. Check helmet and hatch visibility across all four ships.
2. Version the [Phobos motion model](docs/02-flight-model.md#phobos-reference-check) for saved flights. The maximum difference from MAR099 is 6,120.51 km in 48 hours. The diagnostic two-body integration reduces it to 301.54 km. Check active approaches and attached ships across any change to the shared track.
3. Extend itineraries to mixed surface and orbit destinations. The current editor supports station stops and local maneuvers between Earth stations. The Lagrange regions use controlled reference loops. The measurement comparison uses paired frames. See the [acceptance list](docs/06-roadmap.md#acceptance-work).

## 2026-12-28 — Docking reticle (FIX-066)

Only [camera 2](docs/flight-hud.md#what-changes-during-flight) draws the alignment reticle. The cockpit, telescope and exercise views follow the same rule. The selected port marker still tracks the port. The telescope centers the selected object and retains its observation markers.

The [rendered control check](docs/keyboard-map.md#menus-slots-and-profiles) passed 618 assertions at 1280 × 720 on the RTX 4060. It checked the center pixel at Atlas, after lunar docking, on **1 → 2 → 1** after release and on the telescope at 0.01°. The measured lit edge of Mars was 98 pixels from center. The prediction was 97.78 pixels. Use the same camera sequence when checking [new ships](tasks/M17.md#cockpit-visibility) and the M26 approach.

## 2026-12-28 — Flight clocks after manual release (FIX-065)

The [two HUD readings](README.md#time-acceleration) use the simulation tick. The second row shows total elapsed hours, minutes and seconds. The stopwatch appears only above ×1. Save labels retain real play time.

Godot supplied 2.27 seconds of frame time during a 4.14 second free flight sample at ×100 on Intel Iris Xe. The client now measures active flight with a monotonic timer. Through ×100 it carries pending steps across frames. The desktop launcher enables compiler optimization for the 120 Hz solver. Above ×100 the existing work limit can still reduce the effective rate near a station.

`tools/check.sh --atlas` passed 265 .NET tests, the M1 trace comparison and 478 control assertions. After Gemini released from Atlas, 12.5 seconds at ×100 advanced the clock by exactly 150,000 ticks (1,250 seconds). The checks include ×1, ×10, pause, the flight menu and the `125h20'10"` display.

On Intel, the readout advanced by 1,254 seconds between frames 12.544 seconds apart, including a deliberate stall. On the RTX 4060 at 1280 × 720, the ×100 sample averaged 60 FPS. The stopwatch disappeared at ×1 during pause and after resume. The test save contained 1,416.86 seconds of flight and 28.36 seconds of play. The existing 24-instance ObjectDB warning remains on short exits. Next, check the effective rate above ×100 near a station.

## 2026-12-28 — Docking request in free flight

**Planning only.** [M26](docs/06-roadmap.md#m26--request-docking-clearance-in-free-flight) covers local clearance, port selection and manual or automatic approach without a route in F4. The first check starts with manual release from Atlas D01 and a request for another port. The shortcut is open.

## 2026-12-28 — Review of PRs #5 and #6

### [PR #5](https://github.com/trelak-net/prlx/pull/5) · Planet maps and landing terrain (FIX-058 and FIX-064)

The pilot needs recognizable bodies across Destinations, cameras and the telescope. The [map set](assets/planets/CREDITS.md) covers 11 bodies. The 11 JPEG hashes match the manifest. The orbital review used Earth, the Moon, Mars, Mimas and Vesta. A dark meridian on Vesta came from the edge of the source sheet. The renderer now blends the printed borders on Vesta and Mimas before generating mipmaps. The check compares both edges in each row. At 1280 × 720, the telescope resolved the Mars limb at 98 pixels from center against 97.78 expected.

The merge keeps the off-center landing and walking frames from main. All four gear supports and the walking pilot sample [the same triangles](tasks/planetary-surfaces.md#surface-contact) as the renderer. When loading an older off-pad landing, the simulation checks the original contact before adjusting local height. The 29 surface and regional tests include a 75 m offset on each body, reload, invalid contact and ascent. The old Mars occlusion test sampled sky above the new slope. The revised test disables planetary disc masking for stars and requires zero star pixels through the opaque mesh.

**Limits.** The LOLA and MOLA templates cover fixed equatorial regions. The rotating color map uses the flight meridian. A feature seen from orbit can differ from the relief at the landing site. Vesta has generated polar fill. The fine detail and the gear footprint are generated.

### [PR #6](https://github.com/trelak-net/prlx/pull/6) · Settings, clocks and onboard research (FIX-047–053, FIX-055 and FIX-011)

The [settings](docs/keyboard-map.md#menus-slots-and-profiles) use inline values, separate selection and editing, and expandable control groups. Scrollbars show position. The upper right holds the story clock, active play time and multiplier. The merge retains manual drift, tilt and spin readings. The story starts on 28 December 2070 to include the archived S-17 dates. The orbital data keeps its original epoch.

**F6** in Information or Catalog opens the reader. A dedicated context lets **F1** and **F10** open help and the flight menu. Each layer retains its article ID and link index when the language or catalog changes. The registry has 106 commands in 28 contexts. `python3 encyclopedia/check.py` verified 137 Polish articles, 137 concise English entries and 283 directed references. Both translation files have 929 message IDs. The rendered checks cover the five catalog links in both directions in both languages, time and beacon values, numeric chevrons, saved controls and all three S-17 reports.

### Combined checks

Both builds passed with warnings treated as errors. `tools/check.sh --atlas` passed 265 .NET tests with the measured Atlas data, the independent M1 trace, 465 headless control assertions and the game scene checks. The short headless menu run still reports 24 ObjectDB instances at exit, as in the main build before the merges.

The [rendered checks](README.md#check-maps-and-the-interface) used disposable profiles and scripted keyboard and pointer input. The 1280 × 720 run passed 668 assertions with descent captures. The 1920 × 1080 and 3840 × 2160 runs each passed 644 assertions. The sampled frames show the transition to the final burn, touchdown and ascent on both bodies. In a separate restart check the game retained English, 70 percent master volume, manual time control, steady beacons and the secondary pause binding **M**. The frame checks used the Dummy audio driver.

[Landing benchmarks](tasks/M15.md#landing-benchmark) used Godot 4.8 .NET, OpenGL Compatibility, NVIDIA RTX 4060 Laptop GPU, driver 620.85.02 and an isolated 1280 × 720 Gamescope display. Each run used a fresh profile and cache. The test measures completed frames from the start of descent to the saved contact tick. It excludes site preparation and monitor presentation. The handover runs used **P**, a lateral thrust pulse and **P** again after three seconds.

| Flight | Mean fps | Minimum frames in 1 s | Longest frame interval | Contact tick |
| --- | ---: | ---: | ---: | ---: |
| Moon, automatic | 59.6 | 49 | 224.0 ms | 4,613,880 |
| Mars, automatic | 59.6 | 49 | 214.8 ms | 66,919,920 |
| Moon, pilot handover | 59.1 | 41 | 330.4 ms | 4,694,040 |
| Mars, pilot handover | 59.5 | 48 | 216.1 ms | 66,992,520 |

**Next check.** All four runs exceeded 30 frames in every rolling second. Profile the isolated long frames with a fresh shader cache. Check a full human-controlled descent and the horizon on other trajectories.

## 2026-12-28 — Manual flight and surface contact (FIX-056 and FIX-057)

Press **P** to take control during transfer, orbital maneuvers, station approach or descent. At a landing review, **P** starts the manual descent from the current orbit. Press **P** again to request a checked recovery. See [flight controls](README.md#take-control-during-a-flight) and [contact limits](README.md#follow-a-landing-on-the-moon-or-mars). At touchdown the first rendered frame and the automatic save use the same tick. The clock continues on the next frame.

- `tools/check.sh --atlas` passed 257 .NET tests, the independent M1 trace, 416 headless control assertions and the game scene checks. Godot reported an ObjectDB cleanup warning on headless exit. The rendered control check passed 509 assertions. The Polish landing HUD was inspected at 1280 × 720.
- The [simulation checks](tests/Prlx.Simulation.Tests/SurfaceTests.cs) use a scripted pilot with discrete thrust and torque pulses. The pilot flew from orbit to contact 75 m from the site center on both bodies. Save, reload, sample collection, return and ascent kept the landing position. Separate tests covered hard impact and handover from departure through docking approach.
- The [rendered checks](tasks/M15.md#landing-benchmark) ran on an RTX 4060 Laptop GPU with OpenGL at 1280 × 720. A lunar run under concurrent test load fell to 25 frames in one second. The table gives isolated results. Each minimum is the frame count in the slowest rolling second.

| Flight | Mean fps | Minimum frames in 1 s |
| --- | ---: | ---: |
| Moon, automatic | 59.9 | 58 |
| Mars, automatic | 59.9 | 57 |
| Moon, pilot handover | 59.9 | 57 |
| Mars, pilot handover | 59.9 | 57 |

**Integration.** The [regional terrain](tasks/planetary-surfaces.md) now supplies the contact heights. Generated gear points approximate the footprint. A human pilot still needs to assess the keyboard response during a full descent.

## 2026-12-28 — Direct landing plans (FIX-054)

Choose **Land on the surface** in F4. The preview, active route and HUD identify the site. The same ship enters orbit, corrects the orbit and lowers periapsis before braking. **O** adds a review after correction. The generated deorbit targets are 15 km above the Moon and 90 km above Mars. The trajectory uses powered arcs and one terrain region per body. The ground track after a delayed review depends on the departure time.

`PRLX_ATLAS_DATA="$PWD/local-data/atlas" dotnet test Prlx.slnx --no-restore -warnaserror` passed 240 tests. The tests include both bodies, a closed D01, a saved review, a second correction and touchdown. The rendered controls check on the RTX 4060 passed 505 assertions. See the [Mars preview](docs/f4/surface-plan.png). The next checks cover manual handover and terrain contact.

## 2026-12-28 — Cockpit reticle and destination globes (FIX-063 and FIX-064)

**FIX-063.** The [cockpit](docs/flight-hud.md#what-changes-during-flight) uses the physical port connection to control the reticle. Start a new game at Atlas D01. Press **2** to see the docking axis, **1** to return to the clear cockpit and **U** to release. The reticle returns at separation. The occupied berth and latch readings remain visible while docked.

The new rendered check reproduced the old reticle at Atlas before the fix. After the fix, the Godot client built with warnings treated as errors. The [rendered control suite](docs/keyboard-map.md#menus-slots-and-profiles) passed 503 assertions on the RTX 4060 Laptop GPU at 1280 × 720, including the cockpit after docking at the Moon and after departure. Separate captures confirmed both views at Atlas, the release sequence and free flight. `PRLX_ATLAS_DATA="$PWD/local-data/atlas" dotnet test Prlx.slnx --no-restore -warnaserror` passed 236 tests.

## 2026-12-28 — Player affiliation (PR #4, FIX-061 and FIX-062)

Start **New game**. Select a ship with **1–4** and an affiliation with **Q / E** or the chevrons. The [hangar](README.md#fly-between-earth-stations) updates the paint and markings. **Enter**, a double-click on the ship name or **Start flight** opens the live cockpit. The Time panel and the save list identify the affiliation. The [M17 review](tasks/M17.md#player-affiliation-review) records the integration decisions and fixes.

Both .NET builds passed with warnings treated as errors. `tools/check.sh --atlas` passed 236 tests, the independent M1 comparison, 410 headless control assertions and the scene checks. The [rendered control check](docs/keyboard-map.md#menus-slots-and-profiles) passed 499 assertions at 1280 × 720 on the RTX 4060 Laptop GPU. Separate English and Polish runs checked all 24 ship and affiliation combinations, the start button and a manual save and reload for Independent Gemini. A test copy of a version 6 save with the affiliation field removed restored the Meridian paint and EU flag for Gemini in playthrough 4.

The [flight benchmark](tasks/M17.md#flight-benchmark) checked 40 lamps, the 24 finishes and a POLSA Kepler flight to Zenith D01. At 1280 × 800 the minimum in a rolling second was 59 frames in the hangar and 53 during departure. This measures frames completed by Godot in a virtual display on the RTX 4060. The short capture scripts reported 24 ObjectDB instances at exit. The benchmark closed through the game menu without this warning.

The next [affiliation task](docs/10-field-science.md#affiliation-and-other-researchers) is to define how policies, equipment and resources affect a research assignment in M23.

## 2026-12-28 — Telescope field of view (PR #3, FIX-059 and FIX-060)

The [review and image comparison](tasks/M4.md#onboard-telescope-review) cover the draft, both rebase conflicts and the two defects found during the rendered check. To repeat the observation, start a flight at Atlas, press **I**, select **Mars**, press **Enter** and scroll up. The header now follows the camera. A distant planet becomes a disc as the angle decreases.

Both .NET builds passed with warnings treated as errors. `tools/check.sh --atlas` passed 229 tests, the independent M1 comparison, 380 headless control assertions and the scene checks. The [rendered control check](docs/keyboard-map.md#menus-slots-and-profiles) passed 467 assertions on the RTX 4060 Laptop GPU at 1280 × 720. At 0.01° the measured edge of Mars was 0.22 pixels from the predicted position. I checked the readout, F1 help and observation log response in English and Polish.

The renderer still draws up to two resolved discs at once. The measurement covers one observation from the starting berth. The short headless title run still reports 24 ObjectDB instances on exit. The next [observatory task](docs/06-roadmap.md#onboard-telescope) is manual pointing.

## 2026-12-28 — Flight clock (FIX-045 and FIX-046)

The pilot asked to keep flight running through milestones and to choose who controls time acceleration. Open [F10 → Settings → Time](README.md#time-acceleration). **Automatic** remains the default to preserve the familiar transfer and approach speeds. **Manual** keeps the selected speed. **×1 at events** returns to real time at maneuver boundaries and during final approach. The pilot decides when to accelerate again. The device stores this preference separately from flight saves.

An orbit review now delays the next maneuver while the ship continues around its host. The original departure state becomes stale as the ship and station move. When the pilot confirms, guidance calculates the next leg from the current state and checks clearance and thrust limits again. A successful checkpoint leaves the clock running. A failed automatic checkpoint during flight pauses the clock and reports the error. **Space** and **F10** still suspend flight on request.

**Verification.** Both .NET builds passed with warnings treated as errors. `tools/check.sh --atlas` passed 229 simulation tests, the independent M1 comparison, 369 headless control assertions and the scene checks. The [rendered control check](docs/keyboard-map.md#menus-slots-and-profiles) passed 455 assertions on the RTX 4060 Laptop GPU at 1280 × 720. I checked the Polish and English settings screens. The tests cover docking, insertion into orbit around Deimos, Mars transfer events at ×1,000,000 and the four-minute and 15-second landing thresholds. The Earth, Moon and Mars review tests delay the pilot's decision by 625 seconds and reload the saved orbit before departure.

**Limits and next check.** At high manual speeds, the client can reach its per-frame work limit near a port. It preserves every 120 Hz contact step, so the actual speed can fall below the selected multiplier. The short headless title run still reports 24 ObjectDB instances on exit. The next [M15 check](tasks/M15.md) is to fly both descents at ×1 and listen to the transition at touchdown on an audio device.

## 2026-12-27 — M15 terrain and frame rate (FIX-043 and FIX-044)

The [landing review](tasks/M15.md) covers the request, the rebase, the merge decision and the follow-up fixes. Kepler followed the regional crater to the landing site on both bodies. The updated terrain removed the cross and stripes visible from orbit. The Mars ridge covered the background stars. The Mars site was in sunlight and showed the ship's shadow. The Moon site was in darkness. The walking surface and the contact ticks stayed the same.

**Frame rate.** A lunar frame took 2.63 s during the first review. Timing the simulation separately from the draw showed that the renderer paused when the ground and the rocks first appeared. The client now prepares the materials before descent. The [benchmark](tasks/M15.md#landing-benchmark) uses Kepler, camera 4 and the Compatibility renderer at 1280 × 720 on the RTX 4060 Laptop GPU. Each run starts with an empty driver cache.

| Destination | Mean FPS | Minimum frames in one second | Longest frame interval | Saved tick at 120 Hz |
| --- | ---: | ---: | ---: | ---: |
| Moon | 59.5 | 48 | 245.6 ms | 4,613,880 |
| Mars | 59.3 | 36 | 443.4 ms | 66,919,920 |

**Verification.** Both builds passed with warnings treated as errors. `tools/check.sh --atlas` passed 226 tests, the independent M1 comparison, 314 headless assertions and the client scene checks. The [rendered session](docs/keyboard-map.md#menus-slots-and-profiles) passed 400 assertions. I reviewed the 500 m and 400 m transitions at ×1 in Polish on the Moon and in English on Mars. In a separate run with the Dummy audio driver, the lander channel fell to −100 dB within one second of contact on both bodies. The fan channel stayed at −3.88 dB.

**Limits and next check.** Each full second met the 30-frame target. Individual frames can still cause a visible pause. The measurements start at the landing command. Initial loading and material preparation can take additional time. The short headless title run still reports 24 ObjectDB instances on exit. The [remaining review](docs/06-roadmap.md#m15--continuous-landing-sequence) covers the complete flights at ×1 and listening to the transition on an audio device.

## 2026-12-27 — M15 integration and FIX-042

The [PR #2 review](tasks/M15.md) records the pilot's report, integration decisions and rendered checks. Landing and lift-off keep the selected camera. At the Mars orbit review, through braking and at touchdown, camera 3 showed the orbital station with its correct name in Polish.

Both builds passed with warnings treated as errors. All 27 surface, control map and receiver tests passed. The session check passed 312 assertions headless and 393 on the RTX 4060. The next check covers ground shading and stars visible through the terrain.

## 2026-12-27 — FIX-041

The [Atlas receiver](docs/02-flight-model.md#radio-propagation) accounts for Earth's motion on both legs. It keeps the camera pose at exposure and uses the station position one second later for transmission. Kepler requested an image at T+ 555525 s in polar orbit around Mars and received it 866.625 s later. An independent calculation agreed to the tick for all four request times. The three new regression cases failed on the previous build and passed after the correction.

**Verification.** `tools/check.sh --atlas` passed 221 tests, the reference comparison, 277 session assertions and the client scene checks. The [rendered session](docs/keyboard-map.md#menus-slots-and-profiles) passed 358 assertions. I checked the pending and delivered images in Polish and English at ×100 from Mars. The [flight benchmark](tasks/M17.md#flight-benchmark) on the RTX 4060 Laptop GPU at 1280 × 800 reached Zenith D01. The lowest one-second count was 44 frames at departure and 58 in the cockpit.

**Limits and next check.** The short headless title run still reports 24 ObjectDB instances on exit. Atlas images last for the current session. [M18](tasks/M18.md) covers saving and replaying pending requests.

## 2026-12-27 — FIX-040

The [camera readout](docs/flight-hud.md#what-changes-during-flight) clears the completed destination on orbit insertion and touchdown. The station shortcut offers its host body. The next check covers Atlas signal timing.

**Verification.** Both builds passed with warnings treated as errors. All 37 orbit, fleet and receiver tests passed. The session check reported 277 headless assertions and 358 on the RTX 4060. At 1280 × 720, I checked the four cockpits and hull views at Atlas, release and the approach to Zenith. At the 20 m hold, Alt+5 offered Earth. The telescope showed Deimos in front of Earth on arrival and Earth clear of the limb half an orbit later. The [cockpit](docs/cockpit.png) and [sunlight](docs/solar-glare.png) images show the updated HUD.

## 2026-12-27 — FIX-039

**Telescope.** The [Deimos test](README.md#fly-to-deimos) now rejects the Earth observation at T+ 552452 s and accepts it half an orbit later. The session test checks the foreground disc sent to the sky shader. All 48 orbit, world and receiver tests passed. The RTX 4060 session passed 352 assertions.

**Timing.** The first isolated catalog lookup took 90.6 ms including initialization. The next nine observation epochs took 4.5–7.6 ms each. Views at the same tick reuse the positions. The check tests the target center and treats bodies as spheres. The next checks cover the destination label after arrival and Atlas signal timing.

## 2026-12-27 — FIX-028 flight cameras

The [camera controls](README.md#fly-between-earth-stations) preserve the pilot's selection through release. Use Alt+4 for hull views, Alt+5 for the approved destination and Alt+3 for the Atlas Earth camera. The last received frame remains available during the next request. The receiver resets on load. M18 covers persistent science events and M20–M22 cover deployed probes.

**Verification.** After integration with FIX-034 through FIX-038, the builds passed with warnings treated as errors. The control registry and receiver tests passed all 19 cases. The session check passed 264 headless assertions and 345 rendered assertions on the RTX 4060 Laptop GPU. These include the [cockpit checks](tasks/M17.md#cockpit-visibility) for all four hulls. See the [review items](docs/06-roadmap.md#camera-review) for the next checks.

## 2026-12-27 — FIX-038

**Cockpit.** Camera **1** now shows the [bow at Atlas D01](docs/cockpit.png) and [in free flight](docs/solar-glare.png). Each M17 ship has its own eye offset and near clipping distance. Camera **2** looks along the docking axis and keeps the adapter out of view. The camera changes leave the simulation and saved ship poses intact.

**Checks.** `tools/check.sh --atlas` passed 212 simulation tests, the M1 comparison and 247 headless control assertions. The [rendered session check](docs/keyboard-map.md#menus-slots-and-profiles) passed 328 assertions at 1280 × 720 on the RTX 4060 Laptop GPU. Frame comparisons covered four ships in four poses. The [cockpit checks](tasks/M17.md#cockpit-visibility) include each new hull automatically. Visual inspection covered all four bows at the berth and after release, the docking view and the return to the cockpit.

**Frame rate.** The [flight benchmark](tasks/M17.md#flight-benchmark) ran three times at 1280 × 800 on the RTX 4060 Laptop GPU with OpenGL in Gamescope. The Kepler cockpit averaged 60 FPS in each run. Its lowest one-second count was 58. The first run failed the 30 FPS limit during external departure at 25 FPS. Two repeats completed the transfer to Zenith with minima of 58 and 59 FPS across all views. The last run used the original display settings.

**Limits and next check.** The cause of the single departure slowdown remains open. The short headless title run still reports 24 ObjectDB instances at exit. The [camera review](docs/06-roadmap.md#camera-review) covers cabin framing, adjustable exterior views and image sources.

## 2026-12-27 — FIX-036

**Sunlight.** At Atlas D01, Earth initially covers the Sun. Follow the [Kepler turn](README.md#find-the-sun-from-atlas) to see direct sunlight from the cockpit. The five flight cameras use the apparent solar radius and the visible fraction of the disc. The [glare shader](src/Prlx.Game/SolarGlare.gdshader) samples the depth of local geometry before the HUD draws.

**Checks.** `tools/check.sh --atlas` passed 212 simulation tests, the M1 comparison and 167 headless control assertions. The session test detected total eclipse at the berth, partial eclipse at T+ 00:29:08 and full sunlight at T+ 00:33:20. The rendered test passed 216 assertions on the RTX 4060 Laptop GPU, including the brightness comparison before, during and after a foreground object covered the Sun. The cockpit rendered 180 frames in 3.00 seconds of wall time at 1280 × 720 with the Sun in view. This sample used OpenGL Compatibility with Godot's `--fixed-fps 30` for the game clock. The build, formatting and message catalog checks passed.

**Limits and next check.** The camera effect approximates light scatter. The largest apparent overlap sets the eclipse fraction if two bodies cross the Sun together. The short headless title run still reports 24 ObjectDB instances on exit. The [camera review](docs/06-roadmap.md#camera-review) remains open.

## 2026-12-27 — FIX-037

**Flight start.** New game, Continue and Load game from the [main menu](docs/keyboard-map.md#screen-map) open the cockpit at ×1 for a cabin flight. Press **F1** for help. Loading through **F10** starts paused.

**Checks.** The session test passed 164 headless assertions and 209 on the RTX 4060 Laptop GPU. The simulation tick advanced before the first flight command. The new game and main menu load both showed D01 from the cockpit. C# formatting and the client build with warnings as errors passed.

**Next check.** Verify sunlight at the start of the Atlas orbit and after the station leaves Earth's shadow.

## 2026-12-27 — FIX-035

**Flight HUD.** [Reference frame](docs/flight-hud.md#what-changes-during-flight) identifies the station used for manual flight. The occupied berth appears while docked. Press **Space** to see the centered pause label.

**Checks.** At 1280 × 720 on the RTX 4060 Laptop GPU, the English and Polish displays showed the berth, pause and manual flight readings. The rendered control test passed 206 assertions, including clicks on the former shortcut areas. `tools/check.sh --atlas` passed 212 simulation tests, the M1 comparison and 161 headless control assertions. Formatting, the client build with warnings as errors and both message catalogs passed.

**Remaining checks.** The short headless title run still reports 24 ObjectDB instances on exit. Check the initial cockpit view and direct sunlight next.

## 2026-12-27 — M15 continuous landing

**Flight.** [Camera 4](README.md#follow-a-landing-on-the-moon-or-mars) follows the selected hull at constant range through lunar and Martian descent. The previous camera and ground switch at 500 m is gone. One rotating mesh extends the walking grid out to 64 km along each axis. The regional crater and ridges are generated. The site pose now carries the body's angular velocity at the pad. The HUD shows automatic guidance, time to contact and surface-relative motion. Warp is limited at 240 and 15 seconds before contact.

**Checks.** With .NET 10 and Godot 4.8 .NET, both `dotnet build Prlx.slnx -m:1 -warnaserror` and `dotnet build src/Prlx.Game/Prlx.Game.csproj -m:1 -warnaserror` passed. `dotnet test Prlx.slnx --no-build -m:1` passed 210 tests, including five [descent cases](tests/Prlx.Simulation.Tests/SurfaceTests.cs). The independent M1 replay comparison passed. The headless ControlsCheck scene passed 186 assertions including clock limits, the lunar camera transition and Mars arc endpoints. English and Polish catalogs have 883 matching keys.

**Remaining checks.** No graphical display was available. Review the [rendered sequence](docs/06-roadmap.md#m15--continuous-landing-sequence) on both bodies, including frame pacing, terrain shading, shadow distance and cabin audio. The separate measured Atlas terrain test was skipped because its offline data pack was unavailable. Next engineering work remains the M10 editor and replay checks.

## 2026-12-27 — FIX-034

**Manual flight.** After **U** completes, press **B** for a single stop or **Shift+B** for continuous assistance. The [manual controller](docs/02-flight-model.md#manual-flight-assistance) tracks the nearest station within 20 km. Outside this range it uses a free-fall reference with fixed axes. **W** brakes backward motion and **S** brakes forward motion. At zero speed, press the same key again or hold it for two more seconds to change direction.

**Checks.** `tools/check.sh --atlas` passed 212 tests and the independent M1 comparison. The [control checks](docs/keyboard-map.md#menus-slots-and-profiles) passed 159 assertions in headless mode and 201 on the RTX 4060 Laptop GPU. At Atlas, the English and Polish HUDs showed the forward prompt at zero speed. The Polish display then showed 0.19 m/s forward. At the lunar station, a short reverse pulse followed by **W** stopped the ship. A keyboard repeat kept it at zero. A second press started forward motion. Both builds passed with warnings as errors. C# formatting and both message catalogs passed verification.

**Remaining checks.** The short headless title run still reports 24 ObjectDB instances on exit. Check the first departure with a fresh shader cache on the next performance pass. The [camera review](docs/06-roadmap.md#camera-review) remains open.

## 2026-12-27 — FIX-030, FIX-031 and FIX-033

**Flight controls.** Use **U** at an occupied berth, then **F4** to [choose a destination in free flight](README.md#change-or-cancel-a-flight). In a transfer, inspect another station or orbit with **B**. Approval replaces guidance. **F4 → Tab → Enter** cancels the active route and runs the clock at ×1. The [flight model](docs/02-flight-model.md#route-changes-in-flight) keeps the ship's motion through both changes.

**Checks.** `tools/check.sh --atlas` passed 194 simulation tests, the independent M1 comparison and 146 headless session assertions. The [rendered control checks](docs/keyboard-map.md#menus-slots-and-profiles) passed 182 assertions on the RTX 4060 Laptop GPU. At 1280 × 720, Kepler left lunar D01 manually, started a Mars flight, changed to a Deimos orbit request and canceled into free flight. [Simulation tests](tests/Prlx.Simulation.Tests/TravelTests.cs) also cover release at Mars and Neptune, a change halfway to Mars, docking at the Moon and a new flight from a saved coast.

**Remaining checks.** The short headless title run still reports 24 ObjectDB instances on exit. The next performance check covers departure with a fresh shader cache. [FIX-028](docs/06-roadmap.md#camera-review) remains open for review.

## 2026-12-27 — FIX-029 and FIX-032

**Catalog and station checks.** At lunar D01 on the RTX 4060 Laptop GPU, the [catalog](README.md#keep-a-list-of-destinations) showed the prompt, then `mars` with alternating caret frames on pause. **Insert** selected Mars under **For later**. Both Nereus feed joints and both elbows kept the same local transforms while the clock advanced at ×10. The isolated headless controls run passed 129 assertions. The game build with warnings as errors and C# format checks passed. Both message catalogs compiled with existing header warnings.

## 2026-12-27 — FIX-028 camera review

**Open for design review.** The [camera proposal](docs/06-roadmap.md#camera-review) covers the cabin, exterior cameras, telescope and received images. The game and [flight controls](README.md#fly-between-earth-stations) are unchanged.

**Rendered checks.** The check covered views **1–5** on Kepler, Polaris, Manta and Gemini at Atlas D01, at 1280 × 720 on the RTX 4060 Laptop GPU. View **4** showed each ship attached. Enabling the exterior for one diagnostic frame in **1** blocked the view outside on all four ships. Review the cabin geometry before choosing camera positions.

On Kepler, **F3 → Mars → Enter** opened the telescope. Two presses of **Esc** restored the exact frame from **4** while paused. After **U** and release, **3** still showed Atlas while the HUD identified Zenith B / D01. Check both the image source and the destination in the next HUD review.

## 2026-12-27 — FIX-027

The [hangar](README.md#fly-between-earth-stations) types the ship name, dimensions, mass and port position at 34 characters per second. The cursor blinks once a second. Selecting a different ship restarts the text. **Enter** and a double-click on the ship name work during typing. Gemini keeps the EU flag with every paint scheme. The same rule applies to existing saves.

**Rendered checks.** Polish and English captures at 1280 × 720 and 3840 × 2160 showed the text advance, the cursor blink and the text restart. A full rotation of each ship at 1280 × 720 put the lowest point of Polaris at row 562. The text starts below it. On the RTX 4060 Laptop GPU, the Meridian and Asterion versions of Gemini used the EU texture in the hangar, in flight and after loading the checkpoint at 1920 × 1080.

**Tests.** `tools/check.sh --atlas` passed 189 simulation tests, the independent M1 comparison, 124 session assertions and the headless scene checks. The [windowed controls run](docs/keyboard-map.md#menus-slots-and-profiles) passed 160 assertions on Intel Iris Xe. The build with warnings as errors, `dotnet format` verification and both translation checks passed.

**Frame rate.** In the [flight benchmark](tasks/M17.md#flight-benchmark) on the RTX 4060 Laptop GPU at 1280 × 800, the four hangar views maintained at least 56 frames in every measured second across three runs. During departure from Atlas, the first run dropped to two frames in one second. The next two flights completed docking at Zenith with minima of 45 and 59 FPS. The cause of the first drop remains open. Check departure with a fresh shader cache on the next performance pass.

## 2026-12-27 — FIX-026

The game disables the depth prepass for the project. Depth testing, normal maps, lights, shadows, MSAA and camera settings stay in place. On Intel Iris Xe, [frame comparisons](docs/hull-flicker.md) showed 96.9–99.8% fewer large color changes on the four docked ships. All 236 running pair counts matched the reference with the prepass off. The paired recordings showed no isolated white flashes unique to the corrected Atlas or hangar views. Kepler also showed fewer changes after release.

**Flight checks.** The [flight benchmark](tasks/M17.md#flight-benchmark) completed Atlas D01 to Zenith D01, including the 20 m hold, capture, hatch motion and checkpoint. The minimum was 57 FPS at 1280 × 800. The [rendered checks](docs/hull-flicker.md#flight-verification) covered the hangar, five camera views, telescope, docking and the opening views of five Forward+ scenes.

**Regression checks.** `tools/check.sh --atlas` passed 189 simulation tests, the independent M1 comparison, 120 session assertions and the headless scene checks. The [exterior check](tools/check_exteriors.gd) also rejected a temporary project with the prepass enabled. The [windowed controls run](docs/keyboard-map.md#menus-slots-and-profiles) passed 155 assertions at 1280 × 720. The short headless title run still reports 24 ObjectDB instances on exit.

**Second GPU.** On the [RTX 4060 Laptop GPU](docs/hull-flicker.md#other-renderers), the prepass setting had no effect on the count of changed pixels for any of the 236 running pairs. On Intel, two isolated high-contrast edges still changed at the stricter threshold in the docked runs.

## 2026-12-27 — F4 Destinations

The [planner and acceptance report](docs/f4-review.md) cover FIX-023 and FIX-024. A new game starts with nearby places. Use **Insert** in F3 to pin a destination. **F4** sends the selected object to a draft and **Shift+F4** requests an orbit. Press **B** for the timeline and **Enter** on a ready preview to approve. In flight, F4 shows the live target and phase. A diversion requires separate approval. Version 6 saves accept optional pins and confirmed visits. A missing catalog ID stays unavailable until removed.

**Game checks.** `tools/check.sh --atlas` passed 189 simulation tests, the independent M1 comparison, 120 headless session assertions, fleet and font checks and the remaining scenes. `dotnet build src/Prlx.Game/Prlx.Game.csproj --no-restore -warnaserror` completed with zero warnings. Both projects passed formatting checks for the changed files. Both message catalogs passed `msgfmt --check-format`. The short headless title run still reports 24 ObjectDB instances at shutdown, as in the baseline.

**Rendered checks.** The [isolated controls run](docs/keyboard-map.md#menus-slots-and-profiles) passed 155 assertions at 1280 × 720. The mouse now selects a catalog pin and the page buttons separately. Keyboard and mouse runs in Polish and English at 1280 × 720, 1920 × 1080 and 3840 × 2160 gave identical previews before and after F10 in each run. A manual flight left Atlas D01 for Mars D02. A loaded transfer displayed the next orbit review.

**Frame rate.** On Intel Iris Xe, the [fleet benchmark](tasks/M17.md#flight-benchmark) completed the flight from Atlas D01 to Zenith D01 with a minimum of 56 frames in one second at 1280 × 800. A separate local run sampled the nearby list, expanded Mars settings and ready preview at 1280 × 720. The minimum counts were 59, 59 and 58. The higher resolution checks covered layout and input only.

**Next review.** Check [local route timing](docs/06-roadmap.md#navigation-review) with a pilot. The live panel shows remaining timed arcs for powered flights. Direct local guidance reports the current phase and hold setting. Competing traffic reservations require a second simulated ship. A tracked mission source remains a separate feature.

## 2026-12-27 — Orbital 2.1

The [hangar and flight models](tasks/M17.md#finishes-and-lights) use the supplied Orbital 2.1 meshes, markings, materials and lamps. The hangar shows the same paint as the flight. The port signal follows its reservation and latch state. The ship wheel and two hatch leaves follow the coupling clock. Manta and Gemini have larger clearance envelopes. The save format stays at version 6.

**Game checks.** `tools/check.sh --atlas` passed 184 simulation tests, the independent M1 comparison, 91 session assertions and the scene checks. The graphics run of `ControlsCheck.tscn` passed 126 assertions. A local sweep completed 400 automatic dockings and round trips for 737 older save files. A separate two-game check changed Kepler from Helios to Kopernik. Loading the second checkpoint restored the Polish flag and the Helix and Vector station markings.

**Visual checks.** The [flight benchmark](tasks/M17.md#flight-benchmark) completed the Atlas D01 to Zenith D01 flight with the 20 m hold. The final run on Intel Iris Xe at 1280 × 800 reached a minimum of 52 completed frames in a rolling second after setup. The window tests used the dummy audio driver. The review covered the hangar, station, docking, chase and suit cameras and both settings languages.

**Assets.** The supplier checks passed for all 112 hull and berth pairs. The game [exterior test](tools/check_exteriors.gd) passed in the checkout and with a Linux resource pack after a clean import. The test checks 144 paint and badge combinations, isolated operator markings and 40 lamp fixtures. The pack check uses the Godot .NET editor. Standalone executable distribution remains untested. Forced headless shutdown reports 24 Ogg audio objects. Normal menu exit completed without this warning.

**Next review.** Decide when the story assigns an operator and when the player can choose the ship finish. See [M17](docs/06-roadmap.md#m17--spacecraft-and-orbital-station-design).

## 2026-12-27 — FIX-025

All 16 orbital stations keep the same side toward the host. Their ports, attached ships and cameras use the same orbital frame. The autopilot tracks the rotation through release, transfer, hold and capture. The first Earth transfer test to Zenith X02 hit the station. Measuring velocity at the ship in rotating axes cleared the structure. A direct Kepler flight from Atlas D01 to Zenith D01 now takes 796.375 s at the initial epoch.

**Physics.** The [flight model](docs/02-flight-model.md#orbital-attitude-in-the-main-game) uses the center of mass for translation and principal moments for rotation. A test compared the gravity gradient torque with direct forces on six masses within 10⁻⁸ N·m for the test geometry. Hull inertia uses estimated mass and a uniform box. Station attitude and catalog orbits follow prescribed motion. Free flight uses rigid body dynamics. The independent M1 exercise retains its original model.

**Checks.** `tools/check.sh --atlas` passed 184 tests, the independent M1 trace, 89 session assertions and the scene checks. Run `dotnet test Prlx.slnx --filter FullyQualifiedName~StationFrameTests` for the focused checks. An additional local run flew all four hulls from Atlas D01 to each other Earth port and back (152 legs) and from Atlas D01 to all other initial non-Earth ports (248 legs). All 400 docked. This sample covers one initial epoch and the corresponding return times.

**Save compatibility.** The loader checks the old mechanical pose before converting the ship and port to the new frame. The next save writes version 6. Local checks loaded, saved and reloaded 744 game files from versions 2–5 and one reconstructed version 1 example. Selected flights continued through contact. The test data included both coupling directions, a Mars transfer, hold and approach. The checks used isolated directories.

**Rendered checks.** A version 5 Kepler approach resumed in the Polish client and docked at Mars D01. Camera **3** kept the horizon steady at ×1000 while the stars, lighting and solar panels changed. The [flight benchmark](tasks/M17.md#flight-benchmark) completed the Atlas to Zenith trip with a 20 m hold on Intel Iris Xe at 1280 × 800. The minimum rolling one-second rate in the final run was 59 FPS. The window checks used the dummy audio driver.

**Follow-up.** [FIX-023 and FIX-024](docs/06-roadmap.md#navigation-review) now cover the destination screen and the active route. Check manual approaches from different starting attitudes during the next playtest.

## 2026-12-27 — Desktop controls v1 and FIX-022

The [screen and command map](docs/keyboard-map.md) covers the default profile, 27 contexts, 98 actions and seven HUD groups. The session keeps a stack of interrupted screens and a separate player pause. Flight keys use physical positions. Catalog search accepts Unicode. The [profile editor](src/Prlx.Game/SessionBindings.cs) stores per-device overrides in `user://controls.json`. Flight save formats are unchanged.

**Reproduction and fix.** In the earlier build, **I → Esc** from a Mars D02 plan at 120% returned to flight. In the revised session, the two 1280 × 720 planner captures before and after the same sequence had identical hashes. Opening the telescope from a catalog search, selecting Deimos and pressing **F4** kept the 120% duration. The [session check](src/Prlx.Game/ControlsCheck.cs) recorded Mars through Information and Catalog at the same tick and compared both entries. [FIX-022](docs/06-roadmap.md#playtest-fixes) is complete. **Esc** returns to the source. **I** opens Information from flight or the planner.

**Verification.** The supplied reference passed 30 checks. The C# registry expands to 467 context and key pairs. `tools/check.sh --atlas` passed 174 tests, the independent M1 trace and the Godot scene checks. The headless session ran 89 assertions. The test deliberately blocks slot 30 in its temporary save directory. A write warning for that slot is expected. The separate short launch with forced exit can report 24 Ogg objects at shutdown.

**Rendered checks.** The [window test](docs/keyboard-map.md#menus-slots-and-profiles) ran 124 assertions at each of 1280 × 720 and 1920 × 1080 on an isolated Gamescope display. It used keyboard and pointer events, and advanced the simulation directly between selected actions. The sequence included EVA, hold and clearance, correction, descent, sample collection, ascent and exit. [The real-time flight benchmark](tasks/M17.md#flight-benchmark) reached Zenith D01 on Intel Iris Xe with minimum rolling one-second rates of 58 FPS at 1280 × 800 and 59 FPS at 1280 × 720. A repeat at 1280 × 720 captured the English hold prompt. The clock kept its ×1 limit through release and applied the requested speed afterward.

**Remaining playtest.** The test injects the focus loss signal and Polish text input. Check physical Alt+Tab, AltGr and both Shift keys on the player's desktop. Assess manual docking and suit drift with a live HUD. The automated runs used the dummy audio driver.

## 2026-12-26 — Playtest and review

**Playtest, 2026-12-26** — The first round of feedback covers [21 items](docs/06-roadmap.md#playtest-fixes) and [three proposed milestones](docs/06-roadmap.md#milestones-from-playtesting) for landing, extravehicular activity and vehicle design. The [typography specification](docs/prlx-typography.md) defines the text styles and visual checks for FIX-018. Twenty fixes are complete. FIX-011, M15 and M16 remain open for design review. M17 hardware is in flight.

A window test in Xvfb opened F10 during pause, saved to slots 30 and 1, loaded slot 30 and saved to slot 2 on exit. The test used isolated user data. Run `dotnet test Prlx.slnx --filter FullyQualifiedName~SessionTests` to check slot isolation and damaged files. The first full run passed 126 tests with the optional Atlas case skipped.

The lunar station keeps its local vertical in version 3 saves. The reader converts earlier docked lunar saves. All 25 WorldTests passed. An Xvfb flight docked at the lunar station and continued at ×1. At ×1000 the horizon stayed level while the stars moved. The lunar limb had no atmospheric rim.

The catalog test checks all rows, the Sun, eight planets, the Moon, the five dwarf planets and satellite parents. The Polish window test showed Earth and its Moon, the planet filter, the Mars system with Deimos selected, a blocked telescope view and the return to Information.

The version 4 save stores the destination orbit. A Polish Xvfb flight went from Atlas to Deimos, recorded an observation and docked at Mars. A separate local sweep produced a low-orbit preview for each of the 14,370 source records from Atlas D01 at the initial epoch. This checks sampled routes at one departure time. Run `dotnet test Prlx.slnx --filter FullyQualifiedName~OrbitFlightTests` for geometry checks on all bodies, flight and reload checks on 14 representative bodies and a transfer from Deimos to Mars. The catalog and planner identify estimated fields supplied by the Copernicus Space Objects Catalogue (CSOC). The catalog groups duplicate records for Pluto and its moons under six shared entries. This leaves 14,364 selectable bodies. The Polish window test showed all six objects and the separate NASA and CSOC source labels for Eris. The low-orbit check passed again for the 13 records in the four affected systems.

The full `tools/check.sh --atlas` run passed 146 tests with zero skips, the independent M1 comparison and all seven headless scene checks. Both translation files passed `msgfmt --check-format` with matching message IDs.

The game embeds [Oxanium 2.000 and JetBrains Mono 2.304](THIRD_PARTY.md#interface-fonts). The [visual fixture](docs/prlx-typography.md#implementation-and-checks) checks the families, weights, Polish glyphs, symbols and alignment. The Xvfb check used llvmpipe at 1280 × 720, 1920 × 1080 and 3840 × 2160. It covered a menu click, station labels, accelerated readings, the 20 m hold and the flight menu. The English [menu](docs/flight-menu.png) and [HUD](docs/flight-hud.png) are in the repository. The Release assembly from `dotnet publish src/Prlx.Game/Prlx.Game.csproj -c Release` loaded in Godot from `/tmp` with isolated game resources. Both license copies matched. The Atlas trial showed legible telemetry above the sunlit surface and in grazing light. A standalone engine export and hardware GPU still need visual checks.

**Gameplay review** — The [flight review](docs/gameplay-review.md) covers build `c73027c`. An isolated Xvfb flight started at Atlas D01, held 20 m from Zenith, docked, entered a 1.24 km orbit around Deimos and continued to Mars. The two reviews showed 520 km and 545 km. The first process ended after the second review. Loading the checkpoint at tick 67,887,503 restored the review. The ship landed, returned to the Mars station and deployed the suit. This run used the dummy audio driver. The review questions are proposals for discussion.

**Next engineering task** — Extend the [maneuver editor and replay checks](tasks/M10.md#acceptance). Add a tick-addressed trace for the main game and individual burn and coast edits. Compare the approved and executed trajectories from one save. The [acceptance list](docs/06-roadmap.md#acceptance-work) separates these checks from the playable routes.

## 2026-12-26 — End a game from the flight menu

Run `tools/play.sh`. Select **New game**, board a ship and press **F10 → End game**. Confirm to return to the main menu. Use **Quit prlx** there to close the application. To test unsaved progress, press **U** before opening **F10**.

The Polish and English window checks used mouse and keyboard input with isolated saves. They covered cancellation, return with a clean save, discard, slot 1, **Continue** during release and overwrite. Discard left the checkpoint byte for byte unchanged. A headless test blocked slot 1 and retried in slot 2. A separate window close request saved to slot 30 and closed the application. All seven `SessionTests` passed. The [flight benchmark](tasks/M17.md#flight-benchmark) returned from Zenith to the main menu with the arrival checkpoint unchanged. The minimum was 59 FPS on Intel Iris Xe at 1280 × 800. The Godot checks used the dummy audio driver.

## 2026-12-26 — Fleet and docking

**Playable path.** Choose **New game** and a ship with **1–4**, then press **Enter**. In **F4** use **↑ / ↓** for the destination and **Flight parameters** for a port. Use **H** for an optional stop at 20 m. Press **Enter**, wait for the route timeline and press **Enter** again. Resume with **Space** if paused. At the hold use **2** to inspect the port and **Enter** to continue. Camera **4** shows the six latches and the 120 mm draw. **F10** can save either sequence. See [flight hardware](tasks/M17.md#flight-hardware) for model assignments and limits.

**Simulation.** The new profile changes mass, moments, dimensions, pilot view, receiver and contact limits. The client checks the assembled markers against the simulation. Version 5 includes the hull, contact roll and coupling epoch. A version 4 checkpoint loaded with the original Atlas geometry. Earlier saves retain their old layout. A scheduled return releases from the occupied port even after the planner selects the next destination.

**Regression checks.** `tools/check.sh --atlas` passed all 160 tests, the independent M1 trace comparison and seven headless Godot scene checks. The new cases include a scheduled return, an orbital transfer via Deimos, a Mars landing and return to D02, a passage from an offset port and arrival at Jupiter X01 and Ceres X02. Forced termination with `--quit-after` produced a warning for 24 Ogg playback objects. A separate exit through the flight menu released the audio without a warning.

A headless flight restored Polaris from slot 1 during capture at Zenith X01. The boom stayed reserved. The six latches resumed at the saved position (43% closed) and both hatches opened after capture.

**Route checks.** A local test flew 132 routes from Atlas D01. The four ships reached the other 13 ports at Atlas, all six at Zenith and Phobos, and all four at the Moon and Mars. The test saved and reloaded each departure and capture. A second check of powered clearance first blocked Jupiter X01 and Ceres X02. The planner now tries a lateral waypoint and checks the full candidate. The repeat produced 248 valid previews from the same origin at tick zero, four ships × 62 ports outside Earth orbit, before discovery. These samples cover one departure epoch.

**Graphics.** The first Forward+ run dropped below 30 FPS. The main game uses OpenGL, a 60 FPS default cap, a single local shadow map, imported mesh detail levels and distance-dependent visibility of the latches. An inactive desktop window delivered one frame per second. The repeat used an isolated Gamescope display with real GPU rendering. The [benchmark](tools/measure_fleet.gd) runs the flight scene and sends keyboard input. It verifies the 20 m marker, final receiver position, open hatches and automatic checkpoint at Zenith D01. The last two runs reached minima of 55 and 58 FPS across 13 views. The table gives the lower result for each group. The final run closed through the flight menu.

| Godot 4.8 .NET, Intel Iris Xe, 1280 × 800 | Lowest rolling one-second count |
| --- | ---: |
| Hangar, all four ships | 59 |
| Atlas and Kepler | 57 |
| Release, departure and transfer | 58 |
| Hold, final metre and capture | 55 |
| Zenith | 59 |

A separate camera run covered all four station classes, a reverse-side Atlas berth, a Polaris capture at Vulcan X01, the pilot eye, docking camera, suit and a legacy checkpoint. The seven measured views had a minimum of 57 FPS. The checks use dummy audio. They measure steady rendering after setup. They exclude loading, monitor presentation, full-screen high resolutions and inactive windows.

Run the [ordinary window check](tasks/M17.md#flight-benchmark) or repeat the isolated Linux run after building the game with `tools/check.sh --game`.

```bash
export PRLX_BENCH_DATA="$(mktemp -d)"
engine="${GODOT:-$PWD/local-data/Godot_v4.8-stable_mono_linux_x86_64/Godot_v4.8-stable_mono_linux.x86_64}"
XDG_DATA_HOME="$PRLX_BENCH_DATA" gamescope --backend headless \
  -W 1280 -H 800 -w 1280 -h 800 -r 120 -- "$engine" \
  --display-driver x11 --disable-vsync --path src/Prlx.Game \
  --audio-driver Dummy --resolution 1280x800 --script "$PWD/tools/measure_fleet.gd"
```

**Next checks.** Review the enlarged EVA and landing clearances with M16 and M15. The swept bounds approximate stowed hulls and station structures. The model tests used occupied envelopes. Moving traffic, individual joint loads, cabin pressure and instrument handling need their own checks. The M10 maneuver editor and replay checks remain open.

## 2026-12-26 — M17 model review

The [local hangar and station viewer](tasks/M17.md#open-the-previews) run separately from the game. Both archives passed integrity checks. The four ship GLBs, the scale model and their JSON files match byte for byte between the packages. The models, source files and desktop entries remain local. The change to the main project covers documentation only.

The [supplied checks](tasks/M17.md#preview-checks) ran with Godot 4.8 .NET. All four passed.

| Check | Result |
| --- | --- |
| Hangar | 8,671 assertions across 81 controls, 174 moving nodes, 68 reference points and 16 feet |
| Capture and release | 402 samples of Polaris at Nereus D01 and X02, including roll retention and hatch interlocks |
| Adapter alignment | 672 samples across four ships, 28 ports and six phases |
| Station geometry | 4,317 checks including 240 straight approach sweeps |

Window checks used Xvfb and software OpenGL. Both desktop entries opened their own projects. The generic window close request did not reliably close the hangar in Xvfb. The local hangar now accepts **Esc**. Both viewers closed with **Esc** and the hangar checks passed again. The review covered the ladder, lift, foot, manipulator, four station views and the D01 capture sequence. Additional local checks compared all 174 ship nodes at quarter increments in both directions. The station checks covered the wheel, robot tips, dish, wings, transfer lines and all eight telescoping booms.

**Distance and animation.** The local viewers use the mesh levels of detail generated on import. The station viewer also hides the individual latches at a distance. In a separate check, all six latches at D01 moved while hidden on each station. They returned to view at the correct angle. The docking frame stayed fixed. All four supplied checks passed again.

**Hardware check.** The [30 FPS check](tasks/M17.md#frame-rate) ran on Intel Iris Xe with Godot 4.8 .NET, OpenGL and a 1280 × 800 window. The station run covered five camera presets for each station and an additional X01 view with clearance envelopes. The hangar run covered eight presets for each ship and a distant view of Gemini.

| Preview | Views | Lowest count in one second | Range of per-view means (FPS) | Longest frame interval |
| --- | ---: | ---: | ---: | ---: |
| Stations | 21 | 58 | 59.0–60.0 | 36.7 ms |
| Hangar | 33 | 47 | 52.5–60.8 | 49.6 ms |

All 54 views met the target in the measurement windows. The lowest count occurred at the Kepler arm and the longest interval at the Manta drive. The test excluded startup and view changes. It covers the standalone previews at the tested resolution.

The [flight integration](#2026-12-26--fleet-and-docking) follows this independent model review.

## 2026-12-26 — Catalog orbit diagram

[FIX-006](docs/06-roadmap.md#playtest-fixes) now centers the diagram on the parent of the selected object. In **F4 → F3**, expand the Sun, select [Earth](docs/flight-catalog.png) and expand its branch. The Sun stays at the center until you select the Moon. The diagram then centers on Earth. The Sun is the root of the catalog. The diagram uses schematic positions and distances.

`dotnet test Prlx.slnx --no-restore --filter FullyQualifiedName~CatalogTests` passed. Window checks in Xvfb used Polish at 1280 × 720 and English at 1920 × 1080. In each language, the Earth diagram was pixel identical in the collapsed and expanded tree, the planet filter and the search results. The checks also covered the Moon, Mars, Deimos, Jupiter, Neptune and Pluto. The outer orbit clears the diagram title.

## 2026-12-26 — Flight HUD

The [flight HUD](docs/flight-hud.md) uses seven icons, a task flag and readings for the current phase. The [comparison at Atlas](docs/flight-hud.md#before-and-after) shows the same station view before and after the change. The work covers the 2D layer in the main game. The simulation, save format, cameras and 3D assets are unchanged.

**Automated checks.** `tools/check.sh --atlas` passed 146 tests with zero skips, the M1 reference comparison and seven headless Godot scene checks. Both `dotnet format Prlx.slnx --no-restore --verify-no-changes` and `dotnet format src/Prlx.Game/Prlx.Game.csproj --no-restore --verify-no-changes` passed. Both translation files passed `msgfmt --check-format` and have the same 647 message IDs.

**Window checks.** Godot 4.8 .NET ran in Xvfb with llvmpipe, dummy audio and isolated user data. Keyboard and mouse input covered both languages at 1280 × 720, 1920 × 1080 and 3840 × 2160. Checks included camera selection, focus after Esc, switching lists, closing a list over a shortcut, F10 during pause, time acceleration and entry into a spacewalk. The [Earth flight](README.md#fly-between-earth-stations) reached the hold and wrote a checkpoint at Zenith B / D01 at tick 92,904. Loading that checkpoint showed the new berth.

Separate checks used saves made by the simulation for manual approach, a closing speed alarm, a 1.24 km orbit around Deimos, a Mars orbit review, descent, touchdown, surface work and a spacewalk. Early **G** inputs left the task unchanged. A valid sample changed the objective to boarding. Boarding cleared it. A temporary English translation at 720p checked truncation and expansion on bright terrain.

**Limits.** The simulation supplies one active suit or surface task. It has no separate mission selection or stage count. The HUD omits those fields. The window checks did not reproduce an overpressure warning or cover a hardware GPU. The controller can reject a proposed descent step before it supplies an excessive pressure reading to the HUD.

## 2026-12-26 — Field science and exploration

**Planning only.** The [field science design](docs/10-field-science.md) and [M18–M25 proposal](docs/06-roadmap.md#field-science-and-exploration) extend the same flight. The first proposed experiment is a [timed request to Atlas](tasks/M18.md) during a Mars transfer. M19 compares the returned image with a ship exposure. The [future playtest questions](docs/gameplay-review.md#field-science-playtest) are separate from the results for `c73027c`.

The [decision record](#decision-record) identifies the author's direction. Review [open choices](docs/10-field-science.md#decisions-for-review) before fixing the instrument model, archive policy or save format. The 730-day data window and moving receiver geometry limit future schedules. FIX-011, M15 and M16 remain open for design review. M17 hardware is in flight. The M10 engineering priority is unchanged.

**Documentation checks.** Checked Markdown tables, local links, heading anchors, milestone dependencies and the existing fix states. Recalculated the [signal times](docs/10-field-science.md#light-time-checks), projected baseline example and parallax estimate independently. The game, save format and tests are unchanged. All new acceptance cases are pending.

## 2026-12-25 — Shared routes and operations

| Stage | Implemented and exercised |
| --- | --- |
| M10 | Earth station selection, a hold at 20 m, local diversion, port closure and reopening, approach readings, swept local collision volumes, optional 420 km parking orbit and an approved return after a ten-minute stop. The schedule survives a reload. A failed clearance check cancels automatic departure. |
| M11 | The Moon, the Earth terminals and the planetary stations use one clock, ship and save. Choose a transfer duration and orbit height. Review, correct, review again and continue from the actual ship state. |
| M12 | Point the telescope, log a measurement, inspect a nozzle in a powered suit, land, collect a surface sample and return to orbit. The mixer uses the six continuous sounds and four signals from the listening sample. |
| M13 | Review the Mars capture, choose a second orbit, land or dock, then visit Phobos. The trial atmosphere includes drag, rotation and a 15 kPa dynamic pressure limit. Four additional stations orbit Ceres, Pallas, Vesta and Hygiea. |
| Survey and M14 | The bulletin and encounter state survive saves. Two sight lines test a candidate orbit. Inspect the site, fly to the connected system, dock and return. A guided freighter can stop and reverse in the opening. |

### Checks

The suite passed all 126 tests with zero skips. The replay met the independent M1 limits. A second offline extraction produced a byte-identical catalog. Both translation files passed `msgfmt --check-format` and contained the same message IDs.

- `tools/check.sh --atlas` builds the solution, runs the test suite, checks the M1 trace against the independent reference, imports Atlas from the local cache and starts the Godot scenes headless. Run `dotnet test tests/Prlx.Simulation.Tests --filter FullyQualifiedName~WorldTests` for the integrated flight cases.
- Run `dotnet format Prlx.slnx --no-restore --verify-no-changes` and `dotnet format src/Prlx.Game/Prlx.Game.csproj --no-restore --verify-no-changes`. Use `python3 tools/prepare_catalog.py --offline` with the cached inputs to check the [directory release](docs/04-sky-and-gates.md#solar-system-catalog-checks).
- Window checks used Godot 4.8 .NET in Xvfb with Vulkan llvmpipe and isolated user data. In Polish, A → B → A completed one scheduled departure exactly 72,000 ticks after capture. A second departure stopped at 420 km and continued to B. In English, a Mars review at 520 km led to a second review at 545 km, touchdown and a return to the station. A separate English flight saved during departure resumed in Polish and landed on Mars.
- Other window checks covered the lunar surface save, sample collection, return to orbit, Mars, Phobos, return to B, an Eris telescope observation attempt and docking at Ceres from a catalog search. The survey sequence reached the relay. The 1.6 km freighter crossed the aperture. The ship docked in the connected system and returned. The simulation tests also cover refusal to close an occupied passage and a reversal after a reload at 50 percent transit.
- Godot Movie Maker recorded a seven-second flight excerpt at 12 FPS. FFmpeg decoded 48 kHz stereo with a peak of −14.8 dBFS. The window closed without the earlier leaked Ogg playback warning. Physical speaker balance and hardware GPU performance remain unverified.

### Scope and limits

- Version 2 saves include the planned arcs, operation state, log, closures, active cargo and return schedule. The reader accepts the original Earth save format. Interface and mixer preferences stay outside the save.
- The [flight table](THIRD_PARTY.md#continuous-flight-sky) covers 730 days. Long transfers use cubic Hermite arcs and inverse dynamics with a fictional 48 m/s² vectored drive and a 3,000 km/s speed limit. The planner samples 256 intervals per arc. These samples do not prove continuous clearance or constitute an independent validation of the long transfers. Near-contact guidance uses 120 Hz. The separate M3 transfer remains the reference exercise.
- Direct pilot takeover and replanning apply to local guidance. Powered legs support pause and review. A scheduled return covers an Earth round trip. Terminal collision checks use padded primitives. The game has a pilot-controlled port closure and a test freighter. Dynamic traffic scheduling, a full hull mesh test and arbitrary multi-stop plans remain open.
- Surface terrain, the atmospheric profile, the circular extrapolation of Phobos, S-17 and the two connected sites are generated. The lander follows a guided descent. The pressure test covers the generated model. Independent thermal and entry validation remains open. The survey fit tests a specified circular-orbit hypothesis. The directory uses approximate elliptic elements where available. See the [catalog coverage report](docs/04-sky-and-gates.md#solar-system-catalog-checks).

## 2026-12-25 — First continuous Earth flight

The new default scene owns one `FlightSession` at 120 Hz. Both stations follow 400 km orbits. A has a 240 m frame, 480 m solar wings and twelve ports at a radius of 96 m. B is 10 km ahead and has one docking port. The ship starts paused at A / D01 in the station view so the player can see all twelve port labels. The destination and the occupied berth have separate IDs.

The preview flies a copy of the session through the same bounded guidance and contact checks. It lists phase times and total Δv. The pilot can request a hold at 20 m, take control or resume guidance. Automatic trips start at ×10. The clock returns to ×1 at the hold and inside the last metre. Capture pauses the flight and writes the checkpoint. The manual slot, automatic slot and interface settings use separate files.

### Checks

- Ran `tools/check.sh --atlas`. All 102 tests passed with zero skips. The standalone example, independent M1 comparison and six headless scenes passed. The new simulation tests cover all twelve towers, delayed departure, a berth change, rejection for excess speed, a hold, pilot takeover and 600 matching ticks after a midflight reload.
- Ran `dotnet format Prlx.slnx --no-restore --verify-no-changes` and `dotnet format src/Prlx.Game/Prlx.Game.csproj --no-restore --verify-no-changes`. Checked both catalogs with `msgfmt --check-format` and compared their message IDs.
- Ran Godot 4.8 .NET in 1280 × 720 X11 windows under Xvfb with Vulkan llvmpipe, isolated game data and `--fixed-fps 4`. Switched to English in Settings. Flew A / D01 → B / D01 → A / D08 using the keyboard. B captured at tick 91,975. A captured at tick 184,500. After a process restart, Continue restored the same D08 image. The next flight reached D12 at tick 239,723. The route preview image also matched after saving via F10 and returning to Navigation.
- In Polish, used the mouse to choose a port, request the hold and start the flight. Saved at the hold and loaded the same state paused. A corrupt manual file produced an error. The original session remained available and completed the approach to B. The flight keys F2, F3, F5, F6, F7 and F9 left the flight view active.
- In a separate flight, saved during departure at tick 3,900. After loading, the saved state matched the original. The ship reached B at tick 91,975. Tested both display mode actions.
- The first Moon view at B pointed into a station module. Changed camera 5 to use an external viewpoint while docked. Rebuilt with `dotnet build src/Prlx.Game/Prlx.Game.csproj --no-restore -warnaserror` and repeated the headless launch and window check. At A, the initial countdown showed 10 min to full disc visibility. Verified the Moon in the station A view at 30 min 38 s and in the station B view at 12 min 46 s on a new flight.

### Limits

The planner uses fixed phases and feedback control between the current berth and one selected destination. It computes the preview synchronously. In flight, Navigation shows the selected port and current phase. The [maneuver editor and route revisions](docs/07-continuous-flight.md#route-and-maneuver-timeline) remain open. Station collisions use approximate volumes and a finite docking face. A failed contact ends this attempt. Load a valid save to retry.

The sky uses the star catalog and the four-day Earth, Sun and Moon data. The Moon view reports Earth occultation. Full sky coverage, the [audio mix](docs/08-cockpit-audio.md) and [onboard information](docs/09-onboard-information.md) remain on the [roadmap](docs/06-roadmap.md). Measure frame times and review readability on the target GPU.

The earlier exercises remain available for development. Run `tools/play.sh res://Main.tscn` for the M1 Ready screen, `tools/play.sh res://Navigation.tscn` for free flight, `tools/play.sh res://Transfer.tscn` for the lunar transfer or `tools/play.sh res://Expedition.tscn` for [M4 through M9](docs/expeditions.md). Run `tools/check.sh --game` for the default checkout or `tools/check.sh --atlas` with local elevation data.

## What exists

`Prlx.Simulation` uses a 120 Hz clock. M3 groups ticks during coast. The Godot client and `Prlx.Replay` use the same commands, station orbit, port measurements and capture logic. `examples/Coast` uses the library independently. The [numerical reference](reference/README.md) retains its own Python calculation and fixtures.

## Decision record

| Status | Decision |
| --- | --- |
| Author confirmed | Lowercase `prlx`. Godot 4 .NET with C#. English documentation. MIT open source. Reuse in independent games and simulators is encouraged. |
| Author confirmed | Realistic orbits and handling, unlimited fuel, time acceleration, familiar constellations, multiple cameras, powered suit, future surface operations, interstellar gates and an undiscovered local gate. |
| Author confirmed | The Solar System gate has a 2 km outer diameter and a 100 × 100 m square rim section. It must permit very large objects to pass. |
| Author confirmed | [The story begins in 2070](docs/01-vision.md#the-pilot-as-a-scientist). Humanity knows the Solar System well. Robots and automated systems handle most routine work. Discovery is the player's main purpose. |
| Author direction · planned | [Fly as a scientist](docs/01-vision.md#the-pilot-as-a-scientist). Choose an affiliation at the start. Work among other researchers in public science or private prospecting. Explore freely. |
| Author direction · planned | Deploy compact instruments. Limit probes to small maneuvering thrusters. Select Lagrange destinations by body pair. Use parallax and model both directions of an ideal spherical radio link. |
| Proposed | [M18–M25](docs/06-roadmap.md#field-science-and-exploration) sequence, organizations, specialties, equipment dimensions, station keeping, campaign editor, archives, publication rules and example missions. |
| Open | [Access, retention, credit, disclosure and communication across a connection](docs/10-field-science.md#decisions-for-review). The nature of the Kuiper object and any connection to the gate remain open. |
| Working defaults | Godot 4.8 .NET, .NET SDK 10, Forward+, single player, keyboard and mouse, Polish on first use with English available, 400 km practice orbit, early terrain trial at Atlas crater. |
| Open | Final vehicle design and ratings, hardware targets, location of the first gate, network topology, builders and the meaning of Gate Zero. |

## 2026-12-25 — Solar System gate

The [M14 design and scale drawing](docs/04-sky-and-gates.md#solar-system-gate-geometry) give a 1,800 m opening. The proposed 3,000 m long test cylinder has 100 m radial clearance when centered. At 2 m/s it takes 1,550 s to clear the full depth.

The current [Phobos exercise](src/Prlx.Simulation/Passage.cs) retains its 28 m outer diameter. Its [survey](src/Prlx.Simulation/Voyage.cs) limits the outer radius to 17 m and holds the ship 32 m from the transfer plane. For M14, update the scan angles, hold position and clearance checks for the larger structure. Build the square section directly in the [renderer](src/Prlx.Game/PassageView.cs). The flight and rendering checks for the new gate remain open.

## 2026-12-25 — Solar System catalog

The author requested [all known major Solar System bodies](docs/06-roadmap.md#solar-system-catalog), including Pluto and Ceres. The proposed 100 km threshold applies only to the smaller body populations. Include confirmed moons regardless of size. Start with the shared catalog in M10. Check uncertain sizes, satellite coverage and duplicate designations before claiming completeness. This change defines the scope and checks for a future import.

## 2026-12-25 — Menus and settings

The [M10 plan](docs/07-continuous-flight.md#menus-and-settings) puts language selection in Settings before play. During flight, **F10** opens the menu for saving, loading and changing settings. The current exercises still use **F2**, **F5** and **F9**. Check both shared input actions and direct key handlers when integrating the menus. The [M10 checks](tasks/M10.md#acceptance) cover pause state, failed loads and settings persistence.

## 2026-12-25 — Onboard information

The author wants an [encyclopedia with discovery news](docs/09-onboard-information.md). Start with a short series about a planet, then support a report of an unidentified object on a heliocentric orbit in the Kuiper belt. All example names, orbital values and dates of future reports are design choices. Keep the object's identity open.

Checked the existing 55 Cnc e solution, generated sites and survey journal. M10 needs stable links between reports, known objects and Navigation. The later investigation needs a provisional orbit and a visibility check that cannot disclose hidden data. The current Phobos exercise remains a regression case.

## 2026-12-25 — Earth station layout

The author selected planning only for the [large station with D01–D12](docs/07-continuous-flight.md#earth-station-a). The ring radius, wing span and smaller station B are working choices. Checked the twelve proposed offsets and their 49.69 m minimum separation. At zero port gap the aligned ship center is 109.18 m from A's center. Keep the old 12 m reference case intact. Check hull and approach clearance in M10 before enabling berth changes.

## 2026-12-25 — One game and the flight sky

Record new player requests in the [roadmap](docs/06-roadmap.md#player-requests) as the author describes them. The author wants [one game](docs/07-continuous-flight.md#one-game-from-launch-to-landing) with in-flight navigation, a large Earth station with D01–D12, a common sky, onboard reference articles and discovery bulletins. Keep standalone scenario launches for regression tests. These are plans for the next build.

Checked the current M1, M2 and M3 view calls. M1 and M2 omit lunar data. The expedition renderer has the star mesh. The common view needs consistent exposure, occultation and planetary data. In an isolated Xvfb window, started the game, selected **F6** and **5** and checked the telescope in both languages at tick zero. The Moon was hidden by Earth. The station geometry and the first M3 table sample give a center separation of 32.12° against Earth's angular radius of 70.22°. Propagating the original berth gives [a visibility test](docs/07-continuous-flight.md#sky-during-flight) for an observer that stays in orbit. An interactive test of emergence remains open.

## 2026-12-25 — Cockpit audio proposal

The author requested [life support, distinct engines and flight alerts](docs/08-cockpit-audio.md). The first M10 trial covers the ship and the approach. Add the suit and lander in M12. Calculate the shared jet levels before the visibility check in [View](src/Prlx.Game/View.cs). Today the plume update only runs when the ship is visible.

Prepared and reviewed a local 43 s stereo listening sample at 48 kHz. Both WAV and MP3 decoded for the full duration. The WAV peak was −5.64 dBFS. The sample combines edited Sound recordings. Flight timing, mix levels and alarm priority still need an in-game trial.

## 2026-12-25 — Continuous flight planning

The author also wants to plan the route and individual ship movements. The proposed default is [automatic flight from port to port](docs/07-continuous-flight.md#route-and-maneuver-timeline) after one approval. Keep manual takeover, editable turns and burns, and optional decision points. Include these in the first round trip.

The author wants preflight planning with opportunities to revise the remaining route during flight. Treat [orbit acquisition, orbit changes and rendezvous](docs/07-continuous-flight.md#orbits-and-correction-points) as separate goals. Test review events locally in M10 before applying them to lunar and Mars arrivals. Mars landing needs its own atmospheric trial.

For the planning example, checked a coplanar transfer from 8,000 km altitude to the Mars station radius with the constants in [MarsSystem](src/Prlx.Simulation/MarsSystem.cs). The two-body half-period is 16,146.19 s. A separate 50,000-step velocity Verlet coast ended within 0.039 m of the analytic endpoint. The calculation uses ideal impulses and excludes the initial capture, phasing and docking. The game still uses the local Mars exercise.

The proposed first route uses two stations in the same 400 km orbit with 10 km of separation along the orbit. The initial berth at A, station names, separation and key assignments are working defaults. M10 through M14 are planning labels. The playable scenes, controls and saved flights are unchanged.

Checked the M1 port offsets, M2 collision condition and M3 station definitions. With the current ports, aligned contact occurs at 12 m center separation. The M2 training sphere ends the flight at 24 m. M10 needs hull and port checks before the first continuous approach. The M3 burn windows depend on a fixed initial epoch. M11 needs new departure and return solutions and longer data coverage.

Ran `tools/check.sh --atlas` on the existing build. All 96 tests passed with zero skips, the M1 trace passed and all five scenes loaded headless. Both .NET format checks passed. In a separate Xvfb window with an isolated profile, launched the default Godot scene, opened **F4**, advanced the free flight to tick 360 and paused. Returned with **F4**, opened **F6**, returned with **F6** and opened **F4** again. The transfer and the new free flight each started at tick zero. This confirms the current scene reset that M10 must eliminate in the game.

## 2026-12-25 — M4 to M9 expeditions

### Decisions for the first playtest

- M4, M5 and M6 are separate exercises. M7 begins in Mars space. M7, M8 and M9 use one ship, clock and save slot. Each step is 1/120 s. The player can fly the survey manually. Passage through a connected pair uses guidance.
- The observatory uses a circular training orbit and a J2000 catalog. Nearby systems use the available distances for parallax and magnitude. The diffuse sky, local landing site and occultation sweeps are generated. Atlas keeps its separate measured terrain.
- The local contact follows a generated offset in the Phobos orbit frame. This is a working position for the investigation. The pair uses one configurable mass and aperture. The first visit exposes other destinations. Inspections preserve evidence without choosing an explanation for the marks.
- The [data notices](THIRD_PARTY.md) identify the sources. The remote systems use catalog stars. One planet uses the measured mass and radius solution for 55 Cnc e. The other remote planets and all remote ring orbits are generated. Save version 3 keeps site parameters, seed, generator and catalog versions.

### Reproducible checks

Ran `tools/check.sh --atlas`. All **96 tests** passed with zero skips. The standalone example, independent one-hour M1 reference and three approach cases passed. Five Atlas source heights matched exactly. All five scenes started headless. Both gettext catalogs passed `msgfmt` and bidirectional `msgcmp` with **353** messages each. The format checks for both .NET projects and Ruff checks for all three new importers passed. Debug and ExportRelease builds passed with warnings as errors. `dotnet pack src/Prlx.Simulation -o artifacts --no-restore` produced a package with the library, README, MIT license and third-party credits.

Rebuilt the three [offline data extracts](docs/expeditions.md#repeat-the-checks) from the cache. Git reported no changes to the extracts or the withheld test vectors. For Phobos the importer used every second 120 s Horizons sample as a node. These are maximum absolute component errors and maximum vector norms across the 720 withheld midpoints. The C# tests also compare ten of these midpoints. This measures interpolation error within MAR099.

| Quantity | X | Y | Z | Norm |
| --- | ---: | ---: | ---: | ---: |
| Position, m | 0.218134 | 0.222138 | 0.132269 | 0.247038 |
| Velocity, m/s | 1.08535e-5 | 1.11247e-5 | 7.44873e-6 | 1.27799e-5 |

The M6 guided descent reached 29.99867 m gear clearance at handover. Contact occurred at 313.87199 s and 0.32629 m/s. Absolute gear clearance at contact was below 1 nm in this calculation. Ascent returned to 100,000.00135 m with a speed of 1,633.50469 m/s. A separate descent exceeded 1.50 m/s and triggered the hard landing state.

The passage tests cover moving and rotating bases, handedness, blocked entry, a probe, mid-transit reversal and a return flight. The network test flew from Sol to Rigil Kentaurus, Copernicus, Vega, Procyon and back to Sol. At each crossing, the next 600 ticks after reload matched the uninterrupted ship state, frame, controls and link. The test also rejected an unknown generator version.

### Window checks

Used the Godot 4.8 .NET client with Xvfb, Forward+ and llvmpipe at 1280 × 720. Sent keyboard events to the window and inspected captures. Each run used an isolated user directory.

- **M4** — Checked Orion, Cassiopeia, Sirius, the Galactic band and sunset behind Earth. Recorded 1,201 samples and a PNG at 30 s. The central visible fraction was 0.480677. Moved the camera and restored the observation.
- **M5** — Released the suit, guided it to the nozzle, inspected the nozzle and boarded with zero hull contacts. Saved and reloaded the exercise.
- **M6** — Flew the descent and landing, walked to the marker and collected the sample. Checked boarding and ascent. The final surface run used a saved walk to check recovery.
- **M7** — Checked the station camera, both survey points, a 38.21 km baseline, two double dips and the guided approach to the contact. The holding point occurred at tick 126711.
- **M8** — Opened the aperture, received telemetry from the far side and paused 0.39 m beyond the center. The forward and rear cameras showed different systems. Attempted shutdown, reversed and recovered the departure holding point.
- **M9** — Completed the first transit and compared the profiles in Polish and English. Selected Copernicus, saved at tick 132979 while the hull occupied the passage, closed the process and launched it again. The loaded tick matched. The ship completed the flight at tick 135233. The log retained the original scans and three inspection sites.

### Limits and next step

The new window checks used software rendering. Measure the two active views on the target GPU and review frame time during a crossing. Check manual handling and the clarity of the first observation prompts with the player. The surface exercise uses a local vacuum site. The remote planets use a local two-body model and simplified lighting. The Phobos clock stops after 48 hours. A profile stores one slot per exercise. The next recording in a new survey replaces the previous investigation.

## 2026-12-25 — M3 Earth to Moon

### Ephemeris checks

Ran `local-data/m3-tools/bin/python tools/prepare_m3.py --offline` against the cached [SPICE kernels and Horizons responses](THIRD_PARTY.md#m3-ephemerides). The comparison uses geometric Earth-centered equatorial vectors in J2000 / ICRF axes at 00:00 TDB on 1, 2, 3, 4 and 5 January 2027. Horizons identified DE441 for both bodies. The client uses DE440s. Each component column gives the maximum absolute difference. The last column gives the largest vector norm at a single epoch.

| Body and unit | X | Y | Z | Norm |
| --- | ---: | ---: | ---: | ---: |
| Moon, m | 2.12383 | 1.92155 | 0.947297 | 2.29434 |
| Moon, m/s | 5.555e-6 | 4.716e-6 | 2.560e-6 | 6.102e-6 |
| Sun, m | 0.025742 | 0.023438 | 0.011505 | 0.027936 |
| Sun, m/s | 6.749e-8 | 5.731e-8 | 3.111e-8 | 7.414e-8 |

Separately, a 450 s grid compared interpolation of the 1,800 s nodes with direct DE440s samples. The maximum norms were **0.0004513 m** and **7.522e-7 m/s** for the Moon, **0.00004594 m** and **4.141e-8 m/s** for the Sun. Five off-grid samples per body also passed the C# interpolation test. The tests reject times outside the four-day interval.

### Flight checks

Ran [the M3 tests](docs/transfer.md#repeat-the-checks). Each row compares the flown path with seven states from direct SPICE and DOP853. The errors measure numerical agreement for the same gravity model and thrust inputs. They exclude the accuracy of the real ephemeris and the effect of forces outside this model.

| Flight time | Max. position error | Max. speed vector error | Min. sampled altitude | Port gap at handover | Contact speed | Lateral offset |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 70 h 02 min 13 s | 0.000690 m | 4.713e-7 m/s | 99,990.13 m | 15.008 m | 0.17646 m/s | 0.06578 m |
| 72 h | 0.000691 m | 5.790e-7 m/s | 99,996.77 m | 15.008 m | 0.17641 m/s | 0.06579 m |
| 73 h 57 min 47 s | 0.000974 m | 8.134e-7 m/s | 99,996.78 m | 14.996 m | 0.17636 m/s | 0.06926 m |

- All three flights stayed within the force and torque limits. Each arrived with a lunar two-body specific orbital energy of about −1.334 MJ/kg. A 42-tick manual forward command followed by coast gave capture in each case. The tests continued for 600 ticks to check rigid motion.
- The prediction left the live state unchanged. The clock stopped at each decision and paused for docking at ×1. Loading the pre-correction save reproduced every snapshot and command for the next 600 ticks. The ×1000 and ×10 000 runs reached the same approach state. Omitting the correction on the 72 h plan gave a range of 695.45 km at the braking decision.
- `tools/check.sh --atlas` passed **83 tests** with zero skips, the standalone example, the independent M1 comparison and all four headless scenes. Both translation catalogs passed with 206 messages each. The format checks, builds with warnings as errors, `ExportRelease` build and `dotnet pack src/Prlx.Simulation -o artifacts` passed. The package includes the MIT license and third-party credits.

### Playable checks

Used xdotool on Xvfb with Vulkan llvmpipe at 1280 × 720. Checked Polish and English, the three transfer previews, all five views, thrust plumes, turning towards Earth, the save before correction, reload, braking and the final handover. On the 72 h plan, the autopilot docked at 0.20000 m/s. On the short plan, skipping correction gave a station range of 660.6 km. Reloading and applying the correction brought the ship to the port. The client rejected a 3.874 m/s approach and showed the 0.25 m/s limit.

For the manual flight, a precision forward command gave 0.170 m/s. The first test process ended during the coast. Reloaded the saved approach with the autopilot off. The ports latched at T + 252,222.536 s with 0.17154 m/s closing speed, 0.07268 m offset and 0.00163 m/s drift.

### Limits and next step

The scenario uses three prepared maneuvers per flight, guided attitude control, prescribed circular station orbits and a four-day ephemeris. The orbit view uses generated clouds and crater relief. Hardware GPU performance remains unmeasured for M3. The next [milestone](docs/06-roadmap.md) is M4, Observatory. Define the star catalog, direction and brightness checks, and a repeatable eclipse observation before implementation.

## 2026-12-25 — M2 free flight

The M2 scenario starts on a 399.5 km circular orbit with the station 500 m higher. The initial separation is about 1.3 km. The controller brakes spin on idle axes in assist mode. The planner runs on private copies and schedules finite body-axis burns. The simulation always integrates at 120 Hz.

### Forecast consistency

Ran the [detailed M2 tests](docs/navigation.md#repeat-the-checks). The eight-second forward burn starts at 180 s. The clock returns to ×1 five seconds before the burn. The test selects the requested rate again after the burn. The live position and velocity matched the prediction at **120, 183, 240, 360 and 600 seconds**.

| Selected rate | Maximum position difference | Maximum velocity difference |
| --- | ---: | ---: |
| ×1 | 0 m | 0 m/s |
| ×10 | 0 m | 0 m/s |
| ×100 | 0 m | 0 m/s |

### Independent physics check

For a separate 600 s coast, the position differed from the analytic circular solution by 0.00006247 m. The velocity error was 0.00000006042 m/s. A 180° rotation with the translational engines off left the center of mass on the same path. The spin test checked the torque limits on each tick.

### Integration checks

- `tools/check.sh --atlas` passed 77 tests, the example, the independent M1 comparison and all three headless scene launches. The build with warnings as errors, format checks and both translation catalogs passed. Each catalog has 149 messages.
- All 23 M2 tests passed in the separate detailed run. The Godot project built in `ExportRelease`. The package from `dotnet pack src/Prlx.Simulation -o artifacts` contains the library, README and MIT license.
- Discarding a one-hour preview preserved the paused tick, both bodies and the existing queue. The default burn reduced the closest distance from 500 m to 188.1 m. The clock slowed before ignition and again before entry into the 200 m zone. A second flyby had both endpoints outside the zone and passed within 75 m. Separate cases covered a crossing inside one tick and contact with Earth.
- Reloading before and during a burn reproduced every state and applied command for the next 600 ticks. The tests also checked invalid files, overlapping burns and preservation of the previous save.
- Used xdotool on Xvfb with Vulkan llvmpipe at 1280 × 720 and 1920 × 1080. Checked both languages, all cameras, the three plot projections, mouse and keyboard seeking, a 500 N lateral burn preview, cancellation and save recovery. After loading the default maneuver, the live client applied −5,000 N on body Z between 60 and 62 s. Checked the exhaust and the empty queue afterwards. Returned to M1, engaged the autopilot, paused, switched language and visited Atlas. The Ready image matched byte for byte immediately after the M2 round trip.

### Limits and next step

The predictor assumes released pilot controls and the current assistance mode. A turn changes the direction of a scheduled burn. M2 uses a spherical Earth and a 24 m station collision radius. Forecasts stop at contact. The clock uses a five-second linear check for early slowdown and a separate segment test on each simulation tick. The display checks used software rendering. Hardware frame times for M2 remain unmeasured.

## 2026-12-25 — T1 ridge pass

The [second camera path](docs/atlas.md#check-the-terrain-transitions) crosses both edges of the local crop in 40 seconds. The display identifies the source of the height reading and the grid step under the camera. The arrow keys pause either path and move one second at a time.

- `tools/check.sh --atlas` passed 54 tests, the standalone example, the independent M1 comparison and both headless launches. The tests check radial clearance at 4,801 positions on each path. The ridge test also checks camera heading and limits the distance between consecutive samples at 120 Hz to 1.5 m.
- Both translation catalogs passed `msgfmt` and `msgcmp` with 79 messages. Used xdotool on Xvfb with Vulkan llvmpipe at 1280 × 720 to inspect the two transitions, both Sun angles, both languages, seeking, replay and return to docking. The low Sun image at 20 s matched byte for byte after seeking back from 40 s and toggling the Sun twice.

### Rendering measurements

Ran both [benchmark commands](docs/atlas.md#frame-times) on Intel Iris Xe (RPL-P), Mesa 26.3.2, Vulkan 1.4.363, Godot 4.8 .NET Forward+, 1920 × 1080, V-Sync disabled, Gamescope with Xwayland at 120 Hz. Each row covers 240 frames. Each path ran in its own process. The second frame callback came 404 ms after scene entry for the descent and 443 ms for the ridge.

| Path | Pass | Sun | p50 (ms) | p95 (ms) | p99 (ms) | Worst (ms) | Peak RSS (MiB) |
| --- | --- | --- | ---: | ---: | ---: | ---: | ---: |
| Descent | First | High | 11.25 | 14.00 | 15.15 | 52.12 | 499 |
| Descent | First | Low | 10.55 | 13.07 | 14.48 | 14.73 | 501 |
| Descent | Repeat | High | 11.34 | 13.57 | 14.89 | 15.76 | 502 |
| Descent | Repeat | Low | 10.91 | 13.21 | 14.59 | 14.68 | 503 |
| Ridge | First | High | 10.95 | 13.26 | 14.15 | 51.99 | 503 |
| Ridge | First | Low | 10.88 | 12.94 | 13.35 | 13.55 | 505 |
| Ridge | Repeat | High | 11.26 | 13.78 | 15.39 | 16.00 | 506 |
| Ridge | Repeat | Low | 11.02 | 13.12 | 13.54 | 13.73 | 507 |

Both paths met the 16.7 ms warm p95 target on this system. The longest interval on each first pass still exceeded 50 ms. Low Sun shadows show some steps. All ten mesh levels stay in memory and the finest mesh covers only the center. Before expanding terrain coverage, test moving the fine grid with the camera and loading tiles on demand. The next flight task is [M2](tasks/M2.md).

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
