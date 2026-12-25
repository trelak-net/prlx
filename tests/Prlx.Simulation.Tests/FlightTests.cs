// SPDX-License-Identifier: MIT
using Xunit;

namespace Prlx.Simulation.Tests;

public class FlightTests
{
    private static readonly Craft Ship = new(10000, new(60000, 60000, 30000),
        new(5000, 5000, 5000), new(3000, 3000, 1500), 0.1);
    private static readonly Body Rest = new(default, default, Rotation.Identity, default);

    [Fact]
    public void ReversingTheNoseDoesNotReverseMomentum()
    {
        Body body = Flight.Step(Rest, Ship, new(-Vec3.Back * 9999, default), 0, 1);
        Assert.Equal(-Vec3.Back * 0.5, body.Velocity);
        body = body with { Omega = Vec3.Up * Math.PI };
        for (int tick = 0; tick < 120; tick++)
            body = Flight.Step(body, Ship, default, 0, 1.0 / 120);
        Assert.Equal(-Vec3.Back * 0.5, body.Velocity);
        Assert.Equal(Vec3.Up * Math.PI, body.Omega);
        Assert.True((body.Attitude.Apply(-Vec3.Back) - Vec3.Back).Length < 1e-12);
    }

    [Fact]
    public void ThrustUsesMidpointAttitudeAndTorqueIsLimited()
    {
        var turn = Rest with { Omega = Vec3.Up * Math.PI };
        Body end = Flight.Step(turn, Ship, new(-Vec3.Back * 5000, Vec3.Up * 9000), 0, 1);
        Assert.Equal(Math.PI + 0.05, end.Omega.Y, 12);
        Assert.Equal(0.5, end.Velocity.Length, 12);
        Assert.Equal(0.5 * Math.Sin(0.0125), end.Velocity.Z, 12);
        Assert.True(end.Velocity.X < 0);
        Assert.Equal(new Command(Vec3.Right * 500, Vec3.Back * 150),
            Ship.Input(Vec3.Right, Vec3.Back, true));
    }

    [Fact]
    public void FreeAsymmetricSpinConservesWorldAngularMomentum()
    {
        Craft craft = Ship with { Inertia = new(3, 4, 5) };
        Body body = Rest with { Omega = new(0.12, -0.3, 0.21) };
        Vec3 initial = craft.Inertia * body.Omega;
        for (int i = 0; i < 1200; i++)
            body = Flight.Step(body, craft, default, 0, 1.0 / 120);
        Assert.True((body.Attitude.Apply(craft.Inertia * body.Omega) - initial).Length < 2e-6);
        Assert.Equal(1, body.Attitude.Norm, 13);
    }
}
