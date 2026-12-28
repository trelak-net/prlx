# prlx (Parallax)

**A spaceflight simulator about learning to fly, reading the sky, and finding something that should not be there.**

The [story begins in 2070](docs/01-vision.md#the-pilot-as-a-scientist). Robots and automated systems handle most routine work. You decide what to explore.

Approach a moving port at 20 centimetres per second while travelling around Earth at nearly 7.7 kilometres per second. Turn the ship around without changing its course. Learn the sky well enough to notice when a familiar star is in the wrong place.

## Fly between Earth stations

Start **prlx** from the desktop or run `tools/play.sh` after [setup](#run-on-fedora). The first menu opens in Polish. For English, select **Ustawienia** and then **Język**. Press **Esc** to return. You can click the controls or use the arrow keys and **Enter**.

Choose **New game**. Click a ship name or use **1–4** or the arrow keys to inspect Kepler, Polaris, Manta and Gemini. The hangar types the name, dimensions, mass and port position below the model.

Use **Q / E** or click the chevrons to select ESA (default), NASA, POLSA, Asterion, Tethys or Independent. The [paint and markings](tasks/M17.md#finishes-and-lights) change immediately. Switch ships to compare the same finish on different hulls. **Esc** discards your selection.

Click **Start flight**, press **Enter** or double-click the ship name to board. The cockpit opens with the clock running at ×1. Press **F1** for help. The lower left corner shows your berth, **Atlas A / D01**. The numbers on the station identify the ports. Navigation initially selects **Zenith B**, about 10 km away. The first automatic preview assigns **D01**.

![Kepler in the hangar with the Helios paint and EU flag](docs/m17-hangar.png)

![Camera 3 shows Atlas A in Earth's shadow with Kepler docked at D01](docs/m17-atlas.png)

1. Press **F4** or click the Navigation icon. **Destinations** opens with **Zenith B** selected. Use **↑ / ↓** or click a row to change the place. The ship stays at Atlas D01. Leave port selection on automatic or open **Flight parameters → Port** to select a specific berth. Atlas D01–D06 and D07–D12 face opposite directions. Each station also has two extended ports, X01 and X02.
2. To stop 20 m from the port, press **H**. Press **B** to preview the route. Read the elapsed time for each phase and the total Δv. **Esc** returns to the draft.
3. Press **Enter** to approve the ready plan. If the clock is paused, press **Space** to fly. The autopilot undocks, clears the station, makes the transfer and matches the motion of the destination. Kepler takes about 13 min 16 s of simulation time for the direct trip. With [automatic time](#time-acceleration), the clock runs at ×10 after the six-second release. Press **X** for ×100. The clock returns to ×1 for the last metre.
4. If you selected the hold, press **2** to check alignment. The autopilot keeps the ship with the moving port. Press **Enter** to start final approach at an open port.
5. After docking, the game saves a checkpoint and keeps the clock running. The target disappears from the HUD. Press **F4**, select **Atlas A** and set **Port** to **D08**. Repeat the flight. At D08 you can select the same station and **D12** to change berths.

![Docking camera 20 metres from Zenith D01](docs/m17-zenith.png)

Only the docking camera (**2**) shows the alignment reticle. Press **1** to return to the cockpit and **U** to undock. After release, switch between **1** and **2** to check the view over the bow and the docking axis.

**Camera 4** shows the ship during flight and the coupling during capture. **Camera 2** looks along the adapter axis. On Polaris this axis points up through the roof. The other ships dock nose first. At a gap of 120 mm the station checks the approach, closes six latches and pulls the ship into its seat. The hatches open after seating. Release reverses these steps. Use **Space** to pause or **F10** to save during either sequence.

![Zenith D01 during capture with the latches partly closed](docs/m17-latches.png)

[Ship dimensions, station classes and docking limits](tasks/M17.md#flight-hardware) apply to new games. Loading an earlier save keeps its original ship and port layout. Choose **New game** to use the new hardware.

For a scheduled return to the departure port, press **Y** in Navigation before you approve an Earth trip. The ship docks, waits ten minutes of simulation time and checks the route again. The countdown shows the remaining time. Press **Y** during the flight or stop to cancel the return. Port commands and cancellation of an existing return take effect immediately. To try a closure, open Navigation, select a target and press **C**. Use **C** again to reopen the port.

## Fly a route and collect measurements

| Goal | Default controls |
| --- | --- |
| Choose the [exterior](tasks/M17.md#finishes-and-lights) | In the hangar use **C** for paint, **M** for insignia and **O** for the Atlas operator. Board to keep the selection. |
| [Dock from free flight](tasks/M26.md) | Within 2 km of a station, press **Ctrl+D**. Select a port and press **Enter**. Use **2** to approach by hand or **P** to request guidance. **Ctrl+R** releases permission. |
| [Plan station stops](tasks/M10.md) | At a station open **F4 → M**. Use **Insert** for a stop, **A** for a maneuver, **Tab** to change field, arrows to edit and **B** to calculate. Approve with **Enter**. **H** shows the trace. |
| Read [bulletins](docs/09-onboard-information.md) | Open **I → N**. Use **F** to filter, **W** to follow a story, **S** to bookmark, **R** to change read status and **Enter** to read. |
| [Observe and compare](tasks/M18.md) | In the telescope use **W A S D** to point, **Home** to center, **Tab** to pick a target, **T** to track and **Q / E** for gain. **R** opens Measurements. Press **1** to schedule, **2** for the archive or **3** to compare. |
| [Work outside](tasks/M16.md) | Press **G** and wait for the airlock. **Ctrl+J** selects equipment. Use **G** at each task point, **Ctrl+K** for service, **Ctrl+U** for recovery and **Ctrl+G** to return. |
| [Deploy and revisit a probe](tasks/M21.md) | Press **F4 → Ctrl+L**. Search by body or L number. Press **Enter** to preview and again to fly. After deployment, select the probe ID for a rendezvous. **Insert** transmits a trim command. |

The itinerary supports 24 station stops. The editor accepts up to 16 local maneuvers per Earth station leg. Use the regular planner for a surface or catalog destination. To reproduce the three-leg example, run `dotnet run --project tools/Prlx.Replay -- --itinerary reference/m1.json examples/itinerary.json artifacts/station.json`.

## Keep a list of destinations

Press **F3** to search the full catalog. Type `Mars` to replace the prompt with your query and a blinking caret. **Insert** selects **Save for later** and opens the destination in F4. The pin stays in this save. Only an approved preview changes the route. Use **F4** on a result for one trip or **Shift+F4** to plan an orbit. From Destinations, **Insert** adds or removes a pin. Each save keeps its own pins and recent visits. A visit counts when you dock, enter the selected orbit or land.

The globe in **F4** uses [surface maps](#planet-maps-and-regional-terrain) where available. Other objects use generated surface detail. Use the catalog for orbital data.

![Destinations with Mars selected and the route to its landing site](docs/f4/mars.png)

Use **Tab / Shift+Tab** to move between fields. **Enter** on a field edits it. **B** opens the timeline. A fresh **Enter** on the ready preview approves departure. If a port closes, check the new preview. A manual selection stays on that port until you change it. In flight, **F4** shows the current phase and destination. See the [F4 checks and screenshots](docs/f4-review.md) and [keyboard map](docs/keyboard-map.md#navigation).

## Change or cancel a flight

Press **U** from the cabin at a station to undock manually. This also works on pause. Wait for the hatches and latches to finish their six-second sequence. The ship enters free flight. Press **F4** to select a destination.

| Action | Steps |
| --- | --- |
| Replace the approved route | In **F4**, select a different place or press **F3**, type `Deimos` and press **F4**. Press **B** for the preview. Check the new orbit and press **Enter** to approve. |
| Keep the current flight | Press **Esc** to leave the preview. Return to **Current route** to inspect the remaining maneuvers. |
| Stop guidance and keep moving | From flight, press **F4 → Tab → Enter** or click **Cancel route**. The ship keeps its velocity and spin. The clock resumes at ×1. Manual time keeps your selected speed. |

The planner uses the current ship state. Near a port, the first maneuver can increase separation to 350 m. Farther away, the transfer can start directly. The planner checks drive limits, clearance and arrival conditions. A rejected preview leaves the current flight intact.

Cancellation releases the destination berth and removes a scheduled return. Use **Y** to cancel only the return. During coupling, surface maneuvers, EVA, cargo handling or passage, finish the operation before changing the route.

## Take control during a flight

Press **P** to take over during departure, transfer, orbit review, correction, rendezvous, approach or descent. The ship keeps its position, velocity, attitude and spin. The approved destination stays in F4. With automatic time the clock returns to ×1. If you selected manual time, use **Z** to slow down before taking control.

Use **W / S** for forward and reverse thrust, **A / D** for lateral thrust and **R / F** for up and down. The arrow keys control pitch and yaw. **Q / E** control roll. Hold **Shift** for fine control. The axes follow the ship even when you change cameras. Release the controls to coast under gravity. On Mars the atmosphere also slows the ship.

Press **P** again to resume. Guidance checks a new burn from the current state. If the ship has missed a waypoint, guidance can compute a new transfer. If the constraints prevent recovery, you keep control. Use **F4** for a different destination when route changes are available. At a requested 20 m hold use **Enter** to continue docking.

## Plan a flight to Mars

1. Press **F4 → F3**, type `Mars` and select Mars. Press **Insert** to add it to **For later**. The first visit defaults to **Land on the surface**. Check **Where the ship will fly**. The destination is the landing site. For a station trip, press **Tab → Right** to select **Dock**.
2. Press **O** for an orbit review. The default corrected orbit is 520 km above Mars. Use **PgUp** or **PgDn** to change the altitude and **T** to adjust the transfer duration. Press **B** to preview and **Enter** to approve. Press **Space** if paused.
3. At the review, check the altitude. Press **PgUp** once and **Enter** to move from 520 to 545 km above Mars. The ship stays in the new orbit while you review it. Press **Enter** to start the deorbit maneuver. **Esc** cancels a pending altitude change. With review off, the ship continues from orbit to the surface automatically.
4. On the surface press **G** to walk. Wait for the suit to reach the marker. Press **G** to take a sample, then **G** at the ship to board. Press **L** to lift off and dock in orbit.
5. Press **F4 → F3**, type `Phobos`, select Phobos and press **F4**. Preview and approve the trip. At the survey station press **I**, select **Phobos**, press **Enter** to aim and **Enter** to record. Return to Navigation to plan the next flight.

![Mars landing plan with orbit insertion, correction, braking and touchdown](docs/f4/surface-plan.png)

After docking at Mars D01, press **3** and increase time with **X**. At ×1000 a quarter orbit takes about 1.8 seconds. The horizon stays level as the stars move. Each orbital station keeps the same side toward its host. The port and the docked ship turn together. At release the ship retains that rotation and moves away from the port at 0.4 m/s.

Use the same procedure to land on the Moon. At either orbital station **L** starts descent. For an Earth trip **O** adds a 420 km parking orbit. Review and change the orbit before you approach the destination station. During a transfer, open **F4** to [change or cancel the route](#change-or-cancel-a-flight). The clock stops while the panel is open.

## Follow a landing on the Moon or Mars

Press **L** at an orbit review or while docked at the local orbital station. Landing and lift-off keep the selected camera. Press **4** to follow the ship from deorbit through touchdown with a fixed 50° field of view. **3** stays with the local orbital station. Use **1** for the cockpit, **2** for the docking axis and **Alt+4** for a hull camera.

For a manual descent from orbit, select **Land on the surface**, enable review with **O** and approve the plan. At review press **P**. You can also take over during braking or final descent. Use **R** to slow your descent when the ship is upright. Press **P** to request recovery.

The HUD shows altitude, surface speeds and gear clearance. Automatic guidance shows time to contact. Manual flight shows tilt, spin and signed drift. Positive drift means forward or right. Use the opposite thruster to slow down. Below 25 m the readings turn red if the motion exceeds a contact limit.

| Contact condition | Maximum |
| --- | ---: |
| Vertical speed | 1.5 m/s |
| Horizontal speed | 0.65 m/s |
| Tilt from local vertical | 5° |
| Spin relative to the ground | 2°/s |

The first gear contact determines the outcome. A safe landing keeps the ship at the actual contact point. Save and reload, walk to collect a sample and return to the ship. Press **L** to lift off. To repeat the automated checks, run `dotnet test Prlx.slnx --filter FullyQualifiedName~SurfaceTests` and the [rendered landing benchmark](tasks/M15.md#landing-benchmark).

With [automatic time](#time-acceleration), the descent starts at ×10 after any release. The maximum is ×100 early in the flight, ×10 for the last four minutes and ×1 for the last 15 seconds. The game saves at touchdown and the clock keeps running.

To review the transition, run `tools/play.sh` and repeat the flight at ×1 and with **X**. Follow the large crater ahead of the site in camera **4**. Watch the rocks, horizon, gear and shadow as you cross 500 m and level off at 400 m. Save and reload during braking. At touchdown listen for the drive to stop while ventilation continues. The landscape is generated around the local walking area.

Run `dotnet test Prlx.slnx --filter FullyQualifiedName~SurfaceTests` for motion, camera and reload checks. See the [M15 review](tasks/M15.md) for the pilot's report, integration decisions and rendered terrain check.

## Look up a destination

Press **F3** in flight, Navigation or Information. Expand the Sun with **→** or click **+**. Use **←** to collapse a branch or move to the parent. Select a row with **↑ / ↓** or **PgUp / PgDn**. Select a category with **Ctrl+PgUp / Ctrl+PgDn**. You can also press **Tab** and use **← / →**. Type a name, designation or parent body to search. **→** reveals a result in the tree. **Home / End** select the first or last visible row. **Ctrl+Home** clears both filters and returns to the Sun.

Select **Earth** to see its orbit around the Sun. Expand **Earth** and select **Moon** to see the Moon's orbit around Earth. The diagram highlights the selected orbit in turquoise. Distances are schematic.

![Catalog with Earth selected and its orbit highlighted around the Sun](docs/flight-catalog.png)

For a first observation, press **I**, choose a visible target and press **Enter** to aim automatically. Press **Enter** again to record. Press **Esc** to read the log. From a catalog observation, return to flight and press **I** to see the log. If another body blocks the target, return to flight, resume with **Space** if paused and press **X** to advance time. See [catalog sources and accuracy](THIRD_PARTY.md#solar-system-directory).

The [telescope](docs/keyboard-map.md#information-catalog-and-telescope) takes a snapshot of the observable targets from either list. Use **↑ / ↓** to change the target. **Esc** restores the original article or catalog result. **F4** sends the current telescope target to Navigation.

### Zoom the telescope

At the start of a new flight press **I**, select **Mars** and press **Enter**. Scroll up to zoom in and down to zoom out. The angle beside the clock shows the vertical field of view. A smaller angle shows a larger disc. The telescope starts at **12°** and covers **0.01° to 95°**.

Changing the target or returning from **F1** or **F10** keeps the field of view. Close the telescope with **Esc** and open it again to return to **12°**. Zoom leaves the observation time and the hull cameras unchanged.

![Mars in the onboard telescope at a vertical field of 0.01 degrees](docs/telescope-mars.png)

Run `tools/check.sh --game` to check the wheel controls. The [rendered control check](docs/keyboard-map.md#menus-slots-and-profiles) also measures the edge of Mars. See the [PR #3 review](tasks/M4.md#onboard-telescope-review) for the calculation and the before and after images.

### Fly to Deimos

1. While docked or in a completed orbit, press **F4 → F3**, type `Deimos` and press **F4**. The planner shows the altitude, speed and period of the proposed orbit.
2. Press **Tab → Enter** to expand **Flight parameters**. Press **Tab** again and use **← / →** to change the orbit type. **PgUp / PgDn** adjust the altitude. **T** changes the requested flight time. Press **B**, wait for the timeline and press **Enter**. Resume with **Space** if paused.
3. On arrival, the simulation enters a continuous orbit and writes a checkpoint. Camera **3** follows the ship. Use **F4** for a station or **F4 → F3** for another orbit.

To check the telescope from a low orbit, press **F3**, select Earth and press **Enter**. When Deimos blocks the center of the field, the telescope names it and prevents recording. Return to flight and advance until Earth clears the limb. Repeat the observation and press **Enter** to record it. Run `dotnet test Prlx.slnx --filter FullyQualifiedName~DeimosBlocks` for the two positions.

In the catalog, **F4** uses the last compatible purpose for the selected place. **Shift+F4** requests an orbit. For a body with several actions, press **Tab** in Destinations to select **Purpose of visit**, then **← / →** to change it. The **Copernicus Space Objects Catalogue (CSOC)** supplies estimates where data are missing. Check the source line for the affected fields. For example, search for `Eris` to see the [NASA diameter](THIRD_PARTY.md#solar-system-directory) and the CSOC mass estimate. Flight eligibility still depends on time coverage, clearance and drive limits.

Press **F6** or choose **Encyclopedia** in Information or the catalog. Use the wheel, arrows, Home/End or PgUp/PgDn to browse 137 entries. Enter focuses related links. Choose one with the arrows and press Enter again, or click a link. Esc returns focus to the list or closes the reader. Mars, Deimos, Ceres, Pluto and the Sun link to their F3 records. The English edition uses shorter articles with the same links. Run `python3 encyclopedia/check.py` to validate the source data.

Open **I** to see news and recent observations. Reports follow simulation time. Select S-17 and use **← / →** to read earlier reports. Use **PgUp / PgDn** to browse the log. For a first observation, advance the clock with **Space** and **X**. Choose a report, press **Enter** to aim and **Enter** again to log the observation. If a body blocks the line of sight, close the panel and let the ship move. A second observation can require a different position. The report gives the minimum interval and distance. Use **F4** to plan a visit when a route is available.

## Flight controls

See the [keyboard and menu map](docs/keyboard-map.md) for all screens, shortcuts, menu choices and return paths in the main game.

Use the [seven icons on the left](docs/flight-hud.md) with the mouse or press **Tab** to focus the first icon. Use **↑ / ↓** to move and **Enter** to select. **Esc** closes the list. Press **Esc** again to return to flight control. HUD focus stops all manual control inputs. The clock follows your pause setting. Press a flight key again to apply thrust or torque.

Open **Operations** at the 20 m hold to check alignment. During a spacewalk or surface walk, the flag shows the current task. Select it for details. The distance appears at the lower left. **G** appears when you can interact with the target.

| Control | Action in the main game |
| --- | --- |
| F4 / B | Open Destinations or the current route / preview the draft |
| Insert | Pin the catalog result or toggle the selected place in Destinations |
| Tab / Shift+Tab | Next or previous HUD icon, planner field or catalog focus |
| Enter / Esc | Confirm the selected action / go back |
| H / C | Request a hold at 20 m / close or reopen the selected port |
| O / T / PgUp / PgDn | Request an orbit review / set duration / raise or lower the orbit |
| Y | Request or cancel a return after a ten-minute stop on an Earth trip |
| I / F3 | Open Information / open the catalog |
| F6 in Information or the catalog | Open the encyclopedia |
| V | Show speed relative to the selected port |
| G | Inspect a site, leave the ship, do the task or board |
| L | Land or lift off on the Moon or Mars |
| 1 / 2 / 3 / 4 / 5 | Pilot's eye / docking axis / station or orbit / chase or capture / Moon |
| Alt+4 | Cycle port, starboard and stern cameras. Drag with the right mouse button to aim, scroll to zoom and middle-click to reset |
| Alt+5 | Point the telescope at the approved orbital target. For a station, confirm the host body with Enter |
| Alt+3 | Request an Earth image from Atlas A and monitor its delivery |
| Space / Z / X | Pause or resume / decrease or increase the time scale |
| P | Take control or resume local guidance. Toggle suit assistance outside the ship |
| B / Shift+B | Stop drift and rotation once / toggle continuous flight assist |
| Enter | Continue from the 20 m hold or orbit review. Apply a pending correction |
| J / K | Start, stop or resume forward transport / reverse |
| U | Undock manually from the occupied berth |
| W S / A D / R F | Forward and back / left and right / up and down |
| Arrows / Q E / Shift | Pitch and yaw / roll / hold for fine control |
| F1 / F10 | Help / flight menu with Resume, Save game, Load game, Settings and End game |

At Atlas A / D01, press **1** to look forward over the bow. The cabin frame, port code and latch percentage identify the occupied berth. Press **2** to look along the docking axis. On Polaris, the port is overhead. Press **1** again to return to the cockpit. **4** shows your ship at the berth. **3** shows the connected or nearest station during local flight. After release you can still see Atlas while the HUD identifies Zenith as the flight destination.

![Kepler at Atlas D01 with the bow below the docking ring](docs/cockpit.png)

Press **Space** to pause or resume the clock. **Paused** appears in the center of the view. At the berth, **G** starts a spacewalk. The **Operations** list also gives access to the airlock and the manual flight controls when available.

Press **U** and wait for release. Let the ship drift clear. Read **Reference frame** in the bottom row. It identifies the station used to measure motion. Press **B** to stop relative to Atlas. Press **Shift+B**, turn with an arrow key and release it. Watch the angular speed drop as the thrusters counter the turn. Press **Shift+B** again to return to inertial control.

To try braking in both directions, drift clear of the station after **U**. While moving backward, hold **W**. At zero speed, press **W** again or hold it for two more seconds to move forward. Use **S** the same way to brake and back up. The [manual flight model](docs/02-flight-model.md#manual-flight-assistance) also applies in a local approach. Run `dotnet test Prlx.slnx --filter FullyQualifiedName~ManualFlightTests` to check the controls in the simulation.

Choose **Alt+4**, aim at the hull, then press **U**. Watch the same view through release. Approving a route and leaving after a timed stop also preserve the selected view. Use **4** to return to chase. Press **Alt+4** again to restore the previous mount and aim.

Press **Alt+3** and run the clock for at least five seconds near Atlas. The first Earth exposure appears after the return signal reaches the ship. Request another to see the last image age while waiting. The receiver and camera aim last for this session. Loading a save resets them.

Run `dotnet test Prlx.slnx --filter FullyQualifiedName~ImageReceiverTests` to check the [signal delay](docs/02-flight-model.md#radio-propagation) near Atlas and in polar orbit around Mars. The tests check when the command reaches the station and when the image reaches the ship.

To look at another body, press **F3**, select Mars and press **Enter**. Press **Esc** twice to return to the same flight view. During a flight, **Alt+5** uses the approved destination even after you inspect another draft in F4. At the 20 m hold near Zenith, **Alt+5** offers Earth. Press **Enter** to view it. The telescope names the body blocking the line of sight.

After orbit insertion or touchdown, check the current body at the lower left. The [HUD](docs/flight-hud.md#what-changes-during-flight) clears the destination. **Alt+5** reports that there is no active destination.

Press **5** for the Moon. When docked, you look from an external camera on the side of the station that faces the Moon. When Earth covers the Moon, a countdown shows when the whole disc will clear the limb. At the start of a new game this takes about ten minutes of simulation time. Press **X** twice to watch at ×100.

### Find the Sun from Atlas

Earth hides the Sun at the start of a new game. Atlas moves into sunlight about 29 minutes later. At D01 the Kepler cockpit faces the docking port. To bring the Sun into view, use this sequence.

1. Press **X** twice for ×100. Wait about 20 seconds, until the **Time** menu shows approximately **T+ 00:33:20**. Close the menu if open.
2. Press **U**. After the six-second release, press **1** and hold **S** for 12 seconds to clear the station.
3. Release **S**. Press **Shift+B** to enable flight assist. Hold **←** for about 5.7 seconds and release it. Allow six seconds for the turn to stop.

![Kepler cockpit facing the Sun after a left turn away from Atlas](docs/solar-glare.png)

In flight cameras **1–5** and the **Alt+4** hull cameras, direct sunlight reduces contrast around the solar disc. A planet, moon or foreground structure can block the glare. The flight instruments stay legible. The telescope has a separate view.

### Time acceleration

Open **F10 → Settings → Time** or use **Settings** on the main menu. Select a mode with **← / →**, **Enter** or a click. The choice applies immediately and stays in `user://display.cfg` across sessions and flight saves. Use **Z** to slow down and **X** to speed up.

| Mode | What happens during flight |
| --- | --- |
| Manual | Keep your selected multiplier through route approval, maneuvers, docking and landing. |
| Automatic (default) | Use the flight plan to accelerate on long legs and slow down for approaches, reviews and final descent. |
| ×1 at events | Return to real time at each maneuver boundary, orbit review, hold, final metre, docking and touchdown. Descent also returns to ×1 at four minutes and 15 seconds to contact. Press **X** when you want to accelerate again. |

The upper right shows the story calendar and elapsed time since the start of the playthrough. Both use the same simulation tick. The calendar starts at 2070-12-28 00:00. The second row counts total hours across days, for example `125h20'10"`. The stopwatch and multiplier appear only above ×1 and turn amber on pause. Save slots show real time spent playing. Loading restores both counters.

To check the clocks, start at Atlas, press **U** and wait for free flight. Press **X** twice to select ×100. In 12.5 seconds of active play the second row advances by **20 min 50 s**. The calendar shows whole minutes. The save slot gains 12.5 seconds of play time.

Flight milestones keep the clock running. During an orbit review the ship follows its parking orbit. The next maneuver uses the position and velocity at your decision time. Press **Space** to pause. Menus suspend flight while open. A suit or surface walk runs at ×1. At high manual multipliers, contact physics can limit the actual rate. The simulation still processes each 120 Hz contact step.

Run `dotnet test Prlx.slnx --filter FullyQualifiedName~ReviewKeepsOrbit` to check a delayed decision after a save. Run `tools/check.sh --game` for the flight clock and menu checks.

### Save and resume

The flight menu stops the clock. **Resume** returns to the previous panel and pause state. Press **F10** even when paused. **Save game** offers 30 slots. Use **↑ / ↓**, **PgUp / PgDn**, **Home / End** and **Enter**. Occupied slots require confirmation. Slot 1 uses the original `user://earth.json`. Each label shows the playthrough, affiliation (if selected), location and elapsed play time at normal clock speed, excluding pauses and menus. A new game, docking, orbit reviews, touchdown and boarding write a separate `user://earth-checkpoint.json` for a valid flight. **Load game** lists the checkpoint and manual slots. **Continue** opens the newest valid save. From the main menu, both commands start the clock at ×1. The cabin uses camera **1**. A saved spacewalk or surface walk uses the external view. Loading through **F10** pauses the flight at ×1.

The checkpoint and each slot keep the affiliation you selected in the hangar. Open the **Time** panel in flight to check it. Older saves keep the original paint and markings, including the EU flag on Gemini.

Select **F10 → End game** and confirm to return to the main menu. If you have unsaved progress, **Save and return to menu** lets you select a slot. **Return without saving** keeps the last checkpoint and all manual saves unchanged. **Cancel** takes you back to the flight menu. To close the application, select **Quit prlx** in the main menu or use the window close button and confirm.

Click an unselected settings row once to focus it, then click the value to cycle it or the numeric chevrons to adjust it. Click a context heading or use Enter to expand its bindings. The same action in several groups shares a single binding. Direct ship-selection keys still work in the hangar.

Use **Settings → Keyboard controls** to change, add, remove or reset a binding. The session, HUD and help use the same [control profile](src/Prlx.Game/Controls/input.v1.json). **F10** backs out one level in the flight menu. Language, keyboard, display and sound settings persist across loads. Select **Settings → Beacons → Steady** to keep signal lights steady. Time acceleration also stops the pulses. The light color and strip length still show the port status. In **Settings** use **← / →** to adjust master, ventilation, engine and alert levels. The fan continues during a pause. The different drive, braking, maneuvering, suit and landing sounds follow their commands. The instruments show flight events and unsafe approach readings when sound is off.

The shared flight uses a fictional high-thrust engine. Flight times and Δv differ from the separate reference exercises. The current build uses 730 days of orbital data starting on 2027-01-01 TDB. See [current limits and test results](STATUS.md).

## Run on Fedora

Use the [.NET 10 SDK](https://learn.microsoft.com/en-us/dotnet/core/install/linux-fedora), Python 3.10 or later and the [Godot 4.8 .NET editor for Linux x86-64](https://github.com/godotengine/godot-builds/releases/tag/4.8-stable). The first build restores packages from NuGet. Start in the repository root.

If you already have the editor, set `GODOT` to its absolute executable path. The launcher also checks the local installation below and then `godot` on PATH. To install the editor in this checkout, run

```bash
mkdir -p local-data
curl -fL https://github.com/godotengine/godot-builds/releases/download/4.8-stable/Godot_v4.8-stable_mono_linux_x86_64.zip -o local-data/godot.zip
echo "f470bda737ca82c46049b8a94886f56242652b3d65e3dae40606a34a53d60324  local-data/godot.zip" | sha256sum --check &&
  unzip -q local-data/godot.zip -d local-data
```

Build and launch the game with

```bash
tools/play.sh
```

The launcher builds `src/Prlx.Game/Prlx.Game.csproj`, imports the resources and starts the main scene with OpenGL. The standalone exercises use Forward+ when you specify their scene paths. Run the [flight benchmark](tasks/M17.md#flight-benchmark) to check the frame rate. The build embeds the initial conditions and limits from [m1.json](reference/m1.json). The replay commands stay in the test fixture.

## First approach

Run `tools/play.sh res://Main.tscn` to open the docking exercise. The controls from this point through the Atlas section apply to the standalone exercises. They use separate saves. On the exercise Ready screen, **F3** opens Atlas, **F4** opens free flight, **F6** opens the lunar transfer and **F7** opens [expeditions](#expeditions). **F2** changes the exercise language.

Fly the last 20 m to a station in a 400 km Earth orbit. The ship and the station move at about 7.67 km/s. The docking ports close at 0.20 m/s. The initial lateral offset is 0.50 m.

![The English flight display shows the autopilot firing the right thrusters to align the ship with the docking ring](docs/first-approach.png)

## Watch the autopilot dock

Select **4** for the chase camera and press **P**. The autopilot starts the exercise, corrects the lateral offset and brings the ports together at about 0.20 m/s. The initial approach takes about 100 seconds. Watch the right thrusters move the ship to the left, then the opposite thrusters stop the drift.

The six bars above the controls show the last force and torque commands in ship axes. Each bar extends toward the key for that command. Use **4** to see the main engines and maneuvering jets. Use **3** to see the braking jets from the station. The plume length changes with the command.

Press **P** again or use a flight control to take over. The ship keeps its current velocity and spin. Press **P** during manual flight to let the autopilot recover the approach. It uses the same force and torque limits as the pilot. If you engage it too late to brake, the station can still reject the approach.

Docking, rejection and reset switch off the autopilot. To repeat from the station, press **U**, then **P**. The ship clears the 1 m rearming distance before it returns.

## Dock by hand in about 100 seconds

1. Press **Enter**. Let the ship coast. Keep the amber chevron above the illuminated ring. The left instrument shows the gap and closing speed. The dot on the right shows the ship port relative to the target. Its line shows the direction of drift.
2. At **0.60 m** on the gap display, hold **A for 1 s**, then **D for 1 s**. Use the flight timer. The second pulse stops the sideways motion. A late correction leaves less time for residual drift to move you off target.
3. Keep the dot inside the inner circle. Aim for less than **0.05 m/s** of drift. Use **Shift** and short opposite pulses to trim the speed. The ports latch automatically at contact.
4. Press **U** to depart at 0.40 m/s. Wait until the gap exceeds 1 m before you approach again. Use **Backspace** for a fresh run.

The [capture limits](reference/m1.json) apply to the ports at the plane crossing. The closing speed must be positive and at most 0.25 m/s. The maximum lateral error is 0.25 m. A rejected approach stops at contact and shows each failed measurement and its limit.

| Keys | Action |
| --- | --- |
| W / S | Forward / reverse |
| A / D | Left / right |
| F / R | Down / up |
| Up / Down, Left / Right | Pitch, yaw |
| Q / E | Roll left / right |
| Hold Shift | Use 10% force and torque |
| 1 / 2 / 3 / 4 | Cockpit / ship port / station / chase |
| Enter / U | Start manual flight / undock |
| P | Start automatic docking or switch between autopilot and manual flight |
| Space / Backspace | Pause or resume / reset |
| F1 | Open or close help. Flight stops while help is open. |
| F2 | Switch between Polish and English, including during flight, pause and help. |

The controls always use ship axes. Releasing a key removes the applied force or torque. The ship keeps its momentum.

## Free flight and navigation

Press **F4** on the Ready screen or run `tools/play.sh res://Navigation.tscn`. The ship starts paused, about 1.3 km from the station. The left panel shows the direction of the nose and the direction of travel in separate columns. Press **V** to switch between the station and Earth.

### Try the first maneuver

1. Press **B**. Compare the current path in cyan with the proposed path in amber. The default burn starts in 60 s and lasts 2 s. It reduces the closest distance to the station from 500 m to about 188 m.
2. Drag the time cursor, or press **←** and **→**. Use **Tab** to change the projection. Check the distance and relative speed at the cursor and at closest approach.
3. Press **Enter** to schedule the burn when both paths appear. Press **F5** to save. Press **X** twice and **Space** to fly at ×100. The clock returns to ×1 five seconds before the burn. Watch the main engines in camera **4**.
4. Press **F9** to load the saved flight. It opens paused at ×1. Use **Delete** to cancel the next burn or press **Space** to fly it again.

![The English maneuver planner compares the current orbit with a two-second forward burn](docs/navigation.png)

| Key | Free flight |
| --- | --- |
| Space | Pause or resume |
| Z / X | Reduce or increase the time scale between ×1, ×10 and ×100 |
| C | Switch between manual control and spin braking on released axes |
| V | Switch the readouts between the station and Earth |
| B | Pause and plan a maneuver |
| F5 / F9 | Save or load the free flight |
| 1 to 4 | Use the four flight cameras |
| F1 / F2 | Show help or change language |
| Backspace / F4 | Reset free flight or return to docking |

Use the same thrust and rotation controls as in docking. In the planner, **J / L** change the start time, **K / I** change the duration, and **W S A D F R** select a thrust direction. **Esc** discards the preview. See [flight planning](docs/navigation.md) for precise adjustments, the time limits and the save format.

## Fly from Earth to the Moon

Press **F6** on the Ready screen or start the mission directly.

```bash
tools/play.sh res://Transfer.tscn
```

1. Press **U** to undock. Use **←** and **→** to select a flight of about 70, 72 or 74 hours. Compare the predicted altitude and braking Δv. Press **Enter** to start the maneuver.
2. Select **4** to watch the engines. During coast, press **H** to turn the ship towards Earth. Select **1** to watch Earth recede or **5** for the telescope. Press **H** again to turn towards the Moon.
3. At the correction decision, press **F5** to save. Press **Enter** to correct the course. To see the effect of a missed correction, press **K** instead. **F9** loads the last M3 save.
4. At the next stop, press **Enter** to turn and brake. The ship enters lunar orbit and aligns with the port. Flight pauses about 15 m from the port.
5. Press **Space** and hold **Shift + W** until the closing speed reaches **0.17 m/s**. Release both keys and coast. Use **S** to brake. For automatic docking, press **P** at the approach pause.

![The English transfer planner shows the ship path, the lunar orbit, the correction and the predicted approach](docs/transfer.png)

Use **Z / X** to change the coast rate up to ×10 000. Guided maneuvers run at up to ×10. Docking runs at ×1. **F1** shows the controls. **F6** returns to the Ready screen. The [flight guide](docs/transfer.md) describes the training maneuvers, the offline ephemeris and the independent checks.

## Expeditions

Press **F7** on the Ready screen or run the following command.

```bash
tools/play.sh res://Expedition.tscn
```

Select a number. The first three flights start independently. The fourth takes you from the survey through the investigation in one flight.

| Key | Flight | First steps |
| --- | --- | --- |
| 1 | Observatory | Pick **1** for Orion, **2** for Cassiopeia, **3** for Sirius or **4** for an eclipse. Press **C** to record. |
| 2 | Spacewalk | Press **U** to go outside, then **P** to reach the nozzle. Inspect it with **Enter**. Press **P** to return and **U** to board. |
| 3 | Lunar landing | Press **Enter** to descend. At 30 m, press **P** for a guided landing. Use **U** to go outside, **W A S D** to walk and **E** to take a sample. Return to the ladder. Press **U**, then **Enter** for ascent. |
| 4 | Phobos survey | Press **Enter** to fly to each observation point. Press **C** at each stop. Open the log with **L** to compare the readings. |

![The English observatory display shows Orion and the three stars of the belt](docs/observatory.png)

Press **F1** for controls, **F2** for language, **Space** to pause, **F5** to save and **F9** to load. **Backspace** restarts the exercise. **Esc** returns to the list and **F7** returns to docking. To resume an investigation after a restart, select **4** and press **F9** before recording new data.

See the [expedition guide](docs/expeditions.md) for flight limits, save files, data sources and a walkthrough. The last part contains spoilers.

## Atlas terrain trial

Prepare the optional lunar data once from the repository root. The importer downloads about 309 MB and keeps the inputs and derived files in `local-data/atlas/`. The docking exercise runs independently.

```bash
python3 tools/prepare_atlas.py
```

Use `python3 tools/prepare_atlas.py --offline` to rebuild from verified inputs. See [Atlas data and checks](docs/atlas.md) for the projection, sampling and source comparison.

Start `tools/play.sh res://Main.tscn` and press **F3** on the Ready screen. You can also launch the trial directly with `tools/play.sh res://Atlas.tscn`. Each of the two camera paths takes 40 seconds. The first descends from orbit and ends with eight seconds of flight at 20 m above the ground.

For a longer view of the terrain, press **6**, then **Space**. The camera crosses the ridge from southwest to northeast. At 20 seconds it passes 20 m above the center of the measured area. Pause and press **L** to compare the shadows at the same position.

| Key | Atlas controls |
| --- | --- |
| Space or Enter | Start, pause, resume or repeat the pass |
| 1 / 2 / 3 / 4 / 5 | Select the descent and stop at 5,000 km / 100 km / 10 km / 1 km / 20 m |
| 6 | Select the ridge pass and pause at the start |
| ← / → | Pause and move back or forward one second on either path |
| L | Switch between high and grazing sunlight |
| Backspace | Return to the orbital view |
| F2 | Switch interface language |
| F3 | Return to docking practice |

Press **2**, then **L** to see the crater rim in low sunlight. Press **5**, then **Space** for the low pass. The terrain uses measured elevations. The small rocks and surface grain are generated.

![Low sunlight inside Atlas crater, 20 m above the ground](docs/atlas-pass.png)

The scene uses elevation data from NASA, GSFC, Arizona State University and JAXA. See the [data credits](THIRD_PARTY.md#optional-lunar-data).

After preparing the data, run `tools/check.sh --atlas` to check all seven scenes and the measured samples. Use the [benchmark command](docs/atlas.md#frame-times) to measure rendering on your GPU.

## Build and verify

Run the simulation, tests, standalone example and external comparison without Godot or a display.

```bash
tools/check.sh
```

Run `tools/check.sh --game` for the headless client, [session controls](docs/keyboard-map.md#menus-slots-and-profiles), typography and standalone exercises. The session check uses a fresh save directory. It blocks slot 30 to check recovery from a write error. The client embeds [Oxanium and JetBrains Mono](THIRD_PARTY.md#interface-fonts). Use `tools/play.sh --resolution 1920x1080 res://TypographyCheck.tscn` to check Polish characters, signs and fixed unit columns. Repeat with `1280x720` and `3840x2160`. In New game, try all five cameras while paused. Check that the clock, attachment and target stay fixed. For a rejection in the standalone docking exercise, run `tools/play.sh res://Main.tscn`, press Enter and coast without a correction.

Run the [M17 flight benchmark](tasks/M17.md#flight-benchmark) to check all 24 ship and affiliation combinations, then fly a POLSA Kepler from Atlas to Zenith.

For a frame-by-frame check of the ship exterior, use the [hull flicker comparison](docs/hull-flicker.md#reproduce-the-comparison). It runs [measure_hull.gd](tools/measure_hull.gd) in camera 4 at 1280 × 720 with isolated saves and compares the game with a temporary copy that enables the depth prepass. The game keeps the prepass off to prevent white flashes on ship and station panels.

Run the individual checks from the repository root.

```bash
dotnet build Prlx.slnx
dotnet test Prlx.slnx --no-build
dotnet test Prlx.slnx --no-build --filter FullyQualifiedName~StationFrameTests
dotnet run --project examples/Coast
dotnet run --project tools/Prlx.Replay -- reference/m1.json artifacts/m1.actual.json
python3 tools/verify.py --trace artifacts/m1.actual.json
```

The independent checker compares the one-hour orbit and three approaches. See [STATUS.md](STATUS.md) for measured results and limitations. Use `dotnet pack src/Prlx.Simulation -o artifacts` to create a library package with the MIT license.

### Check maps and the interface

On Linux with GTK 4, PyGObject and X11 or XWayland, the launcher selects the smallest connected monitor that can fit the requested test window. Set `PRLX_CHECK_DATA` as below. The default window is 1280 × 720. The log shows the actual position and monitor size. Explicit `--screen`, `--position` and `--display-driver` options take priority. Ordinary play uses the desktop placement policy.

Run `python3 encyclopedia/check.py` to validate the two editions and the article links. Run this check on a graphics device. The client writes PNG files in a temporary directory. Repeat at `1920x1080` and `3840x2160` to check scaling. The [landing benchmarks](tasks/M15.md#landing-benchmark) run separately from image capture.

```sh
(
    export XDG_DATA_HOME="$(mktemp -d)"
    export PRLX_CHECK_DATA="$XDG_DATA_HOME"
    echo "$PRLX_CHECK_DATA"
    tools/play.sh --audio-driver Dummy --rendering-method gl_compatibility \
        --resolution 1280x720 res://ControlsCheck.tscn -- \
        --capture-review --capture-planner --capture-manual --capture-descent
)
```

### Planet maps and regional terrain

Open **F4 → Destinations** for the map portrait. Compare the same body in **F3** and in flight. At lunar or Martian orbit review use **L** and camera **4** for descent. Use **P** to take control. The gear and the walking pilot sample the triangles of the local mesh. The elevation templates use fixed equatorial regions. The landing meridian sets the surface color map. The compact data ships offline. To rebuild from the pinned sources run `python3 tools/prepare_surfaces.py` and `python3 tools/prepare_relief.py` followed by `dotnet build src/Prlx.Game -m:1`. See [FIX-064 and FIX-058](tasks/planetary-surfaces.md) for map provenance, the height API and the visual acceptance procedure.

## Choose a path through the project

| I want to… | Start here |
| --- | --- |
| Review the game and decide what to change | [Playtest route and open decisions](docs/gameplay-review.md) |
| Run measurements and review the exploration roadmap | [Atlas to Mars experiment](docs/10-field-science.md#one-flight-to-mars) · [M18–M25 roadmap](docs/06-roadmap.md#field-science-and-exploration) · [Measurement controls](tasks/M18.md) |
| Understand what the player will experience | [Design brief](docs/01-vision.md) |
| Review the plan for one game and common navigation | [Continuous flight](docs/07-continuous-flight.md) · [Route and maneuvers](docs/07-continuous-flight.md#route-and-maneuver-timeline) · [First station round trip](tasks/M10.md) |
| Review the startup options and F10 menu | [Menus and settings](docs/07-continuous-flight.md#menus-and-settings) |
| Review feedback from playtesting | [Playtest fixes](docs/06-roadmap.md#playtest-fixes) · [Milestones M15–M17](docs/06-roadmap.md#milestones-from-playtesting) · [M26 · Docking clearance in free flight](docs/06-roadmap.md#m26--request-docking-clearance-in-free-flight) |
| Inspect spacecraft and station mechanisms | [M17 local previews and controls](tasks/M17.md#open-the-previews) · [Cockpit checks for each ship](tasks/M17.md#cockpit-visibility) · [30 FPS check](tasks/M17.md#flight-benchmark) · [Flight hardware](tasks/M17.md#flight-hardware) |
| Check the interface fonts and HUD layout | [Oxanium and JetBrains Mono](docs/prlx-typography.md) |
| Review the requests for one game and a shared sky | [Player requests](docs/06-roadmap.md#player-requests) · [Sky during flight](docs/07-continuous-flight.md#sky-during-flight) |
| Check the planned coverage of planets, moons and small bodies | [Solar System catalog](docs/06-roadmap.md#solar-system-catalog) |
| Inspect Earth station A | [Berth layout D01–D12](docs/07-continuous-flight.md#earth-station-a) · [Geometry and test cases](tasks/M10.md#station-geometry-and-berth-identity) |
| Follow a proposed discovery from a bulletin to the telescope | [Onboard encyclopedia and news](docs/09-onboard-information.md) · [Kuiper belt report](docs/09-onboard-information.md#the-kuiper-belt-report) |
| Review the proposed engine sounds and flight alerts | [Cockpit audio](docs/08-cockpit-audio.md) |
| Review the planned Mars arrival and in-flight corrections | [Orbits and correction points](docs/07-continuous-flight.md#orbits-and-correction-points) |
| Write code now | [First Codex task](CODEX_START.md) · [M1 acceptance criteria](tasks/M1.md) |
| Check the interface in both languages | [M1.1 language checks](tasks/M1.1.md) |
| Check the flight model independently | [Reference cases](reference/README.md) · [Physics](docs/02-flight-model.md) |
| Reuse the core in a different simulator | [Architecture and reuse](docs/03-architecture.md) · [Contribution guide](CONTRIBUTING.md) |
| Assess landscape quality before committing to a whole planet | [Atlas crater trial](tasks/T1.md) |
| Plan a maneuver | [Navigation](docs/navigation.md) · [M2 acceptance criteria](tasks/M2.md) |
| Fly to the lunar station | [Earth to Moon](docs/transfer.md) · [M3 acceptance criteria](tasks/M3.md) |
| Take a measurement or go outside | [Expeditions](docs/expeditions.md) · [M4](tasks/M4.md) · [M5](tasks/M5.md) · [M6](tasks/M6.md) |
| Follow the investigation | [Phobos](tasks/M7.md) · [First connection](tasks/M8.md) · [Network](tasks/M9.md) |
| Work on sky data and the gates | [Astronomy and transit](docs/04-sky-and-gates.md) · [Planned gate dimensions and clearance](docs/04-sky-and-gates.md#solar-system-gate-geometry) |
| Explore story possibilities, including spoilers | [Writer's notebook](docs/05-story.md) |
| Resume a session | [Status and decisions](STATUS.md) |

## Reuse and licensing

Build your own game, classroom demonstrator, flight computer or simulator with prlx. Reuse just the mathematics if that is all you need. We welcome forks, including commercial ones.

The original software, associated documentation and reference fixtures in this package are released under the [MIT License](LICENSE). Keep the copyright and permission notice with copies or substantial portions of the software. Contributions back are welcome and optional. External datasets, engine binaries and assets retain their own terms. See [Third-party notices](THIRD_PARTY.md).

All repository documentation, comments and developer instructions are written in English. The language of the player's interface is a separate choice.
