# One continuous flight

**Current implementation.** Select a [ship](../tasks/M17.md#spacecraft) and start in the cockpit at Atlas A / D01. Open **F4** to choose a destination. **F3** opens the full catalog. Expand **Flight parameters** to change the port, hold or orbit review. **Y** schedules a return after ten minutes on a local trip. **O** adds the Earth parking orbit or enables a review on the way to a distant station. At the review, change the orbit, continue to the port or start a supported descent. See the [flight guide](../README.md#flight-controls) and [verification record](../STATUS.md). The design below also includes acceptance targets for the editor and map.

## The first trip

1. Choose **New game**, select a ship and press **Enter**. The ship is docked at **Earth station A / D01**. The clock runs at ×1.
2. Press **F4** and select Zenith B. Leave the port on automatic or choose one in **Flight parameters**. Press **B**. The preview shows the phases, elapsed times and total Δv.
3. Select **Confirm flight** to authorize departure, transfer, braking and docking at B. The autopilot performs the approved sequence. Watch from any camera. Pause, inspect the route, take control or change the destination during flight.
4. The ship matches B's velocity in front of the selected port. The autopilot checks clearance and alignment before closing. If you request a stop here, inspect the port instruments and choose to continue automatically or fly the final meters by hand. The ship latches only after a valid physical contact.
5. The clock and both stations keep moving. The cockpit now identifies B as the occupied station. Select **A / D08**, depart and return to the new berth. Save at any point and resume in the same place.

## One game from launch to landing

**New game** creates a session. **Continue** loads the most recent valid save at ×1. All later trips start from the current vehicle state. Offer training tips through Help during that flight. Keep the old standalone starts and saves for developer tests.

Remove the flight launch actions on **F3**, **F6** and **F7** from the game. **F3** opens the catalog. **F4** toggles Navigation in flight and transfers the target from an instrument. See the [control map](keyboard-map.md). A view can load terrain or other graphics while the session retains the clock, ship, target and approved maneuvers. Keep milestone numbers out of the cockpit.

| Pilot action | Result in the same session |
| --- | --- |
| Select the Moon, Mars or a station | Open its entry and preview a route from the present orbit or berth. |
| Read an astronomy bulletin | Open the [encyclopedia](09-onboard-information.md) and locate the object. Keep the approved maneuvers and port assignment. |
| Aim the telescope | Observe from the ship at the current tick. Close the instrument to return to the previous view. |
| Approach a surface | Load nearby terrain under the current trajectory. Use the selected vehicle for descent. |
| Leave the airlock | Control the suit and track the moving ship. Boarding restores control of that ship. |
| Dock again | Attach to the actual port. Keep the itinerary, discoveries and log for the next departure. |

### Menus and settings

| Where | Menu actions |
| --- | --- |
| At startup | Continue, New game, Load game, Settings, Quit prlx |
| During flight, press **F10** | Resume, Save game, Load game, Settings, End game |

Use the same **Settings** screen in both menus. Before starting or loading a game, the player can select **Language** and choose Polish or English. Apply the choice immediately. Under **Audio**, offer master volume, mute and separate levels for [life support, engines and alerts](08-cockpit-audio.md#client-and-acceptance). Under **Display**, offer windowed and full-screen modes. Select **Beacons** to switch between pulsing and steady signals on ships and stations. Store these preferences separately from flight saves so that loading an older flight keeps the current settings.

Select **Time** to set [time acceleration](../README.md#time-acceleration). **Manual** keeps the selected speed. **Automatic** adjusts speed to the flight phase. **×1 at events** returns to real time at each maneuver and lets the pilot accelerate again. The choice is independent of autopilot guidance.

**F10** pauses the simulation and preserves the active panel, including any route draft. Use the arrow keys to navigate, **Enter** to select and **Esc** to go back one level. **Resume** or **Esc** at the top of the flight menu restores the previous view and pause state. A successful load opens the saved flight paused. If loading fails, display the reason and keep the current flight available.

**End game** asks for confirmation and returns to the main menu. With unsaved progress, the player can save to a slot, return without saving or cancel. **Quit prlx** in the main menu and the window close button ask for confirmation before closing the application. If a save fails, the player can retry or cancel.

Leave **F2**, **F5** and **F9** unassigned in the integrated game. Show **F10 Menu** in the flight controls and help in both languages.

## One navigation panel

The [flight session](f4-review.md) opens Destinations from F4 or the Navigation icon. It shows the ship and location above the personal list and the selected visit. The [control map](keyboard-map.md#navigation) describes the fields, preview, approval and phase restrictions.

The following design targets cover the wider flight display and map. Keep each field in a stable position. Show an unavailable action with its reason and the recovery step. Use the same command names in the cockpit, map, help and both language catalogs.

| Field | What the pilot sees |
| --- | --- |
| Location | System, nearby body, active vehicle, attached station and port if docked |
| Destination | Selected object and endpoint, availability and current distance |
| Reference | Named origin and axes for position and velocity. Separate markers for the nose and direction of travel |
| Plan | Current route, next maneuver, time to event, remaining Δv and predicted arrival or closest pass |
| Flight | Manual, rotation assist or autopilot, current phase, actual time scale and reason for a limit |
| Next action | One applicable action, such as Undock, Brake, Hold, Dock, Board or Return |

Keep the **destination**, **display reference**, **camera** and **physical attachment** independent. For example, while docked at A the pilot can select B, read Earth-relative speed and look through A's external camera. Undock still releases A. Selecting the Moon as the reference during a flight to its station keeps the station port as the destination.

The proposed telemetry display could show the following readings before departure. A and B share an orbit. Their velocity vectors differ even when the distance between them stays constant.

```text
prlx-01       DOCKED    Earth / A / D01                    PAUSED
Navigation    Target    Earth / B / D01                    FREE
              Reference Earth / J2000
              A to B    10.00 km       Closing speed     0.00 m/s
              Speed     7.67 km/s      Relative speed   11.31 m/s
              Control   Autopilot      Arrival          Dock
[B] Preview route      [V] Change reference      [F4] Cockpit
```

The example rounds the initial station-to-station measurements. The live display uses the actual ship state and labels station-center distance separately from port gap.

### Choose the destination first

Select Mars in F3 and press **Insert**. The planner offers landing, docking and orbital insertion. A landing plan leads to a site on the surface. The ship enters orbit, corrects the altitude and lowers periapsis before powered braking. The player can also start a local descent with **L** at a station or an orbit review. An independent catalog orbit ends in orbit. To dock from that orbit, plan another flight. The header keeps the departure berth visible while the pilot edits the destination. The preview identifies the site, orbit or assigned port.

Keep one approval for automatic flight and optional reviews. Indicate who controls the ship, why it is holding at 20 m and what the next command does. Distinguish a manual takeover, a pause and automatic orbit maintenance. Reproduce the [Deimos indication](gameplay-review.md#engineering-work-still-open) before choosing a replacement label. Test the explanations with sound off.

### Science destinations

**Planned for M20–M21.** Filter installed equipment by owned, shared and known third-party devices. Show the last received state, age, forecast position and permitted actions. Plan a deployment at a suitable site. For service or recovery, target the instrument's predicted intercept and verify the actual position and relative velocity on arrival. The instrument may have drifted from the original site.

In the existing **F4** design, offer a *Lagrange points* category. Open a body pair from the tree or search by either partner and point. Show a rotating diagram of [L1–L5](04-sky-and-gates.md#lagrange-regions). Distinguish *Sun–Earth / L2* from *Earth–Moon / L2*. Exclude virtual references from the counts of bodies, stations and discovered objects.

Preview the moving reference, required velocity, observing geometry, clearance, expected drift and station keeping at arrival. Offer a flyby, rendezvous, insertion into a supported trajectory, deployment or recovery as applicable. Show unavailable options with the missing condition.

### Earth station A

Atlas uses the Hestia model in a 400 km orbit. A 400 m habitat wheel turns around a fixed docking axle. The two faces each have six direct ports at a radius of 66 m. The axial booms carry X01 and X02. Zenith uses the smaller Vulcan dry dock. See [flight hardware](../tasks/M17.md#flight-hardware) for the other stations and the earlier layout.

The diagram shows each approach face with local up at the top. Each camera looks toward the station from outside.

```text
          D02                         D08
    D03         D01             D09         D07
          X01                         X02
    D04         D06             D10         D12
          D05                         D11
```

The following checks also cover future traffic.

1. Select the station to see the berth diagram. Show **Free**, **Reserved**, **Occupied** or **Closed**, plus a reason for each unavailable port. Offer a specific free port by default and let the pilot select another. Show the full station and port name in the route.
2. On approval, reserve the chosen berth for arrival. Calculate a safe path to its holding point and check the corridor against the moving station and nearby ships. Keep the departure berth occupied until release and block conflicting approaches until the departing ship clears the corridor.
3. At the holding point, recheck clearance. If the assigned berth closes, stop the approach, warn the pilot and propose a new berth. Obtain approval before moving to it. Move clear of the towers before translating between corridors.
4. Latch only at the assigned physical ring. Record the occupied berth in the cockpit, log and save. Let the pilot undock and move to another berth on the same station using the same planner as a trip to B.

### Map and controls

- Zoom from the system to a body, station and port. Retain the target, planned path and time cursor at every scale. Search the [Solar System catalog](06-roadmap.md#solar-system-catalog) by name or designation and expand a body to see its moons. Use the same identifiers in search results, map markers, the flight display and the log. Filter undiscovered objects before building any of these views.
- Draw the active path in cyan and the proposal in amber. Label both paths. Scrub the ship and moving target together. Show the instant of closest approach and relative speed there. Report a flyby separately from an arrival that permits braking and capture.
- Show a station's orbit and port availability before departure. Keep the station range visible when the approach panel adds port gap, signed closing speed, lateral offset, drift, attitude, roll and spin. Label the measured points and units. At zero gap the station and ship centers are still separated by their individual offsets from the docking plane.
- Keep a permanent flight view behind each panel. **Esc** closes the top panel and restores the previous view. Planning and loading leave flight paused. On return to flight, require release of any flight keys held during editing.

| Proposed control | Meaning throughout the game |
| --- | --- |
| F4 | Open or close Navigation from the current flight |
| V | Cycle the display reference among the local body, target and applicable local frame |
| B | Preview the route and edit its maneuver timeline |
| Enter / Esc | Select the highlighted action or go back one level |
| U | Request manual undocking from the attached port. Use a separate labeled airlock action for the suit |
| P | Take over from the autopilot or request a checked resumption of the approved plan |
| Views (keys under review) | Select the [image source](06-roadmap.md#camera-review) independently of the flight destination. Show the reason when a view is unavailable |
| Space, Z / X | Pause or resume, reduce or increase the requested time scale |
| F1 | Show help |
| F10 | Open the [flight menu](#menus-and-settings) to save, load or change settings |

Keep the six flight axes and fine control from [M1](../README.md#dock-by-hand-in-about-100-seconds). An active panel owns its editing keys. Provide the special operations from the telescope, suit, lander and passage as labeled actions. For example, keep **V** for the reference and put **Launch probe** on the passage panel.

### Route and maneuver timeline

**Default trip.** Select B, choose **Dock** and preview the proposed route. Show the planned departure, arrival, duration, closest clearance and total Δv. **Fly route** approves the displayed sequence and starts the clock. A normal trip needs no further key presses. **Save draft** keeps the plan for later review. The pilot can also choose **Hold for manual docking**.

**Route editor.** Add a waypoint, [target orbit or correction point](#orbits-and-correction-points), select a moving target or port, and choose a flyby, a relative hold or docking. For each stop, set a departure or arrival time or let the planner propose one. Distinguish a point fixed in an inertial frame from an offset that moves with a station. A route can include several stops. Docking ends the current leg. Keep later legs in the itinerary and check them again when the pilot chooses to depart. The pilot can approve a timed departure in advance.

**Maneuver editor.** Expand a leg to see the actions below it. A pilot who wants to work on a single turn or burn can leave the other actions under automatic control.

| Example timeline for A → B | Editable instructions |
| --- | --- |
| 1. Release and clear A | Departure time, port axis and clearance point |
| 2. Turn and accelerate | Desired attitude, start time, direction, thrust and duration |
| 3. Coast | End time or event, such as the next correction. Keep attitude or track a target |
| 4. Correct the path | Target point, arrival time and permitted correction |
| 5. Turn and brake | Match the predicted velocity of B's holding point |
| 6. Align and hold | Face the port at a 20 m gap. Optionally wait for the pilot |
| 7. Approach and dock | Limit closing speed, monitor alignment and verify capture |

Select an action on the map or timeline to highlight both. Insert, move, duplicate, delete or lock a maneuver. Drag the cursor to see the predicted ship position, orientation, velocity vector, thruster activity and moving targets at that instant. Keep the camera independent. Turning the ship during a coast changes its pointing direction while momentum carries it along the orbit.

For a burn, specify **thrust and duration** or **desired Δv**. Record the direction and its frame, such as ship axes, inertial axes or a local orbital frame. Show whether the direction is fixed at ignition or tracks the frame. Convert a Δv request into finite thrust, allowing time to turn and settle. A change to the instrument reference leaves the commanded vector unchanged.

Recompute affected actions after each edit. Keep locked instructions fixed. Show the first conflict and its consequence, such as insufficient time to turn before braking, an occupied port or a trajectory through a solar array. Offer a revised departure, a different port or a new solution for unlocked actions. Allow inspection of an invalid draft. Require a feasible plan before automatic execution.

For example, plan A → B → A with a ten-minute stay at B. On the first coast, point the nose at Earth for 30 s. Lock that observation and let the computer schedule the turn back for braking. If there is too little time, the preview should identify the conflict and suggest a later arrival.

### Supervise the autopilot

Display the active action, time to the next action, planned and measured motion, and deviation from the plan. Offer **Run to next event** and **Pause here** on the timeline. Pause stops the simulation clock. A relative hold keeps time running and uses thrust to follow a moving target.

Use feedback to correct errors within the approved limits. If the port becomes unavailable, stop closing and hold or retreat when feasible. If the forecast shows that the controller cannot recover within the limits, return to ×1, pause at the current tick and explain the problem. Keep the remaining route for review. Guidance may adjust thrust within its authority. A change of destination, locked maneuver or final action needs a new approval.

The proposed split of responsibilities draws on [NASA's description of Dragon operations](https://www.nasa.gov/missions/station/commercial-crew/what-you-need-to-know-about-nasas-spacex-crew-9-mission/) and [ESA's flight dynamics work](https://www.esa.int/articles/about-us/directorates/operations/ground-systems-engineering/flight-dynamics). In prlx the player can act as both the flight planner and the pilot.

## Sky during flight

The pilot should see a recognizable sky through the cockpit window, during docking and from the external cameras. Show the Moon from Earth orbit whenever the line of sight is clear and the disc is in the field of view. Render visible planets during ordinary flight. The telescope magnifies the same sky.

- Share [catalog stars](../src/Prlx.Simulation/Observatory.cs), color, brightness and the Milky Way across flight cameras. Use the orientation and position of each lens. Turning a camera changes the view. Changing the display reference leaves the sky fixed.
- Use one epoch and compatible [body states](04-sky-and-gates.md) for the map, lighting, occultations and the view. Extend the offline Earth, Moon and Sun data with verified planetary positions and brightness estimates for the session dates. Test with Venus, Mars and Jupiter. Keep navigation dynamics separate from apparent directions at the observer.
- Draw unresolved planets as points and nearby bodies as illuminated discs at their apparent diameter. Preserve total brightness at the transition. Hide sources behind the ship, station, terrain or a nearer disc. Dim faint stars in glare. Allow exposure adjustment without losing the instruments.
- From a known object, offer **Locate** and **Track**. Indicate the direction of an off-screen object. If a body blocks the line of sight, identify it and predict the next visibility window within the available data. Tracking steers the optics only. Changing the flight path needs approval.

**Current reference case.** The [ordinary view](../src/Prlx.Game/View.cs) draws Earth. The transfer supplies [lunar data](../src/Prlx.Game/TransferScene.cs). The [survey view](../src/Prlx.Game/SurveyView.cs) has the star field. At the initial M3 berth, the Moon's center is 32.12° from Earth's center. Earth's angular radius is 70.22°. A telescope aimed at the Moon sees Earth. For a test observer that stays with that berth, geometric emergence starts at about 591.4 s and ends at 599.3 s. Use the M3 fixture, its original port and spherical radii for this check. Recompute the times for each new berth.

## Flight operations

### Cockpit feedback

Use [cockpit audio](08-cockpit-audio.md) to announce upcoming actions and requested reviews. Give each engine group its own sound. During final approach, show and sound a warning if the predicted crossing fails a docking check. Keep each message visible with sound muted.

### Information

The [onboard encyclopedia and news](09-onboard-information.md) link the known sky to reports, observation windows and the pilot's log. Start with a series of planet discoveries. A later [Kuiper belt bulletin](09-onboard-information.md#the-kuiper-belt-report) gives the pilot a reason to compare observations. Show the area covered by a provisional solution. Keep the approved route active while the pilot investigates.

### What counts as arrival

Every destination uses the same sequence. Select a target, preview the path, confirm the plan, approach and perform the local action. The last action depends on the type of target.

| Target | Approach display | Completion |
| --- | --- | --- |
| Station port | Port gap, motion and alignment against capture limits | Physical latch at the selected free port |
| Planet or moon | Altitude, approach speed and predicted lowest altitude | Reach the planned orbit or flyby point |
| Landing site | Ground track, gear clearance, descent and lateral speeds | Gear contact within the site limits |
| Suit waypoint or airlock | Range and velocity relative to the moving point | Inspect or board within limits |
| Survey point | Position and speed error in the survey frame | Hold and record the measurement |
| Discovered passage | Opening, axial speed, offset and exit clearance | Cross or reverse until the hull clears |

During an activity, keep the ship's route in the session. For example, on suit release the suit gets the local inspection target. On boarding, restore the ship controls and recheck the ship's plan at the new tick. Keep the route visible with its status if an event has passed.

### Changing a decision

Browsing a target leaves the current flight, committed burns and guidance intact. Compute a draft from a snapshot. On confirmation, check the departure tick, current state, target and port again. Show the maneuvers that the new plan replaces. Discard a stale prediction and offer a fresh one. A plan made while docked includes the release impulse and clearance from the occupied port. If the departure time passes while docked, recompute the plan before release.

During local automatic flight outside the hold, manual thrust, manual torque or **P** returns control to the pilot on the same tick. Stop automatic thrust and torque, suspend pending maneuvers and keep the velocity already acquired. Press **P** again to check the remaining plan against the actual state. Show a revised plan for approval if the ship missed a maneuver. Never replay a completed impulse. **Abort approach** requests a bounded retreat if clearance permits. During an occupied gate transit, offer **Reverse** and keep both endpoints reserved until the hull clears.

## Orbits and correction points

Plan the full trip while docked. Choose the sequence of desired states first. Let the computer calculate the turns, burns, coasts and correction windows that connect them. The pilot can keep the destination fixed and change any future orbit.

### Example • Mars arrival

```mermaid
flowchart TD
    A["Plan at the departure station"] --> B["Depart and coast"]
    B --> C["Review the predicted Mars approach"]
    C --> D["Brake into the first Mars orbit"]
    D --> E["Measure the orbit and review the plan"]
    E --> F["Transfer to a second orbit"]
    F --> G["Check the achieved orbit and next window"]
    G --> H["Match station phase and velocity"]
    H --> I["Approach the port and dock"]
    G --> J["Align the ground track with the landing site"]
    J --> K["Check entry conditions, descend and land"]
```

Select the planned branch before departure. Keep the alternative available for comparison. At either review, change the next orbit, change the branch or continue with the approved plan. A branch change can require a different orbital plane or altitude. Recalculate from the actual state before executing it.

| Point | Show the pilot | Allow the pilot to change |
| --- | --- | --- |
| Cruise correction | Predicted arrival time, periapsis altitude, approach direction and braking margin | Arrival window, approach geometry or correction burn |
| After capture | Bound or escaping trajectory, actual periapsis, apoapsis, plane and period beside the targets | First orbit correction, time spent in orbit and next orbit |
| After the orbit change | Achieved orbit, remaining error and next feasible encounter or ground pass | Phasing, station and port, or landing site and descent window |
| Before the final operation | Port clearance and relative velocity, or ground track and entry limits | Proceed, wait for the next window, divert or abort |

An orbit target specifies the central body, periapsis and apoapsis altitudes above its stated reference radius, orbital plane, direction of travel and tolerances. Offer a circular orbit with one altitude as a shortcut. Allow the pilot to match a station's plane directly. A station encounter also needs a time and position along the orbit. A landing needs a site in the rotating body frame.

For a scale check, take two circular coplanar Mars orbits. Set the first altitude to 8,000 km. The [existing Mars station](../src/Prlx.Simulation/MarsSystem.cs) has a radius of 9,450 km from the center, or 6,060.5 km above the reference sphere. An ideal two-body transfer takes about 4 h 29 min with two retrograde speed changes of 92.4 and 96.9 m/s. These are comparison values for the orbit change only. Plan the actual flight with finite burns and clearance checks. Even on the station's exact orbit, a 5° phase error leaves the ship about 824 km away. Show **Orbit reached** and **Rendezvous pending** separately.

### How a review works

1. Place a review at a chosen time or event, such as a burn ending, the next periapsis or the completion of one orbit. Apply the selected time mode at the event. Resolve it once, even at high time acceleration.
2. With automatic guidance, compare the measured state with the planned state and apply authorized corrections within their limits. During an orbit review, keep the ship in its parking orbit. Show the actual path, the previous prediction and the proposed correction. If the ship missed capture, show the escape path and recovery options.
3. Edit the remaining legs. Compare the next arrival time, Δv, closest clearance and feasibility of later stops. Keep completed actions in the log. On confirmation, calculate the remaining route from the current position and velocity. Cancel restores the approved plan, subject to a fresh feasibility check.
4. Save the review tick, its completion state, alternatives and remaining approvals. Loading during review must reopen the decision without repeating a burn. A wait of one orbit advances the world and changes the next encounter.

Exercise the review mechanism in Earth orbit in M10. Apply it to lunar capture and orbit changes in M11. Use the same operations at Mars in M13. Mars surface arrival also requires a validated atmospheric entry and landing model. Keep the vacuum landing test on the Moon.

### Observations on the route

**Planned review and science checks.** Compare Mars orbits at 520 km and 545 km. Show the effect on line of sight, next pass, lighting, surface access and projected observing baseline. If the change has no useful effect on this observation, say so. Allow the pilot to keep the first orbit.

For a [joint observation](10-field-science.md#one-flight-to-mars), show the ship and remote observer at their exposure times. Mark the send deadline, visibility window, expected reply and expected completion of a group. Explain a blocked field and show the next useful time. A measurement can add a proposed review. Keep the approved maneuvers until the pilot confirms a revision. Changing the route requires a new forecast for outstanding replies.

Offer **Advance to selected event** for a window, estimated reply or complete data set. Keep normal flight available while waiting. Preserve earlier safety stops, approach slowdowns and pilot decisions. At a forecast time, show what has actually arrived. Use the existing panel actions, [type styles](prlx-typography.md) and language settings. Leave the HUD clear for flight.

## Simulation and data

- **Session.** One `FlightSession` in `Prlx.Simulation` owns the tick, epoch, vehicle states, current control, attachments, guidance, maneuvers, discoveries and log. The Godot client owns the views and input focus. The map, cameras, overlays and activities read one snapshot. Only the session advances physical time.
- **Objects.** Use stable system, body, station and port IDs. Each station supplies its pose and velocity at a requested tick, its hull and its ports. Each port supplies a local pose, limits, availability and approach corridor. Evaluate all relevant objects at the same tick, including unselected stations. Use the [frame and port equations](02-flight-model.md) for all readouts.
- **Planning.** Share the propagator, vehicle limits, maneuver commands and event checks between predictions and flight. Run proposals on private copies. Route legs identify the target state, tolerances, time window, maneuvers, review events, expected handover and abort conditions. Resolve local rendezvous, planetary transfers and passage as different legs in the same plan.
- **Time.** Bound each accelerated interval by the earliest maneuver, close encounter, collision risk, data boundary or decision. Check the swept path against all relevant objects. Use 120 Hz at contact and ×1 for final approach, suit operations and transit. A time scale change cannot alter the trajectory.
- **Saves.** Keep manual saves separate from automatic checkpoints. Version the save format and retain the previous valid checkpoint. Save after docking and before irreversible maneuvers. Preserve IDs, tick, frames, full rigid states, attachments, draft and approved routes, locked actions, progress through the active burn, controller state, pilot stops, target, reference, activity, log, received reports, discovery state and data versions. Validate before replacing the active session. Keep training files isolated.

## Delivery order

| Stage | Playable result | Required work and evidence |
| --- | --- | --- |
| [M10 • Earth stations](../tasks/M10.md) | Fly A → B → A and resume midway. | Implement the shared session, station registry, map, flight sky, editable timeline, review points, automatic flight, contact and save. Test a diversion, an unavailable port and a second departure. |
| M11 • Earth and Moon | Leave either Earth station after a local trip, dock at the lunar station and fly back. | Solve departure and return from the actual state and epoch. Check capture and change orbit before rendezvous. Extend ephemeris coverage beyond the complete round trip. Test several delayed departures. |
| M12 • Operations at the current location | Observe from the ship, inspect a nozzle, land, walk, ascend and rendezvous again. | Use the current observer and clock. Keep unattended vehicles in motion. Propagate the actual surface departure to the moving station. Keep the Atlas benchmark reproducible. |
| M13 • Mars and Phobos | Plan Mars capture and a second orbit. Rendezvous and dock, or take the landing branch when entry is validated. | Supply Earth and Mars states in a common frame over the journey. Verify frame changes, capture, phasing and a separate atmospheric descent trial. Retain the survey record on return. |
| Before M14 • Outer Solar System | Investigate a bulletin from the current orbit. | Keep the provisional fit separate from the hidden state. Verify sight lines, uncertainty and coverage for a possible survey route. |
| M14 • Connected systems | Discover a passage, cross, select a remote station and return with the log intact. | Resolve known endpoints and remote stations in the same catalog. Test [large object clearance](04-sky-and-gates.md#large-object-transit), a mid-transit save, reversal and docking on both sides. |

### Constraints on reuse

The [lunar exercise](transfer.md) uses three precomputed flights tied to one release epoch. A different departure changes the station positions. Keep the existing vectors as regression cases. A route planner must recompute the flight from the live orbit. The current Earth–Moon table spans four days. The Phobos table spans two days and uses a Mars-centered origin. The interplanetary route needs longer, mutually consistent coverage. Check coverage before committing each route and stop at a verified boundary if data runs out.

The [expeditions](expeditions.md) currently initialize their own bodies and clocks. Extract observation, suit, landing and survey operations that accept session state. The user must be able to close the telescope, board the ship or leave the map and find every moving object at the time reached during the activity.

Keep [M1 regression cases](../reference/README.md), language switching, existing flight tests and independent comparisons at each stage. Add an end-to-end replay for every new route and a window check in both languages.
