# M2 • Flight planning

Start `tools/play.sh res://Navigation.tscn` or press **F4** on the docking Ready screen. Use **F1** for controls. Use **F2** to switch languages. To repeat a trial, press **Backspace**. **F4** returns to the docking exercise. Save first if you want to keep the flight.

## Read the instruments

The training ship starts on a circular orbit at 399.5 km, 1,200 m behind the station along the lower orbit. The station follows its 400 km circular orbit. The nose points along the ship's initial velocity. These initial conditions and the safety distances below are training parameters. The ship and Earth use the [M1 flight model](02-flight-model.md).

Press **V** to select the origin for the left panel. Earth gives altitude above the reference sphere and inertial speed. Station gives the distance between the two centers and the relative speed. The axes stay parallel to Earth-centered inertial XYZ. The two columns give the unit vectors of the nose and velocity. Changing the origin leaves the attitude and both physical orbits unchanged. A positive closing speed on the right means the station distance is decreasing.

Use **C** to toggle assistance. In manual mode the ship retains spin after you release a rotation key. In assist mode the controller brakes the released rotation axes. It accounts for the coupling between the principal axes and limits torque to the available motor output. The six command bars show applied thrust and torque. Use **4** to see the exhaust and **3** to track the ship from the station.

## Compare two paths

Press **B**. The client pauses flight and runs two predictions on copies of the same state. The cyan path uses all scheduled burns. The amber path includes the proposed burn. Both use the selected control mode with the pilot keys released. A later control input can change the outcome.

| Key or action | Effect |
| --- | --- |
| J / L | Move the burn 10 s earlier or later. Hold Shift for 1 s steps. |
| K / I | Shorten or extend thrust by 1 s. The duration range is 1 to 120 s. |
| W / S, A / D, F / R | Set forward or reverse, left or right, down or up thrust in ship axes. Hold Shift while selecting a direction for 10% thrust. |
| Drag the time bar | Inspect a second in the next hour. |
| ← / → | Move the cursor by 30 s. Hold Shift for 1 s steps. |
| Home / End | Inspect the current time or one hour ahead. |
| Tab | Cycle through XY, XZ and YZ projections. |
| Enter | Schedule the proposed burn when both paths are ready. Overlapping burns are rejected. |
| Esc | Discard the preview and keep the existing queue. |

Both choices leave flight paused. Press **Space** to continue. Outside the planner, **Delete** removes the next burn or stops one already in progress.

The plot uses station-relative positions with the same scale on both axes. The square marks the station and the white dot marks the initial ship position. The amber diamond indicates the proposed burn start. Dots along each path mark ten-minute intervals. The rings move with the time cursor. The shaded circle has a 200 m radius. The closest distance and relative speed use all three dimensions, including motion perpendicular to the plot.

The times in the planner are offsets from the paused tick. Each path covers up to one hour. The forecast stores one sample per second and checks closest approach on the relative position segment of every 1/120 s step. It interpolates relative velocity at the same fraction of the step. The first contact with a collision boundary ends the path.

A burn applies a constant force in body axes. The nominal Δv equals thrust magnitude times duration divided by mass. The inertial direction can change as the ship turns. The simulation adds manual and scheduled forces before it clamps each axis.

## Advance time

Use **Z** and **X** to select ×1, ×10 or ×100. The clock caps incoming wall time at 100 ms per frame and shows a warning under load. Each physics step still takes 1/120 s of simulation time. Pause discards incoming time.

Manual thrust or torque returns the clock to ×1. During accelerated flight, each tick checks the next burn and a five-second linear projection of the approach. The clock drops unused accelerated time and returns to ×1 under any of these conditions.

- A burn starts within five seconds or is active.
- The projected distance to the station drops to 210 m or less. This includes a 10 m margin around the protected zone.
- The projected altitude above Earth drops to 50 km or less.

Select a higher rate again after the condition clears. A separate segment check ends the exercise on the tick that intersects Earth or a sphere of radius 24 m around the station center. Use **F4** for docking practice.

## Save a flight

**F5** writes one local slot to `user://m2.json`. On a default Fedora installation the file is in `~/.local/share/godot/app_userdata/prlx/`. The client writes and flushes a temporary file in the same directory before replacing the slot. **F9** validates the file before replacing the current flight. A missing or invalid file leaves the active flight in place.

Format 1 stores the scenario ID and version, frame and synthetic epoch, tick and rate, vehicle and station IDs, connection state, both rigid bodies, spin assistance, selected reference, last applied command and burn queue. Vector and quaternion components use double precision. A burn starts at its first tick and ends immediately before its exclusive end tick. Loading restores any remaining part of an active burn. It starts the chase camera paused at ×1.

## Repeat the checks

Run `tools/check.sh --game` from the repository root. This builds the shared simulation, runs its tests and the independent docking comparison, and launches both flight scenes headless. Run the detailed M2 tests to print the individual errors.

```bash
dotnet test Prlx.slnx --filter 'FullyQualifiedName~FreeFlightTests|FullyQualifiedName~FlightSaveTests' --logger 'console;verbosity=detailed'
```

See [the measurements](../STATUS.md) for forecast consistency, the separate circular orbit comparison and the desktop checks.
