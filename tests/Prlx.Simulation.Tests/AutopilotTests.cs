// SPDX-License-Identifier: MIT
using System.Text.Json;
using Xunit;

namespace Prlx.Simulation.Tests;

public class AutopilotTests
{
    private static readonly Scenario Case = Scenario.Read(JsonSerializer.Deserialize<JsonElement>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "m1.json"))));

    private static Contact Dock(Exercise e)
    {
        long end = e.Tick + 150 * e.Scenario.Rate;
        while (e.Tick < end && e.Mode == Mode.Approach)
        {
            e.Step(default);
            Assert.Equal(e.LastCommand.Force, e.LastCommand.Force.Clamp(e.Scenario.Craft.ForceLimit));
            Assert.Equal(e.LastCommand.Torque, e.LastCommand.Torque.Clamp(e.Scenario.Craft.TorqueLimit));
        }
        Assert.Equal(Mode.Docked, e.Mode);
        Assert.False(e.Autopilot);
        Assert.Equal(default, e.LastCommand);
        return e.LastContact!.Value;
    }

    [Fact]
    public void StartsFromReadyAndDocksWithoutReplayCommands()
    {
        var e = new Exercise(Case);
        Assert.False(e.Autopilot);
        e.ToggleAutopilot();
        Assert.Equal(Mode.Approach, e.Mode);
        Assert.Equal(DockingPhase.Aligning, e.Guidance);
        Assert.Equal(0, e.Tick);
        e.Step(default);
        Assert.Equal(-Case.Craft.ForceLimit.X, e.LastCommand.Force.X);
        Contact contact = Dock(e);
        Assert.InRange(contact.Seconds, 99, 101);
        Assert.InRange(contact.Readings.Lateral, 0, 0.001);
        Assert.InRange(contact.Readings.Closing, 0.199, 0.201);
        e.ToggleAutopilot();
        Assert.False(e.Autopilot);
        Assert.Equal(Mode.Docked, e.Mode);
    }

    [Fact]
    public void CorrectsDriftSpinAndOverspeedAfterManualFlight()
    {
        var e = new Exercise(Case);
        e.Start();
        Command input = Case.Craft.Input(new(1, -1, -1), new(1, 1, -1), false);
        for (int i = 0; i < 180; i++) e.Step(input);
        for (int i = 0; i < 240; i++) e.Step(default);
        Snapshot before = e.Current;
        e.ToggleAutopilot();
        Assert.Equal(DockingPhase.Braking, e.Guidance);
        Assert.Equal(before, e.Current);
        e.Step(default);
        Assert.NotEqual(default, e.LastCommand.Torque);
        var contact = Dock(e);
        Assert.InRange(contact.Readings.Spin, 0, 0.01);
        Assert.InRange(contact.Readings.Roll, 0, 0.01);
        Assert.InRange(contact.Readings.Axis, 0, 0.01);
    }

    [Theory]
    [InlineData(180, 0, 0)]
    [InlineData(0, 90, 0)]
    [InlineData(0, 0, -180)]
    public void RecoversFromLargeAttitudeErrors(double x, double y, double z)
    {
        var rotation = Rotation.FromRadians(new Vec3(x, y, z) * (Math.PI / 180));
        var e = new Exercise(Case with { Ship = Case.Ship with { Attitude = rotation } });
        e.ToggleAutopilot();
        Dock(e);
    }

    [Fact]
    public void TargetsTheActualPortBasisAndOffset()
    {
        var scenario = Case with
        {
            ShipPort = new Port(new(4, 0, 0), Vec3.Right, -Vec3.Up),
            Station = Case.Station with { Attitude = Rotation.FromRadians(Vec3.Back * 0.7) }
        };
        var e = new Exercise(scenario);
        e.ToggleAutopilot();
        Dock(e);
    }

    [Fact]
    public void BacksOffToCorrectAnOffsetCloseToThePlane()
    {
        var ship = Case.Ship with { Position = Case.Ship.Position - Vec3.Back * 19.9 };
        var e = new Exercise(Case with { Ship = ship });
        e.ToggleAutopilot();
        for (int i = 0; i < 120; i++) e.Step(default);
        Assert.True(e.Current.Measure(e.Scenario).Gap > 0.1);
        Dock(e);
    }

    [Fact]
    public void InsufficientBrakingDistanceStillRejectsAndStopsGuidance()
    {
        var ship = Case.Ship with
        {
            Position = Case.Station.Position + Vec3.Back * 12.02,
            Velocity = Case.Station.Velocity - Vec3.Back
        };
        var e = new Exercise(Case with { Ship = ship });
        e.ToggleAutopilot();
        for (int i = 0; i < 10; i++) e.Step(default);
        Assert.Equal(Mode.Rejected, e.Mode);
        Assert.Equal(ContactResult.TooFast, e.LastContact!.Value.Result);
        e.ToggleAutopilot();
        Assert.False(e.Autopilot);
        Assert.Equal(default, e.LastCommand);
    }

    [Fact]
    public void ExplicitAndManualTakeoverPreserveMomentumAndResetClearsGuidance()
    {
        var e = new Exercise(Case);
        e.ToggleAutopilot();
        for (int i = 0; i < 60; i++) e.Step(default);
        Snapshot before = e.Current;
        e.ToggleAutopilot();
        Assert.Equal(before, e.Current);
        e.Step(default);
        Assert.Equal(Flight.Step(before.Ship, Case.Craft, default, Case.Mu, Case.StepSeconds), e.Current.Ship);
        foreach (Command input in new[] { new Command(Vec3.Right * 500, default), new Command(default, Vec3.Up * 300) })
        {
            e.ToggleAutopilot();
            before = e.Current;
            e.Step(input);
            Assert.False(e.Autopilot);
            Assert.Equal(Flight.Step(before.Ship, Case.Craft, input, Case.Mu, Case.StepSeconds), e.Current.Ship);
        }
        e.ToggleAutopilot();
        e.Reset();
        Assert.Equal(DockingPhase.Manual, e.Guidance);
        Assert.Equal(default, e.LastCommand);
        Assert.Equal(Mode.Ready, e.Mode);
    }

    [Fact]
    public void RedocksOnlyAfterClearingTheRearmDistance()
    {
        var e = new Exercise(Case);
        e.ToggleAutopilot();
        Dock(e);
        e.Release();
        Assert.False(e.Autopilot);
        e.ToggleAutopilot();
        Assert.Equal(DockingPhase.Departing, e.Guidance);
        for (int i = 0; i < 320; i++) e.Step(default);
        Assert.True(e.Current.Measure(Case).Gap > 1);
        Assert.False(e.Departing);
        Dock(e);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    public void PauseAndFrameCadenceDoNotChangeGuidance(int hz)
    {
        var e = new Exercise(Case);
        var clock = new FlightClock(e);
        e.ToggleAutopilot();
        clock.Advance(0.05, _ => default);
        clock.TogglePause();
        Snapshot before = e.Current;
        clock.Advance(1, _ => default);
        Assert.True(e.Autopilot);
        Assert.Equal(before, e.Current);
        clock.TogglePause();
        for (int i = 0; i < 110 * hz && e.LastContact == null; i++)
            clock.Advance(1.0 / hz, _ => default);
        var reference = new Exercise(Case);
        reference.ToggleAutopilot();
        Assert.Equal(Dock(reference), e.LastContact);
    }
}
