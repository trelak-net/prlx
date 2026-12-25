# Prlx.Simulation

This .NET 10 library runs with the standard .NET runtime. It uses double precision and SI units.

Use `Flight.Coast` for one translational step under central gravity. The body position and velocity must use the same inertial frame. Supply the gravitational parameter in m³/s² and the step duration in seconds. See the [60-second circular orbit example](https://github.com/trelak-net/prlx/tree/main/examples/Coast).

Use `Flight.Step` to integrate translation and rotation together. A `Command` specifies force and torque in body axes. The active quaternion rotates body vectors into the inertial frame. The angular velocity uses body axes.

Use `Exercise` to run the [M1 scenario](https://github.com/trelak-net/prlx/blob/main/reference/m1.json). Call `Start()` and submit one command per tick. The crossing tick returns a `Contact` with the measurements before capture or rejection.

Use `new FreeFlight(FreeFlight.Training(scenario))` for the M2 orbit. Supply a body-axis command to `Step` or pass elapsed seconds and the command to `NavigationClock.Advance`. The clock starts paused. Use `FlightForecast.Predict(flight, pulse)` to test a burn on a copy. Call `flight.Schedule(pulse)` to add it to the live queue. Each pulse begins at its first tick and ends before its last tick.

Use `new LunarTransfer(scenario)` with the M1 vehicle and ports for [M3](https://github.com/trelak-net/prlx/blob/main/docs/transfer.md). Call `Release()`, then advance a `TransferClock` until the plan selection. Use `Select(index)` and `await flight.Predict()` to inspect a flight. Call `Confirm()` at departure, correction and braking. The clock stops at each decision and pauses for the manual approach. The attached `THIRD_PARTY.md` identifies the sources of the embedded four-day ephemeris.

For [expeditions](https://github.com/trelak-net/prlx/blob/main/docs/expeditions.md), use `Observatory.Record` for a 120 Hz light curve. Call `Spacewalk.Step`, `LunarLanding.Step` or `Voyage.Step` once per tick for the active flight. The suit and the unattended ship advance together. The lander samples the triangles from `LandingSite.Height`.

A `Voyage` starts in Mars space. Call `Guide(true)` and step until `Ready`. Use `Scan()` at each of the two observation points. Call `Inspect()` at the contact, then `Toggle()` to connect. Use `Launch()` to release a probe. Step until `Testing` clears. Call `Depart()` and step until `Flying` clears. Use `Reverse()` during transit. The ship state belongs to `CurrentId`. Use `Passage.Map` for a second view at the same tick. Supply angular velocities in body axes.

Use `Voyage.Save(path)` and `Voyage.Load(path)` for the whole investigation. Use `Network.Generate(id, seed)` to reproduce a site. See the included credits for catalog versions and numerical conventions.

See the [flight model](https://github.com/trelak-net/prlx/blob/main/docs/02-flight-model.md) for units, frame conventions and port geometry. Keep the included MIT license with copies or substantial portions of the library.
