// SPDX-License-Identifier: MIT
using System.Text.Json;
using Xunit;

namespace Prlx.Simulation.Tests;

public class FieldTests
{
    private static readonly Scenario Basis = Scenario.Read(JsonSerializer.Deserialize<JsonElement>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "m1.json"))));

    private static FlightSession Reload(FlightSession f)
    {
        string file = Path.GetTempFileName();
        try
        {
            f.Save(file);
            var copy = FlightSession.Load(Basis, file);
            Assert.Equal(f.Current, copy.Current);
            Assert.Equal(f.Lock, copy.Lock);
            Assert.Equal(f.Pilot, copy.Pilot);
            Assert.False(copy.HasChanges);
            return copy;
        }
        finally { File.Delete(file); }
    }

    private static void Work(FlightSession f, int seconds = 140)
    {
        for (int i = 0; i < f.Rate * seconds && !f.ReadyForTask; i++) f.Advance(100000);
        Assert.True(f.ReadyForTask, $"{f.Lock} {f.Pilot.Position}, target {f.TaskPoint} at {f.TaskDistance} m");
    }

    [Theory]
    [InlineData(HullType.Kepler)]
    [InlineData(HullType.Polaris)]
    [InlineData(HullType.Manta)]
    [InlineData(HullType.Gemini)]
    public void DriftAndReboardMovingShip(HullType hull)
    {
        var f = new FlightSession(Basis, hull);
        Assert.True(f.Release());
        f.Advance(10000);
        for (int i = 0; i < f.Rate * 5; i++) f.Step();
        var ship = f.CopyForPlanning();
        Assert.True(f.Airlock());
        Assert.Equal(LockStep.Vent, f.Lock);
        Assert.False(f.CanNavigate);
        var velocity = f.Ship.Velocity + f.Ship.Attitude.Apply(f.Ship.Omega.Cross(f.HatchPoint));
        Assert.Equal(velocity, f.InertialPilot.Velocity);
        for (int i = 0; i < 13 * f.Rate; i++)
        {
            f.Step(i < 7 * f.Rate ? Spacewalk.Pack.Input(-Vec3.Right, default, false) : default);
            ship.Step();
            Assert.Equal(ship.Ship, f.Ship);
            if (i == f.Rate) f = Reload(f);
        }
        Assert.False(f.Assist);
        Assert.True((f.Pilot.Position - f.HatchPoint).Length > 9);
        f = Reload(f);
        Assert.True(f.ReturnToHatch());
        Work(f);
        Assert.Equal(LockStep.Board, f.Lock);
        Assert.Equal(0, f.OuterDoor);
        Assert.True(Reload(f).Airlock());
    }
}
