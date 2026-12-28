# Flight model

## Model boundaries

Use classical mechanics for the intended orbital speeds. Unlimited energy, constant powered-flight mass and gate transit are deliberate fictional assumptions. The propulsion model has finite acceleration. Record the valid speed range before enabling arbitrary long continuous burns. Use gates for interstellar travel.

## Conventions

| Quantity | Representation |
| --- | --- |
| Position, velocity, acceleration | Right-handed XYZ, `double` in m, m/s and m/s². Identify the frame and epoch explicitly. |
| Time | M1 uses an integer `long` tick and 120 ticks per second from a synthetic epoch. Use seconds for physical calculations. |
| Force and inertia | Mass in kg, force in N, torque in N·m, principal moments about the center of mass in kg·m². |
| Attitude | Active body-to-world quaternion serialized as `[x,y,z,w]`. Identity is `[0,0,0,1]`. Angular velocity in body axes in rad/s. Degrees only for labeled limits and display. |
| M1 axes | Body right +X, up +Y, forward −Z. Earth is stationary at the origin. Station radius initially points +X and velocity +Y. Its orbit lies in XY and its orientation is held inertially fixed. |
| View | Subtract the local origin and rotate in double precision before converting to renderer coordinates. One nearby world unit equals one metre. |

Represent a galactic location using a system ID and a local state. Subtract positions in a common frame at the same time. Neither standard Godot vectors nor `System.Numerics.Vector3` are suitable for storing the canonical orbital state in this design. A small three-double type is enough.

## M1 dynamics

Use [m1.json](../reference/m1.json). Treat Earth as spherical with no atmosphere. Earth GM comes from [JPL DE440](https://ssd.jpl.nasa.gov/astro_par.html) and equatorial radius from [JPL physical parameters](https://ssd.jpl.nasa.gov/planets/phys_par.html). This controlled case isolates integration errors.

- `μ = 398600435507000 m³/s²`, `R = 6378136.6 m`, `r = R + 400000 m`.
- `v = √(μ/r) ≈ 7668.558341 m/s`, `T = 2πr/v ≈ 5553.624 s`.
- With `n = v/r` the station position is `r (cos nt, sin nt, 0)` and velocity is `v (−sin nt, cos nt, 0)`. This gives an independent circular benchmark.
- A free vehicle obeys `a = −μp/|p|³ + Q(F_body)/m`. Let `Q(x)` rotate a body vector into the world. Releasing controls sets pilot thrust to zero. Gravity continues.
- A suitable initial integrator is velocity Verlet. Kick for half a step, drift, recompute gravity, then finish the kick. Use a consistent midpoint attitude for body thrust over a rotating step. Resolve a contact inside the step before committing its end state.
- Integrate `I dω/dt = τ − ω × (Iω)` in body principal axes. Compose the local rotation from midpoint angular velocity and normalize the quaternion. Torque-free motion conserves angular momentum. Components of body angular velocity can vary for asymmetric inertia.
- Clamp each commanded force and torque axis to its fixture limit. Independent axes are a training simplification. A later thruster allocator can use `τ = offset × force` and actual nozzle capacity.

## Orbital attitude in the main game

The center of mass follows the orbit. A station makes one turn per revolution to keep its −Y axis toward the host center. Its angular velocity in inertial axes is `Ω = (r × v) / |r|²`, with position and velocity relative to the host. The arrays and habitat wheel have separate animations. On a circular catalog orbit the ship maintains a fixed radius and attitude relative to the local orbital frame. The ground below can change.

After manual release the ship inherits the angular velocity of the port. Gravity acts at the center of mass for translation. For rotation the simulation uses the first-order [gravity gradient](https://ntrs.nasa.gov/api/citations/20240009554/downloads/Space%20Attitude%20Development%20Control.pdf#page=87) of a spherical source. With the radial unit vector `n` in ship axes and principal inertia matrix `I`, the torque in N·m is `(3μ/|r|³) (n × (I n))`. The [hull profiles](../src/Prlx.Simulation/Fleet.cs) estimate inertia from mass and the dimensions of a uniform box. This torque vanishes on a principal axis. It can turn a tilted ship. The free ship can oscillate about the local vertical.

During a local Earth flight the simulation uses Earth's field. During the final approach in translating station axes it uses the host gradient for the acceleration difference across the separation and for the torque on the ship. The powered route sums torque from the same sources that supply gravity. Guidance subtracts the external torque from the required total before it checks actuator limits. [StationFrameTests](../tests/Prlx.Simulation.Tests/StationFrameTests.cs) compare the torque with direct forces on six masses and check angular momentum after release.

## Manual flight assistance

The [manual controller](../src/Prlx.Simulation/ManualFlight.cs) uses the nearest available station within 20 km of its center. It subtracts the station velocity and the velocity from station rotation at the ship's center of mass. It also subtracts station spin in ship axes. The port reservation and camera stay independent of this reference.

Beyond this range the reference falls freely with the ship and its axes stay fixed relative to the ecliptic. A canceled transfer starts with zero drift in this frame. When leaving a station area, the controller carries the last relative velocity into free flight. It integrates the velocity change from thrust using the attitude at the middle of each tick. Gravity acts on the orbit throughout the maneuver.

**B** brakes drift and spin until they fall below 0.00001 m/s and 0.0000001 rad/s. **Shift+B** applies the same control to each idle axis continuously. The controller compensates for gravity-gradient torque and gyroscopic coupling. Each tick uses the hull's force and torque limits. A save retains the mode and drift. Loading starts with released keys.

When forward or reverse thrust opposes longitudinal motion, the controller limits the last braking impulse using the predicted longitudinal speed. It holds that component at zero for 240 ticks at 120 Hz, within thrust limits. A second press of the same key while the display reads zero starts thrust in the requested direction. The [manual flight tests](../tests/Prlx.Simulation.Tests/ManualFlightTests.cs) cover both directions, simultaneous steering and control transfer to docking guidance.

## Frames and contact

Changing the selected reference changes readouts. For origin `o`, world basis `B` and world angular velocity `Ω`, use `r_local = Bᵀ(p − o)` and `v_local = Bᵀ(v − v_o − Ω × (p − o))`. The physical integration frame stays inertial in M1.

For each body find the port point `P = p + Q(offset)` and velocity `V = v + Q(ω) × Q(offset)`. Let `n` and `u` be the station port's outward normal and up vector in world coordinates. Set `d = P_ship − P_station` and `w = V_ship − V_station − Ω_station × d`. In M1 the last term is zero.

| Measurement | Definition |
| --- | --- |
| Gap | `s = d · n`, positive on approach. |
| Lateral miss | `norm(d − s n)`. For signed HUD components use station port right and up. |
| Closing speed | `c = −w · n`. Positive toward the fixed-orientation plane in M1. |
| Lateral speed | `norm(w + c n)`. The components use the moving port axes. |
| Axis error | Angle between ship normal and `−n`. Clamp the dot product before taking arccosine. |
| Roll error | Shortest angle between up vectors projected onto the station port plane. Reject degenerate projections. |
| Relative angular speed | Norm of the difference of angular velocities in the same frame. |

Detect `s0 > 0` and `s1 ≤ 0`. Find the crossing within the step. For constant orientation use `fraction = s0/(s0 − s1)`. With rotation refine the root on interpolated poses. Evaluate every threshold at that same instant. Record measurements before latching. Closing speed must be strictly positive. Maximum limits are inclusive. No magnetic capture from a distance.

A successful latch stores a rigid relative pose with the correct velocity. The station follows its prescribed orbit without recoil in M1. On release the ship inherits rigid motion at its center of mass plus the specified outward speed along `+n`. Arm capture again after the gap exceeds 1 m.

## Route changes in flight

[Manual release](../src/Prlx.Simulation/FlightSession.cs) uses the occupied berth. The six-second coupling cycle on the current hulls ends at a gap of 0.12 m. The velocity includes port rotation and the outward release speed. A diversion starts at the current simulation tick and preserves the full ship state. Only a docked start adds a release impulse.

The [planner](../src/Prlx.Simulation/TravelPlan.cs) checks a private copy. Close to a port, the ship first clears the approach corridor. During cruise the initial velocity enters the new transfer curve. Long transfers allow additional braking time and check thrust, torque, clearance and arrival geometry. Approval replaces guidance. Discarding a draft leaves the reservation and return schedule in place.

[Cancellation](../src/Prlx.Simulation/Coasting.cs) clears the route, reservation and return schedule. At up to 2 km from the reference port, the ship uses the local contact solver. Beyond that distance, each free flight step samples the same gravity field as a powered flight at the midpoint of the step. The pilot can apply thrust and torque or plan another transfer.

## Manual transfer and surface contact

[Manual route control](../src/Prlx.Simulation/ManualRoute.cs) suspends the approved burn schedule. A step lasts 1/120 s. The integrator samples gravity, gravity gradient and atmospheric drag at the midpoint. The vector thrust limit is 48 m/s². Below 500 m the keyboard requests 8 m/s² per axis for landing. The ship keeps its torque limits. At 60 m from the target port the station solver uses relative coordinates and docking thrusters. The existing contact limits apply.

To resume, guidance fits a new arc from the actual pose, velocity and spin. It checks clearance, force, torque and dynamic pressure before it commits the arc. After a missed encounter it can retime rendezvous, plan a new transfer or target a later touchdown. A failed check leaves manual control active. The save records the manual state separately from the waypoint times.

[Ground contact](../src/Prlx.Simulation/SurfaceContact.cs) uses four generated support points. The height is the lower hull bound. The offsets on each horizontal axis are ±28% of the hull span. The lowest clearance uses the local triangle height under each point. The regional height includes curvature. The contact calculation uses it once. The fallback mesh extends 384 m from the center on each axis. A build with the regional terrain data uses the 64 km mesh. Contact requires a 25 m margin inside the grid to keep the hull and exit on the terrain.

Both flight modes check the [same limits](../README.md#follow-a-landing-on-the-moon-or-mars) against the rotating ground. Manual contact stores a local pose. The ship, ramp, walk and ascent use this pose after time acceleration and reload.

## Mars entry loads

[Atmosphere](../src/Prlx.Simulation/Atmosphere.cs) samples air below or at 180 km. It subtracts the velocity of the rotating air from ship velocity relative to Mars. The generated atmosphere uses a surface density of 0.020 kg/m³, an 11 km scale height and an effective drag area of 12 m². Dynamic pressure is half the density times the square of the relative speed.

The Sutton–Graves estimate uses the [Mars coefficient from NASA, page 4](https://ntrs.nasa.gov/api/citations/20060004824/downloads/20060004824.pdf#page=4). Heat flux in W/m² is `1.9027e-4 × sqrt(density / nose radius) × speed³`. The simulation assumes a 2 m nose radius for each ship. The generated design limits are 15 kPa and 750 kW/m². The planner rejects an arc above either limit. The gauges display instantaneous loads.

## Phobos reference check

[EphemerisTests](../tests/Prlx.Simulation.Tests/EntryTests.cs) compares positions in the Mars-centered inertial frame at 721 points, 240 s apart, starting at the MAR099 data epoch of 2027-01-01 TDB. This test measures the 48 h model error at the reference epoch. The displayed story calendar runs separately.

The session uses a circular orbit at the initial radius for Phobos and the nearby station. The maximum difference from the reference is 6,120.51 km. A diagnostic velocity Verlet integration with both initial vectors and a 5 s step reduces the maximum to 301.54 km. It uses Mars gravity alone. The shared circular track keeps the port pose consistent with existing saves.

## Clock and prediction

Use an accumulator, fixed steps and tick-addressed inputs. Interpolate rendering between consecutive states. Do not decide a collision from rendered frames. Pausing discards incoming wall time. Under load slow simulated progress and report it rather than silently skipping physics.

From M2 onward, prediction runs on a private copy of state and planned commands. It consumes no live ticks, inputs or random numbers. Compare predicted and flown coordinates for matching burns. The expression `v²/(2a)` describes straight-line constant deceleration. Orbital encounters require both objects' trajectories and a finite burn.

Add large time multipliers in stages. Propagate safe coasts analytically or use error-controlled integration. Bound the interval by upcoming events and search for closest approach inside it. Resume high resolution before a burn, collision, docking or transit. Multiplying the physics step by 100,000 is unsafe for contact detection.

## Instrument deployment

**Planned for M20.** Resolve the state at release in one inertial frame. Let `r` be the vector from the carrier center of mass to the device center, rotated into that frame. Let `Ω` be the carrier angular velocity in the same frame.

- A mounted instrument follows the moving attachment point and its orientation. For a surface site, use body-fixed coordinates and the body's rotation.
- A free instrument starts at `p + r` with velocity `v + Ω × r + Δv`. Derive its initial attitude and angular rate from the mount. Record the separation impulse, its direction and the resulting `Δv`. Propagate its own trajectory from release.
- Check the swept volume during release, unfolding and retrieval against the ship, station, adjacent hardware and exhaust. Reject an unsafe maneuver and explain the limiting clearance.
- Limit probe thrusters to attitude control, separation, trim and station keeping. Require a carrier for major relocation, including an interplanetary transfer. Check recovery against the device state at interception.

## Radio propagation

**Atlas A.** The [image receiver](../src/Prlx.Simulation/ImageReceiver.cs) uses the flight clock and a spherical wave at `c = 299,792,458 m/s`. Press **Alt+3** to request one Earth image. The ship sends the command from its current position. The moving Atlas camera receives the command, slews for two seconds and exposes for one second. The image retains the Earth-centered camera position and attitude at the end of exposure.

The station processes the image for one more second. At transmission, the receiver calculates a new station position. Each signal uses Sun-centered J2000 coordinates. Subtract the Earth-to-Sun vector at the time of each endpoint from its Earth-centered position. This accounts for Earth's motion during the signal delay.

The receiver selects the first flight tick on or inside the wavefront. When one simulation step crosses reception, it samples the ship's trajectory on copies of the flight state. The [Mars tests](../tests/Prlx.Simulation.Tests/ImageReceiverTests.cs) check the preceding tick and the arrival tick on both legs.

**M18 model.** Assume synchronized clocks, negligible serialization time, no bandwidth limits and radio delivery through intervening bodies. Radio occultation remains open. Check optical visibility separately at exposure.

At emission time `t0`, store the transmitter position. Find the earliest `t1 ≥ t0` that satisfies

```text
norm(receiver(t1) − sender(t0)) = c (t1 − t0)
```

Use the same inertial origin and axes at both epochs. When inputs use an Earth-centered frame, account for the motion of the origin between epochs. A maneuver by the sender leaves the emitted wave centered at the original position. Recompute pending intersections when a receiver changes course. The planner uses forecast motion. Actual reception depends on the flown trajectory.

Solve each acknowledgment, cancellation and data return separately. Start a reply at the remote transmitter's position and time when the reply leaves. Check [fixed and moving cases](10-field-science.md#light-time-checks) independently. Keep [target light time](04-sky-and-gates.md#apparent-directions-and-parallax) separate from the radio path. The ordinary model applies within one system. Communication across a connection remains open.

## Later astronomical dynamics

Sample geometric states of gravitating bodies at a common epoch and orientation using local ephemerides. In barycentric inertial coordinates sum `μ_i (p_i − p)/|p_i − p|³`. If using a translating origin, subtract its acceleration. Count either separate masses or their appropriate aggregate. Counting both Earth and Moon plus their barycenter double-counts mass. Do not integrate ephemeris-driven bodies a second time.

Spacecraft are test masses in this approximation. Convert civil dates using validated time data. Keep M1 available as a two-body regression scenario when adding lunar influences. See [astronomy and transit](04-sky-and-gates.md).
