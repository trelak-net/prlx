// SPDX-License-Identifier: MIT
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace Prlx.Simulation.Tests;

public class StationFrameTests
{
    private static readonly Scenario Basis = Scenario.Read(JsonSerializer.Deserialize<JsonElement>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "m1.json"))));

    [Fact]
    public void EveryOrbitalStationTracksTheHostAndCarriesItsPortsThroughOneOrbit()
    {
        var f = new FlightSession(Basis, HullType.Kepler);
        foreach (string id in f.AvailableStations)
        {
            var host = World.Host(id);
            double radius = (World.Station(id, 0).Position - World.Center(host, 0).Position).Length;
            double period = Math.Tau * Math.Sqrt(Math.Pow(radius, 3) / host.GM);
            for (int i = 0; i <= 16; i++)
            {
                double t = period * i / 16;
                var center = World.Center(host, t);
                var station = World.Station(id, t);
                Vec3 radial = station.Position - center.Position;
                Vec3 tangent = station.Velocity - center.Velocity;
                Vec3 spin = radial.Cross(tangent) / radial.Dot(radial);
                Assert.InRange(Math.Abs(radial.Length - radius), 0, .002);
                Assert.InRange((station.Attitude.Apply(Vec3.Up) - radial.Unit()).Length, 0, 1e-9);
                Assert.InRange((station.Attitude.Apply(station.Omega) - spin).Length, 0, 1e-12);
                foreach (var b in f.Berths(id))
                {
                    var port = f.PortAt(b, t);
                    Vec3 arm = station.Attitude.Apply(f.Socket(b).Offset);
                    Assert.InRange((port.Velocity - station.Velocity - spin.Cross(arm)).Length, 0, 1e-9);
                }
            }
        }
    }

    [Theory]
    [InlineData("primary/earth", OrbitKind.Polar)]
    [InlineData("primary/mars", OrbitKind.Low)]
    [InlineData("sat/mars-II", OrbitKind.Retrograde)]
    public void CatalogOrbitKeepsAltitudeAndTheSameSideFacingTheBody(string id, OrbitKind kind)
    {
        var f = new FlightSession(Basis, HullType.Kepler);
        var orbit = new CatalogOrbit(id, kind);
        var body = BodyCatalog.Get(id);
        Assert.True(f.StartOrbit(orbit));
        while (f.Cycling || f.Powered) Assert.True(f.Advance(long.MaxValue) > 0);
        Assert.True(f.Orbiting);
        Vec3 Down() => f.Ship.Attitude.Inverse.Apply((body.Center(f.Seconds).Position - f.Ship.Position).Unit());
        Vec3 down = Down();
        for (int i = 0; i < 8; i++)
        {
            f.Advance((long)(orbit.Period * f.Rate / 8));
            Assert.InRange(Math.Abs(f.OrbitHeight - orbit.Altitude), 0, .0001);
            Assert.InRange((Down() - down).Length, 0, 1e-8);
        }
    }

    [Theory]
    [InlineData(HullType.Kepler, 1)]
    [InlineData(HullType.Polaris, 2)]
    public void AutomaticMarsApproachTracksTheRotatingPortThroughRelease(HullType hull, int number)
    {
        var f = new FlightSession(Basis, hull);
        f.Advance(12345);
        var b = new Berth(World.Mars, number);
        var preview = f.Preview(b, true);
        Assert.NotNull(preview);
        Assert.True(f.Select(b));
        Assert.True(f.Release(true, true));
        while (f.Cycling || f.Powered) Assert.True(f.Advance(long.MaxValue) > 0);
        Assert.Equal(preview.ArrivalTick, f.Tick);
        Assert.Equal(StationLeg.Hold, f.Leg);
        for (int i = 0; i < 60 * f.Rate; i++) f.Step();
        Assert.InRange(f.Approach.Gap, 19.99, 20.01);
        Assert.InRange(f.Approach.Drift, 0, .0001);
        Assert.True(f.ResumeGuidance());
        for (int i = 0; i < 150 * f.Rate && f.Attached == null; i++) f.Step();
        Assert.Equal(b, f.Attached);
        Assert.Equal(ContactResult.Captured, f.LastContact!.Value.Result);
        foreach (int seconds in new[] { 1, 1800, 3600 })
        {
            f.Advance(seconds * f.Rate);
            f.Step();
            var receiver = f.Receiver.At(f.Ship);
            var port = f.PortAt(b, f.Seconds);
            Assert.InRange((receiver.Point - port.Point).Length, 0, .0001);
            Assert.InRange((receiver.Velocity - port.Velocity).Length, 0, 1e-9);
            Assert.InRange((receiver.Spin - port.Spin).Length, 0, 1e-12);
        }
        Assert.True(f.Select(EarthStations.Home));
        Assert.True(f.Release(true));
        f.Advance(long.MaxValue);
        Assert.Equal(StationLeg.Depart, f.Leg);
        var origin = f.PortAt(b, f.Seconds);
        var released = f.Receiver.At(f.Ship);
        Assert.InRange((released.Spin - origin.Spin).Length, 0, 1e-12);
        Assert.InRange((released.Velocity - origin.Velocity - origin.Spin.Cross(origin.Normal * Coupling.Stroke)
            - origin.Normal * f.Limits.Release).Length, 0, 1e-9);
        f.Step();
        Assert.InRange((f.Receiver.At(f.Ship).Spin - released.Spin).Length, 0, 1e-9);
    }

    [Fact]
    public void GradientMatchesSixIndependentMassesAndDifferentialAcceleration()
    {
        const double mass = 7000;
        var radius = new Vec3(3, -5, 1).Unit() * (LunarSystem.EarthRadius + 400000);
        var attitude = Rotation.FromRadians(new(.6, -.2, .4));
        static Vec3 Gravity(Vec3 r) => -r * (LunarSystem.EarthGM / Math.Pow(r.Length, 3));
        Vec3 torque = default;
        Vec3 inertia = default;
        foreach (var arm in new[] { Vec3.Right * 6, Vec3.Up * 9, Vec3.Back * 19 })
        {
            var axis = arm.Unit();
            inertia += (new Vec3(1, 1, 1) - axis * axis) * (2 * mass * arm.Dot(arm));
            foreach (var offset in new[] { arm, -arm })
            {
                Vec3 point = radius + attitude.Apply(offset);
                torque += offset.Cross(attitude.Inverse.Apply(Gravity(point)) * mass);
            }
        }
        var gradient = new GravityGradient(radius, LunarSystem.EarthGM);
        Assert.True(torque.Length > 1);
        Assert.InRange((gradient.Torque(attitude, inertia) - torque).Length, 0, 1e-8);
        var shift = new Vec3(-25, 16, 11);
        var difference = (Gravity(radius + shift) - Gravity(radius - shift)) * .5;
        Assert.InRange((gradient.RelativeAcceleration(shift) - difference).Length, 0, 1e-13);
        Assert.Equal(default, gradient.Torque(attitude, new(1, 1, 1)));
        var vertical = new GravityGradient(Vec3.Up * radius.Length, LunarSystem.EarthGM);
        Assert.Equal(default, vertical.Torque(Rotation.Identity, inertia));
    }

    [Fact]
    public void ManualReleasePreservesSpinWithoutLockingTheShipToTheStation()
    {
        var f = new FlightSession(Basis, HullType.Kepler);
        Assert.True(f.Release());
        f.Advance(long.MaxValue);
        var start = f.Ship;
        Assert.InRange(start.Omega.Length, .0011, .0012);
        Vec3 Momentum(Body body) => body.Attitude.Apply(f.Craft.Inertia * body.Omega);
        Vec3 change = default;
        for (int i = 0; i < f.Rate; i++)
        {
            var ship = f.Ship;
            var gradient = new GravityGradient(ship.Position, LunarSystem.EarthGM);
            change += ship.Attitude.Apply(gradient.Torque(ship.Attitude, f.Craft.Inertia)) / f.Rate;
            f.Step();
        }
        Assert.Equal(default, f.LastCommand);
        Assert.True(change.Length > 1e-6);
        Assert.InRange((Momentum(f.Ship) - Momentum(start) - change).Length, 0, 1e-7);
        Assert.True((f.Ship.Attitude.Apply(Vec3.Up) - start.Attitude.Apply(Vec3.Up)).Length > .001);
        Assert.True((f.Receiver.At(f.Ship).Point - f.PortAt(EarthStations.Home, f.Seconds).Point).Length > .5);
    }

    [Fact]
    public void VersionFiveMarsHoldPreservesTheOffsetAndResumesToContact()
    {
        var f = new FlightSession(Basis, HullType.Kepler);
        var target = new Berth(World.Mars, 1);
        Assert.True(f.Select(target));
        Assert.True(f.Release(true, true));
        while (f.Cycling || f.Powered) Assert.True(f.Advance(long.MaxValue) > 0);
        Assert.Equal(StationLeg.Hold, f.Leg);
        var old = f.Current.Station with { Attitude = Frames.Look(-TransferPlan.Pole, Vec3.Up), Omega = default };
        var port = f.Socket(target).At(old with { Position = default, Velocity = default });
        var attitude = Frames.Look(-port.Normal, port.Up);
        var offset = port.Point + port.Normal * FlightSession.HoldingGap - attitude.Apply(f.Receiver.Offset);
        var relative = new Body(offset, default, attitude, default);
        var options = new JsonSerializerOptions { IgnoreReadOnlyProperties = true };
        string path = Path.GetTempFileName();
        try
        {
            f.Save(path);
            var data = JsonNode.Parse(File.ReadAllText(path))!;
            data["Format"] = 5;
            data["Ship"] = JsonSerializer.SerializeToNode(World.Add(old, relative), options);
            data["Journey"]!["Relative"] = JsonSerializer.SerializeToNode(relative, options);
            File.WriteAllText(path, data.ToJsonString());
            var upgraded = FlightSession.Load(Basis, path);
            Assert.Equal(f.Tick, upgraded.Tick);
            Assert.InRange(Math.Abs(upgraded.Approach.Gap - FlightSession.HoldingGap), 0, .0001);
            Assert.InRange(upgraded.Approach.Drift, 0, 1e-7);
            Assert.InRange(upgraded.Approach.Spin, 0, 1e-12);
            Assert.True(upgraded.ResumeGuidance());
            for (int i = 0; i < 150 * f.Rate && upgraded.Attached == null; i++) upgraded.Step();
            Assert.Equal(target, upgraded.Attached);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void VersionFiveAttachmentIsValidatedBeforeChangingFrames()
    {
        // Atlas D01 in build 004b9a0, with Mars selected as the next destination.
        string path = Path.GetTempFileName();
        try
        {
            var f = new FlightSession(Basis, HullType.Kepler);
            f.Advance(260400);
            Assert.True(f.Select(new(World.Mars, 1)));
            f.Save(path);
            var data = JsonNode.Parse(File.ReadAllText(path))!;
            data["Format"] = 5;
            data["Ship"] = JsonNode.Parse("""
                {
                    "Position":{"X":-6445435.666873659,"Y":-1663688.528861282,"Z":-1277861.634420554},
                    "Velocity":{"X":2332.936171941364,"Y":-6542.985421781052,"Z":-3248.6208796300407},
                    "Attitude":{"X":0.5023660184929135,"Y":-0.4389542118367656,"Z":-0.6911730595430265,"W":0.2778981560505093},
                    "Omega":{"X":0,"Y":0,"Z":0}
                }
                """);
            File.WriteAllText(path, data.ToJsonString());
            var upgraded = FlightSession.Load(Basis, path);
            Assert.Equal(f.Current, upgraded.Current);
            Assert.Equal(f.Attached, upgraded.Attached);
            Assert.False(upgraded.HasChanges);
            data["Ship"]!["Omega"]!["Z"] = .001;
            File.WriteAllText(path, data.ToJsonString());
            Assert.Throws<InvalidDataException>(() => FlightSession.Load(Basis, path));
        }
        finally { File.Delete(path); }
    }
}
