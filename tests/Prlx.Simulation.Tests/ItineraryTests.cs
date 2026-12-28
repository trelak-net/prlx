// SPDX-License-Identifier: MIT
using System.Text.Json;
using Xunit;

namespace Prlx.Simulation.Tests;

public class ItineraryTests
{
    private static readonly Scenario Basis = Scenario.Read(JsonSerializer.Deserialize<JsonElement>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "m1.json"))));
    private static readonly Berth D08 = new(EarthStations.A, 8), D12 = new(EarthStations.A, 12);
    private static readonly Maneuver Burn = new(ManeuverKind.Burn, 20, 3, ShipAxis.Aft, 60);
    private static readonly Maneuver Turn = new(ManeuverKind.Turn, 240, 20, ShipAxis.Up, 30);
    private static readonly StationStop Outbound = new(EarthStations.Outpost, 600, [Burn, Turn]);
    private static FlightSession Reload(FlightSession f)
    {
        string path = Path.GetTempFileName();
        try
        {
            f.Save(path);
            var copy = FlightSession.Load(Basis, path);
            Assert.False(copy.HasChanges);
            Assert.Equal(f.Current, copy.Current);
            Assert.Equal(f.History.ToArray(), copy.History.ToArray());
            return copy;
        }
        finally { File.Delete(path); }
    }

    private static void Seek(FlightSession f, long tick)
    {
        for (int i = 0; i < 250000 && f.Tick < tick && !f.Failed; i++)
            if (f.Advance(tick - f.Tick) == 0) break;
        Assert.Equal(tick, f.Tick);
    }

    [Fact]
    public void FlyAnEditedTripCompareEachBoundaryAndResumeTwice()
    {
        FlightSession start = new(Basis, HullType.Kepler);
        var plan = start.PlanItinerary([Outbound, new(D08, 60, []), new(D12, 1, [])]).Plan!;
        Assert.NotNull(plan);
        Assert.Equal(0, start.Tick);
        var flight = start.StartItinerary(plan)!;
        Assert.Equal(plan.Legs[0].ArrivalTick, flight.ArrivalEstimate);
        Seek(flight, 27 * flight.Rate);
        flight = Reload(flight);
        Seek(flight, 251 * flight.Rate);
        flight = Reload(flight);
        Seek(flight, plan.Legs[0].ArrivalTick);
        flight = Reload(flight);
        Assert.Equal(plan.Legs[1].DepartureTick, flight.DepartureTick);
        var blocked = flight.CopyForPlanning();
        Assert.True(blocked.SetOccupied(D08, true));
        blocked.Advance(long.MaxValue);
        Assert.Null(blocked.DepartureTick);
        Assert.Equal(EarthStations.Outpost, blocked.Attached);
        foreach (var leg in plan.Legs.Skip(1))
        {
            Seek(flight, leg.DepartureTick);
            Assert.Equal(leg.Destination, flight.Reserved);
            Seek(flight, leg.ArrivalTick);
            Assert.Equal(leg.Destination, flight.Attached);
        }
        var actual = flight.History;
        Assert.Equal(plan.Legs.SelectMany(l => l.Boundaries.Select(e => e.Ship)), actual.Select(e => e.Ship));
        Assert.Equal(4, actual.Count(e => e.Action.HasValue));
        Assert.All(actual, p => Assert.Equal(p.Tick, p.Expected));
        Assert.Equal(plan.Legs.SelectMany(l => l.Events), actual.Where(p => p.Action == null).Select(p => new RouteEvent(p.Leg, p.Tick)));
        Assert.Equal(D12, Reload(flight).Attached);
    }

    [Fact]
    public void StaleAndOverlappingCommandsCannotReplaceAnApprovedRoute()
    {
        FlightSession f = new(Basis, HullType.Kepler);
        var overlapping = Outbound with { Edits = [Burn, Burn] };
        Assert.Null(f.PlanItinerary([overlapping]).Plan);
        var plan = f.PlanItinerary([Outbound]).Plan!;
        Assert.NotNull(plan);
        Assert.True(f.SetOccupied(Outbound.Destination, true));
        Assert.Null(f.StartItinerary(plan));
        Assert.Equal(RouteIssue.Closed, f.PlanItinerary([Outbound]).Issue);
        Assert.True(f.SetOccupied(Outbound.Destination, false));
        var flight = f.StartItinerary(f.PlanItinerary([Outbound]).Plan!)!;
        Seek(flight, 27 * flight.Rate);
        flight.TakeControl();
        var ship = flight.Ship;
        Assert.Null(flight.ArrivalEstimate);
        Assert.True(flight.ResumeGuidance());
        Assert.Equal(ship, flight.Ship);
        Seek(flight, 30 * flight.Rate);
        Assert.Single(flight.History, e => e.Action == ManeuverKind.Burn);
        Assert.Null(flight.PlanItinerary([overlapping]).Plan);
        Assert.Equal(EarthStations.Outpost, flight.Reserved);
    }

    [Fact]
    public void CoastAndTurnPreserveTheSameTranslationalMotion()
    {
        FlightSession f = new(Basis, HullType.Kepler);
        FlightSession Launch(Maneuver m)
        {
            var plan = f.PlanItinerary([Outbound with { Edits = [m] }]).Plan!;
            return f.StartItinerary(plan)!;
        }
        var turning = Launch(Turn);
        var coast = Launch(Turn with { Kind = ManeuverKind.Coast });
        Seek(turning, 265 * f.Rate);
        Seek(coast, turning.Tick);
        Assert.Equal(coast.Ship.Position, turning.Ship.Position);
        Assert.Equal(coast.Ship.Velocity, turning.Ship.Velocity);
        Assert.NotEqual(coast.Ship.Attitude, turning.Ship.Attitude);
    }

    [Fact]
    public void RecheckAnInterplanetaryStopAfterAnEarthStation()
    {
        FlightSession f = new(Basis, HullType.Kepler);
        var plan = f.PlanItinerary([new(EarthStations.Outpost, 45, []), new(new(World.Moon, 1), 1, [])]).Plan!;
        Assert.NotNull(plan);
        var flight = f.StartItinerary(plan)!;
        Seek(flight, plan.Legs[0].ArrivalTick);
        flight = Reload(flight);
        Seek(flight, plan.Legs[1].ArrivalTick);
        Assert.Equal(World.Moon, flight.Attached?.StationId);
    }
}
