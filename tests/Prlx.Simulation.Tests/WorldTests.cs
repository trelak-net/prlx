// SPDX-License-Identifier: MIT
using System.Text.Json;
using Xunit;

namespace Prlx.Simulation.Tests;

public class WorldTests
{
    private static readonly Scenario Basis = Scenario.Read(JsonSerializer.Deserialize<JsonElement>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "m1.json"))));

    [Fact]
    public void PropagatePoweredDepartureFromRecordedThrust()
    {
        var f = new FlightSession(Basis, HullType.Kepler);
        Assert.True(f.Select(new Berth(World.Moon, 1)));
        Assert.True(f.Release(true));
        if (f.Cycling) Assert.True(f.Advance(f.UntilEvent) > 0);
        Assert.True(f.Powered);
        var arc = f.Route[f.ArcIndex];
        Assert.Equal(StationLeg.Depart, arc.Phase);
        Assert.Equal(arc.Start, f.Tick);
        Vec3 x = f.Ship.Position, v = f.Ship.Velocity;
        // Integrate the entire burn using midpoint force samples. Position and
        // velocity stay independent of the planner until the final comparison.
        const int half = 3;
        double dt = 2.0 * half / f.Rate;
        while (f.Tick < arc.End)
        {
            Assert.Equal(half, f.Advance(half));
            var thrust = f.Ship.Attitude.Apply(f.LastCommand.Force) / f.Craft.Mass;
            var a = thrust + World.Gravity(x + v * (dt * .5), f.Seconds);
            x += (v + a * (.5 * dt)) * dt;
            v += a * dt;
            Assert.Equal(half, f.Advance(half));
        }
        Assert.Equal(arc.End, f.Tick);
        Assert.InRange((x - f.Ship.Position).Length, 0, .01);
        Assert.InRange((v - f.Ship.Velocity).Length, 0, .0001);
    }

    private static FlightSession Reload(FlightSession f)
    {
        string path = Path.GetTempFileName();
        try { f.Save(path); return FlightSession.Load(Basis, path); }
        finally { File.Delete(path); }
    }

    private static FlightSession Fly(FlightSession f, string id, bool review = false, int port = 1)
    {
        Berth b = new(id, port);
        long start = f.Tick;
        Assert.True(f.Configure(120, 100, review));
        var preview = f.Preview(b);
        Assert.True(preview != null, $"No route from {f.Attached} to {id} at {f.Seconds}");
        Assert.Equal(start, f.Tick);
        Assert.True(f.Select(b));
        Assert.True(f.Release(true));
        bool saved = false;
        for (int i = 0; i < 100000 && f.Attached == null && !f.Failed; i++)
        {
            if (f.Review)
            {
                Assert.Equal(preview!.ArrivalTick, f.Tick);
                f = Reload(f);
                Assert.Equal(1000, f.Advance(1000));
                Assert.True(f.Review);
                Assert.True(f.Configure(75, 100, false));
                Assert.True(f.Correct());
            }
            if (!saved && f.Powered && (f.Leg == StationLeg.Transfer || f.GateOccupied))
            {
                f = Reload(f);
                saved = true;
            }
            Assert.True(f.Advance(120 * 5000) > 0);
        }
        Assert.Equal(b, f.Attached);
        if (!review) Assert.Equal(preview!.ArrivalTick, f.Tick);
        Assert.Equal(ContactResult.Captured, f.LastContact!.Value.Result);
        var manual = f.CopyForPlanning();
        Assert.True(manual.CanUndock);
        Assert.True(manual.Release());
        manual.Step();
        Assert.True(manual.FreeFlight);
        Assert.Null(manual.Reserved);
        Assert.Equal(b, manual.Origin);
        return Reload(f);
    }

    [Fact]
    public void LunarStationKeepsLocalVerticalAndPortSpinAfterCapture()
    {
        var f = Fly(new(Basis), World.Moon);
        var host = World.Host(World.Moon);
        var previous = f.Ship.Attitude.Apply(Vec3.Up);
        foreach (int seconds in new[] { 0, 1700, 1900, 3500 })
        {
            f.Advance(seconds * f.Rate);
            f.Step();
            var center = World.Center(host, f.Seconds);
            var station = World.Station(World.Moon, f.Seconds);
            var radial = station.Position - center.Position;
            Assert.InRange(Math.Abs(radial.Length - host.Orbit), 0, 1e-5);
            Assert.InRange((radial.Unit() - station.Attitude.Apply(Vec3.Up)).Length, 0, 1e-10);
            Assert.InRange(station.Omega.Length, .00088, .00090);
            var port = f.Target.At(f.Seconds);
            var shipPort = Basis.ShipPort.At(f.Ship);
            Assert.InRange((port.Point - shipPort.Point).Length, 0, 1e-6);
            Assert.InRange((port.Spin - shipPort.Spin).Length, 0, 1e-12);
            Assert.InRange((port.Velocity - shipPort.Velocity).Length, 0, 1e-9);
            var up = f.Ship.Attitude.Apply(Vec3.Up);
            if (seconds > 0) Assert.True(previous.Dot(up) < .1);
            previous = up;
            f = Reload(f);
        }
    }

    [Fact]
    public void DatedDirectoryAndPointing()
    {
        Assert.Equal(460, BodyCatalog.All.Count(x => x.Kind == "sat"));
        Assert.Equal(499, BodyCatalog.All.Count(x => x.Kind == "binary"));
        Assert.Equal(5, BodyCatalog.All.Count(x => x.Dwarf));
        Assert.Equal(4099, BodyCatalog.All.Count(x => x.Kind == "comet"));
        Assert.Equal(9301, BodyCatalog.All.Count(x => x.Kind == "minor"));
        Assert.Contains(BodyCatalog.All, x => x.Matches("Makemake") && x.Kind == "binary");
        Assert.Contains(BodyCatalog.All, x => x.Name == "S/2024 J1" && x.SatellitePeriod != "");
        Assert.Equal("S/2009 S1", Assert.Single(BodyCatalog.All, x => x.Kind == "sat" && x.SatellitePeriod == "").Name);
        foreach (string name in new[] { "Europa", "Titan", "Miranda", "Triton", "Charon", "Deimos" })
            Assert.Contains(BodyCatalog.All, x => x.Name == name && x.SatellitePeriod != "");
        var ceres = BodyCatalog.Get("minor/20000001");
        Assert.Equal(939.4, ceres.DiameterKm);
        Assert.Equal("ceres", ceres.Destination);
        Assert.InRange(ceres.Heliocentric(0).Position.Length / World.Au, 2.5, 3.1);
        var v = (ceres.Heliocentric(2).Position - ceres.Heliocentric(0).Position) * .5;
        Assert.InRange((v - ceres.Heliocentric(1).Velocity).Length, 0, 1);
        var eris = BodyCatalog.Get("minor/20136199");
        Assert.Null(eris.DiameterKm);
        var f = new FlightSession(Basis);
        f.Advance(120 * 60 * 60);
        Assert.InRange(f.Bearing(eris.Instrument).Length, .999999, 1.000001);
        for (int i = 0; i < 120 && !f.Visible(eris.Instrument); i++) f.Advance(60 * 120);
        Assert.True(f.Observe(eris.Instrument));
        Assert.Equal(eris.Id, Reload(f).Log.Single().Id);
    }

    [Fact]
    public void SweepIntersectsTheWingsAndTowersButClearsTheDockingEnvelope()
    {
        foreach (var panel in EarthStations.SolarWings)
        {
            Vec3 point = panel.Center with { Y = panel.Center.Y * 1.6 };
            Assert.True(EarthStations.Obstructed(EarthStations.A, point - Vec3.Back * 500, point + Vec3.Back * 500));
        }
        foreach (var berth in EarthStations.Berths)
        {
            Vec3 center = berth.Port.Offset + Vec3.Back * 4;
            Assert.False(EarthStations.Obstructed(berth.StationId, center, center + Vec3.Back * 20));
            Assert.True(EarthStations.Obstructed(berth.StationId, center, center - Vec3.Back * 10));
        }
        Assert.False(EarthStations.Obstructed(EarthStations.A, new(200, 60, -100), new(200, 60, 100)));
    }

    [Theory]
    [InlineData(World.Moon)]
    [InlineData(World.Mars)]
    [InlineData(EarthStations.B)]
    public void ReviewKeepsOrbitAndReplansFromTheDecisionTick(string station)
    {
        var f = new FlightSession(Basis, HullType.Kepler);
        Assert.True(f.Configure(120, 100, true) && f.Select(new(station, 1)) && f.Release(true));
        while (!f.Review) Assert.True(f.Advance(100000000) > 0);
        long start = f.Tick;
        var direct = f.CopyForPlanning();
        var initial = f.Ship;
        double altitude = f.OrbitHeight;
        long delay = 625 * f.Rate;
        f.Step();
        Assert.Equal(start + 1, f.Tick);
        Assert.Equal(delay - 1, f.Advance(delay - 1));
        Assert.Equal(delay, direct.Advance(delay));
        Assert.True(f.Review);
        Assert.Equal(0, f.UntilEvent);
        Assert.NotEqual(initial.Position, f.Ship.Position);
        Assert.Equal(direct.Ship, f.Ship);
        Assert.InRange(Math.Abs(f.OrbitHeight - altitude), 0, .001);
        f = Reload(f);
        Assert.True(f.Review);
        Assert.Equal(direct.Ship, f.Ship);
        Assert.True(f.ResumeGuidance());
        Assert.Equal(start + delay, f.Route[0].Start);
        Assert.Equal(direct.Ship, f.Route[0].From);
        Assert.Equal(StationLeg.Descend, f.Leg);
        Assert.True(f.Advance(1) > 0);
        Assert.True((f.Ship.Position - direct.Ship.Position).Length < 1000);
        Assert.True(direct.Configure(95, 100, true) && direct.Correct());
        Assert.Equal(start + delay, direct.Route[0].Start);
        while (!direct.Review) Assert.True(direct.Advance(100000000) > 0);
        Assert.Equal(3 * direct.Rate, direct.Advance(3 * direct.Rate));
        if (station is World.Moon or World.Mars) Assert.True(direct.SurfaceFlight());
        else Assert.True(direct.ResumeGuidance());
    }

    [Fact]
    public void EarthOrbitReview()
    {
        var f = new FlightSession(Basis);
        f.Configure(20, 100, true);
        var plan = f.Preview(EarthStations.Outpost);
        Assert.NotNull(plan);
        Assert.True(f.StartTrip(false, false));
        while (!f.Review) Assert.True(f.Advance(100000) > 0);
        f = Reload(f);
        Assert.Equal(plan.ArrivalTick, f.Tick);
        Assert.InRange(f.OrbitHeight, 419999, 420001);
        Assert.Null(f.Attached);
        f.Configure(60, 100, true);
        Assert.True(f.Correct());
        while (!f.Review) Assert.True(f.Advance(100000) > 0);
        Assert.InRange(f.OrbitHeight, 459999, 460001);
        Assert.True(f.ResumeGuidance());
        for (int i = 0; i < 20000 && f.Attached == null; i++) f.Advance(100000);
        Assert.Equal(EarthStations.Outpost, f.Attached);
    }

    [Fact]
    public void ScheduledStopSurvivesTwoReloadsAndRechecksClearance()
    {
        var f = new FlightSession(Basis);
        Assert.True(f.StartTrip(false, true));
        f = Reload(f);
        for (int i = 0; i < 200000 && f.Attached == null; i++) f.Step();
        Assert.Equal(EarthStations.Outpost, f.Attached);
        Assert.Equal(f.Tick + 600 * f.Rate, f.DepartureTick);
        f.Advance(300 * f.Rate);
        var blocked = Reload(f);
        Assert.True(blocked.ChangeClearance());
        blocked.Advance(400 * f.Rate);
        Assert.Equal(EarthStations.Outpost, blocked.Attached);
        Assert.Null(blocked.DepartureTick);
        Assert.Equal("DELAYED", blocked.Log.Last().Id);
        f = Reload(f);
        long due = f.DepartureTick!.Value;
        f.Advance(500 * f.Rate);
        Assert.Equal(due, f.Tick);
        Assert.Null(f.Attached);
        for (int i = 0; i < 200000 && f.Attached == null; i++) f.Step();
        Assert.Equal(EarthStations.Home, f.Attached);
        Assert.Null(f.ReturnPort);
        Assert.Single(f.Log, x => x.Id == "DEPARTED");
    }

    [Fact]
    public void SolarRoundTrip()
    {
        var f = new FlightSession(Basis);
        f.Advance(10183);
        f = Fly(f, World.Moon, true);
        f = Fly(f, EarthStations.B);
        f = Fly(f, World.Mars, true);
        f = Fly(f, World.Phobos);
        Assert.True(f.Observe(World.Phobos));
        f = Fly(f, EarthStations.A, false, 8);
        Assert.True(f.Surveyed);
        Assert.True(f.Seconds > 4 * 86400);
    }

    [Theory]
    [InlineData("mercury")]
    [InlineData("venus")]
    [InlineData("jupiter")]
    [InlineData("saturn")]
    [InlineData("uranus")]
    [InlineData("neptune")]
    [InlineData("pluto")]
    [InlineData("ceres")]
    [InlineData("vesta")]
    [InlineData("pallas")]
    [InlineData("hygiea")]
    public void OtherStations(string id)
    {
        var f = Fly(new FlightSession(Basis), id);
        Fly(f, EarthStations.A);
    }

    [Fact]
    public void FollowSurveyAndReturn()
    {
        var f = new FlightSession(Basis);
        Assert.False(f.Select(new(World.Relay, 1)));
        for (int i = 0; i < 180 && !f.Located; i++)
        {
            f.Advance(120 * 60);
            if (f.Reports == 4) f.Observe("K27");
        }
        Assert.True(f.Located);
        var first = f.Log.First(e => e.Id == "K27");
        var second = f.Log.First(e => e.Id == "FIX");
        Assert.True(SurveyOrbit.TryLocate(first, second, f.Rate, out var estimate));
        Assert.InRange((estimate - World.Gate(false, f.Seconds).Position).Length, 0, 1e7);
        Assert.False(SurveyOrbit.TryLocate(first, second with { Bearing = Vec3.Right }, f.Rate, out _));
        Assert.False(SurveyOrbit.TryLocate(first, first, f.Rate, out _));
        f = Fly(f, World.Relay);
        Assert.True(f.InspectRelay());
        var cylinder = new TransitHull(1600, 3000, 0, 0);
        Assert.False(f.OpenTransit(cylinder, false));
        Assert.False(f.OpenTransit(cylinder with { Offset = 100 }));
        Assert.False(f.OpenTransit(cylinder with { Length = 3700 }));
        Assert.True(f.OpenTransit(cylinder));
        Assert.False(f.CanNavigate);
        Assert.False(f.Release());
        for (int i = 0; i < 781 * f.Rate; i++) f.Step();
        f.CargoDirection(0);
        for (int i = 0; i < 10 * f.Rate; i++) f.Step();
        Assert.False(f.Disconnect());
        f = Reload(f);
        Assert.Equal(0, f.Cargo!.Speed);
        Assert.InRange(f.Cargo.Fraction, .4999, .5001);
        Assert.True(f.CargoDirection(1));
        for (int i = 0; i < 800 * f.Rate && f.Cargo != null; i++) f.Step();
        Assert.Null(f.Cargo);
        Assert.Equal("WITHDRAWN", f.Log.Last().Id);
        Assert.True(f.Select(new(World.Far, 1)));
        Assert.InRange(f.Distance, 6900, 7100);
        f = Fly(f, World.Far);
        Assert.True(f.FarSide);
        f = Fly(f, World.Relay);
        Assert.False(f.FarSide);
        f = Fly(f, EarthStations.B);
        Assert.True(f.Identified);
        Assert.Equal(2, f.Log.Count(x => x.Id is "CROSS" or "RETURN"));
    }

    [Fact]
    public void RimHasFiniteDepth()
    {
        var hull = new TransitHull(1600, 3000, 0, 0);
        Assert.Equal(100, hull.Clearance);
        Assert.False((hull with { Offset = 100 }).Fits);
        Assert.False((hull with { Tilt = .1 }).Fits);
        Assert.False(new TransitHull(1810, 100, 0, Math.PI / 2).Fits);
        Assert.True(hull.Occupies(-1550));
        Assert.False(hull.Occupies(1551));
        Assert.Equal(.5, hull.Across(0));
    }

    [Fact]
    public void InspectLandWalkAndAscend()
    {
        var f = new FlightSession(Basis);
        void ActivityRoundTrip()
        {
            Assert.True(f.Airlock());
            for (int j = 0; j < 2; j++)
            {
                for (int i = 0; i < 5000 && !f.ReadyForTask; i++) f.Advance(1);
                f = Reload(f);
                Assert.True(f.Airlock());
            }
            Assert.Equal(Activity.Cabin, f.Control);
        }
        ActivityRoundTrip();
        Assert.True(f.Inspected);
        f = Fly(f, World.Moon);
        Assert.True(f.SurfaceFlight());
        for (int i = 0; i < 20 && f.Powered; i++) f.Advance(50000);
        Assert.True(f.Landed);
        Assert.InRange(f.SurfaceHeight, 3.09, 3.11);
        ActivityRoundTrip();
        Assert.True(f.HasSample);
        Assert.True(f.SurfaceFlight());
        for (int i = 0; i < 19000 && f.Attached == null; i++) f.Advance(50000);
        Assert.Equal(World.Moon, f.Attached?.StationId);
        Assert.True(Reload(f).HasSample);
    }

    [Fact]
    public void ClosedArrivalHoldsAndReleasesReservation()
    {
        var f = new FlightSession(Basis);
        Assert.True(f.ChangeClearance());
        Assert.Null(f.Preview(f.Target));
        Assert.False(f.Release(true));
        Assert.True(f.ChangeClearance());
        Assert.True(f.Release(true));
        for (int i = 0; i < 100000 && f.Leg != StationLeg.Approach; i++) f.Step();
        Assert.Equal(StationLeg.Approach, f.Leg);
        Assert.Equal(f.Target, f.Reserved);
        f.ChangeClearance();
        f = Reload(f);
        Assert.Null(f.Reserved);
        for (int i = 0; i < 1200; i++) f.Step();
        Assert.InRange(f.Distance, 19.98, 20.02);
        Assert.False(f.ResumeGuidance());
        f.ChangeClearance();
        Assert.True(f.ResumeGuidance());
        for (int i = 0; i < 14000 && f.Attached == null; i++) f.Step();
        Assert.Equal(EarthStations.Outpost, f.Attached);
    }

    [Fact]
    public void DivertDuringTransfer()
    {
        var f = new FlightSession(Basis);
        Assert.True(f.Release(true));
        for (int i = 0; i < 40000; i++) f.Step();
        var original = f.Current;
        var berth = new Berth(EarthStations.A, 9);
        var plan = f.Diversion(berth);
        Assert.NotNull(plan);
        Assert.Equal(original, f.Current);
        Assert.True(f.Divert(berth));
        Assert.Equal(original.Ship, f.Ship);
        for (int i = 0; i < 200000 && f.Attached == null; i++) f.Step();
        Assert.Equal(berth, f.Attached);
        Assert.Equal(plan!.ArrivalTick, f.Tick);
    }

    [Theory]
    [InlineData(World.Moon)]
    [InlineData(World.Mars)]
    public void DescendFromSecondOrbit(string id)
    {
        var f = new FlightSession(Basis);
        Assert.True(f.Configure(120, 100, true));
        Assert.True(f.Select(new(id, 1)));
        Assert.True(f.Release(true));
        while (!f.Review) Assert.True(f.Advance(10000000) > 0);
        Assert.True(f.Configure(75, 100, true));
        Assert.True(f.Correct());
        while (!f.Review) Assert.True(f.Advance(10000000) > 0);
        Assert.Equal(StationLeg.Correction, f.Leg);
        f = Reload(f);
        Assert.True(f.SurfaceFlight());
        Assert.False(f.Review);
        while (f.Powered) Assert.True(f.Advance(12000) > 0);
        Assert.True(Reload(f).Landed);
    }

    [Fact]
    public void MarsEntryAndReturn()
    {
        Assert.Equal(.020, Atmosphere.Density(0));
        Assert.InRange(Atmosphere.Density(11000), .00735, .00736);
        var drag = Atmosphere.Drag(0, new(100, 0, 0), 10000, out double pressure);
        Assert.Equal(100, pressure);
        Assert.Equal(-.12, drag.X, 10);
        var f = Fly(new FlightSession(Basis), World.Mars);
        Assert.True(f.SurfaceFlight());
        double peak = 0;
        while (f.Powered)
        {
            Assert.True(f.Advance(120) > 0);
            peak = Math.Max(peak, f.DynamicPressure);
        }
        Assert.InRange(peak, 10, Atmosphere.PressureLimit);
        f = Reload(f);
        Assert.True(f.Landed);
        Assert.InRange(f.SurfaceHeight, 3.09, 3.11);
        Assert.True(f.SurfaceFlight());
        for (int i = 0; i < 20000 && f.Attached == null; i++) f.Advance(60000);
        Assert.Equal(World.Mars, f.Attached?.StationId);
    }
}
