// SPDX-License-Identifier: MIT
using Prlx.Simulation;

const double mu = 398600435507000;
const double radius = 6778136.6;
const int rate = 120;
const int steps = 60 * rate;
var orbit = new Body(new Vec3(radius, 0, 0), new Vec3(0, Math.Sqrt(mu / radius), 0),
    Rotation.Identity, default);

for (int tick = 0; tick < steps; tick++)
    orbit = Flight.Coast(orbit, mu, 1.0 / rate);

Console.WriteLine(FormattableString.Invariant(
    $"t = {steps / (double)rate} s, radius = {orbit.Position.Length:F6} m, speed = {orbit.Velocity.Length:F6} m/s"));
return Math.Abs(orbit.Position.Length - radius) <= 0.02 ? 0 : 1;
