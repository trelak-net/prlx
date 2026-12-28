// SPDX-License-Identifier: MIT
using System.Text.Json;
using Xunit;

namespace Prlx.Simulation.Tests;

public class FleetTests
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
            Assert.Equal(f.Hull, copy.Hull);
            Assert.Equal(f.Leg, copy.Leg);
            Assert.Equal(f.Mechanism, copy.Mechanism);
            Assert.Equal(f.Connected, copy.Connected);
            return copy;
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void ConfirmedFinishAndAtlasOperatorSurviveReload()
    {
        ExteriorOptions choice = new(PlayerAffiliation.Nasa, PlayerAffiliation.Polsa, StationOperator.Helix);
        var f = Reload(new(Basis, HullType.Gemini, 2, PlayerAffiliation.Independent) { Exterior = choice });
        Assert.Equal(choice, f.Exterior);
        Assert.Equal(PlayerAffiliation.Independent, f.Affiliation);
        Assert.Equal(StationOperator.Automatic, f.Exterior.Operator(EarthStations.B));
        Assert.Equal(StationOperator.Helix, f.Exterior.Operator(EarthStations.A));
        Assert.Equal(StationOperator.Vector, f.Exterior.Operator(EarthStations.A, StationOperator.Vector));
    }

    private static void Until(FlightSession f, StationLeg leg)
    {
        for (int i = 0; i < 220000 && !f.Failed && f.Leg != leg; i++) f.Advance(f.Cycling ? 1 : 100000000);
        Assert.Equal(leg, f.Leg);
    }

    [Theory]
    [InlineData(HullType.Kepler, EarthStations.A, 7)]
    [InlineData(HullType.Polaris, EarthStations.B, -2)]
    [InlineData(HullType.Manta, World.Moon, 2)]
    [InlineData(HullType.Gemini, World.Mars, -1)]
    public void FlyThroughHoldAndReloadBothDirections(HullType hull, string id, int number)
    {
        var f = new FlightSession(Basis, hull, 2);
        Berth target = new(id, number);
        var plan = f.Preview(target, true);
        Assert.NotNull(plan);
        Assert.Equal(new RouteEvent(StationLeg.Unlocking, 0), plan.Events[0]);
        Assert.True(f.Select(target));
        Assert.True(f.Release(true, true));
        Assert.False(f.ChangeClearance());
        Assert.False(f.Airlock());
        f.Advance(f.Rate);
        Assert.Equal(.5, f.Mechanism.Hatch, 8);
        Assert.Equal(1, f.Mechanism.Grip);
        f = Reload(f);
        f.Advance(f.Rate * 3 / 2);
        Assert.Equal(.06, f.Mechanism.Gap, 8);
        f = Reload(f);
        Until(f, StationLeg.Hold);
        Assert.Equal(plan.ArrivalTick, f.Tick);
        for (int i = 0; i < 720; i++) f.Step();
        Assert.InRange(f.Approach.Gap, 19.99, 20.01);
        Assert.True(f.ResumeGuidance());
        Until(f, StationLeg.Locking);
        Assert.Equal(.12, f.LastContact!.Value.Readings.Gap, 6);
        Assert.Null(f.Attached);
        f.Advance(f.Rate * 7 / 2);
        Assert.Equal(.06, f.Approach.Gap, 4);
        Assert.Equal(0, f.Mechanism.Hatch);
        var copy = Reload(f);
        for (int i = 0; i < 3 * f.Rate; i++)
        {
            f.Step();
            copy.Step();
            Assert.Equal(f.Current, copy.Current);
            Assert.True(f.Mechanism.Grip == 1 || f.Mechanism.Hatch == 0);
        }
        Assert.Equal(target, Reload(copy).Attached);
        Assert.Equal(1, copy.Mechanism.Hatch);
        Assert.InRange(copy.Distance, 0, .001);
        Assert.Equal(2, copy.Playthrough);
    }

    [Theory]
    [InlineData(HullType.Kepler)]
    [InlineData(HullType.Polaris)]
    [InlineData(HullType.Manta)]
    [InlineData(HullType.Gemini)]
    public void SuitPathAndHighSpeedRejection(HullType hull)
    {
        var f = new FlightSession(Basis, hull);
        Assert.True(f.Airlock());
        for (int stage = 0; stage < 2; stage++)
        {
            for (int i = 0; i < 12000 && !f.ReadyForTask; i++) f.Step();
            Assert.True(f.Airlock());
        }
        Assert.Equal(Activity.Cabin, f.Control);
        Assert.True(f.Select(EarthStations.Home));
        Assert.True(f.Release());
        Assert.Equal(6 * f.Rate, f.Advance(1000));
        for (int i = 0; i < 5 * f.Rate; i++) f.Step();
        for (int i = 0; i < 6 * f.Rate; i++) f.Step(f.Craft.Input(f.Receiver.Normal, default, false));
        Assert.Equal(StationLeg.Rejected, f.Leg);
        Assert.True(f.LastContact!.Value.Result.HasFlag(ContactResult.TooFast));
        Assert.Null(f.Connected);
    }

    [Fact]
    public async Task PreviewFreezesTheRequestAndRoundTripKeepsTheOriginalBerth()
    {
        var f = new FlightSession(Basis, HullType.Manta);
        var pending = f.PreviewAsync(null, null, false);
        Assert.True(f.Select(new(EarthStations.B, -1)));
        var (plan, issue) = await pending;
        Assert.Equal(RouteIssue.None, issue);
        Assert.Equal(EarthStations.Outpost, plan!.Destination);
        Assert.Equal(0, f.Tick);
        Assert.Equal(-1, f.Target.Number);
        Assert.True(f.StartTrip(false, true));
        Until(f, StationLeg.Docked);
        Assert.Equal(new Berth(EarthStations.B, -1), f.Attached);
        f = Reload(f);
        f.Advance(FlightSession.StopoverSeconds * f.Rate);
        Assert.Equal(StationLeg.Unlocking, f.Leg);
        f = Reload(f);
        Until(f, StationLeg.Docked);
        Assert.Equal(EarthStations.Home, f.Attached);
        Assert.Null(f.DepartureTick);
    }

    [Fact]
    public void TransferFromOrbitAndReturnToSelectedPortAfterLanding()
    {
        var f = new FlightSession(Basis, HullType.Polaris);
        Assert.True(f.StartOrbit(new("sat/mars-II", OrbitKind.Low)));
        f = Reload(f);
        Until(f, StationLeg.Orbiting);
        Berth target = new(World.Mars, 2);
        Assert.True(f.Select(target));
        Assert.True(f.Release(true));
        Until(f, StationLeg.Docked);
        Assert.True(f.SurfaceFlight());
        Assert.Equal(StationLeg.Unlocking, f.Leg);
        f = Reload(f);
        Until(f, StationLeg.Landed);
        Assert.InRange(f.SurfaceHeight, 13.59, 13.61);
        Assert.True(f.SurfaceFlight());
        Until(f, StationLeg.Docked);
        Assert.Equal(target, Reload(f).Attached);
    }

    [Fact]
    public void TransferUsesThePassageAxisFromAnOffsetDock()
    {
        var f = new FlightSession(Basis, HullType.Gemini);
        for (int i = 0; i < 180 && !f.Located; i++)
        {
            f.Advance(120 * 60);
            if (f.Reports == 4) f.Observe("K27");
        }
        Assert.True(f.Select(new(World.Relay, 2)));
        Assert.True(f.Release(true));
        Until(f, StationLeg.Docked);
        Assert.True(f.InspectRelay());
        foreach (var id in new[] { World.Far, World.Relay })
        {
            Assert.True(f.Select(new(id, 1)));
            Assert.True(f.Release(true));
            Until(f, StationLeg.Passage);
            var start = f.Ship;
            f.Step();
            Assert.InRange((f.Ship.Position - start.Position - start.Velocity / f.Rate).Length, 0, .01);
            bool occupied = false;
            while (f.InTransit) { occupied |= f.GateOccupied; f.Step(); }
            Assert.True(occupied);
            Assert.InRange((f.Ship.Position - f.Route[f.ArcIndex].From.Position).Length, 0, .005);
            Until(f, StationLeg.Docked);
            Assert.Equal(id, Reload(f).Attached!.Value.StationId);
        }
    }

    [Theory]
    [InlineData("ceres", -2)]
    [InlineData("jupiter", -1)]
    public void DetourClearsTheBackOfTheStation(string id, int number)
    {
        var f = new FlightSession(Basis, HullType.Kepler);
        var target = new Berth(id, number);
        var plan = f.Preview(target);
        Assert.NotNull(plan);
        Assert.True(f.Select(target));
        Assert.True(f.Release(true));
        Until(f, StationLeg.Docked);
        Assert.Equal(target, f.Attached);
        Assert.Equal(plan.ArrivalTick, f.Tick);
    }

    [Fact]
    public void StationLayoutsAndCompatibility()
    {
        var f = new FlightSession(Basis, HullType.Kepler);
        Assert.Equal(14, f.Berths(EarthStations.A).Length);
        Assert.Equal(6, f.Berths(EarthStations.B).Length);
        Assert.Equal(4, f.Berths(World.Mars).Length);
        Assert.Equal(new Vec3(57.15768, 33, 55.52), f.Socket(EarthStations.Home).Offset);
        Assert.Equal(-Vec3.Back, f.Socket(new(EarthStations.A, 7)).Normal);
        Assert.Equal("X02", f.Berths(World.Moon)[^1].Code);
        Assert.False(f.Select(new(World.Moon, 3)));
        var legacy = Reload(new(Basis));
        Assert.Equal(EarthStations.Home.Port, legacy.Socket(EarthStations.Home));
        Assert.False(legacy.Select(new(World.Moon, -1)));
    }
}
