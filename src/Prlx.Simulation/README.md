# Prlx.Simulation

This .NET 10 library runs with the standard .NET runtime. It uses double precision and SI units.

Use `Flight.Coast` for one translational step under central gravity. The body position and velocity must use the same inertial frame. Supply the gravitational parameter in m³/s² and the step duration in seconds. See the [60-second circular orbit example](https://github.com/trelak-net/prlx/tree/main/examples/Coast).

Use `Flight.Step` to integrate translation and rotation together. A `Command` specifies force and torque in body axes. The active quaternion rotates body vectors into the inertial frame. The angular velocity uses body axes.

Use `Exercise` to run the [M1 scenario](https://github.com/trelak-net/prlx/blob/main/reference/m1.json). Call `Start()` and submit one command per tick. The crossing tick returns a `Contact` with the measurements before capture or rejection.

See the [flight model](https://github.com/trelak-net/prlx/blob/main/docs/02-flight-model.md) for units, frame conventions and port geometry. Keep the included MIT license with copies or substantial portions of the library.
