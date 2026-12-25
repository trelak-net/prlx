# One continuous flight

**Design proposal.** Start one game, fly the same ship between moving stations and choose the next destination after each docking. The first implementation target is [M10](../tasks/M10.md). The [current controls](../README.md) still apply to the existing exercises.

## The first trip

1. Choose **New game**. Start paused in the cockpit of `prlx-01`, docked at Earth station A. The station and Earth are visible. The panel identifies the occupied port and offers **Choose destination**.
2. Open **Navigation**. Select Earth station B from the map or the list. Both select the same object. Inspect the free port, departure time, predicted arrival, closest approach, remaining Δv and braking point.
3. Select **Fly route** to authorize departure, transfer, braking and docking at B. The autopilot performs the approved sequence. Watch from any camera. Pause, inspect the route, take control or change the destination during flight.
4. The ship matches B's velocity in front of the selected port. The autopilot checks clearance and alignment before closing. If you request a stop here, inspect the port instruments and choose to continue automatically or fly the final meters by hand. The ship latches only after a valid physical contact.
5. The clock and both stations keep moving. The cockpit now identifies B as the occupied station. Select A, depart and return. Save at any point and resume in the same place.

The main menu offers **Continue**, **New game**, **Training**, **Settings** and **Quit**. Continue loads the most recent valid game checkpoint, paused. Keep the existing scenario starts under Training, with their own saves and direct launch commands. Keep milestone numbers out of the flight interface.

## One navigation panel

Use the same panel and target list while docked, coasting, approaching, on the surface or outside the ship. Keep these fields in the same positions. Show an unavailable action with its reason and the recovery step. Use the same command names in the cockpit, map, help and both language catalogs.

| Field | What the pilot sees |
| --- | --- |
| Location | System, nearby body, active vehicle, attached station and port if docked |
| Destination | Selected object and endpoint, availability and current distance |
| Reference | Named origin and axes for position and velocity. Separate markers for the nose and direction of travel |
| Plan | Current route, next maneuver, time to event, remaining Δv and predicted arrival or closest pass |
| Flight | Manual, rotation assist or autopilot, current phase, actual time scale and reason for a limit |
| Next action | One applicable action, such as Undock, Brake, Hold, Dock, Board or Return |

Keep the **destination**, **display reference**, **camera** and **physical attachment** independent. For example, while docked at A the pilot can select B, read Earth-relative speed and look through A's external camera. Undock still releases A. Selecting the Moon as the reference during a flight to its station keeps the station port as the destination.

The first screen could show the following readings before departure. A and B share an orbit. Their velocity vectors differ even when the distance between them stays constant.

```text
prlx-01       DOCKED    Earth / A / Port 1                 PAUSED
Navigation    Target    Earth / B / Port 1                 FREE
              Reference Earth / J2000
              A to B    10.00 km       Closing speed     0.00 m/s
              Speed     7.67 km/s      Relative speed   11.31 m/s
              Control   Autopilot      Arrival          Dock
[B] Preview route      [V] Change reference      [F4] Cockpit
```

The example rounds the initial station-to-station measurements. The live display uses the actual ship state and labels station-center distance separately from port gap.

### Map and controls

- Zoom from the system to a body, station and port. Retain the target, planned path and time cursor at every scale. Use the same identifiers in search results, map markers, the flight display and the log. Filter undiscovered objects before building any of these views.
- Draw the active path in cyan and the proposal in amber. Label both paths. Scrub the ship and moving target together. Show the instant of closest approach and relative speed there. Report a flyby separately from an arrival that permits braking and capture.
- Show a station's orbit and port availability before departure. Keep the station range visible when the approach panel adds port gap, signed closing speed, lateral offset, drift, attitude, roll and spin. Label the measured points and units. A 12 m center distance can mean zero port gap.
- Keep a permanent flight view behind each panel. **Esc** closes the top panel or opens the pause menu. Closing a panel restores the previous view. Planning and loading leave flight paused. On return to flight, require release of any flight keys held during editing.

| Proposed control | Meaning throughout the game |
| --- | --- |
| F4 | Open or close Navigation from the current flight |
| V | Cycle the display reference among the local body, target and applicable local frame |
| B | Preview the route and edit its maneuver timeline |
| Enter / Esc | Confirm the labeled action or discard the current draft |
| U | Request manual undocking from the attached port. Use a separate labeled airlock action for the suit |
| P | Take over from the autopilot or request a checked resumption of the approved plan |
| 1–4 | Cockpit, docking camera, station camera, chase camera. Show the reason when a view is unavailable |
| Space, Z / X | Pause or resume, reduce or increase the requested time scale |
| F1 / F2, F5 / F9 | Help and language, quicksave and quickload |

Keep the six flight axes and fine control from [M1](../README.md#dock-by-hand-in-about-100-seconds). An active panel owns its editing keys. Provide the special operations from the telescope, suit, lander and passage as labeled actions. For example, keep **V** for the reference and put **Launch probe** on the passage panel.

### Route and maneuver timeline

**Default trip.** Select B, choose **Dock** and preview the proposed route. Show the planned departure, arrival, duration, closest clearance and total Δv. **Fly route** approves the displayed sequence and starts the clock. A normal trip needs no further key presses. **Save draft** keeps the plan for later review. The pilot can also choose **Hold for manual docking**.

**Route editor.** Add a waypoint, select a moving target or port, and choose a flyby, a relative hold or docking. For each stop, set a departure or arrival time or let the planner propose one. Distinguish a point fixed in an inertial frame from an offset that moves with a station. A route can include several stops. Docking ends the current leg. Keep later legs in the itinerary and check them again when the pilot chooses to depart. The pilot can approve a timed departure in advance.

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

During automatic flight, manual thrust, manual torque or **P** returns control to the pilot on the same tick. Stop automatic thrust and torque, suspend pending maneuvers and keep the velocity already acquired. Press **P** again to check the remaining plan against the actual state. Show a revised plan for approval if the ship missed a maneuver. Never replay a completed impulse. **Abort approach** requests a bounded retreat if clearance permits. During an occupied gate transit, offer **Reverse** and keep both endpoints reserved until the hull clears.

## Simulation and data

- **Session.** One `FlightSession` in `Prlx.Simulation` owns the tick, epoch, vehicle states, current control, attachments, guidance, maneuvers, discoveries and log. The Godot client owns the views and input focus. The map, cameras, overlays and activities read one snapshot. Only the session advances physical time.
- **Objects.** Use stable system, body, station and port IDs. Each station supplies its pose and velocity at a requested tick, its hull and its ports. Each port supplies a local pose, limits, availability and approach corridor. Evaluate all relevant objects at the same tick, including unselected stations. Use the [frame and port equations](02-flight-model.md) for all readouts.
- **Planning.** Share the propagator, vehicle limits, maneuver commands and event checks between predictions and flight. Run proposals on private copies. Route legs identify the target, time interval, thrust, expected handover and abort conditions. Resolve local rendezvous, planetary transfers and passage as different legs in the same plan.
- **Time.** Bound each accelerated interval by the earliest maneuver, close encounter, collision risk, data boundary or decision. Check the swept path against all relevant objects. Use 120 Hz at contact and ×1 for final approach, suit operations and transit. A time scale change cannot alter the trajectory.
- **Saves.** Keep a versioned game save, a separate quicksave and a previous valid checkpoint. Save after docking and before irreversible maneuvers. Preserve IDs, tick, frames, full rigid states, attachments, draft and approved routes, locked actions, progress through the active burn, controller state, pilot stops, target, reference, activity, log and data versions. Validate before replacing the active session. Keep training files isolated.

## Delivery order

| Stage | Playable result | Required work and evidence |
| --- | --- | --- |
| [M10 • Earth stations](../tasks/M10.md) | Fly A → B → A and resume midway. | Implement the shared session, station registry, map, editable timeline, automatic flight, contact and save. Test a diversion, an unavailable port and a second departure. |
| M11 • Earth and Moon | Leave either Earth station after a local trip, dock at the lunar station and fly back. | Solve departure and return from the actual state and epoch. Extend ephemeris coverage beyond the complete round trip. Test several delayed departures. |
| M12 • Operations at the current location | Observe from the ship, inspect a nozzle, land, walk, ascend and rendezvous again. | Use the current observer and clock. Keep unattended vehicles in motion. Propagate the actual surface departure to the moving station. Keep the Atlas benchmark reproducible. |
| M13 • Mars and Phobos | Fly from Earth space to the Mars station, dock and depart for a survey. | Supply Earth and Mars states in a common frame over the journey. Verify frame changes and arrival against independent samples. Retain the survey record on return. |
| M14 • Connected systems | Discover a passage, cross, select a remote station and return with the log intact. | Resolve known endpoints and remote stations in the same catalog. Test a mid-transit save, reversal and docking on both sides. |

### Constraints on reuse

The [lunar exercise](transfer.md) uses three precomputed flights tied to one release epoch. A different departure changes the station positions. Keep the existing vectors as regression cases. A route planner must recompute the flight from the live orbit. The current Earth–Moon table spans four days. The Phobos table spans two days and uses a Mars-centered origin. The interplanetary route needs longer, mutually consistent coverage. Check coverage before committing each route and stop at a verified boundary if data runs out.

The [expeditions](expeditions.md) currently initialize their own bodies and clocks. Extract observation, suit, landing and survey operations that accept session state. The user must be able to close the telescope, board the ship or leave the map and find every moving object at the time reached during the activity.

Keep [M1 regression cases](../reference/README.md), language switching, existing flight tests and independent comparisons at each stage. Add an end-to-end replay for every new route and a window check in both languages.
