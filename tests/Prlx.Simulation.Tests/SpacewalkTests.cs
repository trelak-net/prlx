// SPDX-License-Identifier: MIT
using Xunit;
namespace Prlx.Simulation.Tests;

public class SpacewalkTests
{
    [Fact]
    public void RotatingHatchAndRoundTrip()
    {
        var eva = new Spacewalk(TransferTests.Basis.Craft);
        var ship = eva.Ship;
        Assert.True(eva.Airlock());
        var relative = ship.Attitude.Inverse.Apply(eva.Suit.Velocity - ship.Velocity);
        Assert.InRange((relative - ship.Omega.Cross(Spacewalk.Hatch)).Length, 0, 1e-10);
        Assert.False(eva.Inspect());
        eva.Guide();
        for (int i = 0; i < 2400 && !eva.Ready; i++)
        {
            ship = Flight.Step(ship, eva.Vehicle, default, LunarSystem.EarthGM, 1.0 / 120);
            eva.Step();
            Assert.Equal(ship, eva.Ship);
        }
        Assert.False(eva.Airlock());
        Assert.True(eva.Inspect());
        eva.Guide();
        for (int i = 0; i < 2400 && !eva.Ready; i++) eva.Step();
        Assert.Equal(0, eva.Bumps);
        Assert.True(eva.Airlock());
        Assert.True(eva.Complete);
    }

    [Fact]
    public void ManualTakeoverAndRecovery()
    {
        var eva = new Spacewalk(TransferTests.Basis.Craft);
        eva.Airlock();
        eva.Guide();
        eva.Step(Spacewalk.Pack.Input(Vec3.Back, default, false));
        Assert.False(eva.Guided);
        for (int i = 0; i < 80; i++) eva.Step(Spacewalk.Pack.Input(Vec3.Back, default, false));
        Assert.False(eva.Airlock());
        var path = Path.GetTempFileName();
        try
        {
            eva.Guide();
            eva.Save(path);
            var copy = Spacewalk.Load(eva.Vehicle, path);
            for (int i = 0; i < 600; i++) { copy.Step(); eva.Step(); }
            Assert.Equal(copy.Suit, eva.Suit);
            Assert.Equal(copy.Ship, eva.Ship);
        }
        finally { File.Delete(path); }
    }
}
