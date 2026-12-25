// SPDX-License-Identifier: MIT
using System.Text.Json;
using Xunit;

namespace Prlx.Simulation.Tests;

public class WorldTests
{
    private static readonly Scenario Basis = Scenario.Read(JsonSerializer.Deserialize<JsonElement>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "m1.json"))));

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
                Assert.Equal(0, f.Advance(1000));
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
        return Reload(f);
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
        f = Fly(f, World.Relay);
        Assert.True(f.InspectRelay());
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
}
