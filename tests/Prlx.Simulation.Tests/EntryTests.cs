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

public class PassageClearanceTests
{
    [Fact]
    public void MovingExitAndRotatingBox()
    {
        Assert.True(PassageClearance.Intersects(new(980, 0, 40), new(-980, 0, 40), 6, 188));
        Assert.False(PassageClearance.Intersects(new(980, 0, 340), new(-980, 0, 340), 6, 188));
        Assert.False(PassageClearance.Intersects(new(950, 0, 10), new(940, 0, 12), 6, 188));
        foreach (var type in new[] { HullType.Kepler, HullType.Polaris, HullType.Manta, HullType.Gemini })
        {
            var hull = HullProfile.For(type);
            for (int i = 0; i < 360; i++)
            {
                var pose = Rotation.FromRadians(Vec3.Up * (i * Frames.Degrees));
                Assert.True(PassageClearance.Margin(hull, default, pose) > 0);
                Assert.True(PassageClearance.Margin(hull, Vec3.Right * 900, pose) < 0);
            }
        }
    }

}

public class EphemerisTests
{
    [Fact]
    public void ComparePhobosWithMar099()
    {
        double maximum = 0, propagated = 0;
        var seed = MarsSystem.At(0).Phobos;
        Vec3 x = seed.Position, v = seed.Velocity;
        static Vec3 Gravity(Vec3 r) => -r * (MarsSystem.GM / Math.Pow(r.Length, 3));
        var mars = World.Host(World.Mars);
        for (int time = 0; time <= MarsSystem.Duration; time += 240)
        {
            // Compare both approximations to the same samples. Use the full
            // seed velocity for the independent two-body integration.
            if (time > 0)
                for (int j = 0; j < 48; j++)
                {
                    v += Gravity(x) * 2.5;
                    x += v * 5;
                    v += Gravity(x) * 2.5;
                }
            propagated = Math.Max(propagated, (MarsSystem.At(time).Phobos.Position - x).Length);
            var model = World.PhobosAt(time).Position - World.Center(mars, time).Position;
            double error = (MarsSystem.At(time).Phobos.Position - model).Length;
            if (time == 0) Assert.InRange(error, 0, .001);
            maximum = Math.Max(maximum, error);
        }
        // Baseline error ceilings in metres over the two-day reference window.
        Assert.InRange(maximum, 0, 6120510);
        Assert.InRange(propagated, 0, 301542);
    }
}
