// SPDX-License-Identifier: MIT
using System.Text.Json;
using Xunit;

namespace Prlx.Simulation.Tests;

public class OrbitFlightTests
{
    private static readonly Scenario Basis = Scenario.Read(JsonSerializer.Deserialize<JsonElement>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "m1.json"))));

    private static FlightSession Reload(FlightSession f)
    {
        string file = Path.GetTempFileName();
        try { f.Save(file); return FlightSession.Load(Basis, file); }
        finally { File.Delete(file); }
    }

    [Fact]
    public void DeimosBlocksEarthUntilTheShipRoundsTheLimb()
    {
        var f = new FlightSession(Basis, HullType.Kepler);
        var orbit = new CatalogOrbit("sat/mars-II", OrbitKind.Low);
        Assert.True(f.StartOrbit(orbit));
        while (f.Cycling || f.Powered) Assert.True(f.Advance(long.MaxValue) > 0);
        Assert.True(f.Orbiting);
        var moon = BodyCatalog.Get(orbit.BodyId);
        var towardEarth = (-f.Ship.Position).Unit();
        var towardMoon = moon.Center(f.Seconds).Position - f.Ship.Position;
        Assert.True(towardEarth.Dot(towardMoon) > 0);
        Assert.True(towardEarth.Cross(towardMoon).Length < moon.Radius);
        Assert.Equal(moon.Id, f.Occluder("earth"));
        Assert.False(f.Visible("earth"));
        int entries = f.Log.Count;
        Assert.False(f.Observe("earth"));
        Assert.Equal(entries, f.Log.Count);
        Assert.True(f.Visible(moon.Id));

        f.Advance((long)(orbit.Period * f.Rate / 2));
        Assert.Null(f.Occluder("earth"));
        Assert.True(f.Observe("earth"));
        Assert.Equal(f.Ship.Position, f.Log[^1].Observer);
    }

    [Fact]
    public void CatalogOffersFiniteOrbitsForEveryBody()
    {
        foreach (var b in BodyCatalog.All)
        {
            Assert.True(b.OrbitKinds.Count >= 2);
            foreach (var mode in b.OrbitKinds)
            {
                var orbit = new CatalogOrbit(b.Id, mode);
                Assert.True(orbit.Valid && orbit.Radius > b.Radius && orbit.Speed > 0 && double.IsFinite(orbit.Period), b.Id);
                Assert.True(double.IsFinite(orbit.At(0).Position.Length), b.Id);
            }
        }
        var deimos = BodyCatalog.Get("sat/mars-II");
        Assert.False(deimos.UsesCsoc);
        Assert.True(BodyCatalog.Get("comet/1000589").GeneratedPath);
        var eris = BodyCatalog.Get("minor/20136199");
        Assert.True(eris.UsesCsoc && eris.EstimatedMass);
        Assert.False(eris.EstimatedRadius);
        Assert.Equal(1163000, eris.Radius);
        Assert.Equal(870000, BodyCatalog.Get("minor/20136108").Radius);
        Assert.Equal(717000, BodyCatalog.Get("minor/20136472").Radius);
        Assert.True(BodyCatalog.Get("binary/(136199) Eris I Dysnomia").EstimatedRadius);
        Assert.Equal(6200, deimos.Radius);
        Assert.Equal(96200, deimos.GM, 2);
        Assert.InRange((deimos.Center(0).Position - World.Center(World.Host(World.Mars), 0).Position).Length, 23456999, 23457001);
    }

    [Theory]
    [InlineData("primary/earth")]
    [InlineData("primary/luna")]
    [InlineData("primary/sun")]
    [InlineData("primary/mars")]
    [InlineData("primary/jupiter")]
    [InlineData("sat/mars-I")]
    [InlineData("sat/mars-II")]
    [InlineData("sat/jupiter-II")]
    [InlineData("minor/20136199")]
    [InlineData("minor/20136108")]
    [InlineData("minor/20136472")]
    [InlineData("comet/1000036")]
    [InlineData("comet/1000589")]
    [InlineData("binary/(136199) Eris I Dysnomia")]
    public void PreviewAndEnterOrbitWithoutDocking(string id)
    {
        var b = BodyCatalog.Get(id);
        foreach (var type in b.OrbitKinds)
        {
            var goal = new CatalogOrbit(id, type);
            var f = new FlightSession(Basis);
            var preview = f.PreviewOrbit(goal);
            Assert.True(preview != null, $"{id} {type} {f.Issue}");
            Assert.Equal(0, f.Tick);
            Assert.Equal(EarthStations.Home, f.Attached);
            Assert.True(f.StartOrbit(goal));
            Assert.True(f.HasFlightTarget);
            Assert.Null(f.Reserved);
            f.Advance(120);
            f = Reload(f);
            for (int i = 0; i < 10 && f.Powered; i++) Assert.True(f.Advance(long.MaxValue) > 0);
            Assert.True(f.Orbiting);
            Assert.False(f.HasFlightTarget);
            Assert.Null(f.ScopeDestination);
            Assert.Equal(preview!.ArrivalTick, f.Tick);
            Assert.Null(f.Attached);
            Assert.Null(f.LastContact);
            Assert.False(f.CanDivert);
            Assert.Equal(goal, f.Orbit);
            f = Reload(f);
            f.Advance(12345);
            Assert.False(f.HasFlightTarget);
            var center = b.Center(f.Seconds);
            Assert.InRange(Math.Abs((f.Ship.Position - center.Position).Length - goal.Radius), 0, .1);
            Assert.InRange(Math.Abs(f.OrbitHeight - goal.Altitude), 0, .1);
            Assert.InRange(Math.Abs((f.Ship.Velocity - center.Velocity).Length - goal.Speed), 0, 1e-5);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DeimosToMarsStationFromLiveOrbit(bool review)
    {
        var f = new FlightSession(Basis);
        Assert.True(f.StartOrbit(new("sat/mars-II", OrbitKind.Low)));
        while (f.Powered) Assert.True(f.Advance(120 * 60) > 0);
        f.Advance(37500);
        var target = new Berth(World.Mars, 1);
        Assert.True(f.Select(target));
        Assert.True(f.Configure(120, 100, review));
        var preview = f.Preview(target);
        Assert.True(preview != null, f.Issue.ToString());
        Assert.True(f.StartTrip(false, false));
        if (review)
        {
            while (!f.Review) Assert.True(f.Advance(600000) > 0);
            Assert.Equal(preview!.ArrivalTick, f.Tick);
            f = Reload(f);
            Assert.True(f.ResumeGuidance());
        }
        for (int i = 0; i < 100000 && f.Attached == null; i++) Assert.True(f.Advance(600000) > 0);
        Assert.Equal(target, f.Attached);
        Assert.Null(f.Orbit);
        Assert.NotNull(Reload(f).Attached);
    }
}
