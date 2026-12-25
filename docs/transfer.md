# Earth to Moon

Start the [M3 exercise](../tasks/M3.md) with `tools/play.sh res://Transfer.tscn`. The two flight tables are part of the simulation library. The game also supplies the M1 vehicle and port data. The [Atlas terrain trial](atlas.md) has its own data and installation procedure.

## Fly the mission

| Event | Action | Result |
| --- | --- | --- |
| Earth station | Press **U**. | The ship leaves the port at 0.40 m/s. The clock stops at 30 s. |
| Transfer plan | Use **←** and **→**. Wait for the prediction, then press **Enter**. | The ship turns for 90 s and fires the main engines for 160 s. |
| Coast | Press **H** and select **1** to watch Earth recede. Use **5** for magnification. | The controller turns the ship with torque. Press **H** again to face the Moon. |
| 35 h 58 min 30 s | Press **F5**. Press **Enter** for correction or **K** to omit it. | The correction starts at 36 h. The engines deliver 2.5 m/s over 40 s. Use **F9** to repeat the decision. |
| 270 s before arrival | Press **Enter**. Select **4** to see the exhaust. | The ship turns for 90 s, brakes for 90 s and turns towards the port for 90 s. |
| About 15 m from the port | Press **Space**, then hold **Shift + W** for about 3.4 s. Release both keys at 0.17 m/s. | Coast for about 86 s. Use **S** to brake. Keep the offset below 0.25 m. |
| Automatic approach | Press **P** at the approach pause or during manual flight. | The autopilot uses the docking thrusters. **P** returns control to the pilot. A manual command also disengages it. |

**Space** pauses or resumes active flight. **Z** and **X** select the coast rate from ×1 to ×10 000 in factors of ten. Guided maneuvers use up to ×10. The last approach and docked motion use ×1. **F1** opens help and stops the clock. **F2** changes language. **Backspace** starts a new flight. **F6** returns to the Ready screen.

Cameras **1**, **2** and **4** show the cockpit, the port and the chase view. Camera **3** tracks the ship from the active station within 200 km. Camera **5** tracks the Moon or Earth with a variable field of view. The camera changes the projection only. The telescope can point at its target while the ship is still turning.

## Read the plan

The origin is the center of Earth. The display projects the ship path and the motion of the Moon onto the lunar orbit plane at the nominal arrival. The cyan curve shows the ship. The gray arc shows the Moon. The markers follow the same clock at 12-hour intervals. The symbol sizes help identify the bodies. Use the scale bar to measure distances between centers.

**Flight time** starts at release and ends at the approach pause. **Minimum altitude** is the smallest sampled distance from the lunar surface up to that pause. **T +** gives the time of this sample. The distance and relative speed at arrival use the centers of the ship and the lunar station. A 27 m separation leaves a 15 m port gap.

| Flight time | Departure Δv | Correction Δv | Braking Δv |
| --- | ---: | ---: | ---: |
| 70 h 02 min 13 s | 3118.4 m/s | 2.5 m/s | 916.6 m/s |
| 72 h 00 min 00 s | 3114.4 m/s | 2.5 m/s | 901.6 m/s |
| 73 h 57 min 47 s | 3111.3 m/s | 2.5 m/s | 888.2 m/s |

## Motion and data

- **Derived ephemerides.** [The importer](../tools/prepare_m3.py) samples the Moon (301) and Sun (10) relative to Earth (399) from 2027-01-01 00:00:00 TDB through 2027-01-05 00:00:00 TDB. It uses J2000 axes, geometric vectors, metres, seconds and 1,800 s spacing. It also samples the J2000 to IAU body rotations. See [data sources and kernel hashes](../THIRD_PARTY.md#m3-ephemerides).
- **Interpolation.** The library interpolates position with cubic Hermite polynomials and uses the derivative for velocity. It interpolates unit rotations on the short arc and normalizes each result. Sampling outside the four-day interval raises an exception. Flight stops at the last epoch.
- **Generated scenario.** The two stations follow circular orbits at 400 km above Earth and 100 km above the Moon. Both hold their port axes fixed in J2000. The lunar station also inherits the position and velocity of the Moon. The station phases and the three flight times are training choices. The two outer times differ from 72 h by one rounded lunar station period.
- **Generated controls.** [The plan generator](../tools/plan_transfer.py) integrates forward from release and backward from the desired approach. It adjusts the departure and braking vectors until the arcs meet. [The resulting file](../src/Prlx.Simulation/m3-burns.json) contains station geometry, arrival times and three integrated thrust vectors per unit mass for each flight. The client predicts the trajectory from a copy of the live release state and the planned vectors. It assumes correct pointing and all three burns.
- **Flight.** The ship experiences central Earth gravity and the differential acceleration of the Moon and Sun. For each external body the solver subtracts its acceleration at the Earth center. The ship is a test mass. The solver uses spherical gravity and vacuum flight. The rendered clouds and crater relief are generated in body coordinates. The display uses geometric directions and the Sun position for illumination.
- **Drive.** Mass is 10,000 kg. Guided thrust is limited to 200 kN along body Z and 5 kN on each lateral axis. The controller transforms each scheduled acceleration into body axes at the midpoint of the tick and limits the forces there. All rotations use the M1 torque limits. The approach uses 5 kN per axis and the [M1 port limits](../reference/m1.json).
- **Clock.** A tick is 1/120 s. The fourth-order Runge–Kutta solver uses one tick for departure, turns, burns and docking. During coast, it integrates translation in 1 s blocks within the first and last hour, and 5 s blocks between them. The attitude controller uses 0.25 s steps on coast. The same schedule applies at every time scale. A decision discards the remaining time budget of that frame.
- **Failure conditions.** At the braking decision, a range of 200 km or more ends the rendezvous. The limit at the approach pause is 200 m. The surface check uses the two spherical radii. On final approach the first crossing of the port plane triggers a bisection search inside the tick. A rejected contact shows each failed limit. Capture locks the ports and preserves the measured contact record.

## Save and repeat

**F5** replaces `user://m3.json` through a temporary file. The save records the format, scenario and hardware revisions, frame, epoch, vehicle and station identifiers, tick, flight time selection, phase, steering flags, ship state, last command and capture record. The selected plan, tick and phase identify the remaining maneuvers. The ephemeris and station orbits reconstruct the other bodies. The M2 slot is separate.

**F9** validates a new flight before switching to it. A saved decision opens at that decision. A running flight opens paused with the default coast rate. A failed load keeps the current flight. For a repeatable comparison, save at the correction decision. Choose **K**, observe the large station distance, load with **F9**, then press **Enter** for the correction.

## Repeat the checks

The standard tests run offline against the committed data.

```bash
dotnet test Prlx.slnx --filter 'FullyQualifiedName~TransferTests|FullyQualifiedName~LunarSystemTests' --logger 'console;verbosity=detailed'
tools/check.sh --game
```

To regenerate the data, use a separate Python environment. The first command that runs `prepare_m3.py` downloads the [NAIF kernels](https://naif.jpl.nasa.gov/pub/naif/generic_kernels/) and [Horizons vectors](https://ssd-api.jpl.nasa.gov/doc/horizons.html) to `local-data/m3`. Use `--offline` on subsequent runs. The last two scripts regenerate the maneuver inputs and the test reference respectively. Run the tests on the committed reference first. Review each change before accepting a new fixture.

```bash
python3.13 -m venv local-data/m3-tools
local-data/m3-tools/bin/pip install spiceypy==8.4.0 numpy==2.5.5 scipy==1.18.1
local-data/m3-tools/bin/python tools/prepare_m3.py
local-data/m3-tools/bin/python tools/plan_transfer.py
local-data/m3-tools/bin/python tools/check_transfer.py
git diff -- src/Prlx.Simulation/m3-*.json reference/m3-*.json
```

[The independent integration](../tools/check_transfer.py) uses the same release geometry and maneuver commands. It samples SPICE directly during an adaptive DOP853 integration. It writes seven states per flight to [the test fixture](../reference/m3-flight-check.json). Only the tests read these states. See [the measured differences](../STATUS.md#2026-12-25--m3-earth-to-moon).
