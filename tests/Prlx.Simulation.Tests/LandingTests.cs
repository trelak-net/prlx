// SPDX-License-Identifier: MIT
using Xunit;
using Xunit.Abstractions;
namespace Prlx.Simulation.Tests;

public class LandingTests(ITestOutputHelper log)
{
    private LunarLanding Descend()
    {
        var lander = new LunarLanding();
        lander.Begin();
        for (int i = 0; i < 36000; i++)
        {
            lander.Step();
            Assert.InRange(lander.Thrust, 0, 180000.000001);
        }
        log.WriteLine($"Handover {lander.Gap} m, {lander.Climb} and {lander.Horizontal} m/s");
        Assert.Equal(LandingStage.Final, lander.Stage);
        Assert.InRange(lander.Gap, 29.9, 30.1);
        return lander;
    }

    [Fact]
    public void TouchWalkAndOrbit()
    {
        var flight = Descend();
        flight.Assist();
        for (int i = 0; i < 4000 && !flight.OnGround; i++) flight.Step();
        log.WriteLine($"Contact {flight.ContactSpeed} m/s clearance {flight.Gap} m at {flight.ContactTime} s");
        Assert.Equal(LandingStage.Landed, flight.Stage);
        Assert.InRange(Math.Abs(flight.Gap), 0, 1e-6);
        Assert.True(flight.Airlock());
        for (int i = 0; i < 550; i++) flight.Step(Vec3.Right);
        Assert.False(flight.Airlock());
        Assert.True(flight.Sample());
        for (int i = 0; i < 620; i++) flight.Step(-Vec3.Right);
        Assert.True(flight.Airlock());
        flight.Begin();
        for (int i = 0; i < 36000; i++) flight.Step();
        Assert.Equal(LandingStage.Returned, flight.Stage);
        double velocity = flight.Ship.Velocity.Length;
        log.WriteLine($"Return altitude {flight.Altitude}, velocity {velocity}, climb {flight.Climb}");
        Assert.InRange(Math.Abs(flight.Altitude - LunarLanding.OrbitHeight), 0, .1);
        Assert.InRange(Math.Abs(flight.Climb), 0, .05);
        Assert.InRange(Math.Abs(velocity - Math.Sqrt(LunarSystem.MoonGM / flight.Ship.Position.Length)), 0, .05);
    }

    [Fact]
    public void CollisionAndRecovery()
    {
        var flight = Descend();
        string path = Path.GetTempFileName();
        try
        {
            flight.Save(path);
            var copy = LunarLanding.Load(path);
            for (int i = 0; i < 900; i++) { flight.Step(-Vec3.Up); copy.Step(-Vec3.Up); }
            Assert.Equal(LandingStage.HardLanding, flight.Stage);
            Assert.Equal(copy.Ship, flight.Ship);
            Assert.True(flight.ContactSpeed > 1.5);
            Assert.InRange(Math.Abs(flight.Gap), 0, 1e-6);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void TerrainUsesSharedTriangleEdges()
    {
        const double a = 81, b = 60;
        Assert.Equal(.5 * (LandingSite.Node(a + 3, b) + LandingSite.Node(a, b + 3)), LandingSite.Height(a + 1.5, b + 1.5), 12);
        Assert.Equal(LandingSite.Node(a, b), LandingSite.Height(a, b));
    }
}
