// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

/// <summary>Generated still atmosphere for the Mars flight trial, SI units.</summary>
public static class Atmosphere
{
    public const double RotationRate = 7.088e-5, SurfaceDensity = .020, ScaleHeight = 11000;
    // Generated shield design and limits. Sutton-Graves convective estimate in W/m².
    public const double PressureLimit = 15000, FluxLimit = 750000, NoseRadius = 2;
    public static double HeatFlux(double height, double speed) =>
        1.9027e-4 * Math.Sqrt(Density(height) / NoseRadius) * Math.Pow(Math.Abs(speed), 3);
    public static double Density(double height) => SurfaceDensity * Math.Exp(-Math.Max(0, height) / ScaleHeight);
    public static Vec3 Drag(double height, Vec3 airVelocity, double mass, out double pressure)
    {
        pressure = .5 * Density(height) * airVelocity.Dot(airVelocity);
        // Generated effective drag area of 12 square metres.
        return pressure > 0 ? airVelocity.Unit() * (-12 * pressure / mass) : default;
    }

    public static Vec3 Sample(Body ship, double t, double mass, out double pressure) =>
        Sample(ship, t, mass, out pressure, out _);

    public static Vec3 Sample(Body ship, double t, double mass, out double pressure, out double heatFlux)
    {
        var site = World.Host(World.Mars);
        var center = World.Center(site, t);
        Vec3 radius = ship.Position - center.Position;
        double height = radius.Length - site.Radius;
        pressure = heatFlux = 0;
        if (height > 180000) return default;
        Vec3 v = ship.Velocity - center.Velocity - TransferPlan.Pole.Cross(radius) * RotationRate;
        heatFlux = HeatFlux(height, v.Length);
        return Drag(height, v, mass, out pressure);
    }
}
