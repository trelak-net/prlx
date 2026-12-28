# Roadmap

The [main game](../README.md#fly-between-earth-stations) now includes playable routes for M10 through M14 and [M17 flight hardware](../tasks/M17.md#flight-hardware). Choose a ship and start at station A, use **F4** for every flight and continue from the current berth. The [flight guide](../README.md#plan-a-flight-to-mars) includes the Mars orbit review and landing. See [STATUS](../STATUS.md) for verified paths and remaining acceptance checks.

**Next engineering work.** Continue the [M10 editor and replay checks](../tasks/M10.md#acceptance). The [field science proposal](#field-science-and-exploration) adds eight future milestones to the same game. Its first experiment needs only Atlas and the ship. The [playtest fixes](#playtest-fixes), [landing, EVA and hardware reviews](#milestones-from-playtesting) and [engineering checks](#acceptance-work) remain separate.

## Playtest fixes

- [x] **FIX-001 — Earth and Moon labels in the catalog** (2026-12-26, verified in the revised catalog). The player asked about both *Earth · Moon* and *Moon · Earth* in the Polish interface. Open **F4 → F3** and search for Earth. Check whether both labels appear. The first name should identify the selected body and the second its parent. The expected rows are *Earth · Sun* and *Moon · Earth*.
- [x] **FIX-002 — Classify catalog entries by body type** (2026-12-26, requested). Remove *Solar System* from the list of object categories. Classify the Sun as *Star*, all eight planets as *Planet* and Earth's Moon as *Moon*. Keep the five dwarf planets in *Dwarf planet*. Check the category labels in Polish and English.
- [x] **FIX-003 — Filter the catalog by category** (2026-12-26, requested). Let the player select a body type from the categories in FIX-002 and clear the filter to show all categories.
- [x] **FIX-004 — Show the catalog as a tree** (2026-12-26, requested). Use the Sun as the root of the Solar System tree. Group each satellite under its parent body. Show the Moon under Earth and Phobos and Deimos under Mars. Start with all branches collapsed. Mark each collapsed branch with **+**.
- [x] **FIX-005 — Navigate the catalog tree with the keyboard** (2026-12-26, requested). Use **↑ / ↓** to move between visible rows, **PgUp / PgDown** to move by one page and **← / →** to collapse or expand a branch. Use **Home** in place of **Del** and add **End**.
- [x] **FIX-006 — Show the selected body in its planetary system** (2026-12-26, revised). Center the [catalog diagram](../README.md#look-up-a-destination) on the body that the selection orbits. Highlight the selected body and its orbit. Keep the Sun at the center for Earth and other planets. Center the diagram on Earth when the player selects the Moon.
- [x] **FIX-007 — Explain how to fly to a catalog object** (2026-12-26, reported). The player could find Deimos in the catalog but could not plan a flight to it. The original planner offered stations at Mars and Phobos. Show how to select an orbit or a station from the catalog. Use Deimos as a test case for FIX-010.
- [x] **FIX-008 — Make the menu accessible during pause** (2026-12-26, requested). Show how to open the menu while the flight is paused. Check that **Space → F10** opens the menu and that closing it leaves the flight paused.
- [x] **FIX-009 — Remove the large next-flight prompt** (2026-12-26, requested). Remove the large *F4 Plan the next flight* message from the docked view. Keep **F4** available for flight planning.
- [x] **FIX-010 — Plan an orbit around any catalog body** (2026-12-26, requested). Let the player select orbital insertion as the final step of a flight, with or without a station at the destination. Offer orbit types appropriate for the selected body. Check that a player can plan and enter an orbit around Deimos without selecting a port. If planning fails, show the specific cause. Suggest another port only when the port is the problem. Fill missing parameters with simulation estimates from the Copernicus Space Objects Catalogue (CSOC). Identify the fields supplied by CSOC.
- [x] **FIX-011 — Identify the source of each news report** (2026-12-26, requested). Replace numbered *Fictional report* labels with a credible source and a concise finding. For example, *JWST observations confirm the orbital period of S-17 b*. Review the full sequence of reports in both languages. Check the [source, evidence and revision](09-onboard-information.md#reports-and-credit) independently of M23.
- [x] **FIX-012 — Use credible names throughout the simulation** (2026-12-26, requested). Replace *Generated stations* in the catalog and information screens with useful station details where applicable. Give all objects, including generated stations, realistic names. Keep data sources and generation methods in the technical documentation.
- [x] **FIX-013 — Distinguish stations from celestial bodies** (2026-12-26, requested). Use *Lunar Orbital Station* for the facility and *Moon* for the body. Apply this distinction in both languages across the catalog, flight planner, HUD and log. Keep the port number separate from the station name.
- [x] **FIX-014 — Keep time running after docking** (2026-12-26, requested). Save the docking checkpoint and continue the simulation after a successful docking. Check that the station moves, the player can still pause manually and a scheduled return departs on time.
- [x] **FIX-015 — Keep the lunar station aligned with the local horizon** (2026-12-26, reported). The station orbits 100 km above the Moon. The original station held a fixed attitude relative to the stars. Keep the same side facing the Moon throughout each orbit. Apply the corresponding angular velocity to the ports and docked ship. In the station camera, check that the lunar horizon stays steady, terrain passes below and stars move across the view. Preserve the Moon's orbit around Earth.
- [x] **FIX-016 — Remove the atmospheric glow around the Moon** (2026-12-26, reported). Check the shared sky shader for light added on both sides of the lunar limb. Show a sharp boundary against space when the Moon fills the view and when it appears beside Earth. Preserve Earth's atmospheric glow.
- [x] **FIX-017 — Explain how to use the telescope** (2026-12-26, reported). Guide the player from Information or the catalog to a first observation. Explain automatic pointing, target visibility, how to record a measurement and where to find it in the log. When the target is hidden, explain how to advance time and try again. Distinguish an unavailable pointing direction from an obstructed view.
- [x] **FIX-018 — Apply Oxanium and JetBrains Mono throughout the interface** (2026-12-26, requested). Follow the [typography specification](prlx-typography.md). Use shared text styles for menus, panels, the HUD, object labels and diagnostics. Use Oxanium (400–700) for the wordmark, headings, labels, descriptions and warnings. Use JetBrains Mono (400 and 500) without ligatures for telemetry, units, coordinates and diagnostics. Bundle static fonts and both OFL licenses for offline use. Check Polish glyphs, fixed unit positions, click targets and readability at 720p, 1080p and 2160p on bright and dark backgrounds.
- [x] **FIX-019 — Clear the active target on arrival** (2026-12-26, requested). Remove the completed target, range and guidance marker from the HUD. Keep the current location and flight history available. Show the next target only when another leg becomes active.
- [x] **FIX-020 — Confirm before quitting** (2026-12-26, requested). Confirm **F10 → End game** before returning to the main menu. Confirm **Quit prlx** or a window close request before closing the application. With unsaved progress, offer a slot save, discard and cancel. Keep the session open if the player cancels or the save fails.
- [x] **FIX-021 — Save and load games in multiple slots** (2026-12-26, requested). Let the player choose a slot in the Save and Load menus. Start with 30 manual slots. Name each save automatically using the localized format `Playthrough - Location - Play time`, for example `Playthrough 2 - Lunar Orbital Station - 03:42:18`. Keep the automatic checkpoint separate from the manual slots.
- [x] **FIX-022 — One telescope** (2026-12-27). Information and Catalog supply a snapshot of pointable targets. Both use **↑ / ↓**, **Enter** to record, **F4** to plan, **Shift+F4** for orbit and **Esc** to restore the parent selection. The session check compares the two Mars readings at one tick.
- [x] **FIX-023 — Plan a visit from Destinations** (2026-12-27). Use the F4 design for [selection and preview](f4-review.md). Show the ship, place, purpose, endpoint and any separate action after arrival. Calculate the timeline before approval.
- [x] **FIX-024 — Inspect the active route during flight** (2026-12-27). Open the current route with F4. Show the real guidance state, target and remaining powered phases up to the next decision. Inspect alternative destinations without redirecting the ship.
- [x] **FIX-025 — Keep each orbital station facing its host body** (2026-12-27). All 16 orbital stations keep local −Y toward the host. Guidance tracks each moving port through the 20 m hold, capture and release. A free ship inherits the rotation at release. Its [gravity gradient torque](02-flight-model.md#orbital-attitude-in-the-main-game) depends on the hull inertia. Save version 6 supports the rotating frames.
- [x] **FIX-026 — Stop hull and station flicker** (2026-12-27). The game disables the depth prepass and retains the original surface maps and lights. [Frame comparisons](hull-flicker.md) on Intel Iris Xe show 96.9–99.8% fewer large color changes on the four hulls. The flight to Zenith maintained at least 57 FPS at 1280 × 800.
  - [x] Repeat the [frame comparison](hull-flicker.md#other-renderers) on a second hardware GPU. On the RTX 4060 Laptop GPU, the two settings gave identical pixel counts for all 236 running pairs.
- [x] **FIX-027 — Simplify ship selection** (2026-12-27). The [hangar](../README.md#fly-between-earth-stations) types the ship name, dimensions, mass and port position over the scene with a blinking cursor. The ship list omits the shortcut footer. Press **Enter** or double-click the ship name to board at any time. Gemini uses the [EU flag](../tasks/M17.md#finishes-and-lights) in the hangar and in flight.
- [x] **FIX-028 — Clarify what each flight view shows** (2026-12-27, [camera review](#camera-review)). The first remote source is Atlas. Deployed probes follow in M20–M22.

- [x] **FIX-029 — Clarify saved destinations and catalog search** (2026-12-27). [Save for later](../README.md#keep-a-list-of-destinations) pins a place in F4. The typed query replaces the prompt and the caret blinks while the simulation is paused.
- [x] **FIX-030 — Release the ship at any berth** (2026-12-27). [Manual release](../README.md#change-or-cancel-a-flight) works at every station with the pilot aboard and cargo operations complete. The ship inherits the moving port velocity and spin.
- [x] **FIX-031 — Plan from the ship in flight** (2026-12-27). [Diversions](02-flight-model.md#route-changes-in-flight) start from the current time, position, velocity, attitude and spin. The approved flight remains active until the pilot accepts a new preview.
- [x] **FIX-032 — Park idle transfer lines on Nereus** (2026-12-27). Both lines stay folded beside the tanks. The [docking mechanisms](../tasks/M17.md#flight-hardware) follow the latch and hatch sequence independently.
- [x] **FIX-033 — Cancel an approved route** (2026-12-27). [Cancel route](keyboard-map.md#navigation) in F4 resumes free flight at ×1, releases the destination berth and clears a scheduled return. The ship keeps its motion.
- [x] **FIX-034 — Stabilize manual flight** (2026-12-27). **B** stops drift and spin once. **Shift+B** toggles continuous [flight assistance](02-flight-model.md#manual-flight-assistance) on released axes. When opposing the current motion, **W** and **S** hold zero longitudinal speed until the pilot presses the same key again or holds it for two more seconds.
- [x] **FIX-035 — Simplify the flight HUD** (2026-12-27). The [HUD](flight-hud.md) centers the pause label and identifies the motion reference. The planner, clock, menu, stabilization and docked spacewalk shortcuts remain available through the icons and keyboard.
- [x] **FIX-036 — Direct sunlight** (2026-12-27). [Flight cameras](../README.md#find-the-sun-from-atlas) show glare around the visible solar disc. Eclipses reduce direct light on the ship and station. Foreground geometry blocks glare. The HUD stays readable.
- [x] **FIX-037 — Start in the cockpit** (2026-12-27). From the [main menu](keyboard-map.md#screen-map), cabin flights open in camera **1** at ×1. **F1** opens help on demand. A load through **F10** retains the pause on load.
- [x] **FIX-038 — Show the bow from the cockpit** (2026-12-27). Camera **1** shows the bow at the berth and in flight. Camera **2** keeps the docking axis clear. The [cockpit checks](../tasks/M17.md#cockpit-visibility) cover each new ship.
- [x] **FIX-039 — Telescope occultation.** The [foreground body](04-sky-and-gates.md#solar-system-catalog-checks) determines the view, visibility and recording decision. Check Earth from [low orbit around Deimos](../README.md#fly-to-deimos).
- [x] **FIX-040 — Camera labels and arrival.** The [flight HUD](flight-hud.md#what-changes-during-flight) clears the destination on arrival. Alt+5 offers the station's host body during approach. The berth and latch readings share the lower row.
- [x] **FIX-041 — Atlas light time.** Both [signal paths](02-flight-model.md#radio-propagation) account for Earth's motion. Atlas transmits from its position after processing. The HUD shows the pending request and keeps the last delivered image until the next one arrives.
- [x] **FIX-042 — Landing camera selection.** [Landing and lift-off](../README.md#follow-a-landing-on-the-moon-or-mars) keep the selected view. Camera 3 identifies the local orbital station at all altitudes.
- [x] **FIX-043 — Landing terrain.** [The surface](../tasks/M15.md#ground-rendering) uses a shared scale along each grid ring, filtered soil detail and opaque ground under the approach path.
- [x] **FIX-044 — Landing frame rate.** The client prepares terrain materials before descent. The [landing benchmark](../tasks/M15.md#landing-benchmark) checks every one-second window through contact and verifies the landing save on both bodies.
- [x] **FIX-045 — Continuous flight.** Keep the clock running at flight milestones. Stay in the parking orbit during a review and plan the next maneuver from the current state.
- [x] **FIX-046 — Time acceleration.** Add a [persistent choice](../README.md#time-acceleration) of manual speed, automatic speed or a return to real time at important events.

### Settings and lists

- [x] **FIX-047 — Change time modes in the settings row.** Make **Time** work like **Beacons**. Cycle through the three modes in the row and remove the large explanation panel.
- [x] **FIX-048 — Align setting names and values.** Keep names aligned to the left. Align values to the right and use the mint accent color. Keep values legible on the selected row in both languages.
- [x] **FIX-049 — Separate mouse selection from editing.** The first click anywhere on an unselected row only selects it, even over a value or an arrow. On the selected row, click the value to cycle through choices. For numbers, click **‹** to decrease or **›** to increase the value. Clicking the label leaves the value unchanged.
- [x] **FIX-050 — Simplify Keyboard controls.** Omit individual ship shortcuts such as **Select Kepler** from the list of bindings. Group the remaining commands by context so the player can see where each binding applies. Consider a tree with expandable context groups.
- [x] **FIX-051 — Show the position in long lists.** Add a vertical scrollbar alongside the existing counter, such as **12 / 103**. Its thumb should indicate the visible part of the list and move as the player scrolls.
- [x] **FIX-052 — Remove shortcut hints from lists and settings.** Omit navigation and action prompts. Keep the assigned keys visible in **Keyboard controls**.
- [x] **FIX-053 — Reserve the navigation arrow for screen changes.** In **Settings**, show the trailing **→** only on **Keyboard controls** and **Back**. Keep the **‹** and **›** controls for numeric values.

### Surface flight plans and the flight clock

- [x] **FIX-054 — Plan a surface landing via orbit.** When the pilot selects **Land on the surface** in F4, show the landing site as the destination in the preview and the active route. Plan an orbit suitable for the site, then descend directly from that orbit. Skip the station rendezvous, port reservation and docking. Keep station docking as a separate destination choice.
  - For the Moon, use the [Apollo 11 flight plan](https://www.nasa.gov/wp-content/uploads/static/history/alsj/a11/a11fltpln_final_reformat.pdf#page=169) and [descent timeline, pages 3-68 and 3-69](https://www.nasa.gov/wp-content/uploads/static/history/alsj/a11/plans11.html) as references. Enter lunar orbit, adjust it to a near-circular orbit, lower the closest point of the orbit for descent, then brake under power and touch down. In prlx the same ship performs all maneuvers.
- [x] **FIX-055 — Keep both clocks and time acceleration visible.** Show the story date and time in `yyyy-MM-dd HH:mm` format in the upper-right corner of the flight HUD. Show the elapsed flight time below it. Show the stopwatch and multiplier only above ×1. FIX-065 defines the two time counters.
- [x] **FIX-065 — Keep time during slow frames after undocking.** Both [HUD readings](flight-hud.md) use the simulation tick. Show total elapsed hours, minutes and seconds, for example `125h20'10"`. Keep real play time in the save slots. Release Gemini from Atlas with **U**. In free flight, run for 12.5 seconds at each selected speed. Check that the simulation advances by 12.5, 125 and 1,250 seconds at ×1, ×10 and ×100. Include slow frames, a pause and the flight menu.

### Manual flight and landing terrain

- [x] **FIX-056 — Allow manual flight to an orbital station.** Extend the [local takeover command](keyboard-map.md#flight-and-hud) to the entire flight to a station. Let the pilot switch off the autopilot during transfer, orbital maneuvers, rendezvous or final approach and fly to the port manually. Preserve position, velocity, attitude and spin when control changes hands.
- [x] **FIX-057 — Allow manual landing on the Moon and Mars.** Let the pilot take control at any point from the departure burn in orbit through braking and final descent. The pilot can control thrust and attitude all the way to touchdown. Check both a fully manual descent from the orbit in FIX-054 and a takeover during automatic braking. The ship must continue from its actual state when the pilot takes control.
- [x] **FIX-058 — Use regional elevation data for landing terrain.** The [terrain generator](../tasks/M15.md#ground-rendering) can use a coarse elevation map of each body to preserve the shape of the surrounding terrain. Use lunar data for the Moon and Martian data for Mars. Generate finer details consistently at each location and distinguish them from measured elevations. Use the same ground heights for the visible surface and landing contact, including when the pilot steers away from the planned site.

### Onboard telescope

- [x] **FIX-059 — Show the current field of view.** The [telescope](../README.md#zoom-the-telescope) displays the vertical angle selected with the mouse wheel. It retains the setting across target changes and a visit to help or the flight menu. Each new telescope view starts at 12°.
- [x] **FIX-060 — Resolve small discs at high magnification.** The sky renderer uses the angular size of the body and the current pixel scale. The [rendered test](../tasks/M4.md#onboard-telescope-review) compares the illuminated edge of Mars with its projected position at 0.01°.

The remaining observatory work from [PR #3](https://github.com/trelak-net/prlx/pull/3) belongs to the same onboard instrument.

- [ ] Let the pilot point the telescope manually.
- [ ] Render multiple bodies in the same field and let the pilot select and track a moon in the image.
- [ ] Add exposure control and an image archive that retains the observation settings.

### Hangar and affiliation

- [x] **FIX-061 — Keep the hangar free of duplicate instructions.** Use the chevrons to preview affiliations and **Start flight** to board. Keep the [FIX-027 readout](../tasks/M17.md#player-affiliation-review).
- [x] **FIX-062 — Check all ship finishes.** The [flight benchmark](../tasks/M17.md#flight-benchmark) checks every marking on all four hulls for each of the six affiliations. It verifies the choice again at Zenith D01.

### Camera review

- [x] **FIX-063 — Clear the cockpit reticle while the ship is connected.** [Camera 1](flight-hud.md#what-changes-during-flight) hides the reticle from capture through release. Camera **2** keeps the docking axis visible. The rendered checks cover initial boarding at Atlas, lunar docking and manual departure.
- [x] **FIX-064 — Make celestial bodies recognizable.** Replace the schematic globes in **F4 → Destinations** and the generic surface patterns in flight and in the telescope with maps for each body where available. Start with Earth, the Moon and Mars. Check recognizable features at thumbnail size and under magnification. Record sources and distinguish measured imagery from generated detail.
- [x] **FIX-066 — Show the alignment reticle only in the docking camera.** Keep the center of the cockpit and telescope clear. Show the receiver axis in camera **2**. Check **1 → 2 → 1** after manual release and check the telescope at maximum zoom. Keep the port position marker and observation markers independent of the reticle.

The [flight controls](keyboard-map.md#flight-and-hud) keep views 1–5. The cabin uses a drawn window frame and the [pilot position for each hull](../tasks/M17.md#cockpit-visibility) to show the bow. The docking axis stays fixed. The station overview, chase and lunar view are virtual aids. The camera selected by the pilot survives manual, scheduled and planned departure. Three additional inspection cameras use the hull bounds. Their aim is independent of flight inputs.

The telescope uses the same ship position for the image, occultation test and observation record. Station destinations offer a separate host-body choice. The receiver starts with individual Earth images from Atlas OPT-01, mounted 120 m along station −Y. The command intercepts the moving station. Setup, exposure and processing take 2, 1 and 1 seconds respectively. The return wave meets the actual ship path. These images are session-only. [M18](../tasks/M18.md) adds science requests, persistence and replay. Probe sources and recordings remain in M20–M22.

**Checks for the design**

- Compare the four ships at Atlas D01, during release and at the 20 m hold. Verify that changing the view or adjusting a camera leaves the ship's motion and guidance unchanged.
- Open a different draft in F4. The destination shortcut must still use the approved route. Use the same observer position for the telescope image, visibility test and observation record. Restore the previous view and aim on exit.
- Check a probe before the first image arrives, after receipt and during a signal gap. Only show frames that have reached the ship.

### Navigation review

The [destination planner](../src/Prlx.Game/PlannerPanel.cs) uses a personal list. The [catalog](keyboard-map.md#information-catalog-and-telescope) remains the full search interface. The pilot can pin a place or send the selection to the draft for one visit. The [simulation](../src/Prlx.Simulation/TravelPlan.cs) checks the selected orbit or a specific station and berth before departure.

- [x] Merge multiple sources for each place. Keep pins and confirmed visits in the flight save.
- [x] Keep docking, orbital insertion and a later landing distinct. Separate live port commands from draft parameters.
- [x] Review a route and its next decision without changing the autopilot. Keep a local diversion in the draft until approval.
- [ ] Review whether pilots also need a history of completed stages and predicted arrival times during direct local guidance. The [powered route](../src/Prlx.Simulation/PoweredRoute.cs) stores timed arcs. [Local guidance](../src/Prlx.Simulation/FlightSession.cs) advances by phase.
- [ ] When a tracked objective becomes available, use its existing destination ID as the first group. Keep mission selection and progress in the mission system.

### Station orientation checks

Before FIX-025, only the lunar station kept the same side toward its host. The other 15 stations turned through 90° relative to the local vertical in a quarter orbit. The [station tests](../tests/Prlx.Simulation.Tests/StationFrameTests.cs) now sample the host direction, angular velocity and port velocities over one orbit. The Mars station orbits 400 km above the surface with a period of about 118 minutes. The Phobos survey station also orbits Mars in this model. Facilities attached to gate frames retain their previous poses.

The tests cover Mars D01 and D02, a moving hold, time acceleration, automatic release, manual drift and validation of a version 5 attachment. A separate calculation sums the moments on six masses. See [the verification record](../STATUS.md#2026-12-27--fix-025) for the flight and save checks.

### Desktop controls v1

- [x] Keep each interrupted screen and its selection, separate pause from screen time locks and keep one planner draft.
- [x] Give the active screen or HUD group keyboard focus. Suspend held axes until a fresh press.
- [x] Use the [same commands](keyboard-map.md) for flight, instruments, mouse actions and localized help. Confirm a ready preview separately.
- [x] Store device overrides outside the flight. Validate the default profile, migration conflicts and unbound actions in CI.

## Milestones from playtesting

The first playtest on 2026-12-26 led to M15–M17. The docking review on 2026-12-28 added M26. The numbers identify the work. The implementation order is open. Use the M17 models to review M15 cameras and M16 clearances.

### M15 — Continuous landing sequence

[Landing controls](../README.md#follow-a-landing-on-the-moon-or-mars) and the [PR #2 review](../tasks/M15.md) cover the Moon and Mars.

- [x] Follow the same ship from deorbit through braking, final descent and surface contact. Verify camera distance, attitude continuity, contact state and reload across the former 500 m transition.
- [x] Follow the crater, ridge, rocks and ship through accelerated flight, the 500 m transition, level flight at 400 m and the final 15 seconds at normal speed. Check the guidance display, shadow in sunlight, contact save and engine cutoff in the mixer.
- [ ] Watch both descents at ×1 from orbit to the ground. Check for sudden changes of viewpoint, apparent size or position. Listen for the drive to stop while the [cabin fans continue](08-cockpit-audio.md#station-traffic-and-field-work).

### M16 — Extravehicular activity

Design the full procedure for leaving the ship in a powered suit, working outside and returning through the airlock. Coordinate the hatch dimensions and working distances with M17.

- [ ] Make each step clear from the cabin through the airlock to the external task and back. Show who has control, the next action and the way back to the hatch.
- [ ] Check the camera and relative motion during exit, maneuvering, work and reentry. Test with a moving ship and verify that the pilot can recover after drifting away.
- [ ] Check assistance and the work position at an instrument mount. With M20, install, commission, service and recover a device. Return to the hatch without requiring a walkable interior.

### M17 — Spacecraft and orbital station design

New games use the four supplied spacecraft and four station classes. The 1.90 m suited pilot serves as the scale reference. See the [integration record](../STATUS.md#2026-12-26--fleet-and-docking).

- [x] Inspect [Kepler, Polaris, Manta and Gemini](../tasks/M17.md#spacecraft) in the local hangar. Check the motion and return of the landing gear, access equipment, deployable instruments, arm, docking hardware and engines.
- [x] Inspect [Hestia, Vulcan, Argus and Nereus](../tasks/M17.md#stations) in the local docking viewer. Check direct and extended ports, capture, draw-in, hatch opening and release. See the [limits of these checks](../tasks/M17.md#preview-checks).
- [x] Maintain at least **30 frames per second** in the [local previews](../tasks/M17.md#frame-rate). Check the full models and moving parts in close-up. The [54 views tested](../STATUS.md#2026-12-26--m17-model-review) met the target at 1280 × 800.
- [x] Run the [30 FPS flight check](../tasks/M17.md#flight-benchmark) with the integrated models. Use imported mesh levels and hide distant latches independently of simulation time and collision checks.
- [x] Select a ship at the start of a game. Map the [station layouts](../tasks/M17.md#flight-hardware) to existing destinations. Keep the original hardware when loading earlier saves.
- [x] Fly to a direct or extended port through the same planner. Check moving port axes and swept hull clearance. Route around the station when the path to the approach corridor is blocked.
- [x] Simulate [capture and release](../tasks/M17.md#docking-and-release) on the flight clock. Interlock the hatches and latches. Resume from a saved intermediate pose and compare the next ticks with an uninterrupted flight.
- [x] Integrate the [Orbital 2.1 finishes and lights](../tasks/M17.md#finishes-and-lights). Assign repeatable paint and markings for each playthrough. Drive both ship hatch leaves, the lock wheel and the station signals from the flight clock.
- [x] Choose an [affiliation](../tasks/M17.md#finishes-and-lights) in the hangar, preview the paint and insignia on any hull, and keep the choice in each save. Older flights keep their previous markings.
- [ ] Let the player choose colors and insignia separately. Define station operator selection and when a story assignment takes priority. Show the result before boarding and save confirmed choices.
- [ ] Compare the pilot, hatch, ship, docking port and station at the same scale. Check clearance for the suit and for a ship approaching a port with adjacent berths occupied.
- [ ] Review the designs from the cockpit, docking camera and suit. Match the visible geometry to the docking points, airlocks, thrusters and collision volumes. Keep port numbers legible on approach.
- [ ] Include the science rack, docking ring, deployed hardware and exhaust clearance in the scale study. Recognize the long-range ship by silhouette, name, radiators, optics, antennas, thrusters, lights and service fittings.

### M26 — Request docking clearance in free flight

**Planned.** A pilot who reaches a station in free flight should be able to request docking from the cockpit without creating a route in F4. The request keeps the ship under manual control.

- [ ] Add a cockpit action and a configurable shortcut. Let the pilot identify the nearby station and select a free, compatible [berth](07-continuous-flight.md#earth-station-a). Show the reason when a port is unavailable.
- [ ] Have the station confirm clearance and reserve the selected port. Show the station name, port number and approach instruments for that moving port. Keep the ship's position, velocity, attitude and spin when clearance arrives.
- [ ] Let the pilot fly the approach or hand it to the autopilot. Use the same [capture limits and latch sequence](../tasks/M17.md#docking-and-release) as a planned arrival. If clearance is denied or withdrawn, explain why and let the pilot request another port. Release the reservation on cancellation.
- [ ] Test departure from Atlas D01, manual docking at another Atlas port and an autopilot handover at a lunar station. Repeat with a closed port. Check that the selected ring, docking camera and instruments agree throughout the approach.

## Player requests

All items below belong to the same game. The stage in each row identifies the first playable check. Later stages extend the flight already in progress.

| First check | Requested behavior |
| --- | --- |
| M10 | Start or continue one game. Use the same ship, clock, saves and [Navigation](07-continuous-flight.md#one-navigation-panel) everywhere. Keys open instruments and views. Select destinations on the map. |
| M10 | Choose Polish or English in [Settings before starting a game](07-continuous-flight.md#menus-and-settings). In flight, press **F10** to save, load or adjust language, volume and display settings. Leave **F2**, **F5** and **F9** unassigned. |
| M10 | Use the [flight HUD](flight-hud.md) with the mouse or keyboard. Keep the centre clear. Show the current berth, approach readings, warnings and available commands as the flight changes. The flag follows the active suit or surface task. [Window checks](../STATUS.md#2026-12-26--flight-hud) cover both languages. |
| M10 | Start at a [large Earth station with twelve docking ports D01–D12](07-continuous-flight.md#earth-station-a). Read the numbers on the structure and in Navigation. Choose a free port, change berths, dock at another station and return to a different berth. |
| M10 | [Plan the route and ship movements](07-continuous-flight.md#route-and-maneuver-timeline) before departure. Approve automatic flight once. Take control or change the remaining route at a review point. |
| M10 | See the Moon, stars, the Milky Way and visible planets from ordinary flight cameras. Use the telescope from the same ship. Identify what blocks a target and when it will reappear. |
| M10 onward | Find all [major Solar System bodies](#solar-system-catalog) in Navigation and the encyclopedia. Browse a planet and its moons, locate a minor planet and check when it can be observed or visited. |
| M10 | Hear [fans, life support and distinct engine sounds](08-cockpit-audio.md) in flight. Hear advance notices for route events and warnings for unsafe docking. Read the same information with sound off. |
| M10 | Browse the [onboard encyclopedia and astronomy bulletins](09-onboard-information.md). Follow a new planet from candidate to confirmation. Open the object in Navigation without changing the route. |
| M11 | Enter lunar orbit, review the result, change orbit and dock. Depart again without restarting. |
| M12 | Point the telescope from a bulletin, record an observation and add it to the log. Hear the suit jets and lander engine from their own listening positions. |
| M13 | [Arrive at Mars](07-continuous-flight.md#orbits-and-correction-points), check the first orbit, transfer to a second orbit and choose station docking or landing. |
| Before M14 | Receive a [report about an unidentified object](09-onboard-information.md#the-kuiper-belt-report) on a provisional orbit around the Sun in the Kuiper belt. Follow later reports, narrow the search and investigate. Keep its identity open. |
| M14 | Take very large objects through the [Solar System gate](04-sky-and-gates.md#solar-system-gate-geometry). The gate has a 2 km outer diameter, a square 100 × 100 m rim section and a 1.8 km clear opening. Use a diameter of 1.6 km for a medium-sized example. Check clearance along the full length of each object. |
| M18–M19 · planned | [Request an exposure](10-field-science.md#one-flight-to-mars) from a moving station. Allow for signal travel in both directions. Compare it with the ship's view and use parallax to choose a follow-up or continue the flight. |
| M20–M22 · planned | Carry compact instruments. Deploy probes with at most small maneuvering thrusters. Select [Lagrange regions by body pair](07-continuous-flight.md#science-destinations), revisit equipment and retrieve archived evidence. |
| M23–M24 · planned | Connect the [hangar selection](10-field-science.md#affiliation-and-other-researchers) to research policies and resources. Meet other scientists, share public results or investigate a private prospecting claim. |
| M25 · planned | Investigate an optional lead using the same evidence and flight tools. Keep free exploration available. |
| [M26 · planned](#m26--request-docking-clearance-in-free-flight) | Request clearance at a nearby station in free flight. Select a port and dock manually or with the autopilot. |

## Solar System catalog

Use one dated, offline catalog for the map, sky, telescope, route planner and encyclopedia. Include every known body in the groups below for that release. The examples identify objects to check during development.

| Group | Planned coverage |
| --- | --- |
| Sun and planets | The Sun, Mercury, Venus, Earth, Mars, Jupiter, Saturn, Uranus and Neptune |
| Dwarf planets | Ceres, Pluto, Haumea, Makemake and Eris. Keep candidates distinct from [recognized dwarf planets](https://science.nasa.gov/solar-system/planets/). |
| Natural satellites | All confirmed moons of planets, dwarf planets and included small bodies, regardless of size. Include moons with provisional designations. Check the Moon, Phobos, Deimos, Europa, Titan, Miranda, Triton and Charon. |
| Asteroids and other minor planets | Large bodies across the main belt, Trojan populations, Centaurs and the region beyond Neptune. Check Vesta, Pallas, Hygiea, Quaoar, Orcus and Sedna. |
| Comets | Large known comet nuclei, including those on long-period orbits |

For the first catalog check, use **100 km in diameter** as a proposed threshold for asteroids, other minor planets and comet nuclei. Retain possible large bodies with uncertain sizes for review. The [catalog checks](04-sky-and-gates.md#solar-system-catalog-checks) cover missing diameters, duplicate names and updates.

The [2026-12-25 directory](../THIRD_PARTY.md#solar-system-directory) contains the Sun, eight planets, the Moon, Pluto, 460 other planetary satellites, 499 confirmed small-body satellites, 9,301 minor planet records and 4,099 comets. **F3** opens the same search from flight, Navigation and Information. Entries show the available measurements. The four main belt stations use approximate elliptic orbits. Track the remaining diameter and satellite coverage checks separately from the list of reachable stations.

## Integration plan

| Playable stage | Player check |
| --- | --- |
| [M10 • Earth stations](../tasks/M10.md) | Select another station, inspect or edit the maneuver timeline, authorize automatic flight, dock, save, depart and return. |
| M11 • Earth and Moon | Capture into lunar orbit, review the result, change orbit and dock. Plan the return from the current state. |
| M12 • Operations at the current location | Use the telescope, suit and lander during the active flight. Return to the moving station. |
| M13 • Mars and Phobos | Plan [Mars capture and orbit changes](07-continuous-flight.md#orbits-and-correction-points). Choose a station approach or a validated descent. Continue the Phobos survey on the same clock. |
| Before M14 • Outer Solar System | Follow the Kuiper belt story from the first report to an observation. Verify the orbit and data coverage before planning a survey. |
| M14 • Connected systems | Discover a passage, cross, dock at a remote station and return with the log and earlier bulletins. Test a [large object in transit](04-sky-and-gates.md#large-object-transit), including a stop and reversal. |

### Field science and exploration

**[The story begins in 2070](01-vision.md#the-pilot-as-a-scientist).** Robots and automated systems handle most routine work. In M19, check that the pilot can inspect the evidence behind an automatic match. In M22, let a survey flag a change while the pilot flies elsewhere. The pilot can choose a follow-up or continue the approved flight.

**Proposed sequence · 26 December 2026.** All checks below are pending. M18 and M19 can use an existing station and the ship while landing, EVA and vehicle design remain under review. The [design](10-field-science.md) separates author direction from examples and [open decisions](10-field-science.md#decisions-for-review).

| Milestone and playable step | Depends on | Acceptance evidence to collect |
| --- | --- | --- |
| [M18 · Request a measurement from Atlas](../tasks/M18.md) during a flight. | Shared clock, motion, log and saves | Match the [timing examples](10-field-science.md#light-time-checks). Keep an exposure after a late cancellation. Compare event histories after a maneuver, reload and time acceleration. |
| M19 · Compare [Atlas and ship frames](09-onboard-information.md#compare-two-observations) en route to Mars. | M18, telescope and route reviews | Separate a match from a candidate. Manual and assisted results agree. Explain what another view would test. Continue to Mars with or without a follow-up. |
| M20 · Deploy and recover a [named instrument](10-field-science.md#equipment-in-the-field). | M18, M16 and M17 for handling, M15 for the surface check | Verify release motion and clearance. Leave a camera to record ascent. Recover it after a long flight and reload with its identity and records intact. |
| M21 · Visit a [Lagrange region](04-sky-and-gates.md#lagrange-regions), deploy a probe and return to it. | M20 and planning for moving targets | Distinguish both L2 systems in F4. Verify geometry, drift, corrections and recovery. Compare the projected Sun–Earth L4/L5 baseline in two directions. |
| M22 · Run an [unattended survey](10-field-science.md#campaigns-and-archives) and request a recording. | M18–M20 | Reproduce the same transient at different time scales. Preserve one segment before expiry and verify an overwritten result for another. |
| M23 · Apply research policies and work with another researcher. | M19, M22 and the [FIX-011 report format](09-onboard-information.md#reports-and-credit) | Test independent play, sharing, refusal and independent confirmation. Verify contributors and receipt after publication and signal travel. |
| M24 · Test a [prospecting claim](10-field-science.md#private-prospecting) and recognize traffic. | M15–M17, M20 and M23 | Disprove one lead with a sample and keep a second for further study. Exchange data with a third party. Match vessels to radio calls, captions and reports. |
| M25 · Extend the optional outer-system investigation. | M19, M21–M23 and the existing M14 passage | Preserve the current survey route. Test alternative hypotheses, recovery after a missed event, early independent discovery and a fresh save without spoilers. |

## Acceptance work

- **M10**. Compare the per-maneuver flight trace with the approved plan. Extend the editor to individual burns, turns and arbitrary multi-stop itineraries. Test additional occupied ports and recovery after a rejected approach.
- **M11**. Compare the powered orbit changes with an independent propagator. Check continuous clearance between forecast samples on the longest trips.
- **M12**. Verify perception of the warning mix on speakers, test sight lines on a physical GPU and extend the suit checks to freely moving vehicles. Complete the bulletin filters and follow controls.
- **M13**. Validate the atmospheric model and heating limits with independent entry cases. Check higher precision satellite ephemerides against the two-body catalog estimates.
- **M14**. Extend obstruction checks to moving exit traffic and additional hull shapes. Compare the two views during ship rotation and reversal. Keep the identity and origin of the object open.

### Additional flight checks

- **M10–M11.** From Atlas, [choose Mars first](07-continuous-flight.md#choose-the-destination-first) and plan two orbit reviews without a key sequence from the tester. Check the current berth, destination port, intermediate legs and prerequisites. Compare a station approach with an independent orbit.
- **M10–M13.** Compare [520 km and 545 km orbits](07-continuous-flight.md#observations-on-the-route). Explain whether visibility, lighting, surface access or the next useful observation justifies an altitude change.
- **M10–M14.** Preserve automatic flight after one approval, optional reviews and supported takeover. With sound off, explain the 20 m hold, control at Deimos and the next available action in both languages.
- **M12–M14 with M18 and M20.** Leave a telescope running on a moving station and a camera at the surface. After departure, reload and revisit both. Compare device IDs, scheduled actions, ascent footage, retained records and pending replies.

Use the [future playtest questions](gameplay-review.md#field-science-playtest) to review these proposals. Keep the [existing exercises](#existing-exercises-and-reference-cases) as development and regression fixtures. In the game, provide optional training instructions for the current flight.

## Existing exercises and reference cases

| Stage | Player experience | Evidence of completion |
| --- | --- | --- |
| [M1 • First approach](../tasks/M1.md) | Fly, switch between four cameras, dock with a moving station and depart. | One hour of numerical orbital flight and three approach cases agree with the independent reference. |
| [M1.1 • Interface language](../tasks/M1.1.md) | Switch between Polish and English during flight. | The controls, readings and help change together. The game restores the selected language on restart. |
| [T1 • Terrain](../tasks/T1.md) | Inspect a part of Atlas crater from orbit down to a low pass. | Repeatable terrain, verified source elevations and real GPU measurements. |
| [M2 • Navigation](../tasks/M2.md) | Predict motion, change reference frames, plan a burn and accelerate time. | Predictions match flight. Scrubbing future time leaves live state untouched. |
| [M3 • Earth to Moon](../tasks/M3.md) | Leave the Earth station and dock in lunar orbit. | Ephemeris-backed bodies, two orbiting stations, finite burns, time controls and a repeatable save before a correction. |
| [M4 • Observatory](../tasks/M4.md) | Find recognizable stars, see the Milky Way and record an eclipse. | Compare directions and brightness of reference stars and recreate an observation from a saved pose and exposure. |
| [M5 • Suit](../tasks/M5.md) | Leave the ship, inspect a nozzle and return through the airlock. | Inherit the hatch point velocity including rotation. The unattended ship keeps flying. |
| [M6 • Surface](../tasks/M6.md) | Land on the Moon, walk outside and return to orbit. | Gear contact agrees with the rendered surface. Atmospheric flight and drag need a separate trial on a suitable world. |
| [M7 • Solar System](../tasks/M7.md) | Visit a moon of another planet and compare records from different viewpoints. | Continuous approaches, consistent ephemerides, orbiting traffic and a hidden but discoverable local gate. |
| [M8 • First connection](../tasks/M8.md) | Find and investigate the ring, observe the far side, send a probe and cross. | Two moving gates in separate systems, velocity mapping, simultaneous views and a safe mid-transit reversal. |
| [M9 • Network](../tasks/M9.md) | Visit further systems and investigate clues about the builders. | Consistent generated worlds, versioned data, persistent discoveries and a resumable investigation. |

**First complete voyage.** At M3 demonstrate undocking, choosing a transfer time, inspecting closest approach, executing a maneuver, turning to watch Earth recede, braking at the Moon and docking by hand.

Write a task card for each integration stage as it approaches. Hand off a new session through [STATUS.md](../STATUS.md).
