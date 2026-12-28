// SPDX-License-Identifier: MIT
using Xunit;

namespace Prlx.Simulation.Tests;

public class EntryTests
{
    [Theory]
    [InlineData(44000, 5000, 4578.91, 321878.05, false)]
    [InlineData(44000, 7000, 8974.66, 883233.38, true)]
    [InlineData(33000, 5000, 12446.77, 530687.19, false)]
    public void MarsLoadsInRotatingAir(double height, double speed, double pressure, double flux, bool unsafeEntry)
    {
        const double t = 770000;
        var site = World.Host(World.Mars);
        var center = World.Center(site, t);
        var offset = Vec3.Right * (site.Radius + height);
        var air = TransferPlan.Pole.Cross(offset) * Atmosphere.RotationRate;
        var craft = center with { Position = center.Position + offset, Velocity = center.Velocity + air - Vec3.Right * speed };
        var drag = Atmosphere.Sample(craft, t, 30000, out double p, out double heat);
        Assert.InRange(Math.Abs(pressure - p), 0, .01);
        Assert.InRange(Math.Abs(flux - heat), 0, .02);
        Assert.Equal(unsafeEntry, heat > Atmosphere.FluxLimit);
        Assert.True(drag.X > 0 && p < Atmosphere.PressureLimit);
    }

    [Fact]
    public void SweptTransitFindsAContactBetweenSamples()
    {
        Body At(double x, double y) => new(new(x, y, 0), new(10, 0, 0), Rotation.Identity, default);
        var arc = new Arc(StationLeg.Transfer, 0, 1200, At(-50, 0), At(50, 0));
        Body Moving(double t) => new(new(0, t - 5, 0), Vec3.Up, Rotation.Identity, default);
        Assert.True(arc.Intersects(0, 1200, 120, Moving, 1));
        Assert.False(arc.Intersects(0, 500, 120, Moving, 1));
    }

    [Theory]
    [InlineData("primary/luna", OrbitKind.Polar)]
    [InlineData("primary/mars", OrbitKind.High)]
    [InlineData("sat/mars-II", OrbitKind.Retrograde)]
    public void IndependentlyPropagateCapturedOrbit(string id, OrbitKind kind)
    {
        var orbit = new CatalogOrbit(id, kind) { RaiseSteps = 1 };
        var host = BodyCatalog.Get(id);
        const double epoch = 450000;
        Vec3 x = orbit.At(epoch).Position - host.Center(epoch).Position;
        Vec3 v = orbit.At(epoch).Velocity - host.Center(epoch).Velocity;
        // Velocity Verlet, no orbital elements or phase updates in the integration.
        Vec3 Accel(Vec3 r) => -r * (host.GM / Math.Pow(r.Length, 3));
        double dt = Math.Min(orbit.Period * .25, 86400) / 32768;
        for (int i = 0; i < 32768; i++)
        {
            v += Accel(x) * (.5 * dt);
            x += v * dt;
            v += Accel(x) * (.5 * dt);
        }
        double end = epoch + dt * 32768;
        Assert.InRange((orbit.At(end).Position - host.Center(end).Position - x).Length, 0, .05);
        Assert.InRange((orbit.At(end).Velocity - host.Center(end).Velocity - v).Length, 0, .0001);
    }
}
