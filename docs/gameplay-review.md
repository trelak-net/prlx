# prlx flight review

Build [c73027c](https://github.com/trelak-net/prlx/tree/c73027c) · 26 December 2026 · Main game

## 1. From Atlas to Zenith

You fly a spacecraft, plan each trip and use the telescope to investigate reports. Start with a short flight between two moving stations. Then take the same ship to Deimos and Mars. The ship, clock, observations and saves stay with you. You can explore without following the survey story.

![Atlas Station A. The ship starts at the amber D01 label.](earth-station.png)

### Try the first approach

1. For English, choose **Ustawienia → Język** and press **Esc**. Select **New game**, choose a ship and press **Enter**. Check the cockpit view with the clock running at ×1. You are docked at **Atlas A / D01**, 400 km above Earth. Atlas has twelve ports. The first local destination is **Zenith B**, about 10 km away. The route preview shows the assigned port.
2. Press **F4**, then **H** to request a hold. Press **B** to preview the phases, times and total change in velocity (Δv). Check that the last phase is a hold. Press **Enter** to approve. If paused, press **Space** to resume.
3. Press **2** for the docking camera. **X** speeds up time, **Z** slows it down and **Space** pauses or resumes. At 20 m the autopilot matches the port's motion. Look at the gap, closing speed, lateral offset, drift and alignment. Press **Enter** to continue.
4. After docking, look for the new berth and the running clock. The previous target clears and the game writes a checkpoint. Continue from Zenith with **F4**.

### What the pilot controls

Turning the ship changes the direction of thrust. It takes a burn to reverse your motion. Propellant is unlimited. Force, torque and braking distance still matter. On a direct Earth approach you can take control with **P** and return to guidance with **P**. **Space** pauses or resumes flight in each phase.

Listen for the fans, the main drive, braking and maneuvering jets. Watch for a warning when the approach exceeds a limit. Compare the stars and the Milky Way in different cameras. Press **5** for the Moon. When Earth blocks the view, check the countdown.

**Review question.** At the 20 m hold, can you tell what the autopilot is waiting for and what **Enter** will do? Try this once with the sound off.

## 2. Two ways to arrive

A station route can stop for an orbit review before docking. A catalog orbit ends the route in continuous flight around the selected body. This distinction determines what the pilot can do next.

![The Mars station plan ends at an orbit review when the pilot selects that option.](m17-mars.png)

### Fly to Deimos from Zenith

Press **F4 → F3**, type `Deimos` and press **F4**. Leave the low circular orbit selected. Press **Enter** for the preview and **Enter** again to fly. At arrival, check the altitude of **1.24 km**. You can now plan another flight. Deimos needs no docking port.

The catalog has **14,364 selectable bodies**. Expand a branch with **→**, collapse it with **←** and cycle categories with **Ctrl+PgUp / Ctrl+PgDn**. **Ctrl+Home** clears the search and filter. Press **Insert** to pin a destination. **F4** selects a temporary target and **Shift+F4** selects an independent orbit. In an orbit plan, open **Flight parameters**, then use **Tab** to select orbit type and **← / →** to change it. Depending on the body, you can choose a low, high, polar or retrograde orbit. Check the preview for the transfer time and drive limits.

### Change orbit at Mars

1. From Deimos, press **F4 → F3**, type `Mars`, select Mars and press **Insert**. Check the endpoint, **Mars Orbital Station**. Press **O** for **Orbit review**. Keep the 120 km offset above the station orbit. **T** changes the transfer duration. Preview and approve with **Enter** twice.
2. At the first review, the ship is 520 km above Mars. Press **PgUp** once and **Enter**. At the second review, check for 545 km.
3. Choose **Enter** to continue to the station or **L** to land. The Moon offers the same choice. You can also land from either station. An independent catalog orbit requires a new plan before descent.

**Try both branches.** At the first review use **F10 → Save game**. After landing, reload that slot, change the orbit again and continue to the station. Compare the ship, clock, plan and log after the reload.

**Review question.** Does the [destination panel](f4-review.md) make it clear which action the ship performs now and which action you initiate after arrival?

## 3. What to do after arrival

### Go outside and return

| Situation | What works today | What to watch |
| --- | --- | --- |
| Docked at a station | Press **G** to leave in the powered suit. Follow the assist to the nozzle. Use **G** to inspect it and **G** at the hatch to board. **P** toggles assistance. | Can you locate the hatch again? Compare the pilot, hatch, ship and docking ring. |
| Moon or Mars | **L** starts a guided descent from the station or orbit review. After touchdown, **G** starts a walk. Use **G** at the sample and again at the ship. **L** launches and returns to the station. | Note the altitude, camera and time scale when the view changes abruptly. |
| Back in the cabin | **1–5** select the cockpit, docking, station or orbital view, chase view and Moon view. **I** opens Information. | Can you identify the current location and the next possible action without opening Help? |

Compare [touchdown on Mars](review-mars.png) with [the suit at the Mars station](review-suit.png) from the same flight.

### Follow an observation

Open **I** and select a visible target. Press **Enter** to aim and **Enter** again to record. Press **Esc** to see the log. If a body blocks the target, return to flight and advance time. Some objects have enough data for a simulated visit but lack a supported telescope direction.

Bulletins arrive as simulation time advances. S-17 develops from a candidate signal into a planet report. A separate report in the Kuiper belt asks for two observations from different positions. A successful fit opens a survey destination. The investigation can lead to a flight to another system and back. The log survives the crossing.

**Check the source.** Search for Eris. NASA supplies the diameter. The in-game Copernicus Space Objects Catalogue (CSOC) supplies the estimated mass. Other entries can also use estimated sizes or trajectories.

### Stop and resume

**F10** works during pause. It opens settings and 30 named manual save slots. The automatic checkpoint is separate. Loading through **F10** pauses the flight. Loading from the main menu runs the clock at ×1. Check the playthrough, location and play time on the save label.

**Review question.** After a measurement or sample, what would make you choose your next destination?

## 4. Decisions for the next build

Twenty of the 21 [playtest fixes](06-roadmap.md#playtest-fixes) are implemented. The following questions are open. Start with arrival options. Agree on the scale of the pilot and ship before finalizing either the airlock or landing cameras.

### Decide what to change

| Area | Decision for the review | How to check the result |
| --- | --- | --- |
| Navigation and autopilot | Can the pilot identify the next decision and the port assignment before approval? | Ask a pilot to plan a Mars landing via two orbits without giving the key sequence. |
| M17 · Scale and design | What size should the ship, hatch, docking ring and station have relative to the pilot? | Compare all five at one scale. Check suit clearance, adjacent berths and port numbers from the cockpit. |
| M15 · Landing | Where should guidance hand over to the pilot, if at all? What should remain visible during descent? | Follow the horizon, terrain, altitude and camera from orbit to ground on the Moon and Mars at two time scales. |
| M16 · Spacewalk | Which airlock steps should the player perform? How should the pilot recover after drifting away? | Leave a moving ship, reach the nozzle and find the hatch again with assistance on and off. |
| FIX-011 · Reports | Which source, date, finding and confidence should each report show? | Read the S-17 sequence in both languages and identify what changed and what observation to make next. |

### Engineering work still open

- **Flight planning.** Edit individual burns, turns and coasting periods. Support arbitrary stops. Compare each approved maneuver with its execution after a reload. The current planner offers fixed phases, review points and a special Earth return trip.
- **Safety and accuracy.** Test occupied ports and recovery from rejection. Verify clearance between trajectory samples, orbital changes, satellite positions, atmospheric entry and heating. The current high-thrust flight model uses a 730-day data window.
- **Exploration and presentation.** Add bulletin filters and follow controls. Check the passage with moving traffic and other hull shapes. Verify sound on speakers, rendering on a physical GPU and the standalone build.

**One issue to reproduce.** After insertion at Deimos, the HUD reads “Manual” and “In orbit”. The ship follows the orbit automatically and **P** has no effect. Would “Maintaining orbit” explain this state better alongside the existing **F4** button?

**Record each finding** with the flight step, expected result, observed result and priority. The [roadmap](06-roadmap.md#acceptance-work) and [test record](../STATUS.md) give the technical details.

## Field science playtest

**Proposed on 26 December 2026 for a future build.** The review of `c73027c` ends above. Use the [Atlas to Mars experiment](10-field-science.md#one-flight-to-mars) when the corresponding stages are available.

| At this point | Ask the pilot |
| --- | --- |
| Before departure | Can you plan two Mars orbit reviews without a list of keys? Which berth are you leaving? What could change between 520 and 545 km? |
| After the request | What has Atlas confirmed? Which times are predictions? Can you still cancel the exposure? |
| During the coast | Why is one image missing? Can you keep flying or advance to its expected arrival without missing a safety stop? |
| After comparison | Which point matches the catalog? Does the assisted comparison give the same evidence? Which observation would change your conclusion? |
| At a review | Would you repeat now, wait for a better angle or continue to Mars? What did you approve? |
| On a later visit | Can you find the actual instrument, recognize its readings and explain a gap in its archive after reloading? |
| After a report | Who observed the event, who confirmed it and when did you learn about it? Could you decline to share and still explore? |

Try a second flight without research. Check that the pilot can complete the original itinerary and explain the guidance state with sound off.
