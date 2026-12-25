// SPDX-License-Identifier: MIT
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace Prlx.Simulation.Tests;

public class ApproachTests
{
    private static readonly string Input = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "m1.json"));
    private static readonly Scenario Case = Scenario.Read(JsonSerializer.Deserialize<JsonElement>(Input));

    private static Command Align(long tick) =>
        Case.Craft.Input(Vec3.Right * (tick < 120 ? -1 : tick < 240 ? 1 : 0), default, false);

    [Theory]
    [InlineData("frame", "\"km\"")]
    [InlineData("ticks_per_second", "0")]
    [InlineData("ship.mass_kg", "-1")]
    [InlineData("ship.principal_inertia_kg_m2", "[1,2,0]")]
    [InlineData("station.position_m", "[1,2]")]
    [InlineData("station.orientation_xyzw", "[0,0,0,2]")]
    [InlineData("ship.port_normal_local", "[0,1,0]")]
    [InlineData("capture.max_axis_deg", "181")]
    [InlineData("replay_horizon_ticks", "100")]
    [InlineData("replays.align", "[{\"from_tick\":2,\"until_tick\":2}]")]
    [InlineData("replays.align", "[{\"from_tick\":-1,\"until_tick\":120}]")]
    public void RejectsInvalidScenario(string key, string json)
    {
        JsonNode node = JsonNode.Parse(Input)!;
        string[] fields = key.Split('.');
        JsonNode owner = fields.Length == 1 ? node : node[fields[0]]!;
        owner[fields[^1]] = JsonNode.Parse(json);
        var root = JsonSerializer.SerializeToElement(node);
        Assert.Throws<InvalidDataException>(() =>
        {
            Scenario.Read(root);
            Scenario.ReadReplays(root, out _);
        });
    }

    [Fact]
    public void CockpitHintAllowsLateManualAlignment()
    {
        var e = new Exercise(Case);
        e.Start();
        while (e.Current.Measure(Case).Gap > 0.6 && e.Tick < 14400)
            e.Step(default);
        long start = e.Tick;
        while (e.LastContact == null && e.Tick < 14400)
            e.Step(Align(e.Tick - start));
        Assert.Equal(Mode.Docked, e.Mode);
        Assert.InRange(e.LastContact!.Value.Seconds, 99.2, 99.21);
        Assert.InRange(e.LastContact.Value.Readings.Lateral, 0, 0.01);
    }

    [Theory]
    [InlineData(3, 0)]
    [InlineData(0, 5)]
    public void ExactAttitudeLimitsPermitCapture(double pitch, double roll)
    {
        var q = Rotation.FromRadians(new Vec3(pitch, 0, roll) * (Math.PI / 180));
        PortPose station = Case.StationPort.At(Case.Station);
        var ship = Case.Ship with { Attitude = q, Position = station.Point - q.Apply(Case.ShipPort.Offset) };
        Readings r = station.Measure(Case.ShipPort.At(ship));
        Assert.Equal(pitch, r.Axis, 12);
        Assert.Equal(roll, r.Roll, 12);
        Assert.Equal(ContactResult.Captured, Case.Limits.Check(r));
    }

    [Fact]
    public void HourOfVerletMatchesCircularOrbit()
    {
        Body copy = Case.Station;
        for (int tick = 0; tick < 432000; tick++)
            copy = Flight.Coast(copy, Case.Mu, Case.StepSeconds);
        Body circle = Case.StationAt(3600);
        Assert.True((copy.Position - circle.Position).Length < 0.02);
        Assert.True((copy.Velocity - circle.Velocity).Length < 0.0001);
    }

    [Fact]
    public void MaximaAreInclusiveAndAllFailuresSurvive()
    {
        var limits = Case.Limits;
        var edge = new Readings(0, 0.25, 0, 0.25, 0, 0.05, 3, 5, 1);
        Assert.Equal(ContactResult.Captured, limits.Check(edge));
        Assert.Equal(ContactResult.NotClosing, limits.Check(edge with { Closing = 0 }));
        Assert.Equal(ContactResult.NotClosing, limits.Check(edge with { Closing = -0.1 }));
        Assert.Equal(ContactResult.Offset | ContactResult.LateralSpeed | ContactResult.TooFast |
            ContactResult.Axis | ContactResult.Roll | ContactResult.Spin,
            limits.Check(new(0, 0.25, 0.001, 0.251, 0.001, 0.05, 3.01, 5.01, 1.01)));
    }

    [Theory]
    [InlineData(0, 0, 6, ContactResult.Roll)]
    [InlineData(0, 0, 5.000000001, ContactResult.Roll)]
    [InlineData(3.000000001, 0, 0, ContactResult.Axis)]
    [InlineData(4, 0, 0, ContactResult.Axis)]
    [InlineData(0, 6, 0, ContactResult.Axis)]
    [InlineData(90, 0, 0, ContactResult.Axis | ContactResult.Roll)]
    public void CoincidentPortPointsStillRequireAlignment(double x, double y, double z, ContactResult expected)
    {
        var attitude = Rotation.FromRadians(new Vec3(x, y, z) * (Math.PI / 180));
        PortPose station = Case.StationPort.At(Case.Station);
        Body ship = Case.Ship with { Position = station.Point - attitude.Apply(Case.ShipPort.Offset), Attitude = attitude };
        Readings r = station.Measure(Case.ShipPort.At(ship));
        Assert.Equal(0, r.Lateral, 9);
        Assert.Equal(expected, Case.Limits.Check(r));
    }

    [Fact]
    public void RotatingArmCrossesBetweenTicksAndRejectsAtContact()
    {
        Rotation attitude = Rotation.FromRadians(Vec3.Up * 0.1);
        Vec3 point = Case.StationPort.At(Case.Station).Point + Vec3.Back * 0.001;
        var ship = Case.Ship with
        {
            Attitude = attitude,
            Omega = -Vec3.Up * 0.5,
            Position = point - attitude.Apply(Case.ShipPort.Offset),
            Velocity = Case.Station.Velocity
        };
        var e = new Exercise(Case with { Ship = ship });
        e.Start();
        Contact contact = e.Step(default)!.Value;
        Assert.InRange(contact.Seconds, 0.005, 0.0052);
        Assert.Equal(0, contact.Readings.Gap, 10);
        Assert.InRange(contact.Readings.Drift, 1.98, 2);
        Assert.Equal(ContactResult.Axis | ContactResult.Spin | ContactResult.LateralSpeed, contact.Result);
        Assert.Equal(Mode.Rejected, e.Mode);
        Snapshot frozen = e.Current;
        Assert.Null(e.Step(Align(0)));
        Assert.Equal(frozen, e.Current);
        Assert.Equal(contact.Seconds, frozen.Seconds);
        e.Reset();
        Assert.Equal(Mode.Ready, e.Mode);
        Assert.Equal(new Snapshot(0, Case.Station, ship), e.Current);
        Assert.Null(e.LastContact);
        Assert.Equal(0, e.Tick);
    }

    [Fact]
    public void PauseDiscardsTimeAndResetClearsRemainder()
    {
        var e = new Exercise(Case);
        var clock = new FlightClock(e);
        clock.Advance(1, Align);
        Assert.Equal(0, e.Tick);
        e.Start();
        clock.Advance(0.012, Align);
        Snapshot before = clock.Display;
        clock.TogglePause();
        clock.Advance(100, Align);
        Assert.Equal(before, clock.Display);
        clock.TogglePause();
        clock.Advance(0.005, Align);
        Assert.Equal(2, e.Tick);
        clock.Advance(5, Align);
        Assert.True(clock.Slow);
        Assert.Equal(14, e.Tick);
        clock.TogglePause();
        clock.Reset();
        Assert.False(clock.Paused);
        Assert.False(clock.Slow);
        e.Start();
        clock.Advance(0.0083, Align);
        Assert.Equal(0, e.Tick);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    public void CadencePreservesEveryTick(int hz)
    {
        var e = new Exercise(Case);
        var clock = new FlightClock(e);
        long calls = 0;
        e.Start();
        for (int i = 0; i < hz * 110 && e.LastContact == null; i++)
            clock.Advance(1.0 / hz, tick =>
            {
                Assert.Equal(calls++, tick);
                return Align(tick);
            });
        Assert.Equal(Mode.Docked, e.Mode);
        Assert.Equal(e.Tick, calls);
        Contact contact = e.LastContact!.Value;
        Assert.Equal(99.201484, contact.Seconds, 6);
        Assert.True(contact.Readings.Lateral < 0.003);
        Assert.Equal(0.202796, contact.Readings.Closing, 6);
    }

    [Fact]
    public void CaptureFiresOnceThenReleaseInheritsOrbitalMotion()
    {
        var e = new Exercise(Case);
        e.Start();
        int events = 0;
        for (int t = 0; t < 14400; t++)
            if (e.Step(Align(t)) != null) events++;
        Assert.Equal(1, events);
        Assert.Equal(Mode.Docked, e.Mode);
        Readings joined = e.Current.Measure(Case);
        Assert.Equal(0, joined.Gap, 10);
        Assert.Equal(0, joined.Lateral, 10);
        Assert.Equal(0, joined.Closing, 10);
        Assert.Equal(0, joined.Drift, 10);
        e.Release();
        Assert.Equal(-0.4, e.Current.Measure(Case).Closing, 10);
        for (int t = 0; t < 300; t++) e.Step(default);
        Assert.True(e.Departing);
        Assert.InRange(e.Current.Measure(Case).Gap, 0.99, 1);
        e.Step(default);
        Assert.False(e.Departing);
        Assert.True(e.Current.Measure(Case).Gap > 1);
        Assert.Null(e.LastContact);
    }
}
